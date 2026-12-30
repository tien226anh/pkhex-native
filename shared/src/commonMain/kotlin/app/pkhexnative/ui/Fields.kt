package app.pkhexnative.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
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
import androidx.compose.material3.OutlinedCard
import androidx.compose.material3.OutlinedTextField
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
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.error
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.FormField
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.booleanOrNull
import kotlinx.serialization.json.contentOrNull
import kotlinx.serialization.json.intOrNull
import kotlin.time.Instant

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
private fun Info(field: FormField, modifier: Modifier) = Column(modifier.semantics(mergeDescendants = true) {}) {
    Text(field.label, style = MaterialTheme.typography.labelMedium)
    SelectionContainer { Text(field.value?.contentOrNull.orEmpty()) }
    Remark(field)
}

/** The explanation and the mark of a field, if it has them. */
@Composable
private fun Remark(field: FormField) {
    if (field.display != null && field.kind != FormField.CHOICE) Text(field.display, style = MaterialTheme.typography.bodySmall)
    if (field.mark != null) Text(field.mark, color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodySmall)
}

/** Opens another page. */
@Composable
private fun Link(field: FormField, state: FormState, modifier: Modifier) =
    OutlinedCard({ field.value?.contentOrNull?.let(state::showPage) }, modifier, enabled = !field.disabled) {
        Row(Modifier.padding(horizontal = 16.dp, vertical = 8.dp), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) {
            if (field.picture != null) Picture(field.picture)
            Column(Modifier.weight(1f)) {
                Text(field.label)
                Remark(field)
            }
            Icon(Icons.Next, contentDescription = null)
        }
    }

@Composable
private fun TextEntry(field: FormField, state: FormState, modifier: Modifier) {
    val problem = state.problem(field)
    val remark = problem ?: listOfNotNull(field.display, field.mark).joinToString(". ").ifEmpty { null }
    var showCharacters by remember { mutableStateOf(false) }
    OutlinedTextField(
        state.text(field),
        { state.type(field, field.clean(it)) },
        modifier.finishTypingOnLeave(state),
        enabled = !field.disabled,
        label = { Text(field.label) },
        supportingText = remark?.let { { Text(it) } },
        isError = problem != null || field.mark != null,
        trailingIcon = field.characters?.let { { TextButton({ showCharacters = true }) { Text("Symbols") } } },
        keyboardOptions = field.keyboard,
        keyboardActions = leaveOnDone(),
        singleLine = true,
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
        FormField.INT -> KeyboardOptions(keyboardType = if ((min ?: 0) < 0) KeyboardType.Text else KeyboardType.Number, imeAction = ImeAction.Done)
        FormField.HEX -> KeyboardOptions(KeyboardCapitalization.Characters, autoCorrectEnabled = false, KeyboardType.Ascii, ImeAction.Done)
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
        modifier.toggleable(on, enabled = !field.disabled, Role.Switch) { state.set(field, JsonPrimitive(it)) }.padding(vertical = 4.dp),
        Arrangement.spacedBy(8.dp),
        Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(field.label)
            Remark(field)
        }
        Switch(on, onCheckedChange = null, enabled = !field.disabled)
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
        PickerDialog(field.label, state.options(field), field.value?.intOrNull, { choosing = false }) { state.set(field, JsonPrimitive(it)) }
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
                    state.set(field, picker.selectedDateMillis?.let { JsonPrimitive(Instant.fromEpochMilliseconds(it).toString().take(10)) } ?: JsonNull)
                }) { Text("OK") }
            },
            dismissButton = { TextButton({ choosing = false }) { Text("Cancel") } },
        ) { DatePicker(picker) }
    }
}

/** Shows a value that opens a dialog to change it. */
@Composable
private fun ValueBox(field: FormField, value: String, modifier: Modifier, inTable: Boolean = false, onClick: () -> Unit) = OutlinedCard(
    onClick,
    modifier.semantics { if (field.mark != null) error(field.mark) },
    enabled = !field.disabled,
    shape = MaterialTheme.shapes.extraSmall,
) {
    if (inTable) {
        Text(value, Modifier.fillMaxWidth().padding(8.dp), maxLines = 1, overflow = TextOverflow.Ellipsis)
    } else {
        Column(Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) {
            Text(field.label, style = MaterialTheme.typography.labelMedium)
            Text(value, maxLines = 1, overflow = TextOverflow.Ellipsis)
            Remark(field)
        }
    }
}

/** A field in a table, where only its value fits. */
@Composable
internal fun Cell(field: FormField, state: FormState, modifier: Modifier) = Column(
    modifier.heightIn(min = 44.dp), Arrangement.Center, Alignment.CenterHorizontally,
) {
    val spoken = Modifier.semantics {
        contentDescription = field.label
        if (field.mark != null) error(field.mark)
    }
    when (field.kind) {
        FormField.INT, FormField.HEX, FormField.TEXT, FormField.TIME -> TextCell(field, state, spoken)
        FormField.CHOICE -> Choice(field, state, spoken, inTable = true)
        FormField.BOOL -> Checkbox(field.value?.booleanOrNull == true, { state.set(field, JsonPrimitive(it)) }, spoken, enabled = !field.disabled)
        FormField.PAGE -> IconButton({ field.value?.contentOrNull?.let(state::showPage) }, enabled = !field.disabled) { Icon(Icons.Next, field.label) }
        else -> {
            val value = field.value?.contentOrNull.orEmpty()
            Text(value, spoken.semantics { stateDescription = value })
        }
    }
    if (field.mark != null) Text(field.mark, color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.labelSmall, maxLines = 1)
}

@Composable
private fun TextCell(field: FormField, state: FormState, modifier: Modifier) {
    val colors = MaterialTheme.colorScheme
    val wrong = state.problem(field) != null || field.mark != null
    Surface(Modifier.fillMaxWidth(), MaterialTheme.shapes.extraSmall, if (wrong) colors.errorContainer else colors.surfaceVariant) {
        BasicTextField(
            state.text(field),
            { state.type(field, field.clean(it)) },
            modifier.fillMaxWidth().finishTypingOnLeave(state).padding(vertical = 10.dp),
            enabled = !field.disabled,
            textStyle = MaterialTheme.typography.bodyLarge.copy(LocalContentColor.current, textAlign = TextAlign.Center),
            keyboardOptions = field.keyboard,
            keyboardActions = leaveOnDone(),
            singleLine = true,
            cursorBrush = SolidColor(colors.primary),
        )
    }
}
