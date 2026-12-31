package app.pkhexnative.features.boxes

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.combinedClickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.input.key.Key
import androidx.compose.ui.input.key.KeyEventType
import androidx.compose.ui.input.key.isShiftPressed
import androidx.compose.ui.input.key.key
import androidx.compose.ui.input.key.onKeyEvent
import androidx.compose.ui.input.key.type
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.pkhexnative.core.PokemonInfo
import app.pkhexnative.core.SlotInfo
import app.pkhexnative.ui.Sprite
import app.pkhexnative.ui.SpriteKind
import app.pkhexnative.ui.meanings

/** How a slot stands out: its Pokémon is in the editor, on the move, or would land here. */
enum class Highlight { None, Selected, Source, Target }

/**
 * One slot, narrow enough for six in a row on a phone.
 *
 * @param onMenu shows the actions, for the menu key
 * @param raised for slots on a tinted panel
 */
@Composable
fun SlotCell(
    slot: SlotInfo,
    label: String,
    highlight: Highlight,
    onTap: () -> Unit,
    onMenu: () -> Unit,
    onLongPress: () -> Unit,
    modifier: Modifier = Modifier,
    raised: Boolean = false,
) {
    val colors = MaterialTheme.colorScheme
    val pokemon = slot.pokemon
    val normal = if (raised) colors.surfaceContainerLow else MaterialTheme.meanings.slot
    Surface(
        modifier.fillMaxWidth().clip(MaterialTheme.shapes.small)
            .onKeyEvent {
                val menu = it.key == Key.Menu || (it.key == Key.F10 && it.isShiftPressed)
                if (menu && it.type == KeyEventType.KeyUp) onMenu()
                menu
            }
            .combinedClickable(
                role = Role.Button, onLongClick = onLongPress, onLongClickLabel = "More actions", onClick = onTap,
            )
            .semantics {
                selected = highlight == Highlight.Selected
                contentDescription = slot.spoken(label)
            },
        shape = MaterialTheme.shapes.small,
        color = when {
            highlight != Highlight.None -> colors.primaryContainer
            pokemon == null -> normal.copy(alpha = 0.6f)
            else -> normal
        },
        border = when (highlight) {
            Highlight.None -> null
            Highlight.Selected, Highlight.Target -> BorderStroke(2.5.dp, colors.primary)
            Highlight.Source -> BorderStroke(3.dp, colors.tertiary)
        },
    ) {
        if (pokemon != null) Contents(slot, pokemon) else Marks(slot.marks)
    }
}

@Composable
private fun Contents(slot: SlotInfo, pokemon: PokemonInfo) = Box(Modifier.fillMaxSize()) {
    Column(
        Modifier.fillMaxSize().padding(horizontal = 3.dp, vertical = 4.dp),
        horizontalAlignment = Alignment.CenterHorizontally
    ) {
        PokemonSprite(pokemon, Modifier.weight(1f).fillMaxWidth())
        Line(slot.marks.joinToString().ifEmpty { "Lv. ${pokemon.level}" })
    }
    if (pokemon.legal == false) {
        Box(
            // As large as the user wants text to be.
            Modifier.padding(4.dp).size(with(LocalDensity.current) { 11.sp.toDp() } + 4.dp).clip(CircleShape).background(MaterialTheme.colorScheme.error),
            Alignment.Center
        ) {
            Text(
                "!",
                color = MaterialTheme.colorScheme.surfaceContainerLow,
                fontSize = 11.sp,
                fontWeight = FontWeight.Black,
                lineHeight = 11.sp
            )
        }
    }
    if (pokemon.shiny) {
        Text(
            "★",
            Modifier.align(Alignment.TopEnd).padding(end = 5.dp, top = 2.dp),
            MaterialTheme.meanings.shiny,
            style = MaterialTheme.typography.labelMedium
        )
    }
    pokemon.itemSprite?.let {
        Sprite(
            SpriteKind.Item,
            it,
            Modifier.align(Alignment.BottomEnd).padding(end = 2.dp, bottom = 16.dp).size(18.dp)
        )
    }
}

@Composable
private fun Marks(marks: List<String>) = Box(Modifier.fillMaxSize().padding(3.dp), Alignment.BottomCenter) {
    if (marks.isNotEmpty()) Line(marks.joinToString())
}

@Composable
private fun Line(text: String) =
    Text(
        text,
        color = MaterialTheme.colorScheme.onSurfaceVariant,
        style = MaterialTheme.typography.labelSmall,
        maxLines = 1,
        overflow = TextOverflow.Ellipsis,
        textAlign = TextAlign.Center
    )

/** The picture of a Pokémon, or its species if there is none. */
@Composable
fun PokemonSprite(pokemon: PokemonInfo, modifier: Modifier = Modifier) =
    Sprite(SpriteKind.Pokemon, pokemon.sprite, modifier) {
        Box(modifier, Alignment.Center) {
            Text(
                pokemon.species,
                style = MaterialTheme.typography.labelSmall,
                maxLines = 2,
                overflow = TextOverflow.Ellipsis,
                textAlign = TextAlign.Center
            )
        }
    }

/** What a screen reader says, for example "Slot 2: Sparky, Pikachu, level 50, shiny, illegal". */
private fun SlotInfo.spoken(label: String): String {
    val pokemon = pokemon ?: return (listOf("$label: empty") + marks).joinToString()
    val legality = when (pokemon.legal) {
        true -> "legal"
        false -> "illegal"
        null -> null
    }
    return "$label: " + (listOfNotNull(
        pokemon.name,
        pokemon.species,
        "level ${pokemon.level}",
        "shiny".takeIf { pokemon.shiny },
        legality
    ) + marks).joinToString()
}
