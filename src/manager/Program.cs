using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.Automation;

[assembly: AssemblyTitle("Google Voices for SAPI 5")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace GoogleSapi.Manager
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                if (args.Length == 0) { RunWindow(null); return 0; }
                switch (args[0])
                {
                    case "--install": return Core.RunSetup();
                    case "--free": Core.Free(args[1]); return 0;
                    case "--register": Core.Register(); return 0;
                    case "--unregister": Core.Unregister(); return 0;
                    case "--add": Core.Add(args[1], args[2]); return 0;
                    case "--remove": Core.Remove(args[1]); return 0;
                    case "--first":
                        // The language of the installer, unless the user has already chosen another one here.
                        if (L.Saved == null && Array.IndexOf(L.Codes, args[1]) >= 0) L.Choose(args[1]);
                        RunWindow(null);
                        return 0;
                    case "--updated":
                        // Started by the previous version, which is about to close.
                        try { using (var old = Process.GetProcessById(int.Parse(args[1]))) old.WaitForExit(15000); } catch (ArgumentException) { }
                        Updater.Clean();
                        RunWindow(L.F("Программа обновлена до версии {0}. Перезапустите NVDA и другие говорящие программы.", Updater.Short(Updater.Mine)));
                        return 0;
                    default: return 2;
                }
            }
            catch (Exception e)
            {
                L.Tell(e.Message, true);
                return 1;
            }
        }

        static void RunWindow(string news)
        {
            if (!Core.RunsInstalled)
            {
                L.Tell(L.T("Сначала установите программу."), true);
                return;
            }
            bool first;
            using (new Mutex(true, @"Local\GoogleSapiManager", out first))
            {
                if (!first) { L.Tell(L.T("Окно уже открыто."), false); return; }
                // Another interface language means another window.
                for (bool again = true; again; news = null)
                {
                    var window = new Window(Core.Load(Core.Installed), news);
                    Application.Run(window);
                    again = window.Reopen;
                }
            }
        }
    }

    /// <summary>What both windows share: the status line and work in the background.</summary>
    abstract class BaseWindow : Form
    {
        protected readonly Catalog catalog;
        protected readonly Button close = Make(L.T("&Закрыть"));
        // A single-line field on purpose: Tab always leaves it, and it can be read again at any time.
        protected readonly TextBox status = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, AccessibleName = L.T("Состояние") };
        protected bool busy;
        protected volatile bool downloading, cancel;

        protected static Button Make(string text) { return new Button { Text = text, AutoSize = true, MinimumSize = new Size(230, 34), Margin = new Padding(3, 3, 3, 6) }; }
        protected static FlowLayoutPanel Column(params Control[] buttons)
        {
            var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0) };
            panel.Controls.AddRange(buttons);
            return panel;
        }
        protected static Label Caption(string text) { return new Label { Text = text, AutoSize = true, Margin = new Padding(3, 6, 3, 2) }; }

        protected BaseWindow(Catalog c, string title, int height)
        {
            catalog = c;
            Text = title;
            if (L.RightToLeft) { RightToLeft = RightToLeft.Yes; RightToLeftLayout = true; }
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;
            ClientSize = new Size(860, Math.Min(height, Screen.PrimaryScreen.WorkingArea.Height - 60));
            MinimumSize = new Size(680, Math.Min(height, 480));
            CancelButton = close;
            // A dialog closes by itself: CancelButton gives the button a result.
            close.Click += delegate { if (!Modal) Close(); };
            FormClosing += (s, e) =>
            {
                if (!busy) return;
                e.Cancel = true;
                if (downloading) cancel = true;
                Say(L.T(downloading ? "Отменяю скачивание." : "Подождите, действие ещё выполняется."));
            };
        }

        protected abstract void Buttons();

        protected static TableLayoutPanel Table(int columns, int rows, int tall)
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = columns, RowCount = rows, Padding = new Padding(10) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            if (columns > 1) t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < rows; i++) t.RowStyles.Add(i == tall ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            return t;
        }

        protected void Say(string text)
        {
            status.Text = text;
            // Screen readers speak this without moving the focus.
            status.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, text);
        }

        /// <summary>Does the work in the background. The text it returns is the result to announce.</summary>
        protected async void Run(Control focus, string started, Func<string> work, Action after = null)
        {
            if (busy) return;
            busy = true;
            cancel = false;
            focus.Focus();            // the pressed button is about to be disabled
            Buttons();
            if (started != "") Say(started);
            string result;
            try { result = await Task.Run(work); }
            catch (OperationCanceledException) { result = L.T("Скачивание отменено."); }
            catch (Exception e) { result = L.F("Ошибка: {0}", e.Message); }
            busy = downloading = false;
            if (after != null) { Core.Refresh(catalog); after(); }
            if (IsDisposed) return;
            Buttons();
            if (result != "") Say(result);
        }

        protected Action<int> Progress()
        {
            int spoken = 0;
            return percent =>
            {
                if (cancel) throw new OperationCanceledException();
                if (percent / 25 == spoken) return;
                spoken = percent / 25;
                BeginInvoke((Action)(() => { if (!cancel) Say(L.F("Скачано {0}%", percent)); }));
            };
        }
    }

    sealed class Window : BaseWindow
    {
        readonly ComboBox language = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        readonly ComboBox voice = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        readonly CheckBox auto = new CheckBox { Text = L.T("&Автоматически переключать языки"), AutoSize = true };
        // The middle is the normal rate. Screen readers read these numbers as they are.
        readonly TrackBar rate = new TrackBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100, SmallChange = 5, LargeChange = 10, TickFrequency = 10, Value = Switching.NormalRate };
        readonly CheckBox signs = new CheckBox { Text = L.T("&Читать числа и знаки этим голосом"), AutoSize = true };
        readonly Button use = Make(L.T("Сделать &основным голосом")), assign = Make(""), play = Make(L.T("&Прослушать"));
        readonly Button packages = Make(L.T("Пак&еты голосов")), update = Make(L.T("Проверить об&новления"));
        readonly ComboBox tongue = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        public bool Reopen;               // the user chose another interface language
        static bool chosen;               // return to that choice in the new window
        bool filling;

        public Window(Catalog c, string news) : base(c, Core.Title, 480)
        {
            StartPosition = FormStartPosition.CenterScreen;

            // Order of creation is the order of Tab, and a label names the field after it.
            var choice = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, AutoSize = true, Margin = new Padding(0) };
            choice.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            choice.Controls.Add(Caption(L.T("&Язык")), 0, 0);
            choice.Controls.Add(language, 0, 1);
            choice.Controls.Add(Caption(L.T("&Голос")), 0, 2);
            choice.Controls.Add(voice, 0, 3);
            choice.Controls.Add(Caption(L.T("&Скорость этого голоса: 50 обычная")), 0, 4);
            choice.Controls.Add(rate, 0, 5);

            var grid = Table(2, 6, 3);
            grid.Controls.Add(choice, 0, 0);
            grid.Controls.Add(Column(use, assign, play), 1, 0);
            grid.Controls.Add(signs, 0, 1);
            grid.SetColumnSpan(signs, 2);
            grid.Controls.Add(auto, 0, 2);
            grid.SetColumnSpan(auto, 2);
            grid.Controls.Add(Column(packages, update, close), 1, 3);
            var bottom = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
            bottom.Controls.Add(Caption(L.T("Язык &интерфейса (Interface language)")));
            bottom.Controls.Add(tongue);
            tongue.Items.AddRange(L.Names);
            tongue.SelectedIndex = Array.IndexOf(L.Codes, L.Current);
            grid.Controls.Add(bottom, 0, 4);
            grid.SetColumnSpan(bottom, 2);
            grid.Controls.Add(status, 0, 5);
            grid.SetColumnSpan(status, 2);
            Controls.Add(grid);

            language.SelectedIndexChanged += delegate { if (!filling) FillVoices(null); };
            voice.SelectedIndexChanged += delegate { if (!filling) Buttons(); };
            rate.ValueChanged += delegate { if (!filling) SaveRate(); };
            use.Click += delegate { UseVoice(); };
            assign.Click += delegate { Assign(); };
            play.Click += delegate { var v = Chosen; int speed = rate.Value; Run(voice, "", () => { Core.Sample(v, Phrase(v), false, speed); return L.T("Образец проигран."); }); };
            signs.CheckedChanged += delegate { if (!filling) AssignSigns(); };
            auto.CheckedChanged += delegate { if (!filling) Toggle(); };
            packages.Click += delegate { ShowPackages(); };
            update.Click += delegate { CheckUpdate(); };
            // Arrow keys walk through the list, so the choice counts when the field is left or Enter is pressed.
            tongue.DropDownClosed += delegate { ChangeTongue(); };
            tongue.Leave += delegate { ChangeTongue(); };
            tongue.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.Handled = true; ChangeTongue(); } };
            FillChoice(Core.Selected(catalog));
            status.Text = news ?? Now();
            Shown += delegate
            {
                if (chosen) { chosen = false; tongue.Focus(); }
                else if (voice.Items.Count == 0) packages.Focus();
                if (news != null) Say(news); else LookForUpdate();
            };
        }

        Voice Chosen { get { return voice.SelectedItem as Voice; } }
        static string LanguageName(string code) { return L.Language(code); }
        public static string Speaking(Voice v) { return L.F("Сейчас Google TTS говорит голосом: {0}, {1}.", v.Name, LanguageName(v.Language)); }
        string Now()
        {
            var now = Core.Selected(catalog);
            return now == null ? L.T("Голосов пока нет. Нажмите «Пакеты голосов» и скачайте пакет, тогда голос Google TTS появится в программах.") : Speaking(now);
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
            foreach (var r in s.Readers)
                if (r.Value != now && r.Value.Language == code) text = L.F("{0}, {1}: {2}", text, Alphabets.Name(r.Key), r.Value.Name);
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
                var used = now != null && now.Language == l.Code ? now : s.Readers.Values.Concat(new[] { s.Signs }).FirstOrDefault(v => v != null && v.Language == l.Code);
                if (keep != null && voice.Items.Contains(keep)) voice.SelectedItem = keep;
                else if (used != null && voice.Items.Contains(used)) voice.SelectedItem = used;
                else voice.SelectedIndex = 0;
            }
            filling = false;
            Buttons();
        }

        protected override void Buttons()
        {
            var v = Chosen;
            var now = Core.Selected(catalog);
            string code = v == null ? "" : Alphabets.Of(v);
            update.Enabled = tongue.Enabled = packages.Enabled = !busy;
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
            // The main voice always reads its own alphabet.
            assign.Enabled = !busy && now != null && code != "" && code != Alphabets.Of(now);
            assign.Text = L.F(Assigned(v) ? "У&брать из переключения: {0}" : "&Включить в переключение: {0}", code != "" ? Alphabets.Name(code) : v != null ? LanguageName(v.Language) : "");
        }

        /// <summary>Whether this voice already reads its alphabet beside the main one.</summary>
        bool Assigned(Voice v) { return v != null && v != Core.Selected(catalog) && Core.ReadSwitching(catalog).Readers.ContainsValue(v); }

        void Toggle()
        {
            var now = Core.Selected(catalog);
            if (now == null) return;
            var s = Core.ReadSwitching(catalog);
            s.On = auto.Checked;
            s.SetMain(null, now);
            Func<List<string>> others = () => s.Readers.Where(r => r.Value != now).Select(r => Alphabets.Name(r.Key) + ": " + r.Value.Name).ToList();
            string signsBy = L.T("Числа и знаки") + ": " + (s.Signs ?? now).Name;
            if (s.On && others().Count == 0) s.Fill(catalog);
            Store(now, s, !s.On ? L.T("Автопереключение выключено. Всё читает основной голос.")
                : others().Count > 0 || s.Signs != null ? L.F("Автопереключение включено. {0}. Остальное читает основной голос.", string.Join("; ", others().Concat(new[] { signsBy })))
                : L.T("Автопереключение включено, но скачан только один алфавит. Скачайте пакет другого языка."));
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
                s.Readers.Remove(code);
                Store(now, s, L.F("{0}: теперь это достаётся основному голосу.", Alphabets.Name(code)));
                return;
            }
            Run(voice, "", () =>
            {
                try { Core.Sample(v, "1", true); }
                catch (Exception e) { return L.F("Голос не говорит, ничего не изменено. {0}", e.Message); }
                var s = Core.ReadSwitching(catalog);
                s.Readers[code] = v;
                Core.Save(now, s);
                return L.F(s.On ? "{0}: теперь читает {1}." : "{0}: выбран {1}. Автопереключение сейчас выключено.", Alphabets.Name(code), v.Name);
            }, () => FillChoice(v));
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

        void ShowPackages()
        {
            using (var window = new PackagesWindow(catalog))
            {
                window.ShowDialog(this);
                // Offer the new voices, the choice itself is left to the user.
                var keep = window.Added ?? Chosen;
                FillChoice(keep != null && keep.Package.OnDisk ? keep : null);
            }
            status.Text = Now();
            if (voice.Items.Count > 0) language.Focus();
        }

        static string Phrase(Voice v)
        {
            return v.Language.StartsWith("ru") ? "Здравствуйте! Так звучит этот голос." : v.Language.StartsWith("he") ? "שלום! כך נשמע הקול הזה."
                : v.Language.StartsWith("en") ? "Hello! This is how the voice sounds." : v.Name;
        }

        void ChangeTongue()
        {
            string code = L.Codes[tongue.SelectedIndex];
            if (busy || code == L.Current) return;
            L.Choose(code);
            Reopen = chosen = true;
            Close();
        }

        /// <summary>Quietly, when the window opens. Says something only if there is a newer version.</summary>
        async void LookForUpdate()
        {
            Release r;
            try { r = await Task.Run(() => Updater.Check()); }
            catch (Exception) { return; }
            if (r != null && !busy && !IsDisposed) Say(L.F("Доступна версия {0}. Чтобы обновить, нажмите «Проверить обновления».", Updater.Short(r.Version)));
        }

        void CheckUpdate()
        {
            Release found = null;
            Run(status, L.T("Проверяю обновления."), () =>
            {
                found = Updater.Check();
                return found == null ? L.F("У вас последняя версия: {0}.", Updater.Short(Updater.Mine)) : "";
            }, () => { if (found != null) BeginInvoke((Action)(() => Update(found))); });
        }

        void Update(Release r)
        {
            if (!L.Ask(this, L.F("Доступна версия {0}, у вас {1}. Скачать {2:0.#} МБ и обновить?\n\nГолоса и настройки сохранятся. Windows попросит права администратора.",
                Updater.Short(r.Version), Updater.Short(Updater.Mine), r.Size / 1048576.0), false)) { Say(L.T("Обновление отложено.")); return; }
            var progress = Progress();
            bool done = false;
            Run(status, L.F("Скачиваю {0:0.#} МБ. Escape отменяет.", r.Size / 1048576.0), () =>
            {
                downloading = true;
                string exe = Updater.Fetch(r, progress);
                downloading = false;
                if (cancel) throw new OperationCanceledException();
                BeginInvoke((Action)(() => Say(L.T("Скачано, устанавливаю."))));
                if (!Core.Elevate(exe, "/SILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/LANG=" + L.Current)) return L.T("Отменено: права администратора не даны.");
                done = true;
                return "";
            }, () =>
            {
                if (!done) return;
                Process.Start(Path.Combine(Core.Installed, "GoogleSapi.exe"), "--updated " + Process.GetCurrentProcess().Id);
                Close();
            });
        }
    }

    sealed class PackagesWindow : BaseWindow
    {
        readonly TextBox search = new TextBox { Dock = DockStyle.Fill, MaxLength = 100 };
        readonly CheckBox onlyLocal = new CheckBox { Text = L.T("&Только скачанные"), AutoSize = true };
        readonly ListBox packages = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly Button get = Make(L.T("&Скачать пакет")), drop = Make(L.T("&Удалить пакет"));
        /// <summary>The first voice of the package downloaded last, or null.</summary>
        public Voice Added;

        public PackagesWindow(Catalog c) : base(c, L.T("Пакеты голосов"), 560)
        {
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = MinimizeBox = false;
            var grid = Table(2, 6, 4);
            grid.Controls.Add(Caption(L.T("П&оиск пакетов: язык или название, например ru или иврит")), 0, 0);
            grid.Controls.Add(search, 0, 1);
            grid.Controls.Add(onlyLocal, 0, 2);
            grid.Controls.Add(Caption(L.T("Пак&еты")), 0, 3);
            grid.Controls.Add(packages, 0, 4);
            grid.Controls.Add(Column(get, drop, close), 1, 4);
            grid.Controls.Add(status, 0, 5);
            grid.SetColumnSpan(status, 2);
            Controls.Add(grid);

            search.TextChanged += delegate { FillPackages(null); };
            onlyLocal.CheckedChanged += delegate { FillPackages(null); };
            packages.SelectedIndexChanged += delegate { Buttons(); };
            get.Click += delegate { GetPackage(); };
            drop.Click += delegate { DropPackage(); };
            var now = Core.Selected(catalog);
            FillPackages(now == null ? null : now.Package);
        }

        Package Current { get { return packages.SelectedItem as Package; } }

        protected override void Buttons()
        {
            get.Enabled = !busy && Current != null && !Current.OnDisk;
            drop.Enabled = !busy && Current != null && Current.OnDisk;
        }

        static string Searchable(Package p)
        {
            return p.Name + " " + p.Id + " " + L.LanguageEverywhere(p.Language) + " " + string.Join(" ", p.Voices.Select(v => v.Name));
        }

        void FillPackages(Package keep)
        {
            keep = keep ?? Current;
            string need = search.Text.Trim();
            packages.BeginUpdate();
            packages.Items.Clear();
            foreach (var p in catalog.Packages.Values.Where(p => p.Voices.Count > 0).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase))
                if ((!onlyLocal.Checked || p.OnDisk) && Searchable(p).IndexOf(need, StringComparison.CurrentCultureIgnoreCase) >= 0) packages.Items.Add(p);
            if (keep != null && packages.Items.Contains(keep)) packages.SelectedItem = keep;
            else if (packages.Items.Count > 0) packages.SelectedIndex = 0;
            packages.EndUpdate();
            Buttons();
        }

        void GetPackage()
        {
            var package = Current;
            long bytes = Core.BytesToDownload(catalog, package);
            var progress = Progress();
            string started = bytes > 0 ? L.F("Скачиваю {0:0.#} МБ. Escape отменяет.", bytes / 1048576.0) : L.T("Файлы уже есть на диске, добавляю.");
            Run(packages, started, () =>
            {
                downloading = bytes > 0;
                Core.Fetch(catalog, package, progress);
                downloading = false;
                if (cancel) throw new OperationCanceledException();
                if (!Core.Elevate(Application.ExecutablePath, "--add", package.Id, Core.Staging)) return L.T("Отменено: права администратора не даны.");
                try { Directory.Delete(Core.Staging, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                try { Core.Sample(package.Voices[0], "1", true); }
                catch (Exception e) { return L.F("Пакет скачан, но голос не говорит: {0}", e.Message); }
                return L.T("Пакет скачан и проверен. Закройте это окно, чтобы выбрать голос.");
            }, () =>
            {
                if (package.OnDisk) Added = package.Voices[0];
                var s = Core.ReadSwitching(catalog);
                var now = Core.Selected(catalog);
                string code = Alphabets.Of(package.Voices[0]);
                if (package.OnDisk && s.On && now != null && code != "" && !s.Readers.ContainsKey(code))
                {
                    s.Readers[code] = package.Voices[0];
                    Core.Save(now, s);
                }
                FillPackages(package);
            });
        }

        void DropPackage()
        {
            var p = Current;
            var gone = catalog.WithDependents(p).Where(x => x.OnDisk).ToList();
            string question = L.F("Удалить пакет «{0}» с диска вместе со всеми его голосами?", p.Name);
            foreach (var x in gone) if (x != p) question += "\n\n" + L.F("Вместе с ним удалится «{0}»: без этого пакета он не работает.", x.Name);
            var now = Core.Selected(catalog);
            if (catalog.Voices.All(v => !v.Package.OnDisk || gone.Contains(v.Package)))
                question += "\n\n" + L.T("Это последние голоса. Google TTS исчезнет из всех программ. Если он выбран в NVDA, сначала переключитесь на другой синтезатор.");
            else if (now != null && gone.Contains(now.Package))
                question += "\n\n" + L.T("Сейчас Google TTS говорит голосом из этого пакета. Он перейдёт на другой скачанный голос.");
            if (!L.Ask(this, question, true)) return;
            Run(packages, L.T("Удаляю пакет."), () =>
            {
                if (!Core.Elevate(Application.ExecutablePath, "--remove", p.Id)) return L.T("Отменено: права администратора не даны.");
                var left = Core.Selected(catalog);
                return L.F("Пакет удалён. {0}", left == null ? L.T("Голосов больше нет.") : Window.Speaking(left));
            }, () => FillPackages(p));
        }
    }
}
