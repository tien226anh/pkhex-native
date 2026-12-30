package app.pkhexnative

import io.github.vinceglb.filekit.FileKit
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.filesDir
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.flow
import kotlinx.coroutines.flow.flowOn
import kotlinx.coroutines.withContext
import java.io.FileOutputStream
import java.io.IOException
import java.nio.file.AtomicMoveNotSupportedException
import java.nio.file.Files
import java.nio.file.Path
import java.nio.file.StandardCopyOption.ATOMIC_MOVE
import java.nio.file.StandardCopyOption.REPLACE_EXISTING
import java.time.LocalDateTime
import java.time.format.DateTimeFormatter

actual fun platform(): Platform {
    FileKit.init("PKHeX Native")
    return desktopPlatform(FileKit.filesDir.file.toPath().resolve("backups"))
}

internal fun desktopPlatform(backups: Path) = Platform(
    overwriter = { file, data, backupName ->
        withContext(Dispatchers.IO) { overwrite(file.file.toPath(), data, backups, backupName).toString() }
    },
    finder = { folder, accept ->
        flow {
            // Does not follow links, and skips folders that cannot be read.
            for (file in folder.file.walk().onEnter { !Files.isSymbolicLink(it.toPath()) }) {
                if (file.isFile && accept(file.name, file.length())) emit(PlatformFile(file))
            }
        }.flowOn(Dispatchers.IO)
    },
)

/** The original is only replaced after both the backup and the new file have been written completely. */
private fun overwrite(file: Path, data: ByteArray, backups: Path, backupName: String): Path {
    val target = file.toRealPath() // replaces the file behind a link, not the link
    val now = LocalDateTime.now().format(DateTimeFormatter.ofPattern("yyyy-MM-dd HH.mm.ss.SSS"))
    val backup = Files.createDirectories(backups.resolve(now)).resolve(backupName)
    Files.copy(target, backup)
    if (Files.mismatch(target, backup) != -1L) throw IOException("The backup could not be written correctly.")

    val new = Files.createTempFile(target.parent, "${target.fileName}.", ".new")
    try {
        FileOutputStream(new.toFile()).use {
            it.write(data)
            it.fd.sync() // so that a power failure cannot leave an empty file behind
        }
        if (!Files.readAllBytes(new).contentEquals(data)) throw IOException("The file could not be written correctly.")
        if ("posix" in target.fileSystem.supportedFileAttributeViews()) {
            Files.setPosixFilePermissions(new, Files.getPosixFilePermissions(target))
        }
        try {
            Files.move(new, target, ATOMIC_MOVE, REPLACE_EXISTING)
        } catch (_: AtomicMoveNotSupportedException) {
            Files.move(new, target, REPLACE_EXISTING)
        }
    } finally {
        Files.deleteIfExists(new)
    }
    return backup
}
