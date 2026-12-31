package app.pkhexnative

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.requiredSize
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.toAwtImage
import androidx.compose.ui.input.key.Key
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.captureToImage
import androidx.compose.ui.test.getBoundsInRoot
import androidx.compose.ui.test.hasContentDescription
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
import androidx.compose.ui.test.v2.runComposeUiTest
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.SlotRef
import io.github.vinceglb.filekit.PlatformFile
import java.io.File
import javax.imageio.ImageIO
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue

private val DESKTOP = DpSize(1000.dp, 700.dp)
private val PHONE = DpSize(390.dp, 760.dp)

/** Moving and changing Pokémon with the mouse, with touch and with the menus. */
@OptIn(ExperimentalTestApi::class)
class BoxScreenTest {
    private lateinit var state: AppState
    private val file = File.createTempFile("main", "").apply { writeBytes(sample("brilliant-diamond.bin")) }

    @AfterTest
    fun cleanUp() {
        file.delete()
    }

    private fun ComposeUiTest.start(size: DpSize) {
        setContent {
            val scope = rememberCoroutineScope()
            state = remember { AppState(PkhexCore(nativeBridge()), scope) }
            Box(Modifier.requiredSize(size).testTag("window")) { AppContent(state, SystemDialogs(open = { state.open(PlatformFile(file)) })) }
        }
        onNodeWithText("Open save").performClick()
        waitFor("Sparky")
    }

    private fun ComposeUiTest.waitFor(text: String) = waitUntil("\"$text\" is shown", 30_000) {
        onAllNodes(hasText(text, substring = true) or hasContentDescription(text, substring = true)).fetchSemanticsNodes().isNotEmpty()
    }

    private fun ComposeUiTest.waitForSlot(description: String) = waitUntil("\"$description\" is shown", 30_000) {
        onAllNodes(hasContentDescription(description, substring = true)).fetchSemanticsNodes().isNotEmpty()
    }

    private fun ComposeUiTest.settle() {
        waitUntil(timeoutMillis = 30_000) { !state.loading }
        waitForIdle()
    }

    private fun ComposeUiTest.slot(description: String) = onNodeWithContentDescription(description, substring = true)

    private fun ComposeUiTest.screenshot(name: String) {
        waitForIdle()
        val image = onAllNodes(isDialog()).fetchSemanticsNodes().isNotEmpty().let { dialog ->
            if (dialog) onAllNodes(isDialog()).onLast().captureToImage() else onNodeWithTag("window").captureToImage()
        }
        val target = File(System.getProperty("screenshots"), "$name.png").apply { parentFile.mkdirs() }
        ImageIO.write(image.toAwtImage(), "png", target)
    }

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
    fun draggingTradesPlacesAndUndoRestoresBoth() = runComposeUiTest {
        start(DESKTOP)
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
        assertEquals("Sparky", state.boxes.groups.first().slots[0].pokemon!!.nickname)

        // Next to all slots, nothing happens.
        val before = nicknames()
        drag(center("Slot 1:"), Offset(3f, 3f))
        assertEquals(before, nicknames())
        assertNull(state.prompt)
    }

    @Test
    fun draggingWithKeysCopiesAndOverwrites() = runComposeUiTest {
        start(DESKTOP)
        drag(center("Slot 2:"), center("Slot 9:"), Key.ShiftLeft)
        assertEquals(setOf(0, 1, 8), nicknames().keys)
        drag(center("Slot 2:"), center("Slot 1:"), Key.AltLeft)
        assertEquals(mapOf(0 to "Sparky", 8 to "Sparky"), nicknames())
    }

