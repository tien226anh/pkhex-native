package app.pkhexnative

import io.github.vinceglb.filekit.FileKit
import io.github.vinceglb.filekit.PlatformFile
import io.github.vinceglb.filekit.filesDir

actual fun platform() = Platform(recovery = Recovery(PlatformFile(FileKit.filesDir, "recovery")))
