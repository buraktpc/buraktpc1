# Soru modu araçları

`Resources/Quiz/sorular-tr.txt` (cevap, tür, soru) ve `bolumler-tr.txt` (harfler, soru numaraları) buradan üretilir.

1. `elle.tsv`: bu oyun için yazılan sorular (cevap TAB soru). Yeni soru eklemenin en kolay yolu burası.
   `elle-zor.tsv`: daha zor genel kültür soruları (zorluk 2 orta / 3 zor TAB cevap TAB soru).
2. `1_sozluk.py`, `2_soz_ve_siklik.py`: Vikisözlük dökümünden (kaikki.org, tr-extract.jsonl.gz) `aday.json` ve `ham.json` çıkarır.
3. `3_vikiveri.py`, `3_sehirler.py`: il, ülke, para birimi, element ve şehir verisi (`wd/*.json`).
4. `python -X utf8 -I 4_uret.py <veri klasörü> <Resources/Quiz>`: süzer, kolaydan zora sıralar, bölümleri kurar.

İndirilen veriler repoya konmaz. Soru listesi CC BY-SA 4.0 (bkz. `Resources/Quiz/LICENSE-sorular.txt`).
