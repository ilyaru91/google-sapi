using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.Automation;

namespace GoogleSapi.Manager
{
    /// <summary>The window: tabs, and below them the status line, which is the same for all of them.</summary>
    sealed partial class Window : Form
    {
        Catalog catalog;
        readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        readonly Button close = Make(L.T("&Закрыть"));
        // A single-line field on purpose: Tab always leaves it, and it can be read again at any time.
        readonly TextBox status = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, AccessibleName = L.T("Состояние") };
        bool busy;
        volatile bool downloading, cancel;
        readonly TabPage voicePage, packagesPage, dictionaryPage, updatesPage;
        public bool Reopen;               // the user chose another interface language
        static bool chosen;               // return to that choice in the new window

        public Window(Catalog c, string news, bool updates)
        {
            catalog = c;
            catalog.Include(Online.SavedList());
            Text = Core.Title;
            if (L.RightToLeft) { RightToLeft = RightToLeft.Yes; RightToLeftLayout = tabs.RightToLeftLayout = true; }
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;
            ClientSize = new Size(880, Math.Min(500, Screen.PrimaryScreen.WorkingArea.Height - 60));
            MinimumSize = new Size(720, 480);
            StartPosition = FormStartPosition.CenterScreen;

            tabs.TabPages.AddRange(new[] { voicePage = VoicePage(), packagesPage = PackagesPage(), dictionaryPage = DictionaryPage(), updatesPage = UpdatesPage() });
            var grid = Table(2, 2, 0);
            grid.Controls.Add(tabs, 0, 0);
            grid.SetColumnSpan(tabs, 2);
            grid.Controls.Add(status, 0, 1);
            grid.Controls.Add(close, 1, 1);
            status.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(grid);

            CancelButton = close;
            close.Click += delegate { Close(); };
            FormClosing += (s, e) =>
            {
                if (!busy) return;
                e.Cancel = true;
                if (downloading) cancel = true;
                Say(L.T(downloading ? "Отменяю скачивание." : "Подождите, действие ещё выполняется."));
            };
            FillChoice(Core.Selected(catalog));
            var now = Core.Selected(catalog);
            FillPackages(now == null ? null : now.Package.Id);
            LoadDictionary();
            status.Text = news ?? Now();
            if (chosen || updates) tabs.SelectedTab = updatesPage;
            else if (voice.Items.Count == 0) tabs.SelectedTab = packagesPage;
            Shown += delegate
            {
                if (chosen) { chosen = false; tongue.Focus(); }
                else if (SpeechEngine.Current == null) { search.Focus(); BeginInvoke((Action)(() => NeedEngine(null))); return; }
                else if (updates) { check.Focus(); CheckUpdates(); return; }
                else if (voice.Items.Count == 0) search.Focus();
                else language.Focus();
                if (news != null) Say(news); else LookForNews();
            };
        }

        /// <summary>After a change on the disk: other packages, other files, other voices in them.</summary>
        void Reload()
        {
            var old = catalog;
            catalog = Core.Load(Core.Installed);
            catalog.Include(Online.SavedList());
            versions.Text = VersionLine();
            foreach (var p in old.Packages.Values)
                if (p.Newer != null && catalog.Packages.ContainsKey(p.Id) && catalog.Packages[p.Id].OnDisk && catalog.Packages[p.Id].Revision < p.Newer.Revision) catalog.Packages[p.Id].Newer = p.Newer;
        }
        Voice Same(Voice v) { return v == null ? null : catalog.Voices.FirstOrDefault(x => x.Id == v.Id); }

        static TabPage Page(string text, Control content)
        {
            var page = new TabPage(text) { UseVisualStyleBackColor = true };
            page.Controls.Add(content);
            return page;
        }

        void Buttons()
        {
            VoiceButtons();
            PackageButtons();
            DictionaryButtons();
            check.Enabled = tongue.Enabled = !busy;
        }

        public static Button Make(string text) { return new Button { Text = text, AutoSize = true, MinimumSize = new Size(230, 34), Margin = new Padding(3, 3, 3, 6) }; }
        public static FlowLayoutPanel Column(params Control[] buttons)
        {
            var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0) };
            panel.Controls.AddRange(buttons);
            return panel;
        }
        public static Label Caption(string text) { return new Label { Text = text, AutoSize = true, Margin = new Padding(3, 6, 3, 2) }; }

        public static TableLayoutPanel Table(int columns, int rows, int tall)
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = columns, RowCount = rows, Padding = new Padding(10) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            if (columns > 1) t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < rows; i++) t.RowStyles.Add(i == tall ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            return t;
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
            if (after != null) { Reload(); after(); }
            if (IsDisposed) return;
            Buttons();
            if (result != "") Say(result);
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
    }
}
