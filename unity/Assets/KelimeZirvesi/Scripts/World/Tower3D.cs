// A single continuous ascent alongside the word shelves. The camera looks along +z.
using System.Collections.Generic;
using UnityEngine;

namespace KelimeZirvesi.World
{
    public enum TileState { Empty, Hint, Found }

    public class Tower3D : MonoBehaviour
    {
        /// Vertical distance between word ledges.
        public const float RungGap = 2.19f, FirstRung = 2.22f;   // first ledge clears the climber's head
        // The rails run in front of the shelves, leaving a clear lane beside every word.
        public const float LadderX = -2.12f, LadderZ = -0.60f, ClimbZ = -0.83f;
        const float ShelfCenter = 0.18f, ShelfWidth = 6.14f, WordCenter = 0.77f;
        const float Top = 0.13f;

        [Header("Materials")]
        public Material rock;
        public Material snow;
        public Material ice;
        public Material wood;
        public Material tile;
        public Material flagCloth;
        public Material metal;
        [Header("Props")]
        public Font font;
        public GameObject chestPrefab;
        public GameObject[] ledgeDecor;

        static readonly Color Ink = new Color(0.045f, 0.095f, 0.19f);
        Material valley, beam, banner, letters, veil, skyVeil;
        Transform backdrop, lowerVeil, upperVeil;
        Mesh panel;

        void EnsureArtwork()
        {
            if (panel != null) return;
            var shader = Resources.Load<Shader>("Alpine/Alpine");
            Material Layer(float kind, string art = null)
            {
                var m = new Material(shader);
                m.SetFloat("_Kind", kind);
                if (art != null) m.mainTexture = Resources.Load<Texture2D>("Alpine/" + art);
                return m;
            }
            valley = Layer(0, "Valley");
            beam = Layer(1, "Beam");
            letters = Layer(2);
            panel = new Mesh { name = "Alpine panel" };
            panel.vertices = new[] { new Vector3(-.5f,-.5f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0),new Vector3(.5f,-.5f,0) };
            panel.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            panel.triangles = new[] { 0,1,2, 2,3,0 };
            panel.RecalculateBounds();
            backdrop = Panel(transform, valley, "Valley");
            // Restore the same valley behind the HUD and controls so old answers
            // disappear smoothly and the whole playable area stays unobscured.
            veil = new Material(valley) { renderQueue = 3100 };
            veil.SetFloat("_WriteDepth", 0);
            veil.SetFloat("_Veil", 1);
            lowerVeil = Panel(transform, veil, "Foreground pines");
            skyVeil = new Material(veil);
            upperVeil = Panel(transform, skyVeil, "High clouds");
        }

        Transform Panel(Transform parent, Material mat, string label)
        {
            var obj = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(parent, false);
            obj.GetComponent<MeshFilter>().sharedMesh = panel;
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return obj.transform;
        }

        public void ChooseLandscape(string id)
        {
            if (valley == null) return;
            var name = id == "cos_aurora" ? "Aurora" : id == "cos_cappadocia" ? "Kapadokya" : "Valley";
            var tex = Resources.Load<Texture2D>("Alpine/" + name);
            if (tex != null) valley.mainTexture = veil.mainTexture = skyVeil.mainTexture = tex;
        }

        public void FrameValley(Camera cam, float height, float top, float bottom)
        {
            if (backdrop == null) return;
            const float depth = 65;
            var center = cam.ViewportToWorldPoint(new Vector3(.5f,.5f,depth));
            float h = 2 * depth * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f);
            backdrop.SetPositionAndRotation(center, cam.transform.rotation);
            backdrop.localScale = new Vector3(h * cam.aspect * 1.005f, h * 1.005f, 1);
            float lift = Mathf.Clamp01(height / Mathf.Max(1, SummitY));
            valley.SetFloat("_Lift", lift);
            veil.SetFloat("_Lift", lift);
            skyVeil.SetFloat("_Lift", lift);
            veil.SetVector("_SafeZone", new Vector4(bottom, 1f-top, 0, bottom+.04f));
            skyVeil.SetVector("_SafeZone", new Vector4(bottom, 1f-top, 1-top-.04f, 1));
            void FrameStrip(Transform strip, float low, float high)
            {
                float z = Mathf.Max(cam.nearClipPlane + .2f, 1f);
                var pt = cam.ViewportToWorldPoint(new Vector3(.5f, (low + high) * .5f, z));
                strip.SetPositionAndRotation(pt, cam.transform.rotation);
                strip.localScale = new Vector3(h * z / depth * cam.aspect * 1.005f, h * z / depth * (high-low), 1);
            }
            FrameStrip(lowerVeil, 0, bottom+.04f);
            FrameStrip(upperVeil, 1-top-.04f, 1);
        }

