package tv.nexora.player

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.focusable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.*
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Slider
import androidx.compose.material3.SliderDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusProperties
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.Key
import androidx.compose.ui.input.key.KeyEventType
import androidx.compose.ui.input.key.key
import androidx.compose.ui.input.key.onPreviewKeyEvent
import androidx.compose.ui.input.key.type
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import tv.nexora.BackHandler
import tv.nexora.data.*
import tv.nexora.ui.*
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

private enum class Sheet { AUDIO, TEXT, QUALITY, SPEED, SOURCES, INFO, CHANNELS }

fun duration(ms: Long): String {
    val s = ms / 1000
    fun Long.two() = toString().padStart(2, '0')
    return if (s >= 3600) "${s / 3600}:${(s / 60 % 60).two()}:${(s % 60).two()}" else "${s / 60}:${(s % 60).two()}"
}

@Composable
fun PlayerScreen(app: AppState, data: AppData, request: PlayRequest) {
    val engine = remember { app.graph.platform.playerEngine() }
    val state by engine.state.collectAsState()
    val scope = rememberCoroutineScope()
    var index by remember(request) { mutableStateOf(0) }
    var attemptNo by remember(request) { mutableStateOf(0) }
    var playable by remember(request) { mutableStateOf<Playable?>(null) }
    var error by remember(request) { mutableStateOf<String?>(null) }
    var opening by remember(request) { mutableStateOf(true) }
    var resume by remember(request) { mutableStateOf<Long?>(null) }
    var controls by remember { mutableStateOf(true) }
    var sheet by remember { mutableStateOf<Sheet?>(null) }
    var aspect by remember { mutableStateOf(Aspect.FIT) }
    var speed by remember { mutableStateOf(1f) }
    var touched by remember { mutableStateOf(0) }
    val root = remember { FocusRequester() }
    val main = remember { FocusRequester() }

    fun save() {
        val p = playable ?: return
        val s = engine.state.value
        app.repo.saveProgress(p, s.position, s.duration)
    }
    fun scrobble(event: TraktClient.Event) {
        val ref = playable?.ref ?: return
        val s = engine.state.value
        if (s.duration <= 0) return
        app.graph.scope.launch { app.repo.trakt.scrobble(event, ref, s.position * 100f / s.duration) }
    }
    fun leave() { app.back() }
    fun channel(step: Int) {
        val list = request.channels
        if (list.size > 1) app.playChannel(list[(request.channelIndex + step).mod(list.size)], list)
    }

    DisposableEffect(engine) { onDispose { engine.release() } }
    // Kanal/bölüm değişiminde ve çıkışta son konumu kaydet.
    DisposableEffect(request) { onDispose { save(); scrobble(TraktClient.Event.stop) } }

    LaunchedEffect(request, index, attemptNo) {
        opening = true
        error = null
        attempt { request.candidates[index].resolve() }.onSuccess { p ->
            playable = p
            val saved = data.progress[p.id]?.takeIf { !it.finished }?.position ?: 0
            engine.open(p, resume ?: saved, data.player)
            engine.setAspect(aspect)
        }.onFailure { error = it.userMessage() }
        opening = false
    }
    // Yayın açılmazsa kalınan süreyi koruyarak sıradaki kaynağa geç.
    LaunchedEffect(state.error, error, opening) {
        // Açılış sırasında önceki yayının hatası hâlâ görünebilir; motorun güncel durumuna bak.
        if (opening || (error ?: engine.state.value.error) == null) return@LaunchedEffect
        if (state.position > 0) resume = state.position
        if (index < request.candidates.lastIndex) { app.message = "Bu yayın açılamadı, alternatif deneniyor (${index + 2}/${request.candidates.size})"; index++ }
    }
    LaunchedEffect(request) { while (true) { delay(10_000); if (engine.state.value.playing) save() } }
    var wasPlaying by remember(request) { mutableStateOf(false) }
    LaunchedEffect(state.playing, state.duration > 0) {
        if (state.duration <= 0) return@LaunchedEffect
        if (state.playing) scrobble(TraktClient.Event.start) else if (wasPlaying && !state.ended && !state.buffering) scrobble(TraktClient.Event.pause)
        wasPlaying = state.playing
    }
    LaunchedEffect(state.ended) {
        if (!state.ended) return@LaunchedEffect
        save()
        val next = request.next?.let { attempt { it() }.getOrNull() }
        if (next != null) app.play(next) else leave()
    }
    LaunchedEffect(controls, touched, state.playing, sheet) {
        if (controls && sheet == null && state.playing) { delay(5000); controls = false }
    }
    val failed = (error ?: state.error)?.takeIf { !opening && index == request.candidates.lastIndex }
    val retry = remember { FocusRequester() }
    var hasFocus by remember { mutableStateOf(false) }
    // Odaklı düğme ekrandan kalkarsa kumanda boşta kalmasın.
    LaunchedEffect(controls, sheet, failed != null, hasFocus) {
        delay(60)
        if (sheet == null) runCatching { (if (failed != null) retry else if (controls) main else root).requestFocus() }
    }
    BackHandler { if (sheet != null) sheet = null else if (controls && state.playing) controls = false else leave() }

    Box(
        Modifier.fillMaxSize().background(Color.Black).onFocusChanged { hasFocus = it.hasFocus }.onPreviewKeyEvent { e ->
            if (e.type != KeyEventType.KeyDown) return@onPreviewKeyEvent false
            touched++
            when (e.key) {
                // MainActivity kumandanın kanal ve medya tuşlarını bunlara çevirir.
                Key.PageUp -> { channel(1); true }
                Key.PageDown -> { channel(-1); true }
                Key.Spacebar -> { engine.setPlaying(!state.playing); controls = true; true }
                Key.F7 -> { engine.seekTo((state.position - 30_000).coerceAtLeast(0)); controls = true; true }
                Key.F8 -> { engine.seekTo(state.position + 30_000); controls = true; true }
                else -> if (controls || sheet != null) false else when (e.key) {
                    Key.DirectionUp -> { if (request.channels.isNotEmpty()) channel(-1) else controls = true; true }
                    Key.DirectionDown -> { if (request.channels.isNotEmpty()) channel(1) else controls = true; true }
                    Key.DirectionLeft -> { if (state.seekable) { engine.seekTo((state.position - 10_000).coerceAtLeast(0)); controls = true } else if (request.channels.isNotEmpty()) sheet = Sheet.CHANNELS; true }
                    Key.DirectionRight -> { if (state.seekable) engine.seekTo(state.position + 10_000); controls = true; true }
                    Key.DirectionCenter, Key.Enter, Key.NumPadEnter -> { controls = true; true }
                    else -> false
                }
            }
        },
    ) {
        engine.Surface(Modifier.fillMaxSize())
        Box(Modifier.fillMaxSize().focusRequester(root).focusProperties { canFocus = !controls && sheet == null }.focusable()
            .clickable(remember { MutableInteractionSource() }, null) { if (sheet != null) sheet = null else controls = !controls })
        if (state.buffering && failed == null) CircularProgressIndicator(Modifier.align(Alignment.Center), color = Nx.accent)

        AnimatedVisibility(controls || failed != null, enter = fadeIn(), exit = fadeOut()) {
            Box(Modifier.fillMaxSize().background(Brush.verticalGradient(0f to Color.Black.copy(alpha = 0.75f), 0.35f to Color.Transparent, 0.6f to Color.Transparent, 1f to Color.Black.copy(alpha = 0.88f)))) {
                Column(Modifier.align(Alignment.TopStart).safeDrawingPadding().padding(28.dp, 22.dp)) {
                    Text(playable?.title ?: request.title, style = MaterialTheme.typography.headlineSmall, maxLines = 1, overflow = TextOverflow.Ellipsis)
                    playable?.subtitle?.let { Muted(it) }
                    if (request.channels.isNotEmpty()) MiniEpg(app, request)
                }
                if (failed != null) Column(Modifier.align(Alignment.Center), Arrangement.spacedBy(14.dp), Alignment.CenterHorizontally) {
                    Text("Yayın açılamadı", style = MaterialTheme.typography.headlineSmall)
                    Muted(failed)
                    NxButton("Yeniden dene", { controls = true; index = 0; attemptNo++ }, Modifier.focusRequester(retry), primary = true)
                }
                Column(Modifier.align(Alignment.BottomStart).fillMaxWidth().safeDrawingPadding().padding(28.dp, 18.dp), Arrangement.spacedBy(8.dp)) {
                    if (state.seekable && state.duration > 0) SeekBar(state) { engine.seekTo(it); touched++ }
                    Controls(app, state, request, main, playable, aspect, { engine.setPlaying(!state.playing) }, {
                        aspect = Aspect.entries[(aspect.ordinal + 1) % Aspect.entries.size]; engine.setAspect(aspect)
                    }, ::channel, { step -> engine.seekTo((state.position + step).coerceIn(0, state.duration)) }, {
                        scope.launch { val n = request.next?.let { attempt { it() }.getOrNull() }; if (n != null) app.play(n) else app.message = "Sonraki bölüm için kaynak bulunamadı" }
                    }, { sheet = it }, ::leave)
                }
            }
        }
        sheet?.let { s ->
            val choices: Pair<String, List<Pair<Track, () -> Unit>>> = when (s) {
                Sheet.AUDIO -> "Ses" to state.audio.map { it to { engine.selectAudio(it.id) } }
                Sheet.TEXT -> "Altyazı" to (listOf(Track("", "Kapalı", state.text.none { it.selected }) to { engine.selectText(null) }) + state.text.map { it to { engine.selectText(it.id) } })
                Sheet.QUALITY -> "Kalite" to (listOf(Track("", "Otomatik", state.video.none { it.selected }) to { engine.selectVideo(null) }) + state.video.map { it to { engine.selectVideo(it.id) } })
                Sheet.SPEED -> "Hız" to listOf(0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f).map { v -> Track("$v", "${v}x", v == speed) to { speed = v; engine.setSpeed(v) } }
                Sheet.SOURCES -> "Yayın kaynağı" to request.candidates.mapIndexed { i, c -> Track("$i", c.label, i == index) to { resume = state.position.takeIf { state.seekable }; index = i } }
                Sheet.CHANNELS -> "Kanallar" to request.channels.mapIndexed { i, g -> Track(g.main.id, g.main.title, i == request.channelIndex) to { app.playChannel(g, request.channels) } }
                Sheet.INFO -> "Yayın bilgisi" to state.info.map { (k, v) -> Track(k, "$k: $v", false) to {} }
            }
            Choices(choices.first, choices.second, Modifier.align(if (s == Sheet.CHANNELS) Alignment.CenterStart else Alignment.CenterEnd)) { if (s != Sheet.INFO) sheet = null }
        }
    }
}

