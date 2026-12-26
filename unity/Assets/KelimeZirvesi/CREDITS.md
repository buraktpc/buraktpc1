# Üçüncü taraf varlıklar

Hepsi ücretsiz ve **CC0 1.0 (kamu malı)** lisanslı: ticari kullanım serbest, atıf zorunlu değil.
Paketlerin çoğu gameassets.tr kataloğundan bulundu ve üreticilerin itch.io sayfalarından indirildi; Poly Haven varlıkları resmi API'sinden alındı.
Bu klasöre yalnızca yeniden dağıtımına izin verilen (CC0) paketler kondu; repo herkese açık olduğu için "yeniden dağıtılamaz" lisanslı ücretsiz paketler alınmadı.

| Klasör | Paket | Üretici | Not |
|---|---|---|---|
| `Art/ThirdParty/QuaterniusOutfits` | Modular Character Outfits – Fantasy (Standard) | Quaternius (quaternius.itch.io) | Ranger ve Peasant kıyafetleri (FBX). İskelet, karakterin kullandığı Universal Animation Library iskeletiyle aynı. Dokular mobil için 4096 → 1024 küçültüldü. |
| `Art/ThirdParty/WordTiles` | Word Games Graphics Pack | Chequered Ink (ci.itch.io) | Yalnızca boş harf taşları alındı. Harfler oyun içinde yazı tipiyle basılıyor, böylece Ç Ğ İ Ö Ş Ü ve diğer dillerin harfleri de çalışıyor. |
| `Art/ThirdParty/CartoonUI` | Cartoon UI Pack | Chequered Ink (ci.itch.io) | Beyaz, sarı ve turuncu setler (buton, panel, kalp, yıldız, simge). |
| `Art/ThirdParty/QuaterniusCharacters` | Universal Base Characters (Standard) | Quaternius | Yüzlü temel karakter (erkek/kadın), göz ve saç modelleri (kafa kemiğine bağlı). |
| `Art/ThirdParty/QuaterniusAnimations` | Universal Animation Library 1 + 2 (Standard) | Quaternius | 120+130 animasyon: yürüme, tırmanma, ClimbUp_1m, düşme, sevinç, Chest_Open… Humanoid olarak tüm karakterlere uyar. |
| `Art/ThirdParty/QuaterniusProps` | Fantasy Props MegaKit (Standard) | Quaternius | Sandık, altın, anahtar, fener, meşale, halat, kazma, bayrak, fıçı… (26 parça). |
| `Art/ThirdParty/KayKitForest` | KayKit Forest Nature Pack (Free) | Kay Lousberg (kaylousberg.itch.io) | Stilize ağaç, çalı, kaya, çimen (105 model, tek doku atlası). |
| `Art/ThirdParty/Skies/Panoramas` | Cloudy Skyboxes | Screaming Brain Studios | 6 panorama gökyüzü (03, 04, 07, 17, 22, 23). |
| `Art/ThirdParty/Textures/Ice` | Photorealistic Texture Pack 1 | Screaming Brain Studios | Buz dokuları (512 px). |
| `Art/ThirdParty/Skies/HDRI` | snow_field_2, kloofendal_48d, syferfontein_1d, qwantani_dusk_2, kloppenheim_06, qwantani_sunset (puresky, 2K) | Poly Haven (polyhaven.com) | Dünya başına gökyüzü ve görüntü tabanlı ışık. |
| `Art/ThirdParty/Textures/PolyHaven` | snow_02, rock_face, cliff_side, brown_planks_04, mossy_rock, coast_sand_01, dark_rock, bark_brown_02 (1K) | Poly Haven | Renk, normal (OpenGL) ve pürüzlülük haritaları. |
| `Art/ThirdParty/KayKitAdventurers` | KayKit Adventurers 2.0 (Free) | Kay Lousberg | 6 stilize maceracı karakter (ortak Rig_Medium iskeleti), temel animasyonlar ve birkaç eşya. CC0. |
| `Audio/Sfx` | 400+ Sounds Pack | Chequered Ink (ci.itch.io) | Seçilmiş 47 ses, mono OGG'ye çevrildi (`letter_1..9` = Match Three ksilofon notaları). |

| `Resources/UI` | Oyunun kendi arayüz görselleri (butonlar, jetonlar, kart, altın, elmas, sandık, kalp, yıldız) | Kelime Zirvesi (kodla üretildi) | CC0. |
| `Resources/Tiles` | Word Tiles Graphics Pack'ten 4 taş (yukarıdaki satırla aynı paket) | Chequered Ink | Kuledeki 3D harf taşlarının yüzü. `flag.png` (zirve bayrağı) oyunun kendi görseli, kodla üretildi, CC0. |

Web sürümündeki modeller (Quaternius Universal Animation Library ve Stylized Nature MegaKit) de CC0'dır, bkz. `public/models/LICENSE.txt`.

## CC0 olmayan ama yeniden dağıtılabilen

| Klasör | Paket | Üretici | Lisans | Not |
|---|---|---|---|---|
| `Art/ThirdParty/GameIcons` | game-icons.net (39 ikon, 256 px beyaz PNG'ye çevrildi) | Lorc, Delapouite, Skoll, Zeromancer (game-icons.net) | CC BY 3.0, **oyunun künye ekranında isim verilmeli** | Joker, güçlendirici, sandık, ayar, menü ikonları. |
| `Fonts` | Nunito, Baloo 2 (Google Fonts; `Baloo2-ExtraBold.ttf` değişken dosyadan wght=800 ile üretilen kopya) | The Nunito Project Authors, The Baloo 2 Project Authors | SIL Open Font License 1.1 (`OFL-*.txt`) | Türkçe dahil 9 dilin tüm harflerini içeriyor (kontrol edildi). Fredoka Türkçe ğ/ş/İ içermediği için alınmadı. |

## Soru modu

`Resources/Quiz/` içindeki soru listesi **CC BY-SA 4.0** lisanslıdır: tanım, atasözü, deyim, zıt ve eş anlamlı soruları Vikisözlük'ten (tr.wiktionary.org katkıcıları) alındı, süzüldü, kısaltıldı ve soru biçimine getirildi. İl, ülke, para birimi ve element bilgileri Vikiveri'den (CC0). `Tools/sorular/elle.tsv` içindeki sorular bu oyun için yazıldı. Oyunda kaynak Ayarlar ekranında yazar.
