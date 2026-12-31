package app.pkhexnative.features.pokemon

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import app.pkhexnative.SystemDialogs
import app.pkhexnative.core.PokemonState
import app.pkhexnative.features.exchange.Exchange
import app.pkhexnative.features.exchange.ExchangeState
import app.pkhexnative.ui.ActionButton
import app.pkhexnative.ui.Choosing
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.Weight

/** What can be put in an empty slot. */
@Composable
fun EmptySlot(pokemon: PokemonState, state: EditorState, exchange: ExchangeState, dialogs: SystemDialogs, modifier: Modifier = Modifier) =
    Side(modifier) {
        Text("Empty slot", Modifier.semantics { heading() }, style = MaterialTheme.typography.titleLarge)
        Text(pokemon.place, Modifier.padding(bottom = 12.dp), MaterialTheme.colorScheme.onSurfaceVariant)
        val button = Modifier.fillMaxWidth()
        // Choosing the species is what makes the Pokémon.
        CardFields(pokemon.card)["species"]?.let { species ->
            Choosing(species.copy(value = null), state.card) { choose -> ActionButton("New Pokémon", choose, button, Weight.Main, Icons.Plus) }
        }
        ActionButton("Import a file", {
            exchange.importInto(pokemon.at)
            dialogs.importFiles()
        }, button, Weight.Quiet, Icons.Import)
        ActionButton("Read a QR code", {
            exchange.importInto(pokemon.at)
            dialogs.importPicture()
        }, button, Weight.Quiet, Icons.named("picture"))
        ActionButton("Paste a Showdown set", { exchange.show(Exchange.Paste(pokemon.at)) }, button, Weight.Quiet, Icons.Paste)
    }

/** Beside the box while nothing is chosen. */
@Composable
fun NothingChosen(modifier: Modifier = Modifier) = Side(modifier) {
    Text("Choose a Pokémon to change it, or an empty slot to fill it.", color = MaterialTheme.colorScheme.onSurfaceVariant, textAlign = TextAlign.Center)
}

@Composable
private fun Side(modifier: Modifier, content: @Composable () -> Unit) = Surface(modifier, color = MaterialTheme.colorScheme.surfaceContainerLow) {
    Column(
        Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(24.dp),
        Arrangement.Center,
        Alignment.CenterHorizontally,
    ) { Column(Modifier.widthIn(max = 280.dp), Arrangement.spacedBy(8.dp), Alignment.CenterHorizontally) { content() } }
}
