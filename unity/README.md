# Kelime Zirvesi – Unity sürümü

Durum: **Aşama 4 bitti; görsel yenileme ve ekonominin ilk üç sistemi (cüzdan, bölüm ödülleri, ücretsiz ipucu envanteri) eklendi.** Ekonomi planı ve durumu: [`ECONOMY.md`](ECONOMY.md).
Bu klasör yeni bir Unity projesine kopyalanacak şekilde hazırlanıyor (`Assets/KelimeZirvesi`).

## Aşama 1 – Analiz (mevcut durum)
- Repoda bir Unity projesi yoktu. Çalışan oyun, web sürümüdür (Vite + TypeScript + Three.js, Capacitor ile Android/iOS).
- Web sürümünde çalışanlar: harf çarkı, 9 dil × 60 doğrulanmış bölüm, kat kat merdiven kulesi, joker harfler, sırt çantası,
  süre/rekor, ipuçları, mağaza, görevler, giriş ödülü, başarımlar, istatistik, koleksiyon, ayarlar, kayıt kodu.
- 3D varlıklar: Quaternius CC0 karakter (16 animasyon) ve doğa paketi (47 model).
- Bu ortamda Unity Editor kurulu değil. Unity tarafındaki kod burada derlenip test edilebiliyor,
  ama sahne, prefab ve görüntü kontrolü için Unity'nin açık olduğu bir bilgisayar gerekiyor.

