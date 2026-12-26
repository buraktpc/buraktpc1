#if UNITY_ANDROID
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;

namespace KelimeZirvesi.EditorTools
{
    public sealed class KZCommerceBuild : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 500;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            bool test = !EditorUserBuildSettings.buildAppBundle || KZPlayBuild.IsInternalTest;
            var app = test ? "ca-app-pub-3940256099942544~3347511713" : Environment.GetEnvironmentVariable("KZ_ADMOB_APP");
            var unit = test ? "ca-app-pub-3940256099942544/5224354917" : Environment.GetEnvironmentVariable("KZ_REWARDED_UNIT");
            var key = Environment.GetEnvironmentVariable("KZ_PLAY_PUBLIC_KEY") ?? "";
            if (!Regex.IsMatch(app ?? "", @"^ca-app-pub-\d{16}~\d{10}$") ||
                !Regex.IsMatch(unit ?? "", @"^ca-app-pub-\d{16}/\d{10}$") ||
                (!test && (app.Contains("3940256099942544") || unit.Contains("3940256099942544") || key.Length < 200))
                || !Regex.IsMatch(key, @"^[a-zA-Z0-9+/=]*$"))
                throw new BuildFailedException("Configure KZ_ADMOB_APP, KZ_REWARDED_UNIT and KZ_PLAY_PUBLIC_KEY for Google Play.");
            var gradle = Path.Combine(path, "build.gradle");
            const string deps = @"
// KZ commerce
dependencies {
    implementation 'com.android.billingclient:billing:9.0.0'
    implementation 'com.google.android.gms:play-services-ads:25.6.0'
    implementation 'com.google.android.ump:user-messaging-platform:4.0.0'
}
// End KZ commerce
";
            File.WriteAllText(gradle, Regex.Replace(File.ReadAllText(gradle), @"(?s)// KZ commerce.*?// End KZ commerce", "").TrimEnd() + "\n" + deps);
            var manifest = Path.Combine(path, "src/main/AndroidManifest.xml");
            XNamespace a = "http://schemas.android.com/apk/res/android";
            var xml = XDocument.Load(manifest);
            var application = xml.Root.Element("application");
            const string name = "com.google.android.gms.ads.APPLICATION_ID";
            foreach (var el in new System.Collections.Generic.List<XElement>(application.Elements("meta-data")))
                if ((string)el.Attribute(a + "name") == name) el.Remove();
            application.Add(new XElement("meta-data", new XAttribute(a + "name", name), new XAttribute(a + "value", app)));
            xml.Save(manifest);
            var dir = Path.Combine(path, "src/main/java/com/kelimezirvesi/oyun");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "Commerce.java"),
                File.ReadAllText("Assets/KelimeZirvesi/Editor/Commerce.java.txt")
                .Replace("@UNIT@", unit).Replace("@PLAYKEY@", test ? "" : key));
        }
    }
}
#endif
