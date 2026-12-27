package tv.nexora.ui

import androidx.compose.animation.Crossfade
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.focusGroup
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.statusBars
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import coil3.compose.AsyncImage
import tv.nexora.data.AppData
import tv.nexora.data.Item
import tv.nexora.data.ItemGroup
import tv.nexora.data.Progress
import tv.nexora.data.Title
import tv.nexora.data.TitleRef
import tv.nexora.data.attempt
import kotlinx.coroutines.delay

class HomeRow(val key: String, val title: String, val load: (suspend () -> List<Title>)? = null)

/** Kullanılabilir bütün satırlar, kullanıcının sırası ve gizleme tercihi uygulanmış halde. */
fun homeRows(app: AppState, data: AppData, includeHidden: Boolean = false): List<HomeRow> {
    val repo = app.repo
    val all = buildList {
        add(HomeRow("continue", "İzlemeye Devam Et"))
        add(HomeRow("recent", "Son İzlenen Kanallar"))
        add(HomeRow("favorites", "Favori Kanallar"))
        if (data.trakt.connected) add(HomeRow("trakt-watchlist", "Trakt İzleme Listesi") { repo.trakt.watchlist() })
        if (repo.tmdb.ready) repo.tmdb.rows.forEach { r -> add(HomeRow("tmdb-${r.key}", r.title) { repo.tmdb.row(r) }) }
        data.addons.filter { it.enabled }.forEach { a ->
            a.manifest.catalogs.filter { it.browsable }.forEach { c ->
                val type = when (c.type) { "movie" -> "Filmler"; "series" -> "Diziler"; else -> c.type }
                val name = when (c.name?.lowercase()) { "popular" -> "Popüler"; "new" -> "Yeni"; "featured" -> "Öne Çıkan"; else -> c.name ?: a.manifest.name }
                add(HomeRow("addon-${a.url}-${c.type}-${c.id}", "$name $type") { repo.addons.catalog(a, c) })
            }
        }
    }
    val order = data.rows.withIndex().associate { (i, r) -> r.key to i }
    val prefs = data.rows.associateBy { it.key }
    return all.sortedBy { order[it.key] ?: (order.size + all.indexOf(it)) }
        .filter { includeHidden || prefs[it.key]?.hidden != true }
        .map { r -> prefs[r.key]?.title?.let { HomeRow(r.key, it, r.load) } ?: r }
}

fun TitleRef.toTitle() = Title(type = type, id = id, name = name, poster = poster, imdbId = imdbId, tmdbId = tmdbId)

@Composable
fun HomeScreen(app: AppState, data: AppData) {
    val wide = LocalWide.current
    val rows = homeRows(app, data)
    val version by app.repo.libraryVersion.collectAsState()
    val recentItems by produceState<List<Item>?>(null, data.recentChannels, version) { value = app.repo.byIds(data.recentChannels).let { l -> if (data.mergeChannels) l.distinctBy { it.mergeKey } else l } }
    val favoriteItems by produceState<List<Item>?>(null, data.favorites, version) { value = app.repo.byIds(data.favorites) }
    // İlk okuma bitmeden boş ekran gösterme; yoksa odağı o kapar.
    val recent = recentItems ?: return
    val favorites = favoriteItems ?: return
    var picked by remember { mutableStateOf<Title?>(null) }
    var hero by remember { mutableStateOf<Title?>(null) }
    val first = rows.firstNotNullOfOrNull { app.rowCache[it.key]?.firstOrNull { t -> t.backdrop != null } }
    // Hızlı gezinirken arka plan her kartta değişmesin; kısa bekle, sonra ayrıntıyı tamamla.
    LaunchedEffect(picked ?: first) {
        val t = picked ?: first ?: return@LaunchedEffect
        if (hero != null) delay(350)
        hero = t
        attempt { app.repo.detail(t) }.onSuccess { hero = it.copy(episodes = emptyList()) }
    }
    val inProgress = data.progress.values.filter { !it.finished }.sortedByDescending { it.updatedAt }.take(20)
    val nothing = rows.none { it.load != null } && inProgress.isEmpty() && recent.isEmpty() && favorites.isEmpty()

    if (nothing) return EmptyState(
        "NEXORA TV'ye hoş geldiniz",
        if (data.sources.isEmpty()) "Başlamak için kendi IPTV listenizi, Xtream hesabınızı ya da MAC portalınızı ekleyin." else "Canlı TV'den bir kanal açın ya da Eklentiler'den katalog ekleyin.",
        if (data.sources.isEmpty()) "Kaynak ekle" else "Canlı TV'yi aç",
    ) { app.select(if (data.sources.isEmpty()) Tab.SETTINGS else Tab.LIVE) }

    Box(Modifier.fillMaxSize()) {
        if (wide) {
            Backdrop(hero, Modifier.fillMaxWidth().height(400.dp))
            Column(Modifier.fillMaxSize()) {
                if (hero == null) Row(Modifier.fillMaxWidth().padding(start = 28.dp, top = 26.dp, end = 36.dp, bottom = 18.dp), Arrangement.SpaceBetween, Alignment.CenterVertically) {
                    Text("NEXORA TV", style = MaterialTheme.typography.headlineSmall)
                    val time by produceState(tv.nexora.data.now()) { while (true) { delay(5_000); value = tv.nexora.data.now() } }
                    Text(clock(time), color = Nx.muted, style = MaterialTheme.typography.headlineSmall)
                } else Hero(app, data, hero, Modifier.fillMaxWidth().height(262.dp).padding(start = 28.dp, top = 26.dp, end = 48.dp))
                LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(bottom = 40.dp), verticalArrangement = Arrangement.spacedBy(20.dp)) {
                    rows(app, rows, inProgress, recent, favorites) { picked = it }
                }
            }
        } else LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(bottom = 28.dp), verticalArrangement = Arrangement.spacedBy(20.dp)) {
            item(key = "hero") {
                if (hero == null) Text("NEXORA TV", Modifier.windowInsetsPadding(WindowInsets.statusBars).padding(start = 18.dp, top = 22.dp), style = MaterialTheme.typography.headlineSmall)
                else Box(Modifier.fillMaxWidth().height(430.dp)) {
                    Backdrop(hero, Modifier.fillMaxSize())
                    Hero(app, data, hero, Modifier.align(Alignment.BottomStart).padding(horizontal = 18.dp))
                }
            }
            rows(app, rows, inProgress, recent, favorites) {}
        }
    }
}

