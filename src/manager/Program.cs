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
                    case "--install": Core.Install(); return 0;
                    case "--add": Core.Add(args[1], args[2]); return 0;
                    case "--remove": Core.Remove(args[1]); return 0;
                    case "--uninstall":
                        // Windows Settings starts us without administrator rights.
                        if (!L.Ask(null, L.T("Удалить программу и все её голоса?\n\nЕсли Google TTS выбран в NVDA или другой программе, сначала переключитесь на другой голос."), true)) return 0;
                        if (!Core.Elevate(Application.ExecutablePath, "--uninstall-now")) return 0;
                        L.Tell(L.T("Программа удалена. Остатки файлов исчезнут после перезагрузки."), false);
                        return 0;
                    case "--uninstall-now": Core.Uninstall(); return 0;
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
                // Versions before 1.3 spoke only Russian and carried the number 1.0: do not change the language under their users.
                if (L.Saved == null && Core.IsInstalled && AssemblyName.GetAssemblyName(Path.Combine(Core.Installed, "GoogleSapi.exe")).Version < new Version(1, 3)) L.Choose("ru");
                string question = Core.IsInstalled
                    ? "Программа уже установлена. Обновить её файлы из этой папки?\n\nГолоса и настройки сохранятся."
                    : "Установить голоса Google для SAPI 5?\n\nWindows попросит права администратора. Ваши текущие голоса и настройки не изменятся.";
                if (!L.Ask(null, L.T(question), false)) return;
                if (!Core.Elevate(Application.ExecutablePath, "--install")) return;
                Process.Start(Path.Combine(Core.Installed, "GoogleSapi.exe"));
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

    sealed class Language
    {
        public string Code, Name;
        public override string ToString() { return Name; }
    }

    sealed class Window : Form
    {
        readonly Catalog catalog;
        readonly ComboBox language = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        readonly ComboBox voice = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        readonly CheckBox auto = new CheckBox { Text = L.T("&Автоматически переключать языки"), AutoSize = true };
        readonly ListBox readers = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly Button assign = Make(L.T("Поставить &в автопереключение")), dismiss = Make(L.T("У&брать из автопереключения"));
        readonly TextBox search = new TextBox { Dock = DockStyle.Fill, MaxLength = 100 };
        readonly CheckBox onlyLocal = new CheckBox { Text = L.T("&Только скачанные"), AutoSize = true };
        readonly ListBox packages = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly Button use = Make(L.T("Говорить &этим голосом")), play = Make(L.T("&Прослушать"));
        readonly Button get = Make(L.T("&Скачать пакет")), drop = Make(L.T("&Удалить пакет")), update = Make(L.T("Проверить об&новления")), close = Make(L.T("&Закрыть"));
        readonly ComboBox tongue = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        // A single-line field on purpose: Tab always leaves it, and it can be read again at any time.
        readonly TextBox status = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, AccessibleName = L.T("Состояние") };
        public bool Reopen;               // the user chose another interface language
        static bool chosen;               // return to that choice in the new window
        bool busy, filling;
        volatile bool downloading, cancel;

        static Button Make(string text) { return new Button { Text = text, AutoSize = true, MinimumSize = new Size(230, 34), Margin = new Padding(3, 3, 3, 6) }; }
        static FlowLayoutPanel Column(params Control[] buttons)
        {
            var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0) };
            panel.Controls.AddRange(buttons);
            return panel;
        }
        static Label Caption(string text) { return new Label { Text = text, AutoSize = true, Margin = new Padding(3, 6, 3, 2) }; }

        public Window(Catalog c, string news)
        {
            catalog = c;
            Text = Core.Title;
            if (L.RightToLeft) { RightToLeft = RightToLeft.Yes; RightToLeftLayout = true; }
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;
            ClientSize = new Size(860, Math.Min(730, Screen.PrimaryScreen.WorkingArea.Height - 60));
            MinimumSize = new Size(680, 640);
            StartPosition = FormStartPosition.CenterScreen;

            // Order of creation is the order of Tab, and a label names the field after it.
            var choice = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, AutoSize = true, Margin = new Padding(0) };
            choice.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            choice.Controls.Add(Caption(L.T("&Язык")), 0, 0);
            choice.Controls.Add(language, 0, 1);
            choice.Controls.Add(Caption(L.T("&Голос")), 0, 2);
            choice.Controls.Add(voice, 0, 3);

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 11, Padding = new Padding(10) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 11; i++) grid.RowStyles.Add(i == 8 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(choice, 0, 0);
            grid.Controls.Add(Column(use, play, assign), 1, 0);
            grid.Controls.Add(auto, 0, 1);
            grid.Controls.Add(Caption(L.T("&Кто что читает")), 0, 2);
            grid.Controls.Add(readers, 0, 3);
            grid.Controls.Add(Column(dismiss), 1, 3);
            grid.Controls.Add(Caption(L.T("П&оиск пакетов: язык или название, например ru или иврит")), 0, 4);
            grid.Controls.Add(search, 0, 5);
            grid.Controls.Add(onlyLocal, 0, 6);
            grid.Controls.Add(Caption(L.T("Пак&еты")), 0, 7);
            grid.Controls.Add(packages, 0, 8);
            grid.Controls.Add(Column(get, drop, update, close), 1, 8);
            var bottom = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
            bottom.Controls.Add(Caption(L.T("Язык &интерфейса (Interface language)")));
            bottom.Controls.Add(tongue);
            tongue.Items.AddRange(L.Names);
            tongue.SelectedIndex = Array.IndexOf(L.Codes, L.Current);
            grid.Controls.Add(bottom, 0, 9);
            grid.SetColumnSpan(bottom, 2);
            grid.Controls.Add(status, 0, 10);
            grid.SetColumnSpan(status, 2);
            readers.MinimumSize = new Size(0, 80);
            Controls.Add(grid);
            CancelButton = close;

            language.SelectedIndexChanged += delegate { if (!filling) FillVoices(null); };
            voice.SelectedIndexChanged += delegate { if (!filling) Buttons(); };
            use.Click += delegate { UseVoice(); };
            play.Click += delegate { var v = Chosen; Run(voice, "", () => { Core.Sample(v, Phrase(v), false); return L.T("Образец проигран."); }); };
            assign.Click += delegate { Assign(); };
            auto.CheckedChanged += delegate { if (!filling) Toggle(); };
            readers.SelectedIndexChanged += delegate { if (!filling) Buttons(); };
            dismiss.Click += delegate { Dismiss(); };
            search.TextChanged += delegate { FillPackages(null); };
            onlyLocal.CheckedChanged += delegate { FillPackages(null); };
            packages.SelectedIndexChanged += delegate { Buttons(); };
            get.Click += delegate { GetPackage(); };
            drop.Click += delegate { DropPackage(); };
            update.Click += delegate { CheckUpdate(); };
            // Arrow keys walk through the list, so the choice counts when the field is left or Enter is pressed.
            tongue.DropDownClosed += delegate { ChangeTongue(); };
            tongue.Leave += delegate { ChangeTongue(); };
            tongue.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.Handled = true; ChangeTongue(); } };
            close.Click += delegate { Close(); };
            FormClosing += (s, e) =>
            {
                if (!busy) return;
                e.Cancel = true;
                if (downloading) cancel = true;
                Say(L.T(downloading ? "Отменяю скачивание." : "Подождите, действие ещё выполняется."));
            };
            var now = Core.Selected(catalog);
            FillChoice(now);
            FillReaders();
            FillPackages(now == null ? null : now.Package);
            status.Text = news ?? (now == null ? L.T("Скачайте пакет голосов, чтобы голос Google TTS появился в программах.") : Speaking(now));
            Shown += delegate
            {
                if (chosen) { chosen = false; tongue.Focus(); }
                if (news != null) Say(news); else LookForUpdate();
            };
        }

        Package Current { get { return packages.SelectedItem as Package; } }
        Voice Chosen { get { return voice.SelectedItem as Voice; } }
        static string LanguageName(string code) { return L.Language(code); }
        static string Speaking(Voice v) { return L.F("Сейчас Google TTS говорит голосом: {0}, {1}.", v.Name, LanguageName(v.Language)); }

        void FillChoice(Voice keep)
        {
            var before = language.SelectedItem as Language;
            string code = keep != null ? keep.Language : before != null ? before.Code : null;
            filling = true;
            language.Items.Clear();
            foreach (var l in catalog.Voices.Where(v => v.Package.OnDisk).Select(v => v.Language).Distinct()
                .Select(x => new Language { Code = x, Name = LanguageName(x) }).OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                language.Items.Add(l);
                if (l.Code == code) language.SelectedItem = l;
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
                if (keep != null && voice.Items.Contains(keep)) voice.SelectedItem = keep;
                else if (now != null && voice.Items.Contains(now)) voice.SelectedItem = now;
                else voice.SelectedIndex = 0;
            }
            filling = false;
            Buttons();
        }

        sealed class Reader
        {
            public string Code;
            public Voice Voice;
            public bool Main;
            public override string ToString() { return L.F(Main ? "{0}: {1}, {2}, основной голос" : "{0}: {1}, {2}", Alphabets.Name(Code), Voice.Name, LanguageName(Voice.Language)); }
        }

        void FillReaders()
        {
            var now = Core.Selected(catalog);
            var s = Core.ReadSwitching(catalog);
            var before = readers.SelectedItem as Reader;
            filling = true;
            auto.Checked = s.On;
            readers.Items.Clear();
            if (s.On && now != null)
                foreach (var r in s.Readers.OrderByDescending(r => r.Value == now))
                {
                    var item = new Reader { Code = r.Key, Voice = r.Value, Main = r.Value == now };
                    readers.Items.Add(item);
                    if (before != null && before.Code == r.Key) readers.SelectedItem = item;
                }
            if (readers.SelectedIndex < 0 && readers.Items.Count > 0) readers.SelectedIndex = 0;
            filling = false;
            Buttons();
        }

        void Toggle()
        {
            var now = Core.Selected(catalog);
            if (now == null) return;
            var s = Core.ReadSwitching(catalog);
            s.On = auto.Checked;
            s.SetMain(null, now);
            if (s.On && s.Readers.Count < 2) s.Fill(catalog);
            Store(now, s, !s.On ? L.T("Автопереключение выключено. Всё читает основной голос.")
                : s.Readers.Count > 1 ? L.F("Автопереключение включено. Голосов: {0}, они в списке «Кто что читает».", s.Readers.Count)
                : L.T("Автопереключение включено, но скачан только один алфавит. Скачайте пакет другого языка."));
        }

        void Store(Voice main, Switching s, string done)
        {
            try { Core.Save(main, s); }
            catch (Exception e) { done = L.F("Ошибка: {0}", e.Message); }
            FillReaders();
            Say(done);
        }

        void Assign()
        {
            var v = Chosen;
            var now = Core.Selected(catalog);
            string code = Alphabets.Of(v);
            if (code == "") { Say(L.T("Этот язык пишут разными буквами, автопереключение для него не работает.")); return; }
            if (v == now || code == Alphabets.Of(now)) { Say(L.F("{0}: это читает основной голос. Чтобы его сменить, нажмите «Говорить этим голосом».", Alphabets.Name(code))); return; }
            Run(voice, "", () =>
            {
                try { Core.Sample(v, "1", true); }
                catch (Exception e) { return L.F("Голос не говорит, ничего не изменено. {0}", e.Message); }
                var s = Core.ReadSwitching(catalog);
                s.Readers[code] = v;
                Core.Save(now, s);
                return L.F("{0}: теперь читает {1}.", Alphabets.Name(code), v.Name);
            }, FillReaders);
        }

        void Dismiss()
        {
            var r = (Reader)readers.SelectedItem;
            var s = Core.ReadSwitching(catalog);
            s.Readers.Remove(r.Code);
            readers.Focus();
            Store(Core.Selected(catalog), s, L.F("{0}: теперь это достаётся основному голосу.", Alphabets.Name(r.Code)));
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

        void Buttons()
        {
            update.Enabled = tongue.Enabled = !busy;
            use.Enabled = play.Enabled = !busy && Chosen != null;
            assign.Enabled = !busy && Chosen != null && auto.Checked;
            auto.Enabled = !busy && language.Items.Count > 0;
            readers.Enabled = auto.Checked;
            var r = readers.SelectedItem as Reader;
            dismiss.Enabled = !busy && r != null && !r.Main;
            get.Enabled = !busy && Current != null && !Current.OnDisk;
            drop.Enabled = !busy && Current != null && Current.OnDisk;
        }

        void Say(string text)
        {
            status.Text = text;
            // Screen readers speak this without moving the focus.
            status.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, text);
        }

        /// <summary>Does the work in the background. The text it returns is the result to announce.</summary>
        async void Run(Control focus, string started, Func<string> work, Action after = null)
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
            }, FillReaders);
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
                if (!Core.Elevate(exe, "--install")) return L.T("Отменено: права администратора не даны.");
                done = true;
                return "";
            }, () =>
            {
                if (!done) return;
                Process.Start(Path.Combine(Core.Installed, "GoogleSapi.exe"), "--updated " + Process.GetCurrentProcess().Id);
                Close();
            });
        }

        Action<int> Progress()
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
                return L.T("Пакет скачан и проверен. Выберите голос в начале окна.");
            }, () =>
            {
                // Offer the new voices at the top, the choice itself is left to the user.
                FillChoice(package.OnDisk ? package.Voices[0] : Chosen);
                var s = Core.ReadSwitching(catalog);
                var now = Core.Selected(catalog);
                string code = Alphabets.Of(package.Voices[0]);
                if (package.OnDisk && s.On && now != null && code != "" && !s.Readers.ContainsKey(code))
                {
                    s.Readers[code] = package.Voices[0];
                    Core.Save(now, s);
                }
                FillReaders();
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
                return L.F("Пакет удалён. {0}", left == null ? L.T("Голосов больше нет.") : Speaking(left));
            }, () => { FillChoice(Core.Selected(catalog)); FillReaders(); FillPackages(p); });
        }
    }
}
