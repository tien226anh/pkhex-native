package app.pkhexnative.core

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.put

/** One page of fields. PKHeX.Core decides what is on it, so the app shows only what the open game has. */
@Serializable
data class FormPage(val id: String, val sections: List<FormSection>)

@Serializable
data class FormSection(
    val title: String,
    val fields: List<FormField> = emptyList(),
    val actions: List<FormAction> = emptyList(),
    val table: FormTable? = null,
    /** Read-only lines. */
    val text: List<String>? = null,
)

@Serializable
data class FormTable(val columns: List<String>, val rows: List<FormRow>)

/** One cell per column. Null leaves a gap. */
@Serializable
data class FormRow(val label: String, val cells: List<FormField?>)

@Serializable
data class FormField(
    val id: String,
    val label: String,
    val kind: String,
    val value: JsonPrimitive? = null,
    /** The name of the value, for choices, or an explanation of it. */
    val display: String? = null,
    val min: Long? = null,
    val max: Long? = null,
    val maxLength: Int? = null,
    /** Pass this to [list] to get the options. Short lists come as [options] instead. */
    val list: String? = null,
    val options: List<FormOption>? = null,
    /** Special characters of the game, by code point. Many have no picture outside the game, only a name. */
    val characters: List<FormOption>? = null,
    /** A short remark such as "Illegal". */
    val mark: String? = null,
    val disabled: Boolean = false,
) {
    companion object {
        const val INFO = "info"
        const val INT = "int"
        const val TEXT = "text"
        const val HEX = "hex"
        const val BOOL = "bool"
        const val CHOICE = "choice"
        const val DATE = "date"
    }
}

@Serializable
data class FormOption(val value: Int, val text: String)

/** [confirm] says what the action will do, for the user to agree to first. */
@Serializable
data class FormAction(val id: String, val label: String, val confirm: String? = null, val disabled: Boolean = false)

/** The options of a [FormField]. They stay the same while the save is open. */
fun PkhexCore.list(save: SaveInfo, name: String): List<FormOption> = call<Options>("list.get") {
    put(save)
    put("list", name)
}.options

@Serializable
private class Options(val options: List<FormOption>)
