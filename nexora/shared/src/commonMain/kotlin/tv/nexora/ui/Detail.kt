package tv.nexora.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.focusGroup
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.*
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import tv.nexora.data.*
import androidx.compose.runtime.saveable.rememberSaveable
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

/** Seçilen kaynaktan başlayan, sıradakileri yedek tutan oynatma isteği. */
private suspend fun request(app: AppState, title: Title, episode: Episode?, options: List<StreamOption>): PlayRequest {
    val extra = app.repo.subtitles(title, episode)
    val series = title.episodes
    val nextEpisode = episode?.let { e -> series.getOrNull(series.indexOfFirst { it.id == e.id } + 1) }?.takeIf { it.season > 0 }
    val ref = TitleRef(title.type, title.id, title.name, title.poster, title.imdbId, title.tmdbId, episode?.season, episode?.number)
    return PlayRequest(
        title = title.name,
        candidates = options.map { o ->
            Candidate("${o.provider} · ${o.label}") {
                Playable(
                    id = title.id + (episode?.let { ":${it.season}:${it.number}" } ?: ""), title = title.name, url = o.url,
                    subtitle = episode?.let { "${it.season}. Sezon ${it.number}. Bölüm · ${it.name}" } ?: title.year,
                    artwork = title.backdrop ?: title.poster, headers = o.headers, subtitles = o.subtitles + extra, ref = ref,
                )
            }
        },
        next = nextEpisode?.let { n -> suspend {
            val found = ArrayList<StreamOption>()
            app.repo.streams(title, n).collect { found += it.options }
            // Aynı sağlayıcı varsa onunla devam et.
            val first = options.first()
            if (found.isEmpty()) null else request(app, title, n, found.sortedByDescending { (it.provider == first.provider).compareTo(false) + (it.label == first.label).compareTo(false) })
        } },
    )
}

@Composable
fun DetailScreen(app: AppState, data: AppData, screen: Screen.Detail) {
    var title by remember(screen) { mutableStateOf(screen.title) }
    var loading by remember(screen) { mutableStateOf(true) }
    LaunchedEffect(screen) { attempt { app.repo.detail(screen.title) }.onSuccess { title = it }.onFailure { app.message = it.userMessage() }; loading = false }
    var episode by remember(screen) { mutableStateOf<Episode?>(null) }
    var season by rememberSaveable(screen.key) { mutableStateOf<Int?>(null) }
    var reports by remember(screen) { mutableStateOf<List<Repository.SourceReport>?>(null) }
    var searching by remember(screen) { mutableStateOf(false) }
    var autoPlay by rememberSaveable(screen.key) { mutableStateOf(screen.autoPlay) }
    val wide = LocalWide.current
    val pad = if (wide) 48.dp else 18.dp

    fun play(option: StreamOption) = app.run {
        val all = reports.orEmpty().flatMap { it.options }
        val r = request(app, title, episode, listOf(option) + (all - option))
        withContext(Dispatchers.Main) { app.play(r) }
    }
    LaunchedEffect(loading, episode) {
        if (loading || (title.isSeries && episode == null)) return@LaunchedEffect
        reports = emptyList(); searching = true
        app.repo.streams(title, episode).collect { r ->
            reports = reports.orEmpty() + r
            if (autoPlay && r.options.isNotEmpty()) { autoPlay = false; play(r.options.first()) }
        }
        searching = false
    }

    Box(Modifier.fillMaxSize()) {
        Backdrop(title, Modifier.fillMaxWidth().height(if (wide) 480.dp else 380.dp))
        LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(top = if (wide) 70.dp else 190.dp, bottom = 40.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
            item(key = "head") {
                Column(Modifier.padding(horizontal = pad).widthIn(max = 680.dp), Arrangement.spacedBy(10.dp)) {
                    TitleLogo(title)
                    Text(facts(title), color = Nx.muted, style = MaterialTheme.typography.bodyMedium)
                    title.overview?.let { Text(it, style = MaterialTheme.typography.bodyLarge, maxLines = 6, overflow = TextOverflow.Ellipsis) }
                    title.director?.let { Muted((if (title.isSeries) "Yaratıcı: " else "Yönetmen: ") + it) }
                    if (title.cast.isNotEmpty()) Muted("Oyuncular: " + title.cast.joinToString(", "), lines = 2)
                    Row(Modifier.padding(top = 6.dp), Arrangement.spacedBy(12.dp)) {
                        val listed = data.watchlist.any { it.id == title.id }
                        NxButton(if (listed) "Listemde" else "Listeme Ekle", { app.repo.toggleWatchlist(title) }, icon = if (listed) Icons.Default.Check else Icons.Default.Add, focusKey = "list", initial = true)
                        title.trailer?.let { key -> NxButton("Fragman", { app.graph.platform.openUrl("https://www.youtube.com/watch?v=$key") }, focusKey = "trailer") }
                        if (!wide) NxButton("Geri", app::back)
                    }
                }
            }
            if (title.isSeries) {
                val seasons = title.episodes.map { it.season }.distinct()
                val current = season ?: seasons.firstOrNull()
                if (loading) item { Skeleton(Modifier.padding(horizontal = pad).fillMaxWidth().height(80.dp)) }
                else if (seasons.isEmpty()) item { Muted("Bölüm bilgisi bulunamadı.", Modifier.padding(horizontal = pad)) }
                if (seasons.size > 1) item(key = "seasons") {
                    LazyRow(contentPadding = PaddingValues(horizontal = pad), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        items(seasons) { s -> NxButton(if (s == 0) "Özel" else "$s. Sezon", { season = s }, primary = s == current, focusKey = "season/$s") }
                    }
                }
                items(title.episodes.filter { it.season == current }, key = { it.id }) { e ->
                    EpisodeLine(e, data.progress["${title.id}:${e.season}:${e.number}"], e == episode, Modifier.padding(horizontal = pad)) { episode = e }
                    if (e == episode) Column(Modifier.padding(start = pad, end = pad, top = 10.dp), Arrangement.spacedBy(8.dp)) { Sources(app, reports, searching, title, ::play) }
                }
            } else item(key = "sources") {
                Column(Modifier.padding(horizontal = pad), Arrangement.spacedBy(8.dp)) {
                    Text("Oynatma kaynakları", style = MaterialTheme.typography.titleMedium)
                    Sources(app, reports, searching || loading, title, ::play)
                }
            }
            if (title.similar.isNotEmpty()) item(key = "similar") {
                RowFrame("Benzer İçerikler") { items(title.similar, key = { it.id }) { t -> PosterCard(t, "similar/${t.id}", { app.open(t) }) } }
            }
        }
    }
}

