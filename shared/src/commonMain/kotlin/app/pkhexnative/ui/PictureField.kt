package app.pkhexnative.ui

import androidx.compose.foundation.Image
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.widthIn
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.FilterQuality
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.FormField
import kotlin.io.encoding.Base64
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.contentOrNull
import org.jetbrains.compose.resources.decodeToImageBitmap

/** A picture that PKHeX.Core drew, for example a map. Tapping it can change what is on it. */
@Composable
internal fun PictureField(field: FormField, state: FormState, modifier: Modifier) =
    Column(modifier, Arrangement.spacedBy(4.dp)) {
        val value = field.value?.contentOrNull.orEmpty()
        val picture = remember(value) { decode(value) }
        Text(field.label, color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.bodySmall)
        if (picture == null) {
            Text("This picture cannot be shown.")
        } else {
            val tap by rememberUpdatedState { pixel: Int -> state.set(field, JsonPrimitive(pixel)) }
            val [width, height] = picture.width to picture.height
            val tapping = if (field.disabled) Modifier else Modifier.pointerInput(width, height) {
                detectTapGestures { at ->
                    val x = (at.x * width / size.width).toInt().coerceIn(0, width - 1)
                    val y = (at.y * height / size.height).toInt().coerceIn(0, height - 1)
                    tap(y * width + x)
                }
            }
            Image(
                picture,
                contentDescription = field.label,
                Modifier.widthIn(max = 512.dp).fillMaxWidth().aspectRatio(width.toFloat() / height)
                    .clip(MaterialTheme.shapes.extraSmall).then(tapping),
                contentScale = ContentScale.FillBounds,
                filterQuality = FilterQuality.None, // for sharp dots
            )
        }
        if (field.display != null) Text(
            field.display,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            style = MaterialTheme.typography.bodySmall
        )
    }

private fun decode(base64: String): ImageBitmap? = try {
    Base64.decode(base64).decodeToImageBitmap()
} catch (_: Exception) {
    null
}
