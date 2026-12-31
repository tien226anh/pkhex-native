package app.pkhexnative.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.pkhexnative.core.FormAction
import app.pkhexnative.core.FormField
import app.pkhexnative.core.FormOption
import app.pkhexnative.core.FormPage
import app.pkhexnative.core.FormRow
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
class FormOptions(
    val options: List<FormOption>,
    val recommended: Set<Int> = emptySet(),
    val recommendedLabel: String = ""
)

/** How much room a form has. */
class FormSpace(val width: Dp) {
    /** The width of all values, so that they are below each other. */
    val value = (width * 0.5f).coerceAtMost(300.dp)
}

/** A list with a form in it, which knows how much room there is. */
@Composable
fun FormList(
    modifier: Modifier,
    state: LazyListState = rememberLazyListState(),
    content: LazyListScope.(FormSpace) -> Unit
) = BoxWithConstraints(modifier) {
    val space = FormSpace(maxWidth - 32.dp)
    LazyColumn(Modifier.fillMaxSize(), state, PaddingValues(horizontal = 16.dp, vertical = 10.dp)) { content(space) }
}

/** Draws the sections of a page. Pages can have hundreds of fields, so they belong in a lazy list. [modifier] is for each item. */
fun LazyListScope.form(page: FormPage, state: FormState, space: FormSpace, modifier: Modifier = Modifier) =
    page.sections.forEachIndexed { index, section ->
        if (section.title.isNotEmpty()) {
            item("title $index") { Heading(section.title, modifier.padding(top = if (index == 0) 4.dp else 18.dp, bottom = 4.dp)) }
        }
        section.table?.takeIf { it.rows.isNotEmpty() }?.let { table(it, "table $index", state, space, modifier) }
        itemsIndexed(section.fields, key = { _, field -> "field ${field.id}" }) { line, field ->
            Column(modifier) {
                if (line > 0) HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
                Field(field, state, space)
            }
        }
        section.text?.let { lines ->
            item("text $index") {
                SelectionContainer(modifier.padding(vertical = 4.dp)) {
                    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                        lines.forEach { Text(it, style = MaterialTheme.typography.bodyMedium) }
                    }
                }
            }
        }
        if (section.actions.isNotEmpty()) {
            item("actions $index") {
                val actions = section.actions.map { action -> Action(action.label, action.icon, !action.disabled) { state.run(action) } }
                ActionRow(actions, modifier.padding(vertical = 6.dp))
            }
        }
    }

private val FormAction.icon
    get() = when (file) {
        FormAction.IMPORT, FormAction.PICTURE, FormAction.COLOR_PICTURE -> Icons.Import
        FormAction.EXPORT -> Icons.Export
        else -> null
    }

/** Rows are items of their own, because there can be hundreds. */
private fun LazyListScope.table(table: FormTable, key: String, state: FormState, space: FormSpace, modifier: Modifier) {
    val layout = TableLayout(table, space)
    // Every cell has its own name for screen readers.
    item(key) {
        TableRow(null, layout, modifier.clearAndSetSemantics {}) {
            table.columns.forEachIndexed { column, title ->
                val style = MaterialTheme.typography.labelMedium
                Text(
                    title,
                    Modifier.weight(layout.columns[column]),
                    MaterialTheme.colorScheme.onSurfaceVariant,
                    style = style,
                    textAlign = TextAlign.Center,
                    maxLines = if (' ' in title) 2 else 1,
                    autoSize = TextAutoSize.StepBased(
                        minFontSize = 6.sp,
                        maxFontSize = style.fontSize
                    ), // rather than cut off
                )
            }
        }
    }
    itemsIndexed(table.rows, key = { index, _ -> "$key row $index" }) { _, row ->
        TableRow(row, layout, modifier.padding(vertical = 3.dp)) {
            row.cells.forEachIndexed { column, cell ->
                val width = Modifier.weight(layout.columns[column])
                if (cell == null) Spacer(width) else Cell(cell, state, width, steps = column == layout.steps)
            }
        }
    }
}

/** The widths of the columns as parts of the whole. */
private class TableLayout(table: FormTable, space: FormSpace) {
    val hasPictures = table.rows.any { it.picture != null }

    val label = when (table.rows.maxOfOrNull { row -> row.label.length + if (row.trend == null) 0 else 2 } ?: 0) {
        0 -> 0f
        in 1..2 -> 0.3f
        in 3..10 -> 1.6f
        else -> 2.6f
    }

    /** The column of numbers with buttons that change them by one, if there is a single one and it has the room. */
    val steps = table.columns.indices.singleOrNull { column ->
        table.rows.mapNotNull { it.cells[column] }.let { cells -> cells.isNotEmpty() && cells.all { it.kind == FormField.INT } }
    }?.takeIf { column ->
        val others = table.columns.indices.filter { it != column }.map { weight(table, it) }.sum() + label
        val beside = table.columns.size - 1 + if (label > 0) 1 else 0
        val room = space.width - (if (hasPictures) 38.dp else 0.dp) - 6.dp * beside
        room * (WITH_STEPS / (WITH_STEPS + others)) >= 112.dp
    }

    val columns = table.columns.indices.map { if (it == steps) WITH_STEPS else weight(table, it) }

    private fun weight(table: FormTable, column: Int): Float {
        val cells = table.rows.map { it.cells[column] }
        return when {
            cells.any { it?.kind == FormField.CHOICE } -> 3f
            cells.any { it?.kind == FormField.INFO && it.max != null } -> 1.6f
            else -> 1f
        }
    }

    private companion object {
        const val WITH_STEPS = 2f
    }
}

@Composable
private fun TableRow(
    row: FormRow?,
    layout: TableLayout,
    modifier: Modifier = Modifier,
    cells: @Composable RowScope.() -> Unit
) =
    Row(modifier.fillMaxWidth(), Arrangement.spacedBy(6.dp), Alignment.CenterVertically) {
        if (layout.hasPictures) Picture(row?.picture)
        if (layout.label > 0) {
            val [sign, meaning, color] = trend(row?.trend)
            Text(
                row?.label.orEmpty() + sign,
                Modifier.weight(layout.label).then(if (sign.isEmpty()) Modifier else Modifier.semantics {
                    contentDescription = row?.label + meaning
                }),
                color, style = MaterialTheme.typography.bodyMedium, maxLines = 3, overflow = TextOverflow.Ellipsis,
            )
        }
        cells()
    }

/** The sign, the meaning for screen readers and the colour of what raises or lowers a row, as in the games. */
@Composable
internal fun trend(trend: String?): Triple<String, String, Color> {
    val colors = MaterialTheme.colorScheme
    return when (trend) {
        FormRow.UP -> Triple(" +", ", raised", colors.error)
        FormRow.DOWN -> Triple(" −", ", lowered", colors.primary)
        else -> Triple("", "", colors.onSurface)
    }
}

/** Draws a picture by its folder and name. Without one it leaves the space empty, so that rows stay aligned. */
@Composable
internal fun Picture(path: String?, modifier: Modifier = Modifier.size(32.dp)) = Box(modifier) {
    val kind = SpriteKind.entries.firstOrNull { it.folder == path?.substringBefore('/') }
    if (path != null && kind != null) Sprite(kind, path.substringAfter('/'), Modifier.fillMaxSize())
}
