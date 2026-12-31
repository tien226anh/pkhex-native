package app.pkhexnative.features.forms

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import app.pkhexnative.AppState
import app.pkhexnative.Platform
import app.pkhexnative.Prompt
import app.pkhexnative.core.FormAction
import app.pkhexnative.core.FormPage
import app.pkhexnative.core.PageView
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.SaveEditorChanged
import app.pkhexnative.core.SaveEditorList
import app.pkhexnative.core.SaveEditorPage
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.core.closeSaveEditor
import app.pkhexnative.core.exportFromEditor
import app.pkhexnative.core.importIntoEditor
import app.pkhexnative.core.openSaveEditor
import app.pkhexnative.core.runSaveAction
import app.pkhexnative.core.saveEditorPage
import app.pkhexnative.core.setSaveField
import app.pkhexnative.features.exchange.readColorPicture
import app.pkhexnative.features.exchange.readPicture
import app.pkhexnative.ui.FormState
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.name
import io.github.vinceglb.filekit.readBytes
import io.github.vinceglb.filekit.size
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.JsonElement

/** The editor for a part of the save, such as the bag. Every change is stored at once. */
class SaveEditorState internal constructor(
    app: AppState,
    core: PkhexCore,
    private val platform: Platform,
    worker: CoroutineDispatcher,
) : FormEditing(app, core, worker) {
    /** The editors for the open save. */
    var available by mutableStateOf(SaveEditorList())
        private set

    var current by mutableStateOf<SaveEditorPage?>(null)
        private set

    /** The tab that is shown, or that led to the page that is shown. */
    var tab by mutableStateOf("")
        private set

    /** What the user searches for on the current page. */
    var search by mutableStateOf("")
        private set

    /** The search and length of each page, for when the user comes back to it. */
    private val views = mutableStateMapOf<String, PageView>()

    val page: FormPage? get() = current?.page

    val form: FormState = PageForm { page }

    // Opening and closing

    internal suspend fun openNow(save: SaveInfo, editor: String) {
        val opened = withContext(worker) { core.openSaveEditor(save, editor) }
        clear()
        show(opened)
    }

    internal suspend fun closeNow() {
        val save = app.save ?: return
        if (current == null) return
        withContext(worker) { core.closeSaveEditor(save) }
        clear()
    }

    /** Shows what is in the save now, for when it changed in another way. */
    internal suspend fun reload(save: SaveInfo) {
        val shown = page ?: return
        val now = withContext(worker) { core.saveEditorPage(save, view(shown.id)) }
        forget()
        show(now)
    }

    /** For when another save is open. */
    internal fun reset(available: SaveEditorList) {
        this.available = available
        clear()
        lists.clear()
    }

    private fun clear() {
        current = null
        views.clear()
        search = ""
        forget()
    }

    // Pages

    override fun showPage(id: String) = app.run {
        leave()
        val save = app.save ?: return@run
        if (current != null) show(withContext(worker) { core.saveEditorPage(save, view(id)) })
    }

    /** Goes to the page that led to the current one. Returns false if there is none. */
    fun back(): Boolean {
        showPage(page?.parent ?: return false)
        return true
    }

    /** Changes the text to search for. Call [applySearch] when the user stops typing. */
    fun typeSearch(text: String) {
        search = text
    }

    fun applySearch() {
        val shown = page ?: return
        if (view(shown.id).search == search) return
        views[shown.id] = PageView(shown.id, search)
        showPage(shown.id)
    }

    fun showMore() {
        val shown = page ?: return
        val view = view(shown.id)
        views[shown.id] = view.copy(limit = view.limit + PageView.STEP)
        showPage(shown.id)
    }

    /** How many entries of a long list are shown. */
    val limit get() = view(page?.id.orEmpty()).limit

    private fun view(page: String) = views[page] ?: PageView(page)

    private fun show(changed: SaveEditorPage) {
        val shown = changed.page.id
        if (current?.page?.id != shown) search = view(shown).search
        if (changed.pages.any { it.id == shown }) tab = shown
        current = changed
    }

    // Editing

    override suspend fun store(save: SaveInfo, page: String, field: String, value: JsonElement) =
        change { core.setSaveField(save, view(page), field, value) }

    override suspend fun act(save: SaveInfo, page: String, action: FormAction) =
        change { core.runSaveAction(save, view(page), action.id) }

    private suspend fun change(change: suspend () -> SaveEditorChanged) {
        val changed = withContext(worker) { change() }
        forgetProblems()
        show(changed.form)
        app.show(changed.save)
        changed.form.message?.let { app.ask(Prompt(changed.form.title, it)) }
    }

    // Files

    fun import(action: FormAction, file: PlatformFile) = app.run {
        leave()
        val save = app.save ?: return@run
        val view = view(page?.id ?: return@run)
        if (file.size() > MAX_BYTES) throw PkhexException("too_large", "${file.name} is too large.")
        val data = file.readBytes()
        change {
            when (action.file) {
                FormAction.PICTURE -> core.importIntoEditor(save, view, action.id, readPicture(data))
                FormAction.COLOR_PICTURE -> core.importIntoEditor(save, view, action.id, readColorPicture(data))
                else -> core.importIntoEditor(save, view, action.id, file.name, data)
            }
        }
    }

    /** Prepares a file, then asks where to put it. */
    fun export(action: FormAction, choosePlace: (name: String) -> Unit) = app.run {
        leave()
        val save = app.save ?: return@run
        val view = view(page?.id ?: return@run)
        app.exchange.offer(withContext(worker) { core.exportFromEditor(save, view, action.id) }, choosePlace)
    }

    fun play(action: FormAction) = app.run {
        val save = app.save ?: return@run
        val view = view(page?.id ?: return@run)
        platform.player?.play(withContext(worker) { core.exportFromEditor(save, view, action.id) }.data)
    }

    private companion object {
        /** Some files to compare with are whole saves. */
        const val MAX_BYTES = 128L * 1024 * 1024
    }
}
