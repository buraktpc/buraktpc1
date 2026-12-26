// Menu: Kelime Zirvesi > Ekonomi Testlerini Çalıştır. Checks the economy rules on an in-memory save
// (and a temporary folder for the file save), never on the player's real save.
using System;
using System.Linq;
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
        /// Alcohol, violence, drug, gambling and vulgar words removed from the levels for the IARC rating.
        static readonly Dictionary<Lang, string> RatedWords = new Dictionary<Lang, string>
            {
                [Lang.tr] = "kan bar zar kurşun barı bira rakı rom uzo sake kama anal makat basur enayi",
                [Lang.en] = "war bet ale ales gin gins mead pot sot stein dram dirk dirks strafe taser armed binge binges narc pee pees hoe hoes puss gyp cretin nuder farts ante anted",
                [Lang.de] = "bier rum wein blut tod mist bar sekt hanf kot harn brau sau raub semit tot",
                [Lang.es] = "ron bar sangre tiro maldito morir gin caca mear meon moco orin ano rape sida timba vinar",
                [Lang.fr] = "vin bar tueur tir baiser peter gin ivre nue pet sein urine vinee viner aviner rot roter sabre pari sida rapt sucer rut",
                [Lang.it] = "bar gin nudo omicida peto eros mortis orgia rom ano viado orine",
                [Lang.nl] = "bar bloed pistool reet moorden mes ale cider gin pils pis plas lans moor rape sado sake weed tiet",
                [Lang.pl] = "bar piwo wino wina cholera piw gin nag nagi trup nazi arak kolt zgon goj gej porto kata winno win sracz scat",
                [Lang.pt] = "bar nua rabo tiro seio anal",
            };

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

            {
                var storage = new MemoryStorage();
                var s = new SaveStore(storage);
                var w = new Wallet(s);
                int coins = w.Coins, gems = w.Diamonds;
                Check(CommerceRewards.Deliver(s,w,"video","v1",1,out bool fresh) && fresh && w.Coins == coins + 50, "completed video");
                Check(CommerceRewards.Deliver(s,w,"video","v1",1,out fresh) && !fresh && w.Coins == coins + 50, "repeat video callback");
                Check(!CommerceRewards.Deliver(s,w,"video","v2",2,out _), "no multiplied ad reward");
                Check(!CommerceRewards.Deliver(s,w,"fake","p1",1,out _), "unknown sku");
                Check(!CommerceRewards.Deliver(s,w,"kz_gems_75","",1,out _), "empty receipt");
                Check(!CommerceRewards.Deliver(s,w,"kz_gems_25","p0",0,out _), "invalid quantity");
                Check(CommerceRewards.Deliver(s,w,"kz_gems_75","p1",2,out fresh) && fresh && w.Diamonds == gems + 150, "verified purchase");
                s = new SaveStore(storage);
                w = new Wallet(s);
                Check(CommerceRewards.Deliver(s,w,"kz_gems_75","p1",2,out fresh) && !fresh && w.Diamonds == gems + 150, "recovery before consumption");
                Check(CommerceRewards.Deliver(s,w,"kz_gems_200","p2",1,out fresh) && fresh && w.Diamonds == gems + 350, "second receipt");
            }
            {
                var (s, w, _, r) = Fresh();
                var q = new QuestManager(s,w,cfg,r);
                var now = new DateTimeOffset(2026,12,24,12,0,0,TimeSpan.Zero);
                q.Now = () => now;
                int coins = w.Coins, gems = w.Diamonds;
                Check(!q.ClaimSummit(0), "locked stop");
                q.Report("words",10);
                Check(q.SummitReady == 1 && q.ClaimSummit(0) && w.Coins == coins+40 && !q.ClaimSummit(0),"first stop once");
                q.Report("words",50);
                Check(q.SummitReady == 2 && q.ClaimSummit(1) && q.ClaimSummit(2) && w.Coins==coins+130 && w.Diamonds==gems+5,"summit rewards");
                s.Update(d => { d.relaxed=true; d.lang=Lang.fr; d.settings.sfx=false; d.settings.music=false; });
                var saved=SaveData.FromJson(s.Data.ToJson());
                Check(saved.summitWords==60 && saved.relaxed && saved.lang==Lang.fr && !saved.settings.sfx && !saved.settings.music,"preferences round trip");
                now=now.AddDays(7);
                Check(q.SummitWords==0 && q.SummitReady==0,"reset weekly");
                var level=new LevelData { hearts=3, letters=new[]{"b","e","l"}, words=new[]{"bel"} };
                var round=new LadderGame(level,Lang.tr) {Relaxed=true};
                round.Submit("elb");
                Check(round.Hearts==3 && round.Stars()==2,"relaxed mistakes still count");
                round.Relaxed=false;
                round.Submit("elb");
                Check(round.Hearts==2,"resume classic");
                foreach (var lang in new[]{Lang.tr,Lang.en,Lang.fr})
                {
                    var set=Levels.Parse(Resources.Load<TextAsset>("Levels/levels-"+lang).text);
                    var boards=new HashSet<string>();
                    foreach(int id in Enumerable.Range(61,64).Concat(new[]{500,1000,10000,1000000}))
                    {
                        var x=Levels.Expedition(set,lang,id);
                        var y=Levels.Expedition(set,lang,id);
                        boards.Add(string.Join(",",x.words));
                        Check(x.id==id && x.words.Length>=4 && Levels.Validate(x).Count==0 &&
                            x.words.SequenceEqual(y.words) && x.letters.SequenceEqual(y.letters), $"expedition {lang} {id}");
                    }
                    Check(boards.Count>=48,"variety "+lang);
                    Check(set.Count==60 && set.All(l=>Levels.Validate(l).Count==0), "solvable "+lang);
                }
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

            // 5. hint effects and the in-game shop
            {
                var lv = new LevelData { id = 1, letters = new[] { "k", "a", "l", "e", "m" }, words = new[] { "kal", "kale", "kalem" }, bonus = new string[0], hearts = 3 };
                var g = new LadderGame(lv, Lang.tr);
                var mag = g.RevealAcross(cfg.magnifierRungs);
                Check(mag.Count == 3 && mag.Select(x => x.index).Distinct().Count() == 3 && g.HintsUsed == 1, "magnifier: one letter on each of 3 rungs, one hint");
                Check(mag.All(x => g.Revealed[x.index].Count == 1), "magnifier reveals exactly one letter per rung");
                var ham = g.AutoComplete();
                Check(ham != null && ham.index == 0 && g.Found[0] && g.Active == 1, "hammer solves the active rung");
                var ham2 = g.AutoComplete();
                Check(ham2 != null && ham2.index == 1 && g.FoundCount == 2, "a second hammer solves the next rung, never the same one");
                var sg = g.Suggest();
                Check(sg != null && sg.index == 2 && sg.wheelSlot >= 0 && lv.letters[sg.wheelSlot] == sg.letter, "compass points at a wheel letter of the active word");

                var s = new SaveStore(new MemoryStorage());
                var w = new Wallet(s); var shop = new Shop(w, cfg); var h = new HintInventory(w, cfg);
                s.Update(d => { d.coins = 100; d.diamonds = 30; });
                var pack = cfg.coinPacks[0];
                int led = w.Ledger.Count;
                Check(shop.BuyCoins(pack.id) && w.Coins == 100 + pack.coins && w.Diamonds == 30 - pack.diamonds && w.Ledger.Count == led + 2, "gold pack: diamonds paid, gold received, both in the ledger");
                Check(!shop.BuyCoins(pack.id) && w.Coins == 100 + pack.coins && w.Diamonds == 30 - pack.diamonds, "gold pack without enough diamonds: nothing changes");
                Check(!shop.BuyCoins("nope"), "unknown pack refused");
                int c0 = w.Coins, m0 = h.Count(HintType.magnifier);
                Check(shop.BuyHint(HintType.magnifier, Currency.coins) && w.Coins == c0 - cfg.Price(HintType.magnifier).coins && h.Count(HintType.magnifier) == m0 + 1, "hint bought into the inventory");
                Check(!shop.BuyHint(HintType.shuffle, Currency.coins), "shuffle is free and not sold");
                s.Update(d => d.coins = 10);
                Check(!shop.BuyHint(HintType.hammer, Currency.coins) && w.Coins == 10 && h.Count(HintType.hammer) == 0, "hint without enough gold: nothing changes");
            }

            // 6. 7-day login calendar and clock protection
            {
                var s = new SaveStore(new MemoryStorage());
                var w = new Wallet(s); var h = new HintInventory(w, cfg);
                var dr = new DailyRewardManager(s, w, cfg);
                var t = new DateTimeOffset(2026, 3, 10, 9, 0, 0, TimeSpan.FromHours(3));
                dr.Now = () => t;
                int c0 = w.Coins, g0 = w.Diamonds, b0 = h.Count(HintType.bulb);
                Check(dr.Status() == LoginStatus.Available && dr.NextDay == 0, "new player: day 1 is ready");
                Check(dr.Claim() == 0 && w.Coins == c0 + 150, "day 1 pays 150 gold");
                Check(dr.Status() == LoginStatus.Claimed && dr.Claim() == -1 && w.Coins == c0 + 150, "same day: no second reward");
                t = t.AddHours(10);   // still the same date
                Check(dr.Claim() == -1, "later the same day: still nothing");
                t = t.AddDays(1);
                Check(dr.Claim() == 1 && h.Count(HintType.bulb) == b0 + 1, "day 2 pays a bulb");
                t = t.AddDays(1); dr.Claim();
                Check(w.Diamonds == g0 + 5, "day 3 pays 5 diamonds");
                // clock turned back a day: blocked until real time passes the latest time seen
                t = t.AddDays(-1).AddHours(2);
                Check(dr.Status() == LoginStatus.ClockBack && dr.Claim() == -1, "clock turned back: nothing can be claimed");
                t = t.AddDays(2);
                Check(dr.Status() == LoginStatus.Available, "clock right again: the next day opens");
                for (int i = 0; i < 4; i++) { dr.Claim(); t = t.AddDays(1); }
                Check(w.Read(Wallet.ChestItem(ChestKind.gold)) == 1 && h.Count(HintType.magnifier) == 1 && h.Count(HintType.compass) == 1, "days 5-7: two hints and the big chest");
                Check(dr.NextDay == 0 && dr.Claim() == 0, "after day 7 the calendar starts again");
                t = t.AddDays(5);
                Check(dr.NextDay == 1 && dr.Status() == LoginStatus.Available, "a missed day does not reset the calendar");
                Check(s.Data.ledger.Count(e => e.reason != null && e.reason.StartsWith("login:")) >= 9, "every login reward is in the ledger");
                // the save round trip keeps the calendar
                var s2 = new SaveStore(new MemoryStorage());
                s2.ImportCode(s.ExportCode());
                Check(s2.Data.login.day == s.Data.login.day && s2.Data.login.lastSeen == s.Data.login.lastSeen && s2.Data.login.claimedDate == s.Data.login.claimedDate, "calendar state survives save and load");
            }

            // 7. daily and weekly quests
            {
                var s = new SaveStore(new MemoryStorage());
                var w = new Wallet(s); var r = new RewardManager(s, w, cfg);
                var qm = new QuestManager(s, w, cfg, r);
                var t = new DateTimeOffset(2026, 3, 10, 9, 0, 0, TimeSpan.FromHours(3));   // a Tuesday
                qm.Now = () => t;
                var day1 = qm.Daily.Select(q => q.kind).ToList();
                Check(qm.Daily.Count == 3 && day1.Distinct().Count() == 3 && qm.Weekly.Count == 3 && qm.Weekly.Select(q => q.kind).Distinct().Count() == 3, "three daily and three weekly quests of different kinds");
                Check(QuestManager.Pick(cfg.dailyQuests, "d2026-03-10").Select(q => q.kind).SequenceEqual(day1), "the same day always gives the same quests");
                Check(!qm.Claim(false, 0) && qm.Claimable == 0, "unfinished quest cannot be claimed");
                foreach (var k in new[] { "words", "levels", "stars3", "bonus", "nohint", "hints" }) qm.Report(k, 500);
                Check(qm.Daily.All(QuestManager.Done) && qm.Weekly.All(QuestManager.Done), "progress fills the matching quests");
                int c0 = w.Coins, g0 = w.Diamonds, paid = 0;
                for (int i = 0; i < 3; i++) if (qm.Claim(false, i)) paid += qm.Daily[i].reward;
                Check(paid > 0 && w.Coins == c0 + paid, "daily quests pay gold");
                Check(!qm.Claim(false, 0) && w.Coins == c0 + paid, "a claimed quest never pays twice");
                Check(qm.ClaimAllDaily() && w.Diamonds == g0 + cfg.dailyAllAmount && !qm.ClaimAllDaily(), "all three daily quests: 3 diamonds, once");
                int g1 = w.Diamonds, c1 = w.Coins;
                for (int i = 0; i < 3; i++) qm.Claim(true, i);
                Check(w.Diamonds > g1 || w.Coins > c1, "weekly quests pay diamonds (or gold)");
                t = t.AddDays(1);
                Check(qm.Day == "2026-03-11" && qm.Daily.All(q => q.progress == 0 && !q.claimed) && qm.Weekly.All(q => q.claimed), "next day: new daily quests, the week goes on");
                t = t.AddDays(-1);
                Check(qm.Day == "2026-03-11", "clock turned back: quests do not roll back");
                t = t.AddDays(7);
                Check(qm.Weekly.All(q => q.progress == 0 && !q.claimed), "next week: new weekly quests");
                // LevelComplete and bonus words report progress
                int before = qm.Daily.Where(q => q.kind == "levels").Sum(q => q.progress);
                r.LevelComplete(Lang.tr, 1, 3, 0, 3, "q1");
                int after = qm.Daily.Where(q => q.kind == "levels").Sum(q => q.progress);
                Check(qm.Daily.All(q => q.kind != "levels") || after == before + 1, "a finished level counts for level quests");
                var s2 = new SaveStore(new MemoryStorage()); s2.ImportCode(s.ExportCode());
                Check(s2.Data.questDay == s.Data.questDay && s2.Data.dayQuests.Count == 3 && s2.Data.weekQuests[0].item == s.Data.weekQuests[0].item, "quests survive save and load");
            }

            // 8. chests: odds, opening, no double opening
            {
                foreach (ChestKind k in Enum.GetValues(typeof(ChestKind)))
                {
                    var def = cfg.chests[k];
                    Check(Math.Abs(def.table.Sum(d => def.Chance(d)) - 1) < 1e-9, "odds of the " + k + " chest add up to 100%");
                }
                var s = new SaveStore(new MemoryStorage());
                var w = new Wallet(s); var cm = new ChestManager(s, w, cfg) { Rng = new System.Random(7) };
                Check(cm.Open(ChestKind.silver) == null, "no chest: nothing opens");
                w.Grant(null, "test", (Wallet.ChestItem(ChestKind.silver), 2), (Wallet.ChestItem(ChestKind.gold), 1));
                int c0 = w.Coins, g0 = w.Diamonds;
                var prizes = cm.Open(ChestKind.gold);
                var gd = cfg.chests[ChestKind.gold];
                int coins = prizes.Where(p => p.item == "coins").Sum(p => p.amount), gems = prizes.Where(p => p.item == "diamonds").Sum(p => p.amount);
                Check(prizes != null && cm.Count(ChestKind.gold) == 0, "gold chest opened and removed");
                Check(w.Coins == c0 + coins && w.Diamonds == g0 + gems && coins >= gd.guaranteed[0].min && gems >= gd.guaranteed[1].min, "gold chest: guaranteed gold and diamonds paid");
                Check(cm.Open(ChestKind.gold) == null && w.Coins == c0 + coins, "an opened chest cannot be opened again");
                // many openings stay within the configured ranges
                bool inRange = true; var seen = new HashSet<string>();
                var big = new SaveStore(new MemoryStorage()); var bw = new Wallet(big); var bm = new ChestManager(big, bw, cfg) { Rng = new System.Random(3) };
                bw.Grant(null, "test", (Wallet.ChestItem(ChestKind.bronze), 400));
                var bd = cfg.chests[ChestKind.bronze];
                for (int i = 0; i < 400; i++)
                {
                    var pr = bm.Open(ChestKind.bronze);
                    foreach (var (item, amount) in pr) seen.Add(item);
                    int maxTotal = bd.guaranteed.Where(d => d.item == "coins").Sum(d => d.max) + bd.rolls * bd.table.Where(d => d.item == "coins").Sum(d => d.max);
                    if (pr.Where(p => p.item == "coins").Sum(p => p.amount) > maxTotal) inRange = false;
                }
                Check(inRange && bm.Count(ChestKind.bronze) == 0, "400 bronze chests: amounts within range, all used");
                Check(bd.table.All(d => seen.Contains(d.item)), "every prize in the table can actually drop");
                Check(big.Data.ledger.Count(e => e.reason == "chest:bronze" && e.item == "chest:bronze" && e.amount == -1) == 400 || big.Data.ledger.Count <= Wallet.LedgerLimit, "each opening is in the ledger");
            }

            // 9. cosmetics: defaults, buying once, wearing, save round trip
            {
                var s = new SaveStore(new MemoryStorage());
                var w = new Wallet(s); var cs = new CosmeticShop(s, w, cfg);
                foreach (var cat in CosmeticShop.Categories)
                    Check(cs.Default(cat) != null && cs.Worn(cat) == cs.Default(cat) && cs.Owns(cs.Default(cat).id), "free default worn for " + cat);
                s.Update(d => { d.coins = 0; d.diamonds = 0; });   // start from an empty purse
                Check(cs.Worn(Category.hero)?.id=="cos_guide" && cs.Worn(Category.landscape)?.id=="cos_valley","free expedition set");
                Check(!cs.Buy("cos_fox",Currency.coins) && !cs.Equip("cos_panda"),"locked heroes");
                w.Grant(null,"test",("coins",850),("diamonds",20));
                Check(cs.Buy("cos_fox",Currency.coins) && cs.Buy("cos_aurora",Currency.diamonds),"buy expedition set");
                Check(!cs.Buy("cos_fox",Currency.coins) && w.Coins==0 && w.Diamonds==0,"exact expedition cost");
                var forest = cfg.cosmetics.First(c => c.id == "cos_outfit_forest");
                Check(!cs.Buy(forest.id, Currency.coins) && !cs.Owns(forest.id), "cannot buy without enough gold");
                w.Grant(null, "test", ("coins", forest.coins + 100));
                Check(!cs.Buy(forest.id, Currency.diamonds), "not sold for diamonds: refused");
                Check(cs.Buy(forest.id, Currency.coins) && w.Coins == 100 && cs.Owns(forest.id) && cs.Worn(Category.outfit) == forest, "bought with gold, paid once and worn");
                Check(!cs.Buy(forest.id, Currency.coins) && w.Coins == 100, "an owned item is not sold again");
                Check(cs.Equip(cs.Default(Category.outfit).id) && cs.Worn(Category.outfit).id == "cos_outfit_ranger", "back to the default outfit");
                Check(!cs.Equip("cos_wheel_night") && cs.Worn(Category.wheel).id == "cos_wheel_classic", "cannot wear an item not owned");
                w.Grant(null, "test", ("diamonds", 50));
                Check(cs.Buy("cos_wheel_night", Currency.diamonds) && w.Diamonds == 15 && cs.Worn(Category.wheel).id == "cos_wheel_night", "wheel theme bought with diamonds");
                var copy = new SaveStore(new MemoryStorage()); copy.ImportCode(s.ExportCode());
                var cs2 = new CosmeticShop(copy, new Wallet(copy), cfg);
                Check(cs2.Worn(Category.hero)?.id=="cos_fox" && cs2.Worn(Category.landscape)?.id=="cos_aurora","expedition set survives save");
                Check(cs2.Owns(forest.id) && cs2.Worn(Category.wheel).id == "cos_wheel_night" && cs2.Worn(Category.outfit).id == "cos_outfit_ranger", "cosmetics survive save/load");
                s.Update(d => d.equipped[Category.backpack] = "pack_golden");   // an old web id
                Check(cs.Worn(Category.backpack).id == "cos_pack_classic", "unknown worn id falls back to the default");
                var parsed = EconomyConfig.FromJson("{\"cosmetics\":[{\"id\":\"a\",\"cat\":\"wheel\",\"coins\":10}]}");
                Check(parsed.cosmetics.Any(c => c.id == "cos_wheel_classic"), "a list without a free default is rejected");
                var live = EconomyConfig.FromJson(Resources.Load<TextAsset>("Economy/economy").text);
                Check(live.cosmetics.Count == cfg.cosmetics.Count, "economy.json cosmetics load");
            }

            // 10. achievements: progress from stats, tiers in order, paid once; quest wiring
            {
                var s = new SaveStore(new MemoryStorage());
                var w = new Wallet(s); var am = new AchievementManager(s, w, cfg);
                var lv = am.All.First(a => a.id == "levels");
                Check(am.Claimable == 0 && am.Claim("levels") == null, "nothing to claim at the start");
                s.Update(d => d.stats.levelsCompleted = lv.tiers[1].target);   // two tiers reached at once
                int c0 = w.Coins, g0 = w.Diamonds;
                var t1 = am.Claim("levels");
                Check(t1 != null && t1.target == lv.tiers[0].target && w.Coins == c0 + lv.tiers[0].amount, "first tier paid first");
                var t2 = am.Claim("levels");
                Check(t2 != null && t2.target == lv.tiers[1].target && w.Diamonds == g0 + lv.tiers[1].amount, "second tier paid next");
                Check(am.Claim("levels") == null && am.NextTier(lv) == 2, "third tier waits for its target");
                var copy = new SaveStore(new MemoryStorage()); copy.ImportCode(s.ExportCode());
                var am2 = new AchievementManager(copy, new Wallet(copy), cfg);
                Check(am2.Claim("levels") == null && am2.ClaimedTiers(lv) == 2, "claimed tiers survive save/load, not paid again");
                // chest opening counts
                w.Grant(null, "test", (Wallet.ChestItem(ChestKind.bronze), 1));
                new ChestManager(s, w, cfg).Open(ChestKind.bronze);
                Check(am.Value("chests") == 1 && am.CanClaim(am.All.First(a => a.id == "chests")), "an opened chest counts for the chest achievement");
                // rewards built before quests: a finished level moves the quests (the real service order)
                var q = new SaveStore(new MemoryStorage()); var qw = new Wallet(q);
                var rm = new RewardManager(q, qw, cfg); var qm = new QuestManager(q, qw, cfg, rm);
                qm.Roll();
                rm.LevelComplete(Lang.tr, 1, 3, 0, 4, "t");
                Check(q.Data.dayQuests.Any(x => x.progress > 0), "level finish reaches the quests through RewardManager");
            }

            // 11. daily puzzle, endless mode, events
            {
                var tue = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.FromHours(3));
                var s = new SaveStore(new MemoryStorage());
                var w = new Wallet(s); var mm = new ModeManager(s, w, cfg) { Now = () => tue };
                int lvl = mm.PuzzleLevel(120);
                Check(lvl >= 1 && lvl <= 120 && lvl == new ModeManager(new SaveStore(new MemoryStorage()), w, cfg) { Now = () => tue }.PuzzleLevel(120), "puzzle level is the same for everyone on a day");
                int c0 = w.Coins, g0 = w.Diamonds;
                var p1 = mm.CompletePuzzle();
                Check(p1.Count == 2 && w.Coins == c0 + cfg.puzzleCoins && w.Diamonds == g0 + cfg.puzzleDiamonds && mm.PuzzleSolvedToday && mm.PuzzleStreak == 1, "puzzle paid once, streak 1");
                Check(mm.CompletePuzzle().Count == 0 && w.Coins == c0 + cfg.puzzleCoins, "second solve the same day pays nothing");
                mm.Now = () => tue.AddDays(1); mm.CompletePuzzle();
                Check(mm.PuzzleStreak == 2, "next day continues the streak");
                mm.Now = () => tue.AddDays(4);
                Check(mm.PuzzleStreak == 0, "a missed day breaks the streak");
                Check(s.Data.stars[Lang.tr].Count == 0, "puzzle leaves adventure stars alone");
                // endless
                var rng = new System.Random(1); int last = 0; bool distinct = true;
                for (int i = 0; i < 50; i++) { int n = mm.EndlessLevel(rng, 120, last); if (n == last || n < 1 || n > 120) distinct = false; last = n; }
                Check(distinct, "endless never repeats the previous level");
                int e0 = w.Coins, d0 = w.Diamonds;
                for (int i = 1; i <= cfg.endlessDiamondsEvery; i++) mm.EndlessCleared("run1", i);
                Check(w.Coins == e0 + cfg.endlessCoins * cfg.endlessDiamondsEvery && w.Diamonds == d0 + cfg.endlessDiamonds, "endless pays gold per level and a diamond every N");
                Check(mm.EndlessCleared("run1", 1).Count == 0 && s.Data.endlessBest == cfg.endlessDiamondsEvery, "an endless level is paid once; best run kept");
                var copy = new SaveStore(new MemoryStorage()); copy.ImportCode(s.ExportCode());
                Check(copy.Data.endlessBest == s.Data.endlessBest && copy.Data.puzzleStreak == s.Data.puzzleStreak, "modes survive save/load");
                // question mode
                Quiz.Source = n => UnityEngine.Resources.Load<UnityEngine.TextAsset>("Quiz/" + n)?.text;
                Check(Quiz.QuestionCount >= 10000 && Quiz.Count > 3000, $"question pool: {Quiz.QuestionCount} questions, {Quiz.Count} levels");
                var bad = new List<string>(); var used = new HashSet<string>();
                for (int i = 1; i <= Quiz.Count; i++)
                {
                    var l = Quiz.Level(i); bad.AddRange(Levels.Validate(l));
                    var lg = new LadderGame(l, Lang.tr);
                    for (int k = 0; k < l.words.Length; k++)
                    {
                        used.Add(l.words[k] + l.clues[k]);
                        if (l.clues[k].Length < 6 || l.clues[k].Length > 130) bad.Add("clue " + i);
                        if (lg.Submit(TextUtil.Upper(l.words[k], Lang.tr)).kind != SubmitKind.Target) bad.Add("answer " + l.words[k]);
                    }
                    if (!lg.Complete) bad.Add("unsolvable " + i);
                }
                Check(bad.Count == 0, "every question level is valid and solvable" + (bad.Count > 0 ? ": " + bad[0] : ""));
                Check(used.Count == Quiz.QuestionCount, "every question is used");
                Check(Quiz.Level(Quiz.Count + 1).words.SequenceEqual(Quiz.Level(1).words), "question levels start over after the last");
                int q0 = w.Coins, qd = w.Diamonds;
                Check(mm.QuizLevel == 1 && mm.CompleteQuiz(1).Count == 1 && w.Coins == q0 + cfg.quizCoins && mm.QuizLevel == 2, "question level paid, next one open");
                Check(mm.CompleteQuiz(1).Count == 0 && w.Coins == q0 + cfg.quizCoins, "the same question level is not paid twice");
                for (int i = 2; i <= cfg.quizDiamondsEvery; i++) mm.CompleteQuiz(i);
                Check(w.Diamonds == qd + cfg.quizDiamonds, "question mode pays a diamond every N levels");
                copy.ImportCode(s.ExportCode());
                Check(copy.Data.quizSolved == cfg.quizDiamondsEvery && s.Data.stars[Lang.tr].Count == 0, "question progress survives save/load, adventure untouched");
                // mode levels count for quests but not for stars
                var rm = new RewardManager(s, w, cfg); int got = 0; rm.Progress += (k, n) => { if (k == "levels") got += n; };
                rm.ModeLevelComplete(3, 0, 5);
                Check(got == 1 && s.Data.stars[Lang.tr].Count == 0, "mode level counts as a level, no stars");
                // events
                var em = new EventManager(cfg) { Now = () => tue };
                Check(em.Active() == null && em.Multiplier("coins2x") == 1, "no event on a weekday");
                var sat = new DateTimeOffset(2026, 3, 14, 10, 0, 0, TimeSpan.FromHours(3));
                em.Now = () => sat; var ev = em.Active();
                Check(ev != null && ev.multiplier == 2 && em.Multiplier(ev.kind) == 2 && ev.ends == new DateTimeOffset(2026, 3, 16, 0, 0, 0, TimeSpan.FromHours(3)), "weekend event runs Saturday to Monday 00:00");
                em.Now = () => sat.AddDays(1);
                Check(em.Active() != null && em.Active().kind == ev.kind, "same event on Sunday");
                rm.Events = em; em.Now = () => sat;
                var pre = rm.Preview(Lang.tr, 7, 1, 1);
                int plain = cfg.FirstClearCoins(7);
                Check(pre.lines.First(l => l.id == "level").amount == (ev.kind == "coins2x" ? plain * 2 : plain), "level gold follows the event");
                var dated = EconomyConfig.FromJson("{\"events\":[{\"id\":\"spring\",\"kind\":\"bonus2x\",\"multiplier\":3,\"from\":\"2026-03-10T00:00:00+03:00\",\"to\":\"2026-03-12T00:00:00+03:00\"}]}");
                var em2 = new EventManager(dated) { Now = () => tue };
                Check(em2.Active() != null && em2.Active().id == "spring" && em2.Multiplier("bonus2x") == 3, "dated event from the config");
                // quest reward doubles during a quests2x event
                var qs = new SaveStore(new MemoryStorage()); var qw = new Wallet(qs);
                var qcfg = EconomyConfig.FromJson("{\"weekendKinds\":[\"quests2x\"]}");
                var qm = new QuestManager(qs, qw, qcfg, null) { Now = () => sat, Events = new EventManager(qcfg) { Now = () => sat } };
                qm.Roll(); var q = qs.Data.dayQuests[0]; qm.Report(q.kind, q.target);
                int before = qw.Read(q.item);
                Check(qm.Claim(false, 0) && qw.Read(q.item) == before + q.reward * 2 && qm.LastPaid == q.reward * 2, "quest reward doubled by the event");
            }

            // Levels stay solvable and free of the words that would change the store age rating answers.
            foreach (var pair in RatedWords)
            {
                var levels = Levels.Parse(Resources.Load<TextAsset>($"Levels/levels-{pair.Key}").text);
                var rated = new HashSet<string>(pair.Value.Split(' '));
                var problems = levels.SelectMany(Levels.Validate).ToList();
                var found = levels.SelectMany(l => l.words.Concat(l.bonus).Where(rated.Contains).Select(x => $"{l.id}:{x}")).ToList();
                Check(levels.Count == 60 && problems.Count == 0, $"levels {pair.Key}: {string.Join(", ", problems.Take(5))}");
                Check(found.Count == 0, $"rated words {pair.Key}: {string.Join(", ", found)}");
            }

            // Cloud save: which side wins, and paid diamonds never get lost.
            {
                SaveData Save(int levels, double seconds, params string[] runs)
                {
                    var d = new SaveData();
                    for (int i = 1; i <= levels; i++) d.stars[Lang.tr][i] = 1;
                    d.stats.playSeconds = seconds;
                    foreach (var x in runs) d.grants.Add("run:" + x);
                    return d;
                }
                var fresh = Save(0, 12);
                var three = Save(3, 300, "a", "b", "c");
                var five = Save(5, 500, "a", "b", "c", "d", "e");
                var other = Save(4, 400, "x", "y", "z", "q");
                Check(CloudSync.Decide(fresh, five) == CloudChoice.Restore, "cloud: reinstall restores");
                Check(CloudSync.Decide(five, null) == CloudChoice.Upload, "cloud: empty cloud gets this save");
                Check(CloudSync.Decide(five, fresh) == CloudChoice.Upload, "cloud: a fresh save never wins");
                Check(CloudSync.Decide(five, three) == CloudChoice.Upload, "cloud: this phone is ahead");
                Check(CloudSync.Decide(three, five) == CloudChoice.Restore, "cloud: another phone went on");
                Check(CloudSync.Decide(three, other) == CloudChoice.Ask && CloudSync.Decide(five, other) == CloudChoice.Ask, "cloud: different games ask");
                Check(CloudSync.Decide(three, three) == CloudChoice.Upload, "cloud: same save does not reload");
                Check(CloudSync.Decide(three, Save(3, 350, "a", "b", "c")) == CloudChoice.Restore, "cloud: same levels, played longer elsewhere");
                Check(CloudSync.Progress(five) > CloudSync.Progress(three) && CloudSync.Progress(Save(5, 501)) > CloudSync.Progress(five), "cloud: progress order");

                var cs = new SaveStore(new MemoryStorage()) { Data = five };
                var back = CloudSync.Read(cs.ExportCode());
                Check(back != null && CloudSync.Levels(back) == 5 && back.ToJson() == five.ToJson(), "cloud: code round trip");
                Check(CloudSync.Read("") == null && CloudSync.Read(cs.ExportCode() + "A") == null && CloudSync.Read("KZ1.x.%%") == null, "cloud: damaged code is ignored");

                var ps = new SaveStore(new MemoryStorage()); var pw = new Wallet(ps);
                CommerceRewards.Deliver(ps, pw, "kz_gems_75", "paid1", 1, out _);
                CommerceRewards.Deliver(ps, pw, "video", "ad1", 1, out _);
                int had = five.diamonds, coinsHad = five.coins;
                Check(CloudSync.CarryPurchases(ps.Data, five) == 75 && five.diamonds == had + 75 && five.coins == coinsHad, "cloud: paid diamonds are carried");
                ps.Data.quizSolved = 7; five.quizSolved = 3; CloudSync.CarryPurchases(ps.Data, five);
                Check(five.quizSolved == 7, "cloud: the further question level is kept");
                Check(CloudSync.CarryPurchases(ps.Data, five) == 0 && five.diamonds == had + 75, "cloud: carried only once");
                Check(CommerceRewards.Deliver(new SaveStore(new MemoryStorage()) { Data = five }, new Wallet(new SaveStore(new MemoryStorage()) { Data = five }), "kz_gems_75", "paid1", 1, out bool again) && !again, "cloud: a carried receipt is not paid twice");
            }

            string msg = fails.Count == 0 ? $"Ekonomi testleri: {count}/{count} geçti." : $"Ekonomi testleri: {count - fails.Count}/{count} geçti. Kalan: {string.Join("; ", fails)}";
            if (fails.Count == 0) Debug.Log(msg); else Debug.LogError(msg);
            return msg;
        }
    }
}
