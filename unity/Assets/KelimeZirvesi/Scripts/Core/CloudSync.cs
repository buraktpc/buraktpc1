// Decides between the save on this phone and the one in the player's cloud (engine independent, unit-tested).
// Saves are never mixed, that would duplicate coins: one side wins as a whole. Every finished level
// leaves a unique "run:" key, so it is known whether one save simply continues the other.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace KelimeZirvesi.Core
{
    public enum CloudChoice { Upload, Restore, Ask }

    public static class CloudSync
    {
        const string RunKey = "run:", PurchaseKey = "play:";

        /// The save inside a KZ1 code, or null when it is empty or damaged.
        public static SaveData Read(string code)
        {
            var parts = (code ?? "").Trim().Split(new[] { '.' }, 3);
            if (parts.Length != 3 || parts[0] != "KZ1") return null;
            try
            {
                string json = Encoding.UTF8.GetString(Convert.FromBase64String(parts[2]));
                return SaveStore.Checksum(json) == parts[1] ? SaveData.FromJson(json) : null;
            }
            catch { return null; }
        }

        public static int Levels(SaveData d) => d.stars.Values.Sum(s => s.Count(e => e.Value > 0));

        /// Orders saves for Google Play when two phones wrote at the same time.
        public static long Progress(SaveData d) => Levels(d) * 100000000L + (long)Math.Min(99999999, d.stats.playSeconds);

        public static CloudChoice Decide(SaveData local, SaveData cloud)
        {
            if (cloud == null) return CloudChoice.Upload;
            var here = Runs(local);
            var there = Runs(cloud);
            bool cloudContinues = here.IsSubsetOf(there), localContinues = there.IsSubsetOf(here);
            if (cloudContinues && localContinues)
                return cloud.stats.playSeconds > local.stats.playSeconds ? CloudChoice.Restore : CloudChoice.Upload;
            if (localContinues) return CloudChoice.Upload;
            // a fresh install has nothing to lose
            return cloudContinues || Levels(local) == 0 ? CloudChoice.Restore : CloudChoice.Ask;
        }

        static HashSet<string> Runs(SaveData d) => new HashSet<string>(d.grants.Where(g => g.StartsWith(RunKey, StringComparison.Ordinal)));

        /// Paid diamonds must survive whichever save wins: copies purchases only `from` knows about into `to`.
        public static int CarryPurchases(SaveData from, SaveData to)
        {
            int carried = 0;
            to.quizSolved = Math.Max(to.quizSolved, from.quizSolved);   // question mode progress survives too
            foreach (var e in from.ledger.Where(e => e.key != null && e.amount > 0 && e.key.StartsWith(PurchaseKey, StringComparison.Ordinal)).ToList())
            {
                if (!to.grants.Add(e.key)) continue;
                to.diamonds = (int)Math.Min(int.MaxValue, (long)to.diamonds + e.amount);
                to.ledger.Add(new LedgerEntry { time = e.time, item = e.item, amount = e.amount, after = to.diamonds, reason = e.reason, key = e.key });
                carried += e.amount;
            }
            return carried;
        }
    }
}
