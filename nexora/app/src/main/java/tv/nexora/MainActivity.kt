package tv.nexora

import android.net.Uri
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.focus.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.*
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.*
import androidx.compose.ui.viewinterop.AndroidView
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.media3.common.PlaybackException
import androidx.media3.common.Player
import androidx.media3.exoplayer.ExoPlayer
import androidx.media3.ui.PlayerView
import java.io.Reader
import java.net.URL
import javax.net.ssl.HttpsURLConnection
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch
import kotlinx.coroutines.flow.first
import tv.nexora.core.*

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContent { MaterialTheme(colorScheme = darkColorScheme(primary = mint)) { TvHome() } }
    }
}

private val mint = Color(0xFF80F5D4)
private val ink = Color(0xFF080D19)
private val muted = Color(0xFFB7C2D6)

@Composable
private fun TvHome() {
    val context = LocalContext.current
    val owner = LocalLifecycleOwner.current
    val prefs = remember { context.getSharedPreferences("tv", 0) }
    val player = remember { ExoPlayer.Builder(context).build() }
    val output = remember { Media3Output(player) }
    val directory = remember { M3uDirectory(output) }
    val scope = rememberCoroutineScope()
    var channels by remember { mutableStateOf(emptyList<Channel>()) }
    var favorites by remember { mutableStateOf(prefs.getStringSet("stars", null)?.toSet().orEmpty()) }
    var page by remember { mutableIntStateOf(0) }
    var feeds by remember { mutableStateOf(emptyList<Feed>()) }
    var playing by remember { mutableStateOf<Channel?>(null) }
    var selected by remember { mutableStateOf<String?>(null) }
    var notice by remember { mutableStateOf("") }
    var loading by remember { mutableStateOf(false) }
    var dialog by remember { mutableStateOf(false) }
    val list = rememberLazyListState()
    val sourceFocus = remember { FocusRequester() }
    val rowFocus = remember { FocusRequester() }
    val visible = remember(channels, page, favorites) {
        if (page == 1) channels.filter { it.channelId in favorites } else channels
    }

    fun leave() {
        directory.stop()
        playing = null
    }
    DisposableEffect(owner, player) {
        val listener = object : Player.Listener {
            override fun onPlayerError(error: PlaybackException) {
                if (playing != null) {
                    notice = "Yayın açılmadı. Bağlantıyı veya yayın biçimini kontrol et."
                    leave()
                }
            }
        }
        val observer = LifecycleEventObserver { _, event ->
            if (event == Lifecycle.Event.ON_STOP && playing != null) leave()
        }
        player.addListener(listener)
        owner.lifecycle.addObserver(observer)
        onDispose {
            owner.lifecycle.removeObserver(observer)
            player.removeListener(listener)
            output.close()
            player.release()
        }
    }
    fun importList(open: () -> Reader) {
        if (loading) return
        loading = true
        notice = ""
        scope.launch {
            try {
                directory.replace("local", open)
                channels = directory.channels("local")
                page = 0
                selected = channels.first().channelId
                list.scrollToItem(0)
            } catch (e: CancellationException) {
                throw e
            } catch (_: Exception) {
                notice = "Liste okunamadı. M3U dosyasını veya HTTPS adresini kontrol et."
            } finally {
                loading = false
            }
        }
    }
    val picker = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri: Uri? ->
        if (uri != null) importList { checkNotNull(context.contentResolver.openInputStream(uri)).reader() }
    }
    if (playing != null) {
        BackHandler { leave() }
        AndroidView(factory = { PlayerView(it).apply {
            this.player = player
            useController = false
            keepScreenOn = true
        } }, modifier = Modifier.fillMaxSize().background(Color.Black))
        return
    }
    val index = remember(visible, selected) {
        visible.indexOfFirst { it.channelId == selected }.coerceAtLeast(0)
    }
    LaunchedEffect(page, loading, dialog, visible) {
        if (dialog || loading || page >= 2) return@LaunchedEffect
        if (visible.isEmpty()) sourceFocus.requestFocus()
        else {
            list.scrollToItem(index)
            snapshotFlow { list.layoutInfo.visibleItemsInfo.any { it.index == index } }
                .first { it }
            rowFocus.requestFocus()
        }
    }
    BackHandler(page != 0 && !dialog) { page = 0 }
    Row(Modifier.fillMaxSize().background(ink)) {
        Column(Modifier.fillMaxHeight().width(172.dp).background(Color(0xFF0D1425))
            .padding(horizontal = 14.dp, vertical = 26.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text("NEXORA", Modifier.padding(start = 10.dp, bottom = 27.dp), mint,
                fontSize = 20.sp, fontWeight = FontWeight.Black, letterSpacing = 3.sp)
            listOf("Canlı TV", "Favoriler", "Filmler", "Diziler").forEachIndexed { i, title ->
                Tile(title, active = page == i) { page = i }
            }
            Spacer(Modifier.weight(1f))
            Tile("M3U adresi", Modifier.focusRequester(sourceFocus)) { if (!loading) dialog = true }
            Tile("Dosya aç") {
                if (!loading) try { picker.launch(arrayOf("*/*")) }
                catch (_: android.content.ActivityNotFoundException) { notice = "Dosya seçici yok. M3U adresi seçeneğini kullan." }
            }
        }
        if (page >= 2) Browse(if (page == 2) "movie" else "series", feeds) { feeds = it }
        else Column(Modifier.weight(1f)) {
            Box(Modifier.fillMaxWidth().fillMaxHeight(if (channels.isEmpty()) .63f else .38f)) {
                Horizon()
                Column(Modifier.align(Alignment.CenterStart).padding(start = 28.dp)) {
                    Text("N E X O R A    /    T V", color = mint, fontSize = 11.sp, fontWeight = FontWeight.Bold)
                    Text(if (channels.isEmpty()) "İlk yayınını ekle" else if (page == 0) "Canlı TV" else "Favoriler",
                        color = Color.White, fontWeight = FontWeight.Bold, fontSize = 35.sp)
                    Text(if (channels.isEmpty()) "HTTPS liste adresini gir veya M3U dosyanı aç." else "${visible.size} kanal",
                        color = muted, fontSize = 15.sp)
                }
            }
            Column(Modifier.padding(horizontal = 26.dp, vertical = 10.dp)) {
                if (loading) Text("Liste yükleniyor…", color = mint)
                if (notice.isNotEmpty()) Text(notice, color = Color(0xFFFFB99D), fontSize = 14.sp)
                if (visible.isEmpty() && !loading) {
                    Text(if (channels.isEmpty()) "Kaynak eklemek için soldaki menüyü kullan."
                        else "Canlı TV’de yıldızı seçerek favori kanal ekle.", color = muted)
                }
                if (!loading) LazyColumn(state = list, verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    itemsIndexed(visible, key = { _, item -> item.channelId }) { i, item ->
                        val starred = item.channelId in favorites
                        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                            val focus = if (i == index) Modifier.focusRequester(rowFocus) else Modifier
                            Tile("${i + 1}    ${item.name}", Modifier.weight(1f).then(focus), detail = item.group) {
                                selected = item.channelId
                                notice = ""
                                scope.launch {
                                    directory.play(item.sourceId, item.channelId)
                                    playing = item
                                }
                            }
                            Tile(if (starred) "★" else "☆", Modifier.width(54.dp), active = starred) {
                                favorites = if (starred) favorites - item.channelId else favorites + item.channelId
                                prefs.edit().putStringSet("stars", favorites).apply()
                            }
                        }
                    }
                }
            }
        }
    }
    if (dialog) AddressDialog({ dialog = false }) { address ->
        dialog = false
        importList {
            val connection = URL(address).openConnection() as HttpsURLConnection
            connection.connectTimeout = 10000
            connection.readTimeout = 15000
            connection.inputStream.reader()
        }
    }
}

