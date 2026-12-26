// Keeps the save in the player's Google Play Games account (iCloud on iPhone), so a reinstall or a new phone continues
// where they left off. The phone's own save stays the source while playing; nothing waits for the cloud.
using KelimeZirvesi.Core;
using KelimeZirvesi.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
#if UNITY_IOS
using NativeBridge = KelimeZirvesi.Game.AppleBridge;
#else
using NativeBridge = UnityEngine.AndroidJavaObject;
#endif

namespace KelimeZirvesi.Game
{
    public partial class WheelPlayScreen
    {
        const float CloudInterval = 60, CloudMinGap = 10;
        static bool cloudRestored;     // survives the scene reload after a restore
#if UNITY_IOS
        const string CloudAccount = "iCloud";
#else
        const string CloudAccount = "Google";
#endif
        NativeBridge cloud;
        bool cloudAuth, cloudReady, cloudDirty, cloudBusy, cloudFailed;
        float cloudPollAt, cloudSentAt = -1000;
        SaveData cloudOffer;           // a save waiting to be applied, or for the player's choice
        CloudChoice cloudChoice;
        VisualElement cloudBox;

        void InitCloud()
        {
            eco.Store.Changed += MarkCloudDirty;
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            cloud = new AndroidJavaObject("com.kelimezirvesi.oyun.CloudSave", activity);
#elif UNITY_IOS && !UNITY_EDITOR
            cloud = new NativeBridge("cloud");
#endif
            if (cloudRestored)
            {
                cloudRestored = false;
                // after the first frames of the reloaded scene, or the slow start eats the message
                ui.Root.schedule.Execute(() => Toast(Local("Kaydın geri yüklendi!", "Progress restored!"), GoodDark)).StartingIn(600);
            }
        }

        void MarkCloudDirty() => cloudDirty = true;

        void CloseCloud()
        {
            if (eco != null) eco.Store.Changed -= MarkCloudDirty;
            cloud?.Dispose();
            cloud = null;
        }

        void PollCloud()
        {
            if (cloud == null || Time.unscaledTime < cloudPollAt) return;
            cloudPollAt = Time.unscaledTime + 0.25f;
            for (int i = 0; i < 8 && cloud != null; i++)
            {
                var msg = cloud.Call<string>("poll");
                if (string.IsNullOrEmpty(msg)) break;
                int bar = msg.IndexOf('|');
                CloudEvent(bar < 0 ? msg : msg.Substring(0, bar), bar < 0 ? "" : msg.Substring(bar + 1));
                RenderCloud();
            }
            if (cloudOffer != null) { ApplyCloud(); return; }
            if (!cloudAuth || cloudBusy || Time.unscaledTime < cloudSentAt + CloudInterval) return;
            if (!cloudReady) LoadCloud(); else if (cloudDirty) UploadCloud();
        }

        void CloudEvent(string kind, string value)
        {
            switch (kind)
            {
                case "auth":
                    cloudAuth = value == "1";
                    cloudFailed = value == "failed";
                    if (cloudAuth && !cloudReady && !cloudBusy) LoadCloud();
                    break;
                case "data":
                    cloudBusy = cloudFailed = false;
                    var save = CloudSync.Read(value);
                    cloudChoice = CloudSync.Decide(eco.Store.Data, save);
                    if (cloudChoice == CloudChoice.Upload) KeepLocal(save); else cloudOffer = save;
                    break;
                case "saved": cloudBusy = cloudFailed = false; break;
                case "busy": cloudBusy = false; cloudDirty = true; break;
                case "error": cloudBusy = false; cloudFailed = cloudDirty = true; break;
            }
        }

        void LoadCloud() { cloudBusy = true; cloudSentAt = Time.unscaledTime; cloud.Call("load"); }

        void UploadCloud()
        {
            eco.Flush();
            var d = eco.Store.Data;
            cloudBusy = true;
            cloudDirty = false;
            cloudSentAt = Time.unscaledTime;
            cloud.Call("save", eco.Store.ExportCode(), CloudSync.Progress(d), (long)(d.stats.playSeconds * 1000),
                Local("Bölüm ", "Level ") + eco.Store.Unlocked(language));
        }

        /// Leaving the game: send what changed instead of waiting for the next interval.
        void CloudFocus(bool focused)
        {
            if (cloud == null) return;
            if (focused) { if (!cloudAuth) cloud.Call("check"); }
            else if (cloudAuth && cloudReady && cloudDirty && !cloudBusy && Time.unscaledTime > cloudSentAt + CloudMinGap) UploadCloud();
        }

        void KeepLocal(SaveData other)
        {
            if (other != null) eco.Store.Update(d => CloudSync.CarryPurchases(other, d));
            cloudOffer = null;
            cloudReady = true;
            RefreshWallet(true);
            UploadCloud();
        }

