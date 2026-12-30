package app.pkhexnative.features.pokemon

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import app.pkhexnative.AppState
import app.pkhexnative.Prompt
import app.pkhexnative.core.FormAction
import app.pkhexnative.core.FormField
import app.pkhexnative.core.FormOption
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.PokemonState
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.core.SlotRef
import app.pkhexnative.core.applySet
import app.pkhexnative.core.closePokemon
import app.pkhexnative.core.deletePokemon
import app.pkhexnative.core.editImport
import app.pkhexnative.core.legalMoves
import app.pkhexnative.core.list
import app.pkhexnative.core.loadPokemon
import app.pkhexnative.core.pokemonPage
import app.pkhexnative.core.runAction
import app.pkhexnative.core.setField
import app.pkhexnative.core.storePokemon
import app.pkhexnative.features.exchange.Exchange
import app.pkhexnative.ui.FormOptions
import app.pkhexnative.ui.FormState
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonPrimitive

/** The Pokémon being edited. Its changes reach the save when the user puts it back in its slot. */
class EditorState internal constructor(
    private val app: AppState,
    private val core: PkhexCore,
    private val worker: CoroutineDispatcher,
) : FormState {
    var pokemon by mutableStateOf<PokemonState?>(null)
        private set

    private data class FieldId(val page: String, val field: String, val number: Boolean)

    /** Text that is not applied yet. It is applied when the user leaves the field, and before anything else happens. */
    private val typed = mutableStateMapOf<FieldId, String>()
    private val problems = mutableStateMapOf<FieldId, String>()
    private val lists = mutableStateMapOf<String, List<FormOption>>()
    private var legalMoves by mutableStateOf<Set<Int>?>(null)

    /** Whether there is anything to lose that is not in the slot. */
    val hasChanges get() = pokemon?.dirty == true || typed.isNotEmpty()

    val name get() = pokemon?.let { if (it.egg) "Egg" else it.nickname.ifBlank { it.species } }.orEmpty()

    /** Where the Pokémon belongs, for texts. */
    val home get() = if (pokemon?.at?.area == SlotRef.PARTY) "party" else "box"

    // Opening and closing

    fun open(at: SlotRef) {
        if (pokemon?.at == at) return
        ifChangesMayBeLost("Discard and open") {
            edit { save, _ -> core.loadPokemon(save, at) }
        }
    }

    /**
     * Opens a Pokémon that is about to be imported. It stays an unsaved change until it is stored.
     *
     * @param at the slot it is for, or null for the first empty one
     */
    fun openImport(item: Int, at: SlotRef?, onOpened: () -> Unit) = ifChangesMayBeLost("Discard and open") {
        app.run {
            val save = app.save ?: return@run
            pokemon = withContext(worker) { core.editImport(save, item, at) }
            problems.clear()
            legalMoves = null
            app.updateRecovery()
            onOpened()
        }
    }

    /** Changes the Pokémon to what a Showdown set says. */
    fun applySet(text: String, onApplied: (notes: List<String>) -> Unit) = app.run {
        applyTyped()
        val save = app.save ?: return@run
        val page = pokemon?.page?.id ?: return@run
        val applied = withContext(worker) { core.applySet(save, page, text) }
        pokemon = applied.pokemon
        problems.clear()
        app.updateRecovery()
        onApplied(applied.notes)
    }

    fun close() = ifChangesMayBeLost("Discard") {
        app.run {
            val save = app.save ?: return@run
            withContext(worker) { core.closePokemon(save) }
            clear()
            app.updateRecovery()
        }
    }

    fun ifChangesMayBeLost(accept: String, action: () -> Unit) = app.run {
        if (hasChanges) {
            app.ask(Prompt("Discard the changes to $name?", "They are not in the $home yet, so they will be lost.", accept, onAccept = {
                typed.clear()
                action()
            }))
        } else {
            action()
        }
    }

    /** For when another save is open, whose lists differ. */
    internal fun reset() {
        clear()
        lists.clear()
    }

    private fun clear() {
        pokemon = null
        typed.clear()
        problems.clear()
        legalMoves = null
    }

    /** Shows what is in the slot after the save changed in another way. Unfinished edits stay. */
    internal suspend fun refresh(save: SaveInfo) {
        if (!hasChanges) reload(save)
    }

    /** Shows what is in a slot now. This drops unfinished edits. */
    internal suspend fun reload(save: SaveInfo, at: SlotRef? = pokemon?.at) {
        val current = pokemon ?: return
        val now = withContext(worker) { core.loadPokemon(save, at ?: current.at, current.page.id) }
        typed.clear()
        problems.clear()
        if (now.isNew && !current.isNew) {
            withContext(worker) { core.closePokemon(save) }
            clear()
        } else {
            pokemon = now
        }
    }

    fun showExchange(exchange: Exchange) = app.exchange.show(exchange)

    // Storing

    fun store() = app.run { storeNow() }

    internal suspend fun storeNow() {
        applyTyped()
        val save = app.save ?: return
        val current = pokemon ?: return
        val stored = withContext(worker) { core.storePokemon(save, current.page.id) }
        pokemon = stored.pokemon
        app.show(stored.save)
    }

    fun delete() {
        val current = pokemon ?: return
        ifChangesMayBeLost("Delete it") {
            app.run {
                val save = app.save ?: return@run
                val changed = withContext(worker) {
                    core.deletePokemon(save, current.at).also { core.closePokemon(it) }
                }
                clear()
                app.show(changed)
            }
        }
    }

    // Editing

    fun showPage(id: String) = edit { save, _ -> core.pokemonPage(save, id) }

    override fun set(field: FormField, value: JsonElement) = edit { save, page -> core.setField(save, page, field.id, value) }

    override fun run(action: FormAction) {
        val act = { edit { save, page -> core.runAction(save, page, action.id) } }
        if (action.confirm == null) act() else app.ask(Prompt(action.label, action.confirm, accept = "Change", onAccept = act))
    }

    private fun edit(change: (SaveInfo, page: String) -> PokemonState) = app.run {
        applyTyped()
        val save = app.save ?: return@run
        val page = pokemon?.page?.id.orEmpty()
        pokemon = withContext(worker) { change(save, page) }
        problems.clear()
        app.updateRecovery()
    }

    // Typing

    private fun id(field: FormField) = FieldId(pokemon?.page?.id.orEmpty(), field.id, field.kind == FormField.INT)

    override fun text(field: FormField): String = typed[id(field)] ?: field.value?.content.orEmpty()

    override fun problem(field: FormField): String? = problems[id(field)]

    override fun type(field: FormField, text: String) {
        val id = id(field)
        problems.remove(id)
        if (text == field.value?.content) typed.remove(id) else typed[id] = text
    }

    override fun finishTyping() {
        if (typed.isEmpty()) return
        app.run {
            try {
                applyTyped()
                app.updateRecovery()
            } catch (_: PkhexException) {
                // The field shows the problem and keeps the text, so it can be corrected.
            }
        }
    }

    internal suspend fun applyTyped() {
        for ((id, text) in typed.toMap()) {
            val save = app.save ?: return
            val value = if (id.number) text.toLongOrNull()?.let(::JsonPrimitive) else JsonPrimitive(text)
            if (value != null) {
                pokemon = try {
                    withContext(worker) { core.setField(save, id.page, id.field, value) }
                } catch (e: PkhexException) {
                    problems[id] = e.message.orEmpty()
                    throw e
                }
            }
            if (typed[id] == text) typed.remove(id)
        }
    }

    // Options

    override fun options(field: FormField): FormOptions? {
        val options = field.options ?: lists[field.list] ?: return null
        val moves = if (field.list == MOVES) legalMoves ?: return null else return FormOptions(options)
        return FormOptions(options, recommended = moves, recommendedLabel = "Legal")
    }

    override fun loadOptions(field: FormField) {
        val name = field.list ?: return
        app.run {
            val save = app.save ?: return@run
            if (name == MOVES) legalMoves = withContext(worker) { core.legalMoves(save) }
            if (name !in lists) lists[name] = withContext(worker) { core.list(save, name) }
        }
    }

    private companion object {
        const val MOVES = "moves"
    }
}
