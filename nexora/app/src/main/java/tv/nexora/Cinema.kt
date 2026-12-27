package tv.nexora

import android.view.KeyEvent as K
import androidx.activity.compose.BackHandler
import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.draw.clip
import androidx.compose.ui.focus.*
import androidx.compose.ui.graphics.*
import androidx.compose.ui.input.key.*
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.*
import androidx.compose.ui.viewinterop.AndroidView
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import androidx.lifecycle.*
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.media3.common.*
import androidx.media3.exoplayer.ExoPlayer
import androidx.media3.ui.PlayerView
import coil.compose.AsyncImage
import kotlinx.coroutines.*
import java.util.Locale

internal fun clock(ms: Long): String {
    val t = ms.coerceAtLeast(0) / 1000
    return if (t >= 3600) String.format(Locale.ROOT, "%d:%02d:%02d", t/3600, t/60%60, t%60)
        else String.format(Locale.ROOT, "%02d:%02d", t/60, t%60)
}

internal fun seekTarget(position: Long, delta: Long, duration: Long): Long =
    (position + delta).coerceIn(0L, duration.coerceAtLeast(0L))

internal fun checkpoint(ms: Long, duration: Long) =
    if (duration <= 0 || ms < 1000 || ms >= duration - minOf(15000L, duration / 20)) 0L else ms

@Composable
private fun Wordmark(name: String, logo: String?, small: Boolean) {
    var loaded by remember(logo) { mutableStateOf(false) }
    Box(Modifier.widthIn(max = if (small) 320.dp else 470.dp).height(if (small) 56.dp else 94.dp),
        contentAlignment = Alignment.CenterStart) {
        if (!loaded) Text(name, color = Color.White, fontWeight = FontWeight.Black,
            fontSize = if (small) 22.sp else 35.sp, lineHeight = if (small) 25.sp else 40.sp,
            maxLines = 2, overflow = TextOverflow.Ellipsis)
        if (logo != null) AsyncImage(logo, name, Modifier.fillMaxSize(), alignment = Alignment.CenterStart,
            contentScale = ContentScale.Fit, onSuccess = { loaded = true })
    }
}

@Composable
internal fun Detail(item: TitleCard, film: Boolean, close: () -> Unit) {
    val context = LocalContext.current
    val prefs = remember { context.getSharedPreferences("progress", 0) }
    val first = remember { FocusRequester() }
    var entry by remember { mutableStateOf(false) }
    var failed by remember { mutableStateOf(false) }
    var url by remember { mutableStateOf<String?>(null) }
    val vault = remember { Vault(context) }
    val sourceKey = remember(item, film) { "vod.${film}.${item.id}.${item.name}" }
    var vaultWarning by remember { mutableStateOf(false) }
    var addressChanged by remember { mutableStateOf(false) }
    LaunchedEffect(sourceKey) {
        try {
            val saved = withContext(Dispatchers.IO) { vault.read(sourceKey) }
            if (!addressChanged) url = saved
        } catch (e: CancellationException) { throw e }
        catch (_: Exception) { vaultWarning = true }
    }
    LaunchedEffect(url) {
        val value = url ?: return@LaunchedEffect
        if (addressChanged) try {
            withContext(Dispatchers.IO) { vault.save(sourceKey, value) }
        } catch (e: CancellationException) { throw e }
        catch (_: Exception) { vaultWarning = true }
    }
    var watching by remember { mutableStateOf(false) }
    var start by remember { mutableLongStateOf(0L) }
    val key = remember(url) { url?.let { address ->
        java.security.MessageDigest.getInstance("SHA-256").digest((item.id + "\u0000" + address).toByteArray())
            .joinToString("") { "%02x".format(it) }
    } }
    Dialog(onDismissRequest = { if (watching) watching = false else close() },
        properties = DialogProperties(usePlatformDefaultWidth = false, decorFitsSystemWindows = false)) {
        val media = url
        val id = key
        if (watching && media != null && id != null) {
            Movie(media, item, id, start) { watching = false }
        } else {
            LaunchedEffect(entry, media) { if (!entry) first.requestFocus() }
            val resume = id?.let { prefs.getLong(it, 0L) } ?: 0L
            Box(Modifier.fillMaxSize().background(ink)) {
                Horizon()
                AsyncImage(item.background ?: item.poster, null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
                Box(Modifier.fillMaxSize().background(Brush.horizontalGradient(
                    listOf(ink, ink.copy(.78f), ink.copy(.1f)))).background(Brush.verticalGradient(
                    listOf(Color.Transparent, ink.copy(.35f), ink))))
                Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(36.dp),
                    verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Text(if (film) "Jadeh    /    FİLM" else "Jadeh    /    DİZİ", color = accent, fontWeight = FontWeight.Bold)
                    Wordmark(item.name, item.logo, false)
                    Text(listOf(item.year, item.runtime, item.genres).filter { it.isNotBlank() }.joinToString("     •     "),
                        color = accent, fontSize = 15.sp, maxLines = 1)
                    Text(item.description.ifBlank { "Açıklama bulunamadı." }, Modifier.fillMaxWidth(.66f),
                        color = Color.White, fontSize = 16.sp, lineHeight = 22.sp, maxLines = 5, overflow = TextOverflow.Ellipsis)
                    Spacer(Modifier.height(6.dp))
                    if (media == null) Text("Bu katalog bilgi sağlar. İzlemek için kendi HTTPS video adresini ekle.",
                        color = Color.White, fontSize = 13.sp)
                    if (vaultWarning) Text("Video adresi bu cihazda saklanamadı.", color = accent)
                    if (failed) Text("Geçerli bir HTTPS video adresi gir.", color = accent)
                    Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        if (media != null) {
                            Tile(if (resume > 0) "Devam  ·  ${clock(resume)}" else "Oynat",
                                Modifier.width(198.dp).focusRequester(first)) { start = resume; watching = true }
                            if (resume > 0) Tile("Baştan izle", Modifier.width(135.dp)) { start = 0; watching = true }
                        }
                        Tile(if (media == null) "Video adresi ekle" else "Kaynağı değiştir",
                            Modifier.width(178.dp).then(if (media == null) Modifier.focusRequester(first) else Modifier)) { entry = true }
                        Tile("Geri", Modifier.width(82.dp)) { close() }
                    }
                }
            }
            if (entry) AddressDialog({ entry = false }, if (film) "Film adresi" else "Bölüm adresi") { value ->
                entry = false
                failed = !runCatching { java.net.URI(value).let { it.scheme == "https" && it.host != null && it.userInfo == null } }.getOrDefault(false)
                if (!failed) { addressChanged = true; url = value }
            }
        }
    }
}

