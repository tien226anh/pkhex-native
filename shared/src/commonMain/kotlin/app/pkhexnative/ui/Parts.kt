package app.pkhexnative.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsFocusedAsState
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextField
import androidx.compose.material3.TextFieldDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.PathEffect
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

/** A surface for things that belong together. */
@Composable
fun Panel(modifier: Modifier = Modifier, content: @Composable ColumnScope.() -> Unit) =
    Surface(
        modifier,
        MaterialTheme.shapes.large,
        MaterialTheme.colorScheme.surfaceContainerLow
    ) { Column(content = content) }

/** The name of a part of a screen. */
@Composable
fun Heading(text: String, modifier: Modifier = Modifier) =
    Text(
        text,
        modifier.semantics { heading() },
        MaterialTheme.colorScheme.onSurface,
        style = MaterialTheme.typography.titleSmall
    )

/** A short fact on a colour of its own, such as a type. */
@Composable
fun Tag(text: String, color: Color, container: Color, modifier: Modifier = Modifier, icon: ImageVector? = null) = Row(
    modifier.clip(MaterialTheme.shapes.extraSmall).background(container).padding(horizontal = 9.dp, vertical = 3.dp),
    Arrangement.spacedBy(4.dp),
    Alignment.CenterVertically,
) {
    if (icon != null) Icon(icon, contentDescription = null, Modifier.size(14.dp), color)
    Text(
        text,
        color = color,
        style = MaterialTheme.typography.labelMedium,
        maxLines = 1,
        overflow = TextOverflow.Ellipsis
    )
}

/** A bar for a number, which stands next to it as text. */
@Composable
fun Meter(value: Long, max: Long, modifier: Modifier = Modifier, wrong: Boolean = false) {
    val colors = MaterialTheme.colorScheme
    Box(modifier.height(8.dp).clip(CircleShape).background(colors.outlineVariant)) {
        val part = if (max <= 0) 0f else (value.toFloat() / max).coerceIn(0f, 1f)
        if (part > 0) Box(
            Modifier.fillMaxHeight().fillMaxWidth(part).clip(CircleShape)
                .background(if (wrong) colors.error else colors.primary)
        )
    }
}

/** How much a button stands out. */
enum class Weight { Main, Normal, Quiet }

@Composable
fun ActionButton(
    text: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    weight: Weight = Weight.Normal,
    icon: ImageVector? = null,
    enabled: Boolean = true,
    destructive: Boolean = false,
) {
    val colors = MaterialTheme.colorScheme
    val container = when (weight) {
        Weight.Main -> colors.primary
        Weight.Normal -> colors.primaryContainer
        Weight.Quiet -> Color.Transparent
    }
    val content = if (destructive) colors.error else if (weight == Weight.Main) colors.onPrimary else colors.onSurface
    Button(
        onClick, modifier.heightIn(min = 44.dp), enabled, MaterialTheme.shapes.small,
        ButtonDefaults.buttonColors(
            container,
            content,
            disabledContainerColor = if (weight == Weight.Quiet) container else colors.surfaceContainerHighest
        ),
        elevation = null,
        border = if (weight == Weight.Quiet) ButtonDefaults.outlinedButtonBorder(enabled) else null,
        contentPadding = PaddingValues(horizontal = 14.dp, vertical = 8.dp),
    ) {
        if (icon != null) Icon(icon, contentDescription = null, Modifier.padding(end = 8.dp).size(20.dp))
        Text(text, maxLines = 2)
    }
}

/** Something the user can do, for a button or a menu. */
class Action(
    val label: String,
    val icon: ImageVector? = null,
    val enabled: Boolean = true,
    val destructive: Boolean = false,
    val run: () -> Unit,
)

/**
 * The first actions as buttons and the others in a menu, so that long rows do not hide what matters.
 *
 * @param most how many buttons there are at most
 * @param first the look of the first one. [Weight.Normal] beside others of the same kind would look like a choice that was made.
 */
