package tv.nexora.data

import io.ktor.http.decodeURLPart
import io.ktor.http.encodeURLParameter
import kotlinx.datetime.TimeZone
import kotlinx.datetime.toLocalDateTime
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import okio.BufferedSource
import kotlin.time.Instant

const val NO_GROUP = "Diğer"

object M3uParser {
    private val attribute = Regex("""([A-Za-z0-9_-]+)="([^"]*)"""")
    private val movie = Regex("""\.(mkv|mp4|avi|mov|m4v)$""", RegexOption.IGNORE_CASE)

    fun parse(source: BufferedSource): IptvList {
        val items = ArrayList<IptvItem>()
        val epg = LinkedHashSet<String>()
        var info: String? = null
        var extGroup: String? = null
        val headers = LinkedHashMap<String, String>()
        while (true) {
            val line = (source.readUtf8Line() ?: break).trim().removePrefix("\uFEFF")
            when {
                line.isEmpty() -> Unit
                line.startsWith("#EXTM3U", true) -> attributes(line).let { a -> a["url-tvg"] ?: a["x-tvg-url"] }
                    ?.split(',')?.map { it.trim() }?.filterTo(epg) { it.isNotEmpty() }
                line.startsWith("#EXTINF", true) -> info = line
                line.startsWith("#EXTGRP:", true) -> extGroup = line.substring(8).trim()
                line.startsWith("#EXTVLCOPT:", true) -> {
                    val value = line.substringAfter('=', "").trim()
                    when (line.substring(11).substringBefore('=').trim().lowercase()) {
                        "http-user-agent" -> headers["User-Agent"] = value
                        "http-referrer", "http-referer" -> headers["Referer"] = value
                        "http-origin" -> headers["Origin"] = value
                    }
                }
                line.startsWith("#") -> Unit
                "://" !in line -> Unit
                else -> {
                    // Kodi biçimi: adres|User-Agent=...&Referer=...
                    val url = line.substringBefore('|')
                    if ('|' in line) line.substringAfter('|').split('&').forEach {
                        val value = it.substringAfter('=', "")
                        if (value.isNotEmpty()) headers[canonical(it.substringBefore('=').trim())] =
                            try { value.decodeURLPart() } catch (e: Exception) { value }
                    }
                    val a = info?.let(::attributes).orEmpty()
                    items += IptvItem(
                        key = url,
                        kind = if (movie.containsMatchIn(url.substringBefore('?'))) Kind.MOVIE else Kind.LIVE,
                        name = info?.let(::displayName)?.ifEmpty { null } ?: a["tvg-name"]?.ifEmpty { null } ?: url.substringAfterLast('/'),
                        group = a["group-title"]?.ifBlank { null } ?: extGroup?.ifBlank { null } ?: NO_GROUP,
                        url = url,
                        logo = a["tvg-logo"]?.ifBlank { null },
                        epgId = a["tvg-id"]?.ifBlank { null },
                        headers = headers.toMap(),
                    )
                    info = null
                    extGroup = null
                    headers.clear()
                }
            }
        }
        if (items.isEmpty()) throw UserError("Bu adreste geçerli bir M3U listesi bulunamadı")
        return IptvList(items.distinctBy { it.key }, epg.toList())
    }

    private fun attributes(line: String) = attribute.findAll(line).associate { it.groupValues[1].lowercase() to it.groupValues[2].trim() }

    /** Ad, tırnak dışındaki ilk virgülden sonra başlar; adın içinde de virgül olabilir. */
    private fun displayName(line: String): String {
        var quoted = false
        line.forEachIndexed { i, c ->
            if (c == '"') quoted = !quoted
            if (c == ',' && !quoted) return line.substring(i + 1).trim()
        }
        return line.substringAfterLast(',', "").trim()
    }

    private fun canonical(key: String) = when (key.lowercase()) {
        "user-agent" -> "User-Agent"
        "referer", "referrer" -> "Referer"
        "origin" -> "Origin"
        else -> key
    }
}

/** "ornek.com:8080" ya da ".../player_api.php?..." girdilerini sunucu köküne indirger. */
fun normalizeServer(input: String): String {
    val text = input.trim().let { if ("://" in it) it else "http://$it" }
    val scheme = text.substringBefore("://").lowercase()
    val rest = text.substringAfter("://").substringBefore('?').substringBefore('#')
    if (scheme !in setOf("http", "https") || rest.substringBefore('/').isBlank() || ' ' in rest) throw UserError("Geçersiz sunucu adresi")
    val path = rest.split('/').drop(1).filter { it.isNotEmpty() && !it.endsWith(".php") }
    return "$scheme://" + (listOf(rest.substringBefore('/')) + path).joinToString("/")
}

class XtreamClient(private val http: Http, private val source: IptvSource) {
    private val base = normalizeServer(source.url)
    private val credentials = "username=${source.username.encodeURLParameter()}&password=${source.password.encodeURLParameter()}"
    val epgUrl = "$base/xmltv.php?$credentials"