@Composable
private fun Movie(url: String, item: TitleCard, key: String, start: Long, leave: () -> Unit) {
    val context = LocalContext.current
    val lifecycle = LocalLifecycleOwner.current.lifecycle
    val prefs = remember { context.getSharedPreferences("progress", 0) }
    val player = remember { ExoPlayer.Builder(context).build() }
    fun save() {
        if (player.duration > 0 && !player.isCurrentMediaItemLive)
            prefs.edit().putLong(key, checkpoint(player.currentPosition, player.duration)).apply()
    }
    DisposableEffect(player) {
        player.setMediaItem(MediaItem.fromUri(url), start)
        player.prepare()
        player.play()
        val observer = LifecycleEventObserver { _, event ->
            if (event == Lifecycle.Event.ON_STOP) { player.pause(); save() }
        }
        lifecycle.addObserver(observer)
        onDispose { lifecycle.removeObserver(observer); save(); player.release() }
    }
    LaunchedEffect(player) { while (true) { delay(5000); save() } }
    Cinema(player, item.name, item.logo, leave)
}

@Composable
internal fun Cinema(player: Player, title: String, logo: String?, leave: () -> Unit) {
    val main = remember { FocusRequester() }
    val surface = remember { FocusRequester() }
    var show by remember { mutableStateOf(true) }
    var barFocus by remember { mutableStateOf(false) }
    var audio by remember { mutableStateOf(false) }
    var pulse by remember { mutableIntStateOf(0) }
    var state by remember { mutableIntStateOf(player.playbackState) }
    var active by remember { mutableStateOf(false) }
    var pos by remember { mutableLongStateOf(0L) }
    var duration by remember { mutableLongStateOf(0L) }
    var loaded by remember { mutableLongStateOf(0L) }
    var live by remember { mutableStateOf(false) }
    var seek by remember { mutableStateOf(false) }
    var failed by remember { mutableStateOf(false) }
    var speed by remember { mutableFloatStateOf(1f) }
    fun toggle() {
        when {
            failed -> { player.prepare(); player.play() }
            state == Player.STATE_ENDED -> { player.seekToDefaultPosition(); player.play() }
            player.playWhenReady -> player.pause()
            else -> player.play()
        }
    }
    fun skip(by: Long) {
        if (seek) {
            pos = seekTarget(player.currentPosition, by, duration)
            player.seekTo(pos)
        }
    }
    LaunchedEffect(player) {
        while (true) {
            state = player.playbackState
            failed = player.playerError != null
            active = player.isPlaying
            pos = player.currentPosition.coerceAtLeast(0)
            duration = player.duration.coerceAtLeast(0)
            loaded = player.bufferedPosition.coerceAtLeast(0)
            live = player.isCurrentMediaItemLive
            seek = player.isCurrentMediaItemSeekable && duration > 0
            if (failed || state == Player.STATE_ENDED || !player.playWhenReady) show = true
            delay(250)
        }
    }
    LaunchedEffect(pulse, active, show, audio) {
        if (active && show && !audio) { delay(4500); show = false }
    }
    LaunchedEffect(show, audio) { if (!audio) (if (show) main else surface).requestFocus() }
    BackHandler { if (audio) audio = false else leave() }
    Box(Modifier.fillMaxSize().background(Color.Black).onPreviewKeyEvent {
        val event = it.nativeKeyEvent
        if (event.action != K.ACTION_DOWN) return@onPreviewKeyEvent false
        pulse++
        val hidden = !show
        show = true
        when (event.keyCode) {
            K.KEYCODE_MEDIA_PLAY_PAUSE -> { toggle(); true }
            K.KEYCODE_MEDIA_PLAY -> { player.play(); true }
            K.KEYCODE_MEDIA_PAUSE -> { player.pause(); true }
            K.KEYCODE_MEDIA_REWIND -> { skip(-10000); true }
            K.KEYCODE_MEDIA_FAST_FORWARD -> { skip(10000); true }
            K.KEYCODE_DPAD_LEFT, K.KEYCODE_DPAD_RIGHT -> {
                if (hidden) skip(if (event.keyCode == K.KEYCODE_DPAD_LEFT) -10000 else 10000)
                hidden
            }
            K.KEYCODE_DPAD_CENTER, K.KEYCODE_ENTER, K.KEYCODE_DPAD_UP, K.KEYCODE_DPAD_DOWN -> hidden
            else -> false
        }
    }) {
        AndroidView(factory = { PlayerView(it).apply {
            this.player = player
            useController = false
            isFocusable = false
            descendantFocusability = android.view.ViewGroup.FOCUS_BLOCK_DESCENDANTS
            keepScreenOn = true
        } }, modifier = Modifier.fillMaxSize())
        if (state == Player.STATE_BUFFERING) CircularProgressIndicator(Modifier.align(Alignment.Center), color = accent)
        if (!show) Box(Modifier.fillMaxSize().focusRequester(surface).focusable())
        else {
            Box(Modifier.fillMaxSize().background(Brush.verticalGradient(
                0f to ink.copy(.87f), .34f to Color.Transparent, .55f to Color.Transparent, 1f to ink.copy(.98f))))
            Column(Modifier.padding(horizontal = 28.dp, vertical = 20.dp)) {
                Text(if (live) "●   CANLI    /    Jadeh" else "Jadeh", color = accent, fontSize = 13.sp, fontWeight = FontWeight.Bold)
                Wordmark(title, logo, true)
            }
            Column(Modifier.align(Alignment.BottomCenter).padding(horizontal = 26.dp, vertical = 18.dp),
                verticalArrangement = Arrangement.spacedBy(8.dp)) {
                if (failed) Text("Video açılamadı. Adresi veya bağlantıyı kontrol et.", color = Color.White)
                if (duration > 0) {
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                        Text(clock(pos), color = Color.White)
                        Text(if (live) "Canlıya −${clock(duration-pos)}" else "−${clock(duration-pos)}  /  ${clock(duration)}", color = Color.White)
                    }
                    val bar = if (seek) Modifier.onFocusChanged { barFocus = it.isFocused }
                        .onPreviewKeyEvent { event ->
                            val k = event.nativeKeyEvent
                            if (k.action != K.ACTION_DOWN || k.keyCode !in listOf(K.KEYCODE_DPAD_LEFT, K.KEYCODE_DPAD_RIGHT))
                                return@onPreviewKeyEvent false
                            val step = if (k.repeatCount > 5) 30000L else 10000L
                            skip(if (k.keyCode == K.KEYCODE_DPAD_LEFT) -step else step)
                            true
                        }.focusable() else Modifier
                    Box(Modifier.fillMaxWidth().then(bar).height(if (barFocus) 11.dp else 6.dp)
                        .clip(RoundedCornerShape(6.dp)).background(Color.White.copy(if (barFocus) .5f else .2f))) {
                        Box(Modifier.fillMaxWidth((loaded.toFloat()/duration).coerceIn(0f,1f)).fillMaxHeight().background(Color.White.copy(.35f)))
                        Box(Modifier.fillMaxWidth((pos.toFloat()/duration).coerceIn(0f,1f)).fillMaxHeight()
                            .background(Brush.horizontalGradient(listOf(LocalNight.current.glow, accent))))
                    }
                }
                Row(horizontalArrangement = Arrangement.spacedBy(7.dp)) {
                    if (seek) Tile("−10 sn", Modifier.width(93.dp)) { skip(-10000) }
                    TransportButton(main, active, failed, state == Player.STATE_ENDED) { toggle() }
                    if (seek) Tile("+10 sn", Modifier.width(93.dp)) { skip(10000) }
                    if (live && seek) Tile("Canlıya dön", Modifier.width(134.dp)) { player.seekToDefaultPosition() }
                    if (!live && seek) Tile("${speed}×", Modifier.width(87.dp)) {
                        speed = when (speed) { 1f -> 1.25f; 1.25f -> 1.5f; 1.5f -> 2f; 2f -> .75f; else -> 1f }
                        player.setPlaybackSpeed(speed)
                    }
                    Tile("Ses ve altyazı", Modifier.width(153.dp)) { audio = true }
                    Tile("Çık", Modifier.width(68.dp)) { leave() }
                }
            }
        }
        if (audio) TrackChooser(player) { audio = false }
    }
}

