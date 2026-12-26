using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace GoogleSapi.Manager
{
    sealed class Release
    {
        public Version Version;
        public string Url, Sha256;
        public long Size;
    }

    /// <summary>New versions come from the releases page on GitHub.</summary>
    static class Updater
    {
        const string Latest = "repos/ilyaru91/google-sapi/releases/latest";
        static readonly string Folder = Path.Combine(Path.GetDirectoryName(Core.Staging), "update");
        static readonly Version mine = Assembly.GetExecutingAssembly().GetName().Version;

        public static Version Mine { get { return mine; } }
        public static string Short(Version v) { return v.ToString(v.Build > 0 ? 3 : 2); }

        /// <summary>The newest release, or null if it is not newer than this program.</summary>
        public static Release Check()
        {
            var release = Parse(ReadLatest());
            return release.Version > Mine ? release : null;
        }

        static Release Parse(string json)
        {
            var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            var tag = Regex.Match((string)data["tag_name"], @"^v(\d+)\.(\d+)(?:\.(\d+))?$");
            if (!tag.Success) throw Incomplete();
            var release = new Release { Version = new Version(int.Parse(tag.Groups[1].Value), int.Parse(tag.Groups[2].Value),
                tag.Groups[3].Success ? int.Parse(tag.Groups[3].Value) : 0, 0) };
            foreach (Dictionary<string, object> a in ((System.Collections.IEnumerable)data["assets"]))
            {
                if (!Regex.IsMatch((string)a["name"], @"^GoogleSapi-Setup-[0-9.]+\.exe$")) continue;
                object digest;
                a.TryGetValue("digest", out digest);
                var hash = Regex.Match(digest as string ?? "", "^sha256:([0-9a-f]{64})$");
                if (!hash.Success) throw Incomplete();
                release.Url = (string)a["browser_download_url"];
                release.Size = Convert.ToInt64(a["size"]);
                release.Sha256 = hash.Groups[1].Value;
                return release;
            }
            throw Incomplete();
        }

        static Exception Incomplete() { return new InvalidDataException(L.T("В обновлении не хватает нужных данных, оно не установлено.")); }
        static Exception Unavailable() { return new IOException(L.T("Страница обновлений недоступна. Проверьте интернет или попробуйте позже.")); }

        /// <summary>Downloads and checks. Returns the path of the new installer.</summary>
        public static string Fetch(Release r, Action<int> progress)
        {
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            Directory.CreateDirectory(Folder);
            string setup = Path.Combine(Folder, "GoogleSapi-Setup.exe");
            using (var response = Open(r)) using (var source = response.GetResponseStream()) using (var target = File.Create(setup))
            {
                var buffer = new byte[131072];
                long have = 0;
                for (int n; (n = source.Read(buffer, 0, buffer.Length)) > 0;)
                {
                    have += n;
                    if (have > r.Size) throw new InvalidDataException(L.T("Файл больше, чем должен быть."));
                    target.Write(buffer, 0, n);
                    progress((int)(have * 100 / r.Size));
                }
            }
            using (var stream = File.OpenRead(setup)) using (var sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() != r.Sha256)
                    throw new InvalidDataException(L.T("Файл скачался с ошибкой. Попробуйте ещё раз."));
            var info = FileVersionInfo.GetVersionInfo(setup);
            if (new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart) != r.Version) throw Incomplete();
            return setup;
        }

        public static void Clean()
        {
            try { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        // ---------------------------------------------------------------- GitHub

        static HttpWebRequest Request(string url)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "GoogleSapi-Updater";
            request.Timeout = request.ReadWriteTimeout = 20000;
            return request;
        }

        static string ReadLatest()
        {
            try
            {
                var request = Request("https://api.github.com/" + Latest);
                request.Accept = "application/vnd.github+json";
                using (var response = request.GetResponse()) using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) return reader.ReadToEnd();
            }
            catch (WebException) { throw Unavailable(); }
        }

        static WebResponse Open(Release r)
        {
            if (!r.Url.StartsWith("https://github.com/ilyaru91/google-sapi/releases/download/", StringComparison.Ordinal))
                throw new InvalidDataException(L.T("Неожиданный адрес для скачивания."));
            try { return Request(r.Url).GetResponse(); }
            catch (WebException) { throw Unavailable(); }
        }
    }
}
