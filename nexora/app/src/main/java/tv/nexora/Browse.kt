package tv.nexora

import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.draw.clip
import androidx.compose.ui.focus.*
import androidx.compose.ui.graphics.*
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.*
import coil.compose.AsyncImage
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.delay

@Composable
internal fun Browse(type: String, feeds: List<Feed>, change: (List<Feed>) -> Unit) {
    var shelves by remember(type, feeds) { mutableStateOf(emptyList<Shelf>()) }
    var hero by remember(type, feeds) { mutableStateOf<TitleCard?>(null) }
    var detail by remember { mutableStateOf<TitleCard?>(null) }
    var address by remember { mutableStateOf<String?>(null) }
    var editing by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf(false) }
    var loading by remember { mutableStateOf(false) }
    var retry by remember { mutableIntStateOf(0) }
    val film = type == "movie"
    val mint = Color(0xFF80F5D4)
    val ink = Color(0xFF080D19)
    val first = remember { FocusRequester() }
    LaunchedEffect(type) { first.requestFocus() }
    LaunchedEffect(address) {
        val url = address ?: return@LaunchedEffect
        error = false
        try { change(Catalog.connect(url)) }
        catch (e: CancellationException) { throw e }
        catch (_: Exception) { error = true }
        finally { address = null }
    }
    LaunchedEffect(feeds, type, retry) {
        if (feeds.isEmpty()) return@LaunchedEffect
        loading = true
        try {
            Catalog.load(feeds, type) { updated ->
                shelves = updated
                if (hero == null) hero = updated.first().entries.first()
            }
        } finally { loading = false }
    }
    if (editing) AddressDialog({ editing = false }, "Katalog · HTTPS manifest.json") {
        editing = false
        address = it
    }
    Column(Modifier.fillMaxSize()) {
        Box(Modifier.fillMaxWidth().fillMaxHeight(.39f)) {
            Horizon()
            hero?.let { item ->
                AsyncImage(item.background ?: item.poster, null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
                Box(Modifier.fillMaxSize().background(Brush.horizontalGradient(listOf(ink, ink.copy(.78f), Color.Transparent)))
                    .background(Brush.verticalGradient(listOf(Color.Transparent, ink.copy(.8f)))))
            }
            Column(Modifier.align(Alignment.CenterStart).fillMaxWidth(.74f).padding(horizontal = 22.dp)) {
                Text(if (film) "NEXORA    /    FİLMLER" else "NEXORA    /    DİZİLER",
                    color = mint, fontSize = 12.sp, fontWeight = FontWeight.Bold, letterSpacing = 2.sp)
                Text(hero?.name ?: if (film) "Filmler" else "Diziler", color = Color.White,
                    fontSize = 30.sp, lineHeight = 34.sp, fontWeight = FontWeight.Bold, maxLines = 1, overflow = TextOverflow.Ellipsis)
                val info = hero?.let { listOf(it.year, it.description).filter(String::isNotBlank).joinToString("   •   ") }
                Text(info ?: "Cinemeta’yı seç veya kendi katalog adresini gir.", color = Color.White,
                    maxLines = 2, lineHeight = 18.sp, fontSize = 14.sp, overflow = TextOverflow.Ellipsis)
            }
        }
        Row(Modifier.padding(horizontal = 18.dp, vertical = 4.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Tile("Cinemeta", Modifier.width(125.dp).focusRequester(first)) { address = Catalog.CINEMETA }
            Tile("Katalog ekle", Modifier.width(146.dp)) { editing = true }
            if (feeds.isNotEmpty()) Tile("Yenile", Modifier.width(96.dp)) { retry++ }
        }
        val status = when {
            address != null -> "Katalog bağlantısı kontrol ediliyor…"
            error -> "Katalog açılamadı. HTTPS manifest.json adresini kontrol et."
            loading && shelves.isEmpty() -> "Afişler yükleniyor…"
            feeds.isEmpty() -> "Stremio uyumlu film ve dizi katalogları • Bu oturumda geçerli"
            feeds.none { it.type == type } -> "Bu kaynakta bu tür için raf yok."
            shelves.isEmpty() -> "Raf yüklenemedi veya boş. Yenile’yi dene."
            else -> ""
        }
        if (status.isNotEmpty()) Text(status, Modifier.padding(18.dp), color = mint, fontSize = 14.sp)
        key(type, feeds) {
            LazyColumn(contentPadding = PaddingValues(bottom = 18.dp)) {
                items(shelves) { shelf ->
                    Text(shelf.label, Modifier.padding(start = 22.dp, top = 5.dp), color = Color.White,
                        fontSize = 17.sp, fontWeight = FontWeight.Bold)
                    LazyRow(contentPadding = PaddingValues(horizontal = 18.dp, vertical = 6.dp),
                        horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        items(shelf.entries, key = { it.id }) { item ->
                            var focus by remember { mutableStateOf(false) }
                            LaunchedEffect(focus, item) {
                                if (focus) { delay(120); hero = item }
                            }
                            val shape = RoundedCornerShape(9.dp)
                            Box(Modifier.size(115.dp, 167.dp).clip(shape).background(Color(0xFF1B2941))
                                .border(if (focus) 3.dp else 1.dp, if (focus) mint else Color.White.copy(.14f), shape)
                                .onFocusChanged { focus = it.isFocused }.clickable { detail = item }) {
                                AsyncImage(item.poster, null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
                                Text(item.name, Modifier.align(Alignment.BottomStart).fillMaxWidth()
                                    .background(Brush.verticalGradient(listOf(Color.Transparent, Color.Black)))
                                    .padding(start = 8.dp, end = 8.dp, top = 28.dp, bottom = 8.dp),
                                    color = Color.White, fontSize = 12.sp, lineHeight = 14.sp,
                                    maxLines = 2, overflow = TextOverflow.Ellipsis)
                            }
                        }
                    }
                }
            }
        }
    }
    detail?.let { item ->
        AlertDialog(onDismissRequest = { detail = null }, title = { Text(item.name, maxLines = 2) },
            text = { Text(listOf(item.year, item.description.ifBlank { "Açıklama bulunamadı." })
                .filter(String::isNotBlank).joinToString("\n"), maxLines = 9, overflow = TextOverflow.Ellipsis) },
            confirmButton = { Button({ detail = null }) { Text("Kapat") } })
    }
}
