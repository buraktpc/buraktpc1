# Kelime Zirvesi: ekonomi, ödül ve mağaza planı

Durum: **1–4. sistemler bitti ve test edildi** (cüzdan, bölüm ödülleri, ücretsiz ipucu envanteri, ipuçları + oyun içi mağaza).
Sıradaki sistem 5: günlük giriş takvimi.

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
| DailyRewardManager | mevcut `Progression` giriş takvimi + yeni 7 günlük ödül listesi | sistem 5 |
| DailyQuestManager, WeeklyQuestManager | mevcut günlük görevler + haftalık havuz | sistem 6 |
| ChestManager | sandıklar envanterde birikiyor (`chest:silver`, `chest:gold`) | sistem 7 (açma ekranı) |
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
| Günlük giriş | 150 altın (sistem 5) |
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

**Test:**
- **Kelime Zirvesi > Ekonomi Testlerini Çalıştır:** 40/40 geçti.
  - Çift ödül yok, eksi bakiye yok, ücretsiz ipucu önce kullanılıyor.
  - Kilometre taşları doğru veriliyor.
  - Kayıt yeniden açılınca bakiye, ipucu, anahtar ve işlem kaydı korunuyor; bozuk kayıt yedekten dönüyor.
  - Büyüteç 3 basamakta birer harf açıyor; çekiç aynı basamağı iki kez çözmüyor; pusula çarktaki harfi buluyor.
  - Mağaza: yetmeyen bakiyede hiçbir şey değişmiyor, ödeme ve ürün birlikte kaydediliyor.
- Play modunda bölüm 1 bitti, 40 altın uçarak eklendi. 3 ampul kullanıldı, 4.'sü 25 altınla satın alındı.
- Play modunda büyüteç ve pusula ücretsiz haktan, çekiç 90 altınla kullanıldı; mağaza açıldı.

## Sıradaki sistemler ve gerekenler

5. **Günlük giriş takvimi:** 7 kart, elle toplama.
   - Cihaz saati geri alınırsa ödül verilmez: son görülen tarih saklanır, geri giden saat reddedilir.
   - Kesin doğrulama için sunucu saati gerekir (UGS veya kendi sunucu).
6. **Günlük ve haftalık görevler:** otomatik ilerleme, Wallet ile ödül.
7. **Sandıklar:** bronz, gümüş ve altın sandık açma animasyonu. Olasılıklar ekranda açıkça gösterilecek.
   Sandıklar parayla satılırsa mağaza kurallarına uyulacak.
8. **Gerçek satın alma:**
   - **Unity IAP** paketi kurulacak.
   - **Google Play Console'da ürünler senin tarafından** oluşturulmalı (ürün kimlikleri, fiyatlar).
   - Fiyatlar mağazadan okunacak, kodda fiyat olmayacak.
   - Makbuz doğrulama (yerel + isteğe bağlı sunucu), bekleyen/başarısız/iade durumları, restore purchases.
   - Ürün, mağaza onayı gelmeden verilmeyecek. İşlem kimliğiyle çift verilme engellenecek.
9. **Karakter ve kozmetik:** kıyafet, çanta, merdiven ve çark temaları. Yalnızca görünüm, oynanışa etkisi yok.
10. **Etkinlikler, başarımlar, profil, günlük bulmaca, sonsuz mod.** Liderlik tablosu için çevrimiçi servis gerekir
    (UGS Leaderboards); o kurulmadan yalnızca yerel rekor gösterilecek.
11. **Reklam:** ödüllü reklam isteğe bağlı olacak. Geçiş reklamı yalnızca doğal aralarda ve sınırlı sıklıkta gösterilecek.
    **Reklam SDK'sı ve reklam hesabı gerekiyor.** O gelene kadar reklam düğmesi gösterilmeyecek.

**Bilinen sınır:** kayıt cihazda tutuluyor. Rootlu bir cihazda dosya elle değiştirilebilir. Elmas gibi gerçek
parayla alınan ürünlerin güvencesi için sunucu tarafı doğrulama (sistem 8) gerekir.
