package app.pkhexnative.features.boxes

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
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
import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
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
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.RectangleShape
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.graphics.compositeOver
import androidx.compose.ui.input.pointer.PointerEventType
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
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
import app.pkhexnative.ui.FormOptions
import app.pkhexnative.ui.Heading
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.MenuButton
import app.pkhexnative.ui.PickerDialog
import kotlinx.coroutines.delay

/**
 * The party and the box, then all other places for Pokémon.
 *
 * @param selected the slot of the Pokémon on the card, if that is on screen too
 */
@Composable
fun BoxScreen(
    state: BoxState,
    boxCount: Int,
    selected: SlotRef?,
    partyBelow: Boolean,
    onPartyBelow: (Boolean) -> Unit,
    modifier: Modifier = Modifier,
) {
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
        val roomy = maxWidth >= 400.dp
        val room = SlotRoom(state, selected, dragging, height = if (roomy) 78.dp else 70.dp, gap = if (roomy) 6.dp else 5.dp)
        Column(Modifier.widthIn(max = MAX_WIDTH)) {
            state.carried?.let { CarryingBanner(it, state::cancelCarrying) }
            val party: LazyListScope.() -> Unit = { state.party?.let { party(room, it, partyBelow, alone = box == null) } }
            // Changing a box does not scroll, but what is arranged in another way starts at its top.
            val list = key(state.showsAll, partyBelow) { rememberLazyListState() }
            LazyColumn(Modifier.weight(1f).clip(MaterialTheme.shapes.large), list) {
                if (!partyBelow) party()
                if (box != null) {
                    val end = !partyBelow || state.party == null
                    item("head") {
                        Column(Modifier.panel(if (state.party == null || partyBelow) PANEL_TOP else RectangleShape)) {
                            if (!state.showsAll) BoxTabs(state, box, boxCount, dragging)
                            BoxHeader(state, box, roomy, partyBelow, onPartyBelow)
                        }
                    }
                    if (state.showsAll) {
                        repeat(boxCount) { index -> wholeBox(room, index, box.slots.size, last = end && index == boxCount - 1) }
                    } else {
                        slots(room, "box", box.slots.size, last = end) { Slot(room, box.slots[it], "Slot ${it + 1}") }
                    }
                }
                if (partyBelow) party()
                state.others.forEachIndexed { index, group -> group(room, index, group) }
            }
        }
        dragging.drag?.let { Box(Modifier.matchParentSize()) { DraggedPokemon(it) } }
    }
    if (box != null && !state.showsAll) TurnPages(dragging) { state.show((state.box?.index ?: 0) + it) }
    HoverPreview(state, dragging)
    if (dragging.touch || state.chosen?.editable == false) state.chosen?.let { SlotSheet(state, it) }
}

/** The team, on a colour of its own, so that it is not taken for a part of the box. */
private fun LazyListScope.party(room: SlotRoom, group: SlotGroup, below: Boolean, alone: Boolean) = item("party") {
    if (below) Spacer(Modifier.panel(RectangleShape).height(10.dp))
    val colors = MaterialTheme.colorScheme
    Column(
        Modifier.fillMaxWidth().clip(if (alone) PANEL else if (below) PANEL_BOTTOM else PANEL_TOP)
            .background(colors.primary.copy(alpha = 0.14f).compositeOver(colors.surfaceContainerLow))
            .padding(start = 10.dp, end = 10.dp, top = 6.dp, bottom = 10.dp),
        Arrangement.spacedBy(room.gap),
    ) {
        Heading(group.title, Modifier.padding(start = 4.dp))
        group.slots.indices.chunked(COLUMNS).forEach { line ->
            Row(horizontalArrangement = Arrangement.spacedBy(room.gap)) {
                repeat(COLUMNS) { column ->
                    Box(Modifier.weight(1f)) { line.getOrNull(column)?.let { Slot(room, group.slots[it], "${group.title} ${it + 1}", raised = true) } }
                }
            }
        }
        group.notes.forEach { Text(it, color = colors.onSurfaceVariant, style = MaterialTheme.typography.bodySmall) }
    }
}

