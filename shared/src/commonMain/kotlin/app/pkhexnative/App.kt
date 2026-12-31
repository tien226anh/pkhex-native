package app.pkhexnative

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.width
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.unit.dp
import androidx.navigationevent.NavigationEventInfo
import androidx.navigationevent.compose.NavigationBackHandler
import androidx.navigationevent.compose.rememberNavigationEventState
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PokemonState
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.features.boxes.BoxScreen
import app.pkhexnative.features.exchange.ExchangeDialogs
import app.pkhexnative.features.forms.SaveEditorScreen
import app.pkhexnative.features.pokemon.EmptySlot
import app.pkhexnative.features.pokemon.NothingChosen
import app.pkhexnative.features.pokemon.PokemonCard
import app.pkhexnative.features.save.FileScreen
import app.pkhexnative.features.save.FoundSaves
import app.pkhexnative.features.save.MoreScreen
import app.pkhexnative.features.save.SaveActions
import app.pkhexnative.features.save.SideList
import app.pkhexnative.features.save.Welcome
import app.pkhexnative.ui.ActionButton
import app.pkhexnative.ui.AppTheme
import app.pkhexnative.ui.BarItem
import app.pkhexnative.ui.BottomBar
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.NoticeBar
import app.pkhexnative.ui.PromptDialog
import app.pkhexnative.ui.QuestionDialog
import app.pkhexnative.ui.TopBar
import app.pkhexnative.ui.Weight
import app.pkhexnative.ui.WindowSize
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.dialogs.FileKitDialogSettings
import io.github.vinceglb.filekit.dialogs.FileKitMode
import io.github.vinceglb.filekit.dialogs.FileKitType
import io.github.vinceglb.filekit.dialogs.compose.rememberDirectoryPickerLauncher
import io.github.vinceglb.filekit.dialogs.compose.rememberFilePickerLauncher
import io.github.vinceglb.filekit.dialogs.compose.rememberFileSaverLauncher
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.delay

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
    // Most changes take a moment, which is no reason to let anything flash.
    var busy by remember { mutableStateOf(false) }
    LaunchedEffect(state.loading) {
        if (state.loading) delay(300)
        busy = state.loading
    }
    Surface(Modifier.fillMaxSize()) {
        Box(Modifier.safeDrawingPadding()) {
            val search = state.search
            when {
                search != null -> FoundSaves(search, { state.open(it.file) }, state::closeSearch, Modifier.fillMaxSize())
                state.save == null -> Welcome(dialogs.open, find, Modifier.fillMaxSize())
                else -> OpenSave(state, dialogs, find, enabled = !busy)
            }
            if (busy) LinearProgressIndicator(Modifier.align(Alignment.TopCenter).fillMaxWidth())
        }
        state.question?.let { QuestionDialog(it.question, state::answer) }
        state.prompt?.let { PromptDialog(it, { state.acceptPrompt() }, { state.declinePrompt() }) }
    }
}

@Composable
private fun OpenSave(state: AppState, dialogs: SystemDialogs, onFind: (() -> Unit)?, enabled: Boolean) =
    BoxWithConstraints(Modifier.fillMaxSize()) {
        val save = state.save ?: return@BoxWithConstraints
        val size = WindowSize.of(maxWidth)
        val screen = Screen(state, save, dialogs, onFind, size, enabled)
        // On a phone, a Pokémon has the screen for itself.
        val alone = state.editor.pokemon?.takeIf { size == WindowSize.Narrow && state.place == Place.Boxes }
        val back: (() -> Unit)? = when {
            state.boxes.carried != null -> state.boxes::cancelCarrying
            alone != null -> state.editor::close
            state.place == Place.Boxes -> null
            state.place == Place.Editor -> {
                { if (!state.forms.back()) state.go(if (screen.isInBar) Place.Boxes else screen.list) }
            }

            state.place == Place.File && size != WindowSize.Wide -> {
                { state.go(Place.More) }
            }

            else -> {
                { state.go(Place.Boxes) }
            }
        }
        NavigationBackHandler(
            rememberNavigationEventState(NavigationEventInfo.None), isBackEnabled = back != null, onBackCompleted = { back?.invoke() },
        )
        when {
            alone != null -> screen.Alone(alone)
            size == WindowSize.Wide -> screen.WithList()
            else -> screen.WithBar()
        }
        state.notice?.let {
            val bottom = if (size == WindowSize.Wide) 20.dp else 76.dp
            NoticeBar(it, state::undo, state::dismissNotice, Modifier.align(Alignment.BottomCenter).padding(bottom = bottom))
        }
        ExchangeDialogs(state.exchange, state.boxes.box, hasParty = state.boxes.party != null, dialogs)
    }

