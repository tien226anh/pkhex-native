package app.pkhexnative.features.exchange

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import app.pkhexnative.AppState
import app.pkhexnative.Platform
import app.pkhexnative.Prompt
import app.pkhexnative.core.ExportedFile
import app.pkhexnative.core.ExportedText
import app.pkhexnative.core.FileNumbers
import app.pkhexnative.core.FolderNames
import app.pkhexnative.core.ImportList
import app.pkhexnative.core.ImportMode
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.core.SlotRef
import app.pkhexnative.core.clearImport
import app.pkhexnative.core.exportBoxData
import app.pkhexnative.core.exportBoxText
import app.pkhexnative.core.exportBoxes
import app.pkhexnative.core.exportPartyText
import app.pkhexnative.core.exportPokemon
import app.pkhexnative.core.exportQr
import app.pkhexnative.core.exportShowdown
import app.pkhexnative.core.importFile
import app.pkhexnative.core.importPicture
import app.pkhexnative.core.importText
import app.pkhexnative.core.storeImport
import app.pkhexnative.core.teamLink
import app.pkhexnative.core.teamText
import app.pkhexnative.features.boxes.BoxState
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.name
import io.github.vinceglb.filekit.readBytes
import io.github.vinceglb.filekit.size
import io.github.vinceglb.filekit.write
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.withContext

/** The dialogs for bringing Pokémon in and out. */
sealed interface Exchange {
    /** Asks where to import from. [at] is the slot it is for, if the user chose one. */
    data class Import(val at: SlotRef?) : Exchange

    /** Shows what was found, before anything changes. */
    data class Review(val list: ImportList, val at: SlotRef?) : Exchange

    /** Asks for a Showdown set for the Pokémon in the editor. */
    data object EditorSet : Exchange

    /** [at] is null for the Pokémon in the editor. */
    data class Export(val name: String, val at: SlotRef?) : Exchange

    data object ExportBoxes : Exchange

    data class Text(val title: String, val text: String) : Exchange

    class Qr(val name: String, val picture: ByteArray, val lines: List<String>) : Exchange
}

