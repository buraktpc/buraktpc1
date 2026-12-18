// Menu: Kelime Zirvesi > Ekonomi Testlerini Çalıştır. Checks the economy rules on an in-memory save
// (and a temporary folder for the file save), never on the player's real save.
using System;
using System.Collections.Generic;
using System.IO;
using KelimeZirvesi.Core;
using KelimeZirvesi.Game;
using UnityEditor;
using UnityEngine;

namespace KelimeZirvesi.EditorTools
{
    public static class KZEconomyTests
    {
        [MenuItem("Kelime Zirvesi/Ekonomi Testlerini Çalıştır")]
        public static string Run()
        {
            var fails = new List<string>();
            int count = 0;
            void Check(bool ok, string name) { count++; if (!ok) fails.Add(name); }

            var cfg = EconomyConfig.FromJson(Resources.Load<TextAsset>("Economy/economy")?.text);
            Check(cfg.levelCoins == 20 && cfg.bonusWordCoins == 5 && cfg.threeStarBonus == 10 && cfg.diamondsAmount == 3 && cfg.bigDiamonds == 10, "config values from economy.json");

            (SaveStore store, Wallet w, HintInventory h, RewardManager r) Fresh()
            {
                var s = new SaveStore(new MemoryStorage());
                var w = new Wallet(s);
                return (s, w, new HintInventory(w, cfg), new RewardManager(s, w, cfg));
            }

            // 1. wallet
            {
                var (s, w, _, _) = Fresh();
                int c0 = w.Coins;
                Check(w.Add(Currency.coins, 50, "test", "k1") && w.Coins == c0 + 50, "grant adds coins");
                Check(!w.Add(Currency.coins, 50, "test", "k1") && w.Coins == c0 + 50, "same key never pays twice");
                Check(!w.Spend(Currency.coins, w.Coins + 1, "test") && w.Coins == c0 + 50, "cannot spend more than the balance");
                Check(!w.Add(Currency.coins, -10, "test") && !w.Spend(Currency.coins, -10, "test"), "negative amounts refused");
                Check(w.Spend(Currency.coins, w.Coins, "test") && w.Coins == 0, "spending everything leaves exactly 0");
                Check(w.Ledger.Count == 2 && w.Ledger[1].after == 0, "every change is in the ledger");
                int changed = 0; w.Changed += (i, a, b) => changed++;
                w.Add(Currency.diamonds, 3, "test");
                Check(changed == 1 && w.Diamonds == s.Data.diamonds, "change event fired");
            }

            // 2. level rewards
            {
                var (s, w, h, r) = Fresh();
                int c0 = w.Coins;
                var a = r.LevelComplete(Lang.tr, 1, 3, 0, 2, "run1");
                Check(a.firstClear && a.Total("coins") == 40 && w.Coins == c0 + 40, "first clear: 20 + 10 no hint + 10 three stars");
                var again = r.LevelComplete(Lang.tr, 1, 3, 0, 2, "run1");
                Check(again.alreadyPaid && w.Coins == c0 + 40, "the same finish is never paid twice");
                var replay = r.LevelComplete(Lang.tr, 1, 3, 0, 2, "run2");
                Check(!replay.firstClear && replay.Total("coins") == cfg.replayCoins && w.Coins == c0 + 40 + cfg.replayCoins, "replay pays the smaller replay reward");
                var withHint = r.Preview(Lang.tr, 2, 2, 1);
                Check(withHint.Total("coins") == 20, "hint used and 2 stars: base only");
                int g0 = w.Diamonds, b0 = h.Count(HintType.bulb);
                r.LevelComplete(Lang.tr, 3, 1, 1, 3, "x");
                Check(h.Count(HintType.bulb) == b0 + 1, "level 3: one free bulb");
                r.LevelComplete(Lang.tr, 5, 1, 1, 3, "x");
                Check(w.Diamonds == g0 + 3 && h.Count(HintType.magnifier) == 1, "level 5: 3 diamonds and a magnifier");
                r.LevelComplete(Lang.tr, 10, 1, 1, 3, "x");
                Check(w.Read(Wallet.ChestItem(ChestKind.silver)) == 1 && h.Count(HintType.hammer) == 1 && w.Diamonds == g0 + 6, "level 10: chest, hammer and diamonds");
                int g1 = w.Diamonds;
                var big = r.LevelComplete(Lang.tr, 25, 1, 1, 3, "x");
                Check(w.Diamonds == g1 + 10 && w.Read(Wallet.ChestItem(ChestKind.gold)) == 1 && big.Total("diamonds") == 10, "level 25: 10 diamonds and a gold chest (not also the every-5 diamonds)");
                Check(r.Preview(Lang.tr, 21, 1, 1).Total("coins") == 24, "first-clear coins grow by 2 every 10 levels");
                int c1 = w.Coins;
                Check(r.BonusWord(Lang.tr, 1, "bil") == 5 && r.BonusWord(Lang.tr, 1, "bil") == 0 && w.Coins == c1 + 5, "a bonus word pays once per level");
            }

            // 3. hint inventory
            {
                var (s, w, h, _) = Fresh();
                int free = h.Count(HintType.bulb), c0 = w.Coins;
                Check(free == 3, "a new player starts with 3 free bulbs");
                Check(h.Use(HintType.bulb, Currency.coins) == HintUse.Free && h.Count(HintType.bulb) == free - 1 && w.Coins == c0, "free bulb used before any coins");
                h.Use(HintType.bulb, null); h.Use(HintType.bulb, null);
                Check(h.Count(HintType.bulb) == 0 && h.Use(HintType.bulb, null) == HintUse.NotEnough, "no free bulb and no payment: refused");
                Check(h.Use(HintType.bulb, Currency.coins) == HintUse.Paid && w.Coins == c0 - 25, "bought with 25 coins");
                w.Spend(Currency.coins, w.Coins, "test");
                Check(h.Use(HintType.bulb, Currency.coins) == HintUse.NotEnough && w.Coins == 0, "not enough coins: nothing taken");
                int g = w.Diamonds;
                Check(h.Use(HintType.bulb, Currency.diamonds) == HintUse.Paid && w.Diamonds == g - 2, "bought with 2 diamonds");
                h.Add(HintType.bulb, 5, "test");
                Check(h.Count(HintType.bulb) == 5, "hints add up and are kept");
            }

            // 4. save: round trip, ledger and grants survive, corrupt file falls back to the backup
            {
                string dir = Path.Combine(Path.GetTempPath(), "kz_eco_test_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                try
                {
                    var fs = new FileSaveStorage(dir);
                    var s = new SaveStore(fs); var w = new Wallet(s); var h = new HintInventory(w, cfg); var r = new RewardManager(s, w, cfg);
                    r.LevelComplete(Lang.tr, 5, 3, 0, 3, "a");
                    s.Flush();
                    w.Add(Currency.coins, 7, "test"); s.Flush();   // second write makes a backup of the first
                    var s2 = new SaveStore(new FileSaveStorage(dir)); var w2 = new Wallet(s2); var h2 = new HintInventory(w2, cfg);
                    Check(s2.Data.coins == s.Data.coins && s2.Data.diamonds == s.Data.diamonds && h2.Count(HintType.magnifier) == 1, "balances and hints reload");
                    Check(w2.Granted("level:tr:5") && s2.Data.ledger.Count == s.Data.ledger.Count, "grant keys and ledger reload");
                    Check(new RewardManager(s2, w2, cfg).LevelComplete(Lang.tr, 5, 3, 0, 3, "b").firstClear == false, "reloaded save still knows level 5 was paid");
                    File.WriteAllText(Path.Combine(dir, "save.kz"), "KZ1.broken.AAAA");
                    var s3 = new SaveStore(new FileSaveStorage(dir));
                    Check(s3.Data.stars[Lang.tr].ContainsKey(5), "corrupt save: backup restores progress");
                }
                finally { Directory.Delete(dir, true); }
            }

            string msg = fails.Count == 0 ? $"Ekonomi testleri: {count}/{count} geçti." : $"Ekonomi testleri: {count - fails.Count}/{count} geçti. Kalan: {string.Join("; ", fails)}";
            if (fails.Count == 0) Debug.Log(msg); else Debug.LogError(msg);
            return msg;
        }
    }
}
