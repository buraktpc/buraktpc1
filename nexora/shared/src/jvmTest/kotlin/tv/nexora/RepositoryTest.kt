package tv.nexora

import kotlinx.coroutines.flow.toList
import kotlinx.coroutines.runBlocking
import okhttp3.mockwebserver.Dispatcher
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okhttp3.mockwebserver.RecordedRequest
import okio.Path.Companion.toOkioPath
import tv.nexora.data.*
import java.nio.file.Files
import kotlin.test.*

/** Gerçek veritabanı, gerçek HTTP ve gerçek QuickJS; yalnız sunucular yerel sahte sunucudur. */
class RepositoryTest {
    private val server = MockWebServer()
    private val routes = HashMap<String, String>()
    private val dir = Files.createTempDirectory("nexora").toOkioPath()
    private val graph = AppGraph(JvmPlatform(dir, dir))
    private val repo = graph.repository

    init {
        server.dispatcher = object : Dispatcher() {
            override fun dispatch(request: RecordedRequest): MockResponse {
                val u = request.requestUrl!!
                val key = u.encodedPath + (u.queryParameter("action")?.let { "#$it" } ?: "")
                return routes[key]?.let { MockResponse().setBody(it) } ?: MockResponse().setResponseCode(404)
            }
        }
        server.start()
    }

    @AfterTest fun stop() = server.shutdown()
    private fun url(path: String) = server.url(path).toString()
    private fun m3u() = IptvSource("k1", "Liste", SourceType.M3U, url("/l.m3u"))

    @Test fun `bozuk liste oncekini bozmaz ve adres ekrana cikmaz`() = runBlocking {
        routes["/l.m3u"] = "#EXTM3U\n#EXTINF:-1 group-title=\"Ulusal\",TR | ATV HD\nhttp://s/gizli/1\n#EXTINF:-1 group-title=\"Ulusal\",ATV BACKUP\nhttp://s/gizli/2"
        repo.addSource(m3u())
        val group = repo.inGroup(Kind.LIVE, "Ulusal").single()
        assertEquals(2, group.items.size)
        assertFalse("gizli" in group.items.joinToString { "${it.id}${it.url}$it" })
        assertEquals("http://s/gizli/1", repo.playable(group.main).url)
        repo.toggleFavorite(group.main.id)

        for (bad in listOf("", "<html></html>")) {
            routes["/l.m3u"] = bad
            assertFailsWith<UserError> { repo.refresh(repo.store.value.sources.single()) }
        }
        routes.clear()
        assertFailsWith<HttpError> { repo.refresh(repo.store.value.sources.single()) }
        assertEquals(group, repo.inGroup(Kind.LIVE, "Ulusal").single())
        assertNotNull(repo.store.value.sources.single().status.error)

        // Yeniden başlatma: ayarlar ve favoriler korunur.
        repo.store.flush()
        assertEquals(listOf(group.main.id), Store(okio.FileSystem.SYSTEM, dir / "nexora.json", graph.scope).value.favorites)
    }

