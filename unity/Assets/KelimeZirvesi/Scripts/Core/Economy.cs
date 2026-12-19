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

        /// Works out a level's reward without paying it (the reward screen shows this list).
        public LevelReward Preview(Lang lang, int id, int stars, int hintsUsed)
        {
            var c = Config;
            bool first = !(store.Data.stars[lang].TryGetValue(id, out var prev) && prev > 0);
            var r = new LevelReward { firstClear = first, stars = stars };
            void L(string lineId, string item, int n) { if (n > 0) r.lines.Add(new RewardLine { id = lineId, item = item, amount = n }); }
            if (!first) { L("replay", "coins", c.replayCoins); return r; }
            L("level", "coins", c.FirstClearCoins(id));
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
            return r;
        }

        /// Coins for a bonus word; each bonus word pays once per level.
        public int BonusWord(Lang lang, int levelId, string word)
        {
            int n = Config.bonusWordCoins;
            if (!wallet.Grant($"bonus:{lang}:{levelId}:{word}", "bonusWord", ("coins", n))) return 0;
            store.Update(d => { d.stats.bonusWords++; d.stats.coinsEarned += n; if (!d.collection[lang].Contains(word)) d.collection[lang].Add(word); });
            return n;
        }

        public void HintUsed() => store.Update(d => d.stats.hintsUsed++);
    }
}
