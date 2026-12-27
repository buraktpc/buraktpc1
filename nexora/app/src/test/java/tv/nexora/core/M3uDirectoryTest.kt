package tv.nexora.core

import java.io.IOException
import kotlinx.coroutines.runBlocking
import org.junit.Assert.*
import org.junit.Test

class M3uDirectoryTest {
    private var current: String? = null
    private val directory = M3uDirectory(object : StreamOutput {
        override fun start(url: String) { current = url }
        override fun stop() { current = null }
    })
    private val url = "https://example.invalid/live.m3u8?token=private"
    private suspend fun load(text: String, key: String = "a") = directory.replace(key) { text.reader() }

    @Test fun metadata() = runBlocking {
        load("\uFEFF#EXTM3U\r\n#EXTINF:-1 group-title=\"Spor, HD\",İstanbul, Şehir\r\n$url")
        val item = directory.channels("a").single()
        assertEquals("İstanbul, Şehir", item.name)
        assertEquals("Spor, HD", item.group)
        assertFalse(item.toString().contains("private"))
    }

    @Test fun duplicateAndReorder() = runBlocking {
        val other = "http://example.invalid/news"
        assertEquals(2, load("$url\n$url\n$other"))
        val previous = directory.channels("a").first()
        load("$other\n$url")
        assertEquals(previous.channelId, directory.channels("a").last().channelId)
    }

    @Test fun selectAndStop() = runBlocking {
        load("$url\nhttps://example.invalid/2")
        directory.play("a", directory.channels("a").last().channelId)
        assertEquals("https://example.invalid/2", current)
        directory.stop()
        assertNull(current)
    }

    @Test fun separateSources() = runBlocking {
        load(url)
        load(url, "b")
        val id = directory.channels("a").single().channelId
        assertNotEquals(id, directory.channels("b").single().channelId)
        assertTrue(runCatching { directory.play("b", id) }.isFailure)
        assertNull(current)
    }

    @Test fun failedRefresh() = runBlocking {
        load(url)
        val old = directory.channels("a")
        for (bad in listOf("", "file:///tmp/secret", "#EXTM3U\n#EXT-X-TARGETDURATION:8\n$url")) {
            assertTrue(runCatching { load(bad) }.isFailure)
            assertEquals(old, directory.channels("a"))
        }
        val error = runCatching { directory.replace("a") { throw IOException(url) } }.exceptionOrNull()
        assertEquals("Liste okunamadı", error?.message)
        assertEquals(old, directory.channels("a"))
    }

    @Test fun brokenEntryDoesNotLeakMetadata() = runBlocking {
        load("#EXTINF:-1,Bozuk\nnot a url\n#EXTGRP:Haber\n$url")
        val item = directory.channels("a").single()
        assertEquals("Haber", item.group)
        assertEquals("Kanal 1", item.name)
    }

    @Test fun largeList() = runBlocking {
        val data = (1..50000).joinToString("\n") { "https://example.invalid/$it" }
        assertEquals(50000, load(data))
        assertEquals(50000, directory.channels("a").size)
    }

    @Test fun forgetOnlyRequestedSource() = runBlocking {
        load(url)
        load(url, "other")
        val oldId = directory.channels("a").single().channelId
        directory.forget("a")
        assertTrue(directory.channels("a").isEmpty())
        assertTrue(runCatching { directory.play("a", oldId) }.isFailure)
        assertNull(current)
        assertEquals(1, directory.channels("other").size)
    }
}
