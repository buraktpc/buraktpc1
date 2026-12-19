// Stage 4: the word tower (port of src/three/ladder.ts). One floating rock ledge per word,
// stacked and staggered against a misty rock column, joined by short wooden ladders.
// Letter tiles sit along the front of each ledge. Coordinates: +x right, +y up, the camera
// looks along +z, so the ledge fronts face -z and the ladders stand behind them.
using System.Collections.Generic;
using UnityEngine;

namespace KelimeZirvesi.World
{
    public enum TileState { Empty, Hint, Found }

    public class Tower3D : MonoBehaviour
    {
        /// Vertical distance between word ledges.
        public const float RungGap = 1.75f, FirstRung = 2.15f;   // first ledge clears the climber's head
        /// z of the walkway behind the letter tiles, of the ladders and of a climber on a ladder.
        public const float StandZ = 0.12f, LadderZ = 0.72f, ClimbZ = 0.5f;
        const float Top = 0.13f, Depth = 0.9f;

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

        static readonly Color Ink = new Color(0.27f, 0.15f, 0.06f);
        static readonly Color ColumnTint = new Color(0.78f, 0.86f, 1.05f);
        // Word Tiles faces (Resources/Tiles): blue glass = still empty, white = hinted, gold = found.
        static Texture2D emptyFace, hintFace, foundFace;

        public static float RungY(int i) => i < 0 ? 0 : FirstRung + i * RungGap;
        /// Height of the walkable surface of a level (-1 = ground).
        public float StandY(int level) => level < 0 ? 0 : RungY(level) + Top;

        public float SummitY { get; private set; }
        /// LadderX[k] leads from level k-1 (or the ground) up to level k; k = words.Length is the summit.
        public readonly List<float> LadderX = new List<float>();
        public int Count => rungs.Count;

        class Tile { public Transform body; public Renderer rend; public TextMesh text; public TileState state; public float anim, spin, size; public Color glow; }
        class Rung { public Transform root; public List<Tile> tiles = new List<Tile>(); public float shake; public Vector3 basePos; }

        readonly List<Rung> rungs = new List<Rung>();
        Transform content, flag;
        int active = -1;
        float time;
        MaterialPropertyBlock mpb;
        static Mesh cone;

