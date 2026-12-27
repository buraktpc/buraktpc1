package tv.nexora.player

import android.content.Context
import android.net.Uri
import android.view.ViewGroup
import androidx.annotation.OptIn
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.viewinterop.AndroidView
import androidx.media3.common.AudioAttributes
import androidx.media3.common.C
import androidx.media3.common.Format
import androidx.media3.common.MediaItem
import androidx.media3.common.MimeTypes
import androidx.media3.common.PlaybackException
import androidx.media3.common.Player
import androidx.media3.common.TrackSelectionOverride
import androidx.media3.common.Tracks
import androidx.media3.common.util.UnstableApi
import androidx.media3.datasource.DefaultDataSource
import androidx.media3.datasource.okhttp.OkHttpDataSource
import androidx.media3.exoplayer.DefaultLoadControl
import androidx.media3.exoplayer.DefaultRenderersFactory
import androidx.media3.exoplayer.ExoPlayer
import androidx.media3.exoplayer.source.DefaultMediaSourceFactory
import androidx.media3.extractor.DefaultExtractorsFactory
import androidx.media3.extractor.ts.DefaultTsPayloadReaderFactory
import androidx.media3.ui.AspectRatioFrameLayout
import androidx.media3.ui.PlayerView
import tv.nexora.data.Playable
import tv.nexora.data.PlayerPrefs
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import okhttp3.OkHttpClient
import java.util.Locale

@OptIn(UnstableApi::class)
class Media3Engine(private val context: Context, private val http: OkHttpClient) : PlayerEngine {
    override val state = MutableStateFlow(EngineState())
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private var current: Playable? = null
    private var forceHls = false
    private var retries = 0
    private var retryJob: Job? = null
    private var aspect = Aspect.FIT
    private var view: PlayerView? = null
    private var requestHeaders: Map<String, String> = emptyMap()

    // Her istekte o anki yayının başlıkları kullanılır.
    private val dataSource = DefaultDataSource.Factory(context) {
        OkHttpDataSource.Factory(http).setUserAgent(requestHeaders["User-Agent"] ?: "NexoraTV/0.1")
            .setDefaultRequestProperties(requestHeaders.filterKeys { it != "User-Agent" }).createDataSource()
    }

    private val player = ExoPlayer.Builder(context, DefaultRenderersFactory(context).setEnableDecoderFallback(true))
        .setMediaSourceFactory(DefaultMediaSourceFactory(dataSource, DefaultExtractorsFactory().setTsExtractorFlags(DefaultTsPayloadReaderFactory.FLAG_ALLOW_NON_IDR_KEYFRAMES)))
        // Kanal değişiminde hızlı açılış için düşük başlangıç tamponu.
        .setLoadControl(DefaultLoadControl.Builder().setBufferDurationsMs(15_000, 50_000, 1_000, 2_500).build())
        .setAudioAttributes(AudioAttributes.Builder().setUsage(C.USAGE_MEDIA).setContentType(C.AUDIO_CONTENT_TYPE_MOVIE).build(), true)
        .setHandleAudioBecomingNoisy(true)
        .setWakeMode(C.WAKE_MODE_NETWORK)
        .build()

    init {
        player.addListener(object : Player.Listener {
            override fun onEvents(p: Player, events: Player.Events) = publish()
            override fun onPlayerError(error: PlaybackException) = recover(error)
            override fun onPlaybackStateChanged(s: Int) {
                if (s == Player.STATE_READY) scope.launch { delay(10_000); if (player.isPlaying) retries = 0 }
            }
        })
        scope.launch { while (true) { delay(500); publish() } }
    }

    override fun open(playable: Playable, startAt: Long, prefs: PlayerPrefs) {
        retryJob?.cancel()
        current = playable
        forceHls = false
        retries = 0
        requestHeaders = playable.headers
        state.value = EngineState()
        player.trackSelectionParameters = player.trackSelectionParameters.buildUpon()
            .clearOverrides()
            .setPreferredAudioLanguage(prefs.audio.ifEmpty { null })
            .setPreferredTextLanguage(prefs.subtitle)
            .setTrackTypeDisabled(C.TRACK_TYPE_TEXT, !prefs.subtitlesOn)
            .build()
        load(startAt)
        player.play()
    }

