package app.pkhexnative.core

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.put

/** What boxes look like and what can be done with them in the open game. */
@Serializable
data class BoxLayout(
    val boxes: List<BoxDetail>,
    val canRename: Boolean,
    val maxNameLength: Int,
    /** Empty if boxes have no wallpaper. */
    val wallpapers: List<FormOption>,
    /** How many boxes the player can use, in games that unlock them one by one. */
    val unlocked: Int? = null,
    val tools: List<BoxToolGroup>,
)

/** @property count how many Pokémon are in it */
@Serializable
data class BoxDetail(val name: String, val wallpaper: Int? = null, val count: Int = 0)

@Serializable
data class BoxToolGroup(val id: String, val title: String, val tools: List<BoxTool>) {
    companion object {
        const val SORT = "sort"
        const val DELETE = "delete"
    }
}

@Serializable
data class BoxTool(val id: String, val label: String)

/**
 * @property count how many Pokémon it was about. If 0, nothing happened
 * @property skipped how many could not be changed
 */
@Serializable
class BoxToolResult(val save: SaveInfo, val count: Int, val skipped: Int)

fun PkhexCore.boxLayout(save: SaveInfo): BoxLayout = call("boxes.layout") { put(save) }

/** Changes what is not null. */
fun PkhexCore.setBox(save: SaveInfo, box: Int, name: String? = null, wallpaper: Int? = null, unlocked: Int? = null): SaveInfo =
    call("boxes.set") {
        put(save)
        put("box", box)
        put("name", name)
        put("wallpaper", wallpaper)
        put("unlocked", unlocked)
    }

/** Moves a whole box to another position. The boxes in between move by one. */
fun PkhexCore.moveBox(save: SaveInfo, box: Int, to: Int): SaveInfo = call("boxes.move") {
    put(save)
    put("box", box)
    put("to", to)
}

/**
 * @param box null for all boxes
 * @param reverse sorts the other way round
 */
fun PkhexCore.runBoxTool(save: SaveInfo, tool: String, box: Int?, reverse: Boolean): BoxToolResult = call("boxes.run") {
    put(save)
    put("tool", tool)
    put("box", box)
    put("reverse", reverse)
}
