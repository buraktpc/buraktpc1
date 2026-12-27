package tv.nexora.data

import kotlinx.serialization.Serializable

@Serializable
data class SubtitleTrack(val url: String, val lang: String)

/** Oynatıcının anladığı tek ortak öğe: IPTV yayını, eklenti ve depo kaynağı buna dönüşür. */
@Serializable
data class Playable(
    val id: String,
    val title: String,
    val url: String,
    val subtitle: String? = null,
    val artwork: String? = null,
    val live: Boolean = false,
    val headers: Map<String, String> = emptyMap(),
    val subtitles: List<SubtitleTrack> = emptyList(),
    /** Trakt ve "devam et" için. */
    val ref: TitleRef? = null,
) {
    override fun toString() = "Playable($id, $title)"
}

@Serializable
data class TitleRef(
    val type: String,
    val id: String,
    val name: String,
    val poster: String? = null,
    val imdbId: String? = null,
    val tmdbId: String? = null,
    val season: Int? = null,
    val episode: Int? = null,
)

@Serializable
enum class SourceType { M3U, XTREAM, MAC }

@Serializable
data class IptvSource(
    val id: String,
    val name: String,
    val type: SourceType,
    val url: String,
    val username: String = "",
    val password: String = "",
    val mac: String = "",
    val epgUrl: String = "",
    val status: SourceStatus = SourceStatus(),
) {
    override fun toString() = "IptvSource($id, $name, $type)"
}

@Serializable
data class SourceStatus(
    val channels: Int = 0,
    val movies: Int = 0,
    val series: Int = 0,
    val updatedAt: Long = 0,
    val expiresAt: Long? = null,
    val maxConnections: Int? = null,
    val programmes: Int = 0,
    val error: String? = null,
)

data class AccountInfo(val expiresAt: Long? = null, val maxConnections: Int? = null)

enum class Kind { LIVE, MOVIE, SERIES }

/** Kaynaktan okunan ham öğe; veritabanına yazılmadan önceki hali. */
data class IptvItem(
    val key: String,
    val kind: Kind,
    val name: String,
    val group: String,
    val url: String,
    val logo: String? = null,
    val epgId: String? = null,
    val headers: Map<String, String> = emptyMap(),
    val catchupDays: Int = 0,
)

data class IptvList(
    val items: List<IptvItem>,
    val epgUrls: List<String> = emptyList(),
    val account: AccountInfo = AccountInfo(),
)

data class ProgrammeItem(val channel: String, val title: String, val start: Long, val end: Long, val description: String?)

/** Hem eklenti hem TMDB hem Trakt içeriği için ortak film/dizi kartı. */
data class Title(
    val type: String,
    val id: String,
    val name: String,
    val poster: String? = null,
    val backdrop: String? = null,
    val logo: String? = null,
    val overview: String? = null,
    val year: String? = null,
    val rating: String? = null,
    val ratingSource: String? = null,
    val runtime: String? = null,
    val genres: List<String> = emptyList(),
    val cast: List<String> = emptyList(),
    val director: String? = null,
    val imdbId: String? = null,
    val tmdbId: String? = null,
    val certification: String? = null,
    val trailer: String? = null,
    val episodes: List<Episode> = emptyList(),
    val similar: List<Title> = emptyList(),
) {
    val isSeries get() = type == "series"
}

data class Episode(
    val id: String,
    val season: Int,
    val number: Int,
    val name: String,
    val overview: String? = null,
    val still: String? = null,
    val url: String? = null,
)

data class StreamOption(
    val provider: String,
    val label: String,
    val detail: String,
    val url: String,
    val headers: Map<String, String> = emptyMap(),
    val subtitles: List<SubtitleTrack> = emptyList(),
) {
    override fun toString() = "StreamOption($provider, $label)"
}
