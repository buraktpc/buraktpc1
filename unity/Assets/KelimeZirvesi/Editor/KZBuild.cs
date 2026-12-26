// Test APK for Android phones: IL2CPP, ARM64, portrait only, signed with Unity's debug key.
// For trying the game on a real device, not for store upload (that needs an AAB and a release key).
// Menu: Kelime Zirvesi > Android Test APK Oluştur. Batch mode:
//   Unity -batchmode -quit -projectPath <proje> -executeMethod KelimeZirvesi.EditorTools.KZBuild.BuildAndroid
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace KelimeZirvesi.EditorTools
{
    public static class KZBuild
    {
        public const string ApkPath = "Builds/Android/KelimeZirvesi.apk";
        const string GameScene = "Assets/KelimeZirvesi/Scenes/Game.unity";

        [MenuItem("Kelime Zirvesi/Android Test APK Oluştur")]
        public static void BuildAndroid()
        {
            KZEconomyTests.Run();
            if (!File.Exists(GameScene)) KZWorldSetup.BuildGameScene();
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "Kelime Zirvesi";
            PlayerSettings.productName = "Kelime Zirvesi";
            PlayerSettings.SetApplicationIdentifier(android, "com.kelimezirvesi.oyun");
            PlayerSettings.bundleVersion = "0.4.0";            // stage 4
            PlayerSettings.Android.bundleVersionCode = 4;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            KZSetup.ApplyPortraitSettings();
            KZIntroSetup.Apply();
            // Optional separate id, so a test build can sit next to the installed Play version.
            string testId = System.Environment.GetEnvironmentVariable("KZ_TEST_ID");
            if (!string.IsNullOrEmpty(testId)) PlayerSettings.SetApplicationIdentifier(android, testId);
            EditorUserBuildSettings.buildAppBundle = false;

            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            // Gradle packs debug APKs incrementally into the previous file; start from none.
            if (File.Exists(ApkPath)) File.Delete(ApkPath);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { GameScene },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            });
            PlayerSettings.SetApplicationIdentifier(android, "com.kelimezirvesi.oyun");
            var s = report.summary;
            string msg = $"Kelime Zirvesi Android build: {s.result}, hata={s.totalErrors}, boyut={(System.IO.File.Exists(ApkPath) ? new System.IO.FileInfo(ApkPath).Length : 0) / (1024f * 1024f):F1} MB, süre={s.totalTime.TotalMinutes:F1} dk -> {ApkPath}";
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(ApkPath), "build_result.txt"), msg);
            if (s.result == BuildResult.Succeeded) Debug.Log(msg); else Debug.LogError(msg);
        }
    }
}
