package app.pkhexnative

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.features.boxes.BoxScreen
import app.pkhexnative.features.exchange.ExchangeDialogs
import app.pkhexnative.features.forms.SaveEditorScreen
import app.pkhexnative.features.pokemon.PokemonEditor
import app.pkhexnative.features.save.FoundSaves
import app.pkhexnative.features.save.SaveActions
import app.pkhexnative.features.save.SaveHeader
import app.pkhexnative.features.save.SaveScreen
import app.pkhexnative.features.save.Welcome
import app.pkhexnative.ui.AdaptiveScaffold
import app.pkhexnative.ui.AppTheme
import app.pkhexnative.ui.Destination
import app.pkhexnative.ui.PromptDialog
import app.pkhexnative.ui.QuestionDialog
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.dialogs.FileKitDialogSettings
import io.github.vinceglb.filekit.dialogs.FileKitMode
import io.github.vinceglb.filekit.dialogs.FileKitType
import io.github.vinceglb.filekit.dialogs.compose.rememberDirectoryPickerLauncher
import io.github.vinceglb.filekit.dialogs.compose.rememberFilePickerLauncher
import io.github.vinceglb.filekit.dialogs.compose.rememberFileSaverLauncher
import kotlinx.coroutines.channels.Channel

@Composable
fun rememberAppState(): AppState {
    val scope = rememberCoroutineScope()
    return remember { AppState(PkhexCore(nativeBridge()), scope, platform()) }
}

@Composable
fun App(state: AppState = rememberAppState()) {
    val pokemonFiles =
        rememberFilePickerLauncher(FileKitType.File(), FileKitMode.Multiple()) { it?.let(state.exchange::importFiles) }
    val picture =
        rememberFilePickerLauncher(FileKitType.Image) { it?.let { file -> state.exchange.importFiles(listOf(file)) } }
    val pokemonFile =
        rememberFileSaverLauncher(FileKitDialogSettings.createDefault()) { it?.let(state.exchange::writeTo) }
    var onFile by remember { mutableStateOf<(PlatformFile) -> Unit>({}) }
    val anyFile = rememberFilePickerLauncher { it?.let(onFile) }
    val anyPicture = rememberFilePickerLauncher(FileKitType.Image) { it?.let(onFile) }
    var onFolder by remember { mutableStateOf<(PlatformFile) -> Unit>({}) }
    val target = rememberDirectoryPickerLauncher { it?.let(onFolder) }
    // Save files have many extensions, or none, so the picker does not filter.
    val open = rememberFilePickerLauncher { it?.let(state::open) }
    val export = rememberFileSaverLauncher(FileKitDialogSettings.createDefault()) { it?.let(state::exportTo) }
    val folder = rememberDirectoryPickerLauncher { it?.let(state::findSaves) }
    LaunchedEffect(state) {
        state.offerRecovery()
        for (files in incomingFiles) state.receive(files)
    }
    AppContent(
        state,
        SystemDialogs(
            open = { open.launch() },
            exportSave = { name -> export.launch(suggestedName = name, defaultExtension = null) },
            findSaves = { folder.launch() },
            importFiles = { pokemonFiles.launch() },
            importPicture = { picture.launch() },
            // The name already has its extension.
            saveFile = { name -> pokemonFile.launch(suggestedName = name, defaultExtension = null) },
            chooseFile = {
                onFile = it
                anyFile.launch()
            },
            choosePicture = {
                onFile = it
                anyPicture.launch()
            },
            chooseFolder = {
                onFolder = it
                target.launch()
            },
        ),
    )
}

/** Files that another app or the system asked this one to open. */
internal val incomingFiles = Channel<List<PlatformFile>>(Channel.UNLIMITED)

/** The system's dialogs for files. */
class SystemDialogs(
    val open: () -> Unit = {},
    val exportSave: (suggestedName: String) -> Unit = {},
    val findSaves: () -> Unit = {},
    val importFiles: () -> Unit = {},
    val importPicture: () -> Unit = {},
    val saveFile: (suggestedName: String) -> Unit = {},
    val chooseFile: (onChosen: (PlatformFile) -> Unit) -> Unit = {},
    val choosePicture: (onChosen: (PlatformFile) -> Unit) -> Unit = {},
    val chooseFolder: (onChosen: (PlatformFile) -> Unit) -> Unit = {},
)

/** The whole app apart from the system's file dialogs. */
@Composable
fun AppContent(state: AppState, dialogs: SystemDialogs, dark: Boolean = isSystemInDarkTheme()) = AppTheme(dark) {
    val find = dialogs.findSaves.takeIf { state.canSearch }
    Surface(Modifier.fillMaxSize()) {
        Box(Modifier.safeDrawingPadding()) {
            val search = state.search
            when {
                search != null -> FoundSaves(
                    search,
                    { state.open(it.file) },
                    state::closeSearch,
                    Modifier.fillMaxSize()
                )

                state.save == null -> Welcome(dialogs.open, find, Modifier.fillMaxSize())
                else -> OpenSave(state, dialogs, find)
            }
            if (state.loading) LinearProgressIndicator(Modifier.align(Alignment.TopCenter).fillMaxWidth())
        }
        state.question?.let { QuestionDialog(it.question, state::answer) }
        state.prompt?.let { PromptDialog(it, { state.acceptPrompt() }, { state.declinePrompt() }) }
    }
}

@Composable
private fun OpenSave(state: AppState, dialogs: SystemDialogs, onFind: (() -> Unit)?) {
    val save = state.save ?: return
    var destination by rememberSaveable { mutableStateOf(Destination.Pokemon) }
    val pokemon = state.editor.pokemon.takeIf { destination == Destination.Pokemon }
    // An imported Pokémon can be opened from anywhere.
    LaunchedEffect(state.editor.pokemon == null) { if (state.editor.pokemon != null) destination = Destination.Pokemon }

    state.forms.current?.let {
        SaveEditorScreen(it, state.forms, dialogs, enabled = !state.loading, Modifier.fillMaxSize())
        return
    }
    AdaptiveScaffold(
        destination,
        onGo = { destination = it },
        onBack = state.editor::close,
        Modifier.fillMaxSize(),
        top = {
            SaveHeader(
                save,
                enabled = !state.loading,
                state::undo,
                state::redo,
                { state.export(dialogs.exportSave) })
        },
        detail = pokemon?.let { { wide, modifier -> PokemonEditor(it, state.editor, wide, modifier) } },
    ) { wide, modifier ->
        when (destination) {
            Destination.Pokemon -> BoxScreen(
                state.boxes,
                save.boxCount,
                enabled = !state.loading,
                pokemon?.at.takeIf { wide },
                modifier
            )

            Destination.SaveData -> {
                val overwrite = { state.overwrite() }.takeIf { state.canOverwrite }
                val actions = SaveActions(overwrite, dialogs.open, onFind, state::selectSlot, state.forms::open)
                SaveScreen(save, state.forms.available, enabled = !state.loading, actions, modifier)
            }
        }
    }
    ExchangeDialogs(state.exchange, state.boxes.box, hasParty = state.boxes.hasParty, dialogs)
}
