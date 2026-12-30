package app.pkhexnative.ui

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import app.pkhexnative.Prompt
import app.pkhexnative.core.OpenQuestion

@Composable
fun PromptDialog(prompt: Prompt, onAccept: () -> Unit, onDecline: () -> Unit) = AlertDialog(
    onDismissRequest = { if (prompt.decline == null) onDecline() },
    confirmButton = { TextButton(onAccept) { Text(prompt.accept ?: "OK") } },
    dismissButton = if (prompt.accept == null) null else {
        { TextButton(onDecline) { Text(prompt.decline ?: "Cancel") } }
    },
    title = { Text(prompt.title) },
    text = { SelectionContainer { Text(prompt.text) } },
)

@Composable
fun QuestionDialog(question: OpenQuestion, onAnswer: (id: String?) -> Unit) = AlertDialog(
    onDismissRequest = { onAnswer(null) },
    confirmButton = { TextButton({ onAnswer(null) }) { Text("Cancel") } },
    title = { Text(question.text) },
    text = {
        LazyColumn {
            items(question.options, key = { it.id }) { option ->
                Text(option.label, Modifier.fillMaxWidth().clickable { onAnswer(option.id) }.padding(vertical = 14.dp))
            }
        }
    },
)