        void OnDestroy()
        {
            Destroy(panel);
            Destroy(beam);
            Destroy(banner);
            Destroy(valley);
            Destroy(veil);
            Destroy(skyVeil);
            Destroy(letters);
            Destroy(flagMesh);
        }

        public static float RungY(int i) => i < 0 ? 0 : FirstRung + i * RungGap;
        /// Height of the walkable surface of a level (-1 = ground).
        public float StandY(int level) => level < 0 ? 0 : RungY(level) + Top;

        public float SummitY { get; private set; }
        public int Count => rungs.Count;

        class Tile { public Transform body; public Renderer rend; public TextMesh text; public TileState state; public float anim, spin, size; }
        class Rung { public Transform root; public List<Tile> tiles = new List<Tile>(); public float shake; public Vector3 basePos; }

        readonly List<Rung> rungs = new List<Rung>();
        Transform content, flag;
        float time;
        MaterialPropertyBlock mpb;

        /// Rebuild the tower for a level. `letter(i, p)` is the shown (upper-case) letter.
        public void Build(string[] words, System.Func<int, int, string> letter)
        {
            StopAllCoroutines();
            if (content != null) Destroy(content.gameObject);
            if (flagMesh != null) { Destroy(flagMesh); flagMesh = null; }
            content = new GameObject("Tower").transform;
            content.SetParent(transform, false);
            rungs.Clear();
            mpb ??= new MaterialPropertyBlock();
            EnsureArtwork();
            int n = words.Length;

            for (int i = 0; i < n; i++)
            {
                string w = words[i];
                float y = RungY(i);
                float gap = Mathf.Min(0.84f, 4.6f / w.Length);
                float size = gap * 0.935f;
                var rung = new Rung { root = Ledge(ShelfWidth, y, ShelfCenter, i) };
                rung.basePos = rung.root.localPosition;
                float tx0 = WordCenter - ShelfCenter - (w.Length - 1) * gap / 2;
                for (int p = 0; p < w.Length; p++)
                {
                    var t = MakeTile(rung.root, new Vector3(tx0 + p * gap, Top + size / 2 + 0.02f, -0.2f), size, letter(i, p));
                    rung.tiles.Add(t);
                    Paint(t);
                }
                rungs.Add(rung);
            }

            // Summit ledge with a flag and a treasure chest
            SummitY = RungY(n) + Top;
            Ledge(ShelfWidth, RungY(n), ShelfCenter, n);
            BuildFlag(new Vector3(1.8f, SummitY, 0.2f));
            if (chestPrefab != null)
            {
                var chest = Instantiate(chestPrefab, content);
                chest.transform.localPosition = new Vector3(-1.2f, SummitY, 0.1f);
                chest.transform.localRotation = Quaternion.Euler(0, 180, 0);
                chest.transform.localScale = Vector3.one * 0.7f;
            }

            Ladder(LadderX, -9f, SummitY + 0.42f);   // runs on down behind the pines
            // Tension cable behind the right-hand brass fasteners.
            float cableLength = SummitY - FirstRung;
            var cable = Box(content, wood, "Cable", new Vector3(2.82f, FirstRung + cableLength * .5f, .17f),
                new Vector3(.055f, cableLength, .055f));
            TintLadder(cable);

        }

        Transform Ledge(float width, float y, float cx, int i)
        {
            var g = new GameObject("Ledge " + i).transform;
            g.SetParent(content, false);
            g.localPosition = new Vector3(cx, y, 0);
            var shelf = Panel(g, beam, "Snowy timber");
            shelf.localPosition = new Vector3(0, Top - 0.17f, -0.32f);
            shelf.localScale = new Vector3(width, 0.52f, 1);
            return g;
        }

