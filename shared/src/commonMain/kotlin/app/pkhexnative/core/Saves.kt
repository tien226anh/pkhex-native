package app.pkhexnative.core

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.put

@Serializable
data class SaveInfo(
    @SerialName("save") val id: Int,
    val game: String,
    val generation: Int,
    val trainerName: String,
    val trainerId: Long,
    val boxCount: Int,
    val currentBox: Int,
)

fun PkhexCore.openSave(data: ByteArray): SaveInfo = call("save.open", data)

fun PkhexCore.closeSave(save: SaveInfo) {
    call<Done>("save.close") { put("save", save.id) }
}
