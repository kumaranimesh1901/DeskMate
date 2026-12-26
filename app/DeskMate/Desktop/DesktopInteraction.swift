import AppKit
import SpriteKit

/// Turns mouse events on the character into pokes, drags and the context menu.
final class CharacterView: SKView {
    var onPoke: () -> Void = {}
    var onGrab: (CGPoint) -> Void = { _ in }
    var onDrag: (CGPoint) -> Void = { _ in }
    var onRelease: () -> Void = {}
    var menuItems: () -> [NSMenuItem] = { [] }
    private(set) var isDragging = false
    private var pressed: CGPoint?

    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    // The window moves with the drag, so positions come from the screen, not from the window.
    override func mouseDown(with event: NSEvent) {
        if event.modifierFlags.contains(.control) { rightMouseDown(with: event); return }
        pressed = NSEvent.mouseLocation
    }

    override func mouseDragged(with event: NSEvent) {
        guard let start = pressed else { return }
        let p = NSEvent.mouseLocation
        if !isDragging, hypot(p.x - start.x, p.y - start.y) > 4 { isDragging = true; onGrab(start) }
        if isDragging { onDrag(p) }
    }

    override func mouseUp(with event: NSEvent) {
        guard pressed != nil else { return }
        pressed = nil
        if isDragging { isDragging = false; onRelease() } else { onPoke() }
    }

    override func rightMouseDown(with event: NSEvent) {
        let menu = NSMenu()
        for i in menuItems() { menu.addItem(i) }
        NSMenu.popUpContextMenu(menu, with: event, for: self)
    }
}
