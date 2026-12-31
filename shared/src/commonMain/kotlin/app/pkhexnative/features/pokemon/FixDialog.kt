package app.pkhexnative.features.pokemon

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PokemonChange
import app.pkhexnative.core.PokemonFix
import app.pkhexnative.ui.Icons

/**
 * Shows what would make a Pokémon legal, before anything changes.
 *
 * @param found null while the search is running
 */
@Composable
internal fun FixDialog(found: PokemonFix?, onApply: () -> Unit, onClose: () -> Unit) {
    val hasChanges = !found?.changes.isNullOrEmpty()
    AlertDialog(
        onDismissRequest = onClose,
        confirmButton = { if (hasChanges) TextButton(onApply) { Text("Change") } else if (found != null) TextButton(onClose) { Text("Close") } },
        dismissButton = { if (hasChanges || found == null) TextButton(onClose) { Text("Cancel") } },
        title = { Text(if (hasChanges) "Make it legal?" else if (found != null) "Nothing found" else "Looking for a solution") },
        text = {
            when {
                found == null -> Row(horizontalArrangement = Arrangement.spacedBy(16.dp), verticalAlignment = Alignment.CenterVertically) {
                    CircularProgressIndicator(Modifier.size(28.dp))
                    Text("This takes up to 5 seconds.")
                }

                hasChanges -> LazyColumn(verticalArrangement = Arrangement.spacedBy(8.dp)) { items(found.changes) { Change(it) } }
                else -> Text(found.problem?.let { "No legal version of it was found. This problem is left: $it" } ?: "It is legal already.")
            }
        },
    )
}

/** One value, with a sign if something is lost. */
@Composable
private fun Change(change: PokemonChange) = Row(
    Modifier.semantics(mergeDescendants = true) {}, Arrangement.spacedBy(8.dp),
) {
    val color = if (change.important) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurface
    if (change.important) Icon(Icons.Warning, "Important", Modifier.padding(top = 1.dp).size(18.dp), color)
    Text("${change.label}: ${change.before} to ${change.after}", color = color, style = MaterialTheme.typography.bodyMedium)
}
