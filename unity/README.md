# Kelime Zirvesi – Unity sürümü

Durum: **Aşama 2 bitti; Aşama 3 (harf çarkı) kodu yazıldı, mantığı test edildi, Unity içinde henüz denenmedi.** 3D sahne ve karakter henüz yok.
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

## Aşama 3 – Harf çarkı (kod hazır, Unity'de denenmedi)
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

### Unity'de deneme
1. Unity Hub > New project > Unity 6 > **Universal 3D**.
2. Bu repodaki `unity/Assets/KelimeZirvesi` klasörünü projenin `Assets` klasörüne kopyala.
3. Menüden **Kelime Zirvesi > Çark Test Sahnesini Kur**, Game penceresinde **1080x1920** çözünürlüğünü ekle, Play.

## Sonraki aşamalar
4. 3D: merdiven kulesi (kaya kule + ahşap merdiven, sis), karakter (yürüme/tırmanma/düşme/sevinme), dikey takip kamerası.
5. Oyun ekranı ve arayüz: **yalnızca dikey 9:16**, referans 1080×1920, Safe Area; üst %10 HUD, orta %55 dünya, alt %35 çark.
6. Bölüm verisi + Unity içi **Level Editor** (oluştur, doğrula, hatalıyı kaydetme, toplu içe/dışa aktar).
7. Özel basamaklar (joker, altın, buzlu, sandık, çift ödül…) ve güçlendirmeler.
8. Harita, dünyalar, ilerleme. 9. Efekt, ses, optimizasyon. 10. Test ve Android build.

## Sanat yönü (kullanıcının referans görselleri)
Dikey gün batımı/kar paleti; sisli kaya kulesine yaslanan ahşap merdiven; gözlüklü kürk şapkalı, kırmızı atkılı,
kahverengi deri sırt çantalı maceracı. Görseller yön için kullanılıyor; birebir kopyalanmıyor.
Özgün, riglenmiş bir karakter modeli için bir 3D sanatçı ya da model üretim aracı gerekir. O gelene kadar
CC0 rigli karakter bu kıyafet çizgisinde giydirilecek.
