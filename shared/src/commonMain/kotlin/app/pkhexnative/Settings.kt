package app.pkhexnative

import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.atomicMove
import io.github.vinceglb.filekit.createDirectories
import io.github.vinceglb.filekit.exists
import io.github.vinceglb.filekit.readBytes
import io.github.vinceglb.filekit.write
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json

/** @property partyBelow whether the party is below the box instead of above it */
@Serializable
data class Settings(val partyBelow: Boolean = false)

/** Keeps the settings in a file in [folder]. */
class SettingsFile(private val folder: PlatformFile) {
    private val file = PlatformFile(folder, "settings.json")

    /** The defaults if there are none yet, or if the file is damaged: the app has to start in any case. */
    suspend fun read(): Settings = try {
        if (file.exists()) format.decodeFromString(file.readBytes().decodeToString()) else Settings()
    } catch (_: Exception) {
        Settings()
    }

    suspend fun write(settings: Settings) {
        folder.createDirectories()
        val new = PlatformFile(folder, "settings.json.new")
        new.write(format.encodeToString(settings).encodeToByteArray())
        new.atomicMove(file)
    }

    private companion object {
        /** A newer version of the app may have written more. */
        val format = Json {
            ignoreUnknownKeys = true
            encodeDefaults = true
        }
    }
}
