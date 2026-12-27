package tv.nexora.player

import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import tv.nexora.data.Playable
import tv.nexora.data.PlayerPrefs
import kotlinx.coroutines.flow.StateFlow

data class Track(val id: String, val label: String, val selected: Boolean)

enum class Aspect(val label: String) { FIT("Sığdır"), FILL("Doldur"), ZOOM("Yakınlaştır") }

data class EngineState(
    val playing: Boolean = false,
    val buffering: Boolean = true,
    val position: Long = 0,
    val duration: Long = 0,
    val buffered: Long = 0,
    val seekable: Boolean = false,
    val ended: Boolean = false,
    /** Kullanıcıya gösterilecek hata; motorun kendi yeniden denemeleri bittikten sonra dolar. */
    val error: String? = null,
    val audio: List<Track> = emptyList(),
    val text: List<Track> = emptyList(),
    val video: List<Track> = emptyList(),
    /** Yalnız gerçekten okunabilen teknik bilgiler (çözünürlük, codec...). */
    val info: List<Pair<String, String>> = emptyList(),
)

/** Platform oynatıcısı sözleşmesi. Android: Media3, iOS: VLC. Arayüz yalnız bunu bilir. */
interface PlayerEngine {
    val state: StateFlow<EngineState>
    fun open(playable: Playable, startAt: Long, prefs: PlayerPrefs)
    fun setPlaying(playing: Boolean)
    fun seekTo(position: Long)
    fun setSpeed(speed: Float)
    fun selectAudio(id: String)
    /** null altyazıyı kapatır. */
    fun selectText(id: String?)
    /** null otomatik kaliteye döner. */
    fun selectVideo(id: String?)
    fun setAspect(aspect: Aspect)
    fun release()

    @Composable
    fun Surface(modifier: Modifier)
}
