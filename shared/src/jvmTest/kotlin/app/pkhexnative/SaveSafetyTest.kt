package app.pkhexnative

import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.SlotRef
import app.pkhexnative.features.pokemon.EditorState
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.name
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.job
import kotlinx.coroutines.joinAll
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.json.JsonPrimitive
import java.io.File
import java.nio.file.Files
import kotlin.io.path.createTempDirectory
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertContentEquals
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue

/** The Pokémon in the box on screen. */
internal val AppState.pokemon get() = boxes.box!!.slots.mapNotNull { it.pokemon }

/** Exporting, overwriting, recovery and searching, with the real library and real files. */
class SaveSafetyTest {
    private val folder = createTempDirectory("pkhex-native").toFile()
    private val backups = folder.resolve("backups")
    private val original = folder.resolve("main").apply { writeBytes(sample("brilliant-diamond.bin")) }

    @AfterTest
    fun cleanUp() {
        folder.walk().forEach { it.setWritable(true) }
        folder.deleteRecursively()
    }

    private fun CoroutineScope.state(platform: Platform = desktopPlatform(backups.toPath())) =
        AppState(PkhexCore(nativeBridge()), this, platform)

    /** Waits for everything the state has started. */
    private suspend fun CoroutineScope.settle() {
        while (true) coroutineContext.job.children.toList().ifEmpty { return }.joinAll()
    }

    private suspend fun CoroutineScope.delete(state: AppState, index: Int) {
        val slot = state.boxes.box!!.slots.filter { it.pokemon != null }[index]
        state.boxes.delete(slot.at, slot.pokemon!!.name)
        settle()
    }

    private fun EditorState.field(id: String) =
        pokemon!!.let { it.card.sections + it.page?.sections.orEmpty() }.flatMap { it.fields }.single { it.id == id }

    private suspend fun CoroutineScope.openAndDelete(state: AppState) {
        state.open(PlatformFile(original))
        settle()
        delete(state, 1)
        assertTrue(state.save!!.dirty)
    }

    private suspend fun CoroutineScope.edit(state: AppState, slot: Int, nickname: String) {
        state.editor.open(SlotRef.box(0, slot))
        settle()
        state.editor.card.type(state.editor.field("nickname"), nickname)
    }

    @Test
    fun whatIsBeingTypedIsStoredBeforeAnythingElse() = runBlocking<Unit> {
        val state = state()
        state.open(PlatformFile(original))
        settle()
        edit(state, 1, "Bolt")
        assertFalse(state.save!!.dirty)
        state.ifChangesMayBeLost("Close") { error("This has to ask first") }
        settle()
        assertEquals("Discard your changes?", state.prompt!!.title)
        state.declinePrompt()

        state.editor.open(SlotRef.box(0, 0))
        settle()
        assertNull(state.prompt)
        assertEquals("Bolt", state.pokemon[1].nickname)
        assertTrue(state.save!!.dirty)

        val target = folder.resolve("copy")
        edit(state, 1, "Zap")
        state.export { state.exportTo(PlatformFile(target)) }
        settle()
        val again = state()
        again.open(PlatformFile(target))
        settle()
        assertEquals("Zap", again.pokemon[1].nickname)
    }

    @Test
    fun aRefusedValueStaysInTheFieldAndIsNotStored() = runBlocking<Unit> {
        val state = state()
        state.open(PlatformFile(original))
        settle()
        state.editor.open(SlotRef.box(0, 1))
        settle()
        state.editor.showPage("text")
        settle()
        val bytes = state.editor.field("nicknameBytes")
        state.editor.section.type(bytes, "1".repeat(52)) // PKHeX would take this for encrypted data
        state.editor.section.finishTyping()
        settle()
        assertNull(state.prompt)
        assertNotNull(state.editor.section.problem(bytes))
        assertEquals("1".repeat(52), state.editor.section.text(bytes))
        assertFalse(state.save!!.dirty)

        // Undo takes it back, although it is not a step yet.
        assertTrue(state.canUndo)
        state.undo()
        settle()
        assertNull(state.editor.section.problem(bytes))
        assertFalse(state.canUndo)

        // Going on says why it is lost, but only once.
        state.editor.section.type(bytes, "1".repeat(52))
        state.editor.open(SlotRef.box(0, 0))
        settle()
        assertNotNull(state.prompt)
        state.acceptPrompt()
        state.editor.open(SlotRef.box(0, 0))
        settle()
        assertNull(state.prompt)
        assertEquals(SlotRef.box(0, 0), state.editor.pokemon!!.at)
        assertFalse(state.save!!.dirty)
    }

    @Test
    fun theCardFollowsUndoAndRedo() = runBlocking<Unit> {
        val state = state()
        state.open(PlatformFile(original))
        settle()
        edit(state, 1, "Bolt")
        state.editor.card.finishTyping()
        settle()
        assertEquals("Bolt", state.pokemon[1].nickname)

        state.undo()
        settle()
        assertEquals("Sparky", state.editor.pokemon!!.nickname)
        state.redo()
        settle()
        assertEquals("Bolt", state.editor.pokemon!!.nickname)

        // Undo while typing takes back what was typed.
        state.editor.card.type(state.editor.field("nickname"), "Zap")
        state.undo()
        settle()
        assertEquals("Bolt", state.editor.card.text(state.editor.field("nickname")))
        assertEquals("Bolt", state.pokemon[1].nickname)
    }

