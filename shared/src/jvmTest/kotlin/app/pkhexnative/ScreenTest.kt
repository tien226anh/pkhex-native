package app.pkhexnative

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.requiredSize
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.toAwtImage
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsNodeInteraction
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.captureToImage
import androidx.compose.ui.test.getBoundsInRoot
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isDialog
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.v2.runDesktopComposeUiTest
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PkhexCore
import io.github.vinceglb.filekit.PlatformFile
import java.io.File
import javax.imageio.ImageIO
import kotlin.io.path.createTempDirectory
import kotlin.test.AfterTest
import kotlin.test.assertTrue

internal val SMALL = DpSize(360.dp, 640.dp)
internal val PHONE = DpSize(390.dp, 760.dp)
internal val TABLET = DpSize(1000.dp, 700.dp)
internal val DESKTOP = DpSize(1240.dp, 760.dp)

/** With a window that has room for all sizes. */
@OptIn(ExperimentalTestApi::class)
internal fun runScreenTest(test: suspend ComposeUiTest.() -> Unit) = runDesktopComposeUiTest(DESKTOP.width.value.toInt(), DESKTOP.height.value.toInt()) { test() }

/** Drives the real screens against the real PKHeX.Core library. */
@OptIn(ExperimentalTestApi::class)
abstract class ScreenTest {
    internal lateinit var state: AppState
    internal val folder = createTempDirectory("pkhex-native").toFile()

    /** What the next file dialog returns. */
    internal var picked = emptyList<File>()
    internal val exported = mutableListOf<String>()
    internal open val platform get() = desktopPlatform(folder.resolve("backups").toPath(), SettingsFile(PlatformFile(folder.resolve("app"))))

    @AfterTest
    fun cleanUp() {
        folder.deleteRecursively()
    }

    /** Opens the app without a save. */
    internal fun ComposeUiTest.launch(size: DpSize = DESKTOP, fontScale: Float = 1f, dark: Boolean = false) = setContent {
        val scope = rememberCoroutineScope()
        state = remember { AppState(PkhexCore(nativeBridge()), scope, platform) }
        val dialogs = SystemDialogs(
            open = { state.open(PlatformFile(picked.single())) },
            exportSave = {
                exported += it
                state.exportTo(PlatformFile(folder.resolve("exported-$it")))
            },
            findSaves = { state.findSaves(PlatformFile(folder)) },
            importFiles = { state.exchange.importFiles(picked.map(::PlatformFile)) },
            importPicture = { state.exchange.importFiles(picked.map(::PlatformFile)) },
            saveFile = { name -> folder.resolve(name).let { picked = listOf(it); state.exchange.writeTo(PlatformFile(it)) } },
            chooseFile = { it(PlatformFile(picked.single())) },
            choosePicture = { it(PlatformFile(picked.single())) },
            chooseFolder = { it(PlatformFile(folder.resolve("dump").apply { mkdir() })) },
        )
        CompositionLocalProvider(LocalDensity provides Density(LocalDensity.current.density, fontScale)) {
            Box(Modifier.requiredSize(size).testTag("window")) { AppContent(state, dialogs, dark) }
        }
    }

    internal fun ComposeUiTest.start(size: DpSize = DESKTOP, sample: String = "black2.sav", fontScale: Float = 1f, dark: Boolean = false) {
        launch(size, fontScale, dark)
        open(sample(sample))
        waitUntil("the save is open", 30_000) { state.save != null || state.question != null || state.prompt != null }
        state.question?.let { state.answer(it.question.options.first().id) } // which game it is, for example
        waitUntil("the save is open: ${state.prompt?.text}", 30_000) { state.save != null }
        settle()
    }

    internal fun ComposeUiTest.open(data: ByteArray) {
        picked = listOf(folder.resolve("main").apply { writeBytes(data) })
        if (state.save != null) state.go(Place.File)
        click("Open save")
    }

    internal fun ComposeUiTest.isShown(text: String) =
        onAllNodes(hasText(text, substring = true) or hasContentDescription(text, substring = true)).fetchSemanticsNodes().isNotEmpty()

    internal fun ComposeUiTest.waitFor(text: String) = waitUntil("\"$text\" is shown", 30_000) { isShown(text) }

    internal fun ComposeUiTest.settle() {
        waitForIdle()
        waitUntil("nothing is loading", 30_000) { !state.loading }
        waitForIdle()
    }

    /** Clicks on the last thing with exactly this text, which is the one on top. */
    internal fun ComposeUiTest.click(text: String) {
        waitUntil("\"$text\" is shown", 30_000) { onAllNodesWithText(text).fetchSemanticsNodes().isNotEmpty() }
        val buttons = onAllNodes(hasText(text) and hasClickAction())
        (if (buttons.fetchSemanticsNodes().isNotEmpty()) buttons else onAllNodesWithText(text)).onLast().performClick()
        settle()
    }

    /** Clicks on something without text. */
    internal fun ComposeUiTest.press(name: String) {
        onNodeWithContentDescription(name).performClick()
        settle()
    }

    internal fun ComposeUiTest.slot(description: String) = onAllNodes(hasContentDescription(description, substring = true)).onFirst()

    /** Opens the Pokémon in a slot, such as "Slot 2:". */
    internal fun ComposeUiTest.choose(description: String) {
        slot(description).performClick()
        settle()
    }

    internal fun SemanticsNodeInteraction.assertInside(size: DpSize) {
        assertIsDisplayed()
        val bounds = getBoundsInRoot()
        assertTrue(bounds.bottom <= size.height && bounds.right <= size.width, "$bounds")
    }

    internal fun ComposeUiTest.screenshot(name: String) {
        waitForIdle()
        val dialogs = onAllNodes(isDialog())
        val node = if (dialogs.fetchSemanticsNodes().isNotEmpty()) dialogs.onLast() else onNodeWithTag("window")
        val target = File(System.getProperty("screenshots"), "$name.png").apply { parentFile.mkdirs() }
        ImageIO.write(node.captureToImage().toAwtImage(), "png", target)
    }
}
