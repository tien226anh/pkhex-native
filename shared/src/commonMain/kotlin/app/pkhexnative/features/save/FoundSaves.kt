package app.pkhexnative.features.save

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import app.pkhexnative.FoundSave
import app.pkhexnative.Search
import io.github.vinceglb.filekit.path

@Composable
fun FoundSaves(search: Search, onOpen: (FoundSave) -> Unit, onClose: () -> Unit, modifier: Modifier = Modifier) {
    Column(modifier) {
        Row(Modifier.padding(start = 16.dp, end = 8.dp, top = 8.dp), verticalAlignment = Alignment.CenterVertically) {
            Text("Saves in ${search.folder}", Modifier.weight(1f), style = MaterialTheme.typography.titleLarge)
            TextButton(onClose) { Text("Close") }
        }
        if (search.running) {
            LinearProgressIndicator(Modifier.fillMaxWidth())
        } else if (search.saves.isEmpty()) {
            Text("No saves were found.", Modifier.padding(16.dp))
        }
        LazyColumn(Modifier.weight(1f)) {
            items(search.saves, key = { it.file.path }) { found ->
                Column(Modifier.fillMaxWidth().clickable { onOpen(found) }.padding(horizontal = 16.dp, vertical = 12.dp)) {
                    val (game, trainer, playTime) = found.preview
                    Text(listOf(game, trainer, playTime).filter(String::isNotBlank).joinToString(" · "))
                    Text(found.file.path, color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.bodySmall)
                }
                HorizontalDivider()
            }
        }
    }
}
