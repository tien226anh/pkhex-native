package app.pkhexnative

import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.atomicMove
import io.github.vinceglb.filekit.createDirectories
import io.github.vinceglb.filekit.delete
import io.github.vinceglb.filekit.exists
import io.github.vinceglb.filekit.list
import io.github.vinceglb.filekit.name
import io.github.vinceglb.filekit.write

/** A copy of the edited save, kept in [folder] until it is exported or discarded. */
class Recovery(private val folder: PlatformFile) {
    /** The copy, named like the save. */
    fun find(): PlatformFile? = files().firstOrNull { it.name != UNFINISHED }

    suspend fun write(name: String, data: ByteArray) {
        folder.createDirectories()
        val unfinished = PlatformFile(folder, UNFINISHED)
        unfinished.write(data)
        val copy = PlatformFile(folder, name.replace('/', '_'))
        unfinished.atomicMove(copy)
        files().filter { it.name != copy.name }.forEach { it.delete() }
    }

    suspend fun clear() = files().forEach { it.delete() }

    private fun files() = if (folder.exists()) folder.list() else emptyList()

    private companion object {
        const val UNFINISHED = "~unfinished"
    }
}
