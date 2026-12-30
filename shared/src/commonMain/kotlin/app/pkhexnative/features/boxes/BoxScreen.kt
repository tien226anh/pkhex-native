package app.pkhexnative.features.boxes

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.GridItemSpan
import androidx.compose.foundation.lazy.grid.LazyGridScope
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.lazy.grid.rememberLazyGridState
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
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
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.BoxInfo
import app.pkhexnative.core.FormOption
import app.pkhexnative.core.SlotGroup
import app.pkhexnative.core.SlotInfo
import app.pkhexnative.core.SlotRef
import app.pkhexnative.features.exchange.Exchange
import app.pkhexnative.ui.FormOptions
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.PickerDialog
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
            onMenu = { if (state.carried == null) state.choose(it) },
            onDrop = { from, to, copy, overwrite -> state.move(from.at, to.at, copy, overwrite) },
        )
    }
    Box(modifier.fillMaxWidth().then(gestures), Alignment.TopCenter) {
        Column(Modifier.widthIn(max = MAX_WIDTH).padding(horizontal = 16.dp), horizontalAlignment = Alignment.CenterHorizontally) {
            if (box != null) BoxHeader(state, box, boxCount, enabled, dragging)
            state.carried?.let { CarryingBanner(it, state::cancelCarrying) }
            SlotGrid(state, box, boxCount, selected, dragging, Modifier.weight(1f))
        }
        dragging.drag?.let { Box(Modifier.matchParentSize()) { DraggedPokemon(it) } }
    }
    if (box != null && !state.showsAll) TurnPages(dragging) { state.show((state.box?.index ?: 0) + it) }
    HoverPreview(state, dragging)
    if (dragging.touch || state.chosen?.editable == false) state.chosen?.let { SlotSheet(state, it) }
}

@Composable
private fun BoxHeader(state: BoxState, box: BoxInfo, boxCount: Int, enabled: Boolean, dragging: Dragging) = Row(
    Modifier.fillMaxWidth(), Arrangement.SpaceBetween, Alignment.CenterVertically,
) {
    var choosing by remember { mutableStateOf(false) }
    if (state.showsAll) {
        Text("All boxes", Modifier.padding(start = 8.dp).weight(1f).semantics { heading() }, style = MaterialTheme.typography.titleMedium)
    } else {
        IconButton({ state.show(box.index - 1) }, with(dragging) { Modifier.arrow(-1) }, enabled = enabled && box.index > 0) {
            Icon(Icons.Previous, "Previous box")
        }
        TextButton({ choosing = true }, Modifier.weight(1f, fill = false)) {
            Text(
                "${box.name} (${box.index + 1}/$boxCount)",
                color = MaterialTheme.colorScheme.onSurface, style = MaterialTheme.typography.titleMedium, maxLines = 1, overflow = TextOverflow.Ellipsis,
            )
        }
        IconButton({ state.show(box.index + 1) }, with(dragging) { Modifier.arrow(1) }, enabled = enabled && box.index < boxCount - 1) {
            Icon(Icons.Next, "Next box")
        }
    }
    BoxMenu(state, box)
    if (choosing) {
        val boxes = state.layout?.boxes.orEmpty().mapIndexed { index, detail -> FormOption(index, detail.name) }
        PickerDialog("Go to box", FormOptions(boxes), box.index, { choosing = false }, state::show)
    }
}

private enum class BoxDialog { Details, Tools }

@Composable
private fun BoxMenu(state: BoxState, box: BoxInfo) = Box {
    var open by remember { mutableStateOf(false) }
    var dialog by remember { mutableStateOf<BoxDialog?>(null) }
    IconButton({ open = true }) { Icon(Icons.More, "Box options") }
    DropdownMenu(open, { open = false }) {
        @Composable
        fun item(text: String, action: () -> Unit) = DropdownMenuItem({ Text(text) }, {
            open = false
            action()
        })
        item(if (state.showsAll) "Show one box" else "Show all boxes") { state.showsAll = !state.showsAll }
        if (!state.showsAll) item("Name, wallpaper and position") { dialog = BoxDialog.Details }
        item("Sort and change") { dialog = BoxDialog.Tools }
        item("Import Pokémon") { state.showExchange(Exchange.Import(at = null)) }
        item("Export boxes") { state.showExchange(Exchange.ExportBoxes) }
    }
    val layout = state.layout ?: return@Box
    when (dialog) {
        BoxDialog.Details -> BoxDetailsDialog(state, box, layout) { dialog = null }
        BoxDialog.Tools -> BoxToolsDialog(state, box, layout) { dialog = null }
        null -> {}
    }
}

