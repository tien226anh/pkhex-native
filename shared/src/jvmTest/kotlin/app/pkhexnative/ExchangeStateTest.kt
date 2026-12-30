package app.pkhexnative

import app.pkhexnative.core.FileNumbers
import app.pkhexnative.core.FolderNames
import app.pkhexnative.core.ImportMode
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.SlotInfo
import app.pkhexnative.core.SlotRef
import app.pkhexnative.features.exchange.Exchange
import app.pkhexnative.features.exchange.isPicture
import io.github.vinceglb.filekit.PlatformFile
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.job
import kotlinx.coroutines.joinAll
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import java.awt.image.BufferedImage
import java.io.ByteArrayOutputStream
import java.io.File
import javax.imageio.ImageIO
import kotlin.io.path.createTempDirectory
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertContains
import kotlin.test.assertContentEquals
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertIs
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue

private const val SET = """Bolt (Pikachu) (F) @ Light Ball
Ability: Static
Level: 50
EVs: 252 SpA / 4 SpD / 252 Spe
Timid Nature
IVs: 0 Atk
- Thunderbolt
- Quick Attack
"""

/** Importing and exporting with the real library, but without real downloads. */
class ExchangeStateTest {
    private val folder = createTempDirectory("exchange").toFile()
    private val saveFile = folder.resolve("main").apply { writeBytes(sample("brilliant-diamond.bin")) }
    private val downloads = mutableListOf<String>()
    private val platform = desktopPlatform(folder.resolve("backups").toPath()).let {
        Platform(overwriter = it.overwriter, unpacker = it.unpacker, downloader = { url ->
            downloads += url
            SET
        })
    }

    @AfterTest
    fun cleanUp() {
        folder.deleteRecursively()
    }

    private suspend fun CoroutineScope.settle() {
        while (true) coroutineContext.job.children.toList().ifEmpty { return }.joinAll()
    }

    private fun withSave(test: suspend CoroutineScope.(AppState) -> Unit) = runBlocking<Unit> {
        val state = AppState(PkhexCore(nativeBridge()), this, platform)
        state.open(PlatformFile(saveFile))
        settle()
        test(state)
    }

    private fun slot(state: AppState, index: Int): SlotInfo = state.boxes.box!!.slots[index]

    private fun review(state: AppState) = assertIs<Exchange.Review>(state.exchange.current, state.prompt?.text)

    /** Exports to a file in the folder. */
    private suspend fun CoroutineScope.export(state: AppState, start: (choosePlace: (String) -> Unit) -> Unit): File {
        var file: File? = null
        start { name ->
            file = folder.resolve(name)
            state.exchange.writeTo(PlatformFile(file!!))
        }
        settle()
        assertEquals("Exported", state.prompt?.title, state.prompt?.text)
        state.acceptPrompt()
        return file!!
    }

    @Test
    fun aPokemonFileGoesOutAndIn() = withSave { state ->
        val file = export(state) { state.exchange.exportFile(SlotRef.box(0, 1), it) }
        assertEquals("pb8", file.extension)

        state.exchange.importFiles(listOf(PlatformFile(file)))
        settle()
        assertEquals("Sparky", review(state).list.items.single().pokemon!!.nickname)
        assertFalse(state.save!!.dirty) // nothing has changed yet
        state.exchange.store(ImportMode.Empty, 0)
        settle()
        assertNull(state.exchange.current)
        assertContains(state.prompt!!.text, "1 Pokémon imported.")
        assertEquals("Sparky", slot(state, 2).pokemon!!.nickname)
        state.undo()
        settle()
        assertNull(slot(state, 2).pokemon)
        assertFalse(state.save!!.dirty)
    }

