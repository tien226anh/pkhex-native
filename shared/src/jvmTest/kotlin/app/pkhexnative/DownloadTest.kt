package app.pkhexnative

import app.pkhexnative.core.PkhexException
import com.sun.net.httpserver.HttpServer
import kotlinx.coroutines.runBlocking
import java.net.InetSocketAddress
import kotlin.test.Test
import kotlin.test.assertContains
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith

class DownloadTest {
    @Test
    fun textsAreDownloadedAndErrorsExplained() = runBlocking<Unit> {
        val server = HttpServer.create(InetSocketAddress("127.0.0.1", 0), 0)
        server.createContext("/team") { it.answer(200, "Flabébé".encodeToByteArray()) }
        server.createContext("/large") { it.answer(200, ByteArray(3_000_000) { 'a'.code.toByte() }) }
        server.createContext("/missing") { it.answer(404, ByteArray(1)) }
        server.start()
        try {
            val site = "http://127.0.0.1:${server.address.port}"
            assertEquals("Flabébé", download("$site/team"))
            assertEquals(1_000_000, download("$site/large").length)
            assertContains(assertFailsWith<PkhexException> { download("$site/missing") }.message!!, "404")
        } finally {
            server.stop(0)
        }
        assertFailsWith<PkhexException> { download("http://127.0.0.1:${server.address.port}/team") }
    }

    private fun com.sun.net.httpserver.HttpExchange.answer(status: Int, body: ByteArray) = use {
        sendResponseHeaders(status, body.size.toLong())
        runCatching { responseBody.write(body) } // the app stops reading when a text is too long
    }
}
