using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace GoogleSapi.Manager
{
    /// <summary>Packages of one language that only work together, all of one revision.</summary>
    sealed class Edition
    {
        public int Revision;
        public List<Package> Files;
        public long Bytes;                 // to download
        public string Title { get { return string.Join("; ", Files.Select(p => p.Name)); } }
    }

    /// <summary>
    /// Newer voices on Google's server. There is no list of them for all languages, but the files are numbered: en-us-x-multi-r84, -r85...
    /// Older ones stay there, so if the newest does not work with our engine, the one before it is taken.
    /// </summary>
    static class Online
    {
        const string SettingsKey = @"Software\GoogleSapi";
        const int Ahead = 12;
        static readonly string ListFile = Path.Combine(Path.GetDirectoryName(Core.Staging), "voices-online.json");

        // ---------------------------------------------------------------- newer revisions

        /// <summary>What can be offered instead of the downloaded packages.</summary>
        public static List<Edition> Updates(Catalog c)
        {
            var list = new List<Edition>();
            foreach (var family in c.Packages.Values.Where(p => p.OnDisk).GroupBy(p => c.Chain(p)[0]))
            {
                var best = Newer(family.ToList(), family.Max(p => p.Revision)).FirstOrDefault();
                if (best != null) list.Add(best);
            }
            return list;
        }

        /// <summary>Editions of these packages after the given revision, the newest first, without those already found unfit.</summary>
        static List<Edition> Newer(List<Package> members, int after)
        {
            var found = new List<Edition>();
            string unfit = Unfit;
            // The number in the folder may grow too. It is tried only when the usual folder has nothing new.
            for (int folder = 0; folder < 2 && found.Count == 0; folder++)
                for (int r = after + 1, missing = 0; r <= after + Ahead && missing < 2; r++)
                {
                    var files = new List<Package>();
                    foreach (var p in members)
                    {
                        var next = p.At(r, folder);
                        next.Size = Size(next.Url);
                        if (next.Size == 0) break;
                        files.Add(next);
                    }
                    if (files.Count < members.Count) { missing++; continue; }
                    missing = 0;
                    if (!unfit.Contains("|" + Mark(files) + "|")) found.Insert(0, Make(files));
                }
            return found;
        }

        /// <summary>This edition, and after it older ones that are still newer than what is on the disk.</summary>
        public static IEnumerable<Edition> From(Catalog c, Edition e)
        {
            yield return e;
            foreach (var x in Newer(e.Files.Select(p => c.Packages[p.Id]).ToList(), e.Files.Max(p => c.Packages[p.Id].Revision))) if (x.Revision < e.Revision) yield return x;
        }

        static Edition Make(List<Package> files)
        {
            return new Edition { Revision = files[0].Revision, Files = files, Bytes = files.Sum(p => Core.Have(p) ? 0 : p.Size) };
        }

        /// <summary>What to try, in this order, to get a package that is not downloaded.</summary>
        public static List<Edition> ForDownload(Catalog c, Package wanted)
        {
            var chain = c.Chain(wanted);
            var all = c.Packages.Values.Where(p => p.OnDisk && c.Chain(p)[0] == chain[0]).ToList();
            // Beside a downloaded package only the same revision works.
            int now = all.Count > 0 ? all.Max(p => p.Revision) : 0;
            var list = new List<Edition>();
            foreach (var p in chain) if (!all.Contains(p)) all.Add(p);
            if (now > 0)
            {
                var same = new List<Package>();
                foreach (var p in all)
                {
                    var x = p.Revision == now ? p : p.At(now, 0);
                    if (x != p) x.Size = Size(x.Url);
                    if (x.Size > 0) same.Add(x);
                }
                if (same.Count == all.Count) list.Add(Make(same));
                list.AddRange(Newer(all, now));
                return list;
            }
            var known = Make(all);
            if (known.Bytes > 0) list.AddRange(Newer(all, all.Max(p => p.Revision)));
            list.Add(known);
            return list;
        }

        /// <summary>0: there is no such file.</summary>
        static long Size(string url)
        {
            var request = Request(url);
            request.Method = "HEAD";
            try { using (var response = (HttpWebResponse)request.GetResponse()) return response.StatusCode == HttpStatusCode.OK && response.ContentLength > 100000 ? response.ContentLength : 0; }
            catch (WebException e)
            {
                using (var answer = e.Response as HttpWebResponse)
                    if (answer != null && answer.StatusCode == HttpStatusCode.NotFound) return 0;
                throw Unavailable();
            }
        }

        // ---------------------------------------------------------------- downloading and trying

        /// <summary>
        /// Leaves in the folder an edition that is known to speak, with add.json that describes it. Null: none of them does.
        /// </summary>
        public static Edition Prepare(string folder, IEnumerable<Edition> editions, ICollection<string> needed, Action<Edition> starting, Action<int> progress)
        {
            foreach (var e in editions)
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                Directory.CreateDirectory(folder);
                starting(e);
                long done = 0;
                foreach (var p in e.Files)
                {
                    long before = done;
                    if (Core.Fetch(p, folder, bytes => progress((int)Math.Min(100, (before + bytes) * 100 / Math.Max(1, e.Bytes))))) done += p.Size;
                }
                Describe(folder, e.Files);
                var speaks = Try(folder, e);
                if (speaks != null && e.Files.All(p => needed.Where(id => id.StartsWith(p.Id + ":", StringComparison.Ordinal)).All(id => speaks[p.Id].Any(s => p.Id + ":" + s["speaker"] == id))))
                {
                    foreach (var p in e.Files) p.SetSpeakers(speaks[p.Id]);
                    return e;
                }
                // Not offered again until the engine changes.
                Unfit = Unfit + Mark(e.Files) + "|";
            }
            return null;
        }

        /// <summary>Writes add.json and returns its checksum.</summary>
        public static string Describe(string folder, IEnumerable<Package> files)
        {
            string list = Path.Combine(folder, "add.json");
            File.WriteAllText(list, Json().Serialize(files.Select(p => p.Entry).ToList()), new UTF8Encoding(false));
            return Core.Sum(list);
        }

        static Dictionary<string, List<Dictionary<string, object>>> Try(string folder, Edition e)
        {
            string output = Check("", folder, 180, delegate { });
            if (output == null) return null;
            var data = Json().Deserialize<Dictionary<string, List<Dictionary<string, object>>>>(output);
            return e.Files.All(f => data.ContainsKey(f.Id)) ? data : null;
        }

        /// <summary>Runs server\check.js. Null: what is in the folder does not fit. Waiting is called all the time and may throw.</summary>
        public static string Check(string kind, string folder, int seconds, Action waiting)
        {
            var info = new ProcessStartInfo(Path.Combine(Core.Installed, "node.exe"), string.Format("\"{0}\" {1}\"{2}\" \"{3}\" \"{4}\"",
                Path.Combine(Core.Installed, @"server\check.js"), kind, Path.Combine(Core.Installed, "engine"), Path.Combine(Core.Installed, "voices"), folder))
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
            using (var p = Process.Start(info))
            {
                try
                {
                    var output = p.StandardOutput.ReadToEndAsync();
                    var time = Stopwatch.StartNew();
                    while (!p.WaitForExit(200))
                    {
                        waiting();
                        if (time.Elapsed.TotalSeconds > seconds) return null;
                    }
                    return p.ExitCode == 0 ? output.Result : null;
                }
                finally { if (!p.HasExited) p.Kill(); }
            }
        }

        // ---------------------------------------------------------------- new voices

        /// <summary>
        /// Packages nobody knew when this program was built. Chrome's own speech component has a list of voices in it; only that list is read, not the 25 MB around it.
        /// It has no Russian and no Hebrew.
        /// </summary>
        public static SpeechEngine RefreshList()
        {
            var component = Component();
            string version = component.Version.ToString();
            if (File.Exists(ListFile) && (Json().DeserializeObject(File.ReadAllText(ListFile)) as Dictionary<string, object> ?? new Dictionary<string, object>()).Contains(new KeyValuePair<string, object>("version", version))) return component;
            string voices = FileInside(component.Url, component.Size, "voices.json");
            Json().DeserializeObject(voices);       // throws if it is not what we expect
            Directory.CreateDirectory(Path.GetDirectoryName(ListFile));
            File.WriteAllText(ListFile, "{\"version\":\"" + version + "\",\"voices\":" + voices + "}", new UTF8Encoding(false));
            return component;
        }

        /// <summary>The newest speech component of Chrome: the engine and the list of voices.</summary>
        public static SpeechEngine Component()
        {
            const string id = "bjbcblmdcnggnibecjikpoljcgkbgphl";
            string question = "{\"request\":{\"@os\":\"win\",\"@updater\":\"chrome\",\"acceptformat\":\"crx3\",\"app\":[{\"appid\":\"" + id + "\",\"updatecheck\":{},\"version\":\"0.0.0.0\"}],"
                + "\"arch\":\"x64\",\"dedup\":\"cr\",\"os\":{\"arch\":\"x86_64\",\"platform\":\"Windows\",\"version\":\"10.0\"},\"prodversion\":\"145.0.0.0\",\"protocol\":\"3.1\",\"updaterversion\":\"145.0.0.0\"}}";
            string answer;
            try
            {
                var request = Request("https://update.googleapis.com/service/update2/json");
                request.Method = "POST";
                request.ContentType = "application/json";
                byte[] body = Encoding.UTF8.GetBytes(question);
                using (var stream = request.GetRequestStream()) stream.Write(body, 0, body.Length);
                using (var response = request.GetResponse()) using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) answer = reader.ReadToEnd();
            }
            catch (WebException) { throw Unavailable(); }
            return new SpeechEngine
            {
                Version = new Version(Match(answer, "\"manifest\":\\{\"version\":\"([0-9]+(?:\\.[0-9]+)+)\"")),
                Url = Match(answer, "\"(https://dl\\.google\\.com/[A-Za-z0-9_./-]+/)\"") + Match(answer, "\"name\":\"([A-Za-z0-9_.-]+)\""),
                Size = long.Parse(Match(answer, "\"size\":([0-9]{1,9})")),
                Sha256 = Match(answer, "\"hash_sha256\":\"([0-9a-f]{64})\"")
            };
        }

        static string Match(string text, string pattern)
        {
            var m = Regex.Match(text, pattern);
            if (!m.Success) throw Unavailable();
            return m.Groups[1].Value;
        }

        /// <summary>The list read last, or nothing.</summary>
        public static object[] SavedList()
        {
            try { return (object[])((Dictionary<string, object>)Json().DeserializeObject(File.ReadAllText(ListFile)))["voices"]; }
            catch (Exception) { return new object[0]; }
        }

        /// <summary>One file out of an archive on the server, by its table of contents.</summary>
        static string FileInside(string url, long size, string wanted)
        {
            int length = (int)Math.Min(size, 65536);
            byte[] tail = Range(url, size - length, length);
            int end = tail.Length - 22;
            while (end >= 0 && BitConverter.ToUInt32(tail, end) != 0x06054b50) end--;
            if (end < 0) throw Unavailable();
            long table = BitConverter.ToUInt32(tail, end + 12), start = size - length + end - table - BitConverter.ToUInt32(tail, end + 16);
            for (long at = end - table; at >= 0 && at + 46 <= end;)
            {
                int i = (int)at, n = BitConverter.ToUInt16(tail, i + 28);
                if (Encoding.UTF8.GetString(tail, i + 46, n) != wanted) { at += 46 + n + BitConverter.ToUInt16(tail, i + 30) + BitConverter.ToUInt16(tail, i + 32); continue; }
                int method = BitConverter.ToUInt16(tail, i + 10), packed = checked((int)BitConverter.ToUInt32(tail, i + 20));
                long place = start + BitConverter.ToUInt32(tail, i + 42);
                if (packed > 4000000) break;
                byte[] head = Range(url, place, 30);
                byte[] data = Range(url, place + 30 + BitConverter.ToUInt16(head, 26) + BitConverter.ToUInt16(head, 28), packed);
                if (method == 0) return Encoding.UTF8.GetString(data);
                using (var reader = new StreamReader(new DeflateStream(new MemoryStream(data), CompressionMode.Decompress), Encoding.UTF8)) return reader.ReadToEnd();
            }
            throw Unavailable();
        }

        static byte[] Range(string url, long from, int length)
        {
            var request = Request(url);
            request.AddRange(from, from + length - 1);
            try
            {
                using (var response = (HttpWebResponse)request.GetResponse()) using (var stream = response.GetResponseStream())
                {
                    if (response.StatusCode != HttpStatusCode.PartialContent) throw Unavailable();
                    var data = new byte[length];
                    for (int have = 0, n; have < length; have += n) if ((n = stream.Read(data, have, length - have)) <= 0) throw Unavailable();
                    return data;
                }
            }
            catch (WebException) { throw Unavailable(); }
        }

        // ---------------------------------------------------------------- common

        static HttpWebRequest Request(string url)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.AllowAutoRedirect = false;
            request.Timeout = request.ReadWriteTimeout = 20000;
            return request;
        }
        static Exception Unavailable() { return new IOException(L.T("Сервер голосов недоступен. Проверьте интернет или попробуйте позже.")); }
        public static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = 20000000 }; }

        static string Mark(List<Package> files) { return string.Join("+", files.Select(p => p.FileId)); }
        /// <summary>Editions that did not speak with this engine: "version|edition|edition|".</summary>
        static string Unfit
        {
            get
            {
                string start = SpeechEngine.Current + "|";
                using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey))
                {
                    string all = key == null ? null : key.GetValue("Unfit") as string;
                    return all != null && all.StartsWith(start, StringComparison.Ordinal) ? all : start;
                }
            }
            set { using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey)) key.SetValue("Unfit", value); }
        }
    }
}
