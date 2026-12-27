using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Win32;

namespace GoogleSapi.Manager
{
    /// <summary>Codes are ISO 15924, the same as in server\languages.js.</summary>
    static class Alphabets
    {
        static readonly Dictionary<string, string> ByLanguage = new Dictionary<string, string>();
        static readonly Dictionary<string, string> Names = new Dictionary<string, string>();

        static Alphabets()
        {
            Set("Cyrl", "Кириллица", "ru uk bg sr");
            Set("Hebr", "Ивритские буквы", "he");
            Set("Arab", "Арабские буквы", "ar ur");
            Set("Grek", "Греческие буквы", "el");
            Set("Deva", "Деванагари", "hi mr ne sa brx doi kok mai");
            Set("Beng", "Бенгальские буквы", "bn as");
            Set("Guru", "Гурмукхи", "pa");
            Set("Gujr", "Гуджаратские буквы", "gu");
            Set("Orya", "Буквы ория", "or");
            Set("Taml", "Тамильские буквы", "ta");
            Set("Telu", "Буквы телугу", "te");
            Set("Knda", "Буквы каннада", "kn");
            Set("Mlym", "Буквы малаялам", "ml");
            Set("Sinh", "Сингальские буквы", "si");
            Set("Khmr", "Кхмерские буквы", "km");
            Set("Thai", "Тайские буквы", "th");
            Set("Jpan", "Японское письмо", "ja");
            Set("Kore", "Корейское письмо", "ko");
            Set("Hani", "Китайские иероглифы", "cmn yue");
            Set("Olck", "Ол-чики", "sat");
            Set("", "", "ks sd mni");                 // written in several ways, we do not guess
            Set("Latn", "Латиница", "");              // everything else
        }
        static void Set(string code, string name, string languages)
        {
            Names[code] = name;
            foreach (string l in languages.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) ByLanguage[l] = code;
        }

        public static string Name(string code) { return L.T(Names[code]); }
        /// <summary>Empty: this language cannot take part in switching.</summary>
        public static string Of(Voice v)
        {
            string code;
            return ByLanguage.TryGetValue(v.Language.Split('-')[0], out code) ? code : "Latn";
        }
    }

    /// <summary>Which voice reads which alphabet. Kept next to the chosen voice, where every program's engine reads it.</summary>
    sealed class Switching
    {
        const string SignsCode = "Zsym";
        public bool On;
        /// <summary>Reads numbers and signs. Null: the main voice does.</summary>
        public Voice Signs;
        public readonly SortedDictionary<string, Voice> Readers = new SortedDictionary<string, Voice>(StringComparer.Ordinal);

        /// <summary>From 0 to 100, for voices that do not speak at the normal rate, whether they are in use or not. The scale is in server\languages.js.</summary>
        readonly Dictionary<string, int> rates = new Dictionary<string, int>();
        public const int NormalRate = 50;
        public int Rate(Voice v) { int r; return rates.TryGetValue(v.Id, out r) ? r : NormalRate; }
        public void SetRate(Voice v, int rate) { if (rate == NormalRate) rates.Remove(v.Id); else rates[v.Id] = rate; }
        string WithRate(Voice v) { return Rate(v) == NormalRate ? v.Id : v.Id + "*" + Rate(v); }

        public static Switching Read(RegistryKey key, Catalog c)
        {
            var s = new Switching();
            if (key == null) return s;
            s.On = key.GetValue("Auto") as string == "1";
            foreach (string part in ((key.GetValue("Rates") as string) ?? "").Split('|'))
            {
                int at = part.IndexOf('*'), rate;
                if (at > 0 && int.TryParse(part.Substring(at + 1), out rate) && rate >= 0 && rate <= 100 && rate != NormalRate) s.rates[part.Substring(0, at)] = rate;
            }
            foreach (string item in ((key.GetValue("AutoVoices") as string) ?? "").Split('|'))
            {
                string part = item.Split('*')[0];
                var v = c.Voices.FirstOrDefault(x => part.EndsWith("=" + x.Id, StringComparison.Ordinal));
                if (v != null && part.StartsWith(SignsCode + "=", StringComparison.Ordinal)) s.Signs = v;
                else if (v != null && Alphabets.Of(v) != "") s.Readers[Alphabets.Of(v)] = v;
            }
            return s;
        }

        /// <summary>The main voice always reads its own alphabet. The one it replaces keeps reading its own.</summary>
        public void SetMain(Voice before, Voice now)
        {
            if (before != null && Alphabets.Of(before) != "" && !Readers.ContainsKey(Alphabets.Of(before))) Readers[Alphabets.Of(before)] = before;
            if (Alphabets.Of(now) != "") Readers[Alphabets.Of(now)] = now;
            if (Signs == now) Signs = null;
        }

        /// <summary>Drops voices that are gone, putting another one of the same alphabet in their place if there is one.</summary>
        public void Repair(Catalog c)
        {
            if (Signs != null && !Signs.Package.OnDisk) Signs = null;
            foreach (string code in Readers.Keys.ToList())
            {
                if (Readers[code].Package.OnDisk) continue;
                var other = Best(c, code);
                if (other == null) Readers.Remove(code); else Readers[code] = other;
            }
        }

        /// <summary>Gives a voice to every downloaded alphabet that has none.</summary>
        public void Fill(Catalog c)
        {
            foreach (string code in c.Voices.Where(v => v.Package.OnDisk).Select(Alphabets.Of).Distinct().Where(x => x != "" && !Readers.ContainsKey(x)).ToList())
                Readers[code] = Best(c, code);
        }

        static Voice Best(Catalog c, string code)
        {
            string own = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName + "-";
            return c.Voices.Where(v => v.Package.OnDisk && Alphabets.Of(v) == code).OrderByDescending(v => v.Language.StartsWith(own))
                .ThenByDescending(v => v.Language.StartsWith("en-")).ThenByDescending(v => v.Package.Id.EndsWith("-seanet")).FirstOrDefault();
        }

        /// <summary>What SAPI is told about the language. With switching on, all of them: otherwise it might hand foreign text to another voice.</summary>
        public string LanguageAttribute(Voice main)
        {
            var codes = new List<int> { main.Lcid };
            if (On)
                foreach (var v in new[] { main }.Concat(Readers.Values))
                {
                    codes.Add(v.Lcid);
                    try { codes.Add(CultureInfo.CreateSpecificCulture(v.Language.Split('-')[0]).LCID); } catch (CultureNotFoundException) { }
                }
            return string.Join(";", codes.Where(x => x != 0x1000 && x != 0x7F).Distinct().Select(x => x.ToString("x")));
        }

        public void Write(RegistryKey key, Voice main)
        {
            key.SetValue("Auto", On ? "1" : "0");
            key.SetValue("AutoVoices", string.Join("|", (Signs == null ? new string[0] : new[] { SignsCode + "=" + WithRate(Signs) }).Concat(Readers.Select(r => r.Key + "=" + WithRate(r.Value)))));
            key.SetValue("VoiceRate", Rate(main).ToString());
            key.SetValue("Rates", string.Join("|", rates.Select(r => r.Key + "*" + r.Value)));
            key.SetValue("Language", LanguageAttribute(main));
        }
    }
}
