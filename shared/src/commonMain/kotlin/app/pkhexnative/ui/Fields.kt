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
import androidx.compose.foundation.layout.width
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
import androidx.compose.material3.MaterialTheme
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
import androidx.compose.ui.semantics.clearAndSetSemantics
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

/** One line of a form: the name on the left and the value on the right, where it is changed. */
@Composable
internal fun Field(field: FormField, state: FormState, space: FormSpace, modifier: Modifier = Modifier) {
    when (field.kind) {
        FormField.INT, FormField.HEX, FormField.TEXT, FormField.TIME -> TextLine(field, state, space, modifier)
        FormField.PAGE -> Link(field, state, modifier)
        FormField.BOOL -> Toggle(field, state, modifier)
        FormField.CHOICE -> ChoiceLine(field, state, space, modifier)
        FormField.DATE -> DateLine(field, state, space, modifier)
        FormField.PICTURE -> PictureField(field, state, modifier.padding(vertical = 8.dp))
        else -> Info(field, space, modifier)
    }
}

@Composable
private fun Line(field: FormField, modifier: Modifier, name: Modifier = Modifier, value: @Composable () -> Unit) = Row(
    modifier.fillMaxWidth().heightIn(min = LINE_HEIGHT).padding(vertical = 4.dp),
    Arrangement.spacedBy(12.dp),
    Alignment.CenterVertically,
) {
    if (field.picture != null && field.kind != FormField.CHOICE) Picture(field.picture)
    Column(Modifier.weight(1f).then(name)) {
        Text(field.label, color = faded(field), style = MaterialTheme.typography.bodyLarge)
        if (field.display != null && field.kind != FormField.CHOICE) {
            Text(field.display, color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.bodySmall)
        }
    }
    value()
}

/** The colour of a name, which is paler if its value cannot be changed. */
@Composable
private fun faded(field: FormField) =
    if (field.disabled) MaterialTheme.colorScheme.onSurfaceVariant else MaterialTheme.colorScheme.onSurface

/** What is wrong with a value. */
@Composable
internal fun Wrong(text: String?, modifier: Modifier = Modifier, maxLines: Int = Int.MAX_VALUE) {
    if (text != null) Text(text, modifier, MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodySmall, maxLines = maxLines, overflow = TextOverflow.Ellipsis)
}

private fun FormState.wrong(field: FormField) = problem(field) ?: field.mark

@Composable
private fun Info(field: FormField, space: FormSpace, modifier: Modifier) {
    val value = field.value?.contentOrNull.orEmpty()
    val number = value.toLongOrNull()
    Line(field, modifier.semantics(mergeDescendants = true) {}) {
        Column(Modifier.width(space.value), horizontalAlignment = Alignment.End) {
            if (field.max != null && number != null) {
                Text("$number of ${field.max}", style = MaterialTheme.typography.bodyMedium)
                Meter(number, field.max, Modifier.padding(top = 4.dp).fillMaxWidth(), wrong = field.mark != null)
            } else {
                SelectionContainer { Text(value, textAlign = TextAlign.End, style = MaterialTheme.typography.bodyLarge) }
            }
            Wrong(field.mark)
        }
    }
}

/** The background of everything that can be changed. */
@Composable
private fun Modifier.field() = clip(MaterialTheme.shapes.small).background(MaterialTheme.colorScheme.surfaceContainerHighest)

@Composable
internal fun Modifier.outlineIf(wrong: Boolean) = if (wrong) border(1.5.dp, MaterialTheme.colorScheme.error, MaterialTheme.shapes.small) else this

/** Opens another page. */
@Composable
private fun Link(field: FormField, state: FormState, modifier: Modifier) =
    Line(field, modifier.clip(MaterialTheme.shapes.small).clickable(!field.disabled) { field.value?.contentOrNull?.let(state::showPage) }) {
        if (field.mark != null) Wrong(field.mark)
        if (!field.disabled) Icon(Icons.Next, contentDescription = null, Modifier.size(18.dp), MaterialTheme.colorScheme.onSurfaceVariant)
    }

@Composable
private fun TextLine(field: FormField, state: FormState, space: FormSpace, modifier: Modifier) {
    val wrong = state.wrong(field)
    // Screen readers find the name at the field itself.
    val name = Modifier.clearAndSetSemantics {}
    if (field.isLong()) Column(modifier.padding(vertical = 8.dp), Arrangement.spacedBy(4.dp)) {
        Text(field.label, name, faded(field), style = MaterialTheme.typography.bodyLarge)
        TextBox(field, state, TextAlign.Start)
        Wrong(wrong ?: return@Column)
    } else Line(field, modifier, name) {
        Column(Modifier.width(space.value)) {
            TextBox(field, state, TextAlign.Start)
            Wrong(wrong)
        }
    }
}

