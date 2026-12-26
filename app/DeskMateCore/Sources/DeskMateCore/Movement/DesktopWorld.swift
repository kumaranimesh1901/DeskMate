import Foundation
#if canImport(CoreGraphics)
import CoreGraphics      // CGPoint and CGRect members; on Linux they come with Foundation
#endif

public struct Screen: Equatable, Sendable {
    public var id: UInt32
    /// Global coordinates, origin at the bottom left, y up (the AppKit convention).
    public var frame: CGRect
    /// The part not covered by the menu bar and the Dock.
    public var visible: CGRect
    public init(id: UInt32, frame: CGRect, visible: CGRect) { self.id = id; self.frame = frame; self.visible = visible }
}

/// An ordinary application window, front most first when in a list.
public struct WindowInfo: Equatable, Sendable {
    public var id: Int
    public var frame: CGRect
    public init(id: Int, frame: CGRect) { self.id = id; self.frame = frame }
}

/// The visible part of a window's top edge.
public struct Ledge: Equatable, Sendable {
    public var windowID: Int
    public var minX: Double, maxX: Double, y: Double
    public var windowMinX: Double
    public init(windowID: Int, minX: Double, maxX: Double, y: Double, windowMinX: Double) {
        self.windowID = windowID; self.minX = minX; self.maxX = maxX; self.y = y; self.windowMinX = windowMinX
    }
    public var width: Double { maxX - minX }
}

public struct DesktopWorld: Equatable, Sendable {
    public var screens: [Screen]
    public var ledges: [Ledge]
    public init(screens: [Screen], ledges: [Ledge] = []) { self.screens = screens; self.ledges = ledges }

    public func screen(at x: Double, _ y: Double) -> Screen? {
        screens.first { $0.frame.contains(CGPoint(x: x, y: y)) } ?? screens.min { distance($0.frame, x, y) < distance($1.frame, x, y) }
    }
    private func distance(_ r: CGRect, _ x: Double, _ y: Double) -> Double {
        let dx = max(Double(r.minX) - x, 0, x - Double(r.maxX)), dy = max(Double(r.minY) - y, 0, y - Double(r.maxY))
        return dx * dx + dy * dy
    }

    /// Horizontal range that can be walked from a screen's floor without a step: neighbours whose floors line up are joined.
    public func floorRange(of s: Screen) -> ClosedRange<Double> {
        var lo = Double(s.visible.minX), hi = Double(s.visible.maxX), grew = true
        while grew {
            grew = false
            for o in screens where abs(o.visible.minY - s.visible.minY) < 2 {
                if abs(Double(o.visible.minX) - hi) < 2, Double(o.visible.maxX) > hi { hi = Double(o.visible.maxX); grew = true }
                if abs(Double(o.visible.maxX) - lo) < 2, Double(o.visible.minX) < lo { lo = Double(o.visible.minX); grew = true }
            }
        }
        return lo...max(hi, lo)
    }

    /// Finds the visible top edges of a front to back window list.
    public static func ledges(windows: [WindowInfo], screens: [Screen], minWidth: Double = 120, headroom: Double = 130) -> [Ledge] {
        var out: [Ledge] = []
        for (i, w) in windows.enumerated() {
            let y = Double(w.frame.maxY)
            guard let s = screens.first(where: { $0.frame.contains(CGPoint(x: w.frame.midX, y: w.frame.maxY - 1)) }),
                  y + headroom < Double(s.visible.maxY) + 1, y > Double(s.visible.minY) + 60 else { continue }
            var free = [(max(Double(w.frame.minX), Double(s.visible.minX)), min(Double(w.frame.maxX), Double(s.visible.maxX)))]
            // Windows in front hide the edge, or hide a body that would sit on it.
            for f in windows[..<i] where Double(f.frame.minY) < y + 40 && Double(f.frame.maxY) > y - 4 {
                let a = Double(f.frame.minX), b = Double(f.frame.maxX)
                free = free.flatMap { r -> [(Double, Double)] in b <= r.0 || a >= r.1 ? [r] : [(r.0, a), (b, r.1)].filter { $0.1 > $0.0 } }
            }
            for r in free where r.1 - r.0 >= minWidth {
                out.append(Ledge(windowID: w.id, minX: r.0, maxX: r.1, y: y, windowMinX: Double(w.frame.minX)))
            }
        }
        return out
    }
}
