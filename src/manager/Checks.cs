using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GoogleSapi.Manager
{
    /// <summary>Everything that can be new: the program, the downloaded voices, voices for the downloaded languages.</summary>
    sealed class News
    {
        public Release Program;
        public SpeechEngine Engine;
        public List<Edition> Voices = new List<Edition>();
        public List<Package> Fresh = new List<Package>();
        public Exception Problem;          // something could not be checked

        public bool Empty { get { return Program == null && Engine == null && Voices.Count == 0 && Fresh.Count == 0; } }
        public string Text
        {
            get
            {
                var parts = new List<string>();
                if (Program != null) parts.Add(L.F("Доступна версия программы {0}.", Updater.Short(Program.Version)));
                if (Engine != null) parts.Add(L.F("Вышел новый речевой движок: {0}.", Engine.Version));
                if (Voices.Count > 0) parts.Add(L.F("Обновились голоса: {0}.", string.Join("; ", Voices.Select(v => v.Title))));
                if (Fresh.Count > 0) parts.Add(L.F("Новые голоса: {0}.", string.Join("; ", Fresh.Select(p => p.Name))));
                return string.Join(" ", parts);
            }
        }

        public static News Check(Catalog c)
        {
            var news = new News();
            Action<Action> part = work => { try { work(); } catch (Exception e) { news.Problem = e; } };
            part(() => news.Program = Updater.Check());
            part(() => news.Voices = Online.Updates(c));
            // Without a voice there is nothing to try an engine with.
            part(() => { var e = Online.RefreshList(); if (e.IsNews && c.Voices.Any(v => v.Package.OnDisk)) news.Engine = e; c.Include(Online.SavedList()); });
            var languages = new HashSet<string>(c.Voices.Where(v => v.Package.OnDisk).Select(v => v.Language));
            news.Fresh = c.Packages.Values.Where(p => p.Recent && !p.OnDisk && languages.Contains(p.Language)).ToList();
            return news;
        }
    }

    /// <summary>Started by Windows once a day, in the session of the user. Says nothing unless there is something new.</summary>
    static class Background
    {
        const string SettingsKey = @"Software\GoogleSapi", Task = "Google Voices for SAPI 5 updates";

        public static bool On
        {
            get { return Read("Background") != "0"; }
            set { Write("Background", value ? "1" : "0"); }
        }
        static string Read(string name) { using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey)) return key == null ? null : key.GetValue(name) as string; }
        static void Write(string name, string value) { using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey)) key.SetValue(name, value); }

        public static void Run()
        {
            long last;
            // Windows starts this both daily and after signing in.
            if (!On || !Core.RunsInstalled || long.TryParse(Read("Checked"), out last) && Math.Abs((DateTime.UtcNow - new DateTime(last, DateTimeKind.Utc)).TotalHours) < 20) return;
            var catalog = Core.Load(Core.Installed);
            if (!catalog.Voices.Any(v => v.Package.OnDisk)) return;
            var news = News.Check(catalog);
            if (news.Problem == null) Write("Checked", DateTime.UtcNow.Ticks.ToString());
            // Each piece of news once. The manager itself shows it as long as it lasts.
            if (news.Empty || Read("Told") == news.Text) return;
            Write("Told", news.Text);
            Tell(news.Text);
        }

        static void Tell(string text)
        {
            // The limit of Windows.
            if (text.Length > 250) text = text.Substring(0, 247) + "...";
            using (var icon = new NotifyIcon { Icon = SystemIcons.Information, Text = Core.Title, Visible = true })
            using (var end = new System.Windows.Forms.Timer { Interval = 30 * 60 * 1000, Enabled = true })
            {
                EventHandler open = delegate
                {
                    Process.Start(new ProcessStartInfo(Path.Combine(Core.Installed, "GoogleSapi.exe"), "--updates") { UseShellExecute = false });
                    Application.ExitThread();
                };
                icon.BalloonTipClicked += open;
                icon.Click += open;
                end.Tick += delegate { Application.ExitThread(); };
                icon.ShowBalloonTip(30000, Core.Title, text + "\n" + L.T("Нажмите, чтобы скачать."), ToolTipIcon.Info);
                Application.Run();
            }
        }

        // ---------------------------------------------------------------- administrator rights

        /// <summary>For every user, with ordinary rights. Without the task the program still works, so a failure is not an error.</summary>
        public static void Schedule()
        {
            string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(file, @"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <Triggers>
    <LogonTrigger><Delay>PT5M</Delay></LogonTrigger>
    <CalendarTrigger><StartBoundary>2026-01-01T12:00:00</StartBoundary><RandomDelay>PT2H</RandomDelay><ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay></CalendarTrigger>
  </Triggers>
  <Principals><Principal id=""Users""><GroupId>S-1-5-32-545</GroupId><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <StartWhenAvailable>true</StartWhenAvailable><RunOnlyIfNetworkAvailable>true</RunOnlyIfNetworkAvailable><ExecutionTimeLimit>PT1H</ExecutionTimeLimit>
  </Settings>
  <Actions Context=""Users""><Exec><Command>" + System.Security.SecurityElement.Escape(Path.Combine(Core.Installed, "GoogleSapi.exe")) + @"</Command><Arguments>--check</Arguments></Exec></Actions>
</Task>", Encoding.Unicode);
                Tasks("/Create /F /TN \"" + Task + "\" /XML \"" + file + "\"");
            }
            finally { File.Delete(file); }
        }
        public static void Unschedule() { Tasks("/Delete /F /TN \"" + Task + "\""); }

        static void Tasks(string arguments)
        {
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), arguments) { UseShellExecute = false, CreateNoWindow = true }))
                p.WaitForExit(30000);
        }
    }
}
