package app.pkhexnative.core

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObjectBuilder
import kotlinx.serialization.json.encodeToJsonElement
import kotlinx.serialization.json.put

/**
 * A place for one Pokémon. All numbers count from 0.
 *
 * @property group the box, daycare or team, and 0 elsewhere
 */
@Serializable
data class SlotRef(val area: String, val group: Int, val slot: Int) {
    companion object {
        const val BOX = "box"
        const val PARTY = "party"

        fun box(box: Int, slot: Int) = SlotRef(BOX, box, slot)
    }
}

@Serializable
data class SlotInfo(
    val at: SlotRef,
    /** Whether Pokémon can be put here and changed here. From other places they can only be copied. */
    val editable: Boolean,
    /** What the game uses the slot for, such as "Team 1". */
    val marks: List<String> = emptyList(),
    val pokemon: PokemonInfo? = null,
)

@Serializable
data class BoxInfo(val index: Int, val name: String, val slots: List<SlotInfo>)

/** Slots outside the boxes, such as the party. */
@Serializable
data class SlotGroup(val title: String, val slots: List<SlotInfo>, val notes: List<String> = emptyList())

@Serializable
data class PokemonInfo(
    val speciesId: Int,
    val species: String,
    val nickname: String,
    val level: Int,
    val shiny: Boolean,
    val egg: Boolean,
    /** Null where the game stores too little to judge it. */
    val legal: Boolean? = null,
    /** The name of its picture. */
    val sprite: String,
    /** The name of the picture of its item, if it holds one. */
    val itemSprite: String? = null,
) {
    val name get() = if (egg) "Egg" else nickname.ifBlank { species }
}

/** What there is to know at a glance. */
@Serializable
data class PokemonPreview(
    val place: String,
    val pokemon: PokemonInfo,
    val ballSprite: String? = null,
    val details: List<String>,
    val moves: List<PreviewMove>,
    val problems: List<String>,
    val encounter: List<String>,
    val types: List<PokemonType>,
)

@Serializable
data class PreviewMove(val name: String, val type: String, val typeId: Int, val legal: Boolean)

@Serializable
class MovedPokemon(val save: SaveInfo, val at: SlotRef)

/** @param peek only look, without making it the box the save is at */
fun PkhexCore.box(save: SaveInfo, index: Int, peek: Boolean = false): BoxInfo = call("slots.box") {
    put(save)
    put("index", index)
    put("peek", peek)
}

/** All places outside the boxes. */
fun PkhexCore.slotGroups(save: SaveInfo): List<SlotGroup> = call<Groups>("slots.groups") { put(save) }.groups

fun PkhexCore.previewPokemon(save: SaveInfo, at: SlotRef): PokemonPreview = call("slots.preview") {
    put(save)
    put("at", at)
}

/**
 * Two Pokémon trade places, unless [copy] or [overwrite] says otherwise.
 *
 * @return where the Pokémon is now, which can differ from [to] because some places have no gaps
 */
fun PkhexCore.movePokemon(save: SaveInfo, from: SlotRef, to: SlotRef, copy: Boolean = false, overwrite: Boolean = false): MovedPokemon =
    call("slots.move") {
        put(save)
        put("from", from)
        put("to", to)
        put("copy", copy)
        put("overwrite", overwrite)
    }

fun PkhexCore.deletePokemon(save: SaveInfo, at: SlotRef): SaveInfo = call("slots.delete") {
    put(save)
    put("at", at)
}

internal fun JsonObjectBuilder.put(name: String, at: SlotRef) = put(name, Json.encodeToJsonElement(at))

@Serializable
private class Groups(val groups: List<SlotGroup>)
