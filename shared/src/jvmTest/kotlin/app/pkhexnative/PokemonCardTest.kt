package app.pkhexnative

import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertTextEquals
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performImeAction
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeLeft
import androidx.compose.ui.test.swipeRight
import androidx.compose.ui.unit.Density
import app.pkhexnative.core.PokemonChange
import app.pkhexnative.core.PokemonFix
import app.pkhexnative.core.SlotRef
import app.pkhexnative.features.pokemon.FixDialog
import app.pkhexnative.ui.AppTheme
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlinx.serialization.json.JsonPrimitive

/** One card shows and changes a whole Pokémon. */
@OptIn(ExperimentalTestApi::class)
class PokemonCardTest : ScreenTest() {
    private fun stats() = state.editor.pokemon!!.card.sections.first { it.title == "Stats" }.table!!
    private fun total(row: Int) = stats().rows[row].cells[0]!!.value!!.content.toInt()
    private fun ev(row: Int) = stats().rows[row].cells[2]!!.value!!.content.toInt()
    private fun ComposeUiTest.slider(label: String) =
        onNode(hasContentDescription(label) and SemanticsMatcher("is a slider") {
            it.config.getOrElse(SemanticsProperties.ProgressBarRangeInfo) { ProgressBarRangeInfo.Indeterminate } != ProgressBarRangeInfo.Indeterminate
        })
    private fun ComposeUiTest.number(label: String) = onNode(hasContentDescription(label) and hasSetTextAction())

    @Test
    fun everythingIsOnOnePage() = runScreenTest {
        val size = DESKTOP
        start(size, "brilliant-diamond.bin")
        // With a problem, because its text and button need the most room.
        state.editor.open(SlotRef.box(0, 0))
        settle()
        state.editor.card.set(state.editor.pokemon!!.card.sections.first { it.title == "Moves" }.table!!.rows[0].cells[0]!!, JsonPrimitive(150))
        settle()
        assertNotNull(state.editor.pokemon!!.issue)
        for (text in listOf("Bulbasaur", "Level 16", "Grass", "Nature", "Ability", "Held item", "Species", "Stats", "Moves", "Delete")) {
            onAllNodes(hasText(text)).onLast().assertInside(size)
        }
        for (label in listOf("Move 1", "Move 4")) onNodeWithContentDescription(label).assertInside(size)
    }

