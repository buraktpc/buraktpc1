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
import kotlinx.coroutines.launch
import kotlin.random.Random

@Composable
private fun Panel(title: String, body: String? = null, content: @Composable ColumnScope.() -> Unit) =
    Column(Modifier.fillMaxWidth().widthIn(max = 860.dp).clip(RoundedCornerShape(18.dp)).background(Nx.surface).padding(20.dp), Arrangement.spacedBy(12.dp)) {
        Text(title, style = MaterialTheme.typography.titleMedium)
        if (body != null) Muted(body)
        content()
    }

/** Uzun süren düğme işi: çalışırken kilitlenir, sonucu altında yazar. */
private class Job(private val scope: kotlinx.coroutines.CoroutineScope) {
    var busy by mutableStateOf(false)
    var result by mutableStateOf<Pair<Boolean, String>?>(null)
    fun run(block: suspend () -> String) {
        if (busy) return
        busy = true
        result = null
        scope.launch {
            attempt { block() }.onSuccess { result = true to it }.onFailure { result = false to it.userMessage() }
            busy = false
        }
    }
}

@Composable private fun rememberJob(): Job { val s = rememberCoroutineScope(); return remember { Job(s) } }

@Composable
private fun JobResult(job: Job) {
    if (job.busy) Muted("Bekleyin…")
    job.result?.let { (ok, text) -> Text(text, color = if (ok) Nx.good else Nx.danger, style = MaterialTheme.typography.bodyMedium) }
}

@Composable
private fun Page(content: androidx.compose.foundation.lazy.LazyListScope.() -> Unit) = LazyColumn(
    Modifier.fillMaxSize().windowInsetsPadding(WindowInsets.statusBars).imePadding(), contentPadding = PaddingValues(if (LocalWide.current) 28.dp else 14.dp), verticalArrangement = Arrangement.spacedBy(16.dp), content = content,
)

@Composable
private fun Buttons(content: @Composable () -> Unit) = @OptIn(ExperimentalLayoutApi::class) FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) { content() }

private enum class Section(val label: String) { SOURCES("IPTV Kaynakları"), HOME("Ana Sayfa Satırları"), TMDB("TMDB"), TRAKT("Trakt"), PLAYBACK("Oynatma"), ABOUT("Hakkında") }

