import AppKit
import SpriteKit

/// The borderless, transparent window the character lives in. It is only as large as the character and
/// its speech bubble, and moves with it.
final class FloatingCharacterWindow: NSPanel {
    init(content: NSView) {
        super.init(contentRect: NSRect(x: 0, y: 0, width: 200, height: 200), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        isReleasedWhenClosed = false
        hidesOnDeactivate = false
        becomesKeyOnlyIfNeeded = true
        isMovableByWindowBackground = false
        animationBehavior = .none
        ignoresMouseEvents = true              // DesktopController lets clicks in while the cursor is on the body
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        contentView = content
        setAlwaysOnTop(true)
    }

    func setAlwaysOnTop(_ on: Bool) {
        isFloatingPanel = on
        level = on ? .floating : .normal
    }

    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
    // AppKit would push the window away from the menu bar and screen edges.
    override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect { frameRect }
}
