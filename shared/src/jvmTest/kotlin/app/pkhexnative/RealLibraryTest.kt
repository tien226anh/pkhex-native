package app.pkhexnative

import app.pkhexnative.core.CHOOSE_TYPE
import app.pkhexnative.core.FormField
import app.pkhexnative.core.PageView
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.box
import app.pkhexnative.core.closeSave
import app.pkhexnative.core.openSave
import app.pkhexnative.core.openSaveEditor
import app.pkhexnative.core.saveEditorPage
import app.pkhexnative.core.saveEditors
import app.pkhexnative.core.selfCheck
import java.io.File
import kotlin.test.Test
import kotlin.test.assertContains
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertTrue

fun sample(name: String) = File(System.getProperty("samples"), name).readBytes()

/** Goes through JNA into the compiled PKHeX.Core library. */
class RealLibraryTest {
    private val core = PkhexCore(nativeBridge())

    @Test
    fun compiledLibraryIsComplete() {
        assertContains(core.selfCheck(sample("brilliant-diamond.bin")), "Brilliant Diamond")
        assertContains(core.selfCheck(sample("black2.sav")), "Black 2") // the phones' tests use this one
    }

    @Test
    fun opensSavesAndListsBoxes() {
        for ((file, generation, boxes) in listOf(Triple("black2.sav", 5, 24), Triple("brilliant-diamond.bin", 8, 40))) {
            val save = core.openSave(sample(file), file).save!!
            assertEquals(generation, save.generation)
            assertEquals("Ash", save.trainerName)
            assertEquals(boxes, save.boxCount)

            val (first, pikachu) = core.box(save, 0).slots.mapNotNull { it.pokemon }
            assertEquals(true, first.legal)
            assertEquals("Pikachu", pikachu.species)
            assertEquals("Sparky", pikachu.nickname)
            assertEquals(50, pikachu.level)
            assertTrue(pikachu.shiny)
            assertEquals(false, pikachu.legal)
            core.closeSave(save)
            assertEquals("invalid_save", assertFailsWith<PkhexException> { core.box(save, 0) }.code)
        }
    }

    /** Every kind of block data finds its properties in another way, which ahead-of-time compilation could break. */
    @Test
    fun blockDataIsComplete() {
        val question = core.openSave(sample("sword.bin"), "main", CHOOSE_TYPE).question!!
        val sword = question.options.first { "Sword" in it.label }.id
        for ((file, choice, least) in listOf(Triple("black2.sav", null, 30), Triple("sword.bin", sword, 500))) {
            val save = core.openSave(sample(file), "main", choice).save!!
            val blocks = core.openSaveEditor(save, "blocks").page
            assertTrue(blocks.found!! > least, "$file has ${blocks.found} blocks")
            val named = core.saveEditorPage(save, PageView("main", search = if (choice == null) "PlayerData" else "MyStatus")).page
            val block = core.saveEditorPage(save, PageView(named.sections.flatMap { it.fields }.first().id)).page
            val properties = block.sections.first { it.title == "Properties" }.fields
            assertTrue(properties.any { it.kind == FormField.INT }, "$file: $properties")
            core.closeSave(save)
        }
    }

    /** Some editors use parts of .NET that only fail once they are compiled ahead of time. */
    @Test
    fun everyPageOfTheOldGamesOpens() {
        for (file in listOf("red.sav", "ruby.sav", "emerald.sav", "platinum.sav", "soulsilver.sav", "black.sav", "black2.sav", "battle-revolution.bin")) {
            val opened = core.openSave(sample(file), "main")
            val save = opened.save ?: core.openSave(sample(file), "main", opened.question!!.options.first().id).save!!
            for (editor in core.saveEditors(save).editors) {
                for (tab in core.openSaveEditor(save, editor.id).pages) {
                    val fields = core.saveEditorPage(save, PageView(tab.id)).page.sections
                        .flatMap { section -> section.fields + section.table?.rows.orEmpty().flatMap { it.cells.filterNotNull() } }
                    fields.filter { it.kind == FormField.PAGE }.take(3).forEach { core.saveEditorPage(save, PageView(it.value!!.content)) }
                    if (file == "red.sav" && editor.id == "flags") assertTrue(fields.size >= 18, "Only ${fields.size} special encounters")
                    if (editor.id == "misc" && tab.id == "records") assertTrue(fields.size > 45, "Only ${fields.size} records in $file")
                }
            }
            core.closeSave(save)
        }
    }

    @Test
    fun rejectsFilesThatAreNotSaves() {
        for (data in listOf(ByteArray(0), ByteArray(1000), sample("black2.sav").copyOf(1024))) {
            assertEquals("unrecognized_save", assertFailsWith<PkhexException> { core.openSave(data, "main") }.code)
        }
    }

    @Test
    fun textKeepsAccentsAndOtherScripts() {
        val error = assertFailsWith<PkhexException> { core.call<Unit>("Pokémon.ポケモン.🎮") }
        assertContains(error.message!!, "Pokémon.ポケモン.🎮")
    }
}
