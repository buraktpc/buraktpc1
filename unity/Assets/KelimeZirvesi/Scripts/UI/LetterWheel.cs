// Letter wheel for UI Toolkit. The logic lives in Core/WheelInput; this element only
// draws it and turns pointer events (touch and mouse) into wheel input.
using System;
using System.Collections.Generic;
using KelimeZirvesi.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.UI
{
    public class LetterWheel : VisualElement
    {
        public static readonly Color Cream = new Color(1f, 0.97f, 0.9f);
        public static readonly Color Ink = new Color(0.045f, 0.135f, 0.245f);
        public static readonly Color Accent = new Color(1f, 0.8f, 0.28f);
        public static readonly Color Hint = new Color(1f, 0.83f, 0.25f);

        /// Fired with the raw word (wheel letters joined) when a drag ends or the centre is tapped.
        public event Action<string> WordSubmitted;
        /// Fired after every change of the selection: (current word, letter count, true if a letter was added).
        public event Action<string, int, bool> SelectionChanged;

        public WheelInput Input { get; private set; }
        public Lang Lang { get; private set; }

        readonly VisualElement disc, lineLayer, centre, centreIcon;
        readonly List<VisualElement> tiles = new List<VisualElement>();
        readonly List<Label> labels = new List<Label>();
        readonly List<VisualElement> bars = new List<VisualElement>();
        readonly VisualElement trail;
        float ring, tile;
        Vector2 mid, pointer;
        int pointerId = -1, hintSlot = -1;
        IVisualElementScheduledItem shakeJob;

        public LetterWheel()
        {
            style.flexGrow = 1;
            pickingMode = PickingMode.Position;

            disc = Abs(new VisualElement());
            disc.style.backgroundColor = new Color(0.04f, 0.145f, 0.25f, 0.93f);
            disc.style.borderLeftWidth = disc.style.borderRightWidth = disc.style.borderTopWidth = disc.style.borderBottomWidth = 7;
            SetBorderColor(disc, new Color(1f, 0.77f, 0.32f));
            disc.generateVisualContent += Compass;
            Add(disc);

            lineLayer = Abs(new VisualElement());
            lineLayer.style.left = lineLayer.style.top = 0;
            lineLayer.style.right = lineLayer.style.bottom = 0;
            Add(lineLayer);
            trail = Bar();
            trail.style.opacity = 0.75f;
            lineLayer.Add(trail);

            centre = Abs(new VisualElement()).Enamel(AlpineUi.Finish.Pine, 100, true);
            centre.style.display = DisplayStyle.None;
            centreIcon = Abs(new VisualElement());
            centreIcon.style.left = Length.Percent(22); centreIcon.style.top = Length.Percent(22);
            centreIcon.style.width = Length.Percent(56); centreIcon.style.height = Length.Percent(56);
            centre.Add(centreIcon);
            Add(centre);

            RegisterCallback<GeometryChangedEvent>(_ => Relayout());
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCaptureOutEvent>(_ => Cancel());
        }

        /// Icon shown in the centre button while letters are being tapped in.
        /// Cosmetic wheel theme: tints the disc and the centre button (white = the original look).
        public void SetTheme(Color disc, Color centreTint)
        {
            this.disc.style.backgroundColor = Color.Lerp(new Color(0.04f, 0.145f, 0.25f), disc, disc == Color.white ? 0 : 0.26f);
            SetBorderColor(this.disc, disc == Color.white ? new Color(1f, 0.77f, 0.32f) : disc);
            centre.style.unityBackgroundImageTintColor = centreTint;
        }

        public Texture2D SubmitIcon { set => centreIcon.style.backgroundImage = new StyleBackground(value); }

        public void SetLetters(string[] letters, Lang lang)
        {
            Lang = lang;
            Input = new WheelInput(letters);
            hintSlot = -1;
            foreach (var t in tiles) t.RemoveFromHierarchy();
            tiles.Clear(); labels.Clear();
            for (int i = 0; i < letters.Length; i++)
            {
                var t = Abs(new VisualElement());
                t.pickingMode = PickingMode.Ignore;
                var l = new Label();
                l.pickingMode = PickingMode.Ignore;
                l.style.flexGrow = 1;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.style.unityFontStyleAndWeight = FontStyle.Normal;
                l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
                l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
                t.Add(l);
                Add(t);
                tiles.Add(t); labels.Add(l);
            }
            RefreshLetters();
            Relayout();
        }

        public void Shuffle(System.Random rng)
        {
            if (Input == null) return;
            int hintOriginal = hintSlot >= 0 ? Input.Order[hintSlot] : -1;
            Input.Shuffle(rng);
            hintSlot = hintOriginal >= 0 ? Input.SlotOfOriginal(hintOriginal) : -1;
            RefreshLetters();
            Refresh();
            foreach (var t in tiles) Pop(t, 0.7f);
        }

        /// Marks a letter (index in the level's original letters) for a hint; -1 clears it.
        public void HighlightOriginal(int original)
        {
            hintSlot = Input != null && original >= 0 ? Input.SlotOfOriginal(original) : -1;
            Refresh();
            if (hintSlot >= 0) Pop(tiles[hintSlot], 1.25f);
        }

        public void ClearSelection() { Input?.Clear(); pointerId = -1; Refresh(); }

        /// Short horizontal shake, used for a wrong word.
        public void Shake()
        {
            shakeJob?.Pause();
            float start = Time.realtimeSinceStartup;
            shakeJob = schedule.Execute(() =>
            {
                float t = (Time.realtimeSinceStartup - start) / 0.35f;
                float x = t >= 1 ? 0 : Mathf.Sin(t * Mathf.PI * 6) * 18f * (1 - t);
                disc.style.translate = new Translate(x, 0, 0);
                foreach (var tl in tiles) tl.style.translate = new Translate(x, 0, 0);
                if (t >= 1) shakeJob.Pause();
            }).Every(16);
        }

        /// Quick grow-and-settle of the whole wheel, used for a correct word.
        public void Celebrate() { foreach (var t in tiles) Pop(t, 1.18f); }

        // ---------------- input ----------------

        Vector2 Local(Vector3 panelPos) => this.WorldToLocal(new Vector2(panelPos.x, panelPos.y));
        int Hit(Vector2 p) => Input == null ? -1 : WheelInput.HitTest(p.x - mid.x, p.y - mid.y, Input.Count, ring, tile * 0.5f);
        bool InCentre(Vector2 p) => (p - mid).magnitude < ring - tile * 0.55f;

        void OnDown(PointerDownEvent e)
        {
            if (Input == null || pointerId != -1 || e.button > 0) return;
            pointer = Local(e.position);
            int slot = Hit(pointer);
            if (slot < 0)
            {
                if (Input.Tapping && InCentre(pointer)) Submit(Input.SubmitTap());
                return;
            }
            pointerId = e.pointerId;
            this.CapturePointer(pointerId);
            Notify(Input.Press(slot));
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (e.pointerId != pointerId || Input == null) return;
            pointer = Local(e.position);
            var change = Input.Move(Hit(pointer));
            if (change != WheelChange.None) Notify(change); else RefreshLines();
        }

        void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != pointerId) return;
            this.ReleasePointer(pointerId);
            pointerId = -1;
            string word = Input.Release();
            Refresh();
            if (!string.IsNullOrEmpty(word)) Submit(word);
        }

        void Cancel()
        {
            if (pointerId == -1) return;
            pointerId = -1;
            Input?.Clear();
            Refresh();
            SelectionChanged?.Invoke("", 0, false);
        }

        void Submit(string word)
        {
            Refresh();
            WordSubmitted?.Invoke(word);
        }

        void Notify(WheelChange change)
        {
            Refresh();
            if (change == WheelChange.Added) Pop(tiles[Input.Path[Input.Path.Count - 1]], 1.15f);
            SelectionChanged?.Invoke(Input.Word, Input.Path.Count, change == WheelChange.Added);
        }

        // ---------------- drawing ----------------

        static void Compass(MeshGenerationContext context)
        {
            var rect = context.visualElement.contentRect;
            var p = context.painter2D;
            var m = rect.center;
            float r = rect.width * 0.5f;
            if (r <= 0) return;
            // A recessed blue dial with a brass compass rose under the letter tiles.
            for (int band = 0; band < 10; band++)
            {
                p.fillColor = new Color(.16f,.62f,.88f,.052f);
                p.BeginPath(); p.Arc(m,r*(.92f-.064f*band),0,360); p.Fill();
            }
            p.fillColor = new Color(.008f,.07f,.18f,.65f);
            p.BeginPath(); p.Arc(m,r*.305f,0,360); p.Fill();
            p.strokeColor = new Color(.54f,.9f,1f,.68f);
            p.lineWidth = 3;
            p.BeginPath(); p.Arc(m,r*.30f,0,360); p.Stroke();
            p.fillColor = new Color(1f,.84f,.39f,1);
            p.BeginPath(); p.Arc(m + new Vector2(.094f,-.142f)*r,r*.033f,0,360); p.Fill();
            p.lineWidth = 4;
            p.strokeColor = new Color(1f,.93f,.71f,.85f);
            p.BeginPath(); p.Arc(m, r - 8, 0, 360); p.Stroke();
            p.strokeColor = new Color(0.6f, 0.9f, 1f, 0.6f);
            p.lineWidth = 3;
            p.BeginPath();
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI / 24;
                var dir = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                p.MoveTo(m + dir * (r - 9));
                p.LineTo(m + dir * (r - (i % 4 == 0 ? 30 : 18)));
            }
            p.Stroke();
            // Mountain crest in the hub, covered by the submit button while spelling.
            p.strokeColor = new Color(1f, 0.82f, 0.48f, 0.9f);
            p.lineWidth = 7;
            p.BeginPath();
            p.MoveTo(m + new Vector2(-0.24f, 0.09f) * r);
            p.LineTo(m + new Vector2(-0.055f, -0.15f) * r);
            p.LineTo(m + new Vector2(0.13f, 0.09f) * r);
            p.MoveTo(m + new Vector2(0.05f, -0.012f) * r);
            p.LineTo(m + new Vector2(0.12f, -0.09f) * r);
            p.LineTo(m + new Vector2(0.25f, 0.09f) * r);
            p.Stroke();
        }

        void Relayout()
        {
            var r = contentRect;
            if (Input == null || float.IsNaN(r.width) || r.width <= 0 || r.height <= 0) return;
            float d = Mathf.Min(r.width, r.height);
            mid = new Vector2(r.width / 2, r.height / 2);
            WheelInput.Metrics(d, Input.Count, out ring, out tile);
            Place(disc, mid, d);
            float c = Mathf.Max(50, (ring - tile * 0.5f) * 1.36f);
            Place(centre, mid, c);
            for (int i = 0; i < tiles.Count; i++)
            {
                WheelInput.SlotPosition(i, Input.Count, ring, out float x, out float y);
                Place(tiles[i], mid + new Vector2(x, y), tile);
                tiles[i].style.paddingBottom = tile * .045f;
                labels[i].style.fontSize = tile * 0.63f;
            }
            Refresh();
        }

        void RefreshLetters()
        {
            for (int i = 0; i < labels.Count; i++) labels[i].text = TextUtil.Upper(Input.Letters[i], Lang);
        }

        void Refresh()
        {
            if (Input == null) return;
            for (int i = 0; i < tiles.Count; i++)
            {
                bool sel = Input.Selected(i);
                tiles[i].Enamel(sel || i == hintSlot ? AlpineUi.Finish.Honey : AlpineUi.Finish.Pearl, tile, true);
                labels[i].style.color = Ink;
            }
            centre.style.display = Input.Tapping ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshLines();
        }

        void RefreshLines()
        {
            var path = Input?.Path;
            int need = path == null ? 0 : Math.Max(0, path.Count - 1);
            while (bars.Count < need) { var b = Bar(); lineLayer.Add(b); bars.Add(b); }
            for (int i = 0; i < bars.Count; i++)
            {
                bars[i].style.display = i < need ? DisplayStyle.Flex : DisplayStyle.None;
                if (i < need) Stretch(bars[i], SlotCentre(path[i]), SlotCentre(path[i + 1]));
            }
            bool showTrail = pointerId != -1 && path != null && path.Count > 0;
            trail.style.display = showTrail ? DisplayStyle.Flex : DisplayStyle.None;
            if (showTrail) Stretch(trail, SlotCentre(path[path.Count - 1]), pointer);
        }

        Vector2 SlotCentre(int slot)
        {
            WheelInput.SlotPosition(slot, Input.Count, ring, out float x, out float y);
            return mid + new Vector2(x, y);
        }

        void Stretch(VisualElement bar, Vector2 a, Vector2 b)
        {
            float th = Mathf.Max(10, tile * 0.2f);
            Vector2 d = b - a;
            bar.style.left = a.x;
            bar.style.top = a.y - th / 2;
            bar.style.width = d.magnitude;
            bar.style.height = th;
            bar.style.borderTopLeftRadius = bar.style.borderTopRightRadius = bar.style.borderBottomLeftRadius = bar.style.borderBottomRightRadius = th / 2;
            bar.style.rotate = new Rotate(new Angle(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, AngleUnit.Degree));
        }

        VisualElement Bar()
        {
            var b = Abs(new VisualElement());
            b.pickingMode = PickingMode.Ignore;
            b.style.backgroundColor = Accent;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 3;
            SetBorderColor(b, new Color(1f, 0.95f, 0.85f, 0.9f));
            b.style.transformOrigin = new TransformOrigin(Length.Percent(0), Length.Percent(50), 0);
            return b;
        }

        void Pop(VisualElement e, float peak)
        {
            float start = Time.realtimeSinceStartup;
            IVisualElementScheduledItem job = null;
            job = e.schedule.Execute(() =>
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / 0.18f);
                float s = Mathf.Lerp(peak, 1f, t * t * (3 - 2 * t));
                e.style.scale = new Scale(new Vector3(s, s, 1));
                if (t >= 1) job.Pause();
            }).Every(16);
        }

        static VisualElement Abs(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        static void Place(VisualElement e, Vector2 centre, float size)
        {
            e.style.left = centre.x - size / 2;
            e.style.top = centre.y - size / 2;
            e.style.width = e.style.height = size;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = size / 2;
        }

        static void SetBorderColor(VisualElement e, Color c) =>
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
    }
}
