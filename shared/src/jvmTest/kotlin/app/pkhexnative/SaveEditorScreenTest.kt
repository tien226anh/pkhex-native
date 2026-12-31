package app.pkhexnative

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.requiredSize
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.toAwtImage
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.captureToImage
import androidx.compose.ui.test.click
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isDialog
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.v2.runComposeUiTest
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.preview
import io.github.vinceglb.filekit.PlatformFile
import java.awt.image.BufferedImage
import java.io.File
import java.util.Base64
import javax.imageio.ImageIO
import kotlin.io.path.createTempDirectory
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertContentEquals
import kotlin.test.assertEquals
import kotlin.test.assertNotEquals
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue

private val DESKTOP = DpSize(1000.dp, 700.dp)
private val PHONE = DpSize(390.dp, 760.dp)

/** The editors for parts of a save, which all share one screen. */
@OptIn(ExperimentalTestApi::class)
class SaveEditorScreenTest {
    private lateinit var state: AppState
    private val folder = createTempDirectory("editors").toFile()
    private var picked = folder.resolve("picked")
    private var played: ByteArray? = null

    @AfterTest
    fun cleanUp() {
        folder.deleteRecursively()
    }

    private fun ComposeUiTest.start(size: DpSize, sample: String = "black2.sav") {
        val saveFile = folder.resolve("main").apply { writeBytes(sample(sample)) }
        setContent {
            val scope = rememberCoroutineScope()
            val platform = Platform(recovery = Recovery(PlatformFile(folder.resolve("recovery"))), player = { played = it })
            state = remember { AppState(PkhexCore(nativeBridge()), scope, platform) }
            val dialogs = SystemDialogs(
                open = { state.open(PlatformFile(saveFile)) },
                saveFile = { name -> state.exchange.writeTo(PlatformFile(folder.resolve(name))) },
                chooseFile = { it(PlatformFile(picked)) },
                choosePicture = { it(PlatformFile(picked)) },
            )
            Box(Modifier.requiredSize(size).testTag("window")) { AppContent(state, dialogs) }
        }
        onNodeWithText("Open save").performClick()
        waitFor("Box 1")
        onNodeWithText("Save data").performClick()
    }

    private fun ComposeUiTest.waitFor(text: String) = waitUntil("\"$text\" is shown", 30_000) {
        onAllNodes(hasText(text, substring = true) or hasContentDescription(text, substring = true)).fetchSemanticsNodes().isNotEmpty()
    }

    private fun ComposeUiTest.click(text: String) {
        waitFor(text)
        onAllNodesWithText(text).onLast().performClick()
        settle()
    }

    /** Runs an action, which may be in the menu of its row. */
    private fun ComposeUiTest.act(text: String) {
        waitForIdle()
        if (onAllNodesWithText(text).fetchSemanticsNodes().isEmpty()) onAllNodesWithText("More").onLast().performClick()
        click(text)
    }

    private fun ComposeUiTest.settle() {
        waitForIdle()
        waitUntil("nothing is loading", 30_000) { !state.loading }
        waitForIdle()
    }

    private fun ComposeUiTest.edit(editor: String) {
        waitFor(editor)
        onNodeWithText(editor).performScrollTo().performClick()
        waitUntil("$editor is open", 30_000) { state.forms.current != null }
        settle()
    }

    private fun ComposeUiTest.scrollTo(text: String) = onAllNodes(hasScrollToNodeAction()).onLast().performScrollToNode(hasText(text, substring = true))

    private fun ComposeUiTest.screenshot(name: String) {
        waitForIdle()
        val dialogs = onAllNodes(isDialog())
        val node = if (dialogs.fetchSemanticsNodes().isNotEmpty()) dialogs.onLast() else onNodeWithTag("window")
        val target = File(System.getProperty("screenshots"), "$name.png").apply { parentFile.mkdirs() }
        ImageIO.write(node.captureToImage().toAwtImage(), "png", target)
    }

    @Test
    fun trainerInfoIsAppliedAsOneStep() = runComposeUiTest {
        start(PHONE)
        waitFor("Trainer Info")
        screenshot("editors-phone")
        edit("Trainer Info")
        onNodeWithText("Name").performTextReplacement("Hilda")
        onNodeWithText("Money").performTextReplacement("1234")
        settle()
        screenshot("trainer-phone")
        assertEquals("Ash", state.save?.trainerName)
        click("Apply")
        waitUntil("the editor is closed", 30_000) { state.forms.current == null }
        assertEquals("Hilda", state.save?.trainerName)
        assertTrue(state.save!!.dirty)
        state.undo()
        settle()
        assertEquals("Ash", state.save?.trainerName)
        assertEquals(false, state.save?.canUndo)
    }

