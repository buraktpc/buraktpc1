package tv.nexora

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.focus.*
import androidx.compose.ui.graphics.*
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.*

internal enum class Night(val label: String, val base: Color, val panel: Color,
                          val focus: Color, val sky: Color, val glow: Color) {
    JADEH("Jadeh Night", Color(0xFF09091E), Color(0xFF171333), Color(0xFFCAB7FF), Color(0xFF14235E), Color(0xFF6735AD)),
    PURPLE("Night Purple", Color(0xFF10081E), Color(0xFF241138), Color(0xFFE3BAFF), Color(0xFF28104D), Color(0xFF8B3FC7)),
    BLUE("Night Blue", Color(0xFF040C20), Color(0xFF0D1B39), Color(0xFFA9D5FF), Color(0xFF102859), Color(0xFF2753BD)),
    OLED("OLED Night", Color.Black, Color(0xFF10101B), Color(0xFFD0C7FF), Color(0xFF090D20), Color(0xFF2C2453))
}

internal val LocalNight = compositionLocalOf { Night.JADEH }

@Composable
internal fun Jadeh(content: @Composable () -> Unit) {
    val prefs = LocalContext.current.getSharedPreferences("tv", 0)
    var current by remember { mutableStateOf(Night.entries.find { it.name == prefs.getString("night", "") } ?: Night.JADEH) }
    CompositionLocalProvider(LocalNight provides current, ChooseNight provides { night ->
        current = night
        prefs.edit().putString("night", night.name).apply()
    }) {
        MaterialTheme(colorScheme = darkColorScheme(primary = current.focus, onPrimary = current.base,
            background = current.base, surface = current.panel, surfaceContainerHigh = current.panel), content = content)
    }
}

private val ChooseNight = staticCompositionLocalOf<(Night) -> Unit> { {} }

@Composable
internal fun Console(count: Int, favorites: Int, feeds: List<Feed>, message: String, busy: Boolean,
                     playingInfo: String, refresh: () -> Unit, clear: () -> Unit) {
    val active = LocalNight.current
    val select = ChooseNight.current
    val first = remember { FocusRequester() }
    var preview by remember { mutableStateOf(active) }
    var confirm by remember { mutableStateOf(false) }
    LaunchedEffect(Unit) { first.requestFocus() }
    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(horizontal = 24.dp, vertical = 12.dp)) {
        Box(Modifier.fillMaxWidth().height(96.dp)) {
            CompositionLocalProvider(LocalNight provides preview) { Horizon() }
            Column(Modifier.align(Alignment.CenterStart).padding(start = 12.dp)) {
                Text("Jadeh   /   Konsol", color = preview.focus, fontWeight = FontWeight.Bold, fontSize = 22.sp)
                Text("Önizleme  ·  ${preview.label}    /    OK ile uygula", fontSize = 13.sp, color = Color.White)
            }
        }
        Row(Modifier.padding(vertical = 12.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Night.entries.forEachIndexed { i, night ->
                val ref = if (i == 0) Modifier.focusRequester(first) else Modifier
                Column(Modifier.weight(1f)) {
                    Box(Modifier.fillMaxWidth().height(8.dp).background(
                        Brush.horizontalGradient(listOf(night.sky, night.glow, night.focus)), RoundedCornerShape(4.dp)))
                    Spacer(Modifier.height(5.dp))
                    Tile(night.label, Modifier.then(ref).onFocusChanged { if (it.isFocused) preview = night },
                        active = active == night) { preview = night; select(night) }
                }
            }
        }
        Text("Etkin tema  ·  ${active.label}", color = active.focus, fontSize = 14.sp)
        Spacer(Modifier.height(12.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            listOf("Kanal" to count, "Favori" to favorites, "Film rafı" to feeds.count { it.type == "movie" },
                "Dizi rafı" to feeds.count { it.type == "series" }).forEach { (label, value) ->
                Column(Modifier.weight(1f).background(active.panel, RoundedCornerShape(12.dp)).padding(12.dp)) {
                    Text(label, fontSize = 13.sp, color = Color.White)
                    Text(value.toString(), fontSize = 22.sp, fontWeight = FontWeight.Bold, color = active.focus)
                }
            }
        }
        Spacer(Modifier.height(12.dp))
        Text(playingInfo, fontSize = 14.sp, color = Color.White)
        Text(if (busy) "Liste yükleniyor…" else message.ifBlank { "Kaynak adresleri bu ekranda gizlenir." },
            fontSize = 13.sp, color = active.focus, maxLines = 2)
        Spacer(Modifier.height(12.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            Tile("Kaynakları yenile", Modifier.weight(1f)) { if (!busy) refresh() }
            Tile("Kaynakları unut", Modifier.weight(1f)) { if (!busy) confirm = true }
        }
    }
    if (confirm) AlertDialog(onDismissRequest = { confirm = false },
        title = { Text("Kayıtlı kaynaklar silinsin mi?") },
        text = { Text("IPTV ve katalog bağlantıları kaldırılır. Tema ve favori kimlikleri korunur.") },
        confirmButton = { TextButton({ confirm = false; clear() }) { Text("Kaldır") } },
        dismissButton = { TextButton({ confirm = false }) { Text("Vazgeç") } })
}