    suspend fun login(): Pair<AccountInfo, String?> {
        val root = api(null)
        val user = root.obj("user_info") ?: throw UserError("Bu adres bir Xtream sunucusu değil")
        if (user.str("auth") == "0") throw UserError("Kullanıcı adı ya da şifre hatalı")
        user.str("status")?.let { if (!it.equals("Active", true)) throw UserError("Abonelik etkin değil ($it)") }
        val info = AccountInfo(user.str("exp_date")?.toLongOrNull()?.times(1000), user.int("max_connections"))
        return info to root.obj("server_info").str("timezone")
    }

    suspend fun load(): IptvList {
        val (account, _) = login()
        val live = streams("live", Kind.LIVE)
        // Film ve dizi arşivi isteğe bağlı: sunucuda kapalıysa canlı yayınlar yine açılsın.
        val movies = attempt { streams("vod", Kind.MOVIE) }.getOrDefault(emptyList())
        val series = attempt { streams("series", Kind.SERIES) }.getOrDefault(emptyList())
        return IptvList(live + movies + series, listOf(epgUrl), account)
    }

    private suspend fun streams(type: String, kind: Kind): List<IptvItem> {
        val categories = (attempt { api("get_${type}_categories") }.getOrNull() as? JsonArray).orEmpty().associate { it.str("category_id") to it.str("category_name") }
        val list = api(if (kind == Kind.SERIES) "get_series" else "get_${type}_streams") as? JsonArray
        return list.orEmpty().mapNotNull { o ->
            val id = o.str(if (kind == Kind.SERIES) "series_id" else "stream_id") ?: return@mapNotNull null
            IptvItem(
                key = "$type:$id",
                kind = kind,
                name = o.str("name") ?: id,
                group = categories[o.str("category_id")] ?: NO_GROUP,
                url = when (kind) {
                    Kind.LIVE -> media("live", "$id.ts")
                    Kind.MOVIE -> media("movie", "$id.${o.str("container_extension") ?: "mp4"}")
                    Kind.SERIES -> id
                },
                logo = o.str("stream_icon") ?: o.str("cover"),
                epgId = o.str("epg_channel_id"),
                catchupDays = if (o.str("tv_archive") == "1") o.int("tv_archive_duration") ?: 1 else 0,
            )
        }
    }

    suspend fun episodes(seriesId: String): List<Episode> {
        val seasons = api("get_series_info", "&series_id=${seriesId.encodeURLParameter()}").let { (it as? JsonObject)?.get("episodes") }
        val lists = when (seasons) {
            is JsonObject -> seasons.values
            is JsonArray -> seasons
            else -> emptyList()
        }
        return lists.flatMap { (it as? JsonArray).orEmpty() }.mapNotNull { e ->
            val id = e.str("id") ?: return@mapNotNull null
            Episode(
                id = id, season = e.int("season") ?: 1, number = e.int("episode_num") ?: 0,
                name = e.str("title") ?: "Bölüm", overview = e.obj("info").str("plot"), still = e.obj("info").str("movie_image"),
                url = media("series", "$id.${e.str("container_extension") ?: "mp4"}"),
            )
        }.sortedWith(compareBy({ it.season }, { it.number }))
    }

    /** Geçmiş yayın adresi sunucunun kendi saat dilimiyle kurulur. */
    suspend fun catchupUrl(liveUrl: String, start: Long, end: Long): String {
        val zone = login().second?.let { runCatching { TimeZone.of(it) }.getOrNull() } ?: TimeZone.UTC
        val t = Instant.fromEpochMilliseconds(start).toLocalDateTime(zone)
        fun Int.two() = toString().padStart(2, '0')
        val stamp = "${t.year}-${(t.month.ordinal + 1).two()}-${t.day.two()}:${t.hour.two()}-${t.minute.two()}"
        return media("timeshift", "${(end - start) / 60_000}/$stamp/${liveUrl.substringAfterLast('/')}")
    }

