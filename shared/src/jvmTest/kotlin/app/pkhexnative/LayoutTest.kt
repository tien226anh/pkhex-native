package app.pkhexnative

import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsNode
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.semantics.getOrNull
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.longClick
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.toSize
import app.pkhexnative.core.FormField
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.SlotRef
import app.pkhexnative.core.openSave
import java.io.File
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue

/** Nothing is cut off, too small or without a name, on every screen, in several sizes and with every sample save. */
@OptIn(ExperimentalTestApi::class)
class LayoutTest : ScreenTest() {
    /** What is too small to tap, has no name or is cut off, and fully on screen. */
    private fun ComposeUiTest.flaws(size: DpSize): List<String> {
        val screen = Rect(0f, 0f, size.width.value, size.height.value)
        fun SemanticsNode.isWhole() = boundsInRoot.size == this.size.toSize() && screen.contains(boundsInRoot.center)
        val buttons = onAllNodes(hasClickAction() or SemanticsMatcher.keyIsDefined(SemanticsActions.SetProgress)).fetchSemanticsNodes().filter { it.isWhole() }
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

    /** The pictures are to compare with the mockup by eye. */
    @Test
    fun everyScreenInBothThemes() {
        val flaws = mutableSetOf<String>()
        for ((name, size) in mapOf("small" to SMALL, "phone" to PHONE, "tablet" to TABLET, "desktop" to DESKTOP)) {
            for (dark in listOf(false, true)) for (scale in listOf(1f, 1.3f)) runScreenTest {
                val look = "look-$name-${if (dark) "dark" else "light"}${if (scale > 1) "-large" else ""}"
                fun look(at: String) {
                    settle()
                    screenshot("$look-$at")
                    flaws += flaws(size).map { "$look-$at: $it" }
                }
                start(size, fontScale = scale, dark = dark)
                look("boxes")
                slot("Slot 2:").performTouchInput { longClick() }
                waitFor("Why it is not legal")
                flaws += flaws(DESKTOP).map { "$look-sheet: $it" } // it is as wide as the screen of the test
                state.boxes.choose(null)
                choose("Slot 2:")
                look("card")
                for (page in listOf("main", "stats", "met")) {
                    state.editor.fold(page)
                    mainClock.advanceTimeBy(1000)
                    look("card-$page")
                }
                state.editor.open(SlotRef.box(0, 5))
                look("empty")
                state.editor.close()
                for (place in listOf(Place.More, Place.File)) {
                    state.go(place)
                    look(place.name.lowercase())
                }
                for (editor in listOf("trainer", "items", "pokedex", "joinAvenue")) {
                    state.edit(editor)
                    look(editor)
                }
            }
        }
        println("With an ellipsis: $shortened")
        assertTrue(flaws.isEmpty(), flaws.joinToString("\n"))
    }

    /** Every editor and section of every sample save, from top to bottom, with one of the links on each page. */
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
        for (sample in samples) for ((size, scale) in listOf(SMALL to 1.3f, PHONE to 1f, DESKTOP to 1f)) runScreenTest {
            start(size, sample, scale)
            fun look(at: String) = scrollThrough {
                looked++
                flaws += flaws(size).map { "$sample $size $at: $it" }
            }
            state.boxes.groups.plus(null).firstNotNullOfOrNull { group ->
                (group?.slots ?: state.boxes.box?.slots.orEmpty()).firstOrNull { it.pokemon != null && it.editable }?.at
            }?.let { at ->
                state.editor.open(at)
                settle()
                look("card")
                for (page in state.editor.pokemon!!.pages) {
                    state.editor.showPage(page.id)
                    settle()
                    look("card ${page.id}")
                }
                state.editor.close()
            }
            state.go(Place.More)
            settle()
            look("more")
            for (editor in state.forms.available.editors) {
                state.edit(editor.id)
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
}