private fun androidx.compose.foundation.lazy.LazyListScope.rows(
    app: AppState, rows: List<HomeRow>, progress: List<Progress>, recent: List<Item>, favorites: List<Item>, onFocus: (Title) -> Unit,
) = items(rows, key = { it.key }) { row ->
    when (row.key) {
        "continue" -> if (progress.isNotEmpty()) RowFrame(row.title) {
            itemsIndexed(progress, key = { _, p -> p.playable.id }) { i, p -> ProgressCard(app, p, i == 0) }
        }
        "recent" -> if (recent.isNotEmpty()) ChannelRow(app, row, recent)
        "favorites" -> if (favorites.isNotEmpty()) ChannelRow(app, row, favorites)
        else -> TitleRow(app, row, onFocus)
    }
}

@Composable
private fun TitleRow(app: AppState, row: HomeRow, onFocus: (Title) -> Unit) {
    val cached = app.rowCache[row.key]
    var failed by remember { mutableStateOf(false) }
    LaunchedEffect(row.key) {
        if (cached == null) attempt { row.load!!() }.onSuccess { app.rowCache[row.key] = it }.onFailure { failed = true }
    }
    if (cached?.isEmpty() == true) return
    RowFrame(row.title) {
        when {
            cached != null -> items(cached.distinctBy { it.id }, key = { it.id }) { t ->
                PosterCard(t, "${row.key}/${t.id}", { app.open(t) }, onLongClick = { app.repo.toggleWatchlist(t) }, onFocus = { onFocus(t) })
            }
            failed -> item { Muted("Bu satır şu an yüklenemedi.", Modifier.padding(vertical = 12.dp)) }
            else -> items(8) { Skeleton(Modifier.width(124.dp).height(186.dp)) }
        }
    }
}

@Composable
fun RowFrame(title: String, content: androidx.compose.foundation.lazy.LazyListScope.() -> Unit) = Column {
    val pad = if (LocalWide.current) 28.dp else 18.dp
    Text(title, Modifier.padding(start = pad, bottom = 4.dp), style = MaterialTheme.typography.titleMedium)
    LazyRow(Modifier.fillMaxWidth().focusGroup(), contentPadding = PaddingValues(horizontal = pad, vertical = 8.dp), horizontalArrangement = Arrangement.spacedBy(14.dp), content = content)
}

@Composable
private fun ChannelRow(app: AppState, row: HomeRow, items: List<Item>) = RowFrame(row.title) {
    val groups = items.map { ItemGroup(listOf(it)) }
    itemsIndexed(items, key = { _, item -> item.id }) { i, item -> ChannelCard(item, "${row.key}/${item.id}", { app.openItem(item, groups) }, { app.repo.toggleFavorite(item.id) }, initial = i == 0) }
}