        void ApplyCloud()
        {
            if (IntroScreen.Showing || watching) return;
            if (cloudChoice == CloudChoice.Restore) { RestoreCloud(); return; }
            if (overlay.style.display == DisplayStyle.Flex || game == null || game.Complete || game.Failed) return;
            ShowCloudChoice();
        }

        void RestoreCloud()
        {
            var save = cloudOffer;
            cloudOffer = null;
            CloudSync.CarryPurchases(eco.Store.Data, save);
            eco.Store.Data = save;
            eco.Flush();
            cloudRestored = true;
            IntroScreen.SkipNext = true;
            CloseCloud();
            EconomyService.Restart();       // every manager and the 3D stage start again from the new save
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void ShowCloudChoice()
        {
            CloseHintTray();
            wheel.ClearSelection();
            overlay.Clear();
            var card = Card(Local("Hangi kayıt?", "Which save?"), 980);
            var body = card[0];
            body.style.paddingLeft = body.style.paddingRight = 40;
            var text = Ui.Text(Local(CloudAccount + " hesabında farklı bir kayıt var. Hangisiyle devam etmek istersin? Diğerinin yerine geçer.",
                "Your " + CloudAccount + " account has a different save. Which one do you want to keep? It replaces the other."), 38, Ui.Ink);
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.marginBottom = 26;
            body.Add(text);
            var theirs = new SaveStore(new MemoryStorage()) { Data = cloudOffer };
            void Option(string label, SaveStore s, string skin, System.Action act)
            {
                var b = Ui.Button($"{label}: {Local("Bölüm", "Level")} {s.Unlocked(language)}", skin, act, 800, 120);
                b.style.alignSelf = Align.Center;
                body.Add(b);
                var info = Ui.Text($"{s.Data.coins:N0} {Local("altın", "coins")} · {s.Data.diamonds:N0} {Local("elmas", "diamonds")}", 34, Ui.Ink);
                info.style.marginTop = 6; info.style.marginBottom = 24;
                body.Add(info);
            }
            Option(Local(CloudAccount + " hesabı", CloudAccount + " account"), theirs, "btn_green", () => { CloseOverlay(); RestoreCloud(); });
            Option(Local("Bu telefon", "This phone"), eco.Store, "btn_blue", () => { var other = cloudOffer; CloseOverlay(); KeepLocal(other); });
            OpenOverlay(card);
        }

        // ---------------- shop row ----------------

        VisualElement CloudSection()
        {
            cloudBox = new VisualElement { name = "cloudSave" };
            cloudBox.style.marginTop = 14;
            RenderCloud();
            return cloudBox;
        }

        void RenderCloud()
        {
            if (cloudBox == null || cloud == null) return;
            cloudBox.Clear();
            cloudBox.Add(ShopHeading(Local("Bulut kaydı", "Cloud save")));
            string state = !cloudAuth ? Local("Oyunu silsen de kaldığın yerden devam etmek için bağlan.", "Connect to keep your progress after reinstalling.")
                : cloudFailed ? Local("Şu an eşitlenemedi, tekrar denenecek.", "Could not sync now, will retry.")
                : cloudReady && !cloudBusy ? Local("Kaydın " + CloudAccount + " hesabında güvende.", "Your progress is safe in your " + CloudAccount + " account.")
                : Local("Eşitleniyor…", "Syncing…");
            var text = Ui.Text(state, 34, Ui.Ink);
            text.style.whiteSpace = WhiteSpace.Normal;
            cloudBox.Add(text);
            if (cloudAuth) return;
            if (cloudFailed)
            {
#if UNITY_IOS
                var note = Ui.Text(Local("iCloud kapalı. iPhone Ayarları'nda adına dokun, iCloud'u ve iCloud Drive'ı aç, sonra tekrar dene.",
                    "iCloud is off. In iPhone Settings tap your name, turn on iCloud and iCloud Drive, then try again."), 32, BadDark);
#else
                var note = Ui.Text(Local("Google Play Games'e bağlanılamadı.", "Could not connect to Google Play Games."), 32, BadDark);
#endif
                note.style.whiteSpace = WhiteSpace.Normal;
                cloudBox.Add(note);
            }
#if UNITY_IOS
            string connectText = Local("iCloud'a bağlan", "Connect iCloud");
#else
            string connectText = Local("Google Play Games'e bağlan", "Connect Google Play Games");
#endif
            var connect = Ui.Button(connectText, "btn_green", () => cloud?.Call("signIn"), 640, 100);
            connect.style.alignSelf = Align.Center;
            connect.style.marginTop = 12;
            cloudBox.Add(connect);
        }
    }
}