    @Test
    fun aPokemonForAChosenSlotOpensInTheEditor() = withSave { state ->
        val file = export(state) { state.exchange.exportFile(SlotRef.box(0, 1), it) }
        state.boxes.import(slot(state, 9))
        state.exchange.importFiles(listOf(PlatformFile(file)))
        settle()
        assertNull(state.exchange.current)
        assertEquals(SlotRef.box(0, 9), state.editor.pokemon!!.at)
        assertTrue(state.editor.pokemon!!.dirty)
        assertNull(slot(state, 9).pokemon)
        state.editor.store()
        settle()
        assertEquals("Sparky", slot(state, 9).pokemon!!.nickname)
    }

    @Test
    fun openingAnImportAsksAboutUnfinishedEdits() = withSave { state ->
        state.editor.open(SlotRef.box(0, 0))
        settle()
        state.exchange.applySet(SET)
        settle()
        assertEquals("Bolt", state.editor.pokemon!!.nickname, state.prompt?.text)
        state.exchange.importText(SET.replace("Bolt", "Volt"))
        settle()
        state.exchange.edit(0, null)
        settle()
        assertEquals("Bolt", state.editor.pokemon!!.nickname)
        assertContains(state.prompt!!.title, "Bolt")
        state.acceptPrompt()
        settle()
        assertEquals("Volt", state.editor.pokemon!!.nickname)
    }

    @Test
    fun aShowdownSetSurvivesTheWayInAndOut() = withSave { state ->
        state.exchange.show(Exchange.Import(SlotRef.box(0, 5)))
        state.exchange.importText(SET)
        settle()
        state.editor.store()
        settle()
        state.exchange.showText(SlotRef.box(0, 5), "Bolt")
        settle()
        val text = assertIs<Exchange.Text>(state.exchange.current, state.prompt?.text).text
        for (line in SET.trim().lines()) assertContains(text, line)
    }

    @Test
    fun aTeamLinkIsOnlyOpenedAfterAsking() = withSave { state ->
        state.exchange.importText("https://pokepast.es/0123456789abcdef")
        settle()
        assertEquals(emptyList(), downloads)
        assertContains(state.prompt!!.text, "pokepast.es")
        state.declinePrompt()
        settle()
        assertEquals(emptyList(), downloads)

        state.exchange.importText("https://pokepast.es/0123456789abcdef")
        settle()
        state.acceptPrompt()
        settle()
        assertEquals(1, downloads.size)
        assertTrue(downloads.single().startsWith("https://pokepast.es/"))
        assertEquals("Bolt", review(state).list.items.single().pokemon!!.nickname)
    }

    @Test
    fun aQrCodeIsReadFromAPhoto() = withSave { state ->
        state.exchange.showQr(SlotRef.box(0, 1))
        settle()
        val qr = assertIs<Exchange.Qr>(state.exchange.current, state.prompt?.text)
        assertTrue(isPicture(qr.picture))
        assertTrue(qr.lines.isNotEmpty())

        // Large, turned a little, on a grey table, as a JPEG.
        val code = ImageIO.read(qr.picture.inputStream())
        val photo = BufferedImage(4000, 3000, BufferedImage.TYPE_INT_RGB)
        photo.createGraphics().apply {
            color = java.awt.Color(150, 140, 130)
            fillRect(0, 0, photo.width, photo.height)
            rotate(0.12, 2000.0, 1500.0)
            drawImage(code, 900, 400, 2200, 2200, null)
            dispose()
        }
        val jpeg = ByteArrayOutputStream().also { ImageIO.write(photo, "jpg", it) }.toByteArray()
        val file = folder.resolve("photo.jpg").apply { writeBytes(jpeg) }
        state.exchange.importFiles(listOf(PlatformFile(file)))
        settle()
        val item = review(state).list.items.single()
        assertEquals("Sparky", assertNotNull(item.pokemon, item.problem).nickname)
    }

    @Test
    fun boxesAreWrittenToAFolderWithoutReplacingFiles() = withSave { state ->
        val target = folder.resolve("dump").apply { mkdir() }
        state.exchange.writeInto(PlatformFile(target), null, FolderNames.Name, FileNumbers.Slot)
        settle()
        val files = target.walk().filter { it.isFile }.toList()
        assertEquals(2, files.size, state.prompt?.text)
        assertEquals(1, files.map { it.parentFile }.toSet().size)
        assertTrue(files.all { it.parentFile.parentFile == target })

        files[0].writeText("mine")
        state.exchange.writeInto(PlatformFile(target), null, FolderNames.Name, FileNumbers.Slot)
        settle()
        assertEquals("mine", files[0].readText())
        assertContains(state.prompt!!.text, "2 were left out")
        assertFalse(state.save!!.dirty)
    }

