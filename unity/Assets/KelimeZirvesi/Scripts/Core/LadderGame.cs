// Pure game state for one ladder level (port of src/core/ladder.ts).
using System;
using System.Collections.Generic;
using System.Linq;

namespace KelimeZirvesi.Core
{
    public enum SubmitKind { Target, Bonus, Already, AlreadyBonus, Short, Wrong }

    public class SubmitResult
    {
        public SubmitKind kind;
        public int index = -1, climbFrom, climbTo, heartsLeft;
        public bool complete, failed;
        public string word;
    }

    public class Reveal { public int index, pos; public SubmitResult solved; }
    public class Suggestion { public int index, pos, wheelSlot; public string letter; }

    /// Rungs are numbered from the bottom (0). The climber stands on rung `Climbed`
    /// (-1 = ground) and only advances through contiguous solved rungs.
    public class LadderGame
    {
        public readonly LevelData Level;
        public readonly Lang Lang;
        public readonly string[] Words;
        public readonly bool[] Found;
        public readonly HashSet<int>[] Revealed;
        public readonly HashSet<string> BonusFound = new HashSet<string>();
        public bool Relaxed;
        public int Climbed = -1, Hearts, Mistakes, HintsUsed, FreeHints;
        readonly HashSet<string> bonus;

        public LadderGame(LevelData level, Lang lang)
        {
            Level = level; Lang = lang;
            Words = level.words.ToArray();
            Found = new bool[Words.Length];
            Revealed = Words.Select(_ => new HashSet<int>()).ToArray();
            Hearts = level.hearts; FreeHints = level.freeHints;
            bonus = new HashSet<string>(level.bonus ?? new string[0]);
        }

        public bool Complete => Found.All(f => f);
        public bool Failed => Hearts <= 0 && !Complete;
        public int FoundCount => Found.Count(f => f);
        /// Lowest unsolved rung – the one hints act on.
        public int Active => Array.IndexOf(Found, false);

        public SubmitResult Submit(string raw)
        {
            string word = TextUtil.Normalize(raw, Lang);
            if (word.Length < 3) return new SubmitResult { kind = SubmitKind.Short };
            int index = Array.IndexOf(Words, word);
            if (index >= 0)
                return Found[index] ? new SubmitResult { kind = SubmitKind.Already, index = index } : Solve(index);
            if (bonus.Contains(word))
            {
                if (!BonusFound.Add(word)) return new SubmitResult { kind = SubmitKind.AlreadyBonus };
                return new SubmitResult { kind = SubmitKind.Bonus, word = word };
            }
            Mistakes++;
            if (!Relaxed) Hearts = Math.Max(0, Hearts - 1);
            return new SubmitResult { kind = SubmitKind.Wrong, heartsLeft = Hearts, failed = Failed };
        }

        SubmitResult Solve(int index)
        {
            Found[index] = true;
            for (int i = 0; i < Words[index].Length; i++) Revealed[index].Add(i);
            int from = Climbed;
            while (Climbed + 1 < Words.Length && Found[Climbed + 1]) Climbed++;
            return new SubmitResult { kind = SubmitKind.Target, index = index, climbFrom = from, climbTo = Climbed, complete = Complete };
        }

        /// Reveal the next hidden letter (left to right) of the active rung.
        public Reveal RevealLetter()
        {
            int index = Active;
            if (index < 0) return null;
            int pos = 0;
            while (Revealed[index].Contains(pos)) pos++;
            Revealed[index].Add(pos);
            HintsUsed++;
            var r = new Reveal { index = index, pos = pos };
            if (Revealed[index].Count == Words[index].Length) r.solved = Solve(index);
            return r;
        }

        /// Place a collected joker letter in the first hidden slot holding it (active rung first).
        public Reveal PlaceLetter(string ch)
        {
            int active = Active;
            var order = Enumerable.Range(0, Words.Length).Where(i => !Found[i]).OrderBy(i => i == active ? -1 : i).ToList();
            foreach (int index in order)
            {
                string w = Words[index];
                for (int pos = 0; pos < w.Length; pos++)
                {
                    if (w[pos].ToString() != ch || Revealed[index].Contains(pos)) continue;
                    Revealed[index].Add(pos);
                    var r = new Reveal { index = index, pos = pos };
                    if (Revealed[index].Count == w.Length) r.solved = Solve(index);
                    return r;
                }
            }
            return null;
        }

        /// Magnifier: one hidden letter in each unsolved rung (the active one first), at most `rungs`.
        /// Counts as a single hint. Returns an empty list when nothing is left to reveal.
        public List<Reveal> RevealAcross(int rungs)
        {
            var list = new List<Reveal>();
            int active = Active;
            if (active < 0) return list;
            var order = Enumerable.Range(0, Words.Length).Where(i => !Found[i]).OrderBy(i => i == active ? -1 : i).Take(Math.Max(1, rungs)).ToList();
            foreach (int index in order)
            {
                if (Found[index]) continue;
                var hidden = Enumerable.Range(0, Words[index].Length).Where(p => !Revealed[index].Contains(p)).ToList();
                if (hidden.Count == 0) continue;
                int pos = hidden[(hidden.Count - 1) / 2];   // from the middle: a different letter than the bulb gives
                Revealed[index].Add(pos);
                var r = new Reveal { index = index, pos = pos };
                if (Revealed[index].Count == Words[index].Length) r.solved = Solve(index);
                list.Add(r);
            }
            if (list.Count > 0) HintsUsed++;
            return list;
        }

        public Reveal RevealFirst()
        {
            int index = Active;
            if (index < 0 || Revealed[index].Contains(0)) return null;
            Revealed[index].Add(0);
            HintsUsed++;
            return new Reveal { index = index, pos = 0 };
        }

        public Suggestion Suggest()
        {
            int index = Active;
            if (index < 0) return null;
            string w = Words[index];
            int pos = 0;
            while (pos < w.Length && Revealed[index].Contains(pos)) pos++;
            if (pos >= w.Length) return null;
            HintsUsed++;
            string letter = w[pos].ToString();
            return new Suggestion { index = index, pos = pos, letter = letter, wheelSlot = Array.IndexOf(Level.letters, letter) };
        }

        public SubmitResult AutoComplete()
        {
            int index = Active;
            if (index < 0) return null;
            HintsUsed++;
            return Solve(index);
        }

        public void AddHearts(int n) => Hearts += n;

        /// 3 stars: flawless; 2: ≤2 mistakes and ≤1 hint; otherwise 1.
        public int Stars() => Mistakes == 0 && HintsUsed == 0 ? 3 : Mistakes <= 2 && HintsUsed <= 1 ? 2 : 1;

        /// Joker letters wait on every other ladder: letters of words further up.
        public static List<KeyValuePair<int, string>> Jokers(string[] words, int levelId)
        {
            var list = new List<KeyValuePair<int, string>>();
            for (int k = 1; k < words.Length; k++)
            {
                if ((k + levelId) % 2 != 0) continue;
                string src = words[Math.Min(words.Length - 1, k + 1)];
                list.Add(new KeyValuePair<int, string>(k, src[(levelId * 3 + k) % src.Length].ToString()));
            }
            return list;
        }
    }
}
