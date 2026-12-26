// Replaces the Unity logo at launch with the game's own picture. Both build entry points call Apply.
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace KelimeZirvesi.EditorTools
{
    public static class KZIntroSetup
    {
        const string Art = "Assets/KelimeZirvesi/Resources/Intro/Splash.png";

        [MenuItem("Kelime Zirvesi/Açılış Ekranını Ayarla")]
        public static void Apply()
        {
            var art = AssetDatabase.LoadAssetAtPath<Texture2D>(Art);
            if (!art) throw new BuildFailedException("Missing " + Art);
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.06f, 0.42f, 0.62f);
            PlayerSettings.Android.splashScreenScale = AndroidSplashScreenScale.ScaleToFill;
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var image = settings.FindProperty("androidSplashScreen");
            if (image == null) throw new BuildFailedException("androidSplashScreen setting not found");
            image.objectReferenceValue = art;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            if (PlayerSettings.SplashScreen.show) throw new BuildFailedException("The Unity splash screen is still on");
            Debug.Log("KZ intro: Unity logo off, launch image " + art.width + "x" + art.height);
        }
    }
}
