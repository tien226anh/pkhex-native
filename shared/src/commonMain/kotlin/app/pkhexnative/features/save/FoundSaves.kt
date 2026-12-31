package app.pkhexnative.features.save

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import app.pkhexnative.FoundSave
import app.pkhexnative.Search
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.LinkRow
import app.pkhexnative.ui.Panel
import io.github.vinceglb.filekit.path

@Composable
fun FoundSaves(search: Search, onOpen: (FoundSave) -> Unit, onClose: () -> Unit, modifier: Modifier = Modifier) {
    Column(modifier.padding(horizontal = 12.dp), horizontalAlignment = Alignment.CenterHorizontally) {
        Row(
            Modifier.widthIn(max = MAX_WIDTH).padding(top = 8.dp, bottom = 8.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Text(
                "Saves in ${search.folder}",
                Modifier.weight(1f).padding(start = 4.dp),
                style = MaterialTheme.typography.titleLarge
            )
            IconButton(onClose) { Icon(Icons.Close, "Close") }
        }
        if (search.running) {
            LinearProgressIndicator(Modifier.fillMaxWidth())
        } else if (search.saves.isEmpty()) {
            Text("No saves were found.", Modifier.padding(16.dp))
        }
        LazyColumn(
            Modifier.weight(1f).widthIn(max = MAX_WIDTH),
            contentPadding = PaddingValues(bottom = 16.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            items(search.saves, key = { it.file.path }) { found ->
                val (game, trainer, playTime) = found.preview
                Panel {
                    LinkRow(
                        listOf(game, trainer, playTime).filter(String::isNotBlank).joinToString(" · "),
                        { onOpen(found) },
                        about = found.file.path,
                        icon = Icons.File
                    )
                }
            }
        }
    }
}

private val MAX_WIDTH = 760.dp
