package app.pkhexnative

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextReplacement
import java.io.RandomAccessFile
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlinx.serialization.json.JsonPrimitive

/** The three layouts, opening and exporting, undo, and what the app remembers. */
@OptIn(ExperimentalTestApi::class)
class AppContentTest : ScreenTest() {
    @Test
    fun aWideWindowHasTheListTheBoxAndThePokemon() = runScreenTest {
        start(DESKTOP)
        onNodeWithText("Choose a Pokémon", substring = true).assertIsDisplayed()
        choose("Slot 2:")
        slot("Slot 2: Sparky").assertIsSelected()
        onNodeWithText("Boxes").assertIsSelected()
        for (text in listOf("Items", "Pokédex", "This file", "Stats", "Moves")) onNodeWithText(text).assertInside(DESKTOP)
        onNodeWithText("More").assertDoesNotExist()

        // The Pokémon stays while looking through the boxes.
        press("Next box")
        assertEquals(1, state.boxes.box!!.index)
        assertEquals("Sparky", state.editor.pokemon!!.nickname)

        // The list stays in every editor and marks it.
        click("Items")
        onNode(hasText("Items") and hasClickAction() and hasText("Key items").not()).let { assertEquals("items", state.forms.current!!.editor) }
        for (text in listOf("Boxes", "Pokédex", "This file")) onNodeWithText(text).assertInside(DESKTOP)
        click("This file")
        onNodeWithText("Open save").assertIsDisplayed()
        onNodeWithText("This file").assertIsSelected()
        click("Boxes")
        assertEquals("Sparky", state.editor.pokemon!!.nickname)
    }

    @Test
    fun aMediumWindowHasTheBarAndThePokemon() = runScreenTest {
        start(TABLET)
        choose("Slot 2:")
        for (text in listOf("Boxes", "Items", "Trainer", "More", "Stats")) onNodeWithText(text).assertInside(TABLET)
        slot("Slot 1:").assertIsDisplayed()
        state.edit("pokedex")
        settle()
        for (text in listOf("Undo", "Redo", "Back")) onNodeWithContentDescription(text).assertIsDisplayed()
        onNodeWithText("Export").assertIsDisplayed()
    }

    @Test
    fun aPhoneShowsOneThingAtATime() = runScreenTest {
        start(PHONE)
        for (text in listOf("Boxes", "Items", "Trainer", "More")) onNodeWithText(text).assertInside(PHONE)
        choose("Slot 2:")
        onNodeWithText("Boxes").assertDoesNotExist()
        onNodeWithText("Box 1, slot 2").assertIsDisplayed()
        press("Back")
        assertNull(state.editor.pokemon)

        click("Trainer")
        assertEquals("trainer", state.forms.current!!.editor)
        onNodeWithContentDescription("Back").assertDoesNotExist()
        click("More")
        onNodeWithText("Which Pokémon were seen and caught").assertIsDisplayed()
        onNodeWithText("Find something to edit").performTextReplacement("records")
        settle()
        click("Misc Edits")
        assertEquals("misc", state.forms.current!!.editor)
        onNodeWithText("More").assertIsSelected()
        press("Back")
        assertEquals(Place.More, state.place)
        onNodeWithText("This file").performScrollTo()
        click("This file")
        onNodeWithText("Open save").assertIsDisplayed()
        press("Back")
        onNodeWithText("More").let { assertEquals(Place.More, state.place) }
    }

    @Test
    fun aSaveWithoutBagHasNoItemsInTheBar() = runScreenTest {
        start(PHONE, "battle-revolution.bin")
        val ids = state.forms.available.editors.map { it.id }
        for ((id, text) in listOf("items" to "Items", "trainer" to "Trainer")) {
            assertEquals(id in ids, onAllNodesWithText(text).fetchSemanticsNodes().isNotEmpty(), text)
        }
        onNodeWithText("More").assertIsDisplayed()
    }

    @Test
    fun showsAnErrorAndKeepsWorking() = runScreenTest {
        launch()
        open(ByteArray(1000))
        waitFor("only contains zeros")
        click("Cancel")
        assertNull(state.prompt)
        open(sample("brilliant-diamond.bin"))
        waitFor("Sparky")
        open(ByteArray(0))
        waitFor("not a Pokémon save")
        click("Cancel")
        click("Boxes")
        slot("Slot 2: Sparky").assertIsDisplayed()
    }

