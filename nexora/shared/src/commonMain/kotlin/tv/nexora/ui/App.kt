package tv.nexora.ui

import androidx.compose.animation.core.animateDpAsState
import androidx.compose.foundation.background
import androidx.compose.foundation.focusGroup
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.navigationBars
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Favorite
import androidx.compose.material.icons.filled.Home
import androidx.compose.material.icons.filled.Search
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material3.Icon
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusProperties
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.unit.dp
import tv.nexora.AppGraph
import tv.nexora.BackHandler
import tv.nexora.data.AppData
import tv.nexora.data.Item
import tv.nexora.data.ItemGroup
import tv.nexora.data.Kind
import tv.nexora.data.Playable
import tv.nexora.data.Title
import tv.nexora.data.attempt
import tv.nexora.data.userMessage
import tv.nexora.player.PlayerScreen
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

enum class Tab(val label: String, val icon: ImageVector) {
    HOME("Ana Sayfa", Icons.Default.Home), SEARCH("Arama", Icons.Default.Search), LIVE("Canlı TV", NxIcons.Live),
    MOVIES("Filmler", NxIcons.Movie), SERIES("Diziler", NxIcons.Series), FAVORITES("Listem", Icons.Default.Favorite),
    ADDONS("Eklentiler", NxIcons.Addon), SETTINGS("Ayarlar", Icons.Default.Settings),
}

class Candidate(val label: String, val resolve: suspend () -> Playable)

/** Oynatıcıya verilen iş: adaylar sırayla denenir; canlıda kanal listesi, dizide sonraki bölüm taşınır. */
class PlayRequest(
    val title: String,
    val candidates: List<Candidate>,
    val channels: List<ItemGroup> = emptyList(),
    val channelIndex: Int = -1,
    val next: (suspend () -> PlayRequest?)? = null,
)

sealed interface Screen {
    val key: String
    data class Main(val tab: Tab) : Screen { override val key get() = "main-$tab" }
    data class Detail(val title: Title, val autoPlay: Boolean = false) : Screen { override val key get() = "detail-${title.id}" }
    class Player(val request: PlayRequest) : Screen { override val key get() = "player" }
}

class AppState(val graph: AppGraph) {
    val repo = graph.repository
    val stack = mutableStateListOf<Screen>(Screen.Main(Tab.HOME))
    /** Ekranlar arası dönüşlerde satırlar yeniden indirilmesin. */
    val rowCache = mutableStateMapOf<String, List<Title>>()
    var message by mutableStateOf<String?>(null)

    fun select(tab: Tab) { stack.clear(); stack += Screen.Main(tab) }
    fun open(title: Title, autoPlay: Boolean = false) { stack += Screen.Detail(title, autoPlay) }
    fun play(request: PlayRequest) { if (stack.last() is Screen.Player) stack.removeAt(stack.lastIndex); stack += Screen.Player(request) }
    fun back() { if (stack.size > 1) stack.removeAt(stack.lastIndex) else if (stack.last() != Screen.Main(Tab.HOME)) select(Tab.HOME) }
    val canGoBack get() = stack.size > 1 || stack.last() != Screen.Main(Tab.HOME)

    fun run(block: suspend () -> Unit) { graph.scope.launch { attempt(block).onFailure { message = it.userMessage() } } }

    fun playChannel(group: ItemGroup, list: List<ItemGroup>) = run {
        val items = repo.alternatives(group.main)
        repo.channelWatched(group.main.id)
        val request = PlayRequest(group.main.title, items.map { candidate(it) }, list, list.indexOfFirst { it.main.id == group.main.id })
        kotlinx.coroutines.withContext(kotlinx.coroutines.Dispatchers.Main) { play(request) }
    }

    private fun candidate(item: Item) = Candidate(item.name) { repo.playable(item) }

    fun openItem(item: Item, list: List<ItemGroup> = listOf(ItemGroup(listOf(item)))) =
        if (item.kind == Kind.LIVE) playChannel(ItemGroup(listOf(item)), list) else open(repo.itemTitle(item))
}

