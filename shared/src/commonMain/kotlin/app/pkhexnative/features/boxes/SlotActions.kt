package app.pkhexnative.features.boxes

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.SheetValue
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.rememberBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.IntRect
import androidx.compose.ui.unit.IntSize
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.ui.window.Popup
import androidx.compose.ui.window.PopupPositionProvider
import app.pkhexnative.core.PokemonInfo
import app.pkhexnative.core.PokemonPreview
import app.pkhexnative.core.PokemonType
import app.pkhexnative.core.SlotInfo
import app.pkhexnative.features.pokemon.Hero
import app.pkhexnative.features.pokemon.PokemonHero
import app.pkhexnative.ui.Action
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.LinkRow
import app.pkhexnative.ui.MenuEntry
import app.pkhexnative.ui.Sprite
import app.pkhexnative.ui.SpriteKind

private fun BoxState.actions(slot: SlotInfo): List<Action> {
    val editable = slot.editable
    if (slot.pokemon == null) {
        if (!editable) return emptyList()
        return listOf(
            Action("New Pokémon", Icons.Plus) { edit(slot) },
            Action("Import…", Icons.Import) { import(slot) })
    }
    return listOfNotNull(
        Action("Edit", Icons.Edit) { edit(slot) }.takeIf { editable },
        Action("Move to…", Icons.Move) { carry(slot, copy = false) }.takeIf { editable },
        Action("Copy to…", Icons.Copy) { carry(slot, copy = true) },
        Action("Import…", Icons.Import) { import(slot) }.takeIf { editable },
        Action("Export…", Icons.Export) { export(slot) },
        Action("Delete", Icons.Delete, destructive = true) { delete(slot) }.takeIf { editable },
    )
}

private fun BoxState.edit(slot: SlotInfo) {
    choose(null)
    tap(slot)
}

/** The actions beside a slot, for the mouse. */
@Composable
fun SlotMenu(state: BoxState, slot: SlotInfo) =
    DropdownMenu(expanded = true, onDismissRequest = { state.choose(null) }, shape = MaterialTheme.shapes.medium) {
        state.actions(slot).forEach { MenuEntry(it) }
    }

/** Who the Pokémon is, what can be done with it, and then the details, for touch. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SlotSheet(state: BoxState, slot: SlotInfo) {
    val sheet = rememberBottomSheetState(
        SheetValue.Hidden,
        enabledValues = setOf(SheetValue.Hidden, SheetValue.Expanded)
    )
    ModalBottomSheet(onDismissRequest = { state.choose(null) }, sheetState = sheet, dragHandle = null) {
        Column(Modifier.verticalScroll(rememberScrollState()).padding(bottom = 16.dp)) {
            val preview = state.preview?.takeIf { it.first == slot.at }?.second
            // What the slot knows is there at once, so that nothing moves when the rest arrives.
            slot.pokemon?.let { PokemonHero(preview?.hero() ?: it.hero(problems = null)) }
            Row(Modifier.fillMaxWidth().padding(horizontal = 4.dp, vertical = 12.dp)) {
                state.actions(slot).forEach { ActionTile(it, Modifier.weight(1f)) }
            }
            if (preview != null) {
                if (preview.problems.isNotEmpty()) Problems(
                    preview.problems,
                    Modifier.padding(horizontal = 16.dp).padding(bottom = 12.dp)
                )
                Details(preview, Modifier.padding(horizontal = 16.dp))
            }
        }
    }
}

@Composable
private fun ActionTile(action: Action, modifier: Modifier) = Column(
    modifier.clip(MaterialTheme.shapes.medium).clickable(role = Role.Button, onClick = action.run)
        .padding(vertical = 4.dp),
    Arrangement.spacedBy(4.dp),
    Alignment.CenterHorizontally,
) {
    val color = if (action.destructive) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurface
    Box(
        Modifier.size(46.dp).clip(MaterialTheme.shapes.medium)
            .background(MaterialTheme.colorScheme.surfaceContainerHighest), Alignment.Center
    ) {
        Icon(action.icon ?: Icons.More, contentDescription = null, Modifier.size(22.dp), color)
    }
    val style = MaterialTheme.typography.labelMedium
    Text(
        action.label,
        color = color,
        style = style,
        maxLines = 1,
        softWrap = false,
        autoSize = TextAutoSize.StepBased(minFontSize = 8.sp, maxFontSize = style.fontSize), // six of them share a line
    )
}

/** Closed at first, because the report can be long. */
@Composable
private fun Problems(problems: List<String>, modifier: Modifier) {
    var open by remember { mutableStateOf(false) }
    Surface(modifier.fillMaxWidth(), MaterialTheme.shapes.medium, MaterialTheme.colorScheme.errorContainer) {
        Column {
            LinkRow(
                "Why it is not legal",
                { open = !open },
                about = if (open) null else problems.first(),
                end = if (open) Icons.Up else Icons.Down
            )
            if (open) Lines(problems, Modifier.padding(start = 12.dp, end = 12.dp, bottom = 12.dp))
        }
    }
}

