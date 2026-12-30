package app.pkhexnative.features.boxes

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Checkbox
import androidx.compose.material3.FilterChip
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.BoxInfo
import app.pkhexnative.core.BoxLayout
import app.pkhexnative.core.BoxToolGroup
import app.pkhexnative.ui.FormOptions
import app.pkhexnative.ui.PickerDialog

/** Sorts, changes or deletes many Pokémon at once. */
@Composable
fun BoxToolsDialog(state: BoxState, box: BoxInfo, layout: BoxLayout, onClose: () -> Unit) {
    var all by remember { mutableStateOf(false) }
    var reverse by remember { mutableStateOf(false) }
    AlertDialog(
        onDismissRequest = onClose,
        confirmButton = { TextButton(onClose) { Text("Close") } },
        title = { Text("Sort and change") },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), Arrangement.spacedBy(8.dp)) {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    FilterChip(!all, { all = false }, { Text(box.name) })
                    FilterChip(all, { all = true }, { Text("All boxes") })
                }
                layout.tools.forEachIndexed { index, group ->
                    Text(group.title, Modifier.padding(top = 8.dp).semantics { heading() }, style = MaterialTheme.typography.titleMedium)
                    if (index == 0 && group.id == BoxToolGroup.SORT) {
                        Row(
                            Modifier.fillMaxWidth().toggleable(reverse, role = Role.Checkbox) { reverse = it },
                            verticalAlignment = Alignment.CenterVertically,
                        ) {
                            Checkbox(reverse, onCheckedChange = null, Modifier.padding(end = 8.dp))
                            Text("Reverse the order")
                        }
                    }
                    val colors = if (group.id == BoxToolGroup.DELETE) {
                        ButtonDefaults.outlinedButtonColors(contentColor = MaterialTheme.colorScheme.error)
                    } else {
                        ButtonDefaults.outlinedButtonColors()
                    }
                    FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        group.tools.forEach { tool ->
                            OutlinedButton(
                                {
                                    onClose()
                                    state.run(group, tool, box.index.takeUnless { all }, reverse)
                                },
                                colors = colors,
                            ) { Text(tool.label) }
                        }
                    }
                }
            }
        },
    )
}

/** The name, wallpaper and place of a box. */
@Composable
fun BoxDetailsDialog(state: BoxState, box: BoxInfo, layout: BoxLayout, onClose: () -> Unit) {
    val detail = layout.boxes[box.index]
    var name by remember { mutableStateOf(detail.name) }
    var wallpaper by remember { mutableStateOf(detail.wallpaper) }
    var position by remember { mutableStateOf((box.index + 1).toString()) }
    var unlocked by remember { mutableStateOf(layout.unlocked?.toString()) }
    var choosing by remember { mutableStateOf(false) }

    val count = layout.boxes.size
    val newPosition = position.toIntOrNull()?.takeIf { it in 1..count }
    val newUnlocked = unlocked?.toIntOrNull()?.takeIf { it in 1..count }
    val valid = newPosition != null && (unlocked == null || newUnlocked != null) && name.length <= layout.maxNameLength
    AlertDialog(
        onDismissRequest = onClose,
        confirmButton = {
            TextButton(
                {
                    onClose()
                    val newName = name.takeIf { it != detail.name }
                    val newWallpaper = wallpaper.takeIf { it != detail.wallpaper }
                    val change = newUnlocked.takeIf { it != layout.unlocked }
                    if (newName != null || newWallpaper != null || change != null) state.set(box.index, newName, newWallpaper, change)
                    if (newPosition != null && newPosition != box.index + 1) state.moveBox(box.index, newPosition - 1)
                },
                enabled = valid,
            ) { Text("Change") }
        },
        dismissButton = { TextButton(onClose) { Text("Cancel") } },
        title = { Text(detail.name) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), Arrangement.spacedBy(12.dp)) {
                if (layout.canRename) {
                    OutlinedTextField(
                        name, { name = it }, Modifier.fillMaxWidth(), label = { Text("Name") }, singleLine = true,
                        isError = name.length > layout.maxNameLength, supportingText = { Text("Up to ${layout.maxNameLength} characters") },
                    )
                }
                if (layout.wallpapers.isNotEmpty()) {
                    val current = layout.wallpapers.find { it.value == wallpaper }?.text ?: "Unknown"
                    OutlinedButton({ choosing = true }, Modifier.fillMaxWidth()) { Text("Wallpaper: $current") }
                }
                Number(position, { position = it }, "Position", "1 to $count. The other boxes move.", newPosition == null)
                unlocked?.let { text ->
                    Number(text, { unlocked = it }, "Boxes the player can use", "1 to $count", newUnlocked == null)
                }
            }
        },
    )
    if (choosing) PickerDialog("Wallpaper", FormOptions(layout.wallpapers), wallpaper, { choosing = false }) { wallpaper = it }
}

@Composable
private fun Number(text: String, onChange: (String) -> Unit, label: String, help: String, wrong: Boolean) = OutlinedTextField(
    text, onChange, Modifier.fillMaxWidth(), label = { Text(label) }, supportingText = { Text(help) }, isError = wrong, singleLine = true,
    keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
)
