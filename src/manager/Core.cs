using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace GoogleSapi.Manager
{
    sealed class Package
    {
        public string Id, Url, Sha256, Needs, Language;
        public long Size;
        public bool OnDisk;
        public readonly List<Voice> Voices = new List<Voice>();
        public int Added { get { return Voices.Count(v => v.Added); } }
        public string Name
        {
            get
            {
                string kind = Id.EndsWith("-seanet") ? "Natural" : "обычные", family = Regex.Match(Id, "-x-([a-z]+)").Groups[1].Value;
                return new CultureInfo(Language).DisplayName + ", " + kind + (family == "multi" ? "" : " " + family);
            }
        }
        public override string ToString()
        {
            string state = Added > 0 ? string.Format("скачан, добавлено голосов {0} из {1}", Added, Voices.Count)
                : OnDisk ? "скачан, голоса не добавлены" : "не скачан, голосов " + Voices.Count;
            return string.Format("{0}, {1:0.0} МБ, {2}", Name, Size / 1048576.0, state);
        }
    }

    sealed class Voice
    {
        public string Id, Name, Language, Gender;
        public int Lcid;
        public Package Package;
        public bool Added;
        public override string ToString() { return Name + (Added ? ", добавлен" : ""); }
    }

    sealed class Catalog
    {
        public readonly Dictionary<string, Package> Packages = new Dictionary<string, Package>();
        public readonly List<Voice> Voices = new List<Voice>();

        public Catalog(string file)
        {
            var json = (object[])new JavaScriptSerializer().DeserializeObject(File.ReadAllText(file));
            foreach (Dictionary<string, object> p in json)
            {
                string id = Text(p, "id");
                // These families need a newer engine than the one we have.
                if (!Regex.IsMatch(id, "^[A-Za-z0-9_-]+$") || Regex.IsMatch(id, "locomel|lemonbalm", RegexOptions.IgnoreCase)) continue;
                var m = Regex.Match(id, "^([a-z]{2,3})-([a-z]{2})(-|$)", RegexOptions.IgnoreCase);
                if (!m.Success) continue;
                var package = new Package { Id = id, Url = Text(p, "url"), Sha256 = Text(p, "sha256Checksum").ToLowerInvariant(),
                    Size = Convert.ToInt64(p["compressedSize"]), Needs = Text(p, "dependentVoiceId") };
                Packages[id] = package;
                string language = m.Groups[1].Value.ToLowerInvariant() + "-" + m.Groups[2].Value.ToUpperInvariant();
                int lcid = Lcid(language);
                if (lcid == 0) continue;            // SAPI 5 has no code for this language
                package.Language = language;
                foreach (Dictionary<string, object> s in (object[])p["speakers"])
                {
                    string speaker = Text(s, "speaker");
                    if (!Regex.IsMatch(speaker, "^[A-Za-z0-9_-]+$")) continue;
                    var voice = new Voice { Id = id + ":" + speaker, Package = package, Language = language, Lcid = lcid, Gender = Text(s, "gender"),
                        Name = Text(s, "name").Replace("Chrome OS", "Google") + ", " + language };
                    Voices.Add(voice);
                    package.Voices.Add(voice);
                }
            }
            Voices.Sort((a, b) => string.Compare(a.Language + a.Name, b.Language + b.Name, StringComparison.CurrentCultureIgnoreCase));
        }

        static string Text(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) && v != null ? v.ToString() : "";
        }

        static int Lcid(string language)
        {
            try { int id = new CultureInfo(language).LCID; return id == 0x1000 || id == 0x7F ? 0 : id; }
            catch (CultureNotFoundException) { return 0; }
        }

        /// <summary>A package id stands for all its voices, "package:speaker" for one of them.</summary>
        public List<Voice> Select(string id)
        {
            var found = Voices.Where(v => v.Id == id || v.Package.Id == id).ToList();
            if (found.Count == 0) throw new InvalidDataException("Такого голоса нет в каталоге.");
            return found;
        }

        /// <summary>The package and those that cannot work without it.</summary>
        public List<Package> WithDependents(Package p) { return Packages.Values.Where(x => Chain(x).Contains(p)).ToList(); }

        /// <summary>The package itself last, everything it depends on before it.</summary>
        public List<Package> Chain(Package p)
        {
            var list = new List<Package>();
            for (; ; p = Packages[p.Needs])
            {
                if (list.Contains(p)) throw new InvalidDataException("Ошибка в каталоге голосов.");
                list.Insert(0, p);
                if (p.Needs == "") return list;
            }
        }
    }

    static class Core
    {
        public const string Title = "Голоса Google для SAPI 5";
        const string Clsid = "{7E0B5C1D-3C5E-4B52-9C59-5B8B0E0C6A11}";
        const string ClassKey = @"SOFTWARE\Classes\CLSID\" + Clsid;
        const string TokensKey = @"SOFTWARE\Microsoft\Speech\Voices\Tokens";
        const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\GoogleSapi";
        const string Prefix = "GoogleSapi_";
        static RegistryHive Hive = RegistryHive.LocalMachine;     // tests point this at the current user
        static readonly RegistryView[] Views = { RegistryView.Registry64, RegistryView.Registry32 };

        public static readonly string Here = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public static readonly string Installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "GoogleSapi");
        public static readonly string Staging = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GoogleSapi", "download");
        static readonly string NvdaVoices = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"nvda\googleTtsForNvda\voices");
        static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Title + ".lnk");

        public static bool RunsInstalled { get { return string.Equals(Here, Installed, StringComparison.OrdinalIgnoreCase); } }
        public static bool IsInstalled { get { return File.Exists(Path.Combine(Installed, "GoogleSapi.exe")); } }

        static RegistryKey Machine(RegistryView view) { return RegistryKey.OpenBaseKey(Hive, view); }
        static string TokenName(string voiceId) { return Prefix + voiceId.Replace(':', '_'); }
        public static string TokenId(Voice v) { return @"HKEY_LOCAL_MACHINE\" + TokensKey + "\\" + TokenName(v.Id); }

        static string VoiceFile(string root, Package p) { return Path.Combine(root, p.Id + ".zvoice"); }

        public static Catalog Load(string root)
        {
            var c = new Catalog(Path.Combine(root, @"engine\voices.json"));
            Refresh(c);
            return c;
        }

        public static void Refresh(Catalog c)
        {
            var found = Views.Select(view =>
            {
                using (var hive = Machine(view)) using (var key = hive.OpenSubKey(TokensKey))
                    return new HashSet<string>(key == null ? new string[0] : key.GetSubKeyNames(), StringComparer.OrdinalIgnoreCase);
            }).ToArray();
            foreach (var v in c.Voices) v.Added = found.All(set => set.Contains(TokenName(v.Id)));
            foreach (var p in c.Packages.Values) p.OnDisk = File.Exists(VoiceFile(Path.Combine(Installed, "voices"), p));
        }

        // ---------------------------------------------------------------- ordinary rights

        static bool Matches(string file, Package p)
        {
            var info = new FileInfo(file);
            if (!info.Exists || info.Length != p.Size) return false;
            using (var stream = info.OpenRead()) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() == p.Sha256;
        }

        public static long BytesToDownload(Catalog c, Package package)
        {
            long total = 0;
            foreach (var p in c.Chain(package))
            {
                var here = new FileInfo(VoiceFile(Path.Combine(Installed, "voices"), p));
                var nvda = new FileInfo(VoiceFile(NvdaVoices, p));
                if (!(here.Exists && here.Length == p.Size) && !(nvda.Exists && nvda.Length == p.Size)) total += p.Size;
            }
            return total;
        }

        /// <summary>Gets missing packages into a private folder. Files the NVDA add-on already has are reused.</summary>
        public static void Fetch(Catalog c, Package package, Action<int> progress)
        {
            Directory.CreateDirectory(Staging);
            long done = 0, total = BytesToDownload(c, package);
            foreach (var p in c.Chain(package))
            {
                string target = VoiceFile(Staging, p), nvda = VoiceFile(NvdaVoices, p);
                if (Matches(VoiceFile(Path.Combine(Installed, "voices"), p), p)) continue;
                if (Matches(target, p)) { done += p.Size; continue; }
                if (Matches(nvda, p)) { File.Copy(nvda, target, true); continue; }
                long before = done;
                Download(p, target, bytes => progress((int)Math.Min(100, (before + bytes) * 100 / Math.Max(1, total))));
                done += p.Size;
            }
        }

        static void Download(Package p, string target, Action<long> progress)
        {
            var uri = new Uri(p.Url);
            if (uri.Scheme != "https" || uri.Host != "dl.google.com") throw new InvalidDataException("Неожиданный адрес голоса.");
            var request = (HttpWebRequest)WebRequest.Create(uri);
            request.AllowAutoRedirect = false;
            request.Timeout = request.ReadWriteTimeout = 30000;
            string part = target + ".part";
            try
            {
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    if (response.StatusCode != HttpStatusCode.OK) throw new WebException("Сервер Google ответил: " + (int)response.StatusCode);
                    using (var input = response.GetResponseStream()) using (var output = File.Create(part))
                    {
                        var buffer = new byte[131072];
                        long have = 0;
                        for (int n; (n = input.Read(buffer, 0, buffer.Length)) > 0;)
                        {
                            have += n;
                            if (have > p.Size) throw new InvalidDataException("Файл больше, чем указано в каталоге.");
                            output.Write(buffer, 0, n);
                            progress(have);
                        }
                    }
                }
                if (!Matches(part, p)) throw new InvalidDataException("Файл скачался с ошибкой. Попробуйте ещё раз.");
                File.Delete(target);
                File.Move(part, target);
            }
            finally { File.Delete(part); }
        }

        /// <summary>Speaks through SAPI into memory. Null: there is sound. Otherwise the reason there is none.</summary>
        public static string Check(Voice v)
        {
            try
            {
                dynamic token = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpObjectToken"));
                token.SetId(TokenId(v), "", false);
                dynamic voice = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice"));
                dynamic memory = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpMemoryStream"));
                voice.Voice = token;
                memory.Format.Type = 26;
                voice.AudioOutputStream = memory;
                voice.Speak("1", 0);
                foreach (byte b in (byte[])memory.GetData()) if (b != 0) return null;
                return "нет звука";
            }
            catch (Exception e) { return e.Message; }
        }

        /// <summary>Runs a copy of this program with administrator rights. False: the user said no.</summary>
        public static bool Elevate(string exe, params string[] args)
        {
            var info = new ProcessStartInfo(exe, string.Join(" ", args.Select(a => "\"" + a + "\""))) { Verb = "runas", UseShellExecute = true };
            try
            {
                using (var p = Process.Start(info))
                {
                    p.WaitForExit();
                    if (p.ExitCode != 0) throw new InvalidOperationException("Действие не выполнено.");
                    return true;
                }
            }
            catch (System.ComponentModel.Win32Exception e)
            {
                if (e.NativeErrorCode == 1223) return false;
                throw;
            }
        }

        // ---------------------------------------------------------------- administrator rights

        public static void Add(string id, string staging)
        {
            RequireInstalled();
            var c = new Catalog(Path.Combine(Installed, @"engine\voices.json"));
            var chosen = c.Select(id);
            string voices = Path.Combine(Installed, "voices");
            Directory.CreateDirectory(voices);
            foreach (var p in c.Chain(chosen[0].Package))
            {
                string target = VoiceFile(voices, p);
                if (Matches(target, p)) continue;
                // Copy first, check the protected copy: the source can be changed by any program of the user.
                string temporary = target + ".new";
                try
                {
                    File.Copy(VoiceFile(staging, p), temporary, true);
                    if (!Matches(temporary, p)) throw new InvalidDataException("Файл голоса повреждён.");
                    File.Delete(target);
                    File.Move(temporary, target);
                }
                finally { File.Delete(temporary); }
            }
            foreach (var v in chosen) Register(v);
        }

        static void Register(Voice v)
        {
            foreach (var view in Views)
                using (var hive = Machine(view)) using (var key = hive.CreateSubKey(TokensKey + "\\" + TokenName(v.Id)))
                {
                    key.SetValue("", v.Name);
                    key.SetValue("CLSID", Clsid);
                    key.SetValue("VoiceId", v.Id);
                    using (var a = key.CreateSubKey("Attributes"))
                    {
                        a.SetValue("Name", v.Name);
                        a.SetValue("Language", v.Lcid.ToString("x"));
                        a.SetValue("Gender", v.Gender == "male" ? "Male" : "Female");
                        a.SetValue("Age", "Adult");
                        a.SetValue("Vendor", "Google");
                    }
                }
        }

        /// <summary>One voice, or a whole package together with the packages built on top of it.</summary>
        public static void Remove(string id)
        {
            RequireInstalled();
            var c = new Catalog(Path.Combine(Installed, @"engine\voices.json"));
            var chosen = c.Select(id);
            var gone = new List<Package>();
            if (chosen[0].Id != id)
            {
                gone = c.WithDependents(chosen[0].Package);
                chosen = gone.SelectMany(p => p.Voices).ToList();
            }
            foreach (var v in chosen) foreach (var view in Views)
                using (var hive = Machine(view)) hive.DeleteSubKeyTree(TokensKey + "\\" + TokenName(v.Id), false);
            Refresh(c);
            var needed = new HashSet<Package>(c.Voices.Where(x => x.Added).SelectMany(x => c.Chain(x.Package)));
            foreach (var p in gone.Concat(chosen.SelectMany(v => c.Chain(v.Package))).Distinct())
                if (!needed.Contains(p)) File.Delete(VoiceFile(Path.Combine(Installed, "voices"), p));
        }

        static void RequireInstalled()
        {
            if (!RunsInstalled) throw new InvalidOperationException("Сначала установите программу.");
        }

        public static void Install()
        {
            if (RunsInstalled) throw new InvalidOperationException("Программа уже установлена.");
            foreach (string need in new[] { "node.exe", "GoogleSapiEngine.dll", @"server\server.js", @"engine\bindings_main.wasm" })
                if (!File.Exists(Path.Combine(Here, need))) throw new FileNotFoundException("В папке программы не хватает файла " + need);
            StopServer();
            Directory.CreateDirectory(Installed);
            CleanOld();
            foreach (string file in new[] { "node.exe", "GoogleSapiEngine.dll", "GoogleSapi.exe" }) Replace(Path.Combine(Here, file), Path.Combine(Installed, file));
            // An update must not bring back packages the user has deleted.
            bool first = !Directory.Exists(Path.Combine(Installed, "voices"));
            foreach (string folder in first ? new[] { "server", "engine", "licenses", "voices" } : new[] { "server", "engine", "licenses" }) CopyFolder(Path.Combine(Here, folder), Path.Combine(Installed, folder));

            string dll = Path.Combine(Installed, "GoogleSapiEngine.dll");
            foreach (var view in Views)
                using (var hive = Machine(view)) using (var key = hive.CreateSubKey(ClassKey)) using (var server = key.CreateSubKey("InprocServer32"))
                {
                    key.SetValue("", "Google voices for SAPI 5");
                    server.SetValue("", "mscoree.dll");
                    server.SetValue("ThreadingModel", "Both");
                    server.SetValue("Class", "GoogleSapi.Engine");
                    server.SetValue("Assembly", System.Reflection.AssemblyName.GetAssemblyName(dll).FullName);
                    server.SetValue("RuntimeVersion", "v4.0.30319");
                    // Not Uri.AbsoluteUri: the CLR does not understand %20 here and reports "file not found".
                    server.SetValue("CodeBase", "file:///" + dll.Replace('\\', '/'));
                }
            using (var hive = Machine(RegistryView.Registry64)) using (var key = hive.CreateSubKey(UninstallKey))
            {
                string exe = Path.Combine(Installed, "GoogleSapi.exe");
                key.SetValue("DisplayName", Title);
                key.SetValue("DisplayVersion", "1.0");
                key.SetValue("DisplayIcon", exe);
                key.SetValue("InstallLocation", Installed);
                key.SetValue("UninstallString", "\"" + exe + "\" --uninstall");
                key.SetValue("NoModify", 1);
                key.SetValue("NoRepair", 1);
            }
            // Packages that came with the program are useless until their voices are registered.
            var c = Load(Installed);
            var used = new HashSet<Package>(c.Voices.Where(v => v.Added).SelectMany(v => c.Chain(v.Package)));
            foreach (var p in c.Packages.Values.Where(p => p.OnDisk && !used.Contains(p)).ToList())
                if (c.Chain(p).All(x => x.OnDisk)) p.Voices.ForEach(Register);
            CreateShortcut(Shortcut, Path.Combine(Installed, "GoogleSapi.exe"), Installed);
        }

        // WScript.Shell cannot write Cyrillic file names when the system code page is Western, this can.
        static void CreateShortcut(string file, string target, string folder)
        {
            var link = (IShellLink)new ShellLink();
            try
            {
                link.SetPath(target);
                link.SetWorkingDirectory(folder);
                ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Save(file, true);
            }
            finally { Marshal.ReleaseComObject(link); }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLink
        {
            void GetPath(IntPtr file, int size, IntPtr data, uint flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription(IntPtr text, int size);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory(IntPtr folder, int size);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
            void GetArguments(IntPtr text, int size);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int command);
            void SetShowCmd(int command);
            void GetIconLocation(IntPtr file, int size, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string file, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        public static void Uninstall()
        {
            RequireInstalled();
            foreach (var view in Views)
                using (var hive = Machine(view))
                {
                    using (var tokens = hive.OpenSubKey(TokensKey, true))
                        if (tokens != null)
                            foreach (string name in tokens.GetSubKeyNames().Where(n => n.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)))
                                tokens.DeleteSubKeyTree(name, false);
                    hive.DeleteSubKeyTree(ClassKey, false);
                }
            using (var hive = Machine(RegistryView.Registry64)) hive.DeleteSubKeyTree(UninstallKey, false);
            File.Delete(Shortcut);
            StopServer();
            foreach (string folder in new[] { "server", "engine", "voices", "licenses" })
            {
                string path = Path.Combine(Installed, folder);
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
            CleanOld();
            foreach (string file in Directory.GetFiles(Installed)) DeleteNowOrLater(file);
            // This program is still running from the folder, so Windows removes the rest at the next start.
            MoveFileEx(Installed, null, 4);
        }

        /// <summary>Only our own background process: matched by the full path of its program file.</summary>
        static void StopServer()
        {
            string node = Path.Combine(Installed, "node.exe");
            foreach (var p in Process.GetProcessesByName("node"))
                using (p)
                {
                    try
                    {
                        if (!string.Equals(p.MainModule.FileName, node, StringComparison.OrdinalIgnoreCase)) continue;
                        p.Kill();
                        p.WaitForExit(5000);
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                }
        }

        // A DLL that some program is using cannot be deleted, but it can be renamed.
        static void Replace(string source, string target)
        {
            if (File.Exists(target))
            {
                try { File.Delete(target); }
                catch (Exception e)
                {
                    if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                    string old = target + "." + Guid.NewGuid().ToString("N") + ".old";
                    File.Move(target, old);
                    MoveFileEx(old, null, 4);
                }
            }
            File.Copy(source, target);
        }
        static void DeleteNowOrLater(string file)
        {
            try { File.Delete(file); }
            catch (Exception e)
            {
                if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                // Renamed first: otherwise a restart would delete the file of a fresh installation.
                string old = file + "." + Guid.NewGuid().ToString("N") + ".old";
                File.Move(file, old);
                MoveFileEx(old, null, 4);
            }
        }
        static void CleanOld()
        {
            foreach (string file in Directory.GetFiles(Installed, "*.old"))
                try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        static void CopyFolder(string from, string to)
        {
            if (!Directory.Exists(from)) return;
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
            foreach (string folder in Directory.GetDirectories(from)) CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool MoveFileEx(string from, string to, int flags);
    }
}
