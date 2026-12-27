package tv.nexora.core

/** Stable opaque IDs are scoped to a source. Never use a stream URL as an ID. */
data class Channel(
    val sourceId: String,
    val channelId: String,
    val name: String,
    val group: String? = null
)

/** Implementations handle I/O off the UI thread and resolve streams privately. */
interface ChannelDirectory {
    suspend fun channels(sourceId: String): List<Channel>
    suspend fun play(sourceId: String, channelId: String)
    fun stop()
}

