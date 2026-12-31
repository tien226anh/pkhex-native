package app.pkhexnative.features.boxes

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import app.pkhexnative.AppState
import app.pkhexnative.Prompt
import app.pkhexnative.core.BoxInfo
import app.pkhexnative.core.BoxLayout
import app.pkhexnative.core.BoxTool
import app.pkhexnative.core.BoxToolGroup
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.PokemonPreview
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.core.SlotGroup
import app.pkhexnative.core.SlotInfo
import app.pkhexnative.core.SlotRef
import app.pkhexnative.core.box
import app.pkhexnative.core.boxLayout
import app.pkhexnative.core.deletePokemon
import app.pkhexnative.core.moveBox
import app.pkhexnative.core.movePokemon
import app.pkhexnative.core.previewPokemon
import app.pkhexnative.core.runBoxTool
import app.pkhexnative.core.setBox
import app.pkhexnative.core.slotGroups
import app.pkhexnative.features.exchange.Exchange
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

/** A Pokémon for which the user is choosing a slot. */
data class Carried(val slot: SlotInfo, val copy: Boolean)

/** All places for Pokémon in the open save, and what can be done with them. */
class BoxState internal constructor(
    private val app: AppState,
    private val core: PkhexCore,
    private val scope: CoroutineScope,
    private val worker: CoroutineDispatcher,
) {
    /** The box on screen. Null if the save has none. */
    var box by mutableStateOf<BoxInfo?>(null)
        private set

    /** The party and the other places outside the boxes. */
    var groups by mutableStateOf<List<SlotGroup>>(emptyList())
        private set
    val hasParty get() = groups.any { group -> group.slots.any { it.at.area == SlotRef.PARTY } }
    var layout by mutableStateOf<BoxLayout?>(null)
        private set

    /** Whether all boxes are on screen, below each other. */
    var showsAll by mutableStateOf(false)

    /** The boxes read so far for [showsAll]. */
    private val all = mutableStateMapOf<Int, BoxInfo>()
    private val requested = mutableSetOf<Int>()

    /** Changes when the boxes in [all] may be out of date. */
    var revision by mutableIntStateOf(0)
        private set

    var carried by mutableStateOf<Carried?>(null)
        private set

    /** The slot whose actions are on screen. */
    var chosen by mutableStateOf<SlotInfo?>(null)
        private set
    var preview by mutableStateOf<Pair<SlotRef, PokemonPreview>?>(null)
        private set
    private var previewJob: Job? = null

    // Showing

    internal class Contents(val box: BoxInfo?, val groups: List<SlotGroup>, val layout: BoxLayout?)

    /** Blocks. */
    internal fun read(save: SaveInfo): Contents {
        val hasBoxes = save.boxCount > 0
        return Contents(
            if (hasBoxes) core.box(save, save.currentBox) else null,
            core.slotGroups(save),
            if (hasBoxes) core.boxLayout(save) else null,
        )
    }

    internal fun show(contents: Contents) {
        box = contents.box
        groups = contents.groups
        layout = contents.layout
        requested.clear()
        revision++
        choose(null)
    }

    /** For when another save is open. */
    internal fun reset(contents: Contents) {
        carried = null
        showsAll = false
        all.clear()
        show(contents)
    }

    fun show(index: Int) = app.run {
        val save = app.save ?: return@run
        if (index in 0 until save.boxCount) box = withContext(worker) { core.box(save, index) }
    }

    /** One of all boxes, or null until [need] has read it. */
    fun peek(index: Int): BoxInfo? = all[index]

    /** Reads a box that has come on screen. */
    fun need(index: Int) {
        val save = app.save ?: return
        if (!requested.add(index)) return
        val asked = revision
        scope.launch {
            val read = try {
                withContext(worker) { core.box(save, index, peek = true) }
            } catch (_: PkhexException) {
                return@launch // the save was closed
            }
            if (revision == asked) all[index] = read
        }
    }

    // Choosing

    /** Shows the actions for a slot, or hides them. */
    fun choose(slot: SlotInfo?) {
        chosen = slot
        loadPreview(slot?.takeIf { it.pokemon != null }?.at)
    }

    /** Whether a dialog is on top. */
    val covered get() = app.prompt != null || app.question != null || app.exchange.current != null

    fun loadPreview(at: SlotRef?) {
        previewJob?.cancel()
        if (at != preview?.first) preview = null
        val save = app.save ?: return
        if (at == null) return
        previewJob = scope.launch {
            preview = try {
                at to withContext(worker) { core.previewPokemon(save, at) }
            } catch (_: PkhexException) {
                null // the slot has changed in the meantime
            }
        }
    }

    /** Opens the Pokémon in a slot, or puts the carried one there. */
    fun tap(slot: SlotInfo) {
        val moving = carried
        when {
            moving != null -> drop(moving, slot)
            slot.editable -> app.editor.open(slot.at)
            slot.pokemon != null -> choose(slot)
        }
    }

    fun carry(slot: SlotInfo, copy: Boolean) {
        choose(null)
        carried = Carried(slot, copy)
    }

    fun cancelCarrying() {
        carried = null
    }

    private fun drop(moving: Carried, target: SlotInfo) {
        carried = null
        if (target.at != moving.slot.at) move(moving.slot.at, target.at, copy = moving.copy)
    }

    /** Asks what to put in a slot. */
    fun import(slot: SlotInfo) {
        choose(null)
        app.exchange.show(Exchange.Import(slot.at))
    }

    fun export(slot: SlotInfo) {
        choose(null)
        app.exchange.show(Exchange.Export(slot.pokemon?.name.orEmpty(), slot.at))
    }

    /** For the box on screen or all boxes. */
    fun showExchange(exchange: Exchange) = app.exchange.show(exchange)

    // Changing

    fun move(from: SlotRef, to: SlotRef, copy: Boolean = false, overwrite: Boolean = false) {
        if (from == to) return
        change("Discard and move") { save ->
            val moved = core.movePokemon(save, from, to, copy, overwrite)
            // The open editor stays with its Pokémon.
            val edited = app.editor.pokemon?.at
            val follow = when {
                copy -> edited
                edited == from -> moved.at
                edited == to && !overwrite -> from
                else -> edited
            }
            Change(moved.save, follow)
        }
    }

    fun delete(slot: SlotInfo) {
        choose(null)
        change("Discard and delete") { Change(core.deletePokemon(it, slot.at)) }
    }

    fun set(index: Int, name: String? = null, wallpaper: Int? = null, unlocked: Int? = null) =
        change("Discard and change") { Change(core.setBox(it, index, name, wallpaper, unlocked)) }

    fun moveBox(index: Int, to: Int) = change("Discard and move") { save ->
        val changed = core.moveBox(save, index, to)
        val at = app.editor.pokemon?.at
        val group = at?.takeIf { it.area == SlotRef.BOX }?.group
        val follow = when {
            group == null -> at
            group == index -> at.copy(group = to)
            group in (index + 1)..to -> at.copy(group = group - 1)
            group in to..<index -> at.copy(group = group + 1)
            else -> at
        }
        Change(changed, follow)
    }

    /** @param index null for all boxes */
    fun run(group: BoxToolGroup, tool: BoxTool, index: Int?, reverse: Boolean) {
        val act = {
            change("Discard and continue") { save ->
                val result = core.runBoxTool(save, tool.id, index, reverse)
                val message = when {
                    result.count == 0 && result.skipped == 0 -> "There is nothing to change."
                    result.skipped > 0 -> "${result.count} Pokémon changed. ${result.skipped} could not be changed."
                    group.id == BoxToolGroup.SORT -> null
                    group.id == BoxToolGroup.DELETE -> "${result.count} Pokémon deleted. You can undo this."
                    else -> "${result.count} Pokémon changed. You can undo this."
                }
                Change(
                    result.save,
                    app.editor.pokemon?.at,
                    message?.let { Prompt("${group.title}: ${tool.label}", it) })
            }
        }
        if (group.id == BoxToolGroup.DELETE) {
            val where = if (index == null) "all boxes" else "this box"
            app.ask(
                Prompt(
                    "Delete Pokémon?",
                    "${group.title}: ${tool.label}, in $where. Pokémon in battle teams stay.",
                    "Delete",
                    onAccept = act
                )
            )
        } else {
            act()
        }
    }

    /** @property editorAt where the Pokémon in the editor is now */
    internal class Change(val save: SaveInfo, val editorAt: SlotRef? = null, val prompt: Prompt? = null)

    internal fun change(accept: String, action: (SaveInfo) -> Change) = app.editor.ifChangesMayBeLost(accept) {
        app.run {
            val save = app.save ?: return@run
            val changed = withContext(worker) { action(save) }
            app.show(changed.save)
            app.editor.reload(changed.save, changed.editorAt ?: app.editor.pokemon?.at)
            changed.prompt?.let(app::ask)
        }
    }
}
