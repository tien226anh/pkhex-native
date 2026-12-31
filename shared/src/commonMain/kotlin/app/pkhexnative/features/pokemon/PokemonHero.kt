package app.pkhexnative.features.pokemon

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.compositeOver
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.pkhexnative.core.PokemonType
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.Sprite
import app.pkhexnative.ui.SpriteKind
import app.pkhexnative.ui.Tag
import app.pkhexnative.ui.TypeColors
import app.pkhexnative.ui.meanings

/** What the top of a Pokémon shows. [legal] is null where it cannot be judged, and [problems] while they are not counted yet. */
class Hero(
    val name: String,
    val facts: List<String>,
    val sprite: String,
    val ballSprite: String? = null,
    val shiny: Boolean,
    val types: List<PokemonType>,
    val legal: Boolean?,
        val problems: Int?,
)

/** Who a Pokémon is, on the colours of its types. */
@Composable
fun PokemonHero(hero: Hero, modifier: Modifier = Modifier) {
    Row(
        modifier.fillMaxWidth().background(typeBackground(hero.types)).padding(start = 12.dp, end = 8.dp, top = 8.dp, bottom = 8.dp),
        verticalAlignment = Alignment.CenterVertically
    ) {
        Sprite(SpriteKind.Pokemon, hero.sprite, Modifier.padding(end = 12.dp).size(96.dp, 80.dp))
        Column(Modifier.weight(1f)) {
            Row(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
                Text(
                    hero.name,
                    Modifier.weight(1f, fill = false).semantics {
                        heading()
                        if (hero.shiny) contentDescription = "${hero.name}, shiny"
                    },
                    style = MaterialTheme.typography.titleLarge, maxLines = 1, overflow = TextOverflow.Ellipsis,
                )
                if (hero.shiny) Text(
                    "★",
                    color = MaterialTheme.meanings.shiny,
                    style = MaterialTheme.typography.titleMedium
                )
                hero.ballSprite?.let { Sprite(SpriteKind.Ball, it, Modifier.size(20.dp)) }
            }
            Text(
                hero.facts.joinToString(),
                style = MaterialTheme.typography.bodySmall,
                maxLines = 2,
                overflow = TextOverflow.Ellipsis
            )
            FlowRow(
                horizontalArrangement = Arrangement.spacedBy(6.dp),
                itemVerticalAlignment = Alignment.CenterVertically
            ) {
                TypeTags(hero.types)
                if (hero.legal != null) Legality(hero.legal, hero.problems)
            }
        }
    }
}

/** The colours of the types, from the first to the last. */
@Composable
internal fun typeBackground(types: List<PokemonType>): Brush {
    val panel = MaterialTheme.colorScheme.surfaceContainerLow
    val tint = MaterialTheme.meanings.typeTint
    val tints = types.map { TypeColors[it.id].copy(alpha = tint).compositeOver(panel) }
    return Brush.horizontalGradient(if (tints.isEmpty()) listOf(panel, panel) else listOf(tints.first(), tints.last()))
}

@Composable
internal fun TypeTags(types: List<PokemonType>) = types.forEach { Tag(it.name, Color.White, TypeColors[it.id]) }

/** @param onClick shows why */
@Composable
internal fun Legality(legal: Boolean, problems: Int?, onClick: (() -> Unit)? = null) {
    val click = if (onClick == null) Modifier else Modifier.clip(MaterialTheme.shapes.extraSmall)
        .clickable(onClickLabel = "Show the report", onClick = onClick)
    Box(click.heightIn(min = 36.dp), Alignment.Center) {
        if (legal) {
            Tag("Legal", MaterialTheme.meanings.good, MaterialTheme.meanings.goodContainer, icon = Icons.Check)
        } else {
            val text = when (problems) {
                null -> "Not legal"
                1 -> "1 problem"
                else -> "$problems problems"
            }
            Tag(text, MaterialTheme.colorScheme.error, MaterialTheme.colorScheme.errorContainer, icon = Icons.Warning)
        }
    }
}
