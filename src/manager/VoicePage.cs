using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GoogleSapi.Manager
{
    /// <summary>The tab where a voice is chosen.</summary>
    sealed partial class Window
    {
        readonly ComboBox language = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        readonly ComboBox voice = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        readonly CheckBox auto = new CheckBox { Text = L.T("&Автоматически переключать языки"), AutoSize = true };
        // The middle is the normal rate. Screen readers read these numbers as they are.
        // RightToLeftLayout: without it Windows Forms turns the numbers over in a Hebrew window, and 0 is read as 100.
        readonly TrackBar rate = new TrackBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100, SmallChange = 5, LargeChange = 10, TickFrequency = 10, Value = Switching.NormalRate, RightToLeftLayout = L.RightToLeft };
        readonly CheckBox signs = new CheckBox { Text = L.T("&Читать числа и знаки этим голосом"), AutoSize = true };
        readonly Button use = Make(L.T("Сделать &основным голосом")), assign = Make(""), first = Make(""), play = Make(L.T("&Прослушать"));
        bool filling;

        TabPage VoicePage()
        {
            // Order of creation is the order of Tab, and a label names the field after it.
            var choice = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, AutoSize = true, Margin = new Padding(0) };
            choice.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            choice.Controls.Add(Caption(L.T("&Язык")), 0, 0);
            choice.Controls.Add(language, 0, 1);
            choice.Controls.Add(Caption(L.T("&Голос")), 0, 2);
            choice.Controls.Add(voice, 0, 3);
            choice.Controls.Add(Caption(L.T("&Скорость этого голоса: 50 обычная")), 0, 4);
            choice.Controls.Add(rate, 0, 5);
            var grid = Table(2, 4, 3);
            grid.Controls.Add(choice, 0, 0);
            grid.Controls.Add(Column(use, assign, first, play), 1, 0);
            grid.Controls.Add(signs, 0, 1);
            grid.SetColumnSpan(signs, 2);
            grid.Controls.Add(auto, 0, 2);
            grid.SetColumnSpan(auto, 2);

            language.SelectedIndexChanged += delegate { if (!filling) FillVoices(null); };
            voice.SelectedIndexChanged += delegate { if (!filling) Buttons(); };
            rate.ValueChanged += delegate { if (!filling) SaveRate(); };
            use.Click += delegate { UseVoice(); };
            assign.Click += delegate { Assign(); };
            first.Click += delegate { MakeFirst(); };
            play.Click += delegate { var v = Chosen; int speed = rate.Value; Run(voice, "", () => { Core.Sample(v, Phrase(v), false, speed); return L.T("Образец проигран."); }); };
            signs.CheckedChanged += delegate { if (!filling) AssignSigns(); };
            auto.CheckedChanged += delegate { if (!filling) Toggle(); };
            return Page(L.T("Голос"), grid);
        }

        Voice Chosen { get { return voice.SelectedItem as Voice; } }
        static string LanguageName(string code) { return L.Language(code); }
        public static string Speaking(Voice v) { return L.F("Сейчас Google TTS говорит голосом: {0}, {1}.", v.Name, LanguageName(v.Language)); }
        string Now()
        {
            var now = Core.Selected(catalog);
            return now == null ? L.T("Голосов пока нет. Скачайте пакет на вкладке «Загрузка голосов», тогда голос Google TTS появится в программах.") : Speaking(now);
        }

        sealed class Language
        {
            public string Code, Text;
            public override string ToString() { return Text; }
        }

        /// <summary>The name of a language and what its voices are used for: this is the only place that shows it.</summary>
        static string Describe(string code, Voice now, Switching s)
        {
            string text = LanguageName(code);
            if (now != null && now.Language == code) text = L.F("{0}, основной голос: {1}", text, now.Name);
            foreach (var v in s.Reading)
                if (v != now && v.Language == code) text = L.F(s.Readers.ContainsValue(v) && s.Shared(Alphabets.Of(v)) ? "{0}, {1}, если язык непонятен: {2}" : "{0}, {1}: {2}", text, Alphabets.Name(Alphabets.Of(v)), v.Name);
            if (s.Signs != null && s.Signs.Language == code) text = L.F("{0}, {1}: {2}", text, L.T("Числа и знаки"), s.Signs.Name);
            return text == LanguageName(code) ? L.F("{0}, не используется", text) : text;
        }

        void FillChoice(Voice keep)
        {
            var before = language.SelectedItem as Language;
            var now = Core.Selected(catalog);
            var s = Core.ReadSwitching(catalog);
            string code = keep != null ? keep.Language : before != null ? before.Code : now != null ? now.Language : null;
            filling = true;
            auto.Checked = s.On;
            language.Items.Clear();
            foreach (string x in catalog.Voices.Where(v => v.Package.OnDisk).Select(v => v.Language).Distinct().OrderBy(LanguageName, StringComparer.CurrentCultureIgnoreCase))
            {
                var item = new Language { Code = x, Text = Describe(x, now, s) };
                language.Items.Add(item);
                if (x == code) language.SelectedItem = item;
            }
            if (language.SelectedIndex < 0 && language.Items.Count > 0) language.SelectedIndex = 0;
            filling = false;
            FillVoices(keep);
        }

        void FillVoices(Voice keep)
        {
            var l = language.SelectedItem as Language;
            var now = Core.Selected(catalog);
            filling = true;
            voice.Items.Clear();
            if (l != null)
            {
                foreach (var v in catalog.Voices) if (v.Package.OnDisk && v.Language == l.Code) voice.Items.Add(v);
                // Start on the voice this language already uses.
                var s = Core.ReadSwitching(catalog);
                var used = now != null && now.Language == l.Code ? now : s.Reading.Concat(new[] { s.Signs }).FirstOrDefault(v => v != null && v.Language == l.Code);
                if (keep != null && voice.Items.Contains(keep)) voice.SelectedItem = keep;
                else if (used != null && voice.Items.Contains(used)) voice.SelectedItem = used;
                else voice.SelectedIndex = 0;
            }
            filling = false;
            Buttons();
        }

        void VoiceButtons()
        {
            var v = Chosen;
            var now = Core.Selected(catalog);
            string code = v == null ? "" : Alphabets.Of(v);
            use.Enabled = !busy && v != null && v != now;
            play.Enabled = auto.Enabled = !busy && v != null;
            // Unchecking gives the signs back to the main voice, so there is nothing to uncheck while it has them.
            var s = Core.ReadSwitching(catalog);
            var reader = s.Signs ?? now;
            bool was = filling;
            filling = true;
            signs.Checked = v != null && v == reader;
            rate.Value = v == null ? Switching.NormalRate : s.Rate(v);
            filling = was;
            rate.Enabled = !busy && v != null && now != null;
            // Stays enabled while busy, otherwise the focus would leave it.
            signs.Enabled = v != null && now != null && !(v == now && reader == now);
            // The main voice always reads its own alphabet, alone or together with voices of other languages.
            assign.Enabled = !busy && now != null && code != "" && (code != Alphabets.Of(now) || Alphabets.Differ(v, now));
            // Only where there is a choice: a voice that shares its alphabet, but not with the main one, which is always the first.
            first.Visible = v != null && now != null && Assigned(v) && s.Shared(code) && s.Readers[code] != now;
            first.Enabled = !busy && first.Visible && s.Readers[code] != v;
            first.Text = L.F("Если язык &непонятен, читает этот: {0}", code != "" ? Alphabets.Name(code) : "");
            assign.Text = L.F(Assigned(v) ? "У&брать из переключения: {0}" : "&Включить в переключение: {0}", code != "" ? Alphabets.Name(code) : v != null ? LanguageName(v.Language) : "");
        }

        /// <summary>Whether this voice already reads its alphabet beside the main one.</summary>
        bool Assigned(Voice v) { return v != null && v != Core.Selected(catalog) && Core.ReadSwitching(catalog).Reading.Contains(v); }

        void Toggle()
        {
            var now = Core.Selected(catalog);
            if (now == null) return;
            var s = Core.ReadSwitching(catalog);
            s.On = auto.Checked;
            s.SetMain(null, now);
            Func<List<string>> others = () => s.Reading.Where(v => v != now).Select(v => Alphabets.Name(Alphabets.Of(v)) + ": " + v.Name).ToList();
            string signsBy = L.T("Числа и знаки") + ": " + (s.Signs ?? now).Name;
            if (s.On && others().Count == 0) s.Fill(catalog);
            Store(now, s, !s.On ? L.T("Автопереключение выключено. Всё читает основной голос.")
                : others().Count > 0 || s.Signs != null ? L.F("Автопереключение включено. {0}. Остальное читает основной голос.", string.Join("; ", others().Concat(new[] { signsBy })))
                : L.T("Автопереключение включено, но читать может только основной голос. Скачайте пакет другого языка или включите его голос в переключение."));
        }

        void Store(Voice main, Switching s, string done)
        {
            try { Core.Save(main, s); }
            catch (Exception e) { done = L.F("Ошибка: {0}", e.Message); }
            FillChoice(Chosen);
            Say(done);
        }

        void Assign()
        {
            var v = Chosen;
            var now = Core.Selected(catalog);
            string code = Alphabets.Of(v);
            if (Assigned(v))
            {
                var s = Core.ReadSwitching(catalog);
                s.Remove(v);
                Store(now, s, s.Readers.ContainsKey(code) ? Readers(s, code) : L.F("{0}: теперь это достаётся основному голосу.", Alphabets.Name(code)));
                return;
            }
            Run(voice, "", () =>
            {
                try { Core.Sample(v, "1", true); }
                catch (Exception e) { return L.F("Голос не говорит, ничего не изменено. {0}", e.Message); }
                var s = Core.ReadSwitching(catalog);
                s.Add(v);
                Core.Save(now, s);
                return s.On && s.Shared(code) ? Readers(s, code) : L.F(s.On ? "{0}: теперь читает {1}." : "{0}: выбран {1}. Автопереключение сейчас выключено.", Alphabets.Name(code), v.Name);
            }, () => FillChoice(v));
        }

        /// <summary>Who reads an alphabet now.</summary>
        static string Readers(Switching s, string code)
        {
            string names = string.Join(", ", s.Reading.Where(v => Alphabets.Of(v) == code).Select(v => v.Name));
            return !s.Shared(code) ? L.F("{0}: теперь читает {1}.", Alphabets.Name(code), names)
                : L.F("{0}: теперь читают {1}. Язык определяется по словам, а если он непонятен, читает {2}.", Alphabets.Name(code), names, s.Readers[code].Name);
        }

        void MakeFirst()
        {
            var v = Chosen;
            var s = Core.ReadSwitching(catalog);
            s.MakeFirst(v);
            voice.Focus();                              // the button is about to go grey
            Store(Core.Selected(catalog), s, Readers(s, Alphabets.Of(v)));
        }

        /// <summary>Works from the next phrase on, so a screen reader that speaks with this voice shows the new rate itself.</summary>
        void SaveRate()
        {
            try
            {
                var s = Core.ReadSwitching(catalog);
                s.SetRate(Chosen, rate.Value);
                Core.Save(Core.Selected(catalog), s);
            }
            catch (Exception e) { Say(L.F("Ошибка: {0}", e.Message)); }
        }

        void AssignSigns()
        {
            var now = Core.Selected(catalog);
            var keep = Chosen;
            var v = signs.Checked ? keep : now;
            if (busy) { Buttons(); return; }
            Run(keep == now ? (Control)voice : signs, "", () =>
            {
                try { Core.Sample(v, "1", true); }
                catch (Exception e) { return L.F("Голос не говорит, ничего не изменено. {0}", e.Message); }
                var s = Core.ReadSwitching(catalog);
                s.Signs = v == now ? null : v;
                Core.Save(now, s);
                return L.F(s.On ? "{0}: теперь читает {1}." : "{0}: выбран {1}. Автопереключение сейчас выключено.", L.T("Числа и знаки"), v.Name);
            }, () => FillChoice(keep));
        }

        void UseVoice()
        {
            var v = Chosen;
            Run(voice, "", () =>
            {
                // Make sure it can speak before a screen reader is handed over to it.
                try { Core.Sample(v, "1", true); }
                catch (Exception e) { return L.F("Голос не говорит, оставлен прежний. {0}", e.Message); }
                Core.Select(catalog, v);
                return Speaking(v);
            }, () => FillChoice(v));
        }

        static string Phrase(Voice v)
        {
            return v.Language.StartsWith("ru") ? "Здравствуйте! Так звучит этот голос." : v.Language.StartsWith("he") ? "שלום! כך נשמע הקול הזה."
                : v.Language.StartsWith("en") ? "Hello! This is how the voice sounds." : v.Name;
        }
    }
}
