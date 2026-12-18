# Kelime Zirvesi / Word Summit

Dikey ekranlı (9:16), 3D bir kelime merdiveni macera bulmacası. Harf çarkındaki harfleri
birleştirerek kelimeleri bul. Her doğru kelime merdivene bir basamak ekler, dağcı da
zirveye tırmanır. Android ve iOS için Capacitor ile paketlenir, tarayıcıda da oynanır.

## Hızlı başlangıç

```bash
npm install
npm run dev          # http://localhost:5173 (telefonda aynı ağdan açılabilir)
npm test             # birim testleri: bölüm doğrulama, Türkçe karakter, merdiven mantığı, kayıt
npm run e2e          # (dev sunucusu açıkken) tarayıcıda otomatik oynanış testi, 3 ekran boyutu
npm run build        # dist/ klasörüne production build
```

### Mobil derleme (Capacitor)

```bash
npm run build && npx cap sync
npx cap open android   # Android Studio → Run / Build APK-AAB
npx cap open ios       # Xcode (macOS) → Run / Archive
```

İki platform da yalnızca dikey ekrana kilitli.

## Neler var

| Alan | Durum |
|---|---|
| Ana menü, bölüm haritası, bölüm tamamlama | ✅ çalışıyor |
| Harf çarkı: sürükleme **ve** tek tek dokunup ✓ ile gönderme, geri sürükleyince silme, karıştırma, silme | ✅ |
| Kelime doğrulama (TR/EN normalizasyonu: İ/ı, Ç Ğ Ö Ş Ü, noktalama, şapkalı harfler) | ✅ |
| Merdiven: kelime başına bir basamak; dağcı yalnızca alttan kesintisiz çözülen basamaklara tırmanır | ✅ |
| 5 dünya × 12 bölüm × 2 dil = 120 doğrulanmış bölüm (Karlı Dağlar, Yeşil Orman, Çöl, Volkanik, Gökyüzü Adaları) | ✅ |
| Zorluk eğrisi: öğretici → kolay → orta → zor (çark 4→7 harf, 2→7 basamak, can 5→3, ücretsiz ipucu 3→1) | ✅ |
| İpuçları: harf aç, ilk harf, doğru harf önerisi, kelimeyi tamamla, ekstra can (ücretsiz / altın / reklam) | ✅ |
| Bonus kelimeler (sözlükte olan ama merdivende olmayan kelimeler) altın kazandırır | ✅ |
| Yıldız (hata/ipucu sayısına göre), altın, hazine sandıkları, günlük görevler, 7 günlük giriş ödülü, 11 başarım | ✅ |
| Mağaza: kıyafet, çanta, ekipman, görünüm, çark teması (3D karakterde anında görünür) | ✅ |
| İstatistik, kelime koleksiyonu, ayarlar (müzik/ses/titreşim/dil), ilerleme sıfırlama | ✅ |
| Otomatik kayıt (cihazda), çevrimdışı oynanış | ✅ |
| 3D: prosedürel dünyalar, gölgeler, sis, kar/kıvılcım/ateş böceği parçacıkları, animasyonlu dağcı (bekleme, etrafa bakma, tırmanma, sevinme, üzülme, kayma, düşme, zirve kutlaması), konfeti | ✅ |
| Ses: tamamen sentezlenmiş efektler ve her dünyaya özgü ortam müziği (dosya yok) | ✅ |

### Gerçek servise bağlanması gerekenler

Bunlar oyunda uçtan uca çalışıyor ama arka planda gerçek bir servis yerine yer tutucu kullanılıyor:

- **Ödüllü reklam:** `src/app/ads.ts` içinde 3 saniyelik simüle reklam. AdMob veya LevelPlay için
  `AdService` arayüzünü uygulamak yeterli.
- **Bulut kayıt:** İlerleme cihazda otomatik kaydedilir. Ayarlar'daki **kayıt kodu** (sağlama toplamlı)
  ile başka cihaza taşınabilir. Play Games / iCloud / Firebase için `src/core/save.ts` içindeki
  `CloudProvider` arayüzü hazır.
- **Titreşim:** `navigator.vibrate` Android'de çalışır, iOS WebView'da çalışmaz. iOS için
  `@capacitor/haptics` eklenebilir.

## Kelime ve bölüm hattı

```
wordlists/<dil>-dict.txt     kabul edilen kelimeler (bonus doğrulama)
wordlists/<dil>-common.txt   sık kullanılan kelimeler (merdiven hedefleri)
scripts/build-wordlists.mjs  listeleri kaynaklardan üretir (aşağıya bakın)
scripts/generate-levels.mjs  deterministik bölüm üretici → src/data/levels-<dil>.json
scripts/blocklist.mjs        uygunsuz/hassas kelime filtresi
```

Bölümler rastgele değildir: önceden üretilip JSON olarak gelir. Testler her bölüm için şunları
otomatik kontrol eder:

- Her hedef kelime çark harflerinden kurulabiliyor mu?
- Kelimeler sözlükte var mı?
- Komşu basamaklar ortak harf paylaşıyor mu?
- Bölümler arasında kelime tekrarı var mı?
- Engelli kelime var mı?
- Zorluk artıyor mu?

Kaynaklar: Türkçe sözlük başlıkları (CanNuhlar/Turkce-Kelime-Listesi), İngilizce SCOWL
(`wordlist-english`), sıklık listeleri (hermitdave/FrequencyWords, OpenSubtitles 2018).
Listeleri yeniden üretmek için bu dosyaları bir klasöre indirip
`node scripts/build-wordlists.mjs <klasör>` ve ardından `npm run levels` çalıştırın.

### Yeni dil eklemek (DE / ES / FR)

1. `src/core/text.ts`: `Lang` tipine ve `ALPHABET`'e dili ekleyin.
2. Kelime listelerini üretin, `generate-levels.mjs` içine dili ekleyin.
3. `src/core/levels.ts` içine JSON'u kaydedin.
4. `src/i18n.ts` içine çeviri bloğunu ekleyin.

## Proje yapısı

```
src/core/     saf oyun mantığı (merdiven, metin, kayıt, katalog, ilerleme) – UI'dan bağımsız, test edilir
src/three/    3D sahne: stage (kamera/ışık/parçacık), environment (5 dünya), ladder, climber, textures
src/ui/       DOM arayüzü: harf çarkı, ekranlar, yardımcılar
src/app/      oyun akışı (game.ts), ekonomi (rewards.ts), reklam arayüzü
tests/        vitest birim testleri;  scripts/e2e.mjs  Playwright uçtan uca test
android/ ios/ Capacitor yerel projeleri
```
