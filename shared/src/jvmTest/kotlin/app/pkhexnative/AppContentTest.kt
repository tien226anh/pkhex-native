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
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.assertTextEquals
import androidx.compose.ui.test.captureToImage
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollToIndex
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.v2.runComposeUiTest
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.SlotRef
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
import kotlinx.serialization.json.JsonPrimitive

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
                SystemDialogs(
                    open = { state.open(PlatformFile(picked)) },
                    exportSave = { name -> state.exportTo(PlatformFile(folder.resolve("exported-$name"))) },
                    findSaves = { state.findSaves(PlatformFile(folder)) },
                ),
            )
        }
    }

    private fun ComposeUiTest.pick(data: ByteArray) {
        picked = folder.resolve("main").apply { writeBytes(data) }
        if (state.save != null) onNodeWithText("Save data").performClick()
        onNodeWithText("Open save").performClick()
    }

    private fun ComposeUiTest.waitFor(text: String) =
        waitUntil("\"$text\" is shown", 30_000) { onAllNodes(hasText(text, substring = true) or hasContentDescription(text, substring = true)).fetchSemanticsNodes().isNotEmpty() }

    /** Text limited to one line hides the words that do not fit on it. */
    private fun ComposeUiTest.assertFits(text: String) {
        val layouts = mutableListOf<TextLayoutResult>()
        onNodeWithText(text, useUnmergedTree = true)
            .performSemanticsAction(SemanticsActions.GetTextLayoutResult) { getLayout -> assertTrue(getLayout(layouts)) }
        assertEquals(text, text.take(layouts.single().getLineEnd(0, visibleEnd = true)))
    }

    /** The fields of the editor, not its tabs. */
    private fun ComposeUiTest.scrollable() = onNode(SemanticsMatcher.keyIsDefined(SemanticsActions.ScrollToIndex))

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
        waitFor("Save to box")
        onNodeWithText("1 of 24").assertIsDisplayed()
        onNodeWithContentDescription("Sparky, Pikachu", substring = true).assertIsSelected()
        screenshot("wide")

        // The editor stays open while looking through the boxes.
        onNodeWithContentDescription("Next box").performClick()
        waitFor("2 of 24")
        onNodeWithText("Box 1, slot 2").assertIsDisplayed()
        onNodeWithContentDescription("Close").performClick()
        waitForIdle()
        onNodeWithText("Save to box").assertDoesNotExist()
    }

    @Test
    fun narrowWindowShowsDetailsAsTheirOwnScreen() = runComposeUiTest {
        start(PHONE)
        pick(sample("brilliant-diamond.bin"))
        waitFor("Sparky")
        screenshot("narrow")
        assertFits("Lv. 50")
        assertFits("Brilliant Diamond")

        onNodeWithContentDescription("Sparky", substring = true).performClick()
        waitFor("Save to box")
        onNodeWithContentDescription("Next box").assertDoesNotExist()
        onNodeWithText("Pikachu, Level 50, male").assertIsDisplayed()
        screenshot("editor-main")
        onNodeWithContentDescription("Back").performClick()
        waitFor("1 of ")
    }

    @Test
    fun everyPageCanBeShownOnAPhone() = runComposeUiTest {
        start(PHONE)
        for (file in listOf("black2.sav", "brilliant-diamond.bin")) {
            pick(sample(file))
            if (file != "black2.sav") {
                onNodeWithText("Pokémon").performClick()
                waitFor("Brilliant Diamond")
            }
            waitFor("Sparky")
            onNodeWithContentDescription("Sparky", substring = true).performClick()
            waitFor("Save to box")
            for (page in state.editor.pokemon!!.pages) {
                state.editor.showPage(page.id)
                waitUntil(timeoutMillis = 30_000) { state.editor.pokemon?.page?.id == page.id && !state.loading }
                waitForIdle()
                screenshot("editor-${file.substringBefore('.')}-${page.id}")
                scrollable().performScrollToIndex(0)
            }
            onNodeWithContentDescription("Back").performClick()
            waitFor("1 of ")
        }
    }

    @Test
    fun editsAndStoresAPokemon() = runComposeUiTest {
        start(PHONE)
        pick(sample("brilliant-diamond.bin"))
        waitFor("Sparky")
        onNodeWithContentDescription("Sparky", substring = true).performClick()
        waitFor("Save to box")
        onNodeWithText("Save to box").assertIsNotEnabled()

        // Text that is still being typed is stored too.
        onNodeWithText("Nickname").performTextReplacement("Bolt")
        waitFor("Edited")
        onNodeWithText("Save to box").performClick()
        waitUntil(timeoutMillis = 30_000) { state.save!!.dirty && !state.loading }
        assertEquals("Bolt", state.pokemon[1].nickname)

        // A long list can be searched.
        onNodeWithText("Species").performClick()
        waitFor("Search")
        onNodeWithText("Search").performTextInput("raich")
        screenshot("picker")
        onNodeWithText("Raichu").performClick()
        waitFor("Raichu, Level 50")

        // Moves that it can learn are marked.
        onNodeWithText("Moves").performClick()
        waitFor("Restore PP")
        onNodeWithContentDescription("Move 1").performClick()
        waitFor("Legal")
        waitUntil(timeoutMillis = 30_000) { onAllNodes(hasText("Legal")).fetchSemanticsNodes().size > 2 }
        screenshot("picker-moves")
        onNodeWithText("Cancel").performClick()

        onNodeWithText("Stats").performClick()
        waitFor("Best IVs")
        onNodeWithContentDescription("Attack IV").performTextReplacement("31")
        onNodeWithContentDescription("Defense IV").performClick()
        waitUntil(timeoutMillis = 30_000) { state.editor.pokemon!!.dirty && !state.loading }
        onNodeWithContentDescription("Attack IV").assertTextEquals("31")

        onNodeWithContentDescription("Back").performClick()
        waitFor("Discard the changes to Bolt?")
        onNodeWithText("Discard").performClick()
        waitFor("1 of ")
        onNodeWithContentDescription("Bolt, Pikachu", substring = true).assertIsDisplayed()
    }

    @Test
    fun suggestionsAreAppliedAfterAsking() = runComposeUiTest {
        start(PHONE)
        pick(sample("brilliant-diamond.bin"))
        waitFor("Sparky")
        state.editor.open(SlotRef.box(0, 0))
        waitFor("Save to box")
        state.editor.showPage("moves")
        waitFor("Restore PP")
        state.editor.set(state.editor.pokemon!!.page.sections.firstNotNullOf { it.table }.rows[0].cells[0]!!, JsonPrimitive(150)) // Splash
        waitFor(" problem")
        onAllNodesWithText(" problem", substring = true).onFirst().performClick()
        waitFor("All checks")
        waitFor("Suggest moves")
        screenshot("legality")
        onNodeWithText("Suggest moves").performClick()
        waitFor("Change the moves to")
        onNodeWithText("Change").performClick()
        waitUntil("it is legal", 30_000) { state.editor.pokemon!!.legal && !state.loading }
    }

    @Test
    fun anEmptySlotStartsANewPokemon() = runComposeUiTest {
        start(PHONE)
        pick(sample("black2.sav"))
        waitFor("Sparky")
        onNodeWithContentDescription("Slot 4: empty").performClick()
        waitFor("New")
        onNodeWithText("Save to box").performClick()
        waitUntil(timeoutMillis = 30_000) { state.pokemon.size == 3 }
        waitForIdle()
        onNodeWithText("Box 1, slot 4").assertIsDisplayed()
    }

    @Test
    fun switchesBetweenBoxesAndSave() = runComposeUiTest {
        start(PHONE)
        pick(sample("black2.sav"))
        waitFor("Sparky")
        onNodeWithText("Save data").performClick()
        waitFor("Trainer")
        onNodeWithText("Ash").assertIsDisplayed()
        onNodeWithText("Pokémon").performClick()
        waitFor("Sparky")
    }

    @Test
    fun legalityIsReadAloud() = runComposeUiTest {
        start()
        pick(sample("black2.sav"))
        waitFor("Sparky")
        onNodeWithContentDescription("Slot 2: Sparky, Pikachu, level 50, shiny, illegal").assertIsDisplayed()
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
        onNodeWithText("Pokémon").performClick()
        onNodeWithContentDescription("Sparky", substring = true).assertIsDisplayed()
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
        waitFor("Save to box")
        onNodeWithContentDescription("Delete from box").performClick()
        waitFor("Not exported yet")
        onNodeWithContentDescription("Sparky", substring = true).assertDoesNotExist()
        screenshot("changed")

        onNodeWithContentDescription("Undo").performClick()
        waitFor("Sparky")
        onNodeWithText("Not exported yet").assertDoesNotExist()
        onNodeWithContentDescription("Redo").performClick()
        waitFor("Not exported yet")

        onNodeWithText("Save data").performClick()
        screenshot("save")
        onNodeWithText("Open save").performClick()
        waitFor("Discard your changes?")
        screenshot("discard")
        onNodeWithText("Cancel").performClick()

        onNodeWithText("Export").performClick()
        waitFor("Your changes are in exported-main")
        onNodeWithText("OK").performClick()
        onNodeWithText("Not exported yet").assertDoesNotExist()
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
