package app.pkhexnative

import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.SlotRef
import app.pkhexnative.ui.Sprites
import io.github.vinceglb.filekit.PlatformFile
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.job
import kotlinx.coroutines.joinAll
import kotlinx.coroutines.runBlocking
import java.io.File
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue

/** Moving Pokémon and boxes while the editor is open, with the real library. */
class BoxStateTest {
    private val file = File.createTempFile("main", "").apply { writeBytes(sample("brilliant-diamond.bin")) }

    @AfterTest
    fun cleanUp() {
        file.delete()
    }

    private fun box(box: Int, slot: Int) = SlotRef.box(box, slot)

    private suspend fun CoroutineScope.settle() {
        while (true) coroutineContext.job.children.toList().ifEmpty { return }.joinAll()
    }

    private fun withSave(test: suspend CoroutineScope.(AppState) -> Unit) = runBlocking<Unit> {
        val state = AppState(PkhexCore(nativeBridge()), this)
        state.open(PlatformFile(file))
        settle()
        test(state)
    }

    @Test
    fun theEditorStaysWithItsPokemon() = withSave { state ->
        state.editor.open(box(0, 1))
        settle()
        for ((from, to, expected) in listOf(
            Triple(box(0, 1), box(3, 4), box(3, 4)), // itself, to another box
            Triple(box(0, 0), box(3, 4), box(0, 0)), // another one trades places with it
            Triple(box(0, 0), SlotRef("party", 0, 5), SlotRef("party", 0, 0)), // the party has no gaps
            Triple(SlotRef("party", 0, 0), box(0, 0), null), // but it cannot be empty
        )) {
            state.boxes.move(from, to)
            settle()
            if (expected == null) {
                assertTrue("at least one" in state.prompt!!.text)
                state.acceptPrompt()
            } else {
                assertNull(state.prompt)
                assertEquals(expected, state.editor.pokemon!!.at)
            }
            assertEquals("Sparky", state.editor.pokemon!!.nickname)
        }

        // A copy does not take the editor along.
        state.boxes.move(SlotRef("party", 0, 0), box(5, 0), copy = true)
        settle()
        assertEquals("party", state.editor.pokemon!!.at.area)
        assertEquals(5, state.boxes.box!!.index)
        assertEquals("Sparky", state.pokemon.single().nickname)
    }

    @Test
    fun theEditorStaysWithItsPokemonWhenBoxesMove() = withSave { state ->
        state.editor.open(box(0, 1))
        settle()
        for ((from, to, expected) in listOf(Triple(0, 4, 4), Triple(2, 6, 3), Triple(9, 1, 4), Triple(7, 8, 4))) {
            state.boxes.moveBox(from, to)
            settle()
            assertEquals(box(expected, 1), state.editor.pokemon!!.at)
            assertEquals("Sparky", state.editor.pokemon!!.nickname)
            assertEquals(to, state.boxes.box!!.index)
        }
    }

    @Test
    fun movingStoresWhatIsBeingTypedAndSaysWhatHappened() = withSave { state ->
        state.editor.open(box(0, 1))
        settle()
        val nickname = state.editor.pokemon!!.card.sections.flatMap { it.fields }.single { it.id == "nickname" }
        state.editor.card.type(nickname, "Bolt")
        state.boxes.move(box(0, 1), box(0, 5))
        settle()
        assertNull(state.prompt)
        assertEquals("Bolt is now in Box 1, slot 6.", state.notice!!.text)
        assertEquals(box(0, 5), state.editor.pokemon!!.at)
        assertEquals("Bolt", state.boxes.box!!.slots[5].pokemon!!.nickname)

        // The offer to undo is gone once it would take back something else.
        state.undo()
        settle()
        assertNull(state.notice)
        assertEquals("Bolt", state.boxes.box!!.slots[1].pokemon!!.nickname)
    }

    @Test
    fun deletingLeavesAnEmptySlotOnTheCard() = withSave { state ->
        state.editor.open(box(0, 1))
        settle()
        state.boxes.delete(box(0, 1), "Sparky")
        settle()
        assertEquals("Sparky was deleted.", state.notice!!.text)
        assertTrue(state.editor.pokemon!!.isNew)
        state.undo()
        settle()
        assertEquals("Sparky", state.editor.pokemon!!.nickname)
        state.boxes.delete(box(0, 1), "Sparky", close = true)
        settle()
        assertNull(state.editor.pokemon)
    }

    @Test
    fun allBoxesAreReadWhenNeededAndAgainAfterChanges() = withSave { state ->
        state.boxes.need(0)
        state.boxes.need(39)
        settle()
        assertEquals(2, state.boxes.peek(0)!!.slots.count { it.pokemon != null })
        assertEquals(0, state.boxes.peek(39)!!.slots.count { it.pokemon != null })
        assertNull(state.boxes.peek(1))
        assertEquals(0, state.boxes.box!!.index)

        val revision = state.boxes.revision
        state.boxes.move(box(0, 0), box(39, 29))
        settle()
        assertTrue(state.boxes.revision > revision)
        state.boxes.need(39)
        settle()
        assertNotNull(state.boxes.peek(39)!!.slots[29].pokemon)
    }

    @Test
    fun aPokemonWithoutAPictureShowsAnotherOneOfItsSpecies() {
        assertEquals(listOf("25-1s", "25-1", "25s", "25"), Sprites.fallbacks("25-1s"))
        assertEquals(listOf("906s", "906"), Sprites.fallbacks("906s"))
        assertEquals(listOf("3-gmax", "3"), Sprites.fallbacks("3-gmax"))
    }
}
