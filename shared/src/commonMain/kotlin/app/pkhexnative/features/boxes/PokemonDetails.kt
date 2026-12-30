package app.pkhexnative.features.boxes

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PokemonInfo
import app.pkhexnative.ui.Icons

/** [wide] is true when this sits beside the box, so it is closed rather than left. */
@Composable
fun PokemonDetails(pokemon: PokemonInfo, wide: Boolean, onClose: () -> Unit, onDelete: () -> Unit, modifier: Modifier = Modifier) {
    Column(modifier.verticalScroll(rememberScrollState()).padding(16.dp), Arrangement.spacedBy(8.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            if (!wide) IconButton(onClose) { Icon(Icons.Previous, "Back") }
            Text(pokemon.name, Modifier.weight(1f), style = MaterialTheme.typography.titleLarge)
            if (wide) TextButton(onClose) { Text("Close") }
        }
        val form = if (pokemon.form.isEmpty()) "" else " (${pokemon.form})"
        Text("#${pokemon.speciesId} ${pokemon.species}$form, level ${pokemon.level}")
        if (pokemon.shiny) Text("Shiny")
        if (pokemon.egg) Text("Egg")
        Text("Legality", Modifier.padding(top = 8.dp), style = MaterialTheme.typography.titleMedium)
        SelectionContainer { Text(pokemon.legalityReport) }
        OutlinedButton(onDelete, Modifier.padding(top = 16.dp)) { Text("Delete from box") }
    }
}
