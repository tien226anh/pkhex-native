package app.pkhexnative.features.forms

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import app.pkhexnative.AppState
import app.pkhexnative.Platform
import app.pkhexnative.Prompt
import app.pkhexnative.core.FormAction
import app.pkhexnative.core.FormField
import app.pkhexnative.core.PageView
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.SaveEditorList
import app.pkhexnative.core.SaveEditorPage
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.core.cancelSaveEditor
import app.pkhexnative.core.commitSaveEditor
import app.pkhexnative.core.exportFromEditor
import app.pkhexnative.core.importIntoEditor
import app.pkhexnative.core.openSaveEditor
import app.pkhexnative.core.runSaveAction
import app.pkhexnative.core.saveEditorPage
import app.pkhexnative.core.setSaveField
import app.pkhexnative.features.exchange.readColorPicture
import app.pkhexnative.features.exchange.readPicture
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.name
import io.github.vinceglb.filekit.readBytes
import io.github.vinceglb.filekit.size
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.JsonElement

/**
 * The editor for a part of the save, such as the bag. It covers the rest of the app while it is open, because its
 * changes reach the save all at once.
 */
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

    override val page get() = current?.page

    val hasChanges get() = current?.dirty == true || isTyping

    // Opening and closing

    fun open(editor: String) = app.run {
        val save = app.save ?: return@run
        app.editor.applyTyped()
        val opened = withContext(worker) { core.openSaveEditor(save, editor) }
        clear()
        show(opened)
    }

    /** Puts the changes in the save. */
    fun commit() = app.run {
        applyTyped()
        val save = app.save ?: return@run
        val changed = withContext(worker) { core.commitSaveEditor(save) }
        clear()
        app.show(changed)
        app.editor.refresh(changed)
    }

    fun close() = app.run {
        val title = current?.title ?: return@run
        if (hasChanges) app.ask(
            Prompt(
                "Discard your changes?",
                "The changes in $title are not in the save yet.",
                "Discard",
                onAccept = ::cancel
            )
        ) else cancel()
    }

    private fun cancel() = app.run {
        val save = app.save ?: return@run
        withContext(worker) { core.cancelSaveEditor(save) }
        clear()
        app.updateRecovery()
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
        forgetTyped()
        forgetProblems()
    }

    // Pages

    override fun showPage(id: String) = edit(id) { save, view -> core.saveEditorPage(save, view) }

    /** Goes to the page that led to the current one, or closes the editor. */
    fun back() {
        val parent = page?.parent
        if (parent != null) showPage(parent) else close()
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

    override fun set(field: FormField, value: JsonElement) =
        edit { save, view -> core.setSaveField(save, view, field.id, value) }

    override fun run(action: FormAction) =
        confirm(action) { edit { save, view -> core.runSaveAction(save, view, action.id) } }

    private fun confirm(action: FormAction, run: () -> Unit) =
        if (action.confirm == null) run() else app.ask(
            Prompt(
                action.label,
                action.confirm,
                accept = "Continue",
                onAccept = run
            )
        )

    override suspend fun apply(save: SaveInfo, page: String, field: String, value: JsonElement) =
        show(withContext(worker) { core.setSaveField(save, view(page), field, value) })

    private fun edit(page: String? = null, change: suspend (SaveInfo, PageView) -> SaveEditorPage) = app.run {
        applyTyped()
        val save = app.save ?: return@run
        val shown = current ?: return@run
        val changed = withContext(worker) { change(save, view(page ?: shown.page.id)) }
        forgetProblems()
        show(changed)
        app.updateRecovery()
        changed.message?.let { app.ask(Prompt(changed.title, it)) }
    }

    // Files

    fun import(action: FormAction, file: PlatformFile) = edit { save, view ->
        if (file.size() > MAX_BYTES) throw PkhexException("too_large", "${file.name} is too large.")
        val data = file.readBytes()
        when (action.file) {
            FormAction.PICTURE -> core.importIntoEditor(save, view, action.id, readPicture(data))
            FormAction.COLOR_PICTURE -> core.importIntoEditor(save, view, action.id, readColorPicture(data))
            else -> core.importIntoEditor(save, view, action.id, file.name, data)
        }
    }

    /** Prepares a file, then asks where to put it. */
    fun export(action: FormAction, choosePlace: (name: String) -> Unit) = app.run {
        applyTyped()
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
