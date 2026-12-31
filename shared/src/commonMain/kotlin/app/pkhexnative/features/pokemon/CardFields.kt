package app.pkhexnative.features.pokemon

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.LocalMinimumInteractiveComponentSize
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Slider
import androidx.compose.material3.SliderDefaults
import androidx.compose.material3.SliderState
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.compositeOver
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.error
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.pkhexnative.core.FormField
import app.pkhexnative.core.FormPage
import app.pkhexnative.core.FormRow
import app.pkhexnative.core.FormTable
import app.pkhexnative.ui.Choosing
import app.pkhexnative.ui.FormState
import app.pkhexnative.ui.Heading
import app.pkhexnative.ui.Meter
import app.pkhexnative.ui.TextBox
import app.pkhexnative.ui.TypeColors
import app.pkhexnative.ui.Wrong
import app.pkhexnative.ui.dotted
import app.pkhexnative.ui.meanings
import app.pkhexnative.ui.outlineIf
import app.pkhexnative.ui.trend
import kotlin.math.roundToInt
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.longOrNull

/** Finds the fields of the card by their names. What a game does not have is missing. */
class CardFields(page: FormPage) {
    private val fields = page.sections.flatMap { it.fields }.associateBy { it.id }

    operator fun get(id: String): FormField? = fields[id]

    val facts = listOfNotNull(fields["nature"], fields["ability"], fields["item"], fields["species"])
    val evTotal = fields["evTotal"]
    val stats = page.sections.firstOrNull { it.title == "Stats" }?.table
    val moves = page.sections.firstOrNull { it.title == "Moves" }?.table
}

/** Text that looks as if it can be tapped. */
@Composable
internal fun TappableText(text: String, style: TextStyle, modifier: Modifier = Modifier) = Text(
    text, modifier.dotted(MaterialTheme.colorScheme.onSurfaceVariant),
    style = style.copy(fontWeight = FontWeight.SemiBold), maxLines = 1, overflow = TextOverflow.Ellipsis,
)

// Stats

private class StatColumn(val index: Int, val title: String)

@Composable
internal fun Stats(card: CardFields, state: EditorState, wide: Boolean, modifier: Modifier) {
    val table = card.stats ?: return
    // EVs first, because they are changed most often.
    val columns = table.columns.mapIndexed(::StatColumn).drop(1).sortedBy { it.title == "IV" }
    var shown by rememberSaveable { mutableStateOf("") }
    val column = columns.firstOrNull { it.title == shown } ?: columns.first()
    Column(modifier.fillMaxWidth()) {
        Row(Modifier.padding(bottom = 2.dp), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) {
            Heading("Stats")
            val total = card.evTotal
            Text(
                total?.let { "${it.value?.content} of ${it.max} EVs used" }.orEmpty(),
                Modifier.weight(1f),
                if (total?.mark != null) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurfaceVariant,
                style = MaterialTheme.typography.bodySmall,
            )
            Switch(columns.map { it.title }, column.title) { shown = it }
        }
        table.rows.forEach { Stat(it, column.index, card.evTotal.takeIf { column.title == "EV" }, state, wide) }
    }
}

/** Chooses what the sliders change. */
@Composable
private fun Switch(titles: List<String>, chosen: String, onChoose: (String) -> Unit) = Row(
    Modifier.clip(MaterialTheme.shapes.small).background(MaterialTheme.colorScheme.surfaceContainerHighest).selectableGroup().padding(2.dp),
) {
    titles.forEach { title ->
        val isChosen = title == chosen
        Box(
            Modifier.clip(MaterialTheme.shapes.small).background(if (isChosen) MaterialTheme.colorScheme.primaryContainer else Color.Transparent)
                .selectable(isChosen, role = Role.Tab) { onChoose(title) }.heightIn(min = 36.dp).padding(horizontal = 13.dp),
            Alignment.Center,
        ) {
            Text(
                "${title}s",
                color = if (isChosen) MaterialTheme.colorScheme.onSurface else MaterialTheme.colorScheme.onSurfaceVariant,
                style = MaterialTheme.typography.labelLarge,
            )
        }
    }
}

