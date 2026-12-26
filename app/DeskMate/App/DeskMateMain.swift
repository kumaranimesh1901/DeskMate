import AppKit

@main
@MainActor
enum DeskMateMain {
    // NSApplication does not retain its delegate.
    private static let delegate = AppDelegate()

    static func main() {
        let app = NSApplication.shared
        app.delegate = delegate
        app.setActivationPolicy(.accessory)      // no Dock icon until the control panel opens
        app.run()
    }
}
