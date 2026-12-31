package app.pkhexnative.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.pkhexnative.Notice
import kotlinx.coroutines.delay

/** How the app uses the width of its window. */
enum class WindowSize {
    /** One thing at a time, with a bar at the bottom. */
    Narrow,

    /** The box beside the Pokémon, with a bar at the bottom. */
    Medium,

    /** A list of everything at the side, then the box, then the Pokémon. */
    Wide;

    companion object {
        fun of(width: Dp) = if (width >= 1100.dp) Wide else if (width >= 720.dp) Medium else Narrow
    }
}

/** The top of a screen: what this is, a line about it, and what is always in reach. */
@Composable
fun TopBar(
    title: String, about: String? = null, highlight: Boolean = false, onBack: (() -> Unit)? = null, actions: @Composable RowScope.() -> Unit,
) = Row(
    Modifier.fillMaxWidth().heightIn(min = 52.dp).padding(start = if (onBack == null) 16.dp else 4.dp, end = 8.dp, top = 4.dp, bottom = 4.dp),
    verticalAlignment = Alignment.CenterVertically,
) {
    if (onBack != null) IconButton(onBack) { Icon(Icons.Previous, "Back") }
    Column(Modifier.weight(1f)) {
        val style = MaterialTheme.typography.titleLarge
        Text(
            title, Modifier.semantics { heading() }, style = style, maxLines = 1, overflow = TextOverflow.Ellipsis,
            autoSize = TextAutoSize.StepBased(14.sp, style.fontSize),
        )
        if (about != null) Text(
            about,
            color = if (highlight) MaterialTheme.colorScheme.tertiary else MaterialTheme.colorScheme.onSurfaceVariant,
            style = MaterialTheme.typography.bodySmall,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
        )
    }
    actions()
}

/** One of the places in the bar at the bottom. */
class BarItem(val label: String, val icon: ImageVector, val chosen: Boolean, val onGo: () -> Unit)

@Composable
fun BottomBar(items: List<BarItem>) = Column(Modifier.background(MaterialTheme.colorScheme.surfaceContainerLow)) {
    HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
    Row(Modifier.fillMaxWidth().selectableGroup().padding(horizontal = 8.dp, vertical = 5.dp), Arrangement.spacedBy(4.dp)) {
        items.forEach { BarEntry(it, Modifier.weight(1f)) }
    }
}

@Composable
private fun BarEntry(item: BarItem, modifier: Modifier) {
    val colors = MaterialTheme.colorScheme
    val color = if (item.chosen) colors.onSurface else colors.onSurfaceVariant
    Column(
        modifier.clip(MaterialTheme.shapes.medium)
            .background(if (item.chosen) colors.primaryContainer else Color.Transparent)
            .selectable(item.chosen, role = Role.Tab, onClick = item.onGo).padding(vertical = 5.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Icon(item.icon, contentDescription = null, Modifier.size(22.dp), color)
        Text(
            item.label,
            color = color,
            fontWeight = if (item.chosen) FontWeight.SemiBold else null,
            style = MaterialTheme.typography.labelMedium,
            maxLines = 1
        )
    }
}

/** A message that goes away by itself. */
@Composable
fun NoticeBar(notice: Notice, onUndo: () -> Unit, onGone: () -> Unit, modifier: Modifier = Modifier) {
    LaunchedEffect(notice) {
        delay(if (notice.canUndo) 7000 else 3500)
        onGone()
    }
    val colors = MaterialTheme.colorScheme
    Surface(
        modifier.padding(horizontal = 16.dp).semantics { liveRegion = LiveRegionMode.Polite }, MaterialTheme.shapes.small, colors.onSurface, colors.background,
        shadowElevation = 6.dp,
    ) {
        Row(Modifier.heightIn(min = 46.dp).padding(start = 16.dp, end = 6.dp), Arrangement.spacedBy(10.dp), Alignment.CenterVertically) {
            Box(Modifier.weight(1f, fill = false).padding(vertical = 8.dp)) { Text(notice.text, style = MaterialTheme.typography.bodyMedium) }
            if (notice.canUndo) TextButton(onUndo) { Text("Undo", color = colors.background, fontWeight = FontWeight.Bold) }
        }
    }
}
