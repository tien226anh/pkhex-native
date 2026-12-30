package app.pkhexnative.ui

import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable

@Composable
fun MessageDialog(title: String, message: String, onDismiss: () -> Unit) = AlertDialog(
    onDismissRequest = onDismiss,
    confirmButton = { TextButton(onDismiss) { Text("OK") } },
    title = { Text(title) },
    text = { Text(message) },
)
