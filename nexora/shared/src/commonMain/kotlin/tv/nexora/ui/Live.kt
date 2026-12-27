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
import kotlinx.coroutines.delay
import kotlinx.datetime.TimeZone
import kotlinx.datetime.toLocalDateTime
import kotlin.time.Instant

private const val ALL_FAVORITES = "★ Favoriler"

fun clock(ms: Long): String = Instant.fromEpochMilliseconds(ms).toLocalDateTime(TimeZone.currentSystemDefault())
    .let { "${it.hour.toString().padStart(2, '0')}:${it.minute.toString().padStart(2, '0')}" }

fun day(ms: Long): String {
    val d = Instant.fromEpochMilliseconds(ms).toLocalDateTime(TimeZone.currentSystemDefault()).date
    return "${d.day.toString().padStart(2, '0')}.${(d.month.ordinal + 1).toString().padStart(2, '0')}"
}

@Composable
fun GroupList(groups: List<GroupCount>?, selected: String?, prefix: String, modifier: Modifier, onSelect: (String) -> Unit) {
    val row: @Composable (GroupCount, Modifier) -> Unit = { g, m ->
        FocusCard({ onSelect(g.groupName) }, m, "$prefix/${g.groupName}", initial = g.groupName == selected, scale = 1.02f, color = if (g.groupName == selected) Nx.accent.copy(alpha = 0.2f) else Color.Transparent) {
            Row(Modifier.padding(horizontal = 14.dp, vertical = 11.dp), Arrangement.spacedBy(10.dp), Alignment.CenterVertically) {
                Text(g.groupName, if (LocalWide.current) Modifier.weight(1f) else Modifier, maxLines = 1, overflow = TextOverflow.Ellipsis, style = MaterialTheme.typography.bodyMedium)
                Text("${g.count}", color = Nx.muted, style = MaterialTheme.typography.labelMedium)
            }
        }
    }
    if (LocalWide.current) LazyColumn(modifier.focusGroup(), contentPadding = PaddingValues(12.dp, 20.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        items(groups.orEmpty(), key = { it.groupName }) { row(it, Modifier.fillMaxWidth()) }
    } else LazyRow(modifier.fillMaxWidth(), contentPadding = PaddingValues(12.dp, 8.dp), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
        items(groups.orEmpty(), key = { it.groupName }) { row(it, Modifier) }
    }
}

@Composable
fun LiveScreen(app: AppState, data: AppData) {
    val version by app.repo.libraryVersion.collectAsState()
    val groups by produceState<List<GroupCount>?>(null, version, data.favorites.size) {
        val list = app.repo.groups(Kind.LIVE)
        val fav = data.favorites.size
        value = if (fav > 0 && list.isNotEmpty()) listOf(GroupCount(ALL_FAVORITES, fav)) + list else list
    }
    if (groups?.isEmpty() == true) return EmptyState("Henüz kanal yok", "M3U listesi, Xtream hesabı ya da MAC portalı ekleyin.", "Kaynak ekle") { app.select(Tab.SETTINGS) }
    var group by androidx.compose.runtime.saveable.rememberSaveable { mutableStateOf<String?>(null) }
    val current = group?.takeIf { g -> groups?.any { it.groupName == g } != false } ?: groups?.firstOrNull()?.groupName
    val channels by produceState<List<ItemGroup>?>(null, current, version, data.mergeChannels, data.favorites) {
        value = when (current) {
            null -> null
            ALL_FAVORITES -> app.repo.byIds(data.favorites).filter { it.kind == Kind.LIVE }.map { ItemGroup(listOf(it)) }
            else -> app.repo.inGroup(Kind.LIVE, current)
        }
    }
    // "Şu an" bilgisi dakikada bir tazelenir.
    val now by produceState(emptyMap<String, ProgrammeRow>(), channels, version) {
        while (true) { value = app.repo.nowPlaying(channels.orEmpty().map { it.main }); delay(60_000) }
    }
    var focused by remember { mutableStateOf<ItemGroup?>(null) }
    val list: @Composable (Modifier) -> Unit = { m ->
        LazyColumn(m.focusGroup(), contentPadding = PaddingValues(12.dp, 20.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            if (channels == null) items(8) { Skeleton(Modifier.fillMaxWidth().height(62.dp)) }
            itemsIndexed(channels.orEmpty(), key = { _, g -> g.main.id }) { _, g ->
                ChannelLine(g, now[g.main.id], g.main.id in data.favorites, { app.playChannel(g, channels.orEmpty()) }, { app.repo.toggleFavorite(g.main.id) }, { focused = g })
            }
        }
    }
    if (LocalWide.current) Row(Modifier.fillMaxSize()) {
        GroupList(groups, current, "group", Modifier.width(220.dp).fillMaxHeight().background(Nx.surface)) { group = it }
        list(Modifier.weight(1f).fillMaxHeight())
        SchedulePanel(app, focused ?: channels?.firstOrNull(), Modifier.width(290.dp).fillMaxHeight().background(Nx.surface))
    } else Column(Modifier.fillMaxSize().windowInsetsPadding(WindowInsets.statusBars)) {
        GroupList(groups, current, "group", Modifier) { group = it }
        list(Modifier.weight(1f))
    }
}

@Composable
private fun ChannelLine(g: ItemGroup, now: ProgrammeRow?, favorite: Boolean, onClick: () -> Unit, onLong: () -> Unit, onFocus: () -> Unit) =
    FocusCard(onClick, Modifier.fillMaxWidth(), "channel/${g.main.id}", onLongClick = onLong, onFocus = onFocus, scale = 1.02f) {
        Row(Modifier.padding(10.dp), Arrangement.spacedBy(14.dp), Alignment.CenterVertically) {
            Picture(g.main.logo, g.main.title.take(2), Modifier.size(58.dp, 42.dp).clip(RoundedCornerShape(8.dp)).background(Nx.surface), fit = true)
            Column(Modifier.weight(1f)) {
                Text(g.main.title, maxLines = 1, overflow = TextOverflow.Ellipsis, style = MaterialTheme.typography.bodyLarge)
                if (now != null) {
                    Text("${clock(now.start)}  ${now.title}", color = Nx.muted, maxLines = 1, overflow = TextOverflow.Ellipsis, style = MaterialTheme.typography.labelMedium)
                    ProgressLine((tv.nexora.data.now() - now.start).toFloat() / (now.end - now.start), Modifier.padding(top = 5.dp))
                }
            }
            if (favorite) Icon(Icons.Default.Star, "Favori", Modifier.size(18.dp), tint = Nx.accent)
            Text(if (g.items.size > 1) "${g.items.size} yayın" else g.main.quality.orEmpty(), color = Nx.muted, style = MaterialTheme.typography.labelMedium)
        }
    }

@Composable
private fun SchedulePanel(app: AppState, group: ItemGroup?, modifier: Modifier) {
    val item = group?.main
    val schedule by produceState<List<ProgrammeRow>?>(null, item) { value = null; delay(200); value = item?.let { app.repo.schedule(it) } }
    LazyColumn(modifier.focusGroup(), contentPadding = PaddingValues(16.dp, 20.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
        item { Text(item?.title.orEmpty(), Modifier.padding(bottom = 4.dp), style = MaterialTheme.typography.titleMedium) }
        if (schedule?.isEmpty() == true) item { Muted("Bu kanal için yayın akışı yok.") }
        items(schedule.orEmpty(), key = { it.start }) { p ->
            val t = now()
            val past = p.end <= t
            val live = p.start <= t && !past
            val archive = item!!.catchupDays > 0 && p.start < t
            FocusCard({ if (archive) app.run {
                val request = PlayRequest(p.title, listOf(Candidate(item.title) { app.repo.catchup(item, p) }))
                kotlinx.coroutines.withContext(kotlinx.coroutines.Dispatchers.Main) { app.play(request) }
            } }, Modifier.fillMaxWidth(), "epg/${p.start}", scale = 1.02f, color = if (live) Nx.accent.copy(alpha = 0.18f) else Color.Transparent) { f ->
                Column(Modifier.padding(10.dp)) {
                    Text(listOfNotNull(day(p.start).takeIf { it != day(t) }, clock(p.start), if (live) "ŞİMDİ" else if (archive) "↺ Baştan izle" else null).joinToString("  "), color = if (live) Nx.accent else Nx.muted, style = MaterialTheme.typography.labelMedium)
                    Text(p.title, style = MaterialTheme.typography.bodyMedium, color = if (past && !archive) Nx.muted else Nx.text)
                    if (f || live) p.description?.let { Muted(it, lines = 5) }
                }
            }
        }
    }
}
