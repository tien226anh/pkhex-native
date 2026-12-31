package app.pkhexnative

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import app.pkhexnative.core.CHOOSE_TYPE
import app.pkhexnative.core.ExportedSave
import app.pkhexnative.core.INTERNAL
import app.pkhexnative.core.OpenQuestion
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.core.SavePreview
import app.pkhexnative.core.SlotRef
import app.pkhexnative.core.UNRECOGNIZED_SAVE
import app.pkhexnative.core.closeSave
import app.pkhexnative.core.export
import app.pkhexnative.core.isCandidate
import app.pkhexnative.core.markExported
import app.pkhexnative.core.openSave
import app.pkhexnative.core.preview
import app.pkhexnative.core.redo
import app.pkhexnative.core.saveEditors
import app.pkhexnative.core.selectSlot
import app.pkhexnative.core.undo
import app.pkhexnative.features.boxes.BoxState
import app.pkhexnative.features.exchange.ExchangeState
import app.pkhexnative.features.forms.SaveEditorState
import app.pkhexnative.features.pokemon.EditorState
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.exists
import io.github.vinceglb.filekit.name
import io.github.vinceglb.filekit.readBytes
import io.github.vinceglb.filekit.size
import io.github.vinceglb.filekit.write
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.cancelAndJoin
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.take
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

/** The largest saves PKHeX reads are GameCube memory card images of up to 128 MB. */
const val MAX_SAVE_BYTES = 128L * 1024 * 1024

/**
 * Something to tell or ask the user. Without [accept] it only has an OK button. With [decline] it cannot be
 * dismissed without choosing.
 */
class Prompt(
    val title: String,
    val text: String,
    val accept: String? = null,
    val decline: String? = null,
    val onDecline: () -> Unit = {},
    val onAccept: () -> Unit = {},
)

/** Something that has just happened. It goes away by itself. With [canUndo] it offers to take that back. */
class Notice(val text: String, val canUndo: Boolean = true)

/** What is on screen while a save is open. */
enum class Place {
    Boxes,

    /** The list of all editors, on narrow windows. */
    More,

    /** Facts about the file. */
    File,

    /** The one in [SaveEditorState.current]. */
    Editor,
}

class Question(val question: OpenQuestion, val onAnswer: (id: String) -> Unit)

class FoundSave(val file: PlatformFile, val preview: SavePreview)

/** The saves found in a folder so far. */
data class Search(val folder: String, val running: Boolean = true, val saves: List<FoundSave> = emptyList())

