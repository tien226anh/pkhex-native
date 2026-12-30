package app.pkhexnative.ui

import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.width
import androidx.compose.material3.Icon
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.NavigationRail
import androidx.compose.material3.NavigationRailItem
import androidx.compose.material3.Text
import androidx.compose.material3.VerticalDivider
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.unit.dp
import androidx.navigationevent.NavigationEventInfo
import androidx.navigationevent.compose.NavigationBackHandler
import androidx.navigationevent.compose.rememberNavigationEventState

/** The main areas of the app. */
enum class Destination(val label: String, val icon: ImageVector) {
    Boxes("Boxes", Icons.Boxes),
    Save("Save", Icons.Save),
}

/**
 * Wide windows show the areas in a side rail and the detail beside the content.
 * Narrow windows show the areas in a bottom bar and the detail as its own screen.
 *
 * @param detail drawn if there is something to show in more detail
 */
@Composable
fun AdaptiveScaffold(
    destination: Destination,
    onGo: (Destination) -> Unit,
    onBack: () -> Unit,
    modifier: Modifier = Modifier,
    detail: (@Composable (wide: Boolean, Modifier) -> Unit)?,
    content: @Composable (wide: Boolean, Modifier) -> Unit,
) = BoxWithConstraints(modifier) {
    NavigationBackHandler(
        rememberNavigationEventState(NavigationEventInfo.None),
        isBackEnabled = detail != null,
        onBackCompleted = onBack,
    )

    if (maxWidth >= WIDE) {
        Row(Modifier.fillMaxSize()) {
            NavigationRail {
                Destination.entries.forEach {
                    NavigationRailItem(
                        selected = it == destination,
                        onClick = { onGo(it) },
                        icon = { Icon(it.icon, contentDescription = null) },
                        label = { Text(it.label) },
                    )
                }
            }
            content(true, Modifier.weight(1f).fillMaxHeight())
            if (detail != null) {
                VerticalDivider()
                detail(true, Modifier.width(this@BoxWithConstraints.maxWidth * 0.42f).fillMaxHeight())
            }
        }
    } else if (detail != null) {
        detail(false, Modifier.fillMaxSize())
    } else {
        Column(Modifier.fillMaxSize()) {
            content(false, Modifier.weight(1f).fillMaxWidth())
            NavigationBar {
                Destination.entries.forEach {
                    NavigationBarItem(
                        selected = it == destination,
                        onClick = { onGo(it) },
                        icon = { Icon(it.icon, contentDescription = null) },
                        label = { Text(it.label) },
                    )
                }
            }
        }
    }
}

private val WIDE = 840.dp