@Composable
private fun Sources(app: AppState, reports: List<Repository.SourceReport>?, searching: Boolean, title: Title, onPlay: (StreamOption) -> Unit) {
    var shown by remember { mutableStateOf(30) }
    val options = reports.orEmpty().flatMap { it.options }
    options.take(shown).forEachIndexed { i, o ->
        FocusCard({ onPlay(o) }, Modifier.fillMaxWidth().widthIn(max = 760.dp), "source/$i", scale = 1.02f) {
            Row(Modifier.padding(14.dp), Arrangement.spacedBy(14.dp), Alignment.CenterVertically) {
                Icon(Icons.Default.PlayArrow, null, tint = Nx.accent)
                Column(Modifier.weight(1f)) {
                    Text(o.label.replace('\n', ' '), maxLines = 1, overflow = TextOverflow.Ellipsis)
                    if (o.detail.isNotBlank()) Muted(o.detail, lines = 2)
                }
                Text(o.provider, color = Nx.muted, style = MaterialTheme.typography.labelMedium)
            }
        }
    }
    if (options.size > shown) NxButton("Daha fazla göster (${options.size - shown})", { shown += 30 })
    if (searching) Muted("Kaynaklar aranıyor…")
    else {
        reports.orEmpty().filter { it.error != null }.forEach { Muted("${it.provider}: ${it.error}", lines = 2) }
        if (options.isEmpty()) {
            Muted("Bu içerik için eklediğiniz kaynaklarda yayın bulunamadı.")
            if (title.tmdbId == null && app.repo.store.value.repos.isNotEmpty()) Muted("Nuvio depoları TMDB kimliği ister; Ayarlar > TMDB'den anahtar ekleyin.")
            NxButton("Eklentilere git", { app.select(Tab.ADDONS) }, focusKey = "go-addons")
        }
    }
}

@Composable
private fun EpisodeLine(e: Episode, progress: Progress?, selected: Boolean, modifier: Modifier, onClick: () -> Unit) =
    FocusCard(onClick, modifier.fillMaxWidth(), "episode/${e.id}", scale = 1.02f, color = if (selected) Nx.accent.copy(alpha = 0.18f) else Nx.card) {
        Row(Modifier.padding(10.dp), Arrangement.spacedBy(14.dp), Alignment.CenterVertically) {
            Box(Modifier.size(136.dp, 76.dp).clip(RoundedCornerShape(8.dp)).background(Nx.surface)) {
                Picture(e.still, "${e.number}", Modifier.fillMaxSize())
                if (progress != null) ProgressLine(progress.fraction, Modifier.align(Alignment.BottomStart))
            }
            Column(Modifier.weight(1f)) {
                Text("${e.number}. ${e.name}", maxLines = 1, overflow = TextOverflow.Ellipsis)
                e.overview?.let { Muted(it, lines = 2) }
            }
            if (progress?.finished == true) Icon(Icons.Default.Check, "İzlendi", tint = Nx.good)
        }
    }
