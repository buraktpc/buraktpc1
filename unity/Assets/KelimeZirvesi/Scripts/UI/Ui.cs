// Small UI Toolkit helpers shared by the screens.
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.UI
{
    public static class Ui
    {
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

        public static Label Text(string text, float size, Color color, bool bold = true)
        {
            var l = new Label(text);
            l.style.fontSize = size;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            l.pickingMode = PickingMode.Ignore;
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

        /// Round button with an icon and an optional caption underneath.
        public static VisualElement IconButton(Texture2D icon, string caption, Color bg, Action onClick, float size = 150)
        {
            var col = new VisualElement();
            col.style.alignItems = Align.Center;
            var b = new VisualElement().Radius(size / 2).Border(5, new Color(1, 1, 1, 0.9f));
            b.style.width = b.style.height = size;
            b.style.backgroundColor = bg;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.Add(Icon(icon, size * 0.58f, Color.white));
            b.AddManipulator(new Clickable(() => { Press(b); onClick(); }));
            col.Add(b);
            if (!string.IsNullOrEmpty(caption))
            {
                var t = Text(caption, 34, Color.white);
                t.style.marginTop = 6;
                col.Add(t);
            }
            return col;
        }

        /// Rounded text button.
        public static VisualElement Button(string text, Color bg, Action onClick, float width = 560, float height = 140)
        {
            var b = new VisualElement().Radius(height / 2).Border(6, new Color(1, 1, 1, 0.85f));
            b.style.width = width; b.style.height = height;
            b.style.backgroundColor = bg;
            b.style.justifyContent = Justify.Center;
            b.Add(Text(text, height * 0.36f, Color.white));
            b.AddManipulator(new Clickable(() => { Press(b); onClick(); }));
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
    }
}
