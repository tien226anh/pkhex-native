package app.pkhexnative.features.boxes

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.RectangleShape
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.BoxInfo
import app.pkhexnative.core.FormOption
import app.pkhexnative.core.SlotGroup
import app.pkhexnative.core.SlotInfo
import app.pkhexnative.core.SlotRef
import app.pkhexnative.features.exchange.Exchange
import app.pkhexnative.ui.Action
import app.pkhexnative.ui.ActionButton
import app.pkhexnative.ui.FormOptions
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.MenuButton
import app.pkhexnative.ui.PickerDialog
import app.pkhexnative.ui.Weight
import kotlinx.coroutines.delay

/**
 * The boxes, then the party and all other places for Pokémon.
 *
 * @param selected the slot of the Pokémon in the editor, if that is on screen too
 */
@Composable
fun BoxScreen(state: BoxState, boxCount: Int, enabled: Boolean, selected: SlotRef?, modifier: Modifier = Modifier) {
    val box = state.box
    if (box == null && state.groups.isEmpty()) {
        Box(modifier, Alignment.Center) { Text("This save has no boxes.") }
        return
    }
    val dragging = remember { Dragging() }
    val gestures = with(dragging) {
        Modifier.area(
            menuOpen = { state.chosen != null },
            onMenu = { if (state.carried == null) state.choose(it) },
            onDrop = { from, to, copy, overwrite -> state.move(from.at, to.at, copy, overwrite) },
        )
    }
    BoxWithConstraints(modifier.fillMaxWidth().then(gestures), Alignment.TopCenter) {
        val roomy = maxWidth >= 520.dp
        Column(Modifier.widthIn(max = MAX_WIDTH)) {
            state.carried?.let { CarryingBanner(it, state::cancelCarrying) }
            if (box != null) BoxHeader(state, box, boxCount, enabled, roomy, dragging)
            val room = SlotRoom(
                state,
                selected,
                dragging,
                height = if (roomy) 84.dp else 74.dp,
                gap = if (roomy) 6.dp else 5.dp
            )
            SlotList(room, box, boxCount, Modifier.weight(1f))
        }
        dragging.drag?.let { Box(Modifier.matchParentSize()) { DraggedPokemon(it) } }
    }
    if (box != null && !state.showsAll) TurnPages(dragging) { state.show((state.box?.index ?: 0) + it) }
    HoverPreview(state, dragging)
    if (dragging.touch || state.chosen?.editable == false) state.chosen?.let { SlotSheet(state, it) }
}

private enum class BoxDialog { Details, Tools }

