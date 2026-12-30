package app.pkhexnative.ui

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.vector.PathBuilder
import androidx.compose.ui.graphics.vector.path
import androidx.compose.ui.unit.dp

/** The few icons the app needs, drawn on a 24 by 24 grid. */
object Icons {
    val Boxes = icon("Boxes") {
        for (y in listOf(4f, 13f)) for (x in listOf(4f, 13f)) rectangle(x, y, 7f, 7f)
    }

    val Save = icon("Save") {
        rectangle(5f, 3f, 14f, 3f)
        rectangle(5f, 9f, 14f, 3f)
        rectangle(5f, 15f, 9f, 3f)
    }

    val Previous = icon("Previous") { chevron(tip = 8f, end = 15f) }

    val Next = icon("Next") { chevron(tip = 16f, end = 9f) }

    val Undo = icon("Undo") { turningArrow(mirrored = false) }

    val Redo = icon("Redo") { turningArrow(mirrored = true) }

    val More = icon("More") { for (y in listOf(4.5f, 10.5f, 16.5f)) rectangle(10.5f, y, 3f, 3f) }

    /** A triangle with an exclamation mark cut out. */
    val Warning = icon("Warning") {
        moveTo(12f, 2f)
        lineTo(23f, 21.5f)
        lineTo(1f, 21.5f)
        close()
        // Drawn the other way round, so these are holes.
        for ((top, bottom) in listOf(9f to 15f, 16.5f to 19f)) {
            moveTo(10.8f, top)
            lineTo(10.8f, bottom)
            lineTo(13.2f, bottom)
            lineTo(13.2f, top)
            close()
        }
    }

    /** An arrow head pointing left, and a line that turns back below it. */
    private fun PathBuilder.turningArrow(mirrored: Boolean) {
        fun x(value: Float) = if (mirrored) 24f - value else value
        moveTo(x(3f), 9f)
        lineTo(x(9f), 3.5f)
        lineTo(x(9f), 8f)
        lineTo(x(14f), 8f)
        curveTo(x(18f), 8f, x(21f), 10.5f, x(21f), 14f)
        curveTo(x(21f), 17.5f, x(18f), 20f, x(14f), 20f)
        lineTo(x(8f), 20f)
        lineTo(x(8f), 18f)
        lineTo(x(14f), 18f)
        curveTo(x(17f), 18f, x(19f), 16.3f, x(19f), 14f)
        curveTo(x(19f), 11.7f, x(17f), 10f, x(14f), 10f)
        lineTo(x(9f), 10f)
        lineTo(x(9f), 14.5f)
        close()
    }

    private fun icon(name: String, shape: PathBuilder.() -> Unit) =
        ImageVector.Builder(name, 24.dp, 24.dp, 24f, 24f).path(fill = SolidColor(Color.Black), pathBuilder = shape).build()

    private fun PathBuilder.rectangle(x: Float, y: Float, width: Float, height: Float) {
        moveTo(x, y)
        horizontalLineToRelative(width)
        verticalLineToRelative(height)
        horizontalLineToRelative(-width)
        close()
    }

    private fun PathBuilder.chevron(tip: Float, end: Float) {
        val thickness = if (end > tip) 1.5f else -1.5f
        moveTo(end, 5f)
        lineTo(tip, 12f)
        lineTo(end, 19f)
        lineTo(end + thickness, 17.6f)
        lineTo(tip + thickness * 1.9f, 12f)
        lineTo(end + thickness, 6.4f)
        close()
    }
}
