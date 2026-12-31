package app.pkhexnative

import androidx.compose.foundation.layout.Box
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.key.Key
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.getBoundsInRoot
import androidx.compose.ui.test.hasAnyAncestor
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isDialog
import androidx.compose.ui.test.longClick
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performKeyInput
import androidx.compose.ui.test.performMouseInput
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.rightClick
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.SlotRef
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue

/** Moving and changing Pokémon with the mouse, with touch and with the menus. */
@OptIn(ExperimentalTestApi::class)
class BoxScreenTest : ScreenTest() {
    /** Where a slot is in the window. */
    private fun ComposeUiTest.center(description: String): Offset = slot(description).fetchSemanticsNode().boundsInRoot.center

    private fun ComposeUiTest.drag(from: Offset, to: Offset, holding: Key? = null, before: () -> Unit = {}) {
        onNodeWithTag("window").performMouseInput {
            moveTo(from)
            press()
            moveTo(from + Offset(20f, 5f))
            moveTo(to)
        }
        waitForIdle()
        before()
        if (holding != null) onNodeWithTag("window").performKeyInput { keyDown(holding) }
        onNodeWithTag("window").performMouseInput { release() }
        if (holding != null) onNodeWithTag("window").performKeyInput { keyUp(holding) }
        settle()
    }

    private fun nicknames() = state.boxes.box!!.slots.mapNotNull { slot -> slot.pokemon?.let { slot.at.slot to it.nickname } }.toMap()

    @Test
    fun draggingTradesPlacesAndUndoRestoresBoth() = runScreenTest {
        start(DESKTOP, "brilliant-diamond.bin")
        drag(center("Slot 2:"), center("Slot 1:")) { screenshot("dragging") }
        assertEquals("Sparky", nicknames()[0])
        assertEquals(2, nicknames().size)
        assertNull(state.editor.pokemon) // it was not a click
        onNodeWithContentDescription("Undo").performClick()
        settle()
        assertEquals("Sparky", nicknames()[1])
        assertFalse(state.save!!.dirty)

        // Into the party
        drag(center("Slot 2:"), center("Party 1:"))
        assertEquals("Sparky", state.boxes.party!!.slots[0].pokemon!!.nickname)

        // Next to all slots, nothing happens.
        val before = nicknames()
        drag(center("Slot 1:"), Offset(3f, 3f))
        assertEquals(before, nicknames())
        assertNull(state.prompt)
    }

    @Test
    fun draggingWithKeysCopiesAndOverwrites() = runScreenTest {
        start(DESKTOP, "brilliant-diamond.bin")
        drag(center("Slot 2:"), center("Slot 9:"), Key.ShiftLeft)
        assertEquals(setOf(0, 1, 8), nicknames().keys)
        drag(center("Slot 2:"), center("Slot 1:"), Key.AltLeft)
        assertEquals(mapOf(0 to "Sparky", 8 to "Sparky"), nicknames())
    }

    @Test
    fun restingOnAnArrowWhileDraggingTurnsThePage() = runScreenTest {
        start(DESKTOP, "brilliant-diamond.bin")
        val target = center("Slot 7:")
        val arrow = onNodeWithContentDescription("Next box").fetchSemanticsNode().boundsInRoot.center
        val from = center("Slot 2:")
        onNodeWithTag("window").performMouseInput {
            moveTo(from)
            press()
            moveTo(arrow)
        }
        waitUntil(timeoutMillis = 30_000) { state.boxes.box!!.index == 1 && !state.loading }
        onNodeWithTag("window").performMouseInput {
            moveTo(target)
            release()
        }
        settle()
        val box = state.boxes.box!!
        assertTrue(box.index >= 1)
        assertEquals("Sparky", nicknames()[6])
    }

    @Test
    fun theMouseShowsAPreviewAndAMenu() = runScreenTest {
        start(DESKTOP, "brilliant-diamond.bin")
        slot("Slot 2:").performMouseInput { moveTo(center) }
        waitFor("Box 1, slot 2")
        assertEquals("Sparky", state.boxes.preview!!.second.pokemon.nickname)
        slot("Slot 2:").performMouseInput { rightClick() }
        waitFor("Copy")
        screenshot("slot-menu")
        click("Delete")
        waitFor("Sparky was deleted.")
        assertEquals(setOf(0), nicknames().keys)
    }

    @Test
    fun aSlowClickIsStillAClick() = runScreenTest {
        start(DESKTOP, "brilliant-diamond.bin")
        slot("Slot 2:").performMouseInput {
            moveTo(center)
            press()
            advanceEventTime(1000)
            release()
        }
        settle()
        assertEquals("Sparky", state.editor.pokemon!!.nickname)
    }

