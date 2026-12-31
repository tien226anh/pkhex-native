package app.pkhexnative.features.save

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.pkhexnative.core.SaveEditorInfo
import app.pkhexnative.core.SaveEditorList
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.ui.Action
import app.pkhexnative.ui.ActionButton
import app.pkhexnative.ui.ActionRow
import app.pkhexnative.ui.Entries
import app.pkhexnative.ui.Heading
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.LinkRow
import app.pkhexnative.ui.Panel
import app.pkhexnative.ui.SearchField
import app.pkhexnative.ui.Weight

/** Shown above every main area while a save is open. */
@Composable
fun SaveHeader(save: SaveInfo, enabled: Boolean, onUndo: () -> Unit, onRedo: () -> Unit, onExport: () -> Unit) = Row(
    Modifier.fillMaxWidth().padding(start = 16.dp, end = 12.dp, top = 8.dp, bottom = 8.dp),
    verticalAlignment = Alignment.CenterVertically,
) {
    Column(Modifier.weight(1f)) {
                val style = MaterialTheme.typography.titleLarge
        Text(save.game, style = style, maxLines = 1, overflow = TextOverflow.Ellipsis, autoSize = TextAutoSize.StepBased(14.sp, style.fontSize))

        if (save.dirty) {
            Text(
                "Not exported yet",
                color = MaterialTheme.colorScheme.tertiary,
                style = MaterialTheme.typography.bodySmall
            )
        } else {
            Text(
                "${save.trainerName}, ${save.playTime}",
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                style = MaterialTheme.typography.bodySmall,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis
            )
        }
    }
    IconButton(onUndo, enabled = enabled && save.canUndo) { Icon(Icons.Undo, "Undo") }
    IconButton(onRedo, Modifier.padding(end = 4.dp), enabled = enabled && save.canRedo) { Icon(Icons.Redo, "Redo") }
    ActionButton("Export", onExport, weight = Weight.Main, icon = Icons.Export, enabled = enabled)
}

/** What the user can do with the open save. Null where the platform does not support it. */
class SaveActions(
    val onOverwrite: (() -> Unit)?,
    val onOpen: () -> Unit,
    val onFind: (() -> Unit)?,
    val onSelectSlot: (Int) -> Unit,
    val onEdit: (editor: String) -> Unit,
)

@Composable
fun SaveScreen(
    save: SaveInfo,
    editors: SaveEditorList,
    enabled: Boolean,
    actions: SaveActions,
    modifier: Modifier = Modifier
) = BoxWithConstraints(modifier) {
    val columns = if (maxWidth >= 860.dp) 3 else if (maxWidth >= 560.dp) 2 else 1
    Column(Modifier.verticalScroll(rememberScrollState()).padding(bottom = 16.dp), Arrangement.spacedBy(14.dp)) {
        SaveCard(save, narrow = columns == 1, enabled, actions)
        if (save.slots.isNotEmpty()) Trainers(save, enabled, actions.onSelectSlot)
        Editors(editors, columns, enabled, actions.onEdit)
    }
}

