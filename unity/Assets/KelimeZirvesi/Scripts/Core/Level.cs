// Level data and validation (port of src/core/levelValidate.ts + levels.ts).
using System;
using System.Collections.Generic;
using System.Linq;

namespace KelimeZirvesi.Core
{
    [Serializable]
    public class LevelData
    {
        public int id;
        public int world;
        public string difficulty;   // tutorial | easy | medium | hard
        public string[] letters;
        public string[] words;      // bottom → top
        public string[] bonus;
        public int hearts;
        public int freeHints;
    }

    public static class Levels
    {
        public const int PerWorld = 12;
        public const int WorldCount = 5;
        static readonly Dictionary<Lang, List<LevelData>> sets = new Dictionary<Lang, List<LevelData>>();
        /// Supplies the JSON text of levels-<lang>.json (Resources in Unity, files in tests).
        public static Func<Lang, string> Source;

        public static List<LevelData> Get(Lang l)
        {
            if (sets.TryGetValue(l, out var s)) return s;
            string json = Source?.Invoke(l);
            if (json == null) return l == Lang.tr ? new List<LevelData>() : Get(Lang.tr);
            s = Parse(json);
            sets[l] = s;
            return s;
        }
        public static LevelData Level(Lang l, int id) { var s = Get(l); return s[Math.Max(0, Math.Min(s.Count - 1, id - 1))]; }
        public static int WorldOf(int id) => Math.Min(WorldCount - 1, (id - 1) / PerWorld);

        public static List<LevelData> Parse(string json)
        {
            var list = new List<LevelData>();
            foreach (var o in (List<object>)MiniJson.Parse(json))
            {
                var d = (Dictionary<string, object>)o;
                string[] arr(string k) => ((List<object>)d[k]).Select(x => (string)x).ToArray();
                list.Add(new LevelData {
                    id = Convert.ToInt32(d["id"]), world = Convert.ToInt32(d["world"]), difficulty = (string)d["difficulty"],
                    letters = arr("letters"), words = arr("words"), bonus = arr("bonus"),
                    hearts = Convert.ToInt32(d["hearts"]), freeHints = Convert.ToInt32(d["freeHints"]),
                });
            }
            return list;
        }

        /// Returns problems; empty means solvable and well-formed.
        public static List<string> Validate(LevelData l)
        {
            var e = new List<string>();
            string tag = $"level {l.id}";
            if (l.letters.Length < 3 || l.letters.Length > 7) e.Add($"{tag}: wheel size {l.letters.Length}");
            if (l.words.Length < 2) e.Add($"{tag}: too few words");
            if (l.words.Distinct().Count() != l.words.Length) e.Add($"{tag}: duplicate words");
            for (int i = 0; i < l.words.Length; i++)
            {
                string w = l.words[i];
                if (w.Length < 3) e.Add($"{tag}: \"{w}\" shorter than 3");
                if (!TextUtil.CanForm(w, l.letters)) e.Add($"{tag}: \"{w}\" cannot be formed");
                if (i > 0 && !TextUtil.SharesLetter(l.words[i - 1], w)) e.Add($"{tag}: \"{l.words[i - 1]}\" and \"{w}\" share no letter");
            }
            foreach (var b in l.bonus)
            {
                if (!TextUtil.CanForm(b, l.letters)) e.Add($"{tag}: bonus \"{b}\" cannot be formed");
                if (l.words.Contains(b)) e.Add($"{tag}: bonus \"{b}\" is also a target");
            }
            if (l.hearts < 1) e.Add($"{tag}: no hearts");
            return e;
        }
    }
}
