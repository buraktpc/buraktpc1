// Classic word ladder (a separate puzzle mode from the letter wheel):
// go from a start word to an end word, changing exactly one letter per step,
// every step being a dictionary word of the same length.
using System;
using System.Collections.Generic;
using System.Linq;

namespace KelimeZirvesi.Core
{
    public enum StepResult { Ok, NotOneLetter, NotAWord, AlreadyUsed, Solved, WrongLength }

    public class ClassicLadder
    {
        public readonly string Start, End;
        public readonly Lang Lang;
        readonly HashSet<string> dict;
        public readonly List<string> Path = new List<string>();
        public int Par { get; }

        public ClassicLadder(string start, string end, Lang lang, HashSet<string> dictionary)
        {
            Lang = lang; dict = dictionary;
            Start = TextUtil.Normalize(start, lang); End = TextUtil.Normalize(end, lang);
            Path.Add(Start);
            var best = Solve(Start, End, dict);
            Par = best == null ? -1 : best.Count - 1;
        }

        public string Current => Path[Path.Count - 1];
        public bool Solved => Current == End;

        public static bool OneLetterApart(string a, string b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i] && ++diff > 1) return false;
            return diff == 1;
        }

        public StepResult Step(string raw)
        {
            string w = TextUtil.Normalize(raw, Lang);
            if (w.Length != Current.Length) return StepResult.WrongLength;
            if (!OneLetterApart(Current, w)) return StepResult.NotOneLetter;
            if (Path.Contains(w)) return StepResult.AlreadyUsed;
            if (!dict.Contains(w) && w != End) return StepResult.NotAWord;
            Path.Add(w);
            return w == End ? StepResult.Solved : StepResult.Ok;
        }

        public bool Undo() { if (Path.Count <= 1) return false; Path.RemoveAt(Path.Count - 1); return true; }

        /// Shortest path (BFS) or null; used by the level validator and the hint button.
        public static List<string> Solve(string start, string end, HashSet<string> dict)
        {
            if (start.Length != end.Length) return null;
            var words = new HashSet<string>(dict.Where(w => w.Length == start.Length)) { end };
            var prev = new Dictionary<string, string> { [start] = null };
            var q = new Queue<string>(); q.Enqueue(start);
            // letters seen at each position bound the neighbourhood
            var alphabet = words.SelectMany(w => w).Distinct().ToArray();
            while (q.Count > 0)
            {
                string cur = q.Dequeue();
                if (cur == end) break;
                var arr = cur.ToCharArray();
                for (int i = 0; i < arr.Length; i++)
                {
                    char o = arr[i];
                    foreach (char c in alphabet)
                    {
                        if (c == o) continue;
                        arr[i] = c;
                        string n = new string(arr);
                        if (words.Contains(n) && !prev.ContainsKey(n)) { prev[n] = cur; q.Enqueue(n); }
                    }
                    arr[i] = o;
                }
            }
            if (!prev.ContainsKey(end)) return null;
            var path = new List<string>();
            for (string c = end; c != null; c = prev[c]) path.Insert(0, c);
            return path;
        }

        /// Next word on a shortest route from the current word (hint).
        public string HintNext() { var p = Solve(Current, End, dict); return p != null && p.Count > 1 ? p[1] : null; }
    }
}
