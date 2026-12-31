package app.pkhexnative.features.save

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.ui.Action
import app.pkhexnative.ui.ActionRow
import app.pkhexnative.ui.Entries
import app.pkhexnative.ui.Heading
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.LinkRow
import app.pkhexnative.ui.Panel
import app.pkhexnative.ui.Weight

/** What the user can do with the open save. Null where the platform does not support it. */
class SaveActions(
    val onOverwrite: (() -> Unit)?,
    val onOpen: () -> Unit,
    val onFind: (() -> Unit)?,
    val onSelectSlot: (Int) -> Unit,
)

/** The facts about the open file, and what can be done with it as a whole. */
@Composable
fun FileScreen(save: SaveInfo, later: List<String>, enabled: Boolean, actions: SaveActions, modifier: Modifier = Modifier) =
    BoxWithConstraints(modifier, Alignment.TopCenter) {
        val narrow = maxWidth < 560.dp
        Column(
            Modifier.widthIn(max = 760.dp).verticalScroll(rememberScrollState()).padding(bottom = 16.dp),
            Arrangement.spacedBy(14.dp),
        ) {
            SaveCard(save, narrow, enabled, actions)
            if (save.slots.isNotEmpty()) Trainers(save, enabled, actions.onSelectSlot)
            if (later.isNotEmpty()) Later(later)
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

/** What PKHeX has for this save but this app does not. */
@Composable
internal fun Later(titles: List<String>) {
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
