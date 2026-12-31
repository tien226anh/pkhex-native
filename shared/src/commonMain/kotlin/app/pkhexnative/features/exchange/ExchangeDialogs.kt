package app.pkhexnative.features.exchange

import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.FilterChip
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.FilterQuality
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalClipboard
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import app.pkhexnative.SystemDialogs
import app.pkhexnative.core.BoxInfo
import app.pkhexnative.core.FileNumbers
import app.pkhexnative.core.FolderNames
import app.pkhexnative.core.ImportItem
import app.pkhexnative.core.ImportMode
import app.pkhexnative.textClip
import app.pkhexnative.ui.ActionButton
import app.pkhexnative.ui.AppTextField
import app.pkhexnative.ui.Heading
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.Sprite
import app.pkhexnative.ui.SpriteKind
import kotlinx.coroutines.launch
import org.jetbrains.compose.resources.decodeToImageBitmap

/** @param box the box on screen, if the save has any */
@Composable
fun ExchangeDialogs(state: ExchangeState, box: BoxInfo?, hasParty: Boolean, dialogs: SystemDialogs) {
    when (val current = state.current) {
        is Exchange.Import -> ImportDialog(state, current, dialogs)
        is Exchange.Paste -> SetDialog("Paste a Showdown set", "Create", state::close, state::importText) {}
        is Exchange.Review -> ReviewDialog(state, current, box)
        is Exchange.Export -> ExportDialog(state, current, dialogs)
        is Exchange.ExportBoxes -> if (box != null) ExportBoxesDialog(state, box, hasParty, dialogs)
        is Exchange.Text -> TextDialog(state, current, dialogs)
        is Exchange.Qr -> QrDialog(state, current, dialogs)
        null -> {}
    }
}

@Composable
private fun ImportDialog(state: ExchangeState, import: Exchange.Import, dialogs: SystemDialogs) {
    val canChange = state.canChange(import.at)
    var change by remember { mutableStateOf(false) }
    val title = if (canChange) "Replace this Pokémon" else "Import Pokémon"
    SetDialog(title, if (canChange) "Use the set" else "Read text", state::close, if (change) state::applySet else state::importText) {
        Text("Files can be Pokémon, Mystery Gifts, battle videos, teams, box data or a .zip of these.")
        Choice("Choose files", Icons.File, dialogs.importFiles)
        Choice("Choose a picture of a QR code", Icons.named("picture"), dialogs.importPicture)
        Text(if (state.canDownload) "Or paste Showdown sets, or a link to a team on Showdown or PokéPaste:" else "Or paste Showdown sets:")
        if (canChange) FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            FilterChip(!change, { change = false }, { Text("New Pokémon") })
            FilterChip(change, { change = true }, { Text("Keep what the set does not say") })
        }
    }
}

/** A dialog with a field for Showdown sets. */
@Composable
private fun SetDialog(
    title: String,
    accept: String,
    onClose: () -> Unit,
    onAccept: (String) -> Unit,
    content: @Composable () -> Unit
) {
    var text by remember { mutableStateOf("") }
    AlertDialog(
        onDismissRequest = onClose,
        confirmButton = { TextButton({ onAccept(text) }, enabled = text.isNotBlank()) { Text(accept) } },
        dismissButton = { TextButton(onClose) { Text("Cancel") } },
        title = { Text(title) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), Arrangement.spacedBy(8.dp)) {
                content()
                AppTextField(text, { text = it }, "Showdown text", minLines = 4, maxLines = 10)
            }
        },
    )
}

@Composable
private fun Choice(text: String, icon: ImageVector?, onClick: () -> Unit) =
    ActionButton(text, onClick, Modifier.fillMaxWidth().padding(vertical = 3.dp), icon = icon)

