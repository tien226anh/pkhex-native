package app.pkhexnative.core

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.put

@Serializable
data class BoxInfo(val index: Int, val name: String, val slotCount: Int, val pokemon: List<PokemonInfo>)

@Serializable
data class PokemonInfo(
    val slot: Int,
    val speciesId: Int,
    val species: String,
    val form: String,
    val nickname: String,
    val level: Int,
    val shiny: Boolean,
    val egg: Boolean,
    val legal: Boolean,
    val legalityReport: String,
)

/** Boxes count from 0. */
fun PkhexCore.box(save: SaveInfo, index: Int): BoxInfo = call("slots.box") {
    put(save)
    put("index", index)
}

fun PkhexCore.deletePokemon(save: SaveInfo, box: Int, slot: Int): SaveInfo = call("slots.delete") {
    put(save)
    put("box", box)
    put("slot", slot)
}