    @Test
    fun draggingOnlyStoresTheLastPosition() = runBlocking<Unit> {
        val state = state()
        state.open(PlatformFile(original))
        settle()
        state.editor.open(SlotRef.box(0, 1))
        settle()
        val field = state.editor.pokemon!!.card.sections.first { it.title == "Stats" }.table!!.rows[1].cells[2]!!
        fun shown() = state.editor.pokemon!!.card.sections.first { it.title == "Stats" }.table!!.rows[1].let { it.cells[0]!!.value!!.content.toInt() }
        val before = shown()
        for (value in 4..252 step 4) state.editor.preview(field, JsonPrimitive(value))
        settle()
        assertTrue(shown() > before)
        assertFalse(state.save!!.dirty)
        state.editor.drop(field, JsonPrimitive(100))
        settle()
        assertTrue(state.save!!.dirty)
        val after = shown()
        state.undo()
        settle()
        assertEquals(before, shown())
        assertFalse(state.save!!.canUndo)
        state.redo()
        settle()
        assertEquals(after, shown())
    }

    @Test
    fun theNextPokemonIsTheOneInTheNextUsedSlot() = runBlocking<Unit> {
        val state = state()
        state.open(PlatformFile(original))
        settle()
        state.boxes.move(SlotRef.box(0, 1), SlotRef.box(0, 9), copy = true)
        settle()
        state.editor.open(SlotRef.box(0, 0))
        settle()
        val slots = mutableListOf<Int>()
        repeat(3) {
            state.editor.step(1)
            settle()
            slots += state.editor.pokemon!!.at.slot
        }
        state.editor.step(-1)
        settle()
        assertEquals(listOf(1, 9, 0, 9), slots + state.editor.pokemon!!.at.slot)
    }

    @Test
    fun settingsAreKept() = runBlocking<Unit> {
        val file = folder.resolve("app/settings.json")
        val platform = Platform(settings = SettingsFile(PlatformFile(file.parentFile)))
        val state = state(platform)
        settle()
        assertEquals(Settings(), state.settings) // nothing is there yet
        state.change(Settings(partyBelow = true))
        settle()
        assertTrue(state(platform).also { settle() }.settings.partyBelow)

        file.writeText("""{"partyBelow": true, "somethingNew": [1]}""") // from a newer version
        assertTrue(state(platform).also { settle() }.settings.partyBelow)
        for (damaged in listOf("", "{", "[]", """{"partyBelow": 5}""")) {
            file.writeText(damaged)
            assertEquals(Settings(), state(platform).also { settle() }.settings, damaged)
        }
    }

    @Test
    fun overwritingAsksAndKeepsABackup() = runBlocking<Unit> {
        val before = original.readBytes()
        val state = state()
        openAndDelete(state)

        state.overwrite()
        settle()
        assertContentEquals(before, original.readBytes()) // nothing happens before the answer
        state.declinePrompt()
        settle()
        assertContentEquals(before, original.readBytes())

        state.overwrite()
        settle()
        state.acceptPrompt()
        settle()
        assertFalse(state.save!!.dirty)
        assertFalse(before.contentEquals(original.readBytes()))
        val backup = backups.walk().single { it.isFile }
        assertContentEquals(before, backup.readBytes())
        assertTrue(backup.path in state.prompt!!.text)
        assertEquals(setOf("main", "backups"), folder.list()!!.toSet()) // no temporary files

        val again = state()
        again.open(PlatformFile(original))
        settle()
        assertEquals(1, again.pokemon.size)
    }

    @Test
    fun aFailedOverwriteLeavesTheOriginal() = runBlocking<Unit> {
        val before = original.readBytes()
        val state = state()
        openAndDelete(state)
        backups.writeText("in the way") // so the backup folder cannot be created
        state.overwrite()
        settle()
        state.acceptPrompt()
        settle()
        assertEquals("Something went wrong", state.prompt!!.title)
        assertTrue(state.save!!.dirty)
        assertContentEquals(before, original.readBytes())
    }

    @Test
    fun overwritingKeepsLinksAndPermissions() = runBlocking<Unit> {
        val link = folder.resolve("link").toPath()
        Files.createSymbolicLink(link, original.toPath())
        val supportsPosixPermissions =
            "posix" in original.toPath().fileSystem.supportedFileAttributeViews()
        val permissions =
            if (supportsPosixPermissions) Files.getPosixFilePermissions(original.toPath()) else null
        val state = state()
        state.open(PlatformFile(link.toFile()))
        settle()
        delete(state, 0)
        state.overwrite()
        settle()
        state.acceptPrompt()
        settle()
        assertTrue(Files.isSymbolicLink(link))
        assertFalse(sample("brilliant-diamond.bin").contentEquals(original.readBytes()))
        if (permissions != null) {
            assertEquals(permissions, Files.getPosixFilePermissions(original.toPath()))
        }
    }

