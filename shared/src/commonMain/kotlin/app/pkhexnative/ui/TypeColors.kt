package app.pkhexnative.ui

import androidx.compose.ui.graphics.Color

/** A colour for each type of Pokémon, by its number in PKHeX.Core. White text can be read on all of them. */
object TypeColors {
    internal val all = listOf(
        0xFF747474, // Normal
        0xFFA4660E, // Fighting
        0xFF507998, // Flying
        0xFF9354CB, // Poison
        0xFF986B38, // Ground
        0xFF79755D, // Rock
        0xFF767833, // Bug
        0xFF6E4570, // Ghost
        0xFF4C798E, // Steel
        0xFFBC5633, // Fire
        0xFF4377B0, // Water
        0xFF4A8135, // Grass
        0xFF907000, // Electric
        0xFFB65565, // Psychic
        0xFF387D8C, // Ice
        0xFF535CA8, // Dragon
        0xFF4C4948, // Dark
        0xFFA457A0, // Fairy
    ).map { Color(it) }

    operator fun get(type: Int): Color = all.getOrElse(type) { all[0] }
}
