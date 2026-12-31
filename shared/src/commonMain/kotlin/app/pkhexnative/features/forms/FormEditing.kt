package app.pkhexnative.features.forms

import androidx.compose.runtime.mutableStateMapOf
import app.pkhexnative.AppState
import app.pkhexnative.Prompt
import app.pkhexnative.core.FormAction
import app.pkhexnative.core.FormField
import app.pkhexnative.core.FormOption
import app.pkhexnative.core.FormPage
import app.pkhexnative.core.INTERNAL
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.core.list
import app.pkhexnative.ui.FormOptions
import app.pkhexnative.ui.FormState
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonPrimitive

/** What all forms share: text that is being typed, values that were refused, and the options of choices. */
abstract class FormEditing internal constructor(
    protected val app: AppState,
    protected val core: PkhexCore,
    protected val worker: CoroutineDispatcher,
) {
    private data class FieldId(val page: String, val field: String, val number: Boolean)

    /** Text that is not stored yet. It is stored when the user leaves the field, and before anything else happens. */
    private val typed = mutableStateMapOf<FieldId, String>()
    private val problems = mutableStateMapOf<FieldId, String>()
    protected val lists = mutableStateMapOf<String, List<FormOption>>()

    val isTyping get() = typed.isNotEmpty()

    /** Stores a field and shows the result. */
    protected abstract suspend fun store(save: SaveInfo, page: String, field: String, value: JsonElement)

    /** Runs an action and shows the result. */
    protected abstract suspend fun act(save: SaveInfo, page: String, action: FormAction)

    abstract fun showPage(id: String)

    protected fun forget() {
        typed.clear()
        problems.clear()
    }

    protected fun forgetProblems() = problems.clear()

    internal suspend fun storeTyped() {
        for ((id, text) in typed.toMap()) {
            val save = app.save ?: return
            val value = if (id.number) text.toLongOrNull()?.let(::JsonPrimitive) else JsonPrimitive(text)
            if (value != null) tryAt(id) { store(save, id.page, id.field, value) }
            if (typed[id] == text) typed.remove(id)
        }
    }

    /** As [storeTyped], but text that is refused is given up. The user learns why, and is not held up a second time. */
    internal suspend fun leave() {
        try {
            storeTyped()
        } catch (e: PkhexException) {
            forget()
            throw e
        }
    }

    /** If [action] refuses the value, the field shows why. */
    private suspend fun tryAt(id: FieldId, action: suspend () -> Unit) {
        problems.remove(id)
        try {
            action()
        } catch (e: PkhexException) {
            problems[id] = e.message.orEmpty()
            throw e
        }
    }

    protected open fun options(page: FormPage?, field: FormField): FormOptions? =
        (field.options ?: page?.lists?.get(field.list) ?: lists[field.list])?.let { FormOptions(it) }

    protected open fun loadOptions(page: FormPage?, field: FormField) {
        val name = field.list ?: return
        if (page?.lists?.containsKey(name) == true) return
        app.run {
            val save = app.save ?: return@run
            if (name !in lists) lists[name] = withContext(worker) { core.list(save, name) }
        }
    }

    /** The fields of one page. Two of them can be on screen: a card and what is folded open below it. */
    protected inner class PageForm(private val page: () -> FormPage?) : FormState {
        private fun id(field: FormField) = FieldId(page()?.id.orEmpty(), field.id, field.kind == FormField.INT)

        override fun text(field: FormField): String = typed[id(field)] ?: field.value?.content.orEmpty()

        override fun problem(field: FormField): String? = problems[id(field)]

        override fun type(field: FormField, text: String) {
            val id = id(field)
            problems.remove(id)
            if (text == field.value?.content) typed.remove(id) else typed[id] = text
        }

        override fun finishTyping() {
            if (typed.isNotEmpty()) app.run { quietly { storeTyped() } }
        }

        override fun set(field: FormField, value: JsonElement) {
            val id = id(field)
            app.run {
                leave()
                val save = app.save ?: return@run
                quietly { tryAt(id) { store(save, id.page, id.field, value) } }
            }
        }

        override fun run(action: FormAction) {
            val page = page()?.id ?: return
            confirm(action) {
                app.run {
                    leave()
                    act(app.save ?: return@run, page, action)
                }
            }
        }

        override fun showPage(id: String) = this@FormEditing.showPage(id)

        override fun options(field: FormField): FormOptions? = options(page(), field)

        override fun loadOptions(field: FormField) = loadOptions(page(), field)

        /** The field shows the problem and keeps the text, so it can be corrected. */
        private suspend fun quietly(change: suspend () -> Unit) = try {
            change()
        } catch (e: PkhexException) {
            if (e.code == INTERNAL) throw e else Unit
        }
    }

    protected fun confirm(action: FormAction, run: () -> Unit) =
        if (action.confirm == null) run() else app.ask(Prompt(action.label, action.confirm, accept = "Continue", onAccept = run))
}
