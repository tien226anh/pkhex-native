package app.pkhexnative.features.forms

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.navigationevent.NavigationEventInfo
import androidx.navigationevent.compose.NavigationBackHandler
import androidx.navigationevent.compose.rememberNavigationEventState
import app.pkhexnative.SystemDialogs
import app.pkhexnative.core.FormAction
import app.pkhexnative.core.PageView
import app.pkhexnative.core.SaveEditorPage
import app.pkhexnative.ui.ActionButton
import app.pkhexnative.ui.FormList
import app.pkhexnative.ui.FormState
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.PageTabs
import app.pkhexnative.ui.PageTitle
import app.pkhexnative.ui.SearchField
import app.pkhexnative.ui.Weight
import app.pkhexnative.ui.form
import kotlinx.coroutines.delay

/** Draws any save editor. It takes the whole window, so nothing else can change the save meanwhile. */
@Composable
fun SaveEditorScreen(
    editor: SaveEditorPage,
    state: SaveEditorState,
    dialogs: SystemDialogs,
    enabled: Boolean,
    modifier: Modifier = Modifier
) {
    NavigationBackHandler(rememberNavigationEventState(NavigationEventInfo.None), onBackCompleted = state::back)
    val form = remember(state, dialogs) { WithFiles(state, dialogs) }
    val page = editor.page
    Box(modifier, Alignment.TopCenter) {
        // Lines that are too long are hard to follow.
        Column(Modifier.widthIn(max = 860.dp).fillMaxHeight()) {
            Header(editor, state, enabled)
            Surface(Modifier.weight(1f).fillMaxWidth(), PANEL, MaterialTheme.colorScheme.surfaceContainerLow) {
                Column {
                    if (editor.pages.size > 1) PageTabs(editor.pages, state.tab, state::showPage)
                    // Pages keep their position while the user looks at another one.
                    rememberSaveableStateHolder().SaveableStateProvider(page.id) {
                        FormList(Modifier.weight(1f).fillMaxWidth()) { space ->
                            if (page.parent != null) {
                                // A page without tabs beside it is known by the name of the editor.
                                val parent =
                                    if (editor.pages.size == 1) editor.title else editor.pages.firstOrNull { it.id == page.parent }?.title
                                item("page title") { PageTitle(page.title.orEmpty(), parent, state::back) }
                            }
                            page.found?.let { found ->
                                if (found > PageView.STEP / 5 || state.search.isNotEmpty()) item("search") {
                                    Search(
                                        state,
                                        found
                                    )
                                }
                            }
                            form(page, form, space)
                            val shown = page.found?.minus(state.limit) ?: 0
                            if (shown > 0) item("more") { ActionButton("Show more ($shown left)", state::showMore) }
                        }
                    }
                }
            }
        }
    }
}

/** Adds the system's dialogs to the actions that need a file. */
private class WithFiles(private val state: SaveEditorState, private val dialogs: SystemDialogs) : FormState by state {
    override fun run(action: FormAction) = when (action.file) {
        FormAction.IMPORT -> dialogs.chooseFile { state.import(action, it) }
        FormAction.PICTURE, FormAction.COLOR_PICTURE -> dialogs.choosePicture { state.import(action, it) }
        FormAction.EXPORT -> state.export(action, dialogs.saveFile)
        FormAction.PLAY -> state.play(action)
        else -> state.run(action)
    }
}

@Composable
private fun Header(editor: SaveEditorPage, state: SaveEditorState, enabled: Boolean) = Row(
    Modifier.padding(start = 4.dp, end = 16.dp, top = 8.dp, bottom = 8.dp),
    Arrangement.spacedBy(8.dp),
    Alignment.CenterVertically,
) {
    IconButton(state::close) { Icon(Icons.Previous, "Close") }
    Column(Modifier.weight(1f)) {
        Text(
            editor.title,
            Modifier.semantics { heading() },
            style = MaterialTheme.typography.titleLarge,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
            autoSize = TextAutoSize.StepBased(14.sp, MaterialTheme.typography.titleLarge.fontSize),
        )
        if (state.hasChanges) Text(
            "Edited",
            color = MaterialTheme.colorScheme.tertiary,
            style = MaterialTheme.typography.bodySmall
        )
    }
    ActionButton(
        "Apply",
        state::commit,
        weight = Weight.Main,
        icon = Icons.Check,
        enabled = enabled && state.hasChanges
    )
}

@Composable
private fun Search(state: SaveEditorState, found: Int) {
    LaunchedEffect(state.search) {
        delay(250) // until the user stops typing
        state.applySearch()
    }
    SearchField(state.search, state::typeSearch, help = if (found == 0) "Nothing found" else "$found found")
}

private val PANEL = RoundedCornerShape(topStart = 16.dp, topEnd = 16.dp)
