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
import app.pkhexnative.features.save.SaveHeader
import app.pkhexnative.features.save.SaveScreen
import app.pkhexnative.features.save.Welcome
import app.pkhexnative.ui.AdaptiveScaffold
import app.pkhexnative.ui.AppTheme
import app.pkhexnative.ui.Destination
import app.pkhexnative.ui.MessageDialog
import app.pkhexnative.ui.Navigator
import io.github.vinceglb.filekit.dialogs.compose.rememberFilePickerLauncher
import io.github.vinceglb.filekit.readBytes
import io.github.vinceglb.filekit.size

@Composable
fun App() {
    val scope = rememberCoroutineScope()
    val state = remember { AppState(PkhexCore(nativeBridge()), scope) }
    // Save files have many extensions, or none, so the picker does not filter.
    val picker = rememberFilePickerLauncher { file ->
        if (file != null) state.open(file.size()) { file.readBytes() }
    }
    AppContent(state, onOpen = { picker.launch() })
}

@Composable
fun AppContent(state: AppState, onOpen: () -> Unit) = AppTheme {
    Surface(Modifier.fillMaxSize()) {
        Box(Modifier.safeDrawingPadding()) {
            if (state.save == null) Welcome(onOpen, Modifier.fillMaxSize()) else OpenSave(state, onOpen)
            if (state.loading) LinearProgressIndicator(Modifier.align(Alignment.TopCenter).fillMaxWidth())
        }
        state.error?.let { MessageDialog("Something went wrong", it, state::dismissError) }
    }
}

@Composable
private fun OpenSave(state: AppState, onOpen: () -> Unit) {
    val save = state.save ?: return
    val navigator = remember { Navigator<PokemonInfo>() }
    // A Pokémon from the previous box or save must not stay open.
    LaunchedEffect(state.box) { navigator.back() }

    AdaptiveScaffold(
        navigator,
        Modifier.fillMaxSize(),
        detail = { pokemon, wide, modifier -> PokemonDetails(pokemon, wide, navigator::back, modifier) },
    ) { destination, modifier ->
        Column(modifier) {
            SaveHeader(save, enabled = !state.loading, onOpen, Modifier.padding(16.dp))
            when (destination) {
                Destination.Boxes -> BoxScreen(
                    state.box, save.boxCount, enabled = !state.loading, state::showBox, navigator::open, Modifier.weight(1f),
                )
                Destination.Save -> SaveScreen(save, Modifier.weight(1f))
            }
        }
    }
}
