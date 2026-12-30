package app.pkhexnative.features.exchange

import androidx.compose.ui.graphics.ImageBitmap
import app.pkhexnative.core.GreyPicture
import app.pkhexnative.core.PkhexException
import org.jetbrains.compose.resources.decodeToImageBitmap

/** Whether a file is a picture, by its first bytes: PNG, JPEG, WebP, GIF or BMP. */
internal fun isPicture(data: ByteArray): Boolean {
    fun has(vararg bytes: Int, at: Int = 0) = data.size > at + bytes.size && bytes.indices.all { data[at + it] == bytes[it].toByte() }
    return has(0x89, 'P'.code, 'N'.code, 'G'.code) || has(0xFF, 0xD8, 0xFF) || has('G'.code, 'I'.code, 'F'.code, '8'.code) ||
        (has('R'.code, 'I'.code, 'F'.code, 'F'.code) && has('W'.code, 'E'.code, 'B'.code, 'P'.code, at = 8)) || has('B'.code, 'M'.code)
}

/** Reads a picture in shades of grey. Photos are made smaller, which is still sharp enough for a QR code. */
internal fun readPicture(data: ByteArray): GreyPicture {
    val picture = try {
        data.decodeToImageBitmap()
    } catch (e: Exception) {
        throw PkhexException("bad_picture", "This picture could not be read. ${e.message.orEmpty()}")
    }
    return picture.toGrey()
}

internal fun ImageBitmap.toGrey(): GreyPicture {
    val step = maxOf(1, (maxOf(width, height) + MAX_SIDE - 1) / MAX_SIDE)
    val (newWidth, newHeight) = width / step to height / step
    val grey = ByteArray(newWidth * newHeight)
    val rows = IntArray(width * step)
    for (y in 0 until newHeight) {
        readPixels(rows, startY = y * step, height = step)
        for (x in 0 until newWidth) {
            var sum = 0
            for (dy in 0 until step) {
                for (dx in 0 until step) sum += brightness(rows[dy * width + x * step + dx])
            }
            grey[y * newWidth + x] = (sum / (step * step)).toByte()
        }
    }
    return GreyPicture(newWidth, newHeight, grey)
}

/** From 0 to 255, on a white background. */
private fun brightness(argb: Int): Int {
    val alpha = argb ushr 24
    val grey = ((argb shr 16 and 0xFF) * 77 + (argb shr 8 and 0xFF) * 150 + (argb and 0xFF) * 29) shr 8
    return (grey * alpha + 255 * (255 - alpha)) / 255
}

private const val MAX_SIDE = 2000
