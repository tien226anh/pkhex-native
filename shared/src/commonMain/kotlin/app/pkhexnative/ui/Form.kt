package app.pkhexnative.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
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
    section.table?.let { item("table $index") { Table(it, state) } }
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

@Composable
private fun Table(table: FormTable, state: FormState) = Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
    val labelWeight = when (table.rows.maxOfOrNull { it.label.length } ?: 0) {
        in 0..2 -> 0.3f
        in 3..8 -> 1.3f
        else -> 2.6f
    }
    val weights = table.columns.indices.map { column ->
        if (table.rows.any { it.cells[column]?.kind == FormField.CHOICE }) 3f else 1f
    }
    // Every cell has its own name for screen readers.
    TableRow("", labelWeight, Modifier.clearAndSetSemantics {}) {
        table.columns.forEachIndexed { column, title ->
            Text(title, Modifier.weight(weights[column]), style = MaterialTheme.typography.labelSmall, textAlign = TextAlign.Center, maxLines = 1)
        }
    }
    table.rows.forEach { row ->
        TableRow(row.label, labelWeight) {
            row.cells.forEachIndexed { column, cell ->
                val modifier = Modifier.weight(weights[column])
                if (cell == null) Spacer(modifier) else Cell(cell, state, modifier)
            }
        }
    }
}

@Composable
private fun TableRow(label: String, labelWeight: Float, modifier: Modifier = Modifier, cells: @Composable RowScope.() -> Unit) =
    Row(modifier.fillMaxWidth(), Arrangement.spacedBy(4.dp), Alignment.CenterVertically) {
        Text(label, Modifier.weight(labelWeight), style = MaterialTheme.typography.bodyMedium, maxLines = 1, overflow = TextOverflow.Ellipsis)
        cells()
    }
