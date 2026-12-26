using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace KelimeZirvesi.EditorTools
{
    public static class KZPlayBuild
    {
        internal static bool IsInternalTest { get; private set; }

        public static void BuildInternalTest()
        {
            IsInternalTest = true;
            try { BuildBundle(); }
            finally { IsInternalTest = false; }
        }

        public static void BuildBundle()
        {
            string path = IsInternalTest ? "Builds/Play/Intermediate/Internal.aab" : "Builds/Play/Intermediate/KelimeZirvesi.aab";
            if (IsInternalTest && KZEconomyTests.Run().Contains("Kalan:"))
                throw new BuildFailedException("Economy tests failed");
            var android = NamedBuildTarget.Android;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KelimeZirvesi/Editor/ScoutIcon.png");
            if (!icon) throw new BuildFailedException("Missing app icon");
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(android))
            {
                var slots = PlayerSettings.GetPlatformIcons(android, kind);
                foreach (var slot in slots)
                {
                    for (int i = 0; i < slot.minLayerCount; i++) slot.SetTexture(icon, i);
                }
                PlayerSettings.SetPlatformIcons(android, kind, slots);
                Debug.Log("Scout launcher icons " + kind + " " + slots.Length);
            }
            AssetDatabase.SaveAssets();
            if (PlayerSettings.GetApplicationIdentifier(android) != "com.kelimezirvesi.oyun"
                || PlayerSettings.GetScriptingBackend(android) != ScriptingImplementation.IL2CPP
                || PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64)
                throw new BuildFailedException("Check Android project settings.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            int versionCode = PlayerSettings.Android.bundleVersionCode;
            string version = PlayerSettings.bundleVersion;
            bool previous = EditorUserBuildSettings.buildAppBundle;
            bool custom = PlayerSettings.Android.useCustomKeystore;
            try
            {
                PlayerSettings.Android.bundleVersionCode = IsInternalTest ? 7 : 8;
                PlayerSettings.bundleVersion = IsInternalTest ? "0.5.2-internal" : "0.5.2";
                EditorUserBuildSettings.buildAppBundle = true;
                PlayerSettings.Android.useCustomKeystore = false;
                // Intermediate only. Strip the local signature before signing with the Play upload key.
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/KelimeZirvesi/Scenes/Game.unity" },
                    locationPathName = path,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = IsInternalTest ? BuildOptions.None : BuildOptions.CleanBuildCache
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException("Android bundle failed");
                Debug.Log("KZ bundle complete " + report.summary.totalSize);
            }
            finally
            {
                PlayerSettings.Android.bundleVersionCode = versionCode;
                PlayerSettings.bundleVersion = version;
                EditorUserBuildSettings.buildAppBundle = previous;
                PlayerSettings.Android.useCustomKeystore = custom;
            }
        }
    }
}


