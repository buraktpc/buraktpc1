package tv.nexora.data

import com.dokar.quickjs.binding.asyncFunction
import com.dokar.quickjs.binding.function
import com.dokar.quickjs.quickJs
import io.ktor.client.plugins.timeout
import io.ktor.client.request.header
import io.ktor.client.request.request
import io.ktor.client.request.setBody
import io.ktor.client.statement.bodyAsBytes
import io.ktor.client.statement.request
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpMethod
import io.ktor.http.Url
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.withTimeout
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.contentOrNull
import kotlinx.serialization.json.put
import kotlinx.serialization.json.putJsonObject
import okio.ByteString.Companion.toByteString

@Serializable
data class Provider(
    val id: String,
    val name: String,
    val filename: String,
    val version: String = "",
    val description: String? = null,
    val types: List<String> = listOf("movie", "tv"),
    val logo: String? = null,
    val enabled: Boolean = true,
    /** Kurulumda indirilen kod; depo yenilenene kadar değişmez. */
    val code: String = "",
    /** Son çalıştırmadaki hata; null = hata yok. */
    val lastError: String? = null,
    /** Bu cihazda en az bir kez kaynak döndürdü mü? */
    val verified: Boolean = false,
)

@Serializable
data class PluginRepo(val url: String, val name: String, val version: String = "", val providers: List<Provider> = emptyList())

/** Nuvio depoları: manifest.json içindeki "scrapers" listesi + sağlayıcı başına bir JavaScript dosyası. */
class PluginClient(private val http: Http, private val runtime: suspend () -> String) {
    suspend fun load(input: String, previous: PluginRepo? = null): PluginRepo {
        val base = AddonClient.normalize(input)
        val json = http.json("$base/manifest.json")
        val list = json.arr("scrapers").ifEmpty { json.arr("providers") }
        if (list.isEmpty()) {
            throw UserError(if (json.arr("resources").isNotEmpty()) "Bu bir Stremio eklentisi; Eklentiler bölümünden ekleyin" else "Bu adreste Nuvio deposu bulunamadı")
        }
        val old = previous?.providers.orEmpty().associateBy { it.id }
        val providers = list.mapNotNull { p ->
            val file = p.str("filename") ?: return@mapNotNull null
            val id = p.str("id") ?: file
            // Depo dışındaki bir adresten kod indirilmesin.
            if ("://" in file || ".." in file) return@mapNotNull null
            val code = attempt { http.text("$base/${file.trimStart('/')}") }
            Provider(
                id = id, name = p.str("name") ?: id, filename = file, version = p.str("version").orEmpty(),
                description = p.str("description"), logo = p.str("logo"),
                types = p.arr("supportedTypes").mapNotNull { (it as? JsonPrimitive)?.contentOrNull }.ifEmpty { listOf("movie", "tv") },
                enabled = old[id]?.enabled ?: (p.str("enabled") != "false"),
                code = code.getOrNull() ?: old[id]?.code.orEmpty(),
                lastError = code.exceptionOrNull()?.let { "Kod indirilemedi: ${it.userMessage()}" },
                verified = old[id]?.verified ?: false,
            )
        }
        return PluginRepo(base, json.str("name") ?: Url(base).host, json.str("version").orEmpty(), providers)
    }

    /**
     * Sağlayıcı her çağrıda sıfırdan, kendi QuickJS ortamında çalışır. Yalnız ağ isteği, bekleme ve
     * günlük işlevlerine erişir; dosyalara, hesap bilgilerine ve diğer sağlayıcılara ulaşamaz.
     */
    suspend fun streams(provider: Provider, tmdbId: String, series: Boolean, season: Int?, episode: Int?): List<StreamOption> {
        if (provider.code.isEmpty()) throw UserError("Sağlayıcı kodu indirilemedi")
        val library = runtime()
        val result = try {
            withTimeout(40_000) {
                quickJs(Dispatchers.Default) {
                    memoryLimit = 96L * 1024 * 1024
                    maxStackSize = 1024L * 1024
                    function("__log") { }
                    asyncFunction("__sleep") { args -> delay((args[0] as Number).toLong().coerceIn(0, 30_000)); null }
                    asyncFunction("__fetch") { args -> fetch(args[0] as String) }
                    evaluate<Any?>("$library\n;undefined")
                    val args = listOf(quote(tmdbId), if (series) "'tv'" else "'movie'", season ?: "null", episode ?: "null").joinToString(",")
                    evaluate<String>("await __runProvider(${quote(provider.code)}, {}, [$args])")
                }
            }
        } catch (e: kotlinx.coroutines.TimeoutCancellationException) {
            throw UserError("Sağlayıcı 40 saniyede yanıt vermedi", e)
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            throw UserError("Sağlayıcı hatası: ${e.message?.lineSequence()?.firstOrNull()?.take(160)}", e)
        }
        return (http.parse(result) as? kotlinx.serialization.json.JsonArray).orEmpty().mapNotNull { s ->
            val url = s.str("url")?.takeIf { it.startsWith("http", true) } ?: return@mapNotNull null
            StreamOption(
                provider = provider.name, label = listOfNotNull(s.str("name") ?: provider.name, s.str("quality")).distinct().joinToString(" · "),
                detail = listOfNotNull(s.str("title"), s.str("size")).joinToString(" · "), url = url,
                headers = s.obj("headers")?.mapNotNull { (k, v) -> (v as? JsonPrimitive)?.contentOrNull?.let { k to it } }?.toMap().orEmpty(),
                subtitles = s.arr("subtitles").mapNotNull { t -> t.str("url")?.let { SubtitleTrack(it, t.str("language") ?: t.str("lang") ?: "und") } },
            )
        }
    }

    private fun quote(text: String) = JsonPrimitive(text).toString().replace("\u2028", "\\u2028").replace("\u2029", "\\u2029")

    private suspend fun fetch(input: String): String {
        val r = http.parse(input) as JsonObject
        return attempt {
            val url = r.str("url").orEmpty()
            if (!allowed(url)) throw UserError("izin verilmeyen adres")
            val response = http.client.config { followRedirects = r.str("follow") != "false" }.request(url) {
                method = HttpMethod.parse(r.str("method") ?: "GET")
                timeout { requestTimeoutMillis = 20_000 }
                r.obj("headers")?.forEach { (k, v) ->
                    if (!k.equals(HttpHeaders.ContentLength, true)) header(k, (v as? JsonPrimitive)?.contentOrNull)
                }
                (r["body"] as? JsonPrimitive)?.contentOrNull?.let { setBody(it) }
            }
            val body = response.bodyAsBytes()
            if (body.size > 12 * 1024 * 1024) throw UserError("yanıt çok büyük")
            buildJsonObject {
                put("status", response.status.value)
                put("url", response.request.url.toString())
                put("body", body.toByteString().base64())
                putJsonObject("headers") { response.headers.entries().forEach { (k, v) -> put(k, v.joinToString(", ")) } }
            }.toString()
        }.getOrElse { buildJsonObject { put("error", it.userMessage()) }.toString() }
    }

    companion object {
        private val local = Regex("""^(localhost|.*\.local|0\..*|127\..*|10\..*|192\.168\..*|169\.254\..*|172\.(1[6-9]|2\d|3[01])\..*|\[.*)$""")

        /** Üçüncü taraf kod evdeki modem ya da diğer cihazlara istek atamasın. */
        fun allowed(url: String): Boolean {
            val parsed = runCatching { Url(url) }.getOrNull() ?: return false
            return url.startsWith("http", true) && !local.matches(parsed.host.lowercase())
        }
    }
}
