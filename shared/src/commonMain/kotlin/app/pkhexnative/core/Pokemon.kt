package app.pkhexnative.core

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.put

/** The Pokémon in the editor. A save has at most one. It is the one in its slot, because every change is stored at once. */
@Serializable
data class PokemonState(
    val at: SlotRef,
    /** What to call the place, for example "Box 1, slot 2". */
    val place: String,
    /** The slot is empty. Choosing a species puts a new Pokémon there. */
    val isNew: Boolean,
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
    /** The first problem. */
    val issue: PokemonIssue? = null,
    /** All pages but the card. */
    val pages: List<PageInfo>,
    /** What matters most, on one page. */
    val card: FormPage,
    /** The page that was asked for, if any. */
    val page: FormPage? = null,
) {
    val name get() = if (egg) "Egg" else nickname.ifBlank { species }

    companion object {
        /** The id of [card]. */
        const val CARD = "card"
    }
}

@Serializable
data class PokemonIssue(val text: String)

/**
 * What would make the Pokémon legal.
 *
 * @property changes with what matters most first, or empty if nothing was found
 * @property problem the problem that is left if nothing was found
 */
@Serializable
data class PokemonFix(val changes: List<PokemonChange>, val problem: String? = null)

/** @property important something is lost that the user may care about */
@Serializable
data class PokemonChange(val label: String, val before: String, val after: String, val important: Boolean = false)

@Serializable
data class PokemonType(val id: Int, val name: String)

/**
 * @property parent the page that leads to this one, for pages that are not tabs
 * @property summary what is on it, in one line
 */
@Serializable
data class PageInfo(val id: String, val title: String, val parent: String? = null, val summary: String? = null)

/** The save and the Pokémon after a change. */
@Serializable
class PokemonChanged(val save: SaveInfo, val pokemon: PokemonState)

/** @property notes what could not be used */
@Serializable
class PokemonImported(val save: SaveInfo, val pokemon: PokemonState, val notes: List<String>)

/** Opens the Pokémon in a slot, or a new one if the slot is empty. [open] is the page to return besides the card. */
fun PkhexCore.loadPokemon(save: SaveInfo, at: SlotRef, open: String? = null): PokemonState = call("pokemon.load") {
    put(save)
    put("at", at)
    put("page", open)
}

fun PkhexCore.pokemonPage(save: SaveInfo, open: String?): PokemonState = call("pokemon.page") {
    put(save)
    put("page", open)
}

/**
 * Changes one field and everything that depends on it, and stores the Pokémon. If this fails, all stays as it was.
 *
 * @param page the page with the field, which can be [PokemonState.CARD]
 * @param open the page to return besides the card
 * @param preview only shows what would change
 */
fun PkhexCore.setField(
    save: SaveInfo, page: String, field: String, value: JsonElement, open: String? = null, preview: Boolean = false,
): PokemonChanged = call("pokemon.set") {
    put(save)
    put("page", page)
    put("field", field)
    put("value", value)
    put("open", open)
    put("preview", preview)
}

fun PkhexCore.runAction(save: SaveInfo, page: String, action: String, open: String? = null): PokemonChanged = call("pokemon.action") {
    put(save)
    put("page", page)
    put("action", action)
    put("open", open)
}

/** Looks for what makes the Pokémon legal, for up to 5 seconds. This changes nothing yet. */
fun PkhexCore.findFix(save: SaveInfo): PokemonFix = call("pokemon.fix") { put(save) }

/** Does what [findFix] has found. It is refused if the Pokémon has changed since then. */
fun PkhexCore.applyFix(save: SaveInfo, open: String? = null): PokemonChanged = call("pokemon.fix.apply") {
    put(save)
    put("open", open)
}

/** Changes the Pokémon in the editor to what a Showdown set says. */
fun PkhexCore.applySet(save: SaveInfo, text: String, open: String? = null): PokemonImported = call("pokemon.import") {
    put(save)
    put("text", text)
    put("open", open)
}

/** The moves that the Pokémon in the editor can know. */
fun PkhexCore.legalMoves(save: SaveInfo): Set<Int> = call<LegalMoves>("pokemon.legalMoves") { put(save) }.moves.toSet()

fun PkhexCore.closePokemon(save: SaveInfo) {
    call<Done>("pokemon.close") { put(save) }
}

@Serializable
private class LegalMoves(val moves: List<Int>)