@Composable
private fun CarryingBanner(carried: Carried, onCancel: () -> Unit) = Surface(
    Modifier.fillMaxWidth().padding(bottom = 8.dp), MaterialTheme.shapes.small, MaterialTheme.colorScheme.tertiaryContainer,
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

@Composable
private fun SlotGrid(state: BoxState, box: BoxInfo?, boxCount: Int, selected: SlotRef?, dragging: Dragging, modifier: Modifier) {
    val grid = rememberLazyGridState()
    // Every box starts at its top, but changing a box does not scroll.
    LaunchedEffect(state.showsAll) { grid.scrollToItem(0) }
    LazyVerticalGrid(
        GridCells.Fixed(COLUMNS),
        modifier,
        grid,
        contentPadding = PaddingValues(bottom = 16.dp),
        horizontalArrangement = Arrangement.spacedBy(4.dp),
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        if (box != null && state.showsAll) {
            repeat(boxCount) { index -> wholeBox(state, index, box.slots.size, selected, dragging) }
        } else if (box != null) {
            items(box.slots.size, key = { "box $it" }) { Slot(state, box.slots[it], "Slot ${it + 1}", selected, dragging) }
        }
        state.groups.forEachIndexed { index, group -> group(state, index, group, selected, dragging) }
    }
}

private fun LazyGridScope.wholeBox(state: BoxState, index: Int, size: Int, selected: SlotRef?, dragging: Dragging) {
    title("title $index", state.layout?.boxes?.getOrNull(index)?.name ?: "Box ${index + 1}")
    items(size, key = { "$index/$it" }) { slot ->
        LaunchedEffect(index, state.revision) { state.need(index) }
        // Boxes that are not read yet look empty but cannot be used.
        val info = state.peek(index)?.slots?.get(slot)
        Slot(state, info ?: SlotInfo(SlotRef.box(index, slot), editable = false), "Box ${index + 1}, slot ${slot + 1}", selected, dragging)
    }
}

private fun LazyGridScope.group(state: BoxState, index: Int, group: SlotGroup, selected: SlotRef?, dragging: Dragging) {
    title("group $index", group.title)
    items(group.slots.size, key = { "group $index/$it" }) {
        Slot(state, group.slots[it], "${group.title} ${it + 1}", selected, dragging)
    }
    items(group.notes, span = { GridItemSpan(maxLineSpan) }) { Text(it, style = MaterialTheme.typography.bodySmall) }
}

private fun LazyGridScope.title(key: String, text: String) = item(key, span = { GridItemSpan(maxLineSpan) }) {
    Text(text, Modifier.padding(top = 12.dp, bottom = 2.dp).semantics { heading() }, style = MaterialTheme.typography.titleMedium)
}

@Composable
private fun Slot(state: BoxState, slot: SlotInfo, label: String, selected: SlotRef?, dragging: Dragging) = Box {
    val highlight = when (slot.at) {
        dragging.target?.at -> Highlight.Target
        dragging.drag?.slot?.at, state.carried?.slot?.at -> Highlight.Source
        selected -> Highlight.Selected
        else -> Highlight.None
    }
    val tap = { state.tap(slot) }
    val menu = { if (state.carried == null) state.choose(slot) }
    SlotCell(
        slot, label, highlight, tap, menu, onLongPress = { if (dragging.touch) menu() else dragging.onSlowClick(tap) },
        with(dragging) { Modifier.slot(slot) },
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

/** Wider slots would only be emptier. */
private val MAX_WIDTH = 760.dp
