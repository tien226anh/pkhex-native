package app.pkhexnative.features.pokemon

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectHorizontalDragGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.FormField
import app.pkhexnative.core.PageInfo
import app.pkhexnative.core.PokemonIssue
import app.pkhexnative.core.PokemonState
import app.pkhexnative.features.boxes.BoxState
import app.pkhexnative.ui.Action
import app.pkhexnative.ui.ActionButton
import app.pkhexnative.ui.Choosing
import app.pkhexnative.ui.FormSpace
import app.pkhexnative.ui.FormState
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.LinkRow
import app.pkhexnative.ui.PageTitle
import app.pkhexnative.ui.Picture
import app.pkhexnative.ui.Sprite
import app.pkhexnative.ui.SpriteKind
import app.pkhexnative.ui.TappableValue
import app.pkhexnative.ui.ToolRow
import app.pkhexnative.ui.Weight
import app.pkhexnative.ui.Wrong
import app.pkhexnative.ui.form
import app.pkhexnative.ui.meanings

/**
 * Everything about a Pokémon: what matters most, then the rest in sections that fold open, and what can be done with it.
 *
 * @param alone whether this is all that is on screen, so that moving it leads back to the box
 */
@Composable
fun PokemonCard(pokemon: PokemonState, state: EditorState, boxes: BoxState, alone: Boolean, modifier: Modifier = Modifier) =
    Surface(modifier, color = MaterialTheme.colorScheme.surfaceContainerLow) {
        Column {
            Content(pokemon, state, Modifier.weight(1f).fillMaxWidth())
            HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
            val [at, name] = pokemon.at to pokemon.name
            fun carry(copy: Boolean) {
                boxes.carry(at, name, copy)
                if (alone) state.close()
            }
            ToolRow(
                listOf(
                    Action("Move", Icons.Move) { carry(copy = false) },
                    Action("Copy", Icons.Copy) { carry(copy = true) },
                    Action("Replace", Icons.Import) { boxes.import(at) },
                    Action("Export", Icons.Export) { boxes.export(at, name) },
                    Action("Delete", Icons.Delete, destructive = true) { boxes.delete(at, name, close = alone) },
                ),
                Modifier.padding(horizontal = 8.dp, vertical = 4.dp),
            )
        }
        state.fixing?.let { FixDialog(it.found, state::applyFix, state::closeFix) }
    }

@Composable
private fun Content(pokemon: PokemonState, state: EditorState, modifier: Modifier) = BoxWithConstraints(modifier) {
    val space = FormSpace(maxWidth - SIDE * 2)
    val card = CardFields(pokemon.card)
    val list = rememberLazyListState()
    val folds = pokemon.pages.filter { it.parent == null }
    val open = pokemon.page?.let { page -> pokemon.pages.root(page.id) }

    // A section opens below what is on screen, so its title goes to the top.
    var opened by remember { mutableStateOf(open) }
    val above = 3 + (if (pokemon.issue != null) 1 else 0) + (if (card.moves != null) 1 else 0)
    LaunchedEffect(open) {
        if (open != null && open != opened) list.animateScrollToItem(above + folds.indexOfFirst { it.id == open })
        opened = open
    }

    LazyColumn(Modifier.fillMaxSize(), list) {
        item("card hero") { CardHero(pokemon, card, state) }
        pokemon.issue?.let { item("card issue") { Issue(it, state::findFix, Modifier.padding(start = SIDE, end = SIDE, top = 8.dp)) } }
        item("card facts") { Facts(card, state.card, space.width, Modifier.padding(horizontal = SIDE - 8.dp, vertical = 3.dp)) }
        item("card stats") { Stats(card, state, wide = space.width >= 400.dp, Modifier.padding(horizontal = SIDE)) }
        card.moves?.let { item("card moves") { Moves(it, state.card, Modifier.padding(horizontal = SIDE).padding(top = 6.dp, bottom = 12.dp)) } }
        for (page in folds) {
            item("fold ${page.id}") { Fold(page, open == page.id) { state.fold(page.id) } }
            if (open == page.id) opened(pokemon, state, space)
        }
    }
}

/** The page that leads to [id] and has none that leads to it. */
private fun List<PageInfo>.root(id: String): String = firstOrNull { it.id == id }?.parent?.let { root(it) } ?: id

/** What is in the section that is folded open. */
private fun LazyListScope.opened(pokemon: PokemonState, state: EditorState, space: FormSpace) {
    val page = pokemon.page ?: return
    val sides = Modifier.padding(horizontal = SIDE)
    val info = pokemon.pages.firstOrNull { it.id == page.id }
    pokemon.pages.firstOrNull { it.id == info?.parent }?.let { parent ->
        item("card back") { PageTitle(info?.title.orEmpty(), parent.title) { state.showPage(parent.id) } }
    }
    form(page, state.section, space, sides)
    val children = pokemon.pages.filter { it.parent == page.id }
    item("card children") {
        Column(Modifier.padding(horizontal = SIDE - 12.dp).padding(bottom = 10.dp)) {
            children.forEach { LinkRow(it.title, { state.showPage(it.id) }, about = it.summary) }
        }
    }
}

// The top