@Composable
fun SettingsScreen(app: AppState, data: AppData) {
    var section by rememberSaveable { mutableStateOf(Section.SOURCES) }
    Page {
        item { LazyRow(contentPadding = PaddingValues(6.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) { items(Section.entries) { s -> NxButton(s.label, { section = s }, primary = s == section, focusKey = "section/$s", initial = s == section) } } }
        when (section) {
            Section.SOURCES -> { item { AddSource(app) }; items(data.sources, key = { it.id }) { SourcePanel(app, it) } }
            Section.HOME -> item { HomeRowsPanel(app, data) }
            Section.TMDB -> item { TmdbPanel(app, data) }
            Section.TRAKT -> item { TraktPanel(app, data) }
            Section.PLAYBACK -> item { PlaybackPanel(app, data) }
            Section.ABOUT -> item { Panel("NEXORA TV 0.1", "NEXORA TV içerik sunmaz; yalnız sizin eklediğiniz ve erişim hakkınız olan kaynakları oynatır.\n\nBu ürün TMDB API'sini kullanır ancak TMDB tarafından onaylanmamış ya da sertifikalanmamıştır.\n\nAçık kaynak: GPL-3.0") {} }
        }
    }
}

@Composable
private fun AddSource(app: AppState) {
    var type by rememberSaveable { mutableStateOf(SourceType.M3U) }
    var name by rememberSaveable { mutableStateOf("") }
    var url by rememberSaveable { mutableStateOf("") }
    var user by rememberSaveable { mutableStateOf("") }
    var pass by remember { mutableStateOf("") }
    var mac by rememberSaveable { mutableStateOf("") }
    var epg by rememberSaveable { mutableStateOf("") }
    val job = rememberJob()
    fun source() = IptvSource(
        id = Random.nextLong().toULong().toString(36), type = type, url = url.trim(), username = user.trim(), password = pass.trim(), mac = mac.trim(), epgUrl = epg.trim(),
        name = name.trim().ifEmpty { url.substringAfter("://").substringBefore('/').substringBefore(':').substringAfter('@').ifEmpty { "IPTV" } },
    )
    Panel("Kaynak ekle") {
        Buttons { SourceType.entries.forEach { t -> NxButton(when (t) { SourceType.M3U -> "M3U bağlantısı"; SourceType.XTREAM -> "Xtream Codes"; SourceType.MAC -> "MAC portalı" }, { type = t }, primary = t == type) } }
        Field("Profil adı (isteğe bağlı)", name, { name = it })
        Field(when (type) { SourceType.M3U -> "M3U / M3U8 adresi"; SourceType.XTREAM -> "Sunucu adresi"; SourceType.MAC -> "Portal adresi" }, url, { url = it }, uri = true, hint = "http://…")
        if (type == SourceType.XTREAM) { Field("Kullanıcı adı", user, { user = it }); Field("Şifre", pass, { pass = it }, secret = true) }
        if (type == SourceType.MAC) Field("MAC adresi", mac, { mac = it }, hint = "00:1A:79:XX:XX:XX")
        Field("XMLTV EPG adresi (isteğe bağlı)", epg, { epg = it }, uri = true)
        Buttons {
            NxButton("Kaydet", { val s = source(); job.run { app.repo.addSource(s); name = ""; url = ""; user = ""; pass = ""; mac = ""; epg = ""; "Kaynak eklendi. Yayın akışı arka planda yükleniyor." } }, primary = true, enabled = url.isNotBlank() && !job.busy)
            NxButton("Bağlantıyı test et", { val s = source(); job.run { app.repo.test(s) } }, enabled = url.isNotBlank() && !job.busy)
        }
        JobResult(job)
    }
}

@Composable
private fun SourcePanel(app: AppState, s: IptvSource) {
    val job = rememberJob()
    var confirm by remember { mutableStateOf(false) }
    Panel(s.name) {
        val st = s.status
        Muted("${st.channels} kanal · ${st.movies} film · ${st.series} dizi · ${st.programmes} program")
        Muted(listOfNotNull(
            if (st.updatedAt > 0) "Güncelleme: ${day(st.updatedAt)} ${clock(st.updatedAt)}" else null,
            st.expiresAt?.let { "Abonelik bitişi: ${day(it)}.${kotlin.time.Instant.fromEpochMilliseconds(it).toString().take(4)}" }, st.maxConnections?.let { "Bağlantı sınırı: $it" },
        ).joinToString(" · "))
        st.error?.let { Text(it, color = Nx.danger, style = MaterialTheme.typography.bodyMedium) }
        Buttons {
            NxButton("Yenile", { job.run { app.repo.refresh(s); "Liste güncellendi" } }, icon = Icons.Default.Refresh, enabled = !job.busy)
            NxButton(if (confirm) "Silmek için yeniden basın" else "Kaldır", { if (confirm) app.run { app.repo.removeSource(s.id) } else confirm = true }, danger = true)
        }
        JobResult(job)
    }
}

@Composable
private fun HomeRowsPanel(app: AppState, data: AppData) = Panel("Ana sayfa satırları", "Satırları taşıyın, gizleyin ya da yeniden adlandırın. Düzen kaydedilir.") {
    val rows = homeRows(app, data, includeHidden = true)
    val prefs = data.rows.associateBy { it.key }
    var editing by remember { mutableStateOf<String?>(null) }
    fun save(keys: List<String>, change: (RowPref) -> RowPref = { it }) = app.repo.store.update { d ->
        // Şu an yüklü olmayan eklentilerin satır tercihleri de korunur.
        d.copy(rows = keys.map { change(prefs[it] ?: RowPref(it)) } + d.rows.filter { it.key !in keys })
    }
    val keys = rows.map { it.key }
    rows.forEachIndexed { i, r ->
        val hidden = prefs[r.key]?.hidden == true
        Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) {
            Text(r.title, Modifier.weight(1f), color = if (hidden) Nx.muted else Nx.text, maxLines = 1, overflow = TextOverflow.Ellipsis)
            NxButton("↑", { if (i > 0) save(keys.toMutableList().apply { add(i - 1, removeAt(i)) }) }, enabled = i > 0)
            NxButton("↓", { if (i < keys.lastIndex) save(keys.toMutableList().apply { add(i + 1, removeAt(i)) }) }, enabled = i < keys.lastIndex)
            NxButton(if (hidden) "Göster" else "Gizle", { save(keys) { if (it.key == r.key) it.copy(hidden = !hidden) else it } })
            NxButton("Ad", { editing = if (editing == r.key) null else r.key })
        }
        if (editing == r.key) Field("Satır başlığı", prefs[r.key]?.title.orEmpty(), { t -> save(keys) { if (it.key == r.key) it.copy(title = t.ifBlank { null }) else it } }, hint = r.title)
    }
}

