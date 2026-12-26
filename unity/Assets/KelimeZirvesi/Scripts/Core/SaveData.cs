// Player save (port of src/core/save.ts). Stored as JSON through an ISaveStorage
// (PlayerPrefs/file in Unity, memory in tests). Same transfer-code format as the web build: KZ1.<checksum>.<base64>.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace KelimeZirvesi.Core
{
    public class Settings { public bool music = true, sfx = true, vibration = true; public string quality = "high"; }
    public class LoginState
    {
        public string last = "", claimedDate = "";
        public int streak;
        /// Next square of the 7-day calendar (0-6) and the latest clock time ever seen (Unix ms, UTC).
        public int day;
        public long lastSeen;
    }

    public class SaveData
    {
        public Lang lang = Lang.tr;
        public int coins = 100, diamonds = 5;
        /// stars per level id, per language (absent = not completed)
        public Dictionary<Lang, Dictionary<int, int>> stars = TextUtil.Langs.ToDictionary(l => l, l => new Dictionary<int, int>());
        public List<string> owned = Catalog.Items.Where(i => i.price == 0).Select(i => i.id).ToList();
        public Dictionary<Category, string> equipped = new Dictionary<Category, string>(Catalog.DefaultEquip);
        public Settings settings = new Settings();
        public string dailyDate = Progression.TodayKey();
        public List<QuestState> quests = Progression.QuestsFor(Progression.TodayKey());
        public LoginState login = new LoginState();
        /// Economy quests (QuestManager): the day/week they belong to and their state.
        public bool relaxed;
        public int summitWords;
        public string questDay = "", questWeek = "";
        public List<QuestState> dayQuests = new List<QuestState>(), weekQuests = new List<QuestState>();
        public Stats stats = new Stats();
        /// Play modes (ModeManager): daily puzzle streak and the best endless run.
        public string puzzleLast = ""; public int puzzleStreak, puzzlesSolved, endlessBest;
        /// Question mode: how many of its levels are finished.
        public int quizSolved;
        public List<string> achievements = new List<string>();
        public Dictionary<Lang, List<string>> collection = TextUtil.Langs.ToDictionary(l => l, l => new List<string>());
        public List<string> chests = new List<string>();
        public List<string> tutorialSeen = new List<string>();
        /// best completion time in ms, keyed "<lang>:<level>"
        public Dictionary<string, long> bestTimes = new Dictionary<string, long>();
        public long updatedAt;
        // economy (Economy.cs): hint/chest counts, once-only reward keys, transaction log
        public Dictionary<string, int> inventory = new Dictionary<string, int> { ["hint:bulb"] = 3 };
        public HashSet<string> grants = new HashSet<string>();
        public List<LedgerEntry> ledger = new List<LedgerEntry>();

        // ---------------------------------------------------------- JSON
        static List<object> QuestList(List<QuestState> qs) => qs.Select(q => (object)new Dictionary<string, object> {
            ["kind"] = q.kind, ["target"] = q.target, ["reward"] = q.reward, ["progress"] = q.progress, ["claimed"] = q.claimed, ["item"] = q.item }).ToList();

        public string ToJson()
        {
            var d = new Dictionary<string, object> {
                ["v"] = 1, ["lang"] = lang.ToString(), ["uiLang"] = lang.ToString(), ["coins"] = coins, ["diamonds"] = diamonds,
                ["stars"] = stars.ToDictionary(k => k.Key.ToString(), k => (object)k.Value.ToDictionary(e => e.Key.ToString(), e => (object)e.Value)),
                ["owned"] = owned,
                ["equipped"] = equipped.ToDictionary(k => k.Key.ToString(), k => (object)k.Value),
                ["settings"] = new Dictionary<string, object> { ["music"] = settings.music, ["sfx"] = settings.sfx, ["vibration"] = settings.vibration, ["quality"] = settings.quality },
                ["daily"] = new Dictionary<string, object> { ["date"] = dailyDate, ["quests"] = quests.Select(q => (object)new Dictionary<string, object> {
                    ["kind"] = q.kind, ["target"] = q.target, ["reward"] = q.reward, ["progress"] = q.progress, ["claimed"] = q.claimed }).ToList() },
                ["modes"] = new Dictionary<string, object> { ["puzzleLast"] = puzzleLast, ["puzzleStreak"] = puzzleStreak, ["puzzlesSolved"] = puzzlesSolved, ["endlessBest"] = endlessBest, ["quizSolved"] = quizSolved },
                ["relaxed"] = relaxed, ["summitWords"] = summitWords,
                ["quests2"] = new Dictionary<string, object> { ["day"] = questDay, ["week"] = questWeek, ["daily"] = QuestList(dayQuests), ["weekly"] = QuestList(weekQuests) },
                ["login"] = new Dictionary<string, object> { ["last"] = login.last, ["streak"] = login.streak, ["claimedDate"] = login.claimedDate, ["day"] = login.day, ["lastSeen"] = login.lastSeen },
                ["stats"] = new Dictionary<string, object> {
                    ["wordsFound"] = stats.wordsFound, ["levelsCompleted"] = stats.levelsCompleted, ["bonusWords"] = stats.bonusWords, ["hintsUsed"] = stats.hintsUsed,
                    ["mistakes"] = stats.mistakes, ["perfectLevels"] = stats.perfectLevels, ["playSeconds"] = stats.playSeconds, ["itemsBought"] = stats.itemsBought, ["bestStreak"] = stats.bestStreak,
                    ["noHintLevels"] = stats.noHintLevels, ["chestsOpened"] = stats.chestsOpened, ["coinsEarned"] = stats.coinsEarned, ["diamondsEarned"] = stats.diamondsEarned },
                ["achievements"] = achievements,
                ["collection"] = collection.ToDictionary(k => k.Key.ToString(), k => (object)k.Value),
                ["chests"] = chests, ["tutorialSeen"] = tutorialSeen,
                ["bestTimes"] = bestTimes.ToDictionary(k => k.Key, k => (object)k.Value),
                ["updatedAt"] = updatedAt,
                ["inventory"] = inventory.ToDictionary(k => k.Key, k => (object)k.Value),
                ["grants"] = grants.ToList(),
                ["ledger"] = ledger.Select(e => (object)new Dictionary<string, object> {
                    ["t"] = e.time, ["i"] = e.item, ["a"] = e.amount, ["b"] = e.after, ["r"] = e.reason, ["k"] = e.key }).ToList(),
            };
            return MiniJson.Write(d);
        }

        /// Merge a possibly older/partial save (web or Unity) over defaults.
        public static SaveData FromJson(string json)
        {
            var s = new SaveData();
            Dictionary<string, object> r;
            try { r = MiniJson.Parse(json) as Dictionary<string, object>; } catch { return s; }
            if (r == null) return s;
            T get<T>(Dictionary<string, object> o, string k, T def) { try { return o != null && o.TryGetValue(k, out var v) && v != null ? (T)Convert.ChangeType(v, typeof(T)) : def; } catch { return def; } }
            Dictionary<string, object> obj(Dictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v as Dictionary<string, object> : null;
            List<string> strs(object v) => (v as List<object>)?.Select(x => x?.ToString()).Where(x => x != null).ToList();

            // the interface language decides the word language too
            if (TextUtil.TryParse(get(r, "uiLang", ""), out var ul)) s.lang = ul;
            else if (TextUtil.TryParse(get(r, "lang", ""), out var wl)) s.lang = wl;
            s.relaxed = get(r, "relaxed", false);
            s.summitWords = Math.Max(0, Math.Min(60, get(r, "summitWords", 0)));
            s.coins = get(r, "coins", s.coins);
            s.diamonds = get(r, "diamonds", s.diamonds);
            foreach (var kv in obj(r, "stars") ?? new Dictionary<string, object>())
                if (TextUtil.TryParse(kv.Key, out var l) && kv.Value is Dictionary<string, object> m)
                    foreach (var e in m) if (int.TryParse(e.Key, out int id)) s.stars[l][id] = Convert.ToInt32(e.Value);
            var owned = strs(r.TryGetValue("owned", out var ov) ? ov : null);
            if (owned != null) s.owned = s.owned.Union(owned).ToList();
            foreach (var kv in obj(r, "equipped") ?? new Dictionary<string, object>())
                if (Enum.TryParse(kv.Key, out Category c) && kv.Value is string id) s.equipped[c] = id;
            var st = obj(r, "settings");
            s.settings = new Settings { music = get(st, "music", true), sfx = get(st, "sfx", true), vibration = get(st, "vibration", true), quality = get(st, "quality", "high") };
            var daily = obj(r, "daily");
            if (daily != null && daily.TryGetValue("quests", out var qv) && qv is List<object> ql)
            {
                s.dailyDate = get(daily, "date", s.dailyDate);
                s.quests = ql.OfType<Dictionary<string, object>>().Select(q => new QuestState {
                    kind = get(q, "kind", "words"), target = get(q, "target", 1), reward = get(q, "reward", 0), progress = get(q, "progress", 0), claimed = get(q, "claimed", false) }).ToList();
            }
            var md = obj(r, "modes");
            if (md != null)
            {
                s.puzzleLast = get(md, "puzzleLast", ""); s.puzzleStreak = Math.Max(0, get(md, "puzzleStreak", 0));
                s.puzzlesSolved = Math.Max(0, get(md, "puzzlesSolved", 0)); s.endlessBest = Math.Max(0, get(md, "endlessBest", 0));
                s.quizSolved = Math.Max(0, get(md, "quizSolved", 0));
            }
            var q2 = obj(r, "quests2");
            if (q2 != null)
            {
                s.questDay = get(q2, "day", ""); s.questWeek = get(q2, "week", "");
                List<QuestState> ReadQuests(string k) => q2.TryGetValue(k, out var v) && v is List<object> l
                    ? l.OfType<Dictionary<string, object>>().Select(q => new QuestState {
                        kind = get(q, "kind", "words"), target = Math.Max(1, get(q, "target", 1)), reward = Math.Max(0, get(q, "reward", 0)),
                        progress = Math.Max(0, get(q, "progress", 0)), claimed = get(q, "claimed", false), item = get(q, "item", "coins") }).ToList()
                    : new List<QuestState>();
                s.dayQuests = ReadQuests("daily"); s.weekQuests = ReadQuests("weekly");
            }
            var lg = obj(r, "login");
            s.login = new LoginState { last = get(lg, "last", ""), streak = get(lg, "streak", 0), claimedDate = get(lg, "claimedDate", ""),
                day = Math.Max(0, Math.Min(6, get(lg, "day", 0))), lastSeen = Math.Max(0L, get(lg, "lastSeen", 0L)) };
            var sx = obj(r, "stats");
            s.stats = new Stats {
                wordsFound = get(sx, "wordsFound", 0), levelsCompleted = get(sx, "levelsCompleted", 0), bonusWords = get(sx, "bonusWords", 0), hintsUsed = get(sx, "hintsUsed", 0),
                mistakes = get(sx, "mistakes", 0), perfectLevels = get(sx, "perfectLevels", 0), playSeconds = get(sx, "playSeconds", 0.0), itemsBought = get(sx, "itemsBought", 0), bestStreak = get(sx, "bestStreak", 0),
                chestsOpened = get(sx, "chestsOpened", 0), noHintLevels = get(sx, "noHintLevels", 0), coinsEarned = get(sx, "coinsEarned", 0L), diamondsEarned = get(sx, "diamondsEarned", 0L) };
            s.achievements = strs(r.TryGetValue("achievements", out var av) ? av : null) ?? s.achievements;
            foreach (var kv in obj(r, "collection") ?? new Dictionary<string, object>())
                if (TextUtil.TryParse(kv.Key, out var l)) s.collection[l] = strs(kv.Value) ?? new List<string>();
            s.chests = strs(r.TryGetValue("chests", out var cv) ? cv : null) ?? s.chests;
            s.tutorialSeen = strs(r.TryGetValue("tutorialSeen", out var tv) ? tv : null) ?? s.tutorialSeen;
            foreach (var kv in obj(r, "bestTimes") ?? new Dictionary<string, object>()) s.bestTimes[kv.Key] = Convert.ToInt64(kv.Value);
            s.updatedAt = get(r, "updatedAt", 0L);
            var inv = obj(r, "inventory");
            if (inv != null)
            {
                s.inventory.Clear();
                foreach (var kv in inv) s.inventory[kv.Key] = Math.Max(0, Convert.ToInt32(kv.Value));
            }
            s.grants = new HashSet<string>(strs(r.TryGetValue("grants", out var gv) ? gv : null) ?? new List<string>());
            if (r.TryGetValue("ledger", out var lv) && lv is List<object> ll)
                s.ledger = ll.OfType<Dictionary<string, object>>().Select(e => new LedgerEntry {
                    time = get(e, "t", 0L), item = get(e, "i", ""), amount = get(e, "a", 0), after = get(e, "b", 0), reason = get(e, "r", ""), key = get<string>(e, "k", null) }).ToList();
            s.coins = Math.Max(0, s.coins); s.diamonds = Math.Max(0, s.diamonds);
            return s;
        }
    }

    public interface ISaveStorage { string Load(); void Store(string json); }
    public class MemoryStorage : ISaveStorage { public string Data; public string Load() => Data; public void Store(string j) => Data = j; }

    public class SaveStore
    {
        public SaveData Data;
        readonly ISaveStorage storage;
        public event Action Changed;
        public bool Dirty { get; private set; }

        public SaveStore(ISaveStorage storage)
        {
            this.storage = storage;
            string raw = storage.Load();
            Data = string.IsNullOrEmpty(raw) ? new SaveData() : SaveData.FromJson(raw);
            RollDaily();
        }

        /// Mutate, notify, and mark for saving (the app flushes on a short timer / pause).
        public void Update(Action<SaveData> fn)
        {
            fn(Data);
            Data.updatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            Dirty = true;
            Changed?.Invoke();
        }
        public void Flush() { storage.Store(Data.ToJson()); Dirty = false; }

        public void Reset()
        {
            var l = Data.lang;
            Data = new SaveData { lang = l };
            Update(_ => { });
            Flush();
        }

        public void RollDaily()
        {
            string t = Progression.TodayKey();
            if (Data.dailyDate != t) { Data.dailyDate = t; Data.quests = Progression.QuestsFor(t); }
        }

        public int MaxCompleted(Lang? lang = null) { var s = Data.stars[lang ?? Data.lang]; int n = 0; while (s.TryGetValue(n + 1, out var v) && v > 0) n++; return n; }
        public int Unlocked(Lang? lang = null) => MaxCompleted(lang) + 1;
        public int TotalStars(Lang? lang = null) => Data.stars[lang ?? Data.lang].Values.Sum();
        public int StarsOf(int id) => Data.stars[Data.lang].TryGetValue(id, out var v) ? v : 0;

        // ---------------------------------------------------------- transfer code
        public string ExportCode()
        {
            string json = Data.ToJson();
            return $"KZ1.{Checksum(json)}.{Convert.ToBase64String(Encoding.UTF8.GetBytes(json))}";
        }
        public bool ImportCode(string code)
        {
            var parts = (code ?? "").Trim().Split(new[] { '.' }, 3);
            if (parts.Length != 3 || parts[0] != "KZ1") return false;
            try
            {
                string json = Encoding.UTF8.GetString(Convert.FromBase64String(parts[2]));
                if (Checksum(json) != parts[1]) return false;
                Data = SaveData.FromJson(json);
                Update(_ => { });
                Flush();
                return true;
            }
            catch { return false; }
        }

        /// FNV-1a over UTF-16 code units in base 36 (same as the web build).
        public static string Checksum(string s)
        {
            uint h = 2166136261;
            foreach (char c in s) { h ^= c; h = unchecked(h * 16777619); }
            const string digits = "0123456789abcdefghijklmnopqrstuvwxyz";
            if (h == 0) return "0";
            var sb = new StringBuilder();
            while (h > 0) { sb.Insert(0, digits[(int)(h % 36)]); h /= 36; }
            return sb.ToString();
        }
    }
}
