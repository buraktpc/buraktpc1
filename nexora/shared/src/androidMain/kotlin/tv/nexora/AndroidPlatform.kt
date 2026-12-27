package tv.nexora

import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.net.Uri
import androidx.compose.runtime.Composable
import androidx.room.Room
import tv.nexora.data.NexoraDb
import tv.nexora.player.Media3Engine
import tv.nexora.player.PlayerEngine
import io.ktor.client.HttpClient
import io.ktor.client.engine.okhttp.OkHttp
import okhttp3.OkHttpClient
import okio.Path.Companion.toOkioPath
import java.util.concurrent.TimeUnit

class AndroidPlatform(private val context: Context) : Platform {
    private val okHttp = OkHttpClient.Builder().connectTimeout(15, TimeUnit.SECONDS).readTimeout(30, TimeUnit.SECONDS).build()
    override val dataDir = context.filesDir.toOkioPath()
    override val cacheDir = context.cacheDir.toOkioPath()
    override fun httpClient() = HttpClient(OkHttp) { engine { preconfigured = okHttp } }
    override fun database() = Room.databaseBuilder<NexoraDb>(context, context.getDatabasePath("nexora.db").absolutePath)
    override fun playerEngine(): PlayerEngine = Media3Engine(context, okHttp)
    override fun openUrl(url: String) {
        try {
            context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(url)).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        } catch (e: ActivityNotFoundException) {
            android.widget.Toast.makeText(context, "Bu bağlantıyı açabilecek bir uygulama yok", android.widget.Toast.LENGTH_LONG).show()
        }
    }
}

@Composable
actual fun BackHandler(enabled: Boolean, onBack: () -> Unit) = androidx.activity.compose.BackHandler(enabled, onBack)
