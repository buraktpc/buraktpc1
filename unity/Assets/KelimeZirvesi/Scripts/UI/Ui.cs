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
        public static readonly Color Ink = new Color(0.055f, 0.16f, 0.28f);
        public static readonly Color Purple = new Color(0.23f, 0.15f, 0.5f);
        public static readonly Color OutlineDark = new Color(0.025f, 0.10f, 0.20f, 0.88f);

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
            if (name == "card") return e.Surface(Hex(0xF0F8FF), 52, 12);
            if (name == "card_header") return e.Surface(Navy, 42, 9);
            if (name == "btn_green" || name == "btn_blue" || name == "btn_orange")
                return e.Enamel(name == "btn_green" ? AlpineUi.Finish.Pine : name == "btn_blue" ? AlpineUi.Finish.Glacier : AlpineUi.Finish.Honey, height);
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
            if (name == "round_blue" || name == "round_gold")
                return e.Surface(name == "round_blue" ? Blue : Hex(0xE88413), 46, 9);
            if (name == "badge") return e.Surface(Hex(0xEB2658), 36, 4);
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

        // The same silhouettes are used at HUD, shop and reward sizes.
        static Color32 Hex(uint rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        public static readonly Color Navy = Hex(0x102847);
        public static readonly Color Blue = Hex(0x1767B4);
        public static readonly Color Mint = Hex(0x008878);
        public static readonly Color Ice = Hex(0xDAF2FF);

        public static VisualElement Icon(string name, float size)
        {
            if (name != "coin" && name != "gem" && name != "heart" && name != "quest" && name != "trophy")
                return Icon(Tex(name), size, Color.white);
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.width = e.style.height = size;
            e.style.flexShrink = 0;
            e.generateVisualContent += ctx => DrawSymbol(ctx, name);
            return e;
        }

        static void DrawSymbol(MeshGenerationContext ctx, string name)
        {
            var r = ctx.visualElement.contentRect;
            float k = Mathf.Min(r.width, r.height) / 100f;
            if (k <= 0) return;
            var p = ctx.painter2D;
            Vector2 V(float x, float y) => r.center + new Vector2(x - 50, y - 50) * k;
            void Poly(uint c, params float[] xy)
            {
                p.fillColor = Hex(c);
                p.BeginPath(); p.MoveTo(V(xy[0], xy[1]));
                for (int i = 2; i < xy.Length; i += 2) p.LineTo(V(xy[i], xy[i+1]));
                p.ClosePath(); p.Fill();
            }
            void Disc(uint c, float x, float y, float radius)
            {
                p.fillColor = Hex(c); p.BeginPath(); p.Arc(V(x,y), radius*k, 0, 360); p.Fill();
            }
            void Shine(float x, float y, float s) =>
                Poly(0xFFFFFF,x,y-s,x+s*.24f,y-s*.2f,x+s*.82f,y,x+s*.24f,y+s*.2f,x,y+s,x-s*.24f,y+s*.2f,x-s*.82f,y,x-s*.24f,y-s*.2f);
            void Heart(uint c,float dy)
            {
                p.fillColor = Hex(c); p.BeginPath(); p.MoveTo(V(50,89+dy));
                p.BezierCurveTo(V(39,80+dy),V(4,57+dy),V(4,34+dy));
                p.BezierCurveTo(V(4,7+dy),V(36,1+dy),V(50,22+dy));
                p.BezierCurveTo(V(64,1+dy),V(96,7+dy),V(96,34+dy));
                p.BezierCurveTo(V(96,57+dy),V(61,80+dy),V(50,89+dy));p.ClosePath();p.Fill();
            }
            switch (name)
            {
                case "coin":
                    Disc(0xAD510F,50,53,46); Disc(0xFFB31B,50,49,46);
                    Disc(0xFFF18B,50,47,43); Disc(0xED8C0D,50,48,36);
                    Disc(0xFFC124,50,51,33);
                    Poly(0xDA750B,50,22,58,40,79,43,64,57,67,77,50,68,33,77,36,57,21,43,42,40);
                    Poly(0xFFF49D,50,19,58,37,79,40,64,54,67,73,50,64,33,73,36,54,21,40,42,37);
                    Poly(0xFFDB46,50,19,50,49,67,73,64,54,79,40,58,37);
                    Shine(20,20,16);break;
                case "gem":
                    Poly(0x075694,2,37,20,10,80,10,98,37,50,96);
                    Poly(0x83F5FF,3,34,21,8,79,8,97,34,50,89);
                    Poly(0x238CF4,3,34,97,34,50,89);
                    Poly(0x00D8FF,3,34,30,34,50,89);
                    Poly(0x58E6FF,30,34,70,34,50,89);
                    Poly(0x1266DA,70,34,97,34,50,89);
                    Poly(0xEDFFFF,30,34,50,8,70,34);
                    Poly(0x24BBF8,50,8,79,8,70,34);
                    Poly(0xFFFFFF,3,34,21,8,30,34);
                    Shine(72,31,16);break;
                case "heart":
                    Heart(0x9E1742,6);Heart(0xFC3459,0);
                    Poly(0xE32150,50,79,84,45,70,70,50,89,32,74);
                    Disc(0xFF8290,29,32,15); Disc(0xFFF0EA,25,29,8);
                    Shine(74,22,11);break;
                case "quest":
                    Poly(0x158DB4,16,15,84,15,84,94,16,94);
                    Poly(0xF7FEFF,12,12,82,12,82,88,12,88);
                    Poly(0xFFB632,30,6,65,6,65,22,30,22);
                    Disc(0xFFE378,47,10,10);Disc(0xAE671C,47,10,4);
                    for(int y=36;y<80;y+=18){
                        Poly(0x009C84,18,y,22,y-4,27,y+1,35,y-8,39,y-4,27,y+9);
                        Poly(0x275780,45,y-3,74,y-3,74,y+3,45,y+3);
                    }break;
                case "trophy":
                    Poly(0xFFB129,4,13,96,13,93,39,76,55,24,55,7,39);
                    Poly(0x143A61,13,21,87,21,84,35,73,45,27,45,16,35);
                    Poly(0xF08A12,25,12,75,12,74,47,60,63,56,77,78,82,78,93,22,93,22,82,44,77,40,63,26,47);
                    Poly(0xFFCC36,22,8,78,8,72,44,61,58,50,64,39,58,28,44);
                    Poly(0xFFF28F,21,7,79,7,79,16,21,16);
                    Poly(0xFFCC36,22,81,78,81,78,88,22,88);
                    Shine(48,34,17);break;
            }
        }

        public static T Surface<T>(this T e, Color tone, float radius, float depth = 6) where T : VisualElement
        {
            e.Radius(radius).Border(3, Color.Lerp(tone, Color.white, 0.43f));
            e.style.backgroundColor = tone;
            e.style.borderBottomColor = Color.Lerp(tone, Navy, 0.52f);
            e.style.borderBottomWidth = depth;
            return e;
        }

        /// Glossy round button ("round_blue", "round_gold") with a white icon and a caption underneath.
        public static VisualElement IconButton(Texture2D icon, string caption, string skin, Action onClick, float size = 150)
        {
            var col = new VisualElement();
            col.style.alignItems = Align.Center;
            var b = new VisualElement().Enamel(skin == "round_gold" ? AlpineUi.Finish.Honey : AlpineUi.Finish.Glacier, size, true);
            b.style.width = size; b.style.height = size;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.paddingBottom = size * 0.06f;   // the art's bottom lip
            var shade = Icon(icon, size * .55f, new Color(.04f,.18f,.34f,.52f));
            shade.style.position = Position.Absolute;
            shade.style.top = size * .24f;
            b.Add(shade);
            b.Add(Icon(icon, size * .55f, Color.white));
            b.AddManipulator(new Clickable(() => { Press(b); onClick?.Invoke(); }));
            col.Add(b);
            if (!string.IsNullOrEmpty(caption))
            {
                var t = Caption(caption);
                t.style.marginTop = 0;
                col.Add(t);
            }
            return col;
        }

        public static Label Caption(string title)
        {
            var label = Text(title, 31, Color.white, 2);
            label.Enamel(AlpineUi.Finish.Midnight, 50);
            label.style.paddingLeft = label.style.paddingRight = 16;
            label.style.height = 50;
            return label;
        }

        /// Glossy text button ("btn_green", "btn_orange", "btn_blue").
        public static VisualElement Button(string text, string skin, Action onClick, float width = 560, float height = 140)
        {
            var b = new VisualElement().Skin(skin, height);
            b.style.width = width; b.style.height = height;
            b.style.justifyContent = Justify.Center;
            b.style.paddingBottom = height * 0.055f;
            b.Add(Text(text, height * 0.36f, skin == "btn_orange" ? Navy : Color.white, skin == "btn_orange" ? 0 : 3));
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