    private fun media(folder: String, file: String) =
        "$base/$folder/${segment(source.username)}/${segment(source.password)}/$file"

    private fun segment(value: String) = value.encodeURLParameter()

    private suspend fun api(action: String?, extra: String = ""): JsonElement =
        http.json("$base/player_api.php?$credentials" + (action?.let { "&action=$it" } ?: "") + extra)
}

/** MAC adresiyle giriş yapılan Stalker/Ministra portalları. */
class MacPortalClient(private val http: Http, private val source: IptvSource) {
    private val root = normalizeServer(source.url).removeSuffix("/c").removeSuffix("/stalker_portal/c")
    private val mac = source.mac.trim().uppercase().replace('-', ':')
    private var endpoint: String? = null
    private var token = ""

    private fun headers() = buildMap {
        put("User-Agent", "Mozilla/5.0 (QtEmbedded; U; Linux; C) AppleWebKit/533.3 (KHTML, like Gecko) MAG200 stbapp ver: 2 rev: 250 Safari/533.3")
        put("X-User-Agent", "Model: MAG250; Link: WiFi")
        put("Cookie", "mac=${mac.encodeURLParameter()}; stb_lang=en; timezone=Europe%2FIstanbul")
        if (token.isNotEmpty()) put("Authorization", "Bearer $token")
    }

    suspend fun login(): AccountInfo {
        if (!Regex("([0-9A-F]{2}:){5}[0-9A-F]{2}").matches(mac)) throw UserError("MAC adresi 00:1A:79:XX:XX:XX biçiminde olmalı")
        var last: Throwable? = null
        for (path in listOf("$root/portal.php", "$root/server/load.php", "$root/stalker_portal/server/load.php")) {
            token = ""
            val reply = attempt { request(path, "type=stb&action=handshake&token=") }
            last = reply.exceptionOrNull() ?: last
            val t = reply.getOrNull().obj("js").str("token") ?: continue
            endpoint = path
            token = t
            val profile = call("type=stb&action=get_profile")
            if (profile.obj("js").str("id") == null) throw UserError("Portal bu MAC adresini tanımadı")
            return AccountInfo()
        }
        throw last?.takeIf { it is HttpError || it is UserError } ?: UserError("Bu adreste MAC portalı bulunamadı", last)
    }

    suspend fun load(): IptvList {
        val account = login()
        val genres = ((call("type=itv&action=get_genres") as? JsonObject)?.get("js") as? JsonArray).orEmpty()
            .associate { it.str("id") to it.str("title") }
        val items = call("type=itv&action=get_all_channels").obj("js").arr("data").mapNotNull { c ->
            val id = c.str("id") ?: return@mapNotNull null
            IptvItem(
                key = "mac:$id", kind = Kind.LIVE, name = c.str("name") ?: id,
                group = genres[c.str("tv_genre_id")] ?: NO_GROUP, url = c.str("cmd") ?: return@mapNotNull null,
                logo = c.str("logo")?.takeIf { it.startsWith("http") }, epgId = "mac:$id",
            )
        }
        if (items.isEmpty()) throw UserError("Portal kanal listesi döndürmedi")
        return IptvList(items, account = account)
    }

    suspend fun epg(): List<ProgrammeItem> {
        if (endpoint == null) login()
        val data = call("type=itv&action=get_epg_info&period=24").obj("js").obj("data") ?: return emptyList()
        return data.flatMap { (channel, list) ->
            (list as? JsonArray).orEmpty().mapNotNull { p ->
                ProgrammeItem(
                    "mac:$channel", p.str("name") ?: return@mapNotNull null,
                    (p.str("start_timestamp")?.toLongOrNull() ?: return@mapNotNull null) * 1000,
                    (p.str("stop_timestamp")?.toLongOrNull() ?: return@mapNotNull null) * 1000, p.str("descr"),
                )
            }
        }
    }

    /** Portal her oynatma için geçici adres üretir. */
    suspend fun resolve(cmd: String): String {
        if (endpoint == null) login()
        val link = call("type=itv&action=create_link&cmd=${cmd.encodeURLParameter()}&forced_storage=0&disable_ad=0").obj("js").str("cmd")
        return link?.split(' ')?.firstOrNull { "://" in it } ?: throw UserError("Portal yayın adresi vermedi")
    }

