// Menu: Kelime Zirvesi > Görünümü Güncelle. Applies the visual polish to the open Game scene:
// the ExtraBold font everywhere, alpha-clipped Word Tiles faces on the tower's letter tiles and a
// light URP post-processing stack (neutral tonemapping, soft bloom, a little saturation, vignette).
// Also run at the end of "Kule Oyun Sahnesini Kur".
using KelimeZirvesi.UI;
using KelimeZirvesi.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KelimeZirvesi.EditorTools
{
    public static class KZLook
    {
        const string Root = "Assets/KelimeZirvesi/";
        const string FontPath = Root + "Fonts/Baloo2-ExtraBold.ttf";
        const string ProfilePath = Root + "Generated/KZ Post.asset";

        [MenuItem("Kelime Zirvesi/Görünümü Güncelle")]
        public static void Apply()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            foreach (var r in Object.FindObjectsByType<PortraitRoot>(FindObjectsInactive.Include)) { r.font = font; EditorUtility.SetDirty(r); }
            foreach (var t in Object.FindObjectsByType<Tower3D>(FindObjectsInactive.Include))
            {
                t.font = font;
                if (t.tile != null) ClipTile(t.tile);
                EditorUtility.SetDirty(t);
            }

            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                EditorUtility.SetDirty(data);
            }
            var vol = Object.FindFirstObjectByType<Volume>();
            if (vol == null) vol = new GameObject("KZ Post").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = Profile();
            EditorUtility.SetDirty(vol);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("Kelime Zirvesi: görünüm güncellendi (yazı tipi, harf taşları, post-processing).");
        }

        /// Word Tiles have rounded transparent corners: cut them out (alpha clipping).
        static void ClipTile(Material m)
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Resources/Tiles/tile_glass.png"));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_AlphaClip", 1);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Smoothness", 0.55f);
            EditorUtility.SetDirty(m);
        }

        static VolumeProfile Profile()
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(p, ProfilePath);
            }
            T Get<T>() where T : VolumeComponent
            {
                if (!p.TryGet(out T c)) { c = p.Add<T>(true); AssetDatabase.AddObjectToAsset(c, p); }
                c.active = true;
                return c;
            }
            var tone = Get<Tonemapping>();
            tone.mode.Override(TonemappingMode.Neutral);
            var bloom = Get<Bloom>();
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.6f);
            bloom.highQualityFiltering.Override(false);
            var color = Get<ColorAdjustments>();
            color.postExposure.Override(0.15f);
            color.contrast.Override(12f);
            color.saturation.Override(18f);
            var vig = Get<Vignette>();
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.45f);
            EditorUtility.SetDirty(p);
            return p;
        }
    }
}
