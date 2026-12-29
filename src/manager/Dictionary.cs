using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace GoogleSapi.Manager
{
    sealed class Entry
    {
        public string From, To;
        public bool Word = true, Case;
        public override string ToString()
        {
            string text = To == "" ? L.F("{0}: не читать", From) : L.F("{0}: {1}", From, To);
            if (Case) text = L.F("{0}, с учётом регистра", text);
            return Word ? text : L.F("{0}, и внутри слов", text);
        }
    }

    /// <summary>The pronunciation dictionary. One for the computer, like the voice. Read by server\dictionary.js before every phrase.</summary>
    static class Pronunciation
    {
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GoogleSapi");
        static string FileName { get { return Path.Combine(Folder, "dictionary.json"); } }

        public static List<Entry> Load() { return File.Exists(FileName) ? Read(FileName) : new List<Entry>(); }

        static List<Entry> Read(string file)
        {
            var list = new List<Entry>();
            var data = (Dictionary<string, object>)Online.Json().DeserializeObject(File.ReadAllText(file));
            foreach (Dictionary<string, object> e in (object[])data["entries"])
                list.Add(new Entry { From = (string)e["from"], To = (string)e["to"], Word = (bool)e["word"], Case = (bool)e["case"] });
            return Sorted(list);
        }

        public static List<Entry> Sorted(IEnumerable<Entry> list) { return list.OrderBy(e => e.From, StringComparer.CurrentCultureIgnoreCase).ToList(); }

        /// <summary>Whether both are about the same text, so that only one of them may be in the dictionary.</summary>
        public static bool Same(Entry a, Entry b) { return string.Equals(a.From, b.From, a.Case && b.Case ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase); }

        /// <summary>Entries of an exported file, with the limits of the entry window. Null: it is not a dictionary.</summary>
        public static List<Entry> Import(string file)
        {
            try
            {
                if (new FileInfo(file).Length > 20000000) return null;
                var list = Read(file);
                foreach (var e in list) { e.From = e.From.Trim(); e.To = e.To.Trim(); }
                return list.All(e => e.From != "" && e.From.Length <= 200 && e.To.Length <= 1000) ? list : null;
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (InvalidCastException) { return null; }
            catch (KeyNotFoundException) { return null; }
            catch (NullReferenceException) { return null; }
        }

        public static void Save(IEnumerable<Entry> list)
        {
            Directory.CreateDirectory(Folder);
            // Written beside and then put in place, so that nobody reads half of it.
            string fresh = FileName + ".new";
            Write(list, fresh);
            if (File.Exists(FileName)) File.Replace(fresh, FileName, null); else File.Move(fresh, FileName);
        }

        public static void Write(IEnumerable<Entry> list, string file)
        {
            var data = new Dictionary<string, object> { { "entries", list.Select(e => new Dictionary<string, object> { { "from", e.From }, { "to", e.To }, { "word", e.Word }, { "case", e.Case } }).ToList() } };
            File.WriteAllText(file, Online.Json().Serialize(data), new UTF8Encoding(false));
        }

        /// <summary>With administrator rights: every user of the computer may change the dictionary, as they may change the voice.</summary>
        public static void Share()
        {
            var info = Directory.CreateDirectory(Folder);
            var rights = info.GetAccessControl();
            rights.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.Modify,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            info.SetAccessControl(rights);
        }
    }
}
