package tv.nexora

import android.app.Application
import android.os.Bundle
import android.view.KeyEvent
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import tv.nexora.ui.NexoraApp

class NexoraApplication : Application() {
    val graph by lazy { AppGraph(AndroidPlatform(this)).also { it.repository.start() } }
}

class MainActivity : ComponentActivity() {
    private val graph get() = (application as NexoraApplication).graph

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent { NexoraApp(graph) }
    }

    override fun onStop() {
        super.onStop()
        runCatching { graph.store.flush() }
    }

    /** Kumandaya özgü tuşları ortak arayüzün anladığı tuşlara çevirir. */
    override fun dispatchKeyEvent(event: KeyEvent): Boolean {
        val code = when (event.keyCode) {
            KeyEvent.KEYCODE_CHANNEL_UP, KeyEvent.KEYCODE_MEDIA_NEXT -> KeyEvent.KEYCODE_PAGE_UP
            KeyEvent.KEYCODE_CHANNEL_DOWN, KeyEvent.KEYCODE_MEDIA_PREVIOUS -> KeyEvent.KEYCODE_PAGE_DOWN
            KeyEvent.KEYCODE_MEDIA_PLAY_PAUSE, KeyEvent.KEYCODE_MEDIA_PLAY, KeyEvent.KEYCODE_MEDIA_PAUSE -> KeyEvent.KEYCODE_SPACE
            KeyEvent.KEYCODE_MEDIA_REWIND -> KeyEvent.KEYCODE_F7
            KeyEvent.KEYCODE_MEDIA_FAST_FORWARD -> KeyEvent.KEYCODE_F8
            else -> return super.dispatchKeyEvent(event)
        }
        return super.dispatchKeyEvent(KeyEvent(event.downTime, event.eventTime, event.action, code, event.repeatCount, event.metaState, event.deviceId, event.scanCode, event.flags, event.source))
    }
}