@Composable
private fun TmdbPanel(app: AppState, data: AppData) {
    var token by remember { mutableStateOf(data.tmdb.token) }
    var lang by remember { mutableStateOf(data.tmdb.language) }
    var region by remember { mutableStateOf(data.tmdb.region) }
    val job = rememberJob()
    Panel("TMDB", "Türkçe açıklama, afiş, logo ve Türkiye'de popüler listeleri için. Ücretsiz anahtar: themoviedb.org > Ayarlar > API") {
        Field("API Key ya da Read Access Token", token, { token = it }, secret = true)
        Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) { Field("Dil", lang, { lang = it }, Modifier.weight(1f)); Field("Bölge", region, { region = it }, Modifier.weight(1f)) }
        Buttons {
            NxButton("Test et ve kaydet", {
                val old = app.repo.store.value.tmdb
                val fresh = TmdbConfig(token.trim(), lang.trim().ifEmpty { "tr-TR" }, region.trim().uppercase().ifEmpty { "TR" })
                job.run {
                    app.repo.store.update { it.copy(tmdb = fresh) }
                    attempt { app.repo.tmdb.test() }.onFailure { e -> app.repo.store.update { it.copy(tmdb = old) }; throw e }
                    app.rowCache.keys.filter { it.startsWith("tmdb-") }.forEach { app.rowCache.remove(it) }
                    "TMDB bağlandı"
                }
            }, primary = true, enabled = token.isNotBlank() && !job.busy)
            if (data.tmdb.token.isNotEmpty()) NxButton("Bağlantıyı kaldır", { token = ""; app.repo.store.update { it.copy(tmdb = TmdbConfig()) }; job.result = null }, danger = true)
        }
        JobResult(job)
    }
}

@Composable
private fun TraktPanel(app: AppState, data: AppData) {
    var id by remember { mutableStateOf(data.trakt.clientId) }
    var secret by remember { mutableStateOf(data.trakt.clientSecret) }
    var code by remember { mutableStateOf<DeviceCode?>(null) }
    val job = rememberJob()
    Panel("Trakt", "Trakt şifreniz hiçbir zaman istenmez. trakt.tv/oauth/applications adresinde ücretsiz bir uygulama oluşturup kimliklerini girin (Redirect URI: urn:ietf:wg:oauth:2.0:oob).") {
        if (data.trakt.connected) {
            Text("Bağlı: ${data.trakt.username.ifEmpty { "Trakt hesabı" }}", color = Nx.good)
            if (data.traktQueue.isNotEmpty()) Muted("${data.traktQueue.size} izleme gönderilmeyi bekliyor")
            Buttons {
                NxButton("Şimdi eşitle", { job.run { app.repo.trakt.flushQueue(); app.rowCache["trakt-watchlist"] = app.repo.trakt.watchlist(); "Eşitlendi" } }, enabled = !job.busy)
                NxButton("Bağlantıyı kaldır", { job.run { app.repo.trakt.disconnect(); "Bağlantı kaldırıldı" } }, danger = true)
            }
        } else {
            Field("Client ID", id, { id = it }); Field("Client Secret", secret, { secret = it }, secret = true)
            code?.let { c ->
                Text("Telefonunuzda ${c.url} adresini açın ve kodu girin:")
                Text(c.userCode, color = Nx.accent, style = MaterialTheme.typography.displaySmall)
            }
            NxButton("Hesabı bağla", {
                app.repo.store.update { it.copy(trakt = it.trakt.copy(clientId = id.trim(), clientSecret = secret.trim())) }
                job.run { try { val c = app.repo.trakt.startLogin(); code = c; app.repo.trakt.awaitLogin(c); "Trakt bağlandı" } finally { code = null } }
            }, primary = true, enabled = id.isNotBlank() && secret.isNotBlank() && !job.busy)
        }
        JobResult(job)
    }
}