    private fun load(startAt: Long) {
        val p = current ?: return
        val item = MediaItem.Builder().setUri(p.url)
            .apply { if (forceHls) setMimeType(MimeTypes.APPLICATION_M3U8) }
            .setSubtitleConfigurations(p.subtitles.distinctBy { it.url }.take(40).map { s ->
                val path = s.url.substringBefore('?').lowercase()
                MediaItem.SubtitleConfiguration.Builder(Uri.parse(s.url)).setLanguage(s.lang).setLabel(s.lang)
                    .setMimeType(when { path.endsWith(".vtt") -> MimeTypes.TEXT_VTT; path.endsWith(".ass") || path.endsWith(".ssa") -> MimeTypes.TEXT_SSA; else -> MimeTypes.APPLICATION_SUBRIP })
                    .build()
            }).build()
        if (startAt > 0 && !p.live) player.setMediaItem(item, startAt) else player.setMediaItem(item)
        player.prepare()
    }

    private fun recover(error: PlaybackException) {
        val position = player.currentPosition
        when {
            error.errorCode == PlaybackException.ERROR_CODE_BEHIND_LIVE_WINDOW -> { player.seekToDefaultPosition(); player.prepare() }
            // Uzantısız HLS adresleri ilk denemede tanınmaz.
            error.errorCode == PlaybackException.ERROR_CODE_PARSING_CONTAINER_UNSUPPORTED && !forceHls -> { forceHls = true; load(position) }
            error.errorCode in 2000..2003 && retries < 3 -> {
                retries++
                retryJob?.cancel()
                retryJob = scope.launch { delay(1500L * retries); load(position) }
            }
            else -> state.value = state.value.copy(error = message(error), buffering = false, playing = false)
        }
    }

    private fun message(e: PlaybackException) = when (e.errorCode) {
        PlaybackException.ERROR_CODE_IO_NETWORK_CONNECTION_FAILED, PlaybackException.ERROR_CODE_IO_NETWORK_CONNECTION_TIMEOUT -> "Yayın sağlayıcısına ulaşılamıyor"
        PlaybackException.ERROR_CODE_IO_BAD_HTTP_STATUS -> "Sağlayıcı yayını reddetti. Hesabın bağlantı sınırına ulaşılmış olabilir"
        in 4000..4999 -> "Bu görüntü ya da ses biçimi cihazda açılamadı"
        in 3000..3999 -> "Yayın biçimi tanınamadı"
        in 6000..6999 -> "Bu yayın korumalı ve oynatılamıyor"
        else -> "Oynatma sırasında hata oluştu (${e.errorCode})"
    }

    private fun publish() {
        val live = current?.live == true
        val waiting = retryJob?.isActive == true
        val length = player.duration.takeIf { it != C.TIME_UNSET } ?: 0
        state.value = state.value.copy(
            playing = player.isPlaying, buffering = waiting || player.playbackState == Player.STATE_BUFFERING,
            position = player.currentPosition.coerceAtLeast(0), duration = if (live) 0 else length, buffered = player.totalBufferedDuration,
            seekable = !live && player.isCurrentMediaItemSeekable && length > 0, ended = player.playbackState == Player.STATE_ENDED && player.playerError == null && !live,
            audio = tracks(C.TRACK_TYPE_AUDIO), text = tracks(C.TRACK_TYPE_TEXT), video = tracks(C.TRACK_TYPE_VIDEO), info = info(),
        )
    }

    private fun tracks(type: Int): List<Track> {
        val overridden = player.trackSelectionParameters.overrides.values.filter { it.type == type }
        return groups(type).flatMap { (g, group) ->
            (0 until group.length).filter { group.isTrackSupported(it) }.map { t ->
                val selected = if (type == C.TRACK_TYPE_VIDEO) overridden.any { it.mediaTrackGroup == group.mediaTrackGroup && t in it.trackIndices } else group.isTrackSelected(t)
                Track("$g:$t", label(group.getTrackFormat(t), type, g), selected)
            }
        }
    }

    private fun groups(type: Int): List<IndexedValue<Tracks.Group>> = player.currentTracks.groups.withIndex().filter { it.value.type == type }

