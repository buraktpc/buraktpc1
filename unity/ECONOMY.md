# Kelime Zirvesi: ekonomi, ödül ve mağaza planı

Durum: **1–7, 9 ve 10. sistemler bitti ve test edildi** (cüzdan, bölüm ödülleri, ücretsiz ipucu envanteri, ipuçları + oyun içi mağaza, 7 günlük giriş takvimi, günlük ve haftalık görevler, sandıklar, görünümler, başarımlar ve profil, günlük bulmaca, sonsuz mod, etkinlikler).
Dış servis bekleyenler: sistem 8 (gerçek satın alma: Unity IAP + Google Play Console ürünleri), sistem 11 (reklam SDK'sı), liderlik tablosu (UGS veya kendi sunucu).

## Teknik analiz (mevcut proje)

- **Core (motordan bağımsız C#):** `SaveData/SaveStore` kaydı, web sürümünden taşınan `Rewards`, `Progression`
  (günlük görev, giriş takvimi, başarımlar) ve `Catalog` (kozmetik) zaten vardı. Ancak oyuna bağlı değildi:
  oyun ekranı hiçbir şeyi kaydetmiyordu, altın ve elmas yalnızca kayıt dosyasında bir sayıydı.
- **Eksikler:**
  - İşlem kaydı yoktu.
  - Tek seferlik ödül koruması yoktu.
  - İpucu envanteri yoktu.
  - Diskte kalıcı kayıt yoktu.
  - Ödül değerleri koda gömülüydü.
- **Dış servisler:** projede Unity IAP, reklam SDK'sı (LevelPlay/AdMob), Unity Gaming Services (sunucu saati,
  liderlik tablosu, bulut kayıt) **yok**. Bunlar gerektiren sistemler (gerçek para, reklam, çevrimiçi sıralama,
  sunucu saatiyle günlük ödül doğrulama) aşağıda ayrıca işaretlendi. Bunlar kurulmadan sahte buton eklenmeyecek.

## Mimari

| İstenen modül | Karşılığı | Durum |
|---|---|---|
| CurrencyManager + WalletManager | `Core/Economy.cs` → `Wallet` | bitti |
| RewardManager | `Core/Economy.cs` → `RewardManager` | bitti (bölüm, bonus kelime, kilometre taşları) |
| HintInventory | `Core/Economy.cs` → `HintInventory` | bitti |
| EconomySaveSystem | `Game/EconomyService.cs` → `FileSaveStorage` + `EconomyService` | bitti |
| BoosterManager | 4 ipucu (ampul, büyüteç, çekiç, pusula) + ücretsiz karıştır, `HintInventory` + `LadderGame` | bitti |
| ShopManager | `Core/Economy.cs` → `Shop` (elmasla altın, altın/elmasla ipucu) | bitti |
| IAPManager | Unity IAP (`com.unity.purchasing`) | sistem 8 |
| DailyRewardManager | `Core/Economy.cs` → `DailyRewardManager` | bitti |
| DailyQuestManager, WeeklyQuestManager | `Core/Economy.cs` → `QuestManager` (ikisi bir arada) | bitti |
| ChestManager | `Core/Economy.cs` → `ChestManager` (olasılık tabloları `economy.json`'da) | bitti |
| CharacterInventory | mevcut `Catalog` + Climber giydirme | sistem 9 |
| AchievementManager, EventManager | mevcut başarımlar + tarih bazlı etkinlik JSON'u | sistem 10 |
| AdManager | reklam SDK'sı gerekiyor | sistem 11 |
| ProfileManager | `Stats` (yeni: ipucusuz bölüm, kazanılan altın/elmas) | sistem 10 ile |

**Kurallar:**
- **Tek giriş noktası:** her bakiye ve envanter değişikliği `Wallet` üzerinden geçer.
  - `Grant(key, reason, parçalar…)` birden çok ödülü tek seferde verir. Aynı `key` ikinci kez hiçbir şey vermez.
  - `Spend` bakiye yetmezse hiçbir şey almaz. Eksi bakiye ve eksi miktar reddedilir.
- **İşlem kaydı:** her değişiklik `ledger`'a yazılır (zaman, kalem, miktar, sonraki bakiye, neden, anahtar).
  Son 400 kayıt tutulur.
- **HUD senkronu:** `Wallet.Changed` olayı ile HUD her yerde aynı bakiyeyi gösterir.
- **Kayıt:**
  - `persistentDataPath/save.kz` dosyasına sağlama toplamlı (KZ1) yazılır.
  - Bir önceki sağlam kayıt `save.bak.kz` olarak tutulur. Bozuk dosyada yedek açılır.
  - Önce geçici dosyaya yazılıp sonra yer değiştirilir, böylece yarım yazılmış dosya kalmaz.
  - Değişiklikten 0,5 sn sonra, ayrıca uygulama arka plana alınınca ve kapanınca diske yazılır.
- **Yapılandırma:** bütün sayılar `Resources/Economy/economy.json` içinde. Değiştirmek için kod gerekmez.

## Başlangıç ekonomisi (kullanıcının verdiği değerler)

| Özellik | Değer |
|---|---|
| Normal bölüm (ilk kez) | 20 altın (+2 her 10 bölümde) |
| Tekrar oynanan bölüm | 5 altın |
| Bonus kelime | 5 altın (her kelime bölüm başına bir kez) |
| İpucusuz bitirme | +10 altın |
| Üç yıldız | +10 altın |
| Her 3 bölüm | 1 ücretsiz ampul |
| Her 5 bölüm | 3 elmas + 1 büyüteç |
| Her 10 bölüm | 1 gümüş sandık + 1 çekiç |
| Her 25 bölüm | 10 elmas + 1 altın sandık (o bölümde 5'lik elmas ayrıca verilmez) |
| Günlük giriş (7 gün) | 150 altın · 1 ampul · 5 elmas · 250 altın · büyüteç + pusula · 10 elmas · altın sandık |
| İpucu fiyatı | ampul 25 altın / 2 elmas, büyüteç 60/5, çekiç 90/8, pusula 15/1, karıştır ücretsiz |
| Altın paketi (elmasla) | 500 = 25, 1.500 = 70, 4.000 = 170, 10.000 = 400 elmas |
| Yeni oyuncu | 100 altın, 5 elmas, 3 ampul |

Kilometre taşları yalnızca bölümün **ilk** bitişinde verilir. Tekrar oynamak yalnızca tekrar ödülünü verir.

## Biten sistemler

1. **Cüzdan:**
   - altın ve elmas, işlem kaydı ve tek seferlik ödül anahtarları;
   - HUD sayaçları (bölüm, altın, elmas, can), değişince sayarak artar.
2. **Bölüm ödülleri:**
   - Ödül ekranında yıldızlar sırayla patlar, ödül satırları gelir ve miktarlar sayarak artar, elmas parlar.
   - "Topla"ya basınca altınlar ve elmaslar HUD'a uçar, sayaçlar ancak o zaman artar.
   - Aynı bitiş iki kez ödenmez (her oynanışın kendi anahtarı var), ilk bitiş de bir kez ödenir.
   - Oyun kayıttaki ilk bitmemiş bölümden devam eder.
3. **Ücretsiz ipucu envanteri:**
   - beş tür (ampul, büyüteç, çekiç, pusula, karma) birikir ve silinmez;
   - İpucu düğmesinde ücretsiz ampul sayısı rozetle gösterilir, ampul yoksa fiyat görünür;
   - İpucu önce ücretsiz haktan düşer. Hak yoksa satın alma penceresi açılır (altın veya elmas).
     Para ancak ipucu gerçekten bir harf açtıysa düşer.

4. **İpuçları ve oyun içi mağaza:**
   - İpucu düğmesi çarkın üstünde dört ipuçlu bir tepsi açar. Rozet toplam ücretsiz hakkı gösterir.
     - **Ampul:** sıradaki kelimenin bir harfini açar.
     - **Büyüteç:** sıradaki üç basamakta birer harf açar (ortadan).
     - **Çekiç:** sıradaki basamağı tamamen çözer. Hep çözülmemiş basamağa vurur, aynı basamağı iki kez tamamlamaz.
     - **Pusula:** çarkta sıradaki harfi altınla işaretler.
     - **Karıştır:** ücretsiz, ayrı düğme.
   - Ücretsiz hak yoksa ipucunun penceresi açılır: altınla veya elmasla al. Etkisi olmayan ipucundan para alınmaz.
   - Altın veya elmas sayacına dokununca mağaza açılır: elmasla altın paketleri, altın veya elmasla ipucu.
     Ödeme ve alınan ürün tek kayıtta birlikte yazılır (`Wallet.Exchange`): ya ikisi olur ya hiçbiri.
   - Mağazadaki "Elmas paketleri" bölümü yalnızca bilgi verir: gerçek parayla satın alma bağlı değil, düğme yok.

5. **7 günlük giriş takvimi:**
   - Günün karesi hazırsa oyun açılınca takvim kendiliğinden gelir. Mağazanın en üstündeki "Ücretsiz günlük ödül" satırından da açılır.
   - Ödül elle toplanır ve HUD'a uçar. Her tarih için bir kez ödenir (`login:<tarih>` anahtarı).
   - 7. günden sonra takvim başa döner. Bir gün kaçırmak takvimi sıfırlamaz (`loginResetOnMiss` ile değiştirilebilir).
   - **Saat koruması (cihazda):** görülen en geç saat kaydedilir. Saat 10 dakikadan fazla geri alınırsa,
     gerçek zaman o saati geçene kadar ödül açılmaz. Saati ileri alıp geri almak yalnızca gerçekten geçen günleri verir.
     Tam koruma için sunucu saati gerekir (UGS ya da kendi sunucu).
   - 7. günün altın sandığı envantere girer; açma ekranı sistem 7'de.

6. **Günlük ve haftalık görevler:**
   - Çarkın sol üstündeki parşömen düğmesi görev penceresini açar. Rozet, alınmayı bekleyen ödül sayısını gösterir.
   - Her gün 3, her hafta (ISO hafta, pazartesi) 3 görev. Türleri birbirinden farklı. Aynı gün herkese aynı görevler düşer.
   - Türler: kelime bul, bölüm bitir, üç yıldız, bonus kelime, ipucusuz bölüm, ipucu kullan.
   - İlerleme kendiliğinden işler (bölüm bitişi, bonus kelime, ipucu). Ödül elle alınır ve HUD'a uçar.
   - Günlük görevler altın verir. Üçü birden bitince ayrıca **3 elmas**. Haftalık görevler çoğunlukla **elmas** (10–25) verir.
     Böylece elmas para harcamadan da kazanılır.
   - Her ödül görev ve dönem başına bir kez ödenir (`quest:d:<tarih>:<n>`, `quest:w:<hafta>:<n>`).
     Saat geri alınınca görevler geri dönmez.
   - Havuzlar ve ödüller `economy.json` içinde (`dailyQuests`, `weeklyQuests`, `dailyAllAmount`).

7. **Sandıklar:**
   - Mağazadaki "Sandıklarım" bölümünde bronz, gümüş ve altın sandıklar ve sayıları görünür.
     Sandıklar kilometre taşlarından (her 10 bölüm gümüş, her 25 bölüm altın) ve 7. gün ödülünden gelir.
   - "%" düğmesi sandığı açmadan önce içeriği gösterir: her zaman çıkanlar (miktar aralığıyla) ve her çekilişin olasılıkları.
     Olasılıklar ağırlıklardan hesaplanır, toplamları %100'dür.

     | Sandık | Her zaman | Çekiliş | Tablo (olasılık) |
     |---|---|---|---|
     | Bronz | 50–100 altın | 2 | altın 30–80 (%50), ampul (%25), pusula (%15), 1–2 elmas (%10) |
     | Gümüş | 100–200 altın | 3 | altın 50–150 (%40), 1–2 ampul (%20), büyüteç (%15), 1–2 pusula (%10), 2–5 elmas (%15) |
     | Altın | 250–400 altın + 5–10 elmas | 4 | altın 100–300 (%30), 1–2 büyüteç (%20), çekiç (%15), 2–3 ampul (%15), 5–15 elmas (%20) |

   - Açarken sandık sallanır, patlar, ödüller sırayla sayarak gelir. "Topla" onları HUD'a uçurur.
   - Ödüller önce çekilir. Sandığın düşmesi ve ödüllerin verilmesi tek kayıtta birlikte olur (`Wallet.Trade`):
     sandık iki kez açılamaz, ödülsüz de kaybolmaz. Uygulama animasyon sırasında kapansa bile ödüller kayıtlıdır.
   - Sandıklar gerçek parayla satılmıyor. Satılırsa mağaza kuralları gereği olasılıklar satın almadan önce gösterilmeli;
     bu ekran buna hazır.

9. **Görünümler (kozmetik):**
   - Mağazadaki "Görünüm" satırı kıyafet, çanta ve çark sekmeli bir pencere açar.
   - Kıyafet: 5 renk (Gezgin ücretsiz, Orman 600 altın, Okyanus 900 altın, Kraliyet 25 elmas, Kor 40 elmas).
     Kumaş (gövde, kollar, bacaklar) gri bir doku kopyası (`Resources/Tiles/ranger_gray.png`) üstünden boyanır,
     kemer, çizme, bileklik ve ten kendi renginde kalır. Atkının rengi kıyafetle gelir.
   - Çanta: 4 renk (Klasik ücretsiz, Alp 400 altın, Yosun 500 altın, Altın 30 elmas).
   - Çark teması: 5 renk (Klasik ücretsiz, Buz 500 altın, Zümrüt 700 altın, Yakut 20 elmas, Gece 35 elmas).
   - Satın alma ödemeyi ve sahipliği tek kayıtta yapar (`Wallet.Spend`), ürün hemen giyilir. Sahip olunan ürün tekrar satılmaz.
     Sahip olunanlar arasında ücretsiz geçiş yapılır.
   - Görünümler yalnızca süs; oyunu kolaylaştırmaz.
   - Liste, fiyatlar ve renkler `economy.json` içinde (`cosmetics`). Her kategoride ücretsiz bir varsayılan olmak zorunda.
   - Fiyatlar benim önerim; gerçek parayla kozmetik satışı yok.

10a. **Başarımlar ve profil:**
   - Çarkın sağ üstündeki kupa düğmesi profili açar. Rozet, alınmayı bekleyen başarım sayısını gösterir.
   - Profil: biten bölüm, bulunan kelime, üç yıldız, bonus kelime, ipucusuz bölüm, en uzun giriş serisi,
     kazanılan altın ve oyun süresi.
   - 8 kademeli başarım (bölüm, kelime, üç yıldız, bonus kelime, ipucusuz bölüm, giriş serisi, sandık açma,
     görünüm alma). Her başarımın 2–4 kademesi var. İlk kademeler altın, sonrakiler 5–30 elmas verir.
   - İlerleme doğrudan kayıttaki istatistiklerden okunur, ayrıca sayılmaz. Kademeler sırayla ve birer kez
     ödenir (`ach:<id>:<kademe>`). Birden fazla kademeye birden ulaşılırsa sırayla alınır.
   - Sandık açma sayısı bu sürümle tutulmaya başladı; önceden açılan sandıklar sayılmaz.
   - Liste ve ödüller `economy.json` içinde (`achievements`).
   - **Düzeltme:** görev yöneticisi ödül yöneticisinden önce kuruluyordu; gerçek oyunda görev ilerlemesi sayılmıyordu.
     Sıra düzeltildi, bunu yakalayan bir test eklendi.

10b. **Günlük bulmaca, sonsuz mod, etkinlikler:**
   - Üstteki bölüm etiketine (yıldızlı) dokununca "Oyun modları" açılır: Macera, Günlük bulmaca, Sonsuz mod.
   - **Günlük bulmaca:** tarihe göre herkese aynı bölüm. Günde bir kez 100 altın + 2 elmas (`puzzle:<tarih>`).
     Üst üste günlerde seri artar, bir gün kaçarsa sıfırlanır. Aynı gün tekrar oynanabilir, ödül yok.
   - **Sonsuz mod:** canlar bitene kadar rastgele bölümler (bir önceki tekrar gelmez). Her geçilen bölüm 10 altın,
     her 5 bölümde 1 elmas (`endless:<tur>:<n>`). En iyi tur kaydedilir ve gösterilir. Yalnızca telefonda tutulur.
   - Bulmaca ve sonsuz mod maceranın yıldızlarına ve kilitlerine dokunmaz; istatistik, görev ve başarımlara sayılır.
   - **Etkinlikler:** her hafta sonu (cumartesi 00:00 – pazartesi 00:00, yerel saat) bir etkinlik:
     bölüm altını 2 kat, bonus kelime altını 2 kat ya da görev ödülleri 2 kat; tür ISO haftasına göre döner.
     `economy.json` içindeki `events` listesine tarihli etkinlik eklenebilir (`from`, `to`, `kind`, `multiplier` 1–5); tarihli etkinlik hafta sonu etkinliğinin önüne geçer.
     Etkinlik sırasında HUD'un altında kalan süreyle bir şerit görünür. Yalnızca çarpan değişir, ödül anahtarları aynı kalır.
   - Etkinlik saati telefonun saatine bakar; saati ileri almak etkinliği erken açar. Gerçek koruma sunucu saati ister.
   - Liderlik tablosu yok: çevrimiçi servis (UGS Leaderboards veya kendi sunucu) gerekir.

**Test:**
- **Kelime Zirvesi > Ekonomi Testlerini Çalıştır:** 114/114 geçti.
  - Çift ödül yok, eksi bakiye yok, ücretsiz ipucu önce kullanılıyor.
  - Kilometre taşları doğru veriliyor.
  - Kayıt yeniden açılınca bakiye, ipucu, anahtar ve işlem kaydı korunuyor; bozuk kayıt yedekten dönüyor.
  - Büyüteç 3 basamakta birer harf açıyor; çekiç aynı basamağı iki kez çözmüyor; pusula çarktaki harfi buluyor.
  - Mağaza: yetmeyen bakiyede hiçbir şey değişmiyor, ödeme ve ürün birlikte kaydediliyor.
  - Modlar ve etkinlikler: bulmaca herkese aynı, günde bir kez ödeniyor, seri sayılıyor ve kopunca sıfırlanıyor; sonsuz mod aynı bölümü üst üste vermiyor, bölüm başı bir kez ödüyor; hafta sonu etkinliği cumartesi açılıp pazartesi kapanıyor; tarihli etkinlik okunuyor; çarpanlar bölüm altını ve görev ödülüne uygulanıyor.
  - Başarımlar: kademeler sırayla ve bir kez ödeniyor, kayıttan geri geliyor, açılan sandık sayılıyor; bölüm bitişi görevlere ulaşıyor.
  - Görünümler: ücretsiz varsayılan giyili, parası yetmeyen alamıyor, tek kez ödeniyor, sahip olunmayan giyilemiyor, kayıttan geri geliyor.
  - Sandıklar: olasılıklar %100'e eşit, sandık yoksa açılmıyor, açılan sandık tekrar açılmıyor, 400 açılışta miktarlar aralıkta ve her ödül çıkabiliyor.
  - Görevler: bitmeyen görev alınamıyor, alınan görev ikinci kez ödenmiyor, gün ve hafta değişince yenileniyor, saat geri alınınca geri dönmüyor.
  - Takvim: aynı gün ikinci ödül yok, 7 günün ödülleri sırayla geliyor, 7. günden sonra başa dönüyor, saat geri alınınca kilitleniyor.
- Play modunda bölüm 1 bitti, 40 altın uçarak eklendi. 3 ampul kullanıldı, 4.'sü 25 altınla satın alındı.
- Play modunda büyüteç ve pusula ücretsiz haktan, çekiç 90 altınla kullanıldı; mağaza açıldı.
- Play modunda takvim kendiliğinden açıldı, 1. günün 150 altını toplandı.
- Play modunda biten bir günlük görevin 20 altını alındı, haftalık sekmesi elmas ödüllerini gösterdi.
- Play modunda gümüş, altın ve bronz sandık açıldı; olasılık penceresi gösterildi, ödüller HUD'a uçtu.
- Play modunda günlük bulmaca çözüldü (100 altın + 2 elmas, seri 1, macera yıldızları değişmedi); sonsuz modda 1 bölüm geçildi (10 altın), 2. bölümde canlar bitince tur sonu ekranı geldi; maceraya dönüldü. Cumartesi etkinlik şeridi göründü.
- Play modunda bir bölüm bitişi görevleri ilerletti; profil açıldı, "1 görünüm al" başarımının 50 altını alındı.
- Play modunda Okyanus kıyafeti 900 altına, Gece çarkı 35 elmasa alındı; tırmanıcı ve çark renk değiştirdi.

## Sıradaki sistemler ve gerekenler

8. **Gerçek satın alma:**
   - **Unity IAP** paketi kurulacak.
   - **Google Play Console'da ürünler senin tarafından** oluşturulmalı (ürün kimlikleri, fiyatlar).
   - Fiyatlar mağazadan okunacak, kodda fiyat olmayacak.
   - Makbuz doğrulama (yerel + isteğe bağlı sunucu), bekleyen/başarısız/iade durumları, restore purchases.
   - Ürün, mağaza onayı gelmeden verilmeyecek. İşlem kimliğiyle çift verilme engellenecek.
11. **Reklam:** ödüllü reklam isteğe bağlı olacak. Geçiş reklamı yalnızca doğal aralarda ve sınırlı sıklıkta gösterilecek.
    **Reklam SDK'sı ve reklam hesabı gerekiyor.** O gelene kadar reklam düğmesi gösterilmeyecek.

**Bilinen sınır:** kayıt cihazda tutuluyor. Rootlu bir cihazda dosya elle değiştirilebilir. Elmas gibi gerçek
parayla alınan ürünlerin güvencesi için sunucu tarafı doğrulama (sistem 8) gerekir.
