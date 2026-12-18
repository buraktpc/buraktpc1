// Interface strings (exported from the web version's src/i18n.ts into Resources/Strings).
using System;
using System.Collections.Generic;

namespace KelimeZirvesi.Core
{
    public static class Strings
    {
        /// Supplies the JSON text of strings-<lang>.json.
        public static Func<Lang, string> Source;
        public static Lang Ui = Lang.tr;
        static readonly Dictionary<Lang, Dictionary<string, object>> cache = new Dictionary<Lang, Dictionary<string, object>>();

        static Dictionary<string, object> Dict(Lang l)
        {
            if (!cache.TryGetValue(l, out var d))
            {
                string json = Source?.Invoke(l);
                d = json != null ? (Dictionary<string, object>)MiniJson.Parse(json) : new Dictionary<string, object>();
                cache[l] = d;
            }
            return d;
        }

        static object Find(Lang l, string key)
        {
            object cur = Dict(l);
            foreach (var part in key.Split('.'))
            {
                if (!(cur is Dictionary<string, object> d) || !d.TryGetValue(part, out cur)) return null;
            }
            return cur;
        }

        /// Looks a key up ("level", "diff.easy") in the interface language, then English, then the key itself.
        public static string Get(string key) => Get(Ui, key);
        public static string Get(Lang l, string key) => Find(l, key) as string ?? Find(Lang.en, key) as string ?? key;

        public static string[] Array(string key)
        {
            var list = (Find(Ui, key) ?? Find(Lang.en, key)) as List<object>;
            if (list == null) return new string[0];
            var a = new string[list.Count];
            for (int i = 0; i < a.Length; i++) a[i] = list[i] as string ?? "";
            return a;
        }

        public static string Fmt(string key, object n) => Get(key).Replace("{n}", Convert.ToString(n, System.Globalization.CultureInfo.InvariantCulture));
    }
}
