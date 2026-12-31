package app.pkhexnative

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.requiredSize
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.graphics.toAwtImage
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsNode
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.semantics.getOrNull
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.SemanticsNodeInteraction
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.captureToImage
import androidx.compose.ui.test.getBoundsInRoot
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.longClick
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.runComposeUiTest
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.toSize
import app.pkhexnative.core.FormField
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.openSave
import app.pkhexnative.ui.FormSpace
import io.github.vinceglb.filekit.PlatformFile
import java.io.File
import javax.imageio.ImageIO
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlinx.serialization.json.JsonPrimitive

private val DESKTOP = DpSize(1000.dp, 700.dp)
private val PHONE = DpSize(390.dp, 760.dp)

/** What the design promises: what is in reach without scrolling, and what shares a line. */
@OptIn(ExperimentalTestApi::class)
class LayoutTest {
    private lateinit var state: AppState
    private var exported = false
    private val file = File.createTempFile("main", "").apply { writeBytes(sample("black2.sav")) }

    @AfterTest
    fun cleanUp() {
        file.delete()
    }

    private fun ComposeUiTest.start(size: DpSize, fontScale: Float = 1f, dark: Boolean = false) {
        setContent {
            val scope = rememberCoroutineScope()
            state = remember { AppState(PkhexCore(nativeBridge()), scope) }
            CompositionLocalProvider(LocalDensity provides Density(LocalDensity.current.density, fontScale)) {
                Box(Modifier.requiredSize(size).testTag("window")) {
                    AppContent(state, SystemDialogs(open = { state.open(PlatformFile(file)) }, exportSave = { exported = true }), dark)
                }
            }
        }
        onNodeWithText("Open save").performClick()
        waitUntil("the save is open", 30_000) { state.save != null || state.question != null || state.prompt != null }
        state.question?.let { state.answer(it.question.options.first().id) } // which game it is, for example
        waitUntil("the save is open: ${state.prompt?.text}", 30_000) { state.save != null }
        settle()
    }

    private fun ComposeUiTest.waitFor(text: String) = waitUntil("\"$text\" is shown", 30_000) {
        onAllNodes(hasText(text, substring = true) or hasContentDescription(text, substring = true)).fetchSemanticsNodes().isNotEmpty()
    }

    private fun ComposeUiTest.settle() {
        waitForIdle()
        waitUntil("nothing is loading", 30_000) { !state.loading }
        waitForIdle()
    }

    private fun ComposeUiTest.edit() {
        onNodeWithContentDescription("Slot 2:", substring = true).performClick()
        waitFor("Save to box")
        settle()
    }

    private fun SemanticsNodeInteraction.assertInside(size: DpSize) {
        assertIsDisplayed()
        assertTrue(getBoundsInRoot().bottom <= size.height)
    }

    /** What is too small to tap, has no name or is cut off, and fully on screen. */
    private fun ComposeUiTest.flaws(size: DpSize): List<String> {
        val screen = Rect(0f, 0f, size.width.value, size.height.value)
        fun SemanticsNode.isWhole() = boundsInRoot.size == this.size.toSize() && screen.contains(boundsInRoot.center)
        val buttons = onAllNodes(hasClickAction()).fetchSemanticsNodes().filter { it.isWhole() }
        val flaws = mutableListOf<String>()
        for (button in buttons) {
            val name = button.config.getOrNull(SemanticsProperties.ContentDescription)?.joinToString()
                ?: button.config.getOrNull(SemanticsProperties.Text)?.joinToString { it.text }
            if (name.isNullOrBlank()) flaws += "no name: ${button.boundsInRoot}"
            // A tap beside a small button reaches it too, unless something else is there.
            val bounds = button.boundsInRoot
            val [width, height] = if (bounds.width >= bounds.height) 44f to 36f else 36f to 44f
            val reach = Rect(bounds.center, 0f).let {
                val [x, y] = maxOf(bounds.width, width) / 2 to maxOf(bounds.height, height) / 2
                Rect(it.center.x - x, it.center.y - y, it.center.x + x, it.center.y + y)
            }
            val neighbour = buttons.firstOrNull { other ->
                other.id != button.id && reach != bounds && other.boundsInRoot.deflate(0.5f).overlaps(reach) &&
                        !other.boundsInRoot.contains(bounds.center)
            }
            if (neighbour != null) flaws += "too small: $name $bounds"
        }
        for (node in onAllNodes(SemanticsMatcher.keyIsDefined(SemanticsActions.GetTextLayoutResult), useUnmergedTree = true).fetchSemanticsNodes()) {
            if (!node.isWhole()) continue
            val layouts = mutableListOf<TextLayoutResult>()
            node.config[SemanticsActions.GetTextLayoutResult].action?.invoke(layouts)
            val layout = layouts.firstOrNull() ?: continue
            if (layout.isCutOff() && layout.layoutInput.overflow != TextOverflow.Ellipsis) flaws += "cut off: ${layout.layoutInput.text}"
            if ((0 until layout.lineCount).any { layout.isLineEllipsized(it) }) shortened += layout.layoutInput.text.text
        }
        return flaws
    }

