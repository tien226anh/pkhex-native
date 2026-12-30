package app.pkhexnative

import io.github.vinceglb.filekit.PlatformFile
import kotlinx.coroutines.flow.Flow

/** What only some platforms do. A missing part hides the feature. */
class Platform(
    /** Phones close apps in the background without asking, so they keep a copy of unsaved changes. */
    val recovery: Recovery? = null,
    val overwriter: Overwriter? = null,
    val finder: FileFinder? = null,
)

/** Replaces a file after copying it to a backup, and returns where the backup is. */
fun interface Overwriter {
    suspend fun overwrite(file: PlatformFile, data: ByteArray, backupName: String): String
}

/** Lists the files in a folder and all folders below it whose name and size are accepted. */
fun interface FileFinder {
    fun find(folder: PlatformFile, accept: (name: String, size: Long) -> Boolean): Flow<PlatformFile>
}

expect fun platform(): Platform
