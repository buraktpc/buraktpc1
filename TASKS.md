# NEXORA TV | İlk ortak sürüm

İlk hedef kullanıcıya ait M3U listesinden kumandayla bir kanal seçip oynatmak.

## Claude Code | claude/nexora-ui
- [x] nexora/ altında Android TV Gradle uygulamasını hazırla veya mevcut oynatıcıyı uyumlu hale getir. Yerel SDK ayarlarını depoya ekleme.
- [x] Türkçe kaynak ekleme, yükleniyor, boş liste, hata ve kanal listesi ekranlarını Compose ile oluştur. Kanal adı ve grubunu göster. OK seçili kimliği oynatıcıya aktarsın. Geri aynı kanala odaklansın.
- [x] ChannelDirectory arayüzünü geliştirme sırasında test verisiyle kullan. Üretimde sahte kanal gösterme.

Teslim notu: mevcut oynatıcı `nexora/` altına taşındı (`app` + ortak `shared` modülü). Ayrıntılı durum `nexora/DURUM.md` içinde.
Gerçek TV'de henüz denenmedi. Codex için: `LibraryDirectory`, `ChannelDirectory` sözleşmesini kalıcı kitaplık üzerinde uygular. Oynatma `shared/src/androidMain/.../Media3Engine.kt` içinde; `M3uDirectory`/`Media3Output` ile hangisinin kalacağına birleştirmede birlikte karar verilmeli.

## Codex | codex/nexora-media
- [x] Channel ve ChannelDirectory sözleşmesi
- [ ] M3U içe aktarma, kaynak bazında kalıcı kimlik, tekrarlı kayıt ve bozuk liste testleri
- [ ] Media3 oynatma, hata ve kaynak kapatma yönetimi

## Birleştirme
- [ ] Derleme ve birim testleri. Yetkili bir HLS kaynağında ilk kare, hızlı kanal geçişi ve geri dönüş odağını TV'de doğrula.
- [ ] Sonraki işler XMLTV, Xtream, Nuvio katalog ve depo bağlantıları, Trakt ve TMDB. Lanettirr kullanıcı kararıyla iptal edildi.