        void Ladder(float x, float y0, float y1)
        {
            var g = new GameObject("Ladder").transform;
            g.SetParent(content, false);
            g.localPosition = new Vector3(x, y0, LadderZ);
            float h = y1 - y0;
            foreach (float sx in new[] { -0.3f, 0.3f })
            {
                var rail = Box(g, wood, "Rail", new Vector3(sx, h / 2, 0), new Vector3(0.115f, h, 0.115f));
                TintLadder(rail);
                for (int i = 0; i <= Count; i++)
                {
                    var pin = Prim(PrimitiveType.Sphere, g, metal, "Brass rivet");
                    pin.localPosition = new Vector3(sx, StandY(i) - .18f, -.057f);
                    pin.localScale = new Vector3(.105f, .105f, .055f);
                    mpb.Clear();
                    mpb.SetColor("_BaseColor", new Color(1f, .65f, .12f));
                    pin.GetComponent<Renderer>().SetPropertyBlock(mpb);
                }
            }
            // Align the top rung of each span with the climber's feet at rest.
            for (int floor = 0; floor <= Count; floor++)
            {
                float low = StandY(floor - 1), high = StandY(floor);
                int steps = Mathf.RoundToInt((high - low) / 0.35f);
                for (int k = 1; k <= steps; k++)
                {
                    var r = Prim(PrimitiveType.Cylinder, g, wood, "Rung");
                    r.localRotation = Quaternion.Euler(0, 0, 90);
                    r.localPosition = new Vector3(0, Mathf.Lerp(low, high, k / (float)steps) - 0.04f, 0);
                    r.localScale = new Vector3(0.085f, 0.32f, 0.085f);
                    TintLadder(r);
                }
            }
        }

        void TintLadder(Transform part)
        {
            mpb.Clear();
            mpb.SetColor("_BaseColor", new Color(1.30f, 0.82f, 0.49f));
            part.GetComponent<Renderer>().SetPropertyBlock(mpb);
        }

        Tile MakeTile(Transform parent, Vector3 pos, float size, string ch)
        {
            var body = Panel(parent, letters, "Tile " + ch);
            body.localPosition = pos;
            body.localScale = new Vector3(size, size, 0.12f);
            var t = new Tile { body = body, rend = body.GetComponent<Renderer>(), size = size };
            if (font != null)
            {
                var go = new GameObject("Letter", typeof(MeshRenderer), typeof(TextMesh));
                go.transform.SetParent(content, false);   // unscaled; follows the tile in Update
                var tm = go.GetComponent<TextMesh>();
                tm.font = font;
                tm.fontSize = 128;
                tm.characterSize = size * 0.06f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.text = ch;
                tm.color = Ink;
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                go.SetActive(false);
                t.text = tm;
            }
            return t;
        }

        const int FlagCols = 12, FlagRows = 4;
        const float FlagW = 1.5f, FlagH = 0.95f;
        Mesh flagMesh;
        Vector3[] flagVerts;