    @Test fun `xtream canli dizi ve hatali sifre`() = runBlocking {
        val source = IptvSource("x", "X", SourceType.XTREAM, url("/"), "u ser", "p/w")
        routes["/player_api.php"] = """{"user_info":{"auth":0}}"""
        assertTrue("şifre" in assertFailsWith<UserError> { repo.addSource(source) }.message!!)
        assertTrue(repo.store.value.sources.isEmpty())
        routes["/player_api.php"] = """{"user_info":{"auth":1,"status":"Active","exp_date":"1800000000","max_connections":"2"},"server_info":{"timezone":"Europe/Istanbul"}}"""
        routes["/player_api.php#get_live_categories"] = """[{"category_id":"5","category_name":"Spor"}]"""
        routes["/player_api.php#get_live_streams"] = """[{"stream_id":12,"name":"Kanal","category_id":5,"stream_icon":"","tv_archive":1,"tv_archive_duration":"3"},{"name":"idsiz"}]"""
        routes["/player_api.php#get_series"] = """[{"series_id":7,"name":"Dizi"}]"""
        routes["/player_api.php#get_series_info"] = """{"episodes":{"1":[{"id":"70","episode_num":1,"title":"Pilot","container_extension":"mkv","season":1}]}}"""
        repo.addSource(source)
        val status = repo.store.value.sources.single().status
        assertEquals(listOf(1, 0, 1, 2), listOf(status.channels, status.movies, status.series, status.maxConnections))
        val live = repo.inGroup(Kind.LIVE, "Spor").single().main
        assertTrue(repo.playable(live).url.endsWith("/live/u%20ser/p%2Fw/12.ts"))
        val past = repo.catchup(live, ProgrammeRow("x", "", 1_700_000_000_000, 1_700_003_600_000, "Maç", null))
        assertTrue(past.url.endsWith("/60/2023-11-15:01-13/12.ts"), past.url)
        val series = repo.inGroup(Kind.SERIES, NO_GROUP).single().main
        val detail = repo.detail(repo.itemTitle(series))
        assertEquals("Pilot", detail.episodes.single().name)
        assertTrue(repo.streams(detail, detail.episodes.single()).toList().single().options.single().url.endsWith("/70.mkv"))
    }

    @Test fun `mac portali`() = runBlocking {
        routes["/portal.php#handshake"] = """{"js":{"token":"T"}}"""
        routes["/portal.php#get_profile"] = """{"js":{"id":"1"}}"""
        routes["/portal.php#get_genres"] = """{"js":[{"id":"3","title":"Haber"}]}"""
        routes["/portal.php#get_all_channels"] = """{"js":{"data":[{"id":"9","name":"NTV","tv_genre_id":"3","cmd":"ffmpeg http://x/9"}]}}"""
        routes["/portal.php#create_link"] = """{"js":{"cmd":"ffmpeg http://x/9?t=1"}}"""
        repo.addSource(IptvSource("m", "M", SourceType.MAC, url("/c/"), mac = "00:1a:79:00:00:01"))
        assertEquals("http://x/9?t=1", repo.playable(repo.inGroup(Kind.LIVE, "Haber").single().main).url)
        assertFailsWith<UserError> { repo.test(IptvSource("n", "N", SourceType.MAC, url("/c/"), mac = "yanlış")) }
        Unit
    }

    @Test fun `eklenti ve depo bicimleri karismaz`() = runBlocking {
        routes["/a/manifest.json"] = """{"id":"x","name":"X","types":["movie"],"resources":["catalog",{"name":"stream","types":["movie"],"idPrefixes":["tt"]}],"catalogs":[{"type":"movie","id":"top","extra":[{"name":"search"}]}]}"""
        routes["/a/stream/movie/tt1.json"] = """{"streams":[{"infoHash":"abc"},{"url":"https://v/1.mp4","behaviorHints":{"proxyHeaders":{"request":{"Referer":"r"}}}}]}"""
        routes["/r/manifest.json"] = """{"name":"Depo","version":"1.0","scrapers":[{"id":"p","name":"P","filename":"providers/p.js","supportedTypes":["movie"]},{"id":"kotu","filename":"../x.js"}]}"""
        routes["/r/providers/p.js"] = PROVIDER
        assertTrue("Depolar" in assertFailsWith<UserError> { repo.addAddon(url("/r/manifest.json")) }.message!!)
        assertTrue("Eklentiler" in assertFailsWith<UserError> { repo.addRepo(url("/a/manifest.json")) }.message!!)
        repo.addAddon(url("/a/manifest.json"))
        repo.addRepo(url("/r/manifest.json"))
        assertEquals(listOf("p"), repo.store.value.repos.single().providers.map { it.id })
        val title = Title("movie", "tt1", "Film", imdbId = "tt1", tmdbId = "42")
        val reports = repo.streams(title, null).toList().associateBy { it.provider }
        assertEquals(mapOf("Referer" to "r"), reports.getValue("X").options.single().headers)
        val p = reports.getValue("P")
        assertNull(p.error)
        assertEquals("https://cdn.example/42.m3u8", p.options.single().url)
        // Cheerio, crypto-js, URL, zamanlayıcı ve yerel ağ engeli aynı çalıştırmada doğrulanır.
        assertEquals("Merhaba|900150983cd24fb0d6963f7d28e17f72|1|engellendi|yok", p.options.single().detail)
        assertTrue(repo.store.value.repos.single().providers.single().verified)
    }

