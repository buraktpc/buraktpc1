// Play screen: real levels played with the letter wheel in the portrait layout.
// With a WorldStage (stage 4) the middle zone shows the 3D word tower and the climber;
// without one it falls back to the stage 3 rows of letter boxes.
// Economy: the HUD shows coins and diamonds from the Wallet (always in sync); the hint button opens a
// tray of four hints (free ones first, then bought); the gold and diamond counters open the shop;
// the scroll button opens the daily and weekly quests;
// a won level opens the reward screen.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using KelimeZirvesi.Core;
using KelimeZirvesi.UI;
using KelimeZirvesi.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace KelimeZirvesi.Game
{
    [RequireComponent(typeof(PortraitRoot), typeof(AudioSource))]
    public partial class WheelPlayScreen : MonoBehaviour
    {
        public Lang language = Lang.tr;
        [Min(1)] public int level = 1;
        [Tooltip("Start at the first level the save has not finished yet.")]
        public bool continueFromSave = true;
        [Tooltip("Optional 3D tower, climber and camera. Empty = 2D ladder rows.")]
        public WorldStage stage;

        [Header("Icons")]
        public Texture2D iconShuffle;
        public Texture2D iconHint;
        public Texture2D iconHeart;
        public Texture2D iconSubmit;
        public Texture2D iconStar;

        [Header("Sounds")]
        [Tooltip("One clip per selected letter, rising in pitch.")]
        public AudioClip[] letterClips;
        public AudioClip correctClip, bonusClip, wrongClip, alreadyClip, completeClip, shuffleClip;
        public AudioClip[] climbClips;
        public AudioClip fallClip, failClip;
        AudioClip summitClip;
        [Tooltip("Looping background ambience.")]
        public AudioClip ambientClip;

        static readonly Color Sky = new Color(0.98f, 0.66f, 0.45f);
        static readonly Color Good = new Color(0.31f, 0.71f, 0.35f);
        static readonly Color GoodDark = new Color(0.08f, 0.33f, 0.12f);
        static readonly Color BadDark = new Color(0.5f, 0.06f, 0.1f);
        static readonly Color GoldDark = new Color(0.5f, 0.3f, 0.02f);

        PortraitRoot ui;
        AudioSource audioSource, victory, music, ambience;
        float victoryStart;
        bool celebrating;
        VisualElement routeBar, journey, hintDismiss;
        Label nextStep;
        Label routeCount;
        EconomyService eco;
        LadderGame game;
        LetterWheel wheel;
        Label title, hearts, toast, coinLabel, gemLabel, hintCount;
        VisualElement ladder, overlay, previewBox, coinPill, gemPill, hintBadge, hintPrice, hintTray, questBadge;
        Label questCount;
        VisualElement trophyBadge;
        enum PlayMode { Adventure, Puzzle, Endless, Quiz }
        VisualElement quizBox;
        Label quizText;
        PlayMode mode = PlayMode.Adventure;
        int adventureLevel = 1, endlessCleared, endlessLast;
        string endlessRun;
        VisualElement eventBanner;
        Label eventText;
        float eventCheckAt;
        Label trophyCount;
        readonly List<List<Label>> cells = new List<List<Label>>();
        readonly System.Random rng = new System.Random();
        float toastUntil;
        string runId;
        bool holdHud;          // keep the HUD counters still while rewards are flying in
        int shownCoins, shownGems;

        void Start()
        {
            Levels.Source = l => Resources.Load<TextAsset>($"Levels/levels-{l}")?.text;
            Strings.Source = l => Resources.Load<TextAsset>($"Strings/strings-{l}")?.text;
            Quiz.Source = n => Resources.Load<TextAsset>("Quiz/" + n)?.text;
            Strings.Ui = language;
            ui = GetComponent<PortraitRoot>();
            audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false;
            victory = gameObject.AddComponent<AudioSource>();
            victory.playOnAwake = false;
            victory.loop = false;
            summitClip = Resources.Load<AudioClip>("Alpine/SummitChime");
            eco = EconomyService.Instance;
            language = eco.Store.Data.lang;
            Strings.Ui = language;
            music = gameObject.AddComponent<AudioSource>();
            music.clip = Resources.Load<AudioClip>("Alpine/ValleyLoop");
            music.loop = true; music.volume = .21f;
            if (music.clip != null && eco.Store.Data.settings.music) music.Play();
            eco.Wallet.Changed += OnWalletChanged;
            eco.Quests.Changed += RefreshQuestBadge;
            eco.Cosmetics.Changed += OnCosmeticChanged;
            eco.Achievements.Changed += RefreshTrophyBadge;
            if (stage != null)
            {
                stage.ClimbStep += () => { if (climbClips != null && climbClips.Length > 0) Play(climbClips[rng.Next(climbClips.Length)], 0.45f); };
                if (ambientClip != null)
                {
                    var amb = ambience = gameObject.AddComponent<AudioSource>();
                    amb.clip = ambientClip; amb.loop = true; amb.volume = .14f; amb.mute = !eco.Store.Data.settings.sfx; amb.Play();
                }
            }
            InitCommerce();
            BuildLayout();
            IntroScreen.Show(ui.Root);
            if (continueFromSave) level = Mathf.Max(level, eco.Store.Unlocked(language));
            LoadLevel(level);
            InitCloud();
            if (eco.Daily.Status() == LoginStatus.Available) StartCoroutine(ShowDailySoon());
        }

        bool backDown, backPressed;

        // The back gesture presses and releases in one frame, and Android only adds its keyboard on the first
        // press, so polling Keyboard.current misses the first back after a cold start. Raw events do not.
        void OnInputEvent(InputEventPtr e, InputDevice device)
        {
            if (!(device is Keyboard keys) || !(e.IsA<StateEvent>() || e.IsA<DeltaStateEvent>())) return;
            if (!keys.escapeKey.ReadValueFromEvent(e, out float v)) return;
            bool down = v > 0.5f;
            if (down && !backDown) backPressed = true;
            backDown = down;
        }

        void OnEnable() { InputSystem.onEvent += OnInputEvent; }

        void OnDestroy() { bridge?.Dispose(); CloseCloud(); if (eco != null) { eco.Wallet.Changed -= OnWalletChanged; eco.Quests.Changed -= RefreshQuestBadge; eco.Cosmetics.Changed -= OnCosmeticChanged; eco.Achievements.Changed -= RefreshTrophyBadge; } }

        void Update()
        {
            PollCommerce();
            PollCloud();
            if (backPressed) { backPressed = false; GoBack(); }
            if (celebrating)
            {
                float elapsed = Time.unscaledTime - victoryStart;
                if (elapsed >= 1.45f) StopVictory();
                else victory.volume = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.02f, 1.45f, elapsed));
            }
            if (Time.unscaledTime >= eventCheckAt) RefreshEvent();
            if (toast != null && toastUntil > 0 && Time.time > toastUntil) { toast.style.opacity = 0; toastUntil = 0; if (previewBox.style.display == DisplayStyle.None) journey.style.display = DisplayStyle.Flex; }
        }

        // ---------------- layout ----------------

        void BuildLayout()
        {
            // with the 3D world behind the panel only the controls get a soft backdrop
            ui.Root.style.backgroundColor = stage != null ? Color.clear : Sky;
            if (stage != null)
            {
                ui.Controls.Image("controls_fade");
            }

            // HUD: level | coins, diamonds, hearts
            var hud = ui.Hud;
            hud.style.flexDirection = FlexDirection.Row;
            hud.style.alignItems = Align.Center;
            hud.style.paddingLeft = hud.style.paddingRight = 28;
            var titleBox = Pill(98).Enamel(AlpineUi.Finish.Summit, 98);
            titleBox.style.paddingRight = 26;
            titleBox.style.flexDirection = FlexDirection.Row;
            titleBox.style.alignItems = Align.Center;
            titleBox.style.paddingLeft = 16;
            var modeIcon = Ui.Icon("star_on", 66);
            modeIcon.style.marginRight = 8;
            titleBox.Add(modeIcon);
            title = Ui.Text("", 44, Color.white, 2);
            titleBox.Add(title);
            hud.Add(titleBox);
            // tapping the title opens the play modes (adventure, daily puzzle, endless)
            titleBox.AddManipulator(new Clickable(() => { Ui.Press(titleBox); ShowModes(); }));

            // A compact event banner above the wheel, outside the word tower.
            eventBanner = new VisualElement().Enamel(AlpineUi.Finish.Summit, 58);
            eventBanner.style.marginBottom = 4;
            eventBanner.style.alignSelf = Align.Center;
            eventBanner.style.height = 58;
            eventBanner.style.paddingLeft = eventBanner.style.paddingRight = 30;
            eventBanner.style.paddingBottom = 1;
            eventBanner.style.justifyContent = Justify.Center;
            eventText = Ui.Text("", 38, new Color(1f,.94f,.68f), 1);
            eventBanner.Add(eventText);
            eventBanner.pickingMode = PickingMode.Ignore;
            eventBanner.style.display = DisplayStyle.None;
            var gap = new VisualElement(); gap.style.flexGrow = 1; hud.Add(gap);
            var settings = new VisualElement().Enamel(AlpineUi.Finish.Midnight,92,true);
            settings.name = "settings";
            settings.style.width = settings.style.height = 92;
            settings.style.flexShrink = 0;
            settings.style.marginRight = 22;
            settings.generateVisualContent += DrawGear;
            settings.AddManipulator(new Clickable(ShowSettings));
            hud.Add(settings);
            coinPill = Counter("coin", out coinLabel, 238);
            gemPill = Counter("gem", out gemLabel, 186);
            var heartPill = Counter("heart", out hearts, 139);
            heartPill.AddManipulator(new Clickable(ShowHeartModes));
            gemPill.style.marginLeft = heartPill.style.marginLeft = 26;
            hud.Add(coinPill); hud.Add(gemPill); hud.Add(heartPill);
            // tapping the gold or diamond counter opens the shop
            foreach (var pill in new[] { coinPill, gemPill })
            {
                var plus = new VisualElement().Enamel(AlpineUi.Finish.Pine, 51, true);
                plus.style.position = Position.Absolute;
                plus.style.width = plus.style.height = 51;
                plus.style.right = -9; plus.style.bottom = -7;
                plus.style.justifyContent = Justify.Center;
                plus.style.paddingBottom = 1;
                plus.Add(Ui.Text("+", 39, Color.white, 2));
                plus.pickingMode = PickingMode.Ignore;
                pill.Add(plus);
                var target = pill;
                pill.AddManipulator(new Clickable(() => { Ui.Press(target); ShowShop(); }));
            }

            // World: the ladder rows (only without the 3D stage)
            ladder = new VisualElement { name = "ladder" };
            ladder.style.flexGrow = 1;
            ladder.style.flexDirection = FlexDirection.ColumnReverse;
            ladder.style.justifyContent = Justify.FlexStart;
            ladder.style.alignItems = Align.Center;
            ladder.style.paddingTop = ladder.style.paddingBottom = 20;
            ladder.pickingMode = PickingMode.Ignore;
            ui.World.Add(ladder);

            // Question mode: the question of the blue row, over the sky at the top of the world.
            quizBox = new VisualElement { name = "quiz", pickingMode = PickingMode.Ignore };
            quizBox.style.position = Position.Absolute;
            quizBox.style.top = 14; quizBox.style.left = quizBox.style.right = 44;
            quizBox.style.minHeight = 130;
            quizBox.style.paddingLeft = quizBox.style.paddingRight = 34;
            quizBox.style.paddingTop = quizBox.style.paddingBottom = 18;
            quizBox.style.justifyContent = Justify.Center;
            quizBox.style.backgroundColor = new Color(.05f, .13f, .25f, .93f);
            quizBox.Radius(34).Border(4, new Color(.43f, 1f, .98f, .85f));
            quizText = Ui.Text("", 42, Color.white);
            quizText.style.whiteSpace = WhiteSpace.Normal;
            quizBox.Add(quizText);
            quizBox.style.display = DisplayStyle.None;
            ui.World.Add(quizBox);


            // Controls: preview word, then shuffle | wheel | hint
            var c = ui.Controls;
            c.style.paddingBottom = 20;
            var top = new VisualElement();
            top.style.height = 120;
            top.style.justifyContent = Justify.Center;
            top.style.alignItems = Align.Center;
            previewBox = new VisualElement().Enamel(AlpineUi.Finish.Summit, 114);
            previewBox.style.height = 114;
            previewBox.style.flexDirection = FlexDirection.Row;
            previewBox.style.alignItems = Align.Center;
            previewBox.style.paddingLeft = previewBox.style.paddingRight = 24;
            previewBox.name = "preview";
            previewBox.style.display = DisplayStyle.None;
            routeBar = new VisualElement();
            routeBar.style.height = 52;
            routeBar.style.flexDirection = FlexDirection.Row;
            routeBar.style.alignItems = Align.Center;
            routeBar.style.paddingLeft = routeBar.style.paddingRight = 18;
            journey = new VisualElement();
            journey.style.alignItems = Align.Center;
            journey.Add(eventBanner);
            var trail = new VisualElement().Enamel(AlpineUi.Finish.Midnight, 60);
            trail.style.flexDirection = FlexDirection.Row;
            trail.style.height = 60;
            trail.style.alignItems = Align.Center;
            trail.style.paddingLeft = trail.style.paddingRight = 16;
            trail.Add(Ui.Icon("star_on", 40));
            routeCount = Ui.Text("", 32, Color.white, 1);
            nextStep = Ui.Text("", 34, new Color(.43f,1f,.98f), 1);
            nextStep.style.marginLeft = nextStep.style.marginRight = 16;
            trail.Add(nextStep);
            trail.Add(routeBar);
            trail.Add(routeCount);
            journey.Add(trail);
            top.Add(journey);
            top.Add(previewBox);
            toast = Ui.Text("", 44, Color.white, 2);
            toast.style.width = 606;
            toast.style.height = 104;
            toast.style.paddingLeft = toast.style.paddingRight = 14;
            toast.style.paddingBottom = 5;
            toast.style.whiteSpace = WhiteSpace.Normal;
            toast.style.position = Position.Absolute;
            toast.style.opacity = 0;
            top.Add(toast);
            c.Add(top);
            top.Add(QuestButton());
            top.Add(TrophyButton());

            var row = new VisualElement();
            row.style.flexGrow = 1;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.Center;
            row.Add(Ui.IconButton(iconShuffle, Strings.Get("shuffle"), "round_blue", ShuffleWheel, 150));
            wheel = new LetterWheel();
            wheel.style.flexGrow = 0;
            wheel.style.width = 620;
            wheel.style.height = Length.Percent(100);
            wheel.style.marginLeft = wheel.style.marginRight = 10;
            wheel.SubmitIcon = iconSubmit;
            wheel.SelectionChanged += OnSelection;
            wheel.WordSubmitted += OnWord;
            row.Add(wheel);
            row.Add(HintButton());
            c.Add(row);
            hintTray = BuildHintTray();
            // Keep taps off the board until the tray is dismissed.
            hintDismiss = new VisualElement { name = "hintDismiss" };
            hintDismiss.style.position = Position.Absolute;
            hintDismiss.style.left = hintDismiss.style.right = 0;
            hintDismiss.style.top = hintDismiss.style.bottom = 0;
            hintDismiss.style.backgroundColor = new Color(.02f,.08f,.18f,.32f);
            hintDismiss.style.display = DisplayStyle.None;
            hintDismiss.RegisterCallback<PointerDownEvent>(e => {
                if (e.target != hintDismiss) return;
                e.StopImmediatePropagation();
                CloseHintTray();
            });
            ui.Root.Add(hintDismiss);
            hintDismiss.Add(hintTray);
            hintDismiss.RegisterCallback<GeometryChangedEvent>(_ => AlignHintTray());
            c.RegisterCallback<GeometryChangedEvent>(_ => AlignHintTray());

            overlay = new VisualElement { name = "overlay" };
            overlay.style.position = Position.Absolute;
            overlay.style.left = overlay.style.right = overlay.style.top = overlay.style.bottom = 0;
            overlay.style.backgroundColor = new Color(0.1f, 0.05f, 0.2f, 0.7f);
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.style.display = DisplayStyle.None;
            overlay.RegisterCallback<PointerDownEvent>(_ => StopVictory(), TrickleDown.TrickleDown);
            ui.Root.Add(overlay);

            RefreshWallet(true);
        }

        static VisualElement PanelChip(float h)
        {
            return new VisualElement().Enamel(AlpineUi.Finish.Midnight, h);
        }

        static VisualElement Pill(float h)
        {
            var p = PanelChip(h);
            p.style.height = h;
            p.style.flexDirection = FlexDirection.Row;
            p.style.alignItems = Align.Center;
            p.style.justifyContent = Justify.Center;
            p.style.paddingBottom = 2;
            return p;
        }

        /// A HUD counter: a pill with a big icon overlapping its left end.
        static VisualElement Counter(string icon, out Label label, float width)
        {
            var box = new VisualElement();
            box.style.width = width;
            box.style.height = 96;
            var p = Pill(88);
            p.style.position = Position.Absolute;
            p.style.left = 0; p.style.right = 0; p.style.top = 5;
            p.style.paddingLeft = 74;
            p.style.paddingRight = icon == "heart" ? 10 : 19;
            label = Ui.Text("0", 39, icon == "coin" ? new Color(1f,.9f,.56f) : icon == "gem" ? new Color(.62f,.95f,1f) : Color.white, 1);
            label.style.flexShrink = 0;
            p.Add(label);
            box.Add(p);
            var bezel = new VisualElement().Enamel(AlpineUi.Finish.Midnight, 94, true);
            bezel.style.position = Position.Absolute;
            bezel.style.width = bezel.style.height = 94;
            bezel.style.left = -10; bezel.style.top = 1;
            box.Add(bezel);
            var ic = Ui.Icon(icon, 72);
            ic.style.position = Position.Absolute;
            ic.style.left = 1; ic.style.top = 12;
            box.Add(ic);
            return box;
        }

        VisualElement HintButton()
        {
            var col = Ui.IconButton(iconHint, null, "round_gold", ToggleHintTray, 150);
            var button = col[0];
            // free-hint count badge (top right) or, with none left, the coin price underneath
            hintBadge = new VisualElement().Enamel(AlpineUi.Finish.Berry, 56, true);
            hintBadge.style.position = Position.Absolute;
            hintBadge.style.width = hintBadge.style.height = 62;
            hintBadge.style.right = -6; hintBadge.style.top = -6;
            hintBadge.style.justifyContent = Justify.Center;
            hintCount = Ui.Text("0", 34, Color.white, 3, BadDark);
            hintBadge.Add(hintCount);
            hintBadge.pickingMode = PickingMode.Ignore;
            button.Add(hintBadge);
            hintPrice = new VisualElement();
            hintPrice.style.flexDirection = FlexDirection.Row;
            hintPrice.style.alignItems = Align.Center;
            hintPrice.style.height = 50;
            col.Add(hintPrice);
            return col;
        }

        // ---------------- wallet / HUD ----------------

        void OnWalletChanged(string item, int before, int after)
        {
            UpdateShopBalance();
            if (item.StartsWith("hint:")) RefreshHintButton();
            if (!holdHud) RefreshWallet(false);
        }

        void RefreshWallet(bool instant)
        {
            if (instant) { shownCoins = eco.Wallet.Coins; shownGems = eco.Wallet.Diamonds; }
            CountTo(coinLabel, () => shownCoins, v => shownCoins = v, eco.Wallet.Coins, instant);
            CountTo(gemLabel, () => shownGems, v => shownGems = v, eco.Wallet.Diamonds, instant);
            RefreshHintButton();
        }

        void SetBalance(Label label, int value)
        {
            label.text = value.ToString("N0");
            float available = label == coinLabel ? 132 : 80;
            label.style.fontSize = Mathf.Min(39, available / (0.66f * label.text.Length));
        }

        void CountTo(Label label, Func<int> get, Action<int> set, int target, bool instant)
        {
            int from = get();
            if (instant || from == target) { set(target); SetBalance(label, target); return; }
            float start = Time.realtimeSinceStartup;
            IVisualElementScheduledItem job = null;
            job = label.schedule.Execute(() =>
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / 0.6f);
                int v = Mathf.RoundToInt(Mathf.Lerp(from, target, 1 - (1 - t) * (1 - t)));
                set(v);
                SetBalance(label, v);
                if (t >= 1) job.Pause();
            }).Every(16);
        }

        void RefreshHintButton()
        {
            if (hintBadge == null) return;
            int free = 0;
            foreach (var t in TrayHints) free += eco.Hints.Count(t);
            hintBadge.style.display = free > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            hintCount.text = free.ToString();
            hintPrice.Clear();
            hintPrice.Add(Ui.Caption(Strings.Get("hint")));
            if (hintTray != null && hintTray.style.display == DisplayStyle.Flex) RefreshHintTray();
        }

        // ---------------- game ----------------

        void LoadLevel(int id)
        {
            StopVictory();
            var data = mode == PlayMode.Quiz ? Quiz.Level(id) : Levels.Level(language, id);
            level = data.id;
            game = new LadderGame(data, language) { Relaxed = mode != PlayMode.Endless && eco.Store.Data.relaxed };
            runId = Guid.NewGuid().ToString("N");
            if (mode == PlayMode.Adventure) adventureLevel = level;
            title.text = mode == PlayMode.Puzzle ? Strings.Get("eco.mode.puzzleShort")
                       : mode == PlayMode.Endless ? Strings.Fmt("eco.mode.endlessShort", endlessCleared + 1)
                       : mode == PlayMode.Quiz ? $"Soru · {level}"
                       : $"{Strings.Get("level")} {level}";
            title.style.fontSize = Mathf.Min(44, 326f / Mathf.Max(1,title.text.Length));
            RefreshEvent();
            wheel.SetLetters(data.letters, language);
            if (stage != null)
            {
                var shown = new string[game.Words.Length];
                for (int i = 0; i < shown.Length; i++) shown[i] = TextUtil.Upper(game.Words[i], language);
                stage.LoadLevel(game.Words, (i, p) => p < shown[i].Length ? shown[i][p].ToString() : game.Words[i][p].ToString());
                ladder.Clear();
                cells.Clear();
            }
            else BuildLadder();
            toast.style.opacity = 0;
            toastUntil = 0;
            RefreshLadder();
            SetPreview("");
            overlay.style.display = DisplayStyle.None;
            CloseHintTray();
            holdHud = false;
            RefreshWallet(false);
            RefreshHud();
            RefreshQuestBadge();
            RefreshTrophyBadge();
            ApplyCosmetics();
        }

        void BuildLadder()
        {
            ladder.Clear();
            cells.Clear();
            int longest = 1;
            foreach (var w in game.Words) longest = Mathf.Max(longest, w.Length);
            float box = Mathf.Min(110, 900f / longest);
            for (int i = 0; i < game.Words.Length; i++)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.marginTop = row.style.marginBottom = 6;
                row.pickingMode = PickingMode.Ignore;
                var list = new List<Label>();
                foreach (char _ in game.Words[i])
                {
                    var l = Ui.Text("", box * 0.6f, LetterWheel.Ink);
                    l.Radius(box * 0.18f).Border(4, new Color(1, 1, 1, 0.85f));
                    l.style.width = l.style.height = box;
                    l.style.marginLeft = l.style.marginRight = 5;
                    list.Add(l);
                    row.Add(l);
                }
                cells.Add(list);
                ladder.Add(row);
            }
        }

        void RefreshLadder()
        {
            var clues = game.Level.clues;
            quizBox.style.display = clues != null && game.Active >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (clues != null && game.Active >= 0) quizText.text = clues[game.Active];
            bool waiting = game.Active >= 0 && game.FoundCount > game.Active;
            nextStep.style.display = waiting ? DisplayStyle.Flex : DisplayStyle.None;
            routeBar.style.display = waiting ? DisplayStyle.None : DisplayStyle.Flex;
            if (waiting)
                nextStep.text = language == Lang.tr ? $"Turkuaz sıra · {game.Words[game.Active].Length} harf" :
                    Tr("", "Blue row · ", "Ligne bleue · ") + game.Words[game.Active].Length + Tr("", " letters", " lettres");
            if (routeBar.childCount != game.Words.Length)
            {
                routeBar.Clear();
                foreach (var word in game.Words)
                {
                    var mark = new VisualElement();
                    var s = mark.style;
                    s.width = 50; s.height = 22;
                    s.marginLeft = s.marginRight = 5;
                    s.flexShrink = 0;
                    routeBar.Add(mark);
                }
            }
            routeCount.text = $"{game.FoundCount}/{game.Words.Length}";
            for (int j = 0; j < game.Words.Length; j++)
                routeBar[j].Enamel(game.Found[j] ? AlpineUi.Finish.Honey :
                    j == game.Active ? AlpineUi.Finish.Glacier : AlpineUi.Finish.Slate, 22);
            if (stage != null) return;
            for (int i = 0; i < cells.Count; i++)
            {
                string w = game.Words[i];
                bool active = i == game.Active;
                for (int p = 0; p < w.Length; p++)
                {
                    bool shown = game.Found[i] || game.Revealed[i].Contains(p);
                    var cell = cells[i][p];
                    cell.text = shown ? TextUtil.Upper(w[p].ToString(), language) : "";
                    cell.style.backgroundColor = game.Found[i] ? Good : active ? new Color(1, 1, 1, 0.92f) : new Color(1, 1, 1, 0.55f);
                    cell.style.color = game.Found[i] ? Color.white : LetterWheel.Ink;
                }
            }
        }

        void RefreshHud()
        {
            hearts.text = game.Relaxed ? "∞" : game.Hearts.ToString();
        }

        void ShowHeartModes()
        {
            if (!Playing) return;
            wheel.ClearSelection();
            overlay.Clear();
            if (mode == PlayMode.Endless) { CloseOverlay(); Toast(Tr("Sonsuz modda klasik can","Classic lives in Endless","Vies classiques en mode infini"),Ui.OutlineDark); return; }
            var card = Card(Local("Can ayarları", "Lives"), 932);
            var body = card[0];
            foreach (var relaxed in new[] { false, true })
            {
                var selected = game.Relaxed == relaxed;
                var name = relaxed ? Local("Rahat", "Relaxed") : Local("Klasik", "Classic");
                var button = Ui.Button(name + (selected ? Local("  ·  Seçili","  ·  Selected") : ""),
                    selected ? "btn_green" : "btn_blue", () => {
                        game.Relaxed = relaxed;
                        eco.Store.Update(d => d.relaxed = relaxed);
                        eco.Flush();
                        RefreshHud();
                        CloseOverlay();
                    }, 660, 116);
                button.name = relaxed ? "relaxed" : "classic";
                body.Add(button);
                string info = relaxed ? Local("Yanlış cevap can götürmez. Yıldızlar için hatasız oyna.", "Mistakes cost stars but no lives.") :
                    Tr($"Bölüme göre can sayısı değişir. Kalan canın: {game.Hearts}", $"Lives depend on the level. Remaining: {game.Hearts}", $"Les vies dépendent du niveau. Il en reste {game.Hearts}.");
                var note = Ui.Text(info, 35, Ui.Ink);
                note.style.width = 765;
                note.style.whiteSpace = WhiteSpace.Normal;
                note.style.marginTop = 10; note.style.marginBottom = 32;
                body.Add(note);
            }
            body.Add(DismissButton("eco.shop.close", CloseOverlay));
            OpenOverlay(card);
        }

        void OnSelection(string word, int count, bool added)
        {
            SetPreview(word);
            if (added && count > 0 && letterClips != null && letterClips.Length > 0)
                Play(letterClips[Mathf.Min(count - 1, letterClips.Length - 1)]);
        }

        void OnWord(string word)
        {
            SetPreview("");
            if (game.Complete || game.Failed) return;
            var r = game.Submit(word);
            switch (r.kind)
            {
                case SubmitKind.Target:
                    wheel.Celebrate();
                    var great = Strings.Array("great");
                    Toast(r.climbFrom == r.climbTo ? Tr("Önce turkuaz sırayı bul","Solve the blue row first","Trouve la ligne bleue") :
                        great.Length > 0 ? great[rng.Next(great.Length)] : "!", GoodDark);
                    Play(correctClip);
                    if (stage != null) stage.Solved(r.index, r.climbFrom, r.climbTo, game.Active, r.complete, () => ShowEnd(true));
                    break;
                case SubmitKind.Bonus:
                    int coins = eco.Rewards.BonusWord(language, level, r.word ?? word);
                    Toast(coins > 0 ? Strings.Fmt("bonus", coins) : Strings.Get("eco.bonusNoCoins"), GoldDark);
                    if (coins > 0) FlyIcons("coin", toast, coinPill, 4, null);
                    Play(bonusClip);
                    break;
                case SubmitKind.Already:
                case SubmitKind.AlreadyBonus:
                    Toast(Strings.Get("already"), Ui.OutlineDark);
                    Play(alreadyClip);
                    break;
                case SubmitKind.Short:
                    Toast(Strings.Get("tooShort"), Ui.OutlineDark);
                    break;
                default:
                    wheel.Shake();
                    Toast(Strings.Get("wrong"), BadDark);
                    Play(wrongClip);
                    if (stage != null)
                    {
                        stage.Wrong(game.Active, r.failed);
                        if (r.failed) Play(fallClip);
                    }
                    break;
            }
            RefreshLadder();
            RefreshHud();
            if (stage != null)
            {
                // the stage calls ShowEnd(true) once the climber has reached the summit
                if (game.Failed) StartCoroutine(ShowEndLater(false, 1.4f));
            }
            else if (game.Complete) ShowEnd(true);
            else if (game.Failed) ShowEnd(false);
        }

        IEnumerator ShowDailySoon()
        {
            while (IntroScreen.Showing) yield return null;
            yield return new WaitForSeconds(0.8f);
            if (overlay.style.display != DisplayStyle.Flex) ShowDaily();
        }

        IEnumerator ShowEndLater(bool won, float delay)
        {
            yield return new WaitForSeconds(delay);
            ShowEnd(won);
        }

        void ShuffleWheel()
        {
            wheel.Shuffle(rng);
            SetPreview("");
            Play(shuffleClip);
        }

        // ---------------- hints ----------------

        static readonly HintType[] TrayHints = { HintType.bulb, HintType.magnifier, HintType.hammer, HintType.compass };

        bool Playing => game != null && !game.Complete && !game.Failed && overlay.style.display != DisplayStyle.Flex;

        /// The hint button opens a tray of the four hints above the wheel.
        void AlignHintTray()
        {
            if (hintTray == null || hintDismiss.panel == null) return;
            var area = hintDismiss.WorldToLocal(ui.Controls.worldBound);
            hintTray.style.top = area.yMin - 250;
            hintTray.style.left = area.xMin + 40;
            hintTray.style.width = Mathf.Max(1, area.width - 80);
        }

        void ToggleHintTray()
        {
            if (hintTray.style.display == DisplayStyle.Flex) { CloseHintTray(); return; }
            if (!Playing) return;
            RefreshHintTray();
            hintDismiss.style.display = DisplayStyle.Flex;
            AlignHintTray();
            hintTray.style.display = DisplayStyle.Flex;
            Ui.PopIn(hintTray, 0.3f);
        }

        void CloseHintTray()
        {
            if (hintDismiss != null) hintDismiss.style.display = DisplayStyle.None;
            if (hintTray != null) hintTray.style.display = DisplayStyle.None;
        }

        VisualElement BuildHintTray()
        {
            var tray = new VisualElement().Skin("pill_white", 230, 96);
            tray.name = "hintTray";
            tray.style.position = Position.Absolute;
            tray.style.left = 40;
            tray.style.top = -250;
            tray.style.height = 240;
            tray.style.flexDirection = FlexDirection.Row;
            tray.style.justifyContent = Justify.SpaceAround;
            tray.style.alignItems = Align.Center;
            tray.style.paddingLeft = tray.style.paddingRight = 30;
            tray.style.paddingBottom = 14;
            tray.style.display = DisplayStyle.None;
            return tray;
        }

        void RefreshHintTray()
        {
            if (hintTray == null) return;
            hintTray.Clear();
            foreach (var t in TrayHints)
            {
                var type = t;
                var slot = new VisualElement();
                slot.style.alignItems = Align.Center;
                slot.style.width = 210;
                var disc = new VisualElement().Image("token_cream");
                disc.style.width = disc.style.height = 140;
                disc.style.alignItems = Align.Center; disc.style.justifyContent = Justify.Center;
                disc.style.paddingBottom = 10;
                disc.Add(Ui.Icon("hint_" + type, 104));
                int n = eco.Hints.Count(type);
                if (n > 0)
                {
                    var badge = new VisualElement().Enamel(AlpineUi.Finish.Berry, 56, true);
                    badge.style.position = Position.Absolute;
                    badge.style.width = badge.style.height = 58;
                    badge.style.right = -8; badge.style.top = -8;
                    badge.style.justifyContent = Justify.Center;
                    badge.Add(Ui.Text(n.ToString(), 32, Color.white, 3, BadDark));
                    badge.pickingMode = PickingMode.Ignore;
                    disc.Add(badge);
                }
                slot.Add(disc);
                var cap = new VisualElement();
                cap.style.flexDirection = FlexDirection.Row;
                cap.style.alignItems = Align.Center;
                cap.style.height = 52;
                if (n > 0) cap.Add(Ui.Text(Strings.Get("eco.hint." + type), 32, Ui.Purple));
                else
                {
                    cap.Add(Ui.Icon("coin", 38));
                    var price = Ui.Text(eco.Hints.Price(type).coins.ToString(), 34, Ui.Purple);
                    price.style.marginLeft = 4;
                    cap.Add(price);
                }
                slot.Add(cap);
                slot.AddManipulator(new Clickable(() => { Ui.Press(disc); OnHintSlot(type); }));
                hintTray.Add(slot);
            }
            if (language == Lang.tr && game.Active >= 0 && Clues.TryGetValue(game.Words[game.Active],out var clue))
            {
                var tip = Ui.Text(clue,36,Color.white,1).Enamel(AlpineUi.Finish.Summit,86);
                tip.style.position = Position.Absolute;
                tip.style.top = -90; tip.style.left = tip.style.right = 0;
                tip.style.height = 86;
                tip.style.paddingBottom = 5;
                hintTray.Add(tip);
            }
        }

        void OnHintSlot(HintType type)
        {
            if (!Playing) return;
            if (game.Active < 0) { Toast(Strings.Get("nothingToReveal"), Ui.OutlineDark); return; }
            CloseHintTray();
            if (eco.Hints.Count(type) > 0) ApplyHint(type, null);
            else ShowHintShop(type);
        }

        /// Uses a hint: checks it can do something and can be paid, applies its effect, then takes
        /// the free one or the price in `pay`. Nothing is charged for a hint that has no effect.
        void ApplyHint(HintType type, Currency? pay)
        {
            if (pay != null && !eco.Hints.CanAfford(type, pay.Value))
            {
                Toast(Strings.Get(pay == Currency.coins ? "notEnough" : "eco.notEnoughGems"), BadDark);
                return;
            }
            if (game.Active < 0) { Toast(Strings.Get("nothingToReveal"), Ui.OutlineDark); return; }
            switch (type)
            {
                case HintType.bulb:
                    {
                        var r = game.RevealLetter();
                        if (r == null) { Toast(Strings.Get("nothingToReveal"), Ui.OutlineDark); return; }
                        Charge(type, pay);
                        ShowReveal(r);
                        break;
                    }
                case HintType.magnifier:
                    {
                        var list = game.RevealAcross(eco.Config.magnifierRungs);
                        if (list.Count == 0) { Toast(Strings.Get("nothingToReveal"), Ui.OutlineDark); return; }
                        Charge(type, pay);
                        foreach (var r in list) ShowReveal(r);
                        break;
                    }
                case HintType.hammer:
                    {
                        // the active rung is always unsolved, so the hammer never completes a rung twice
                        var r = game.AutoComplete();
                        if (r == null) { Toast(Strings.Get("nothingToReveal"), Ui.OutlineDark); return; }
                        Charge(type, pay);
                        wheel.Celebrate();
                        Play(correctClip);
                        RefreshLadder();
                        if (stage != null) stage.Solved(r.index, r.climbFrom, r.climbTo, game.Active, r.complete, () => ShowEnd(true));
                        else if (game.Complete) ShowEnd(true);
                        break;
                    }
                case HintType.compass:
                    {
                        var sg = game.Suggest();
                        if (sg == null || sg.wheelSlot < 0) { Toast(Strings.Get("nothingToReveal"), Ui.OutlineDark); return; }
                        Charge(type, pay);
                        wheel.HighlightOriginal(sg.wheelSlot);
                        Play(bonusClip);
                        break;
                    }
            }
            RefreshHintButton();
        }

        void Charge(HintType type, Currency? pay)
        {
            eco.Hints.Use(type, pay);   // cannot fail: checked before the effect
            eco.Rewards.HintUsed();
        }

        void ShowReveal(Reveal r)
        {
            RefreshLadder();
            Play(bonusClip);
            if (stage != null)
            {
                stage.Revealed(r.index, r.pos);
                if (r.solved != null) stage.Solved(r.solved.index, r.solved.climbFrom, r.solved.climbTo, game.Active, r.solved.complete, () => ShowEnd(true));
                return;
            }
            if (game.Complete) ShowEnd(true);
        }

        void ShowHintShop(HintType type)
        {
            wheel.ClearSelection();
            overlay.Clear();
            var card = Card(Strings.Get("eco.hint." + type), 820);
            var body = card[0];
            var icon = new VisualElement().Image("token_cream");
            icon.style.width = icon.style.height = 180;
            icon.style.alignItems = Align.Center; icon.style.justifyContent = Justify.Center;
            icon.style.paddingBottom = 14;
            icon.Add(Ui.Icon("hint_" + type, 130));
            body.Add(icon);
            var desc = Ui.Text(Strings.Get("eco.hint." + type + "Desc"), 40, Ui.Ink);
            desc.style.whiteSpace = WhiteSpace.Normal;
            desc.style.marginTop = 16; desc.style.marginBottom = 10;
            body.Add(desc);
            var noneLeft = Ui.Text(Strings.Get("eco.noFreeHints"), 34, new Color(0.55f, 0.35f, 0.2f));
            noneLeft.style.whiteSpace = WhiteSpace.Normal;
            body.Add(noneLeft);
            var p = eco.Hints.Price(type);
            body.Add(PriceButton("coin", p.coins, "btn_green", eco.Hints.CanAfford(type, Currency.coins), Currency.coins, () => { CloseOverlay(); ApplyHint(type, Currency.coins); }));
            body.Add(PriceButton("gem", p.diamonds, "btn_blue", eco.Hints.CanAfford(type, Currency.diamonds), Currency.diamonds, () => { CloseOverlay(); ApplyHint(type, Currency.diamonds); }));
            var cancel = DismissButton("back", CloseOverlay);
            cancel.style.marginTop = 18;
            body.Add(cancel);
            OpenOverlay(card);
        }

        VisualElement PriceButton(string icon, int price, string skin, bool affordable, Currency c, Action buy, string caption = null, float width = 560, float height = 130)
        {
            var b = new VisualElement().Skin(skin, height);
            b.style.width = width; b.style.height = height;
            b.style.marginTop = 18;
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.paddingBottom = height * 0.03f;
            float k = height / 130f;
            if (caption != "") b.Add(Ui.Text(caption ?? Strings.Get("buy"), 46 * k, Color.white, 5));
            var ic = Ui.Icon(icon, 70 * k);
            if (caption != "") ic.style.marginLeft = 24 * k;
            b.Add(ic);
            b.Add(Ui.Text(price.ToString("N0"), 50 * k, Color.white, 5));
            if (!affordable) b.style.opacity = 0.55f;
            b.AddManipulator(new Clickable(() =>
            {
                Ui.Press(b);
                if (affordable) buy();
                else Toast(Strings.Get(c == Currency.coins ? "notEnough" : "eco.notEnoughGems"), BadDark);
            }));
            return b;
        }

        // ---------------- quests ----------------

        VisualElement QuestButton()
        {
            var b = new VisualElement().Enamel(AlpineUi.Finish.Summit, 122, true);
            b.name = "questButton";
            b.style.position = Position.Absolute;
            b.style.left = 70; b.style.top = 0;
            b.style.width = b.style.height = 122;
            b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
            b.style.paddingBottom = 0;
            b.Add(Ui.Icon("quest", 78));
            questBadge = new VisualElement().Enamel(AlpineUi.Finish.Berry, 56, true);
            questBadge.style.position = Position.Absolute;
            questBadge.style.width = questBadge.style.height = 50;
            questBadge.style.right = -8; questBadge.style.top = -8;
            questBadge.style.justifyContent = Justify.Center;
            questCount = Ui.Text("0", 28, Color.white, 3, BadDark);
            questBadge.Add(questCount);
            questBadge.pickingMode = PickingMode.Ignore;
            b.Add(questBadge);
            b.AddManipulator(new Clickable(() => { Ui.Press(b); ShowQuests(false); }));
            return b;
        }

        void RefreshQuestBadge()
        {
            if (questBadge == null) return;
            int n = eco.Quests.Claimable + eco.Quests.SummitReady;
            questBadge.style.display = n > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            questCount.text = n.ToString();
        }

        void ShowQuests(bool weekly)
        {
            if (game != null && (game.Complete || game.Failed)) return;
            if (overlay.style.display == DisplayStyle.Flex && holdHud) return;
            CloseHintTray();
            wheel.ClearSelection();
            overlay.Clear();
            var card = Card(Strings.Get("eco.quest.title"), 980);
            var body = card[0];
            body.style.paddingLeft = body.style.paddingRight = 34;
            var tabs = new VisualElement();
            tabs.style.flexDirection = FlexDirection.Row;
            tabs.style.marginBottom = 10;
            var list = new VisualElement();
            list.style.width = Length.Percent(100);
            var note = Ui.Text("", 32, Ui.Blue);
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.marginTop = 14;
            Action<bool> fill = null;
            fill = w =>
            {
                tabs.Clear();
                foreach (var tw in new[] { false, true })
                {
                    var t = tw;
                    var tab = Ui.Button(Strings.Get(t ? "eco.quest.weekly" : "eco.quest.daily"), t == w ? "btn_green" : "btn_blue", () => fill(t), 266, 96);
                    tab.style.marginRight = 12;
                    tabs.Add(tab);
                }
                void SummitTab()
                {
                    list.Clear();
                    var banner = new VisualElement().Enamel(AlpineUi.Finish.Summit, 138);
                    banner.style.height = 138;
                    banner.style.marginTop = 16;
                    banner.style.justifyContent = Justify.Center;
                    banner.Add(Ui.Text(Local("Zirve Yolu","Summit Trail"),46,Color.white,2));
                    banner.Add(Ui.Text(Local("Bölüm bitir, bulduğun kelimeler sayılsın","Finish levels to bank words"),32,new Color(1,.91f,.55f)));
                    list.Add(banner);
                    for (int j=0;j<QuestManager.Summit.Length;j++)
                    {
                        int index = j;
                        var t = QuestManager.Summit[j];
                        string[] stops = language == Lang.tr ? new[]{"Çamlık","Buz Gölü","Zirve"} : language == Lang.fr ? new[]{"Pinède","Lac gelé","Sommet"} : new[]{"Pines","Ice Lake","Summit"};
                        list.Add(QuestRow(stops[j], eco.Quests.SummitWords, t.target, t.item, t.amount, eco.Quests.SummitPaid(t.target),
                            row => { if(eco.Quests.ClaimSummit(index)) QuestPaid(row,t.item,t.amount,SummitTab); }, j==2?"levels":j==1?"bonus":"stars3"));
                    }
                    note.text = Strings.Get("eco.quest.weeklyReset");
                    for(int i=0;i<tabs.childCount;i++) tabs[i].Enamel(i==2 ? AlpineUi.Finish.Pine : AlpineUi.Finish.Glacier,96);
                }
                var summitTab = Ui.Button(Local("Zirve Yolu","Summit Trail"),"btn_orange",SummitTab,292,96);
                tabs.Add(summitTab);
                FillQuests(list, w, () => fill(w));
                note.text = Strings.Get(w ? "eco.quest.weeklyReset" : "eco.quest.dailyReset");
            };
            body.Add(tabs);
            body.Add(list);
            body.Add(note);
            var close = DismissButton("eco.shop.close", CloseOverlay);
            close.style.marginTop = 18;
            body.Add(close);
            fill(weekly);
            OpenOverlay(card);
        }

        void FillQuests(VisualElement list, bool weekly, Action refill)
        {
            list.Clear();
            var qs = weekly ? eco.Quests.Weekly : eco.Quests.Daily;
            for (int i = 0; i < qs.Count; i++)
            {
                var q = qs[i];
                int index = i;
                list.Add(QuestRow(Strings.Fmt("eco.quest.kind." + q.kind, q.target), q.progress, q.target, q.item, q.reward * eco.Events.Multiplier("quests2x"), q.claimed,
                    row => { if (eco.Quests.Claim(weekly, index)) QuestPaid(row, q.item, eco.Quests.LastPaid, refill); }, q.kind));
            }
            if (!weekly)
            {
                var done = qs.Count(q => QuestManager.Done(q));
                list.Add(QuestRow(Strings.Get("eco.quest.allDaily"), done, qs.Count, eco.Config.dailyAllItem, eco.Config.dailyAllAmount, eco.Quests.AllDailyClaimed,
                    row => { if (eco.Quests.ClaimAllDaily()) QuestPaid(row, eco.Config.dailyAllItem, eco.Config.dailyAllAmount, refill); }, "all"));
            }
        }

        VisualElement QuestRow(string title, int progress, int target, string item, int amount, bool claimed, Action<VisualElement> claim, string kind = "achievement")
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 172;
            row.style.paddingLeft = 24;
            row.style.paddingRight = 10;
            row.style.paddingTop = row.style.paddingBottom = 10;
            row.style.marginTop = 14;
            bool ready = !claimed && progress >= target;
            row.Radius(32).Border(3, ready ? Ui.Mint : new Color(0.76f,0.85f,0.93f));
            row.style.backgroundColor = ready ? new Color(0.86f,1f,0.95f) : Color.white;
            string symbol = kind switch
            {
                "levels" => "trophy", "stars3" => "star_on", "bonus" => "gem",
                "nohint" => "hint_compass", "hints" => "hint_bulb", "all" => "chest",
                "achievement" => "trophy", _ => "quest"
            };
            var medal = new VisualElement().Surface(ready ? Ui.Mint : kind == "all" ? Ui.Navy : Ui.Blue, 28);
            medal.style.width = medal.style.height = 88;
            medal.style.flexShrink = 0;
            medal.style.marginRight = 20;
            medal.style.alignItems = Align.Center;
            medal.style.justifyContent = Justify.Center;
            medal.Add(Ui.Icon(symbol, 63));
            row.Add(medal);
            var left = new VisualElement();
            left.style.flexGrow = 1;
            left.style.flexBasis = 0;
            left.style.minWidth = 0;
            var t = Ui.Text(title, 35, Ui.Ink);
            t.style.unityTextAlign = TextAnchor.MiddleLeft;
            t.style.whiteSpace = WhiteSpace.Normal;
            left.Add(t);
            var bar = new VisualElement();
            bar.style.height = 38; bar.style.width = Length.Percent(100); bar.style.marginTop = 13;
            bar.style.backgroundColor = Ui.Navy;
            bar.Radius(15);
            var fillBar = new VisualElement();
            fillBar.style.height = Length.Percent(100);
            fillBar.style.width = Length.Percent(100f * Mathf.Clamp01(progress / (float)Mathf.Max(1, target)));
            fillBar.style.backgroundColor = progress >= target ? Ui.Mint : Ui.Blue;
            fillBar.Radius(15);
            bar.Add(fillBar);
            var count = Ui.Text(Mathf.Min(progress, target) + " / " + target, 27, Color.white, 1, Ui.OutlineDark);
            count.style.position = Position.Absolute;
            count.style.left = 0; count.style.right = 0; count.style.top = 0; count.style.bottom = 0;
            bar.Add(count);
            left.Add(bar);
            row.Add(left);

            var right = new VisualElement();
            right.style.width = 240;
            right.style.flexShrink = 0;
            right.style.alignItems = Align.Center;
            var reward = new VisualElement();
            reward.style.flexDirection = FlexDirection.Row;
            reward.style.alignItems = Align.Center;
            reward.Add(Ui.Icon(ItemIcon(item), 56));
            var amt = Ui.Text(amount.ToString("N0"), 38, Ui.Ink);
            amt.style.marginLeft = 6;
            reward.Add(amt);
            right.Add(reward);
            if (claimed)
            {
                right.Add(Ui.Text(Strings.Get("eco.quest.done"), 32, new Color(0.2f, 0.55f, 0.25f)));
                row.style.opacity = 0.6f;
            }
            else if (progress >= target)
            {
                var b = Ui.Button(Strings.Get("eco.quest.claim"), "btn_green", () => claim(row), 210, 84);
                b.style.marginTop = 4;
                right.Add(b);
            }
            row.Add(right);
            return row;
        }

        void QuestPaid(VisualElement from, string item, int amount, Action refill)
        {
            Play(completeClip);
            holdHud = true;
            VisualElement target = item == "diamonds" ? gemPill : coinPill;
            FlyIcons(ItemIcon(item), from, target, Mathf.Clamp(amount / 20, 3, 8), () =>
            {
                holdHud = false;
                RefreshWallet(false);
                RefreshQuestBadge();
                RefreshTrophyBadge();
            });
            refill();
        }

        // ---------------- play modes and events ----------------

        int LevelCount => Mathf.Max(1, Levels.Get(language).Count);

        void RefreshEvent()
        {
            eventCheckAt = Time.unscaledTime + 30;
            if (eventBanner == null || eco == null) return;
            var ev = eco.Events.Active();
            eventBanner.style.display = ev != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (ev == null) return;
            eventText.text = EventLine(ev);
            if (language == Lang.tr || language == Lang.fr || language == Lang.en)
            {
                string kind = ev.kind == "bonus2x" ? "Bonus altını" : ev.kind == "quests2x" ? "Görev ödülü" : "Bölüm altını";
                if(language==Lang.fr) kind=ev.kind=="bonus2x"?"Or bonus":ev.kind=="quests2x"?"Missions":"Or du niveau";
                if(language==Lang.en) kind=ev.kind=="bonus2x"?"Bonus gold":ev.kind=="quests2x"?"Quest rewards":"Level gold";
                var left = ev.ends - DateTimeOffset.Now;
                string time = left.TotalHours >= 1 ? $"{(int)left.TotalHours} sa" : $"{Math.Max(1,left.Minutes)} dk";
                if(language!=Lang.tr) time=time.Replace(" sa"," h").Replace(" dk"," min");
                eventText.text = $"{ev.multiplier}× {kind}  ·  {time}";
            }
            eventText.style.fontSize = Mathf.Clamp(870f / Mathf.Max(1,eventText.text.Length), 19, 38);
        }

        static string EventLine(GameEvent ev)
        {
            var left = ev.ends - DateTimeOffset.Now;
            string time = left.TotalHours >= 1
                ? Strings.Get("eco.event.leftH").Replace("{h}", ((int)left.TotalHours).ToString())
                : Strings.Fmt("eco.event.leftM", Math.Max(1, left.Minutes));
            return Strings.Fmt("eco.event.kind." + ev.kind, ev.multiplier) + "  ·  " + time;
        }

        /// Adventure, today's puzzle and endless mode, with the running event.
        void ShowModes()
        {
            if (game != null && (game.Complete || game.Failed)) return;
            if (overlay.style.display == DisplayStyle.Flex && holdHud) return;
            CloseHintTray();
            wheel.ClearSelection();
            overlay.Clear();
            var card = Card(Strings.Get("eco.mode.title"), 980);
            var body = card[0];
            body.style.paddingLeft = body.style.paddingRight = 30;
            var ev = eco.Events.Active();
            if (ev != null)
            {
                var banner = PanelChip(84);
                banner.style.height = 84; banner.style.paddingLeft = banner.style.paddingRight = 26; banner.style.paddingBottom = 6;
                banner.style.justifyContent = Justify.Center; banner.style.marginBottom = 10;
                banner.Add(Ui.Text(EventLine(ev), 32, Color.white, 3));
                body.Add(banner);
            }
            VisualElement ModeRow(PlayMode target, string icon, string name, string sub, string button, Action go)
            {
                var row = ShopRow(icon, name, sub);
                row.style.height = StyleKeyword.Auto;
                row.style.width = Length.Percent(100);
                row.style.minHeight = 140;
                row.style.paddingTop = row.style.paddingBottom = 14;
                var texts = row[1];
                texts.style.flexShrink = 1;
                texts.style.flexGrow = 1;
                texts.style.flexBasis = 0;
                var subLabel = texts.childCount > 1 ? texts[1] as Label : null;
                if (subLabel != null) { subLabel.style.whiteSpace = WhiteSpace.Normal; subLabel.style.unityTextAlign = TextAnchor.UpperLeft; }
                // Resuming must keep the current ladder, hint usage and endless streak.
                bool active = mode == target;
                if (active) go = CloseOverlay;
                var btn = Ui.Button(active ? Strings.Get("resume") : button, active ? "btn_blue" : "btn_green", go, 210, 100);
                btn.style.flexShrink = 0;
                btn.style.marginLeft = 12;
                row.Add(btn);
                return row;
            }
            body.Add(ModeRow(PlayMode.Adventure, "star_on", Strings.Get("eco.mode.adventure"), $"{Strings.Get("level")} {adventureLevel}",
                Strings.Get("eco.mode.play"), BackToAdventure));
            string puzzleSub = eco.Modes.PuzzleSolvedToday
                ? Strings.Fmt("eco.mode.puzzleDone", eco.Modes.PuzzleStreak)
                : Strings.Get("eco.mode.puzzleReward").Replace("{c}", eco.Config.puzzleCoins.ToString()).Replace("{d}", eco.Config.puzzleDiamonds.ToString());
            body.Add(ModeRow(PlayMode.Puzzle, "quest", Strings.Get("eco.mode.puzzle"), puzzleSub, Strings.Get("eco.mode.play"), StartPuzzle));
            string endlessSub = Strings.Get("eco.mode.endlessSub").Replace("{best}", eco.Store.Data.endlessBest.ToString())
                .Replace("{c}", eco.Config.endlessCoins.ToString()).Replace("{n}", eco.Config.endlessDiamondsEvery.ToString());
            body.Add(ModeRow(PlayMode.Endless, "trophy", Strings.Get("eco.mode.endless"), endlessSub, Strings.Get("eco.mode.start"), StartEndless));
            if (language == Lang.tr && Quiz.Count > 0)   // the questions are Turkish only
                body.Add(ModeRow(PlayMode.Quiz, "hint_bulb", "Soru modu", $"Soruyu oku, cevabı harflerden bul. Bölüm {eco.Modes.QuizLevel} · {eco.Config.quizCoins} altın",
                    Strings.Get("eco.mode.play"), StartQuiz));
            var note = Ui.Text(Strings.Get("eco.mode.note"), 30, new Color(0.19f,0.33f,0.49f));
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.marginTop = 12;
            body.Add(note);
            var close = DismissButton("eco.shop.close", CloseOverlay);
            close.style.marginTop = 16;
            body.Add(close);
            OpenOverlay(card);
        }

        void BackToAdventure()
        {
            mode = PlayMode.Adventure;
            LoadLevel(adventureLevel);
        }

        void StartPuzzle()
        {
            mode = PlayMode.Puzzle;
            LoadLevel(eco.Modes.PuzzleLevel(LevelCount));
        }

        void StartQuiz()
        {
            mode = PlayMode.Quiz;
            LoadLevel(eco.Modes.QuizLevel);
        }

        void StartEndless()
        {
            mode = PlayMode.Endless;
            endlessCleared = 0;
            endlessRun = Guid.NewGuid().ToString("N");
            NextEndless();
        }

        void NextEndless()
        {
            mode = PlayMode.Endless;
            endlessLast = eco.Modes.EndlessLevel(rng, LevelCount, endlessLast);
            LoadLevel(endlessLast);
        }

        /// The end of a puzzle or endless level: its own rewards, then the next step of the mode.
        void ShowModeEnd(bool won)
        {
            if (!won)
            {
                if (mode == PlayMode.Endless)
                {
                    var over = Card(Strings.Get("eco.mode.endlessOver"), 860);
                    var t = Ui.Text(Strings.Get("eco.mode.endlessResult").Replace("{n}", endlessCleared.ToString()).Replace("{best}", eco.Store.Data.endlessBest.ToString()), 42, Ui.Ink);
                    t.style.whiteSpace = WhiteSpace.Normal;
                    over[0].Add(t);
                    var again = Ui.Button(Strings.Get("eco.mode.restart"), "btn_green", StartEndless);
                    again.style.marginTop = 30;
                    over[0].Add(again);
                    var back = Ui.Button(Strings.Get("eco.mode.backAdventure"), "btn_orange", BackToAdventure, 520, 110);
                    back.style.marginTop = 14;
                    over[0].Add(back);
                    OpenOverlay(over);
                }
                else
                {
                    var card = Card(Strings.Get("failed"), 860);
                    var t = Ui.Text(Strings.Get("failedText"), 44, Ui.Ink);
                    t.style.whiteSpace = WhiteSpace.Normal;
                    card[0].Add(t);
                    var again = Ui.Button(Strings.Get("tryAgain"), "btn_green", mode == PlayMode.Quiz ? StartQuiz : StartPuzzle);
                    again.style.marginTop = 34;
                    card[0].Add(again);
                    var back = Ui.Button(Strings.Get("eco.mode.backAdventure"), "btn_orange", BackToAdventure, 520, 110);
                    back.style.marginTop = 14;
                    card[0].Add(back);
                    OpenOverlay(card);
                }
                Play(failClip);
                return;
            }

            holdHud = true;   // the HUD catches up when the rewards land
            eco.Rewards.ModeLevelComplete(game.Stars(), game.HintsUsed, game.FoundCount);
            List<RewardLine> lines;
            string heading, note = null;
            Action next;
            string nextText;
            if (mode == PlayMode.Puzzle)
            {
                lines = eco.Modes.CompletePuzzle();
                heading = Strings.Get("eco.mode.puzzleSolved");
                note = (lines.Count == 0 ? Strings.Get("eco.mode.puzzleAlready") + " " : "") + Strings.Fmt("eco.mode.streak", eco.Modes.PuzzleStreak);
                next = BackToAdventure;
                nextText = Strings.Get("eco.mode.backAdventure");
            }
            else if (mode == PlayMode.Quiz)
            {
                lines = eco.Modes.CompleteQuiz(level);
                heading = "Hepsini bildin!";
                note = string.Join("\n", game.Words.Select((w, i) => game.Level.clues[i].Contains("____")
                    ? game.Level.clues[i].Replace("____", TextUtil.Upper(w, language)) : $"{game.Level.clues[i]}: {TextUtil.Upper(w, language)}"));
                next = StartQuiz;
                nextText = Strings.Get("eco.mode.next");
            }
            else
            {
                endlessCleared++;
                lines = eco.Modes.EndlessCleared(endlessRun, endlessCleared);
                heading = Strings.Fmt("eco.mode.endlessCleared", endlessCleared);
                note = Strings.Fmt("eco.mode.best", eco.Store.Data.endlessBest);
                next = NextEndless;
                nextText = Strings.Get("eco.mode.next");
            }
            RewardCard(heading, lines, note, nextText, next);
            PlayVictory();
        }

        void RewardCard(string heading, List<RewardLine> lines, string note, string nextText, Action next)
        {
            holdHud = true;
            var end = Card(heading, 900);
            var b = end[0];
            var list = new VisualElement();
            list.style.width = 720;
            b.Add(list);
            VisualElement coinTarget = null, gemTarget = null;
            int delay = 300;
            foreach (var line in lines)
            {
                var rowEl = RewardRow(line, delay);
                if (line.item == "coins" && coinTarget == null) coinTarget = rowEl;
                if (line.item == "diamonds" && gemTarget == null) gemTarget = rowEl;
                list.Add(rowEl);
                delay += 260;
            }
            if (note != null)
            {
                var n = Ui.Text(note, 34, new Color(0.55f, 0.38f, 0.22f));
                n.style.whiteSpace = WhiteSpace.Normal;
                n.style.marginTop = 12;
                list.Add(n);
            }
            int coins = lines.Where(l => l.item == "coins").Sum(l => l.amount), gems = lines.Where(l => l.item == "diamonds").Sum(l => l.amount);
            bool collecting = false;   // each window has its own, or one left on would block the next window
            var go = Ui.Button(lines.Count > 0 ? Strings.Get("eco.collect") : nextText, "btn_green", () =>
            {
                if (collecting) return;
                collecting = true;
                int flights = 0;
                void Landed() { if (--flights <= 0) { holdHud = false; RefreshWallet(false); next(); } }
                if (coins > 0) { flights++; FlyIcons("coin", coinTarget ?? list, coinPill, Mathf.Clamp(coins / 4, 4, 12), Landed); }
                if (gems > 0) { flights++; FlyIcons("gem", gemTarget ?? list, gemPill, Mathf.Clamp(gems, 2, 6), Landed); }
                if (flights == 0) { holdHud = false; RefreshWallet(false); next(); }
            });
            go.style.marginTop = 28;
            b.Add(go);
            if (mode == PlayMode.Endless || mode == PlayMode.Quiz)
            {
                var stop = Ui.Button(Strings.Get("eco.mode.stop"), "btn_orange", () =>
                {
                    if (collecting) return;
                    holdHud = false; RefreshWallet(false); BackToAdventure();
                }, 420, 110);
                stop.style.marginTop = 14;
                b.Add(stop);
            }
            OpenOverlay(end);
        }

        // ---------------- profile and achievements ----------------

        VisualElement TrophyButton()
        {
            var b = new VisualElement().Enamel(AlpineUi.Finish.Summit, 122, true);
            b.name = "trophyButton";
            b.style.position = Position.Absolute;
            b.style.right = 70; b.style.top = 0;
            b.style.width = b.style.height = 122;
            b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
            b.style.paddingBottom = 0;
            b.Add(Ui.Icon("trophy", 76));
            trophyBadge = new VisualElement().Enamel(AlpineUi.Finish.Berry, 56, true);
            trophyBadge.style.position = Position.Absolute;
            trophyBadge.style.width = trophyBadge.style.height = 50;
            trophyBadge.style.left = -8; trophyBadge.style.top = -8;
            trophyBadge.style.justifyContent = Justify.Center;
            trophyCount = Ui.Text("0", 28, Color.white, 3, BadDark);
            trophyBadge.Add(trophyCount);
            trophyBadge.pickingMode = PickingMode.Ignore;
            b.Add(trophyBadge);
            b.AddManipulator(new Clickable(() => { Ui.Press(b); ShowProfile(); }));
            return b;
        }

        void RefreshTrophyBadge()
        {
            if (trophyBadge == null || eco == null) return;
            int n = eco.Achievements.Claimable;
            trophyBadge.style.display = n > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            trophyCount.text = n.ToString();
        }

        /// The player's profile: lifetime stats, then the achievements with their tiers.
        void ShowProfile()
        {
            if (game != null && (game.Complete || game.Failed)) return;
            if (overlay.style.display == DisplayStyle.Flex && holdHud) return;
            CloseHintTray();
            wheel.ClearSelection();
            overlay.Clear();
            var card = Card(Strings.Get("eco.profile.title"), 980);
            var body = card[0];
            body.style.paddingLeft = body.style.paddingRight = 30;
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.maxHeight = 1150;
            scroll.style.width = Length.Percent(100);
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            body.Add(scroll);
            Action fill = null;
            fill = () =>
            {
                scroll.Clear();
                var st = eco.Store.Data.stats;
                var grid = new VisualElement();
                grid.style.flexDirection = FlexDirection.Row;
                grid.style.flexWrap = Wrap.Wrap;
                grid.style.justifyContent = Justify.SpaceBetween;
                var tspan = TimeSpan.FromSeconds(st.playSeconds);
                string time = tspan.TotalHours >= 1
                    ? Strings.Get("eco.profile.hours").Replace("{h}", ((int)tspan.TotalHours).ToString()).Replace("{m}", tspan.Minutes.ToString())
                    : Strings.Fmt("eco.profile.minutes", Math.Max(0, tspan.Minutes));
                var cells = new (string icon, string label, string value)[]
                {
                    ("trophy", Strings.Get("eco.profile.levels"), st.levelsCompleted.ToString("N0")),
                    ("quest", Strings.Get("eco.profile.words"), st.wordsFound.ToString("N0")),
                    ("star_on", Strings.Get("eco.profile.stars3"), st.perfectLevels.ToString("N0")),
                    ("gem", Strings.Get("eco.profile.bonus"), st.bonusWords.ToString("N0")),
                    ("hint_bulb", Strings.Get("eco.profile.nohint"), st.noHintLevels.ToString("N0")),
                    ("chest", Strings.Get("eco.profile.streak"), st.bestStreak.ToString("N0")),
                    ("coin", Strings.Get("eco.profile.coinsEarned"), st.coinsEarned.ToString("N0")),
                    ("heart", Strings.Get("eco.profile.time"), time),
                };
                foreach (var cdef in cells)
                {
                    var cell = new VisualElement().Surface(Color.white, 25, 4);
                    cell.style.width = 440; cell.style.height = 96;
                    cell.style.marginBottom = 12;
                    cell.style.flexDirection = FlexDirection.Row;
                    cell.style.alignItems = Align.Center;
                    cell.style.paddingLeft = 14; cell.style.paddingRight = 22; cell.style.paddingBottom = 8;
                    cell.Add(Ui.Icon(cdef.icon, 58));
                    var lab = Ui.Text(cdef.label, 28, new Color(0.19f,0.33f,0.49f));
                    lab.style.flexGrow = 1; lab.style.flexShrink = 1;
                    lab.style.marginLeft = 10;
                    lab.style.unityTextAlign = TextAnchor.MiddleLeft;
                    lab.style.whiteSpace = WhiteSpace.Normal;
                    cell.Add(lab);
                    cell.Add(Ui.Text(cdef.value, 38, Ui.Ink));
                    grid.Add(cell);
                }
                scroll.Add(grid);
                scroll.Add(ShopHeading(Strings.Get("eco.ach.title")));
                // claimable first, then unfinished, then fully done
                var order = eco.Achievements.All.OrderBy(a => eco.Achievements.CanClaim(a) ? 0 : eco.Achievements.NextTier(a) >= 0 ? 1 : 2);
                foreach (var a in order)
                {
                    var ach = a;
                    int tier = eco.Achievements.NextTier(ach);
                    bool done = tier < 0;
                    var t = ach.tiers[done ? ach.tiers.Count - 1 : tier];
                    long value = eco.Achievements.Value(ach.stat);
                    string title = Strings.Fmt("eco.ach.stat." + ach.stat, t.target.ToString("N0"))
                                   + "  (" + (done ? ach.tiers.Count : tier + 1) + "/" + ach.tiers.Count + ")";
                    scroll.Add(QuestRow(title, (int)Math.Min(value, int.MaxValue), t.target, t.item, t.amount, done, from =>
                    {
                        var paid = eco.Achievements.Claim(ach.id);
                        if (paid != null) QuestPaid(from, paid.item, paid.amount, fill);
                    }));
                }
            };
            fill();
            var close = DismissButton("eco.shop.close", CloseOverlay);
            close.style.marginTop = 18;
            body.Add(close);
            OpenOverlay(card);
        }

        // ---------------- cosmetics ----------------

        static Color Hex(string hex, Color fallback) => hex != null && ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;

        void OnCosmeticChanged(Category cat) => ApplyCosmetics();

        /// Puts the worn outfit, backpack and wheel theme on the climber and the wheel.
        void ApplyCosmetics()
        {
            if (eco == null) return;
            ApplyCollection();
            var outfit = eco.Cosmetics.Worn(Category.outfit);
            var pack = eco.Cosmetics.Worn(Category.backpack);
            var wheelTheme = eco.Cosmetics.Worn(Category.wheel);
            if (stage != null && stage.climber != null && outfit != null && pack != null)
            {
                Color pc = Hex(pack.color, Color.white);
                Color oc = Hex(outfit.color, Color.white);
                stage.climber.ApplyLook(oc, Hex(outfit.color2, Color.white), pc,
                    pc == Color.white ? Color.white : Hex(pack.color2, pc * 0.7f));
            }
            if (wheel != null && wheelTheme != null)
            {
                Color c2 = Hex(wheelTheme.color2, Color.white);
                wheel.SetTheme(Hex(wheelTheme.color, Color.white), c2 == Color.white ? Color.white : Color.Lerp(Color.white, c2, 0.55f));
            }
        }

        /// Outfits, backpacks and wheel themes: try on, buy with gold or diamonds, wear.
        void ShowCosmetics(Category cat)
        {
            CloseHintTray();
            wheel.ClearSelection();
            overlay.Clear();
            var card = Card(Strings.Get("eco.cos.title"), 980);
            var body = card[0];
            body.style.paddingLeft = body.style.paddingRight = 30;
            var tabs = new VisualElement();
            tabs.style.flexDirection = FlexDirection.Row;
            tabs.style.marginBottom = 8;
            foreach (var c in CosmeticShop.Categories)
            {
                var tc = c;
                var tab = Ui.Button(Strings.Get("eco.cos.cat." + tc), tc == cat ? "btn_orange" : "btn_blue", () => ShowCosmetics(tc), 270, 96);
                tab.style.marginLeft = tab.style.marginRight = 6;
                if (tc != cat) tab.style.opacity = 0.75f;
                tabs.Add(tab);
            }
            body.Add(tabs);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.maxHeight = 1000;
            scroll.style.width = Length.Percent(100);
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            body.Add(scroll);
            var worn = eco.Cosmetics.Worn(cat);
            foreach (var item in eco.Cosmetics.In(cat))
            {
                var it = item;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.height = 132;
                row.style.borderBottomWidth = 3;
                row.style.borderBottomColor = new Color(0.67f,0.81f,0.92f,0.65f);
                row.Add(Swatch(it));
                var texts = new VisualElement();
                texts.style.flexGrow = 1; texts.style.flexShrink = 1;
                texts.style.marginLeft = 18;
                var name = Ui.Text(Strings.Get("eco.cos.item." + it.id), 42, Ui.Ink);
                name.style.unityTextAlign = TextAnchor.MiddleLeft;
                texts.Add(name);
                row.Add(texts);
                if (it == worn)
                    row.Add(Ui.Text(Strings.Get("eco.cos.worn"), 36, new Color(0.15f, 0.55f, 0.2f)));
                else if (eco.Cosmetics.Owns(it.id))
                    row.Add(Ui.Button(Strings.Get("eco.cos.wear"), "btn_green", () => { eco.Cosmetics.Equip(it.id); Play(bonusClip, 0.6f); ShowCosmetics(cat); }, 200, 100));
                else
                {
                    var c = it.coins > 0 ? Currency.coins : Currency.diamonds;
                    int price = it.Price(c);
                    bool can = (c == Currency.coins ? eco.Wallet.Coins : eco.Wallet.Diamonds) >= price;
                    var buy = PriceButton(c == Currency.coins ? "coin" : "gem", price, c == Currency.coins ? "btn_green" : "btn_blue", can, c, () =>
                    {
                        if (!eco.Cosmetics.Buy(it.id, c)) return;
                        Toast(Strings.Get("eco.shop.bought"), GoodDark);
                        Play(completeClip, 0.7f);
                        RefreshWallet(false);
                        ShowCosmetics(cat);
                    }, "", 220, 100);
                    buy.style.marginTop = 0;
                    row.Add(buy);
                }
                scroll.Add(row);
            }
            var note = Ui.Text(Strings.Get("eco.cos.note"), 30, new Color(0.19f,0.33f,0.49f));
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.marginTop = 12;
            body.Add(note);
            var back = DismissButton("back", ShowShop);
            back.style.marginTop = 16;
            body.Add(back);
            OpenOverlay(card);
        }

        /// A round two-colour sample of a cosmetic.
        static VisualElement Swatch(CosmeticDef it)
        {
            Color a = Hex(it.color, Color.white), b = Hex(it.color2, a);
            if (it.cat == Category.outfit && a == Color.white) a = new Color(0.55f, 0.42f, 0.3f);   // the original brown ranger outfit
            if (it.cat == Category.backpack && a == Color.white) { a = new Color(0.55f, 0.36f, 0.18f); b = new Color(0.36f, 0.23f, 0.1f); }
            if (it.cat == Category.wheel && a == Color.white) { a = new Color(1f, 0.93f, 0.8f); b = new Color(0.25f, 0.5f, 0.95f); }
            var outer = new VisualElement();
            outer.style.width = outer.style.height = 96;
            SetRadius(outer, 48);
            outer.style.backgroundColor = new Color(0.24f, 0.12f, 0.35f);
            outer.style.alignItems = Align.Center; outer.style.justifyContent = Justify.Center;
            var main = new VisualElement();
            main.style.width = main.style.height = 84;
            SetRadius(main, 42);
            main.style.backgroundColor = a;
            main.style.alignItems = Align.Center; main.style.justifyContent = Justify.Center;
            var dot = new VisualElement();
            dot.style.width = dot.style.height = 38;
            SetRadius(dot, 19);
            dot.style.backgroundColor = b;
            main.Add(dot);
            outer.Add(main);
            return outer;
        }

        static void SetRadius(VisualElement e, float r) =>
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;

        // ---------------- chests ----------------

        static Color ChestTint(ChestKind k) =>
            k == ChestKind.bronze ? new Color(0.95f, 0.68f, 0.5f) : k == ChestKind.silver ? new Color(0.82f, 0.9f, 1f) : Color.white;

        static string Range(int min, int max) => min == max ? min.ToString("N0") : min.ToString("N0") + "–" + max.ToString("N0");

        static string ItemName(string item) =>
            item == "coins" ? Strings.Get("eco.item.coins") : item == "diamonds" ? Strings.Get("eco.item.diamonds") : Strings.Get("eco.item." + item.Replace(':', '_'));

        /// The odds of a chest, shown before opening it.
        void ShowChestOdds(ChestKind kind)
        {
            var def = eco.Chests.Def(kind);
            if (def == null) return;
            overlay.Clear();
            var card = Card(Strings.Get("eco.item." + Wallet.ChestItem(kind).Replace(':', '_')), 900);
            var body = card[0];
            var title = Ui.Text(Strings.Get("eco.chest.oddsTitle"), 42, new Color(0.62f, 0.27f, 0.02f));
            body.Add(title);
            body.Add(OddsHeading(Strings.Get("eco.chest.guaranteed")));
            foreach (var d in def.guaranteed) body.Add(OddsRow(d.item, Range(d.min, d.max), null));
            if (def.rolls > 0)
            {
                body.Add(OddsHeading(Strings.Fmt("eco.chest.rolls", def.rolls)));
                foreach (var d in def.table)
                    body.Add(OddsRow(d.item, Range(d.min, d.max), (def.Chance(d) * 100).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%"));
            }
            var back = DismissButton("back", ShowShop);
            back.style.marginTop = 24;
            body.Add(back);
            OpenOverlay(card);
        }

        static Label OddsHeading(string text)
        {
            var h = Ui.Text(text, 36, Ui.Purple);
            h.style.marginTop = 22; h.style.marginBottom = 4;
            h.style.alignSelf = Align.FlexStart;
            h.style.whiteSpace = WhiteSpace.Normal;
            return h;
        }

        static VisualElement OddsRow(string item, string amount, string chance)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = 84;
            row.style.width = Length.Percent(100);
            row.style.borderBottomWidth = 2;
            row.style.borderBottomColor = new Color(0.67f,0.81f,0.92f,0.65f);
            row.Add(Ui.Icon(ItemIcon(item), 62));
            var name = Ui.Text(ItemName(item) + "  " + amount, 36, Ui.Ink);
            name.style.marginLeft = 14; name.style.flexGrow = 1;
            name.style.unityTextAlign = TextAnchor.MiddleLeft;
            row.Add(name);
            if (chance != null) row.Add(Ui.Text(chance, 40, new Color(0.1f, 0.45f, 0.85f)));
            return row;
        }

        /// Opens a chest: the prizes are drawn and saved first, then the chest shakes, bursts open
        /// and shows them; "Collect" flies them to the HUD.
        void OpenChest(ChestKind kind)
        {
            if (holdHud) return;
            holdHud = true;   // set before opening: the HUD catches up only when the prizes land
            var prizes = eco.Chests.Open(kind);
            if (prizes == null) { holdHud = false; ShowShop(); return; }
            overlay.Clear();
            var card = Card(Strings.Get("eco.item." + Wallet.ChestItem(kind).Replace(':', '_')), 900);
            var body = card[0];
            var chest = Ui.Icon("chest", 260);
            chest.style.unityBackgroundImageTintColor = ChestTint(kind);
            body.Add(chest);
            var rows = new VisualElement();
            rows.style.width = Length.Percent(100);
            body.Add(rows);
            bool collecting = false;   // each window has its own, or one left on would block the next window
            Action collectAction = null;
            var collect = Ui.Button(Strings.Get("eco.collect"), "btn_green", () => collectAction?.Invoke(), 520, 130);
            collect.style.marginTop = 24;
            collect.style.opacity = 0;
            collect.SetEnabled(false);
            body.Add(collect);
            OpenOverlay(card);
            Play(shuffleClip);

            // shake, then burst
            float start = Time.realtimeSinceStartup;
            bool burst = false;
            IVisualElementScheduledItem job = null;
            job = chest.schedule.Execute(() =>
            {
                float t = Time.realtimeSinceStartup - start;
                if (t < 1.0f)
                {
                    float k = t / 1.0f;
                    chest.style.rotate = new Rotate(new Angle(Mathf.Sin(t * 38) * 10 * k));
                    chest.style.scale = new Scale(Vector3.one * (1 + 0.06f * k));
                    return;
                }
                if (!burst)
                {
                    burst = true;
                    chest.style.rotate = new Rotate(new Angle(0));
                    Play(completeClip);
                    Shine(chest);
                    int delay = 0;
                    foreach (var (item, amount) in prizes)
                    {
                        rows.Add(RewardRow(new RewardLine { id = "chest", item = item, amount = amount }, delay));
                        delay += 320;
                    }
                    collect.schedule.Execute(() => { collect.style.opacity = 1; collect.SetEnabled(true); Ui.PopIn(collect, 0.3f); }).StartingIn(delay + 200);
                }
                float u = Mathf.Clamp01((t - 1.0f) / 0.35f);
                float s = 1.06f + 0.3f * Mathf.Sin(u * Mathf.PI);
                chest.style.scale = new Scale(Vector3.one * s);
                if (u >= 1) job.Pause();
            }).Every(16);

            collectAction = () =>
            {
                if (collecting) return;
                collecting = true;
                int flights = 0;
                Action landed = () =>
                {
                    if (--flights > 0) return;
                    holdHud = false;
                    RefreshWallet(false);
                    RefreshHintButton();
                    ShowShop();
                };
                foreach (var (item, amount) in prizes)
                {
                    VisualElement target = item == "coins" ? coinPill : item == "diamonds" ? gemPill : hintBadge != null ? (VisualElement)hintBadge.parent : coinPill;
                    flights++;
                    FlyIcons(ItemIcon(item), chest, target, Mathf.Clamp(amount / 40, 2, 7), landed);
                }
                if (flights == 0) { flights = 1; landed(); }
            };
        }

        // ---------------- daily login calendar ----------------

        static string ItemIcon(string item) =>
            item == "coins" ? "coin" : item == "diamonds" ? "gem" : item.StartsWith("hint:") ? "hint_" + item.Substring(5) : item.StartsWith("chest:") ? "chest" : "badge";

        /// The 7-day calendar. Opens by itself once per session when today's square is ready.
        void ShowDaily()
        {
            if (game != null && (game.Complete || game.Failed)) return;
            if (overlay.style.display == DisplayStyle.Flex && holdHud) return;
            CloseHintTray();
            wheel.ClearSelection();
            overlay.Clear();
            var daily = eco.Daily;
            var status = daily.Status();
            int next = daily.NextDay;
            var card = Card(Strings.Get("eco.login.title"), 980);
            var body = card[0];
            body.style.paddingLeft = body.style.paddingRight = 30;
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.Center;
            VisualElement today = null;
            for (int d = 0; d < daily.Days; d++)
            {
                bool done = d < next;
                bool isToday = d == next && status == LoginStatus.Available;
                bool big = d == daily.Days - 1;
                var tile = DailyTile(d, daily.Reward(d), done, isToday, big);
                if (isToday) today = tile;
                grid.Add(tile);
            }
            body.Add(grid);

            string info = status == LoginStatus.ClockBack ? Strings.Get("eco.login.clockBack")
                : status == LoginStatus.Claimed ? Strings.Get("eco.login.claimed") : Strings.Get("eco.login.note");
            var note = Ui.Text(info, 34, status == LoginStatus.ClockBack ? new Color(0.7f, 0.15f, 0.1f) : new Color(0.19f,0.33f,0.49f));
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.marginTop = 16;
            body.Add(note);

            if (status == LoginStatus.Available)
            {
                var claim = Ui.Button(Strings.Get("eco.login.claim"), "btn_green", () => ClaimDaily(today), 520, 130);
                claim.style.marginTop = 20;
                body.Add(claim);
            }
            var close = DismissButton("eco.shop.close", CloseOverlay);
            close.style.marginTop = 16;
            body.Add(close);
            OpenOverlay(card);
        }

        VisualElement DailyTile(int day, IReadOnlyList<(string item, int amount)> reward, bool done, bool today, bool big)
        {
            var tile = new VisualElement().Skin(today ? "btn_orange" : "pill_white", 200, 60);
            tile.style.width = big ? 430 : 200;
            tile.style.height = 250;
            tile.style.marginLeft = tile.style.marginRight = 6;
            tile.style.marginTop = tile.style.marginBottom = 8;
            tile.style.alignItems = Align.Center;
            tile.style.justifyContent = Justify.Center;
            tile.style.paddingBottom = 20;
            var label = Ui.Text(Strings.Fmt("eco.login.day", day + 1), 34, today ? Color.white : Ui.Purple, today ? 4 : 0, new Color(0.45f, 0.18f, 0.02f));
            tile.Add(label);
            var icons = new VisualElement();
            icons.style.flexDirection = FlexDirection.Row;
            icons.style.marginTop = 6;
            foreach (var (item, _) in reward) icons.Add(Ui.Icon(ItemIcon(item), reward.Count > 1 ? 80 : big ? 120 : 96));
            tile.Add(icons);
            string amount = reward.Count == 1 ? (reward[0].item.StartsWith("chest:") ? Strings.Get("eco.item." + reward[0].item.Replace(':', '_')) : "x" + reward[0].amount.ToString("N0"))
                : "x" + reward[0].amount + " + x" + reward[1].amount;
            tile.Add(Ui.Text(amount, 32, today ? Color.white : Ui.Ink, today ? 4 : 0, new Color(0.45f, 0.18f, 0.02f)));
            if (done)
            {
                tile.style.opacity = 0.5f;
                var tick = Ui.Icon(iconSubmit, 90, new Color(0.2f, 0.65f, 0.25f));
                tick.style.position = Position.Absolute;
                tick.style.right = 6; tick.style.top = 6;
                tile.Add(tick);
            }
            return tile;
        }

        void ClaimDaily(VisualElement from)
        {
            if (holdHud) return;
            holdHud = true;   // the HUD catches up when the icons land
            int day = eco.Daily.Claim();
            if (day < 0) { holdHud = false; ShowDaily(); return; }
            Play(completeClip);
            var reward = eco.Daily.Reward(day);
            int flights = 0;
            Action landed = () =>
            {
                if (--flights > 0) return;
                holdHud = false;
                RefreshWallet(false);
                RefreshHintButton();
                bool chest = false;
                foreach (var r in reward) chest |= r.item.StartsWith("chest:");
                if (chest) Toast(Strings.Get("eco.login.chestHere"), GoldDark);
                CloseOverlay();
            };
            foreach (var (item, amount) in reward)
            {
                VisualElement target = item == "coins" ? coinPill : item == "diamonds" ? gemPill : hintBadge != null ? (VisualElement)hintBadge.parent : coinPill;
                flights++;
                FlyIcons(ItemIcon(item), from ?? overlay, target, Mathf.Clamp(amount / 30, 3, 8), landed);
            }
            if (flights == 0) { flights = 1; landed(); }
        }

        // ---------------- shop ----------------

        int shopTab;
        Label shopBalance;
        void UpdateShopBalance()
        {
            if (shopBalance != null)
                shopBalance.text = $"{eco.Wallet.Coins:N0} {Strings.Get("eco.item.coins")}    ·    {eco.Wallet.Diamonds:N0} {Strings.Get("eco.item.diamonds")}";
        }

        void ShowShop()
        {
            if (game != null && (game.Complete || game.Failed)) return;
            if (overlay.style.display == DisplayStyle.Flex && holdHud) return;
            CloseHintTray();
            wheel.ClearSelection();
            overlay.Clear();
            var card = Card(Strings.Get("eco.shop.title"), 980);
            var body = card[0];
            body.style.paddingLeft = body.style.paddingRight = 36;
            shopBalance = Ui.Text("",38,new Color(1,.94f,.69f),1).Enamel(AlpineUi.Finish.Summit,92);
            shopBalance.style.width=870; shopBalance.style.height=92;
            shopBalance.style.paddingBottom=6;
            UpdateShopBalance();
            body.Add(shopBalance);
            var tabs=new VisualElement();
            tabs.style.flexDirection=FlexDirection.Row;
            tabs.style.marginTop=tabs.style.marginBottom=20;
            body.Add(tabs);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.height = 1010;
            var names = new[]{Tr("Vitrin","Shop","Boutique"), Tr("Takas","Trade","Échange"),Tr("Çantam","Bag","Mon sac")};
            void PickTab(int selected)
            {
                shopTab=selected;
                tabs.Clear();
                for(int j=0;j<names.Length;j++)
                {
                    int index=j;
                    var tab=Ui.Button(names[j],selected==j?"btn_green":"btn_blue",()=>PickTab(index),278,100);
                    tab.style.marginRight=10;
                    tabs.Add(tab);
                }
                FillShop(scroll.contentContainer);
                scroll.scrollOffset=Vector2.zero;
            }
            scroll.style.width = Length.Percent(100);
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            body.Add(scroll);
            bridge?.Call("refresh");
            PickTab(shopTab);
            var close = DismissButton("eco.shop.close", CloseOverlay);
            close.style.marginTop = 24;
            body.Add(close);
            OpenOverlay(card);
        }

        void FillShop(VisualElement list)
        {
            list.Clear();
            var ready = eco.Daily.Status() == LoginStatus.Available;
            if (shopTab != 1 && stage != null)
            {
                var collection = Ui.Button(Tr("Karakter ve manzara","Heroes & scenery","Héros et décors"),"btn_orange",()=>ShowCollection(Category.hero,int.MinValue),820,104);
                collection.style.alignSelf=Align.Center;
                collection.style.marginBottom=14;
                list.Add(collection);
            }
            if (shopTab==0)
            {
            var dailyRow = ShopRow("chest", Strings.Get("eco.shop.daily"), Strings.Get(ready ? "eco.shop.dailyReady" : "eco.shop.dailyDone"));
            dailyRow.Add(Ui.Button(Strings.Get("eco.shop.open"), ready ? "btn_green" : "btn_blue", ShowDaily, 230, 100));
            list.Add(dailyRow);
            offers = new VisualElement();
            list.Add(offers);
            RenderOffers();

            }
            if (shopTab==2)
            {
            var looksRow = ShopRow("outfit", Strings.Get("eco.cos.title"), Strings.Get("eco.cos.sub"));
            looksRow.Add(Ui.Button(Strings.Get("eco.shop.open"), "btn_blue", () => ShowCosmetics(Category.outfit), 200, 100));
            list.Add(looksRow);

            list.Add(ShopHeading(Strings.Get("eco.chest.title")));
            bool anyChest = false;
            foreach (ChestKind k in Enum.GetValues(typeof(ChestKind)))
            {
                var kind = k;
                int n = eco.Chests.Count(kind);
                anyChest |= n > 0;
                var row = ShopRow("chest", Strings.Get("eco.item." + Wallet.ChestItem(kind).Replace(':', '_')), Strings.Fmt("eco.chest.owned", n));
                row[0].style.unityBackgroundImageTintColor = ChestTint(kind);
                var odds = Ui.Button("%", "btn_blue", () => ShowChestOdds(kind), 100, 100);
                var open = Ui.Button(Strings.Get("eco.chest.open"), "btn_green", () => { if (eco.Chests.Count(kind) > 0) OpenChest(kind); }, 180, 100);
                open.style.marginLeft = 10;
                if (n <= 0) open.style.opacity = 0.45f;
                var buttons = new VisualElement();
                buttons.style.flexDirection = FlexDirection.Row;
                buttons.Add(odds); buttons.Add(open);
                row.Add(buttons);
                list.Add(row);
            }
            if (!anyChest)
            {
                var none = Ui.Text(Strings.Get("eco.chest.none"), 32, new Color(0.19f,0.33f,0.49f));
                none.style.whiteSpace = WhiteSpace.Normal;
                none.style.marginTop = 8;
                list.Add(none);
            }

            }
            if(shopTab==1)
            {
            list.Add(ShopHeading(Strings.Get("eco.shop.coins")));
            foreach (var pack in eco.Shop.CoinPacks)
            {
                var id = pack.id;
                var row = ShopRow("coin", pack.coins.ToString("N0"), null);
                row.Add(PriceButton("gem", pack.diamonds, "btn_blue", eco.Wallet.Diamonds >= pack.diamonds, Currency.diamonds,
                    () => { if (eco.Shop.BuyCoins(id)) Bought(list, "coin"); }, "", 250, 100));
                list.Add(row);
            }

            list.Add(ShopHeading(Strings.Get("eco.shop.hints")));
            foreach (var t in TrayHints)
            {
                var type = t;
                var p = eco.Hints.Price(type);
                var row = ShopRow("hint_" + type, Strings.Get("eco.hint." + type), Strings.Fmt("eco.shop.owned", eco.Hints.Count(type)));
                var buttons = new VisualElement();
                buttons.style.flexDirection = FlexDirection.Row;
                var bc = PriceButton("coin", p.coins, "btn_green", eco.Hints.CanAfford(type, Currency.coins), Currency.coins,
                    () => { if (eco.Shop.BuyHint(type, Currency.coins)) Bought(list, "hint_" + type); }, "", 190, 100);
                var bd = PriceButton("gem", p.diamonds, "btn_blue", eco.Hints.CanAfford(type, Currency.diamonds), Currency.diamonds,
                    () => { if (eco.Shop.BuyHint(type, Currency.diamonds)) Bought(list, "hint_" + type); }, "", 170, 100);
                bd.style.marginLeft = 10;
                buttons.Add(bc); buttons.Add(bd);
                row.Add(buttons);
                list.Add(row);
            }

            }
            if(shopTab==0)
            {
            var free = Ui.Text(Strings.Get("eco.shop.freeGems"), 31, Ui.Purple);
            free.style.whiteSpace = WhiteSpace.Normal;
            free.style.marginTop = 14;
            list.Add(free);
            }
            if(shopTab!=2) return;
            list.Add(CloudSection());
            // Google Play requires the policy link inside the app as well as on the store page.
            var policy = Ui.Button(Local("Gizlilik politikası", "Privacy policy"), "btn_blue", () => Application.OpenURL(PrivacyPolicyUrl), 480, 96);
            policy.name = "privacyPolicy";
            policy.style.alignSelf = Align.Center;
            policy.style.marginTop = 24;
            list.Add(policy);
        }

        void Bought(VisualElement list, string icon)
        {
            Play(bonusClip);
            FillShop(list);
            var notice=Ui.Text(Strings.Get("eco.shop.bought"),34,Ui.Mint,1);
            list.Insert(0,notice);
            notice.schedule.Execute(()=>notice.RemoveFromHierarchy()).ExecuteLater(1700);
            RefreshHintButton();
        }

        static Label ShopHeading(string text)
        {
            var h = Ui.Text(text, 46, new Color(0.62f, 0.27f, 0.02f));
            h.style.marginTop = 26; h.style.marginBottom = 4;
            h.style.unityTextAlign = TextAnchor.MiddleLeft;
            return h;
        }

        static VisualElement ShopRow(string icon, string title, string sub)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = 150;
            row.style.flexShrink = 0;
            row.style.marginBottom = 12;
            row.style.paddingLeft=18;
            row.style.paddingRight=16;
            row.style.backgroundColor=Color.white;
            row.Radius(29).Border(3,new Color(.71f,.84f,.94f));
            row.style.borderBottomWidth = 7;
            row.style.borderBottomColor = new Color(0.67f,0.81f,0.92f,0.65f);
            var ic = Ui.Icon(icon, 92);
            row.Add(ic);
            var texts = new VisualElement();
            texts.style.flexGrow = 1;
            texts.style.marginLeft = 18;
            texts.style.minWidth=0;
            texts.style.flexBasis=0;
            var t = Ui.Text(title, title.Length > 17 ? 34 : 40, Ui.Ink);
            t.style.whiteSpace=WhiteSpace.Normal;
            t.style.unityTextAlign = TextAnchor.MiddleLeft;
            texts.Add(t);
            if (sub != null)
            {
                var s = Ui.Text(sub, 29, new Color(.18f,.36f,.54f));
                s.style.whiteSpace=WhiteSpace.Normal;
                s.style.unityTextAlign = TextAnchor.MiddleLeft;
                texts.Add(s);
            }
            row.Add(texts);
            return row;
        }

        // ---------------- end of level ----------------

        void ShowEnd(bool won)
        {
            if (overlay.style.display == DisplayStyle.Flex && holdHud) return;   // already showing
            CloseHintTray();
            wheel.ClearSelection();
            overlay.Clear();
            if (mode != PlayMode.Adventure) { ShowModeEnd(won); return; }
            if (!won)
            {
                var card = Card(Strings.Get("failed"), 860);
                var t = Ui.Text(Strings.Get("failedText"), 44, Ui.Ink);
                t.style.whiteSpace = WhiteSpace.Normal;
                card[0].Add(t);
                var again = Ui.Button(Strings.Get("tryAgain"), "btn_green", () => LoadLevel(level));
                again.style.marginTop = 34;
                card[0].Add(again);
                OpenOverlay(card);
                Play(failClip);
                return;
            }

            int stars = game.Stars();
            holdHud = true;   // the HUD catches up when the coins land
            var reward = eco.Rewards.LevelComplete(language, level, stars, game.HintsUsed, game.FoundCount, runId);
            var end = Card(Strings.Get("complete"), 900);
            var b = end[0];

            var starRow = new VisualElement();
            starRow.style.flexDirection = FlexDirection.Row;
            starRow.style.alignItems = Align.FlexEnd;
            starRow.style.marginBottom = 10;
            for (int i = 0; i < 3; i++)
            {
                var st = Ui.Icon(i < stars ? "star_on" : "star_off", i == 1 ? 190 : 150);
                st.style.marginLeft = st.style.marginRight = 6;
                st.style.opacity = 0;
                starRow.Add(st);
                int k = i;
                st.schedule.Execute(() => { Ui.PopIn(st, 0.4f); if (k < stars) Play(bonusClip, 0.5f); }).StartingIn(250 + i * 280);
            }
            b.Add(starRow);

            var list = new VisualElement();
            list.style.width = 720;
            list.style.marginTop = 6;
            b.Add(list);
            VisualElement coinTarget = null, gemTarget = null;
            int delay = 1100;
            foreach (var line in reward.lines)
            {
                var rowEl = RewardRow(line, delay);
                if (line.item == "coins" && coinTarget == null) coinTarget = rowEl;
                if (line.item == "diamonds" && gemTarget == null) gemTarget = rowEl;
                list.Add(rowEl);
                delay += 260;
            }
            if (!reward.firstClear)
            {
                var note = Ui.Text(Strings.Get("eco.replayNote"), 32, new Color(0.55f, 0.38f, 0.22f));
                note.style.whiteSpace = WhiteSpace.Normal;
                note.style.marginTop = 10;
                list.Add(note);
            }

            int coins = reward.Total("coins"), gems = reward.Total("diamonds");
            bool collecting = false;   // each window has its own, or one left on would block the next window
            var next = Ui.Button(Strings.Get("eco.collect"), "btn_green", () =>
            {
                if (collecting) return;
                collecting = true;
                int flights = 0;
                void Landed() { if (--flights <= 0) { holdHud = false; RefreshWallet(false); StartCoroutine(NextLevelSoon()); } }
                if (coins > 0) { flights++; FlyIcons("coin", coinTarget ?? list, coinPill, Mathf.Clamp(coins / 4, 6, 14), Landed); }
                if (gems > 0) { flights++; FlyIcons("gem", gemTarget ?? list, gemPill, Mathf.Clamp(gems, 3, 8), Landed); }
                if (flights == 0) { holdHud = false; RefreshWallet(false); LoadLevel(level + 1); }
            });
            next.style.marginTop = 30;
            b.Add(next);
            var replay = Ui.Button(Strings.Get("replay"), "btn_orange", () => { if (collecting) return; holdHud = false; LoadLevel(level); }, 420, 110);
            replay.style.marginTop = 14;
            b.Add(replay);
            OpenOverlay(end);
            PlayVictory();
        }

        IEnumerator NextLevelSoon()
        {
            yield return new WaitForSeconds(0.32f);
            LoadLevel(level + 1);
        }

        /// One reward line: icon, label and a "+N" that counts up when the line appears.
        VisualElement RewardRow(RewardLine line, int delayMs)
        {
            var row = new VisualElement().Surface(Color.white, 25, 4);
            row.style.height = 92;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 18; row.style.paddingRight = 34; row.style.paddingBottom = 10;
            row.style.marginTop = 10;
            row.style.opacity = 0;
            var ic = Ui.Icon(ItemIcon(line.item), 70);
            if (line.item.StartsWith("chest:") && Enum.TryParse(line.item.Substring(6), out ChestKind ck)) ic.style.unityBackgroundImageTintColor = ChestTint(ck);
            row.Add(ic);
            string label = line.item.StartsWith("hint:") || line.item.StartsWith("chest:")
                ? Strings.Get("eco.item." + line.item.Replace(':', '_'))
                : Strings.Get("eco.line." + line.id);
            var name = Ui.Text(label, 38, Ui.Ink);
            name.style.marginLeft = 16;
            name.style.flexGrow = 1;
            name.style.unityTextAlign = TextAnchor.MiddleLeft;
            row.Add(name);
            var amount = Ui.Text("+0", 44, line.item == "diamonds" ? new Color(0.1f, 0.45f, 0.85f) : new Color(0.85f, 0.5f, 0.02f));
            row.Add(amount);
            row.schedule.Execute(() =>
            {
                Ui.PopIn(row, 0.3f);
                Play(letterClips != null && letterClips.Length > 0 ? letterClips[Mathf.Min(letterClips.Length - 1, 3)] : null, 0.5f);
                float start = Time.realtimeSinceStartup;
                IVisualElementScheduledItem job = null;
                job = amount.schedule.Execute(() =>
                {
                    float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / 0.5f);
                    amount.text = "+" + Mathf.RoundToInt(line.amount * t);
                    if (line.item == "diamonds") ic.style.scale = new Scale(Vector3.one * (1 + 0.25f * Mathf.Sin(t * Mathf.PI * 2)));
                    if (t >= 1) job.Pause();
                }).Every(16);
                if (line.item == "diamonds") Shine(ic);
            }).StartingIn(delayMs);
            return row;
        }

        /// A slow sparkle pulse on a diamond icon.
        static void Shine(VisualElement ic)
        {
            float start = Time.realtimeSinceStartup;
            ic.schedule.Execute(() =>
            {
                float t = Time.realtimeSinceStartup - start;
                float g = 0.75f + 0.25f * Mathf.Sin(t * 5);
                ic.style.unityBackgroundImageTintColor = new Color(g + 0.25f, g + 0.25f, 1f);
                ic.style.rotate = new Rotate(new Angle(Mathf.Sin(t * 3) * 8));
            }).Every(16).Until(() => ic.panel == null);
        }

        /// Coin/diamond icons flying from one element to another along a curve; `landed` runs after the last.
        void FlyIcons(string icon, VisualElement from, VisualElement to, int count, Action landed)
        {
            if (from == null || to == null || from.panel == null) { landed?.Invoke(); return; }
            var root = ui.Root;
            Vector2 a = root.WorldToLocal(from.worldBound.center);
            Vector2 b = root.WorldToLocal(to.worldBound.center) + new Vector2(-to.worldBound.width * 0.3f, 0);
            int arrived = 0;
            for (int i = 0; i < count; i++)
            {
                var c = Ui.Icon(icon, 72);
                c.style.position = Position.Absolute;
                c.style.left = a.x - 36; c.style.top = a.y - 36;
                root.Add(c);
                Vector2 spread = new Vector2((float)rng.NextDouble() * 260 - 130, (float)rng.NextDouble() * 160 - 80);
                Vector2 ctrl = Vector2.Lerp(a, b, 0.3f) + spread + new Vector2(0, -260);
                float start = Time.realtimeSinceStartup + i * 0.06f;
                IVisualElementScheduledItem job = null;
                job = c.schedule.Execute(() =>
                {
                    float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / 0.65f);
                    float e = t * t * (3 - 2 * t);
                    Vector2 p = Vector2.Lerp(Vector2.Lerp(a + spread * 0.3f, ctrl, e), Vector2.Lerp(ctrl, b, e), e);
                    c.style.left = p.x - 36; c.style.top = p.y - 36;
                    float s = Mathf.Lerp(1.15f, 0.7f, e);
                    c.style.scale = new Scale(new Vector3(s, s, 1));
                    if (t >= 1)
                    {
                        job.Pause();
                        c.RemoveFromHierarchy();
                        Ui.Press(to);
                        Play(letterClips != null && letterClips.Length > 0 ? letterClips[0] : null, 0.25f);
                        if (++arrived == count) landed?.Invoke();
                    }
                }).Every(16);
            }
        }

        // ---------------- overlay ----------------

        /// An ice card with a navy header over its top edge; card[0] is the body to fill.
        static VisualElement Card(string heading, float width)
        {
            var card = new VisualElement();
            card.style.width = width;
            card.style.alignItems = Align.Center;
            card.style.paddingTop = 64;
            var body = new VisualElement().Skin("card", 256);
            body.style.width = width;
            body.style.alignItems = Align.Center;
            body.style.paddingTop = 90; body.style.paddingBottom = 60;
            body.style.paddingLeft = body.style.paddingRight = 50;
            card.Add(body);
            var header = new VisualElement().Skin("card_header", 130);
            header.style.position = Position.Absolute;
            header.style.top = 0;
            header.style.height = 130;
            header.style.left = width * 0.09f; header.style.right = width * 0.09f;
            header.style.justifyContent = Justify.Center;
            header.style.paddingBottom = 2;
            header.Add(Ui.Text(heading, 54, Color.white, 2, Ui.Navy));
            card.Add(header);
            return card;
        }

        /// The orange button that leaves a window. The Android back key does the same (see GoBack),
        /// so reward and fail screens, which need a choice, must not use it.
        VisualElement DismissButton(string key, Action leave)
        {
            Action act = () => { if (!holdHud) leave(); };   // not while prizes are flying to the HUD
            var b = Ui.Button(Strings.Get(key), "btn_orange", act, 420, 110);
            b.name = "dismiss";
            b.userData = act;
            return b;
        }

        /// Android back key (Escape in the editor): leave the window, else the hint tray, else the game.
        void GoBack()
        {
            if (watching || IntroScreen.Showing) return;
            if (overlay.style.display == DisplayStyle.Flex)
            {
                (overlay.Q("dismiss")?.userData as Action)?.Invoke();
                return;
            }
            if (hintTray != null && hintTray.style.display == DisplayStyle.Flex) { CloseHintTray(); return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            activity.Call<bool>("moveTaskToBack", true);
#endif
        }

        void OpenOverlay(VisualElement card)
        {
            overlay.Add(card);
            overlay.style.display = DisplayStyle.Flex;
            Ui.PopIn(card, 0.4f);
        }

        void CloseOverlay()
        {
            StopVictory();
            overlay.Clear();
            overlay.style.display = DisplayStyle.None;
        }

        void SetPreview(string word)
        {
            journey.style.display = word.Length == 0 && toastUntil <= Time.time ? DisplayStyle.Flex : DisplayStyle.None;
            var shown = TextUtil.Upper(word, language);
            while (previewBox.childCount > shown.Length) previewBox.RemoveAt(previewBox.childCount - 1);
            for (int i = 0; i < shown.Length; i++)
            {
                if (previewBox.childCount <= i)
                {
                    var tile = Ui.Text("", 54, Ui.Navy);
                    tile.style.width = 78;
                    tile.style.height = 80;
                    tile.style.marginLeft = tile.style.marginRight = 4;
                    tile.style.paddingBottom = 5;
                    previewBox.Add(tile);
                    Ui.PopIn(tile, 0.14f);
                }
                var letter = (Label)previewBox[i];
                letter.text = shown[i].ToString();
                letter.Enamel(i == shown.Length - 1 ? AlpineUi.Finish.Honey : AlpineUi.Finish.Pearl, 80);
            }
            if (shown.Length > 0) { toast.style.opacity = 0; toastUntil = 0; }
            previewBox.style.display = word.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void Toast(string text, Color outline)
        {
            journey.style.display = DisplayStyle.None;
            toast.Enamel(outline == BadDark ? AlpineUi.Finish.Berry :
                outline == GoodDark ? AlpineUi.Finish.Pine : AlpineUi.Finish.Summit, 104);
            toast.style.fontSize = text.Length <= 15 ? 50 : text.Length <= 25 ? 39 : text.Length <= 46 ? 32 : 26;
            toast.text = text;
            toast.style.unityTextOutlineColor = outline;
            toast.style.textShadow = new TextShadow { offset = new Vector2(0, 4), color = outline };
            toast.style.opacity = 1;

            toastUntil = Time.time + (text.Length > 16 ? 2.1f : 1.35f);
        }

        void PlayVictory()
        {
            StopVictory();
            if (!eco.Store.Data.settings.sfx) return;
            victoryStart = Time.unscaledTime;
            celebrating = true;
            victory.volume = 1f;
            if (summitClip != null) victory.PlayOneShot(summitClip, 0.65f);
        }

        void StopVictory()
        {
            if (!celebrating) return;
            celebrating = false;
            if (victory != null) victory.Stop();
        }

        void OnDisable() { InputSystem.onEvent -= OnInputEvent; StopVictory(); }
        void OnApplicationPause(bool paused) { if (paused) StopVictory(); }

        void Play(AudioClip clip, float volume = 1f)
        {
            if (clip != null && eco.Store.Data.settings.sfx) audioSource.PlayOneShot(clip, volume);
        }
    }
}
