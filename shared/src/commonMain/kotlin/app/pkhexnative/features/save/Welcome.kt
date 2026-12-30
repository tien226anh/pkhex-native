package app.pkhexnative.features.save

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp

/** @param onFind null where folders cannot be searched. */
@Composable
fun Welcome(onOpen: () -> Unit, onFind: (() -> Unit)?, modifier: Modifier = Modifier) {
    Column(modifier.padding(24.dp), Arrangement.spacedBy(12.dp, Alignment.CenterVertically), Alignment.CenterHorizontally) {
        Text("PKHeX Native", style = MaterialTheme.typography.headlineMedium)
        Text("Open a Pokémon save to get started. Your file only changes when you export.", textAlign = TextAlign.Center)
        Button(onOpen) { Text("Open save") }
        if (onFind != null) OutlinedButton(onFind) { Text("Find saves in a folder") }
    }
}