    @Test
    fun restingOnAnArrowWhileDraggingTurnsThePage() = runComposeUiTest {
        start(DESKTOP)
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
    fun theMouseShowsAPreviewAndAMenu() = runComposeUiTest {
        start(DESKTOP)
        slot("Slot 2:").performMouseInput { moveTo(center) }
        waitFor("Box 1, slot 2")
        assertEquals("Sparky", state.boxes.preview!!.second.pokemon.nickname)
        slot("Slot 2:").performMouseInput { rightClick() }
        waitFor("Copy to…")
        onNodeWithText("Delete").performClick()
        settle()
        assertEquals(setOf(0), nicknames().keys)
    }

    @Test
    fun aSlowClickIsStillAClick() = runComposeUiTest {
        start(DESKTOP)
        slot("Slot 2:").performMouseInput {
            moveTo(center)
            press()
            advanceEventTime(1000)
            release()
        }
        waitFor("Save to box")
    }

    @Test
    fun aLongPressMovesAcrossBoxes() = runComposeUiTest {
        start(PHONE)
        slot("Slot 2:").performTouchInput { longClick() }
        waitFor("Move to…")
        waitFor("Box 1, slot 2")
        screenshot("sheet")
        onNodeWithText("Move to…").performClick()
        waitFor("Move Sparky: choose a slot.")
        onNodeWithContentDescription("Next box").performClick()
        waitFor("2 of 40")
        settle()
        screenshot("moving")
        slot("Slot 8:").performClick()
        settle()
        assertEquals(1, state.boxes.box!!.index)
        assertEquals(mapOf(7 to "Sparky"), nicknames())
        onNodeWithText("choose a slot", substring = true).assertDoesNotExist()
        assertNull(state.editor.pokemon)
    }

    @Test
    fun aRefusedMoveSaysWhy() = runComposeUiTest {
        start(PHONE)
        state.boxes.move(SlotRef.box(0, 0), SlotRef("party", 0, 0))
        settle()
        state.boxes.move(SlotRef("party", 0, 0), SlotRef.box(0, 0))
        waitFor("The party needs at least one Pokémon that is not an egg.")
        onNodeWithText("This is not possible").assertIsDisplayed()
        onNodeWithText("OK").performClick()
        assertEquals(1, state.boxes.groups.first().slots.count { it.pokemon != null })
    }

    @Test
    fun aPhoneShowsSixSlotsInARow() = runComposeUiTest {
        start(PHONE)
        val row = (1..6).map { slot("Slot $it:").getBoundsInRoot() }
        assertEquals(1, row.map { it.top }.distinct().size)
        assertTrue(row.first().left >= 0.dp && row.last().right <= PHONE.width)
        assertTrue(slot("Slot 7:").getBoundsInRoot().top > row.first().top)
        assertTrue(row.all { it.right - it.left >= 48.dp && it.bottom - it.top >= 48.dp }) // large enough to tap
        onNodeWithText("Party").assertIsDisplayed()
    }

    @Test
    fun allBoxesCanBeShownBelowEachOther() = runComposeUiTest {
        start(PHONE)
        onNodeWithContentDescription("Box options").performClick()
        onNodeWithText("Show all boxes").performClick()
        waitForSlot("Box 1, slot 2: Sparky")
        screenshot("all-boxes")
        slot("Box 1, slot 2: Sparky").performTouchInput { longClick() }
        waitFor("Copy to…")
        onNodeWithText("Copy to…").performClick()
        waitFor("Copy Sparky")
        onNode(SemanticsMatcher.keyIsDefined(SemanticsActions.ScrollToIndex)).performScrollToNode(hasContentDescription("Box 40, slot 30", substring = true))
        waitUntil(timeoutMillis = 30_000) { state.boxes.peek(39) != null }
        slot("Box 40, slot 30").performClick()
        waitForSlot("Box 40, slot 30: Sparky")
        slot("Box 40, slot 30: Sparky").performClick()
        waitFor("Box 40, slot 30")
    }

    @Test
    fun boxesCanBeRenamedMovedAndSorted() = runComposeUiTest {
        start(PHONE)
        onNodeWithContentDescription("Box options").performClick()
        screenshot("box-menu")
        onNodeWithText("Name, wallpaper and position").performClick()
        onNodeWithText("Name").performTextReplacement("Friends")
        onNodeWithText("Position").performTextReplacement("3")
        screenshot("box-details")
        onNodeWithText("Wallpaper", substring = true).performClick()
        waitFor("Forest")
        onNodeWithText("Desert").performClick()
        onNodeWithText("Change").performClick()
        waitFor("3 of 40")
        settle()
        assertEquals("Friends", state.boxes.layout!!.boxes[2].name)
        assertEquals("Desert", state.boxes.layout!!.let { layout -> layout.wallpapers[layout.boxes[2].wallpaper!!].text })
        assertEquals(2, nicknames().size)

        onNodeWithContentDescription("Box options").performClick()
        onNodeWithText("Sort and change").performClick()
        screenshot("box-tools")
        onNodeWithText("Level, highest first").performScrollTo().performClick()
        settle()
        assertEquals("Sparky", nicknames()[0])

        onNodeWithContentDescription("Box options").performClick()
        onNodeWithText("Sort and change").performClick()
                onNodeWithText("Delete").performScrollTo().performClick()
        onNodeWithText("Illegal").performScrollTo().performClick()
        waitFor("Delete Pokémon?")
        onNodeWithText("Delete").performClick()
        waitFor("1 Pokémon deleted.")
        onNodeWithText("OK").performClick()
        assertEquals(setOf(1), nicknames().keys)
    }
}
