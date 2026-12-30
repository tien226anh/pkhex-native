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
import androidx.compose.ui.test.assertIsNotEnabled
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
import io.github.vinceglb.filekit.PlatformFile
import java.io.File
import java.io.RandomAccessFile
import javax.imageio.ImageIO
import kotlin.io.path.createTempDirectory
import kotlin.test.AfterTest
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
    private val folder = createTempDirectory("pkhex-native").toFile()
    private var picked = File("")

    @AfterTest
    fun cleanUp() {
        folder.deleteRecursively()
    }

    private fun ComposeUiTest.start(size: DpSize = DESKTOP) = setContent {
        val scope = rememberCoroutineScope()
        state = remember { AppState(PkhexCore(nativeBridge()), scope, desktopPlatform(folder.resolve("backups").toPath())) }
        Box(Modifier.requiredSize(size).testTag("window")) {
            AppContent(
                state,
                onOpen = { state.open(PlatformFile(picked)) },
                onExport = { name -> state.exportTo(PlatformFile(folder.resolve("exported-$name"))) },
                onFind = { state.findSaves(PlatformFile(folder)) },
            )
        }
    }

    private fun ComposeUiTest.pick(data: ByteArray) {
        picked = folder.resolve("main").apply { writeBytes(data) }
        if (state.save != null) onNodeWithText("Save").performClick()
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
        waitFor("only contains zeros")
        onNodeWithText("Cancel").performClick()
        waitForIdle()
        assertNull(state.prompt)

        pick(sample("brilliant-diamond.bin"))
        waitFor("Sparky")
        pick(ByteArray(0))
        waitFor("not a Pokémon save")
        onNodeWithText("Cancel").performClick()
        onNodeWithText("Boxes").performClick()
        onNodeWithText("Sparky").assertIsDisplayed()
    }

    @Test
    fun refusesHugeFilesWithoutReadingThem() = runComposeUiTest {
        start()
        picked = folder.resolve("huge")
        RandomAccessFile(picked, "rw").use { it.setLength(MAX_SAVE_BYTES + 1) } // takes no disk space
        onNodeWithText("Open save").performClick()
        waitFor("too large")
    }

    @Test
    fun deletesUndoesAndExports() = runComposeUiTest {
        start(PHONE)
        pick(sample("black2.sav"))
        waitFor("Sparky")
        onNodeWithContentDescription("Undo").assertIsNotEnabled()

        onNodeWithContentDescription("Sparky", substring = true).performClick()
        onNodeWithText("Delete from box").performClick()
        waitFor("Changes not exported")
        onNodeWithText("Sparky").assertDoesNotExist()
        screenshot("changed")

        onNodeWithContentDescription("Undo").performClick()
        waitFor("Sparky")
        onNodeWithText("Changes not exported").assertDoesNotExist()
        onNodeWithContentDescription("Redo").performClick()
        waitFor("Changes not exported")

        onNodeWithText("Save").performClick()
        screenshot("save")
        onNodeWithText("Open save").performClick()
        waitFor("Discard your changes?")
        screenshot("discard")
        onNodeWithText("Cancel").performClick()

        onNodeWithText("Export").performClick()
        waitFor("Your changes are in exported-main")
        onNodeWithText("OK").performClick()
        onNodeWithText("Changes not exported").assertDoesNotExist()
        assertTrue(folder.resolve("exported-main").exists())
    }

    @Test
    fun listsSavesInAFolder() = runComposeUiTest {
        folder.resolve("black2.sav").writeBytes(sample("black2.sav"))
        start(PHONE)
        onNodeWithText("Find saves in a folder").performClick()
        waitFor("Black 2 · Ash")
        screenshot("found")
        onNodeWithText("Black 2 · Ash", substring = true).performClick()
        waitFor("Sparky")
    }
}
