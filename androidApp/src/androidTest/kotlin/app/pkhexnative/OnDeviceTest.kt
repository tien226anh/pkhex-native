package app.pkhexnative

import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.PkhexException
import app.pkhexnative.core.openSave
import app.pkhexnative.core.selfCheck
import org.junit.Assert.assertThrows
import org.junit.Test
import org.junit.runner.RunWith

/** Runs the Android build of PKHeX.Core on a device. */
@RunWith(AndroidJUnit4::class)
class OnDeviceTest {
    private val core = PkhexCore(nativeBridge())
    private fun sample(name: String) =
        InstrumentationRegistry.getInstrumentation().context.assets.open(name).use { it.readBytes() }

    @Test
    fun compiledLibraryIsComplete() {
        core.selfCheck(sample("black2.sav"))
        core.selfCheck(sample("brilliant-diamond.bin"))
    }

    @Test
    fun rejectsOtherFiles() {
        assertThrows(PkhexException::class.java) { core.openSave(ByteArray(1000), "main") }
    }
}
