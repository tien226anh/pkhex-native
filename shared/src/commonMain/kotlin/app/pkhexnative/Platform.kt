package app.pkhexnative

import androidx.compose.ui.platform.ClipEntry
import io.github.vinceglb.filekit.PlatformFile
import kotlinx.coroutines.flow.Flow

/** What only some platforms do. A missing part hides the feature. */
class Platform(
    val settings: SettingsFile? = null,
    /** Phones close apps in the background without asking, so they keep a copy of unsaved changes. */
    val recovery: Recovery? = null,
    val overwriter: Overwriter? = null,
    val finder: FileFinder? = null,
    val unpacker: Unpacker? = null,
    val downloader: Downloader? = null,
    val player: Player? = null,
)

/** Replaces a file after copying it to a backup, and returns where the backup is. */
fun interface Overwriter {
    suspend fun overwrite(file: PlatformFile, data: ByteArray, backupName: String): String
}

/** Lists the files in a folder and all folders below it whose name and size are accepted. */
fun interface FileFinder {
    fun find(folder: PlatformFile, accept: (name: String, size: Long) -> Boolean): Flow<PlatformFile>
}

/** Writes the files of a zip archive into a folder. Skips files that exist and returns how many it wrote. */
fun interface Unpacker {
    suspend fun unpack(archive: ByteArray, folder: PlatformFile): Int
}

/** Downloads a text. The app only does this after asking the user. */
fun interface Downloader {
    suspend fun download(url: String): String
}

/** Starts to play a WAV file and returns at once. */
fun interface Player {
    fun play(sound: ByteArray)
}

expect fun platform(): Platform

/** A text for the clipboard. */
expect fun textClip(text: String): ClipEntry
