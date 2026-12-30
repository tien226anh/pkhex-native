package app.pkhexnative.features.save

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.SaveEditorList
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.ui.Icons

/** Shown above every main area while a save is open. */
@Composable
fun SaveHeader(save: SaveInfo, enabled: Boolean, onUndo: () -> Unit, onRedo: () -> Unit, modifier: Modifier = Modifier) {
    Row(modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Column(Modifier.weight(1f)) {
            Text(save.game, style = MaterialTheme.typography.titleLarge, maxLines = 1, overflow = TextOverflow.Ellipsis)
            if (save.dirty) {
                Text("Changes not exported", color = MaterialTheme.colorScheme.tertiary, style = MaterialTheme.typography.labelMedium)
            }
        }
        IconButton(onUndo, enabled = enabled && save.canUndo) { Icon(Icons.Undo, "Undo") }
        IconButton(onRedo, enabled = enabled && save.canRedo) { Icon(Icons.Redo, "Redo") }
    }
}

/** What the user can do with the open save. Null where the platform does not support it. */
class SaveActions(
    val onExport: () -> Unit,
    val onOverwrite: (() -> Unit)?,
    val onOpen: () -> Unit,
    val onFind: (() -> Unit)?,
    val onSelectSlot: (Int) -> Unit,
    val onEdit: (editor: String) -> Unit,
)

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun SaveScreen(save: SaveInfo, editors: SaveEditorList, enabled: Boolean, actions: SaveActions, modifier: Modifier = Modifier) {
    Column(modifier.verticalScroll(rememberScrollState()).padding(horizontal = 16.dp)) {
        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Button(actions.onExport, enabled = enabled) { Text("Export") }
            actions.onOverwrite?.let { OutlinedButton(it, enabled = enabled) { Text("Overwrite original") } }
            OutlinedButton(actions.onOpen, enabled = enabled) { Text("Open save") }
            actions.onFind?.let { OutlinedButton(it, enabled = enabled) { Text("Find saves in a folder") } }
        }
        Editors(editors, enabled, actions.onEdit)
        Detail("File", save.name)
        Detail("Trainer", save.trainerName)
        Detail("Trainer ID", save.trainerId.toString())
        Detail("Play time", save.playTime)
        Detail("Generation", save.generation.toString())
        Detail("Number of boxes", save.boxCount.toString())
        Detail("Checksums", if (save.checksumProblems == null) "Valid" else "Invalid")
        save.checksumProblems?.let {
            Text("The file was damaged or edited before. Exporting writes correct checksums.", Modifier.padding(vertical = 8.dp))
            SelectionContainer { Text(it, style = MaterialTheme.typography.bodySmall) }
        }
        if (save.slots.isNotEmpty()) {
            Text("Saves in this file", Modifier.padding(top = 24.dp), style = MaterialTheme.typography.titleMedium)
            save.slots.forEachIndexed { index, trainer ->
                Row(
                    Modifier.fillMaxWidth().selectable(
                        selected = index == save.currentSlot,
                        enabled = enabled,
                        role = Role.RadioButton,
                        onClick = { actions.onSelectSlot(index) },
                    ).padding(vertical = 8.dp),
                    Arrangement.spacedBy(8.dp),
                    Alignment.CenterVertically,
                ) {
                    RadioButton(selected = index == save.currentSlot, onClick = null, enabled = enabled)
                    Text(trainer)
                }
            }
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun Editors(editors: SaveEditorList, enabled: Boolean, onEdit: (String) -> Unit) {
    if (editors.editors.isEmpty()) return
    Text("Edit", Modifier.padding(top = 16.dp).semantics { heading() }, style = MaterialTheme.typography.titleMedium)
    FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        editors.editors.forEach { editor ->
            FilledTonalButton({ onEdit(editor.id) }, enabled = enabled) { Text(editor.title) }
        }
    }
    if (editors.later.isNotEmpty()) {
        Text(
            "Not in this app yet: ${editors.later.joinToString()}",
            Modifier.padding(vertical = 8.dp),
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            style = MaterialTheme.typography.bodySmall,
        )
    }
}

@Composable
private fun Detail(label: String, value: String) {
    Row(Modifier.fillMaxWidth().padding(vertical = 12.dp), Arrangement.spacedBy(16.dp)) {
        Text(label, Modifier.weight(1f), color = MaterialTheme.colorScheme.onSurfaceVariant)
        Text(value)
    }
    HorizontalDivider()
}
