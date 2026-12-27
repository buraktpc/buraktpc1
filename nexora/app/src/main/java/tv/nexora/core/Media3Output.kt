package tv.nexora.core

import android.os.Handler
import androidx.media3.common.MediaItem
import androidx.media3.common.Player

/** The screen owns the player. Close this adapter before releasing the player. */
class Media3Output(private val player: Player) : StreamOutput, AutoCloseable {
    private val handler = Handler(player.applicationLooper)
    @Volatile private var closed = false

    override fun start(url: String) = enqueue {
        setMediaItem(MediaItem.fromUri(url))
        prepare()
        play()
    }

    override fun stop() = enqueue {
        stop()
        clearMediaItems()
    }

    @Synchronized
    private fun enqueue(action: Player.() -> Unit) {
        check(!closed) { "Oynatıcı kapatıldı" }
        handler.removeCallbacksAndMessages(null)
        check(handler.post { if (!closed) player.action() })
    }

    @Synchronized
    override fun close() {
        closed = true
        handler.removeCallbacksAndMessages(null)
    }
}
