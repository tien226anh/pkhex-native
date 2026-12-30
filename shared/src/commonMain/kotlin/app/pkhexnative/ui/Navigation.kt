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
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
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

/** Where the user is: one main area, with at most one detail open in it. */
class Navigator<T : Any> {
    var destination by mutableStateOf(Destination.Boxes)
        private set
    var detail by mutableStateOf<T?>(null)
        private set

    fun go(to: Destination) {
        destination = to
        detail = null
    }

    fun open(item: T) {
        detail = item
    }

    fun back() {
        detail = null
    }
}

/**
 * Wide windows show the areas in a side rail and the detail beside the content.
 * Narrow windows show the areas in a bottom bar and the detail as its own screen.
 */
@Composable
fun <T : Any> AdaptiveScaffold(
    navigator: Navigator<T>,
    modifier: Modifier = Modifier,
    detail: @Composable (T, wide: Boolean, Modifier) -> Unit,
    content: @Composable (Destination, Modifier) -> Unit,
) = BoxWithConstraints(modifier) {
    val open = navigator.detail
    NavigationBackHandler(
        rememberNavigationEventState(NavigationEventInfo.None),
        isBackEnabled = open != null,
        onBackCompleted = navigator::back,
    )

    if (maxWidth >= WIDE) {
        Row(Modifier.fillMaxSize()) {
            NavigationRail {
                Destination.entries.forEach {
                    NavigationRailItem(
                        selected = it == navigator.destination,
                        onClick = { navigator.go(it) },
                        icon = { Icon(it.icon, contentDescription = null) },
                        label = { Text(it.label) },
                    )
                }
            }
            content(navigator.destination, Modifier.weight(1f).fillMaxHeight())
            if (open != null) {
                VerticalDivider()
                detail(open, true, Modifier.width(340.dp).fillMaxHeight())
            }
        }
    } else if (open != null) {
        detail(open, false, Modifier.fillMaxSize())
    } else {
        Column(Modifier.fillMaxSize()) {
            content(navigator.destination, Modifier.weight(1f).fillMaxWidth())
            NavigationBar {
                Destination.entries.forEach {
                    NavigationBarItem(
                        selected = it == navigator.destination,
                        onClick = { navigator.go(it) },
                        icon = { Icon(it.icon, contentDescription = null) },
                        label = { Text(it.label) },
                    )
                }
            }
        }
    }
}

private val WIDE = 840.dp
