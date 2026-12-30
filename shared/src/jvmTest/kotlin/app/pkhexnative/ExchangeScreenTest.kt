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
import androidx.compose.ui.test.captureToImage
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isDialog
import androidx.compose.ui.test.longClick
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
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
import io.github.vinceglb.filekit.PlatformFile
import java.io.File
import javax.imageio.ImageIO
import kotlin.io.path.createTempDirectory
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.test.assertTrue

private val DESKTOP = DpSize(1000.dp, 700.dp)
private val PHONE = DpSize(390.dp, 760.dp)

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
class ExchangeScreenTest {
    private lateinit var state: AppState
    private val folder = createTempDirectory("exchange").toFile()
    private val saveFile = folder.resolve("main").apply { writeBytes(sample("brilliant-diamond.bin")) }
    private var picked = emptyList<File>()

    @AfterTest
    fun cleanUp() {
        folder.deleteRecursively()
    }

    private fun ComposeUiTest.start(size: DpSize) {
        setContent {
            val scope = rememberCoroutineScope()
            state = remember { AppState(PkhexCore(nativeBridge()), scope, desktopPlatform(folder.resolve("backups").toPath())) }
            val dialogs = SystemDialogs(
                open = { state.open(PlatformFile(saveFile)) },
                importFiles = { state.exchange.importFiles(picked.map(::PlatformFile)) },
                importPicture = { state.exchange.importFiles(picked.map(::PlatformFile)) },
                saveFile = { name -> folder.resolve(name).let { picked = listOf(it); state.exchange.writeTo(PlatformFile(it)) } },
                chooseFolder = { onChosen -> onChosen(PlatformFile(folder.resolve("dump").apply { mkdir() })) },
            )
            Box(Modifier.requiredSize(size).testTag("window")) { AppContent(state, dialogs) }
        }
        onNodeWithText("Open save").performClick()
        waitFor("Sparky")
    }

    private fun ComposeUiTest.waitFor(text: String) = waitUntil("\"$text\" is shown", 30_000) {
        onAllNodes(hasText(text, substring = true)).fetchSemanticsNodes().isNotEmpty()
    }

    private fun ComposeUiTest.click(text: String) {
        waitFor(text)
        onNodeWithText(text).performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.slot(description: String) = onNodeWithContentDescription(description, substring = true)

    private fun ComposeUiTest.screenshot(name: String) {
        waitForIdle()
        val dialogs = onAllNodes(isDialog())
        val node = if (dialogs.fetchSemanticsNodes().isNotEmpty()) dialogs.onLast() else onNodeWithTag("window")
        val target = File(System.getProperty("screenshots"), "$name.png").apply { parentFile.mkdirs() }
        ImageIO.write(node.captureToImage().toAwtImage(), "png", target)
    }

    @Test
    fun aTeamIsPastedAndReviewed() = runComposeUiTest {
        start(PHONE)
        onNodeWithContentDescription("Box options").performClick()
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
        waitFor("You can undo this.")
        click("OK")
        waitUntil(timeoutMillis = 30_000) { onAllNodes(hasContentDescription("Slot 3: Garchomp", substring = true)).fetchSemanticsNodes().isNotEmpty() }
    }

    @Test
    fun aPokemonIsExportedFromItsMenuAndImportedIntoASlot() = runComposeUiTest {
        start(DESKTOP)
        slot("Slot 2:").performMouseInput { rightClick() }
        click("Export…")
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
        click("Import…")
        click("Choose a picture of a QR code")
        waitUntil(timeoutMillis = 30_000) { state.editor.pokemon != null }
        assertEquals(8, state.editor.pokemon!!.at.slot)
        assertEquals("Sparky", state.editor.pokemon!!.nickname)
        click("Save to box")
        waitUntil(timeoutMillis = 30_000) { state.boxes.box!!.slots[8].pokemon != null }
    }

    @Test
    fun boxesAreExported() = runComposeUiTest {
        start(PHONE)
        onNodeWithContentDescription("Box options").performClick()
        click("Export boxes")
        click("All boxes")
        click("Number and name")
        screenshot("export-boxes")
        onNodeWithText("Save to a folder").performScrollTo().performClick()
        waitFor("2 Pokémon saved")
        click("OK")
        assertEquals(2, folder.resolve("dump").walk().count { it.isFile })

        onNodeWithContentDescription("Box options").performClick()
        click("Export boxes")
        onNodeWithText("Showdown sets").performScrollTo().performClick()
        waitFor("Copy")
        screenshot("showdown")
        assertTrue(onAllNodes(hasText("Sparky", substring = true)).fetchSemanticsNodes().isNotEmpty())
    }

    @Test
    fun theEditorTakesAShowdownSet() = runComposeUiTest {
        start(PHONE)
        slot("Slot 2:").performClick()
        waitFor("Save to box")
        onAllNodes(SemanticsMatcher.keyIsDefined(SemanticsActions.ScrollToIndex)).onLast().performScrollToNode(hasText("Paste Showdown set"))
        screenshot("editor-exchange")
        click("Paste Showdown set")
        onNodeWithText("Showdown text").performTextReplacement(TEAM.substringBefore("\n\n"))
        click("Change")
        waitUntil(timeoutMillis = 30_000) { state.editor.pokemon!!.species == "Garchomp" }
        assertNull(state.exchange.current)
        assertEquals("Sparky", state.boxes.box!!.slots[1].pokemon!!.nickname)
    }

    @Test
    fun aLongPressOffersToExport() = runComposeUiTest {
        start(PHONE)
        slot("Slot 2:").performTouchInput { longClick() }
        waitFor("Export…")
        screenshot("slot-sheet")
    }
}