@Composable
private fun ReviewDialog(state: ExchangeState, review: Exchange.Review, box: BoxInfo?) {
    val list = review.list
    var mode by remember { mutableStateOf(if (list.boxes == null) ImportMode.Empty else ImportMode.Exact) }
    val usable = list.usable
    AlertDialog(
        onDismissRequest = state::close,
        confirmButton = {
            TextButton(
                { state.store(mode, box?.index ?: 0) },
                enabled = usable > 0 && box != null
            ) { Text("Import $usable") }
        },
        dismissButton = {
            TextButton(state::close) { Text("Cancel") }
            if (usable == 1) {
                TextButton({
                    state.edit(
                        list.items.indexOfFirst { it.pokemon != null },
                        review.at
                    )
                }) { Text("Import and edit") }
            }
        },
        title = { Text("Import $usable Pokémon?") },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                LazyColumn(Modifier.weight(1f, fill = false), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    items(list.items) { Found(it) }
                }
                if (usable > 0 && box != null) Modes(mode, box, list.boxes) { mode = it }
            }
        },
    )
}

@Composable
private fun Modes(mode: ImportMode, box: BoxInfo, boxes: Int?, onChoose: (ImportMode) -> Unit) = Column {
    Text("Put them in", Modifier.semantics { heading() }, style = MaterialTheme.typography.titleSmall)
    FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        if (boxes != null) FilterChip(
            mode == ImportMode.Exact,
            { onChoose(ImportMode.Exact) },
            { Text("Their old slots") })
        FilterChip(mode == ImportMode.Empty, { onChoose(ImportMode.Empty) }, { Text("Empty slots") })
        FilterChip(mode == ImportMode.Clear, { onChoose(ImportMode.Clear) }, { Text("Cleared boxes") })
    }
    val text = when (mode) {
        ImportMode.Exact if boxes == 1 -> "This replaces everything in ${box.name}."
        ImportMode.Exact -> "This replaces everything in all boxes."
        ImportMode.Empty -> "They fill the empty slots from ${box.name} on. Nothing is replaced."
        ImportMode.Clear -> "This first deletes the Pokémon in ${box.name} and all boxes after it."
    }
    val harmless = mode == ImportMode.Empty
    Text(
        text,
        style = MaterialTheme.typography.bodySmall,
        color = if (harmless) MaterialTheme.colorScheme.onSurfaceVariant else MaterialTheme.colorScheme.error
    )
}

@Composable
private fun Found(item: ImportItem) =
    Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) {
        val pokemon = item.pokemon
        if (pokemon != null) Sprite(SpriteKind.Pokemon, pokemon.sprite, Modifier.size(44.dp, 36.dp))
        Column(Modifier.weight(1f)) {
            val title =
                if (pokemon == null) item.source else "${pokemon.name}${if (pokemon.shiny) " ★" else ""}, Lv. ${pokemon.level}"
            Text(title, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurface)
            val details = listOfNotNull(
                if (pokemon?.legal == false) "Illegal" else null,
                pokemon?.species?.takeIf { it != pokemon.name },
            ) + item.notes
            if (details.isNotEmpty()) Text(details.joinToString(" · "), style = MaterialTheme.typography.bodySmall)
            item.problem?.let {
                Text(
                    it,
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.error
                )
            }
        }
    }

@Composable
private fun ExportDialog(state: ExchangeState, export: Exchange.Export, dialogs: SystemDialogs) = AlertDialog(
    onDismissRequest = state::close,
    confirmButton = { TextButton(state::close) { Text("Close") } },
    title = { Text("Export ${export.name}") },
    text = {
        Column {
            Choice("Save as a file", Icons.File) { state.exportFile(export.at, dialogs.saveFile) }
            Choice("Showdown set", Icons.Copy) { state.showText(export.at, export.name) }
            Choice("QR code", Icons.named("picture")) { state.showQr(export.at) }
        }
    },
)

