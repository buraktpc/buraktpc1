# NEXORA TV durum tablosu

Durumlar: **Var** = kod ve otomatik test var · **Cihazda denenmedi** = kod var, gerçek TV'de doğrulanmadı · **Yok** = başlanmadı.

| Şartname | Durum |
|---|---|
| 3 Menü, kumanda gezinmesi, odak hatırlama | Var. Menü sırası/gizleme ve tuş özelleştirme yok |
| 4-5 Tasarım, ana sayfa, satır sırası/gizleme/adlandırma | Var. Hazır temalar, dinamik vurgu rengi yok |
| 6 M3U, Xtream, XMLTV, kaynak durumu | Var. Yerel dosya seçme, otomatik aralık seçimi, kategori düzenleme yok |
| 6+ MAC portalı | Var (canlı TV). Portal film arşivi yok |
| 7 Kanal listesi, şimdi/sırada, akış, catch-up | Var. Zaman çizelgesi ızgarası, kayıt, timeshift, hatırlatıcı yok |
| 9 Film/dizi ayrıntısı, bölümler, sonraki bölüm | Var. Oyuncu fotoğrafı, jenerik atlama yok |
| 10 Stremio eklentileri, Nuvio depoları | Var. Yalıtılmış QuickJS. Gerçek depolarla denenmedi; sağlayıcı ayar ekranı yok |
| 11 TMDB | Var. Gerçek anahtarla denenmedi |
| 12 Trakt: cihaz kodu, izleme listesi, scrobble, çevrimdışı kuyruk | Var. Gerçek hesapla denenmedi. Kişisel listeler, puan verme, takvim yok |
| 14 Oynatıcı (Media3) | Cihazda denenmedi |
| 15 Arama | Var. Sesli arama, yazım hatası toleransı, EPG araması yok |
| 28 Kanal adı temizleme ve birleştirme | Var. Geri alınabilir ayar |
| 8, 13, 16, 22-27, 29-34 | Yok |
| Lanettirr | Kapsam dışı (kullanıcı iptal etti) |
| iPhone | Yok. Ortak kod `shared/` içinde; iOS hedefi ve oynatıcısı eklenmeli |

## Yapı
- `app/`: Android giriş noktası ve `tv.nexora.core` ortak sözleşmesi.
- `shared/`: Compose arayüzü, veri katmanı, `PlayerEngine` sözleşmesi. Android oynatıcısı: `androidMain/.../Media3Engine.kt`.
- `plugin-runtime/`: Nuvio sağlayıcılarının kullandığı JS modülleri. Değişince `npm install && npm run build`.

## Derleme
`local.properties` içine `sdk.dir` yazın. `./gradlew :app:assembleDebug` · testler: `./gradlew :shared:jvmTest :app:testDebugUnitTest` · ekran görüntüleri `shared/build/screens`.
