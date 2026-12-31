package app.pkhexnative.ui

import androidx.compose.foundation.Image
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.FilterQuality
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.decodeToImageBitmap
import androidx.compose.ui.graphics.painter.BitmapPainter
import androidx.compose.ui.graphics.painter.Painter
import androidx.compose.ui.graphics.toPixelMap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.IntRect
import androidx.compose.ui.unit.IntSize
import app.pkhexnative.resources.Res
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import org.jetbrains.compose.resources.MissingResourceException

/** The kinds of pictures that `mise run sprites` downloads. */
enum class SpriteKind(internal val folder: String) { Pokemon("pokemon"), Item("item"), Ball("ball"), Type("type") }

/**
 * Draws a picture of the games. It has no description, because the text next to it says the same.
 *
 * @param missing drawn instead if the app was built without pictures or there is none for [name]
 */
@Composable
fun Sprite(kind: SpriteKind, name: String, modifier: Modifier = Modifier, missing: @Composable () -> Unit = {}) {
    val sprite by produceState(Sprites.loaded(kind, name), kind, name) { value = Sprites.load(kind, name) }
    when (val found = sprite) {
        null -> {} // still loading
        Sprites.Missing -> missing()
        is Sprites.Found -> Image(
            found.painter, contentDescription = null, modifier, contentScale = ContentScale.Fit,
        )
    }
}

internal object Sprites {
    sealed interface Result
    data object Missing : Result
    class Found(val painter: Painter) : Result

    private const val MAX_LOADED = 1000
    private val lock = Mutex()
    private var loaded = mapOf<String, Result>()

    fun loaded(kind: SpriteKind, name: String): Result? = loaded["${kind.folder}/$name"]

    suspend fun load(kind: SpriteKind, name: String): Result {
        loaded(kind, name)?.let { return it }
        val result = withContext(Dispatchers.Default) {
            val names = if (kind == SpriteKind.Pokemon) fallbacks(name) else listOf(name)
            val image = names.firstNotNullOfOrNull { read("${kind.folder}/$it") }
            if (image == null) Missing else Found(paint(image, trim = kind == SpriteKind.Pokemon))
        }
        lock.withLock {
            loaded = (if (loaded.size < MAX_LOADED) loaded else emptyMap()) + ("${kind.folder}/$name" to result)
        }
        return result
    }

    private suspend fun read(path: String): ImageBitmap? = try {
        Res.readBytes("files/sprites/$path.png").decodeToImageBitmap()
    } catch (_: MissingResourceException) {
        null
    }

    private fun paint(image: ImageBitmap, trim: Boolean): Painter {
        val part = if (trim) content(image) else IntRect(0, 0, image.width, image.height)
        return BitmapPainter(image, part.topLeft, part.size, FilterQuality.High)
    }

    /**
     * The part of a picture that is not transparent, because most Pokémon fill only a small part of theirs.
     * Small ones keep some space around them, so that they still look smaller than others.
     */
    private fun content(image: ImageBitmap): IntRect {
        val pixels = image.toPixelMap()
        val columns = (0..<image.width).filter { x -> (0..<image.height).any { y -> pixels[x, y].alpha > 0f } }
        val rows = (0..<image.height).filter { y -> (0..<image.width).any { x -> pixels[x, y].alpha > 0f } }
        if (columns.isEmpty()) return IntRect(0, 0, image.width, image.height)
        val width = (columns.last() - columns.first() + 1).coerceAtLeast(MIN_WIDTH).coerceAtMost(image.width)
        val height = (rows.last() - rows.first() + 1).coerceAtLeast(MIN_HEIGHT).coerceAtMost(image.height)
        val left = ((columns.first() + columns.last() + 1 - width) / 2).coerceIn(0, image.width - width)
        val top = (rows.last() + 1 - height).coerceIn(0, image.height - height) // standing on the ground
        return IntRect(IntOffset(left, top), IntSize(width, height))
    }

    private const val MIN_WIDTH = 36
    private const val MIN_HEIGHT = 30

    /** Some forms and shiny Pokémon have no picture of their own, so another one of the species has to do. */
    internal fun fallbacks(name: String): List<String> {
        val species = name.takeWhile(Char::isDigit)
        return listOf(
            name,
            name.removeSuffix("s"),
            if (name.endsWith("s")) "${species}s" else species,
            species
        ).distinct()
    }
}
