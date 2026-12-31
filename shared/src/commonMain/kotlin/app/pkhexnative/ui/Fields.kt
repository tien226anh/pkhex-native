package app.pkhexnative.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.material3.Checkbox
import androidx.compose.material3.DatePicker
import androidx.compose.material3.DatePickerDialog
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.rememberDatePickerState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.scale
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.error
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.FormField
import kotlin.time.Instant
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.booleanOrNull
import kotlinx.serialization.json.contentOrNull
import kotlinx.serialization.json.intOrNull

@Composable
fun Field(field: FormField, state: FormState, modifier: Modifier = Modifier) {
    when (field.kind) {
        FormField.INT, FormField.HEX, FormField.TEXT, FormField.TIME -> TextEntry(field, state, modifier)
        FormField.PAGE -> Link(field, state, modifier)
        FormField.BOOL -> Toggle(field, state, modifier)
        FormField.CHOICE -> Choice(field, state, modifier)
        FormField.DATE -> Date(field, state, modifier)
        FormField.PICTURE -> PictureField(field, state, modifier)
        else -> Info(field, modifier)
    }
}

@Composable
private fun Info(field: FormField, modifier: Modifier) = Column(
    modifier.semantics(mergeDescendants = true) {}.heightIn(min = FIELD_HEIGHT).padding(horizontal = 4.dp, vertical = 8.dp), Arrangement.Center,
) {
    val value = field.value?.contentOrNull.orEmpty()
    val number = value.toLongOrNull()
    if (field.max != null && number != null) {
        Row {
            Text(
                field.label,
                Modifier.weight(1f),
                MaterialTheme.colorScheme.onSurfaceVariant,
                style = MaterialTheme.typography.bodySmall
            )
            Text("$number of ${field.max}", style = MaterialTheme.typography.bodySmall)
        }
        Meter(number, field.max, Modifier.padding(top = 4.dp).fillMaxWidth(), wrong = field.mark != null)
    } else {
        Label(field)
        SelectionContainer { Text(value, style = MaterialTheme.typography.bodyLarge) }
    }
    Remark(field)
}

@Composable
private fun Label(field: FormField) = Text(
    field.label,
    color = MaterialTheme.colorScheme.onSurfaceVariant,
    style = MaterialTheme.typography.bodySmall,
    maxLines = 2,
    overflow = TextOverflow.Ellipsis,
)

/** The explanation and the mark of a field, if it has them. */
@Composable
private fun Remark(field: FormField) {
    if (field.display != null && field.kind != FormField.CHOICE) {
        Text(
            field.display,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            style = MaterialTheme.typography.bodySmall
        )
    }
    if (field.mark != null) Text(
        field.mark,
        color = MaterialTheme.colorScheme.error,
        style = MaterialTheme.typography.bodySmall
    )
}

/** The background of everything that can be changed. */
@Composable
private fun Modifier.field() = clip(MaterialTheme.shapes.small).background(MaterialTheme.colorScheme.surfaceContainerHighest)

@Composable
private fun Modifier.outlineIf(wrong: Boolean) = if (wrong) border(1.5.dp, MaterialTheme.colorScheme.error, MaterialTheme.shapes.small) else this


/** Opens another page. */
@Composable
private fun Link(field: FormField, state: FormState, modifier: Modifier) = Row(
    modifier.field().clickable(!field.disabled) { field.value?.contentOrNull?.let(state::showPage) }
        .heightIn(min = FIELD_HEIGHT).padding(horizontal = FIELD_PADDING, vertical = 8.dp),
    Arrangement.spacedBy(8.dp),
    Alignment.CenterVertically,
) {
    if (field.picture != null) Picture(field.picture)
    Column(Modifier.weight(1f)) {
        Text(field.label, color = faded(field), style = MaterialTheme.typography.bodyLarge)
        Remark(field)
    }
    if (!field.disabled) Icon(
        Icons.Next,
        contentDescription = null,
        Modifier.size(18.dp),
        MaterialTheme.colorScheme.onSurfaceVariant
    )
}

/** The colour of a value, which is paler if it cannot be changed. */
@Composable
private fun faded(field: FormField) =
    if (field.disabled) MaterialTheme.colorScheme.onSurfaceVariant else MaterialTheme.colorScheme.onSurface

@Composable
private fun TextEntry(field: FormField, state: FormState, modifier: Modifier) {
    val problem = state.problem(field)
    val remark = problem ?: listOfNotNull(field.display, field.mark).joinToString(". ").ifEmpty { null }
    var showCharacters by remember { mutableStateOf(false) }
    AppTextField(
        state.text(field),
        { state.type(field, field.clean(it)) },
        field.label,
        modifier.finishTypingOnLeave(state),
        help = remark,
        enabled = !field.disabled,
        isError = problem != null || field.mark != null,
        trailing = field.characters?.let {
            {
                IconButton({ showCharacters = true }) {
                    Icon(
                        Icons.Symbols,
                        "Symbols"
                    )
                }
            }
        },
        keyboardOptions = field.keyboard,
        keyboardActions = leaveOnDone(),
    )
    if (showCharacters && field.characters != null) {
        PickerDialog("Symbols", FormOptions(field.characters), selected = null, { showCharacters = false }) {
            state.type(field, field.clean(state.text(field) + it.toChar()))
            state.finishTyping()
        }
    }
}

