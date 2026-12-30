package app.pkhexnative.core

import app.pkhexnative.NativeBridge
import kotlinx.serialization.KSerializer
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonObjectBuilder
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.serializer

/** A [PkhexException] code: a mistake in the app or in PKHeX, rather than something the user can change. */
const val INTERNAL = "internal"

class PkhexException(val code: String, message: String) : Exception(message)

/**
 * Typed access to PKHeX.Core. Each feature adds its methods as extension functions next to its models.
 * Calls block, so keep them off the UI thread.
 */
class PkhexCore(private val bridge: NativeBridge) {
    inline fun <reified T : Any> call(
        method: String,
        data: ByteArray = ByteArray(0),
        noinline args: JsonObjectBuilder.() -> Unit = {},
    ): T = call(serializer<T>(), method, data, buildJsonObject(args))

    fun <T : Any> call(type: KSerializer<T>, method: String, data: ByteArray, args: JsonObject): T {
        val result = format.decodeFromString(Result.serializer(type), bridge.call(method, args.toString(), data))
        result.error?.let { throw PkhexException(it.code, it.message) }
        return result.ok ?: throw PkhexException(INTERNAL, "The PKHeX core returned an empty result.")
    }

    /** Collects the binary part of a result. This works once per result. */
    fun take(blob: Blob): ByteArray = bridge.takeBlob(blob.blob, blob.length)
        ?: throw PkhexException(INTERNAL, "The PKHeX core did not return the data it announced.")

    @Serializable
    private class Result<T>(val ok: T? = null, val error: Error? = null)

    @Serializable
    private class Error(val code: String, val message: String)

    private companion object {
        val format = Json { ignoreUnknownKeys = true }
    }
}

/** For methods that return nothing. */
@Serializable
class Done

@Serializable
class Blob(val blob: Int, val length: Int)