@Composable
private fun CardHero(pokemon: PokemonState, card: CardFields, state: EditorState) = Row(
    Modifier.fillMaxWidth().background(typeBackground(pokemon.types)).swipe(state::step)
        .padding(start = 8.dp, end = 12.dp, top = 3.dp, bottom = 3.dp),
    Arrangement.spacedBy(10.dp),
    Alignment.CenterVertically,
) {
    Sprite(SpriteKind.Pokemon, pokemon.sprite, Modifier.size(96.dp, 78.dp))
    Column(Modifier.weight(1f)) {
        card["nickname"]?.let { nickname ->
            var editing by remember { mutableStateOf(false) }
            Row(verticalAlignment = Alignment.CenterVertically) {
                TappableValue(
                    pokemon.name, "Nickname", { editing = true }, Modifier.weight(1f, fill = false), MaterialTheme.typography.titleLarge,
                )
                if (pokemon.shiny) Text(
                    "★",
                    Modifier.semantics { contentDescription = "Shiny" },
                    MaterialTheme.meanings.shiny,
                    style = MaterialTheme.typography.titleLarge
                )
            }
            Wrong(state.card.problem(nickname))
            if (editing) TextDialog(nickname, { editing = false }) { state.card.set(nickname, it) }
        }
        FlowRow(horizontalArrangement = Arrangement.spacedBy(6.dp), itemVerticalAlignment = Alignment.CenterVertically) {
            card["level"]?.let { level ->
                var editing by remember { mutableStateOf(false) }
                TappableValue("Level ${pokemon.level}", "Level", { editing = true })
                if (editing) LevelDialog(level, { editing = false }) { state.card.set(level, it) }
            }
            TypeTags(pokemon.types)
            Legality(pokemon.legal, pokemon.problems) { state.fold(LEGALITY) }
        }
        card["level"]?.let { Wrong(state.card.problem(it)) }
    }
}

/** Leads to the next Pokémon when the finger moves to the left, and to the previous one when it moves to the right. */
private fun Modifier.swipe(onStep: (direction: Int) -> Unit) = pointerInput(onStep) {
    var moved = 0f
    detectHorizontalDragGestures(
        onDragStart = { moved = 0f },
        onDragEnd = { if (moved <= -SWIPE.toPx()) onStep(1) else if (moved >= SWIPE.toPx()) onStep(-1) },
    ) { change, amount ->
        change.consume()
        moved += amount
    }
}

/** The first problem, and a button that solves all of them. */
@Composable
private fun Issue(issue: PokemonIssue, onFix: () -> Unit, modifier: Modifier) = Surface(
    modifier.fillMaxWidth(), MaterialTheme.shapes.small, MaterialTheme.colorScheme.errorContainer,
) {
    // The button goes below a text that is too long to be beside it.
    FlowRow(
        Modifier.padding(start = 12.dp, end = 4.dp, top = 4.dp, bottom = 4.dp), Arrangement.SpaceBetween, itemVerticalAlignment = Alignment.CenterVertically,
    ) {
        Text(
            issue.text, Modifier.padding(top = 2.dp, end = 8.dp, bottom = 2.dp), MaterialTheme.colorScheme.error,
            style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.Medium, maxLines = 4, overflow = TextOverflow.Ellipsis,
        )
        ActionButton("Fix", onFix, weight = Weight.Quiet)
    }
}

// The values

/** Nature, ability, item and species, as far as the game has them. */
@Composable
private fun Facts(card: CardFields, state: FormState, width: Dp, modifier: Modifier) {
    val facts = card.facts
    val columns = if (width >= 440.dp) facts.size.coerceAtLeast(1) else 2
    Column(modifier) {
        facts.chunked(columns).forEach { line ->
            Row(horizontalArrangement = Arrangement.spacedBy(4.dp)) {
                line.forEach { Fact(it, state, Modifier.weight(1f)) }
                repeat(columns - line.size) { Spacer(Modifier.weight(1f)) }
            }
        }
    }
}

@Composable
private fun Fact(field: FormField, state: FormState, modifier: Modifier) = Choosing(field, state) { choose ->
    Column(
        modifier.clip(MaterialTheme.shapes.small).clickable(!field.disabled, role = Role.DropdownList, onClick = choose)
            .heightIn(min = 44.dp).padding(horizontal = 8.dp, vertical = 3.dp),
    ) {
        Text(field.label, color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.bodySmall)
        Row(horizontalArrangement = Arrangement.spacedBy(4.dp), verticalAlignment = Alignment.CenterVertically) {
            if (field.picture != null) Picture(field.picture, Modifier.size(22.dp))
            TappableText(field.display.orEmpty().ifEmpty { "None" }, MaterialTheme.typography.bodyLarge)
        }
        Wrong(state.problem(field) ?: field.mark)
    }
}

/** A line that opens and closes a section, and says what is in it. */
@Composable
private fun Fold(page: PageInfo, open: Boolean, onToggle: () -> Unit) = Column {
    HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
    Row(
        Modifier.fillMaxWidth().clickable(role = Role.Button, onClick = onToggle)
            .semantics { stateDescription = if (open) "Open" else "Closed" }
            .heightIn(min = 46.dp).padding(horizontal = SIDE, vertical = 6.dp),
        Arrangement.spacedBy(10.dp),
        Alignment.CenterVertically,
    ) {
        Text(page.title, Modifier.widthIn(min = 82.dp), style = MaterialTheme.typography.titleSmall)
        Text(
            page.summary.orEmpty().takeUnless { open }.orEmpty(),
            Modifier.weight(1f),
            MaterialTheme.colorScheme.onSurfaceVariant,
            style = MaterialTheme.typography.bodySmall,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis
        )
        Icon(if (open) Icons.Up else Icons.Down, contentDescription = null, Modifier.size(16.dp), MaterialTheme.colorScheme.onSurfaceVariant)
    }
}

private const val LEGALITY = "legality"
private val SIDE = 16.dp
private val SWIPE = 56.dp
