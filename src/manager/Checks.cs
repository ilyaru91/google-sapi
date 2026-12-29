using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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
        const string SettingsKey = @"Software\GoogleSapi", Task = Core.Title + " updates", OldTask = "Google Voices for SAPI 5 updates";     // the old one: before 1.15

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
            Tell(news.Text);
            // Only now: if the computer was switched off with the window open, it comes again.
            Write("Told", news.Text);
        }

        /// <summary>A question in a real window: a notification in the corner is easily missed by those who do not see the screen.</summary>
        static void Tell(string text)
        {
            // Not in the middle of typing: the keys would go to the window.
            var end = DateTime.UtcNow.AddMinutes(5);
            while (Idle() < 2000 && DateTime.UtcNow < end) Thread.Sleep(200);
            bool open = false;
            // Has nothing to show, but keeps the question on top and in Alt+Tab.
            using (var owner = new Form { Text = Core.Title, FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.CenterScreen, Size = new Size(1, 1), Opacity = 0, TopMost = true })
            {
                owner.Shown += delegate
                {
                    ToFront(owner.Handle);
                    open = L.Ask(owner, text + "\n\n" + L.T("Открыть обновления?"), false);
                    owner.Close();
                };
                Application.Run(owner);
            }
            if (open) Process.Start(new ProcessStartInfo(Path.Combine(Core.Installed, "GoogleSapi.exe"), "--updates") { UseShellExecute = false });
        }

        /// <summary>Windows lets only the program in front give the keyboard away, so for a moment this one joins it.</summary>
        static void ToFront(IntPtr window)
        {
            uint process, front = GetWindowThreadProcessId(GetForegroundWindow(), out process), own = GetCurrentThreadId();
            bool joined = front != 0 && front != own && AttachThreadInput(own, front, true);
            SetForegroundWindow(window);
            if (joined) AttachThreadInput(own, front, false);
        }

        /// <summary>Milliseconds since the last key or mouse movement.</summary>
        static uint Idle()
        {
            var last = new LastInput { Size = 8 };
            return GetLastInputInfo(ref last) ? unchecked((uint)Environment.TickCount - last.Time) : uint.MaxValue;
        }
        [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput last);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint own, uint other, bool join);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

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
                Tasks("/Delete /F /TN \"" + OldTask + "\"");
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
