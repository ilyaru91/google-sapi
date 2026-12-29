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
    /// <summary>The tab with updates and the language of the interface.</summary>
    sealed partial class Window
    {
        readonly Label versions = Caption(VersionLine());
        readonly CheckBox background = new CheckBox { Text = L.T("&Каждый день проверять обновления и новые голоса"), AutoSize = true, Checked = Background.On };
        readonly Button check = Make(L.T("Проверить об&новления"));
        readonly Button info = Make(L.T("Инфор&мация о версиях"));
        readonly ComboBox tongue = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };

        TabPage UpdatesPage()
        {
            var bottom = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
            bottom.Controls.Add(Caption(L.T("Язык &интерфейса (Interface language)")));
            bottom.Controls.Add(tongue);
            tongue.Items.AddRange(L.Names);
            tongue.SelectedIndex = Array.IndexOf(L.Codes, L.Current);
            var grid = Table(1, 6, 5);
            grid.Controls.Add(versions, 0, 0);
            grid.Controls.Add(check, 0, 1);
            grid.Controls.Add(info, 0, 2);
            grid.Controls.Add(background, 0, 3);
            grid.Controls.Add(bottom, 0, 4);
            info.Click += delegate { using (var d = new InfoDialog(Versions())) d.ShowDialog(this); };
            check.Click += delegate { CheckUpdates(); };
            background.CheckedChanged += delegate { Background.On = background.Checked; };
            // Arrow keys walk through the list, so the choice counts when the field is left or Enter is pressed.
            tongue.DropDownClosed += delegate { ChangeTongue(); };
            tongue.Leave += delegate { ChangeTongue(); };
            tongue.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.Handled = true; ChangeTongue(); } };
            return Page(L.T("Обновления и язык"), grid);
        }

        void ChangeTongue()
        {
            string code = L.Codes[tongue.SelectedIndex];
            if (busy || code == L.Current) return;
            L.Choose(code);
            Reopen = chosen = true;
            Close();
        }

        /// <summary>Quietly, when the window opens. Says something only if there is news.</summary>
        async void LookForNews()
        {
            News news;
            try { news = await Task.Run(() => News.Check(Core.Load(Core.Installed))); }
            catch (Exception) { return; }
            if (IsDisposed || busy) return;
            Show(news);
            if (!news.Empty) Say(news.Text + " " + L.T("Скачать можно на вкладке «Обновления и язык»."));
        }

        /// <summary>One line for each thing that has a version.</summary>
        string Versions()
        {
            var lines = new List<string> { L.F("Программа: {0}", Updater.Short(Updater.Mine)), L.F("Речевой движок: {0}", EngineVersion()) };
            var local = catalog.Packages.Values.Where(p => p.OnDisk).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            lines.Add(local.Count == 0 ? L.T("Скачанных голосов нет.") : L.F("Скачанные пакеты голосов: {0}", local.Count));
            foreach (var p in local)
                lines.Add(p.Newer == null ? L.F("{0}: версия {1}", p.Name, p.Revision) : L.F("{0}: версия {1}, есть новая {2}", p.Name, p.Revision, p.Newer.Revision));
            return string.Join(Environment.NewLine, lines);
        }

        /// <summary>Marks what has been found in the list of packages.</summary>
        void Show(News news)
        {
            catalog.Include(Online.SavedList());
            foreach (var p in catalog.Packages.Values) p.Newer = null;
            foreach (var e in news.Voices) foreach (var p in e.Files) if (catalog.Packages.ContainsKey(p.Id)) catalog.Packages[p.Id].Newer = e;
            FillPackages(null);
        }

        void CheckUpdates()
        {
            News news = null;
            Run(check, L.T("Проверяю обновления."), () =>
            {
                news = News.Check(Core.Load(Core.Installed));
                if (news.Empty && news.Problem != null) throw news.Problem;
                return news.Empty ? L.F("У вас последняя версия программы: {0}. Новых версий движка и голосов нет, новых голосов тоже.", Updater.Short(Updater.Mine))
                    : news.Text + (news.Problem == null ? "" : " " + L.F("Проверено не всё: {0}", news.Problem.Message));
            }, () => { if (news != null) { Show(news); if (!news.Empty) BeginInvoke((Action)(() => Offer(news))); } });
        }

        /// <summary>One question at a time: the program, the engine, then its voices, then new ones.</summary>
        void Offer(News news)
        {
            if (news.Program != null)
            {
                var r = news.Program;
                news.Program = null;
                if (L.Ask(this, L.F("Доступна версия {0}, у вас {1}. Скачать {2:0.#} МБ и обновить?\n\nГолоса и настройки сохранятся. Windows попросит права администратора.",
                    Updater.Short(r.Version), Updater.Short(Updater.Mine), r.Size / 1048576.0), false)) { UpdateProgram(r); return; }
                Say(L.T("Обновление отложено."));
            }
            if (news.Engine != null)
            {
                var e = news.Engine;
                news.Engine = null;
                if (L.Ask(this, L.F("Вышел новый речевой движок {0}, у вас {1}. Скачать {2:0.#} МБ и попробовать?\n\nПрограмма проверит на нём все скачанные голоса. Если хоть один не заговорит или станет медленнее, останется прежний движок.",
                    e.Version, SpeechEngine.Current, e.Size / 1048576.0), false)) { UpdateEngine(e, news); return; }
                Say(L.T("Обновление отложено."));
            }
            if (news.Voices.Count > 0)
            {
                var list = news.Voices;
                news.Voices = new List<Edition>();
                if (L.Ask(this, L.F("Вышли новые версии скачанных голосов: {0}. Скачать {1:0.#} МБ и обновить?\n\nКаждый голос сначала проверяется. Если новая версия не заговорит, останется прежняя.",
                    string.Join("; ", list.Select(v => v.Title)), list.Sum(v => v.Bytes) / 1048576.0), false)) { UpdateVoices(list, check, () => BeginInvoke((Action)(() => Offer(news)))); return; }
                Say(L.T("Обновление отложено."));
            }
            if (news.Fresh.Count > 0 && L.Ask(this, L.F("Для ваших языков появились новые голоса: {0}. Открыть их на вкладке «Загрузка голосов»?", string.Join("; ", news.Fresh.Select(p => p.Name))), false))
            {
                tabs.SelectedTab = packagesPage;
                search.Text = "";
                onlyLocal.Checked = false;
                FillPackages(news.Fresh[0].Id);
                packages.Focus();
            }
        }

        static string EngineVersion() { var v = SpeechEngine.Current; return v == null ? L.T("не скачан") : v.ToString(); }
        static string VersionLine() { return L.F("Версия программы: {0}, движка: {1}", Updater.Short(Updater.Mine), EngineVersion()); }

        /// <summary>The engine is not part of the program: without one, offers to download it, and goes on when it is there.</summary>
        void NeedEngine(Action then)
        {
            if (SpeechEngine.Current != null) { if (then != null) then(); return; }
            if (busy) return;
            if (!L.Ask(this, L.F("Программе нужен речевой движок Google, без него голоса не говорят. Он не входит в программу и скачивается один раз с сервера Google. Скачать {0:0.#} МБ?\n\nWindows попросит права администратора.",
                SpeechEngine.Tested.Size / 1048576.0), false)) { Say(L.T("Движок не скачан. Программа предложит его снова, когда вы будете скачивать голос.")); return; }
            var progress = Progress();
            bool done = false;
            Run(packages, L.F("Скачиваю {0:0.#} МБ. Escape отменяет.", SpeechEngine.Tested.Size / 1048576.0), () =>
            {
                downloading = true;
                var e = SpeechEngine.First(progress);
                downloading = false;
                if (cancel) throw new OperationCanceledException();
                BeginInvoke((Action)(() => Say(L.T("Скачано, устанавливаю."))));
                if (!Core.Elevate(Application.ExecutablePath, "--engine", e.File, e.Sha256)) return L.T("Отменено: права администратора не даны.");
                done = true;
                return catalog.Voices.Any(v => v.Package.OnDisk) ? L.T("Движок установлен.") : L.T("Движок установлен. Теперь выберите пакет и скачайте голос.");
            }, () =>
            {
                SpeechEngine.Clean();
                FillPackages(null);
                if (!done) return;
                if (then != null) BeginInvoke(then); else search.Focus();
            });
        }

        void UpdateEngine(SpeechEngine e, News rest)
        {
            var progress = Progress();
            bool done = false, over = false;
            Run(check, L.F("Скачиваю {0:0.#} МБ. Escape отменяет.", e.Size / 1048576.0), () =>
            {
                downloading = true;
                e.Fetch(progress);
                BeginInvoke((Action)(() => { if (!cancel) Say(L.T("Скачано. Проверяю на новом движке все ваши голоса. Escape отменяет.")); }));
                bool fits = e.Try(() => progress(100));
                downloading = false;
                if (cancel) throw new OperationCanceledException();
                over = true;
                if (!fits) return L.T("Новый движок не подходит к вашим голосам, оставлен прежний.");
                BeginInvoke((Action)(() => Say(L.T("Скачано и проверено, устанавливаю."))));
                if (!Core.Elevate(Application.ExecutablePath, "--engine", e.File, e.Sha256)) return L.T("Отменено: права администратора не даны.");
                done = true;
                return L.F("Движок обновлён до версии {0}. Программы перейдут на него через несколько секунд.", e.Version);
            }, () =>
            {
                SpeechEngine.Clean();
                // Voices that did not work with the old engine may work with this one.
                if (done) BeginInvoke((Action)CheckUpdates); else if (over) BeginInvoke((Action)(() => Offer(rest)));
            });
        }

        void UpdateProgram(Release r)
        {
            var progress = Progress();
            bool done = false;
            Run(check, L.F("Скачиваю {0:0.#} МБ. Escape отменяет.", r.Size / 1048576.0), () =>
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

    /// <summary>Text to read line by line with the arrow keys and to copy.</summary>
    sealed class InfoDialog : Form
    {
        public InfoDialog(string text)
        {
            Text = L.T("Информация о версиях");
            if (L.RightToLeft) { RightToLeft = RightToLeft.Yes; RightToLeftLayout = true; }
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;
            ClientSize = new Size(560, 320);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = MinimizeBox = MaximizeBox = false;
            var box = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, WordWrap = false, ScrollBars = ScrollBars.Both, Text = text, AccessibleName = Text };
            var close = Window.Make(L.T("&Закрыть"));
            close.DialogResult = DialogResult.Cancel;
            var grid = Window.Table(1, 2, 0);
            grid.Controls.Add(box, 0, 0);
            grid.Controls.Add(close, 0, 1);
            Controls.Add(grid);
            CancelButton = close;
            // Otherwise the whole text is selected at the start.
            Shown += delegate { box.Select(0, 0); };
        }
    }
}
