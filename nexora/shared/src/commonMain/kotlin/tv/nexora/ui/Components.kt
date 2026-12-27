package tv.nexora.ui

import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.combinedClickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsFocusedAsState
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxScope
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.shadow
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.zIndex
import coil3.compose.AsyncImage
import tv.nexora.data.Title

/** Her ekranda son odaklanan öğeyi hatırlar; geri dönünce kumanda aynı karttan devam eder. */
class FocusMemory {
    private val last = HashMap<String, String>()
    private val pending = HashSet<String>()
    fun entered(screen: String) { pending += screen }
    fun focused(screen: String, key: String) { last[screen] = key; pending -= screen }
    fun wants(screen: String, key: String, initial: Boolean) =
        screen in pending && (last[screen]?.let { it == key } ?: initial)
}

val LocalFocusMemory = compositionLocalOf { FocusMemory() }
val LocalScreen = compositionLocalOf { "" }
val LocalWide = compositionLocalOf { true }

@OptIn(ExperimentalFoundationApi::class)
@Composable
fun FocusCard(
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    focusKey: String? = null,
    initial: Boolean = false,
    onLongClick: (() -> Unit)? = null,
    onFocus: () -> Unit = {},
    shape: Shape = RoundedCornerShape(12.dp),
    color: Color = Nx.card,
    focusedColor: Color = Nx.cardHigh,
    scale: Float = 1.06f,
    content: @Composable BoxScope.(focused: Boolean) -> Unit,
) {
    val interaction = remember { MutableInteractionSource() }
    val focused by interaction.collectIsFocusedAsState()
    val size by animateFloatAsState(if (focused) scale else 1f, tween(160))
    val memory = LocalFocusMemory.current
    val screen = LocalScreen.current
    val requester = remember { FocusRequester() }
    if (focusKey != null) LaunchedEffect(focusKey) {
        if (memory.wants(screen, focusKey, initial)) runCatching { requester.requestFocus() }
    }
    Box(
        modifier
            .zIndex(if (focused) 1f else 0f)
            .graphicsLayer { scaleX = size; scaleY = size }
            .then(if (focused) Modifier.shadow(18.dp, shape, ambientColor = Nx.accent, spotColor = Nx.accent) else Modifier)
            .clip(shape)
            .background(if (focused) focusedColor else color)
            .then(if (focused) Modifier.border(2.dp, Nx.accent, shape) else Modifier)
            .focusRequester(requester)
            .onFocusChanged { if (it.isFocused) { focusKey?.let { k -> memory.focused(screen, k) }; onFocus() } }
            .combinedClickable(interaction, indication = null, onLongClick = onLongClick, onClick = onClick),
    ) { content(focused) }
}

@Composable
fun NxButton(
    text: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    icon: ImageVector? = null,
    primary: Boolean = false,
    danger: Boolean = false,
    focusKey: String? = null,
    initial: Boolean = false,
    enabled: Boolean = true,
) = FocusCard(
    onClick = { if (enabled) onClick() }, modifier = modifier.graphicsLayer { alpha = if (enabled) 1f else 0.45f }, focusKey = focusKey, initial = initial,
    shape = RoundedCornerShape(24.dp), color = if (primary) Nx.accent else Nx.cardHigh, focusedColor = Color.White, scale = 1.04f,
) { focused ->
    val tint = if (focused || primary) Nx.background else if (danger) Nx.danger else Nx.text
    Row(Modifier.padding(horizontal = 18.dp, vertical = 11.dp), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) {
        if (icon != null) Icon(icon, null, Modifier.size(20.dp), tint = tint)
        Text(text, color = tint, style = MaterialTheme.typography.bodyMedium, maxLines = 1)
    }
}

@Composable
fun Muted(text: String, modifier: Modifier = Modifier, lines: Int = Int.MAX_VALUE) =
    Text(text, modifier, color = Nx.muted, style = MaterialTheme.typography.bodyMedium, maxLines = lines, overflow = TextOverflow.Ellipsis)

