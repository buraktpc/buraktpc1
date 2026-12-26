using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.UI
{
    // Nine-slice enamel badges: one small shared texture per finish.
    public static class AlpineUi
    {
        public enum Finish { Midnight, Summit, Glacier, Honey, Pine, Pearl, Berry, Slate }
        static readonly Texture2D[] cache = new Texture2D[16];

        static Color C(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        public static T Enamel<T>(this T view, Finish finish, float height, bool round=false) where T : VisualElement
        {
            int key = (int)finish * 2 + (round ? 1 : 0);
            if (cache[key] == null) cache[key] = Bake(finish, round);
            var s = view.style;
            s.backgroundColor = Color.clear;
            s.backgroundImage = new StyleBackground(cache[key]);
            int edge = round ? 0 : 37;
            s.unitySliceTop = s.unitySliceBottom = s.unitySliceLeft = s.unitySliceRight = edge;
            s.unitySliceScale = height / 128f;
            return view;
        }

        static Texture2D Bake(Finish finish, bool round)
        {
            var (light, dark, edge, baseColor) = finish switch
            {
                Finish.Summit  => (0x27639c,0x102d5a,0xffce60,0x6e390e),
                Finish.Glacier => (0x37c7ff,0x1361c7,0x9ceeff,0x122f75),
                Finish.Pine    => (0x2de8bc,0x018477,0xafffe1,0x063c4a),
                Finish.Honey   => (0xffdc4c,0xf58b09,0xfff1a2,0x923913),
                Finish.Pearl   => (0xffffff,0xd6ebff,0xffffff,0x6585ac),
                Finish.Berry   => (0xff7483,0xda2151,0xffd4d8,0x7a1434),
                Finish.Slate   => (0x365276,0x233954,0x45678a,0x0f203d),
                _              => (0x205684,0x0a2044,0x6db5da,0x061633)
            };
            Color top=C(light), low=C(dark), rim=C(edge), foot=C(baseColor);
            bool deep = finish==Finish.Midnight || finish==Finish.Summit;
            float radius=round ? 60f : 32f;
            float lip=deep ? 6f : 10f;
            const int n=128;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                float u=x+.5f-64, v=y+.5f-64;
                float Dist(float dy)
                {
                    var q=new Vector2(Mathf.Abs(u)-(62-radius),Mathf.Abs(v-dy)-(62-radius));
                    return (Vector2.Max(q,Vector2.zero)).magnitude + Mathf.Min(Mathf.Max(q.x,q.y),0)-radius;
                }
                float d=Dist(0), inner=Dist(lip/2)+lip/2;
                float t=Mathf.Clamp01((y-lip)/(124-lip));
                var color=Color.Lerp(low,top,t);
                float shine=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.63f,.665f,t+.048f*u*u/4096));
                color=Color.Lerp(color,Color.white,(deep ? .065f:.14f)*shine);
                if(inner > -6) color=Color.Lerp(foot,rim,.43f+.55f*t);
                if(inner > -3 && t>.52f)color=Color.Lerp(rim,Color.white,.46f);
                if(inner > -1)color=foot;
                if(d > -2)color=C(0x081c37);
                color.a=Mathf.Clamp01(.5f-d);
                pixels[y*n+x]=color;
            }
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,true,false) {
                wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Trilinear,
                name="Alpine "+finish, hideFlags=HideFlags.HideAndDontSave
            };
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }
    }
}