private fun FormField.isLong() = (kind == FormField.TEXT || kind == FormField.HEX) &&
        maxOf(minOf(maxLength ?: 0, 60), value?.contentOrNull?.length ?: 0) > 26

/** The place where a number or text is typed. */
@Composable
internal fun TextBox(field: FormField, state: FormState, align: TextAlign, modifier: Modifier = Modifier) {
    val colors = MaterialTheme.colorScheme
    val wrong = state.wrong(field)
    val focus = LocalFocusManager.current
    var showCharacters by remember { mutableStateOf(false) }
    Row(modifier.fillMaxWidth().field().outlineIf(wrong != null), verticalAlignment = Alignment.CenterVertically) {
        BasicTextField(
            state.text(field),
            { state.type(field, field.clean(it)) },
            Modifier.weight(1f).finishTypingOnLeave(state).semantics {
                contentDescription = field.label
                if (wrong != null) error(wrong)
            },
            enabled = !field.disabled,
            textStyle = MaterialTheme.typography.bodyLarge.copy(if (field.disabled) colors.onSurfaceVariant else colors.onSurface, textAlign = align),
            keyboardOptions = field.keyboard,
            keyboardActions = KeyboardActions(onDone = { focus.clearFocus() }),
            singleLine = true,
            cursorBrush = SolidColor(colors.primary),
            // Inside, so that a tap anywhere in the field reaches the text.
            decorationBox = { text ->
                val center = align == TextAlign.Center
                Box(
                    // Numbers in the middle are in rows of small things.
                    if (center) Modifier.heightIn(min = 36.dp).padding(horizontal = 2.dp) else Modifier.padding(horizontal = 12.dp, vertical = 11.dp),
                    if (center) Alignment.Center else Alignment.CenterStart,
                ) { text() }
            },
        )
        if (field.characters != null) IconButton({ showCharacters = true }) { Icon(Icons.Symbols, "Symbols") }
    }
    if (showCharacters && field.characters != null) {
        PickerDialog("Symbols", FormOptions(field.characters), selected = null, { showCharacters = false }) {
            state.type(field, field.clean(state.text(field) + it.toChar()))
            state.finishTyping()
        }
    }
}

/** Stores the text when the user goes to something else. */
@Composable
private fun Modifier.finishTypingOnLeave(state: FormState): Modifier {
    var focused by remember { mutableStateOf(false) }
    return onFocusChanged {
        if (focused && !it.isFocused) state.finishTyping()
        focused = it.isFocused
    }
}

internal val FormField.keyboard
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
internal fun FormField.clean(text: String) = when (kind) {
    FormField.INT -> text.filterIndexed { i, c -> c in '0'..'9' || c == '-' && i == 0 && (min ?: 0) < 0 }.take(18)
    FormField.TIME -> text.filter { it in '0'..'9' || it == ':' }.take(maxLength ?: Int.MAX_VALUE)
    FormField.HEX -> text.uppercase().filter { it in '0'..'9' || it in 'A'..'F' }.take(maxLength ?: Int.MAX_VALUE)
    else -> text.replace("\n", "").take(maxLength ?: Int.MAX_VALUE)
}

@Composable
private fun Toggle(field: FormField, state: FormState, modifier: Modifier) {
    val on = field.value?.booleanOrNull == true
    Line(
        field,
        modifier.clip(MaterialTheme.shapes.small)
            .toggleable(on, enabled = !field.disabled, Role.Switch) { state.set(field, JsonPrimitive(it)) },
    ) {
        Wrong(state.wrong(field))
        Switch(on, onCheckedChange = null, Modifier.scale(0.85f), enabled = !field.disabled)
    }
}

/** Opens the list of options for a field when [content] calls `choose`. */
@Composable
internal fun Choosing(field: FormField, state: FormState, content: @Composable (choose: () -> Unit) -> Unit) {
    var choosing by remember { mutableStateOf(false) }
    content {
        state.loadOptions(field)
        choosing = true
    }
    if (choosing) {
        PickerDialog(field.label, state.options(field), field.value?.intOrNull, { choosing = false }) {
            state.set(field, JsonPrimitive(it))
        }
    }
}

