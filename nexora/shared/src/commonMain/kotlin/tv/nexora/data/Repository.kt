package tv.nexora.data

import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.channelFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.serialization.builtins.MapSerializer
import kotlinx.serialization.builtins.serializer
import okio.ByteString.Companion.encodeUtf8
import kotlin.time.Clock

fun now() = Clock.System.now().toEpochMilliseconds()

private val HeaderMap = MapSerializer(String.serializer(), String.serializer())

/** Kaynağa bağlı, yenilemeler arasında değişmeyen ve adrese geri çevrilemeyen kimlik. */
fun itemId(sourceId: String, key: String) = "$sourceId|${"$sourceId\u0000$key".encodeUtf8().sha256().hex().take(32)}"

/** Aynı içeriğin bütün yayınları; ilki varsayılan, diğerleri yedek. */
data class ItemGroup(val items: List<Item>) {
    val main get() = items.first()
}

/** Bütün kaynakları tek noktada birleştirir. Arayüz yalnız bu sınıfı bilir. */
class Repository(
    val store: Store,
    private val dao: LibraryDao,
    private val http: Http,
    private val scope: CoroutineScope,
    runtime: suspend () -> String,
) {
    val addons = AddonClient(http)
    val plugins = PluginClient(http, runtime)
    val tmdb = TmdbClient(http) { store.value.tmdb }
    val trakt = TraktClient(http, store)

    /** Kitaplık değiştikçe artar; ekranlar bununla yenilenir. */
    val libraryVersion = MutableStateFlow(0)
    val syncing = MutableStateFlow<Set<String>>(emptySet())
    private val syncLock = Mutex()

    fun start() {
        scope.launch {
            if (!store.value.defaultsInstalled) attempt { addons.install(CINEMETA) }.onSuccess { a ->
                store.update { it.copy(addons = listOf(a) + it.addons.filter { x -> x.url != a.url }, defaultsInstalled = true) }
            }
        }
        scope.launch { attempt { trakt.flushQueue() } }
        scope.launch { store.value.sources.filter { now() - it.status.updatedAt > DAY / 2 }.forEach { attempt { refresh(it) } } }
    }

    // --- IPTV ---

    private suspend fun fetchList(source: IptvSource): IptvList = when (source.type) {
        SourceType.M3U -> http.download(source.url.trim().let { if ("://" in it) it else "http://$it" }) { M3uParser.parse(it) }
        SourceType.XTREAM -> XtreamClient(http, source).load()
        SourceType.MAC -> MacPortalClient(http, source).load()
    }

    suspend fun test(source: IptvSource): String = when (source.type) {
        SourceType.M3U -> "Bağlantı başarılı: ${fetchList(source).items.size} öğe"
        SourceType.XTREAM -> { XtreamClient(http, source).login(); "Giriş başarılı" }
        SourceType.MAC -> { MacPortalClient(http, source).login(); "Portal MAC adresini kabul etti" }
    }

    /** Yeni kaynak ancak listesi başarıyla okunursa eklenir. */
    suspend fun addSource(source: IptvSource) {
        load(source)
        store.update { it.copy(sources = it.sources.filter { s -> s.id != source.id } + (loaded.remove(source.id) ?: source)) }
    }

    private val loaded = HashMap<String, IptvSource>()

    suspend fun refresh(source: IptvSource) {
        attempt { load(source) }.onSuccess {
            val fresh = loaded.remove(source.id) ?: return
            store.update { d -> d.copy(sources = d.sources.map { if (it.id == source.id) fresh else it }) }
        }.onFailure { e ->
            setStatus(source.id) { it.copy(error = e.userMessage()) }
            throw e
        }
    }

    private suspend fun load(source: IptvSource) = syncLock.withLock {
        syncing.value += source.id
        try {
            val list = fetchList(source)
            if (list.items.isEmpty()) throw UserError("Kaynakta hiç içerik yok")
            val items = list.items.mapIndexed { i, it ->
                val clean = NameCleaner.clean(it.name)
                Item(
                    id = itemId(source.id, it.key), sourceId = source.id, kind = it.kind, name = it.name, title = clean.title, year = clean.year,
                    quality = clean.quality, mergeKey = clean.mergeKey, search = fold(clean.title), groupName = it.group, url = it.url, logo = it.logo,
                    epgId = it.epgId, headers = AppJson.encodeToString(HeaderMap, it.headers), catchupDays = it.catchupDays, position = i,
                )
            }
            dao.replaceItems(source.id, items)
            libraryVersion.value++
            loaded[source.id] = source.copy(status = SourceStatus(
                channels = items.count { it.kind == Kind.LIVE }, movies = items.count { it.kind == Kind.MOVIE }, series = items.count { it.kind == Kind.SERIES },
                updatedAt = now(), expiresAt = list.account.expiresAt, maxConnections = list.account.maxConnections, programmes = source.status.programmes,
            ))
            val urls = source.epgUrl.split(',', ' ').filter { it.isNotBlank() }.ifEmpty { list.epgUrls }
            // EPG büyük ve yavaş olabilir; kanallar onu beklemeden kullanılsın.
            scope.launch { attempt { loadEpg(source, urls) }.onFailure { e -> setStatus(source.id) { it.copy(error = "EPG alınamadı: ${e.userMessage()}") } } }
        } finally {
            syncing.value -= source.id
        }
    }

    private suspend fun loadEpg(source: IptvSource, urls: List<String>) {
        val from = now() - 3 * DAY
        val to = now() + 2 * DAY
        val rows = ArrayList<ProgrammeRow>()
        fun add(p: ProgrammeItem) { rows += ProgrammeRow(source.id, p.channel, p.start, p.end, p.title, p.description?.take(600)) }
        if (source.type == SourceType.MAC && source.epgUrl.isBlank()) MacPortalClient(http, source).epg().forEach(::add)
        else {
            if (urls.isEmpty()) return
            val wanted = dao.epgIds(source.id).toSet()
            var failure: Throwable? = null
            urls.forEach { url -> attempt { http.download(url) { XmltvParser.parse(it, wanted, from, to, ::add) } }.onFailure { failure = it } }
            if (rows.isEmpty()) failure?.let { throw it }
        }
        dao.replaceProgrammes(source.id, rows)
        setStatus(source.id) { it.copy(programmes = rows.size) }
        libraryVersion.value++
    }

    private fun setStatus(id: String, change: (SourceStatus) -> SourceStatus) =
        store.update { d -> d.copy(sources = d.sources.map { if (it.id == id) it.copy(status = change(it.status)) else it }) }

    suspend fun removeSource(id: String) {
        store.update { d ->
            val prefix = "$id|"
            d.copy(
                sources = d.sources.filter { it.id != id }, favorites = d.favorites.filterNot { it.startsWith(prefix) },
                recentChannels = d.recentChannels.filterNot { it.startsWith(prefix) }, progress = d.progress.filterKeys { !it.startsWith(prefix) },
            )
        }
        dao.deleteSource(id)
        libraryVersion.value++
    }

    suspend fun groups(kind: Kind) = dao.groups(kind)
    suspend fun inGroup(kind: Kind, group: String) = merge(dao.inGroup(kind, group).map { it.forScreen() })
    suspend fun bySource(sourceId: String, kind: Kind) = dao.bySource(sourceId, kind).map { it.forScreen() }
    suspend fun byIds(ids: List<String>): List<Item> {
        val found = ids.chunked(500).flatMap { dao.byIds(it) }.associate { it.id to it.forScreen() }
        return ids.mapNotNull { found[it] }
    }

    private fun merge(items: List<Item>) =
        if (store.value.mergeChannels) items.groupBy { it.mergeKey }.values.map(::ItemGroup) else items.map { ItemGroup(listOf(it)) }

    /** Oynatma başarısız olursa denenecek yayınlar: önce seçilen, sonra diğer kaynaklardaki aynı içerik. */
    suspend fun alternatives(item: Item): List<Item> =
        if (!store.value.mergeChannels) listOf(item) else (listOf(item) + dao.sameTitle(item.kind, item.mergeKey).map { it.forScreen() }).distinctBy { it.id }

    suspend fun nowPlaying(items: List<Item>): Map<String, ProgrammeRow> {
        val rows = items.mapNotNull { it.epgId }.distinct().chunked(500).flatMap { dao.nowPlaying(it, now()) }.associateBy { it.sourceId to it.channel }
        return items.mapNotNull { i -> rows[i.sourceId to i.epgId]?.let { i.id to it } }.toMap()
    }

    suspend fun schedule(item: Item): List<ProgrammeRow> {
        val channel = item.epgId ?: return emptyList()
        return dao.schedule(item.sourceId, channel, now() - item.catchupDays * DAY)
    }

    private suspend fun stored(item: Item) = dao.byIds(listOf(item.id)).firstOrNull() ?: throw UserError("Bu yayın artık listede yok")
    private fun source(id: String) = store.value.sources.first { it.id == id }

    suspend fun playable(screenItem: Item): Playable {
        val item = stored(screenItem)
        val source = source(item.sourceId)
        val url = if (source.type == SourceType.MAC) MacPortalClient(http, source).resolve(item.url) else item.url
        return Playable(
            id = item.id, title = item.title, url = url, subtitle = item.groupName, artwork = item.logo,
            live = item.kind == Kind.LIVE, headers = AppJson.decodeFromString(HeaderMap, item.headers),
        )
    }

    suspend fun catchup(item: Item, p: ProgrammeRow) = Playable(
        id = "${item.id}@${p.start}", title = p.title, subtitle = item.title, artwork = item.logo,
        url = XtreamClient(http, source(item.sourceId)).catchupUrl(stored(item).url, p.start, p.end),
    )

    // --- Film ve dizi ---

    fun itemTitle(item: Item) = Title(
        type = if (item.kind == Kind.SERIES) "series" else "movie", id = "iptv:${item.id}", name = item.title, poster = item.logo, year = item.year?.toString(),
    )

    suspend fun detail(title: Title): Title {
        val item = title.id.takeIf { it.startsWith("iptv:") }?.let { dao.byIds(listOf(it.removePrefix("iptv:"))).firstOrNull() }
        if (item != null) {
            val matched = if (tmdb.ready) attempt { tmdb.match(item.title, item.year, item.kind == Kind.SERIES)?.let { tmdb.detail(it.tmdbId!!, it.isSeries) } }.getOrNull() else null
            val episodes = if (item.kind == Kind.SERIES) XtreamClient(http, source(item.sourceId)).episodes(item.url).map { e ->
                val m = matched?.episodes?.firstOrNull { it.season == e.season && it.number == e.number }
                e.copy(id = "${item.id}|${e.id}", name = m?.name ?: e.name, overview = m?.overview ?: e.overview, still = e.still ?: m?.still)
            } else emptyList()
            return (matched ?: title).copy(id = title.id, type = title.type, poster = matched?.poster ?: title.poster, episodes = episodes)
        }
        val addon = store.value.addons.filter { it.enabled }.firstOrNull { it.manifest.supports("meta", title.type, title.id) }
        val meta = addon?.let { attempt { addons.meta(it, title.type, title.id) }.getOrNull() }
        val tmdbId = title.tmdbId ?: meta?.tmdbId ?: title.imdbId?.takeIf { tmdb.ready }?.let { attempt { tmdb.find(it)?.tmdbId }.getOrNull() }
        val local = if (tmdb.ready && tmdbId != null) attempt { tmdb.detail(tmdbId, title.isSeries) }.getOrNull() else null
        if (meta == null && local == null) return title
        val a = local ?: meta!!
        val imdb = a.imdbId ?: meta?.imdbId ?: title.imdbId
        // IMDb puanı yalnız eklentiden gerçekten geldiyse gösterilir.
        val imdbMeta = meta ?: if (imdb != null) store.value.addons.filter { it.enabled }.firstOrNull { it.manifest.supports("meta", title.type, imdb) }
            ?.let { attempt { addons.meta(it, title.type, imdb) }.getOrNull() } else null
        return a.copy(
            type = title.type, id = title.id, imdbId = imdb, tmdbId = tmdbId,
            rating = imdbMeta?.rating ?: a.rating, ratingSource = if (imdbMeta?.rating != null) "IMDb" else a.ratingSource,
            poster = a.poster ?: title.poster, backdrop = a.backdrop ?: imdbMeta?.backdrop ?: title.backdrop,
            episodes = a.episodes.ifEmpty { imdbMeta?.episodes.orEmpty() },
        )
    }

    data class SourceReport(val provider: String, val options: List<StreamOption>, val error: String?)

    /** Kaynaklar hazır oldukça tek tek gelir; yavaş bir eklenti diğerlerini bekletmez. */
    fun streams(title: Title, episode: Episode?): Flow<SourceReport> = channelFlow {
        val data = store.value
        val ids = if (episode == null) listOfNotNull(title.id, title.imdbId) else
            listOfNotNull(title.imdbId?.let { "$it:${episode.season}:${episode.number}" }, episode.id)
        if (title.id.startsWith("iptv:") || episode?.url != null) launch {
            val item = dao.byIds(listOf(title.id.removePrefix("iptv:"))).firstOrNull() ?: return@launch
            val options = if (episode?.url != null) listOf(StreamOption(source(item.sourceId).name, item.title, "S${episode.season} B${episode.number}", episode.url))
            else (listOf(item) + dao.sameTitle(item.kind, item.mergeKey)).distinctBy { it.id }.map { toOption(it) }
            send(SourceReport("IPTV", options, null))
        } else if (episode == null) launch {
            val key = fold(title.name) + (title.year?.take(4)?.toIntOrNull()?.let { "|$it" } ?: "")
            val found = (dao.sameTitle(Kind.MOVIE, key) + dao.sameTitle(Kind.MOVIE, fold(title.name))).distinctBy { it.id }
            if (found.isNotEmpty()) send(SourceReport("IPTV", found.map { toOption(it) }, null))
        }
        data.addons.filter { it.enabled }.forEach { addon ->
            val id = ids.firstOrNull { addon.manifest.supports("stream", title.type, it) } ?: return@forEach
            launch {
                val r = attempt { addons.streams(addon, title.type, id) }
                send(SourceReport(addon.manifest.name, r.getOrDefault(emptyList()), r.exceptionOrNull()?.userMessage()))
            }
        }
        val tmdbId = title.tmdbId
        if (tmdbId != null) data.repos.forEach { repo ->
            repo.providers.filter { it.enabled && (if (title.isSeries) "tv" else "movie") in it.types }.forEach { p ->
                launch {
                    val r = attempt { plugins.streams(p, tmdbId, title.isSeries, episode?.season, episode?.number) }
                    val error = r.exceptionOrNull()?.userMessage()
                    updateProvider(repo.url, p.id) { it.copy(lastError = error, verified = it.verified || !r.getOrNull().isNullOrEmpty()) }
                    send(SourceReport(p.name, r.getOrDefault(emptyList()), error))
                }
            }
        }
    }

    private fun toOption(item: Item) = StreamOption(
        source(item.sourceId).name, item.name, listOfNotNull(item.quality, item.groupName).joinToString(" · "), item.url, AppJson.decodeFromString(HeaderMap, item.headers),
    )

    suspend fun subtitles(title: Title, episode: Episode?): List<SubtitleTrack> = coroutineScope {
        val id = (title.imdbId ?: title.id) + (episode?.let { ":${it.season}:${it.number}" } ?: "")
        store.value.addons.filter { it.enabled && it.manifest.supports("subtitles", title.type, id) }
            .map { async { attempt { addons.subtitles(it, title.type, id) }.getOrDefault(emptyList()) } }.awaitAll().flatten()
    }

    fun updateProvider(repo: String, id: String, change: (Provider) -> Provider) = store.update { d ->
        d.copy(repos = d.repos.map { r -> if (r.url != repo) r else r.copy(providers = r.providers.map { if (it.id == id) change(it) else it }) })
    }

    suspend fun addAddon(url: String) {
        val a = addons.install(url)
        store.update { it.copy(addons = it.addons.filter { x -> x.url != a.url } + a) }
    }

    suspend fun addRepo(url: String) {
        val base = AddonClient.normalize(url)
        val repo = plugins.load(url, store.value.repos.firstOrNull { it.url == base })
        store.update { it.copy(repos = it.repos.filter { x -> x.url != repo.url } + repo) }
    }

    // --- Arama ---

    data class SearchResult(val items: List<Item> = emptyList(), val titles: List<Title> = emptyList())

    fun search(text: String): Flow<SearchResult> = channelFlow {
        val lock = Mutex()
        var result = SearchResult()
        suspend fun merge(change: (SearchResult) -> SearchResult) = lock.withLock { result = change(result); send(result) }
        val query = fold(text.trim())
        launch { val found = dao.search(query); merge { it.copy(items = found.map { i -> i.forScreen() }) } }
        suspend fun titles(list: List<Title>) = merge { r ->
            r.copy(titles = (r.titles + list).distinctBy { fold(it.name) + it.type + (it.year?.take(4) ?: "") })
        }
        if (tmdb.ready) launch { titles(attempt { tmdb.search(text) }.getOrDefault(emptyList())) }
        store.value.addons.filter { it.enabled }.forEach { a ->
            a.manifest.catalogs.filter { it.searchable }.forEach { c -> launch { titles(attempt { addons.catalog(a, c, search = text) }.getOrDefault(emptyList())) } }
        }
    }

    // --- Kullanıcı durumu ---

    fun toggleFavorite(id: String) = store.update { d ->
        d.copy(favorites = if (id in d.favorites) d.favorites - id else d.favorites + id)
    }

    fun toggleWatchlist(title: Title) {
        val ref = TitleRef(title.type, title.id, title.name, title.poster, title.imdbId, title.tmdbId)
        val add = store.value.watchlist.none { it.id == ref.id }
        store.update { d -> d.copy(watchlist = if (add) listOf(ref) + d.watchlist else d.watchlist.filter { it.id != ref.id }) }
        if (store.value.trakt.connected && (ref.imdbId != null || ref.tmdbId != null)) scope.launch { attempt { trakt.setWatchlist(ref, add) } }
    }

    fun channelWatched(id: String) = store.update { d -> d.copy(recentChannels = (listOf(id) + d.recentChannels.filter { it != id }).take(20)) }

    fun saveProgress(p: Playable, position: Long, duration: Long) {
        if (p.live || duration <= 0 || position < 10_000) return
        store.update { d ->
            val all = d.progress + (p.id to Progress(p, position, duration, now()))
            d.copy(progress = if (all.size <= 300) all else all.entries.sortedByDescending { it.value.updatedAt }.take(300).associate { it.key to it.value })
        }
    }

    companion object {
        const val DAY = 86_400_000L
        const val CINEMETA = "https://v3-cinemeta.strem.io"
    }
}
