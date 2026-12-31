package app.pkhexnative.features.forms

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import app.pkhexnative.SystemDialogs
import app.pkhexnative.core.FormAction
import app.pkhexnative.core.PageView
import app.pkhexnative.core.SaveEditorPage
import app.pkhexnative.ui.ActionButton
import app.pkhexnative.ui.FormList
import app.pkhexnative.ui.FormState
import app.pkhexnative.ui.PageTabs
import app.pkhexnative.ui.PageTitle
import app.pkhexnative.ui.Panel
import app.pkhexnative.ui.SearchField
import app.pkhexnative.ui.form
import kotlinx.coroutines.delay

/**
 * Draws any save editor.
 *
 * @param titled whether to show its name, for when nothing around it does
 */
@Composable
fun SaveEditorScreen(editor: SaveEditorPage, state: SaveEditorState, dialogs: SystemDialogs, titled: Boolean, modifier: Modifier = Modifier) {
    val form = remember(state, dialogs) { WithFiles(state, dialogs) }
    val page = editor.page
    Box(modifier, Alignment.TopCenter) {
        // Lines that are too long are hard to follow.
        Column(Modifier.widthIn(max = 760.dp).fillMaxHeight()) {
            if (titled) Column(Modifier.padding(start = 16.dp, end = 16.dp, bottom = 10.dp)) {
                Text(editor.title, Modifier.semantics { heading() }, style = MaterialTheme.typography.headlineSmall)
                state.available.editors.firstOrNull { it.id == editor.editor }?.let {
                    Text(it.about, color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.bodyMedium)
                }
            }
            Panel(Modifier.weight(1f).fillMaxWidth()) {
                if (editor.pages.size > 1) PageTabs(editor.pages, state.tab, state::showPage)
                // Pages keep their position while the user looks at another one.
                rememberSaveableStateHolder().SaveableStateProvider("${editor.editor} ${page.id}") {
                    FormList(Modifier.weight(1f).fillMaxWidth()) { space ->
                        if (page.parent != null) {
                            // A page without tabs beside it is known by the name of the editor.
                            val parent = if (editor.pages.size == 1) editor.title else editor.pages.firstOrNull { it.id == page.parent }?.title
                            item("page title") { PageTitle(page.title.orEmpty(), parent) { state.back() } }
                        }
                        page.found?.let { found ->
                            if (found > PageView.STEP / 5 || state.search.isNotEmpty()) item("search") { Search(state, found) }
                        }
                        form(page, form, space)
                        val shown = page.found?.minus(state.limit) ?: 0
                        if (shown > 0) item("more") { ActionButton("Show more ($shown left)", state::showMore, Modifier.padding(vertical = 8.dp)) }
                    }
                }
            }
        }
    }
}

/** Adds the system's dialogs to the actions that need a file. */
private class WithFiles(private val state: SaveEditorState, private val dialogs: SystemDialogs) : FormState by state.form {
    override fun run(action: FormAction) = when (action.file) {
        FormAction.IMPORT -> dialogs.chooseFile { state.import(action, it) }
        FormAction.PICTURE, FormAction.COLOR_PICTURE -> dialogs.choosePicture { state.import(action, it) }
        FormAction.EXPORT -> state.export(action, dialogs.saveFile)
        FormAction.PLAY -> state.play(action)
        else -> state.form.run(action)
    }
}

@Composable
private fun Search(state: SaveEditorState, found: Int) {
    LaunchedEffect(state.search) {
        delay(250) // until the user stops typing
        state.applySearch()
    }
    SearchField(state.search, state::typeSearch, Modifier.padding(vertical = 4.dp), help = if (found == 0) "Nothing found" else "$found found")
}
