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

    sealed class Window : Form
    {
        readonly Catalog catalog;
        readonly TextBox search = new TextBox { Dock = DockStyle.Fill, MaxLength = 100 };
        readonly CheckBox onlyLocal = new CheckBox { Text = "&Только скачанные", AutoSize = true };
        readonly ListBox packages = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly ListBox voices = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly Button get = Make("&Скачать пакет"), drop = Make("&Удалить пакет");
        readonly Button play = Make("&Прослушать голос"), add = Make("&Добавить голос"), remove = Make("У&брать голос"), close = Make("&Закрыть");
        // A single-line field on purpose: Tab always leaves it, and it can be read again at any time.
        readonly TextBox status = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, AccessibleName = "Состояние" };
        bool busy;
        volatile bool downloading, cancel;

        static Button Make(string text) { return new Button { Text = text, AutoSize = true, MinimumSize = new Size(170, 34), Margin = new Padding(3, 3, 3, 6) }; }
        static FlowLayoutPanel Column(params Control[] buttons)
        {
            var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
            panel.Controls.AddRange(buttons);
            return panel;
        }

        public Window(Catalog c)
        {
            catalog = c;
            Text = Core.Title;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;
            ClientSize = new Size(820, 600);
            MinimumSize = new Size(640, 520);
            StartPosition = FormStartPosition.CenterScreen;

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 8, Padding = new Padding(10) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 8; i++) grid.RowStyles.Add(i == 4 || i == 6 ? new RowStyle(SizeType.Percent, 50) : new RowStyle(SizeType.AutoSize));
            // Order of creation is the order of Tab, and a label names the field after it.
            grid.Controls.Add(new Label { Text = "П&оиск: язык или название, например ru или иврит", AutoSize = true }, 0, 0);
            grid.Controls.Add(search, 0, 1);
            grid.Controls.Add(onlyLocal, 0, 2);
            grid.Controls.Add(new Label { Text = "Пак&еты", AutoSize = true }, 0, 3);
            grid.Controls.Add(packages, 0, 4);
            grid.Controls.Add(Column(get, drop), 1, 4);
            grid.Controls.Add(new Label { Text = "&Голоса в пакете", AutoSize = true }, 0, 5);
            grid.Controls.Add(voices, 0, 6);
            grid.Controls.Add(Column(play, add, remove, close), 1, 6);
            grid.Controls.Add(status, 0, 7);
            grid.SetColumnSpan(status, 2);
            Controls.Add(grid);
            CancelButton = close;

            search.TextChanged += delegate { Fill(null, null); };
            onlyLocal.CheckedChanged += delegate { Fill(null, null); };
            packages.SelectedIndexChanged += delegate { FillVoices(null); };
            voices.SelectedIndexChanged += delegate { Buttons(); };
            get.Click += delegate { Add(Current, Current.Id, packages); };
            drop.Click += delegate { DropPackage(); };
            play.Click += delegate { PlayVoice(); };
            add.Click += delegate { Add(Current, CurrentVoice.Id, voices); };
            remove.Click += delegate { RemoveVoice(); };
            close.Click += delegate { Close(); };
            FormClosing += (s, e) =>
            {
                if (!busy) return;
                e.Cancel = true;
                if (downloading) cancel = true;
                Say(downloading ? "Отменяю скачивание." : "Подождите, действие ещё выполняется.");
            };
            string own = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            var all = Listed().ToList();
            Fill(all.FirstOrDefault(p => p.Added > 0) ?? all.FirstOrDefault(p => p.OnDisk) ?? all.FirstOrDefault(p => p.Language.StartsWith(own + "-")), null);
            status.Text = "Выберите пакет и нажмите «Скачать пакет». Все его голоса появятся в SAPI 5.";
        }

        Package Current { get { return packages.SelectedItem as Package; } }
        Voice CurrentVoice { get { return voices.SelectedItem as Voice; } }

        IEnumerable<Package> Listed()
        {
            return catalog.Packages.Values.Where(p => p.Voices.Count > 0).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase);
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

        void Fill(Package keep, Voice keepVoice)
        {
            keep = keep ?? Current;
            string need = search.Text.Trim();
            packages.BeginUpdate();
            packages.Items.Clear();
            foreach (var p in Listed())
                if ((!onlyLocal.Checked || p.OnDisk || p.Added > 0) && Searchable(p).IndexOf(need, StringComparison.CurrentCultureIgnoreCase) >= 0) packages.Items.Add(p);
            if (keep != null && packages.Items.Contains(keep)) packages.SelectedItem = keep;
            else if (packages.Items.Count > 0) packages.SelectedIndex = 0;
            packages.EndUpdate();
            FillVoices(keepVoice);
        }

        void FillVoices(Voice keep)
        {
            voices.BeginUpdate();
            voices.Items.Clear();
            if (Current != null)
            {
                foreach (var v in Current.Voices) voices.Items.Add(v);
                if (keep != null && voices.Items.Contains(keep)) voices.SelectedItem = keep;
                else voices.SelectedIndex = 0;
            }
            voices.EndUpdate();
            Buttons();
        }

        void Buttons()
        {
            var p = Current;
            var v = CurrentVoice;
            get.Enabled = !busy && p != null && p.Added < p.Voices.Count;
            drop.Enabled = !busy && p != null && (p.OnDisk || p.Added > 0);
            add.Enabled = !busy && v != null && !v.Added;
            play.Enabled = remove.Enabled = !busy && v != null && v.Added;
        }

        void Say(string text)
        {
            status.Text = text;
            // Screen readers speak this without moving the focus.
            status.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, text);
        }

        async void Run(Control focus, string started, Func<string> work)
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
            if (started != "")
            {
                Core.Refresh(catalog);
                Fill(Current, CurrentVoice);
            }
            Buttons();
            Say(result);
        }

        void Add(Package package, string id, Control focus)
        {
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
            Run(focus, started, () =>
            {
                downloading = bytes > 0;
                Core.Fetch(catalog, package, progress);
                downloading = false;
                if (cancel) throw new OperationCanceledException();
                if (!Core.Elevate(Application.ExecutablePath, "--add", id, Core.Staging)) return "Отменено: права администратора не даны.";
                try { Directory.Delete(Core.Staging, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                string problem = Core.Check(catalog.Select(id)[0]);
                if (problem != null) return "Голос добавлен, но не говорит: " + problem;
                return "Готово, голос проверен. Голоса появятся в других программах после их перезапуска.";
            });
        }

        const string Warning = "\n\nЕсли такой голос выбран в NVDA или другой программе, сначала переключитесь на другой.";
        bool Sure(string question)
        {
            return MessageBox.Show(this, question + Warning, Core.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        void DropPackage()
        {
            var p = Current;
            string question = "Удалить пакет «" + p.Name + "» с диска вместе со всеми его голосами?";
            var also = catalog.WithDependents(p).Where(x => x != p && (x.OnDisk || x.Added > 0)).Select(x => "«" + x.Name + "»").ToList();
            if (also.Count > 0) question += "\n\nВместе с ним удалится " + string.Join(", ", also) + ": без этого пакета он не работает.";
            if (Sure(question)) Run(packages, "Удаляю пакет.", () => Removed(p.Id, "Пакет удалён."));
        }

        void RemoveVoice()
        {
            var v = CurrentVoice;
            if (Sure("Убрать голос «" + v.Name + "»?")) Run(voices, "Убираю голос.", () => Removed(v.Id, "Голос убран."));
        }

        static string Removed(string id, string done)
        {
            return Core.Elevate(Application.ExecutablePath, "--remove", id) ? done : "Отменено: права администратора не даны.";
        }

        void PlayVoice()
        {
            var v = CurrentVoice;
            string text = v.Language.StartsWith("ru") ? "Здравствуйте! Так звучит этот голос." : v.Language.StartsWith("he") ? "שלום! כך נשמע הקול הזה."
                : v.Language.StartsWith("en") ? "Hello! This is how the voice sounds." : v.Name;
            Run(voices, "", () =>
            {
                dynamic token = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpObjectToken"));
                token.SetId(Core.TokenId(v), "", false);
                dynamic voice = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice"));
                voice.Voice = token;
                voice.Speak(text, 0);
                return "Образец проигран.";
            });
        }
    }
}
