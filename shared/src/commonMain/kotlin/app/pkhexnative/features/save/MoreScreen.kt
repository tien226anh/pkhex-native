package app.pkhexnative.features.save

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.pkhexnative.Place
import app.pkhexnative.core.SaveEditorInfo
import app.pkhexnative.core.SaveEditorList
import app.pkhexnative.ui.Entries
import app.pkhexnative.ui.Heading
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.LinkRow
import app.pkhexnative.ui.SearchField

/** All editors of the save with a short explanation, and the file. */
@Composable
fun MoreScreen(editors: SaveEditorList, onEdit: (String) -> Unit, onFile: () -> Unit, modifier: Modifier = Modifier) = BoxWithConstraints(modifier) {
    val columns = if (maxWidth >= 640.dp) 2 else 1
    Column(Modifier.verticalScroll(rememberScrollState()).padding(bottom = 16.dp), Arrangement.spacedBy(14.dp)) {
        var search by rememberSaveable { mutableStateOf("") }
        if (editors.editors.size > SEARCHABLE) SearchField(search, { search = it }, label = "Find something to edit", container = MaterialTheme.colorScheme.surfaceContainerLow)
        val wanted = search.trim()
        val found = editors.editors.filter { it.title.contains(wanted, ignoreCase = true) || it.about.contains(wanted, ignoreCase = true) }
        if (found.isEmpty() && wanted.isNotEmpty()) Text("Nothing found", Modifier.padding(horizontal = 4.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(16.dp)) {
            share(found.groupBy { it.group }.toList(), columns).forEach { groups ->
                Column(Modifier.weight(1f), Arrangement.spacedBy(14.dp)) {
                    groups.forEach { (group, entries) ->
                        Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                            Heading(group, Modifier.padding(start = 4.dp))
                            Entries(entries) { LinkRow(it.title, { onEdit(it.id) }, about = it.about, icon = Icons.named(it.icon) ?: Icons.Edit) }
                        }
                    }
                }
            }
        }
        Entries(listOf(Unit)) {
            LinkRow("This file", onFile, about = "Open another save, facts about this one, and several saves in one file", icon = Icons.File)
        }
        if (editors.later.isNotEmpty()) Later(editors.later)
    }
}

/** Puts each group in the column that is the shortest so far. */
private fun share(groups: List<Pair<String, List<SaveEditorInfo>>>, columns: Int): List<List<Pair<String, List<SaveEditorInfo>>>> {
    val shares = List(columns) { mutableListOf<Pair<String, List<SaveEditorInfo>>>() }
    for (group in groups) shares.minBy { share -> share.sumOf { it.second.size + 1 } } += group
    return shares
}

/**
 * The boxes, all editors and the file, for the side of wide windows. It always shows where the user is.
 *
 * @param editor the one that is open, if any
 * @param count how many Pokémon are in the boxes
 */
@Composable
fun SideList(
    editors: SaveEditorList, place: Place, editor: String?, count: Int, onGo: (Place) -> Unit, onEdit: (String) -> Unit, modifier: Modifier = Modifier,
) = Surface(modifier, MaterialTheme.shapes.large, MaterialTheme.colorScheme.surfaceContainerLow) {
    Column(Modifier.selectableGroup()) {
        Column(Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(8.dp)) {
            Entry("Boxes", Icons.Boxes, place == Place.Boxes, "$count") { onGo(Place.Boxes) }
            editors.editors.groupBy { it.group }.forEach { (group, entries) ->
                Text(
                    group,
                    Modifier.padding(start = 10.dp, top = 10.dp, bottom = 2.dp).semantics { heading() },
                    MaterialTheme.colorScheme.onSurfaceVariant,
                    style = MaterialTheme.typography.labelMedium,
                    fontWeight = FontWeight.SemiBold,
                )
                entries.forEach { Entry(it.title, Icons.named(it.icon) ?: Icons.Edit, place == Place.Editor && it.id == editor) { onEdit(it.id) } }
            }
        }
        // Not at the end of a long list, because this is where another save is opened.
        HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
        Box(Modifier.padding(8.dp)) { Entry("This file", Icons.File, place == Place.File || place == Place.More) { onGo(Place.File) } }
    }
}

@Composable
private fun Entry(title: String, icon: ImageVector, chosen: Boolean, end: String? = null, onClick: () -> Unit) {
    val colors = MaterialTheme.colorScheme
    Row(
        Modifier.fillMaxWidth().clip(MaterialTheme.shapes.small).background(if (chosen) colors.primaryContainer else Color.Transparent)
            .selectable(chosen, role = Role.Tab, onClick = onClick).heightIn(min = 36.dp).padding(horizontal = 10.dp, vertical = 4.dp),
        Arrangement.spacedBy(10.dp),
        Alignment.CenterVertically,
    ) {
        Icon(icon, contentDescription = null, Modifier.size(20.dp), if (chosen) colors.onSurface else colors.onSurfaceVariant)
        Text(
            title, Modifier.weight(1f), fontWeight = if (chosen) FontWeight.SemiBold else null, style = MaterialTheme.typography.bodyMedium,
            maxLines = 2, overflow = TextOverflow.Ellipsis,
        )
        if (end != null) Text(end, color = colors.onSurfaceVariant, style = MaterialTheme.typography.bodySmall)
    }
}

private const val SEARCHABLE = 5