/** The top of the panel with the slots of the box. */
@Composable
private fun BoxHeader(
    state: BoxState,
    box: BoxInfo,
    boxCount: Int,
    enabled: Boolean,
    roomy: Boolean,
    dragging: Dragging
) = Row(
    Modifier.fillMaxWidth().clip(PANEL_TOP).background(MaterialTheme.colorScheme.surfaceContainerLow)
        .padding(start = 4.dp, end = 4.dp, top = 6.dp),
    verticalAlignment = Alignment.CenterVertically,
) {
    var choosing by remember { mutableStateOf(false) }
    var dialog by remember { mutableStateOf<BoxDialog?>(null) }
    if (state.showsAll) {
        Text(
            "All boxes",
            Modifier.padding(start = 12.dp).weight(1f).semantics { heading() },
            style = MaterialTheme.typography.titleMedium
        )
    } else {
        IconButton(
            { state.show(box.index - 1) },
            with(dragging) { Modifier.arrow(-1) },
            enabled = enabled && box.index > 0
        ) {
            Icon(Icons.Previous, "Previous box")
        }
        IconButton(
            { state.show(box.index + 1) },
            with(dragging) { Modifier.arrow(1) },
            enabled = enabled && box.index < boxCount - 1
        ) {
            Icon(Icons.Next, "Next box")
        }
        Row(
            Modifier.weight(1f).clip(MaterialTheme.shapes.small).clickable(role = Role.DropdownList) { choosing = true }
                .heightIn(min = 44.dp).padding(horizontal = 6.dp),
            Arrangement.spacedBy(6.dp),
            Alignment.CenterVertically,
        ) {
            Text(
                box.name,
                Modifier.weight(1f, fill = false),
                style = MaterialTheme.typography.titleMedium,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis
            )
            Text(
                "${box.index + 1} of $boxCount",
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                style = MaterialTheme.typography.bodyMedium,
                maxLines = 1,
            )
            Icon(
                Icons.Down,
                contentDescription = null,
                Modifier.size(16.dp),
                MaterialTheme.colorScheme.onSurfaceVariant
            )
        }
    }
    val import = { state.showExchange(Exchange.Import(at = null)) }
    if (roomy) {
        ActionButton("Sort", { dialog = BoxDialog.Tools }, Modifier.padding(end = 6.dp), Weight.Quiet, Icons.Sort)
        ActionButton("Import", import, weight = Weight.Quiet, icon = Icons.Plus)
    }
    MenuButton(
        listOfNotNull(
            Action("Sort and change", Icons.Sort) { dialog = BoxDialog.Tools },
            Action("Import Pokémon", Icons.Plus, run = import),
            Action("Export boxes", Icons.Export) { state.showExchange(Exchange.ExportBoxes) },
            Action("Name, wallpaper and position", Icons.Edit) {
                dialog = BoxDialog.Details
            }.takeIf { !state.showsAll },
            Action(if (state.showsAll) "Show one box" else "Show all boxes", Icons.Boxes) {
                state.showsAll = !state.showsAll
            },
        ),
    ) { open -> IconButton(open) { Icon(Icons.More, "Box options") } }

    if (choosing) {
        val boxes = state.layout?.boxes.orEmpty().mapIndexed { index, detail -> FormOption(index, detail.name) }
        PickerDialog("Go to box", FormOptions(boxes), box.index, { choosing = false }, state::show)
    }
    val layout = state.layout ?: return@Row
    when (dialog) {
        BoxDialog.Details -> BoxDetailsDialog(state, box, layout) { dialog = null }
        BoxDialog.Tools -> BoxToolsDialog(state, box, layout) { dialog = null }
        null -> {}
    }
}

@Composable
private fun CarryingBanner(carried: Carried, onCancel: () -> Unit) = Surface(
    Modifier.fillMaxWidth().padding(bottom = 8.dp),
    MaterialTheme.shapes.small,
    MaterialTheme.colorScheme.tertiaryContainer,
) {
    Row(Modifier.padding(start = 12.dp), verticalAlignment = Alignment.CenterVertically) {
        val name = carried.slot.pokemon?.name.orEmpty()
        val text = if (carried.copy) {
            "Copy $name: choose a slot. A Pokémon there is replaced."
        } else {
            "Move $name: choose a slot. A Pokémon there trades places."
        }
        Text(text, Modifier.weight(1f).padding(vertical = 8.dp), style = MaterialTheme.typography.bodyMedium)
        TextButton(onCancel) { Text("Cancel") }
    }
}

/** What all slots on screen have in common. */
private class SlotRoom(val state: BoxState, val selected: SlotRef?, val dragging: Dragging, val height: Dp, val gap: Dp)

@Composable
private fun SlotList(room: SlotRoom, box: BoxInfo?, boxCount: Int, modifier: Modifier) {
    val state = room.state
    val list = rememberLazyListState()
    // Every box starts at its top, but changing a box does not scroll.
    LaunchedEffect(state.showsAll) { list.scrollToItem(0) }
    LazyColumn(modifier, list, PaddingValues(bottom = 16.dp)) {
        if (box != null && state.showsAll) {
            repeat(boxCount) { index -> wholeBox(room, index, box.slots.size, last = index == boxCount - 1) }
        } else if (box != null) {
            slots(room, "box", box.slots.size, last = true) { Slot(room, box.slots[it], "Slot ${it + 1}") }
        }
        state.groups.forEachIndexed { index, group -> group(room, index, group) }
    }
}

private fun LazyListScope.wholeBox(room: SlotRoom, index: Int, size: Int, last: Boolean) {
    title("title $index", room.state.layout?.boxes?.getOrNull(index)?.name ?: "Box ${index + 1}")
    slots(room, "$index", size, last) { slot ->
        LaunchedEffect(index, room.state.revision) { room.state.need(index) }
        // Boxes that are not read yet look empty but cannot be used.
        val info = room.state.peek(index)?.slots?.get(slot)
        Slot(room, info ?: SlotInfo(SlotRef.box(index, slot), editable = false), "Box ${index + 1}, slot ${slot + 1}")
    }
}

