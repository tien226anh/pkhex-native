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
