package app.pkhexnative

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.compositeOver
import androidx.compose.ui.graphics.luminance
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.openSave
import app.pkhexnative.core.saveEditors
import app.pkhexnative.ui.DarkColors
import app.pkhexnative.ui.DarkMeanings
import app.pkhexnative.ui.Icons
import app.pkhexnative.ui.LightColors
import app.pkhexnative.ui.LightMeanings
import app.pkhexnative.ui.TypeColors
import kotlin.math.max
import kotlin.math.min
import kotlin.test.Test
import kotlin.test.assertNotNull
import kotlin.test.assertTrue

class ThemeTest {
    private fun contrast(a: Color, b: Color): Float {
        val [one, two] = a.luminance() to b.luminance()
        return (max(one, two) + 0.05f) / (min(one, two) + 0.05f)
    }

    private fun check(name: String, front: Color, back: Color, atLeast: Float = 4.5f) {
        val found = contrast(front, back)
        assertTrue(found >= atLeast, "$name has a contrast of $found")
    }

    @Test
    fun textAndSignsCanBeReadInBothThemes() {
        for ((theme, colors, meanings) in listOf(Triple("light", LightColors, LightMeanings), Triple("dark", DarkColors, DarkMeanings))) {
            val texts = mapOf(
                "text" to colors.onSurface, "soft text" to colors.onSurfaceVariant, "accent" to colors.primary, "error" to colors.error,
                "notice" to colors.tertiary, "shiny" to meanings.shiny, "good" to meanings.good,
            )
            val surfaces = mapOf(
                "background" to colors.surface, "panel" to colors.surfaceContainerLow, "field" to colors.surfaceContainerHighest, "slot" to meanings.slot,
            )
            for ((name, text) in texts) for ((place, surface) in surfaces) check("$theme $name on $place", text, surface)
            check("$theme button", colors.onPrimary, colors.primary)
            check("$theme chosen", colors.onPrimaryContainer, colors.primaryContainer)
            check("$theme soft on chosen", colors.onSurfaceVariant, colors.primaryContainer)
            check("$theme legal", meanings.good, meanings.goodContainer)
            check("$theme illegal", colors.error, colors.errorContainer)
            check("$theme moving", colors.onTertiaryContainer, colors.tertiaryContainer)
            for ((place, surface) in surfaces) check("$theme outline on $place", colors.outline, surface, atLeast = 3f)
            TypeColors.all.forEachIndexed { type, color ->
                check("$theme name on type $type", colors.onSurface, color.copy(alpha = meanings.typeTint).compositeOver(colors.surfaceContainerLow))
            }
        }
        TypeColors.all.forEachIndexed { type, color -> check("type $type", Color.White, color) }
    }

    @Test
    fun everyEditorHasAnIcon() {
        val core = PkhexCore(nativeBridge())
        for (file in listOf("red.sav", "emerald.sav", "platinum.sav", "soulsilver.sav", "black2.sav", "battle-revolution.bin", "brilliant-diamond.bin")) {
            for (editor in core.saveEditors(core.openSave(sample(file), file).save!!).editors) {
                assertNotNull(Icons.named(editor.icon), "${editor.id}: ${editor.icon}")
            }
        }
    }
}
