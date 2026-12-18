// Stage 4 one-click setup: the climber prefab (Quaternius body + Ranger outfit re-skinned onto
// its skeleton, fur hat, goggles, red scarf, leather backpack), its Animator with a generated
// ladder-climb clip, the tower materials and the portrait game scene with sky, fog, snow,
// trees, the word tower and the follow camera.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KelimeZirvesi.Game;
using KelimeZirvesi.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace KelimeZirvesi.EditorTools
{
    public static class KZWorldSetup
    {
        const string Root = "Assets/KelimeZirvesi/";
        const string Art = Root + "Art/ThirdParty/";
        const string Gen = Root + "Generated/";
        const string GameScene = Root + "Scenes/Game.unity";
        const float ClimberScale = 0.86f;   // 1.8 m body; the ladder is built for a ~1.5 unit climber

        [MenuItem("Kelime Zirvesi/Kule Oyun Sahnesini Kur")]
        public static void BuildGameScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            KZSetup.ApplyPortraitSettings();
            Directory.CreateDirectory(Gen);

            var mats = BuildMaterials();
            var climberPrefab = BuildClimberPrefab(mats);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 40;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 250;

            SetupLighting(mats);

            var world = new GameObject("KZ World");
            var stage = world.AddComponent<WorldStage>();
            stage.cam = cam;

            var tower = new GameObject("Tower3D").AddComponent<Tower3D>();
            tower.transform.SetParent(world.transform, false);
            tower.rock = mats["Rock"];
            tower.snow = mats["Snow"];
            tower.ice = mats["Ice"];
            tower.wood = mats["Wood"];
            tower.tile = mats["Tile"];
            tower.flagCloth = mats["Flag"];
            tower.metal = mats["Metal"];
            tower.font = KZSetup.Load<Font>("Fonts/Baloo2-ExtraBold.ttf");
            tower.chestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "QuaterniusProps/Chest_Wood.fbx");
            tower.ledgeDecor = new[] { "Rock_1_A_Color1", "Bush_1_A_Color1", "Rock_3_B_Color1", "Grass_2_A_Color1" }
                .Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(Art + "KayKitForest/" + n + ".fbx")).Where(g => g != null).ToArray();
            stage.tower = tower;

            var climber = (GameObject)PrefabUtility.InstantiatePrefab(climberPrefab);
            climber.transform.SetParent(world.transform, false);
            stage.climber = climber.GetComponent<Climber>();

            BuildGround(world.transform, mats);

            var screen = KZSetup.CreateWheel("KZ Play Screen");
            screen.stage = stage;
            screen.climbClips = new[] { "foley_creak_1", "wood_small_hollow", "foley_footstep_gravel_1", "foley_footstep_gravel_3" }
                .Select(n => KZSetup.Load<AudioClip>("Audio/Sfx/" + n + ".ogg")).Where(c => c != null).ToArray();
            screen.fallClip = KZSetup.Load<AudioClip>("Audio/Sfx/fall_quick.ogg");
            screen.failClip = KZSetup.Load<AudioClip>("Audio/Sfx/vibraphone_defeated.ogg");
            screen.cheerClip = KZSetup.Load<AudioClip>("Audio/Sfx/applause.ogg");
            screen.ambientClip = KZSetup.Load<AudioClip>("Audio/Sfx/ambient_wind.ogg");

            Directory.CreateDirectory(Path.GetDirectoryName(GameScene));
            EditorSceneManager.SaveScene(scene, GameScene);
            KZSetup.AddToBuild(GameScene);
            KZLook.Apply();
            // the tower game is the main scene: first in the build list
            var list = EditorBuildSettings.scenes.ToList();
            int idx = list.FindIndex(s => s.path == GameScene);
            if (idx > 0) { var e = list[idx]; list.RemoveAt(idx); list.Insert(0, e); EditorBuildSettings.scenes = list.ToArray(); }
            Debug.Log("Kelime Zirvesi: " + GameScene + " oluşturuldu (3D kule, karakter, takip kamerası). Play'e bas; Game penceresinde 1080x1920 seç.");
        }

        // ---------------- materials ----------------

        static Dictionary<string, Material> BuildMaterials()
        {
            string tex = Art + "Textures/PolyHaven/";
            // The Poly Haven rock is warm brown and the snow a dull grey: make cool grey rock and
            // bright snow for the misty sunset look.
            string rockTex = Graded(tex + "rock_face_diffuse_1k.jpg", "Rock_Grey", 0.15f, new Color(0.86f, 0.9f, 1f), 1.25f);
            string snowTex = Graded(tex + "snow_02_diffuse_1k.jpg", "Snow_Bright", 0.5f, new Color(0.97f, 0.99f, 1f), 1.45f);
            var m = new Dictionary<string, Material>
            {
                ["Rock"] = Lit("Rock", Color.white, rockTex, tex + "rock_face_nor_gl_1k.jpg", Vector2.one, 0.12f),
                ["Snow"] = Lit("Snow", Color.white, snowTex, tex + "snow_02_nor_gl_1k.jpg", Vector2.one, 0.35f),
                ["Ground"] = Lit("Ground", Color.white, snowTex, tex + "snow_02_nor_gl_1k.jpg", new Vector2(30, 30), 0.3f),
                ["Wood"] = Lit("Wood", new Color(0.85f, 0.7f, 0.55f), tex + "brown_planks_04_diffuse_1k.jpg", tex + "brown_planks_04_nor_gl_1k.jpg", Vector2.one, 0.2f),
                ["Ice"] = Lit("Ice", new Color(0.78f, 0.92f, 1f), null, null, Vector2.one, 0.85f),
                ["Tile"] = Lit("Tile", Color.white, null, null, Vector2.one, 0.45f, emissive: true),
                ["Flag"] = Lit("Flag", new Color(0.9f, 0.22f, 0.27f), null, null, Vector2.one, 0.2f),
                ["Metal"] = Lit("Metal", new Color(0.85f, 0.85f, 0.85f), null, null, Vector2.one, 0.7f, metallic: 0.7f),
                ["Fur"] = Lit("Fur", new Color(0.42f, 0.27f, 0.16f), null, null, Vector2.one, 0.05f),
                ["FurLight"] = Lit("FurLight", new Color(0.93f, 0.88f, 0.8f), null, null, Vector2.one, 0.05f),
                ["Scarf"] = Lit("Scarf", new Color(0.82f, 0.12f, 0.13f), null, null, Vector2.one, 0.1f),
                ["Leather"] = Lit("Leather", new Color(0.45f, 0.27f, 0.13f), null, null, Vector2.one, 0.3f),
                ["LeatherDark"] = Lit("LeatherDark", new Color(0.28f, 0.17f, 0.09f), null, null, Vector2.one, 0.3f),
                ["Bedroll"] = Lit("Bedroll", new Color(0.24f, 0.43f, 0.44f), null, null, Vector2.one, 0.1f),
                ["Lens"] = Lit("Lens", new Color(0.35f, 0.62f, 0.75f), null, null, Vector2.one, 0.95f, metallic: 0.3f),
                ["Brass"] = Lit("Brass", new Color(0.78f, 0.6f, 0.3f), null, null, Vector2.one, 0.7f, metallic: 0.8f),
                ["Star"] = Lit("Star", new Color(1f, 0.82f, 0.25f), null, null, Vector2.one, 0.5f, emissive: true, emission: new Color(1f, 0.7f, 0.1f) * 0.6f),
            };
            // sunset sky (Poly Haven HDRI) as a panoramic skybox
            var sky = Mat("Sky", Shader.Find("Skybox/Panoramic"));
            sky.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture>(Art + "Skies/HDRI/qwantani_sunset_puresky_2k.hdr"));
            sky.SetFloat("_Exposure", 1.05f);
            m["Sky"] = sky;
            AssetDatabase.SaveAssets();
            return m;
        }

        /// A colour-graded copy of a texture: saturation scaled, tinted and brightened.
        static string Graded(string src, string name, float saturation, Color tint, float gain)
        {
            string dir = Gen + "Textures/";
            string path = dir + name + ".png";
            if (File.Exists(path)) return path;
            Directory.CreateDirectory(dir);
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(src));
            var px = t.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                c = Color.Lerp(new Color(l, l, l), c, saturation) * tint * gain;
                px[i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1);
            }
            t.SetPixels(px);
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.maxTextureSize = 1024;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.SaveAndReimport();
            return path;
        }

        static Material Mat(string name, Shader shader)
        {
            string path = Gen + "Materials/" + name + ".mat";
            Directory.CreateDirectory(Gen + "Materials");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = shader;
            return mat;
        }

        static Material Lit(string name, Color color, string baseMap, string normal, Vector2 tiling, float smooth,
            float metallic = 0, bool emissive = false, Color emission = default)
        {
            var mat = Mat(name, Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", metallic);
            if (baseMap != null)
            {
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture>(baseMap));
                mat.SetTextureScale("_BaseMap", tiling);
            }
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture>(normal));
                mat.EnableKeyword("_NORMALMAP");
            }
            if (emissive)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------- scene dressing ----------------

        static void SetupLighting(Dictionary<string, Material> mats)
        {
            RenderSettings.skybox = mats["Sky"];
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.72f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.9f, 0.68f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.36f, 0.4f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.96f, 0.8f, 0.72f);
            RenderSettings.fogStartDistance = 26;
            RenderSettings.fogEndDistance = 85;

            var sun = Object.FindFirstObjectByType<Light>();
            if (sun != null)
            {
                sun.name = "Sun";
                sun.color = new Color(1f, 0.82f, 0.64f);
                sun.intensity = 1.6f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.75f;
                sun.transform.rotation = Quaternion.Euler(38, -32, 0);
            }
        }

        static void BuildGround(Transform parent, Dictionary<string, Material> mats)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Snow Ground";
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.transform.SetParent(parent, false);
            ground.transform.localScale = new Vector3(20, 1, 20);
            ground.GetComponent<Renderer>().sharedMaterial = mats["Ground"];

            // trees and rocks around the foot of the tower, deterministic layout
            var trees = new[] { "Tree_1_A_Color1", "Tree_2_B_Color1", "Tree_4_A_Color1", "Tree_Bare_1_A_Color1", "Tree_3_A_Color1", "Tree_Bare_2_B_Color1" };
            var rocks = new[] { "Rock_1_C_Color1", "Rock_2_A_Color1", "Rock_3_D_Color1", "Bush_2_A_Color1", "Rock_1_K_Color1" };
            var props = new GameObject("Scenery").transform;
            props.SetParent(parent, false);
            var rng = new System.Random(7);
            for (int i = 0; i < 26; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                float x = side * (5.5f + (float)rng.NextDouble() * 14f);
                float z = -2f + (float)rng.NextDouble() * 26f;
                Place(props, Art + "KayKitForest/" + trees[rng.Next(trees.Length)] + ".fbx", new Vector3(x, 0, z), 0.8f + (float)rng.NextDouble() * 0.7f, rng);
            }
            for (int i = 0; i < 14; i++)
            {
                float x = -9f + (float)rng.NextDouble() * 18f;
                float z = -3.5f + (float)rng.NextDouble() * 4f;
                if (Mathf.Abs(x) < 3.2f) continue;   // keep the climber's path clear
                Place(props, Art + "KayKitForest/" + rocks[rng.Next(rocks.Length)] + ".fbx", new Vector3(x, 0, z), 0.8f + (float)rng.NextDouble() * 0.8f, rng);
            }
        }

        static void Place(Transform parent, string path, Vector3 pos, float scale, System.Random rng)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0, rng.Next(360), 0);
            go.transform.localScale = Vector3.one * scale;
        }

        // ---------------- climber ----------------

        static GameObject BuildClimberPrefab(Dictionary<string, Material> mats)
        {
            // Projects that imported the outfits before KZAssetImport made them Generic: reimport them.
            foreach (var f in Directory.GetFiles(Art + "QuaterniusOutfits", "*.fbx"))
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(f.Replace('\\', '/'));
                if (mi != null && mi.animationType != ModelImporterAnimationType.Generic) mi.SaveAndReimport();
            }
            var body = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "QuaterniusCharacters/Superhero_Male_FullBody.fbx");
            var outfit = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "QuaterniusOutfits/Male_Ranger.fbx");

            var root = new GameObject("Climber");
            var climber = root.AddComponent<Climber>();
            var turn = new GameObject("Turn").transform;
            turn.SetParent(root.transform, false);
            var model = Object.Instantiate(body);
            model.name = "Model";

            // Re-skin the outfit pieces onto the body's skeleton (same bone names). The hood is
            // left out: the climber wears a fur hat with goggles instead.
            var bones = model.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            var dress = Object.Instantiate(outfit);
            foreach (var smr in dress.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.name.Contains("Hood")) continue;
                smr.bones = smr.bones.Select(b => b != null && bones.TryGetValue(b.name, out var t) ? t : null).ToArray();
                if (smr.rootBone != null && bones.TryGetValue(smr.rootBone.name, out var rb)) smr.rootBone = rb;
                smr.transform.SetParent(model.transform, false);
            }
            Object.DestroyImmediate(dress);
            // The muscular base body pokes through the outfit: keep only its head, neck and hands.
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (smr.sharedMesh != null && smr.sharedMesh.name.StartsWith("SuperHero"))
                    smr.sharedMesh = HeadAndHands(smr);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = ShadowCastingMode.On;
            }

            // Accessories, placed in the rest pose (metres, facing +z) and parented to bones.
            Transform B(string n) => bones[n];
            Vector3 head = B("Head").position, neck = B("neck_01").position, chest = B("spine_03").position;
            // fur hat: brown dome, light fur brim, goggles on the brim
            Part(PrimitiveType.Sphere, mats["Fur"], head + new Vector3(0, 0.17f, 0.0f), new Vector3(0.25f, 0.2f, 0.26f), B("Head"));
            Part(PrimitiveType.Cylinder, mats["FurLight"], head + new Vector3(0, 0.15f, 0.0f), new Vector3(0.27f, 0.035f, 0.28f), B("Head"));
            foreach (float x in new[] { -0.05f, 0.05f })
            {
                Part(PrimitiveType.Cylinder, mats["Brass"], head + new Vector3(x, 0.2f, 0.115f), new Vector3(0.075f, 0.012f, 0.075f), B("Head"), Quaternion.Euler(80, 0, 0));
                Part(PrimitiveType.Cylinder, mats["Lens"], head + new Vector3(x, 0.2f, 0.125f), new Vector3(0.058f, 0.006f, 0.058f), B("Head"), Quaternion.Euler(80, 0, 0));
            }
            // red scarf: a wrap and a tail hanging over the chest
            Part(PrimitiveType.Cylinder, mats["Scarf"], neck + new Vector3(0, -0.02f, 0.02f), new Vector3(0.24f, 0.05f, 0.23f), B("neck_01"));
            Part(PrimitiveType.Cube, mats["Scarf"], neck + new Vector3(0.07f, -0.13f, 0.135f), new Vector3(0.075f, 0.18f, 0.03f), B("neck_01"), Quaternion.Euler(-14, 0, 8));
            // leather backpack with a bedroll
            Part(PrimitiveType.Cube, mats["Leather"], chest + new Vector3(0, -0.05f, -0.24f), new Vector3(0.32f, 0.4f, 0.18f), B("spine_03"));
            Part(PrimitiveType.Cube, mats["LeatherDark"], chest + new Vector3(0, -0.12f, -0.34f), new Vector3(0.24f, 0.15f, 0.05f), B("spine_03"));
            Part(PrimitiveType.Cube, mats["LeatherDark"], chest + new Vector3(0, 0.15f, -0.24f), new Vector3(0.33f, 0.07f, 0.19f), B("spine_03"));
            Part(PrimitiveType.Cylinder, mats["Bedroll"], chest + new Vector3(0, 0.23f, -0.24f), new Vector3(0.13f, 0.2f, 0.13f), B("spine_03"), Quaternion.Euler(0, 0, 90));
            // dizzy stars shown after a fall
            var dizzy = new GameObject("Dizzy").transform;
            dizzy.position = head + new Vector3(0, 0.34f, 0);
            dizzy.SetParent(B("Head"), true);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2;
                Part(PrimitiveType.Sphere, mats["Star"], dizzy.position + new Vector3(Mathf.Cos(a) * 0.17f, 0, Mathf.Sin(a) * 0.17f), Vector3.one * 0.06f, dizzy);
            }

            model.transform.SetParent(turn, false);
            model.transform.localScale = Vector3.one * ClimberScale;

            var animator = model.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = BuildController();
            climber.animator = animator;
            climber.turn = turn;
            climber.dizzy = dizzy.gameObject;

            string path = Gen + "Climber.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// A copy of a skinned body mesh with only the triangles driven by head, neck and hand bones.
        static Mesh HeadAndHands(SkinnedMeshRenderer smr)
        {
            var src = smr.sharedMesh;
            var keep = new System.Text.RegularExpressions.Regex("^(Head|neck_01|hand_|thumb|index|middle|ring|pinky)");
            var weights = src.boneWeights;
            var names = smr.bones.Select(b => b != null ? b.name : "").ToArray();
            bool Kept(int v) => keep.IsMatch(names[weights[v].boneIndex0]);
            var mesh = Object.Instantiate(src);
            mesh.name = src.name + "_HeadHands";
            for (int sub = 0; sub < src.subMeshCount; sub++)
            {
                var tris = src.GetTriangles(sub);
                var kept = new List<int>();
                for (int i = 0; i < tris.Length; i += 3)
                    if (Kept(tris[i]) && Kept(tris[i + 1]) && Kept(tris[i + 2]))
                        kept.AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
                mesh.SetTriangles(kept, sub);
            }
            string path = Gen + mesh.name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static void Part(PrimitiveType type, Material m, Vector3 pos, Vector3 scale, Transform bone, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = m.name;
            go.transform.position = pos;
            go.transform.rotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            go.transform.SetParent(bone, true);
        }

        static AnimationClip Clip(string suffix)
        {
            foreach (var f in new[] { "UAL1_Standard.fbx", "UAL2_Standard.fbx" })
                foreach (var a in AssetDatabase.LoadAllAssetsAtPath(Art + "QuaterniusAnimations/" + f))
                    if (a is AnimationClip c && !c.name.StartsWith("__preview") && (c.name == suffix || c.name.EndsWith("|" + suffix)))
                        return c;
            Debug.LogWarning("Kelime Zirvesi: animasyon bulunamadı: " + suffix);
            return null;
        }

        static AnimatorController BuildController()
        {
            string path = Gen + "Climber.controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.parameters = ctrl.parameters.Select(p => { if (p.name == "Speed") p.defaultFloat = 1; return p; }).ToArray();
            var sm = ctrl.layers[0].stateMachine;
            var states = new (string name, Motion motion)[]
            {
                (Climber.Idle, Clip("Idle_Loop")),
                (Climber.Walk, Clip("Walk_Loop")),
                (Climber.Climb, BuildClimbClip(Clip("Idle_Loop"))),
                (Climber.Cheer, Clip("Yes")),
                (Climber.Dance, Clip("Dance_Loop")),
                (Climber.Hit, Clip("Hit_Head")),
                (Climber.Fall, Clip("Death01")),
                (Climber.Land, Clip("LayToIdle")),
                (Climber.Look, Clip("Idle_FoldArms_Loop")),
            };
            foreach (var (name, motion) in states)
            {
                var st = sm.AddState(name);
                st.motion = motion;
                st.speedParameterActive = true;
                st.speedParameter = "Speed";
                st.writeDefaultValues = true;
                if (name == Climber.Idle) sm.defaultState = st;
            }
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        /// The animation library has no ladder climb, so one is made from humanoid muscle curves:
        /// the idle pose as a base, arms reaching up in turn and the opposite knee lifting.
        static AnimationClip BuildClimbClip(AnimationClip idle)
        {
            string path = Gen + "Climb_Ladder_Loop.anim";
            AssetDatabase.DeleteAsset(path);
            var clip = new AnimationClip { name = "Climb_Ladder_Loop", frameRate = 30 };
            const float period = 1f;
            const int samples = 16;

            var overrides = new Dictionary<string, System.Func<float, float>>
            {
                // phase s = sin(2πt): +1 left arm high / right knee up, -1 the other way round
                ["Left Arm Down-Up"] = s => 0.62f + 0.32f * s,
                ["Right Arm Down-Up"] = s => 0.62f - 0.32f * s,
                ["Left Arm Front-Back"] = s => 0.55f,
                ["Right Arm Front-Back"] = s => 0.55f,
                ["Left Forearm Stretch"] = s => 0.35f + 0.45f * s,
                ["Right Forearm Stretch"] = s => 0.35f - 0.45f * s,
                ["Left Shoulder Down-Up"] = s => 0.25f + 0.15f * s,
                ["Right Shoulder Down-Up"] = s => 0.25f - 0.15f * s,
                ["Right Upper Leg Front-Back"] = s => 0.32f + 0.3f * s,
                ["Left Upper Leg Front-Back"] = s => 0.32f - 0.3f * s,
                ["Right Lower Leg Stretch"] = s => 0.1f - 0.6f * Mathf.Max(0, s),
                ["Left Lower Leg Stretch"] = s => 0.1f - 0.6f * Mathf.Max(0, -s),
                ["Spine Front-Back"] = s => 0.12f,
                ["Head Nod Down-Up"] = s => 0.25f,
            };

            var done = new HashSet<string>();
            foreach (var b in AnimationUtility.GetCurveBindings(idle))
            {
                var src = AnimationUtility.GetEditorCurve(idle, b);
                if (src == null) continue;
                float v0 = src.Evaluate(0);
                AnimationCurve curve;
                if (overrides.TryGetValue(b.propertyName, out var f)) curve = Sampled(f, period, samples);
                else if (b.propertyName == "RootT.y") curve = Sampled(s => v0 + 0.015f * Mathf.Abs(s), period, samples);
                else curve = new AnimationCurve(new Keyframe(0, v0), new Keyframe(period, v0));
                clip.SetCurve(b.path, b.type, b.propertyName, curve);
                done.Add(b.propertyName);
            }
            foreach (var kv in overrides)
                if (!done.Contains(kv.Key)) clip.SetCurve("", typeof(Animator), kv.Key, Sampled(kv.Value, period, samples));

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        static AnimationCurve Sampled(System.Func<float, float> f, float period, int samples)
        {
            var keys = new Keyframe[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                float t = period * i / samples;
                keys[i] = new Keyframe(t, f(Mathf.Sin(2 * Mathf.PI * t / period)));
            }
            var c = new AnimationCurve(keys);
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0);
            return c;
        }
    }
}
