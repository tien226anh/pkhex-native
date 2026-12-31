package app.pkhexnative.features.exchange

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import app.pkhexnative.AppState
import app.pkhexnative.Notice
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

    /** Asks for a Showdown set for the empty slot [at]. */
    data class Paste(val at: SlotRef) : Exchange

    data class Export(val name: String, val at: SlotRef) : Exchange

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

    /** The slot that the user is choosing a file for, if any. */
    private var target: SlotRef? = null

    /** Whether the Pokémon in a slot is the one on the card, so that it can be changed as well as replaced. */
    fun canChange(at: SlotRef?) = at != null && app.editor.pokemon.let { it != null && it.at == at && !it.isNew }

    fun show(exchange: Exchange) {
        target = when (exchange) {
            is Exchange.Import -> exchange.at
            is Exchange.Paste -> exchange.at
            else -> null
        }
        current = exchange
    }

    /** For a file dialog that is about to open, without a dialog of the app before it. */
    fun importInto(at: SlotRef) {
        target = at
    }

    fun close() {
        if (current is Exchange.Review) app.run { app.save?.let(core::clearImport) }
        current = null
    }

    /** For when another save is open. */
    internal fun reset() {
        current = null
        file = null
        target = null
    }

    // Importing

    /** @param at the slot for it, if it is a single Pokémon */
    fun importFiles(files: List<PlatformFile>, at: SlotRef? = target) = import(at) { save ->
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
        import(target) { save -> found = withContext(worker) { core.importText(save, text) } }

    private var found: ImportList? = null

    /** Shows what [read] adds to the list, or opens it at once if it is a single Pokémon for a chosen slot. */
    private fun import(at: SlotRef?, read: suspend (SaveInfo) -> Unit) = app.run {
        val save = app.save ?: return@run
        target = null
        withContext(worker) { core.clearImport(save) }
        found = null
        read(save)
        val list = found ?: return@run
        val only = list.items.singleOrNull()
        when {
            only?.pokemon != null && at != null -> put(0, at, only.notes)
            else -> current = Exchange.Review(list, at)
        }
    }

    /** Puts one of the Pokémon in a slot, or in the first empty one, and opens it. */
    fun edit(item: Int, at: SlotRef?) = app.run {
        val list = (current as? Exchange.Review)?.list ?: return@run
        put(item, at, list.items[item].notes)
    }

    private suspend fun put(item: Int, at: SlotRef?, notes: List<String>) {
        app.editor.openImport(item, at)
        current = null
        app.showBoxes()
        app.editor.pokemon?.let { app.tell(Notice("${it.name} is now in ${it.place}.")) }
        if (notes.isNotEmpty()) app.ask(Prompt("The Pokémon was changed to fit", notes.joinToString("\n")))
    }

    fun store(mode: ImportMode, box: Int) = app.boxes.change { save ->
        val stored = core.storeImport(save, mode, box)
        current = null
        val rest = if (stored.skipped > 0) " ${stored.skipped} did not fit." else ""
        BoxState.Change(stored.save, notice = Notice("${stored.count} Pokémon imported.$rest"))
    }

    /** Changes the Pokémon on the card. What the set does not say stays. */
    fun applySet(text: String) = app.run {
        val notes = app.editor.applySet(text)
        current = null
        if (notes.isNotEmpty()) app.ask(Prompt("Some of the set could not be used", notes.joinToString("\n")))
    }

    // Exporting

    fun exportFile(at: SlotRef, choosePlace: (name: String) -> Unit) =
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
        app.leave()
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

    fun showText(at: SlotRef, name: String) = showText(name) { save -> core.exportShowdown(save, at) }

    fun showBoxText(box: Int?, name: String) = showText(name) { save -> core.exportBoxText(save, box) }

    fun showPartyText() = showText("Party") { save -> core.exportPartyText(save) }

    private fun showText(title: String, make: (SaveInfo) -> ExportedText) = app.run {
        app.leave()
        val save = app.save ?: return@run
        val made = withContext(worker) { make(save) }
        if (made.count == 0) throw PkhexException("empty_box", "There are no Pokémon here.")
        current = Exchange.Text(title, made.text)
    }

    fun showQr(at: SlotRef) = app.run {
        app.leave()
        val save = app.save ?: return@run
        val made = withContext(worker) { core.exportQr(save, at) }
        current = Exchange.Qr(made.name, made.picture, made.lines)
    }

    private companion object {
        const val MAX_BYTES = 64L * 1024 * 1024
    }
}
