package app.pkhexnative

import android.content.ClipData
import android.media.MediaDataSource
import android.media.MediaPlayer
import android.net.Uri
import androidx.compose.ui.platform.ClipEntry
import io.github.vinceglb.filekit.FileKit
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.filesDir

actual fun platform() = Platform(
    settings = SettingsFile(FileKit.filesDir),
    recovery = Recovery(PlatformFile(FileKit.filesDir, "recovery")),
    downloader = ::download,
    player = ::play,
)

actual fun textClip(text: String) = ClipEntry(ClipData.newPlainText("Showdown", text))

private fun play(sound: ByteArray) {
    MediaPlayer().apply {
        setDataSource(object : MediaDataSource() {
            override fun getSize() = sound.size.toLong()

            override fun readAt(position: Long, buffer: ByteArray, offset: Int, size: Int): Int {
                if (position >= sound.size) return -1
                val count = minOf(size, sound.size - position.toInt())
                sound.copyInto(buffer, offset, position.toInt(), position.toInt() + count)
                return count
            }

            override fun close() = Unit
        })
        setOnCompletionListener { release() }
        prepare()
        start()
    }
}

/** Opens files from another app. */
fun receiveFiles(files: List<Uri>) {
    if (files.isNotEmpty()) incomingFiles.trySend(files.map(::PlatformFile))
}
