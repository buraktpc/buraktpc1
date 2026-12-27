package tv.nexora.core

import java.io.IOException
import java.io.Reader
import java.net.URI
import java.security.MessageDigest
import java.util.concurrent.ConcurrentHashMap
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext

interface StreamOutput {
    fun start(url: String)
    fun stop()
}

class M3uDirectory(private val output: StreamOutput) : ChannelDirectory {
    private class Entry(val channel: Channel, val url: String)
    private val sources = ConcurrentHashMap<String, Map<String, Entry>>()
    private val refresh = Mutex()

    /** Pass an opaque source ID. The directory opens and closes the reader on IO. */
    suspend fun replace(sourceId: String, open: () -> Reader): Int = withContext(Dispatchers.IO) {
        require(sourceId.isNotBlank() && "://" !in sourceId)
        refresh.withLock {
            val next = linkedMapOf<String, Entry>()
            val digest = MessageDigest.getInstance("SHA-256")
            var info = ""
            var group = ""
            val context = currentCoroutineContext()
            try {
                open().useLines { lines ->
                    lines.forEach { raw ->
                        context.ensureActive()
                        val line = raw.removePrefix("\uFEFF").trim()
                        when {
                            line.isEmpty() -> Unit
                            line.startsWith("#EXT-X-", true) ->
                                throw IllegalArgumentException("HLS yayın adresini doğrudan oynatın")
                            line.startsWith("#EXTINF:", true) -> {
                                info = line
                                group = ""
                            }
                            line.startsWith("#EXTGRP:", true) -> group = line.substringAfter(':').trim()
                            line.startsWith('#') -> Unit
                            else -> {
                                val meta = info
                                val category = group
                                info = ""
                                group = ""
                                val uri = try { URI(line) } catch (_: java.net.URISyntaxException) {
                                    return@forEach
                                }
                                if (uri.host == null || uri.scheme?.lowercase() !in setOf("http", "https"))
                                    return@forEach
                                val attributes = attr.findAll(meta).associate {
                                    it.groupValues[1].lowercase() to it.groupValues[2]
                                }
                                val label = attr.replace(meta, "").substringAfter(',', "").trim()
                                val name = safe(label) ?: safe(attributes["tvg-name"]) ?: "Kanal ${next.size + 1}"
                                val id = digest.digest((sourceId + "\u0000" + line).toByteArray())
                                    .joinToString("") { hex[it.toInt() and 255] }
                                if (id !in next) {
                                    val channel = Channel(sourceId, id, name, safe(category) ?: safe(attributes["group-title"]))
                                    next[id] = Entry(channel, line)
                                }
                            }
                        }
                    }
                }
            } catch (_: IOException) {
                throw IOException("Liste okunamadı")
            }
            require(next.isNotEmpty()) { "Geçerli HTTP veya HTTPS kanalı bulunamadı" }
            context.ensureActive()
            sources[sourceId] = next
            next.size
        }
    }

    override suspend fun channels(sourceId: String) = withContext(Dispatchers.Default) {
        sources[sourceId].orEmpty().values.map { it.channel }
    }

    override suspend fun play(sourceId: String, channelId: String) {
        val entry = sources[sourceId]?.get(channelId) ?: error("Kanal bulunamadı")
        output.start(entry.url)
    }

    fun forget(sourceId: String) { sources.remove(sourceId) }

    override fun stop() = output.stop()

    private companion object {
        val attr = Regex("""([\w-]+)\s*=\s*"([^"]*)"""")
        val hex = Array(256) { it.toString(16).padStart(2, '0') }
        fun safe(value: String?) = value?.trim()?.takeIf { it.isNotEmpty() && "://" !in it }
    }
}