/** The boxes by name, between arrows that lead to the ones beside. */
@Composable
private fun BoxTabs(state: BoxState, box: BoxInfo, boxCount: Int, dragging: Dragging) = Row(
    Modifier.padding(start = 2.dp, end = 2.dp, top = 6.dp), verticalAlignment = Alignment.CenterVertically,
) {
    IconButton({ state.show(box.index - 1) }, with(dragging) { Modifier.arrow(-1) }, enabled = box.index > 0) {
        Icon(Icons.Previous, "Previous box")
    }
    val tabs = rememberLazyListState((box.index - 1).coerceAtLeast(0))
    LaunchedEffect(box.index) {
        val shown = tabs.layoutInfo.visibleItemsInfo.filter { it.offset >= 0 && it.offset + it.size <= tabs.layoutInfo.viewportEndOffset }
        if (shown.none { it.index == box.index }) tabs.animateScrollToItem((box.index - 1).coerceAtLeast(0))
    }
    val colors = MaterialTheme.colorScheme
    LazyRow(Modifier.weight(1f).scrollWithWheel(tabs).selectableGroup(), tabs, horizontalArrangement = Arrangement.spacedBy(4.dp)) {
        items(boxCount) { index ->
            val detail = state.layout?.boxes?.getOrNull(index)
            val chosen = index == box.index
            Box(
                Modifier.clip(MaterialTheme.shapes.small).background(if (chosen) colors.primaryContainer else colors.surfaceContainerHighest)
                    .selectable(chosen, role = Role.Tab) { state.show(index) }.heightIn(min = 38.dp).widthIn(min = 44.dp, max = 160.dp)
                    .padding(horizontal = 11.dp),
                Alignment.Center,
            ) {
                val empty = detail?.count == 0 && !chosen
                Text(
                    detail?.name ?: "Box ${index + 1}",
                    // Quieter, but still easy to read.
                    color = if (empty) colors.onSurfaceVariant else colors.onSurface,
                    fontWeight = if (chosen) FontWeight.SemiBold else if (empty) null else FontWeight.Medium,
                    style = MaterialTheme.typography.bodyMedium,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
            }
        }
    }
    IconButton({ state.show(box.index + 1) }, with(dragging) { Modifier.arrow(1) }, enabled = box.index < boxCount - 1) {
        Icon(Icons.Next, "Next box")
    }
}

private enum class BoxDialog { Details, Tools }

/** What box this is and what can be done with it. */
@Composable
private fun BoxHeader(state: BoxState, box: BoxInfo, roomy: Boolean, partyBelow: Boolean, onPartyBelow: (Boolean) -> Unit) = Row(
    Modifier.fillMaxWidth().padding(start = 8.dp, end = 4.dp),
    verticalAlignment = Alignment.CenterVertically,
) {
    var choosing by remember { mutableStateOf(false) }
    var dialog by remember { mutableStateOf<BoxDialog?>(null) }
    if (state.showsAll) {
        Heading("All boxes", Modifier.padding(start = 6.dp).weight(1f))
    } else {
        Row(
            Modifier.weight(1f).clip(MaterialTheme.shapes.small)
                .clickable(onClickLabel = "Go to another box", role = Role.DropdownList) { choosing = true }
                .heightIn(min = 40.dp).padding(horizontal = 6.dp),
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
                "${box.slots.count { it.pokemon != null }} of ${box.slots.size}",
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                style = MaterialTheme.typography.bodyMedium,
                maxLines = 1,
            )
            Icon(Icons.Down, contentDescription = null, Modifier.size(14.dp), MaterialTheme.colorScheme.onSurfaceVariant)
        }
    }
    val import = { state.showExchange(Exchange.Import(at = null)) }
    if (roomy) {
        IconButton({ dialog = BoxDialog.Tools }) { Icon(Icons.Sort, "Sort") }
        IconButton(import) { Icon(Icons.Import, "Import") }
    }
    MenuButton(
        listOfNotNull(
            Action("Sort and change", Icons.Sort) { dialog = BoxDialog.Tools },
            Action("Import Pokémon", Icons.Import, run = import),
            Action("Export boxes", Icons.Export) { state.showExchange(Exchange.ExportBoxes) },
            Action("Name, wallpaper and position", Icons.Edit) {
                dialog = BoxDialog.Details
            }.takeIf { !state.showsAll },
            Action(if (state.showsAll) "Show one box" else "Show all boxes", Icons.Boxes) {
                state.showsAll = !state.showsAll
            },
            Action(if (partyBelow) "Move party above" else "Move party below", if (partyBelow) Icons.Up else Icons.Down) {
                onPartyBelow(!partyBelow)
            }.takeIf { state.party != null },
        ),
    ) { open -> IconButton(open) { Icon(Icons.More, "Box menu") } }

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
        val text = "Choose a slot for ${carried.name}. " +
                if (carried.copy) "A Pokémon there is replaced." else "A Pokémon there trades places."
        Text(text, Modifier.weight(1f).padding(vertical = 8.dp), style = MaterialTheme.typography.bodyMedium)
        TextButton(onCancel) { Text("Cancel") }
    }
}

/** What all slots on screen have in common. */
private class SlotRoom(val state: BoxState, val selected: SlotRef?, val dragging: Dragging, val height: Dp, val gap: Dp)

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
private fun Slot(room: SlotRoom, slot: SlotInfo, label: String, raised: Boolean = false) = Box {
    val [state, dragging] = room.state to room.dragging
    val highlight = when (slot.at) {
        dragging.target?.at -> Highlight.Target
        dragging.drag?.slot?.at, state.carried?.at -> Highlight.Source
        room.selected -> Highlight.Selected
        else -> Highlight.None
    }
    val tap = { state.tap(slot) }
    val menu = { if (state.carried == null) state.choose(slot) }
    SlotCell(
        slot, label, highlight, tap, menu, onLongPress = { if (dragging.touch) menu() else dragging.onSlowClick(tap) },
        with(dragging) { Modifier.height(room.height).slot(slot) },
        raised,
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

/** Most mice can only scroll up and down. */
private fun Modifier.scrollWithWheel(state: LazyListState) = pointerInput(state) {
    awaitPointerEventScope {
        while (true) {
            val event = awaitPointerEvent()
            if (event.type == PointerEventType.Scroll) state.dispatchRawDelta(event.changes.first().scrollDelta.y * 40.dp.toPx())
        }
    }
}

/** As in the games. */
private const val COLUMNS = 6

private val PANEL = RoundedCornerShape(16.dp)
private val PANEL_TOP = RoundedCornerShape(topStart = 16.dp, topEnd = 16.dp)
private val PANEL_BOTTOM = RoundedCornerShape(bottomStart = 16.dp, bottomEnd = 16.dp)

/** Wider slots would only be emptier. */
private val MAX_WIDTH = 760.dp
