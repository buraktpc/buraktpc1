package tv.nexora

import java.net.URI
import java.net.URLEncoder
import javax.net.ssl.HttpsURLConnection
import kotlinx.coroutines.*
import kotlinx.coroutines.sync.Semaphore
import kotlinx.coroutines.sync.withPermit
import org.json.JSONArray
import org.json.JSONObject

internal data class TitleCard(
    val id: String, val name: String, val description: String, val year: String,
    val poster: String?, val background: String?, val logo: String?, val runtime: String, val genres: String
)
internal data class Shelf(val label: String, val entries: List<TitleCard>)
internal class Feed(val label: String, val type: String, val url: String)

internal object Catalog {
    const val CINEMETA = "https://v3-cinemeta.strem.io/manifest.json"
    private fun https(s: String) = URI(s).also {
        require(it.scheme == "https" && it.host != null && it.userInfo == null && it.fragment == null)
    }
    private fun JSONArray.objects() = (0 until length()).asSequence().mapNotNull { optJSONObject(it) }
    private fun JSONObject.field(key: String) = if (isNull(key)) "" else optString(key).trim()
    private fun JSONObject.image(key: String) = runCatching { https(field(key)).toASCIIString() }.getOrNull()

    fun feeds(address: String, json: String): List<Feed> {
        val uri = https(address)
        require(uri.rawPath.endsWith("/manifest.json") && uri.rawQuery == null)
        val base = address.removeSuffix("manifest.json")
        return JSONObject(json).getJSONArray("catalogs").objects().mapNotNull { obj ->
            val type = obj.field("type")
            val id = obj.field("id")
            if (type !in listOf("movie", "series") || id.isBlank() || id.contains('/') ||
                id.contains('\\') || id == "." || id == "..") return@mapNotNull null
            if (obj.optJSONArray("extra")?.objects()?.any { it.optBoolean("isRequired") } == true ||
                (obj.optJSONArray("extraRequired")?.length() ?: 0) > 0) return@mapNotNull null
            val name = obj.field("name").ifEmpty { id }
            val label = when (name.lowercase()) {
                "popular", "top" -> "Popüler"
                "featured" -> "Öne çıkanlar"
                "new", "new releases" -> "Yeni eklenenler"
                "trending" -> "Gündemdekiler"
                else -> name
            }
            val key = URLEncoder.encode(id, "UTF-8").replace("+", "%20")
            Feed(label, type, "${base}catalog/$type/$key.json")
        }.distinctBy { it.url }.toList().also { require(it.isNotEmpty()) }
    }

    fun titles(json: String, type: String) = JSONObject(json).getJSONArray("metas").objects().mapNotNull {
        val id = it.field("id")
        val name = it.field("name")
        if (id.isBlank() || name.isBlank() || it.field("type").ifEmpty { type } != type) null
        else TitleCard(id, name, it.field("description"), it.field("releaseInfo").ifEmpty { it.field("year") },
            it.image("poster"), it.image("background"), it.image("logo"), it.field("runtime"),
            it.optJSONArray("genres")?.let { list -> (0 until minOf(3, list.length())).joinToString("  ·  ") { i -> list.optString(i) } }.orEmpty())
    }.distinctBy { it.id }.take(60).toList()

    private fun read(address: String): String {
        val connection = https(address).toURL().openConnection() as HttpsURLConnection
        try {
            connection.connectTimeout = 6000
            connection.readTimeout = 9000
            connection.instanceFollowRedirects = false
            require(connection.responseCode == 200)
            return connection.inputStream.bufferedReader().use { reader ->
                val buffer = CharArray(8192)
                val result = StringBuilder()
                while (true) {
                    val n = reader.read(buffer)
                    if (n < 0) break
                    require(result.length + n <= 4_000_000)
                    result.append(buffer, 0, n)
                }
                result.toString()
            }
        } finally { connection.disconnect() }
    }

    suspend fun connect(address: String) = withContext(Dispatchers.IO) {
        require(address.endsWith("/manifest.json"))
        feeds(address, read(address))
    }

    suspend fun load(feeds: List<Feed>, type: String, publish: (List<Shelf>) -> Unit) = coroutineScope {
        val slots = Semaphore(3)
        val ready = sortedMapOf<Int, Shelf>()
        feeds.filter { it.type == type }.take(6).forEachIndexed { index, feed ->
            launch {
                val items = try {
                    slots.withPermit { withContext(Dispatchers.IO) { titles(read(feed.url), type) } }
                } catch (e: CancellationException) { throw e }
                catch (_: Exception) { emptyList() }
                if (items.isNotEmpty()) {
                    ready[index] = Shelf(feed.label, items)
                    publish(ready.values.toList())
                }
            }
        }
    }
}
