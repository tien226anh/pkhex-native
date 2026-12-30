package app.pkhexnative

import androidx.compose.runtime.Composable
import androidx.compose.ui.window.Window
import androidx.compose.ui.window.application
import java.awt.Desktop
import java.awt.desktop.QuitStrategy

fun main() {
    // On macOS, Cmd+Q would otherwise end the app without closing the window, so without asking.
    if (Desktop.isDesktopSupported() && Desktop.getDesktop().isSupported(Desktop.Action.APP_QUIT_STRATEGY)) {
        Desktop.getDesktop().setQuitStrategy(QuitStrategy.CLOSE_ALL_WINDOWS)
    }
    application { AppWindow(rememberAppState(), ::exitApplication) }
}

@Composable
internal fun AppWindow(state: AppState, onClose: () -> Unit) {
    Window(onCloseRequest = { state.ifChangesMayBeLost("Discard and close", onClose) }, title = "PKHeX Native") {
        App(state)
    }
}
