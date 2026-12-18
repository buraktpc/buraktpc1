// Play screen: real levels played with the letter wheel in the portrait layout.
// With a WorldStage (stage 4) the middle zone shows the 3D word tower and the climber;
// without one it falls back to the stage 3 rows of letter boxes.
// Economy: the HUD shows coins and diamonds from the Wallet (always in sync), hints are taken from
// the free hint inventory first and can then be bought, and a won level opens the reward screen.
using System;
using System.Collections;
using System.Collections.Generic;
using KelimeZirvesi.Core;
using KelimeZirvesi.UI;
using KelimeZirvesi.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.Game
{
    [RequireComponent(typeof(PortraitRoot), typeof(AudioSource))]
    public class WheelPlayScreen : MonoBehaviour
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
        public AudioClip fallClip, failClip, cheerClip;
        [Tooltip("Looping background ambience.")]
        public AudioClip ambientClip;

        static readonly Color Sky = new Color(0.98f, 0.66f, 0.45f);
        static readonly Color Good = new Color(0.31f, 0.71f, 0.35f);
        static readonly Color GoodDark = new Color(0.08f, 0.33f, 0.12f);
        static readonly Color BadDark = new Color(0.5f, 0.06f, 0.1f);
        static readonly Color GoldDark = new Color(0.5f, 0.3f, 0.02f);

        PortraitRoot ui;
        AudioSource audioSource;
        EconomyService eco;
        LadderGame game;
        LetterWheel wheel;
        Label title, hearts, preview, toast, coinLabel, gemLabel, hintCount;
        VisualElement ladder, overlay, previewBox, coinPill, gemPill, hintBadge, hintPrice;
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
            Strings.Ui = language;
            ui = GetComponent<PortraitRoot>();
            audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false;
            eco = EconomyService.Instance;
            eco.Wallet.Changed += OnWalletChanged;
            if (stage != null)
            {
                stage.ClimbStep += () => { if (climbClips != null && climbClips.Length > 0) Play(climbClips[rng.Next(climbClips.Length)], 0.45f); };
                if (ambientClip != null)
                {
                    var amb = gameObject.AddComponent<AudioSource>();
                    amb.clip = ambientClip; amb.loop = true; amb.volume = 0.35f; amb.Play();
                }
            }
            BuildLayout();
            if (continueFromSave) level = Mathf.Max(level, eco.Store.Unlocked(language));
            LoadLevel(level);
        }

        void OnDestroy() { if (eco != null) eco.Wallet.Changed -= OnWalletChanged; }

        void Update()
        {
            if (toast != null && toastUntil > 0 && Time.time > toastUntil) { toast.style.opacity = 0; toastUntil = 0; }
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
            var titleBox = Pill(92);
            titleBox.style.paddingLeft = titleBox.style.paddingRight = 34;
            title = Ui.Text("", 46, Color.white, 4);
            titleBox.Add(title);
            hud.Add(titleBox);
            var gap = new VisualElement(); gap.style.flexGrow = 1; hud.Add(gap);
            coinPill = Counter("coin", out coinLabel, 200);
            gemPill = Counter("gem", out gemLabel, 160);
            var heartPill = Counter("heart", out hearts, 130);
            gemPill.style.marginLeft = heartPill.style.marginLeft = 26;
            hud.Add(coinPill); hud.Add(gemPill); hud.Add(heartPill);

            // World: the ladder rows (only without the 3D stage)
            ladder = new VisualElement { name = "ladder" };
            ladder.style.flexGrow = 1;
            ladder.style.flexDirection = FlexDirection.ColumnReverse;
            ladder.style.justifyContent = Justify.FlexStart;
            ladder.style.alignItems = Align.Center;
            ladder.style.paddingTop = ladder.style.paddingBottom = 20;
            ladder.pickingMode = PickingMode.Ignore;
            ui.World.Add(ladder);

            // Controls: preview word, then shuffle | wheel | hint
            var c = ui.Controls;
            c.style.paddingBottom = 20;
            var top = new VisualElement();
            top.style.height = 120;
            top.style.justifyContent = Justify.Center;
            top.style.alignItems = Align.Center;
            preview = Ui.Text("", 60, new Color(0.3f, 0.2f, 0.62f));
            previewBox = new VisualElement().Skin("pill_white", 100);
            previewBox.style.height = 100;
            previewBox.style.paddingLeft = previewBox.style.paddingRight = 44;
            previewBox.style.paddingBottom = 12;
            previewBox.style.justifyContent = Justify.Center;
            previewBox.Add(preview);
            previewBox.name = "preview";
            previewBox.style.display = DisplayStyle.None;
            top.Add(previewBox);
            toast = Ui.Text("", 68, Color.white, 6);
            toast.style.position = Position.Absolute;
            toast.style.opacity = 0;
            top.Add(toast);
            c.Add(top);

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

            overlay = new VisualElement { name = "overlay" };
            overlay.style.position = Position.Absolute;
            overlay.style.left = overlay.style.right = overlay.style.top = overlay.style.bottom = 0;
            overlay.style.backgroundColor = new Color(0.1f, 0.05f, 0.2f, 0.7f);
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.style.display = DisplayStyle.None;
            ui.Root.Add(overlay);

            RefreshWallet(true);
        }

        static VisualElement Pill(float h)
        {
            var p = new VisualElement().Skin("pill_purple", h);
            p.style.height = h;
            p.style.flexDirection = FlexDirection.Row;
            p.style.alignItems = Align.Center;
            p.style.justifyContent = Justify.Center;
            p.style.paddingBottom = h * 0.1f;
            return p;
        }

        /// A HUD counter: a pill with a big icon overlapping its left end.
        static VisualElement Counter(string icon, out Label label, float width)
        {
            var box = new VisualElement();
            box.style.width = width;
            box.style.height = 96;
            var p = Pill(78);
            p.style.position = Position.Absolute;
            p.style.left = 30; p.style.right = 0; p.style.top = 9;
            p.style.paddingLeft = 40;
            label = Ui.Text("0", 42, Color.white, 4);
            p.Add(label);
            box.Add(p);
            var ic = Ui.Icon(icon, 92);
            ic.style.position = Position.Absolute;
            ic.style.left = 0; ic.style.top = 0;
            box.Add(ic);
            return box;
        }

        VisualElement HintButton()
        {
            var col = Ui.IconButton(iconHint, null, "round_gold", UseHint, 150);
            var button = col[0];
            // free-hint count badge (top right) or, with none left, the coin price underneath
            hintBadge = new VisualElement().Image("badge");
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
            hintPrice.style.height = 44;
            col.Add(hintPrice);
            return col;
        }

        // ---------------- wallet / HUD ----------------

        void OnWalletChanged(string item, int before, int after)
        {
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

        void CountTo(Label label, Func<int> get, Action<int> set, int target, bool instant)
        {
            int from = get();
            if (instant || from == target) { set(target); label.text = target.ToString("N0"); return; }
            float start = Time.realtimeSinceStartup;
            IVisualElementScheduledItem job = null;
            job = label.schedule.Execute(() =>
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / 0.6f);
                int v = Mathf.RoundToInt(Mathf.Lerp(from, target, 1 - (1 - t) * (1 - t)));
                set(v);
                label.text = v.ToString("N0");
                if (t >= 1) job.Pause();
            }).Every(16);
        }

        void RefreshHintButton()
        {
            if (hintBadge == null) return;
            int free = eco.Hints.Count(HintType.bulb);
            hintBadge.style.display = free > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            hintCount.text = free.ToString();
            hintPrice.Clear();
            if (free > 0)
            {
                hintPrice.Add(Ui.Text(Strings.Get("hint"), 34, Color.white, 4));
                return;
            }
            hintPrice.Add(Ui.Icon("coin", 40));
            var price = Ui.Text(eco.Hints.Price(HintType.bulb).coins.ToString(), 36, Color.white, 4);
            price.style.marginLeft = 6;
            hintPrice.Add(price);
        }

        // ---------------- game ----------------

        void LoadLevel(int id)
        {
            var data = Levels.Level(language, id);
            level = data.id;
            game = new LadderGame(data, language);
            runId = Guid.NewGuid().ToString("N");
            title.text = $"{Strings.Get("level")} {level}";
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
            SetPreview("");
            overlay.style.display = DisplayStyle.None;
            holdHud = false;
            RefreshWallet(false);
            RefreshHud();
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
            RefreshLadder();
        }

        void RefreshLadder()
        {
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

        void RefreshHud() => hearts.text = game.Hearts.ToString();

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
                    Toast(great.Length > 0 ? great[rng.Next(great.Length)] : "!", GoodDark);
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

        void UseHint()
        {
            if (game.Complete || game.Failed || overlay.style.display == DisplayStyle.Flex) return;
            if (game.Active < 0) { Toast(Strings.Get("nothingToReveal"), Ui.OutlineDark); return; }
            if (eco.Hints.Count(HintType.bulb) > 0) ApplyBulb(null);
            else ShowHintShop();
        }

        /// Reveals a letter, then takes the hint: the free one, or the price in `pay`.
        void ApplyBulb(Currency? pay)
        {
            if (pay != null && !eco.Hints.CanAfford(HintType.bulb, pay.Value)) { Toast(Strings.Get("notEnough"), BadDark); return; }
            var r = game.RevealLetter();
            if (r == null) { Toast(Strings.Get("nothingToReveal"), Ui.OutlineDark); return; }
            eco.Hints.Use(HintType.bulb, pay);   // cannot fail: checked above
            eco.Rewards.HintUsed();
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

        void ShowHintShop()
        {
            wheel.ClearSelection();
            overlay.Clear();
            var card = Card(Strings.Get("eco.hint.bulb"), 820);
            var body = card[0];
            var icon = new VisualElement().Image("round_gold");
            icon.style.width = icon.style.height = 170;
            icon.style.alignItems = Align.Center; icon.style.justifyContent = Justify.Center;
            icon.style.paddingBottom = 16;
            icon.Add(Ui.Icon(iconHint, 90, Color.white));
            body.Add(icon);
            var desc = Ui.Text(Strings.Get("eco.hint.bulbDesc"), 40, Ui.Ink);
            desc.style.whiteSpace = WhiteSpace.Normal;
            desc.style.marginTop = 16; desc.style.marginBottom = 10;
            body.Add(desc);
            var noneLeft = Ui.Text(Strings.Get("eco.noFreeHints"), 34, new Color(0.55f, 0.35f, 0.2f));
            noneLeft.style.whiteSpace = WhiteSpace.Normal;
            body.Add(noneLeft);
            var p = eco.Hints.Price(HintType.bulb);
            body.Add(PriceButton("coin", p.coins, "btn_green", eco.Hints.CanAfford(HintType.bulb, Currency.coins), () => { CloseOverlay(); ApplyBulb(Currency.coins); }));
            body.Add(PriceButton("gem", p.diamonds, "btn_blue", eco.Hints.CanAfford(HintType.bulb, Currency.diamonds), () => { CloseOverlay(); ApplyBulb(Currency.diamonds); }));
            var cancel = Ui.Button(Strings.Get("back"), "btn_orange", CloseOverlay, 420, 110);
            cancel.style.marginTop = 18;
            body.Add(cancel);
            OpenOverlay(card);
        }

        VisualElement PriceButton(string icon, int price, string skin, bool affordable, Action buy)
        {
            var b = new VisualElement().Skin(skin, 130);
            b.style.width = 560; b.style.height = 130;
            b.style.marginTop = 18;
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.paddingBottom = 18;
            b.Add(Ui.Text(Strings.Get("buy"), 46, Color.white, 5));
            var ic = Ui.Icon(icon, 70);
            ic.style.marginLeft = 24;
            b.Add(ic);
            b.Add(Ui.Text(price.ToString(), 50, Color.white, 5));
            if (!affordable) b.style.opacity = 0.55f;
            b.AddManipulator(new Clickable(() =>
            {
                Ui.Press(b);
                if (affordable) buy(); else { Toast(Strings.Get("notEnough"), BadDark); }
            }));
            return b;
        }

        // ---------------- end of level ----------------

        void ShowEnd(bool won)
        {
            if (overlay.style.display == DisplayStyle.Flex && holdHud) return;   // already showing
            wheel.ClearSelection();
            overlay.Clear();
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
            var next = Ui.Button(Strings.Get("eco.collect"), "btn_green", () =>
            {
                if (overlay.userData is string s && s == "collecting") return;
                overlay.userData = "collecting";
                int flights = 0;
                void Landed() { if (--flights <= 0) { holdHud = false; RefreshWallet(false); StartCoroutine(NextLevelSoon()); } }
                if (coins > 0) { flights++; FlyIcons("coin", coinTarget ?? list, coinPill, Mathf.Clamp(coins / 4, 6, 14), Landed); }
                if (gems > 0) { flights++; FlyIcons("gem", gemTarget ?? list, gemPill, Mathf.Clamp(gems, 3, 8), Landed); }
                if (flights == 0) { holdHud = false; RefreshWallet(false); LoadLevel(level + 1); }
            });
            next.style.marginTop = 30;
            b.Add(next);
            var replay = Ui.Button(Strings.Get("replay"), "btn_orange", () => { holdHud = false; LoadLevel(level); }, 420, 110);
            replay.style.marginTop = 14;
            b.Add(replay);
            overlay.userData = null;
            OpenOverlay(end);
            Play(completeClip); Play(cheerClip, 0.6f);
        }

        IEnumerator NextLevelSoon()
        {
            yield return new WaitForSeconds(0.7f);
            LoadLevel(level + 1);
        }

        /// One reward line: icon, label and a "+N" that counts up when the line appears.
        VisualElement RewardRow(RewardLine line, int delayMs)
        {
            var row = new VisualElement().Skin("pill_white", 92);
            row.style.height = 92;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 18; row.style.paddingRight = 34; row.style.paddingBottom = 10;
            row.style.marginTop = 10;
            row.style.opacity = 0;
            string icon = line.item == "coins" ? "coin" : line.item == "diamonds" ? "gem" : line.item.StartsWith("chest:") ? "chest" : null;
            VisualElement ic;
            if (icon != null) ic = Ui.Icon(icon, 70);
            else
            {
                ic = new VisualElement().Image("round_gold");
                ic.style.width = ic.style.height = 70;
                ic.style.alignItems = Align.Center; ic.style.justifyContent = Justify.Center; ic.style.paddingBottom = 6;
                ic.Add(Ui.Icon(iconHint, 38, Color.white));
            }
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

        /// A cream card with an orange header ribbon over its top edge; card[0] is the body to fill.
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
            header.style.paddingBottom = 16;
            header.Add(Ui.Text(heading, 58, Color.white, 6, new Color(0.45f, 0.18f, 0.02f)));
            card.Add(header);
            return card;
        }

        void OpenOverlay(VisualElement card)
        {
            overlay.Add(card);
            overlay.style.display = DisplayStyle.Flex;
            Ui.PopIn(card, 0.4f);
        }

        void CloseOverlay()
        {
            overlay.Clear();
            overlay.style.display = DisplayStyle.None;
        }

        void SetPreview(string word)
        {
            preview.text = TextUtil.Upper(word, language);
            previewBox.style.display = word.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void Toast(string text, Color outline)
        {
            toast.text = text;
            toast.style.unityTextOutlineColor = outline;
            toast.style.textShadow = new TextShadow { offset = new Vector2(0, 4), color = outline };
            toast.style.opacity = 1;
            Ui.PopIn(toast, 0.3f);
            toastUntil = Time.time + 1.2f;
        }

        void Play(AudioClip clip, float volume = 1f)
        {
            if (clip != null) audioSource.PlayOneShot(clip, volume);
        }
    }
}