    @Test
    fun aLongPressMovesAcrossBoxes() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        slot("Slot 2:").performTouchInput { longClick() }
        waitFor("Why it is not legal")
        waitFor("Box 1, slot 2")
        screenshot("sheet")
        click("Move")
        waitFor("Choose a slot for")
        press("Next box")
        screenshot("moving")
        slot("Slot 8:").performClick()
        settle()
        assertEquals(1, state.boxes.box!!.index)
        assertEquals(mapOf(7 to "Sparky"), nicknames())
        assertFalse(isShown("Choose a slot"))
        waitFor("Sparky is now in Box 2, slot 8.")
        assertNull(state.editor.pokemon)
    }

    @Test
    fun aRefusedMoveSaysWhy() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        state.boxes.move(SlotRef.box(0, 0), SlotRef("party", 0, 0))
        settle()
        state.boxes.move(SlotRef("party", 0, 0), SlotRef.box(0, 0))
        waitFor("The party needs at least one Pokémon that is not an egg.")
        onNodeWithText("This is not possible").assertIsDisplayed()
        onNodeWithText("OK").performClick()
        assertEquals(1, state.boxes.party!!.slots.count { it.pokemon != null })
    }

    @Test
    fun aPhoneShowsSixSlotsInARow() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        val row = (1..6).map { slot("Slot $it:").getBoundsInRoot() }
        assertEquals(1, row.map { it.top }.distinct().size)
        assertTrue(row.first().left >= 0.dp && row.last().right <= PHONE.width)
        assertTrue(slot("Slot 7:").getBoundsInRoot().top > row.first().top)
        assertTrue(row.all { it.right - it.left >= 48.dp && it.bottom - it.top >= 48.dp }) // large enough to tap
        onNodeWithText("Party").assertIsDisplayed()
    }

    @Test
    fun allBoxesCanBeShownBelowEachOther() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        press("Box menu")
        onNodeWithText("Show all boxes").performClick()
        waitFor("Box 1, slot 2: Sparky")
        screenshot("all-boxes")
        slot("Box 1, slot 2: Sparky").performTouchInput { longClick() }
        click("Copy")
        waitFor("Choose a slot for")
        onNode(SemanticsMatcher.keyIsDefined(SemanticsActions.ScrollToIndex)).performScrollToNode(hasContentDescription("Box 40, slot 30", substring = true))
        waitUntil(timeoutMillis = 30_000) { state.boxes.peek(39) != null }
        slot("Box 40, slot 30").performClick()
        waitFor("Box 40, slot 30: Sparky")
        state.dismissNotice() // it is above this slot
        waitForIdle()
        slot("Box 40, slot 30: Sparky").performClick()
        settle()
        assertEquals(SlotRef.box(39, 29), state.editor.pokemon!!.at)
    }

    @Test
    fun boxesCanBeRenamedMovedAndSorted() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        press("Box menu")
        screenshot("box-menu")
        onNodeWithText("Name, wallpaper and position").performClick()
        onNodeWithText("Name").performTextReplacement("Friends")
        onNodeWithText("Position").performTextReplacement("3")
        screenshot("box-details")
        onNodeWithText("Wallpaper", substring = true).performClick()
        waitFor("Forest")
        onNodeWithText("Desert").performClick()
        onNodeWithText("Change").performClick()
        settle()
        assertEquals(2, state.boxes.box!!.index)
        assertEquals("Friends", state.boxes.layout!!.boxes[2].name)
        assertEquals("Desert", state.boxes.layout!!.let { layout -> layout.wallpapers[layout.boxes[2].wallpaper!!].text })
        assertEquals(2, nicknames().size)

        press("Box menu")
        onNodeWithText("Sort and change").performClick()
        screenshot("box-tools")
        onNodeWithText("Level, highest first").performScrollTo().performClick()
        settle()
        assertEquals("Sparky", nicknames()[0])

        press("Box menu")
        onNodeWithText("Sort and change").performClick()
                onNodeWithText("Delete").performScrollTo().performClick()
        onNodeWithText("Illegal").performScrollTo().performClick()
        waitFor("Delete Pokémon?")
        onNodeWithText("Delete").performClick()
        waitFor("1 Pokémon deleted.")
        settle()
        assertEquals(setOf(1), nicknames().keys)
    }

    @Test
    fun boxesAreTabs() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        assertTrue(slot("Slot 1:").getBoundsInRoot().top > onNodeWithText("Box 2").getBoundsInRoot().bottom)
        click("Box 2")
        assertEquals(1, state.boxes.box!!.index)
        onNodeWithText("Box 2", substring = true, useUnmergedTree = false).let { waitFor("0 of 30") }
        onNodeWithText("Party").assertIsDisplayed()
        press("Previous box")
        assertEquals(0, state.boxes.box!!.index)
    }

    /** As in Pokémon Box, which has 200 boxes in two taps and a search. */
    @Test
    fun anyBoxIsNear() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        onNodeWithText("2 of 30").performClick()
        waitForIdle()
        onNode(hasScrollToNodeAction() and hasAnyAncestor(isDialog())).performScrollToNode(hasText("Box 40", substring = true))
        screenshot("box-picker")
        onAllNodes(hasText("Box 40", substring = true)).onLast().performClick()
        settle()
        assertEquals(39, state.boxes.box!!.index)
        onAllNodes(hasText("Box 40")).onLast().assertIsDisplayed() // its tab too
    }

    @Test
    fun movingCanBeCancelled() = runScreenTest {
        start(PHONE, "brilliant-diamond.bin")
        state.boxes.carry(SlotRef.box(0, 1), "Sparky", copy = false)
        waitFor("Choose a slot for")
        click("Cancel")
        assertNull(state.boxes.carried)
        assertFalse(state.save!!.dirty)
    }
}