    @Test fun `hatali saglayici ve sonsuz bekleme uygulamayi dusurmez`() = runBlocking {
        val client = repo.plugins
        assertTrue("patladı" in assertFailsWith<UserError> { client.streams(Provider("a", "A", "a.js", code = "module.exports={getStreams:async()=>{throw new Error('patladı')}}"), "1", false, null, null) }.message!!)
        assertFailsWith<UserError> { client.streams(Provider("a", "A", "a.js", code = "bozuk js ("), "1", false, null, null) }
        assertEquals(emptyList(), client.streams(Provider("a", "A", "a.js", code = "module.exports={getStreams:()=>Promise.resolve(null)}"), "1", false, null, null))
        for (u in listOf("http://127.0.0.1/", "http://192.168.1.1/", "http://localhost:8080", "file:///etc/passwd", "http://10.0.0.1")) assertFalse(PluginClient.allowed(u), u)
        assertTrue(PluginClient.allowed("https://example.com/a"))
    }

    @Test fun `trakt cihaz girisi kuyruk ve yineleme`() = runBlocking {
        val store = repo.store
        val trakt = TraktClient(Http(JvmPlatform(dir, dir).httpClient(), dir / "t", okio.FileSystem.SYSTEM), store, server.url("/").toString().removeSuffix("/"))
        store.update { it.copy(trakt = TraktConfig("id", "secret")) }
        routes["/oauth/device/code"] = """{"device_code":"d","user_code":"ABCD","verification_url":"https://trakt.tv/activate","expires_in":60,"interval":0}"""
        routes["/oauth/device/token"] = """{"access_token":"AT","refresh_token":"RT","expires_in":86400}"""
        routes["/users/settings"] = """{"user":{"username":"deneme"}}"""
        trakt.awaitLogin(trakt.startLogin())
        assertEquals("deneme", store.value.trakt.username)
        val ref = TitleRef("series", "tt5", "Dizi", imdbId = "tt5", season = 1, episode = 2)
        trakt.scrobble(TraktClient.Event.stop, ref, 95f) // sunucu 404: kuyruğa girer
        trakt.scrobble(TraktClient.Event.stop, ref, 20f) // yarım izleme kuyruğa girmez
        assertEquals(1, store.value.traktQueue.size)
        routes["/sync/history"] = "{}"
        trakt.flushQueue(); trakt.flushQueue()
        assertTrue(store.value.traktQueue.isEmpty())
    }

    private companion object {
        val PROVIDER = """
            const cheerio = require('cheerio-without-node-native'); const CryptoJS = require('crypto-js');
            function getStreams(tmdbId, mediaType, season, episode) {
              const text = cheerio.load('<div class="a"><b>Merhaba</b></div>')('.a b').text();
              const q = new URL('https://x/y?z=1').searchParams.get('z');
              return new Promise(r => setTimeout(r, 5)).then(() => fetch('http://127.0.0.1/').then(() => 'acik', () => 'engellendi')).then(lan => [{
                name: 'P', title: [text, CryptoJS.MD5('abc').toString(), q, lan, typeof java === 'undefined' && typeof std === 'undefined' ? 'yok' : 'var'].join('|'),
                url: 'https://cdn.example/' + tmdbId + '.m3u8', quality: '1080p' }]);
            }
            module.exports = { getStreams };
        """.trimIndent()
    }
}