    @Test
    fun aPhoneShowsItDownToTheLastStat() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        choose("Slot 2:")
        for (text in listOf("Sparky", "Level 50", "Electric", "Nature", "Species", "Stats", "Move", "Copy", "Replace", "Export", "Delete")) {
            onNodeWithText(text).assertInside(PHONE)
        }
        number(stats().rows.last().cells[2]!!.label).assertInside(PHONE)
    }

    @Test
    fun valuesAreChangedWhereTheyAre() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        choose("Slot 2:")
        press("Nickname")
        onNode(hasSetTextAction() and hasText("Sparky")).performTextReplacement("Bolt")
        screenshot("card-nickname")
        click("OK")
        assertEquals("Bolt", state.pokemon[1].nickname)

        press("Level")
        screenshot("card-level")
        onNode(hasSetTextAction() and hasText("50")).performTextReplacement("61")
        click("OK")
        assertEquals(61, state.pokemon[1].level)

        // A long list can be searched.
        click("Species")
        onNodeWithText("Search").performTextInput("raich")
        settle()
        screenshot("picker")
        click("Raichu")
        assertEquals("Raichu", state.editor.pokemon!!.species)

        // Moves that it can learn are marked.
        onAllNodes(hasScrollToNodeAction()).onLast().performScrollToNode(hasContentDescription("Move 1"))
        press("Move 1")
        waitUntil("moves are marked", 30_000) { onAllNodes(hasText("Legal")).fetchSemanticsNodes().size > 2 }
        screenshot("picker-moves")
        click("Cancel")

        // All of it can be undone, one by one.
        repeat(3) { press("Undo") }
        assertEquals("Sparky", state.editor.pokemon!!.nickname)
        assertFalse(state.save!!.dirty)
    }

    @Test
    fun aSliderChangesAStatWhileItMoves() = runScreenTest {
        start(DESKTOP)
        choose("Slot 2:")
        val before = total(1)
        val attack = slider(stats().rows[1].cells[2]!!.label)
        attack.performTouchInput {
            down(Offset(20f, height / 2f))
            moveTo(Offset(width * 0.5f, height / 2f))
            moveTo(Offset(width + 30f, height / 2f))
        }
        waitForIdle()
        waitUntil("the total follows", 30_000) { total(1) > before }
        assertFalse(state.save!!.dirty)
        attack.performTouchInput { up() }
        settle()
        assertEquals(255, ev(1)) // the limit before generation 6
        assertTrue(state.save!!.dirty)
        screenshot("card-ev")

        // The limit of all EVs together stops a slider, but not the keyboard.
        for (row in listOf(2, 3)) {
            slider(stats().rows[row].cells[2]!!.label).performTouchInput {
                down(Offset(20f, height / 2f))
                moveTo(Offset(width + 30f, height / 2f))
                up()
            }
            settle()
        }
        assertEquals(listOf(255, 255, 0), (1..3).map(::ev))
        onNodeWithText("510 of 510 EVs used").assertIsDisplayed()
        number(stats().rows[3].cells[2]!!.label).performTextReplacement("100")
        number(stats().rows[3].cells[2]!!.label).performImeAction()
        settle()
        assertEquals(100, ev(3))
        onNodeWithText("610 of 510 EVs used").assertIsDisplayed()
        repeat(4) { press("Undo") }
        assertFalse(state.save!!.dirty)
        assertEquals(before, total(1))

        click("IVs")
        number(stats().rows[1].cells[1]!!.label).performTextReplacement("31")
        number(stats().rows[1].cells[1]!!.label).performImeAction()
        settle()
        assertEquals("31", stats().rows[1].cells[1]!!.value!!.content)
    }

    /** Opens a legal Pokémon and gives it a move that it cannot learn. */
    private fun ComposeUiTest.breakMove() {
        state.editor.open(SlotRef.box(0, 0))
        settle()
        state.editor.card.set(state.editor.pokemon!!.card.sections.first { it.title == "Moves" }.table!!.rows[0].cells[0]!!, JsonPrimitive(150)) // Splash
        settle()
    }

    @Test
    fun aProblemIsFixedInOneStep() = runScreenTest {
        start(DESKTOP, "brilliant-diamond.bin")
        breakMove()
        val issue = assertNotNull(state.editor.pokemon!!.issue)
        onNodeWithText(issue.text).assertInside(DESKTOP)
        screenshot("card-issue")

        // It shows what would change, and nothing changes yet.
        val broken = state.editor.pokemon
        click("Fix")
        waitFor("Make it legal?")
        waitFor("Move: Splash to ")
        screenshot("card-fix")
        click("Cancel")
        assertEquals(broken, state.editor.pokemon)
        onNodeWithText("Make it legal?").assertDoesNotExist()

        click("Fix")
        waitFor("Make it legal?")
        click("Change")
        assertTrue(state.editor.pokemon!!.legal, state.editor.pokemon!!.issue?.text)
        waitFor("${state.editor.pokemon!!.name} is legal now.")
        click("Undo")
        assertFalse(state.editor.pokemon!!.legal)
        assertEquals(broken, state.editor.pokemon)

        // The whole report is one tap away.
        onNode(hasText("problem", substring = true) and hasText(issue.text).not()).performClick()
        settle()
        assertEquals("legality", state.editor.pokemon!!.page!!.id)
    }

    @Test
    fun aSearchThatWasClosedShowsNothing() = runScreenTest {
        start(DESKTOP, "brilliant-diamond.bin")
        breakMove()
        state.editor.findFix()
        assertNotNull(state.editor.fixing)
        state.editor.closeFix()
        settle()
        assertNull(state.editor.fixing)
        assertFalse(state.editor.pokemon!!.legal)
    }

    @Test
    fun whatWouldChangeIsReadableEverywhere() {
        val changes = listOf(PokemonChange("Shiny", "Yes", "No", important = true), PokemonChange("Trainer", "Ash (12345/54321)", "Misty (00001/00002)", important = true)) +
                List(30) { PokemonChange("Met at", "a mysterious place that is far away $it", "Route 201") }
        val looks = mapOf(
            "changes" to PokemonFix(changes),
            "nothing" to PokemonFix(emptyList(), "Unable to match an encounter from origin game."),
            "running" to null,
        )
        for (dark in listOf(false, true)) for (scale in listOf(1f, 1.3f)) for ((name, found) in looks) runScreenTest {
            var applied = 0
            var closed = 0
            setContent {
                CompositionLocalProvider(LocalDensity provides Density(LocalDensity.current.density, scale)) {
                    AppTheme(dark) { FixDialog(found, { applied++ }, { closed++ }) }
                }
            }
            if (found == null) mainClock.autoAdvance = false // the circle turns forever
            else screenshot("fix-$name-${if (dark) "dark" else "light"}${if (scale > 1) "-large" else ""}")
            when (name) {
                "changes" -> {
                    onNode(hasText("Shiny: Yes to No") and hasContentDescription("Important")).assertIsDisplayed()
                    onNodeWithText("Change").performClick()
                    assertEquals(1 to 0, applied to closed)
                }
                "nothing" -> {
                    onNodeWithText("Unable to match an encounter from origin game.", substring = true).assertIsDisplayed()
                    onNodeWithText("Change").assertDoesNotExist()
                    onNodeWithText("Close").performClick()
                    assertEquals(0 to 1, applied to closed)
                }
                else -> {
                    onNodeWithText("Looking for a solution").assertIsDisplayed()
                    onNodeWithText("Cancel").performClick()
                    assertEquals(0 to 1, applied to closed)
                }
            }
        }
    }

    @Test
    fun sectionsFoldOpenOneAtATime() = runScreenTest {
        start(PHONE)
        choose("Slot 2:")
        val pages = state.editor.pokemon!!.pages.filter { it.parent == null }
        assertTrue(pages.all { !it.summary.isNullOrBlank() }, pages.filter { it.summary.isNullOrBlank() }.joinToString { it.title })
        for (page in pages.take(3)) {
            onAllNodes(hasScrollToNodeAction()).onLast().performScrollToNode(hasText(page.title) and hasText(page.summary!!))
            click(page.title)
            assertEquals(page.id, state.editor.pokemon!!.page!!.id)
        }
        val open = pages[2]
        onAllNodes(hasScrollToNodeAction()).onLast().performScrollToNode(hasText(open.title))
        click(open.title)
        assertNull(state.editor.pokemon!!.page)
        onNodeWithText("Something else").assertDoesNotExist()
    }

    @Test
    fun arrowsAndSwipesLeadToTheNextPokemon() = runScreenTest {
        start(PHONE)
        choose("Slot 2:")
        press("Next Pokémon")
        assertEquals(0, state.editor.pokemon!!.at.slot)
        press("Previous Pokémon")
        assertEquals(1, state.editor.pokemon!!.at.slot)
        onNodeWithText("Electric").performTouchInput { swipeLeft(startX = 100f, endX = -100f) }
        settle()
        assertEquals(0, state.editor.pokemon!!.at.slot)
        onNodeWithText("Level 10").performTouchInput { swipeRight(startX = 0f, endX = 200f) }
        settle()
        assertEquals(1, state.editor.pokemon!!.at.slot)
    }

    @Test
    fun aRefusedValueSaysWhyAtTheField() = runScreenTest {
        start(DESKTOP)
        state.editor.open(SlotRef.box(0, 1))
        settle()
        state.editor.showPage("text")
        settle()
        val label = state.editor.pokemon!!.page!!.sections.flatMap { it.fields }.first { it.id == "nicknameBytes" }.label
        onAllNodes(hasScrollToNodeAction()).onLast().performScrollToNode(hasContentDescription(label))
        val bytes = onAllNodes(hasContentDescription(label) and hasSetTextAction()).onFirst()
        // The field takes no more than it can hold, so this is for what PKHeX itself refuses.
        val field = state.editor.pokemon!!.page!!.sections.flatMap { it.fields }.first { it.id == "nicknameBytes" }
        bytes.performClick()
        state.editor.section.type(field, "1".repeat(52))
        bytes.performImeAction()
        settle()
        assertNull(state.prompt)
        screenshot("card-refused")
        val problem = state.editor.section.problem(field)
        onNodeWithText(assertNotNull(problem)).assertIsDisplayed()
        assertFalse(state.save!!.dirty)
    }

    @Test
    fun anEmptySlotOffersThreeWaysToFillIt() = runScreenTest {
        start(PHONE)
        choose("Slot 4: empty")
        assertEquals(SlotRef.box(0, 3), state.editor.pokemon!!.at)
        for (text in listOf("Import a file", "Paste a Showdown set")) onNodeWithText(text).assertIsDisplayed()

        // Without a species, nothing happens.
        click("New Pokémon")
        waitFor("Search")
        click("Cancel")
        assertEquals(2, state.pokemon.size)
        assertFalse(state.save!!.dirty)

        click("New Pokémon")
        onNodeWithText("Search").performTextInput("abr")
        settle()
        click("Abra")
        assertEquals("Abra", state.editor.pokemon!!.species)
        assertEquals(3, state.pokemon.size)
        press("Undo")
        assertEquals(2, state.pokemon.size)
        assertTrue(state.editor.pokemon!!.isNew)
    }

    @Test
    fun copyingFromTheCardAsksForTheSlot() = runScreenTest {
        start(PHONE)
        choose("Slot 2:")
        click("Copy")
        waitFor("Choose a slot for")
        screenshot("moving-phone")
        press("Next box")
        slot("Slot 8:").performClick()
        settle()
        waitFor("Sparky was copied to Box 2, slot 8.")
        assertEquals("Sparky", state.boxes.box!!.slots[7].pokemon!!.nickname)
        screenshot("notice-phone")
        onAllNodes(hasText("Undo")).onLast().performClick()
        settle()
        assertNull(state.boxes.box!!.slots[7].pokemon)
        assertNull(state.notice)
    }

    @Test
    fun theNumberBesideASliderShowsWhatIsStored() = runScreenTest {
        start(DESKTOP)
        choose("Slot 2:")
        val label = stats().rows[0].cells[2]!!.label
        number(label).performTextReplacement("12")
        number(stats().rows[1].cells[2]!!.label).performClick() // leaving the field is enough
        settle()
        assertEquals(12, ev(0))
        number(label).assertTextEquals("12")
    }
}