    /** Like hasVisualOverflow, but parts of a pixel do not count. */
    private fun TextLayoutResult.isCutOff() = multiParagraph.didExceedMaxLines || multiParagraph.height > size.height + 1 ||
            (0 until lineCount).any { getLineRight(it) - getLineLeft(it) > size.width + 1 }

    /** Texts with an ellipsis, to look through. */
    private val shortened = mutableSetOf<String>()

    private fun ComposeUiTest.screenshot(name: String) {
        waitForIdle()
        val target = File(System.getProperty("screenshots"), "$name.png").apply { parentFile.mkdirs() }
        ImageIO.write(onNodeWithTag("window").captureToImage().toAwtImage(), "png", target)
    }

    @Test
    fun aPhoneShowsTheMainFactsOfAPokemonAtOnce() = runComposeUiTest {
        start(PHONE)
        edit()
        for (label in listOf("Species", "Nickname", "Level", "Nature", "Ability", "Held item")) onNodeWithText(label).assertInside(PHONE)
        onNodeWithText("Electric").assertIsDisplayed()
        onNodeWithText("Save to box").assertInside(PHONE)
        onNodeWithText(" problems", substring = true).performClick()
        settle()
        assertEquals("legality", state.editor.pokemon!!.page.id)
        waitFor("Problems")
    }

    @Test
    fun aLongPressShowsAllActionsWithoutScrolling() = runComposeUiTest {
        start(PHONE)
        onNodeWithContentDescription("Slot 2:", substring = true).performTouchInput { longClick() }
        waitFor("Why it is not legal")
        for (action in listOf("Edit", "Move to…", "Copy to…", "Import…", "Export…", "Delete")) onNodeWithText(action).assertInside(PHONE)
        val report = state.boxes.preview!!.second.problems
        assertTrue(report.size > 1)
        onNodeWithText(report.last()).assertDoesNotExist()
        onNodeWithText("Why it is not legal").performClick()
        waitFor(report.last())
    }

    @Test
    fun exportIsAlwaysInReach() = runComposeUiTest {
        start(PHONE)
        onNodeWithText("Export").performClick()
        waitUntil("the save is exported", 30_000) { exported }
        exported = false
        onNodeWithText("Save data").performClick()
        onNodeWithText("Export").performClick()
        waitUntil("the save is exported", 30_000) { exported }
    }

    @Test
    fun aWideWindowShowsSortingAndImporting() = runComposeUiTest {
        start(DESKTOP)
        onNodeWithText("Import").assertInside(DESKTOP)
        onNodeWithText("Sort").performClick()
        waitFor("Sort and change")
    }

    @Test
    fun editorsAreExplainedAndFound() = runComposeUiTest {
        start(PHONE)
        onNodeWithText("Save data").performClick()
        waitFor("Places")
        waitFor("Every pocket of the bag")
        onNodeWithText("Find something to edit").performTextReplacement("visitors")
        waitForIdle()
        onNodeWithText("Join Avenue").assertIsDisplayed()
        onNodeWithText("Trainer Info").assertDoesNotExist()
    }

    @Test
    fun itemsAreCountedWithButtons() = runComposeUiTest {
        start(PHONE)
        state.forms.open("items")
        settle()
        state.forms.set(state.forms.current!!.page.sections.flatMap { it.fields }.first { it.id == "add" }, JsonPrimitive(1)) // Master Ball
        settle()
        val first = state.forms.current!!.page.sections.firstNotNullOf { it.table }.rows.first().cells[1]!!
        val count = first.value!!.content.toInt()
        waitUntil("the button is shown", 30_000) { onAllNodes(hasContentDescription("${first.label}, one more")).fetchSemanticsNodes().isNotEmpty() }
        repeat(3) { onNodeWithContentDescription("${first.label}, one more").performClick() }
        onNodeWithContentDescription("${first.label}, one less").performClick()
        settle()
        assertEquals(count + 2, state.forms.current!!.page.sections.firstNotNullOf { it.table }.rows.first().cells[1]!!.value!!.content.toInt())
    }

    @Test
    fun whatMattersFitsWithLargeTextOnASmallPhone() = runComposeUiTest {
        val small = DpSize(360.dp, 640.dp)
        start(small, fontScale = 1.3f)
        onNodeWithText("Export").assertInside(small)
        edit()
        onNodeWithText("Species", substring = true).assertInside(small)
        onNodeWithText("Save to box").assertInside(small)
    }