/** The name of a stat, what it adds up to, and the slider and the number that change it. */
@Composable
private fun Stat(row: FormRow, column: Int, evTotal: FormField?, state: EditorState, wide: Boolean) = Column {
    val field = row.cells[column]
    val total = row.cells[0]
    Row(Modifier.fillMaxWidth().heightIn(min = 38.dp), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) {
        val [sign, meaning, color] = trend(row.trend)
        Text(
            row.label + sign, Modifier.weight(if (wide) 1.1f else 1.35f).semantics { contentDescription = row.label + meaning },
            color, style = MaterialTheme.typography.bodyMedium, maxLines = 1, overflow = TextOverflow.Ellipsis,
            autoSize = TextAutoSize.StepBased(10.sp, MaterialTheme.typography.bodyMedium.fontSize),
        )
        Text(
            total?.value?.content.orEmpty(),
            Modifier.weight(0.6f).semantics { contentDescription = "${total?.label} ${total?.value?.content}" },
            fontWeight = FontWeight.SemiBold,
            style = MaterialTheme.typography.bodyLarge,
            textAlign = TextAlign.End,
            maxLines = 1,
        )
        if (wide && total?.max != null) Meter(total.value?.longOrNull ?: 0, total.max, Modifier.weight(1.5f))
        if (field == null) {
            Spacer(Modifier.weight(if (wide) 2f else 3f))
            Spacer(Modifier.width(NUMBER))
        } else {
            CompositionLocalProvider(LocalMinimumInteractiveComponentSize provides 36.dp) {
                StatSlider(field, evTotal, state, Modifier.weight(if (wide) 2f else 3f))
            }
            TextBox(field, state.card, TextAlign.Center, Modifier.width(NUMBER))
        }
    }
    if (field != null) Wrong(state.card.problem(field) ?: field.mark)
}

/** Shows what comes out while it moves, and stores it when the user lets go. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun StatSlider(field: FormField, evTotal: FormField?, state: EditorState, modifier: Modifier) {
    val max = field.max ?: return Spacer(modifier)
    val value = field.value?.longOrNull ?: 0
    var position by remember(field.id) { mutableStateOf<Long?>(null) }
    // The other stats leave this much. Typing can go beyond it.
    val limit = evTotal?.let { total -> (total.max ?: Long.MAX_VALUE) - ((total.value?.longOrNull ?: 0) - value) } ?: max
    val step = if (max > 200) max / 63 else 1
    val colors = MaterialTheme.colorScheme
    val slider = remember(field.id, max) { SliderState(value.toFloat(), trackRange = 0f..max.toFloat()) }
    SideEffect { slider.value = (position ?: value).toFloat() }
    Slider(
        slider,
        { moved ->
            val rounded = if (moved >= max) max else (moved / step).roundToInt() * step
            val next = rounded.coerceAtMost(limit.coerceAtLeast(0)).coerceAtMost(max)
            if (next != (position ?: value)) state.preview(field, JsonPrimitive(next))
            position = next
        },
        modifier.semantics {
            contentDescription = field.label
            stateDescription = "${position ?: value}"
        },
        enabled = !field.disabled,
        onValueChangeFinished = {
            position?.let { state.drop(field, JsonPrimitive(it)) }
            position = null
        },
        // The slider is as high as this, and so is the part that can be touched.
        thumb = {
            Box(Modifier.height(36.dp), Alignment.Center) {
                Box(Modifier.size(18.dp).clip(CircleShape).background(if (field.disabled) colors.outline else colors.primary))
            }
        },
        track = {
            SliderDefaults.Track(
                it, Modifier.height(5.dp), enabled = !field.disabled, thumbTrackGapSize = 0.dp, drawStopIndicator = null,
                colors = SliderDefaults.colors(activeTrackColor = colors.primary, inactiveTrackColor = colors.outlineVariant),
            )
        },
    )
}

// Moves

/** The moves on the colours of their types. */
@Composable
internal fun Moves(table: FormTable, state: FormState, modifier: Modifier) = Column(modifier, Arrangement.spacedBy(8.dp)) {
    Heading("Moves")
    table.rows.chunked(2).forEach { pair ->
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            pair.forEach { row -> row.cells.firstOrNull()?.let { Move(it, row.picture, state, Modifier.weight(1f)) } }
        }
    }
}

@Composable
private fun Move(field: FormField, type: String?, state: FormState, modifier: Modifier) = Choosing(field, state) { choose ->
    val color = type?.substringAfter('/')?.toIntOrNull()?.let { TypeColors[it] }
    val panel = MaterialTheme.colorScheme.surfaceContainerLow
    val wrong = state.problem(field) ?: field.mark
    Row(
        modifier.clip(MaterialTheme.shapes.small)
            .background(color?.copy(alpha = MaterialTheme.meanings.typeTint)?.compositeOver(panel) ?: MaterialTheme.colorScheme.surfaceContainerHighest)
            .outlineIf(wrong != null).clickable(!field.disabled, role = Role.DropdownList, onClick = choose)
            .semantics(mergeDescendants = true) {
                contentDescription = field.label
                if (wrong != null) error(wrong)
            }
            .heightIn(min = 46.dp).padding(horizontal = 12.dp, vertical = 4.dp),
        Arrangement.spacedBy(9.dp),
        Alignment.CenterVertically,
    ) {
        Box(Modifier.size(12.dp).clip(CircleShape).background(color ?: MaterialTheme.colorScheme.outline))
        Column {
            Text(
                field.display.orEmpty().ifEmpty { "None" }, style = MaterialTheme.typography.bodyLarge, fontWeight = FontWeight.SemiBold,
                maxLines = 1, overflow = TextOverflow.Ellipsis,
            )
            Wrong(wrong, maxLines = 2)
        }
    }
}

private val NUMBER = 52.dp
