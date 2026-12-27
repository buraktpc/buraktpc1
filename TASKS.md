# NEXORA TV | İlk ortak sürüm

İlk hedef kullanıcıya ait M3U listesinden kumandayla bir kanal seçip oynatmak.

## Claude Code | claude/nexora-ui
- [ ] nexora/ altında Android TV Gradle uygulamasını hazırla veya mevcut oynatıcıyı uyumlu hale getir. Yerel SDK ayarlarını depoya ekleme.
- [ ] Türkçe kaynak ekleme, yükleniyor, boş liste, hata ve kanal listesi ekranlarını Compose ile oluştur. Kanal adı ve grubunu göster. OK seçili kimliği oynatıcıya aktarsın. Geri aynı kanala odaklansın.
- [ ] ChannelDirectory arayüzünü geliştirme sırasında test verisiyle kullan. Üretimde sahte kanal gösterme.

## Codex | codex/nexora-media
- [x] Channel ve ChannelDirectory sözleşmesi
- [ ] M3U içe aktarma, kaynak bazında kalıcı kimlik, tekrarlı kayıt ve bozuk liste testleri
- [ ] Media3 oynatma, hata ve kaynak kapatma yönetimi

## Birleştirme
- [ ] Derleme ve birim testleri. Yetkili bir HLS kaynağında ilk kare, hızlı kanal geçişi ve geri dönüş odağını TV'de doğrula.
- [ ] Sonraki işler XMLTV, Xtream, Nuvio katalog ve depo bağlantıları, Trakt ve TMDB. Lanettirr için ayrı uyumluluk ve lisans incelemesi yap.
