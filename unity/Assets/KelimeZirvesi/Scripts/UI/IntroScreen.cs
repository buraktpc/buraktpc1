// Short branded intro. Its first frame is the same picture as the Android launch image
// (KZIntroSetup), so the engine start and the intro read as one screen: then the scout pops up,
// snow falls and the picture fades into the game. A tap skips it.
using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.UI
{
    public static class IntroScreen
    {
        const float Rise = 0.55f, Hold = 1.9f, Fade = 0.35f, ScoutSize = 1000;
        const int Flakes = 36;

        /// True until the intro has left the screen.
        public static bool Showing { get; private set; }

        /// Set before a scene reload that should not replay the intro.
        public static bool SkipNext;

        public static void Show(VisualElement root)
        {
            Showing = false;
            if (SkipNext) { SkipNext = false; return; }
            var art = Resources.Load<Texture2D>("Intro/Splash");
            var scoutArt = Resources.Load<Texture2D>("Intro/Scout");
            if (art == null || scoutArt == null) return;
            Showing = true;

            var intro = new VisualElement { name = "intro" };
            intro.style.position = Position.Absolute;
            intro.style.left = intro.style.right = intro.style.top = intro.style.bottom = 0;
            intro.style.overflow = Overflow.Hidden;
            intro.style.backgroundImage = new StyleBackground(art);
            intro.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            intro.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            intro.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            intro.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);

            var scout = Ui.Icon(scoutArt, ScoutSize, Color.white);
            scout.style.position = Position.Absolute;
            scout.style.left = (PortraitRoot.Reference.x - ScoutSize) / 2;
            scout.style.bottom = 0;
            scout.style.translate = new Translate(0, ScoutSize);
            intro.Add(scout);

            float time = 0, last = Time.realtimeSinceStartup, leaveAt = Hold;
            var snow = new VisualElement { pickingMode = PickingMode.Ignore };
            snow.style.position = Position.Absolute;
            snow.style.left = snow.style.right = snow.style.top = snow.style.bottom = 0;
            snow.generateVisualContent += ctx => DrawSnow(ctx, time);
            intro.Add(snow);
            intro.RegisterCallback<PointerDownEvent>(e => { if (time > 0.3f) leaveAt = Mathf.Min(leaveAt, time); });
            root.Add(intro);

            IVisualElementScheduledItem job = null;
            job = intro.schedule.Execute(() =>
            {
                float now = Time.realtimeSinceStartup;
                time += Mathf.Min(now - last, 0.05f);   // a loading hitch must not swallow the animation
                last = now;
                float u = Mathf.Clamp01(time / Rise) - 1;
                float s = 1 + 2.2f * u * u * u + 1.2f * u * u;   // easeOutBack
                // the picture ends at the waist: never lift its lower edge into view
                scout.style.translate = new Translate(0, Mathf.Max(0, (1 - s) * ScoutSize));
                snow.MarkDirtyRepaint();
                float gone = Mathf.Clamp01((time - leaveAt) / Fade);
                intro.style.opacity = 1 - gone;
                if (gone < 1) return;
                job.Pause();
                intro.RemoveFromHierarchy();
                Showing = false;
                Resources.UnloadAsset(art);
                Resources.UnloadAsset(scoutArt);
            }).Every(0);
        }

        static void DrawSnow(MeshGenerationContext ctx, float time)
        {
            var r = ctx.visualElement.contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            var p = ctx.painter2D;
            for (int i = 0; i < Flakes; i++)
            {
                float a = Mathf.Repeat(i * 0.618034f, 1), b = Mathf.Repeat(i * 0.754878f, 1);
                float radius = 4 + 7 * b;
                float y = Mathf.Repeat(a * r.height + time * (150 + 190 * b), r.height + 40) - 20;
                float x = b * r.width + Mathf.Sin(time * 1.6f + i) * 26;
                p.fillColor = new Color(1, 1, 1, (0.45f + 0.4f * a) * Mathf.Clamp01(time * 3));
                p.BeginPath();
                p.Arc(new Vector2(x, y), radius, 0, 360);
                p.Fill();
            }
        }
    }
}
