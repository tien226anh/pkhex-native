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
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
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
import kotlinx.serialization.json.contentOrNull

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

/**
 * How much room a form has. Short fields share a line, if the longest of them fits.
 *
 * @param fontScale how much larger than normal the user wants text
 */
class FormSpace(val width: Dp, private val fontScale: Float) {
    private val columns = when {
        width < 270.dp -> 1
        width < 620.dp -> 2
        else -> 3
    }
    private val column = (width - GAP * (columns - 1)) / columns

    /** Puts fields that follow each other in lines. */
    internal fun lines(fields: List<FormField>): List<List<FormField>> {
        val lines = mutableListOf<MutableList<FormField>>()
        var open = false // whether another short field fits in the last line
        for (field in fields) {
            val short = columns > 1 && field.isShort()
            if (short && open && lines.last().size < columns) lines.last() += field else lines += mutableListOf(field)
            open = short
        }
        return lines
    }

    /** A single field may take the whole line, unless that makes it very wide. */
    internal fun fills(line: List<FormField>) = columns < 3 || !line.first().isShort()
    internal val perLine get() = columns

    private fun FormField.isShort(): Boolean {
        val room = (column - 32.dp).value / fontScale // inside the field
        val picture = if (picture == null) 0f else 34f
        val remark = maxOf(if (kind == FormField.CHOICE) 0 else display?.length ?: 0, mark?.length ?: 0) * 6.8f
        fun title() = label.length * 6.4f <= room
        fun remarkFits() = remark <= room * 1.7f // in two lines
        return when (kind) {
            FormField.INT, FormField.HEX, FormField.DATE, FormField.TIME -> title() && remarkFits()
            FormField.INFO -> title() && remarkFits() && max == null && (value?.contentOrNull?.length
                ?: 0) * CHARACTER <= room

            FormField.TEXT -> {
                val symbols = if (characters == null) 0f else 36f
                title() && remarkFits() && (maxLength ?: Int.MAX_VALUE).coerceAtLeast(
                    value?.contentOrNull?.length ?: 0
                ) * CHARACTER <= room - symbols
            }

            FormField.CHOICE -> title() && remarkFits() && (display?.length ?: 0) * CHARACTER <= room - 22 - picture
            FormField.BOOL -> {
                val beside = room - 54
                label.length * CHARACTER <= beside * 1.7f && label.split(' ')
                    .maxOf { it.length } * CHARACTER <= beside && remark <= beside * 1.7f
            }
            // Two links in a line are only clear if they have some space.
            FormField.PAGE -> column >= 240.dp && label.length * CHARACTER <= room - 22 - picture && remark <= (room - 22 - picture) * 1.7f
            else -> false
        }
    }

    internal companion object {
        val GAP = 8.dp

        /** About how wide a character is. */
        const val CHARACTER = 8.2f
    }
}

/** A list with a form in it, which knows how much room there is. */
@Composable
fun FormList(
    modifier: Modifier,
    state: LazyListState = rememberLazyListState(),
    content: LazyListScope.(FormSpace) -> Unit
) = BoxWithConstraints(modifier) {
    val space = FormSpace(maxWidth - 32.dp, LocalDensity.current.fontScale)
    LazyColumn(
        Modifier.fillMaxSize(),
        state,
        PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(FormSpace.GAP)
    ) { content(space) }
}

/** Draws the sections of a page. Pages can have hundreds of fields, so they belong in a lazy list. */
fun LazyListScope.form(page: FormPage, state: FormState, space: FormSpace) =
    page.sections.forEachIndexed { index, section ->
        if (section.title.isNotEmpty()) {
            item("title $index") { Heading(section.title, Modifier.padding(top = if (index == 0) 0.dp else 12.dp)) }
        }
        section.table?.takeIf { it.rows.isNotEmpty() }?.let { table(it, "table $index", state, space) }
        items(space.lines(section.fields), key = { it.first().id }) { line -> Line(line, state, space) }
        section.text?.let { lines ->
            item("text $index") {
                SelectionContainer {
                    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                        lines.forEach {
                            Text(
                                it,
                                style = MaterialTheme.typography.bodyMedium
                            )
                        }
                    }
                }
            }
        }
        if (section.actions.isNotEmpty()) {
            item("actions $index") {
                ActionRow(section.actions.map { action ->
                    Action(
                        action.label,
                        action.icon,
                        !action.disabled
                    ) { state.run(action) }
                })
            }
        }
    }

private val FormAction.icon
    get() = when (file) {
        FormAction.IMPORT, FormAction.PICTURE, FormAction.COLOR_PICTURE -> Icons.Import
        FormAction.EXPORT -> Icons.Export
        else -> null
    }

@Composable
private fun Line(fields: List<FormField>, state: FormState, space: FormSpace) =
    Row(horizontalArrangement = Arrangement.spacedBy(FormSpace.GAP)) {
        fields.forEach { field -> key(field.id) { Field(field, state, Modifier.weight(1f)) } }
        if (!space.fills(fields)) repeat(space.perLine - fields.size) { Spacer(Modifier.weight(1f)) }
    }

/** Rows are items of their own, because there can be hundreds. */
private fun LazyListScope.table(table: FormTable, key: String, state: FormState, space: FormSpace) {
    val layout = TableLayout(table, space)
    // Every cell has its own name for screen readers.
    item(key) {
        TableRow(null, layout, Modifier.clearAndSetSemantics {}) {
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
        TableRow(row, layout) {
            row.cells.forEachIndexed { column, cell ->
                val modifier = Modifier.weight(layout.columns[column])
                if (cell == null) Spacer(modifier) else Cell(cell, state, modifier, steps = column == layout.steps)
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
            val colors = MaterialTheme.colorScheme
            val [sign, meaning, color] = when (row?.trend) {
                FormRow.UP -> Triple(" +", ", raised", colors.error) // as in the games
                FormRow.DOWN -> Triple(" −", ", lowered", colors.primary)
                else -> Triple("", "", colors.onSurface)
            }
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

/** Draws a picture by its folder and name. Without one it leaves the space empty, so that rows stay aligned. */
@Composable
internal fun Picture(path: String?, modifier: Modifier = Modifier.size(32.dp)) = Box(modifier) {
    val kind = SpriteKind.entries.firstOrNull { it.folder == path?.substringBefore('/') }
    if (path != null && kind != null) Sprite(kind, path.substringAfter('/'), Modifier.fillMaxSize())
}
