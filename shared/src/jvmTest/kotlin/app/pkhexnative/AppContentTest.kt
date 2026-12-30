package app.pkhexnative

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.requiredSize
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.toAwtImage
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.captureToImage
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.v2.runComposeUiTest
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PkhexCore
import java.io.File
import javax.imageio.ImageIO
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.test.assertTrue

private val DESKTOP = DpSize(1000.dp, 700.dp)
private val PHONE = DpSize(390.dp, 760.dp)

/** Drives the real UI against the real PKHeX.Core library. */
@OptIn(ExperimentalTestApi::class)
class AppContentTest {
    private lateinit var state: AppState
    private var picked = ByteArray(0)

    private fun ComposeUiTest.start(size: DpSize = DESKTOP) = setContent {
        val scope = rememberCoroutineScope()
        state = remember { AppState(PkhexCore(nativeBridge()), scope) }
        Box(Modifier.requiredSize(size).testTag("window")) {
            AppContent(state, onOpen = { state.open(picked.size.toLong()) { picked } })
        }
    }

    private fun ComposeUiTest.pick(data: ByteArray) {
        picked = data
        onNodeWithText("Open save").performClick()
    }

    private fun ComposeUiTest.waitFor(text: String) =
        waitUntil("\"$text\" is shown", 30_000) { onAllNodes(hasText(text, substring = true)).fetchSemanticsNodes().isNotEmpty() }

    /** Text limited to one line hides the words that do not fit on it. */
    private fun ComposeUiTest.assertFits(text: String) {
        val layouts = mutableListOf<TextLayoutResult>()
        onNodeWithText(text, useUnmergedTree = true)
            .performSemanticsAction(SemanticsActions.GetTextLayoutResult) { getLayout -> assertTrue(getLayout(layouts)) }
        assertEquals(text, text.take(layouts.single().getLineEnd(0, visibleEnd = true)))
    }

    private fun ComposeUiTest.screenshot(name: String) {
        val file = File(System.getProperty("screenshots"), "$name.png").apply { parentFile.mkdirs() }
        ImageIO.write(onNodeWithTag("window").captureToImage().toAwtImage(), "png", file)
    }

    @Test
    fun wideWindowShowsDetailsBesideTheBox() = runComposeUiTest {
        start(DESKTOP)
        pick(sample("black2.sav"))
        waitFor("Sparky")
        onNodeWithText("Black 2", substring = true).assertIsDisplayed()

        onNodeWithContentDescription("Sparky", substring = true).performClick()
        waitFor("Invalid")
        onNodeWithText("Box 1", substring = true).assertIsDisplayed()
        screenshot("wide")

        onNodeWithContentDescription("Next box").performClick()
        waitFor("Box 2")
        onNodeWithText("Invalid", substring = true).assertDoesNotExist()
        onNodeWithContentDescription("Previous box").performClick()
        waitFor("Sparky")
    }

    @Test
    fun narrowWindowShowsDetailsAsTheirOwnScreen() = runComposeUiTest {
        start(PHONE)
        pick(sample("brilliant-diamond.bin"))
        waitFor("Sparky")
        screenshot("narrow")
        assertFits("Lv. 50 · Illegal")
        assertFits("Brilliant Diamond")

        onNodeWithContentDescription("Sparky", substring = true).performClick()
        waitFor("Invalid")
        onNodeWithText("Box 1", substring = true).assertDoesNotExist()
        screenshot("narrow-details")
        onNodeWithContentDescription("Back").performClick()
        waitFor("Box 1")
    }

    @Test
    fun switchesBetweenBoxesAndSave() = runComposeUiTest {
        start(PHONE)
        pick(sample("black2.sav"))
        waitFor("Sparky")
        onNodeWithText("Save").performClick()
        waitFor("Trainer")
        onNodeWithText("Ash").assertIsDisplayed()
        onNodeWithText("Boxes").performClick()
        waitFor("Sparky")
    }

    @Test
    fun legalityIsReadAloud() = runComposeUiTest {
        start()
        pick(sample("black2.sav"))
        waitFor("Sparky")
        onNodeWithContentDescription("Sparky, Pikachu, level 50, shiny, illegal").assertIsDisplayed()
    }

    @Test
    fun showsAnErrorAndKeepsWorking() = runComposeUiTest {
        start()
        pick(ByteArray(1000))
        waitFor("not a Pokémon save")
        onNodeWithText("OK").performClick()
        waitForIdle()
        assertNull(state.error)

        pick(sample("brilliant-diamond.bin"))
        waitFor("Sparky")
        pick(ByteArray(0))
        waitFor("not a Pokémon save")
        onNodeWithText("OK").performClick()
        onNodeWithText("Sparky").assertIsDisplayed()
    }

    @Test
    fun refusesHugeFilesWithoutReadingThem() = runComposeUiTest {
        start()
        waitForIdle()
        state.open(MAX_SAVE_BYTES + 1) { error("must not be read") }
        waitFor("too large")
    }
}