@Composable
fun NexoraApp(graph: AppGraph) = NexoraTheme {
    val app = remember(graph) { AppState(graph) }
    val data by graph.store.data.collectAsState()
    val memory = remember { FocusMemory() }
    val holder = rememberSaveableStateHolder()
    BackHandler(app.canGoBack) { app.back() }
    CompositionLocalProvider(LocalFocusMemory provides memory, LocalContentColor provides Nx.text) {
        BoxWithConstraints(Modifier.fillMaxSize().background(Nx.background)) {
            val wide = maxWidth >= 840.dp
            val screen = app.stack.last()
            remember(screen) { memory.entered(screen.key) }
            CompositionLocalProvider(LocalWide provides wide, LocalScreen provides screen.key) {
                holder.SaveableStateProvider(screen.key) {
                    when (screen) {
                        is Screen.Main -> if (wide) Box(Modifier.fillMaxSize()) {
                            Box(Modifier.fillMaxSize().padding(start = 68.dp)) { TabContent(app, data, screen.tab) }
                            Rail(screen.tab, app::select)
                        } else Column(Modifier.fillMaxSize()) {
                            Box(Modifier.weight(1f).fillMaxWidth()) { TabContent(app, data, screen.tab) }
                            BottomBar(screen.tab, app::select)
                        }
                        is Screen.Detail -> DetailScreen(app, data, screen)
                        is Screen.Player -> PlayerScreen(app, data, screen.request)
                    }
                }
            }
            app.message?.let { text ->
                LaunchedEffect(text) { delay(5000); app.message = null }
                Box(Modifier.align(Alignment.BottomCenter).padding(bottom = 90.dp, start = 24.dp, end = 24.dp).background(Nx.cardHigh, MaterialTheme.shapes.medium).padding(18.dp, 12.dp)) { Text(text) }
            }
        }
    }
}

@Composable
private fun TabContent(app: AppState, data: AppData, tab: Tab) = when (tab) {
    Tab.HOME -> HomeScreen(app, data)
    Tab.SEARCH -> SearchScreen(app, data)
    Tab.LIVE -> LiveScreen(app, data)
    Tab.MOVIES -> ArchiveScreen(app, data, Kind.MOVIE)
    Tab.SERIES -> ArchiveScreen(app, data, Kind.SERIES)
    Tab.FAVORITES -> FavoritesScreen(app, data)
    Tab.ADDONS -> AddonsScreen(app, data)
    Tab.SETTINGS -> SettingsScreen(app, data)
}

/** Odak gelince genişleyen yarı saydam sol menü. */
@Composable
private fun Rail(selected: Tab, onSelect: (Tab) -> Unit) {
    var expanded by remember { mutableStateOf(false) }
    val current = remember { FocusRequester() }
    val width by animateDpAsState(if (expanded) 216.dp else 68.dp)
    Box(Modifier.fillMaxHeight().width(width + if (expanded) 80.dp else 0.dp)
        .background(if (expanded) Brush.horizontalGradient(0f to Nx.background, 0.75f to Nx.background.copy(alpha = 0.98f), 1f to Color.Transparent) else Brush.horizontalGradient(listOf(Nx.background, Nx.background.copy(alpha = 0.6f))))) {
        Column(
            Modifier.width(width).fillMaxHeight().onFocusChanged { expanded = it.hasFocus }
                .focusProperties { onEnter = { current.requestFocus() } }.focusGroup().verticalScroll(rememberScrollState()).padding(horizontal = 10.dp, vertical = 16.dp),
            Arrangement.spacedBy(6.dp, Alignment.CenterVertically),
        ) {
            Tab.entries.forEach { tab ->
                val on = tab == selected
                FocusCard({ onSelect(tab) }, Modifier.fillMaxWidth().then(if (on) Modifier.focusRequester(current) else Modifier), scale = 1f, color = if (on) Nx.accent.copy(alpha = 0.18f) else Color.Transparent) { focused ->
                    Row(Modifier.padding(12.dp), Arrangement.spacedBy(14.dp), Alignment.CenterVertically) {
                        val tint = if (on || focused) Nx.text else Nx.muted
                        Icon(tab.icon, tab.label, Modifier.size(24.dp), tint = if (on) Nx.accent else tint)
                        if (expanded) Text(tab.label, color = tint, maxLines = 1, softWrap = false)
                    }
                }
            }
        }
    }
}

@Composable
private fun BottomBar(selected: Tab, onSelect: (Tab) -> Unit) = Row(
    Modifier.fillMaxWidth().background(Nx.surface).windowInsetsPadding(WindowInsets.navigationBars).padding(horizontal = 4.dp, vertical = 6.dp),
    Arrangement.SpaceBetween,
) {
    Tab.entries.forEach { tab ->
        FocusCard({ onSelect(tab) }, Modifier.weight(1f), color = Color.Transparent, scale = 1f) {
            Box(Modifier.fillMaxWidth().padding(vertical = 12.dp), Alignment.Center) {
                Icon(tab.icon, tab.label, Modifier.size(25.dp), tint = if (tab == selected) Nx.accent else Nx.muted)
            }
        }
    }
}
