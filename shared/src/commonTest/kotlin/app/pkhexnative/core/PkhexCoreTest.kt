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

    private val save = SaveInfo(3, "Black 2", 5, "Ash", 7, 24, 2)

    @Test
    fun readsASave() {
        val json = """{"ok":{"save":3,"game":"Black 2","generation":5,"trainerName":"Ash","trainerId":7,"boxCount":24,"currentBox":2,"added":"later"}}"""
        assertEquals(save, PkhexCore(FakeBridge(json)).openSave(byteArrayOf()))
    }

    @Test
    fun sendsArguments() {
        val bridge = FakeBridge("""{"ok":{"index":4,"name":"Box 5","slotCount":30,"pokemon":[]}}""")
        PkhexCore(bridge).box(save, 4)
        assertEquals("""slots.box {"save":3,"index":4}""", bridge.calls.single())
    }

    @Test
    fun reportsBridgeErrors() {
        val json = """{"error":{"code":"unrecognized_save","message":"Not a save."}}"""
        val error = assertFailsWith<PkhexException> { PkhexCore(FakeBridge(json)).openSave(byteArrayOf()) }
        assertEquals("unrecognized_save", error.code)
        assertEquals("Not a save.", error.message)
    }

    @Test
    fun reportsMissingBinaryData() {
        assertFailsWith<PkhexException> { PkhexCore(FakeBridge("")).take(Blob(1, 5)) }
    }
}
