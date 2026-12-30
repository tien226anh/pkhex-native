package app.pkhexnative.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.pkhexnative.core.FormAction
import app.pkhexnative.core.FormField
import app.pkhexnative.core.FormOption
import app.pkhexnative.core.FormPage
import app.pkhexnative.core.FormTable
import kotlinx.serialization.json.JsonElement

/** What a form shows and what happens when it is changed. */
interface FormState {
    /** The text in a field, which may not be applied yet. */
    fun text(field: FormField): String

    /** Why the text in a field was not accepted. */
    fun problem(field: FormField): String?

    fun type(field: FormField, text: String)

    /** Applies what was typed. */
    fun finishTyping()

    fun set(field: FormField, value: JsonElement)

    fun run(action: FormAction)

    fun showPage(id: String)

    /** The options of a choice, or null until [loadOptions] has fetched them. */
    fun options(field: FormField): FormOptions?

    fun loadOptions(field: FormField)
}

/** [recommended] options come first in the list and carry [recommendedLabel]. */
class FormOptions(val options: List<FormOption>, val recommended: Set<Int> = emptySet(), val recommendedLabel: String = "")

/** Draws the sections of a page. Pages can have hundreds of fields, so they belong in a lazy list. */
fun LazyListScope.form(page: FormPage, state: FormState) = page.sections.forEachIndexed { index, section ->
    if (section.title.isNotEmpty()) {
        item("title $index") {
            Text(section.title, Modifier.padding(top = 12.dp).semantics { heading() }, style = MaterialTheme.typography.titleMedium)
        }
    }
    section.table?.takeIf { it.rows.isNotEmpty() }?.let { table(it, "table $index", state) }
    items(section.fields, key = { it.id }) { Field(it, state, Modifier.fillMaxWidth()) }
    section.text?.let { lines ->
        item("text $index") { SelectionContainer { Text(lines.joinToString("\n")) } }
    }
    if (section.actions.isNotEmpty()) item("actions $index") { Actions(section.actions, state) }
}

@Composable
private fun Actions(actions: List<FormAction>, state: FormState) = FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
    actions.forEach { action ->
        OutlinedButton({ state.run(action) }, enabled = !action.disabled) { Text(action.label) }
    }
}

/** Rows are items of their own, because there can be hundreds. */
private fun LazyListScope.table(table: FormTable, key: String, state: FormState) {
    val layout = TableLayout(table)
    // Every cell has its own name for screen readers.
    item(key) {
        TableRow("", null, layout, Modifier.clearAndSetSemantics {}) {
            table.columns.forEachIndexed { column, title ->
                val style = MaterialTheme.typography.labelSmall
                Text(
                    title,
                    Modifier.weight(layout.columns[column]),
                    style = style,
                    textAlign = TextAlign.Center,
                    maxLines = 1,
                    autoSize = TextAutoSize.StepBased(minFontSize = 8.sp, maxFontSize = style.fontSize), // rather than cut off
                )
            }
        }
    }
    itemsIndexed(table.rows, key = { index, _ -> "$key row $index" }) { _, row ->
        TableRow(row.label, row.picture, layout) {
            row.cells.forEachIndexed { column, cell ->
                val modifier = Modifier.weight(layout.columns[column])
                if (cell == null) Spacer(modifier) else Cell(cell, state, modifier)
            }
        }
    }
}

/** The widths of the columns as parts of the whole. */
private class TableLayout(table: FormTable) {
    val hasPictures = table.rows.any { it.picture != null }

    val label = when (table.rows.maxOfOrNull { it.label.length } ?: 0) {
        0 -> 0f
        in 1..2 -> 0.3f
        in 3..8 -> 1.3f
        else -> 2.6f
    }

    val columns = table.columns.indices.map { column ->
        if (table.rows.any { it.cells[column]?.kind == FormField.CHOICE }) 3f else 1f
    }
}

@Composable
private fun TableRow(label: String, picture: String?, layout: TableLayout, modifier: Modifier = Modifier, cells: @Composable RowScope.() -> Unit) =
    Row(modifier.fillMaxWidth(), Arrangement.spacedBy(4.dp), Alignment.CenterVertically) {
        if (layout.hasPictures) Picture(picture)
        if (layout.label > 0) {
            Text(label, Modifier.weight(layout.label), style = MaterialTheme.typography.bodyMedium, maxLines = 2, overflow = TextOverflow.Ellipsis)
        }
        cells()
    }

/** Draws a picture by its folder and name. Without one it leaves the space empty, so that rows stay aligned. */
@Composable
internal fun Picture(path: String?) = Box(Modifier.size(32.dp)) {
    val kind = SpriteKind.entries.firstOrNull { it.folder == path?.substringBefore('/') }
    if (path != null && kind != null) Sprite(kind, path.substringAfter('/'), Modifier.fillMaxSize())
}
