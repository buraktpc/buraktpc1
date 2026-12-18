// Play screen: real levels played with the letter wheel in the portrait layout.
// With a WorldStage (stage 4) the middle zone shows the 3D word tower and the climber;
// without one it falls back to the stage 3 rows of letter boxes.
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
        static readonly Color Panel = new Color(0.16f, 0.13f, 0.22f, 0.55f);
        static readonly Color Good = new Color(0.31f, 0.71f, 0.35f);
        static readonly Color Bad = new Color(0.86f, 0.27f, 0.25f);

        PortraitRoot ui;
        AudioSource audioSource;
        LadderGame game;
        LetterWheel wheel;
        Label title, hearts, preview, toast;
        VisualElement ladder, overlay, previewBox;
        readonly List<List<Label>> cells = new List<List<Label>>();
        readonly System.Random rng = new System.Random();
        float toastUntil;

        void Start()
        {
            Levels.Source = l => Resources.Load<TextAsset>($"Levels/levels-{l}")?.text;
            Strings.Source = l => Resources.Load<TextAsset>($"Strings/strings-{l}")?.text;
            Strings.Ui = language;
            ui = GetComponent<PortraitRoot>();
            audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false;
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
            LoadLevel(level);
        }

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
                ui.Controls.style.backgroundColor = new Color(0.16f, 0.13f, 0.22f, 0.28f);
                ui.Controls.style.borderTopLeftRadius = ui.Controls.style.borderTopRightRadius = 70;
            }

            // HUD: level title on the left, hearts on the right
            var hud = ui.Hud;
            hud.style.flexDirection = FlexDirection.Row;
            hud.style.alignItems = Align.Center;
            hud.style.justifyContent = Justify.SpaceBetween;
            hud.style.paddingLeft = hud.style.paddingRight = 40;
            title = Ui.Text("", 58, Color.white);
            var titleBox = new VisualElement().Radius(50).Pad(18);
            titleBox.style.backgroundColor = Panel;
            titleBox.Add(title);
            hud.Add(titleBox);
            var heartBox = new VisualElement().Radius(50).Pad(18);
            heartBox.style.flexDirection = FlexDirection.Row;
            heartBox.style.alignItems = Align.Center;
            heartBox.style.backgroundColor = Panel;
            heartBox.Add(Ui.Icon(iconHeart, 64, new Color(1f, 0.36f, 0.38f)));
            hearts = Ui.Text("", 58, Color.white);
            hearts.style.marginLeft = 12;
            heartBox.Add(hearts);
            hud.Add(heartBox);

            // World: the ladder, bottom rung at the bottom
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
            top.style.height = 110;
            top.style.justifyContent = Justify.Center;
            top.style.alignItems = Align.Center;
            preview = Ui.Text("", 64, LetterWheel.Ink);
            previewBox = new VisualElement().Radius(40);
            previewBox.style.backgroundColor = new Color(1, 1, 1, 0.9f);
            previewBox.style.paddingLeft = previewBox.style.paddingRight = 36;
            previewBox.style.minHeight = 90;
            previewBox.style.justifyContent = Justify.Center;
            previewBox.Add(preview);
            previewBox.name = "preview";
            previewBox.style.display = DisplayStyle.None;
            top.Add(previewBox);
            toast = Ui.Text("", 56, Color.white);
            toast.style.position = Position.Absolute;
            toast.style.opacity = 0;
            top.Add(toast);
            c.Add(top);

            var row = new VisualElement();
            row.style.flexGrow = 1;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.Center;
            row.Add(Ui.IconButton(iconShuffle, Strings.Get("shuffle"), Panel, ShuffleWheel, 140));
            wheel = new LetterWheel();
            wheel.style.flexGrow = 0;
            wheel.style.width = 640;
            wheel.style.height = Length.Percent(100);
            wheel.style.marginLeft = wheel.style.marginRight = 10;
            wheel.SubmitIcon = iconSubmit;
            wheel.SelectionChanged += OnSelection;
            wheel.WordSubmitted += OnWord;
            row.Add(wheel);
            row.Add(Ui.IconButton(iconHint, Strings.Get("hint"), Panel, UseHint, 140));
            c.Add(row);

            overlay = new VisualElement { name = "overlay" };
            overlay.style.position = Position.Absolute;
            overlay.style.left = overlay.style.right = overlay.style.top = overlay.style.bottom = 0;
            overlay.style.backgroundColor = new Color(0.08f, 0.06f, 0.12f, 0.72f);
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.style.display = DisplayStyle.None;
            ui.Root.Add(overlay);
        }

        // ---------------- game ----------------

        void LoadLevel(int id)
        {
            var data = Levels.Level(language, id);
            level = data.id;
            game = new LadderGame(data, language);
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
                    Toast(great.Length > 0 ? great[rng.Next(great.Length)] : "!", Good);
                    Play(correctClip);
                    if (stage != null) stage.Solved(r.index, r.climbFrom, r.climbTo, game.Active, r.complete, () => ShowEnd(true));
                    break;
                case SubmitKind.Bonus:
                    Toast(Strings.Fmt("bonus", Progression.BonusWordCoins), new Color(0.98f, 0.78f, 0.2f));
                    Play(bonusClip);
                    break;
                case SubmitKind.Already:
                case SubmitKind.AlreadyBonus:
                    Toast(Strings.Get("already"), Color.white);
                    Play(alreadyClip);
                    break;
                case SubmitKind.Short:
                    Toast(Strings.Get("tooShort"), Color.white);
                    break;
                default:
                    wheel.Shake();
                    Toast(Strings.Get("wrong"), Bad);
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

        void UseHint()
        {
            if (game.Complete) return;
            var r = game.RevealLetter();
            if (r == null) { Toast(Strings.Get("nothingToReveal"), Color.white); return; }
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

        void ShowEnd(bool won)
        {
            wheel.ClearSelection();
            overlay.Clear();
            var card = new VisualElement().Radius(60).Pad(60);
            card.style.backgroundColor = new Color(1f, 0.97f, 0.9f);
            card.style.alignItems = Align.Center;
            card.style.width = 860;
            card.Add(Ui.Text(Strings.Get(won ? "complete" : "failed"), 84, LetterWheel.Ink));
            if (won)
            {
                var stars = new VisualElement();
                stars.style.flexDirection = FlexDirection.Row;
                stars.style.marginTop = 30;
                int earned = game.Stars();
                for (int i = 0; i < 3; i++)
                {
                    var st = Ui.Icon(iconStar, i == 1 ? 170 : 140, i < earned ? new Color(1f, 0.78f, 0.15f) : new Color(0.75f, 0.72f, 0.68f));
                    st.style.marginLeft = st.style.marginRight = 10;
                    stars.Add(st);
                }
                card.Add(stars);
                var b = Ui.Button(Strings.Get("next"), Good, () => LoadLevel(level + 1));
                b.style.marginTop = 40;
                card.Add(b);
            }
            else
            {
                var t = Ui.Text(Strings.Get("failedText"), 44, LetterWheel.Ink, false);
                t.style.whiteSpace = WhiteSpace.Normal;
                t.style.marginTop = 20;
                card.Add(t);
            }
            var again = Ui.Button(Strings.Get(won ? "replay" : "tryAgain"), LetterWheel.Accent, () => LoadLevel(level));
            again.style.marginTop = 24;
            card.Add(again);
            overlay.Add(card);
            overlay.style.display = DisplayStyle.Flex;
            if (won) { Play(completeClip); Play(cheerClip, 0.6f); }
            else Play(failClip);
        }

        void SetPreview(string word)
        {
            preview.text = TextUtil.Upper(word, language);
            previewBox.style.display = word.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void Toast(string text, Color color)
        {
            toast.text = text;
            toast.style.color = color;
            toast.style.opacity = 1;
            toastUntil = Time.time + 1.2f;
        }

        void Play(AudioClip clip, float volume = 1f)
        {
            if (clip != null) audioSource.PlayOneShot(clip, volume);
        }
    }
}
