package app.pkhexnative

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertTextEquals
import androidx.compose.ui.test.click
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isSelectable
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performImeAction
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.performTouchInput
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.preview
import io.github.vinceglb.filekit.PlatformFile
import java.awt.image.BufferedImage
import java.util.Base64
import javax.imageio.ImageIO
import kotlin.test.Test
import kotlin.test.assertContentEquals
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotEquals
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue

/** The editors for parts of a save, which all share one screen. */
@OptIn(ExperimentalTestApi::class)
class SaveEditorScreenTest : ScreenTest() {
    private var played: ByteArray? = null
    override val platform get() = Platform(recovery = Recovery(PlatformFile(folder.resolve("recovery"))), player = { played = it })

    /** Runs an action, which may be in the menu of its row. */
    private fun ComposeUiTest.act(text: String) {
        waitForIdle()
        if (onAllNodesWithText(text).fetchSemanticsNodes().isEmpty()) onAllNodes(hasText("More") and isSelectable().not()).onLast().performClick()
        click(text)
    }

    private fun ComposeUiTest.edit(title: String) {
        state.edit(state.forms.available.editors.single { it.title == title }.id)
        settle()
        assertEquals(title, state.forms.current?.title)
    }

    private fun ComposeUiTest.choose(file: ByteArray) {
        picked = listOf(folder.resolve("picked").apply { writeBytes(file) })
    }

    private fun ComposeUiTest.type(label: String, text: String) {
        onNodeWithContentDescription(label).performTextReplacement(text)
        onNodeWithContentDescription(label).performImeAction()
        settle()
    }

    private fun ComposeUiTest.scrollTo(text: String) = onAllNodes(hasScrollToNodeAction()).onLast().performScrollToNode(hasText(text, substring = true))

    @Test
    fun everyValueIsAStepOfItsOwn() = runScreenTest {
        start(PHONE)
        click("Trainer")
        type("Name", "Hilda")
        assertEquals("Hilda", state.save?.trainerName)
        type("Money", "1234")
        screenshot("trainer-phone")
        for (text in listOf("Apply", "Close", "Edited")) onNodeWithText(text).assertDoesNotExist()
        press("Undo")
        onNodeWithContentDescription("Money").assertTextEquals("0")
        onNodeWithContentDescription("Name").assertTextEquals("Hilda")
        press("Undo")
        onNodeWithContentDescription("Name").assertTextEquals("Ash")
        assertFalse(state.save!!.dirty)
        assertFalse(state.save!!.canUndo)
        press("Redo")
        onNodeWithContentDescription("Name").assertTextEquals("Hilda")
    }

    @Test
    fun leavingAnEditorKeepsWhatWasTyped() = runScreenTest {
        start(DESKTOP)
        click("Trainer Info")
        screenshot("trainer-desktop")
        onNodeWithContentDescription("Name").performTextReplacement("Hilda")
        click("Boxes")
        assertNull(state.prompt)
        assertEquals("Hilda", state.save?.trainerName)
        state.open(PlatformFile(folder.resolve("main"))) // for example dropped on the window
        settle()
        waitFor("Discard your changes?")
        click("Cancel")
        assertEquals("Hilda", state.save?.trainerName)
    }

    @Test
    fun blockDataIsListed() = runScreenTest {
        start(DESKTOP, "brilliant-diamond.bin")
        edit("Block Data")
        waitFor("Search")
        assertTrue(state.forms.current!!.page.sections.isNotEmpty())
        screenshot("blocks-desktop")
    }

    @Test
    fun itemsAreAddedAndCounted() = runScreenTest {
        start(PHONE)
        click("Items")
        fun counts() = state.forms.current!!.page.sections.firstNotNullOfOrNull { it.table }?.rows.orEmpty().associate { row -> row.cells.filterNotNull().let { cells -> (cells.first().display ?: row.label) to cells.first { it.label.endsWith("count") }.value!!.content } }
        for (item in listOf("Repel", "Escape Rope")) {
            scrollTo("Add an item")
            onAllNodesWithText("Add an item").onLast().performClick()
            waitFor("Search")
            onNodeWithText("Search").performTextReplacement(item)
            settle()
            click(item)
        }
        assertEquals(mapOf("Repel" to "1", "Escape Rope" to "1"), counts())
        type("Repel, count", "42")
        press("Repel, count, one more")
        assertEquals("43", counts()["Repel"])
        screenshot("items-phone")

        // With nothing left, the line stays until the user leaves.
        press("Escape Rope, count, one less")
        assertEquals(mapOf("Repel" to "43", "Escape Rope" to "0"), counts())
        press("Repel, count, one less")
        assertEquals(mapOf("Repel" to "42", "Escape Rope" to "0"), counts())
        click("Key items")
        state.forms.showPage(state.forms.current!!.pages.first().id)
        settle()
        assertEquals(mapOf("Repel" to "42"), counts())
    }