@Composable
private fun TrackChooser(player: Player, close: () -> Unit) {
    val groups = player.currentTracks.groups
    AlertDialog(onDismissRequest = close, title = { Text("Ses ve altyazı") }, text = {
        Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            for (type in listOf(C.TRACK_TYPE_AUDIO, C.TRACK_TYPE_TEXT)) {
                Text(if (type == C.TRACK_TYPE_AUDIO) "Ses" else "Altyazı", color = accent)
                if (type == C.TRACK_TYPE_TEXT) Tile("Kapalı") {
                    player.trackSelectionParameters = player.trackSelectionParameters.buildUpon()
                        .setTrackTypeDisabled(type, true).build()
                    close()
                }
                var count = 0
                for (group in groups) if (group.type == type) {
                    for (index in 0 until group.length) if (group.isTrackSupported(index)) {
                        count++
                        val format = group.getTrackFormat(index)
                        val language = format.language?.let { Locale.forLanguageTag(it).getDisplayLanguage(Locale.forLanguageTag("tr")) }
                        Tile(format.label ?: language?.takeIf { it.isNotBlank() } ?: "Parça $count",
                            active = group.isTrackSelected(index)) {
                            player.trackSelectionParameters = player.trackSelectionParameters.buildUpon()
                                .setTrackTypeDisabled(type, false)
                                .setOverrideForType(TrackSelectionOverride(group.mediaTrackGroup, index)).build()
                            close()
                        }
                    }
                }
                if (count == 0) Text("Uygun parça yok", color = Color.White)
            }
        }
    }, confirmButton = { TextButton(close) { Text("Kapat") } })
}

