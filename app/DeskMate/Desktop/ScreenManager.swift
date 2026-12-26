import AppKit
import DeskMateCore

/// Describes the desktop to the character: screens, and windows it can sit on.
@MainActor
final class ScreenManager {
    private(set) var world = DesktopWorld(screens: [])
    private var windowsAt = -Double.infinity, screensAt = -Double.infinity

    func invalidate() { windowsAt = -.infinity; screensAt = -.infinity }

    /// Reading the window list costs a little, so it happens four times a second while the character uses a
    /// window and every few seconds otherwise.
    func update(now: Double, windowsNeeded: Bool, usingWindow: Bool) {
        if now - screensAt > 2 { screensAt = now; readScreens() }
        guard windowsNeeded else { if !world.ledges.isEmpty { world.ledges = [] }; return }
        if now - windowsAt > (usingWindow ? 0.25 : 4) { windowsAt = now; readWindows() }
    }

    private func readScreens() {
        let screens = NSScreen.screens.map { s in
            Screen(id: (s.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber)?.uint32Value ?? 0, frame: s.frame, visible: s.visibleFrame)
        }
        if !screens.isEmpty, screens != world.screens { world.screens = screens }
    }

    /// Window bounds need no screen recording permission; titles would, and are not read.
    private func readWindows() {
        guard let list = CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]],
              let main = NSScreen.screens.first else { return }
        let mine = ProcessInfo.processInfo.processIdentifier
        let windows = list.compactMap { w -> WindowInfo? in
            guard (w[kCGWindowLayer as String] as? NSNumber)?.intValue == 0,
                  (w[kCGWindowOwnerPID as String] as? NSNumber)?.int32Value != mine,
                  (w[kCGWindowAlpha as String] as? NSNumber)?.doubleValue ?? 1 > 0.05,
                  let id = (w[kCGWindowNumber as String] as? NSNumber)?.intValue,
                  let bounds = w[kCGWindowBounds as String] as? NSDictionary,
                  let r = CGRect(dictionaryRepresentation: bounds as CFDictionary) else { return nil }
            // Window lists count from the top of the main screen, AppKit from its bottom.
            return WindowInfo(id: id, frame: CGRect(x: r.minX, y: main.frame.maxY - r.maxY, width: r.width, height: r.height))
        }
        let ledges = DesktopWorld.ledges(windows: windows, screens: world.screens)
        if ledges != world.ledges { world.ledges = ledges }
    }
}
