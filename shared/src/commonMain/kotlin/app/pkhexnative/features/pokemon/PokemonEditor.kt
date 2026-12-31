package app.pkhexnative.features.pokemon

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PageInfo
import app.pkhexnative.core.PokemonState
import app.pkhexnative.features.exchange.Exchange
import app.pkhexnative.ui.Action
import app.pkhexnative.ui.ActionButton
import app.pkhexnative.ui.FormList
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.LinkRow
import app.pkhexnative.ui.MenuButton
import app.pkhexnative.ui.PageTabs
import app.pkhexnative.ui.PageTitle
import app.pkhexnative.ui.Weight
import app.pkhexnative.ui.form

/** [wide] is true when this sits beside the box, so it is closed rather than left. */
@Composable
fun PokemonEditor(pokemon: PokemonState, state: EditorState, wide: Boolean, modifier: Modifier = Modifier) =
    Surface(modifier, color = MaterialTheme.colorScheme.surfaceContainerLow) {
        Column {
            Place(pokemon, state, wide)
            val facts = listOfNotNull(
                pokemon.species.takeIf { it != state.name }, "Level ${pokemon.level}", pokemon.gender?.lowercase(),
            )
            val hero = Hero(
                state.name,
                facts,
                pokemon.sprite,
                null,
                pokemon.shiny,
                pokemon.types,
                pokemon.legal,
                pokemon.problems
            )
            PokemonHero(hero, onLegality = { state.showPage(LEGALITY) })
            val current = pokemon.pages.first { it.id == pokemon.page.id }
            PageTabs(pokemon.pages.filter { it.parent == null }, current.parent ?: current.id, state::showPage)
            // Every page starts at its top.
            key(current.id) {
                FormList(Modifier.weight(1f).fillMaxWidth()) { space ->
                    pokemon.pages.firstOrNull { it.id == current.parent }?.let { parent ->
                        item("title") { PageTitle(current.title, parent.title) { state.showPage(parent.id) } }
                    }
                    form(pokemon.page, state, space)
                    val children = pokemon.pages.filter { it.parent == current.id }
                    if (children.isNotEmpty()) item("pages") { ChildPages(children, state::showPage) }
                }
            }
            HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
            BottomBar(pokemon, state)
        }
    }

/** Which slot this is, and the way out. */
@Composable
private fun Place(pokemon: PokemonState, state: EditorState, wide: Boolean) = Row(
    Modifier.padding(start = if (wide) 16.dp else 4.dp, end = 4.dp), verticalAlignment = Alignment.CenterVertically,
) {
    if (!wide) IconButton(state::close) { Icon(Icons.Previous, "Back") }
    Text(
        pokemon.place,
        Modifier.weight(1f),
        style = MaterialTheme.typography.titleSmall,
        maxLines = 1,
        overflow = TextOverflow.Ellipsis
    )
    MenuButton(
        listOf(
            Action("Paste Showdown set", Icons.Paste) { state.showExchange(Exchange.EditorSet) },
            Action(
                "Export…",
                Icons.Export,
                enabled = pokemon.speciesId != 0
            ) { state.showExchange(Exchange.Export(state.name, at = null)) },
        ),
    ) { open -> IconButton(open) { Icon(Icons.More, "More actions") } }
    if (wide) IconButton(state::close) { Icon(Icons.Close, "Close") }
}

@Composable
private fun BottomBar(pokemon: PokemonState, state: EditorState) = Row(
    Modifier.padding(horizontal = 12.dp, vertical = 8.dp), Arrangement.spacedBy(8.dp), Alignment.CenterVertically,
) {
    if (!pokemon.isNew) {
        IconButton(state::delete) {
            Icon(
                Icons.Delete,
                "Delete from ${state.home}",
                tint = MaterialTheme.colorScheme.error
            )
        }
    }
    val status = if (pokemon.isNew) "New" else if (state.hasChanges) "Edited" else "No changes"
    Text(
        status,
        Modifier.weight(1f),
        MaterialTheme.colorScheme.onSurfaceVariant,
        textAlign = TextAlign.End,
        maxLines = 1,
        style = MaterialTheme.typography.bodySmall,
    )
    ActionButton(
        "Save to ${state.home}",
        state::store,
        weight = Weight.Main,
        enabled = pokemon.isNew || state.hasChanges
    )
}

@Composable
private fun ChildPages(pages: List<PageInfo>, onShow: (String) -> Unit) = Column(Modifier.padding(top = 4.dp)) {
    pages.forEach { page ->
        HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
        LinkRow(page.title, { onShow(page.id) })
    }
}

private const val LEGALITY = "legality"
