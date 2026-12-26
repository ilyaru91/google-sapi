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

[assembly: AssemblyTitle("Голоса Google для SAPI 5")]
[assembly: AssemblyVersion("1.0.0.0")]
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
                if (args.Length == 0) { RunWindow(); return 0; }
                switch (args[0])
                {
                    case "--install": Core.Install(); return 0;
                    case "--add": Core.Add(args[1], args[2]); return 0;
                    case "--remove": Core.Remove(args[1]); return 0;
                    case "--uninstall":
                        // Windows Settings starts us without administrator rights.
                        if (MessageBox.Show("Удалить программу и все её голоса?\n\nЕсли голос Google выбран в NVDA или другой программе, сначала переключитесь на другой.",
                            Core.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return 0;
                        if (!Core.Elevate(Application.ExecutablePath, "--uninstall-now")) return 0;
                        MessageBox.Show("Программа удалена. Остатки файлов исчезнут после перезагрузки.", Core.Title);
                        return 0;
                    case "--uninstall-now": Core.Uninstall(); return 0;
                    default: return 2;
                }
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, Core.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        static void RunWindow()
        {
            if (!Core.RunsInstalled)
            {
                string question = Core.IsInstalled
                    ? "Программа уже установлена. Обновить её файлы из этой папки?\n\nДобавленные голоса сохранятся."
                    : "Установить голоса Google для SAPI 5?\n\nWindows попросит права администратора. Ваши текущие голоса и настройки не изменятся.";
                if (MessageBox.Show(question, Core.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                if (!Core.Elevate(Application.ExecutablePath, "--install")) return;
                Process.Start(Path.Combine(Core.Installed, "GoogleSapi.exe"));
                return;
            }
            bool first;
            using (new Mutex(true, @"Local\GoogleSapiManager", out first))
            {
                if (!first) { MessageBox.Show("Окно уже открыто.", Core.Title); return; }
                Application.Run(new Window(Core.Load(Core.Installed)));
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
        readonly CheckBox auto = new CheckBox { Text = "&Автоматически переключать языки", AutoSize = true };
        readonly ListBox readers = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly Button assign = Make("Поставить &в автопереключение"), dismiss = Make("У&брать из автопереключения");
        readonly TextBox search = new TextBox { Dock = DockStyle.Fill, MaxLength = 100 };
        readonly CheckBox onlyLocal = new CheckBox { Text = "&Только скачанные", AutoSize = true };
        readonly ListBox packages = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly Button use = Make("Говорить &этим голосом"), play = Make("&Прослушать");
        readonly Button get = Make("&Скачать пакет"), drop = Make("&Удалить пакет"), close = Make("&Закрыть");
        // A single-line field on purpose: Tab always leaves it, and it can be read again at any time.
        readonly TextBox status = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, AccessibleName = "Состояние" };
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

        public Window(Catalog c)
        {
            catalog = c;
            Text = Core.Title;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;
            ClientSize = new Size(860, 690);
            MinimumSize = new Size(680, 640);
            StartPosition = FormStartPosition.CenterScreen;

            // Order of creation is the order of Tab, and a label names the field after it.
            var choice = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, AutoSize = true, Margin = new Padding(0) };
            choice.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            choice.Controls.Add(Caption("&Язык"), 0, 0);
            choice.Controls.Add(language, 0, 1);
            choice.Controls.Add(Caption("&Голос"), 0, 2);
            choice.Controls.Add(voice, 0, 3);

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 10, Padding = new Padding(10) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 10; i++) grid.RowStyles.Add(i == 8 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(choice, 0, 0);
            grid.Controls.Add(Column(use, play, assign), 1, 0);
            grid.Controls.Add(auto, 0, 1);
            grid.Controls.Add(Caption("&Кто что читает"), 0, 2);
            grid.Controls.Add(readers, 0, 3);
            grid.Controls.Add(Column(dismiss), 1, 3);
            grid.Controls.Add(Caption("П&оиск пакетов: язык или название, например ru или иврит"), 0, 4);
            grid.Controls.Add(search, 0, 5);
            grid.Controls.Add(onlyLocal, 0, 6);
            grid.Controls.Add(Caption("Пак&еты"), 0, 7);
            grid.Controls.Add(packages, 0, 8);
            grid.Controls.Add(Column(get, drop, close), 1, 8);
            grid.Controls.Add(status, 0, 9);
            grid.SetColumnSpan(status, 2);
            readers.MinimumSize = new Size(0, 80);
            Controls.Add(grid);
            CancelButton = close;

            language.SelectedIndexChanged += delegate { if (!filling) FillVoices(null); };
            voice.SelectedIndexChanged += delegate { if (!filling) Buttons(); };
            use.Click += delegate { UseVoice(); };
            play.Click += delegate { var v = Chosen; Run(voice, "", () => { Core.Sample(v, Phrase(v), false); return "Образец проигран."; }); };
            assign.Click += delegate { Assign(); };
            auto.CheckedChanged += delegate { if (!filling) Toggle(); };
            readers.SelectedIndexChanged += delegate { if (!filling) Buttons(); };
            dismiss.Click += delegate { Dismiss(); };
            search.TextChanged += delegate { FillPackages(null); };
            onlyLocal.CheckedChanged += delegate { FillPackages(null); };
            packages.SelectedIndexChanged += delegate { Buttons(); };
            get.Click += delegate { GetPackage(); };
            drop.Click += delegate { DropPackage(); };
            close.Click += delegate { Close(); };
            FormClosing += (s, e) =>
            {
                if (!busy) return;
                e.Cancel = true;
                if (downloading) cancel = true;
                Say(downloading ? "Отменяю скачивание." : "Подождите, действие ещё выполняется.");
            };
            var now = Core.Selected(catalog);
            FillChoice(now);
            FillReaders();
            FillPackages(now == null ? null : now.Package);
            status.Text = now == null ? "Скачайте пакет голосов, чтобы голос Google TTS появился в программах." : Speaking(now);
        }

        Package Current { get { return packages.SelectedItem as Package; } }
        Voice Chosen { get { return voice.SelectedItem as Voice; } }
        static string LanguageName(string code) { return new System.Globalization.CultureInfo(code).DisplayName; }
        static string Speaking(Voice v) { return "Сейчас Google TTS говорит голосом: " + v.Name + ", " + LanguageName(v.Language) + "."; }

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
            public override string ToString() { return Alphabets.Name(Code) + ": " + Voice.Name + ", " + LanguageName(Voice.Language) + (Main ? ", основной голос" : ""); }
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
            Store(now, s, !s.On ? "Автопереключение выключено. Всё читает основной голос."
                : s.Readers.Count > 1 ? "Автопереключение включено. Голосов: " + s.Readers.Count + ", они в списке «Кто что читает»."
                : "Автопереключение включено, но скачан только один алфавит. Скачайте пакет другого языка.");
        }

        void Store(Voice main, Switching s, string done)
        {
            try { Core.Save(main, s); }
            catch (Exception e) { done = "Ошибка: " + e.Message; }
            FillReaders();
            Say(done);
        }

        void Assign()
        {
            var v = Chosen;
            var now = Core.Selected(catalog);
            string code = Alphabets.Of(v);
            if (code == "") { Say("Этот язык пишут разными буквами, автопереключение для него не работает."); return; }
            if (v == now || code == Alphabets.Of(now)) { Say(Alphabets.Name(code) + ": это читает основной голос. Чтобы его сменить, нажмите «Говорить этим голосом»."); return; }
            Run(voice, "", () =>
            {
                try { Core.Sample(v, "1", true); }
                catch (Exception e) { return "Голос не говорит, ничего не изменено. " + e.Message; }
                var s = Core.ReadSwitching(catalog);
                s.Readers[code] = v;
                Core.Save(now, s);
                return Alphabets.Name(code) + ": теперь читает " + v.Name + ".";
            }, FillReaders);
        }

        void Dismiss()
        {
            var r = (Reader)readers.SelectedItem;
            var s = Core.ReadSwitching(catalog);
            s.Readers.Remove(r.Code);
            readers.Focus();
            Store(Core.Selected(catalog), s, Alphabets.Name(r.Code) + ": теперь это достаётся основному голосу.");
        }

        static string Searchable(Package p)
        {
            var c = new System.Globalization.CultureInfo(p.Language);
            string text = p.Name + " " + p.Id + " " + c.EnglishName + " " + c.NativeName + " " + string.Join(" ", p.Voices.Select(v => v.Name));
            // Windows shows language names in its own language; these two help everyone.
            if (p.Language == "he-IL") text += " иврит";
            if (p.Language == "ru-RU") text += " русский";
            return text;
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
            catch (OperationCanceledException) { result = "Скачивание отменено."; }
            catch (Exception e) { result = "Ошибка: " + e.Message; }
            busy = downloading = false;
            if (after != null) { Core.Refresh(catalog); after(); }
            Buttons();
            Say(result);
        }

        void UseVoice()
        {
            var v = Chosen;
            Run(voice, "", () =>
            {
                // Make sure it can speak before a screen reader is handed over to it.
                try { Core.Sample(v, "1", true); }
                catch (Exception e) { return "Голос не говорит, оставлен прежний. " + e.Message; }
                Core.Select(catalog, v);
                return Speaking(v);
            }, FillReaders);
        }

        static string Phrase(Voice v)
        {
            return v.Language.StartsWith("ru") ? "Здравствуйте! Так звучит этот голос." : v.Language.StartsWith("he") ? "שלום! כך נשמע הקול הזה."
                : v.Language.StartsWith("en") ? "Hello! This is how the voice sounds." : v.Name;
        }

        void GetPackage()
        {
            var package = Current;
            long bytes = Core.BytesToDownload(catalog, package);
            int spoken = 0;
            Action<int> progress = percent =>
            {
                if (cancel) throw new OperationCanceledException();
                if (percent / 25 == spoken) return;
                spoken = percent / 25;
                BeginInvoke((Action)(() => { if (!cancel) Say("Скачано " + percent + "%"); }));
            };
            string started = bytes > 0 ? string.Format("Скачиваю {0:0.#} МБ. Escape отменяет.", bytes / 1048576.0) : "Файлы уже есть на диске, добавляю.";
            Run(packages, started, () =>
            {
                downloading = bytes > 0;
                Core.Fetch(catalog, package, progress);
                downloading = false;
                if (cancel) throw new OperationCanceledException();
                if (!Core.Elevate(Application.ExecutablePath, "--add", package.Id, Core.Staging)) return "Отменено: права администратора не даны.";
                try { Directory.Delete(Core.Staging, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                try { Core.Sample(package.Voices[0], "1", true); }
                catch (Exception e) { return "Пакет скачан, но голос не говорит: " + e.Message; }
                return "Пакет скачан и проверен. Выберите голос в начале окна.";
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
            string question = "Удалить пакет «" + p.Name + "» с диска вместе со всеми его голосами?";
            var also = gone.Where(x => x != p).Select(x => "«" + x.Name + "»").ToList();
            if (also.Count > 0) question += "\n\nВместе с ним удалится " + string.Join(", ", also) + ": без этого пакета он не работает.";
            var now = Core.Selected(catalog);
            if (catalog.Voices.All(v => !v.Package.OnDisk || gone.Contains(v.Package)))
                question += "\n\nЭто последние голоса. Google TTS исчезнет из всех программ. Если он выбран в NVDA, сначала переключитесь на другой синтезатор.";
            else if (now != null && gone.Contains(now.Package))
                question += "\n\nСейчас Google TTS говорит голосом из этого пакета. Он перейдёт на другой скачанный голос.";
            if (MessageBox.Show(this, question, Core.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Run(packages, "Удаляю пакет.", () =>
            {
                if (!Core.Elevate(Application.ExecutablePath, "--remove", p.Id)) return "Отменено: права администратора не даны.";
                var left = Core.Selected(catalog);
                return "Пакет удалён. " + (left == null ? "Голосов больше нет." : Speaking(left));
            }, () => { FillChoice(Core.Selected(catalog)); FillReaders(); FillPackages(p); });
        }
    }
}
