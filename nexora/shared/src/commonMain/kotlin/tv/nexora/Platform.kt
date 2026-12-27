package tv.nexora

import androidx.compose.runtime.Composable
import androidx.room.RoomDatabase
import tv.nexora.data.Http
import tv.nexora.data.NexoraDb
import tv.nexora.data.Repository
import tv.nexora.data.Store
import tv.nexora.data.open
import tv.nexora.player.PlayerEngine
import tv.nexora.res.Res
import io.ktor.client.HttpClient
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import okio.FileSystem
import okio.Path
import okio.SYSTEM

/** Her platformun sağladığı parçalar. */
interface Platform {
    val dataDir: Path
    val cacheDir: Path
    /** Bütün sertifika doğrulaması ve yönlendirme ayarları platform motorunda kalır. */
    fun httpClient(): HttpClient
    fun database(): RoomDatabase.Builder<NexoraDb>
    fun playerEngine(): PlayerEngine
    fun openUrl(url: String)
}

@Composable
expect fun BackHandler(enabled: Boolean = true, onBack: () -> Unit)

/** Uygulama boyunca tek örnek; bağımlılıklar burada elle bağlanır. */
class AppGraph(val platform: Platform) {
    val scope = CoroutineScope(SupervisorJob() + Dispatchers.Default)
    private val fs = FileSystem.SYSTEM
    private val http = Http(platform.httpClient(), platform.cacheDir / "nexora", fs)
    val store = Store(fs, platform.dataDir / "nexora.json", scope)
    private val runtimeLock = Mutex()
    private var runtime: String? = null
    val repository = Repository(store, platform.database().open().library(), http, scope) {
        runtimeLock.withLock { runtime ?: Res.readBytes("files/plugin-runtime.js").decodeToString().also { runtime = it } }
    }
}
