package app.pkhexnative.core

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.put

/** The Pokémon in the editor. A save has at most one, and it is only in its slot after [storePokemon]. */
@Serializable
data class PokemonState(
    val at: SlotRef,
    /** What to call the place, for example "Box 1, slot 2". */
    val place: String,
    /** The slot is empty, so this is a new Pokémon. */
    val isNew: Boolean,
    /** Whether there are changes that are not in the slot. */
    val dirty: Boolean,
    val speciesId: Int,
    val species: String,
    val nickname: String,
    val level: Int,
    val shiny: Boolean,
    val egg: Boolean,
    val legal: Boolean,
    /** How many problems make it illegal. */
    val problems: Int,
    /** The name of its picture. */
    val sprite: String,
    val types: List<PokemonType>,
    /** "Male", "Female" or null. */
    val gender: String? = null,
    val pages: List<PageInfo>,
    /** The page that was asked for. */
    val page: FormPage,
)

@Serializable
data class PokemonType(val id: Int, val name: String)

/** [parent] is the page that leads to this one, for pages that are not tabs. */
@Serializable
data class PageInfo(val id: String, val title: String, val parent: String? = null)

@Serializable
class StoredPokemon(val save: SaveInfo, val pokemon: PokemonState)

/** Opens the Pokémon in a slot, or a new one if the slot is empty. */
fun PkhexCore.loadPokemon(save: SaveInfo, at: SlotRef, page: String? = null): PokemonState = call("pokemon.load") {
    put(save)
    put("at", at)
    put("page", page)
}

fun PkhexCore.pokemonPage(save: SaveInfo, page: String): PokemonState = call("pokemon.page") {
    put(save)
    put("page", page)
}

/** Changes one field and everything that depends on it. If this fails, the Pokémon stays as it was. */
fun PkhexCore.setField(save: SaveInfo, page: String, field: String, value: JsonElement): PokemonState = call("pokemon.set") {
    put(save)
    put("page", page)
    put("field", field)
    put("value", value)
}

fun PkhexCore.runAction(save: SaveInfo, page: String, action: String): PokemonState = call("pokemon.action") {
    put(save)
    put("page", page)
    put("action", action)
}

/** The moves that the Pokémon in the editor can know. */
fun PkhexCore.legalMoves(save: SaveInfo): Set<Int> = call<LegalMoves>("pokemon.legalMoves") { put(save) }.moves.toSet()

/** Puts the edited Pokémon in its slot. */
fun PkhexCore.storePokemon(save: SaveInfo, page: String): StoredPokemon = call("pokemon.store") {
    put(save)
    put("page", page)
}

fun PkhexCore.closePokemon(save: SaveInfo) {
    call<Done>("pokemon.close") { put(save) }
}

@Serializable
private class LegalMoves(val moves: List<Int>)
