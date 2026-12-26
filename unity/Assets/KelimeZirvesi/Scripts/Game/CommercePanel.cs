using System;
using System.Collections.Generic;
using KelimeZirvesi.Core;
using KelimeZirvesi.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.Game
{
    public partial class WheelPlayScreen
    {
        readonly Dictionary<string,string> prices = new Dictionary<string,string>();
        const string PrivacyPolicyUrl = "https://buraktpc.github.io/buraktpc1/gizlilik-politikasi.html";
        VisualElement offers;
        string shopStatus;
        bool watching, testShop, privacyRequired, processing;
        AndroidJavaObject bridge;
        float nextPoll;
        string Local(string tr, string en) => Tr(tr,en,en switch {
            "50 coins"=>"50 pièces", "Test ad"=>"Pub de test", "Finish a video"=>"Termine la vidéo",
            "Watch ad"=>"Voir la pub", "Ad privacy"=>"Confidentialité", "Loading video…"=>"Chargement…",
            "No video available. Try later."=>"Vidéo indisponible. Réessaie plus tard.",
            "You earned 50 coins!"=>"Tu as gagné 50 pièces !", "Diamonds added!"=>"Diamants ajoutés !",
            "Purchase cancelled."=>"Achat annulé.", "Payment pending."=>"Paiement en attente.",
            "Could not complete transaction."=>"Transaction impossible.", "Will retry syncing with Play."=>"Synchronisation en attente.",
            "Diamond packs"=>"Packs de diamants", "Privacy policy"=>"Confidentialité",
            "Lives"=>"Vies", "Relaxed"=>"Détente", "Classic"=>"Classique", "  ·  Selected"=>"  ·  Actif",
            "Mistakes cost stars but no lives."=>"Les erreurs coûtent des étoiles mais aucune vie.",
            "Summit Trail"=>"Sentier", "Finish levels to bank words"=>"Termine des niveaux pour cumuler les mots",
            "Level "=>"Niveau ", "Level"=>"Niveau", "Which save?"=>"Quelle sauvegarde ?", "coins"=>"pièces",
            "diamonds"=>"diamants","Google account"=>"Compte Google","This phone"=>"Ce téléphone",
            "Cloud save"=>"Sauvegarde en ligne","Connect to keep your progress after reinstalling."=>"Connecte-toi pour garder ta progression.",
            "Could not sync now, will retry."=>"Nouvel essai de synchronisation prévu.",
            "Your progress is safe in your Google account."=>"Progression sauvegardée sur ton compte Google.",
            "Syncing…"=>"Synchronisation…","Could not connect to Google Play Games."=>"Connexion à Google Play Jeux impossible.",
            "Connect Google Play Games"=>"Connexion à Play Jeux",
            "Your Google account has a different save. Which one do you want to keep? It replaces the other."=>"Deux sauvegardes existent. Celle que tu choisis remplace l’autre.",
            _=>en
        });

        void InitCommerce()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            bridge = new AndroidJavaObject("com.kelimezirvesi.oyun.Commerce", activity);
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
                    case "checkoutDone": processing = false; if(shopStatus=="paying") shopStatus=null; break;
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
                if (watching || processing || bridge == null) return;
                watching = true;
                shopStatus = "loading";
                bridge.Call("watch");
                RenderOffers();
            }, 290, 96);
            watch.SetEnabled(!watching && !processing && bridge != null);
            video.Add(watch);
            offers.Add(video);
            if (privacyRequired)
                offers.Add(Ui.Button(Local("Reklam gizliliği", "Ad privacy"), "btn_blue", () => bridge.Call("privacy"), 440, 92));
            string notice = shopStatus switch {
                "paying" => Tr("Google Play açılıyor…","Opening Google Play…","Ouverture de Google Play…"),
                "loading" => Local("Video yükleniyor…", "Loading video…"),
                "unavailable" => Local("Video şu anda hazır değil. Daha sonra tekrar dene.", "No video available. Try later."),
                "earned" => Local("50 altın kazandın!", "You earned 50 coins!"),
                "paid" => Local("Elmasların eklendi!", "Diamonds added!"),
                "cancel" => Local("Satın alma iptal edildi.", "Purchase cancelled."),
                "pending" => Local("Ödeme onayı bekleniyor.", "Payment pending."),
                "failed" => Local("İşlem tamamlanamadı.", "Could not complete transaction."),
                "sync" => Local("Google Play ile tekrar eşitlenecek.", "Will retry syncing with Play."),
                _ => null
            };
            if (notice != null)
            {
                var text = Ui.Text(notice, 32, Ui.Ink);
                text.style.whiteSpace = WhiteSpace.Normal;
                offers.Add(text);
            }
            offers.Add(ShopHeading(Local("Elmas paketleri", "Diamond packs")));
            if (prices.Count==0 && !testShop)
            {
                var retry = Ui.Button(Tr("Fiyatları yenile","Refresh prices","Actualiser les prix"),"btn_blue",()=>bridge?.Call("refresh"),630,100);
                offers.Add(retry);
                return;
            }
            var packs = new VisualElement();
            packs.style.flexDirection=FlexDirection.Row;
            packs.style.justifyContent=Justify.SpaceBetween;
            packs.style.width=Length.Percent(100);
            offers.Add(packs);
            int index=0;
            foreach (var n in CommerceRewards.Packs)
            {
                string id = "kz_gems_" + n;
                bool active = prices.TryGetValue(id, out string price);
                if (!active && !testShop) continue;
                var tile = new VisualElement().Enamel(index==2 ? AlpineUi.Finish.Summit : AlpineUi.Finish.Midnight,148);
                tile.style.width=282;tile.style.height=344;
                tile.style.alignItems=Align.Center;
                tile.style.justifyContent=Justify.Center;
                var art = new VisualElement();
                art.style.width=240; art.style.height=112;
                for(int k=0;k<=index;k++)
                {
                    var gem=Ui.Icon("gem",index==0?102:80);
                    gem.style.position=Position.Absolute;
                    gem.style.left=index==0?69:80+(k-index*.5f)*56;
                    gem.style.top=index==2 && k==1?1:18;
                    art.Add(gem);
                }
                tile.Add(art);
                tile.Add(Ui.Text(n+Tr(" elmas"," diamonds"," diamants"),36,Color.white,1));
                tile.Add(Ui.Text("Google Play",25,new Color(.71f,.9f,1f)));
                var buy=Ui.Button(active?price:Tr("Test","Test","Test"),active?"btn_green":"btn_blue",()=>{
                    if(!active || watching || processing || bridge==null || !prices.TryGetValue(id,out string latest) || price!=latest)return;
                    processing=true;
                    shopStatus="paying";
                    bridge.Call("buy",id);
                    RenderOffers();
                },246,90);
                if(active && price.Length>9) buy[0].style.fontSize=Mathf.Max(18,320/price.Length);
                buy.style.marginTop=14;
                buy.SetEnabled(active && !watching && !processing);
                tile.Add(buy);
                packs.Add(tile);
                index++;
            }
        }
    }
}