        void BuildFlag(Vector3 at)
        {
            flag = new GameObject("Flag").transform;
            flag.SetParent(content, false);
            flag.localPosition = at;
            var pole = Prim(PrimitiveType.Cylinder, flag, metal, "Pole");
            pole.localPosition = new Vector3(0, .9f, 0);
            pole.localScale = new Vector3(0.09f, .9f, 0.09f);
            var knob = Prim(PrimitiveType.Sphere, flag, metal, "Knob");
            knob.localPosition = new Vector3(0, 1.85f, 0);
            knob.localScale = Vector3.one * 0.24f;
            var gold = new MaterialPropertyBlock();
            gold.SetColor("_BaseColor", new Color(1f, 0.78f, 0.2f));
            knob.GetComponent<Renderer>().SetPropertyBlock(gold);

            // a cloth grid, both faces, waved in Update
            var cloth = new GameObject("Cloth");
            cloth.transform.SetParent(flag, false);
            cloth.transform.localPosition = new Vector3(0.05f, 1.72f - FlagH, 0);
            int vx = FlagCols + 1, vy = FlagRows + 1, n = vx * vy;
            flagVerts = new Vector3[n * 2];
            var uv = new Vector2[n * 2];
            var tris = new List<int>();
            for (int j = 0; j < vy; j++)
                for (int i = 0; i < vx; i++)
                {
                    int k = j * vx + i;
                    flagVerts[k] = flagVerts[k + n] = new Vector3(i * FlagW / FlagCols, j * FlagH / FlagRows, 0);
                    uv[k] = uv[k + n] = new Vector2(i / (float)FlagCols, (j / (float)FlagRows - .36f) * 4);   // undoes the timber layer's crop
                    if (i == FlagCols || j == FlagRows) continue;
                    int a = k, b = k + 1, c = k + vx, d = k + vx + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d });                 // front (faces -z, the camera)
                    tris.AddRange(new[] { a + n, b + n, c + n, b + n, d + n, c + n });   // back
                }
            flagMesh = new Mesh { name = "FlagCloth" };
            flagMesh.MarkDynamic();
            flagMesh.vertices = flagVerts;
            flagMesh.uv = uv;
            flagMesh.SetTriangles(tris, 0);
            flagMesh.RecalculateNormals();
            flagMesh.RecalculateBounds();
            cloth.AddComponent<MeshFilter>().sharedMesh = flagMesh;
            var r = cloth.AddComponent<MeshRenderer>();
            // painted like the timber: the lit cloth came out black against the sky
            if (banner == null) banner = new Material(beam) { mainTexture = Resources.Load<Texture2D>("Tiles/flag") };
            r.sharedMaterial = banner;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void WaveFlag(float time)
        {
            if (flagMesh == null) return;
            int vx = FlagCols + 1, n = flagVerts.Length / 2;
            for (int k = 0; k < n; k++)
            {
                int i = k % vx;
                float u = i / (float)FlagCols;                  // 0 at the pole, 1 at the free edge
                var v = flagVerts[k];
                float j = (k / vx) / (float)FlagRows;
                v.z = Mathf.Sin(time * 4.2f - u * 5.5f + j * 0.8f) * 0.16f * u;
                v.y = j * FlagH - u * u * 0.08f;                // the free edge droops a little
                flagVerts[k] = flagVerts[k + n] = v;
            }
            flagMesh.vertices = flagVerts;
            flagMesh.RecalculateNormals();
        }

        /// Metres covered by one repeat of a tiling texture.
        const float TexMetres = 2.5f;
        static readonly Dictionary<Vector3, Mesh> boxes = new Dictionary<Vector3, Mesh>();

        /// A box whose UVs are in world units, so textures keep their scale on long thin pieces.
        Transform Box(Transform parent, Material m, string name, Vector3 pos, Vector3 size)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.GetComponent<MeshFilter>().sharedMesh = BoxMesh(size);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go.transform;
        }

        static Mesh BoxMesh(Vector3 size)
        {
            size = new Vector3(Mathf.Round(size.x * 100) / 100, Mathf.Round(size.y * 100) / 100, Mathf.Round(size.z * 100) / 100);
            if (boxes.TryGetValue(size, out var cached) && cached != null) return cached;
            var h = size / 2;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            void Face(Vector3 normal, Vector3 u, Vector3 w, float du, float dw)
            {
                // u, w: half-extent axes with u × w = normal (clockwise seen from outside); du, dw: UV lengths
                int b = v.Count;
                Vector3 c = Vector3.Scale(normal, h);
                v.Add(c - u - w); v.Add(c + u - w); v.Add(c + u + w); v.Add(c - u + w);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(du, 0)); uv.Add(new Vector2(du, dw)); uv.Add(new Vector2(0, dw));
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            float s = 1f / TexMetres;
            Face(Vector3.back, new Vector3(-h.x, 0, 0), new Vector3(0, h.y, 0), size.x * s, size.y * s);
            Face(Vector3.forward, new Vector3(h.x, 0, 0), new Vector3(0, h.y, 0), size.x * s, size.y * s);
            Face(Vector3.up, new Vector3(h.x, 0, 0), new Vector3(0, 0, -h.z), size.x * s, size.z * s);
            Face(Vector3.down, new Vector3(h.x, 0, 0), new Vector3(0, 0, h.z), size.x * s, size.z * s);
            Face(Vector3.left, new Vector3(0, 0, h.z), new Vector3(0, h.y, 0), size.z * s, size.y * s);
            Face(Vector3.right, new Vector3(0, 0, -h.z), new Vector3(0, h.y, 0), size.z * s, size.y * s);
            var mesh = new Mesh { name = "Box" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            boxes[size] = mesh;
            return mesh;
        }

        /// A Unity built-in shape without a collider. GameObject.CreatePrimitive is not used: it adds a
        /// collider, and player builds strip the collider classes the game never references.
        static Transform Prim(PrimitiveType type, Transform parent, Material m, string name)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = BuiltinMesh(type);
            go.transform.SetParent(parent, false);
            if (m != null) go.GetComponent<Renderer>().sharedMaterial = m;
            return go.transform;
        }

        static readonly Dictionary<PrimitiveType, Mesh> builtin = new Dictionary<PrimitiveType, Mesh>();

        static Mesh BuiltinMesh(PrimitiveType type)
        {
            if (builtin.TryGetValue(type, out var m) && m != null) return m;
            // The meshes CreatePrimitive uses. Sphere, Capsule, Cylinder and Plane live in "New-*.fbx";
            // the plain "Cylinder.fbx" / "Sphere.fbx" are older meshes at twice the size.
            m = type == PrimitiveType.Cube || type == PrimitiveType.Quad
                ? Resources.GetBuiltinResource<Mesh>(type + ".fbx")
                : Resources.GetBuiltinResource<Mesh>("New-" + type + ".fbx");
            builtin[type] = m;
            return m;
        }

        // ---------------- state ----------------

        public void SetActive(int i)
        {
            for (int row = 0; row < rungs.Count; row++)
                foreach (var t in rungs[row].tiles)
                {
                    if (t.state != TileState.Empty) continue;
                    t.rend.GetPropertyBlock(mpb);
                    mpb.SetFloat("_State", row == i ? 1 : 0);
                    t.rend.SetPropertyBlock(mpb);
                }
        }

        public void Reveal(int i, int p, TileState state)
        {
            if (i < 0 || i >= rungs.Count || p < 0 || p >= rungs[i].tiles.Count) return;
            var t = rungs[i].tiles[p];
            if (t.state == TileState.Found || t.state == state) return;
            t.state = state;
            t.anim = 1;
            t.spin = state == TileState.Found ? 1 : 0;
            Paint(t);
        }

        /// Fill a whole rung with a staggered pop.
        public void Solve(int i)
        {
            if (i < 0 || i >= rungs.Count) return;
            for (int p = 0; p < rungs[i].tiles.Count; p++) StartCoroutine(SolveLater(i, p, p * 0.07f));
        }

        System.Collections.IEnumerator SolveLater(int i, int p, float delay)
        {
            yield return new WaitForSeconds(delay);
            Reveal(i, p, TileState.Found);
        }

        public void Shake(int i)
        {
            if (i >= 0 && i < rungs.Count) rungs[i].shake = 1;
        }

        void Paint(Tile t)
        {
            mpb.Clear();
            mpb.SetFloat("_State", t.state == TileState.Found ? 3 : t.state == TileState.Hint ? 2 : 0);
            t.rend.SetPropertyBlock(mpb);
            if (t.text != null)
            {
                t.text.gameObject.SetActive(t.state != TileState.Empty);
                t.text.color = Ink;
            }
        }

        void Update()
        {
            if (content == null) return;
            float dt = Time.deltaTime;
            time += dt;
            for (int i = 0; i < rungs.Count; i++)
            {
                var r = rungs[i];
                r.shake = Mathf.Max(0, r.shake - dt * 2.5f);
                r.root.localPosition = r.basePos + Vector3.right * (Mathf.Sin(time * 50) * r.shake * 0.12f);
                foreach (var t in r.tiles)
                {
                    t.anim = Mathf.Max(0, t.anim - dt * 3);
                    float s = 1 + Mathf.Sin(t.anim * Mathf.PI) * 0.21f;
                    t.body.localRotation = Quaternion.Euler(0, t.spin * t.anim * 360f, 0);
                    t.body.localScale = new Vector3(t.size * s, t.size * s, 0.12f * s);
                    if (t.text != null && t.text.gameObject.activeSelf)
                    {
                        var tr = t.text.transform;
                        tr.position = t.body.TransformPoint(new Vector3(0, 0, -0.6f));
                        tr.rotation = t.body.rotation;
                        tr.localScale = Vector3.one * s;
                    }
                }
            }
            if (flag != null) WaveFlag(time);
        }
    }
}
