package app.pkhexnative.features.boxes

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.size
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.Stable
import androidx.compose.runtime.derivedStateOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.pointer.AwaitPointerEventScope
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.input.pointer.PointerEventType
import androidx.compose.ui.input.pointer.PointerType
import androidx.compose.ui.input.pointer.isAltPressed
import androidx.compose.ui.input.pointer.isPrimaryPressed
import androidx.compose.ui.input.pointer.isSecondaryPressed
import androidx.compose.ui.input.pointer.isShiftPressed
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.layout.onGloballyPositioned
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.round
import app.pkhexnative.core.SlotInfo
import kotlinx.coroutines.delay

/** A Pokémon under the mouse. */
data class Drag(val slot: SlotInfo, val position: Offset, val copy: Boolean, val overwrite: Boolean)

/**
 * Follows the mouse over all slots. Dragging makes two Pokémon trade places. With Shift it copies, and with Alt it
 * replaces the other one, as in PKHeX. Touch uses long presses instead, because dragging scrolls there.
 */
@Stable
class Dragging {
    var drag by mutableStateOf<Drag?>(null)
        private set

    /** Where a slot is on screen. What it holds changes with the box. */
    private class Place(slot: SlotInfo) {
        var slot by mutableStateOf(slot)
        var coordinates: LayoutCoordinates? = null
    }

    private val places = mutableSetOf<Place>()
    private var under by mutableStateOf<Place?>(null)

    /** The slot under the mouse, dragging or not. */
    val hovered get() = under?.slot

    /** Whether fingers are in use, so that a long press shows the actions. */
    var touch by mutableStateOf(true)
        private set

    /** Where a dragged Pokémon turns the page: to the previous box (-1) or the next (1). */
    val turning by derivedStateOf {
        val position = drag?.position ?: return@derivedStateOf 0
        arrows.entries.firstOrNull { (_, place) -> place.contains(position) }?.key ?: 0
    }
    val target get() = hovered?.takeIf { drag != null && it.editable && it.at != drag?.slot?.at }

    private var area: LayoutCoordinates? = null
    private val arrows = mutableMapOf<Int, LayoutCoordinates>()

    /** Marks a slot, so that its place is known. */
    @Composable
    fun Modifier.slot(slot: SlotInfo): Modifier {
        val place = remember { Place(slot) }
        SideEffect { place.slot = slot }
        DisposableEffect(place) {
            places += place
            onDispose {
                places -= place
                if (under == place) under = null
            }
        }
        return onGloballyPositioned { place.coordinates = it }
    }

    /** Marks the button that shows the previous (-1) or next (1) box. */
    fun Modifier.arrow(direction: Int) = onGloballyPositioned { arrows[direction] = it }

    private fun LayoutCoordinates.contains(position: Offset): Boolean {
        val area = area?.takeIf { it.isAttached } ?: return false
        return isAttached && area.localBoundingBoxOf(this).contains(position)
    }

    private fun find(position: Offset) = places.firstOrNull { it.coordinates?.contains(position) == true }

    /**
     * Belongs around everything that is marked.
     *
     * @param menuOpen while it is, a mouse that is nudged does not turn the sheet for fingers into a menu
     */
    fun Modifier.area(
        menuOpen: () -> Boolean,
        onMenu: (SlotInfo) -> Unit,
        onDrop: (from: SlotInfo, to: SlotInfo, copy: Boolean, overwrite: Boolean) -> Unit
    ) =
        onGloballyPositioned { area = it }.pointerInput(Unit) {
            awaitPointerEventScope { while (true) follow(viewConfiguration.touchSlop / 2, menuOpen, onMenu, onDrop) }
        }

    /** The slot where the button went down, until it is clear whether this is a click. */
    private var pressed: Pair<SlotInfo, Offset>? = null
    private var slowClick: (() -> Unit)? = null

    /** A mouse button held still for a while may still become a drag, so [click] waits until it is released. */
    fun onSlowClick(click: () -> Unit) {
        slowClick = click
    }

    private suspend fun AwaitPointerEventScope.follow(
        slop: Float,
        menuOpen: () -> Boolean,
        onMenu: (SlotInfo) -> Unit,
        onDrop: (SlotInfo, SlotInfo, Boolean, Boolean) -> Unit,
    ) {
        // Before the slots get the event, so that a drag is not a click for them.
        val event = awaitPointerEvent(PointerEventPass.Initial)
        val change = event.changes.first()
        // A press on something above, such as a menu, also arrives here, but not as a press. A slot would take it for a click.
        if (event.type != PointerEventType.Press && change.pressed && !change.previousPressed) change.consume()
        val fingers = change.type != PointerType.Mouse
        if (!menuOpen()) touch = fingers
        if (touch || fingers) {
            under = null
            return
        }
        under = if (event.type == PointerEventType.Exit && drag == null) null else find(change.position)
        when (event.type) {
            PointerEventType.Press -> {
                if (event.buttons.isSecondaryPressed) {
                    hovered?.let(onMenu)
                    // The menu gets all events from now on, so this would not notice the mouse leaving.
                    under = null
                } else if (event.buttons.isPrimaryPressed) {
                    pressed = hovered?.takeIf { it.pokemon != null }?.let { it to change.position }
                }
            }

            PointerEventType.Move, PointerEventType.Enter, PointerEventType.Exit -> {
                val (slot, start) = pressed ?: return
                if (drag == null && (change.position - start).getDistance() < slop) return
                val keys = event.keyboardModifiers
                drag = Drag(
                    slot,
                    change.position,
                    copy = keys.isShiftPressed || !slot.editable,
                    overwrite = keys.isAltPressed
                )
                event.changes.forEach { it.consume() }
            }

            PointerEventType.Release -> {
                val (dragged, to) = drag to target
                val click = slowClick
                pressed = null
                slowClick = null
                drag = null
                if (dragged == null) {
                    click?.invoke()
                    return
                }
                event.changes.forEach { it.consume() }
                val keys = event.keyboardModifiers
                if (to != null) onDrop(
                    dragged.slot,
                    to,
                    keys.isShiftPressed || !dragged.slot.editable,
                    keys.isAltPressed
                )
            }
        }
    }
}

/** The picture that follows the mouse. */
@Composable
fun DraggedPokemon(drag: Drag) = Box(Modifier.offset { drag.position.round() + IntOffset(10, 10) }) {
    drag.slot.pokemon?.let { PokemonSprite(it, Modifier.size(68.dp, 56.dp)) }
}

/** Turns the page while a dragged Pokémon rests on an arrow. */
@Composable
fun TurnPages(dragging: Dragging, onTurn: (direction: Int) -> Unit) {
    val direction = dragging.turning
    if (direction == 0) return
    LaunchedEffect(direction) {
        while (true) {
            delay(600)
            onTurn(direction)
        }
    }
}
