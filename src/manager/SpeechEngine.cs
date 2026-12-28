using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GoogleSapi.Manager
{
    /// <summary>
    /// Google's speech engine, published as a component of Chrome. One comes with the program, in "engine". Newer ones go to "engines\version",
    /// and server\engine.js starts the newest, or the one before it if that does not start.
    /// </summary>
    sealed class SpeechEngine
    {
        public Version Version;
        public string Url, Sha256;
        public long Size;

        const string SettingsKey = @"Software\GoogleSapi";
        static readonly string[] Parts = { "bindings_main.js", "bindings_main.wasm", "manifest.json" };
        public static string Folder { get { return Path.Combine(Core.Installed, "engines"); } }
        static readonly string Staging = Path.Combine(Path.GetDirectoryName(Core.Staging), "engine");
        public string File { get { return Path.Combine(Staging, "engine.crx"); } }

        /// <summary>The newest one on the disk.</summary>
        public static Version Current { get { return Installed().Concat(new[] { VersionIn(Path.Combine(Core.Installed, "engine")) }).Max(); } }

        static List<Version> Installed()
        {
            if (!Directory.Exists(Folder)) return new List<Version>();
            return Directory.GetDirectories(Folder).Select(Path.GetFileName).Where(n => Regex.IsMatch(n, @"^\d{1,9}\.\d{1,9}$")).Select(n => new Version(n)).ToList();
        }
        static Version VersionIn(string folder)
        {
            return new Version((string)Online.Json().Deserialize<Dictionary<string, object>>(System.IO.File.ReadAllText(Path.Combine(folder, "manifest.json")))["version"]);
        }

        // An engine that did not fit is not offered again. A new version of the program may know how to start it.
        string Mark { get { return Updater.Mine + "|" + Version; } }
        public bool IsNews
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey))
                    return Version > Current && (key == null || key.GetValue("UnfitEngine") as string != Mark);
            }
        }

        public void Fetch(Action<int> progress)
        {
            Clean();
            Directory.CreateDirectory(Staging);
            Core.Download(Url, Size, Sha256, File, have => progress((int)(have * 100 / Size)));
        }

        /// <summary>Whether every downloaded voice speaks with it, and not slower than now.</summary>
        public bool Try(Action waiting)
        {
            string folder = Path.Combine(Staging, "try");
            bool fits;
            try
            {
                Extract(System.IO.File.ReadAllBytes(File), folder);
                fits = VersionIn(folder) == Version && Online.Check("--engine ", folder, 1200, waiting) != null;
            }
            catch (InvalidDataException) { fits = false; }
            if (!fits) using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey)) key.SetValue("UnfitEngine", Mark);
            return fits;
        }

        public static void Clean()
        {
            try { if (Directory.Exists(Staging)) Directory.Delete(Staging, true); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        /// <summary>Only the files we need, by their exact names. The archive follows a header with signatures.</summary>
        static void Extract(byte[] crx, string folder)
        {
            if (crx.Length < 12 || BitConverter.ToUInt32(crx, 0) != 0x34327243 || BitConverter.ToUInt32(crx, 4) != 3) throw Damaged();
            long start = 12L + BitConverter.ToUInt32(crx, 8);
            if (start >= crx.Length) throw Damaged();
            Directory.CreateDirectory(folder);
            using (var zip = new ZipArchive(new MemoryStream(crx, (int)start, crx.Length - (int)start), ZipArchiveMode.Read))
                foreach (string name in Parts)
                {
                    var entry = zip.GetEntry(name);
                    if (entry == null || entry.Length > 200000000) throw Damaged();
                    using (var input = entry.Open()) using (var output = System.IO.File.Create(Path.Combine(folder, name))) input.CopyTo(output);
                }
        }
        static Exception Damaged() { return new InvalidDataException(L.T("Файл движка повреждён.")); }

        /// <summary>
        /// With administrator rights. The checksum comes on the command line, straight from the manager the user has just confirmed.
        /// The file is read once: what is checked is what is unpacked.
        /// </summary>
        public static void Add(string file, string sum)
        {
            Core.RequireInstalled();
            byte[] crx = System.IO.File.ReadAllBytes(file);
            using (var sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(crx)).Replace("-", "").ToLowerInvariant() != sum) throw Damaged();
            var before = Installed();
            string fresh = Path.Combine(Folder, "new");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            try
            {
                Extract(crx, fresh);
                var version = VersionIn(fresh);
                if (version.Build >= 0) throw Damaged();
                string target = Path.Combine(Folder, version.ToString());
                if (Directory.Exists(target)) Directory.Delete(target, true);
                for (int i = 0; ; i++)
                    // An antivirus may be looking at the new files.
                    try { Directory.Move(fresh, target); break; } catch (IOException) { if (i == 20) throw; System.Threading.Thread.Sleep(500); }
                // The one before stays, and so does the one of the program.
                foreach (var v in before.Where(v => v != version).OrderByDescending(v => v).Skip(1)) Directory.Delete(Path.Combine(Folder, v.ToString()), true);
            }
            finally { if (Directory.Exists(fresh)) Directory.Delete(fresh, true); }
        }
    }
}