@Composable
fun Skeleton(modifier: Modifier) {
    val alpha by rememberInfiniteTransition().animateFloat(0.35f, 0.8f, infiniteRepeatable(tween(900, easing = LinearEasing), RepeatMode.Reverse))
    Box(modifier.clip(RoundedCornerShape(12.dp)).graphicsLayer { this.alpha = alpha }.background(Nx.card))
}

@Composable
fun Picture(url: String?, fallback: String, modifier: Modifier = Modifier, fit: Boolean = false) = Box(modifier, Alignment.Center) {
    Text(fallback, Modifier.padding(8.dp), color = Nx.muted, style = MaterialTheme.typography.labelMedium, textAlign = TextAlign.Center, maxLines = 3, overflow = TextOverflow.Ellipsis)
    if (url != null) AsyncImage(
        url, null, Modifier.fillMaxSize().then(if (fit) Modifier.background(Nx.card).padding(6.dp) else Modifier),
        contentScale = if (fit) ContentScale.Fit else ContentScale.Crop,
    )
}

@Composable
fun ProgressLine(fraction: Float, modifier: Modifier = Modifier) = Box(modifier.fillMaxWidth().height(3.dp).background(Color.White.copy(alpha = 0.22f))) {
    Box(Modifier.fillMaxWidth(fraction.coerceIn(0f, 1f)).fillMaxHeight().background(Nx.accent))
}

@Composable
fun PosterCard(title: Title, focusKey: String, onClick: () -> Unit, modifier: Modifier = Modifier, width: Dp? = 124.dp, rank: Int? = null, initial: Boolean = false, onLongClick: (() -> Unit)? = null, onFocus: () -> Unit = {}) =
    Column(if (width != null) modifier.width(width) else modifier) {
        FocusCard(onClick, Modifier.fillMaxWidth().aspectRatio(2f / 3f), focusKey, initial, onLongClick, onFocus) {
            Picture(title.poster, title.name, Modifier.fillMaxSize())
            if (rank != null) Text("$rank", Modifier.align(Alignment.BottomStart).padding(8.dp), style = MaterialTheme.typography.displaySmall)
        }
        Spacer(Modifier.height(10.dp))
        Text(title.name, style = MaterialTheme.typography.labelMedium, maxLines = 1, overflow = TextOverflow.Ellipsis)
    }

@Composable
fun Field(
    label: String, value: String, onChange: (String) -> Unit, modifier: Modifier = Modifier, secret: Boolean = false,
    hint: String = "", uri: Boolean = false, onDone: (() -> Unit)? = null,
) = OutlinedTextField(
    value, onChange, modifier.fillMaxWidth(), label = { Text(label) }, placeholder = { if (hint.isNotEmpty()) Text(hint, color = Nx.muted) }, singleLine = true,
    visualTransformation = if (secret) PasswordVisualTransformation() else VisualTransformation.None,
    keyboardOptions = KeyboardOptions(
        autoCorrectEnabled = false, keyboardType = if (secret) KeyboardType.Password else if (uri) KeyboardType.Uri else KeyboardType.Text,
        imeAction = if (onDone != null) ImeAction.Search else ImeAction.Next,
    ),
    keyboardActions = KeyboardActions(onSearch = { onDone?.invoke() }),
    shape = RoundedCornerShape(12.dp),
)

@Composable
fun EmptyState(title: String, body: String, action: String? = null, onAction: () -> Unit = {}) =
    Column(Modifier.fillMaxSize().padding(32.dp), Arrangement.Center, Alignment.CenterHorizontally) {
        Text(title, style = MaterialTheme.typography.headlineSmall, textAlign = TextAlign.Center)
        Spacer(Modifier.height(8.dp))
        Text(body, color = Nx.muted, style = MaterialTheme.typography.bodyLarge, textAlign = TextAlign.Center)
        if (action != null) {
            Spacer(Modifier.height(20.dp))
            NxButton(action, onAction, primary = true, focusKey = "empty-action", initial = true)
        }
    }
