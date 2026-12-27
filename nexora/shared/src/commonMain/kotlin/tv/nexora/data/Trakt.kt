package tv.nexora.data

import kotlinx.coroutines.delay
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObjectBuilder
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import kotlinx.serialization.json.putJsonArray
import kotlinx.serialization.json.addJsonObject
import kotlinx.serialization.json.putJsonObject
import kotlin.time.Clock
import kotlin.time.Instant

data class DeviceCode(val userCode: String, val url: String, val deviceCode: String, val intervalSeconds: Int, val expiresIn: Int)

/** Resmî cihaz kodu akışı kullanılır; Trakt şifresi uygulamaya hiç girilmez. */
class TraktClient(private val http: Http, private val store: Store, private val base: String = "https://api.trakt.tv") {
    private val refreshing = Mutex()
    private val config get() = store.value.trakt

    suspend fun startLogin(): DeviceCode {
        if (config.clientId.isBlank() || config.clientSecret.isBlank()) throw UserError("Önce Client ID ve Client Secret girin")
        val r = try {
            post("/oauth/device/code", buildJsonObject { put("client_id", config.clientId) }.toString(), auth = false)
        } catch (e: HttpError) {
            throw if (e.code in 400..403) UserError("Trakt Client ID geçersiz", e) else e
        }
        return DeviceCode(r.str("user_code")!!, r.str("verification_url")!!, r.str("device_code")!!, r.int("interval") ?: 5, r.int("expires_in") ?: 600)
    }

    suspend fun awaitLogin(code: DeviceCode) {
        val deadline = Clock.System.now().toEpochMilliseconds() + code.expiresIn * 1000L
        var wait = code.intervalSeconds
        while (Clock.System.now().toEpochMilliseconds() < deadline) {
            delay(wait * 1000L)
            try {
                saveTokens(post("/oauth/device/token", buildJsonObject {
                    put("code", code.deviceCode)
                    put("client_id", config.clientId)
                    put("client_secret", config.clientSecret)
                }.toString(), auth = false))
                val name = attempt { get("/users/settings").obj("user").str("username") }.getOrNull().orEmpty()
                store.update { it.copy(trakt = it.trakt.copy(username = name)) }
                return
            } catch (e: HttpError) {
                when (e.code) {
                    400 -> Unit // henüz onaylanmadı
                    429 -> wait += 5
                    418 -> throw UserError("Bağlantı isteği reddedildi")
                    410 -> break
                    else -> throw UserError("Trakt bağlantısı kurulamadı (${e.code}). Client Secret'ı kontrol edin")
                }
            }
        }
        throw UserError("Kodun süresi doldu, yeniden deneyin")
    }

    suspend fun disconnect() {
        val c = config
        attempt { post("/oauth/revoke", buildJsonObject { put("token", c.accessToken); put("client_id", c.clientId); put("client_secret", c.clientSecret) }.toString(), auth = false) }
        store.update { it.copy(trakt = TraktConfig(clientId = c.clientId, clientSecret = c.clientSecret), traktQueue = emptyList()) }
    }

    suspend fun watchlist(): List<Title> = (get("/sync/watchlist?extended=full") as? JsonArray).orEmpty().mapNotNull { item ->
        val series = item.str("type") == "show"
        val m = item.obj(if (series) "show" else "movie") ?: return@mapNotNull null
        val imdb = m.obj("ids").str("imdb")
        val tmdb = m.obj("ids").str("tmdb")
        Title(
            type = if (series) "series" else "movie", id = imdb ?: tmdb?.let { "tmdb:$it" } ?: return@mapNotNull null,
            name = m.str("title") ?: return@mapNotNull null, year = m.str("year"), overview = m.str("overview"), imdbId = imdb, tmdbId = tmdb,
            poster = imdb?.let { "https://images.metahub.space/poster/medium/$it/img" },
        )
    }

    suspend fun setWatchlist(ref: TitleRef, add: Boolean) {
        val body = buildJsonObject {
            putJsonArray(if (ref.type == "series") "shows" else "movies") { addJsonObject { ids(ref) } }
        }
        post(if (add) "/sync/watchlist" else "/sync/watchlist/remove", body.toString())
    }

    enum class Event { start, pause, stop }

