package app.pkhexnative.core

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObjectBuilder
import kotlinx.serialization.json.put

/** @property later what PKHeX also has for this save, but this app does not yet */
@Serializable
data class SaveEditorList(val editors: List<SaveEditorInfo> = emptyList(), val later: List<String> = emptyList())

@Serializable
data class SaveEditorInfo(
    val id: String,
    val title: String,
    /** What it belongs to, for the user. Editors of a group follow each other. */
    val group: String,
    /** What can be changed with it, in a few words. */
    val about: String,
    /** The name of an icon. */
    val icon: String,
)

/** The open save editor. Its changes reach the save at once. */
@Serializable
data class SaveEditorPage(
    val editor: String,
    val title: String,
    /** The pages to show as tabs. */
    val pages: List<PageInfo>,
    /** The page that was asked for, or the first one if that is gone. */
    val page: FormPage,
    /** What to tell the user about the last change. */
    val message: String? = null,
)

/** The save and the editor after a change. */
@Serializable
class SaveEditorChanged(val save: SaveInfo, val form: SaveEditorPage)

/** Which page of an editor to return, and which part of it. */
data class PageView(val page: String, val search: String = "", val limit: Int = STEP) {
    companion object {
        /** How many entries of a long list to show at first, and to add each time. */
        const val STEP = 100
    }
}

/** The editors for parts of a save. */
fun PkhexCore.saveEditors(save: SaveInfo): SaveEditorList = call("save.editors") { put(save) }

/** Opens an editor and closes the one that was open. */
fun PkhexCore.openSaveEditor(save: SaveInfo, editor: String): SaveEditorPage = call("form.open") {
    put(save)
    put("editor", editor)
}

fun PkhexCore.saveEditorPage(save: SaveInfo, view: PageView): SaveEditorPage = call("form.page") {
    put(save)
    put(view)
}

/** Changes one field. If this fails, everything stays as it was. */
fun PkhexCore.setSaveField(save: SaveInfo, view: PageView, field: String, value: JsonElement): SaveEditorChanged = call("form.set") {
    put(save)
    put(view)
    put("field", field)
    put("value", value)
}

fun PkhexCore.runSaveAction(save: SaveInfo, view: PageView, action: String): SaveEditorChanged = call("form.action") {
    put(save)
    put(view)
    put("action", action)
}

fun PkhexCore.importIntoEditor(save: SaveInfo, view: PageView, action: String, name: String, data: ByteArray): SaveEditorChanged =
    call("form.import", data) {
        put(save)
        put(view)
        put("action", action)
        put("name", name)
    }

fun PkhexCore.importIntoEditor(save: SaveInfo, view: PageView, action: String, picture: PixelPicture): SaveEditorChanged =
    call("form.import", picture.pixels) {
        put(save)
        put(view)
        put("action", action)
        put("width", picture.width)
        put("height", picture.height)
    }

fun PkhexCore.exportFromEditor(save: SaveInfo, view: PageView, action: String): ExportedFile = file(call("form.export") {
    put(save)
    put(view)
    put("action", action)
})

fun PkhexCore.closeSaveEditor(save: SaveInfo) {
    call<Done>("form.close") { put(save) }
}

private fun JsonObjectBuilder.put(view: PageView) {
    put("page", view.page)
    put("search", view.search)
    put("limit", view.limit)
}