@Composable
private fun MiniEpg(app: AppState, request: PlayRequest) {
    val item = request.channels.getOrNull(request.channelIndex)?.main ?: return
    val list by produceState(emptyList<ProgrammeRow>(), item) { value = app.repo.schedule(item).filter { it.end > now() }.take(2) }
    list.forEachIndexed { i, p -> Text("${if (i == 0) "Şimdi" else "Sırada"}  ${clock(p.start)}  ${p.title}", color = if (i == 0) Nx.text else Nx.muted, style = MaterialTheme.typography.bodyMedium, maxLines = 1) }
}

@Composable
private fun SeekBar(state: EngineState, onSeek: (Long) -> Unit) = Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
    var drag by remember { mutableStateOf<Float?>(null) }
    Text(duration(drag?.let { (it * state.duration).toLong() } ?: state.position), style = MaterialTheme.typography.labelMedium)
    Slider(
        drag ?: (state.position.toFloat() / state.duration).coerceIn(0f, 1f), { drag = it }, Modifier.weight(1f).focusProperties { canFocus = false },
        onValueChangeFinished = { drag?.let { onSeek((it * state.duration).toLong()) }; drag = null },
        colors = SliderDefaults.colors(thumbColor = Color.White, activeTrackColor = Nx.accent, inactiveTrackColor = Color.White.copy(alpha = 0.25f)),
    )
    Text(duration(state.duration), style = MaterialTheme.typography.labelMedium)
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun Controls(
    app: AppState, state: EngineState, request: PlayRequest, main: FocusRequester, playable: Playable?, aspect: Aspect, onToggle: () -> Unit, onAspect: () -> Unit,
    onChannel: (Int) -> Unit, onSeek: (Long) -> Unit, onNext: () -> Unit, onSheet: (Sheet) -> Unit, onLeave: () -> Unit,
) = FlowRow(Modifier.fillMaxWidth(), Arrangement.spacedBy(8.dp), Arrangement.spacedBy(8.dp)) {
    NxButton(if (state.playing) "Duraklat" else "Oynat", onToggle, Modifier.focusRequester(main), icon = if (state.playing) NxIcons.Pause else Icons.Default.PlayArrow, primary = true)
    if (state.seekable) { NxButton("−10 sn", { onSeek(-10_000) }); NxButton("+30 sn", { onSeek(30_000) }) }
    if (request.channels.size > 1) { NxButton("Önceki", { onChannel(-1) }); NxButton("Sonraki", { onChannel(1) }); NxButton("Kanallar", { onSheet(Sheet.CHANNELS) }) }
    if (request.next != null) NxButton("Sonraki bölüm", onNext, icon = NxIcons.Next)
    if (state.audio.size > 1) NxButton("Ses", { onSheet(Sheet.AUDIO) }, icon = NxIcons.Audio)
    if (state.text.isNotEmpty()) NxButton("Altyazı", { onSheet(Sheet.TEXT) }, icon = NxIcons.Subtitle)
    if (state.video.size > 1) NxButton("Kalite", { onSheet(Sheet.QUALITY) })
    if (request.candidates.size > 1) NxButton("Kaynak", { onSheet(Sheet.SOURCES) })
    if (playable?.live == false) NxButton("Hız", { onSheet(Sheet.SPEED) })
    NxButton(aspect.label, onAspect)
    if (state.info.isNotEmpty()) NxButton("Bilgi", { onSheet(Sheet.INFO) })
    if (playable?.live == true) NxButton("Favori", { app.repo.toggleFavorite(playable.id) }, icon = Icons.Default.Star)
    NxButton("Kapat", onLeave)
}

