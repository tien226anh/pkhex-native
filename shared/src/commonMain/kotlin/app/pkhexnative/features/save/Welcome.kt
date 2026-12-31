package app.pkhexnative.features.save

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import app.pkhexnative.ui.ActionButton
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.Panel
import app.pkhexnative.ui.Weight

/** @param onFind null where folders cannot be searched. */
@Composable
fun Welcome(onOpen: () -> Unit, onFind: (() -> Unit)?, modifier: Modifier = Modifier) =
    Box(modifier.padding(16.dp), Alignment.Center) {
        Panel(Modifier.widthIn(max = 420.dp)) {
            Column(
                Modifier.verticalScroll(rememberScrollState()).fillMaxWidth().padding(24.dp),
                Arrangement.spacedBy(12.dp),
                Alignment.CenterHorizontally,
            ) {
                Box(
                    Modifier.size(64.dp).clip(MaterialTheme.shapes.large)
                        .background(MaterialTheme.colorScheme.primaryContainer), Alignment.Center
                ) {
                    Icon(
                        Icons.Boxes,
                        contentDescription = null,
                        Modifier.size(34.dp),
                        MaterialTheme.colorScheme.primary
                    )
                }
                Text("PKHeX Native", style = MaterialTheme.typography.headlineSmall)
                Text(
                    "Open a Pokémon save to get started. Your file only changes when you export.",
                    Modifier.padding(bottom = 8.dp),
                    MaterialTheme.colorScheme.onSurfaceVariant,
                    textAlign = TextAlign.Center,
                )
                ActionButton("Open save", onOpen, Modifier.fillMaxWidth(), Weight.Main, Icons.File)
                if (onFind != null) ActionButton(
                    "Find saves in a folder",
                    onFind,
                    Modifier.fillMaxWidth(),
                    icon = Icons.Folder
                )
            }
        }
    }
