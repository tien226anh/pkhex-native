package app.pkhexnative.core

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.put

/** One page of fields. PKHeX.Core decides what is on it, so the app shows only what the open game has. */
@Serializable
data class FormPage(
    val id: String,
    val sections: List<FormSection>,
    /** For pages that are reached from another one, which is [parent]. */
    val title: String? = null,
    val parent: String? = null,
    /** For pages with a search: how many entries match, which can be more than the page shows. */
    val found: Int? = null,
    /** Options that several fields share, by the name in [FormField.list]. */
    val lists: Map<String, List<FormOption>> = emptyMap(),
)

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

/**
 * One cell per column. Null leaves a gap.
 *
 * @property picture a folder and a name, for example "item/4"
 * @property trend [UP] or [DOWN] if something raises or lowers the row, for example a nature
 */
@Serializable
data class FormRow(val label: String, val cells: List<FormField?>, val picture: String? = null, val trend: String? = null) {
    companion object {
        const val UP = "up"
        const val DOWN = "down"
    }
}

@Serializable
data class FormField(
    val id: String,
    val label: String,
    val kind: String,
    val value: JsonPrimitive? = null,
    /** The name of the value, for choices, or an explanation of it. */
    val display: String? = null,
    val min: Long? = null,
    /** The highest number allowed. For [INFO], the value is a number and this is the end of its scale. */
    val max: Long? = null,
    val maxLength: Int? = null,
    /** The name of a list in [FormPage.lists], or one for [PkhexCore.list]. Short lists come as [options] instead. */
    val list: String? = null,
    val options: List<FormOption>? = null,
    /** Special characters of the game, by code point. Many have no picture outside the game, only a name. */
    val characters: List<FormOption>? = null,
    /** A short remark such as "Illegal". */
    val mark: String? = null,
    val disabled: Boolean = false,
    /** Like the one of [FormRow]. */
    val picture: String? = null,
) {
    companion object {
        const val INFO = "info"
        const val INT = "int"
        const val TEXT = "text"
        const val HEX = "hex"
        const val BOOL = "bool"
        const val CHOICE = "choice"
        const val DATE = "date"
        const val TIME = "time"

        /** A link to the page whose id is the value. */
        const val PAGE = "page"

        /** A PNG file as Base64. If the user may tap it, the new value is the number of the pixel, line by line. */
        const val PICTURE = "picture"
    }
}

@Serializable
data class FormOption(val value: Int, val text: String)

/** [confirm] says what the action will do, for the user to agree to first. */
@Serializable
data class FormAction(
    val id: String,
    val label: String,
    val confirm: String? = null,
    val disabled: Boolean = false,
    /** What it does with a file, if anything. */
    val file: String? = null,
) {
    companion object {
        /** Needs a file from the user. */
        const val IMPORT = "import"

        /** Needs a picture from the user, in shades of grey. */
        const val PICTURE = "picture"

        /** Needs a picture from the user, with its colours. */
        const val COLOR_PICTURE = "colorPicture"

        /** Makes a file. */
        const val EXPORT = "export"

        /** Makes a sound to play. */
        const val PLAY = "play"
    }
}

/** The options of a [FormField]. They stay the same while the save is open. */
fun PkhexCore.list(save: SaveInfo, name: String): List<FormOption> = call<Options>("list.get") {
    put(save)
    put("list", name)
}.options

@Serializable
private class Options(val options: List<FormOption>)
