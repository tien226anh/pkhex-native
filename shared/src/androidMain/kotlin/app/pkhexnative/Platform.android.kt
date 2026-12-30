package app.pkhexnative

import android.content.ClipData
import android.net.Uri
import androidx.compose.ui.platform.ClipEntry
import io.github.vinceglb.filekit.FileKit
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.filesDir

actual fun platform() = Platform(recovery = Recovery(PlatformFile(FileKit.filesDir, "recovery")), downloader = ::download)

actual fun textClip(text: String) = ClipEntry(ClipData.newPlainText("Showdown", text))

/** Opens files from another app. */
fun receiveFiles(files: List<Uri>) {
    if (files.isNotEmpty()) incomingFiles.trySend(files.map(::PlatformFile))
}
