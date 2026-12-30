package app.pkhexnative

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PokemonInfo
import app.pkhexnative.features.boxes.BoxScreen
import app.pkhexnative.features.boxes.PokemonDetails
import app.pkhexnative.features.save.FoundSaves
import app.pkhexnative.features.save.SaveActions
import app.pkhexnative.features.save.SaveHeader
import app.pkhexnative.features.save.SaveScreen
import app.pkhexnative.features.save.Welcome
import app.pkhexnative.ui.AdaptiveScaffold
import app.pkhexnative.ui.AppTheme
import app.pkhexnative.ui.Destination
import app.pkhexnative.ui.Navigator
import app.pkhexnative.ui.PromptDialog
import app.pkhexnative.ui.QuestionDialog
import io.github.vinceglb.filekit.dialogs.FileKitDialogSettings
import io.github.vinceglb.filekit.dialogs.compose.rememberDirectoryPickerLauncher
import io.github.vinceglb.filekit.dialogs.compose.rememberFilePickerLauncher
import io.github.vinceglb.filekit.dialogs.compose.rememberFileSaverLauncher

@Composable
fun rememberAppState(): AppState {
    val scope = rememberCoroutineScope()
    return remember { AppState(PkhexCore(nativeBridge()), scope, platform()) }
}

@Composable
fun App(state: AppState = rememberAppState()) {
    // Save files have many extensions, or none, so the picker does not filter.
    val open = rememberFilePickerLauncher { it?.let(state::open) }
    val export = rememberFileSaverLauncher(FileKitDialogSettings.createDefault()) { it?.let(state::exportTo) }
    val folder = rememberDirectoryPickerLauncher { it?.let(state::findSaves) }
    LaunchedEffect(state) { state.offerRecovery() }
    AppContent(
        state,
        onOpen = { open.launch() },
        onExport = { name -> export.launch(suggestedName = name, defaultExtension = null) },
        onFind = { folder.launch() },
    )
}

/** The whole app apart from the system's file dialogs. */
@Composable
fun AppContent(state: AppState, onOpen: () -> Unit, onExport: (suggestedName: String) -> Unit, onFind: () -> Unit) = AppTheme {
    val find = onFind.takeIf { state.canSearch }
    Surface(Modifier.fillMaxSize()) {
        Box(Modifier.safeDrawingPadding()) {
            val search = state.search
            when {
                search != null -> FoundSaves(search, { state.open(it.file) }, state::closeSearch, Modifier.fillMaxSize())
                state.save == null -> Welcome(onOpen, find, Modifier.fillMaxSize())
                else -> OpenSave(state, onOpen, onExport, find)
            }
            if (state.loading) LinearProgressIndicator(Modifier.align(Alignment.TopCenter).fillMaxWidth())
        }
        state.question?.let { QuestionDialog(it.question, state::answer) }
        state.prompt?.let { PromptDialog(it, { state.acceptPrompt() }, { state.declinePrompt() }) }
    }
}

@Composable
private fun OpenSave(state: AppState, onOpen: () -> Unit, onExport: (String) -> Unit, onFind: (() -> Unit)?) {
    val save = state.save ?: return
    val navigator = remember { Navigator<PokemonInfo>() }
    // A Pokémon from the previous box or save must not stay open.
    LaunchedEffect(state.box) { navigator.back() }

    AdaptiveScaffold(
        navigator,
        Modifier.fillMaxSize(),
        detail = { pokemon, wide, modifier ->
            PokemonDetails(pokemon, wide, navigator::back, { state.delete(pokemon) }, modifier)
        },
    ) { destination, modifier ->
        Column(modifier) {
            SaveHeader(save, enabled = !state.loading, state::undo, state::redo, Modifier.padding(start = 16.dp, top = 8.dp, bottom = 8.dp))
            when (destination) {
                Destination.Boxes -> BoxScreen(
                    state.box, save.boxCount, enabled = !state.loading, state::showBox, navigator::open, Modifier.weight(1f),
                )
                Destination.Save -> {
                    val overwrite = { state.overwrite() }.takeIf { state.canOverwrite }
                    val actions = SaveActions({ state.export(onExport) }, overwrite, onOpen, onFind, state::selectSlot)
                    SaveScreen(save, enabled = !state.loading, actions, Modifier.weight(1f))
                }
            }
        }
    }
}