    private fun label(f: Format, type: Int, index: Int): String {
        if (type == C.TRACK_TYPE_VIDEO) return if (f.height > 0) "${f.height}p" + (if (f.bitrate > 0) " · ${f.bitrate / 1000} kbps" else "") else "Video ${index + 1}"
        val language = f.language?.takeIf { it != "und" }?.let { Locale.forLanguageTag(it).getDisplayLanguage(Locale.forLanguageTag("tr")) }
        val codec = if (type == C.TRACK_TYPE_AUDIO) codec(f) + if (f.channelCount > 2) " ${f.channelCount} kanal" else "" else null
        return listOfNotNull(language, f.label?.takeIf { it != f.language }, codec).joinToString(" · ").ifEmpty { "Parça ${index + 1}" }
    }

    private fun codec(f: Format) = when (val m = f.sampleMimeType) {
        MimeTypes.VIDEO_H264 -> "H.264"; MimeTypes.VIDEO_H265 -> "HEVC"; MimeTypes.VIDEO_AV1 -> "AV1"; MimeTypes.VIDEO_DOLBY_VISION -> "Dolby Vision"
        MimeTypes.AUDIO_AAC -> "AAC"; MimeTypes.AUDIO_AC3 -> "Dolby Digital"; MimeTypes.AUDIO_E_AC3 -> "Dolby Digital Plus"; MimeTypes.AUDIO_E_AC3_JOC -> "Dolby Atmos"
        null -> "Bilinmiyor"
        else -> m.substringAfter('/').uppercase()
    }

    private fun info(): List<Pair<String, String>> = buildList {
        player.videoFormat?.let { v ->
            if (v.width > 0) add("Çözünürlük" to "${v.width}×${v.height}")
            if (v.frameRate > 0) add("FPS" to String.format(Locale.ROOT, "%.2f", v.frameRate))
            add("Video" to codec(v))
            if (v.bitrate > 0) add("Bit hızı" to "${v.bitrate / 1000} kbps")
            when (v.colorInfo?.colorTransfer) { C.COLOR_TRANSFER_ST2084 -> add("HDR" to "HDR10"); C.COLOR_TRANSFER_HLG -> add("HDR" to "HLG") }
        }
        player.audioFormat?.let { a -> add("Ses" to codec(a) + if (a.channelCount > 0) " · ${a.channelCount} kanal" else "") }
        if (isNotEmpty()) add("Tampon" to "${player.totalBufferedDuration / 1000} sn")
        player.videoDecoderCounters?.let { add("Atlanan kare" to "${it.droppedBufferCount}") }
    }

    private fun override(type: Int, id: String?) {
        val builder = player.trackSelectionParameters.buildUpon().clearOverridesOfType(type)
        if (id != null) {
            val (g, t) = id.split(':').map { it.toInt() }
            player.currentTracks.groups.getOrNull(g)?.let { builder.setOverrideForType(TrackSelectionOverride(it.mediaTrackGroup, t)).setTrackTypeDisabled(type, false) }
        } else if (type == C.TRACK_TYPE_TEXT) builder.setTrackTypeDisabled(type, true)
        player.trackSelectionParameters = builder.build()
    }

    override fun setPlaying(playing: Boolean) { player.playWhenReady = playing }
    override fun seekTo(position: Long) = player.seekTo(position)
    override fun setSpeed(speed: Float) = player.setPlaybackSpeed(speed)
    override fun selectAudio(id: String) = override(C.TRACK_TYPE_AUDIO, id)
    override fun selectText(id: String?) = override(C.TRACK_TYPE_TEXT, id)
    override fun selectVideo(id: String?) = override(C.TRACK_TYPE_VIDEO, id)
    override fun setAspect(aspect: Aspect) { this.aspect = aspect; view?.resizeMode = mode() }
    override fun release() { scope.cancel(); view?.player = null; player.release() }

    private fun mode() = when (aspect) {
        Aspect.FIT -> AspectRatioFrameLayout.RESIZE_MODE_FIT
        Aspect.FILL -> AspectRatioFrameLayout.RESIZE_MODE_FILL
        Aspect.ZOOM -> AspectRatioFrameLayout.RESIZE_MODE_ZOOM
    }

    @Composable
    override fun Surface(modifier: Modifier) = AndroidView(
        factory = { c ->
            PlayerView(c).also {
                it.useController = false
                it.keepScreenOn = true
                it.isFocusable = false
                it.descendantFocusability = ViewGroup.FOCUS_BLOCK_DESCENDANTS
                it.setShutterBackgroundColor(android.graphics.Color.BLACK)
                it.resizeMode = mode()
                it.player = player
                view = it
            }
        }, modifier,
        onRelease = { it.player = null; if (view === it) view = null },
    )
}