/** Whose save this is and where it came from. */
@Composable
private fun SaveCard(save: SaveInfo, narrow: Boolean, enabled: Boolean, actions: SaveActions) = Panel(Modifier.fillMaxWidth()) {
    Column(Modifier.padding(16.dp), Arrangement.spacedBy(12.dp)) {
        Column {
            Text(save.trainerName, style = MaterialTheme.typography.titleLarge)
            Text(
                save.name,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                style = MaterialTheme.typography.bodySmall
            )
        }
        FlowRow(horizontalArrangement = Arrangement.spacedBy(28.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Fact("Trainer ID", save.trainerId.toString())
            Fact("Play time", save.playTime)
            Fact("Generation", save.generation.toString())
            Fact("Boxes", save.boxCount.toString())
            Fact("Checksums", if (save.checksumProblems == null) "Valid" else "Invalid")
        }
        save.checksumProblems?.let {
            Text(
                "The file was damaged or edited before. Exporting writes correct checksums.",
                style = MaterialTheme.typography.bodyMedium
            )
            SelectionContainer {
                Text(
                    it,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                    style = MaterialTheme.typography.bodySmall
                )
            }
        }
        ActionRow(
            listOfNotNull(
                Action("Open save", Icons.File, enabled, run = actions.onOpen),
                actions.onFind?.let { Action("Find saves in a folder", Icons.Folder, enabled, run = it) },
                actions.onOverwrite?.let { Action("Overwrite original", Icons.Export, enabled, run = it) },
            ),
            most = if (narrow) 2 else 3,
            first = Weight.Normal,
        )
    }
}

@Composable
private fun Fact(label: String, value: String) = Column(Modifier.semantics(mergeDescendants = true) {}) {
    Text(label, color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.bodySmall)
    Text(value, style = MaterialTheme.typography.bodyLarge)
}

/** For files that hold the saves of several players. */
@Composable
private fun Trainers(save: SaveInfo, enabled: Boolean, onSelect: (Int) -> Unit) =
    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Heading("Saves in this file")
        Entries(save.slots.indices.toList()) { index ->
            Row(
                Modifier.fillMaxWidth().selectable(
                    index == save.currentSlot,
                    enabled = enabled,
                    role = Role.RadioButton
                ) { onSelect(index) }
                    .heightIn(min = 48.dp).padding(horizontal = 12.dp),
                Arrangement.spacedBy(8.dp),
                Alignment.CenterVertically,
            ) {
                RadioButton(selected = index == save.currentSlot, onClick = null, enabled = enabled)
                Text(save.slots[index])
            }
        }
    }

@Composable
private fun Editors(editors: SaveEditorList, columns: Int, enabled: Boolean, onEdit: (String) -> Unit) {
    if (editors.editors.isEmpty()) return
    var search by rememberSaveable { mutableStateOf("") }
    if (editors.editors.size > SEARCHABLE) SearchField(search, { search = it }, label = "Find something to edit", container = MaterialTheme.colorScheme.surfaceContainerLow)
    val wanted = search.trim()
    val found = editors.editors.filter {
        it.title.contains(wanted, ignoreCase = true) || it.about.contains(
            wanted,
            ignoreCase = true
        )
    }
    if (found.isEmpty()) Text("Nothing found", Modifier.padding(horizontal = 4.dp))
    Row(horizontalArrangement = Arrangement.spacedBy(16.dp)) {
        share(found.groupBy { it.group }.toList(), columns).forEach { groups ->
            Column(Modifier.weight(1f), Arrangement.spacedBy(14.dp)) {
                groups.forEach { (group, entries) ->
                    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                        Heading(group, Modifier.padding(start = 4.dp))
                        Entries(entries) {
                            LinkRow(
                                it.title,
                                { onEdit(it.id) },
                                about = it.about,
                                icon = Icons.named(it.icon) ?: Icons.Edit,
                                enabled = enabled
                            )
                        }
                    }
                }
            }
        }
    }
    if (editors.later.isNotEmpty()) Later(editors.later)
}

/** Puts each group in the column that is the shortest so far. */
private fun share(
    groups: List<Pair<String, List<SaveEditorInfo>>>,
    columns: Int
): List<List<Pair<String, List<SaveEditorInfo>>>> {
    val shares = List(columns) { mutableListOf<Pair<String, List<SaveEditorInfo>>>() }
    for (group in groups) shares.minBy { share -> share.sumOf { it.second.size + 1 } } += group
    return shares
}

/** What PKHeX has for this save but this app does not. */
@Composable
private fun Later(titles: List<String>) {
    var open by remember { mutableStateOf(false) }
    Panel {
        LinkRow(
            "Not in this app yet",
            { open = !open },
            about = if (open) titles.joinToString() else "${titles.size} more editors of PKHeX",
            end = if (open) Icons.Up else Icons.Down
        )
    }
}

private const val SEARCHABLE = 5
