package app.pkhexnative

import app.pkhexnative.core.PkhexException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URI

/** For desktop and Android. */
internal suspend fun download(url: String): String = withContext(Dispatchers.IO) {
    val connection = URI(url).toURL().openConnection() as HttpURLConnection
    connection.connectTimeout = TIMEOUT
    connection.readTimeout = TIMEOUT
    connection.setRequestProperty("User-Agent", "PKHeX Native")
    try {
        if (connection.responseCode != HttpURLConnection.HTTP_OK) throw IOException("The site answered with error ${connection.responseCode}.")
        connection.inputStream.bufferedReader().use { reader ->
            val text = CharArray(MAX_TEAM_LENGTH)
            var length = 0
            while (length < text.size) {
                val read = reader.read(text, length, text.size - length)
                if (read < 0) break
                length += read
            }
            text.concatToString(0, length)
        }
    } catch (e: IOException) {
        throw PkhexException("download_failed", "The team could not be downloaded. ${e.message.orEmpty()}")
    } finally {
        connection.disconnect()
    }
}

private const val TIMEOUT = 15_000
private const val MAX_TEAM_LENGTH = 1_000_000