        /// Rebuild the tower for a level. `letter(i, p)` is the shown (upper-case) letter.
        public void Build(string[] words, System.Func<int, int, string> letter)
        {
            if (content != null) Destroy(content.gameObject);
            if (flagMesh != null) { Destroy(flagMesh); flagMesh = null; }
            content = new GameObject("Tower").transform;
            content.SetParent(transform, false);
            rungs.Clear();
            LadderX.Clear();
            mpb ??= new MaterialPropertyBlock();
            if (emptyFace == null)
            {
                emptyFace = Resources.Load<Texture2D>("Tiles/tile_glass");
                hintFace = Resources.Load<Texture2D>("Tiles/tile_white");
                foundFace = Resources.Load<Texture2D>("Tiles/tile_gold");
            }
            int n = words.Length;

            var spans = new List<Vector2> { new Vector2(-4.5f, 4.5f) };  // ground
            for (int i = 0; i < n; i++)
            {
                string w = words[i];
                float y = RungY(i);
                float gap = Mathf.Min(0.78f, 4.6f / w.Length);
                float size = gap * 0.9f;
                float width = Mathf.Min(7f, w.Length * gap + 2.1f);
                float cx = (i % 2 == 1 ? 0.3f : -0.3f) + 0.2f;
                spans.Add(new Vector2(cx - width / 2, cx + width / 2));
                var rung = new Rung { root = Ledge(width, y, cx, i) };
                rung.basePos = rung.root.localPosition;
                float tx0 = -((w.Length - 1) * gap) / 2;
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
            spans.Add(new Vector2(-2.6f, 2.6f));
            Ledge(5.2f, RungY(n), 0, n);
            BuildFlag(new Vector3(1.8f, SummitY, 0.2f));
            if (chestPrefab != null)
            {
                var chest = Instantiate(chestPrefab, content);
                chest.transform.localPosition = new Vector3(-1.2f, SummitY, 0.1f);
                chest.transform.localRotation = Quaternion.Euler(0, 180, 0);
                chest.transform.localScale = Vector3.one * 0.7f;
            }

            // Ladders alternate sides and stand where two neighbouring ledges overlap.
            for (int k = 0; k <= n; k++)
            {
                Vector2 a = spans[k], b = spans[k + 1];
                float lo = Mathf.Max(a.x, b.x), hi = Mathf.Min(a.y, b.y);
                float x = k % 2 == 0 ? lo + 0.55f : hi - 0.55f;
                LadderX.Add(x);
                Ladder(x, k == 0 ? 0 : RungY(k - 1) + Top, RungY(k) + Top + 0.75f);
            }

            // The misty rock column the ledges cling to
            float h = SummitY + 6f;
            var column = Prim(PrimitiveType.Cylinder, content, rock, "Column");
            column.localPosition = new Vector3(0.2f, h / 2 - 2f, 3.9f);
            column.localScale = new Vector3(6.2f, h / 2, 6.2f);
            // the cylinder's UVs wrap once around and once up: tile the rock by its real size
            var block = new MaterialPropertyBlock();
            block.SetVector("_BaseMap_ST", new Vector4(6.2f * Mathf.PI / TexMetres, h / TexMetres, 0, 0));
            // the warm sunset light turns grey rock brown: pull it back to a cool stone
            block.SetColor("_BaseColor", ColumnTint);
            column.GetComponent<Renderer>().SetPropertyBlock(block);
            var cap = Prim(PrimitiveType.Sphere, content, snow, "ColumnCap");
            cap.localPosition = new Vector3(0.2f, h - 2f, 3.9f);
            cap.localScale = new Vector3(6.4f, 1.4f, 6.4f);
            active = -1;
        }

        // ---------------- pieces ----------------

        Transform Ledge(float width, float y, float cx, int i)
        {
            var g = new GameObject("Ledge " + i).transform;
            g.SetParent(content, false);
            g.localPosition = new Vector3(cx, y, 0);
            Box(g, rock, "Rock", new Vector3(0, -0.12f, 0), new Vector3(width, 0.42f, Depth));
            Box(g, snow, "Snow", new Vector3(0, Top - 0.07f, 0), new Vector3(width + 0.12f, 0.14f, Depth + 0.1f));
            // icicles under the front edge
            int count = Mathf.FloorToInt(width * 2.2f);
            for (int k = 0; k < count; k++)
            {
                float len = 0.3f * (0.4f + ((k * 7919 + i * 131) % 100) / 100f);
                var d = new GameObject("Icicle", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                d.SetParent(g, false);
                d.GetComponent<MeshFilter>().sharedMesh = Cone();
                d.GetComponent<MeshRenderer>().sharedMaterial = ice;
                d.localPosition = new Vector3(-width / 2 + 0.25f + (k + 0.5f) * ((width - 0.5f) / count), -0.33f, -Depth / 2 + 0.1f);
                d.localScale = new Vector3(0.1f + len * 0.2f, len, 0.1f + len * 0.2f);
            }
            // a little decoration at the end without a ladder
            if (ledgeDecor != null && ledgeDecor.Length > 0 && i % 2 == 0)
            {
                var prefab = ledgeDecor[i % ledgeDecor.Length];
                if (prefab != null)
                {
                    float end = i % 2 == 0 ? 1 : -1;
                    var deco = Instantiate(prefab, g);
                    deco.transform.localPosition = new Vector3(end * (width / 2 - 0.4f), Top, 0.2f);
                    deco.transform.localRotation = Quaternion.Euler(0, i * 47, 0);
                    deco.transform.localScale = Vector3.one * 0.6f;
                }
            }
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
                Box(g, wood, "Rail", new Vector3(sx, h / 2, 0), new Vector3(0.09f, h, 0.09f));
            }
            int n = Mathf.Max(2, Mathf.FloorToInt(h / 0.34f));
            for (int k = 1; k < n; k++)
            {
                var r = Prim(PrimitiveType.Cylinder, g, wood, "Rung");
                r.localRotation = Quaternion.Euler(0, 0, 90);
                r.localPosition = new Vector3(0, k * h / n, 0);
                r.localScale = new Vector3(0.07f, 0.31f, 0.07f);
            }
        }

        Tile MakeTile(Transform parent, Vector3 pos, float size, string ch)
        {
            var body = Prim(PrimitiveType.Cube, parent, tile, "Tile " + ch);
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
            pole.localPosition = new Vector3(0, 1.5f, 0);
            pole.localScale = new Vector3(0.09f, 1.5f, 0.09f);
            var knob = Prim(PrimitiveType.Sphere, flag, metal, "Knob");
            knob.localPosition = new Vector3(0, 3.05f, 0);
            knob.localScale = Vector3.one * 0.24f;
            var gold = new MaterialPropertyBlock();
            gold.SetColor("_BaseColor", new Color(1f, 0.78f, 0.2f));
            knob.GetComponent<Renderer>().SetPropertyBlock(gold);

            // a cloth grid, both faces, waved in Update
            var cloth = new GameObject("Cloth");
            cloth.transform.SetParent(flag, false);
            cloth.transform.localPosition = new Vector3(0.05f, 2.92f - FlagH, 0);
            int vx = FlagCols + 1, vy = FlagRows + 1, n = vx * vy;
            flagVerts = new Vector3[n * 2];
            var uv = new Vector2[n * 2];
            var tris = new List<int>();
            for (int j = 0; j < vy; j++)
                for (int i = 0; i < vx; i++)
                {
                    int k = j * vx + i;
                    flagVerts[k] = flagVerts[k + n] = new Vector3(i * FlagW / FlagCols, j * FlagH / FlagRows, 0);
                    uv[k] = uv[k + n] = new Vector2(i / (float)FlagCols, j / (float)FlagRows);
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
            r.sharedMaterial = flagCloth;
            var tex = Resources.Load<Texture2D>("Tiles/flag");
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", Color.white);
            if (tex != null) mpb.SetTexture("_BaseMap", tex);
            mpb.SetVector("_BaseMap_ST", new Vector4(1, 1, 0, 0));
            r.SetPropertyBlock(mpb);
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

        /// A unit cone pointing down (tip at y = -1, base at y = 0).
        static Mesh Cone()
        {
            if (cone != null) return cone;
            const int seg = 6;
            var v = new List<Vector3>();
            var tris = new List<int>();
            for (int k = 0; k < seg; k++)
            {
                float a0 = k * Mathf.PI * 2 / seg, a1 = (k + 1) * Mathf.PI * 2 / seg;
                int b = v.Count;
                v.Add(new Vector3(Mathf.Cos(a0) * 0.5f, 0, Mathf.Sin(a0) * 0.5f));
                v.Add(new Vector3(Mathf.Cos(a1) * 0.5f, 0, Mathf.Sin(a1) * 0.5f));
                v.Add(new Vector3(0, -1, 0));
                tris.AddRange(new[] { b, b + 1, b + 2 });
            }
            cone = new Mesh { name = "Icicle" };
            cone.SetVertices(v);
            cone.SetTriangles(tris, 0);
            cone.RecalculateNormals();
            cone.RecalculateBounds();
            return cone;
        }

        // ---------------- state ----------------

        public void SetActive(int i) => active = i;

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
            var face = t.state == TileState.Found ? foundFace : t.state == TileState.Hint ? hintFace : emptyFace;
            t.rend.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", Color.white);
            if (face != null) mpb.SetTexture("_BaseMap", face);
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
                float pulse = i == active ? 0.5f + 0.5f * Mathf.Sin(time * 4) : 0;
                foreach (var t in r.tiles)
                {
                    t.anim = Mathf.Max(0, t.anim - dt * 3);
                    float s = 1 + Mathf.Sin(t.anim * Mathf.PI) * 0.35f;
                    t.body.localRotation = Quaternion.Euler(0, t.spin * t.anim * 360f, 0);
                    t.body.localScale = new Vector3(t.size * s, t.size * s, 0.12f * s);
                    // empty tiles of the active rung breathe; revealed ones glow briefly when they pop
                    Color glow = t.state == TileState.Empty ? Color.white * (pulse * 0.25f) : new Color(1f, 0.68f, 0f) * (t.anim * 0.8f);
                    if (glow != t.glow)
                    {
                        t.glow = glow;
                        t.rend.GetPropertyBlock(mpb);
                        mpb.SetColor("_EmissionColor", glow);
                        t.rend.SetPropertyBlock(mpb);
                    }
                    if (t.text != null && t.text.gameObject.activeSelf)
                    {
                        var tr = t.text.transform;
                        tr.position = t.body.TransformPoint(new Vector3(0, -0.04f, -0.6f));
                        tr.rotation = t.body.rotation;
                        tr.localScale = Vector3.one * s;
                    }
                }
            }
            if (flag != null) WaveFlag(time);
        }
    }
}
