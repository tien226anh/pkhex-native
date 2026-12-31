package app.pkhexnative.features.boxes

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import app.pkhexnative.AppState
import app.pkhexnative.Notice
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
data class Carried(val at: SlotRef, val name: String, val copy: Boolean)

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
    val party get() = groups.firstOrNull { it.isParty }

    /** The daycare and the like. */
    val others get() = groups.filter { !it.isParty }
    private val SlotGroup.isParty get() = slots.any { it.at.area == SlotRef.PARTY }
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

    /** All slots of the box, party or other place that [at] is in. */
    internal suspend fun beside(at: SlotRef): List<SlotInfo> {
        val shown = groups.map { it.slots } + listOfNotNull(box?.slots)
        return shown.firstOrNull { slots -> slots.any { it.at == at } }
            ?: app.save?.let { save -> withContext(worker) { core.box(save, at.group, peek = true) }.slots }.orEmpty()
    }

    /** What to call a slot in a message. */
    private fun name(at: SlotRef) = when (at.area) {
        SlotRef.BOX -> "${layout?.boxes?.getOrNull(at.group)?.name ?: "Box ${at.group + 1}"}, slot ${at.slot + 1}"
        SlotRef.PARTY -> "the party"
        else -> groups.firstOrNull { group -> group.slots.any { it.at == at } }?.title ?: "its new place"
    }

    /** Opens the Pokémon in a slot, or puts the carried one there. */
    fun tap(slot: SlotInfo) {
        val moving = carried
        when {
            moving != null -> drop(moving, slot)
            slot.editable -> edit(slot.at)
            slot.pokemon != null -> choose(slot)
        }
    }

    fun edit(at: SlotRef) {
        choose(null)
        app.editor.open(at)
    }

    /** Lets the user choose a slot for a Pokémon. */
    fun carry(at: SlotRef, name: String, copy: Boolean) {
        choose(null)
        carried = Carried(at, name, copy)
    }

    fun cancelCarrying() {
        carried = null
    }

    private fun drop(moving: Carried, target: SlotInfo) {
        carried = null
        if (target.at != moving.at) move(moving.at, target.at, copy = moving.copy)
    }

    /** Asks what to put in a slot. */
    fun import(at: SlotRef) {
        choose(null)
        app.exchange.show(Exchange.Import(at))
    }

    fun paste(at: SlotRef) {
        choose(null)
        app.exchange.show(Exchange.Paste(at))
    }

    fun export(at: SlotRef, name: String) {
        choose(null)
        app.exchange.show(Exchange.Export(name, at))
    }

    /** For the box on screen or all boxes. */
    fun showExchange(exchange: Exchange) = app.exchange.show(exchange)

    // Changing

    fun move(from: SlotRef, to: SlotRef, copy: Boolean = false, overwrite: Boolean = false) {
        if (from == to) return
        change { save ->
            val name = core.previewPokemon(save, from).pokemon.name
            val moved = core.movePokemon(save, from, to, copy, overwrite)
            // The card stays with its Pokémon.
            val edited = app.editor.pokemon?.at
            val follow = when {
                copy -> edited
                edited == from -> moved.at
                edited == to && !overwrite -> from
                else -> edited
            }
            Change(moved.save, follow, Notice(if (copy) "$name was copied to ${name(moved.at)}." else "$name is now in ${name(moved.at)}."))
        }
    }

    /** The slot stays on the card, unless [close] is set. */
    fun delete(at: SlotRef, name: String, close: Boolean = false) {
        choose(null)
        change { save ->
            if (close) app.editor.closeNow()
            Change(core.deletePokemon(save, at), notice = Notice("$name was deleted."))
        }
    }

    fun set(index: Int, name: String? = null, wallpaper: Int? = null, unlocked: Int? = null) =
        change { Change(core.setBox(it, index, name, wallpaper, unlocked)) }

    fun moveBox(index: Int, to: Int) = change { save ->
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
            change { save ->
                val result = core.runBoxTool(save, tool.id, index, reverse)
                val text = when {
                    result.count == 0 && result.skipped == 0 -> "There was nothing to change."
                    result.skipped > 0 -> "${result.count} Pokémon changed. ${result.skipped} could not be changed."
                    group.id == BoxToolGroup.SORT -> "Sorted."
                    group.id == BoxToolGroup.DELETE -> "${result.count} Pokémon deleted."
                    else -> "${result.count} Pokémon changed."
                }
                Change(result.save, notice = Notice(text, canUndo = result.count > 0))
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

    /** @property editorAt where the Pokémon on the card is now, if it moved */
    internal class Change(val save: SaveInfo, val editorAt: SlotRef? = null, val notice: Notice? = null)

    /** Changes the save, where [action] may block. */
    internal fun change(action: suspend (SaveInfo) -> Change) = app.run {
        app.leave()
        val save = app.save ?: return@run
        val changed = withContext(worker) { action(save) }
        app.refresh(changed.save, changed.editorAt ?: app.editor.pokemon?.at)
        changed.notice?.let(app::tell)
    }
}
