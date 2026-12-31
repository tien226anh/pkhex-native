package app.pkhexnative.core

import app.pkhexnative.NativeBridge
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith

class PkhexCoreTest {
    private class FakeBridge(private val reply: String) : NativeBridge {
        val calls = mutableListOf<String>()
        override fun call(method: String, json: String, data: ByteArray) = reply.also { calls += "$method $json" }
        override fun takeBlob(blob: Int, length: Int) = null
    }

    private val save = SaveInfo(3, "main", "Black 2", 5, "Ash", 7, "1:00", 24, 2, dirty = true)

    @Test
    fun readsASave() {
        val json =
            """{"ok":{"save":{"save":3,"name":"main","game":"Black 2","generation":5,"trainerName":"Ash","trainerId":7,"playTime":"1:00","boxCount":24,"currentBox":2,"dirty":true,"added":"later"}}}"""
        assertEquals(save, PkhexCore(FakeBridge(json)).openSave(byteArrayOf(), "main").save)
    }

    @Test
    fun sendsArguments() {
        val bridge = FakeBridge("""{"ok":{"index":4,"name":"Box 5","slots":[]}}""")
        PkhexCore(bridge).box(save, 4)
        assertEquals("""slots.box {"save":3,"index":4,"peek":false}""", bridge.calls.single())
    }

    @Test
    fun reportsBridgeErrors() {
        val json = """{"error":{"code":"unrecognized_save","message":"Not a save."}}"""
        val error = assertFailsWith<PkhexException> { PkhexCore(FakeBridge(json)).openSave(byteArrayOf(), "main") }
        assertEquals("unrecognized_save", error.code)
        assertEquals("Not a save.", error.message)
    }

    @Test
    fun reportsMissingBinaryData() {
        assertFailsWith<PkhexException> { PkhexCore(FakeBridge("")).take(Blob(1, 5)) }
    }
}
