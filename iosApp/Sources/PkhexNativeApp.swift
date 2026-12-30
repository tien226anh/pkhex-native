import Shared
import SwiftUI

@main
struct PkhexNativeApp: App {
    init() {
        // The build workflow runs `--self-check <save file>` to test the compiled PKHeX core.
        let arguments = CommandLine.arguments
        if let option = arguments.firstIndex(of: "--self-check"), option + 1 < arguments.count {
            print(SelfCheck_iosKt.selfCheckReport(samplePath: arguments[option + 1]))
            exit(0)
        }
    }

    var body: some Scene {
        WindowGroup {
            ComposeView()
                .ignoresSafeArea()
                .onOpenURL { Platform_iosKt.receiveFile(url: $0) }
        }
    }
}

private struct ComposeView: UIViewControllerRepresentable {
    func makeUIViewController(context: Context) -> UIViewController {
        MainViewControllerKt.MainViewController()
    }

    func updateUIViewController(_ controller: UIViewController, context: Context) {}
}