@Composable
private fun Choices(title: String, list: List<Pair<Track, () -> Unit>>, modifier: Modifier, onDone: () -> Unit) = Column(modifier.fillMaxHeight().width(330.dp).background(Nx.surface.copy(alpha = 0.97f)).padding(20.dp)) {
    val selected = list.indexOfFirst { it.first.selected }.coerceAtLeast(0)
    val scroll = rememberLazyListState((selected - 3).coerceAtLeast(0))
    val focus = remember { FocusRequester() }
    LaunchedEffect(title) { delay(80); runCatching { focus.requestFocus() } }
    Text(title, Modifier.padding(bottom = 14.dp), style = MaterialTheme.typography.titleMedium)
    LazyColumn(state = scroll, verticalArrangement = Arrangement.spacedBy(6.dp)) {
        itemsIndexed(list) { i, (track, action) ->
            FocusCard({ action(); onDone() }, Modifier.fillMaxWidth().then(if (i == selected) Modifier.focusRequester(focus) else Modifier), scale = 1.02f, color = if (track.selected) Nx.accent.copy(alpha = 0.2f) else Color.Transparent) {
                Text(track.label.replace('\n', ' '), Modifier.padding(14.dp, 11.dp), maxLines = 2, overflow = TextOverflow.Ellipsis)
            }
        }
    }
}