@Composable
fun ActionRow(
    actions: List<Action>,
    modifier: Modifier = Modifier,
    most: Int = MOST_BUTTONS,
    first: Weight = Weight.Quiet
) = FlowRow(modifier, Arrangement.spacedBy(8.dp)) {
    val shown = if (actions.size <= most) actions.size else most - 1
    actions.take(shown).forEachIndexed { index, action ->
        val weight = if (index == 0) first else Weight.Quiet
        ActionButton(
            action.label,
            action.run,
            weight = weight,
            icon = action.icon,
            enabled = action.enabled,
            destructive = action.destructive
        )
    }
    if (shown < actions.size) {
        MenuButton(actions.drop(shown)) { open -> ActionButton("More", open, weight = Weight.Quiet, icon = Icons.Down) }
    }
}

/** A button that opens a menu. */
@Composable
fun MenuButton(actions: List<Action>, button: @Composable (open: () -> Unit) -> Unit) = Box {
    var open by remember { mutableStateOf(false) }
    button { open = true }
    DropdownMenu(open, { open = false }, shape = MaterialTheme.shapes.medium) {
        actions.forEach { action ->
            MenuEntry(action) { open = false }
        }
    }
}

@Composable
fun MenuEntry(action: Action, onChosen: () -> Unit = {}) {
    val color = if (action.destructive) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurface
    DropdownMenuItem(
        { Text(action.label, color = if (action.enabled) color else Color.Unspecified) },
        {
            onChosen()
            action.run()
        },
        leadingIcon = action.icon?.let { { Icon(it, contentDescription = null, Modifier.size(20.dp), color) } },
        enabled = action.enabled,
    )
}

/** The actions for one thing, as icons with their names below. They share a line. */
@Composable
fun ToolRow(actions: List<Action>, modifier: Modifier = Modifier) = Row(modifier.fillMaxWidth()) {
    actions.forEach { action ->
        Column(
            Modifier.weight(1f).clip(MaterialTheme.shapes.medium).clickable(action.enabled, role = Role.Button, onClick = action.run)
                .padding(vertical = 7.dp),
            Arrangement.spacedBy(3.dp),
            Alignment.CenterHorizontally,
        ) {
            val color = if (action.destructive) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurface
            Icon(action.icon ?: Icons.More, contentDescription = null, Modifier.size(22.dp), color)
            val style = MaterialTheme.typography.labelMedium
            Text(
                action.label, color = color, style = style, maxLines = 1, softWrap = false,
                autoSize = TextAutoSize.StepBased(minFontSize = 8.sp, maxFontSize = style.fontSize), // six of them have to fit
            )
        }
    }
}

/** A dotted line below a text, for values that can be tapped. */
fun Modifier.dotted(color: Color) = drawBehind {
    val y = size.height - 1.dp.toPx()
    val dots = PathEffect.dashPathEffect(floatArrayOf(0.1f, 4.dp.toPx()))
    drawLine(color, Offset(1.dp.toPx(), y), Offset(size.width, y), 1.5.dp.toPx(), StrokeCap.Round, dots)
}

/** A value that opens a dialog. [name] says what it is, where the value alone does not. */
@Composable
fun TappableValue(
    value: String, name: String, onClick: () -> Unit, modifier: Modifier = Modifier, style: TextStyle = MaterialTheme.typography.bodyLarge,
) = Box(
    modifier.clip(MaterialTheme.shapes.small).clickable(onClickLabel = "Change", role = Role.Button, onClick = onClick)
        .semantics(mergeDescendants = true) { contentDescription = name }.heightIn(min = 36.dp).padding(horizontal = 6.dp),
    Alignment.CenterStart,
) {
    Text(
        value, Modifier.dotted(MaterialTheme.colorScheme.onSurfaceVariant),
        style = style.copy(fontWeight = FontWeight.SemiBold), maxLines = 1, overflow = TextOverflow.Ellipsis,
    )
}