## Aşama 2 – Kelime motoru (bitti, 14/14 test geçti)
`Assets/KelimeZirvesi/Scripts/Core` (motor bağımsız C#, `unity/CoreTests` ile `dotnet test`):
- `TextUtil`: 9 dilin alfabesi, Türkçe İ/ı ve I/i dönüşümü (kültür verisi olmayan cihazlarda da doğru), aksan sadeleştirme.
- `LadderGame`: çark modu: hedef/bonus/tekrar/kısa/yanlış, can, sıralı tırmanma, ipuçları, joker harf yerleştirme, yıldız.
- `ClassicLadder`: ayrı mod olan **tek harf değiştirmeli** klasik kelime merdiveni (BFS ile çözüm, par, ipucu).
- `Levels`: JSON bölüm verisi + otomatik doğrulayıcı (harf yeterliliği, bağlantı, tekrar). Gönderilen 540 bölümün hepsi geçiyor.
- `SaveData/SaveStore`: kayıt; web kayıt kodları (KZ1) Unity'de de açılıyor. Altın, elmas, yıldız, görünüm, ayar, görevler.
- `Rewards`, `Progression`, `Catalog`: ekonomi, günlük görev, giriş takvimi, başarımlar, sandıklar, mağaza.

## Aşama 3 – Harf çarkı (bitti, Unity'de denendi)
- `Core/WheelInput`: sürükleyerek kelime kurma, geri kayınca son harfi silme, dokunarak tek tek harf seçme
  (son harfe dokununca silinir, ortadaki onay düğmesiyle gönderilir), karıştırma, dokunma alanı hesabı. 6 yeni test.
- `Core/Strings` + `Resources/Strings`: web sürümünün 9 dildeki arayüz metinleri.
- `UI/LetterWheel` (UI Toolkit): harf kutuları, harfler arası turuncu çizgi, parmağı izleyen çizgi, seçilince büyüme,
  yanlışta titreme, doğruda zıplama, ipucu harfini sarı gösterme.
- `UI/PortraitRoot`: 1080x1920 referanslı ölçekleme (genişliğe göre), Safe Area, üst %10 / orta %55 / alt %35 bölgeleri,
  yalnızca dikey yön.
- `Game/WheelPlayScreen`: gerçek bölümlerle oynanan test ekranı. Ortada merdiven şimdilik kutu satırları (Aşama 4'te 3D kule gelecek),
  can, ipucu, karıştır, bölüm sonu ve kaybetme penceresi, harf sesleri.
- Menü: **Kelime Zirvesi > Çark Test Sahnesini Kur** sahneyi, ikonları, sesleri ve dikey ayarları tek tıkla kurar.
- UGUI Canvas yerine UI Toolkit kullanıldı: Unity 6'nın yerleşik arayüzü, aynı "Scale With Screen Size 1080x1920" ayarına sahip.
- Eksik: titreşim (Aşama 9), Android'de gerçek cihaz testi.

## Aşama 4 – 3D kule, karakter, kamera (bitti, Unity'de denendi)
Web sürümündeki `src/three/ladder.ts`, `climber.ts` ve `stage.ts` Unity'ye taşındı (`Scripts/World`):
- `Tower3D`: her kelime için kar kaplı, buz sarkıtlı kaya çıkıntısı; önünde 3D harf taşları (boş: koyu, ipucu: krem,
  bulunan: yeşil, açılırken dönüp parlıyor; aktif basamak nefes alıyor, yanlışta sallanıyor), aralarda sırayla sağa sola
  geçen ahşap merdivenler, arkada sisli kaya sütun, zirvede dalgalanan bayrak ve sandık. Dokular dünya ölçüsünde döşeniyor.
- `Climber`: Animator'lı maceracı. Yürüme, merdivene adım, tırmanma, sevinme, yanlışta sendeleme, canlar bitince düşüp
  başında yıldızlar dönmesi, zirvede dans. Kelime bulununca ardışık çözülmüş basamaklar boyunca tırmanıyor.
- `WorldStage`: kule genişliğini ekrana sığdıran, karakteri yumuşakça takip eden dikey kamera. Görüntü HUD ile çark
  arasındaki boşluğa ortalanıyor (projeksiyon kaydırma). Tırmanırken merdiven sesleri, arka planda rüzgâr.
- `WheelPlayScreen`: `stage` atanmışsa 3D dünyayı kullanıyor, atanmamışsa Aşama 3'teki 2D satırlara dönüyor.
- Karakter (`Editor/KZWorldSetup`): Quaternius gövdesi + Ranger kıyafeti aynı iskelete yeniden bağlanıyor. Gövdenin
  kıyafetten taşan kısımları kesilip yalnızca baş, boyun ve eller bırakılıyor. Üstüne kürk şapka, gözlük, kırmızı atkı ve
  yatak rulolu deri sırt çantası takılıyor (sanat yönü). Animasyon kütüphanesinde merdiven tırmanma klibi olmadığı için
  `Climb_Ladder_Loop` insansı kas eğrileriyle kodla üretiliyor.
- Görünüm: gün batımı HDRI gökyüzü, sıcak güneş ve yumuşak gölge, şeftali rengi sis, karlı zemin, KayKit ağaç ve kayalar.
  Poly Haven kaya ve kar dokularının gri ve parlak kopyaları üretiliyor.
- Düzeltme: `Male_Peasant` gibi el kemiği olmayan kıyafetler artık Humanoid avatar hatası vermiyor
  (kıyafetler avatarsız Generic olarak alınıyor).
- Menü: **Kelime Zirvesi > Kule Oyun Sahnesini Kur** malzemeleri, karakter prefab'ını, Animator'ı ve
  `Scenes/Game.unity` sahnesini tek tıkla kurar (`Generated/` klasörüne yazar, sahneyi Build listesinde ilk sıraya koyar).
- Eksik: joker harfler ve özel basamaklar (Aşama 7), kar taneleri ve konfeti (Aşama 9), farklı dünyaların temaları (Aşama 8).

### Unity'de deneme
1. Unity Hub > New project > Unity 6 > **Universal 3D** (6000.7'de: URP boş şablonu).
2. Bu repodaki `unity/Assets/KelimeZirvesi` klasörünü projenin `Assets` klasörüne kopyala.
3. Menüden **Kelime Zirvesi > Kule Oyun Sahnesini Kur** (yalnızca çark için: **Çark Test Sahnesini Kur**),
   Game penceresinde **1080x1920** çözünürlüğünü ekle, Play.
4. Telefonda denemek için: **Kelime Zirvesi > Android Test APK Oluştur** (`Editor/KZBuild`). IL2CPP, ARM64,
   Android 8.0+, Unity'nin hata ayıklama anahtarıyla imzalı test APK'sı `Builds/Android/KelimeZirvesi.apk` olarak çıkar
   (ilk build ~11 dk, ~42 MB). Mağaza için değil: Play Store AAB ve kendi imza anahtarını ister.

## Görsel yenileme (Aşama 5'in ilk parçası)
- Oyunun kendi arayüz görselleri (`Resources/UI`, üretim kodu bize ait, CC0): parlak kabartmalı hap ve buton zeminleri,
  harf jetonları (krem, turuncu seçili, altın ipucu), buzlu cam çark, kalp, yıldız, altın, elmas ve sandık ikonları, ödül kartı.
  UI Toolkit'te 9-slice ile ölçekleniyor.
- Yazı tipi: Baloo 2'nin değişken dosyasından üretilen sabit **ExtraBold** kopyası (`Fonts/Baloo2-ExtraBold.ttf`, OFL),
  konturlu ve gölgeli yazılar.
- Kuledeki harf taşları Word Tiles dokularıyla çiziliyor: boş = mavi cam, ipucu = beyaz, bulunan = altın. Köşeler saydam kesiliyor.
- Hafif post-processing: nötr ton eşleme, yumuşak bloom, biraz doygunluk ve vinyet.
- Menü: **Kelime Zirvesi > Görünümü Güncelle** (sahne kurulumunun sonunda da çalışıyor).
- Düzeltme: Android build'de `CreatePrimitive` çarpışma bileşeni eklemeye çalışıp hata veriyordu; kule parçaları artık
  Unity'nin yerleşik mesh'leriyle çarpışmasız kuruluyor.

## iPhone (kod hazır, henüz Mac'te derlenmedi)
- `Plugins/iOS/KZBridge.swift`: iCloud kaydı, StoreKit 2 ile elmas satışı ve AdMob ödüllü video. `Scripts/Game/AppleBridge` üzerinden
  Android köprüsüyle aynı komutları kullanır; mağaza ve bulut ekranlarının kodu ortaktır.
- `Editor/KZAppleBuild`: iOS Build Support modülüyle Windows'ta Xcode projesini üretir (`Builds/iOS/KelimeZirvesi`).
  `KZ_IOS_ADMOB_APP` ve `KZ_IOS_REWARDED_UNIT` verilmezse Google'ın test reklamları kullanılır; `KZ_IOS_STORE=1` gerçek kimlikleri şart koşar.
- Uygulamaya çevirmek için Xcode 26.2 veya üstü olan bir Mac (ya da bulut Mac) ve Apple Developer hesabı gerekir.
- Cihazda denenecekler: iCloud ile silip yükleme, sandbox satın alma, test reklamı, çentikli ekran.

## Sonraki aşamalar
5. Oyun ekranı ve arayüz: **yalnızca dikey 9:16**, referans 1080×1920, Safe Area; üst %10 HUD, orta %55 dünya, alt %35 çark.
6. Bölüm verisi + Unity içi **Level Editor** (oluştur, doğrula, hatalıyı kaydetme, toplu içe/dışa aktar).
7. Özel basamaklar (joker, altın, buzlu, sandık, çift ödül…) ve güçlendirmeler.
8. Harita, dünyalar, ilerleme. 9. Efekt, ses, optimizasyon. 10. Test ve Android build.

## Sanat yönü (kullanıcının referans görselleri)
Dikey gün batımı/kar paleti; sisli kaya kulesine yaslanan ahşap merdiven; gözlüklü kürk şapkalı, kırmızı atkılı,
kahverengi deri sırt çantalı maceracı. Görseller yön için kullanılıyor; birebir kopyalanmıyor.
Özgün, riglenmiş bir karakter modeli için bir 3D sanatçı ya da model üretim aracı gerekir. O gelene kadar
CC0 rigli karakter bu kıyafet çizgisinde giydirilecek.
