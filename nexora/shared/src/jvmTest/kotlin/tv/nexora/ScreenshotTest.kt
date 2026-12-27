package tv.nexora

import androidx.compose.ui.ImageComposeScene
import androidx.compose.ui.InternalComposeUiApi
import androidx.compose.ui.focus.FocusDirection
import androidx.compose.ui.focus.FocusManager
import androidx.compose.ui.input.key.Key
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.input.key.KeyEvent
import androidx.compose.ui.input.key.KeyEventType
import androidx.compose.ui.unit.Density
import kotlinx.coroutines.runBlocking
import okio.Path.Companion.toOkioPath
import org.jetbrains.skia.EncodedImageFormat
import tv.nexora.data.*
import tv.nexora.player.EngineState
import tv.nexora.ui.NexoraApp
import java.io.File
import java.nio.file.Files
import kotlin.test.*

/** Arayüzü yalnız kumanda tuşlarıyla gezer; görüntüleri build/screens klasörüne yazar. Veriler örnektir. */
@OptIn(InternalComposeUiApi::class)
class ScreenshotTest {
    private val out = File("build/screens").apply { mkdirs() }

    private class Driver(val scene: ImageComposeScene, val out: File) {
        lateinit var focus: FocusManager
        private var time = 0L
        fun settle(frames: Int = 25) = repeat(frames) { time += 33_000_000; scene.render(time).close(); Thread.sleep(12) }
        fun press(k: Key, times: Int = 1) = repeat(times) {
            // Android, tüketilmeyen yön tuşlarını odak hareketine çevirir; masaüstü çevirmez.
            if (!scene.sendKeyEvent(KeyEvent(k, KeyEventType.KeyDown))) when (k) {
                Key.DirectionUp -> focus.moveFocus(FocusDirection.Up); Key.DirectionDown -> focus.moveFocus(FocusDirection.Down)
                Key.DirectionLeft -> focus.moveFocus(FocusDirection.Left); Key.DirectionRight -> focus.moveFocus(FocusDirection.Right)
            }
            scene.sendKeyEvent(KeyEvent(k, KeyEventType.KeyUp)); settle(10)
        }
        fun shot(name: String) { settle(); scene.render(time).use { File(out, "$name.png").writeBytes(it.encodeToData(EncodedImageFormat.PNG)!!.bytes) } }
    }

    private fun graph(fill: Boolean): Pair<AppGraph, JvmPlatform> {
        val dir = Files.createTempDirectory("nexora-ui").toOkioPath()
        val platform = JvmPlatform(dir, dir)
        val graph = AppGraph(platform)
        graph.store.update { it.copy(defaultsInstalled = true) }
        if (fill) runBlocking {
            val dao = platform.database().open().library()
            val names = listOf("Örnek 1 HD", "Örnek 1 FHD", "Örnek Haber", "Örnek Spor HD", "Örnek Belgesel 4K", "Örnek Çocuk", "Örnek Müzik", "Örnek Sinema")
            val items = names.mapIndexed { i, n ->
                val c = NameCleaner.clean(n)
                Item(itemId("s", n), "s", Kind.LIVE, n, c.title, null, c.quality, c.mergeKey, fold(c.title), if (i < 5) "Ulusal" else "Tematik", "http://x/$i", null, "e$i", "{}", if (i == 0) 3 else 0, i)
            }
            dao.replaceItems("s", items)
            val hour = 3_600_000L
            val base = now() / hour * hour
            dao.replaceProgrammes("s", items.flatMapIndexed { i, _ -> (-3..5).map { h -> ProgrammeRow("s", "e$i", base + h * hour, base + (h + 1) * hour, listOf("Ana Haber", "Gündem", "Doğa Rehberi")[(i + h + 3) % 3], "Örnek program açıklaması.") } })
            graph.store.update { it.copy(sources = listOf(IptvSource("s", "Örnek kaynak", SourceType.M3U, "", status = SourceStatus(8, updatedAt = now(), programmes = 72))), favorites = listOf(items[2].id), recentChannels = items.take(5).map { i -> i.id }) }
        }
        return graph to platform
    }

    private fun scene(graph: AppGraph, w: Int, h: Int, density: Float, block: Driver.() -> Unit) {
        lateinit var manager: FocusManager
        val s = ImageComposeScene(w, h, Density(density)) { manager = LocalFocusManager.current; NexoraApp(graph) }
        try { Driver(s, out).apply { settle(3); focus = manager }.block() } finally { s.close() }
    }

    @Test fun `ilk acilis`() = scene(graph(false).first, 1920, 1080, 2f) { shot("01-ilk-acilis"); press(Key.Enter); shot("02-kaynak-ekle") }

    @Test fun `kumandayla kanal sec geri don odak ayni kanalda`() {
        val (graph, platform) = graph(true)
        scene(graph, 1920, 1080, 2f) {
            shot("03-ana-sayfa")
            press(Key.DirectionLeft); shot("04-menu")
            // Menüde Canlı TV'ye in, aç, kanal listesinde ikinci kanala git ve oynat.
            press(Key.DirectionDown, 2); press(Key.Enter); shot("06-canli-tv")
            press(Key.DirectionRight); press(Key.DirectionDown, 2); shot("07-kanal-odagi")
            press(Key.Enter); settle(40)
            val opened = platform.engine.opened.single().first
            assertTrue(opened.live)
            platform.engine.state.value = EngineState(playing = true, buffering = false, info = listOf("Çözünürlük" to "1920×1080"))
            shot("08-oynatici")
            JvmBack.press(); settle(); JvmBack.press(); settle(30); shot("09-geri-donus")
            // Geri dönünce OK aynı kanalı yeniden açmalı.
            press(Key.Enter); settle(40)
            assertEquals(listOf(opened.id, opened.id), platform.engine.opened.map { it.first.id })
        }
    }

    @Test fun `yayin acilmazsa yedege gecer ve yeniden denenir`() {
        val (graph, platform) = graph(true)
        val engine = platform.engine
        scene(graph, 1920, 1080, 2f) {
            settle(); press(Key.Enter); settle(40) // Örnek 1: HD ve FHD yayınları
            val urls = { engine.opened.map { it.first.url } }
            assertEquals(listOf("http://x/0"), urls())
            engine.state.value = EngineState(error = "Yayın sağlayıcısına ulaşılamıyor"); settle(40)
            assertEquals(listOf("http://x/0", "http://x/1"), urls())
            engine.state.value = EngineState(error = "Yayın sağlayıcısına ulaşılamıyor", buffering = false); settle(40); shot("10-hata")
            assertEquals(2, urls().size)
            press(Key.Enter); settle(40) // odak kendiliğinden "Yeniden dene"de olmalı
            assertEquals(listOf("http://x/0", "http://x/1", "http://x/0"), urls())
            engine.state.value = EngineState(playing = true, buffering = false); settle(40); shot("11-toparlandi")
            press(Key.Enter); assertFalse(engine.state.value.playing) // odak "Duraklat"a dönmeli
        }
    }

    @Test fun `telefon`() = scene(graph(true).first, 1080, 2340, 2.75f) { shot("05-telefon") }
}
