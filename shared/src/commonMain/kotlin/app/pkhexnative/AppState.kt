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

    /** The boxes, the party and the other places for Pokémon. */
    val boxes = BoxState(this, core, scope, worker)

    /** The Pokémon being edited. */
    val editor = EditorState(this, core, worker)

    /** Importing and exporting Pokémon. */
    val exchange = ExchangeState(this, core, platform, worker)

    /** The editors for other parts of the save. */
    val forms = SaveEditorState(this, core, platform, worker)

    /** Where the open save came from. Null after restoring a recovery copy. */
    private var file by mutableStateOf<PlatformFile?>(null)
    private var job: Job? = null
    private var recoveryJob: Job? = null
    private var searchJob: Job? = null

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
            forms.current != null -> throw PkhexException(
                "editor_open",
                "Close ${forms.current?.title} before importing Pokémon."
            )

            else -> exchange.importFiles(files)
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

    /** Runs [action] at once if there are no unsaved changes, otherwise after asking. */
    fun ifChangesMayBeLost(accept: String, action: () -> Unit) = run {
        val current = save
        if (current != null && (current.dirty || editor.hasChanges || forms.hasChanges)) {
            val text = when {
                current.dirty -> "${current.name} has changes you have not exported. They will be lost."
                forms.hasChanges -> "The changes in ${forms.current?.title} are not in the save yet. They will be lost."
                else -> "The changes to ${editor.name} are not in the ${editor.home} yet. They will be lost."
            }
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
        editor.reset()
        exchange.reset()
        forms.reset(editors)
        save = opened
        boxes.reset(contents)
        file = source.takeUnless { recovered }
        closeSearch()
        updateRecovery()
    }

    // Editing

    fun undo() = change(core::undo)

    fun redo() = change(core::redo)

    fun selectSlot(slot: Int) = editor.ifChangesMayBeLost("Discard and switch") {
        run {
            val current = save ?: return@run
            val changed = withContext(worker) { core.selectSlot(current, slot) }
            editor.reset()
            exchange.reset()
            forms.reset(withContext(worker) { core.saveEditors(changed) })
            boxes.reset(withContext(worker) { boxes.read(changed) })
            save = changed
            updateRecovery()
        }
    }

    private fun change(action: (SaveInfo) -> SaveInfo) = run {
        val current = save ?: return@run
        val changed = withContext(worker) { action(current) }
        show(changed)
        editor.refresh(changed)
    }

    internal suspend fun show(changed: SaveInfo) {
        save = changed
        updateRecovery()
        boxes.show(withContext(worker) { boxes.read(changed) })
    }

    // Exporting

    /** Checks that the save can be exported before asking where to put it. */
    fun export(choosePlace: (suggestedName: String) -> Unit) = withEditedPokemon {
        run {
            val current = save ?: return@run
            withContext(worker) { core.export(current, current.name) }
            choosePlace(current.name)
        }
    }

    /** An edited Pokémon that is not in its slot would be missing from the file, so this asks about it. */
    private fun withEditedPokemon(action: () -> Unit) = run {
        if (editor.hasChanges) {
            prompt = Prompt(
                title = "Include the changes to ${editor.name}?",
                text = "They are not in the ${editor.home} yet.",
                accept = "Save to ${editor.home}",
                decline = "Leave out",
                onDecline = action,
                onAccept = {
                    run {
                        editor.storeNow()
                        action()
                    }
                },
            )
        } else {
            action()
        }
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
        withEditedPokemon {
            prompt = Prompt(
                "Overwrite ${target.name}?",
                "The current file is copied to a backup first.",
                accept = "Overwrite"
            ) {
                write(target) { "The previous version is in ${overwriter.overwrite(target, it.data, it.backupName)}" }
            }
        }
    }

    private fun write(target: PlatformFile, put: suspend (ExportedSave) -> String) = run {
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
                if (current != null && (current.dirty || editor.pokemon?.dirty == true || forms.current?.dirty == true)) {
                    delay(300) // several quick edits need only one copy
                    recovery.write(
                        current.name,
                        withContext(worker) { core.export(current, current.name, includeEditor = true) }.data
                    )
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
