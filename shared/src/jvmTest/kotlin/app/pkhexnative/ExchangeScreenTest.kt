package app.pkhexnative

import androidx.compose.foundation.layout.Box
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performMouseInput
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.rightClick
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.test.assertTrue

private const val TEAM = """Garchomp @ Choice Scarf
Ability: Rough Skin
EVs: 252 Atk / 4 SpD / 252 Spe
Jolly Nature
- Earthquake
- Outrage

Miraidon @ Life Orb
Ability: Hadron Engine
- Electro Drift
"""

/** The dialogs for importing and exporting, with the mouse and with touch. */
@OptIn(ExperimentalTestApi::class)
class ExchangeScreenTest : ScreenTest() {
    @Test
    fun aTeamIsPastedAndReviewed() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        press("Box menu")
        click("Import Pokémon")
        onNodeWithText("Showdown text").performTextReplacement(TEAM)
        screenshot("import")
        click("Read text")
        waitFor("Import 1 Pokémon?")
        screenshot("import-review")
        click("Cleared boxes")
        waitFor("This first deletes")
        click("Empty slots")
        click("Import 1")
        waitFor("1 Pokémon imported.")
        waitUntil(timeoutMillis = 30_000) { onAllNodes(hasContentDescription("Slot 3: Garchomp", substring = true)).fetchSemanticsNodes().isNotEmpty() }
    }

    @Test
    fun aPokemonIsExportedFromItsMenuAndImportedIntoASlot() = runScreenTest {
        start(DESKTOP, "brilliant-diamond.bin")
        slot("Slot 2:").performMouseInput { rightClick() }
        click("Export")
        waitFor("Export Sparky")
        screenshot("export")
        click("QR code")
        waitFor("Save picture")
        mainClock.advanceTimeBy(1000)
        waitForIdle()
        assertNull(state.boxes.preview) // it would cover the dialog
        screenshot("qr")
        click("Save picture")
        click("OK")
        assertNull(state.exchange.current)

        slot("Slot 9:").performMouseInput { rightClick() }
        click("Import a Pokémon")
        click("Choose a picture of a QR code")
        waitUntil(timeoutMillis = 30_000) { state.editor.pokemon != null }
        assertEquals(8, state.editor.pokemon!!.at.slot)
        assertEquals("Sparky", state.editor.pokemon!!.nickname)
        settle()
        assertEquals("Sparky", state.boxes.box!!.slots[8].pokemon!!.nickname)
    }

    @Test
    fun boxesAreExported() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        press("Box menu")
        click("Export boxes")
        click("All boxes")
        click("Number and name")
        screenshot("export-boxes")
        onNodeWithText("Save to a folder").performScrollTo().performClick()
        waitFor("2 Pokémon saved")
        click("OK")
        assertEquals(2, folder.resolve("dump").walk().count { it.isFile })

        press("Box menu")
        click("Export boxes")
        onNodeWithText("Showdown sets").performScrollTo().performClick()
        waitFor("Copy")
        screenshot("showdown")
        assertTrue(onAllNodes(hasText("Sparky", substring = true)).fetchSemanticsNodes().isNotEmpty())
    }

    @Test
    fun aSetChangesOrReplacesThePokemonOnTheCard() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        choose("Slot 2:")
        click("Replace")
        screenshot("replace")
        onNodeWithText("Showdown text").performTextReplacement(TEAM.substringBefore("\n\n"))
        click("Keep what the set does not say")
        click("Use the set")
        waitUntil(timeoutMillis = 30_000) { state.editor.pokemon!!.species == "Garchomp" }
        settle()
        assertNull(state.exchange.current)
        assertEquals("Garchomp", state.boxes.box!!.slots[1].pokemon!!.species)
        press("Undo")
        assertEquals("Pikachu", state.editor.pokemon!!.species)
    }

    @Test
    fun aSetFillsAnEmptySlot() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        choose("Slot 5: empty")
        click("Paste a Showdown set")
        screenshot("paste")
        onNodeWithText("Showdown text").performTextReplacement(TEAM.substringBefore("\n\n"))
        click("Create")
        waitFor("Garchomp is now in Box 1, slot 5.")
        assertEquals("Garchomp", state.editor.pokemon!!.species)
    }
}
