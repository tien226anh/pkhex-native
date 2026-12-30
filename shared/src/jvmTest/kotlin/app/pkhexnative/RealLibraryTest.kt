package app.pkhexnative

import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.box
import app.pkhexnative.core.closeSave
import app.pkhexnative.core.openSave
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
