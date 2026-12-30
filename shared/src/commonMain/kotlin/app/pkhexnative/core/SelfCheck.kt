package app.pkhexnative.core

import app.pkhexnative.features.exchange.readPicture
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonPrimitive

@Serializable
data class CoreCheck(val pkhexVersion: String, val batchEditor: Boolean, val blocks: Int, val cryptography: Boolean)

/**
 * Checks that this platform's build of PKHeX.Core is complete. Ahead-of-time compilation can drop features
 * without any error, so every platform's tests run this. Throws if something is missing.
 */
fun PkhexCore.selfCheck(sampleSave: ByteArray): String {
    val check: CoreCheck = call("core.check")
    check(check.batchEditor) { "The batch editor changes nothing." }
    check(check.blocks == 35) { "Black 2 has ${check.blocks} blocks instead of 35." }
    check(check.cryptography) { "Cryptography does not work." }

    val bytes = ByteArray(100_000) { it.toByte() }
    check(take(call("core.echo", bytes)).contentEquals(bytes)) { "Binary data was changed on the way." }

    val save = checkNotNull(openSave(sampleSave, "main").save) { "The sample was not recognised." }
    val pokemon = pokemon(save)
    check(pokemon.map { it.legal } == listOf(true, false)) { "The sample's legality results are wrong." }

    check(export(save, "main").data.contentEquals(sampleSave)) { "Exporting an unchanged save changed it." }
    val changed = deletePokemon(save, SlotRef.box(0, 1))
    check(changed.dirty && pokemon(changed).size == 1) { "Deleting did not work." }
    check(!undo(changed).dirty && export(save, "main").data.contentEquals(sampleSave)) { "Undo did not restore the save." }

    // PKHeX finds ribbons through reflection.
    val ribbons = loadPokemon(save, SlotRef.box(0, 1), "ribbons").page.sections.sumOf { it.fields.size }
    check(ribbons > 50) { "Only $ribbons ribbons were found." }
    setField(save, "main", "nickname", JsonPrimitive("Bolt"))
    val stored = storePokemon(save, "main").save
    check(pokemon(stored)[1].nickname == "Bolt") { "Editing did not work." }
    check(!undo(stored).dirty && export(save, "main").data.contentEquals(sampleSave)) { "Undo did not restore the Pokémon." }

    val moved = movePokemon(save, SlotRef.box(0, 1), SlotRef.box(2, 3))
    check(moved.at == SlotRef.box(2, 3) && box(moved.save, 2).slots[3].pokemon?.nickname == "Sparky") { "Moving did not work." }
    check(runBoxTool(save, "SortSpecies", box = 0, reverse = false).count == 1) { "Sorting did not work." }

    // Making and reading a QR code uses two more libraries, and Showdown sets use PKHeX's texts.
    importText(save, "Bolt (Pikachu) @ Light Ball\nAbility: Static\n- Thunderbolt").let {
        check(it.usable == 1) { "A Showdown set was not read: ${it.items.map { item -> item.problem }}" }
    }
    val bolt = storeImport(save, ImportMode.Empty, box = 4)
    check(box(bolt.save, 4).slots[0].pokemon?.nickname == "Bolt") { "Importing did not work." }
    clearImport(save)
    val code = readPicture(exportQr(save, SlotRef.box(4, 0)).picture)
    check(importPicture(save, "code", code).items.single().pokemon?.nickname == "Bolt") { "The QR code was not read." }
    clearImport(save)
    val archive = exportBoxes(save, box = 4, FolderNames.Name, FileNumbers.Slot)
    check(importFile(save, archive.name, archive.data).usable == 1) { "An archive was not read." }

    // The block data editor finds the properties of PKHeX's classes through reflection.
    fun fields(page: FormPage) = page.sections.flatMap { it.fields }
    val blocks = openSaveEditor(save, "blocks").page
    check((blocks.found ?: 0) >= 35) { "Only ${blocks.found} blocks were found." }
    val pages = sequenceOf(blocks) + fields(blocks).asSequence().filter { it.kind == FormField.PAGE }.map { saveEditorPage(save, PageView(it.id)).page }
    check(pages.any { page -> fields(page).any { it.kind == FormField.INT } }) { "No block has properties to change." }

    openSaveEditor(save, "items")
    runSaveAction(save, PageView("0"), "giveAll")
    commitSaveEditor(save)
    check((openSaveEditor(save, "items").page.found ?: 0) > 20) { "A save editor did not work." }
    cancelSaveEditor(save)
    closeSave(save)
    return "PKHeX ${check.pkhexVersion}, ${save.game} read"
}

private fun PkhexCore.pokemon(save: SaveInfo) = box(save, 0).slots.mapNotNull { it.pokemon }
