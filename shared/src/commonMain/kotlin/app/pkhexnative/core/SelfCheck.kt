package app.pkhexnative.core

import kotlinx.serialization.Serializable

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
    val pokemon = box(save, 0).pokemon
    check(pokemon.map { it.legal } == listOf(true, false)) { "The sample's legality results are wrong." }

    check(export(save, "main").data.contentEquals(sampleSave)) { "Exporting an unchanged save changed it." }
    val changed = deletePokemon(save, 0, 1)
    check(changed.dirty && box(changed, 0).pokemon.size == 1) { "Deleting did not work." }
    check(!undo(changed).dirty && export(save, "main").data.contentEquals(sampleSave)) { "Undo did not restore the save." }
    closeSave(save)
    return "PKHeX ${check.pkhexVersion}, ${save.game} read"
}