@Composable
internal fun AddressDialog(cancel: () -> Unit, title: String = "M3U liste adresi", load: (String) -> Unit) {
    var address by remember { mutableStateOf("") }
    val focus = remember { FocusRequester() }
    AlertDialog(onDismissRequest = cancel, title = { Text(title) },
        text = {
            OutlinedTextField(address, { address = it }, Modifier.focusRequester(focus),
                singleLine = true, visualTransformation = PasswordVisualTransformation(),
                placeholder = { Text("https://…") })
            LaunchedEffect(Unit) { focus.requestFocus() }
        },
        confirmButton = { Button({ load(address.trim()) }, enabled = address.trim().startsWith("https://")) { Text("Yükle") } },
        dismissButton = { TextButton(cancel) { Text("Vazgeç") } })
}

@Composable
internal fun Tile(title: String, modifier: Modifier = Modifier, active: Boolean = false,
                 detail: String? = null, click: () -> Unit) {
    var focused by remember { mutableStateOf(false) }
    val shape = RoundedCornerShape(10.dp)
    val color = if (focused) ink else if (active) mint else Color.White
    Row(modifier.fillMaxWidth().height(46.dp).onFocusChanged { focused = it.isFocused }
        .background(if (focused) mint else if (active) Color(0xFF17413F) else Color(0xFF172034), shape)
        .clickable(onClick = click).padding(horizontal = 13.dp), verticalAlignment = Alignment.CenterVertically) {
        Text(title, Modifier.weight(1f), color, fontSize = 16.sp, fontWeight = FontWeight.SemiBold,
            maxLines = 1, overflow = TextOverflow.Ellipsis)
        if (detail != null) Text(detail, Modifier.widthIn(max = 150.dp), color.copy(alpha = .8f),
            fontSize = 13.sp, maxLines = 1, overflow = TextOverflow.Ellipsis)
    }
}

@Composable
internal fun Horizon() {
    Canvas(Modifier.fillMaxSize()) {
        val w = size.width
        val h = size.height
        drawRect(Brush.verticalGradient(listOf(Color(0xFF132148), Color(0xFF9265AA), Color(0xFFFF916C))))
        drawCircle(Color(0xFFFFDBA4), h * .21f, Offset(w * .77f, h * .50f))
        listOf(0xFF594676, 0xFF30335A, 0xFF141E38).forEachIndexed { layer, shade ->
            val ridge = Path().apply {
                moveTo(0f, h)
                for (i in 0..120) {
                    val x = i / 120f
                    val y = .56 + layer * .14 + .12 * kotlin.math.sin(x * 13 + layer * 5.0) +
                        .045 * kotlin.math.sin(x * 38 + layer * 2.0) + .012 * kotlin.math.sin(x * 171.0)
                    lineTo(w * x, h * y.toFloat())
                }
                lineTo(w, h)
                close()
            }
            drawPath(ridge, Color(shade))
        }
        drawRect(Brush.horizontalGradient(listOf(ink, ink.copy(alpha = .7f), Color.Transparent)))
        drawRect(Brush.verticalGradient(listOf(Color.Transparent, ink), startY = h * .7f))
    }
}