@Composable
private fun TransportButton(ref: FocusRequester, playing: Boolean, error: Boolean, ended: Boolean, click: () -> Unit) {
    var focused by remember { mutableStateOf(false) }
    val tint = if (focused) ink else Color.White
    val caption = when {
        error -> "Yeniden"
        ended -> "Baştan"
        playing -> "Duraklat"
        else -> "Oynat"
    }
    Row(Modifier.width(135.dp).height(46.dp).focusRequester(ref).onFocusChanged { focused = it.isFocused }
        .clip(RoundedCornerShape(24.dp)).background(if (focused) accent else LocalNight.current.glow)
        .clickable(onClick = click), verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(10.dp, Alignment.CenterHorizontally)) {
        Canvas(Modifier.size(15.dp)) {
            val w = size.width
            if (playing) {
                drawRect(tint, size = androidx.compose.ui.geometry.Size(w * .31f, w))
                drawRect(tint, androidx.compose.ui.geometry.Offset(w * .62f, 0f), androidx.compose.ui.geometry.Size(w * .31f, w))
            } else drawPath(Path().apply { moveTo(0f, 0f); lineTo(w, w/2); lineTo(0f,w); close() }, tint)
        }
        Text(caption, color = tint, fontSize = 15.sp, fontWeight = FontWeight.Bold)
    }
}
