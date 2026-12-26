// Unity side of the economy: owns the save, the wallet, the hint inventory and the reward manager,
// and keeps them on disk (EconomySaveSystem). One instance for the whole app (DontDestroyOnLoad).
// The save is written to persistentDataPath as a checksummed KZ1 code, with the previous good
// copy kept as a backup; a corrupt file falls back to the backup instead of wiping progress.
using System;
using System.IO;
using KelimeZirvesi.Core;
using UnityEngine;

namespace KelimeZirvesi.Game
{
    public class FileSaveStorage : ISaveStorage
    {
        readonly string path, backup;
        public FileSaveStorage(string dir)
        {
            path = Path.Combine(dir, "save.kz");
            backup = Path.Combine(dir, "save.bak.kz");
        }

        public string Load() => Decode(Read(path)) ?? Decode(Read(backup));

        public void Store(string json)
        {
            string code = $"KZ1.{SaveStore.Checksum(json)}.{Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json))}";
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, code);
            if (File.Exists(path))
            {
                if (Decode(Read(path)) != null) File.Copy(path, backup, true);   // keep the last good save
                File.Delete(path);
            }
            File.Move(tmp, path);
        }

        static string Read(string p) { try { return File.Exists(p) ? File.ReadAllText(p) : null; } catch { return null; } }

        static string Decode(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            var parts = code.Trim().Split(new[] { '.' }, 3);
            if (parts.Length != 3 || parts[0] != "KZ1") return null;
            try
            {
                string json = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(parts[2]));
                return SaveStore.Checksum(json) == parts[1] ? json : null;
            }
            catch { return null; }
        }
    }

    public class EconomyService : MonoBehaviour
    {
        static EconomyService instance;
        public static EconomyService Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("KZ Economy");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<EconomyService>();
                    instance.Init();
                }
                return instance;
            }
        }

        /// Forgets every manager; the next Instance reads the save from disk again.
        public static void Restart()
        {
            if (instance != null) Destroy(instance.gameObject);
            instance = null;
        }

        public SaveStore Store { get; private set; }
        public Wallet Wallet { get; private set; }
        public HintInventory Hints { get; private set; }
        public Shop Shop { get; private set; }
        public DailyRewardManager Daily { get; private set; }
        public QuestManager Quests { get; private set; }
        public ChestManager Chests { get; private set; }
        public CosmeticShop Cosmetics { get; private set; }
        public AchievementManager Achievements { get; private set; }
        public EventManager Events { get; private set; }
        public ModeManager Modes { get; private set; }
        public RewardManager Rewards { get; private set; }
        public EconomyConfig Config { get; private set; }

        float flushAt = -1;

        void Init()
        {
            Config = EconomyConfig.FromJson(Resources.Load<TextAsset>("Economy/economy")?.text);
            Store = new SaveStore(new FileSaveStorage(Application.persistentDataPath));
#if !UNITY_EDITOR
            if ((!File.Exists(Path.Combine(Application.persistentDataPath,"save.kz")) &&
                !File.Exists(Path.Combine(Application.persistentDataPath,"save.bak.kz"))))
                Store.Update(d => d.lang = Application.systemLanguage switch {
                    SystemLanguage.Turkish => Lang.tr, SystemLanguage.French => Lang.fr, _ => Lang.en
                });
#endif
            Wallet = new Wallet(Store);
            Hints = new HintInventory(Wallet, Config);
            Shop = new Shop(Wallet, Config);
            Daily = new DailyRewardManager(Store, Wallet, Config);
            Daily.Touch();
            // Rewards first: the quests listen to its progress events
            Rewards = new RewardManager(Store, Wallet, Config);
            Quests = new QuestManager(Store, Wallet, Config, Rewards);
            Quests.Roll();
            Chests = new ChestManager(Store, Wallet, Config);
            Cosmetics = new CosmeticShop(Store, Wallet, Config);
            Achievements = new AchievementManager(Store, Wallet, Config);
            Rewards.Progress += (kind, n) => Achievements.Touch();
            Events = new EventManager(Config);
            Rewards.Events = Events;
            Quests.Events = Events;
            Modes = new ModeManager(Store, Wallet, Config);
            Store.Changed += () => { if (flushAt < 0) flushAt = Time.unscaledTime + 0.5f; };
        }

        void Update()
        {
            if (flushAt >= 0 && Time.unscaledTime >= flushAt) Flush();
            Store.Data.stats.playSeconds += Time.unscaledDeltaTime;
        }

        public void Flush()
        {
            flushAt = -1;
            try { Store.Flush(); } catch (Exception e) { Debug.LogError("Kelime Zirvesi: save failed: " + e.Message); }
        }

        void OnApplicationPause(bool paused) { if (instance != this) return; Daily?.Touch(); if (paused) Flush(); }
        void OnApplicationQuit() { if (instance != this) return; Daily?.Touch(); Flush(); }
    }
}