/** A panel of its own. */
private fun LazyListScope.group(room: SlotRoom, index: Int, group: SlotGroup) {
    item("space $index") { Spacer(Modifier.height(12.dp)) }
    title("group $index", group.title, PANEL_TOP)
    slots(room, "group $index", group.slots.size, last = group.notes.isEmpty()) {
        Slot(
            room,
            group.slots[it],
            "${group.title} ${it + 1}"
        )
    }
    if (group.notes.isNotEmpty()) {
        item("notes $index") {
            Column(Modifier.panel(PANEL_BOTTOM).padding(start = 14.dp, end = 14.dp, bottom = 12.dp)) {
                group.notes.forEach {
                    Text(
                        it,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                        style = MaterialTheme.typography.bodySmall
                    )
                }
            }
        }
    }
}

private fun LazyListScope.title(key: String, text: String, shape: Shape = RectangleShape) = item(key) {
    Text(
        text, Modifier.panel(shape).padding(start = 14.dp, top = 12.dp, bottom = 4.dp).semantics { heading() },
        style = MaterialTheme.typography.titleMedium,
    )
}

/** Lines of six slots. The background of the lines makes up a panel. [last] is true if it ends here. */
private fun LazyListScope.slots(
    room: SlotRoom,
    key: String,
    count: Int,
    last: Boolean,
    slot: @Composable (Int) -> Unit
) {
    val lines = (count + COLUMNS - 1) / COLUMNS
    items(lines, key = { "$key line $it" }) { line ->
        val end = last && line == lines - 1
        Row(
            Modifier.panel(if (end) PANEL_BOTTOM else RectangleShape).padding(horizontal = 10.dp)
                .padding(top = room.gap, bottom = if (end) 10.dp else 0.dp),
            Arrangement.spacedBy(room.gap),
        ) {
            repeat(COLUMNS) { column ->
                val index = line * COLUMNS + column
                Box(Modifier.weight(1f)) { if (index < count) slot(index) }
            }
        }
    }
}

@Composable
private fun Modifier.panel(shape: Shape) =
    fillMaxWidth().clip(shape).background(MaterialTheme.colorScheme.surfaceContainerLow)

@Composable
private fun Slot(room: SlotRoom, slot: SlotInfo, label: String) = Box {
    val [state, dragging] = room.state to room.dragging
    val highlight = when (slot.at) {
        dragging.target?.at -> Highlight.Target
        dragging.drag?.slot?.at, state.carried?.slot?.at -> Highlight.Source
        room.selected -> Highlight.Selected
        else -> Highlight.None
    }
    val tap = { state.tap(slot) }
    val menu = { if (state.carried == null) state.choose(slot) }
    SlotCell(
        slot, label, highlight, tap, menu, onLongPress = { if (dragging.touch) menu() else dragging.onSlowClick(tap) },
        with(dragging) { Modifier.height(room.height).slot(slot) },
    )
    if (dragging.touch) return@Box
    if (state.chosen?.at == slot.at && slot.editable) SlotMenu(state, slot)
    val preview = state.preview?.takeIf { it.first == slot.at }?.second
    if (preview != null && state.chosen == null && dragging.drag == null) PreviewPopup(preview)
}

/** Shows the facts about a Pokémon when the mouse rests on it. */
@Composable
private fun HoverPreview(state: BoxState, dragging: Dragging) {
    if (dragging.touch || state.chosen != null) return
    val at = dragging.hovered?.takeIf { it.pokemon != null && dragging.drag == null && !state.covered }?.at
    LaunchedEffect(at, state.revision) {
        state.loadPreview(null)
        if (at != null) {
            delay(500)
            state.loadPreview(at)
        }
    }
}

/** As in the games. */
private const val COLUMNS = 6

private val PANEL_TOP = RoundedCornerShape(topStart = 16.dp, topEnd = 16.dp)
private val PANEL_BOTTOM = RoundedCornerShape(bottomStart = 16.dp, bottomEnd = 16.dp)

/** Wider slots would only be emptier. */
private val MAX_WIDTH = 760.dp