    @Test
    fun changesAreOnlyDiscardedAfterAsking() = runComposeUiTest {
        start(DESKTOP)
        edit("Trainer Info")
        screenshot("trainer-desktop")
        onNodeWithText("Name").performTextReplacement("Hilda")
        onNodeWithContentDescription("Close").performClick()
        settle()
        waitFor("Discard your changes?")
        click("Cancel")
        assertNotNull(state.forms.current)
        state.open(PlatformFile(folder.resolve("main"))) // for example dropped on the window
        settle()
        waitFor("They will be lost")
        click("Cancel")
        onNodeWithContentDescription("Close").performClick()
        settle()
        click("Discard")
        waitUntil("the editor is closed", 30_000) { state.forms.current == null }
        assertEquals("Ash", state.save?.trainerName)
        assertEquals(false, state.save?.dirty)
    }

    @Test
    fun blockDataIsListed() = runComposeUiTest {
        start(DESKTOP, "brilliant-diamond.bin")
        edit("Block Data")
        waitFor("Search")
        assertTrue(state.forms.current!!.page.sections.isNotEmpty())
        screenshot("blocks-desktop")
    }

    @Test
    fun itemsAreAddedAndCounted() = runComposeUiTest {
        start(PHONE)
        edit("Items")
        scrollTo("Add an item")
        click("Add an item")
        waitFor("Search")
        onNodeWithText("Search").performTextReplacement("Repel")
        settle()
        screenshot("items-picker-phone")
        click("Repel")
        onAllNodes(hasScrollToNodeAction()).onLast().performScrollToNode(hasContentDescription("Repel, count"))
        onNodeWithContentDescription("Repel, count").performTextReplacement("42")
        settle()
        screenshot("items-phone")
        scrollTo("Give")
        screenshot("items-tools-phone")
        click("Apply")
        waitUntil("the editor is closed", 30_000) { state.forms.current == null }
        edit("Items")
        waitFor("42")
        scrollTo("Give all items")
        click("Give all items")
        click("Continue")
        onAllNodes(hasScrollToNodeAction()).onLast().performScrollToNode(hasText("Search"))
        waitFor("found")
        screenshot("items-all-phone")
        val all = state.forms.current!!.page.found!!
        assertTrue(all > 100)
        scrollTo("Show more")
        click("Show more (${all - 100} left)")
        assertEquals(minOf(all, 200), state.forms.current!!.page.sections.first { it.table != null }.table!!.rows.size)
        onAllNodes(hasScrollToNodeAction()).onLast().performScrollToNode(hasText("Search"))
        onNodeWithText("Search").performTextReplacement("ether")
        waitUntil("the search is done", 30_000) { (state.forms.current?.page?.found ?: 100) < 20 }
        settle()
        screenshot("items-search-phone")
    }

    @Test
    fun flagsAreSearched() = runComposeUiTest {
        start(DESKTOP)
        edit("Event Flags")
        waitFor("found")
        screenshot("flags-desktop")
        onNodeWithText("Search").performTextReplacement("cobalion")
        waitUntil("the search is done", 30_000) { state.forms.current!!.page.found!! < 10 }
        settle()
        onNodeWithText("0303 Cobalion Captured").performClick()
        settle()
        assertTrue(state.forms.hasChanges)
        onNodeWithText("0303 Cobalion Captured").performClick() // back to how it was
        settle()
        click("Values")
        screenshot("values-desktop")
        click("Compare")
        picked.writeBytes(sample("black2.sav"))
        click("Choose a save")
        waitFor("None")
        screenshot("compare-desktop")
        assertTrue("0303" !in state.forms.current!!.page.sections.toString())
    }

    @Test
    fun aRecordingIsImportedPlayedAndExported() = runComposeUiTest {
        start(PHONE)
        edit("Chatter")
        picked.writeBytes(ByteArray(10))
        click("Import .pcm")
        waitFor("1000 bytes")
        click("OK")
        val recording = ByteArray(1000) { it.toByte() }
        picked.writeBytes(recording)
        click("Import .pcm")
        click("Play")
        assertEquals(44 + 8000, played?.size)
        screenshot("chatter-phone")
        act("Export .pcm")
        waitFor("The file is Recording.pcm")
        click("OK")
        assertContentEquals(recording, folder.resolve("Recording.pcm").readBytes())
    }

    @Test
    fun aLinkLeadsToADetailPageAndBack() = runComposeUiTest {
        start(PHONE)
        edit("Mailbox")
        screenshot("mail-phone")
        scrollTo("Letter 15")
        click("Letter 15")
        waitFor("Author")
        screenshot("letter-phone")
        onNodeWithText("Name").performTextReplacement("Bianca")
        settle()
        onNodeWithContentDescription("Back to Mailbox").performClick()
        settle()
        waitFor("from Bianca")
        assertNull(state.forms.current?.page?.parent)
    }

    @Test
    fun thePokedexIsATable() = runComposeUiTest {
        start(PHONE, "ruby.sav")
        edit("Pokédex")
        screenshot("pokedex-phone")
    }

    @Test
    fun aDetailPageCanHaveDetailPages() = runComposeUiTest {
        start(PHONE, "emerald.sav")
        edit("Secret Base")
        click("Secret Base 2")
        waitFor("Times entered")
        onNodeWithText("Name").performTextReplacement("Brendan")
        settle()
        screenshot("secret-base-phone")
        scrollTo("Pokémon 6")
        click("Pokémon 6")
        screenshot("secret-base-member-phone")
        state.forms.back()
        settle()
        assertEquals("Secret Base 2", state.forms.current!!.page.title)
        state.forms.back()
        settle()
        waitFor("Brendan")
        assertNull(state.forms.current!!.page.parent)
        assertTrue(state.forms.hasChanges)
    }

