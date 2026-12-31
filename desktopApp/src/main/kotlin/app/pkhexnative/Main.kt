package app.pkhexnative

import androidx.compose.foundation.draganddrop.dragAndDropTarget
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.ExperimentalComposeUiApi
import androidx.compose.ui.Modifier
import androidx.compose.ui.draganddrop.DragAndDropEvent
import androidx.compose.ui.draganddrop.DragAndDropTarget
import androidx.compose.ui.draganddrop.DragData
import androidx.compose.ui.draganddrop.dragData
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Window
import androidx.compose.ui.window.application
import androidx.compose.ui.window.rememberWindowState
import java.awt.Desktop
import java.awt.desktop.QuitStrategy
import java.io.File
import java.net.URI

fun main() {
    // On macOS, Cmd+Q would otherwise end the app without closing the window, so without asking.
    if (Desktop.isDesktopSupported() && Desktop.getDesktop().isSupported(Desktop.Action.APP_QUIT_STRATEGY)) {
        Desktop.getDesktop().setQuitStrategy(QuitStrategy.CLOSE_ALL_WINDOWS)
    }
    if (Desktop.isDesktopSupported() && Desktop.getDesktop().isSupported(Desktop.Action.APP_OPEN_FILE)) {
        Desktop.getDesktop().setOpenFileHandler { receiveFiles(it.files) }
    }
    application { AppWindow(rememberAppState(), ::exitApplication) }
}

@Composable
internal fun AppWindow(state: AppState, onClose: () -> Unit) {
    val window = rememberWindowState(size = DpSize(1240.dp, 800.dp)) // so that the list, the box and the Pokémon fit beside each other
    Window(onCloseRequest = { state.ifChangesMayBeLost("Discard and close", onClose) }, window, title = "PKHeX Native") {
        Box(Modifier.fillMaxSize().dragAndDropTarget({ true }, remember { FileDrop() })) { App(state) }
    }
}

/** Opens files dropped on the window. */
@OptIn(ExperimentalComposeUiApi::class)
private class FileDrop : DragAndDropTarget {
    override fun onDrop(event: DragAndDropEvent): Boolean {
        val dropped = event.dragData() as? DragData.FilesList ?: return false
        val files = dropped.readFiles().map(::URI).filter { it.scheme == "file" }.map(::File).filter { it.isFile }
        receiveFiles(files)
        return files.isNotEmpty()
    }
}