/** An open save, in the three ways that windows have room for. */
private class Screen(
    private val state: AppState,
    private val save: SaveInfo,
    private val dialogs: SystemDialogs,
    private val onFind: (() -> Unit)?,
    private val size: WindowSize,
    private val enabled: Boolean,
) {
    private val editor = state.forms.current?.editor?.takeIf { state.place == Place.Editor }
    private val editors = state.forms.available.editors

    /** Whether the open editor is one of those in the bar at the bottom. */
    val isInBar get() = size != WindowSize.Wide && editor in IN_BAR

    /** The place that lists all editors. */
    val list get() = if (size == WindowSize.Wide) Place.Boxes else Place.More

    @Composable
    fun WithList() = Column(Modifier.fillMaxSize()) {
        MainBar(save.game)
        Row(Modifier.weight(1f).padding(start = 14.dp, end = 14.dp, bottom = 14.dp), Arrangement.spacedBy(12.dp)) {
            val count = state.boxes.layout?.boxes.orEmpty().sumOf { it.count }
            SideList(state.forms.available, state.place, editor, count, state::go, state::edit, Modifier.width(204.dp).fillMaxHeight())
            Content(Modifier.weight(1f).fillMaxHeight())
        }
    }

    @Composable
    fun WithBar() = Column(Modifier.fillMaxSize()) {
        val title = state.forms.current?.title?.takeIf { editor != null }
        when {
            title != null && !isInBar -> UnderMore(title)
            title != null -> MainBar(title)
            state.place == Place.File -> UnderMore("This file")
            else -> MainBar(if (state.place == Place.More) "More" else save.game)
        }
        val sides = if (size == WindowSize.Narrow) 10.dp else 14.dp
        Content(Modifier.weight(1f).fillMaxWidth().padding(start = sides, end = sides, bottom = 8.dp))
        BottomBar(
            listOf(BarItem("Boxes", Icons.Boxes, state.place == Place.Boxes) { state.go(Place.Boxes) }) +
                    IN_BAR.mapNotNull { id -> editors.firstOrNull { it.id == id } }.map { info ->
                        BarItem(if (info.id == "trainer") "Trainer" else info.title, Icons.named(info.icon) ?: Icons.Edit, editor == info.id) { state.edit(info.id) }
                    } +
                    BarItem("More", Icons.More, state.place != Place.Boxes && !isInBar) { state.go(Place.More) },
        )
    }

    /** The top of what More leads to. A phone has no room for more than Undo beside the title. */
    @Composable
    private fun UnderMore(title: String) {
        val back = { state.go(Place.More) }
        if (size == WindowSize.Narrow) TopBar(title, onBack = back) { Undo() } else MainBar(title, back)
    }

    /** A Pokémon or an empty slot that has the screen for itself. */
    @Composable
    fun Alone(pokemon: PokemonState) = Column(Modifier.fillMaxSize()) {
        TopBar(pokemon.place, onBack = state.editor::close) {
            if (!pokemon.isNew) {
                IconButton({ state.editor.step(-1) }) { Icon(Icons.Previous, "Previous Pokémon") }
                IconButton({ state.editor.step(1) }) { Icon(Icons.Next, "Next Pokémon") }
            }
            Undo()
        }
        Pokemon(pokemon, alone = true, Modifier.weight(1f).fillMaxWidth())
    }

    @Composable
    private fun Content(modifier: Modifier) {
        when (state.place) {
            Place.Boxes -> Row(modifier, Arrangement.spacedBy(12.dp)) {
                val pokemon = state.editor.pokemon
                BoxScreen(
                    state.boxes, save.boxCount, pokemon?.at, state.settings.partyBelow, { state.change(state.settings.copy(partyBelow = it)) },
                    Modifier.weight(1f).fillMaxHeight(),
                )
                if (size == WindowSize.Narrow) return@Row
                val side = Modifier.weight(1.1f).fillMaxHeight().clip(MaterialTheme.shapes.large)
                if (pokemon == null) NothingChosen(side) else Pokemon(pokemon, alone = false, side)
            }

            Place.More if size != WindowSize.Wide -> MoreScreen(state.forms.available, state::edit, { state.go(Place.File) }, modifier)
            Place.Editor -> state.forms.current?.let { SaveEditorScreen(it, state.forms, dialogs, titled = size == WindowSize.Wide, modifier) }
            Place.File, Place.More -> {
                val overwrite = { state.overwrite() }.takeIf { state.canOverwrite }
                FileScreen(save, state.forms.available.later, enabled, SaveActions(overwrite, dialogs.open, onFind, state::selectSlot), modifier)
            }
        }
    }

    @Composable
    private fun Pokemon(pokemon: PokemonState, alone: Boolean, modifier: Modifier) =
        if (pokemon.isNew) EmptySlot(pokemon, state.editor, state.exchange, dialogs, modifier)
        else PokemonCard(pokemon, state.editor, state.boxes, alone, modifier)

    /** With everything that is always in reach. */
    @Composable
    private fun MainBar(title: String, onBack: (() -> Unit)? = null) {
        val about = if (save.dirty) "Not exported yet" else listOf(save.trainerName, save.playTime).filter(String::isNotBlank).joinToString()
        TopBar(title, about, highlight = save.dirty, onBack) {
            Undo()
            IconButton(state::redo, Modifier.padding(end = 4.dp), enabled = save.canRedo) { Icon(Icons.Redo, "Redo") }
            ActionButton("Export", { state.export(dialogs.exportSave) }, weight = Weight.Main, icon = Icons.Export, enabled = enabled)
        }
    }

    @Composable
    private fun Undo() = IconButton(state::undo, enabled = state.canUndo) { Icon(Icons.Undo, "Undo") }

    private companion object {
        /** The editors that are used most often. */
        val IN_BAR = listOf("items", "trainer")
    }
}
