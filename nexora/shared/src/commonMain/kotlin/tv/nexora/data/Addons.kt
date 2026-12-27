package tv.nexora.data

import io.ktor.http.encodeURLParameter
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.contentOrNull

@Serializable
data class Manifest(
    val id: String,
    val name: String,
    val version: String = "",
    val description: String? = null,
    val logo: String? = null,
    val types: List<String> = emptyList(),
    val catalogs: List<Catalog> = emptyList(),
    /** Öğeler düz metin ya da {name, types, idPrefixes} nesnesi olabilir. */
    val resources: List<JsonElement> = emptyList(),
    val idPrefixes: List<String>? = null,
) {
    fun supports(resource: String, type: String, id: String): Boolean = resources.any { r ->
        when (r) {
            is JsonPrimitive -> r.contentOrNull == resource && type in types && matches(idPrefixes, id)
            is JsonObject -> r.str("name") == resource && type in (r.strings("types") ?: types) &&
                matches(r.strings("idPrefixes") ?: idPrefixes, id)
            else -> false
        }
    }

    private fun matches(prefixes: List<String>?, id: String) = prefixes.isNullOrEmpty() || prefixes.any { id.startsWith(it) }
    private fun JsonObject.strings(key: String) = (get(key) as? JsonArray)?.mapNotNull { (it as? JsonPrimitive)?.contentOrNull }
}

@Serializable
data class Catalog(
    val type: String,
    val id: String,
    val name: String? = null,
    val extra: List<Extra> = emptyList(),
    val extraSupported: List<String> = emptyList(),
    val extraRequired: List<String> = emptyList(),
) {
    @Serializable
    data class Extra(val name: String, val isRequired: Boolean = false)

    private val required get() = extraRequired + extra.filter { it.isRequired }.map { it.name }
    /** Ana sayfada parametresiz gösterilebilir mi? */
    val browsable get() = required.isEmpty()
    val searchable get() = ("search" in extraSupported || extra.any { it.name == "search" }) && required.all { it == "search" }
}

/** Stremio uyumlu eklenti protokolü (Nuvio'nun "addon" sistemi). */
class AddonClient(private val http: Http) {
    suspend fun install(input: String): InstalledAddon {
        val base = normalize(input)
        val json = http.json("$base/manifest.json")
        if (json.str("id") == null || json.str("name") == null) {
            throw UserError(if ((json as? JsonObject)?.containsKey("scrapers") == true) "Bu bir Nuvio deposu; Depolar bölümünden ekleyin" else "Geçerli bir eklenti manifesti değil")
        }
        val manifest = try {
            AppJson.decodeFromJsonElement(Manifest.serializer(), json)
        } catch (e: IllegalArgumentException) {
            throw UserError("Eklenti manifesti okunamadı", e)
        }
        if (manifest.resources.isEmpty()) throw UserError("Eklenti hiçbir kaynak sunmuyor")
        return InstalledAddon(base, manifest)
    }

    suspend fun catalog(addon: InstalledAddon, catalog: Catalog, search: String? = null, skip: Int = 0): List<Title> {
        val extra = listOfNotNull(search?.let { "search=${encode(it)}" }, if (skip > 0) "skip=$skip" else null).joinToString("&")
        return fetch(addon, "catalog", catalog.type, catalog.id, extra).arr("metas").mapNotNull(::title)
    }

    suspend fun meta(addon: InstalledAddon, type: String, id: String): Title? = fetch(addon, "meta", type, id).obj("meta")?.let(::title)

    suspend fun streams(addon: InstalledAddon, type: String, id: String): List<StreamOption> =
        fetch(addon, "stream", type, id).arr("streams").mapNotNull { s ->
            // Yalnız doğrudan HTTP kaynakları; torrent ve harici bağlantılar oynatılmaz.
            val url = s.str("url")?.takeIf { it.startsWith("http", true) } ?: return@mapNotNull null
            val text = listOfNotNull(s.str("title"), s.str("description")).firstOrNull().orEmpty()
            StreamOption(
                provider = addon.manifest.name, label = s.str("name") ?: addon.manifest.name, detail = text, url = url,
                headers = s.obj("behaviorHints").obj("proxyHeaders").obj("request")?.mapNotNull { (k, v) -> (v as? JsonPrimitive)?.contentOrNull?.let { k to it } }?.toMap().orEmpty(),
                subtitles = s.arr("subtitles").mapNotNull(::subtitle),
            )
        }

    suspend fun subtitles(addon: InstalledAddon, type: String, id: String): List<SubtitleTrack> =
        fetch(addon, "subtitles", type, id).arr("subtitles").mapNotNull(::subtitle)

    private fun subtitle(s: JsonElement) = s.str("url")?.let { SubtitleTrack(it, s.str("lang") ?: "und") }

    private suspend fun fetch(addon: InstalledAddon, resource: String, type: String, id: String, extra: String = "") =
        http.json("${addon.url}/$resource/${encode(type)}/${encode(id)}${if (extra.isEmpty()) "" else "/$extra"}.json")

    private fun title(m: JsonElement): Title? {
        val id = m.str("id") ?: return null
        val type = m.str("type") ?: return null
        fun names(key: String) = m.arr(key).mapNotNull { (it as? JsonPrimitive)?.contentOrNull }
        return Title(
            type = type, id = id, name = m.str("name") ?: return null, poster = m.str("poster"),
            backdrop = m.str("background"), logo = m.str("logo"), overview = m.str("description"),
            year = m.str("releaseInfo") ?: m.str("year"), rating = m.str("imdbRating"), ratingSource = "IMDb",
            runtime = m.str("runtime"), genres = names("genres").ifEmpty { names("genre") }, cast = names("cast"),
            director = names("director").joinToString(", ").ifEmpty { m.str("director") },
            imdbId = m.str("imdb_id") ?: id.takeIf { it.startsWith("tt") }, tmdbId = m.str("moviedb_id"),
            episodes = m.arr("videos").mapNotNull { v ->
                Episode(
                    id = v.str("id") ?: return@mapNotNull null, season = v.int("season") ?: 1,
                    number = v.int("episode") ?: v.int("number") ?: 0, name = v.str("title") ?: v.str("name") ?: "Bölüm",
                    overview = v.str("overview") ?: v.str("description"), still = v.str("thumbnail"),
                )
            }.sortedWith(compareBy({ if (it.season == 0) Int.MAX_VALUE else it.season }, { it.number })),
        )
    }

    companion object {
        fun normalize(input: String): String {
            val text = input.trim().let { if (it.startsWith("stremio://", true)) "https://" + it.drop(10) else it }
            if (text.isEmpty()) throw UserError("Adres boş olamaz")
            val url = if ("://" in text) text else "https://$text"
            return url.substringBefore('?').removeSuffix("/").removeSuffix("/manifest.json").removeSuffix("/")
        }

        private fun encode(value: String) = value.encodeURLParameter()
    }
}
