package app.pkhexnative.ui

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.vector.addPathNodes
import androidx.compose.ui.unit.dp

/** The icons of the app: lines on a 24 by 24 grid. */
object Icons {
    val Boxes = icon("M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z")
    val Bag = icon("M5 8h14l1 13H4zM9 8V6a3 3 0 0 1 6 0v2")
    val Undo = icon("M9 7H15a5 5 0 0 1 0 10H8M9 7l3-3M9 7l3 3")
    val Redo = icon("M15 7H9a5 5 0 0 0 0 10h7M15 7l-3-3M15 7l-3 3")
    val Previous = icon("M15 5l-7 7 7 7")
    val Next = icon("M9 5l7 7-7 7")
    val Down = icon("M6 9l6 6 6-6")
    val Up = icon("M6 15l6-6 6 6")
    val More = icon("M12 5v.01M12 12v.01M12 19v.01", width = 3f)
    val Close = icon("M6 6l12 12M18 6L6 18")
    val Check = icon("M5 12l5 5 9-10", width = 2.6f)
    val Plus = icon("M12 5v14M5 12h14")
    val Minus = icon("M5 12h14")
    val Search = icon("M17 11A6 6 0 1 1 5 11A6 6 0 1 1 17 11zM15.5 15.5l5 5")
    val Sort = icon("M4 6h13M4 12h9M4 18h5M18 11v8M15 16l3 3 3-3")
    val Edit = icon("M4 20l1-4L16 5l3 3L8 19z")
    val Move = icon("M12 3v18M3 12h18M9 6l3-3 3 3M9 18l3 3 3-3M6 9l-3 3 3 3M18 9l3 3-3 3")
    val Copy = icon("M8 8h12v12H8zM4 16V4h12")
    val Delete = icon("M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13")
    val Export = icon("M12 15V3M8 7l4-4 4 4M5 13v7h14v-7")
    val Import = icon("M12 3v12M8 11l4 4 4-4M5 13v7h14v-7")
    val Paste = icon("M8 5H5v16h14V5h-3M8 3h8v4H8zM8 12h8M8 16h5")
    val Symbols = icon("M12 3.500l2.600 5.600 6 .7-4.500 4.100 1.200 6L12 17l-5.300 2.900 1.200-6L3.400 9.800l6-.7z")
    val Folder = icon("M3 6h7l2 3h9v11H3z")
    val File = icon("M6 3h8l4 4v14H6zM14 3v4h4")
    val Warning = icon("M12 4l9.5 16h-19zM12 10v4.5M12 17.3v.01", width = 2f)

    private val named = mapOf(
        "bag" to Bag,
        "berry" to icon("M12 8c5-2 8 1 8 5s-4 8-8 8-8-4-8-8 3-7 8-5zM12 8c0-3 1-5 4-5"),
        "bolt" to icon("M13 3L5 14h6l-1 7 9-12h-6z"),
        "book" to icon("M5 3h14v18H5zM5 10h14M9 6.5h.01M12 14v4"),
        "boxes" to Boxes,
        "card" to icon("M3 6h18v13H3zM3 10h18M7 15h4"),
        "clock" to icon("M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12zM12 7v5l4 2"),
        "cloud" to icon("M7 18a4 4 0 0 1 0-8a5.5 5.5 0 0 1 10.5 1a3.6 3.6 0 0 1 0 7z"),
        "code" to icon("M8 7l-5 5 5 5M16 7l5 5-5 5"),
        "download" to Import,
        "egg" to icon("M12 3c4 0 7 7 7 11a7 7 0 0 1-14 0c0-4 3-11 7-11z"),
        "flag" to icon("M5 21V4h13l-3 4 3 4H5"),
        "gem" to icon("M7 4h10l4 6-9 11L3 10zM3 10h18M9 10l3 11 3-11"),
        "gift" to icon("M4 9h16v4H4zM6 13v8h12v-8M12 9v12M12 9C8 9 7 4 10 4c2 0 2 5 2 5s0-5 2-5c3 0 2 5-2 5"),
        "globe" to icon("M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12zM3 12h18M12 3c5 5 5 13 0 18M12 3c-5 5-5 13 0 18"),
        "home" to icon("M4 11l8-7 8 7M6 9.500v11h12v-11M10 20v-6h4v6"),
        "language" to icon("M4 6h9M8.500 4v2M6 6c1 4 4 6 6 7M11 6c-1 4-4 6-7 7M12 21l4-10 4 10M13.500 18h5"),
        "mail" to icon("M3 6h18v12H3zM3 7l9 7 9-7"),
        "map" to icon("M3 6l6-2 6 2 6-2v14l-6 2-6-2-6 2zM9 4v14M15 6v14"),
        "more" to icon("M4 7h10M18 7h2M4 17h2M10 17h10M18 7A2 2 0 1 1 14 7A2 2 0 1 1 18 7zM10 17A2 2 0 1 1 6 17A2 2 0 1 1 10 17z"),
        "paw" to icon(
            "M12 12c3 0 5 3 5 5.500S14.500 20 12 20s-5 0-5-2.500S9 12 12 12zM6 11v.01M10 7v.01M14 7v.01M18 11v.01",
            width = 2.2f
        ),
        "person" to icon("M16 8A4 4 0 1 1 8 8A4 4 0 1 1 16 8zM4 21c1-5 4-7 8-7s7 2 8 7"),
        "picture" to icon("M3 5h18v14H3zM3 16l5-5 5 5 3-3 5 5M15.500 9v.01"),
        "ribbon" to icon("M17 9A5 5 0 1 1 7 9A5 5 0 1 1 17 9zM9 13l-2 8 5-3 5 3-2-8"),
        "shirt" to icon("M8 4l-5 3 2 5 2-1v9h10v-9l2 1 2-5-5-3c-1 3-7 3-8 0z"),
        "sound" to icon("M4 10v4h4l5 4V6l-5 4zM16 9c1.500 2 1.500 4 0 6M18.500 6.500c3 3.500 3 7.500 0 11"),
        "tree" to icon("M12 3c5 0 7 4 6 7 2 3 0 6-3 6H9c-3 0-5-3-3-6-1-3 1-7 6-7zM12 10v11"),
        "trophy" to icon("M7 4h10v5a5 5 0 0 1-10 0zM7 5H4c0 4 1 5 4 5M17 5h3c0 4-1 5-4 5M12 14v4M8 21h8M12 18v3"),
    )

    /** An icon that PkhexBridge asked for. */
    fun named(name: String): ImageVector? = named[name]

    private fun icon(path: String, width: Float = 1.8f) = ImageVector.Builder(path, 24.dp, 24.dp, 24f, 24f).addPath(
        addPathNodes(path),
        stroke = SolidColor(Color.Black),
        strokeLineWidth = width,
        strokeLineCap = StrokeCap.Round,
        strokeLineJoin = StrokeJoin.Round,
    ).build()
}