/** Applies the text when the user goes to something else. */
@Composable
private fun Modifier.finishTypingOnLeave(state: FormState): Modifier {
    var focused by remember { mutableStateOf(false) }
    return onFocusChanged {
        if (focused && !it.isFocused) state.finishTyping()
        focused = it.isFocused
    }
}

@Composable
private fun leaveOnDone(): KeyboardActions {
    val focus = LocalFocusManager.current
    return KeyboardActions(onDone = { focus.clearFocus() })
}

private val FormField.keyboard
    get() = when (kind) {
        // Number keyboards on phones may lack a minus sign.
        FormField.INT -> KeyboardOptions(
            keyboardType = if ((min ?: 0) < 0) KeyboardType.Text else KeyboardType.Number,
            imeAction = ImeAction.Done
        )

        FormField.HEX -> KeyboardOptions(
            KeyboardCapitalization.Characters,
            autoCorrectEnabled = false,
            KeyboardType.Ascii,
            ImeAction.Done
        )

        else -> KeyboardOptions(autoCorrectEnabled = false, imeAction = ImeAction.Done)
    }

/** Leaves out what the field can never hold. PKHeX.Core checks the rest. */
private fun FormField.clean(text: String) = when (kind) {
    FormField.INT -> text.filterIndexed { i, c -> c in '0'..'9' || c == '-' && i == 0 && (min ?: 0) < 0 }.take(18)
    FormField.TIME -> text.filter { it in '0'..'9' || it == ':' }.take(maxLength ?: Int.MAX_VALUE)
    FormField.HEX -> text.uppercase().filter { it in '0'..'9' || it in 'A'..'F' }.take(maxLength ?: Int.MAX_VALUE)
    else -> text.replace("\n", "").take(maxLength ?: Int.MAX_VALUE)
}

@Composable
private fun Toggle(field: FormField, state: FormState, modifier: Modifier) {
    val on = field.value?.booleanOrNull == true
    Row(
        modifier.field()
            .toggleable(on, enabled = !field.disabled, Role.Switch) { state.set(field, JsonPrimitive(it)) }
            .heightIn(min = FIELD_HEIGHT).padding(start = FIELD_PADDING, end = 8.dp, top = 4.dp, bottom = 4.dp),
        Arrangement.spacedBy(8.dp),
        Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(field.label, color = faded(field), style = MaterialTheme.typography.bodyLarge)
            Remark(field)
        }
        Switch(on, onCheckedChange = null, Modifier.scale(0.85f), enabled = !field.disabled)
    }
}

