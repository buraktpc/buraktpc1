// The first screen of the game (and what the top-left button opens): a picture card per play mode.
using System;
using KelimeZirvesi.Core;
using KelimeZirvesi.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.Game
{
    public partial class WheelPlayScreen
    {
        VisualElement home;
        bool homeFromGame;     // opened during a game: the back key returns to it
        bool HomeShowing => home != null;

        static VisualElement Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.right = e.style.top = e.style.bottom = 0;
            return e;
        }

        static void Picture(VisualElement e, string path, float top)
        {
            var art = Resources.Load<Texture2D>(path);
            if (art != null) e.style.backgroundImage = new StyleBackground(art);
            e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            e.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            e.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            e.style.backgroundPositionY = float.IsNaN(top) ? new BackgroundPosition(BackgroundPositionKeyword.Center)
                : new BackgroundPosition(BackgroundPositionKeyword.Top, top);
        }

        void ShowHome(bool fromGame)
        {
            home?.RemoveFromHierarchy();
            homeFromGame = fromGame;
            home = Fill(new VisualElement { name = "home" });
            home.style.overflow = Overflow.Hidden;
            Picture(home, "Intro/Splash", float.NaN);      // the intro's own picture, so the intro melts into it

            var cards = new VisualElement();
            cards.style.position = Position.Absolute;
            cards.style.left = cards.style.right = 36; cards.style.bottom = 64;
            home.Add(cards);
            VisualElement Row(float height, float gap)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.height = height; row.style.marginTop = gap;
                cards.Add(row);
                return row;
            }

            var ask = Ui.Text(Tr("Bugün hangi yoldan tırmanalım?", "Which way up today?", "Quel chemin aujourd’hui ?"), 42, Color.white, 2)
                .Enamel(AlpineUi.Finish.Midnight, 78);
            ask.style.height = 78; ask.style.alignSelf = Align.Center;
            ask.style.paddingLeft = ask.style.paddingRight = 40; ask.style.paddingBottom = 5;
            cards.Add(ask);

            bool quiz = language == Lang.tr && Quiz.Count > 0;     // the questions are Turkish only
            var big = Row(640, 22);
            var adventure = ModeCard(big, PlayMode.Adventure, "Alpine/Valley", -150, AlpineUi.Finish.Pine, Strings.Get("eco.mode.adventure"),
                $"{Strings.Get("level")} {adventureLevel}", BackToAdventure, 0);
            var scout = Ui.Icon(Resources.Load<Texture2D>("Intro/Scout"), 440, Color.white);
            scout.style.position = Position.Absolute;
            scout.style.bottom = 246; scout.style.left = Length.Percent(50); scout.style.marginLeft = -220;
            adventure.Insert(0, scout);
            if (quiz)
            {
                var card = ModeCard(big, PlayMode.Quiz, "Alpine/Aurora", -40, AlpineUi.Finish.Honey, "Soru modu",
                    $"{Quiz.QuestionCount / 1000 * 1000:N0}+ soru".Replace(",", "."), StartQuiz, 1);
                card.Insert(0, QuizArt());
                if (eco.Store.Data.quizSolved == 0) card.parent.Add(NewBadge());
                else card.Q<Label>("sub").text = $"Bölüm {eco.Modes.QuizLevel}";
            }

            var small = Row(330, 26);
            var puzzle = ModeCard(small, PlayMode.Puzzle, "Alpine/Kapadokya", -190, AlpineUi.Finish.Glacier, Strings.Get("eco.mode.puzzle"),
                null, StartPuzzle, 2);
            var prize = puzzle.Q("chips");
            if (eco.Modes.PuzzleSolvedToday) prize.Add(Chip("star_on", Tr("Bugün çözüldü", "Solved today", "Réussi aujourd’hui")));
            else
            {
                prize.Add(Chip("coin", eco.Config.puzzleCoins.ToString()));
                prize.Add(Chip("gem", eco.Config.puzzleDiamonds.ToString()));
            }
            var endless = ModeCard(small, PlayMode.Endless, "Alpine/Valley", -40, AlpineUi.Finish.Glacier, Strings.Get("eco.mode.endless"),
                null, StartEndless, 3);
            endless.Q("chips").Add(Chip("trophy", Tr("En iyi: ", "Best: ", "Record : ") + eco.Store.Data.endlessBest));

            ui.Root.Add(home);
        }

        /// One picture card. Returns the card; its art goes in at index 0, behind the name plate.
        VisualElement ModeCard(VisualElement row, PlayMode target, string art, float artTop, AlpineUi.Finish button, string name, string sub, Action go, int order)
        {
            bool large = sub != null;
            var slot = new VisualElement();
            bool star = target == PlayMode.Quiz;                  // the question card leads: wider, with a breathing glow
            slot.style.flexGrow = star ? 1.22f : 1; slot.style.flexBasis = 0;
            if (row.childCount > 0) slot.style.marginLeft = 26;
            row.Add(slot);

            var card = Fill(new VisualElement { name = "mode-" + target });
            card.style.overflow = Overflow.Hidden;
            Picture(card, art, artTop);
            card.Radius(46).Border(7, new Color(1f, .84f, .42f));
            card.style.borderBottomWidth = 14;
            card.style.borderBottomColor = new Color(.72f, .42f, .08f);
            if (star)
            {
                var glow = new VisualElement { pickingMode = PickingMode.Ignore };
                glow.style.position = Position.Absolute;
                glow.style.left = glow.style.right = glow.style.top = glow.style.bottom = -11;
                glow.Radius(58);
                slot.Add(glow);
                glow.schedule.Execute(() => glow.style.backgroundColor =
                    new Color(1f, .93f, .55f, .45f + .4f * Mathf.Sin(Time.realtimeSinceStartup * 3.2f))).Every(33);
            }
            slot.Add(card);

            var plate = new VisualElement();
            plate.style.position = Position.Absolute;
            plate.style.left = plate.style.right = plate.style.bottom = 0;
            plate.style.height = large ? 262 : 190;
            plate.style.backgroundColor = new Color(.04f, .11f, .23f, .93f);
            plate.style.borderTopWidth = 5; plate.style.borderTopColor = new Color(1f, .84f, .42f);
            plate.style.alignItems = Align.Center;
            plate.style.paddingTop = 8;
            card.Add(plate);
            plate.Add(Ui.Text(name, Mathf.Min(large ? 58 : 46, 780f / Mathf.Max(1, name.Length)), Color.white, 2));
            if (large)
            {
                var info = Ui.Text(sub, 34, new Color(1f, .87f, .5f));
                info.name = "sub";
                info.style.marginTop = -10;
                plate.Add(info);
            }

            bool active = homeFromGame && mode == target;
            var play = new VisualElement { name = "play" }.Enamel(button, large ? 96 : 84);
            play.style.position = Position.Absolute;
            play.style.bottom = 16; play.style.left = large ? 50 : 90; play.style.right = large ? 50 : 90;
            play.style.height = large ? 96 : 84;
            play.style.justifyContent = Justify.Center;
            play.style.paddingBottom = 6;
            bool dark = button == AlpineUi.Finish.Honey;
            play.Add(Ui.Text(Strings.Get(active ? "resume" : "eco.mode.play"), large ? 44 : 38, dark ? Ui.Navy : Color.white, dark ? 0 : 3));
            plate.Add(play);

            var chips = new VisualElement { name = "chips", pickingMode = PickingMode.Ignore };
            chips.style.position = Position.Absolute;
            chips.style.top = 22; chips.style.left = chips.style.right = 0;
            chips.style.flexDirection = FlexDirection.Row;
            chips.style.justifyContent = Justify.Center;
            card.Add(chips);

            // the whole card is the button; resuming keeps the current ladder, hints and endless run
            card.AddManipulator(new Clickable(() =>
            {
                Ui.Press(slot);
                Play(correctClip, .4f);
                HideHome();
                if (!active && !(target == PlayMode.Adventure && mode == PlayMode.Adventure)) go();
            }));
            slot.style.opacity = 0;
            slot.schedule.Execute(() => Ui.PopIn(slot, 0.42f)).StartingIn((IntroScreen.Showing || !homeFromGame ? 160 : 0) + order * 90);
            return card;
        }

        static VisualElement Chip(string icon, string text)
        {
            var c = new VisualElement { pickingMode = PickingMode.Ignore }.Enamel(AlpineUi.Finish.Midnight, 66);
            c.style.flexDirection = FlexDirection.Row;
            c.style.alignItems = Align.Center;
            c.style.height = 66; c.style.marginLeft = c.style.marginRight = 8;
            c.style.paddingLeft = 14; c.style.paddingRight = 22; c.style.paddingBottom = 3;
            c.Add(Ui.Icon(icon, 46));
            var t = Ui.Text(text, 34, Color.white, 1);
            t.style.marginLeft = 10;
            c.Add(t);
            return c;
        }

        /// Letter tiles around a big question mark, floating over the northern lights.
        static VisualElement QuizArt()
        {
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.style.position = Position.Absolute;
            art.style.left = art.style.right = art.style.top = 0; art.style.height = 380;
            void Add(VisualElement e, float x, float y, float size, float angle, float phase)
            {
                e.style.position = Position.Absolute;
                e.style.width = e.style.height = size;
                e.style.left = Length.Percent(50); e.style.marginLeft = x - size / 2; e.style.top = y;
                e.style.rotate = new Rotate(angle);
                art.Add(e);
                e.schedule.Execute(() => e.style.translate = new Translate(0, Mathf.Sin(Time.realtimeSinceStartup * 2.1f + phase) * 9)).Every(33);
            }
            VisualElement Tile(string letter, float size, AlpineUi.Finish finish, Color ink)
            {
                var t = Ui.Text(letter, size * .68f, ink).Enamel(finish, size);
                t.style.paddingBottom = size * .06f;
                return t;
            }
            Add(Tile("A", 116, AlpineUi.Finish.Pearl, Ui.Navy), -148, 62, 116, -14, 0);
            Add(Tile("Z", 104, AlpineUi.Finish.Glacier, Color.white), 152, 50, 104, 13, 2);
            Add(Ui.Icon("hint_magnifier", 150), 150, 206, 150, 0, 4);
            Add(Ui.Icon("hint_bulb", 134), -152, 212, 134, -12, 5);
            Add(Tile("?", 216, AlpineUi.Finish.Honey, Ui.Navy), 0, 92, 216, -5, 1);
            return art;
        }

        static VisualElement NewBadge()
        {
            var b = Ui.Text("YENİ", 38, Color.white, 2).Enamel(AlpineUi.Finish.Berry, 74);
            b.style.position = Position.Absolute;
            b.style.right = -14; b.style.top = -26; b.style.height = 74;
            b.style.paddingLeft = b.style.paddingRight = 26; b.style.paddingBottom = 5;
            b.style.rotate = new Rotate(8);
            b.schedule.Execute(() =>
            {
                float s = 1 + .06f * Mathf.Sin(Time.realtimeSinceStartup * 4);
                b.style.scale = new Scale(new Vector3(s, s, 1));
            }).Every(33);
            return b;
        }

        // ---------------- the question over the tower ----------------

        void BuildQuizBox()
        {
            quizBox = new VisualElement { name = "quiz", pickingMode = PickingMode.Ignore };
            quizBox.style.position = Position.Absolute;
            quizBox.style.top = 44; quizBox.style.left = quizBox.style.right = 30;
            var panel = new VisualElement { pickingMode = PickingMode.Ignore };
            panel.style.minHeight = 190;
            panel.style.paddingLeft = panel.style.paddingRight = 34;
            panel.style.paddingTop = 46; panel.style.paddingBottom = 24;
            panel.style.justifyContent = Justify.Center;
            panel.style.backgroundColor = new Color(1f, .985f, .93f);
            panel.Radius(40).Border(9, new Color(1f, .76f, .16f));
            panel.style.borderBottomWidth = 17;
            panel.style.borderBottomColor = new Color(.84f, .47f, .05f);
            quizText = Ui.Text("", 56, Ui.Navy);
            quizText.style.whiteSpace = WhiteSpace.Normal;
            panel.Add(quizText);
            quizBox.Add(panel);

            var tab = new VisualElement { pickingMode = PickingMode.Ignore }.Enamel(AlpineUi.Finish.Berry, 76);
            tab.style.position = Position.Absolute;
            tab.style.top = -36; tab.style.height = 76;
            tab.style.alignSelf = Align.Center;
            tab.style.flexDirection = FlexDirection.Row;
            tab.style.alignItems = Align.Center;
            tab.style.paddingLeft = 18; tab.style.paddingRight = 32; tab.style.paddingBottom = 5;
            tab.Add(Ui.Icon("hint_bulb", 56));
            quizCount = Ui.Text("", 42, Color.white, 2);
            quizCount.style.marginLeft = 8;
            tab.Add(quizCount);
            quizBox.Add(tab);
            quizBox.style.alignItems = Align.Stretch;
            quizBox.style.display = DisplayStyle.None;
            ui.World.Add(quizBox);
        }

        void RefreshQuizBox(string[] clues)
        {
            bool on = clues != null && game.Active >= 0;
            quizBox.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) { quizText.userData = null; return; }
            string clue = clues[game.Active];
            if (clue.Equals(quizText.userData)) return;
            quizText.userData = clue;
            quizText.text = clue.Replace("____", "<color=#E0520A>____</color>");
            quizText.style.fontSize = clue.Length <= 45 ? 60 : clue.Length <= 75 ? 52 : 45;
            quizCount.text = $"SORU {game.Active + 1}/{game.Words.Length}";
            Ui.PopIn(quizBox, 0.4f);      // a new question catches the eye
        }

        void HideHome()
        {
            if (home == null) return;
            home.RemoveFromHierarchy();
            home = null;
            Resources.UnloadUnusedAssets();     // the big pictures
        }

        /// The house on the top-left button.
        static void DrawHouse(MeshGenerationContext ctx)
        {
            var r = ctx.visualElement.contentRect;
            float k = Mathf.Min(r.width, r.height) / 100f;
            if (k <= 0) return;
            var p = ctx.painter2D;
            void Poly(Color32 c, params float[] xy)
            {
                p.fillColor = c; p.BeginPath(); p.MoveTo(new Vector2(xy[0], xy[1]) * k);
                for (int i = 2; i < xy.Length; i += 2) p.LineTo(new Vector2(xy[i], xy[i + 1]) * k);
                p.ClosePath(); p.Fill();
            }
            Poly(new Color32(255, 246, 222, 255), 20, 46, 80, 46, 80, 90, 20, 90);
            Poly(new Color32(214, 120, 20, 255), 42, 62, 60, 62, 60, 90, 42, 90);
            Poly(new Color32(173, 81, 15, 255), 50, 12, 98, 54, 90, 63, 50, 29, 10, 63, 2, 54);
            Poly(new Color32(255, 196, 46, 255), 50, 7, 98, 49, 90, 58, 50, 24, 10, 58, 2, 49);
        }
    }
}
