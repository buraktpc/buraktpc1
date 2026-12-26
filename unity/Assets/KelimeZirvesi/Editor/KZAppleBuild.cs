#if UNITY_IOS
// Writes the Xcode project for iPhone; a Mac (or a cloud Mac) turns it into the app. Batch mode:
//   Unity -batchmode -quit -projectPath <proje> -buildTarget iOS -executeMethod KelimeZirvesi.EditorTools.KZAppleBuild.BuildXcode
// Test ads are used unless KZ_IOS_ADMOB_APP and KZ_IOS_REWARDED_UNIT are set. KZ_IOS_STORE=1 demands the real ones.
using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace KelimeZirvesi.EditorTools
{
    public static class KZAppleBuild
    {
        const string Output = "Builds/iOS/KelimeZirvesi", AppId = "com.kelimezirvesi.oyun";
        const string GoogleTest = "3940256099942544";
        const string AdsPackage = "https://github.com/googleads/swift-package-manager-google-mobile-ads.git", AdsVersion = "13.13.0";

        [MenuItem("Kelime Zirvesi/iPhone Xcode Projesi Oluştur")]
        public static void BuildXcode()
        {
            if (KZEconomyTests.Run().Contains("Kalan:")) throw new BuildFailedException("Economy tests failed");
            ReadAds(out _, out _, out _);       // fail before the long build, not after it
            var ios = NamedBuildTarget.iOS;
            PlayerSettings.companyName = "Kelime Zirvesi";
            PlayerSettings.SetApplicationIdentifier(ios, AppId);
            PlayerSettings.bundleVersion = "0.5.2";
            PlayerSettings.iOS.buildNumber = Environment.GetEnvironmentVariable("KZ_IOS_BUILD") ?? "1";
            PlayerSettings.SetScriptingBackend(ios, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
            PlayerSettings.iOS.targetOSVersionString = "16.0";
            KZSetup.ApplyPortraitSettings();
            KZIntroSetup.Apply();
            var splash = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KelimeZirvesi/Resources/Intro/Splash.png");
            PlayerSettings.iOS.SetiPhoneLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
            PlayerSettings.iOS.SetLaunchScreenImage(splash, iOSLaunchScreenImageType.iPhonePortraitImage);
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KelimeZirvesi/Editor/ScoutIcon.png");
            if (!icon) throw new BuildFailedException("Missing app icon");
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(ios))
            {
                var slots = PlayerSettings.GetPlatformIcons(ios, kind);
                foreach (var slot in slots) slot.SetTexture(icon, 0);
                PlayerSettings.SetPlatformIcons(ios, kind, slots);
            }
            AssetDatabase.SaveAssets();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/KelimeZirvesi/Scenes/Game.unity" },
                locationPathName = Output,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException("iPhone project failed");
            Debug.Log("KZ iPhone project complete: " + Output);
        }

        static void ReadAds(out string app, out string unit, out bool test)
        {
            app = Environment.GetEnvironmentVariable("KZ_IOS_ADMOB_APP");
            unit = Environment.GetEnvironmentVariable("KZ_IOS_REWARDED_UNIT");
            test = string.IsNullOrEmpty(app) && string.IsNullOrEmpty(unit);
            if (test) { app = "ca-app-pub-" + GoogleTest + "~1458002511"; unit = "ca-app-pub-" + GoogleTest + "/1712485313"; }
            if (!Regex.IsMatch(app ?? "", @"^ca-app-pub-\d{16}~\d{10}$") || !Regex.IsMatch(unit ?? "", @"^ca-app-pub-\d{16}/\d{10}$")
                || (!test && (app.Contains(GoogleTest) || unit.Contains(GoogleTest)))
                || (test && Environment.GetEnvironmentVariable("KZ_IOS_STORE") == "1"))
                throw new BuildFailedException("Configure KZ_IOS_ADMOB_APP and KZ_IOS_REWARDED_UNIT for the App Store.");
        }

        [PostProcessBuild(500)]
        public static void Finish(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            ReadAds(out var app, out var unit, out var test);

            var plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("GADApplicationIdentifier", app);
            plist.root.SetString("KZRewardedUnit", unit);
            plist.root.SetString("KZTestAds", test ? "1" : "0");
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);     // only the system's own HTTPS
            plist.root.CreateArray("SKAdNetworkItems").AddDict().SetString("SKAdNetworkIdentifier", "cstr6suwn9.skadnetwork");
            plist.WriteToFile(plistPath);

            var projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            string main = project.GetUnityMainTargetGuid(), framework = project.GetUnityFrameworkTargetGuid();
            project.SetBuildProperty(framework, "SWIFT_VERSION", "5.0");
            project.SetBuildProperty(main, "ALWAYS_EMBED_SWIFT_STANDARD_LIBRARIES", "YES");
            project.SetBuildProperty(framework, "ALWAYS_EMBED_SWIFT_STANDARD_LIBRARIES", "NO");
            project.AddBuildProperty(framework, "OTHER_LDFLAGS", "-ObjC");
            string package = project.AddRemotePackageReferenceAtVersionUpToNextMajor(AdsPackage, AdsVersion);
            project.AddRemotePackageFrameworkToProject(framework, "GoogleMobileAds", package, false);
            project.WriteToFile(projectPath);

            var capabilities = new ProjectCapabilityManager(projectPath, "KelimeZirvesi.entitlements", null, main);
            capabilities.AddiCloud(true, false, false, false, null);
            capabilities.AddInAppPurchase();
            capabilities.WriteToFile();
        }
    }
}
#endif
