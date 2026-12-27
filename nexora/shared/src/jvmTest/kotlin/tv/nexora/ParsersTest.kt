package tv.nexora

import okio.Buffer
import tv.nexora.data.*
import kotlin.test.*

class ParsersTest {
    private fun m3u(text: String) = M3uParser.parse(Buffer().writeUtf8(text.trimIndent()))

    @Test fun `m3u nitelikleri ve basliklar`() {
        val list = m3u("""
            #EXTM3U url-tvg="http://e/a.xml.gz,http://e/b.xml"
            #EXTINF:-1 tvg-id="trt1.tr" group-title="Ulusal, HD",TRT 1, HD
            #EXTVLCOPT:http-user-agent=VLC/3
            http://s/1.m3u8
            #EXTINF:-1,Filmim
            #EXTGRP:Filmler
            http://s/film.MKV?t=1|user-agent=X%2F1+2&Referer=http://r/
            http://s/c.ts
        """)
        assertEquals(listOf("http://e/a.xml.gz", "http://e/b.xml"), list.epgUrls)
        val (tv, movie, plain) = list.items
        assertEquals("TRT 1, HD" to "Ulusal, HD", tv.name to tv.group)
        assertEquals(mapOf("User-Agent" to "VLC/3"), tv.headers)
        assertEquals(Kind.MOVIE, movie.kind); assertEquals("Filmler", movie.group)
        assertEquals(mapOf("User-Agent" to "X/1+2", "Referer" to "http://r/"), movie.headers)
        assertEquals("c.ts", plain.name); assertTrue(plain.headers.isEmpty())
        assertFailsWith<UserError> { m3u("<html>giriş yapın</html>") }
    }

    @Test fun `kanal adlari tek anahtarda birlesir`() {
        assertEquals(setOf("atv"), listOf("TR | ATV HD", "TR: ATV FHD", "ATV HEVC", "ATV 4K", "ATV BACKUP").map { NameCleaner.clean(it).mergeKey }.toSet())
        val film = NameCleaner.clean("TR | Interstellar (2014) 4K MULTI")
        assertEquals(CleanName("Interstellar", 2014, "4K", "TR"), film)
        assertEquals("HD", NameCleaner.clean("HD").title)
        assertNotEquals(NameCleaner.clean("TRT 1").mergeKey, NameCleaner.clean("TRT 2").mergeKey)
        assertEquals("istanbul isik", fold("İSTANBUL IŞIK"))
    }

    @Test fun `xmltv saat dilimi cdata ve suzme`() {
        assertEquals(XmltvParser.parseTime("20261227153000 +0000"), XmltvParser.parseTime("20261227183000 +0300"))
        assertEquals(0L, XmltvParser.parseTime("197001010000"))
        assertNull(XmltvParser.parseTime("bozuk"))
        val xml = """<?xml version="1.0"?><!-- <programme> --><tv>
            <programme start="19700101000010 +0000" stop="19700101000020 +0000" channel="a"><title lang="tr">Haber &amp; Hava</title><desc><![CDATA[<b>D</b>]]></desc></programme>
            <programme start="19700101000000 +0000" stop="19700101000010 +0000" channel='b'><title>X</title></programme></tv>"""
        val out = ArrayList<ProgrammeItem>()
        XmltvParser.parse(Buffer().writeUtf8(xml), setOf("a"), 0, 100_000) { out += it }
        assertEquals(listOf(ProgrammeItem("a", "Haber & Hava", 10_000, 20_000, "<b>D</b>")), out)
    }
}
