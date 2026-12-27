package tv.nexora.data

import io.ktor.client.HttpClient
import io.ktor.client.plugins.HttpTimeout
import io.ktor.client.plugins.timeout
import io.ktor.client.request.header
import io.ktor.client.request.prepareRequest
import io.ktor.client.request.request
import io.ktor.client.request.setBody
import io.ktor.client.statement.bodyAsChannel
import io.ktor.client.statement.bodyAsText
import io.ktor.http.ContentType
import io.ktor.http.HttpMethod
import io.ktor.http.contentType
import io.ktor.http.isSuccess
import io.ktor.utils.io.readAvailable
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.IO
import kotlinx.coroutines.TimeoutCancellationException
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.contentOrNull
import okio.BufferedSource
import okio.FileSystem
import okio.GzipSource
import okio.Path
import okio.buffer
import okio.use
import kotlin.random.Random

/** Mesajı kullanıcıya olduğu gibi gösterilebilen hata. Adres ya da şifre içermemeli. */
class UserError(message: String, cause: Throwable? = null) : Exception(message, cause)

class HttpError(val code: Int) : Exception("HTTP $code")

/** Ağ kütüphanesi hataları tam adresi (şifre dahil) içerebildiği için asla ham gösterilmez. */
fun Throwable.userMessage(): String = when (this) {
    is UserError -> message!!
    is HttpError -> when (code) {
        401, 403 -> "Sunucu erişimi reddetti ($code)"
        404 -> "Adres bulunamadı (404)"
        429 -> "Çok fazla istek gönderildi, biraz sonra yeniden deneyin"
        else -> "Sunucu hata verdi ($code)"
    }
    is TimeoutCancellationException -> "Sunucu zamanında yanıt vermedi"
    else -> "Sunucuya ulaşılamadı ya da yanıt okunamadı"
}

/** İptali yutmadan hata yakalar. */
suspend fun <T> attempt(block: suspend () -> T): Result<T> = try {
    Result.success(block())
} catch (e: TimeoutCancellationException) {
    Result.failure(e)
} catch (e: CancellationException) {
    throw e
} catch (e: Throwable) {
    Result.failure(e)
}

val AppJson = Json {
    ignoreUnknownKeys = true
    isLenient = true
    coerceInputValues = true
    encodeDefaults = true
}

class Http(engineClient: HttpClient, private val tempDir: Path, private val fs: FileSystem) {
    val client = engineClient.config {
        expectSuccess = false
        install(HttpTimeout) {
            connectTimeoutMillis = 15_000
            socketTimeoutMillis = 30_000
            requestTimeoutMillis = 60_000
        }
    }

    suspend fun text(url: String, headers: Map<String, String> = emptyMap()): String =
        call("GET", url, headers, null)

    suspend fun call(method: String, url: String, headers: Map<String, String>, json: String?): String {
        val response = client.request(url) {
            this.method = HttpMethod.parse(method)
            if ("User-Agent" !in headers) header("User-Agent", USER_AGENT)
            headers.forEach { (k, v) -> header(k, v) }
            if (json != null) {
                contentType(ContentType.Application.Json)
                setBody(json)
            }
        }
        if (!response.status.isSuccess()) throw HttpError(response.status.value)
        return response.bodyAsText()
    }

    suspend fun json(url: String, headers: Map<String, String> = emptyMap()): JsonElement = parse(text(url, headers))

    fun parse(text: String): JsonElement = try {
        AppJson.parseToJsonElement(text)
    } catch (e: IllegalArgumentException) {
        throw UserError("Sunucudan beklenmeyen bir yanıt geldi", e)
    }

    /** Büyük liste ve EPG dosyaları belleğe değil geçici dosyaya iner; .gz kendiliğinden açılır. */
    suspend fun <T> download(url: String, read: (BufferedSource) -> T): T = withContext(Dispatchers.IO) {
        fs.createDirectories(tempDir)
        val file = tempDir / "dl-${Random.nextLong().toULong()}"
        try {
            client.prepareRequest(url) {
                header("User-Agent", USER_AGENT)
                timeout { requestTimeoutMillis = 10 * 60_000L }
            }.execute { response ->
                if (!response.status.isSuccess()) throw HttpError(response.status.value)
                val channel = response.bodyAsChannel()
                val bytes = ByteArray(64 * 1024)
                fs.sink(file).buffer().use { out ->
                    while (true) {
                        val n = channel.readAvailable(bytes)
                        if (n < 0) break
                        out.write(bytes, 0, n)
                    }
                }
            }
            val gzip = fs.source(file).buffer().use { it.request(2) && it.readByte() == 0x1f.toByte() && it.readByte() == 0x8b.toByte() }
            val source = fs.source(file)
            (if (gzip) GzipSource(source) else source).buffer().use(read)
        } finally {
            fs.delete(file, mustExist = false)
        }
    }

    companion object { const val USER_AGENT = "NexoraTV/0.1" }
}

internal fun JsonElement?.obj(key: String): JsonObject? = (this as? JsonObject)?.get(key) as? JsonObject
internal fun JsonElement?.arr(key: String): List<JsonElement> =
    ((this as? JsonObject)?.get(key) as? kotlinx.serialization.json.JsonArray).orEmpty()
internal fun JsonElement?.str(key: String): String? =
    ((this as? JsonObject)?.get(key) as? JsonPrimitive)?.contentOrNull?.ifBlank { null }
internal fun JsonElement?.int(key: String): Int? = str(key)?.toDoubleOrNull()?.toInt()
