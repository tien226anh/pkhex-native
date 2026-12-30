package app.pkhexnative.features.boxes

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.SheetValue
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.rememberBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.IntRect
import androidx.compose.ui.unit.IntSize
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Popup
import androidx.compose.ui.window.PopupPositionProvider
import app.pkhexnative.core.PokemonPreview
import app.pkhexnative.core.SlotInfo
import app.pkhexnative.ui.Sprite
import app.pkhexnative.ui.SpriteKind

private class SlotAction(val label: String, val destructive: Boolean = false, val run: () -> Unit)

private fun BoxState.actions(slot: SlotInfo): List<SlotAction> = listOfNotNull(
    SlotAction(if (slot.pokemon == null) "New Pokémon" else "Edit") {
        choose(null)
        tap(slot)
    }.takeIf { slot.editable },
    SlotAction("Move to…") { carry(slot, copy = false) }.takeIf { slot.editable && slot.pokemon != null },
    SlotAction("Copy to…") { carry(slot, copy = true) }.takeIf { slot.pokemon != null },
    SlotAction("Import…") { import(slot) }.takeIf { slot.editable },
    SlotAction("Export…") { export(slot) }.takeIf { slot.pokemon != null },
    SlotAction("Delete", destructive = true) { delete(slot) }.takeIf { slot.editable && slot.pokemon != null },
)

/** The actions beside a slot, for the mouse. */
@Composable
fun SlotMenu(state: BoxState, slot: SlotInfo) = DropdownMenu(expanded = true, onDismissRequest = { state.choose(null) }) {
    state.actions(slot).forEach { action ->
        DropdownMenuItem({ ActionLabel(action) }, action.run)
    }
}

/** The actions with the facts about the Pokémon above them, for touch. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SlotSheet(state: BoxState, slot: SlotInfo) = ModalBottomSheet(
    onDismissRequest = { state.choose(null) },
    // Never half open, because the actions are at the bottom.
    sheetState = rememberBottomSheetState(SheetValue.Hidden, enabledValues = setOf(SheetValue.Hidden, SheetValue.Expanded)),
) {
    Column(Modifier.verticalScroll(rememberScrollState()).padding(bottom = 16.dp)) {
        state.preview?.takeIf { it.first == slot.at }?.let { (_, preview) ->
            Preview(preview, Modifier.padding(horizontal = 16.dp))
            HorizontalDivider(Modifier.padding(top = 12.dp))
        }
        state.actions(slot).forEach { action ->
            DropdownMenuItem({ ActionLabel(action) }, action.run, Modifier.fillMaxWidth())
        }
    }
}

@Composable
private fun ActionLabel(action: SlotAction) =
    Text(action.label, color = if (action.destructive) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurface)

/** The facts about a Pokémon while the mouse rests on it. The mouse cannot reach it, so it is never in the way. */
@Composable
fun PreviewPopup(preview: PokemonPreview) = Popup(remember { BesidePosition }) {
    Surface(shape = MaterialTheme.shapes.medium, tonalElevation = 3.dp, shadowElevation = 6.dp) {
        Preview(preview, Modifier.widthIn(max = 340.dp).padding(12.dp))
    }
}

private object BesidePosition : PopupPositionProvider {
    private const val GAP = 8

    override fun calculatePosition(anchorBounds: IntRect, windowSize: IntSize, layoutDirection: LayoutDirection, popupContentSize: IntSize): IntOffset {
        val right = anchorBounds.right + GAP
        val x = if (right + popupContentSize.width <= windowSize.width) right else anchorBounds.left - GAP - popupContentSize.width
        val y = anchorBounds.top.coerceAtMost(windowSize.height - popupContentSize.height)
        return IntOffset(x.coerceAtLeast(0), y.coerceAtLeast(0))
    }
}

@Composable
private fun Preview(preview: PokemonPreview, modifier: Modifier) = Column(modifier, Arrangement.spacedBy(8.dp)) {
    val pokemon = preview.pokemon
    Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) {
        Sprite(SpriteKind.Pokemon, pokemon.sprite, Modifier.size(68.dp, 56.dp))
        Column {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Text(
                    pokemon.name + if (pokemon.shiny) " ★" else "",
                    Modifier.semantics {
                        heading()
                        if (pokemon.shiny) contentDescription = "${pokemon.name}, shiny"
                    },
                    style = MaterialTheme.typography.titleMedium,
                )
                preview.ballSprite?.let { Sprite(SpriteKind.Ball, it, Modifier.padding(start = 6.dp).size(20.dp)) }
            }
            val legality = when (pokemon.legal) {
                true -> "Legal"
                false -> "Illegal"
                null -> null
            }
            Text(listOfNotNull(legality, "Lv. ${pokemon.level}", pokemon.species).joinToString(" · "), style = MaterialTheme.typography.bodyMedium)
            Text(preview.place, style = MaterialTheme.typography.bodySmall)
        }
    }
    Lines(preview.details)
    if (preview.moves.isNotEmpty()) {
        Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
            preview.moves.forEach { move ->
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Sprite(SpriteKind.Type, move.typeId.toString().padStart(2, '0'), Modifier.size(18.dp))
                    Text(
                        listOfNotNull(move.name, move.type, "illegal".takeIf { !move.legal && pokemon.legal != null }).joinToString(" · "),
                        Modifier.padding(start = 6.dp),
                        style = MaterialTheme.typography.bodyMedium,
                    )
                }
            }
        }
    }
    if (preview.problems.isNotEmpty()) Lines(preview.problems, Modifier.width(320.dp))
    Lines(preview.encounter)
}

@Composable
private fun ColumnScope.Lines(lines: List<String>, modifier: Modifier = Modifier) {
    if (lines.isEmpty()) return
    Column(modifier) { lines.forEach { Text(it, style = MaterialTheme.typography.bodySmall) } }
}