/** Importing and exporting Pokémon as files, Showdown sets and QR codes. */
class ExchangeState internal constructor(
    private val app: AppState,
    private val core: PkhexCore,
    private val platform: Platform,
    private val worker: CoroutineDispatcher,
) {
    /** The dialog on screen. */
    var current by mutableStateOf<Exchange?>(null)
        private set

    /** A finished file for which the user is choosing a place. */
    private var file: ExportedFile? = null

    val canDownload get() = platform.downloader != null
    val canWriteFolders get() = platform.unpacker != null

    fun show(exchange: Exchange) {
        current = exchange
    }

    fun close() {
        if (current is Exchange.Review) app.run { app.save?.let(core::clearImport) }
        current = null
    }

    /** For when another save is open. */
    internal fun reset() {
        current = null
        file = null
    }

    // Importing

    fun importFiles(files: List<PlatformFile>) = import { save ->
        for (file in files) {
            if (file.size() > MAX_BYTES) throw PkhexException("too_large", "${file.name} is too large to hold Pokémon.")
            val data = file.readBytes()
            withContext(worker) {
                val picture = if (isPicture(data)) readPicture(data) else null
                if (picture == null) core.importFile(save, file.name, data) else core.importPicture(
                    save,
                    file.name,
                    picture
                )
            }.let { found = it }
        }
    }

    /** Takes Showdown sets, or a link to a team. The link is only opened after asking. */
    fun importText(text: String) {
        app.run {
            val url = withContext(worker) { core.teamLink(text) }
            val downloader = platform.downloader
            if (url == null || downloader == null) {
                importSets(text)
                return@run
            }
            val site = url.substringAfter("//").substringBefore('/')
            app.ask(
                Prompt(
                    "Download this team?",
                    "The app will ask $site for it. The site then sees your internet address, but nothing about your save.",
                    "Download"
                ) {
                    app.run {
                        val reply = downloader.download(url)
                        importSets(withContext(worker) { core.teamText(reply) })
                    }
                })
        }
    }

    private fun importSets(text: String) =
        import { save -> found = withContext(worker) { core.importText(save, text) } }

    private var found: ImportList? = null

    /** Shows what [read] adds to the list, or opens it at once if it is a single Pokémon for a chosen slot. */
    private fun import(read: suspend (SaveInfo) -> Unit) = app.run {
        val save = app.save ?: return@run
        val at = (current as? Exchange.Import)?.at
        withContext(worker) { core.clearImport(save) }
        found = null
        read(save)
        val list = found ?: return@run
        val only = list.items.singleOrNull()
        when {
            only?.pokemon != null && at != null -> edit(0, at, only.notes)
            else -> current = Exchange.Review(list, at)
        }
    }

    /** Opens one of the Pokémon in the editor, so that it can be changed before it is stored. */
    fun edit(item: Int, at: SlotRef?, notes: List<String> = emptyList()) = app.editor.openImport(item, at) {
        current = null
        if (notes.isNotEmpty()) app.ask(Prompt("The Pokémon was changed to fit", notes.joinToString("\n")))
    }

    fun store(mode: ImportMode, box: Int) = app.boxes.change("Discard and import") { save ->
        val stored = core.storeImport(save, mode, box)
        current = null
        val message =
            if (stored.skipped > 0) "${stored.count} Pokémon imported. ${stored.skipped} did not fit." else "${stored.count} Pokémon imported."
        BoxState.Change(stored.save, app.editor.pokemon?.at, Prompt("Imported", "$message You can undo this."))
    }

    fun applySet(text: String) = app.editor.applySet(text) { notes ->
        current = null
        if (notes.isNotEmpty()) app.ask(Prompt("Some of the set could not be used", notes.joinToString("\n")))
    }

    // Exporting

    fun exportFile(at: SlotRef?, choosePlace: (name: String) -> Unit) =
        export(choosePlace) { save -> core.exportPokemon(save, at) }

    fun exportBoxData(box: Int?, choosePlace: (name: String) -> Unit) =
        export(choosePlace) { save -> core.exportBoxData(save, box) }

    fun exportArchive(box: Int?, folders: FolderNames, numbers: FileNumbers, choosePlace: (name: String) -> Unit) =
        export(choosePlace) { save -> core.exportBoxes(save, box, folders, numbers) }

    fun savePicture(qr: Exchange.Qr, choosePlace: (name: String) -> Unit) =
        export(choosePlace) { ExportedFile(qr.name, qr.picture, 1) }

    fun saveText(text: Exchange.Text, choosePlace: (name: String) -> Unit) =
        export(choosePlace) { ExportedFile("${text.title}.txt", text.text.encodeToByteArray(), 1) }

    /** Prepares a file, then asks where to put it. */
    private fun export(choosePlace: (name: String) -> Unit, make: (SaveInfo) -> ExportedFile) = app.run {
        app.editor.applyTyped()
        val save = app.save ?: return@run
        offer(withContext(worker) { make(save) }, choosePlace)
    }

    /** Asks where to put a finished file. */
    internal fun offer(made: ExportedFile, choosePlace: (name: String) -> Unit) {
        file = made
        choosePlace(made.name)
    }

    /** Writes the prepared file to the place the user chose. */
    fun writeTo(target: PlatformFile) = app.run {
        val made = file ?: return@run
        target.write(made.data)
        file = null
        current = null
        app.ask(Prompt("Exported", "The file is ${target.name}."))
    }

    /** Writes every Pokémon as a file into a folder, without replacing files that are already there. */
    fun writeInto(folder: PlatformFile, box: Int?, folders: FolderNames, numbers: FileNumbers) = app.run {
        val save = app.save ?: return@run
        val unpacker = platform.unpacker ?: return@run
        val archive = withContext(worker) { core.exportBoxes(save, box, folders, numbers) }
        val written = unpacker.unpack(archive.data, folder)
        current = null
        val skipped = archive.count - written
        val rest = if (skipped > 0) " $skipped were left out, because files with their names already exist." else ""
        app.ask(Prompt("Exported", "$written Pokémon saved in ${folder.name}.$rest"))
    }

    fun showText(at: SlotRef?, name: String) = showText(name) { save -> core.exportShowdown(save, at) }

    fun showBoxText(box: Int?, name: String) = showText(name) { save -> core.exportBoxText(save, box) }

    fun showPartyText() = showText("Party") { save -> core.exportPartyText(save) }

    private fun showText(title: String, make: (SaveInfo) -> ExportedText) = app.run {
        app.editor.applyTyped()
        val save = app.save ?: return@run
        val made = withContext(worker) { make(save) }
        if (made.count == 0) throw PkhexException("empty_box", "There are no Pokémon here.")
        current = Exchange.Text(title, made.text)
    }

    fun showQr(at: SlotRef?) = app.run {
        app.editor.applyTyped()
        val save = app.save ?: return@run
        val made = withContext(worker) { core.exportQr(save, at) }
        current = Exchange.Qr(made.name, made.picture, made.lines)
    }

    private companion object {
        const val MAX_BYTES = 64L * 1024 * 1024
    }
}
