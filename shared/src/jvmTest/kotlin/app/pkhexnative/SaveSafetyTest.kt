package app.pkhexnative

import app.pkhexnative.core.PkhexCore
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

    private suspend fun CoroutineScope.openAndDelete(state: AppState) {
        state.open(PlatformFile(original))
        settle()
        state.delete(state.box!!.pokemon[1])
        settle()
        assertTrue(state.save!!.dirty)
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
        assertEquals(1, again.box!!.pokemon.size)
    }

    @Test
    fun aFailedOverwriteLeavesTheOriginal() = runBlocking<Unit> {
        val before = original.readBytes()
        val state = state()
        openAndDelete(state)
        backups.writeText("in the way") // so the backup folder cannot be created
        state.overwrite()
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
        val permissions = Files.getPosixFilePermissions(original.toPath())
        val state = state()
        state.open(PlatformFile(link.toFile()))
        settle()
        state.delete(state.box!!.pokemon[0])
        state.overwrite()
        state.acceptPrompt()
        settle()
        assertTrue(Files.isSymbolicLink(link))
        assertFalse(sample("brilliant-diamond.bin").contentEquals(original.readBytes()))
        assertEquals(permissions, Files.getPosixFilePermissions(original.toPath()))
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
        assertEquals(1, next.box!!.pokemon.size)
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
