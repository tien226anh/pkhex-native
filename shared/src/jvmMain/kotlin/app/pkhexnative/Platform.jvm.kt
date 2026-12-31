package app.pkhexnative

import androidx.compose.ui.ExperimentalComposeUiApi
import androidx.compose.ui.platform.ClipEntry
import io.github.vinceglb.filekit.FileKit
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.filesDir
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.flow
import kotlinx.coroutines.flow.flowOn
import kotlinx.coroutines.withContext
import java.awt.datatransfer.StringSelection
import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.nio.file.AtomicMoveNotSupportedException
import java.nio.file.Files
import java.nio.file.Path
import java.nio.file.StandardCopyOption.ATOMIC_MOVE
import java.nio.file.StandardCopyOption.REPLACE_EXISTING
import java.time.LocalDateTime
import java.time.format.DateTimeFormatter
import java.util.zip.ZipInputStream
import javax.sound.sampled.AudioSystem
import javax.sound.sampled.LineEvent

actual fun platform(): Platform {
    FileKit.init("PKHeX Native")
    return desktopPlatform(FileKit.filesDir.file.toPath().resolve("backups"), SettingsFile(FileKit.filesDir))
}

internal fun desktopPlatform(backups: Path, settings: SettingsFile? = null) = Platform(
    settings = settings,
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
    unpacker = { archive, folder -> withContext(Dispatchers.IO) { unpack(archive, folder.file.toPath()) } },
    downloader = ::download,
    player = ::play,
)

@OptIn(ExperimentalComposeUiApi::class)
actual fun textClip(text: String) = ClipEntry(StringSelection(text))

private fun play(sound: ByteArray) {
    val clip = AudioSystem.getClip()
    clip.addLineListener { if (it.type == LineEvent.Type.STOP) clip.close() }
    AudioSystem.getAudioInputStream(sound.inputStream()).use(clip::open)
    clip.start()
}

/** Opens files that were dropped on the window or that the system handed over. */
fun receiveFiles(files: List<File>) {
    if (files.isNotEmpty()) incomingFiles.trySend(files.map(::PlatformFile))
}

private fun unpack(archive: ByteArray, folder: Path): Int {
    var written = 0
    ZipInputStream(archive.inputStream()).use { zip ->
        while (true) {
            val entry = zip.nextEntry ?: break
            val file = folder.resolve(entry.name).normalize()
            if (entry.isDirectory || !file.startsWith(folder) || Files.exists(file)) continue
            Files.createDirectories(file.parent)
            Files.write(file, zip.readBytes())
            written++
        }
    }
    return written
}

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