    private suspend fun call(query: String) = request(endpoint!!, query)
    private suspend fun request(path: String, query: String) = http.json("$path?$query&JsHttpRequest=1-xml", headers())
}

/** Akıştan okuyan küçük XMLTV tarayıcısı: yalnız istenen kanallar ve zaman aralığı tutulur. */
object XmltvParser {
    private val attribute = Regex("""([\w-]+)\s*=\s*(?:"([^"]*)"|'([^']*)')""")
    private val entity = Regex("""&(#x?[0-9a-fA-F]+|\w+);""")

    fun parse(source: BufferedSource, wanted: Set<String>, from: Long, to: Long, emit: (ProgrammeItem) -> Unit) {
        var channel: String? = null
        var start = 0L
        var end = 0L
        var title: String? = null
        var description: String? = null
        val text = StringBuilder()
        while (true) {
            val at = source.indexOf('<'.code.toByte())
            if (at < 0) return
            if (channel != null) text.append(unescape(source.readUtf8(at))) else source.skip(at)
            source.skip(1)
            if (source.rangeEquals(0, "!--")) { skipPast(source, "-->"); continue }
            if (source.rangeEquals(0, "![CDATA[")) {
                source.skip(8)
                val close = source.indexOf(okio.ByteString.of(*"]]>".encodeToByteArray()))
                if (close < 0) return
                text.append(source.readUtf8(close))
                source.skip(3)
                continue
            }
            val close = source.indexOf('>'.code.toByte())
            if (close < 0) return
            val tag = source.readUtf8(close)
            source.skip(1)
            when {
                tag.startsWith("programme") -> {
                    val a = attribute.findAll(tag).associate { it.groupValues[1] to it.groupValues[2].ifEmpty { it.groupValues[3] } }
                    start = parseTime(a["start"]) ?: 0
                    end = parseTime(a["stop"]) ?: 0
                    title = null
                    description = null
                    channel = a["channel"]?.let(::unescape)?.takeIf { it in wanted && end > from && start < to }
                }
                channel == null -> Unit
                tag == "/title" -> if (title == null) title = text.trim().toString()
                tag == "/desc" -> if (description == null) description = text.trim().toString().ifEmpty { null }
                tag == "/programme" -> {
                    title?.ifEmpty { null }?.let { emit(ProgrammeItem(channel, it, start, end, description)) }
                    channel = null
                }
            }
            text.clear()
        }
    }

    private fun BufferedSource.rangeEquals(offset: Long, text: String) = rangeEquals(offset, okio.ByteString.of(*text.encodeToByteArray()))

    private fun skipPast(source: BufferedSource, text: String) {
        val at = source.indexOf(okio.ByteString.of(*text.encodeToByteArray()))
        if (at >= 0) source.skip(at + text.length) else source.skip(source.buffer.size)
    }

    private fun unescape(s: String) = if ('&' !in s) s else entity.replace(s) { m ->
        when (val e = m.groupValues[1]) {
            "amp" -> "&"; "lt" -> "<"; "gt" -> ">"; "quot" -> "\""; "apos" -> "'"
            else -> {
                val code = if (e.startsWith("#x")) e.drop(2).toIntOrNull(16) else if (e.startsWith("#")) e.drop(1).toIntOrNull() else null
                if (code != null && code in 1..0xFFFF) code.toChar().toString() else m.value
            }
        }
    }

    /** "20261227183000 +0300"; dilim yoksa UTC kabul edilir. */
    fun parseTime(value: String?): Long? {
        val v = value?.trim() ?: return null
        val d = v.takeWhile { it.isDigit() }
        if (d.length < 12) return null
        fun p(at: Int, size: Int = 2) = d.substring(at, at + size)
        val zone = Regex("""([+-]\d{2}):?(\d{2})""").find(v, d.length)?.let { "${it.groupValues[1]}:${it.groupValues[2]}" } ?: "Z"
        val seconds = if (d.length >= 14) p(12) else "00"
        return runCatching { Instant.parse("${p(0, 4)}-${p(4)}-${p(6)}T${p(8)}:${p(10)}:$seconds$zone").toEpochMilliseconds() }.getOrNull()
    }
}
