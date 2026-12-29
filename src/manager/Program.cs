using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("SAPI Link for Google TTS")]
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
                if (args.Length == 0) { RunWindow(null, false); return 0; }
                switch (args[0])
                {
                    case "--install": return Core.RunSetup();
                    case "--free": Core.Free(args[1]); return 0;
                    case "--register": Core.Register(); return 0;
                    case "--unregister": Core.Unregister(); return 0;
                    case "--add": Core.Add(args[1], args[2]); return 0;
                    case "--engine": SpeechEngine.Add(args[1], args[2]); return 0;
                    case "--remove": Core.Remove(args[1]); return 0;
                    case "--first":
                        // The language of the installer, unless the user has already chosen another one here.
                        if (L.Saved == null && Array.IndexOf(L.Codes, args[1]) >= 0) L.Choose(args[1]);
                        RunWindow(null, false);
                        return 0;
                    case "--check":
                        // Nobody is waiting for an answer, so nobody is told about errors.
                        try { Background.Run(); } catch (Exception) { return 1; }
                        return 0;
                    case "--updates": RunWindow(null, true); return 0;
                    case "--updated":
                        // Started by the previous version, which is about to close.
                        try { using (var old = Process.GetProcessById(int.Parse(args[1]))) old.WaitForExit(15000); } catch (ArgumentException) { }
                        Updater.Clean();
                        RunWindow(L.F("Программа обновлена до версии {0}. Перезапустите NVDA и другие говорящие программы.", Updater.Short(Updater.Mine)), false);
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

        static void RunWindow(string news, bool updates)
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
                for (bool again = true; again; news = null, updates = false)
                {
                    var window = new Window(Core.Load(Core.Installed), news, updates);
                    Application.Run(window);
                    again = window.Reopen;
                }
            }
        }
    }
}
