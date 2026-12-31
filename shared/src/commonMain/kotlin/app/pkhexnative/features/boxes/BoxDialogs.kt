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
import androidx.compose.material3.Checkbox
import androidx.compose.material3.FilterChip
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
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.BoxInfo
import app.pkhexnative.core.BoxLayout
import app.pkhexnative.core.BoxToolGroup
import app.pkhexnative.ui.ActionButton
import app.pkhexnative.ui.AppTextField
import app.pkhexnative.ui.FormOptions
import app.pkhexnative.ui.Heading
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.LinkRow
import app.pkhexnative.ui.Panel
import app.pkhexnative.ui.PickerDialog
import app.pkhexnative.ui.Weight

/** Sorts, changes or deletes many Pokémon at once. */
@Composable
fun BoxToolsDialog(state: BoxState, box: BoxInfo, layout: BoxLayout, onClose: () -> Unit) {
    var all by remember { mutableStateOf(false) }
        var open by remember { mutableStateOf<String?>(null) } // the first group always is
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
                                        if (index > 0) {
                        val shown = open == group.id
                        Panel { LinkRow(group.title, { open = if (shown) null else group.id }, end = if (shown) Icons.Up else Icons.Down) }
                        if (!shown) return@forEachIndexed
                    } else {
                        Heading(group.title, Modifier.padding(top = 8.dp))
                    }

                    if (index == 0 && group.id == BoxToolGroup.SORT) {
                        Row(
                            Modifier.fillMaxWidth().toggleable(reverse, role = Role.Checkbox) { reverse = it },
                            verticalAlignment = Alignment.CenterVertically,
                        ) {
                            Checkbox(reverse, onCheckedChange = null, Modifier.padding(end = 8.dp))
                            Text("Reverse the order")
                        }
                    }
                    FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        group.tools.forEach { tool ->
                            val run = {
                                onClose()
                                state.run(group, tool, box.index.takeUnless { all }, reverse)
                            }
                            ActionButton(
                                tool.label,
                                run,
                                weight = Weight.Quiet,
                                destructive = group.id == BoxToolGroup.DELETE
                            )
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
                    if (newName != null || newWallpaper != null || change != null) state.set(
                        box.index,
                        newName,
                        newWallpaper,
                        change
                    )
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
                    AppTextField(
                        name,
                        { name = it },
                        "Name",
                        help = "Up to ${layout.maxNameLength} characters",
                        isError = name.length > layout.maxNameLength
                    )
                }
                if (layout.wallpapers.isNotEmpty()) {
                    val current = layout.wallpapers.find { it.value == wallpaper }?.text ?: "Unknown"
                    ActionButton(
                        "Wallpaper: $current",
                        { choosing = true },
                        Modifier.fillMaxWidth(),
                        icon = Icons.named("picture")
                    )
                }
                Number(
                    position,
                    { position = it },
                    "Position",
                    "1 to $count. The other boxes move.",
                    newPosition == null
                )
                unlocked?.let { text ->
                    Number(text, { unlocked = it }, "Boxes the player can use", "1 to $count", newUnlocked == null)
                }
            }
        },
    )
    if (choosing) PickerDialog(
        "Wallpaper",
        FormOptions(layout.wallpapers),
        wallpaper,
        { choosing = false }) { wallpaper = it }
}

@Composable
private fun Number(text: String, onChange: (String) -> Unit, label: String, help: String, wrong: Boolean) =
    AppTextField(
        text,
        onChange,
        label,
        help = help,
        isError = wrong,
        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
    )