    @Test
    fun longListsHaveASearch() = runScreenTest {
        start(PHONE)
        edit("Items")
        scrollTo("Give all items")
        click("Give all items")
        if (state.prompt != null) click("Continue")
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
    fun flagsAreSearched() = runScreenTest {
        start(DESKTOP)
        edit("Event Flags")
        waitFor("found")
        screenshot("flags-desktop")
        onNodeWithText("Search").performTextReplacement("cobalion")
        waitUntil("the search is done", 30_000) { state.forms.current!!.page.found!! < 10 }
        settle()
        onNodeWithText("0303 Cobalion Captured").performClick()
        settle()
        assertTrue(state.save!!.dirty)
        onNodeWithText("0303 Cobalion Captured").performClick() // back to how it was
        settle()
        click("Values")
        screenshot("values-desktop")
        click("Compare")
        choose(sample("black2.sav"))
        click("Choose a save")
        waitFor("None")
        screenshot("compare-desktop")
        assertTrue("0303" !in state.forms.current!!.page.sections.toString())
    }

    @Test
    fun aRecordingIsImportedPlayedAndExported() = runScreenTest {
        start(PHONE)
        edit("Chatter")
        choose(ByteArray(10))
        click("Import .pcm")
        waitFor("1000 bytes")
        click("OK")
        val recording = ByteArray(1000) { it.toByte() }
        choose(recording)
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
    fun aLinkLeadsToADetailPageAndBack() = runScreenTest {
        start(PHONE)
        edit("Mailbox")
        screenshot("mail-phone")
        scrollTo("Letter 15")
        click("Letter 15")
        waitFor("Author")
        screenshot("letter-phone")
        type("Name", "Bianca")
        onNodeWithContentDescription("Back to Mailbox").performClick()
        settle()
        waitFor("from Bianca")
        assertNull(state.forms.current?.page?.parent)
    }

    @Test
    fun thePokedexIsATable() = runScreenTest {
        start(PHONE, "ruby.sav")
        edit("Pokédex")
        screenshot("pokedex-phone")
    }

    @Test
    fun aDetailPageCanHaveDetailPages() = runScreenTest {
        start(PHONE, "emerald.sav")
        edit("Secret Base")
        click("Secret Base 2")
        waitFor("Times entered")
        type("Name", "Brendan")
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
    }

    @Test
    fun theMiscEditorFitsOnAPhone() = runScreenTest {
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
        state.forms.form.finishTyping() // as when leaving the field
        settle()
        assertTrue("77" in state.forms.current!!.page.sections.first { it.table != null }.table.toString())
    }

    @Test
    fun hallOfFameTeamsAreShown() = runScreenTest {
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
    fun giftsAreShown() = runScreenTest {
        start(DESKTOP)
        edit("Mystery Gifts")
        screenshot("gifts-desktop")
        click("Received")
        screenshot("received-desktop")
    }

    @Test
    fun tappingAPictureDrawsOnIt() = runScreenTest {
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
    fun objectsArePutOnAMap() = runScreenTest {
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
    fun aTableLinksToDetails() = runScreenTest {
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
    fun aSkinIsAPictureWithColours() = runScreenTest {
        start(DESKTOP, "black.sav")
        val picture = BufferedImage(256, 192, BufferedImage.TYPE_INT_RGB)
        for (x in 0 until 256) for (y in 0 until 192) picture.setRGB(x, y, if ((x / 16 + y / 16) % 2 == 0) 0xF80000 else 0x0000F8)
        choose(java.io.ByteArrayOutputStream().also { ImageIO.write(picture, "png", it) }.toByteArray())
        edit("Downloaded Content")
        click("Import a picture")
        waitFor("C-Gear skin")
        screenshot("skin-desktop")
        val shown = ImageIO.read(Base64.getDecoder().decode(field("skin")).inputStream())
        assertEquals(listOf(0xFFFF0000.toInt(), 0xFF0000FF.toInt()), listOf(shown.getRGB(0, 0), shown.getRGB(16, 0)))
    }

    private fun field(id: String) = state.forms.current!!.page.sections.flatMap { it.fields }.first { it.id == id }.value!!.content

    @Test
    fun theOpenEditorIsInTheRecoveryCopy() = runScreenTest {
        start(PHONE)
        edit("Trainer Info")
        type("Name", "Hilda")
        val copy = folder.resolve("recovery/main")
        waitUntil("the copy is written", 30_000) { copy.exists() }
        val core = PkhexCore(nativeBridge())
        assertEquals("Hilda", core.preview(copy.readBytes(), "main").trainerName)
    }
}
