using System;
using System.Collections.Generic;
using KelimeZirvesi.Core;
using KelimeZirvesi.UI;
using UnityEngine;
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
        readonly Dictionary<string,string> prices = new Dictionary<string,string>();
        const string PrivacyPolicyUrl = "https://buraktpc.github.io/buraktpc1/gizlilik-politikasi.html";
        VisualElement offers;
        string shopStatus;
        bool watching, testShop, privacyRequired;
#if UNITY_IOS
        const string StoreName = "App Store";
#else
        const string StoreName = "Google Play";
#endif
        NativeBridge bridge;
        float nextPoll;
        string Local(string tr, string en) => language == Lang.tr ? tr : en;

        void InitCommerce()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            bridge = new AndroidJavaObject("com.kelimezirvesi.oyun.Commerce", activity);
#elif UNITY_IOS && !UNITY_EDITOR
            bridge = new NativeBridge("commerce");
#else
            testShop = true;
#endif
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused) bridge?.Call("refresh");
            CloudFocus(focused);
        }

        void PollCommerce()
        {
            if (bridge == null || Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 0.25f;
            bool changed = false;
            for (int i = 0; i < 24; i++)
            {
                var msg = bridge.Call<string>("poll");
                if (string.IsNullOrEmpty(msg)) break;
                changed = true;
                var parts = msg.Split('|');
                switch (parts[0])
                {
                    case "test": testShop = true; break;
                    case "privacy": privacyRequired = parts[1] == "1"; break;
                    case "price": prices[parts[1]] = parts[2]; break;
                    case "reset": prices.Clear(); break;
                    case "closed": watching = false; if (shopStatus == "loading") shopStatus = null; break;
                    case "status": shopStatus = parts[1]; break;
                    case "reward": Credit("video", parts[1], 1); break;
                    case "purchase":
                        bool saved = int.TryParse(parts[3], out int count) && Credit(parts[1], parts[2], count);
                        bridge.Call("finish", parts[2], saved);
                        break;
                }
            }
            if (changed && offers?.panel != null) RenderOffers();
        }

        bool Credit(string id, string receipt, int count)
        {
            try
            {
                if (id == "video" && !watching) return false;
                bool saved = CommerceRewards.Deliver(eco.Store, eco.Wallet, id, receipt, count, out bool added);
                if (saved && added) shopStatus = id == "video" ? "earned" : "paid";
                return saved;
            }
            catch (Exception e)
            {
                Debug.LogError("Commerce save failed: " + e.GetType().Name);
                shopStatus = "failed";
                return false;
            }
        }

        void RenderOffers()
        {
            offers.Clear();
            var video = ShopRow("coin", Local("50 altın", "50 coins"),
                testShop ? Local("Test reklamı", "Test ad") : Local("Videoyu tamamla", "Finish a video"));
            var watch = Ui.Button(watching ? "..." : Local("Reklam izle", "Watch ad"), "btn_green", () => {
                if (watching || bridge == null) return;
                watching = true;
                shopStatus = "loading";
                bridge.Call("watch");
                RenderOffers();
            }, 290, 96);
            watch.SetEnabled(!watching && bridge != null);
            video.Add(watch);
            offers.Add(video);
            if (privacyRequired)
                offers.Add(Ui.Button(Local("Reklam gizliliği", "Ad privacy"), "btn_blue", () => bridge.Call("privacy"), 440, 92));
            string notice = shopStatus switch {
                "loading" => Local("Video yükleniyor…", "Loading video…"),
                "unavailable" => Local("Video şu anda hazır değil. Daha sonra tekrar dene.", "No video available. Try later."),
                "earned" => Local("50 altın kazandın!", "You earned 50 coins!"),
                "paid" => Local("Elmasların eklendi!", "Diamonds added!"),
                "cancel" => Local("Satın alma iptal edildi.", "Purchase cancelled."),
                "pending" => Local("Ödeme onayı bekleniyor.", "Payment pending."),
                "failed" => Local("İşlem tamamlanamadı.", "Could not complete transaction."),
                "sync" => Local(StoreName + " ile tekrar eşitlenecek.", "Will retry syncing with " + StoreName + "."),
                _ => null
            };
            if (notice != null)
            {
                var text = Ui.Text(notice, 32, Ui.Ink);
                text.style.whiteSpace = WhiteSpace.Normal;
                offers.Add(text);
            }
            if (prices.Count == 0 && !testShop) return;
            offers.Add(ShopHeading(Local("Elmas paketleri", "Diamond packs")));
            foreach (var n in CommerceRewards.Packs)
            {
                string id = "kz_gems_" + n;
                bool active = prices.TryGetValue(id, out string price);
                if (!active && !testShop) continue;
                var row = ShopRow("gem", n + Local(" elmas", " diamonds"), StoreName);
                var buy = Ui.Button(active ? price : Local("Test sürümü", "Test build"), "btn_blue",
                    () => { if (active && !watching) bridge.Call("buy", id); }, 320, 96);
                buy.SetEnabled(active && !watching);
                row.Add(buy);
                offers.Add(row);
            }
        }
    }
}