    @Test
    fun exportingLeavesTheOriginal() = runBlocking<Unit> {
        val before = original.readBytes()
        val state = state()
        openAndDelete(state)
        var suggested: String? = null
        state.export { suggested = it }
        settle()
        assertEquals("main", suggested)
        assertTrue(state.save!!.dirty)

        val target = folder.resolve("copy").apply { writeBytes(ByteArray(before.size * 2)) } // longer than the save
        state.exportTo(PlatformFile(target))
        settle()
        assertFalse(state.save!!.dirty)
        assertEquals(before.size, target.readBytes().size)
        assertContentEquals(before, original.readBytes())
    }

    @Test
    fun exportingOverAFileKeepsABackup() = runBlocking<Unit> {
        val before = original.readBytes()
        val state = state()
        openAndDelete(state)
        state.exportTo(PlatformFile(original))
        settle()
        assertFalse(before.contentEquals(original.readBytes()))
        assertContentEquals(before, backups.walk().single { it.isFile }.readBytes())
    }

    @Test
    fun overwritingLeavesFilesBesideTheSaveAlone() = runBlocking<Unit> {
        val neighbour = folder.resolve("main.new").apply { writeText("mine") }
        val state = state()
        openAndDelete(state)
        state.overwrite()
        settle()
        state.acceptPrompt()
        settle()
        assertFalse(state.save!!.dirty)
        assertEquals("mine", neighbour.readText())
        assertEquals(setOf("main", "main.new", "backups"), folder.list()!!.toSet())
    }

    @Test
    fun asksBeforeLosingChanges() = runBlocking<Unit> {
        val other = folder.resolve("other.sav").apply { writeBytes(sample("black2.sav")) }
        val state = state()
        openAndDelete(state)
        state.open(PlatformFile(other))
        settle()
        assertEquals("Discard your changes?", state.prompt!!.title)
        state.declinePrompt()
        settle()
        assertEquals("main", state.save!!.name)

        state.open(PlatformFile(other))
        settle()
        state.acceptPrompt()
        settle()
        assertEquals("other.sav", state.save!!.name)

        var closed = false
        state.ifChangesMayBeLost("Close") { closed = true }
        settle()
        assertTrue(closed) // nothing to lose any more
    }

    @Test
    fun changesSurviveTheAppBeingClosed() = runBlocking<Unit> {
        val recovery = Recovery(PlatformFile(folder.resolve("recovery")))
        val platform = Platform(recovery = recovery)
        openAndDelete(state(platform))
        assertEquals("main", recovery.find()?.name)

        val next = state(platform)
        next.offerRecovery()
        settle()
        next.acceptPrompt()
        settle()
        assertEquals(1, next.pokemon.size)
        assertTrue(next.save!!.dirty)
        assertFalse(next.canOverwrite)
        assertNotNull(recovery.find())

        next.exportTo(PlatformFile(folder.resolve("copy")))
        settle()
        assertNull(recovery.find())
    }

    @Test
    fun theRecoveryCopyGoesAwayWithTheChanges() = runBlocking<Unit> {
        val recovery = Recovery(PlatformFile(folder.resolve("recovery")))
        val platform = Platform(recovery = recovery)
        val state = state(platform)
        openAndDelete(state)
        state.undo()
        settle()
        assertNull(recovery.find())
        state.redo()
        settle()
        assertNotNull(recovery.find())

        val next = state(platform)
        next.offerRecovery()
        settle()
        next.declinePrompt()
        settle()
        assertNull(recovery.find())
    }

    @Test
    fun findsSavesInFolders() = runBlocking<Unit> {
        folder.resolve("deep/er").mkdirs()
        sample("black2.sav").let { data ->
            folder.resolve("deep/er/black2.sav").writeBytes(data)
            folder.resolve("deep/black2.bak").writeBytes(data) // backups are left out
            folder.resolve("deep/junk.sav").writeBytes(ByteArray(data.size))
        }
        folder.resolve("notes.txt").writeText("hello")
        Files.createSymbolicLink(folder.resolve("deep/loop").toPath(), folder.toPath())

        val state = state()
        state.findSaves(PlatformFile(folder))
        settle()
        val search = state.search!!
        assertFalse(search.running)
        assertEquals(setOf("main", "black2.sav"), search.saves.map { it.file.name }.toSet())
        assertEquals(setOf("Ash"), search.saves.map { it.preview.trainerName }.toSet())

        state.open(search.saves.first().file)
        settle()
        assertNull(state.search)
        assertNotNull(state.save)
    }

    @Test
    fun anUnknownFileCanBeOpenedByChoosingTheGame() = runBlocking<Unit> {
        val state = state()
        val unknown = File(folder, "unknown.sav").apply { writeBytes(ByteArray(0x80000) { if (it == 5) 1 else 0 }) }
        state.open(PlatformFile(unknown))
        settle()
        state.acceptPrompt()
        settle()
        state.answer(state.question!!.question.options.single { it.label == "Platinum" }.id)
        settle()
        assertEquals("Platinum", state.save!!.game)
    }
}