@Composable
private fun Choice(field: FormField, state: FormState, modifier: Modifier, inTable: Boolean = false) {
    var choosing by remember { mutableStateOf(false) }
    ValueBox(field, field.display.orEmpty(), modifier, inTable) {
        state.loadOptions(field)
        choosing = true
    }
    if (choosing) {
        PickerDialog(field.label, state.options(field), field.value?.intOrNull, { choosing = false }) {
            state.set(
                field,
                JsonPrimitive(it)
            )
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun Date(field: FormField, state: FormState, modifier: Modifier) {
    var choosing by remember { mutableStateOf(false) }
    val date = field.value?.contentOrNull
    ValueBox(field, date ?: "None", modifier) { choosing = true }
    if (choosing) {
        val picker = rememberDatePickerState(
            initialSelectedDateMillis = date?.let { Instant.parse("${it}T00:00:00Z").toEpochMilliseconds() },
            yearRange = 2000..2099, // what the games can store
        )
        DatePickerDialog(
            onDismissRequest = { choosing = false },
            confirmButton = {
                TextButton({
                    choosing = false
                    state.set(
                        field,
                        picker.selectedDateMillis?.let {
                            JsonPrimitive(
                                Instant.fromEpochMilliseconds(it).toString().take(10)
                            )
                        } ?: JsonNull)
                }) { Text("OK") }
            },
            dismissButton = { TextButton({ choosing = false }) { Text("Cancel") } },
        ) { DatePicker(picker) }
    }
}

/** Shows a value that opens a dialog to change it. */
@Composable
private fun ValueBox(
    field: FormField,
    value: String,
    modifier: Modifier,
    inTable: Boolean = false,
    onClick: () -> Unit
) = Row(
    modifier.semantics { if (field.mark != null) error(field.mark) }.field().outlineIf(field.mark != null)
        .clickable(!field.disabled, role = Role.DropdownList, onClick = onClick)
        .heightIn(min = if (inTable) CELL_HEIGHT else FIELD_HEIGHT)
        .padding(horizontal = if (inTable) 8.dp else FIELD_PADDING, vertical = if (inTable) 4.dp else 8.dp),
    Arrangement.spacedBy(6.dp),
    Alignment.CenterVertically,
) {
    if (field.picture != null) Picture(field.picture, Modifier.size(28.dp))
    Column(Modifier.weight(1f)) {
        if (!inTable) Label(field)
        Text(
            value,
            color = faded(field),
            style = MaterialTheme.typography.bodyLarge,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis
        )
        if (!inTable) Remark(field)
    }
    if (!field.disabled) Icon(
        Icons.Down,
        contentDescription = null,
        Modifier.size(if (inTable) 14.dp else 18.dp),
        MaterialTheme.colorScheme.onSurfaceVariant
    )
}

/** A field in a table, where only its value fits. */
@Composable
internal fun Cell(field: FormField, state: FormState, modifier: Modifier, steps: Boolean = false) = Column(
    modifier.heightIn(min = CELL_HEIGHT), Arrangement.Center, Alignment.CenterHorizontally,
) {
    val spoken = Modifier.semantics {
        contentDescription = field.label
        if (field.mark != null) error(field.mark)
    }
    when (field.kind) {
        FormField.INT if steps -> StepCell(field, state, spoken)
        FormField.INT, FormField.HEX, FormField.TEXT, FormField.TIME -> TextCell(field, state, spoken)
        FormField.CHOICE -> Choice(field, state, spoken, inTable = true)
        FormField.BOOL -> Checkbox(
            field.value?.booleanOrNull == true,
            { state.set(field, JsonPrimitive(it)) },
            spoken,
            enabled = !field.disabled
        )

        FormField.PAGE -> IconButton(
            { field.value?.contentOrNull?.let(state::showPage) },
            enabled = !field.disabled
        ) { Icon(Icons.Next, field.label) }

        else -> {
            val value = field.value?.contentOrNull.orEmpty()
            Text(
                value,
                spoken.semantics { stateDescription = value },
                fontWeight = if (field.max != null) FontWeight.SemiBold else null
            )
            if (field.max != null) Meter(
                value.toLongOrNull() ?: 0,
                field.max,
                Modifier.padding(top = 2.dp).fillMaxWidth()
            )
        }
    }
    if (field.mark != null) Text(
        field.mark,
        color = MaterialTheme.colorScheme.error,
        style = MaterialTheme.typography.labelSmall,
        maxLines = 1
    )
}

/** A number between two buttons that change it by one. */
@Composable
private fun StepCell(field: FormField, state: FormState, modifier: Modifier) =
    Row(verticalAlignment = Alignment.CenterVertically) {
        val number = state.text(field).toLongOrNull()

        @Composable
        fun step(change: Int, icon: ImageVector, description: String) {
            val next = number?.plus(change)?.takeIf { it in (field.min ?: 0)..(field.max ?: Long.MAX_VALUE) }
            IconButton(
                {
                    state.type(field, next.toString())
                    state.finishTyping()
                },
                Modifier.size(36.dp, CELL_HEIGHT), enabled = next != null && !field.disabled,
            ) { Icon(icon, "${field.label}, $description", Modifier.size(18.dp)) }
        }
        step(-1, Icons.Minus, "one less")
        Box(Modifier.weight(1f)) { TextCell(field, state, modifier) }
        step(1, Icons.Plus, "one more")
    }

@Composable
private fun TextCell(field: FormField, state: FormState, modifier: Modifier) {
    val colors = MaterialTheme.colorScheme
    val wrong = state.problem(field) != null || field.mark != null
    Surface(Modifier.fillMaxWidth().outlineIf(wrong), MaterialTheme.shapes.small, colors.surfaceContainerHighest) {
        BasicTextField(
            state.text(field),
            { state.type(field, field.clean(it)) },
            modifier.fillMaxWidth().finishTypingOnLeave(state),
            enabled = !field.disabled,
            textStyle = MaterialTheme.typography.bodyLarge.copy(
                LocalContentColor.current,
                textAlign = TextAlign.Center
            ),
            keyboardOptions = field.keyboard,
            keyboardActions = leaveOnDone(),
            singleLine = true,
            cursorBrush = SolidColor(colors.primary),
            // Inside, so that a tap anywhere in the cell reaches the text.
            decorationBox = { text -> Box(Modifier.padding(vertical = 11.dp), Alignment.Center) { text() } },
        )
    }
}

/** As fields with text have them. */
private val FIELD_HEIGHT = 56.dp
private val FIELD_PADDING = 16.dp
private val CELL_HEIGHT = 44.dp
