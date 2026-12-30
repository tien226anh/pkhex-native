package app.pkhexnative.core

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObjectBuilder
import kotlinx.serialization.json.put

/** An open save. Every change returns a new one. */
@Serializable
data class SaveInfo(
    @SerialName("save") val id: Int,
    /** The suggested file name. */
    val name: String,
    val game: String,
    val generation: Int,
    val trainerName: String,
    val trainerId: Long,
    val playTime: String,
    val boxCount: Int,
    /** The box to show, counted from 0. */
    val currentBox: Int,
    /** The trainers in a file that holds several saves, otherwise empty. */
    val slots: List<String> = emptyList(),
    val currentSlot: Int = 0,
    /** What was wrong with the file when it was opened. Exporting repairs it. */
    val checksumProblems: String? = null,
    val canUndo: Boolean = false,
    val canRedo: Boolean = false,
    /** Whether there are changes that have not been exported. */
    val dirty: Boolean = false,
)

/** Either a save, or a question to answer before the file can be opened. */
@Serializable
class OpenResult(val save: SaveInfo? = null, val question: OpenQuestion? = null)

@Serializable
class OpenQuestion(val text: String, val options: List<OpenOption>)

@Serializable
class OpenOption(val id: String, val label: String)

/** A finished file. Pass it to [markExported] once it is written. */
class ExportedSave(val data: ByteArray, internal val version: Int, val backupName: String)

@Serializable
data class SavePreview(val game: String, val trainerName: String, val playTime: String)

/** A [PkhexException] code: the file was not recognised, but the user may know what it is. */
const val UNRECOGNIZED_SAVE = "unrecognized_save"

/** As the choice in [openSave], asks which game a file is from. */
const val CHOOSE_TYPE = "type"

/**
 * @param choice the id of the chosen [OpenOption], after a question
 * @param unsaved whether the data has changes that were never exported
 */
fun PkhexCore.openSave(data: ByteArray, name: String, choice: String? = null, unsaved: Boolean = false): OpenResult =
    call("save.open", data) {
        put("name", name)
        put("choice", choice)
        put("unsaved", unsaved)
    }

fun PkhexCore.closeSave(save: SaveInfo) {
    call<Done>("save.close") { put(save) }
}

fun PkhexCore.undo(save: SaveInfo): SaveInfo = call("save.undo") { put(save) }

fun PkhexCore.redo(save: SaveInfo): SaveInfo = call("save.redo") { put(save) }

/** Switches between the saves in one file. */
fun PkhexCore.selectSlot(save: SaveInfo, slot: Int): SaveInfo = call("save.slot") {
    put(save)
    put("slot", slot)
}

/**
 * Fails if the finished file cannot be read back. The extension of [name] decides on emulator headers and footers.
 *
 * @param includeEditor for the recovery copy: also puts the Pokémon being edited in its slot
 */
fun PkhexCore.export(save: SaveInfo, name: String, includeEditor: Boolean = false): ExportedSave {
    val reply: ExportReply = call("save.export") {
        put(save)
        put("name", name)
        put("includeEditor", includeEditor)
    }
    return ExportedSave(take(Blob(reply.blob, reply.length)), reply.version, reply.backupName)
}

fun PkhexCore.markExported(save: SaveInfo, exported: ExportedSave): SaveInfo = call("save.exported") {
    put(save)
    put("version", exported.version)
}

/** Whether a file could be a save, judged by its name and size. */
fun PkhexCore.isCandidate(name: String, size: Long): Boolean = call<Candidate>("save.candidate") {
    put("name", name)
    put("size", size)
}.possible

/** Reads the main facts without opening the save. */
fun PkhexCore.preview(data: ByteArray, name: String): SavePreview = call("save.preview", data) { put("name", name) }

internal fun JsonObjectBuilder.put(save: SaveInfo) = put("save", save.id)

@Serializable
private class ExportReply(val blob: Int, val length: Int, val version: Int, val backupName: String)

@Serializable
private class Candidate(val possible: Boolean)