    @Test
    fun theMiscEditorFitsOnAPhone() = runComposeUiTest {
        start(PHONE, "emerald.sav")
        edit("Misc Edits")
        screenshot("misc-phone")
        for (page in listOf("records", "pokeblocks", "decorations", "paintings", "minigames", "ferry", "frontier")) {
            state.forms.showPage(page)
            settle()
            screenshot("misc-$page-phone")
        }
        click("Battle Tower")
        waitFor("Record streak")
        screenshot("misc-tower-phone")
        onAllNodes(hasContentDescription("Record streak, level 50")).onFirst().performTextReplacement("77")
        state.forms.finishTyping() // as when leaving the field
        settle()
        assertTrue("77" in state.forms.current!!.page.sections.first { it.table != null }.table.toString())
    }

    @Test
    fun hallOfFameTeamsAreShown() = runComposeUiTest {
        start(PHONE, "red.sav")
        edit("Hall of Fame")
        screenshot("fame-phone")
        click("Team 2")
        waitFor("Pokémon 1")
        onAllNodesWithText("Species").onFirst().performClick()
        waitFor("Search")
        onNodeWithText("Search").performTextReplacement("Abr") // not the whole name, which the click would find here
        click("Abra")
        settle()
        waitFor("ABRA")
        screenshot("fame-team-phone")
        state.forms.back()
        settle()
        waitFor("Abra")
    }

    @Test
    fun giftsAreShown() = runComposeUiTest {
        start(DESKTOP)
        edit("Mystery Gifts")
        screenshot("gifts-desktop")
        click("Received")
        screenshot("received-desktop")
    }

    @Test
    fun tappingAPictureDrawsOnIt() = runComposeUiTest {
        start(PHONE, "platinum.sav")
        edit("Misc Edits")
        click("Pokétch")
        scrollTo("Dot Artist")
        val before = field("dots")
        onNodeWithContentDescription("Picture").performTouchInput { click(Offset(right - 2f, bottom - 2f)) }
        settle()
        assertNotEquals(before, field("dots"))
        screenshot("dot-artist-phone")

        // The same dot goes back to white after all four shades.
        repeat(3) {
            onNodeWithContentDescription("Picture").performTouchInput { click(Offset(right - 2f, bottom - 2f)) }
            settle()
        }
        assertEquals(before, field("dots"))
    }

    @Test
    fun objectsArePutOnAMap() = runComposeUiTest {
        start(DESKTOP, "soulsilver.sav")
        edit("Safari Zone")
        state.forms.showPage("self:0")
        settle()
        onNodeWithContentDescription("Map").performTouchInput { click(center) }
        settle()
        assertNotNull(state.forms.current!!.page.sections.first { it.table != null }.table!!.rows.singleOrNull())
        screenshot("safari-desktop")
    }

    @Test
    fun aTableLinksToDetails() = runComposeUiTest {
        start(PHONE, "soulsilver.sav")
        edit("Pokédex")
        settle()
        screenshot("pokedex-links-phone")
        onNodeWithContentDescription("More about Bulbasaur").performClick()
        settle()
        assertEquals("species:1", state.forms.current?.page?.id)
        screenshot("pokedex-species-phone")
    }

    @Test
    fun aSkinIsAPictureWithColours() = runComposeUiTest {
        start(DESKTOP, "black.sav")
        val picture = BufferedImage(256, 192, BufferedImage.TYPE_INT_RGB)
        for (x in 0 until 256) for (y in 0 until 192) picture.setRGB(x, y, if ((x / 16 + y / 16) % 2 == 0) 0xF80000 else 0x0000F8)
        ImageIO.write(picture, "png", picked)
        edit("Downloaded Content")
        click("Import a picture")
        waitFor("C-Gear skin")
        screenshot("skin-desktop")
        val shown = ImageIO.read(Base64.getDecoder().decode(field("skin")).inputStream())
        assertEquals(listOf(0xFFFF0000.toInt(), 0xFF0000FF.toInt()), listOf(shown.getRGB(0, 0), shown.getRGB(16, 0)))
    }

    private fun field(id: String) = state.forms.current!!.page.sections.flatMap { it.fields }.first { it.id == id }.value!!.content

    @Test
    fun theOpenEditorIsInTheRecoveryCopy() = runComposeUiTest {
        start(PHONE)
        edit("Trainer Info")
        onNodeWithText("Name").performTextReplacement("Hilda")
        onNodeWithText("Money").performClick()
        val copy = folder.resolve("recovery/main")
        waitUntil("the copy is written", 30_000) { copy.exists() }
        val core = PkhexCore(nativeBridge())
        assertEquals("Hilda", core.preview(copy.readBytes(), "main").trainerName)
    }
}
