package app.pkhexnative

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import app.pkhexnative.core.BoxInfo
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.SaveInfo
import app.pkhexnative.core.box
import app.pkhexnative.core.closeSave
import app.pkhexnative.core.openSave
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

/** The largest saves PKHeX reads are GameCube memory card images of up to 128 MB. */
const val MAX_SAVE_BYTES = 128L * 1024 * 1024

class AppState(
    private val core: PkhexCore,
    private val scope: CoroutineScope,
    private val worker: CoroutineDispatcher = Dispatchers.Default,
) {
    var save by mutableStateOf<SaveInfo?>(null)
        private set
    var box by mutableStateOf<BoxInfo?>(null)
        private set
    var loading by mutableStateOf(false)
        private set
    var error by mutableStateOf<String?>(null)
        private set

    private var job: Job? = null

    /** Opens a save. If that fails, the save that is already open stays open. */
    fun open(size: Long, read: suspend () -> ByteArray) = run {
        if (size > MAX_SAVE_BYTES) throw PkhexException("too_large", "This file is too large to be a save.")
        val data = read()
        val (opened, firstBox) = withContext(worker) {
            val opened = core.openSave(data)
            try {
                opened to if (opened.boxCount > 0) core.box(opened, opened.currentBox) else null
            } catch (e: PkhexException) {
                core.closeSave(opened)
                throw e
            }
        }
        save?.let(core::closeSave)
        save = opened
        box = firstBox
    }

    fun showBox(index: Int) {
        val current = save ?: return
        if (index !in 0 until current.boxCount) return
        run { box = withContext(worker) { core.box(current, index) } }
    }

    fun dismissError() {
        error = null
    }

    private fun run(action: suspend () -> Unit) {
        val previous = job
        job = scope.launch {
            previous?.join()
            loading = true
            error = null
            try {
                action()
            } catch (e: CancellationException) {
                throw e
            } catch (e: Throwable) {
                // Includes link errors from a missing native library, which should be shown too.
                error = e.message ?: "Something went wrong while reading this file."
            } finally {
                loading = false
            }
        }
    }
}
