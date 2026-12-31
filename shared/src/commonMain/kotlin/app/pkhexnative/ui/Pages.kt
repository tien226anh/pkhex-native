package app.pkhexnative.ui

import androidx.compose.foundation.ScrollState
import androidx.compose.foundation.background
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.relocation.BringIntoViewRequester
import androidx.compose.foundation.relocation.bringIntoViewRequester
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Tab
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.pointer.PointerEventType
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PageInfo

/** The pages of an editor, in one line that scrolls. */
@Composable
fun PageTabs(pages: List<PageInfo>, selected: String, onShow: (id: String) -> Unit) = Column {
    val scroll = rememberScrollState()
    Row(
        Modifier.fillMaxWidth().scrollWithWheel(scroll).horizontalScroll(scroll).selectableGroup()
            .padding(horizontal = 12.dp, vertical = 6.dp),
        Arrangement.spacedBy(2.dp),
    ) {
        pages.forEach { page ->
            val chosen = page.id == selected
            val requester = remember { BringIntoViewRequester() }
            if (chosen) LaunchedEffect(page.id) { requester.bringIntoView() }
            Box(
                Modifier.bringIntoViewRequester(requester).clip(MaterialTheme.shapes.small)
                    .background(if (chosen) MaterialTheme.colorScheme.primaryContainer else Color.Transparent)
                    .selectable(chosen, role = Role.Tab) { onShow(page.id) }.heightIn(min = 38.dp)
                    .padding(horizontal = 11.dp),
                Alignment.Center,
            ) {
                Text(
                    page.title,
                    color = if (chosen) MaterialTheme.colorScheme.onSurface else MaterialTheme.colorScheme.onSurfaceVariant,
                    fontWeight = if (chosen) FontWeight.SemiBold else FontWeight.Normal,
                    style = MaterialTheme.typography.bodyMedium,
                    maxLines = 1,
                )
            }
        }
    }
    HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
}

/** Most mice can only scroll up and down. */
private fun Modifier.scrollWithWheel(state: ScrollState) = pointerInput(state) {
    awaitPointerEventScope {
        while (true) {
            val event = awaitPointerEvent()
            if (event.type == PointerEventType.Scroll) state.dispatchRawDelta(event.changes.first().scrollDelta.y * 40.dp.toPx())
        }
    }
}

/** For a page that another one led to. [parent] is the title of that one, if it has one. */
@Composable
fun PageTitle(title: String, parent: String?, onBack: () -> Unit) =
    Row(verticalAlignment = Alignment.CenterVertically) {
        IconButton(onBack) { Icon(Icons.Previous, if (parent == null) "Back" else "Back to $parent") }
        Text(title, Modifier.semantics { heading() }, style = MaterialTheme.typography.titleLarge)
    }
