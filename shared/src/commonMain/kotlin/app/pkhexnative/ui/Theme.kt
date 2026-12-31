package app.pkhexnative.ui

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.ColorScheme
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

/**
 * Grey surfaces with panels on them, and one colour for what can be done. All other colours have a meaning.
 *
 * Panels are [ColorScheme.surfaceContainerLow], and fields on them [ColorScheme.surfaceContainerHighest].
 */
@Composable
fun AppTheme(dark: Boolean = isSystemInDarkTheme(), content: @Composable () -> Unit) =
    CompositionLocalProvider(LocalMeanings provides if (dark) DarkMeanings else LightMeanings) {
        MaterialTheme(
            if (dark) DarkColors else LightColors,
            shapes = AppShapes,
            typography = AppTypography,
            content = content
        )
    }

/** Colours that Material has no name for. */
class Meanings(val good: Color, val goodContainer: Color, val shiny: Color, val slot: Color, val typeTint: Float)

val MaterialTheme.meanings: Meanings
    @Composable @ReadOnlyComposable get() = LocalMeanings.current

internal val LightMeanings =
    Meanings(Color(0xFF1B7043), Color(0xFFD9F0E2), Color(0xFF855200), Color(0xFFEAEFF2), typeTint = 0.24f)
internal val DarkMeanings =
    Meanings(Color(0xFF7FD6A2), Color(0xFF16402A), Color(0xFFF0BE5A), Color(0xFF202B33), typeTint = 0.30f)

private val LocalMeanings = staticCompositionLocalOf { LightMeanings }

internal val LightColors = colors(
    lightColorScheme(),
    background = 0xFFE9EDF0,
    panel = 0xFFFFFFFF,
    field = 0xFFF1F4F6,
    line = 0xFFD5DCE1,
    outline = 0xFF76858F,
    ink = 0xFF17222B,
    soft = 0xFF51606B,
    accent = 0xFF00617A,
    onAccent = 0xFFFFFFFF,
    accentContainer = 0xFFD2ECF3,
    notice = 0xFF855200,
    noticeContainer = 0xFFFBEBCB,
    bad = 0xFFB3261E,
    badContainer = 0xFFFBE1DE,
)

internal val DarkColors = colors(
    darkColorScheme(),
    background = 0xFF0F161B,
    panel = 0xFF182229,
    field = 0xFF212D35,
    line = 0xFF2F3D46,
    outline = 0xFF7F909A,
    ink = 0xFFE8EEF1,
    soft = 0xFFA3B2BB,
    accent = 0xFF62CFE8,
    onAccent = 0xFF00323F,
    accentContainer = 0xFF14414E,
    notice = 0xFFF0BE5A,
    noticeContainer = 0xFF46340F,
    bad = 0xFFFFB1A8,
    badContainer = 0xFF5A1F1A,
)

private fun colors(
    base: ColorScheme,
    background: Long,
    panel: Long,
    field: Long,
    line: Long,
    outline: Long,
    ink: Long,
    soft: Long,
    accent: Long,
    onAccent: Long,
    accentContainer: Long,
    notice: Long,
    noticeContainer: Long,
    bad: Long,
    badContainer: Long,
) = base.copy(
    primary = Color(accent),
    onPrimary = Color(onAccent),
    primaryContainer = Color(accentContainer),
    onPrimaryContainer = Color(ink),
    secondary = Color(soft),
    onSecondary = Color(background),
    secondaryContainer = Color(accentContainer),
    onSecondaryContainer = Color(ink),
    tertiary = Color(notice),
    onTertiary = Color(background),
    tertiaryContainer = Color(noticeContainer),
    onTertiaryContainer = Color(ink),
    error = Color(bad),
    onError = Color(background),
    errorContainer = Color(badContainer),
    onErrorContainer = Color(ink),
    background = Color(background),
    onBackground = Color(ink),
    surface = Color(background),
    onSurface = Color(ink),
    surfaceVariant = Color(field),
    onSurfaceVariant = Color(soft),
    surfaceTint = Color(accent),
    surfaceContainerLowest = Color(panel),
    surfaceContainerLow = Color(panel),
    surfaceContainer = Color(panel),
    surfaceContainerHigh = Color(panel),
    surfaceContainerHighest = Color(field),
    outline = Color(outline),
    outlineVariant = Color(line),
)

private val AppShapes = Shapes(
    extraSmall = RoundedCornerShape(8.dp),
    small = RoundedCornerShape(10.dp),
    medium = RoundedCornerShape(14.dp),
    large = RoundedCornerShape(16.dp),
    extraLarge = RoundedCornerShape(22.dp),
)

private val AppTypography = Typography().run {
    // Numbers that are as wide as each other do not jump when they change.
    fun TextStyle.even() = copy(fontFeatureSettings = "tnum")
    copy(
        headlineMedium = headlineMedium.copy(fontWeight = FontWeight.Bold),
        headlineSmall = headlineSmall.copy(fontWeight = FontWeight.Bold),
        titleLarge = titleLarge.copy(fontSize = 20.sp, lineHeight = 26.sp, fontWeight = FontWeight.Bold),
        titleMedium = titleMedium.copy(fontSize = 17.sp, fontWeight = FontWeight.SemiBold, letterSpacing = 0.sp),
        titleSmall = titleSmall.copy(fontWeight = FontWeight.SemiBold, letterSpacing = 0.sp),
        bodyLarge = bodyLarge.copy(fontSize = 15.sp, lineHeight = 21.sp, letterSpacing = 0.sp).even(),
        bodyMedium = bodyMedium.copy(letterSpacing = 0.sp).even(),
        bodySmall = bodySmall.copy(fontSize = 13.sp, lineHeight = 17.sp, letterSpacing = 0.sp).even(),
        labelLarge = labelLarge.copy(fontWeight = FontWeight.SemiBold, letterSpacing = 0.sp),
        labelMedium = labelMedium.copy(letterSpacing = 0.sp),
        labelSmall = labelSmall.copy(letterSpacing = 0.sp).even(),
    )
}
