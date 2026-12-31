@file:OptIn(BetaInteropApi::class, ExperimentalForeignApi::class, ExperimentalComposeUiApi::class)

package app.pkhexnative

import androidx.compose.ui.ExperimentalComposeUiApi
import androidx.compose.ui.platform.ClipEntry
import app.pkhexnative.core.PkhexException
import io.github.vinceglb.filekit.FileKit
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.filesDir
import kotlinx.cinterop.BetaInteropApi
import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.addressOf
import kotlinx.cinterop.usePinned
import kotlinx.coroutines.suspendCancellableCoroutine
import platform.AVFAudio.AVAudioPlayer
import platform.Foundation.NSData
import platform.Foundation.NSHTTPURLResponse
import platform.Foundation.NSString
import platform.Foundation.NSURL
import platform.Foundation.NSURLSession
import platform.Foundation.NSUTF8StringEncoding
import platform.Foundation.create
import platform.Foundation.dataTaskWithURL
import kotlin.coroutines.resume
import kotlin.coroutines.resumeWithException

actual fun platform() = Platform(
    settings = SettingsFile(FileKit.filesDir),
    recovery = Recovery(PlatformFile(FileKit.filesDir, "recovery")),
    downloader = ::download,
    player = ::play,
)

actual fun textClip(text: String) = ClipEntry.withPlainText(text)

/** Called from Swift when another app hands over a file. */
@Suppress("unused")
fun receiveFile(url: NSURL) {
    incomingFiles.trySend(listOf(PlatformFile(url)))
}

/** Keeps the sound alive while it plays. */
private var player: AVAudioPlayer? = null

private fun play(sound: ByteArray) {
    val data = sound.usePinned { NSData.create(bytes = it.addressOf(0), length = sound.size.toULong()) }
    player = AVAudioPlayer(data = data, error = null).also { it.play() }
}

private suspend fun download(url: String): String = suspendCancellableCoroutine { continuation ->
    val address = checkNotNull(NSURL.URLWithString(url))
    val task = NSURLSession.sharedSession.dataTaskWithURL(address) { data, response, error ->
        val status = (response as? NSHTTPURLResponse)?.statusCode?.toInt()
        val text = data?.let { NSString.create(data = it, encoding = NSUTF8StringEncoding)?.toString() }
        if (status == 200 && text != null) {
            continuation.resume(text)
        } else {
            val reason = error?.localizedDescription ?: "The site answered with error $status."
            continuation.resumeWithException(
                PkhexException(
                    "download_failed",
                    "The team could not be downloaded. $reason"
                )
            )
        }
    }
    continuation.invokeOnCancellation { task.cancel() }
    task.resume()
}