    @Test
    fun refusesHugeFilesWithoutReadingThem() = runScreenTest {
        launch()
        picked = listOf(folder.resolve("huge"))
        RandomAccessFile(picked.single(), "rw").use { it.setLength(MAX_SAVE_BYTES + 1) } // takes no disk space
        click("Open save")
        waitFor("too large")
    }

    @Test
    fun changesAreExportedAndAreNotLostWithoutAsking() = runScreenTest {
        start(PHONE)
        onNodeWithContentDescription("Undo").assertIsNotEnabled()
        choose("Slot 2:")
        click("Delete")
        waitFor("Not exported yet")
        assertEquals(1, state.pokemon.size)
        press("Undo")
        onNodeWithText("Not exported yet").assertDoesNotExist()
        assertEquals(2, state.pokemon.size)
        press("Redo")
        waitFor("Not exported yet")

        open(sample("black2.sav"))
        waitFor("Discard your changes?")
        screenshot("discard")
        click("Cancel")
        press("Back")
        click("Export")
        waitFor("Your changes are in exported-main")
        if (state.prompt != null) click("OK")
        onNodeWithText("Not exported yet").assertDoesNotExist()
        assertTrue(folder.resolve("exported-main").exists())
        open(sample("black2.sav"))
        assertNull(state.prompt)
    }

    @Test
    fun undoWorksForWhatIsBeingTypedToo() = runScreenTest {
        start(DESKTOP)
        click("Trainer Info")
        onNodeWithContentDescription("Undo").assertIsNotEnabled()
        onNodeWithContentDescription("Money").performTextReplacement("1234")
        onNodeWithContentDescription("Undo").assertIsEnabled()
        press("Undo")
        assertEquals("0", state.forms.form.text(state.forms.current!!.page.sections.flatMap { it.fields }.first { it.label == "Money" }))
        assertTrue(!state.save!!.dirty)
    }

    @Test
    fun thePlaceOfThePartyIsRemembered() {
        runScreenTest {
            start(PHONE)
            assertTrue(top("Party 1:") < top("Slot 1:"))
            press("Box menu")
            screenshot("box-menu")
            click("Move party below")
            assertTrue(top("Party 1:") > top("Slot 30:"))
            slot("Party 1:").assertInside(PHONE)
            screenshot("party-below")
            press("Box menu")
            onNodeWithText("Move party above").assertIsDisplayed()
        }
        // After a restart, with another save
        runScreenTest {
            start(PHONE, "brilliant-diamond.bin")
            assertTrue(top("Party 1:") > top("Slot 30:"))
            press("Box menu")
            click("Move party above")
            assertTrue(top("Party 1:") < top("Slot 1:"))
        }
    }

    private fun androidx.compose.ui.test.ComposeUiTest.top(description: String) =
        onNode(hasContentDescription(description, substring = true)).fetchSemanticsNode().positionInRoot.y

    @Test
    fun listsSavesInAFolder() = runScreenTest {
        folder.resolve("black2.sav").writeBytes(sample("black2.sav"))
        launch(PHONE)
        click("Find saves in a folder")
        waitFor("Black 2 · Ash")
        screenshot("found")
        onAllNodesWithText("Black 2 · Ash", substring = true).onLast().assertIsDisplayed()
        click(onAllNodesWithText("Black 2 · Ash", substring = true).onLast().fetchSemanticsNode().config[androidx.compose.ui.semantics.SemanticsProperties.Text].first().text)
        waitFor("Sparky")
        assertNotNull(state.save)
    }

    @Test
    fun aNoticeGoesAwayByItself() = runScreenTest {
        start(DESKTOP)
        state.editor.open(app.pkhexnative.core.SlotRef.box(0, 1))
        settle()
        state.boxes.delete(app.pkhexnative.core.SlotRef.box(0, 1), "Sparky")
        waitFor("Sparky was deleted.")
        settle()
        mainClock.advanceTimeBy(10_000)
        waitForIdle()
        onNodeWithText("Sparky was deleted.").assertDoesNotExist()
        assertEquals(JsonPrimitive(1), JsonPrimitive(state.pokemon.size))
    }
}
