package app.pkhexnative.features.forms

import androidx.compose.runtime.mutableStateMapOf
import app.pkhexnative.AppState
import app.pkhexnative.core.FormField
import app.pkhexnative.core.FormOption
import app.pkhexnative.core.FormPage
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

/** What all forms share: text that is being typed, and the options of choices. */
abstract class FormEditing internal constructor(
    protected val app: AppState,
    protected val core: PkhexCore,
    protected val worker: CoroutineDispatcher,
) : FormState {
    private data class FieldId(val page: String, val field: String, val number: Boolean)

    /** Text that is not applied yet. It is applied when the user leaves the field, and before anything else happens. */
    private val typed = mutableStateMapOf<FieldId, String>()
    private val problems = mutableStateMapOf<FieldId, String>()
    protected val lists = mutableStateMapOf<String, List<FormOption>>()

    /** The page on screen. */
    protected abstract val page: FormPage?

    /** Changes a field and shows the result. */
    protected abstract suspend fun apply(save: SaveInfo, page: String, field: String, value: JsonElement)

    protected val isTyping get() = typed.isNotEmpty()

    protected fun forgetTyped() = typed.clear()

    protected fun forgetProblems() = problems.clear()

    private fun id(field: FormField) = FieldId(page?.id.orEmpty(), field.id, field.kind == FormField.INT)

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
                try {
                    apply(save, id.page, id.field, value)
                } catch (e: PkhexException) {
                    problems[id] = e.message.orEmpty()
                    throw e
                }
            }
            if (typed[id] == text) typed.remove(id)
        }
    }

    override fun options(field: FormField): FormOptions? =
        (field.options ?: page?.lists?.get(field.list) ?: lists[field.list])?.let { FormOptions(it) }

    override fun loadOptions(field: FormField) {
        val name = field.list ?: return
        if (page?.lists?.containsKey(name) == true) return
        app.run {
            val save = app.save ?: return@run
            if (name !in lists) lists[name] = withContext(worker) { core.list(save, name) }
        }
    }
}
