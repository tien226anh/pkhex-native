@file:OptIn(BetaInteropApi::class, ExperimentalComposeUiApi::class)

package app.pkhexnative

import androidx.compose.ui.ExperimentalComposeUiApi
import androidx.compose.ui.platform.ClipEntry
import app.pkhexnative.core.PkhexException
import io.github.vinceglb.filekit.FileKit
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.filesDir
import kotlinx.cinterop.BetaInteropApi
import kotlinx.coroutines.suspendCancellableCoroutine
import platform.Foundation.NSHTTPURLResponse
import platform.Foundation.NSString
import platform.Foundation.NSURL
import platform.Foundation.NSURLSession
import platform.Foundation.NSUTF8StringEncoding
import platform.Foundation.create
import platform.Foundation.dataTaskWithURL
import kotlin.coroutines.resume
import kotlin.coroutines.resumeWithException

actual fun platform() = Platform(recovery = Recovery(PlatformFile(FileKit.filesDir, "recovery")), downloader = ::download)

actual fun textClip(text: String) = ClipEntry.withPlainText(text)

/** Called from Swift when another app hands over a file. */
@Suppress("unused")
fun receiveFile(url: NSURL) {
    incomingFiles.trySend(listOf(PlatformFile(url)))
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
            continuation.resumeWithException(PkhexException("download_failed", "The team could not be downloaded. $reason"))
        }
    }
    continuation.invokeOnCancellation { task.cancel() }
    task.resume()
}
