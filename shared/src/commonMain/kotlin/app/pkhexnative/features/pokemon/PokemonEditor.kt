package app.pkhexnative.features.pokemon

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.material3.Button
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.PrimaryScrollableTabRow
import androidx.compose.material3.Tab
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PageInfo
import app.pkhexnative.core.PokemonState
import app.pkhexnative.features.exchange.Exchange
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.form

/** [wide] is true when this sits beside the box, so it is closed rather than left. */
@Composable
fun PokemonEditor(pokemon: PokemonState, state: EditorState, wide: Boolean, modifier: Modifier = Modifier) = Column(modifier) {
    Header(pokemon, state, wide)
    val current = pokemon.pages.first { it.id == pokemon.page.id }
    Tabs(pokemon, current, state::showPage)
    // Every page starts at its top.
    key(current.id) {
        LazyColumn(
            Modifier.weight(1f).fillMaxWidth(),
            contentPadding = PaddingValues(16.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            if (current.parent != null) childTitle(pokemon, current, state::showPage)
            form(pokemon.page, state)
            val children = pokemon.pages.filter { it.parent == current.id }
            if (children.isNotEmpty()) item("pages") { ChildPages(children, state::showPage) }
            if (current.id == pokemon.pages.first().id) {
                item("exchange") { ExchangeButtons(state, canExport = pokemon.speciesId != 0) }
                if (!pokemon.isNew) {
                    item("delete") { TextButton(state::delete) { Text("Delete from ${state.home}", color = MaterialTheme.colorScheme.error) } }
                }
            }
        }
    }
}

@Composable
private fun ExchangeButtons(state: EditorState, canExport: Boolean) = FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
    OutlinedButton({ state.showExchange(Exchange.EditorSet) }) { Text("Paste Showdown set") }
    OutlinedButton({ state.showExchange(Exchange.Export(state.name, at = null)) }, enabled = canExport) { Text("Export…") }
}

@Composable
private fun Header(pokemon: PokemonState, state: EditorState, wide: Boolean) = Row(
    Modifier.padding(start = if (wide) 16.dp else 4.dp, end = 16.dp, top = 8.dp, bottom = 8.dp),
    Arrangement.spacedBy(8.dp),
    Alignment.CenterVertically,
) {
    if (!wide) IconButton(state::close) { Icon(Icons.Previous, "Back") }
    Column(Modifier.weight(1f)) {
        Text(
            state.name + if (pokemon.shiny) " ★" else "",
            Modifier.semantics {
                heading()
                if (pokemon.shiny) contentDescription = "${state.name}, shiny"
            },
            style = MaterialTheme.typography.titleLarge,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
        )
        val legality = if (pokemon.legal) "Legal" else "Illegal"
        Text(
            "$legality · Lv. ${pokemon.level} · ${pokemon.species}",
            style = MaterialTheme.typography.bodyMedium,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
        )
        val status = if (pokemon.isNew) "New" else if (state.hasChanges) "Edited" else null
        Text(listOfNotNull(pokemon.place, status).joinToString(" · "), style = MaterialTheme.typography.bodySmall, maxLines = 1)
    }
    if (wide) TextButton(state::close) { Text("Close") }
    Button(state::store, enabled = pokemon.isNew || state.hasChanges) { Text("Save to ${state.home}") }
}

@Composable
private fun Tabs(pokemon: PokemonState, current: PageInfo, onShow: (String) -> Unit) {
    val tabs = pokemon.pages.filter { it.parent == null }
    val selected = tabs.indexOfFirst { it.id == (current.parent ?: current.id) }
    PrimaryScrollableTabRow(selected, edgePadding = 8.dp) {
        tabs.forEachIndexed { index, page ->
            Tab(index == selected, { onShow(page.id) }, text = { Text(page.title) })
        }
    }
}

private fun LazyListScope.childTitle(pokemon: PokemonState, page: PageInfo, onShow: (String) -> Unit) = item("title") {
    Row(verticalAlignment = Alignment.CenterVertically) {
        val parent = pokemon.pages.first { it.id == page.parent }
        IconButton({ onShow(parent.id) }) { Icon(Icons.Previous, "Back to ${parent.title}") }
        Text(page.title, Modifier.semantics { heading() }, style = MaterialTheme.typography.titleLarge)
    }
}

@Composable
private fun ChildPages(pages: List<PageInfo>, onShow: (String) -> Unit) = Column(Modifier.padding(top = 12.dp)) {
    pages.forEach { page ->
        OutlinedButton({ onShow(page.id) }, Modifier.fillMaxWidth()) {
            Text(page.title, Modifier.weight(1f))
            Icon(Icons.Next, contentDescription = null)
        }
    }
}
