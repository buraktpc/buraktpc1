// Economy core (engine independent, unit-tested): two currencies with a transaction ledger,
// once-only reward keys, the hint inventory and the level-complete payout.
//   Wallet       = CurrencyManager + WalletManager: every balance change goes through it.
//   HintInventory: free hints first, then an optional purchase with coins or diamonds.
//   RewardManager: level rewards, bonus words, milestones (diamonds, hints, chests).
// Numbers come from EconomyConfig (Resources/Economy/economy.json), not from code.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace KelimeZirvesi.Core
{
    public enum Currency { coins, diamonds }
    public enum HintType { bulb, magnifier, hammer, compass, shuffle }
    public enum ChestKind { bronze, silver, gold }

    public class HintPrice { public int coins, diamonds; }

    /// A limited-time event that multiplies one kind of reward.
    public class GameEvent
    {
        public static readonly string[] Kinds = { "coins2x", "bonus2x", "quests2x" };
        public string id, kind; public int multiplier = 2;
        public DateTimeOffset starts, ends;
    }

    /// One step of an achievement: reach `target` of the stat, get `amount` of `item`.
    public class AchievementTier { public int target; public string item = "coins"; public int amount; }
    /// An achievement: a stat and its tiers, in rising order.
    public class AchievementDef2 { public string id, stat; public List<AchievementTier> tiers = new List<AchievementTier>(); }

    /// A cosmetic: an outfit, backpack or wheel theme. Free ones (both prices 0) are owned from the
    /// start; others cost gold or diamonds (a price of 0 means "not sold for that currency").
    public class CosmeticDef
    {
        public string id; public Category cat;
        public int coins, diamonds;
        public string color, color2;   // "#rrggbb": main tint and accent
        public bool Free => coins <= 0 && diamonds <= 0;
        public int Price(Currency c) => c == Currency.coins ? coins : diamonds;
    }

    /// One possible chest prize: `weight` decides its chance, the amount is drawn from min..max.
    public class ChestDrop { public string item; public int min, max, weight; }
    /// A chest: fixed prizes always inside, then `rolls` draws from `table`.
    public class ChestDef
    {
        public List<ChestDrop> guaranteed = new List<ChestDrop>();
        public List<ChestDrop> table = new List<ChestDrop>();
        public int rolls;
        public int TotalWeight => table.Sum(d => Math.Max(0, d.weight));
        /// Chance of one draw landing on `drop`, 0..1.
        public double Chance(ChestDrop drop) => TotalWeight <= 0 ? 0 : Math.Max(0, drop.weight) / (double)TotalWeight;
    }

    /// A quest template: reach `target` of `kind` to earn `amount` of `item`.
    public class QuestDef { public string kind, item = "coins"; public int target, amount; }

    /// A shop offer paid with in-game currency (never real money: that needs a store purchase).
    public class CoinPack { public string id; public int coins, diamonds; }

    public class EconomyConfig
    {
        public int levelCoins = 20, levelCoinsPer10 = 2, replayCoins = 5;
        public int bonusWordCoins = 5, noHintBonus = 10, threeStarBonus = 10;
        public int diamondsEvery = 5, diamondsAmount = 3;
        public int chestEvery = 10; public ChestKind chestKind = ChestKind.silver;
        public int bigEvery = 25, bigDiamonds = 10; public ChestKind bigChest = ChestKind.gold;
        public int bulbEvery = 3, magnifierEvery = 5, hammerEvery = 10;
        public int dailyLoginCoins = 150;
        public int startCoins = 100, startDiamonds = 5, startBulbs = 3;
        public Dictionary<HintType, HintPrice> hintPrices = new Dictionary<HintType, HintPrice>
        {
            [HintType.bulb] = new HintPrice { coins = 25, diamonds = 2 },
            [HintType.magnifier] = new HintPrice { coins = 60, diamonds = 5 },
            [HintType.hammer] = new HintPrice { coins = 90, diamonds = 8 },
            [HintType.compass] = new HintPrice { coins = 15, diamonds = 1 },
            [HintType.shuffle] = new HintPrice { coins = 0, diamonds = 0 },
        };

        /// Gold bought with diamonds in the shop.
        public List<CoinPack> coinPacks = new List<CoinPack>
        {
            new CoinPack { id = "coins_s", coins = 500, diamonds = 25 },
            new CoinPack { id = "coins_m", coins = 1500, diamonds = 70 },
            new CoinPack { id = "coins_l", coins = 4000, diamonds = 170 },
            new CoinPack { id = "coins_xl", coins = 10000, diamonds = 400 },
        };
        /// The 7-day login calendar: one list of (item, amount) per day.
        public List<List<(string item, int amount)>> loginDays = new List<List<(string, int)>>
        {
            new List<(string, int)> { ("coins", 150) },
            new List<(string, int)> { ("hint:bulb", 1) },
            new List<(string, int)> { ("diamonds", 5) },
            new List<(string, int)> { ("coins", 250) },
            new List<(string, int)> { ("hint:magnifier", 1), ("hint:compass", 1) },
            new List<(string, int)> { ("diamonds", 10) },
            new List<(string, int)> { ("chest:gold", 1) },
        };
        /// A missed day starts the calendar again from day 1 when true; otherwise it just continues.
        public bool loginResetOnMiss = false;
        /// How far back the clock may move (time zones, sync) before it counts as turned back.
        public int clockToleranceMinutes = 10;

        /// Daily and weekly quest pools; three quests of different kinds are drawn from each.
        public List<QuestDef> dailyQuests = new List<QuestDef>
        {
            new QuestDef { kind = "words", target = 15, amount = 40 },
            new QuestDef { kind = "words", target = 30, amount = 80 },
            new QuestDef { kind = "levels", target = 3, amount = 60 },
            new QuestDef { kind = "levels", target = 5, amount = 100 },
            new QuestDef { kind = "stars3", target = 2, amount = 70 },
            new QuestDef { kind = "bonus", target = 3, amount = 50 },
            new QuestDef { kind = "nohint", target = 2, amount = 60 },
            new QuestDef { kind = "hints", target = 1, amount = 20 },
        };
        public List<QuestDef> weeklyQuests = new List<QuestDef>
        {
            new QuestDef { kind = "words", target = 150, item = "diamonds", amount = 10 },
            new QuestDef { kind = "levels", target = 20, item = "diamonds", amount = 15 },
            new QuestDef { kind = "levels", target = 35, item = "diamonds", amount = 25 },
            new QuestDef { kind = "stars3", target = 10, item = "diamonds", amount = 15 },
            new QuestDef { kind = "bonus", target = 15, item = "coins", amount = 300 },
            new QuestDef { kind = "nohint", target = 10, item = "diamonds", amount = 10 },
        };
        /// Extra reward for finishing all three daily quests.
        public string dailyAllItem = "diamonds"; public int dailyAllAmount = 3;
        /// Daily puzzle: one level for everyone each day, paid once per day.
        public int puzzleCoins = 100, puzzleDiamonds = 2;
        /// Endless mode: random levels in a row until the hearts run out.
        public int endlessCoins = 10, endlessDiamondsEvery = 5, endlessDiamonds = 1;
        /// Question mode: gold per level, and diamonds every N levels.
        public int quizCoins = 15, quizDiamondsEvery = 10, quizDiamonds = 1;
        /// Weekend events (Saturday and Sunday) rotate by ISO week; dated events in `events` win.
        public bool weekendEvents = true;
        public List<string> weekendKinds = new List<string> { "coins2x", "bonus2x", "quests2x" };
        public List<GameEvent> events = new List<GameEvent>();

        /// Achievements: tiers of a stat; each tier is claimed once (key "ach:<id>:<tier>").
        public List<AchievementDef2> achievements = new List<AchievementDef2>
        {
            A("levels", "levels", (10, "coins", 50), (50, "diamonds", 5), (150, "diamonds", 15), (300, "diamonds", 30)),
            A("words", "words", (100, "coins", 50), (500, "diamonds", 5), (2000, "diamonds", 20)),
            A("stars3", "stars3", (5, "coins", 50), (25, "diamonds", 5), (100, "diamonds", 20)),
            A("bonus", "bonus", (10, "coins", 40), (50, "diamonds", 5), (200, "diamonds", 15)),
            A("nohint", "nohint", (5, "coins", 50), (30, "diamonds", 5), (100, "diamonds", 15)),
            A("streak", "streak", (3, "coins", 50), (7, "diamonds", 10)),
            A("chests", "chests", (1, "coins", 30), (10, "diamonds", 5), (50, "diamonds", 15)),
            A("looks", "looks", (1, "coins", 50), (5, "diamonds", 10)),
        };
        static AchievementDef2 A(string id, string stat, params (int target, string item, int amount)[] tiers) =>
            new AchievementDef2 { id = id, stat = stat, tiers = tiers.Select(t => new AchievementTier { target = t.target, item = t.item, amount = t.amount }).ToList() };

        /// The cosmetics sold in the shop. The first free one of each category is the default.
        public List<CosmeticDef> cosmetics = new List<CosmeticDef>
        {
            new CosmeticDef { id = "cos_guide", cat = Category.hero, coins = 0, diamonds = 0 },
            new CosmeticDef { id = "cos_fox", cat = Category.hero, coins = 850, diamonds = 0 },
            new CosmeticDef { id = "cos_panda", cat = Category.hero, coins = 0, diamonds = 25 },
            new CosmeticDef { id = "cos_valley", cat = Category.landscape, coins = 0, diamonds = 0 },
            new CosmeticDef { id = "cos_aurora", cat = Category.landscape, coins = 0, diamonds = 20 },
            new CosmeticDef { id = "cos_cappadocia", cat = Category.landscape, coins = 700, diamonds = 0 },
            new CosmeticDef { id = "cos_outfit_ranger", cat = Category.outfit, color = "#ffffff", color2 = "#d11f21" },
            new CosmeticDef { id = "cos_outfit_forest", cat = Category.outfit, coins = 600, color = "#9fe08a", color2 = "#f2c230" },
            new CosmeticDef { id = "cos_outfit_ocean", cat = Category.outfit, coins = 900, color = "#8cc4ff", color2 = "#f2f6ff" },
            new CosmeticDef { id = "cos_outfit_royal", cat = Category.outfit, diamonds = 25, color = "#c79bff", color2 = "#ffcf33" },
            new CosmeticDef { id = "cos_outfit_ember", cat = Category.outfit, diamonds = 40, color = "#ff9a7a", color2 = "#2b2b38" },
            new CosmeticDef { id = "cos_pack_classic", cat = Category.backpack, color = "#ffffff", color2 = "#ffffff" },
            new CosmeticDef { id = "cos_pack_alpine", cat = Category.backpack, coins = 400, color = "#5b8fe0", color2 = "#e8e8e8" },
            new CosmeticDef { id = "cos_pack_moss", cat = Category.backpack, coins = 500, color = "#7fa04a", color2 = "#c8b27a" },
            new CosmeticDef { id = "cos_pack_golden", cat = Category.backpack, diamonds = 30, color = "#ffd34a", color2 = "#a87b12" },
            new CosmeticDef { id = "cos_wheel_classic", cat = Category.wheel, color = "#ffffff", color2 = "#ffffff" },
            new CosmeticDef { id = "cos_wheel_ice", cat = Category.wheel, coins = 500, color = "#bfe9ff", color2 = "#4aa3d8" },
            new CosmeticDef { id = "cos_wheel_emerald", cat = Category.wheel, coins = 700, color = "#9ef0bf", color2 = "#1f8f56" },
            new CosmeticDef { id = "cos_wheel_ruby", cat = Category.wheel, diamonds = 20, color = "#ffaaaa", color2 = "#c0283c" },
            new CosmeticDef { id = "cos_wheel_night", cat = Category.wheel, diamonds = 35, color = "#a9b4ff", color2 = "#3b3f8f" },
        };

        /// Chest contents and odds (shown to the player before opening).
        public Dictionary<ChestKind, ChestDef> chests = new Dictionary<ChestKind, ChestDef>
        {
            [ChestKind.bronze] = new ChestDef
            {
                guaranteed = { new ChestDrop { item = "coins", min = 50, max = 100 } },
                rolls = 2,
                table =
                {
                    new ChestDrop { item = "coins", min = 30, max = 80, weight = 50 },
                    new ChestDrop { item = "hint:bulb", min = 1, max = 1, weight = 25 },
                    new ChestDrop { item = "hint:compass", min = 1, max = 1, weight = 15 },
                    new ChestDrop { item = "diamonds", min = 1, max = 2, weight = 10 },
                },
            },
            [ChestKind.silver] = new ChestDef
            {
                guaranteed = { new ChestDrop { item = "coins", min = 100, max = 200 } },
                rolls = 3,
                table =
                {
                    new ChestDrop { item = "coins", min = 50, max = 150, weight = 40 },
                    new ChestDrop { item = "hint:bulb", min = 1, max = 2, weight = 20 },
                    new ChestDrop { item = "hint:magnifier", min = 1, max = 1, weight = 15 },
                    new ChestDrop { item = "hint:compass", min = 1, max = 2, weight = 10 },
                    new ChestDrop { item = "diamonds", min = 2, max = 5, weight = 15 },
                },
            },
            [ChestKind.gold] = new ChestDef
            {
                guaranteed = { new ChestDrop { item = "coins", min = 250, max = 400 }, new ChestDrop { item = "diamonds", min = 5, max = 10 } },
                rolls = 4,
                table =
                {
                    new ChestDrop { item = "coins", min = 100, max = 300, weight = 30 },
                    new ChestDrop { item = "hint:magnifier", min = 1, max = 2, weight = 20 },
                    new ChestDrop { item = "hint:hammer", min = 1, max = 1, weight = 15 },
                    new ChestDrop { item = "hint:bulb", min = 2, max = 3, weight = 15 },
                    new ChestDrop { item = "diamonds", min = 5, max = 15, weight = 20 },
                },
            },
        };

        /// How many rungs the magnifier opens a letter on.
        public int magnifierRungs = 3;

        public HintPrice Price(HintType t) => hintPrices.TryGetValue(t, out var p) ? p : new HintPrice();

        /// Coins for a first clear: grows a little every 10 levels.
        public int FirstClearCoins(int levelId) => levelCoins + Math.Max(0, levelId - 1) / 10 * levelCoinsPer10;

        /// Values present in the JSON override the defaults above; anything missing keeps its default.
        public static EconomyConfig FromJson(string json)
        {
            var c = new EconomyConfig();
            if (string.IsNullOrEmpty(json)) return c;
            Dictionary<string, object> r;
            try { r = MiniJson.Parse(json) as Dictionary<string, object>; } catch { return c; }
            if (r == null) return c;
            int I(string k, int d) { try { return r.TryGetValue(k, out var v) && v != null ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : d; } catch { return d; } }
            ChestKind K(string k, ChestKind d) => r.TryGetValue(k, out var v) && Enum.TryParse(v as string, out ChestKind x) ? x : d;
            c.levelCoins = I("levelCoins", c.levelCoins); c.levelCoinsPer10 = I("levelCoinsPer10", c.levelCoinsPer10);
            c.replayCoins = I("replayCoins", c.replayCoins); c.bonusWordCoins = I("bonusWordCoins", c.bonusWordCoins);
            c.noHintBonus = I("noHintBonus", c.noHintBonus); c.threeStarBonus = I("threeStarBonus", c.threeStarBonus);
            c.diamondsEvery = I("diamondsEvery", c.diamondsEvery); c.diamondsAmount = I("diamondsAmount", c.diamondsAmount);
            c.chestEvery = I("chestEvery", c.chestEvery); c.chestKind = K("chestKind", c.chestKind);
            c.bigEvery = I("bigEvery", c.bigEvery); c.bigDiamonds = I("bigDiamonds", c.bigDiamonds); c.bigChest = K("bigChest", c.bigChest);
            c.bulbEvery = I("bulbEvery", c.bulbEvery); c.magnifierEvery = I("magnifierEvery", c.magnifierEvery); c.hammerEvery = I("hammerEvery", c.hammerEvery);
            c.dailyLoginCoins = I("dailyLoginCoins", c.dailyLoginCoins);
            c.startCoins = I("startCoins", c.startCoins); c.startDiamonds = I("startDiamonds", c.startDiamonds); c.startBulbs = I("startBulbs", c.startBulbs);
            if (r.TryGetValue("hintPrices", out var hp) && hp is Dictionary<string, object> prices)
                foreach (var kv in prices)
                    if (Enum.TryParse(kv.Key, out HintType t) && kv.Value is Dictionary<string, object> p)
                        c.hintPrices[t] = new HintPrice
                        {
                            coins = p.TryGetValue("coins", out var pc) ? Convert.ToInt32(pc, CultureInfo.InvariantCulture) : 0,
                            diamonds = p.TryGetValue("diamonds", out var pd) ? Convert.ToInt32(pd, CultureInfo.InvariantCulture) : 0,
                        };
            c.magnifierRungs = I("magnifierRungs", c.magnifierRungs);
            c.clockToleranceMinutes = I("clockToleranceMinutes", c.clockToleranceMinutes);
            c.dailyAllAmount = I("dailyAllAmount", c.dailyAllAmount);
            c.puzzleCoins = Math.Max(0, I("puzzleCoins", c.puzzleCoins)); c.puzzleDiamonds = Math.Max(0, I("puzzleDiamonds", c.puzzleDiamonds));
            c.quizCoins = Math.Max(0, I("quizCoins", c.quizCoins)); c.quizDiamondsEvery = Math.Max(0, I("quizDiamondsEvery", c.quizDiamondsEvery));
            c.quizDiamonds = Math.Max(0, I("quizDiamonds", c.quizDiamonds));
            c.endlessCoins = Math.Max(0, I("endlessCoins", c.endlessCoins));
            c.endlessDiamondsEvery = Math.Max(0, I("endlessDiamondsEvery", c.endlessDiamondsEvery)); c.endlessDiamonds = Math.Max(0, I("endlessDiamonds", c.endlessDiamonds));
            if (r.TryGetValue("weekendEvents", out var we) && we is bool web) c.weekendEvents = web;
            if (r.TryGetValue("weekendKinds", out var wk) && wk is List<object> wkl)
            {
                var kinds = wkl.OfType<string>().Where(k => GameEvent.Kinds.Contains(k)).ToList();
                if (kinds.Count > 0) c.weekendKinds = kinds;
            }
            if (r.TryGetValue("events", out var evv) && evv is List<object> evl)
                foreach (var o in evl)
                    if (o is Dictionary<string, object> ed && ed.TryGetValue("id", out var eid) && eid is string eids
                        && ed.TryGetValue("kind", out var ek) && ek is string eks && GameEvent.Kinds.Contains(eks)
                        && ed.TryGetValue("from", out var ef) && DateTimeOffset.TryParse(ef as string, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var from)
                        && ed.TryGetValue("to", out var et) && DateTimeOffset.TryParse(et as string, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var to) && to > from)
                    {
                        int mult = 2;
                        try { if (ed.TryGetValue("multiplier", out var mv)) mult = Math.Max(1, Math.Min(5, Convert.ToInt32(mv, CultureInfo.InvariantCulture))); } catch { }
                        c.events.Add(new GameEvent { id = eids, kind = eks, multiplier = mult, starts = from, ends = to });
                    }
            if (r.TryGetValue("dailyAllItem", out var dai) && dai is string dais) c.dailyAllItem = dais;
            List<QuestDef> Quests(string k, List<QuestDef> d)
            {
                if (!r.TryGetValue(k, out var v) || !(v is List<object> l)) return d;
                var list = new List<QuestDef>();
                foreach (var o in l)
                    if (o is Dictionary<string, object> q)
                        try
                        {
                            list.Add(new QuestDef
                            {
                                kind = q["kind"] as string,
                                target = Convert.ToInt32(q["target"], CultureInfo.InvariantCulture),
                                item = q.TryGetValue("item", out var it) ? it as string ?? "coins" : "coins",
                                amount = Convert.ToInt32(q["amount"], CultureInfo.InvariantCulture),
                            });
                        }
                        catch { }
                return list.Count >= 3 && list.All(x => x.kind != null && x.target > 0 && x.amount > 0) && list.Select(x => x.kind).Distinct().Count() >= 3 ? list : d;
            }
            if (r.TryGetValue("achievements", out var acv) && acv is List<object> acl)
            {
                var list = new List<AchievementDef2>();
                foreach (var o in acl)
                    if (o is Dictionary<string, object> ad && ad.TryGetValue("id", out var idv) && idv is string aid
                        && ad.TryGetValue("stat", out var stv) && stv is string stat && AchievementManager.Stats.Contains(stat)
                        && ad.TryGetValue("tiers", out var tv) && tv is List<object> tl)
                    {
                        var def = new AchievementDef2 { id = aid, stat = stat };
                        foreach (var t in tl)
                            if (t is Dictionary<string, object> td)
                                try
                                {
                                    def.tiers.Add(new AchievementTier
                                    {
                                        target = Convert.ToInt32(td["target"], CultureInfo.InvariantCulture),
                                        item = td.TryGetValue("item", out var iv) && iv is string it ? it : "coins",
                                        amount = Convert.ToInt32(td["amount"], CultureInfo.InvariantCulture),
                                    });
                                }
                                catch { }
                        bool rising = def.tiers.Count > 0 && def.tiers.All(t => t.target > 0 && t.amount > 0)
                                      && def.tiers.Zip(def.tiers.Skip(1), (x, y) => x.target < y.target).All(b => b);
                        if (rising) list.Add(def);
                    }
                if (list.Count > 0 && list.Select(x => x.id).Distinct().Count() == list.Count) c.achievements = list;
            }
            if (r.TryGetValue("cosmetics", out var cov) && cov is List<object> col)
            {
                var list = new List<CosmeticDef>();
                foreach (var o in col)
                    if (o is Dictionary<string, object> cd && cd.TryGetValue("id", out var idv) && idv is string id
                        && cd.TryGetValue("cat", out var catv) && Enum.TryParse(catv as string, out Category cat))
                    {
                        int Int(string k) { try { return cd.TryGetValue(k, out var v) ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : 0; } catch { return 0; } }
                        list.Add(new CosmeticDef { id = id, cat = cat, coins = Math.Max(0, Int("coins")), diamonds = Math.Max(0, Int("diamonds")),
                            color = cd.TryGetValue("color", out var c1) ? c1 as string : null, color2 = cd.TryGetValue("color2", out var c2) ? c2 as string : null });
                    }
                // every category that has cosmetics needs a free default, and ids must be unique
                if (list.Count > 0 && list.GroupBy(x => x.cat).All(g => g.Any(x => x.Free)) && list.Select(x => x.id).Distinct().Count() == list.Count)
                    c.cosmetics = list;
            }
            if (r.TryGetValue("chests", out var chv) && chv is Dictionary<string, object> chd)
                foreach (var kv in chd)
                {
                    if (!Enum.TryParse(kv.Key, out ChestKind kind) || !(kv.Value is Dictionary<string, object> cd)) continue;
                    List<ChestDrop> Drops(string k)
                    {
                        var list = new List<ChestDrop>();
                        if (cd.TryGetValue(k, out var lv) && lv is List<object> l)
                            foreach (var o in l)
                                if (o is Dictionary<string, object> dd)
                                    try
                                    {
                                        list.Add(new ChestDrop
                                        {
                                            item = dd["item"] as string,
                                            min = Convert.ToInt32(dd["min"], CultureInfo.InvariantCulture),
                                            max = Convert.ToInt32(dd["max"], CultureInfo.InvariantCulture),
                                            weight = dd.TryGetValue("weight", out var wv) ? Convert.ToInt32(wv, CultureInfo.InvariantCulture) : 0,
                                        });
                                    }
                                    catch { }
                        return list;
                    }
                    var def = new ChestDef { guaranteed = Drops("guaranteed"), table = Drops("table") };
                    try { def.rolls = Convert.ToInt32(cd["rolls"], CultureInfo.InvariantCulture); } catch { def.rolls = 0; }
                    bool ok = def.guaranteed.Concat(def.table).All(d => d.item != null && d.min > 0 && d.max >= d.min)
                              && (def.rolls == 0 || (def.table.Count > 0 && def.TotalWeight > 0)) && def.guaranteed.Count + def.rolls > 0;
                    if (ok) c.chests[kind] = def;
                }
            c.dailyQuests = Quests("dailyQuests", c.dailyQuests);
            c.weeklyQuests = Quests("weeklyQuests", c.weeklyQuests);
            if (r.TryGetValue("loginResetOnMiss", out var rm) && rm is bool rb) c.loginResetOnMiss = rb;
            if (r.TryGetValue("loginDays", out var ld) && ld is List<object> days && days.Count == 7)
            {
                var parsed = new List<List<(string, int)>>();
                foreach (var day in days)
                {
                    var parts = new List<(string, int)>();
                    if (day is Dictionary<string, object> dd)
                        foreach (var kv in dd)
                        {
                            int n; try { n = Convert.ToInt32(kv.Value, CultureInfo.InvariantCulture); } catch { n = 0; }
                            if (n > 0) parts.Add((kv.Key, n));
                        }
                    if (parts.Count == 0) { parsed = null; break; }
                    parsed.Add(parts);
                }
                if (parsed != null) c.loginDays = parsed;
            }
            if (r.TryGetValue("coinPacks", out var cp) && cp is List<object> packs)
            {
                var list = new List<CoinPack>();
                foreach (var o in packs)
                    if (o is Dictionary<string, object> p && p.TryGetValue("id", out var id))
                        list.Add(new CoinPack
                        {
                            id = id as string,
                            coins = p.TryGetValue("coins", out var pc) ? Convert.ToInt32(pc, CultureInfo.InvariantCulture) : 0,
                            diamonds = p.TryGetValue("diamonds", out var pd) ? Convert.ToInt32(pd, CultureInfo.InvariantCulture) : 0,
                        });
                if (list.Count > 0 && list.All(x => x.coins > 0 && x.diamonds > 0)) c.coinPacks = list;
            }
            return c;
        }
    }

    /// One balance or inventory change. `key` is set for once-only rewards.
    public class LedgerEntry
    {
        public long time; public string item, reason, key; public int amount, after;
    }

    public class Wallet
    {
        public const int LedgerLimit = 400;
        readonly SaveStore store;
        /// (item, old value, new value); item is "coins", "diamonds", "hint:bulb", "chest:silver"…
        public event Action<string, int, int> Changed;

        public Wallet(SaveStore store) { this.store = store; }
        SaveData D => store.Data;

        public int Coins => D.coins;
        public int Diamonds => D.diamonds;
        public int Get(Currency c) => c == Currency.coins ? D.coins : D.diamonds;
        public bool Granted(string key) => key != null && D.grants.Contains(key);
        public IReadOnlyList<LedgerEntry> Ledger => D.ledger;

        /// A grant: several changes applied together, at most once per key (null key = always).
        /// Returns false, and changes nothing, if the key was already granted or an amount is negative.
        public bool Grant(string key, string reason, params (string item, int amount)[] parts)
        {
            if (Granted(key) || parts.Any(p => p.amount < 0)) return false;
            var changes = new List<(string, int, int)>();
            store.Update(d =>
            {
                foreach (var (item, amount) in parts)
                {
                    if (amount == 0) continue;
                    int before = Read(d, item);
                    int after = (int)Math.Min(int.MaxValue, (long)before + amount);
                    Write(d, item, after);
                    Log(d, item, amount, after, reason, key);
                    changes.Add((item, before, after));
                }
                if (key != null) d.grants.Add(key);
            });
            foreach (var (item, a, b) in changes) Changed?.Invoke(item, a, b);
            return true;
        }

        public bool Add(Currency c, int amount, string reason, string key = null) => Grant(key, reason, (c.ToString(), amount));

        /// Takes `amount` away if there is enough; balances never go below zero.
        public bool Spend(string item, int amount, string reason)
        {
            if (amount < 0) return false;
            int before = Read(D, item);
            if (before < amount) return false;
            if (amount == 0) return true;
            store.Update(d => { Write(d, item, before - amount); Log(d, item, -amount, before - amount, reason, null); });
            Changed?.Invoke(item, before, before - amount);
            return true;
        }
        public bool Spend(Currency c, int amount, string reason) => Spend(c.ToString(), amount, reason);

        /// Pays `cost` of `item` and applies `with` to the save in the same update: both or neither.
        public bool Spend(string reason, string item, int cost, Action<SaveData> with)
        {
            if (cost <= 0) return false;
            int before = Read(D, item);
            if (before < cost) return false;
            store.Update(d => { Write(d, item, before - cost); Log(d, item, -cost, before - cost, reason, null); with?.Invoke(d); });
            Changed?.Invoke(item, before, before - cost);
            return true;
        }

        /// Pays `cost` of `payItem` and receives every part in one save update: all or nothing.
        public bool Trade(string reason, string payItem, int cost, params (string item, int amount)[] parts)
        {
            if (cost <= 0 || parts.Length == 0 || parts.Any(p => p.amount <= 0)) return false;
            int payBefore = Read(D, payItem);
            if (payBefore < cost) return false;
            var changes = new List<(string, int, int)> { (payItem, payBefore, payBefore - cost) };
            store.Update(d =>
            {
                Write(d, payItem, payBefore - cost); Log(d, payItem, -cost, payBefore - cost, reason, null);
                foreach (var (item, amount) in parts)
                {
                    int before = Read(d, item);
                    int after = (int)Math.Min(int.MaxValue, (long)before + amount);
                    Write(d, item, after); Log(d, item, amount, after, reason, null);
                    changes.Add((item, before, after));
                }
            });
            foreach (var (item, a, b) in changes) Changed?.Invoke(item, a, b);
            return true;
        }

        /// Pays `cost` of `payItem` and receives `amount` of `getItem` in one save update:
        /// both happen or neither does.
        public bool Exchange(string reason, string payItem, int cost, string getItem, int amount)
        {
            if (cost < 0 || amount <= 0 || payItem == getItem) return false;
            int payBefore = Read(D, payItem), getBefore = Read(D, getItem);
            if (payBefore < cost) return false;
            int getAfter = (int)Math.Min(int.MaxValue, (long)getBefore + amount);
            store.Update(d =>
            {
                Write(d, payItem, payBefore - cost); Log(d, payItem, -cost, payBefore - cost, reason, null);
                Write(d, getItem, getAfter); Log(d, getItem, amount, getAfter, reason, null);
            });
            Changed?.Invoke(payItem, payBefore, payBefore - cost);
            Changed?.Invoke(getItem, getBefore, getAfter);
            return true;
        }

        public static string HintItem(HintType t) => "hint:" + t;
        public static string ChestItem(ChestKind k) => "chest:" + k;

        public int Read(string item) => Read(D, item);
        static int Read(SaveData d, string item)
        {
            if (item == "coins") return d.coins;
            if (item == "diamonds") return d.diamonds;
            return d.inventory.TryGetValue(item, out var n) ? n : 0;
        }
        static void Write(SaveData d, string item, int v)
        {
            v = Math.Max(0, v);
            if (item == "coins") d.coins = v;
            else if (item == "diamonds") d.diamonds = v;
            else d.inventory[item] = v;
        }
        static void Log(SaveData d, string item, int amount, int after, string reason, string key)
        {
            d.ledger.Add(new LedgerEntry { time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), item = item, amount = amount, after = after, reason = reason, key = key });
            if (d.ledger.Count > LedgerLimit) d.ledger.RemoveRange(0, d.ledger.Count - LedgerLimit);
        }
    }

    public enum HintUse { Free, Paid, NotEnough }

    public class HintInventory
    {
        readonly Wallet wallet;
        readonly EconomyConfig config;
        public HintInventory(Wallet wallet, EconomyConfig config) { this.wallet = wallet; this.config = config; }

        public int Count(HintType t) => wallet.Read(Wallet.HintItem(t));
        public HintPrice Price(HintType t) => config.Price(t);
        public bool Add(HintType t, int n, string reason, string key = null) => wallet.Grant(key, reason, (Wallet.HintItem(t), n));

        /// Consumes one hint. Call it only once the hint is known to have an effect.
        /// A free hint is always used first; otherwise `pay` (coins or diamonds) is charged if allowed.
        public HintUse Use(HintType t, Currency? pay)
        {
            if (wallet.Spend(Wallet.HintItem(t), 1, "use")) return HintUse.Free;
            if (pay == null) return HintUse.NotEnough;
            var p = Price(t);
            int cost = pay == Currency.coins ? p.coins : p.diamonds;
            return wallet.Spend(pay.Value, cost, "buy:" + t) ? HintUse.Paid : HintUse.NotEnough;
        }

        public bool CanAfford(HintType t, Currency c) => wallet.Get(c) >= (c == Currency.coins ? Price(t).coins : Price(t).diamonds);
    }

    /// In-game shop: everything here is paid with coins or diamonds the player already has.
    /// Real-money products (diamond packs, starter pack, remove ads) need a store purchase
    /// and are not sold here.
    public class Shop
    {
        readonly Wallet wallet;
        readonly EconomyConfig config;
        public Shop(Wallet wallet, EconomyConfig config) { this.wallet = wallet; this.config = config; }

        public IReadOnlyList<CoinPack> CoinPacks => config.coinPacks;

        public bool BuyCoins(string packId)
        {
            var p = config.coinPacks.FirstOrDefault(x => x.id == packId);
            return p != null && wallet.Exchange("shop:" + p.id, "diamonds", p.diamonds, "coins", p.coins);
        }

        /// Buys `count` hints into the inventory at the per-hint price.
        public bool BuyHint(HintType t, Currency c, int count = 1)
        {
            if (t == HintType.shuffle || count <= 0) return false;
            var p = config.Price(t);
            int each = c == Currency.coins ? p.coins : p.diamonds;
            if (each <= 0) return false;
            return wallet.Exchange("shop:" + t, c.ToString(), (int)Math.Min(int.MaxValue, (long)each * count), Wallet.HintItem(t), count);
        }
    }

    /// QuestManager (daily + weekly): three quests of different kinds per day and per ISO week,
    /// drawn deterministically from the config pools. Progress comes from RewardManager.Progress.
    /// Rewards are claimed by hand and paid once per quest and period through the wallet
    /// ("quest:d:<date>:<i>", "quest:w:<week>:<i>", "quest:dall:<date>"). A clock turned back
    /// does not roll the quests back: a period is only replaced by a later one.
    public class QuestManager
    {
        readonly SaveStore store;
        readonly Wallet wallet;
        readonly EconomyConfig config;
        public Func<DateTimeOffset> Now = () => DateTimeOffset.Now;
        public event Action Changed;

        public QuestManager(SaveStore store, Wallet wallet, EconomyConfig config, RewardManager rewards)
        {
            this.store = store; this.wallet = wallet; this.config = config;
            if (rewards != null) rewards.Progress += Report;
        }

        public static string DayKey(DateTimeOffset t) => t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        public static string WeekKey(DateTimeOffset t)
        {
            var d = t.Date;
            int week = ISOWeek.GetWeekOfYear(d), year = ISOWeek.GetYear(d);
            return year.ToString(CultureInfo.InvariantCulture) + "-W" + week.ToString("00", CultureInfo.InvariantCulture);
        }

        public IReadOnlyList<QuestState> Daily { get { Roll(); return store.Data.dayQuests; } }
        public IReadOnlyList<QuestState> Weekly { get { Roll(); return store.Data.weekQuests; } }
        public string Day { get { Roll(); return store.Data.questDay; } }
        public string Week { get { Roll(); return store.Data.questWeek; } }

        /// Picks three quests of different kinds from `pool`, the same for everyone on the same period.
        public static List<QuestState> Pick(List<QuestDef> pool, string seed)
        {
            uint h = 2166136261;
            foreach (char c in seed) h = unchecked((h ^ c) * 16777619);
            var picked = new List<QuestState>();
            var kinds = new HashSet<string>();
            for (int i = 0; picked.Count < 3 && i < 200; i++)
            {
                h = unchecked(h * 1103515245u + 12345u);
                var q = pool[(int)((h >> 8) % (uint)pool.Count)];
                if (!kinds.Add(q.kind)) continue;
                picked.Add(new QuestState { kind = q.kind, target = q.target, reward = q.amount, item = q.item });
            }
            return picked;
        }

        /// Starts new quests when a later day or week has begun.
        public void Roll()
        {
            var now = Now();
            string day = DayKey(now), week = WeekKey(now);
            var d = store.Data;
            bool newDay = string.IsNullOrEmpty(d.questDay) || string.CompareOrdinal(day, d.questDay) > 0 || d.dayQuests.Count == 0;
            bool newWeek = string.IsNullOrEmpty(d.questWeek) || string.CompareOrdinal(week, d.questWeek) > 0 || d.weekQuests.Count == 0;
            if (!newDay && !newWeek) return;
            store.Update(x =>
            {
                if (newDay) { x.questDay = day; x.dayQuests = Pick(config.dailyQuests, "d" + day); }
                if (newWeek) { x.summitWords = 0; x.questWeek = week; x.weekQuests = Pick(config.weeklyQuests, "w" + week); }
            });
            Changed?.Invoke();
        }

        public void Report(string kind, int amount)
        {
            if (amount <= 0) return;
            Roll();
            bool any = false;
            store.Update(x =>
            {
                if (kind == "words" && x.summitWords < 60)
                {
                    x.summitWords = Math.Min(60, x.summitWords + Math.Min(60, amount));
                    any = true;
                }
                foreach (var q in x.dayQuests.Concat(x.weekQuests))
                    if (q.kind == kind && !q.claimed && q.progress < q.target) { q.progress = Math.Min(q.target, q.progress + amount); any = true; }
            });
            if (any) Changed?.Invoke();
        }

        public static readonly (int target,string item,int amount)[] Summit =
        {
            (10,"coins",40), (30,"coins",90), (60,"diamonds",5)
        };
        public int SummitWords { get { Roll(); return store.Data.summitWords; } }
        public bool SummitPaid(int target) => wallet.Granted($"summit:{Week}:{target}");
        public int SummitReady => Summit.Count(t => SummitWords >= t.target && !SummitPaid(t.target));
        public bool ClaimSummit(int index)
        {
            if (index < 0 || index >= Summit.Length) return false;
            var t = Summit[index];
            if (SummitWords < t.target || !wallet.Grant($"summit:{Week}:{t.target}", "summit", (t.item,t.amount))) return false;
            Changed?.Invoke();
            return true;
        }

        public static bool Done(QuestState q) => q.progress >= q.target;
        public bool AllDailyDone => Daily.Count > 0 && Daily.All(Done);
        public bool AllDailyClaimed => wallet.Granted("quest:dall:" + Day);
        public int Claimable => Daily.Count(q => Done(q) && !q.claimed) + Weekly.Count(q => Done(q) && !q.claimed) + (AllDailyDone && !AllDailyClaimed ? 1 : 0);

        /// Pays a finished quest once. `weekly` picks the list, `index` the quest.
        /// Set by the service: events that multiply rewards (null = no events).
        public EventManager Events;
        /// What the last Claim paid (events can raise it above the quest's own reward).
        public int LastPaid { get; private set; }

        public bool Claim(bool weekly, int index)
        {
            Roll();
            var list = weekly ? store.Data.weekQuests : store.Data.dayQuests;
            if (index < 0 || index >= list.Count) return false;
            var q = list[index];
            if (!Done(q) || q.claimed) return false;
            string key = (weekly ? "quest:w:" + store.Data.questWeek : "quest:d:" + store.Data.questDay) + ":" + index;
            int amount = q.reward * (Events?.Multiplier("quests2x") ?? 1);
            if (!wallet.Grant(key, weekly ? "quest:weekly" : "quest:daily", (q.item, amount))) { store.Update(x => q.claimed = true); return false; }
            LastPaid = amount;
            store.Update(x =>
            {
                q.claimed = true;
                if (q.item == "coins") x.stats.coinsEarned += amount;
                if (q.item == "diamonds") x.stats.diamondsEarned += amount;
            });
            Changed?.Invoke();
            return true;
        }

        /// The bonus for finishing all three daily quests.
        public bool ClaimAllDaily()
        {
            if (!AllDailyDone || AllDailyClaimed) return false;
            if (!wallet.Grant("quest:dall:" + Day, "quest:dailyAll", (config.dailyAllItem, config.dailyAllAmount))) return false;
            store.Update(x => { if (config.dailyAllItem == "diamonds") x.stats.diamondsEarned += config.dailyAllAmount; });
            Changed?.Invoke();
            return true;
        }
    }

    /// ChestManager: opens a chest from the inventory. The prizes are drawn first, then the chest is
    /// taken and the prizes given in one save update (Wallet.Trade): a chest can never be opened
    /// twice or vanish without its prizes. The odds are in the config and shown to the player.
    public class ChestManager
    {
        readonly SaveStore store;
        readonly Wallet wallet;
        readonly EconomyConfig config;
        public Random Rng = new Random();

        public ChestManager(SaveStore store, Wallet wallet, EconomyConfig config) { this.store = store; this.wallet = wallet; this.config = config; }

        public int Count(ChestKind k) => wallet.Read(Wallet.ChestItem(k));
        public ChestDef Def(ChestKind k) => config.chests.TryGetValue(k, out var d) ? d : null;

        /// The prizes of one opening (not yet paid). Same items are added together.
        public List<(string item, int amount)> Roll(ChestKind k)
        {
            var def = Def(k);
            var got = new List<(string item, int amount)>();
            if (def == null) return got;
            void Add(ChestDrop d)
            {
                int n = d.min >= d.max ? d.min : Rng.Next(d.min, d.max + 1);
                int i = got.FindIndex(g => g.item == d.item);
                if (i >= 0) got[i] = (d.item, got[i].amount + n); else got.Add((d.item, n));
            }
            foreach (var d in def.guaranteed) Add(d);
            int total = def.TotalWeight;
            for (int r = 0; r < def.rolls && total > 0; r++)
            {
                int pick = Rng.Next(total);
                foreach (var d in def.table)
                {
                    int w = Math.Max(0, d.weight);
                    if (pick < w) { Add(d); break; }
                    pick -= w;
                }
            }
            return got;
        }

        /// Opens one chest of kind `k`. Returns the prizes, or null when there is no such chest.
        public List<(string item, int amount)> Open(ChestKind k)
        {
            if (Count(k) <= 0) return null;
            var prizes = Roll(k);
            if (prizes.Count == 0) return null;
            if (!wallet.Trade("chest:" + k, Wallet.ChestItem(k), 1, prizes.ToArray())) return null;
            store.Update(d =>
            {
                d.stats.chestsOpened++;
                foreach (var (item, amount) in prizes)
                {
                    if (item == "coins") d.stats.coinsEarned += amount;
                    if (item == "diamonds") d.stats.diamondsEarned += amount;
                }
            });
            return prizes;
        }
    }

    /// Cosmetics: what the player owns and wears. Buying pays and adds the item in one save update
    /// (Wallet.Spend) and puts it on. Ownership lives in SaveData.owned, the worn item per category
    /// in SaveData.equipped.
    public class CosmeticShop
    {
        readonly SaveStore store;
        readonly Wallet wallet;
        readonly EconomyConfig config;
        public event Action<Category> Changed;

        public CosmeticShop(SaveStore store, Wallet wallet, EconomyConfig config) { this.store = store; this.wallet = wallet; this.config = config; }

        public static readonly Category[] Categories = { Category.outfit, Category.backpack, Category.wheel };
        public IEnumerable<CosmeticDef> In(Category cat) => config.cosmetics.Where(c => c.cat == cat);
        public CosmeticDef Get(string id) => config.cosmetics.FirstOrDefault(c => c.id == id);
        public CosmeticDef Default(Category cat) => In(cat).FirstOrDefault(c => c.Free);
        public bool Owns(string id) { var c = Get(id); return c != null && (c.Free || store.Data.owned.Contains(id)); }

        /// What the player wears in `cat` (the default when nothing valid is worn).
        public CosmeticDef Worn(Category cat)
        {
            if (store.Data.equipped.TryGetValue(cat, out var id))
            {
                var c = Get(id);
                if (c != null && c.cat == cat && Owns(id)) return c;
            }
            return Default(cat);
        }

        public bool Buy(string id, Currency currency)
        {
            var c = Get(id);
            if (c == null || Owns(id)) return false;
            int price = c.Price(currency);
            if (price <= 0) return false;
            string item = currency == Currency.coins ? "coins" : "diamonds";
            if (!wallet.Spend("cosmetic:" + id, item, price, d =>
            {
                if (!d.owned.Contains(id)) d.owned.Add(id);
                d.equipped[c.cat] = id;
                d.stats.itemsBought++;
            })) return false;
            Changed?.Invoke(c.cat);
            return true;
        }

        public bool Equip(string id)
        {
            var c = Get(id);
            if (c == null || !Owns(id)) return false;
            store.Update(d => d.equipped[c.cat] = id);
            Changed?.Invoke(c.cat);
            return true;
        }
    }

    /// Achievements: tiered goals on the player's lifetime stats. Progress comes straight from
    /// SaveData.stats, so nothing is counted twice; each tier is paid once (Wallet.Grant key
    /// "ach:<id>:<tier>") and tiers are claimed in order.
    public class AchievementManager
    {
        public static readonly string[] Stats = { "levels", "words", "stars3", "bonus", "nohint", "hints", "streak", "chests", "looks" };
        readonly SaveStore store;
        readonly Wallet wallet;
        readonly EconomyConfig config;
        public event Action Changed;

        public AchievementManager(SaveStore store, Wallet wallet, EconomyConfig config) { this.store = store; this.wallet = wallet; this.config = config; }

        public IReadOnlyList<AchievementDef2> All => config.achievements;

        public long Value(string stat)
        {
            var s = store.Data.stats;
            switch (stat)
            {
                case "levels": return s.levelsCompleted;
                case "words": return s.wordsFound;
                case "stars3": return s.perfectLevels;
                case "bonus": return s.bonusWords;
                case "nohint": return s.noHintLevels;
                case "hints": return s.hintsUsed;
                case "streak": return s.bestStreak;
                case "chests": return s.chestsOpened;
                case "looks": return s.itemsBought;
                default: return 0;
            }
        }

        public static string Key(AchievementDef2 a, int tier) => "ach:" + a.id + ":" + tier;
        /// How many tiers of `a` are already claimed.
        public int ClaimedTiers(AchievementDef2 a) { int n = 0; while (n < a.tiers.Count && wallet.Granted(Key(a, n))) n++; return n; }
        /// The next tier to claim (-1 when all are claimed).
        public int NextTier(AchievementDef2 a) { int n = ClaimedTiers(a); return n < a.tiers.Count ? n : -1; }
        public bool CanClaim(AchievementDef2 a) { int t = NextTier(a); return t >= 0 && Value(a.stat) >= a.tiers[t].target; }
        public int Claimable => All.Count(CanClaim);

        /// Claims the next tier of `id`. Returns the reward, or null when nothing can be claimed.
        public AchievementTier Claim(string id)
        {
            var a = All.FirstOrDefault(x => x.id == id);
            if (a == null || !CanClaim(a)) return null;
            int t = NextTier(a);
            var tier = a.tiers[t];
            if (!wallet.Grant(Key(a, t), "achievement", (tier.item, tier.amount))) return null;
            if (tier.item == "coins" || tier.item == "diamonds")
                store.Update(d => { if (tier.item == "coins") d.stats.coinsEarned += tier.amount; else d.stats.diamondsEarned += tier.amount; });
            Changed?.Invoke();
            return tier;
        }

        /// Call after stats change so badges can refresh.
        public void Touch() => Changed?.Invoke();
    }

    /// Events: dated events from the config, otherwise a weekend event (Saturday and Sunday,
    /// local time) whose kind rotates by ISO week. Only the multiplier changes; keys stay the same,
    /// so nothing is paid twice.
    public class EventManager
    {
        readonly EconomyConfig config;
        public Func<DateTimeOffset> Now = () => DateTimeOffset.Now;
        public EventManager(EconomyConfig config) { this.config = config; }

        public GameEvent Active()
        {
            var now = Now();
            var dated = config.events.FirstOrDefault(e => now >= e.starts && now < e.ends);
            if (dated != null) return dated;
            if (!config.weekendEvents || config.weekendKinds.Count == 0) return null;
            var day = now.DayOfWeek;
            if (day != DayOfWeek.Saturday && day != DayOfWeek.Sunday) return null;
            var sat = now.Date.AddDays(day == DayOfWeek.Sunday ? -1 : 0);
            var start = new DateTimeOffset(sat, now.Offset);
            int week = ISOWeek.GetWeekOfYear(sat);
            string kind = config.weekendKinds[week % config.weekendKinds.Count];
            return new GameEvent { id = "weekend:" + QuestManager.DayKey(start), kind = kind, multiplier = 2, starts = start, ends = start.AddDays(2) };
        }

        public int Multiplier(string kind) { var e = Active(); return e != null && e.kind == kind ? e.multiplier : 1; }
    }

    /// Daily puzzle and endless mode. Neither touches the adventure's stars or unlocks: they pay
    /// their own rewards (once per day / once per cleared level of a run) and update the stats so
    /// quests and achievements still count.
    public class ModeManager
    {
        readonly SaveStore store;
        readonly Wallet wallet;
        readonly EconomyConfig config;
        public Func<DateTimeOffset> Now = () => DateTimeOffset.Now;

        public ModeManager(SaveStore store, Wallet wallet, EconomyConfig config) { this.store = store; this.wallet = wallet; this.config = config; }

        public string Today => QuestManager.DayKey(Now());
        static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) { h ^= ch; h *= 16777619; } return h; }

        /// Today's puzzle level (same for everyone on a date), from 1..levelCount.
        public int PuzzleLevel(int levelCount) => levelCount <= 0 ? 1 : (int)(Hash("puzzle:" + Today) % (uint)levelCount) + 1;
        public bool PuzzleSolvedToday => wallet.Granted("puzzle:" + Today);
        public int PuzzleStreak
        {
            get
            {
                var d = store.Data;
                string yesterday = QuestManager.DayKey(Now().AddDays(-1));
                return d.puzzleLast == Today || d.puzzleLast == yesterday ? d.puzzleStreak : 0;
            }
        }

        /// Pays today's puzzle (once per day). Returns the reward lines (empty if already paid).
        public List<RewardLine> CompletePuzzle()
        {
            var lines = new List<RewardLine>();
            string today = Today;
            var parts = new List<(string, int)>();
            if (config.puzzleCoins > 0) parts.Add(("coins", config.puzzleCoins));
            if (config.puzzleDiamonds > 0) parts.Add(("diamonds", config.puzzleDiamonds));
            if (parts.Count == 0 || !wallet.Grant("puzzle:" + today, "dailyPuzzle", parts.ToArray())) return lines;
            string yesterday = QuestManager.DayKey(Now().AddDays(-1));
            store.Update(d =>
            {
                d.puzzleStreak = d.puzzleLast == yesterday ? d.puzzleStreak + 1 : 1;
                d.puzzleLast = today;
                d.puzzlesSolved++;
                d.stats.coinsEarned += config.puzzleCoins;
                d.stats.diamondsEarned += config.puzzleDiamonds;
            });
            foreach (var (item, amount) in parts) lines.Add(new RewardLine { id = "puzzle", item = item, amount = amount });
            return lines;
        }

        /// The question level to play now (from 1).
        public int QuizLevel => store.Data.quizSolved + 1;

        /// Finishes question level `level`, pays it once and opens the next one.
        public List<RewardLine> CompleteQuiz(int level)
        {
            var lines = new List<RewardLine>();
            if (level != QuizLevel) return lines;
            store.Update(d => d.quizSolved = level);
            var parts = new List<(string, int)>();
            if (config.quizCoins > 0) parts.Add(("coins", config.quizCoins));
            bool gem = config.quizDiamondsEvery > 0 && level % config.quizDiamondsEvery == 0 && config.quizDiamonds > 0;
            if (gem) parts.Add(("diamonds", config.quizDiamonds));
            if (parts.Count == 0 || !wallet.Grant("quiz:" + level, "quiz", parts.ToArray())) return lines;
            store.Update(d =>
            {
                d.stats.coinsEarned += config.quizCoins;
                if (gem) d.stats.diamondsEarned += config.quizDiamonds;
            });
            foreach (var (item, amount) in parts) lines.Add(new RewardLine { id = "quiz", item = item, amount = amount });
            return lines;
        }

        /// A random level for the endless run, never the same as `last`.
        public int EndlessLevel(Random rng, int levelCount, int last)
        {
            if (levelCount <= 1) return 1;
            int n;
            do n = rng.Next(1, levelCount + 1); while (n == last);
            return n;
        }

        /// Pays the `cleared`-th level of endless run `runId` (once) and keeps the best run.
        public List<RewardLine> EndlessCleared(string runId, int cleared)
        {
            var lines = new List<RewardLine>();
            if (cleared <= 0) return lines;
            var parts = new List<(string, int)>();
            if (config.endlessCoins > 0) parts.Add(("coins", config.endlessCoins));
            bool gem = config.endlessDiamondsEvery > 0 && cleared % config.endlessDiamondsEvery == 0 && config.endlessDiamonds > 0;
            if (gem) parts.Add(("diamonds", config.endlessDiamonds));
            store.Update(d => d.endlessBest = Math.Max(d.endlessBest, cleared));
            if (parts.Count == 0 || !wallet.Grant("endless:" + runId + ":" + cleared, "endless", parts.ToArray())) return lines;
            store.Update(d =>
            {
                d.stats.coinsEarned += config.endlessCoins;
                if (gem) d.stats.diamondsEarned += config.endlessDiamonds;
            });
            foreach (var (item, amount) in parts) lines.Add(new RewardLine { id = "endless", item = item, amount = amount });
            return lines;
        }
    }

    public enum LoginStatus { Available, Claimed, ClockBack }

    /// DailyRewardManager: the 7-day login calendar. One claim per local calendar day, paid once
    /// per date through the wallet (key "login:<date>"). After day 7 it starts again at day 1.
    /// Clock protection (local only): the latest time ever seen is saved; if the clock is moved back
    /// past it, nothing can be claimed until real time catches up. Changing the date forward and back
    /// therefore gains at most the days the clock really moved. A server time check needs a backend.
    public class DailyRewardManager
    {
        readonly SaveStore store;
        readonly Wallet wallet;
        readonly EconomyConfig config;
        /// Clock, replaceable in tests.
        public Func<DateTimeOffset> Now = () => DateTimeOffset.Now;

        public DailyRewardManager(SaveStore store, Wallet wallet, EconomyConfig config) { this.store = store; this.wallet = wallet; this.config = config; }
        LoginState L => store.Data.login;

        public int Days => config.loginDays.Count;
        public IReadOnlyList<(string item, int amount)> Reward(int day) => config.loginDays[Math.Max(0, Math.Min(Days - 1, day))];

        static string DateKey(DateTimeOffset t) => t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        static int DaysBetween(string a, string b) =>
            (int)Math.Round((DateTime.ParseExact(b, "yyyy-MM-dd", CultureInfo.InvariantCulture) - DateTime.ParseExact(a, "yyyy-MM-dd", CultureInfo.InvariantCulture)).TotalDays);

        /// The calendar square that the next claim pays (0-6).
        public int NextDay
        {
            get
            {
                var l = L;
                if (config.loginResetOnMiss && !string.IsNullOrEmpty(l.claimedDate))
                {
                    int gap = DaysBetween(l.claimedDate, DateKey(Now()));
                    if (gap > 1) return 0;
                }
                return Math.Max(0, Math.Min(Days - 1, l.day));
            }
        }

        public LoginStatus Status()
        {
            var now = Now();
            long ms = now.ToUnixTimeMilliseconds();
            var l = L;
            if (ms < l.lastSeen - config.clockToleranceMinutes * 60000L) return LoginStatus.ClockBack;
            string today = DateKey(now);
            if (!string.IsNullOrEmpty(l.claimedDate) && string.CompareOrdinal(today, l.claimedDate) <= 0) return LoginStatus.Claimed;
            if (wallet.Granted("login:" + today)) return LoginStatus.Claimed;
            return LoginStatus.Available;
        }

        /// Remembers the latest clock time seen (call on start and resume).
        public void Touch()
        {
            long ms = Now().ToUnixTimeMilliseconds();
            if (ms > L.lastSeen) store.Update(d => d.login.lastSeen = ms);
        }

        /// Pays today's square. Returns the day index paid, or -1 when nothing can be claimed.
        public int Claim()
        {
            if (Status() != LoginStatus.Available) return -1;
            var now = Now();
            string today = DateKey(now);
            int day = NextDay;
            if (!wallet.Grant("login:" + today, "login:day" + (day + 1), Reward(day).ToArray())) return -1;
            bool consecutive = !string.IsNullOrEmpty(L.claimedDate) && DaysBetween(L.claimedDate, today) == 1;
            long ms = now.ToUnixTimeMilliseconds();
            store.Update(d =>
            {
                d.login.streak = consecutive ? d.login.streak + 1 : 1;
                d.login.claimedDate = today;
                d.login.last = today;
                d.login.day = (day + 1) % Days;
                d.login.lastSeen = Math.Max(d.login.lastSeen, ms);
                d.stats.bestStreak = Math.Max(d.stats.bestStreak, d.login.streak);
                foreach (var (item, amount) in Reward(day))
                {
                    if (item == "coins") d.stats.coinsEarned += amount;
                    if (item == "diamonds") d.stats.diamondsEarned += amount;
                }
            });
            return day;
        }
    }

    /// One line of the level-complete reward screen.
    public class RewardLine { public string id; public string item; public int amount; }

    public class LevelReward
    {
        public bool firstClear, alreadyPaid;
        public int stars;
        public readonly List<RewardLine> lines = new List<RewardLine>();
        public int Total(string item) => lines.Where(l => l.item == item).Sum(l => l.amount);
    }

    public class RewardManager
    {
        readonly SaveStore store;
        readonly Wallet wallet;
        public readonly EconomyConfig Config;
        public RewardManager(SaveStore store, Wallet wallet, EconomyConfig config) { this.store = store; this.wallet = wallet; Config = config; }

        /// Quest progress: (kind, amount) – "levels", "words", "stars3", "nohint", "bonus", "hints".
        public event Action<string, int> Progress;

        /// Works out a level's reward without paying it (the reward screen shows this list).
        public LevelReward Preview(Lang lang, int id, int stars, int hintsUsed)
        {
            var c = Config;
            bool first = !(store.Data.stars[lang].TryGetValue(id, out var prev) && prev > 0);
            var r = new LevelReward { firstClear = first, stars = stars };
            void L(string lineId, string item, int n) { if (n > 0) r.lines.Add(new RewardLine { id = lineId, item = item, amount = n }); }
            if (!first) { L("replay", "coins", c.replayCoins); return r; }
            L("level", "coins", c.FirstClearCoins(id) * Mult("coins2x"));
            if (hintsUsed == 0) L("noHint", "coins", c.noHintBonus);
            if (stars >= 3) L("threeStars", "coins", c.threeStarBonus);
            bool Every(int n) => n > 0 && id % n == 0;
            if (Every(c.bigEvery)) { L("milestone", "diamonds", c.bigDiamonds); L("milestone", Wallet.ChestItem(c.bigChest), 1); }
            else
            {
                if (Every(c.diamondsEvery)) L("milestone", "diamonds", c.diamondsAmount);
                if (Every(c.chestEvery)) L("milestone", Wallet.ChestItem(c.chestKind), 1);
            }
            if (Every(c.bulbEvery)) L("freeHint", Wallet.HintItem(HintType.bulb), 1);
            if (Every(c.magnifierEvery)) L("freeHint", Wallet.HintItem(HintType.magnifier), 1);
            if (Every(c.hammerEvery)) L("freeHint", Wallet.HintItem(HintType.hammer), 1);
            return r;
        }

        /// Pays a finished level. `runId` identifies this one play-through, so a second call for the
        /// same finish pays nothing; a first clear is paid once per level, ever.
        public LevelReward LevelComplete(Lang lang, int id, int stars, int hintsUsed, int wordsFound, string runId)
        {
            string runKey = $"run:{lang}:{id}:{runId}";
            var r = Preview(lang, id, stars, hintsUsed);
            if (wallet.Granted(runKey)) { r.alreadyPaid = true; r.lines.Clear(); return r; }
            string key = r.firstClear ? $"level:{lang}:{id}" : runKey;
            var parts = r.lines.GroupBy(l => l.item).Select(g => (g.Key, g.Sum(l => l.amount))).ToArray();
            if (!wallet.Grant(key, r.firstClear ? "level" : "replay", parts)) { r.alreadyPaid = true; r.lines.Clear(); return r; }
            int prev = store.Data.stars[lang].TryGetValue(id, out var p) ? p : 0;
            store.Update(d =>
            {
                d.grants.Add(runKey);
                d.stars[lang][id] = Math.Max(prev, stars);
                d.stats.levelsCompleted++;
                d.stats.wordsFound += wordsFound;
                if (stars == 3) d.stats.perfectLevels++;
                if (hintsUsed == 0) d.stats.noHintLevels++;
                d.stats.coinsEarned += r.Total("coins");
                d.stats.diamondsEarned += r.Total("diamonds");
            });
            Progress?.Invoke("levels", 1);
            Progress?.Invoke("words", wordsFound);
            if (stars == 3) Progress?.Invoke("stars3", 1);
            if (hintsUsed == 0) Progress?.Invoke("nohint", 1);
            return r;
        }

        /// A level finished in the daily puzzle or endless mode: counts for stats, quests and
        /// achievements, but leaves the adventure's stars and unlocks alone and pays nothing here.
        public void ModeLevelComplete(int stars, int hintsUsed, int wordsFound)
        {
            store.Update(d =>
            {
                d.stats.levelsCompleted++;
                d.stats.wordsFound += wordsFound;
                if (stars == 3) d.stats.perfectLevels++;
                if (hintsUsed == 0) d.stats.noHintLevels++;
            });
            Progress?.Invoke("levels", 1);
            Progress?.Invoke("words", wordsFound);
            if (stars == 3) Progress?.Invoke("stars3", 1);
            if (hintsUsed == 0) Progress?.Invoke("nohint", 1);
        }

        /// Coins for a bonus word; each bonus word pays once per level.
        /// Set by the service: events that multiply rewards (null = no events).
        public EventManager Events;
        int Mult(string kind) => Events?.Multiplier(kind) ?? 1;

        public int BonusWord(Lang lang, int levelId, string word)
        {
            int n = Config.bonusWordCoins * Mult("bonus2x");
            if (!wallet.Grant($"bonus:{lang}:{levelId}:{word}", "bonusWord", ("coins", n))) return 0;
            store.Update(d => { d.stats.bonusWords++; d.stats.coinsEarned += n; if (!d.collection[lang].Contains(word)) d.collection[lang].Add(word); });
            Progress?.Invoke("bonus", 1);
            return n;
        }

        public void HintUsed() { store.Update(d => d.stats.hintsUsed++); Progress?.Invoke("hints", 1); }
    }
}