@Composable
private fun PlaybackPanel(app: AppState, data: AppData) = Panel("Oynatma") {
    val languages = listOf("tr" to "Türkçe", "en" to "İngilizce", "" to "Özgün")
    Muted("Öncelikli ses dili")
    Buttons { languages.forEach { (c, l) -> NxButton(l, { app.repo.store.update { it.copy(player = it.player.copy(audio = c)) } }, primary = data.player.audio == c) } }
    Muted("Altyazı")
    Buttons {
        NxButton("Kapalı", { app.repo.store.update { it.copy(player = it.player.copy(subtitlesOn = false)) } }, primary = !data.player.subtitlesOn)
        languages.dropLast(1).forEach { (c, l) -> NxButton(l, { app.repo.store.update { it.copy(player = it.player.copy(subtitle = c, subtitlesOn = true)) } }, primary = data.player.subtitlesOn && data.player.subtitle == c) }
    }
    Muted("Aynı kanalın HD / FHD / yedek yayınlarını tek kartta birleştir")
    Buttons { listOf(true to "Birleştir", false to "Ayrı göster").forEach { (v, l) -> NxButton(l, { app.repo.store.update { it.copy(mergeChannels = v) } }, primary = data.mergeChannels == v) } }
}

@Composable
fun AddonsScreen(app: AppState, data: AppData) {
    var url by rememberSaveable { mutableStateOf("") }
    var repo by rememberSaveable { mutableStateOf("") }
    val addonJob = rememberJob()
    val repoJob = rememberJob()
    Page {
        item { Panel("Eklentiler", "Stremio uyumlu katalog, kaynak ve altyazı eklentileri. manifest.json adresini yapıştırın.") {
            Field("Manifest adresi", url, { url = it }, uri = true, hint = "https://…/manifest.json")
            NxButton("Eklenti ekle", { val u = url; addonJob.run { app.repo.addAddon(u); url = ""; "Eklenti kuruldu" } }, primary = true, enabled = url.isNotBlank() && !addonJob.busy, focusKey = "add-addon", initial = true)
            JobResult(addonJob)
        } }
        itemsIndexed(data.addons, key = { _, a -> a.url }) { i, a -> Panel(a.manifest.name + (a.manifest.version.ifEmpty { null }?.let { "  $it" } ?: ""), a.manifest.description) {
            Muted("${a.manifest.catalogs.size} katalog" + if (a.enabled) "" else " · kapalı")
            Buttons {
                NxButton(if (a.enabled) "Kapat" else "Aç", { app.repo.store.update { d -> d.copy(addons = d.addons.map { if (it.url == a.url) it.copy(enabled = !it.enabled) else it }) } })
                if (i > 0) NxButton("Önceliği artır", { app.repo.store.update { d -> d.copy(addons = d.addons.toMutableList().apply { add(i - 1, removeAt(i)) }) } })
                NxButton("Yenile", { addonJob.run { val f = app.repo.addons.install(a.url); app.repo.store.update { d -> d.copy(addons = d.addons.map { if (it.url == a.url) f.copy(enabled = it.enabled) else it }) }; "${f.manifest.name} yenilendi" } })
                NxButton("Kaldır", { app.repo.store.update { d -> d.copy(addons = d.addons.filter { it.url != a.url }) } }, danger = true)
            }
        } }
        item { Panel("Nuvio depoları", "Depolar üçüncü taraf kod içerir. Sağlayıcılar yalıtılmış çalışır, ancak yalnız güvendiğiniz depoları ekleyin.") {
            Field("Depo adresi", repo, { repo = it }, uri = true, hint = "https://…/manifest.json")
            NxButton("Depo ekle", { val u = repo; repoJob.run { app.repo.addRepo(u); repo = ""; "Depo eklendi" } }, primary = true, enabled = repo.isNotBlank() && !repoJob.busy)
            JobResult(repoJob)
        } }
        items(data.repos, key = { it.url }) { r -> Panel(r.name + (r.version.ifEmpty { null }?.let { "  $it" } ?: "")) {
            Buttons {
                NxButton("Güncelle", { repoJob.run { app.repo.addRepo(r.url); "${r.name} güncellendi" } }, icon = Icons.Default.Refresh)
                NxButton("Kaldır", { app.repo.store.update { d -> d.copy(repos = d.repos.filter { it.url != r.url }) } }, danger = true)
            }
            r.providers.forEach { p -> Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(10.dp), Alignment.CenterVertically) {
                Column(Modifier.weight(1f)) {
                    Text("${p.name} ${p.version}")
                    Text(p.lastError ?: if (p.verified) "Çalışıyor" else "Henüz test edilmedi", color = if (p.lastError != null) Nx.danger else if (p.verified) Nx.good else Nx.muted, style = MaterialTheme.typography.labelMedium)
                }
                NxButton(if (p.enabled) "Açık" else "Kapalı", { app.repo.updateProvider(r.url, p.id) { it.copy(enabled = !it.enabled) } }, primary = p.enabled)
            } }
        } }
    }
}
