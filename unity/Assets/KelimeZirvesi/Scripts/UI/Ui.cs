// Small UI Toolkit helpers shared by the screens. Skinned pieces use the generated art in
// Resources/UI (glossy pills, buttons, tokens, card): 9-sliced so they stretch sideways cleanly.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.UI
{
    public static class Ui
    {
        public static readonly Color Ink = new Color(0.27f, 0.15f, 0.06f);
        public static readonly Color Purple = new Color(0.23f, 0.15f, 0.5f);
        public static readonly Color OutlineDark = new Color(0.12f, 0.07f, 0.25f, 0.9f);

        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        /// A texture from Resources/UI (cached).
        public static Texture2D Tex(string name)
        {
            if (!cache.TryGetValue(name, out var t) || t == null) cache[name] = t = Resources.Load<Texture2D>("UI/" + name);
            return t;
        }

        /// Background art, 9-sliced. `height` is the height the element will be drawn at; the slice
        /// borders scale with it so corners keep the art's proportions.
        public static T Skin<T>(this T e, string name, float height, int side = 64) where T : VisualElement
        {
            var t = Tex(name);
            if (t == null) return e;
            e.style.backgroundImage = new StyleBackground(t);
            int top = t.height / 2;
            e.style.unitySliceTop = top;
            e.style.unitySliceBottom = t.height - top;
            e.style.unitySliceLeft = e.style.unitySliceRight = Mathf.Min(side, t.width / 2 - 1);
            e.style.unitySliceScale = height / t.height;
            return e;
        }

        /// Background art stretched to the element (round tokens, icons).
        public static T Image<T>(this T e, string name) where T : VisualElement
        {
            var t = Tex(name);
            e.style.backgroundImage = t != null ? new StyleBackground(t) : new StyleBackground(StyleKeyword.None);
            return e;
        }

        public static T Radius<T>(this T e, float r) where T : VisualElement
        {
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
            return e;
        }

        public static T Pad<T>(this T e, float p) where T : VisualElement
        {
            e.style.paddingLeft = e.style.paddingRight = e.style.paddingTop = e.style.paddingBottom = p;
            return e;
        }

        public static T Border<T>(this T e, float w, Color c) where T : VisualElement
        {
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = w;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
            return e;
        }

        /// Game text (the font is already ExtraBold), optionally outlined with a hard drop shadow.
        public static Label Text(string text, float size, Color color, float outline = 0, Color? outlineColor = null)
        {
            var l = new Label(text);
            l.style.fontSize = size;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = FontStyle.Normal;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            l.pickingMode = PickingMode.Ignore;
            if (outline > 0) l.Outline(outline, outlineColor ?? OutlineDark, size * 0.06f);
            return l;
        }

        public static Label Outline(this Label l, float width, Color color, float shadow)
        {
            l.style.unityTextOutlineWidth = width;
            l.style.unityTextOutlineColor = color;
            l.style.textShadow = new TextShadow { offset = new Vector2(0, shadow), blurRadius = 0, color = new Color(color.r, color.g, color.b, color.a * 0.8f) };
            return l;
        }

        public static VisualElement Icon(Texture2D tex, float size, Color tint)
        {
            var i = new VisualElement();
            i.style.width = i.style.height = size;
            if (tex != null) i.style.backgroundImage = new StyleBackground(tex);
            i.style.unityBackgroundImageTintColor = tint;
            i.pickingMode = PickingMode.Ignore;
            return i;
        }

        public static VisualElement Icon(string name, float size) => Icon(Tex(name), size, Color.white);

        /// Glossy round button ("round_blue", "round_gold") with a white icon and a caption underneath.
        public static VisualElement IconButton(Texture2D icon, string caption, string skin, Action onClick, float size = 150)
        {
            var col = new VisualElement();
            col.style.alignItems = Align.Center;
            var b = new VisualElement().Image(skin);
            b.style.width = size; b.style.height = size * 1.03f;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.paddingBottom = size * 0.1f;   // the art's bottom lip
            b.Add(Icon(icon, size * 0.5f, Color.white));
            b.AddManipulator(new Clickable(() => { Press(b); onClick?.Invoke(); }));
            col.Add(b);
            if (!string.IsNullOrEmpty(caption))
            {
                var t = Text(caption, 34, Color.white, 4);
                t.style.marginTop = 2;
                col.Add(t);
            }
            return col;
        }

        /// Glossy text button ("btn_green", "btn_orange", "btn_blue").
        public static VisualElement Button(string text, string skin, Action onClick, float width = 560, float height = 140)
        {
            var b = new VisualElement().Skin(skin, height);
            b.style.width = width; b.style.height = height;
            b.style.justifyContent = Justify.Center;
            b.style.paddingBottom = height * 0.14f;
            b.Add(Text(text, height * 0.36f, Color.white, 5));
            b.AddManipulator(new Clickable(() => { Press(b); onClick?.Invoke(); }));
            return b;
        }

        /// A little squash so taps feel physical.
        public static void Press(VisualElement e)
        {
            float start = Time.realtimeSinceStartup;
            IVisualElementScheduledItem job = null;
            job = e.schedule.Execute(() =>
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / 0.16f);
                float s = 1f - 0.1f * Mathf.Sin(t * Mathf.PI);
                e.style.scale = new Scale(new Vector3(s, s, 1));
                if (t >= 1) job.Pause();
            }).Every(16);
        }

        /// Overshooting grow-in, for toasts, cards and rewards.
        public static void PopIn(VisualElement e, float duration = 0.35f)
        {
            float start = Time.realtimeSinceStartup;
            IVisualElementScheduledItem job = null;
            job = e.schedule.Execute(() =>
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / duration);
                float u = t - 1;
                float s = 1 + 2.70158f * u * u * u + 1.70158f * u * u;   // easeOutBack
                e.style.scale = new Scale(new Vector3(s, s, 1));
                e.style.opacity = Mathf.Clamp01(t * 3);
                if (t >= 1) job.Pause();
            }).Every(16);
        }
    }
}
