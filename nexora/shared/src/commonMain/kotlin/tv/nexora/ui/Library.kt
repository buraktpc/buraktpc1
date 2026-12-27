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
import kotlinx.coroutines.delay

@Composable
fun ArchiveScreen(app: AppState, data: AppData, kind: Kind) {
    val version by app.repo.libraryVersion.collectAsState()
    val groups by produceState<List<GroupCount>?>(null, version, kind) { value = app.repo.groups(kind) }
    if (groups?.isEmpty() == true) return CatalogBrowse(app, data, if (kind == Kind.SERIES) "series" else "movie")
    var group by rememberSaveable(kind) { mutableStateOf<String?>(null) }
    val current = group ?: groups?.firstOrNull()?.groupName
    val list by produceState<List<ItemGroup>?>(null, current, version) { value = null; value = current?.let { app.repo.inGroup(kind, it) } }
    val grid: @Composable (Modifier) -> Unit = { m ->
        LazyVerticalGrid(GridCells.Adaptive(118.dp), m.focusGroup(), contentPadding = PaddingValues(20.dp), horizontalArrangement = Arrangement.spacedBy(16.dp), verticalArrangement = Arrangement.spacedBy(18.dp)) {
            if (list == null) items(18) { Skeleton(Modifier.aspectRatio(2f / 3f)) }
            items(list.orEmpty().size, key = { list!![it].main.id }) { i ->
                val item = list!![i].main
                val title = app.repo.itemTitle(item)
                PosterCard(title, "vod/${item.id}", { app.open(title) }, Modifier.fillMaxWidth(), width = null, onLongClick = { app.repo.toggleWatchlist(title) })
            }
        }
    }
    if (LocalWide.current) Row(Modifier.fillMaxSize()) {
        GroupList(groups, current, "vodgroup", Modifier.width(230.dp).fillMaxHeight().background(Nx.surface)) { group = it }
        grid(Modifier.weight(1f).fillMaxHeight())
    } else Column(Modifier.fillMaxSize().windowInsetsPadding(WindowInsets.statusBars)) {
        GroupList(groups, current, "vodgroup", Modifier) { group = it }
        grid(Modifier.weight(1f))
    }
}

/** IPTV arşivi yoksa aynı türdeki katalog satırları gösterilir. */
@Composable
private fun CatalogBrowse(app: AppState, data: AppData, type: String) {
    val rows = homeRows(app, data).filter { it.load != null && (it.key.endsWith(if (type == "movie") "-movie" else "-tv") || "-$type-" in it.key) }
    if (rows.isEmpty()) return EmptyState("Burada henüz içerik yok", "Film arşivi olan bir IPTV kaynağı ya da bir katalog eklentisi ekleyin.", "Eklentilere git") { app.select(Tab.ADDONS) }
    LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(vertical = 28.dp), verticalArrangement = Arrangement.spacedBy(20.dp)) {
        items(rows, key = { it.key }) { row ->
            LaunchedEffect(row.key) { if (row.key !in app.rowCache) attempt { row.load!!() }.onSuccess { app.rowCache[row.key] = it } }
            val titles = app.rowCache[row.key]
            RowFrame(row.title) {
                if (titles == null) items(8) { Skeleton(Modifier.width(124.dp).height(186.dp)) }
                items(titles.orEmpty().distinctBy { it.id }, key = { it.id }) { PosterCard(it, "${row.key}/${it.id}", { app.open(it) }, onLongClick = { app.repo.toggleWatchlist(it) }) }
            }
        }
    }
}

@Composable
fun FavoritesScreen(app: AppState, data: AppData) {
    val version by app.repo.libraryVersion.collectAsState()
    val channels by produceState(emptyList<Item>(), data.favorites, version) { value = app.repo.byIds(data.favorites) }
    if (channels.isEmpty() && data.watchlist.isEmpty()) return EmptyState("Listeniz boş", "Bir kanalda ya da afişte OK tuşuna uzun basarak (telefonda basılı tutarak) buraya ekleyin.")
    LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(vertical = 28.dp), verticalArrangement = Arrangement.spacedBy(20.dp)) {
        if (channels.isNotEmpty()) item { RowFrame("Favori Kanallar") {
            val groups = channels.map { ItemGroup(listOf(it)) }
            items(channels, key = { it.id }) { c -> ChannelCard(c, "fav/${c.id}", { app.openItem(c, groups) }, { app.repo.toggleFavorite(c.id) }) }
        } }
        if (data.watchlist.isNotEmpty()) item { RowFrame("İzleme Listem") {
            items(data.watchlist, key = { it.id }) { r -> PosterCard(r.toTitle(), "watch/${r.id}", { app.open(r.toTitle()) }, onLongClick = { app.repo.toggleWatchlist(r.toTitle()) }) }
        } }
    }
}

@Composable
fun SearchScreen(app: AppState, data: AppData) {
    var text by rememberSaveable { mutableStateOf("") }
    val result by produceState<Repository.SearchResult?>(null, text) {
        value = null
        if (text.trim().length < 2) return@produceState
        delay(450)
        app.repo.search(text).collect { value = it }
        val q = text.trim()
        app.repo.store.update { d -> d.copy(searches = (listOf(q) + d.searches.filterNot { q.startsWith(it, true) || it.equals(q, true) }).take(10)) }
    }
    Column(Modifier.fillMaxSize().windowInsetsPadding(WindowInsets.statusBars)) {
        Field("Kanal, film ya da dizi ara", text, { text = it }, Modifier.padding(horizontal = 24.dp, vertical = 16.dp), onDone = {})
        val r = result
        if (text.trim().length < 2) {
            if (data.searches.isNotEmpty()) RowFrame("Son aramalar") { items(data.searches) { s -> NxButton(s, { text = s }) } }
            return@Column
        }
        val live = r?.items.orEmpty().filter { it.kind == Kind.LIVE }
        val vod = r?.items.orEmpty().filter { it.kind != Kind.LIVE }
        LazyColumn(contentPadding = PaddingValues(bottom = 30.dp), verticalArrangement = Arrangement.spacedBy(18.dp)) {
            if (live.isNotEmpty()) item { RowFrame("Kanallar") { items(live, key = { it.id }) { c -> ChannelCard(c, "s/${c.id}", { app.openItem(c, live.map { ItemGroup(listOf(it)) }) }, { app.repo.toggleFavorite(c.id) }) } } }
            listOf("IPTV Arşivi" to vod.map { app.repo.itemTitle(it) }, "Filmler" to r?.titles.orEmpty().filter { !it.isSeries }, "Diziler" to r?.titles.orEmpty().filter { it.isSeries }).forEach { (name, titles) ->
                if (titles.isNotEmpty()) item { RowFrame(name) { items(titles.distinctBy { it.id }, key = { it.id }) { t -> PosterCard(t, "s/${t.id}", { app.open(t) }, onLongClick = { app.repo.toggleWatchlist(t) }) } } }
            }
            if (r == null) item { Muted("Aranıyor…", Modifier.padding(horizontal = 28.dp)) }
            else if (r.items.isEmpty() && r.titles.isEmpty()) item { Muted("Sonuç bulunamadı.", Modifier.padding(horizontal = 28.dp)) }
        }
    }
}
