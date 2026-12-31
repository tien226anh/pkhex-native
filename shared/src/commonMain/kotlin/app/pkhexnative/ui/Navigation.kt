package app.pkhexnative.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.navigationevent.NavigationEventInfo
import androidx.navigationevent.compose.NavigationBackHandler
import androidx.navigationevent.compose.rememberNavigationEventState

/** The main areas of the app. */
enum class Destination(val label: String, val icon: ImageVector) {
    Pokemon("Pokémon", Icons.Boxes),
    SaveData("Save data", Icons.Bag),
}

/**
 * Wide windows show the areas at the side and the detail beside the content.
 * Narrow windows show the areas at the bottom and the detail as its own screen.
 *
 * @param top drawn above both areas
 * @param detail drawn if there is something to show in more detail
 */
@Composable
fun AdaptiveScaffold(
    destination: Destination,
    onGo: (Destination) -> Unit,
    onBack: () -> Unit,
    modifier: Modifier = Modifier,
    top: @Composable () -> Unit,
    detail: (@Composable (wide: Boolean, Modifier) -> Unit)?,
    content: @Composable (wide: Boolean, Modifier) -> Unit,
) = BoxWithConstraints(modifier) {
    NavigationBackHandler(
        rememberNavigationEventState(NavigationEventInfo.None),
        isBackEnabled = detail != null,
        onBackCompleted = onBack,
    )

    if (maxWidth >= WIDE) {
        val detailWidth = (maxWidth * 0.42f).coerceAtMost(520.dp)
        Column(Modifier.fillMaxSize()) {
            top()
            Row(Modifier.weight(1f)) {
                Column(Modifier.width(92.dp).selectableGroup().padding(horizontal = 8.dp), Arrangement.spacedBy(4.dp)) {
                    Destination.entries.forEach { Area(it, it == destination, Modifier.fillMaxWidth()) { onGo(it) } }
                }
                content(true, Modifier.weight(1f).fillMaxHeight().padding(end = 16.dp))
                if (detail != null) {
                    detail(
                        true,
                        Modifier.width(detailWidth).fillMaxHeight().padding(end = 16.dp, bottom = 16.dp)
                            .clip(MaterialTheme.shapes.large)
                    )
                }
            }
        }
    } else if (detail != null) {
        detail(false, Modifier.fillMaxSize())
    } else {
        Column(Modifier.fillMaxSize()) {
            top()
            content(false, Modifier.weight(1f).fillMaxWidth().padding(horizontal = 12.dp))
            Row(
                Modifier.fillMaxWidth().background(MaterialTheme.colorScheme.surfaceContainerLow).selectableGroup()
                    .padding(horizontal = 12.dp, vertical = 6.dp),
                Arrangement.spacedBy(8.dp),
            ) {
                Destination.entries.forEach { Area(it, it == destination, Modifier.weight(1f)) { onGo(it) } }
            }
        }
    }
}

@Composable
private fun Area(area: Destination, chosen: Boolean, modifier: Modifier, onGo: () -> Unit) {
    val colors = MaterialTheme.colorScheme
    val color = if (chosen) colors.onSurface else colors.onSurfaceVariant
    Column(
        modifier.clip(MaterialTheme.shapes.medium)
            .background(if (chosen) colors.primaryContainer else Color.Transparent)
            .selectable(chosen, role = Role.Tab, onClick = onGo).padding(vertical = 7.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Icon(area.icon, contentDescription = null, Modifier.size(22.dp), color)
        Text(
            area.label,
            color = color,
            fontWeight = if (chosen) FontWeight.SemiBold else null,
            style = MaterialTheme.typography.labelMedium,
            maxLines = 1
        )
    }
}

private val WIDE = 840.dp