    /** Nothing is cut off or too small. The pictures are to compare with the mockup by eye. */
    @Test
    fun everyScreenInBothThemes() {
        val sizes = mapOf("small" to DpSize(360.dp, 640.dp), "phone" to PHONE, "desktop" to DESKTOP)
        val flaws = mutableSetOf<String>()
        for ((name, size) in sizes) for (dark in listOf(false, true)) for (scale in if (size == DESKTOP) listOf(1f) else listOf(1f, 1.3f)) runComposeUiTest {
            val look = "look-$name-${if (dark) "dark" else "light"}${if (scale > 1) "-large" else ""}"
            fun look(at: String) {
                screenshot("$look-$at")
                flaws += flaws(size).map { "$look-$at: $it" }
            }
            start(size, scale, dark)
            look("boxes")
            onNodeWithContentDescription("Slot 2:", substring = true).performTouchInput { longClick() }
            waitFor("Why it is not legal")
            flaws += flaws(DpSize(1024.dp, 768.dp)).map { "$look-sheet: $it" } // it is as wide as the screen of the test
            state.boxes.choose(null)
            settle()
            edit()
            for (page in listOf("main", "stats", "moves", "met")) {
                state.editor.showPage(page)
                settle()
                look(page)
            }
            state.editor.close()
            settle()
            onNodeWithText("Save data").performClick()
            look("save")
            for (editor in listOf("trainer", "items", "pokedex", "joinAvenue")) {
                state.forms.open(editor)
                settle()
                look(editor)
                state.forms.close()
                settle()
            }
        }
        println("With an ellipsis: $shortened")
        assertTrue(flaws.isEmpty(), flaws.joinToString("\n"))
    }

    /** Every editor of every sample save, and its pages from top to bottom, with one of the links on each. */
    @Test
    fun everyEditorFits() {
        val flaws = mutableSetOf<String>()
        var looked = 0
        val core = PkhexCore(nativeBridge())
        // PKHeX.Core does not recognise some of its own empty saves.
        val (samples, unknown) = File(System.getProperty("samples")).list()!!.sorted().partition {
            try {
                core.openSave(sample(it), "main")
                true
            } catch (_: PkhexException) {
                false
            }
        }
        assertEquals(listOf("sword.bin"), unknown)
        for (sample in samples) for ((size, scale) in listOf(DpSize(360.dp, 640.dp) to 1.3f, PHONE to 1f, DESKTOP to 1f)) runComposeUiTest {
            file.writeBytes(sample(sample))
            start(size, scale)
            onNodeWithText("Save data").performClick()
            fun look(at: String) = scrollThrough {
                looked++
                flaws += flaws(size).map { "$sample $size $at: $it" }
            }
            look("save data")
            for (editor in state.forms.available.editors) {
                state.forms.open(editor.id)
                settle()
                for (page in state.forms.current!!.pages.filter { it.parent == null }) {
                    state.forms.showPage(page.id)
                    settle()
                    look("${editor.id} ${page.id}")
                    val fields = state.forms.current!!.page.sections.flatMap { section -> section.fields + section.table?.rows.orEmpty().flatMap { it.cells.filterNotNull() } }
                    val link = fields.firstOrNull { it.kind == FormField.PAGE && !it.disabled } ?: continue
                    state.forms.showPage(link.value!!.content)
                    settle()
                    look("${editor.id} ${link.value!!.content}")
                }
                state.forms.close()
                settle()
            }
        }
        println("Looked at $looked screens. With an ellipsis: $shortened")
        assertTrue(flaws.isEmpty(), flaws.joinToString("\n"))
    }

    /** Lists can have hundreds of rows of the same kind, so this stops after some screens. */
    private fun ComposeUiTest.scrollThrough(look: () -> Unit) {
        look()
        repeat(6) {
            val lists = onAllNodes(SemanticsMatcher.keyIsDefined(SemanticsProperties.VerticalScrollAxisRange))
            if (lists.fetchSemanticsNodes().isEmpty()) return
            val list = lists.onLast()
            val range = list.fetchSemanticsNode().config.getOrNull(SemanticsProperties.VerticalScrollAxisRange) ?: return
            if (range.value() >= range.maxValue()) return
            list.performSemanticsAction(SemanticsActions.ScrollBy) { it(0f, 300f) }
            waitForIdle()
            look()
        }
    }

    @Test
    fun shortFieldsShareALine() {
        fun field(id: String, kind: String, label: String = id, display: String? = null) = FormField(id, label, kind, JsonPrimitive("1"), display)
        val fields = listOf(
            field("level", FormField.INT), field("nature", FormField.CHOICE, display = "Timid"),
            field("place", FormField.CHOICE, display = "A place with a very long name, 1st floor"), field("egg", FormField.BOOL), field("exp", FormField.INT),
            field("why", FormField.TEXT), field("id", FormField.INT),
        )
        fun lines(width: Int, scale: Float = 1f) = FormSpace(width.dp, scale).lines(fields).map { line -> line.map { it.id } }
        assertEquals(listOf(listOf("level", "nature"), listOf("place"), listOf("egg", "exp"), listOf("why"), listOf("id")), lines(358))
        assertEquals(fields.map { listOf(it.id) }, lines(250))
        assertEquals(listOf("level", "nature"), lines(358, scale = 1.3f).first())
    }
}
