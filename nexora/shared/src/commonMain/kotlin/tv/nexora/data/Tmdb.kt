package tv.nexora.data

import io.ktor.http.encodeURLParameter
import kotlinx.serialization.json.JsonElement

/** Bu ürün TMDB API'sini kullanır ancak TMDB tarafından onaylanmamış ya da sertifikalanmamıştır. */
class TmdbClient(private val http: Http, private val config: () -> TmdbConfig) {
    val ready get() = config().token.isNotBlank()

    class Row(val key: String, val title: String, val type: String, val path: String, val query: String = "")

    val rows = listOf(
        Row("trend", "Dünya Genelinde Trendler", "all", "trending/all/week"),
        Row("tr-movie", "Türkiye'de Popüler Filmler", "movie", "movie/popular", "&region={region}"),
        Row("tr-tv", "Türkiye'de Popüler Diziler", "tv", "discover/tv", "&watch_region={region}&with_watch_monetization_types=flatrate&sort_by=popularity.desc"),
        Row("top-movie", "Yüksek Puanlı Filmler", "movie", "movie/top_rated"),
        Row("top-tv", "Yüksek Puanlı Diziler", "tv", "tv/top_rated"),
        Row("turkish-movie", "Türk Filmleri", "movie", "discover/movie", "&with_original_language=tr&sort_by=popularity.desc"),
        Row("turkish-tv", "Türk Dizileri", "tv", "discover/tv", "&with_original_language=tr&sort_by=popularity.desc"),
        Row("soon", "Yakında Gelecekler", "movie", "movie/upcoming", "&region={region}"),
    )

    suspend fun test() { api("configuration") }

    suspend fun row(row: Row): List<Title> =
        api(row.path, row.query.replace("{region}", config().region)).arr("results").mapNotNull { card(it, row.type) }

    suspend fun search(text: String): List<Title> =
        api("search/multi", "&query=${text.encodeURLParameter()}").arr("results").mapNotNull { card(it, "all") }

    suspend fun find(imdbId: String): Title? = api("find/$imdbId", "&external_source=imdb_id").let { r ->
        r.arr("movie_results").firstOrNull()?.let { card(it, "movie") } ?: r.arr("tv_results").firstOrNull()?.let { card(it, "tv") }
    }

    /** IPTV arşivindeki adı eşleştirir; yalnız ad birebir ve yıl uyumluysa kabul eder. */
    suspend fun match(name: String, year: Int?, series: Boolean): Title? {
        val type = if (series) "tv" else "movie"
        val yearKey = if (series) "first_air_date_year" else "primary_release_year"
        val results = api("search/$type", "&query=${name.encodeURLParameter()}" + (year?.let { "&$yearKey=$it" } ?: "")).arr("results")
        val wanted = letters(name)
        return results.firstOrNull { r ->
            listOf("title", "name", "original_title", "original_name").any { k -> r.str(k)?.let(::letters) == wanted }
        }?.let { card(it, type) }
    }

    suspend fun detail(tmdbId: String, series: Boolean): Title {
        val type = if (series) "tv" else "movie"
        val lang = config().language.substringBefore('-')
        val d = api("$type/$tmdbId", "&append_to_response=external_ids,credits,images,videos,recommendations,release_dates,content_ratings&include_image_language=$lang,en,null&include_video_language=$lang,en")
        // Türkçe özet yoksa İngilizceye düş.
        val overview = d.str("overview") ?: attempt { api("$type/$tmdbId", language = "en-US").str("overview") }.getOrNull()
        val base = card(d, type)!!
        val logos = d.obj("images").arr("logos")
        return base.copy(
            overview = overview,
            logo = (logos.firstOrNull { it.str("iso_639_1") == lang } ?: logos.firstOrNull { it.str("iso_639_1") == "en" })?.str("file_path")?.let { "$IMAGE/w500$it" },
            imdbId = d.obj("external_ids").str("imdb_id"),
            runtime = d.int("runtime")?.takeIf { it > 0 }?.let { "$it dk" },
            genres = d.arr("genres").mapNotNull { it.str("name") },
            cast = d.obj("credits").arr("cast").take(8).mapNotNull { it.str("name") },
            director = d.obj("credits").arr("crew").firstOrNull { it.str("job") == "Director" }.str("name")
                ?: d.arr("created_by").firstOrNull().str("name"),
            certification = certification(d, series),
            trailer = d.obj("videos").arr("results").firstOrNull { it.str("site") == "YouTube" && it.str("type") == "Trailer" }?.str("key"),
            similar = d.obj("recommendations").arr("results").mapNotNull { card(it, type) },
            episodes = if (series) d.arr("seasons").mapNotNull { it.int("season_number") }.filter { it > 0 }.flatMap { season(tmdbId, it) } else emptyList(),
        )
    }

    private suspend fun season(id: String, number: Int): List<Episode> = attempt {
        api("tv/$id/season/$number").arr("episodes").map { e ->
            Episode("tmdb:$id:$number:${e.int("episode_number")}", number, e.int("episode_number") ?: 0, e.str("name") ?: "Bölüm", e.str("overview"), e.str("still_path")?.let { "$IMAGE/w300$it" })
        }
    }.getOrDefault(emptyList())

    private fun certification(d: JsonElement, series: Boolean): String? {
        val region = config().region
        return if (series) d.obj("content_ratings").arr("results").firstOrNull { it.str("iso_3166_1") == region }.str("rating")
        else d.obj("release_dates").arr("results").firstOrNull { it.str("iso_3166_1") == region }.arr("release_dates").firstNotNullOfOrNull { it.str("certification") }
    }

    private fun card(r: JsonElement, type: String): Title? {
        val kind = r.str("media_type") ?: type
        if (kind != "movie" && kind != "tv") return null
        val id = r.str("id") ?: return null
        return Title(
            type = if (kind == "tv") "series" else "movie", id = "tmdb:$id", tmdbId = id,
            name = r.str("title") ?: r.str("name") ?: return null, overview = r.str("overview"),
            poster = r.str("poster_path")?.let { "$IMAGE/w342$it" }, backdrop = r.str("backdrop_path")?.let { "$IMAGE/w1280$it" },
            year = (r.str("release_date") ?: r.str("first_air_date"))?.take(4),
            rating = r.str("vote_average")?.toDoubleOrNull()?.takeIf { it > 0 }?.let { (kotlin.math.round(it * 10) / 10).toString() }, ratingSource = "TMDB",
        )
    }

    private suspend fun api(path: String, query: String = "", language: String = config().language): JsonElement {
        val token = config().token.trim()
        if (token.isEmpty()) throw UserError("TMDB anahtarı girilmemiş")
        // Okuma belirteci (JWT) başlıkta, kısa API anahtarı adreste gönderilir.
        val bearer = token.length > 40
        return try {
            http.json("https://api.themoviedb.org/3/$path?language=$language$query" + if (bearer) "" else "&api_key=${token.encodeURLParameter()}",
                if (bearer) mapOf("Authorization" to "Bearer $token") else emptyMap())
        } catch (e: HttpError) {
            throw if (e.code == 401) UserError("TMDB anahtarı geçersiz", e) else e
        }
    }

    private fun letters(s: String) = fold(s).filter { it.isLetterOrDigit() }

    companion object { private const val IMAGE = "https://image.tmdb.org/t/p" }
}
