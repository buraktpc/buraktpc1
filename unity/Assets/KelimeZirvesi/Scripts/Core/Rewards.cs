// All economy/progression mutations (port of src/app/rewards.ts).
using System;
using System.Linq;

namespace KelimeZirvesi.Core
{
    public class Rewards
    {
        readonly SaveStore store;
        public event Action<AchievementDef> AchievementUnlocked;
        public Rewards(SaveStore store) { this.store = store; }
        SaveData D => store.Data;

        void Quest(string kind, int n = 1)
        {
            store.RollDaily();
            foreach (var q in D.quests) if (q.kind == kind) q.progress = Math.Min(q.target, q.progress + n);
        }

        public void WordFound(string word, Lang lang)
        {
            store.Update(d => { d.stats.wordsFound++; if (!d.collection[lang].Contains(word)) d.collection[lang].Add(word); Quest("words"); });
            CheckAchievements();
        }
        public int BonusFound(string word, Lang lang)
        {
            store.Update(d => { d.stats.bonusWords++; d.coins += Progression.BonusWordCoins; if (!d.collection[lang].Contains(word)) d.collection[lang].Add(word); Quest("bonus"); });
            CheckAchievements();
            return Progression.BonusWordCoins;
        }
        public void HintUsed() => store.Update(d => { d.stats.hintsUsed++; Quest("hints"); });
        public void Mistake() => store.Update(d => d.stats.mistakes++);
        public void AddPlayTime(double sec) => D.stats.playSeconds += sec;

        public bool Spend(int n)
        {
            if (D.coins < n) return false;
            store.Update(d => d.coins -= n);
            return true;
        }
        public void Earn(int n) => store.Update(d => d.coins += n);

        /// Records stars (keeps best) and pays coins.
        public (int coins, bool firstClear) LevelComplete(Lang lang, int id, int stars, int words)
        {
            int prev = D.stars[lang].TryGetValue(id, out var p) ? p : 0;
            bool first = prev == 0;
            int coins = Progression.LevelReward(words, stars, first);
            store.Update(d => {
                d.stars[lang][id] = Math.Max(prev, stars);
                d.coins += coins;
                d.stats.levelsCompleted++;
                if (stars == 3) { d.stats.perfectLevels++; Quest("stars3"); }
                Quest("levels");
            });
            CheckAchievements();
            return (coins, first);
        }

        /// Saves the time if it beats the record; returns (isRecord, previous ms or -1).
        public (bool record, long prev) RecordTime(Lang lang, int id, double seconds)
        {
            string key = $"{lang}:{id}";
            long ms = (long)Math.Round(seconds * 1000);
            long prev = D.bestTimes.TryGetValue(key, out var v) ? v : -1;
            bool rec = prev < 0 || ms < prev;
            if (rec) store.Update(d => d.bestTimes[key] = ms);
            return (rec, prev);
        }

        public int ClaimQuest(int i)
        {
            if (i < 0 || i >= D.quests.Count) return 0;
            var q = D.quests[i];
            if (q.claimed || q.progress < q.target) return 0;
            store.Update(d => { q.claimed = true; d.coins += q.reward; });
            return q.reward;
        }

        /// Login calendar: day index (0-6) available to claim today, or -1.
        public int LoginAvailable()
        {
            var l = D.login;
            string t = Progression.TodayKey();
            if (l.claimedDate == t) return -1;
            bool consecutive = !string.IsNullOrEmpty(l.last) && Progression.DaysBetween(l.last, t) == 1;
            return consecutive ? l.streak % Progression.LoginRewards.Length : 0;
        }
        public int ClaimLogin()
        {
            int day = LoginAvailable();
            if (day < 0) return 0;
            int reward = Progression.LoginRewards[day];
            store.Update(d => {
                string t = Progression.TodayKey();
                d.login.streak = day == 0 ? 1 : d.login.streak + 1;
                d.login.last = t; d.login.claimedDate = t;
                d.coins += reward;
                d.stats.bestStreak = Math.Max(d.stats.bestStreak, d.login.streak);
            });
            CheckAchievements();
            return reward;
        }

        public static string ChestKey(Lang lang, int n) => $"{lang}:{n}";
        public (int coins, string item) ClaimChest(Lang lang, int n)
        {
            string key = ChestKey(lang, n);
            if (D.chests.Contains(key)) return (0, null);
            int coins = Progression.ChestReward(n);
            // Every second chest also grants a free cosmetic the player doesn't own yet.
            var free = n % 2 == 0 ? Catalog.Items.FirstOrDefault(i => i.price > 0 && i.price <= 300 && !D.owned.Contains(i.id)) : null;
            store.Update(d => { d.chests.Add(key); d.coins += coins; if (free != null) d.owned.Add(free.id); });
            return (coins, free?.id);
        }

        public bool Buy(string id)
        {
            var it = Catalog.Get(id);
            if (D.owned.Contains(id)) return true;
            if (!Spend(it.price)) return false;
            store.Update(d => { d.owned.Add(id); d.stats.itemsBought++; d.equipped[it.cat] = id; });
            CheckAchievements();
            return true;
        }
        public void Equip(string id)
        {
            var it = Catalog.Get(id);
            if (!D.owned.Contains(id)) return;
            store.Update(d => d.equipped[it.cat] = id);
        }

        public int MaxLevelAnyLang() => TextUtil.Langs.Max(l => store.MaxCompleted(l));

        public void CheckAchievements()
        {
            int max = MaxLevelAnyLang();
            foreach (var a in Progression.Achievements)
            {
                if (D.achievements.Contains(a.id) || a.check(D.stats, max) < 1) continue;
                store.Update(s => { s.achievements.Add(a.id); s.coins += a.reward; });
                AchievementUnlocked?.Invoke(a);
            }
        }
    }
}
