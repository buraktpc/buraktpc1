package tv.nexora

import org.junit.Assert.*
import org.junit.Test

class CatalogTest {
    private val url = "https://example.invalid/config/manifest.json"
    @Test fun configuredPath() {
        val feed = Catalog.feeds(url, """{"catalogs":[{"type":"movie","id":"a b","name":"Popular"}]}""").single()
        assertEquals("https://example.invalid/config/catalog/movie/a%20b.json", feed.url)
        assertEquals("Popüler", feed.label)
    }

    @Test fun skipSearchAndUnknown() {
        val data = """{"catalogs":[{"type":"other","id":"1"},{"type":"series","id":"search",
           "extra":[{"name":"search","isRequired":true}]},{"type":"series","id":"ok"}]}"""
        assertEquals("ok", Catalog.feeds(url, data).single().label)
    }

    @Test fun invalidInput() {
        for (bad in listOf(url.replace("https", "http"), "https://example.invalid/repo.json", "file:///manifest.json")) {
            assertTrue(runCatching { Catalog.feeds(bad, """{"catalogs":[{"type":"movie","id":"1"}]}""") }.isFailure)
        }
    }

    @Test fun cleanCards() {
        val data = """{"metas":[{"id":"a","name":"İz","poster":"file:///local","year":2024},
            {"id":"a","name":"İz"},{"id":"b","name":"Dizi","type":"series"},{"id":"c"}]}"""
        val item = Catalog.titles(data, "movie").single()
        assertEquals("İz", item.name)
        assertNull(item.poster)
        assertEquals("2024", item.year)
    }

    @Test fun elapsedTime() {
        assertEquals("00:00", clock(-1))
        assertEquals("59:59", clock(3599999))
        assertEquals("1:02:03", clock(3723000))
    }

    @Test fun skipLimits() {
        assertEquals(0L, seekTarget(9000, -10000, 70000))
        assertEquals(70000L, seekTarget(61000, 30000, 70000))
        assertEquals(30000L, seekTarget(20000, 10000, 70000))
    }

    @Test fun resumeOnlyUnfinished() {
        assertEquals(0L, checkpoint(900, 3600000))
        assertEquals(0L, checkpoint(70000, -1))
        assertEquals(0L, checkpoint(3590000, 3600000))
        assertEquals(70000L, checkpoint(70000, 3600000))
    }

    @Test fun artwork() {
        val item = Catalog.titles("""{"metas":[{"name":"Bir","id":"1","genres":["Dram","Gizem"],
            "runtime":"105 dk","logo":"https://example.invalid/title.png"}]}""", "movie").single()
        assertEquals("https://example.invalid/title.png", item.logo)
        assertEquals("105 dk", item.runtime)
        assertTrue(item.genres.contains("Gizem"))
    }
}
