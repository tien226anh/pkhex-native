package app.pkhexnative.features.pokemon

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import app.pkhexnative.AppState
import app.pkhexnative.Notice
import app.pkhexnative.core.FormAction
import app.pkhexnative.core.FormField
import app.pkhexnative.core.FormPage
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.PokemonChanged
import app.pkhexnative.core.PokemonFix
import app.pkhexnative.core.PokemonState
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.core.SlotRef
import app.pkhexnative.core.applyFix
import app.pkhexnative.core.applySet
import app.pkhexnative.core.closePokemon
import app.pkhexnative.core.editImport
import app.pkhexnative.core.findFix
import app.pkhexnative.core.legalMoves
import app.pkhexnative.core.loadPokemon
import app.pkhexnative.core.pokemonPage
import app.pkhexnative.core.runAction
import app.pkhexnative.core.setField
import app.pkhexnative.features.forms.FormEditing
import app.pkhexnative.ui.FormOptions
import app.pkhexnative.ui.FormState
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.JsonElement

/** The Pokémon on the card, or the empty slot that the user chose. Every change is stored at once. */
class EditorState internal constructor(
    app: AppState,
    core: PkhexCore,
    private val scope: CoroutineScope,
    worker: CoroutineDispatcher,
) : FormEditing(app, core, worker) {
    var pokemon by mutableStateOf<PokemonState?>(null)
        private set

    val card: FormState = PageForm { pokemon?.card }

    /** The page below the card that is folded open. */
    val section: FormState = PageForm { pokemon?.page }

    private var legalMoves by mutableStateOf<Set<Int>?>(null)

    /** The search for what makes the Pokémon legal, while it is on screen. */
    var fixing by mutableStateOf<Fixing?>(null)
        private set

    /** @property found null while the search is running */
    class Fixing(val found: PokemonFix? = null)

    // Opening and closing

    fun open(at: SlotRef) = app.run {
        if (pokemon?.at == at) return@run
        leave()
        load(app.save ?: return@run, at)
    }

    /** Opens the next (1) or previous (-1) Pokémon in the same box or party. After the last one comes the first. */
    fun step(direction: Int) = app.run {
        leave()
        val at = pokemon?.at ?: return@run
        val used = app.boxes.beside(at).filter { it.pokemon != null || it.at == at }.map { it.at }
        val next = used[(used.indexOf(at) + direction).mod(used.size)]
        if (next != at) load(app.save ?: return@run, next)
    }

    fun close() = app.run {
        leave()
        closeNow()
    }

    internal suspend fun closeNow() {
        app.save?.let { save -> withContext(worker) { core.closePokemon(save) } }
        reset()
    }

    /** Shows what is in a slot now, for when the save changed in another way. */
    internal suspend fun reload(save: SaveInfo, at: SlotRef? = pokemon?.at) {
        if (at != null && pokemon != null) load(save, at)
    }

    private suspend fun load(save: SaveInfo, at: SlotRef) {
        val now = withContext(worker) { core.loadPokemon(save, at, pokemon?.page?.id) }
        forget()
        legalMoves = null
        pokemon = now
    }

    private fun reset() {
        pokemon = null
        fixing = null
        legalMoves = null
        forget()
    }

    /** For when another save is open, whose lists differ. */
    internal fun forgetSave() {
        reset()
        lists.clear()
    }

    // Editing

    /** Folds a page open, or the open one shut. Only one can be open. */
    fun fold(id: String) = show(id.takeIf { pokemon?.page.let { open -> open?.id != it && open?.parent != it } })

    override fun showPage(id: String) = show(id)

    private fun show(page: String?) = app.run {
        leave()
        val save = app.save ?: return@run
        if (pokemon != null) pokemon = withContext(worker) { core.pokemonPage(save, page) }
    }

    override suspend fun store(save: SaveInfo, page: String, field: String, value: JsonElement) =
        change { core.setField(save, page, field, value, pokemon?.page?.id) }

    override suspend fun act(save: SaveInfo, page: String, action: FormAction) =
        change { core.runAction(save, page, action.id, pokemon?.page?.id) }

    private suspend fun change(change: () -> PokemonChanged) {
        val changed = try {
            withContext(worker) { change() }
        } catch (e: PkhexException) {
            // What is on screen can be the preview of a value that was refused.
            app.save?.let { save -> pokemon = withContext(worker) { core.pokemonPage(save, pokemon?.page?.id) } }
            throw e
        }
        show(changed.save, changed.pokemon)
    }

    private suspend fun show(save: SaveInfo, changed: PokemonState) {
        forgetProblems()
        pokemon = changed
        app.show(save)
    }

    /** Changes the Pokémon to what a Showdown set says, or makes a new one in an empty slot. */
    internal suspend fun applySet(text: String): List<String> {
        leave()
        val save = app.save ?: return emptyList()
        val changed = withContext(worker) { core.applySet(save, text, pokemon?.page?.id) }
        show(changed.save, changed.pokemon)
        return changed.notes
    }

    /**
     * Puts a Pokémon that was imported in a slot and opens it.
     *
     * @param at null for the first empty one
     */
    internal suspend fun openImport(item: Int, at: SlotRef?) {
        leave()
        val save = app.save ?: return
        val changed = withContext(worker) { core.editImport(save, item, at) }
        legalMoves = null
        show(changed.save, changed.pokemon)
    }

    // Making it legal

    fun findFix() {
        val search = Fixing()
        fixing = search
        app.run {
            try {
                leave()
                // Closed before it began, or the Pokémon is gone.
                if (fixing !== search) return@run
                val save = app.save ?: return@run
                val found = withContext(worker) { core.findFix(save) }
                if (fixing === search) fixing = Fixing(found)
            } finally {
                if (fixing === search) fixing = null
            }
        }
    }

    /** Changes nothing. A search that is still running ends by itself. */
    fun closeFix() {
        fixing = null
    }

    fun applyFix() {
        fixing = null
        app.run {
            val save = app.save ?: return@run
            change { core.applyFix(save, pokemon?.page?.id) }
            app.tell(Notice("${pokemon?.name} is legal now."))
        }
    }

    // Dragging a slider

    private var dragged: Pair<FormField, JsonElement>? = null
    private var dragging: Job? = null

    /** Shows what the Pokémon would be with a value of the card. Only the latest one counts, so slow phones keep up. */
    fun preview(field: FormField, value: JsonElement) {
        dragged = field to value
        if (dragging?.isActive == true) return
        dragging = scope.launch {
            while (true) {
                val [latest, position] = dragged ?: break
                dragged = null
                val save = app.save ?: break
                try {
                    pokemon = withContext(worker) {
                        core.setField(save, PokemonState.CARD, latest.id, position, pokemon?.page?.id, preview = true).pokemon
                    }
                } catch (_: PkhexException) {
                    // Storing it will say why.
                }
            }
        }
    }

    /** Stores the value where the user let go. */
    fun drop(field: FormField, value: JsonElement) {
        dragged = null
        app.run { dragging?.join() }
        card.set(field, value)
    }

    // Options

    override fun options(page: FormPage?, field: FormField): FormOptions? {
        val all = super.options(page, field) ?: return null
        if (field.list != MOVES) return all
        return FormOptions(all.options, recommended = legalMoves ?: return null, recommendedLabel = "Legal")
    }

    override fun loadOptions(page: FormPage?, field: FormField) {
        super.loadOptions(page, field)
        if (field.list == MOVES) {
            app.run {
                val save = app.save ?: return@run
                legalMoves = withContext(worker) { core.legalMoves(save) }
            }
        }
    }

    private companion object {
        const val MOVES = "moves"
    }
}