    /** Tamamlanan izleme gönderilemezse kuyruğa yazılır ve bağlantı gelince geçmişe eklenir. */
    suspend fun scrobble(event: Event, ref: TitleRef, percent: Float) {
        if (!config.connected || (ref.imdbId == null && ref.tmdbId == null)) return
        val body = buildJsonObject {
            put("progress", percent.coerceIn(0f, 100f))
            item(ref)
        }
        attempt { post("/scrobble/$event", body.toString()) }.onFailure { e ->
            // 409: Trakt bu izlemeyi zaten kaydetmiş.
            if (event == Event.stop && percent >= 80 && (e as? HttpError)?.code != 409) enqueue(ref)
        }
    }

    private fun enqueue(ref: TitleRef) {
        val at = Instant.fromEpochMilliseconds(Clock.System.now().toEpochMilliseconds()).toString()
        val entry = buildJsonObject {
            if (ref.type == "series") putJsonArray("shows") {
                addJsonObject {
                    ids(ref)
                    putJsonArray("seasons") { addJsonObject { put("number", ref.season); putJsonArray("episodes") { addJsonObject { put("number", ref.episode); put("watched_at", at) } } } }
                }
            } else putJsonArray("movies") { addJsonObject { put("watched_at", at); ids(ref) } }
        }.toString()
        store.update { it.copy(traktQueue = it.traktQueue + entry) }
    }

    suspend fun flushQueue() {
        if (!config.connected) return
        for (entry in store.value.traktQueue) {
            val result = attempt { post("/sync/history", entry) }
            val code = (result.exceptionOrNull() as? HttpError)?.code
            // Kalıcı ret (4xx) kuyruğu sonsuza dek tıkamasın.
            if (result.isSuccess || (code != null && code in 400..499 && code != 401 && code != 429)) {
                store.update { it.copy(traktQueue = it.traktQueue - entry) }
            } else return
        }
    }

    private fun JsonObjectBuilder.ids(ref: TitleRef) = putJsonObject("ids") {
        ref.imdbId?.let { put("imdb", it) }
        ref.tmdbId?.toLongOrNull()?.let { put("tmdb", it) }
    }

    private fun JsonObjectBuilder.item(ref: TitleRef) {
        if (ref.type == "series") {
            putJsonObject("show") { ids(ref) }
            putJsonObject("episode") { put("season", ref.season); put("number", ref.episode) }
        } else putJsonObject("movie") { ids(ref) }
    }

    private suspend fun get(path: String) = http.parse(authorized { http.call("GET", base + path, headers(true), null) })

    private suspend fun post(path: String, body: String, auth: Boolean = true): JsonElement {
        val text = if (auth) authorized { http.call("POST", base + path, headers(true), body) } else http.call("POST", base + path, headers(false), body)
        return if (text.isBlank()) kotlinx.serialization.json.JsonNull else http.parse(text)
    }

    private suspend fun authorized(call: suspend () -> String): String {
        val used = config.accessToken
        if (used.isEmpty()) throw UserError("Trakt hesabı bağlı değil")
        if (config.expiresAt - Clock.System.now().toEpochMilliseconds() < 60_000) refresh(used)
        return try {
            call()
        } catch (e: HttpError) {
            if (e.code != 401) throw e
            refresh(config.accessToken)
            call()
        }
    }

    private suspend fun refresh(old: String) = refreshing.withLock {
        if (config.accessToken != old) return@withLock // başka bir istek yenilemiş
        try {
            saveTokens(http.parse(http.call("POST", "$base/oauth/token", headers(false), buildJsonObject {
                put("refresh_token", config.refreshToken)
                put("client_id", config.clientId)
                put("client_secret", config.clientSecret)
                put("redirect_uri", "urn:ietf:wg:oauth:2.0:oob")
                put("grant_type", "refresh_token")
            }.toString())))
        } catch (e: HttpError) {
            if (e.code in 400..401) {
                store.update { it.copy(trakt = it.trakt.copy(accessToken = "", refreshToken = "", expiresAt = 0)) }
                throw UserError("Trakt oturumu sona erdi, yeniden bağlanın", e)
            }
            throw e
        }
    }

    private fun saveTokens(r: JsonElement) {
        val seconds = r.str("expires_in")?.toLongOrNull() ?: 86_400
        store.update {
            it.copy(trakt = it.trakt.copy(
                accessToken = r.str("access_token") ?: throw UserError("Trakt beklenmeyen yanıt verdi"), refreshToken = r.str("refresh_token").orEmpty(),
                expiresAt = Clock.System.now().toEpochMilliseconds() + seconds * 1000,
            ))
        }
    }

    private fun headers(auth: Boolean) = buildMap {
        put("trakt-api-version", "2")
        put("trakt-api-key", config.clientId)
        if (auth) put("Authorization", "Bearer ${config.accessToken}")
    }
}
