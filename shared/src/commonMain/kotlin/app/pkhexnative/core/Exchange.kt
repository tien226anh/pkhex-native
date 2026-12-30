package app.pkhexnative.core

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.put

/**
 * What the user is about to import. It is not in the save yet.
 *
 * @property boxes set if this is the content of 1 box or of all boxes, which can also be put back as it was
 */
@Serializable
data class ImportList(val items: List<ImportItem>, val boxes: Int? = null) {
    val usable get() = items.count { it.pokemon != null }
}

@Serializable
data class ImportItem(
    /** The file or text it came from. */
    val source: String,
    /** Null if it cannot be used. Then [problem] says why. */
    val pokemon: PokemonInfo? = null,
    val problem: String? = null,
    /** What was changed to make it fit. */
    val notes: List<String> = emptyList(),
)

enum class ImportMode(internal val id: String) {
    /** Only use empty slots. */
    Empty("empty"),

    /** Delete everything from the box on first. */
    Clear("clear"),

    /** Put the content of boxes back as it was, gaps included. */
    Exact("exact"),
}

/** @property skipped how many did not fit */
@Serializable
class StoredImport(val save: SaveInfo, val count: Int, val skipped: Int)

/** @property notes what could not be used */
@Serializable
class AppliedSet(val pokemon: PokemonState, val notes: List<String>)

/** @property count how many Pokémon it holds */
class ExportedFile(val name: String, val data: ByteArray, val count: Int)

/** @property picture a PNG file */
class ExportedQr(val name: String, val picture: ByteArray, val lines: List<String>)

@Serializable
class ExportedText(val text: String, val count: Int)

/** How the folders and files of exported boxes are named. */
enum class FolderNames(val label: String, internal val id: String?) {
    None("No folders", null),
    Name("Box name", "BoxName"),
    Number("Box number", "Index"),
    Both("Number and name", "IndexBoxName"),
}

enum class FileNumbers(val label: String, internal val id: String?) {
    None("No number", null),
    Slot("Slot", "InBox"),
    BoxAndSlot("Box and slot", "InBoxAndSlot"),
    Total("Counted through", "InAll"),
}

/** Adds the Pokémon in a file: a Pokémon, Mystery Gift, battle video, team, box data, or an archive of these. */
fun PkhexCore.importFile(save: SaveInfo, name: String, data: ByteArray): ImportList = call("import.file", data) {
    put(save)
    put("name", name)
}

/** Adds the Showdown sets in a text. */
fun PkhexCore.importText(save: SaveInfo, text: String): ImportList = call("import.text") {
    put(save)
    put("text", text)
}

/** Adds the Pokémon in a picture of a QR code. */
fun PkhexCore.importPicture(save: SaveInfo, name: String, picture: GreyPicture): ImportList = call("import.picture", picture.pixels) {
    put(save)
    put("name", name)
    put("width", picture.width)
    put("height", picture.height)
}

/** One byte of brightness for each pixel. */
class GreyPicture(override val width: Int, override val height: Int, override val pixels: ByteArray) : PixelPicture

/** Four bytes for each pixel: blue, green, red and opacity. */
class ColorPicture(override val width: Int, override val height: Int, override val pixels: ByteArray) : PixelPicture

sealed interface PixelPicture {
    val width: Int
    val height: Int
    val pixels: ByteArray
}

fun PkhexCore.clearImport(save: SaveInfo) {
    call<Done>("import.clear") { put(save) }
}

/** Puts what was added in the boxes, starting at [box]. This is one undo step. */
fun PkhexCore.storeImport(save: SaveInfo, mode: ImportMode, box: Int): StoredImport = call("import.store") {
    put(save)
    put("mode", mode.id)
    put("box", box)
}

/** Opens one of the added Pokémon in the editor. If [at] is null, it is meant for the first empty slot. */
fun PkhexCore.editImport(save: SaveInfo, item: Int, at: SlotRef?): PokemonState = call("import.edit") {
    put(save)
    put("item", item)
    if (at != null) put("at", at)
}

/** Where to download a team from, or null if [text] is not a link to one. Nothing is downloaded here. */
fun PkhexCore.teamLink(text: String): String? = call<TeamLink>("import.link") { put("text", text) }.url

/** The sets in what a team link returned. */
fun PkhexCore.teamText(reply: String): String = call<TeamText>("import.reply") { put("text", reply) }.text

/** Changes the Pokémon in the editor to what a Showdown set says. */
fun PkhexCore.applySet(save: SaveInfo, page: String, text: String): AppliedSet = call("pokemon.import") {
    put(save)
    put("page", page)
    put("text", text)
}

/** @param at null for the Pokémon in the editor */
fun PkhexCore.exportPokemon(save: SaveInfo, at: SlotRef?): ExportedFile = file("export.pokemon", save, at)

/** @param at null for the Pokémon in the editor */
fun PkhexCore.exportShowdown(save: SaveInfo, at: SlotRef?): ExportedText = call("export.showdown") {
    put(save)
    if (at != null) put("at", at)
}

/** @param at null for the Pokémon in the editor */
fun PkhexCore.exportQr(save: SaveInfo, at: SlotRef?): ExportedQr {
    val reply: FileReply = call("export.qr") {
        put(save)
        if (at != null) put("at", at)
    }
    return ExportedQr(reply.name, take(Blob(reply.blob, reply.length)), reply.lines)
}

/** All Showdown sets of a box, or of all boxes if [box] is null. */
fun PkhexCore.exportBoxText(save: SaveInfo, box: Int?): ExportedText = call("export.text") {
    put(save)
    put("what", if (box == null) "boxes" else "box")
    if (box != null) put("box", box)
}

fun PkhexCore.exportPartyText(save: SaveInfo): ExportedText = call("export.text") {
    put(save)
    put("what", "party")
}

/** The raw slots of a box, or of all boxes if [box] is null. */
fun PkhexCore.exportBoxData(save: SaveInfo, box: Int?): ExportedFile = file(call("export.boxData") {
    put(save)
    put("box", box)
})

/** A zip archive with a file for each Pokémon of a box, or of all boxes if [box] is null. */
fun PkhexCore.exportBoxes(save: SaveInfo, box: Int?, folders: FolderNames, numbers: FileNumbers): ExportedFile = file(call("export.boxes") {
    put(save)
    put("box", box)
    put("folders", folders.id)
    put("numbers", numbers.id)
})

private fun PkhexCore.file(method: String, save: SaveInfo, at: SlotRef?) = file(call(method) {
    put(save)
    if (at != null) put("at", at)
})

internal fun PkhexCore.file(reply: FileReply) = ExportedFile(reply.name, take(Blob(reply.blob, reply.length)), reply.count)

@Serializable
internal class FileReply(val blob: Int, val length: Int, val name: String, val count: Int = 1, val lines: List<String> = emptyList())

@Serializable
private class TeamLink(val url: String? = null)

@Serializable
private class TeamText(val text: String)
