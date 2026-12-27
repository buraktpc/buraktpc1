package tv.nexora.core

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import tv.nexora.data.Kind
import tv.nexora.data.PlayerPrefs
import tv.nexora.data.Repository
import tv.nexora.player.PlayerEngine

/** Ortak [ChannelDirectory] sözleşmesinin kalıcı kitaplık üzerindeki karşılığı (M3U, Xtream, MAC portalı). */
class LibraryDirectory(private val repository: Repository, private val engine: PlayerEngine) : ChannelDirectory {
    override suspend fun channels(sourceId: String): List<Channel> =
        repository.bySource(sourceId, Kind.LIVE).map { Channel(it.sourceId, it.id, it.title, it.groupName) }

    override suspend fun play(sourceId: String, channelId: String) {
        val item = repository.byIds(listOf(channelId)).firstOrNull { it.sourceId == sourceId } ?: error("Kanal bulunamadı")
        val playable = repository.playable(item)
        withContext(Dispatchers.Main) { engine.open(playable, 0, PlayerPrefs()) }
    }

    override fun stop() = engine.setPlaying(false)
}
