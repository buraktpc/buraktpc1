// Daily quests, login calendar, achievements and level rewards (port of src/core/progression.ts).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace KelimeZirvesi.Core
{
    [Serializable]
    public class QuestState { public string kind; public int target, reward, progress; public bool claimed; public string item = "coins"; }

    [Serializable]
    public class Stats
    {
        public int wordsFound, levelsCompleted, bonusWords, hintsUsed, mistakes, perfectLevels, itemsBought, bestStreak, noHintLevels, chestsOpened;
        public long coinsEarned, diamondsEarned;
        public double playSeconds;
    }

    public class AchievementDef
    {
        public string id, icon; public int reward;
        public Func<Stats, int, double> check;   // (stats, maxLevel) → 0..1
    }

    public static class Progression
    {
        static readonly (string kind, int target, int reward)[] QuestPool = {
            ("words", 15, 40), ("words", 30, 80), ("levels", 3, 60), ("levels", 5, 100), ("stars3", 2, 70), ("bonus", 3, 50), ("hints", 1, 20),
        };
        public static readonly int[] LoginRewards = { 25, 40, 60, 80, 100, 150, 250 };
        public const int BonusWordCoins = 2;
        public const int ChestEvery = 6;
        public static int ChestReward(int n) => 60 + n * 15;

        /// Overridable clock for tests.
        public static Func<DateTime> Now = () => DateTime.Now;
        public static string TodayKey() => TodayKey(Now());
        public static string TodayKey(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        public static int DaysBetween(string a, string b) =>
            (int)Math.Round((DateTime.ParseExact(b, "yyyy-MM-dd", CultureInfo.InvariantCulture) - DateTime.ParseExact(a, "yyyy-MM-dd", CultureInfo.InvariantCulture)).TotalDays);

        /// Three quests of different kinds chosen deterministically from the date (same as the web build).
        public static List<QuestState> QuestsFor(string date)
        {
            uint h = 0;
            foreach (char c in date) h = unchecked(h * 31 + c);
            var picked = new List<QuestState>();
            var kinds = new HashSet<string>();
            for (int i = 0; picked.Count < 3 && i < 50; i++)
            {
                h = unchecked(h * 1103515245u + 12345u);
                var q = QuestPool[h % (uint)QuestPool.Length];
                if (!kinds.Add(q.kind)) continue;
                picked.Add(new QuestState { kind = q.kind, target = q.target, reward = q.reward });
            }
            return picked;
        }

        static double R(double v, double t) => Math.Min(1, v / t);
        public static readonly AchievementDef[] Achievements = {
            new AchievementDef { id = "first_step", icon = "boot", reward = 25, check = (s, m) => R(s.levelsCompleted, 1) },
            new AchievementDef { id = "climber10", icon = "climb", reward = 75, check = (s, m) => R(s.levelsCompleted, 10) },
            new AchievementDef { id = "world1", icon = "peak", reward = 150, check = (s, m) => R(m, 12) },
            new AchievementDef { id = "world3", icon = "desert", reward = 300, check = (s, m) => R(m, 36) },
            new AchievementDef { id = "all_worlds", icon = "cloud", reward = 1000, check = (s, m) => R(m, 60) },
            new AchievementDef { id = "words100", icon = "book", reward = 100, check = (s, m) => R(s.wordsFound, 100) },
            new AchievementDef { id = "words300", icon = "books", reward = 250, check = (s, m) => R(s.wordsFound, 300) },
            new AchievementDef { id = "bonus10", icon = "gem", reward = 80, check = (s, m) => R(s.bonusWords, 10) },
            new AchievementDef { id = "perfect5", icon = "star", reward = 120, check = (s, m) => R(s.perfectLevels, 5) },
            new AchievementDef { id = "shopper", icon = "bag", reward = 50, check = (s, m) => R(s.itemsBought, 1) },
            new AchievementDef { id = "streak7", icon = "calendar", reward = 200, check = (s, m) => R(s.bestStreak, 7) },
        };

        /// Coins for finishing a level; repeats pay a third.
        public static int LevelReward(int wordCount, int stars, bool firstClear)
        {
            int b = 10 + wordCount * 4 + stars * 5;
            return firstClear ? b : (int)Math.Ceiling(b / 3.0);
        }
    }
}
