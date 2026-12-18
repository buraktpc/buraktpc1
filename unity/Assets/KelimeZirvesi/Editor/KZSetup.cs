// One-click project setup: portrait-only player settings and the stage 3 wheel test scene.
using System.IO;
using KelimeZirvesi.Game;
using KelimeZirvesi.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace KelimeZirvesi.EditorTools
{
    public static class KZSetup
    {
        const string Root = "Assets/KelimeZirvesi/";
        const string ScenePath = Root + "Scenes/WheelTest.unity";

        [MenuItem("Kelime Zirvesi/Dikey Ekran Ayarlarını Uygula")]
        public static void ApplyPortraitSettings()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.productName = "Kelime Zirvesi";
            Debug.Log("Kelime Zirvesi: yalnızca dikey (portrait) yön ayarlandı. Game penceresinde 1080x1920 çözünürlüğünü seç.");
        }

        [MenuItem("Kelime Zirvesi/Çark Test Sahnesini Kur")]
        public static void BuildWheelScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ApplyPortraitSettings();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.98f, 0.66f, 0.45f);
            }
            CreateWheel("KZ Wheel Test");

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild(ScenePath);
            Debug.Log("Kelime Zirvesi: " + ScenePath + " oluşturuldu. Play'e bas; Game penceresinde 1080x1920 (dikey) seç.");
        }

        /// The UI document, portrait root and play screen with icons and sounds assigned.
        public static WheelPlayScreen CreateWheel(string name)
        {
            var go = new GameObject(name);
            go.AddComponent<UIDocument>();
            var root = go.AddComponent<PortraitRoot>();
            go.AddComponent<AudioSource>();
            var screen = go.AddComponent<WheelPlayScreen>();

            root.font = Load<Font>("Fonts/Baloo2-ExtraBold.ttf");
            root.theme = FindTheme();

            screen.iconShuffle = Load<Texture2D>("Art/ThirdParty/GameIcons/lorc_cycle.png");
            screen.iconHint = Load<Texture2D>("Art/ThirdParty/GameIcons/lorc_light-bulb.png");
            screen.iconHeart = Load<Texture2D>("Art/ThirdParty/GameIcons/skoll_hearts.png");
            screen.iconSubmit = Load<Texture2D>("Art/ThirdParty/GameIcons/delapouite_check-mark.png");
            screen.iconStar = Load<Texture2D>("Art/ThirdParty/GameIcons/delapouite_round-star.png");

            var letters = new AudioClip[9];
            for (int i = 0; i < letters.Length; i++) letters[i] = Load<AudioClip>($"Audio/Sfx/letter_{i + 1}.ogg");
            screen.letterClips = letters;
            screen.correctClip = Load<AudioClip>("Audio/Sfx/vibraphone_chime_positive.ogg");
            screen.bonusClip = Load<AudioClip>("Audio/Sfx/gem_collect.ogg");
            screen.wrongClip = Load<AudioClip>("Audio/Sfx/vibraphone_negative_quick.ogg");
            screen.alreadyClip = Load<AudioClip>("Audio/Sfx/select_2.ogg");
            screen.completeClip = Load<AudioClip>("Audio/Sfx/vibraphone_level_complete.ogg");
            screen.shuffleClip = Load<AudioClip>("Audio/Sfx/whoosh_1.ogg");
            return screen;
        }

        public static T Load<T>(string relative) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(Root + relative);
            if (a == null) Debug.LogWarning("Kelime Zirvesi: bulunamadı: " + Root + relative);
            return a;
        }

        /// Unity's default runtime theme if the project has one (Create > UI Toolkit > Panel Settings makes it).
        static ThemeStyleSheet FindTheme()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:ThemeStyleSheet"))
            {
                var t = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(AssetDatabase.GUIDToAssetPath(guid));
                if (t != null) return t;
            }
            return null;
        }

        public static void AddToBuild(string path)
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (list.Exists(s => s.path == path)) return;
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
