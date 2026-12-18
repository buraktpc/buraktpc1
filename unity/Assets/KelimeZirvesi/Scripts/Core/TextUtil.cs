// Language-aware text helpers (port of src/core/text.ts). Engine-free.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace KelimeZirvesi.Core
{
    public enum Lang { tr, en, de, es, fr, it, pt, nl, pl }

    public static class TextUtil
    {
        public static readonly Lang[] Langs = { Lang.tr, Lang.en, Lang.de, Lang.es, Lang.fr, Lang.it, Lang.pt, Lang.nl, Lang.pl };

        public static readonly Dictionary<Lang, string> Names = new Dictionary<Lang, string> {
            { Lang.tr, "Türkçe" }, { Lang.en, "English" }, { Lang.de, "Deutsch" }, { Lang.es, "Español" }, { Lang.fr, "Français" },
            { Lang.it, "Italiano" }, { Lang.pt, "Português" }, { Lang.nl, "Nederlands" }, { Lang.pl, "Polski" },
        };
        static readonly Dictionary<Lang, string> Locales = new Dictionary<Lang, string> {
            { Lang.tr, "tr-TR" }, { Lang.en, "en-US" }, { Lang.de, "de-DE" }, { Lang.es, "es-ES" }, { Lang.fr, "fr-FR" },
            { Lang.it, "it-IT" }, { Lang.pt, "pt-PT" }, { Lang.nl, "nl-NL" }, { Lang.pl, "pl-PL" },
        };
        const string Latin = "abcdefghijklmnopqrstuvwxyz";
        public static readonly Dictionary<Lang, string> Alphabet = new Dictionary<Lang, string> {
            { Lang.tr, "abcçdefgğhıijklmnoöprsştuüvyz" }, { Lang.en, Latin }, { Lang.de, Latin + "äöü" }, { Lang.es, Latin + "ñ" },
            { Lang.fr, Latin }, { Lang.it, Latin }, { Lang.pt, Latin }, { Lang.nl, Latin }, { Lang.pl, Latin + "ąćęłńóśźż" },
        };

        public static bool TryParse(string s, out Lang l) => Enum.TryParse(s, out l) && Enum.IsDefined(typeof(Lang), l);

        static readonly Dictionary<Lang, CultureInfo> cultures = new Dictionary<Lang, CultureInfo>();
        public static CultureInfo Culture(Lang l)
        {
            if (!cultures.TryGetValue(l, out var c))
            {
                try { c = CultureInfo.GetCultureInfo(Locales[l]); } catch { c = CultureInfo.InvariantCulture; }
                cultures[l] = c;
            }
            return c;
        }

        // Turkish casing done by hand so it works even where ICU culture data is missing (mobile IL2CPP).
        static string Lower(string s, Lang l) => l == Lang.tr ? s.Replace('I', 'ı').Replace('İ', 'i').ToLowerInvariant() : s.ToLower(Culture(l));

        /// Lower-case, strip punctuation and reduce accents to the language's alphabet.
        public static string Normalize(string input, Lang lang)
        {
            string allowed = Alphabet[lang];
            string s = Lower(input.Normalize(NormalizationForm.FormC), lang);
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (allowed.IndexOf(c) >= 0) { sb.Append(c); continue; }
                string d = c.ToString().Normalize(NormalizationForm.FormD);
                var b = new StringBuilder();
                foreach (char x in d) if (CharUnicodeInfo.GetUnicodeCategory(x) != UnicodeCategory.NonSpacingMark) b.Append(x);
                if (b.Length == 1 && allowed.IndexOf(b[0]) >= 0) sb.Append(b[0]);
            }
            return sb.ToString();
        }

        public static string Upper(string s, Lang l) => l == Lang.tr ? s.Replace('i', 'İ').Replace('ı', 'I').ToUpperInvariant() : s.ToUpper(Culture(l));

        public static Dictionary<char, int> LetterCounts(string w)
        {
            var m = new Dictionary<char, int>();
            foreach (char c in w) m[c] = (m.TryGetValue(c, out var n) ? n : 0) + 1;
            return m;
        }

        public static bool CanForm(string word, IEnumerable<string> letters) => CanForm(word, string.Concat(letters));
        public static bool CanForm(string word, string letters)
        {
            var pool = LetterCounts(letters);
            foreach (char c in word)
            {
                if (!pool.TryGetValue(c, out var n) || n <= 0) return false;
                pool[c] = n - 1;
            }
            return true;
        }

        public static bool SharesLetter(string a, string b) { foreach (char c in a) if (b.IndexOf(c) >= 0) return true; return false; }

        /// mm:ss, or mm:ss.cc with hundredths.
        public static string FmtTime(double sec, bool cents = false)
        {
            int m = (int)Math.Floor(sec / 60), s = (int)Math.Floor(sec % 60);
            string b = $"{m:00}:{s:00}";
            return cents ? $"{b}.{(int)Math.Floor((sec % 1) * 100):00}" : b;
        }
        /// Play time: "1h 5m" or "5m".
        public static string FormatPlayTime(double sec)
        {
            int hh = (int)(sec / 3600), mm = (int)((sec % 3600) / 60);
            return hh > 0 ? $"{hh}h {mm}m" : $"{mm}m";
        }
    }
}