@Composable
private fun ExportBoxesDialog(state: ExchangeState, box: BoxInfo, hasParty: Boolean, dialogs: SystemDialogs) {
    var all by remember { mutableStateOf(false) }
    var folders by remember { mutableStateOf(FolderNames.None) }
    var numbers by remember { mutableStateOf(FileNumbers.None) }
    val index = box.index.takeUnless { all }
    AlertDialog(
        onDismissRequest = state::close,
        confirmButton = { TextButton(state::close) { Text("Close") } },
        title = { Text("Export boxes") },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState())) {
                FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    FilterChip(!all, { all = false }, { Text(box.name) })
                    FilterChip(all, { all = true }, { Text("All boxes") })
                }
                Heading("A file for each Pokémon", Modifier.padding(top = 12.dp))
                Options("Folders", FolderNames.entries, folders, { it.label }) { folders = it }
                Options("Number before the name", FileNumbers.entries, numbers, { it.label }) { numbers = it }
                if (state.canWriteFolders) {
                    Choice("Save to a folder", Icons.Folder) {
                        dialogs.chooseFolder {
                            state.writeInto(
                                it,
                                index,
                                folders,
                                numbers
                            )
                        }
                    }
                }
                Choice("Save as one .zip file", Icons.File) {
                    state.exportArchive(
                        index,
                        folders,
                        numbers,
                        dialogs.saveFile
                    )
                }
                Heading("Other", Modifier.padding(top = 12.dp))
                Choice("Box data (.bin), to restore it later", Icons.Boxes) {
                    state.exportBoxData(
                        index,
                        dialogs.saveFile
                    )
                }
                Choice("Showdown sets", Icons.Copy) { state.showBoxText(index, if (all) "All boxes" else box.name) }
                if (hasParty) Choice("Showdown sets of the party", Icons.Copy, state::showPartyText)
            }
        },
    )
}

@Composable
private fun <T> Options(label: String, options: List<T>, chosen: T, name: (T) -> String, onChoose: (T) -> Unit) =
    Column(Modifier.padding(top = 4.dp)) {
        Text(label, style = MaterialTheme.typography.bodySmall)
        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            options.forEach { FilterChip(it == chosen, { onChoose(it) }, { Text(name(it)) }) }
        }
    }

@Composable
private fun TextDialog(state: ExchangeState, shown: Exchange.Text, dialogs: SystemDialogs) {
    val clipboard = LocalClipboard.current
    val scope = rememberCoroutineScope()
    var copied by remember { mutableStateOf(false) }
    AlertDialog(
        onDismissRequest = state::close,
        confirmButton = {
            TextButton({
                scope.launch {
                    clipboard.setClipEntry(textClip(shown.text))
                    copied = true
                }
            }) { Text(if (copied) "Copied" else "Copy") }
        },
        dismissButton = {
            TextButton({ state.saveText(shown, dialogs.saveFile) }) { Text("Save as a file") }
            TextButton(state::close) { Text("Close") }
        },
        title = { Text(shown.title) },
        text = {
            // Drawing the sets of all boxes would take long, and nobody reads them here.
            val visible = if (shown.text.length > MAX_VISIBLE) shown.text.take(MAX_VISIBLE)
                .substringBeforeLast('\n') + "\n…" else shown.text
            SelectionContainer(Modifier.heightIn(max = 400.dp).verticalScroll(rememberScrollState())) { Text(visible) }
        },
    )
}

@Composable
private fun QrDialog(state: ExchangeState, qr: Exchange.Qr, dialogs: SystemDialogs) = AlertDialog(
    onDismissRequest = state::close,
    confirmButton = { TextButton({ state.savePicture(qr, dialogs.saveFile) }) { Text("Save picture") } },
    dismissButton = { TextButton(state::close) { Text("Close") } },
    title = { Text("QR code") },
    text = {
        Column(Modifier.verticalScroll(rememberScrollState()), horizontalAlignment = Alignment.CenterHorizontally) {
            val picture = remember(qr) { qr.picture.decodeToImageBitmap() }
            // Its white border is part of the picture, so it can also be read in the dark theme.
            Image(
                picture,
                "QR code",
                Modifier.widthIn(max = 360.dp).fillMaxWidth().aspectRatio(1f),
                filterQuality = FilterQuality.None
            )
            qr.lines.forEach {
                Text(
                    it,
                    Modifier.fillMaxWidth().padding(top = 4.dp),
                    style = MaterialTheme.typography.bodySmall
                )
            }
        }
    },
)

private const val MAX_VISIBLE = 4000
