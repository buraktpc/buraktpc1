package tv.nexora.data

data class CleanName(val title: String, val year: Int?, val quality: String?, val country: String?) {
    /** Aynı kanalın/filmin farklı yayınlarını gruplayan anahtar. */
    val mergeKey get() = fold(title) + (year?.let { "|$it" } ?: "")
}

/** Türkçe karakterleri ve büyük/küçük harfi eşitler. */
fun fold(text: String): String = buildString(text.length) {
    for (c in text) append(
        when (c) {
            'İ', 'I', 'ı', 'î', 'Î' -> 'i'
            'Ş', 'ş' -> 's'
            'Ğ', 'ğ' -> 'g'
            'Ç', 'ç' -> 'c'
            'Ö', 'ö' -> 'o'
            'Ü', 'ü', 'û', 'Û' -> 'u'
            'â', 'Â' -> 'a'
            else -> c.lowercaseChar()
        },
    )
}

object NameCleaner {
    private val country = Regex("""^\s*(?:[\[(|]\s*([A-Z]{2,3})\s*[\])|]|([A-Z]{2,3})\s*[|:]|([A-Z]{2})\s+-)\s*""")
    private val year = Regex("""[(\[]((?:19|20)\d{2})[)\]]""")
    private val quality = Regex("""(?<![\p{L}\d])(4K|UHD|2160p|FHD|1080p|HD|720p|SD|480p)(?![\p{L}\d])""", RegexOption.IGNORE_CASE)
    private val noise = Regex(
        """(?<![\p{L}\d])(HEVC|H\.?26[45]|x26[45]|AV1|BACKUP|YEDEK|RAW|MULTI|DUAL|50\s?FPS|60\s?FPS|HDR10\+?|HDR|WEB-?DL|BLURAY)(?![\p{L}\d])""",
        RegexOption.IGNORE_CASE,
    )

    fun clean(raw: String): CleanName {
        val c = country.find(raw)
        var text = if (c != null) raw.substring(c.range.last + 1) else raw
        val y = year.find(text)?.groupValues?.get(1)?.toInt()
        val q = quality.find(text)?.value?.uppercase()?.let {
            when (it) { "UHD", "2160P" -> "4K"; "1080P" -> "FHD"; "720P" -> "HD"; "480P" -> "SD"; else -> it }
        }
        text = text.replace(year, " ").replace(quality, " ").replace(noise, " ")
            .replace(Regex("""[(\[]\s*[)\]]"""), " ").replace(Regex("""\s+"""), " ").trim(' ', '-', '|', ':', '_', '.')
        // Her şey ayıklandıysa ("HD" adlı kanal gibi) özgün adı koru.
        return CleanName(text.ifEmpty { raw.trim() }, y, q, c?.groupValues?.drop(1)?.firstOrNull { it.isNotEmpty() })
    }
}