    @Test
    fun boxDataPutsABoxBackAsItWas() = withSave { state ->
        val before = state.boxes.box!!.slots.map { it.pokemon }
        val file = export(state) { state.exchange.exportBoxData(0, it) }
        state.boxes.move(SlotRef.box(0, 1), SlotRef.box(0, 20))
        settle()
        state.exchange.importFiles(listOf(PlatformFile(file)))
        settle()
        assertEquals(1, review(state).list.boxes)
        state.exchange.store(ImportMode.Exact, 0)
        settle()
        assertEquals(before, state.boxes.box!!.slots.map { it.pokemon })
    }

    @Test
    fun anArchiveIsImportedAndOtherFilesAreExplained() = withSave { state ->
        val archive = export(state) { state.exchange.exportArchive(0, FolderNames.Both, FileNumbers.Total, it) }
        val other = folder.resolve("notes.dat").apply { writeBytes(ByteArray(50) { 7 }) }
        state.exchange.importFiles(listOf(archive, other).map(::PlatformFile))
        settle()
        val list = review(state).list
        assertEquals(2, list.usable)
        assertEquals("notes.dat", list.items.single { it.problem != null }.source)
        state.exchange.close()
        settle()
        assertNull(state.exchange.current)
        assertFalse(state.save!!.dirty)
    }

    @Test
    fun droppedFilesAreSavesOrPokemon() = withSave { state ->
        val file = export(state) { state.exchange.exportFile(SlotRef.box(0, 1), it) }
        state.openAny(listOf(PlatformFile(file)))
        settle()
        assertEquals(1, review(state).list.usable)
        state.exchange.close()

        val other = folder.resolve("black2.sav").apply { writeBytes(sample("black2.sav")) }
        state.openAny(listOf(PlatformFile(file), PlatformFile(other)))
        settle()
        assertEquals(5, state.save!!.generation, state.prompt?.text)
        assertNull(state.exchange.current)
    }

    @Test
    fun aPokemonWithoutASaveExplainsWhatToDo() = runBlocking<Unit> {
        val state = AppState(PkhexCore(nativeBridge()), this, platform)
        val file = folder.resolve("some.pk4").apply { writeBytes(ByteArray(136)) }
        state.openAny(listOf(PlatformFile(file)))
        settle()
        assertContains(state.prompt!!.text, "open a save first")
    }

    @Test
    fun filesFromOtherAppsWaitForAnOpenQuestion() = withSave { state ->
        state.boxes.delete(slot(state, 1))
        settle()
        val other = folder.resolve("black2.sav").apply { writeBytes(sample("black2.sav")) }
        state.ask(Prompt("Restore your changes?", "", accept = "Restore", decline = "Discard"))
        val receiving = launch { state.receive(listOf(PlatformFile(other))) }
        repeat(20) { kotlinx.coroutines.delay(10) }
        assertEquals("Restore your changes?", state.prompt!!.title)
        state.declinePrompt()
        // Outside of Compose, nothing else announces changed state.
        androidx.compose.runtime.snapshots.Snapshot.sendApplyNotifications()
        receiving.join()
        settle()
        assertEquals("Discard your changes?", state.prompt!!.title)
        assertEquals(8, state.save!!.generation)
    }

    @Test
    fun failedExportsLeaveNoDialogBehind() = withSave { state ->
        state.exchange.showBoxText(4, "Box 5")
        settle()
        assertContains(state.prompt!!.text, "no Pokémon")
        assertNull(state.exchange.current)
        assertContentEquals(sample("brilliant-diamond.bin"), saveFile.readBytes())
    }
}