class AppState(
    private val core: PkhexCore,
    private val scope: CoroutineScope,
    private val platform: Platform = Platform(),
    private val worker: CoroutineDispatcher = Dispatchers.Default,
) {
    var save by mutableStateOf<SaveInfo?>(null)
        private set
    var loading by mutableStateOf(false)
        private set
    var prompt by mutableStateOf<Prompt?>(null)
        private set
    var question by mutableStateOf<Question?>(null)
        private set
    var search by mutableStateOf<Search?>(null)
        private set
    var notice by mutableStateOf<Notice?>(null)
        private set
    var place by mutableStateOf(Place.Boxes)
        private set
    var settings by mutableStateOf(Settings())
        private set

    /** The boxes, the party and the other places for Pokémon. */
    val boxes = BoxState(this, core, scope, worker)

    /** The Pokémon on the card. */
    val editor = EditorState(this, core, scope, worker)

    /** Importing and exporting Pokémon. */
    val exchange = ExchangeState(this, core, platform, worker)

    /** The editors for other parts of the save. */
    val forms = SaveEditorState(this, core, platform, worker)

    /** Where the open save came from. Null after restoring a recovery copy. */
    private var file by mutableStateOf<PlatformFile?>(null)
    private var job: Job? = null
    private var recoveryJob: Job? = null
    private var searchJob: Job? = null
    private var settingsJob: Job? = scope.launch { platform.settings?.let { settings = it.read() } }

    /** Whether there is anything to undo, which can be text that is still being typed. */
    val canUndo get() = save?.canUndo == true || isTyping
    private val isTyping get() = editor.isTyping || forms.isTyping

    val canOverwrite get() = platform.overwriter != null && file != null
    val canSearch get() = platform.finder != null

    // Opening

    /** Opens a save. If that fails, the save that is already open stays open. */
    fun open(file: PlatformFile) = ifChangesMayBeLost("Discard and open") { load(file) }

    /** Opens files of any kind, such as those dropped on the window: a save, or Pokémon to import. */
    fun openAny(files: List<PlatformFile>) = run {
        if (save == null) {
            files.firstOrNull()?.let(::load)
            return@run
        }
        val saveFile = files.firstOrNull { it.size() <= MAX_SAVE_BYTES && isSave(it) }
        when {
            saveFile != null -> open(saveFile)
            files.isEmpty() -> {}
            else -> exchange.importFiles(files, at = null)
        }
    }

    private suspend fun isSave(file: PlatformFile): Boolean {
        val data = file.readBytes()
        return try {
            withContext(worker) { core.preview(data, file.name) }
            true
        } catch (_: PkhexException) {
            false
        }
    }

    /**
     * Opens files from another app. If a question is on screen, such as whether to restore lost changes, that is
     * answered first: opening a save would throw them away.
     */
    suspend fun receive(files: List<PlatformFile>) {
        while (true) {
            job?.join()
            if (prompt == null && question == null) break
            snapshotFlow { prompt == null && question == null }.first { it }
        }
        openAny(files)
    }

    /** Runs [action] at once if there are no changes that are not exported, otherwise after asking. */
    fun ifChangesMayBeLost(accept: String, action: () -> Unit) = run {
        val current = save
        if (current != null && (current.dirty || isTyping)) {
            val text = "${current.name} has changes you have not exported. They will be lost."
            prompt = Prompt("Discard your changes?", text, accept, onAccept = action)
        } else {
            action()
        }
    }

    /** Offers the copy that an earlier run of the app left behind. */
    fun offerRecovery() = run {
        val copy = platform.recovery?.find() ?: return@run
        prompt = Prompt(
            title = "Restore your changes?",
            text = "The app was closed before you exported ${copy.name}.",
            accept = "Restore",
            decline = "Discard",
            onDecline = ::updateRecovery,
            onAccept = { load(copy, recovered = true) },
        )
    }

    private fun load(source: PlatformFile, choice: String? = null, recovered: Boolean = false): Unit = run {
        if (source.size() > MAX_SAVE_BYTES) throw PkhexException("too_large", "This file is too large to be a save.")
        val data = source.readBytes()
        val result = try {
            withContext(worker) { core.openSave(data, source.name, choice, unsaved = recovered) }
        } catch (e: PkhexException) {
            if (e.code != UNRECOGNIZED_SAVE) throw e
            val hint = if (save == null) "\n\nTo import Pokémon, open a save first." else ""
            prompt =
                Prompt("${source.name} could not be opened", e.message.orEmpty() + hint, accept = "Choose the game") {
                    load(source, CHOOSE_TYPE, recovered)
                }
            return@run
        }
        val opened = result.save
        if (opened == null) {
            question = result.question?.let { asked -> Question(asked) { load(source, it, recovered) } }
            return@run
        }
        val (contents, editors) = try {
            withContext(worker) { boxes.read(opened) to core.saveEditors(opened) }
        } catch (e: PkhexException) {
            core.closeSave(opened)
            throw e
        }
        save?.let(core::closeSave)
        editor.forgetSave()
        exchange.reset()
        forms.reset(editors)
        notice = null
        place = Place.Boxes
        save = opened
        boxes.reset(contents)
        file = source.takeUnless { recovered }
        closeSearch()
        updateRecovery()
    }

    // Moving around

    fun go(to: Place) = run {
        leave()
        forms.closeNow()
        place = to
        save?.let { editor.reload(it) } // an editor may have changed it
    }

    /** Opens the editor for a part of the save. */
    fun edit(editor: String) = run {
        leave()
        forms.openNow(save ?: return@run, editor)
        place = Place.Editor
    }

    internal fun showBoxes() {
        if (place != Place.Boxes) go(Place.Boxes)
    }

    // Editing

    fun undo() = change(core::undo) { it.canUndo }

    fun redo() = change(core::redo) { it.canRedo }

    fun selectSlot(slot: Int) = run {
        leave()
        val current = save ?: return@run
        val changed = withContext(worker) { core.selectSlot(current, slot) }
        editor.forgetSave()
        exchange.reset()
        forms.reset(withContext(worker) { core.saveEditors(changed) })
        boxes.reset(withContext(worker) { boxes.read(changed) })
        notice = null
        save = changed
        updateRecovery()
    }

    private fun change(action: (SaveInfo) -> SaveInfo, isPossible: (SaveInfo) -> Boolean) = run {
        try {
            storeTyped()
        } catch (_: PkhexException) {
            // Text that was refused is not a change yet, so it is what this takes back.
            save?.let { reload(it) }
            return@run
        }
        val current = save ?: return@run
        if (isPossible(current)) refresh(withContext(worker) { action(current) })
    }

    private suspend fun storeTyped() {
        editor.storeTyped()
        forms.storeTyped()
    }

    /** Stores what is being typed, before anything else happens. */
    internal suspend fun leave() {
        editor.leave()
        forms.leave()
    }

    /** Shows a save that the Pokémon or the editor on screen has changed. */
    internal suspend fun show(changed: SaveInfo) {
        notice = null // its undo would now take back something else
        save = changed
        updateRecovery()
        boxes.show(withContext(worker) { boxes.read(changed) })
    }

    /**
     * Shows a save that something else has changed.
     *
     * @param editorAt where the Pokémon on the card is now
     */
    internal suspend fun refresh(changed: SaveInfo, editorAt: SlotRef? = editor.pokemon?.at) {
        show(changed)
        reload(changed, editorAt)
    }

    private suspend fun reload(save: SaveInfo, editorAt: SlotRef? = editor.pokemon?.at) {
        editor.reload(save, editorAt)
        forms.reload(save)
    }

    fun change(settings: Settings) {
        this.settings = settings
        val file = platform.settings ?: return
        val previous = settingsJob
        settingsJob = scope.launch {
            previous?.join()
            try {
                file.write(settings)
            } catch (e: CancellationException) {
                throw e
            } catch (_: Exception) {
                // It still counts until the app is closed, and is not worth a dialog.
            }
        }
    }

    // Exporting

    /** Checks that the save can be exported before asking where to put it. */
    fun export(choosePlace: (suggestedName: String) -> Unit) = run {
        leave()
        val current = save ?: return@run
        withContext(worker) { core.export(current, current.name) }
        choosePlace(current.name)
    }

    /** Writes to a place the user chose. The system's dialog has already asked about replacing a file. */
    fun exportTo(target: PlatformFile) = write(target) { exported ->
        val overwriter = platform.overwriter
        if (overwriter != null && target.exists()) {
            val backup = overwriter.overwrite(target, exported.data, target.name)
            return@write "Your changes are in ${target.name}. The file it replaced is in $backup"
        }
        target.write(exported.data)
        if (!target.readBytes().contentEquals(exported.data)) {
            throw PkhexException(
                "not_written",
                "${target.name} was not written correctly. Do not use it, and export again to another place."
            )
        }
        "Your changes are in ${target.name}."
    }

    fun overwrite() {
        val overwriter = platform.overwriter ?: return
        val target = file ?: return
        prompt = Prompt("Overwrite ${target.name}?", "The current file is copied to a backup first.", accept = "Overwrite") {
            write(target) { "The previous version is in ${overwriter.overwrite(target, it.data, it.backupName)}" }
        }
    }

    private fun write(target: PlatformFile, put: suspend (ExportedSave) -> String) = run {
        leave()
        val current = save ?: return@run
        val exported = withContext(worker) { core.export(current, target.name) }
        val message = put(exported)
        save = core.markExported(current, exported)
        updateRecovery()
        prompt = Prompt("Exported", message)
    }

    /** Writes the recovery copy while there are unsaved changes, and deletes it when there are none. */
    internal fun updateRecovery() {
        val recovery = platform.recovery ?: return
        val previous = recoveryJob
        recoveryJob = scope.launch {
            previous?.cancelAndJoin()
            val current = save
            try {
                if (current?.dirty == true) {
                    delay(300) // several quick edits need only one copy
                    recovery.write(current.name, withContext(worker) { core.export(current, current.name) }.data)
                } else {
                    recovery.clear()
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Throwable) {
                prompt = Prompt(
                    "Export your changes soon",
                    "They could not be kept safe in case the app closes. ${e.message}"
                )
            }
        }
    }

    // Finding saves

    fun findSaves(folder: PlatformFile) {
        val finder = platform.finder ?: return
        searchJob?.cancel()
        search = Search(folder.name)
        searchJob = scope.launch {
            try {
                finder.find(folder, core::isCandidate).take(MAX_CANDIDATES).collect { file ->
                    val preview = try {
                        val data = file.readBytes()
                        withContext(worker) { core.preview(data, file.name) }
                    } catch (e: CancellationException) {
                        throw e
                    } catch (_: Exception) {
                        return@collect // not a save, or not readable
                    }
                    search = search?.let { it.copy(saves = it.saves + FoundSave(file, preview)) }
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Throwable) {
                showError(e)
            }
            search = search?.copy(running = false)
        }
    }

    fun closeSearch() {
        searchJob?.cancel()
        search = null
    }

    // Prompts

    internal fun ask(prompt: Prompt) {
        this.prompt = prompt
    }

    internal fun tell(notice: Notice) {
        this.notice = notice
    }

    fun dismissNotice() {
        notice = null
    }

    fun acceptPrompt() = prompt?.also { prompt = null }?.onAccept?.invoke()

    fun declinePrompt() = prompt?.also { prompt = null }?.onDecline?.invoke()

    fun answer(id: String?) {
        val asked = question
        question = null
        if (id != null) asked?.onAnswer?.invoke(id)
    }

    private fun showError(e: Throwable) {
        // Includes link errors from a missing native library, which should be shown too.
        val title = if (e is PkhexException && e.code != INTERNAL) "This is not possible" else "Something went wrong"
        prompt = Prompt(title, e.message ?: "Something went wrong while reading this file.")
    }

    /** Runs actions one after another. */
    internal fun run(action: suspend () -> Unit) {
        val previous = job
        job = scope.launch {
            previous?.join()
            loading = true
            try {
                action()
            } catch (e: CancellationException) {
                throw e
            } catch (e: Throwable) {
                showError(e)
            } finally {
                loading = false
            }
        }
    }

    private companion object {
        const val MAX_CANDIDATES = 2000
    }
}