/** The facts about a Pokémon while the mouse rests on it. The mouse cannot reach it, so it is never in the way. */
@Composable
fun PreviewPopup(preview: PokemonPreview) = Popup(remember { BesidePosition }) {
    Surface(
        shape = MaterialTheme.shapes.medium,
        color = MaterialTheme.colorScheme.surfaceContainerLow,
        shadowElevation = 6.dp
    ) {
        Column(Modifier.width(340.dp)) {
            PokemonHero(preview.hero())
            Column(Modifier.padding(16.dp), Arrangement.spacedBy(10.dp)) {
                Details(preview)
                if (preview.problems.isNotEmpty()) {
                    Lines(preview.problems.take(MOST_PROBLEMS), color = MaterialTheme.colorScheme.error)
                    val more = preview.problems.size - MOST_PROBLEMS
                    if (more > 0) Text(
                        "and $more more",
                        color = MaterialTheme.colorScheme.error,
                        style = MaterialTheme.typography.bodySmall
                    )
                }
            }
        }
    }
}

private object BesidePosition : PopupPositionProvider {
    private const val GAP = 8

    override fun calculatePosition(
        anchorBounds: IntRect,
        windowSize: IntSize,
        layoutDirection: LayoutDirection,
        popupContentSize: IntSize
    ): IntOffset {
        val right = anchorBounds.right + GAP
        val x =
            if (right + popupContentSize.width <= windowSize.width) right else anchorBounds.left - GAP - popupContentSize.width
        val y = anchorBounds.top.coerceAtMost(windowSize.height - popupContentSize.height)
        return IntOffset(x.coerceAtLeast(0), y.coerceAtLeast(0))
    }
}

private fun PokemonInfo.hero(problems: Int?, types: List<PokemonType> = emptyList(), ballSprite: String? = null, place: String? = null) =
    Hero(name, listOfNotNull(species.takeIf { it != name }, "Level $level", place), sprite, ballSprite, shiny, types, legal, problems)

private fun PokemonPreview.hero() = pokemon.hero(problems.size, types, ballSprite, place)

@Composable
private fun Details(preview: PokemonPreview, modifier: Modifier = Modifier) =
    Column(modifier, Arrangement.spacedBy(10.dp)) {
        if (preview.moves.isNotEmpty()) {
            Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                preview.moves.forEach { move ->
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Sprite(SpriteKind.Type, move.typeId.toString().padStart(2, '0'), Modifier.size(20.dp))
                        Text(
                            move.name,
                            Modifier.padding(horizontal = 8.dp),
                            style = MaterialTheme.typography.bodyMedium
                        )
                        if (!move.legal && preview.pokemon.legal != null) {
                            Text(
                                "Illegal",
                                color = MaterialTheme.colorScheme.error,
                                style = MaterialTheme.typography.bodySmall
                            )
                        } else {
                            Text(
                                move.type,
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                                style = MaterialTheme.typography.bodySmall
                            )
                        }
                    }
                }
            }
        }
        Lines(preview.details)
        Lines(preview.encounter, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }

@Composable
private fun Lines(
    lines: List<String>,
    modifier: Modifier = Modifier,
    color: Color = MaterialTheme.colorScheme.onSurface
) {
    if (lines.isEmpty()) return
    Column(modifier, Arrangement.spacedBy(2.dp)) {
        lines.forEach {
            Text(
                it,
                color = color,
                style = MaterialTheme.typography.bodySmall
            )
        }
    }
}

/** The popup cannot be scrolled. The report is in the editor. */
private const val MOST_PROBLEMS = 3
