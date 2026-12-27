# NEXORA TV | Android TV ve Google TV

Bu dal oynatıcıya ayrıldı. Önce TASKS.md dosyasını oku. Yerel değişiklikleri koru. Başka bir proje açıksa temiz bir Git worktree kullan.

- Ortak taban nexora/integration. Arayüz için claude/nexora-ui, medya için codex/nexora-media kullan. Değişiklikleri nexora/integration hedefine inceleme için gönder. main, gh-pages ve oyun dallarını değiştirme.
- Android proje kökü nexora/. Önce varsa yerel oynatıcı projesinin yapısını incele. Mevcut dosyaları ezme. Kotlin, Compose for TV ve Media3 kullan.
- Channel ve ChannelDirectory ortak sözleşmesini koru. Kaynak URL'leri, kullanıcı bilgileri ve anahtarlar ekran modellerine, günlüklere, test verilerine veya Git'e girmesin.
- Her teslimde yapılan değişikliği, çalıştırılan testleri ve açık kalan noktaları belirt. Gerçek cihaz sonucu ile örnek veri testini ayrı raporla.
