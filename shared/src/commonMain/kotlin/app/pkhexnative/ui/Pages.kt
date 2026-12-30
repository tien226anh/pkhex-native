package app.pkhexnative.ui

import androidx.compose.foundation.layout.Row
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.PrimaryScrollableTabRow
import androidx.compose.material3.Tab
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PageInfo

/** The pages of an editor. */
@Composable
fun PageTabs(pages: List<PageInfo>, selected: String, onShow: (id: String) -> Unit) {
    PrimaryScrollableTabRow(pages.indexOfFirst { it.id == selected }.coerceAtLeast(0), edgePadding = 8.dp) {
        pages.forEach { page -> Tab(page.id == selected, { onShow(page.id) }, text = { Text(page.title) }) }
    }
}

/** For a page that another one led to. [parent] is the title of that one, if it has one. */
@Composable
fun PageTitle(title: String, parent: String?, onBack: () -> Unit) = Row(verticalAlignment = Alignment.CenterVertically) {
    IconButton(onBack) { Icon(Icons.Previous, if (parent == null) "Back" else "Back to $parent") }
    Text(title, Modifier.semantics { heading() }, style = MaterialTheme.typography.titleLarge)
}
