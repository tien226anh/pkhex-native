package app.pkhexnative.features.pokemon

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.FormField
import app.pkhexnative.ui.ActionButton
import app.pkhexnative.ui.AppTextField
import app.pkhexnative.ui.FormOptions
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.PickerDialog
import app.pkhexnative.ui.clean
import app.pkhexnative.ui.keyboard
import kotlinx.serialization.json.JsonPrimitive

/** Changes a text, such as a nickname. */
@Composable
internal fun TextDialog(field: FormField, onClose: () -> Unit, onChange: (JsonPrimitive) -> Unit) {
    var text by remember { mutableStateOf(field.value?.content.orEmpty()) }
    var choosing by remember { mutableStateOf(false) }
    val focus = remember { FocusRequester() }
    val finish = {
        onClose()
        onChange(JsonPrimitive(text))
    }
    AlertDialog(
        onDismissRequest = onClose,
        confirmButton = { TextButton(finish) { Text("OK") } },
        dismissButton = { TextButton(onClose) { Text("Cancel") } },
        title = { Text(field.label) },
        text = {
            AppTextField(
                text, { text = field.clean(it) }, field.label, Modifier.focusRequester(focus),
                trailing = field.characters?.let { { IconButton({ choosing = true }) { Icon(Icons.Symbols, "Symbols") } } },
                keyboardOptions = field.keyboard,
                keyboardActions = KeyboardActions(onDone = { finish() }),
            )
            LaunchedEffect(Unit) { focus.requestFocus() }
        },
    )
    if (choosing && field.characters != null) {
        PickerDialog("Symbols", FormOptions(field.characters), selected = null, { choosing = false }) { text = field.clean(text + it.toChar()) }
    }
}

/** Changes a level by one, to a usual one, or to any other. */
@Composable
internal fun LevelDialog(field: FormField, onClose: () -> Unit, onChange: (JsonPrimitive) -> Unit) {
    var text by remember { mutableStateOf(field.value?.content.orEmpty()) }
    val range = (field.min ?: 1)..(field.max ?: 100)
    val level = text.toLongOrNull()?.takeIf { it in range }
    val finish = { value: Long ->
        onClose()
        onChange(JsonPrimitive(value))
    }
    AlertDialog(
        onDismissRequest = onClose,
        confirmButton = { TextButton({ level?.let(finish) }, enabled = level != null) { Text("OK") } },
        dismissButton = { TextButton(onClose) { Text("Cancel") } },
        title = { Text(field.label) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    IconButton({ text = "${level!! - 1}" }, enabled = level != null && level > range.first) { Icon(Icons.Minus, "One less") }
                    AppTextField(
                        text, { text = field.clean(it) }, "${range.first} to ${range.last}", Modifier.width(130.dp), isError = level == null,
                        keyboardOptions = field.keyboard, keyboardActions = KeyboardActions(onDone = { level?.let(finish) }),
                    )
                    IconButton({ text = "${level!! + 1}" }, enabled = level != null && level < range.last) { Icon(Icons.Plus, "One more") }
                }
                FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    USUAL.forEach { ActionButton("$it", { finish(it) }) }
                }
            }
        },
    )
}

/** Eggs hatch at 5 in many games, and battles are at 50 or 100. */
private val USUAL = listOf(5L, 50L, 100L)
