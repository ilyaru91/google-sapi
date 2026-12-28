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

        public static List<Entry> Load()
        {
            var list = new List<Entry>();
            if (!File.Exists(FileName)) return list;
            var data = (Dictionary<string, object>)Online.Json().DeserializeObject(File.ReadAllText(FileName));
            foreach (Dictionary<string, object> e in (object[])data["entries"])
                list.Add(new Entry { From = (string)e["from"], To = (string)e["to"], Word = (bool)e["word"], Case = (bool)e["case"] });
            return Sorted(list);
        }

        public static List<Entry> Sorted(IEnumerable<Entry> list) { return list.OrderBy(e => e.From, StringComparer.CurrentCultureIgnoreCase).ToList(); }

        public static void Save(IEnumerable<Entry> list)
        {
            Directory.CreateDirectory(Folder);
            var data = new Dictionary<string, object> { { "entries", list.Select(e => new Dictionary<string, object> { { "from", e.From }, { "to", e.To }, { "word", e.Word }, { "case", e.Case } }).ToList() } };
            // Written beside and then put in place, so that nobody reads half of it.
            string fresh = FileName + ".new";
            File.WriteAllText(fresh, Online.Json().Serialize(data), new UTF8Encoding(false));
            if (File.Exists(FileName)) File.Replace(fresh, FileName, null); else File.Move(fresh, FileName);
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