/** An entry of a list that leads somewhere. */
@Composable
fun LinkRow(
    title: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    about: String? = null,
    icon: ImageVector? = null,
    enabled: Boolean = true,
    end: ImageVector = Icons.Next,
) = Row(
    modifier.fillMaxWidth().clickable(enabled, onClick = onClick).heightIn(min = 56.dp)
        .padding(horizontal = 12.dp, vertical = 8.dp),
    Arrangement.spacedBy(12.dp),
    Alignment.CenterVertically,
) {
    val colors = MaterialTheme.colorScheme
    if (icon != null) {
        Box(
            Modifier.size(38.dp).clip(MaterialTheme.shapes.small).background(colors.primaryContainer),
            Alignment.Center
        ) {
            Icon(icon, contentDescription = null, Modifier.size(22.dp))
        }
    }
    Column(Modifier.weight(1f)) {
        Text(title, color = colors.onSurface, style = MaterialTheme.typography.bodyLarge)
        if (about != null) Text(about, color = colors.onSurfaceVariant, style = MaterialTheme.typography.bodySmall)
    }
    Icon(end, contentDescription = null, Modifier.size(18.dp), colors.onSurfaceVariant)
}

/** Entries below each other with a line between them. */
@Composable
fun <T> Entries(entries: List<T>, modifier: Modifier = Modifier, entry: @Composable (T) -> Unit) = Panel(modifier) {
    entries.forEachIndexed { index, item ->
        if (index > 0) HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
        entry(item)
    }
}

/** A field for one line of text, or more with [minLines]. */
@Composable
fun AppTextField(
    value: String,
    onChange: (String) -> Unit,
    label: String,
    modifier: Modifier = Modifier,
    help: String? = null,
    enabled: Boolean = true,
    isError: Boolean = false,
    leadingIcon: ImageVector? = null,
    trailing: (@Composable () -> Unit)? = null,
    keyboardOptions: KeyboardOptions = KeyboardOptions.Default,
    keyboardActions: KeyboardActions = KeyboardActions.Default,
    minLines: Int = 1,
        maxLines: Int = 1,
    container: Color = MaterialTheme.colorScheme.surfaceContainerHighest,
) {
    val colors = MaterialTheme.colorScheme
    val interaction = remember { MutableInteractionSource() }
    val focused by interaction.collectIsFocusedAsState()
    Column(modifier) {
        TextField(
            value, onChange,
            Modifier.fillMaxWidth().then(
                if (focused || isError) Modifier.border(
                    2.dp,
                    if (isError) colors.error else colors.primary,
                    MaterialTheme.shapes.small
                ) else Modifier,
            ),
            enabled = enabled,
            textStyle = MaterialTheme.typography.bodyLarge,
            label = { Text(label, maxLines = 1, overflow = TextOverflow.Ellipsis) },
            leadingIcon = leadingIcon?.let { { Icon(it, contentDescription = null) } },
            trailingIcon = trailing,
            isError = isError,
            keyboardOptions = keyboardOptions,
            keyboardActions = keyboardActions,
            singleLine = maxLines == 1,
            minLines = minLines,
            maxLines = maxLines,
            interactionSource = interaction,
            shape = MaterialTheme.shapes.small,
            colors = TextFieldDefaults.colors(
                focusedContainerColor = container,
                unfocusedContainerColor = container,
                disabledContainerColor = container, errorContainerColor = container,
                focusedIndicatorColor = Color.Transparent,
                unfocusedIndicatorColor = Color.Transparent,
                disabledIndicatorColor = Color.Transparent,
                errorIndicatorColor = Color.Transparent,
                unfocusedLabelColor = colors.onSurfaceVariant,
            ),
        )
        if (help != null) {
            Text(
                help, Modifier.padding(start = 12.dp, top = 4.dp, end = 12.dp),
                if (isError) colors.error else colors.onSurfaceVariant, style = MaterialTheme.typography.bodySmall,
            )
        }
    }
}

@Composable
fun SearchField(
    text: String, onChange: (String) -> Unit, modifier: Modifier = Modifier, label: String = "Search", help: String? = null,
    container: Color = MaterialTheme.colorScheme.surfaceContainerHighest,
) =
    AppTextField(text, onChange, label, modifier.fillMaxWidth(), help, leadingIcon = Icons.Search, container = container)

/** More would wrap on a phone. */
private const val MOST_BUTTONS = 3