@Composable
fun ChannelCard(item: Item, focusKey: String, onClick: () -> Unit, onLongClick: () -> Unit, width: Dp = 150.dp, initial: Boolean = false) =
    FocusCard(onClick, Modifier.width(width).height(92.dp), focusKey, initial, onLongClick) {
        Column(Modifier.fillMaxSize().padding(8.dp), Arrangement.SpaceBetween, Alignment.CenterHorizontally) {
            Picture(item.logo, item.title.take(2).uppercase(), Modifier.weight(1f).fillMaxWidth(), fit = true)
            Text(item.title, style = MaterialTheme.typography.labelMedium, maxLines = 1, overflow = TextOverflow.Ellipsis)
        }
    }

@Composable
private fun ProgressCard(app: AppState, p: Progress, initial: Boolean) = FocusCard(
    { app.play(PlayRequest(p.playable.title, listOf(Candidate(p.playable.title) { p.playable }))) },
    Modifier.width(210.dp).height(118.dp), "continue/${p.playable.id}", initial,
    onLongClick = { app.repo.store.update { it.copy(progress = it.progress - p.playable.id) } },
) {
    Picture(p.playable.artwork, "", Modifier.fillMaxSize())
    Box(Modifier.fillMaxSize().background(Brush.verticalGradient(listOf(Color.Transparent, Nx.background.copy(alpha = 0.92f)))))
    Column(Modifier.align(Alignment.BottomStart).padding(10.dp)) {
        Text(p.playable.title, maxLines = 1, overflow = TextOverflow.Ellipsis, style = MaterialTheme.typography.labelMedium)
        p.playable.subtitle?.let { Text(it, color = Nx.muted, maxLines = 1, overflow = TextOverflow.Ellipsis, style = MaterialTheme.typography.labelMedium) }
        Spacer(Modifier.height(6.dp))
        ProgressLine(p.fraction)
    }
}

@Composable
fun Backdrop(title: Title?, modifier: Modifier) = Box(modifier) {
    Crossfade(title?.backdrop, animationSpec = tween(600)) { url ->
        if (url != null) AsyncImage(url, null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop, alignment = Alignment.TopCenter)
        else Box(Modifier.fillMaxSize().background(Brush.linearGradient(listOf(Color(0xFF16223A), Nx.background))))
    }
    Box(Modifier.fillMaxSize().background(Brush.horizontalGradient(0f to Nx.background.copy(alpha = 0.92f), 0.65f to Color.Transparent)))
    Box(Modifier.fillMaxSize().background(Brush.verticalGradient(0.2f to Color.Transparent, 1f to Nx.background)))
}

fun facts(t: Title) = listOfNotNull(
    t.rating?.let { "★ $it ${t.ratingSource.orEmpty()}" }, t.year, t.runtime, t.certification?.takeIf { it.isNotBlank() }, t.genres.take(3).joinToString(", ").ifEmpty { null },
).joinToString("   ·   ")

@Composable
fun TitleLogo(t: Title) {
    if (t.logo != null) AsyncImage(t.logo, t.name, Modifier.height(74.dp).widthIn(max = 320.dp), contentScale = ContentScale.Fit, alignment = Alignment.CenterStart)
    else Text(t.name, style = MaterialTheme.typography.displaySmall, maxLines = 2, overflow = TextOverflow.Ellipsis)
}

@Composable
private fun Hero(app: AppState, data: AppData, title: Title?, modifier: Modifier) = Column(modifier, Arrangement.spacedBy(9.dp, Alignment.Bottom)) {
    if (title == null) return@Column
    TitleLogo(title)
    Text(facts(title), color = Nx.muted, style = MaterialTheme.typography.labelMedium, maxLines = 1, overflow = TextOverflow.Ellipsis)
    title.overview?.let { Text(it, Modifier.widthIn(max = 560.dp), maxLines = 3, overflow = TextOverflow.Ellipsis, style = MaterialTheme.typography.bodyMedium) }
    Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        NxButton(if (title.isSeries) "Bölümler" else "Hemen İzle", { app.open(title, autoPlay = !title.isSeries) }, icon = Icons.Default.PlayArrow, primary = true, focusKey = "hero-play", initial = true)
        val listed = data.watchlist.any { it.id == title.id }
        NxButton("Listem", { app.repo.toggleWatchlist(title) }, icon = if (listed) Icons.Default.Check else Icons.Default.Add, focusKey = "hero-list")
        if (!title.isSeries) NxButton("Detaylar", { app.open(title) }, focusKey = "hero-detail")
    }
}
