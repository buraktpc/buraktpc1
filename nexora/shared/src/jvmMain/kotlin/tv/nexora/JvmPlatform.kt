package tv.nexora

import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.room.Room
import tv.nexora.data.NexoraDb
import tv.nexora.data.Playable
import tv.nexora.data.PlayerPrefs
import tv.nexora.player.Aspect
import tv.nexora.player.EngineState
import tv.nexora.player.PlayerEngine
import io.ktor.client.HttpClient
import io.ktor.client.engine.okhttp.OkHttp
import kotlinx.coroutines.flow.MutableStateFlow
import okio.Path

/** Yalnız testler ve arayüz görüntüleri için; video oynatmaz. */
class JvmPlatform(override val dataDir: Path, override val cacheDir: Path) : Platform {
    val engine = SilentEngine()
    override fun httpClient() = HttpClient(OkHttp)
    override fun database() = Room.databaseBuilder<NexoraDb>(dataDir.resolve("nexora.db").toString())
    override fun playerEngine(): PlayerEngine = engine
    override fun openUrl(url: String) = Unit
}

class SilentEngine : PlayerEngine {
    override val state = MutableStateFlow(EngineState())
    val opened = ArrayList<Pair<Playable, Long>>()
    override fun open(playable: Playable, startAt: Long, prefs: PlayerPrefs) { state.value = EngineState(); opened += playable to startAt }
    override fun setPlaying(playing: Boolean) { state.value = state.value.copy(playing = playing) }
    override fun seekTo(position: Long) { state.value = state.value.copy(position = position) }
    override fun setSpeed(speed: Float) = Unit
    override fun selectAudio(id: String) = Unit
    override fun selectText(id: String?) = Unit
    override fun selectVideo(id: String?) = Unit
    override fun setAspect(aspect: Aspect) = Unit
    override fun release() = Unit
    @Composable override fun Surface(modifier: Modifier) = Unit
}

/** Testlerde kumandanın Geri tuşu: en son açılan etkin işleyici çalışır. */
object JvmBack {
    internal class Entry(var enabled: Boolean, var action: () -> Unit)
    internal val entries = ArrayList<Entry>()
    fun press() { entries.lastOrNull { it.enabled }?.action?.invoke() }
}

@Composable
actual fun BackHandler(enabled: Boolean, onBack: () -> Unit) {
    val entry = remember { JvmBack.Entry(enabled, onBack) }
    SideEffect { entry.enabled = enabled; entry.action = onBack }
    DisposableEffect(entry) { JvmBack.entries += entry; onDispose { JvmBack.entries -= entry } }
}
