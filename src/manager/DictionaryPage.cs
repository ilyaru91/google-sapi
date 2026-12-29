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
    /// <summary>The tab with the pronunciation dictionary. Every change is saved at once and counts from the next phrase, in all programs.</summary>
    sealed partial class Window
    {
        readonly ListBox words = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly Button add = Make(L.T("&Добавить запись")), edit = Make(L.T("Из&менить запись")), erase = Make(L.T("&Удалить запись")), export = Make(L.T("&Экспорт словаря")), import = Make(L.T("&Импорт словаря"));
        List<Entry> entries = new List<Entry>();
        bool unreadable;                   // a damaged dictionary is not overwritten

        TabPage DictionaryPage()
        {
            var grid = Table(2, 2, 1);
            grid.Controls.Add(Caption(L.T("&Слова и как их читать, во всех программах")), 0, 0);
            grid.Controls.Add(words, 0, 1);
            grid.Controls.Add(Column(add, edit, erase, export, import), 1, 1);
            words.SelectedIndexChanged += delegate { DictionaryButtons(); };
            words.DoubleClick += delegate { EditWord(words.SelectedItem as Entry); };
            words.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; EditWord(words.SelectedItem as Entry); }
                else if (e.KeyCode == Keys.Delete) { e.Handled = true; Erase(); }
            };
            add.Click += delegate { EditWord(null); };
            edit.Click += delegate { EditWord(words.SelectedItem as Entry); };
            erase.Click += delegate { Erase(); };
            export.Click += delegate
            {
                using (var d = new SaveFileDialog { Title = L.T("Экспорт словаря"), Filter = Kind, FileName = "google-voices-dictionary.json", DefaultExt = "json" })
                    if (d.ShowDialog(this) == DialogResult.OK) Export(d.FileName);
            };
            import.Click += delegate
            {
                using (var d = new OpenFileDialog { Title = L.T("Импорт словаря"), Filter = Kind })
                    if (d.ShowDialog(this) == DialogResult.OK) Import(d.FileName);
            };
            return Page(L.T("Словарь"), grid);
        }

        void DictionaryButtons()
        {
            add.Enabled = import.Enabled = !busy && !unreadable;
            export.Enabled = !busy && entries.Count > 0;
            edit.Enabled = erase.Enabled = !busy && words.SelectedItem != null;
        }

        static string Kind { get { return L.T("Словарь") + " (*.json)|*.json"; } }

        void Export(string file)
        {
            try { Pronunciation.Write(entries, file); }
            catch (Exception e) { Say(L.F("Ошибка: {0}", e.Message)); return; }
            Say(L.F("Словарь сохранён в файл {0}, записей: {1}.", Path.GetFileName(file), entries.Count));
        }

        /// <summary>Adds what is not in the dictionary yet. The user's own entries are never changed.</summary>
        void Import(string file)
        {
            List<Entry> found;
            try { found = Pronunciation.Import(file); }
            catch (Exception e) { Say(L.F("Ошибка: {0}", e.Message)); return; }
            if (found == null) { Say(L.T("Это не файл словаря, ничего не изменено.")); return; }
            var all = entries.ToList();
            Entry first = null;
            foreach (var e in found) if (!all.Any(o => Pronunciation.Same(o, e))) { all.Add(e); first = first ?? e; }
            string done = L.F("Добавлено записей: {0}. Уже были в словаре и не изменены: {1}.", all.Count - entries.Count, found.Count - (all.Count - entries.Count));
            if (first == null) Say(done); else Store(all, first, done);
        }

        void LoadDictionary()
        {
            try { entries = Pronunciation.Load(); }
            catch (Exception) { unreadable = true; }
            FillWords(null);
        }

        void FillWords(Entry keep)
        {
            words.BeginUpdate();
            words.Items.Clear();
            foreach (var e in entries) words.Items.Add(e);
            if (unreadable) words.Items.Add(L.F("Словарь не читается: {0}", Path.Combine(Pronunciation.Folder, "dictionary.json")));
            if (keep != null) words.SelectedItem = keep;
            else if (words.Items.Count > 0) words.SelectedIndex = 0;
            words.EndUpdate();
            DictionaryButtons();
        }

        bool Store(List<Entry> list, Entry keep, string done)
        {
            list = Pronunciation.Sorted(list);
            try { Pronunciation.Save(list); }
            catch (Exception e) { Say(L.F("Ошибка: {0}", e.Message)); return false; }
            entries = list;
            FillWords(keep);
            words.Focus();
            Say(done);
            return true;
        }

        void EditWord(Entry old)
        {
            if (busy || unreadable) return;
            using (var dialog = new EntryDialog(old, entries.Where(e => e != old).ToList(), Core.Selected(catalog)))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                Store(entries.Where(e => e != old).Concat(new[] { dialog.Result }).ToList(), dialog.Result, L.F("Сохранено: {0}.", dialog.Result));
            }
        }

        void Erase()
        {
            var e = words.SelectedItem as Entry;
            if (busy || e == null) return;
            int next = words.SelectedIndex + 1 < entries.Count ? words.SelectedIndex + 1 : words.SelectedIndex - 1;
            Store(entries.Where(x => x != e).ToList(), next < 0 ? null : entries[next], L.F("Удалено: {0}.", e.From));
        }
    }

    /// <summary>One entry of the dictionary.</summary>
    sealed class EntryDialog : Form
    {
        const char Stress = '\u0301';
        readonly TextBox from = new TextBox { Dock = DockStyle.Fill, MaxLength = 200 }, to = new TextBox { Dock = DockStyle.Fill, MaxLength = 1000 };
        readonly CheckBox word = new CheckBox { Text = L.T("Только &целое слово"), AutoSize = true, Checked = true };
        readonly CheckBox same = new CheckBox { Text = L.T("Учитывать &регистр букв"), AutoSize = true };
        readonly Button stress = Window.Make(L.T("&Ударение на букву перед курсором")), play = Window.Make(L.T("&Прослушать")), ok = Window.Make(L.T("&Сохранить")), no = Window.Make(L.T("О&тмена"));
        public Entry Result;

        public EntryDialog(Entry old, List<Entry> others, Voice voice)
        {
            Text = L.T(old == null ? "Новая запись" : "Изменение записи");
            if (L.RightToLeft) { RightToLeft = RightToLeft.Yes; RightToLeftLayout = true; }
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;
            ClientSize = new Size(640, 320);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = MinimizeBox = MaximizeBox = false;
            var grid = Window.Table(2, 7, 6);
            grid.Controls.Add(Window.Caption(L.T("С&лово или фраза")), 0, 0);
            grid.Controls.Add(from, 0, 1);
            grid.Controls.Add(Window.Caption(L.T("&Как читать. Пусто: не читать совсем")), 0, 2);
            grid.Controls.Add(to, 0, 3);
            grid.Controls.Add(word, 0, 4);
            grid.Controls.Add(same, 0, 5);
            var buttons = Window.Column(stress, play, ok, no);
            grid.Controls.Add(buttons, 1, 0);
            grid.SetRowSpan(buttons, 7);
            Controls.Add(grid);
            if (old != null) { from.Text = old.From; to.Text = old.To; word.Checked = old.Word; same.Checked = old.Case; }
            AcceptButton = ok;
            CancelButton = no;
            play.Enabled = voice != null;
            stress.Click += delegate
            {
                // The sign follows the vowel. Pressed again it is taken away.
                int at = to.SelectionStart;
                if (at > 0 && to.Text[at - 1] == Stress) { to.Text = to.Text.Remove(at - 1, 1); at--; }
                else if (at < to.Text.Length && to.Text[at] == Stress) to.Text = to.Text.Remove(at, 1);
                else if (at > 0 && char.IsLetter(to.Text[at - 1])) { to.Text = to.Text.Insert(at, Stress.ToString()); at++; }
                to.Focus();
                to.Select(at, 0);
            };
            play.Click += async delegate
            {
                string text = to.Text.Trim() == "" ? from.Text : to.Text;
                play.Enabled = false;
                string problem = null;
                try { await Task.Run(() => Core.Sample(voice, text, false)); } catch (Exception e) { problem = e.Message; }
                if (IsDisposed) return;
                play.Enabled = true;
                play.Focus();
                if (problem != null) L.Tell(L.F("Ошибка: {0}", problem), true);
            };
            ok.Click += delegate
            {
                var e = new Entry { From = from.Text.Trim(), To = to.Text.Trim(), Word = word.Checked, Case = same.Checked };
                string wrong = e.From == "" ? L.T("Напишите слово или фразу.")
                    : others.Any(o => Pronunciation.Same(o, e)) ? L.T("Такая запись уже есть.") : null;
                if (wrong != null) { L.Tell(wrong, false); from.Focus(); return; }
                Result = e;
                DialogResult = DialogResult.OK;
            };
        }
    }
}
