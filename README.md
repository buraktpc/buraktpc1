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
| Kelime doğrulama (her dil için normalizasyon: İ/ı, Ç Ğ Ö Ş Ü, ä ö ü, ñ, ą ć ę ł ń ó ś ź ż, şapkalı harfler) | ✅ |
| Kelime kulesi: her kelime havada duran kendi platformunda; platformlar kısa merdivenlerle bağlı. Dağcı platformda yürüyüp merdivene geçer ve tırmanır; yalnızca alttan kesintisiz çözülen platformlara çıkar | ✅ |
| Joker harfler: bazı merdivenlerde harf jetonu durur, dağcı geçerken sırt çantasına toplar; çantaya dokununca harf ilgili boş kutucuğa yerleşir | ✅ |
| Süre: her bölümde sayaç (duraklatınca durur), bitişte süre ve en iyi süre, yeni rekor bildirimi | ✅ |
| 5 dünya × 12 bölüm × 9 dil = 540 doğrulanmış bölüm (Karlı Dağlar, Yeşil Orman, Çöl, Volkanik, Gökyüzü Adaları) | ✅ |
| Diller: arayüz varsayılan olarak **Türkçe**; ekstra olarak English, Deutsch, Español, Français, Italiano, Português, Nederlands, Polski. Ayarlar'da tek dil seçimi var: oyun Türkçeyse yalnızca Türkçe kelimeler, İngilizceyse yalnızca İngilizce kelimeler çıkar (9 dilin hepsinde arayüz ve kelimeler aynı dildedir); her dilin kendi ilerlemesi var | ✅ |
| Zorluk eğrisi: öğretici → kolay → orta → zor (çark 4→7 harf, 2→7 basamak, can 5→3, ücretsiz ipucu 3→1) | ✅ |
| İpuçları: harf aç, ilk harf, doğru harf önerisi, kelimeyi tamamla, ekstra can (ücretsiz / altın / reklam) | ✅ |
| Bonus kelimeler (sözlükte olan ama merdivende olmayan kelimeler) altın kazandırır | ✅ |
| Yıldız (hata/ipucu sayısına göre), altın, hazine sandıkları, günlük görevler, 7 günlük giriş ödülü, 11 başarım | ✅ |
| Mağaza: kıyafet, çanta, ekipman, görünüm, çark teması (3D karakterde anında görünür) | ✅ |
| İstatistik, kelime koleksiyonu, ayarlar (müzik/ses/titreşim/dil/grafik kalitesi), ilerleme sıfırlama | ✅ |
| Otomatik kayıt (cihazda), çevrimdışı oynanış | ✅ |
| 3D: gerçek 3D modeller (ağaç, kaya, bitki, çiçek, mantar), gürültüyle üretilmiş arazi ve dağlar, rüzgârda sallanan yapraklar, bulutlu gökyüzü, gökyüzünden görüntü tabanlı aydınlatma, yumuşak gölgeler, bloom (Yüksek kalite), lav akıntıları, uçan adalar | ✅ |
| Dağcı: iskeletli, rigli karakter ve gerçek animasyon klipleri (bekleme, etrafa bakma, tırmanma, sevinme, ağlama, darbe, düşme, kalkma, takla, dans); kıyafet renkleri, bere/şapka, atkı, sırt çantası ve ekipman kemiklere bağlı | ✅ |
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

Diğer diller için sözlükler `dictionary-<dil>` (hunspell) npm paketlerinden alınır:
`node scripts/build-wordlists.mjs <indirme klasörü> <hunspell node_modules>` (`LANGS=de,es` ile
belirli dilleri seçebilirsiniz).

### Yeni dil eklemek

1. `src/core/text.ts`: `Lang` tipine, `LANGS`, `LANG_INFO` ve `ALPHABET`'e dili ekleyin.
2. `scripts/blocklist.mjs` içine engel listesini ekleyin, kelime listelerini üretip `npm run levels` çalıştırın
   (`src/data/levels-<dil>.json` otomatik yüklenir).
3. `src/i18n.ts` içine çeviri bloğunu ekleyin.

## 3D modeller

`public/models/` içindeki modeller [Quaternius](https://quaternius.com) tarafından **CC0** (kamu malı)
lisansıyla yayınlanmıştır: *Universal Animation Library* (karakter ve animasyonlar) ve
*Stylized Nature MegaKit* (doğa modelleri). Mobil için küçültülüp sıkıştırılmıştır
(meshopt + WebP, toplam ~5 MB):

```bash
node scripts/build-assets.mjs <quaternius klasörü>   # climber.glb + nature.glb üretir
```

Ayarlar → Grafik: **Yüksek** (yumuşak gölge, bloom, MSAA) veya **Düşük** (eski/zayıf telefonlar).
İlk açılışta cihaza göre otomatik seçilir.

## Lisanslar

- Kod: proje sahibine ait.
- 3D modeller: CC0 (Quaternius).
- Kelime listeleri türetildikleri kaynakların lisanslarını taşır: hermitdave/FrequencyWords (MIT,
  OpenSubtitles verisi), SCOWL (serbest lisans), hunspell sözlükleri: `dictionary-de` ve `dictionary-it`
  GPL, `dictionary-es`/`-fr`/`-pt`/`-nl`/`-pl` MPL/LGPL/BSD. Yayından önce mağaza politikanıza uygun
  olduğunu kontrol edin.

## Proje yapısı

```
src/core/     saf oyun mantığı (merdiven, metin, kayıt, katalog, ilerleme) – UI'dan bağımsız, test edilir
src/three/    3D sahne: stage (kamera/ışık/gökyüzü/efektler), environment (arazi + 5 dünya), assets (model yükleme), ladder, climber
src/ui/       DOM arayüzü: harf çarkı, ekranlar, yardımcılar
src/app/      oyun akışı (game.ts), ekonomi (rewards.ts), reklam arayüzü
tests/        vitest birim testleri;  scripts/e2e.mjs  Playwright uçtan uca test
android/ ios/ Capacitor yerel projeleri
```
