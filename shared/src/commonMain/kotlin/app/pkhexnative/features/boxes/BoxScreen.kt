package app.pkhexnative.features.boxes

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedCard
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.BoxInfo
import app.pkhexnative.core.PokemonInfo
import app.pkhexnative.ui.Icons

@Composable
fun BoxScreen(
    box: BoxInfo?,
    boxCount: Int,
    enabled: Boolean,
    onShowBox: (Int) -> Unit,
    onSelect: (PokemonInfo) -> Unit,
    modifier: Modifier = Modifier,
) {
    if (box == null) {
        Box(modifier, Alignment.Center) { Text("This save has no boxes.") }
        return
    }
    Column(modifier.padding(horizontal = 16.dp)) {
        Row(Modifier.fillMaxWidth(), Arrangement.SpaceBetween, Alignment.CenterVertically) {
            IconButton({ onShowBox(box.index - 1) }, enabled = enabled && box.index > 0) {
                Icon(Icons.Previous, "Previous box")
            }
            Text("${box.name} (${box.index + 1}/$boxCount)", style = MaterialTheme.typography.titleMedium)
            IconButton({ onShowBox(box.index + 1) }, enabled = enabled && box.index < boxCount - 1) {
                Icon(Icons.Next, "Next box")
            }
        }
        BoxGrid(box, onSelect)
    }
}

@Composable
private fun BoxGrid(box: BoxInfo, onSelect: (PokemonInfo) -> Unit) {
    val bySlot = remember(box) { box.pokemon.associateBy(PokemonInfo::slot) }
    LazyVerticalGrid(
        GridCells.Adaptive(104.dp),
        contentPadding = PaddingValues(bottom = 16.dp),
        horizontalArrangement = Arrangement.spacedBy(8.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        items(box.slotCount) { slot ->
            val pokemon = bySlot[slot]
            if (pokemon == null) {
                OutlinedCard(Modifier.height(SLOT_HEIGHT).fillMaxWidth().semantics { contentDescription = "Empty slot ${slot + 1}" }) {}
            } else {
                PokemonCard(pokemon) { onSelect(pokemon) }
            }
        }
    }
}

@Composable
private fun PokemonCard(pokemon: PokemonInfo, onClick: () -> Unit) {
    val colors = MaterialTheme.colorScheme
    Card(
        onClick,
        Modifier.height(SLOT_HEIGHT).fillMaxWidth().semantics { contentDescription = pokemon.spoken },
        colors = if (pokemon.legal) {
            CardDefaults.cardColors(colors.secondaryContainer, colors.onSecondaryContainer)
        } else {
            CardDefaults.cardColors(colors.errorContainer, colors.onErrorContainer)
        },
    ) {
        Column(Modifier.padding(10.dp).fillMaxSize(), Arrangement.SpaceBetween) {
            Row {
                Text(
                    pokemon.name,
                    Modifier.weight(1f),
                    style = MaterialTheme.typography.titleSmall,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
                if (pokemon.shiny) Text("★", style = MaterialTheme.typography.titleSmall)
            }
            Text(pokemon.species, style = MaterialTheme.typography.bodySmall, maxLines = 1, overflow = TextOverflow.Ellipsis)
            Text(
                "Lv. ${pokemon.level} · ${if (pokemon.legal) "Legal" else "Illegal"}",
                style = MaterialTheme.typography.labelSmall,
                maxLines = 1,
            )
        }
    }
}

internal val PokemonInfo.name get() = if (egg) "Egg" else nickname

/** What a screen reader says, for example "Sparky, Pikachu, level 50, shiny, illegal". */
private val PokemonInfo.spoken
    get() = listOfNotNull(name, species, "level $level", "shiny".takeIf { shiny }, if (legal) "legal" else "illegal").joinToString()

private val SLOT_HEIGHT = 88.dp
