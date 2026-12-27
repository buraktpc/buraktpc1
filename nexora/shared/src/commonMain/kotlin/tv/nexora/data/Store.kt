package tv.nexora.data

import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.IO
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.serialization.Serializable
import okio.FileSystem
import okio.Path

@Serializable
data class Progress(
    val playable: Playable,
    val position: Long,
    val duration: Long,
    val updatedAt: Long,
) {
    val fraction get() = if (duration > 0) position.toFloat() / duration else 0f
    val finished get() = fraction > 0.92f
}

@Serializable
data class TmdbConfig(val token: String = "", val language: String = "tr-TR", val region: String = "TR")

@Serializable
data class TraktConfig(
    val clientId: String = "",
    val clientSecret: String = "",
    val accessToken: String = "",
    val refreshToken: String = "",
    val expiresAt: Long = 0,
    val username: String = "",
) {
    val connected get() = accessToken.isNotEmpty()
}

@Serializable
data class InstalledAddon(val url: String, val manifest: Manifest, val enabled: Boolean = true)

@Serializable
data class RowPref(val key: String, val hidden: Boolean = false, val title: String? = null)

@Serializable
data class PlayerPrefs(val audio: String = "tr", val subtitle: String = "tr", val subtitlesOn: Boolean = false)

/** Uygulamanın kalıcı durumu. Cihazdaki özel uygulama klasöründe tek dosyada durur. */
@Serializable
data class AppData(
    val sources: List<IptvSource> = emptyList(),
    val addons: List<InstalledAddon> = emptyList(),
    val repos: List<PluginRepo> = emptyList(),
    val tmdb: TmdbConfig = TmdbConfig(),
    val trakt: TraktConfig = TraktConfig(),
    val traktQueue: List<String> = emptyList(),
    val favorites: List<String> = emptyList(),
    val watchlist: List<TitleRef> = emptyList(),
    val recentChannels: List<String> = emptyList(),
    val progress: Map<String, Progress> = emptyMap(),
    val rows: List<RowPref> = emptyList(),
    val searches: List<String> = emptyList(),
    val mergeChannels: Boolean = true,
    val player: PlayerPrefs = PlayerPrefs(),
    val defaultsInstalled: Boolean = false,
)

class Store(private val fs: FileSystem, private val file: Path, scope: CoroutineScope) {
    private val state = MutableStateFlow(read())
    val data: StateFlow<AppData> get() = state
    val value: AppData get() = state.value
    private val dirty = Channel<Unit>(Channel.CONFLATED)

    init {
        scope.launch(Dispatchers.IO) { for (x in dirty) attempt { flush() } }
    }

    fun update(change: (AppData) -> AppData) {
        state.update(change)
        dirty.trySend(Unit)
    }

    /** Önce yanına yazılıp sonra taşınır; elektrik kesilse bile dosya yarım kalmaz. */
    fun flush() {
        val temp = file.parent!! / "${file.name}.tmp"
        fs.write(temp) { writeUtf8(AppJson.encodeToString(AppData.serializer(), state.value)) }
        fs.atomicMove(temp, file)
    }

    private fun read(): AppData {
        fs.createDirectories(file.parent!!)
        if (!fs.exists(file)) return AppData()
        return try {
            AppJson.decodeFromString(AppData.serializer(), fs.read(file) { readUtf8() })
        } catch (e: IllegalArgumentException) {
            // Okunamayan ayarları silme; kurtarılabilsin diye kenara al.
            fs.atomicMove(file, file.parent!! / "${file.name}.bozuk")
            AppData()
        }
    }
}
