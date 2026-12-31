package app.pkhexnative.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.selection.selectable
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.FormOption

/** Lets the user choose one option. Long lists can be searched by name or number. */
@Composable
fun PickerDialog(title: String, options: FormOptions?, selected: Int?, onClose: () -> Unit, onPick: (Int) -> Unit) =
    AlertDialog(
        onDismissRequest = onClose,
        confirmButton = { TextButton(onClose) { Text("Cancel") } },
        title = { Text(title) },
        text = {
            if (options == null) {
                Box(Modifier.fillMaxWidth().heightIn(min = 120.dp), Alignment.Center) { CircularProgressIndicator() }
            } else {
                Picker(options, selected) {
                    onClose()
                    onPick(it)
                }
            }
        },
    )

@Composable
private fun Picker(options: FormOptions, selected: Int?, onPick: (Int) -> Unit) = Column {
    var search by remember { mutableStateOf("") }
    val ordered = remember(options) { options.options.sortedBy { it.value !in options.recommended } }
    val found = remember(ordered, search) { ordered.search(search) }
    if (options.options.size > SEARCHABLE) {
        SearchField(search, { search = it }, Modifier.padding(bottom = 8.dp))
    }
    if (found.isEmpty()) Text("Nothing found", Modifier.padding(vertical = 14.dp))
    // Start at the current value, unless that would hide the recommended ones.
    val start = remember(ordered) {
        if (options.recommended.isEmpty() || selected in options.recommended) ordered.indexOfFirst { it.value == selected }
            .coerceAtLeast(0) else 0
    }
    // A new search starts at the top again.
    val list = if (search.isEmpty()) rememberLazyListState(start) else rememberLazyListState()
    LazyColumn(Modifier.weight(1f, fill = false), list) {
        items(found) { option ->
            val chosen = option.value == selected
            Row(
                Modifier.fillMaxWidth().clip(MaterialTheme.shapes.small)
                    .background(if (chosen) MaterialTheme.colorScheme.primaryContainer else Color.Transparent)
                    .selectable(chosen) { onPick(option.value) }.padding(horizontal = 12.dp, vertical = 12.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Text(
                    option.text.ifEmpty { "None" },
                    Modifier.weight(1f),
                    MaterialTheme.colorScheme.onSurface,
                    style = MaterialTheme.typography.bodyLarge,
                    fontWeight = if (chosen) FontWeight.Bold else null
                )
                if (option.value in options.recommended) {
                    Text(
                        options.recommendedLabel,
                        color = MaterialTheme.colorScheme.primary,
                        style = MaterialTheme.typography.labelMedium
                    )
                }
            }
        }
    }
}

/** The closest matches come first. */
internal fun List<FormOption>.search(text: String): List<FormOption> {
    val wanted = text.trim()
    if (wanted.isEmpty()) return this
    return filter { it.text.contains(wanted, ignoreCase = true) || it.value.toString() == wanted }
        .sortedBy {
            when {
                it.text.equals(wanted, ignoreCase = true) -> 0
                it.text.startsWith(wanted, ignoreCase = true) -> 1
                else -> 2
            }
        }
}

private const val SEARCHABLE = 12