@Composable
private fun ChoiceLine(field: FormField, state: FormState, space: FormSpace, modifier: Modifier) =
    Choosing(field, state) { choose -> ValueLine(field, field.display.orEmpty(), state, space, modifier, choose) }

@Composable
private fun DateLine(field: FormField, state: FormState, space: FormSpace, modifier: Modifier) {
    var choosing by remember { mutableStateOf(false) }
    val date = field.value?.contentOrNull
    ValueLine(field, date ?: "None", state, space, modifier) { choosing = true }
    if (choosing) DateDialog(date, { choosing = false }) { state.set(field, it?.let(::JsonPrimitive) ?: JsonNull) }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun DateDialog(date: String?, onClose: () -> Unit, onPick: (String?) -> Unit) {
    val picker = rememberDatePickerState(
        initialSelectedDateMillis = date?.let { Instant.parse("${it}T00:00:00Z").toEpochMilliseconds() },
        yearRange = 2000..2099, // what the games can store
    )
    DatePickerDialog(
        onDismissRequest = onClose,
        confirmButton = {
            TextButton({
                onClose()
                onPick(picker.selectedDateMillis?.let { Instant.fromEpochMilliseconds(it).toString().take(10) })
            }) { Text("OK") }
        },
        dismissButton = { TextButton(onClose) { Text("Cancel") } },
    ) { DatePicker(picker) }
}

/** A line whose value opens a dialog. All of it can be tapped. */
@Composable
private fun ValueLine(field: FormField, value: String, state: FormState, space: FormSpace, modifier: Modifier, onClick: () -> Unit) {
    val wrong = state.wrong(field)
    Line(
        field,
        modifier.clip(MaterialTheme.shapes.small).clickable(!field.disabled, role = Role.DropdownList, onClick = onClick)
            .semantics { if (wrong != null) error(wrong) },
    ) {
        Column(Modifier.width(space.value)) {
            ValueBox(field, value, wrong != null, Modifier.fillMaxWidth())
            Wrong(wrong)
        }
    }
}

@Composable
private fun ValueBox(field: FormField, value: String, wrong: Boolean, modifier: Modifier, inTable: Boolean = false) = Row(
    modifier.field().outlineIf(wrong).heightIn(min = CELL_HEIGHT).padding(horizontal = if (inTable) 8.dp else 12.dp, vertical = 4.dp),
    Arrangement.spacedBy(6.dp),
    Alignment.CenterVertically,
) {
    if (field.picture != null) Picture(field.picture, Modifier.size(28.dp))
    Text(
        value,
        Modifier.weight(1f),
        faded(field),
        style = MaterialTheme.typography.bodyLarge,
        maxLines = if (inTable) 1 else 3,
        overflow = TextOverflow.Ellipsis
    )
    if (!field.disabled) Icon(Icons.Down, contentDescription = null, Modifier.size(14.dp), MaterialTheme.colorScheme.onSurfaceVariant)
}

/** A field in a table, where only its value fits. */
@Composable
internal fun Cell(field: FormField, state: FormState, modifier: Modifier, steps: Boolean = false) = Column(
    modifier.heightIn(min = CELL_HEIGHT), Arrangement.Center, Alignment.CenterHorizontally,
) {
    val wrong = state.wrong(field)
    val spoken = Modifier.semantics {
        contentDescription = field.label
        if (wrong != null) error(wrong)
    }
    when (field.kind) {
        FormField.INT if steps -> StepCell(field, state)
        FormField.INT, FormField.HEX, FormField.TEXT, FormField.TIME -> TextBox(field, state, TextAlign.Center)
        FormField.CHOICE -> Choosing(field, state) { choose ->
            ValueBox(
                field, field.display.orEmpty(), wrong != null,
                spoken.clip(MaterialTheme.shapes.small).clickable(!field.disabled, role = Role.DropdownList, onClick = choose), inTable = true,
            )
        }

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
    Wrong(wrong, maxLines = if (state.problem(field) == null) 1 else 4)
}

/** A number between two buttons that change it by one. */
@Composable
private fun StepCell(field: FormField, state: FormState) =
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
        TextBox(field, state, TextAlign.Center, Modifier.weight(1f))
        step(1, Icons.Plus, "one more")
    }

private val LINE_HEIGHT = 52.dp
private val CELL_HEIGHT = 44.dp
