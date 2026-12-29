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
    /// <summary>The tab where voice packages are found, downloaded, replaced by newer ones and deleted.</summary>
    sealed partial class Window
    {
        readonly TextBox search = new TextBox { Dock = DockStyle.Fill, MaxLength = 100 };
        readonly CheckBox onlyLocal = new CheckBox { Text = L.T("&Только скачанные"), AutoSize = true };
        readonly ListBox packages = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly Button get = Make(L.T("&Скачать пакет")), drop = Make(L.T("&Удалить пакет"));

        TabPage PackagesPage()
        {
            var grid = Table(2, 5, 4);
            grid.Controls.Add(Caption(L.T("П&оиск пакетов: язык или название, например ru или иврит")), 0, 0);
            grid.Controls.Add(search, 0, 1);
            grid.Controls.Add(onlyLocal, 0, 2);
            grid.Controls.Add(Caption(L.T("Пак&еты")), 0, 3);
            grid.Controls.Add(packages, 0, 4);
            grid.Controls.Add(Column(get, drop), 1, 4);
            search.TextChanged += delegate { FillPackages(null); };
            onlyLocal.CheckedChanged += delegate { FillPackages(null); };
            packages.SelectedIndexChanged += delegate { Buttons(); };
            get.Click += delegate { NeedEngine(() => { if (Current == null) return; if (Current.Newer != null) UpdateVoices(new List<Edition> { Current.Newer }, packages, null); else GetPackage(); }); };
            drop.Click += delegate { DropPackage(); };
            return Page(L.T("Загрузка голосов"), grid);
        }

        Package Current { get { return packages.SelectedItem as Package; } }

        void PackageButtons()
        {
            get.Text = L.T(Current != null && Current.Newer != null ? "&Скачать новую версию" : "&Скачать пакет");
            get.Enabled = !busy && Current != null && (!Current.OnDisk || Current.Newer != null);
            drop.Enabled = !busy && Current != null && Current.OnDisk;
        }

        static string Searchable(Package p)
        {
            return p.Name + " " + p.Id + " " + L.LanguageEverywhere(p.Language) + " " + string.Join(" ", p.Voices.Select(v => v.Name));
        }

        void FillPackages(string keep)
        {
            keep = keep ?? (Current == null ? null : Current.Id);
            string need = search.Text.Trim();
            packages.BeginUpdate();
            packages.Items.Clear();
            foreach (var p in catalog.Packages.Values.Where(p => p.Voices.Count > 0).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase))
                if ((!onlyLocal.Checked || p.OnDisk) && Searchable(p).IndexOf(need, StringComparison.CurrentCultureIgnoreCase) >= 0)
                {
                    packages.Items.Add(p);
                    if (p.Id == keep) packages.SelectedItem = p;
                }
            if (packages.SelectedIndex < 0 && packages.Items.Count > 0) packages.SelectedIndex = 0;
            packages.EndUpdate();
            Buttons();
        }

        /// <summary>The voices in use must survive: a screen reader may be speaking with one of them.</summary>
        List<string> InUse()
        {
            var s = Core.ReadSwitching(catalog);
            return new[] { Core.Selected(catalog), s.Signs }.Concat(s.Reading).Where(v => v != null).Select(v => v.Id).ToList();
        }

        /// <summary>Of each group downloads the first edition that really speaks, then installs all of them with one question from Windows. Returns the installed ones. In the background.</summary>
        List<Edition> Install(IEnumerable<IEnumerable<Edition>> groups, List<string> needed)
        {
            downloading = true;
            if (Directory.Exists(Core.Staging)) Directory.Delete(Core.Staging, true);
            var ready = new List<Edition>();
            foreach (var group in groups)
            {
                string folder = Path.Combine(Core.Staging, "try");
                var e = Online.Prepare(folder, group, needed, x => { if (x.Bytes > 0) BeginInvoke((Action)(() => Say(L.F("Скачиваю {0:0.#} МБ. Escape отменяет.", x.Bytes / 1048576.0)))); }, Progress());
                if (cancel) throw new OperationCanceledException();
                if (e == null) continue;
                foreach (string file in Directory.GetFiles(folder, "*.zvoice")) File.Move(file, Path.Combine(Core.Staging, Path.GetFileName(file)));
                ready.Add(e);
            }
            downloading = false;
            if (ready.Count > 0)
            {
                BeginInvoke((Action)(() => Say(L.T("Скачано и проверено, устанавливаю."))));
                if (!Core.Elevate(Application.ExecutablePath, "--add", Core.Staging, Online.Describe(Core.Staging, ready.SelectMany(e => e.Files)))) throw new IOException(L.T("нет прав администратора, ничего не изменено"));
            }
            try { Directory.Delete(Core.Staging, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return ready;
        }

        void GetPackage()
        {
            var package = Current;
            var needed = InUse();
            var own = catalog;
            Run(packages, L.T("Ищу на сервере последнюю версию."), () =>
            {
                if (Install(new[] { Online.ForDownload(own, package) }, needed).Count == 0) return L.T("Этот голос не работает с нашим движком, ничего не изменено.");
                return L.T("Пакет скачан и проверен. Голос можно выбрать на вкладке «Голос».");
            }, () =>
            {
                Package now;
                if (!catalog.Packages.TryGetValue(package.Id, out now) || !now.OnDisk) { FillPackages(package.Id); return; }
                var s = Core.ReadSwitching(catalog);
                var main = Core.Selected(catalog);
                string code = Alphabets.Of(now.Voices[0]);
                if (s.On && main != null && code != "" && !s.Readers.ContainsKey(code))
                {
                    s.Readers[code] = now.Voices[0];
                    Core.Save(main, s);
                }
                FillPackages(package.Id);
                // Offer the new voice, the choice itself is left to the user.
                FillChoice(now.Voices[0]);
            });
        }

        /// <summary>Replaces downloaded packages by newer ones.</summary>
        void UpdateVoices(List<Edition> editions, Control focus, Action then)
        {
            var needed = InUse();
            var own = catalog;
            int before = own.Voices.Count(v => v.Package.OnDisk);
            var failed = new List<string>();
            Run(focus, L.F("Скачиваю {0:0.#} МБ. Escape отменяет.", editions.Sum(e => e.Bytes) / 1048576.0), () =>
            {
                var done = Install(editions.Select(e => Online.From(own, e)), needed);
                failed.AddRange(editions.Where(e => !done.Any(d => d.Files[0].Id == e.Files[0].Id)).Select(e => e.Title));
                int more = Core.Load(Core.Installed).Voices.Count(v => v.Package.OnDisk) - before;
                string text = failed.Count == editions.Count ? "" : L.T("Голоса обновлены. Программы заговорят ими через несколько секунд.");
                if (more > 0) text += " " + L.F("Добавилось голосов: {0}.", more);
                if (failed.Count > 0) text += " " + L.F("Новая версия не работает с нашим движком, оставлена прежняя: {0}.", string.Join("; ", failed));
                return text.Trim();
            }, () =>
            {
                foreach (var e in editions) foreach (var p in e.Files) if (catalog.Packages.ContainsKey(p.Id)) catalog.Packages[p.Id].Newer = null;
                FillPackages(null);
                FillChoice(Same(Chosen));
                if (then != null) then();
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
                var left = Core.Selected(Core.Load(Core.Installed));
                return L.F("Пакет удалён. {0}", left == null ? L.T("Голосов больше нет.") : Speaking(left));
            }, () => { FillPackages(p.Id); FillChoice(Same(Chosen)); });
        }
    }
}
