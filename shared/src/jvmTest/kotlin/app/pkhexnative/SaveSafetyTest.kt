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
        state.editor.open(SlotRef.box(0, state.boxes.box!!.slots.filter { it.pokemon != null }[index].at.slot))
        settle()
        state.editor.delete()
        settle()
    }

    private fun EditorState.field(id: String) = pokemon!!.page.sections.flatMap { it.fields }.single { it.id == id }

    private suspend fun CoroutineScope.openAndDelete(state: AppState) {
        state.open(PlatformFile(original))
        settle()
        delete(state, 1)
        assertTrue(state.save!!.dirty)
    }

    private suspend fun CoroutineScope.edit(state: AppState, slot: Int, nickname: String) {
        state.editor.open(SlotRef.box(0, slot))
        settle()
        state.editor.type(state.editor.field("nickname"), nickname)
    }

    @Test
    fun unfinishedEditsAreNotLostWithoutAsking() = runBlocking<Unit> {
        val state = state()
        state.open(PlatformFile(original))
        settle()
        edit(state, 1, "Bolt")
        assertFalse(state.save!!.dirty)

        state.editor.open(SlotRef.box(0, 0))
        settle()
        assertEquals("Discard the changes to Sparky?", state.prompt!!.title)
        state.declinePrompt()
        settle()
        assertEquals("Bolt", state.editor.text(state.editor.field("nickname")))

        state.open(PlatformFile(original))
        settle()
        assertEquals("Discard your changes?", state.prompt!!.title)
        state.declinePrompt()

        state.editor.close()
        settle()
        state.acceptPrompt()
        settle()
        assertNull(state.editor.pokemon)
        assertEquals("Sparky", state.pokemon[1].nickname)
    }

    @Test
    fun exportingOffersToIncludeTheEditedPokemon() = runBlocking<Unit> {
        val target = folder.resolve("copy")
        val state = state()
        state.open(PlatformFile(original))
        settle()
        edit(state, 1, "Bolt")
        state.export { state.exportTo(PlatformFile(target)) }
        settle()
        assertEquals("Include the changes to Sparky?", state.prompt!!.title)
        assertFalse(target.exists())
        state.acceptPrompt()
        settle()

        val again = state()
        again.open(PlatformFile(target))
        settle()
        assertEquals("Bolt", again.pokemon[1].nickname)
    }

    @Test
    fun aRefusedTextStaysInTheFieldAndIsNotStored() = runBlocking<Unit> {
        val state = state()
        state.open(PlatformFile(original))
        settle()
        state.editor.open(SlotRef.box(0, 1))
        settle()
        state.editor.showPage("text")
        settle()
        val bytes = state.editor.field("nicknameBytes")
        state.editor.type(bytes, "1".repeat(52)) // PKHeX would take this for encrypted data
        state.editor.finishTyping()
        settle()
        assertNull(state.prompt)
        assertNotNull(state.editor.problem(bytes))
        assertEquals("1".repeat(52), state.editor.text(bytes))

        state.editor.store()
        settle()
        assertNotNull(state.prompt)
        assertFalse(state.save!!.dirty)
        assertEquals("Sparky", state.pokemon[1].nickname)
    }

    @Test
    fun theEditorFollowsUndoAndRedo() = runBlocking<Unit> {
        val state = state()
        state.open(PlatformFile(original))
        settle()
        edit(state, 1, "Bolt")
        state.editor.store() // also applies what was typed
        settle()
        assertEquals("Bolt", state.pokemon[1].nickname)
        assertFalse(state.editor.hasChanges)

        state.undo()
        settle()
        assertEquals("Sparky", state.editor.pokemon!!.nickname)
        state.redo()
        settle()
        assertEquals("Bolt", state.editor.pokemon!!.nickname)

        // An unfinished edit stays.
        state.editor.type(state.editor.field("nickname"), "Zap")
        state.undo()
        settle()
        assertEquals("Zap", state.editor.text(state.editor.field("nickname")))
        assertEquals("Sparky", state.pokemon[1].nickname)
    }

    @Test
    fun unfinishedEditsSurviveTheAppBeingClosed() = runBlocking<Unit> {
        val recovery = Recovery(PlatformFile(folder.resolve("recovery")))
        val platform = Platform(recovery = recovery)
        val state = state(platform)
        state.open(PlatformFile(original))
        settle()
        edit(state, 1, "Bolt")
        state.editor.finishTyping()
        settle()
        assertNotNull(recovery.find())

        val next = state(platform)
        next.offerRecovery()
        settle()
        next.acceptPrompt()
        settle()
        assertEquals("Bolt", next.pokemon[1].nickname)

        state.editor.close()
        settle()
        state.acceptPrompt()
        settle()
        assertNull(recovery.find())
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
