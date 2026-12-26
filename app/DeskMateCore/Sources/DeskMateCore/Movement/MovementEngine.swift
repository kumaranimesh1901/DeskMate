import Foundation
#if canImport(CoreGraphics)
import CoreGraphics      // CGPoint and CGRect members; on Linux they come with Foundation
#endif

/// Points per second.
public struct Velocity: Equatable, Sendable {
    public var dx: Double, dy: Double
    public init(dx: Double, dy: Double) { self.dx = dx; self.dy = dy }
}

/// Moves the character's feet around the desktop. Knows nothing about sprites.
public final class MovementEngine {
    public enum Support: Equatable, Sendable { case floor, window(Int), air, held }
    public enum Event: Equatable, Sendable {
        case arrived
        case lostSupport
        case landed(hard: Bool)
    }

    public private(set) var position: CGPoint
    public private(set) var velocity = Velocity(dx: 0, dy: 0)
    public private(set) var support: Support = .air
    /// Half the body width, kept inside the screen.
    public var margin = 34.0

    static let gravity = -2400.0, terminal = -1900.0
    private var target: Double?
    private var topSpeed = 0.0
    private var fallStart = 0.0
    private var leaping = false
    private var ledge: Ledge?

    public init(position: CGPoint) { self.position = position; fallStart = Double(position.y) }

    public var isMoving: Bool { target != nil }
    public var isAirborne: Bool { support == .air }
    public var speed: Double { abs(velocity.dx) }

    // MARK: Commands

    public func walk(to x: Double, speed: Double) {
        guard support != .air, support != .held else { return }
        target = x; topSpeed = max(speed, 1)
    }

    public func stop() { target = nil; velocity.dx = 0 }

    /// Jumps along an arc that ends exactly at p.
    public func leap(to p: CGPoint, clearance: Double = 46) {
        let g = -Self.gravity, y0 = Double(position.y), y1 = Double(p.y)
        let apex = max(y0, y1) + clearance
        let vy = (2 * g * (apex - y0)).squareRoot(), t = vy / g + (2 * (apex - y1) / g).squareRoot()
        velocity = Velocity(dx: (Double(p.x) - Double(position.x)) / t, dy: vy)
        support = .air; leaping = true; target = nil; fallStart = apex; ledge = nil
    }

    public func grab() { support = .held; target = nil; velocity = .init(dx: 0, dy: 0); ledge = nil; leaping = false }
    public func drag(to p: CGPoint) { if support == .held { position = p } }
    /// Lets go, with the hand's velocity.
    public func release(velocity v: Velocity) {
        guard support == .held else { return }
        velocity = Velocity(dx: min(max(v.dx, -1100), 1100), dy: min(max(v.dy, -900), 1100))
        support = .air; fallStart = Double(position.y); leaping = false
    }

    public func place(at p: CGPoint) { position = p; velocity = .init(dx: 0, dy: 0); support = .air; fallStart = Double(p.y); target = nil; ledge = nil; leaping = false }

    // MARK: Time

    /// `lift` is how high above the floor the body has to be when it lies on the ground (0 for feet).
    public func update(_ dt: Double, world: DesktopWorld) -> [Event] {
        guard !world.screens.isEmpty, dt > 0 else { return [] }
        switch support {
        case .held: return []
        case .air: return fly(dt, world)
        case .floor, .window: return ground(dt, world)
        }
    }

    /// The x range that can be walked right now.
    public func walkRange(in world: DesktopWorld) -> ClosedRange<Double> {
        if case .window = support, let l = ledge { return inset(l.minX...max(l.maxX, l.minX), 22) }
        guard let s = world.screen(at: Double(position.x), Double(position.y)) else { return Double(position.x)...Double(position.x) }
        return inset(world.floorRange(of: s), margin)
    }

    private func inset(_ r: ClosedRange<Double>, _ m: Double) -> ClosedRange<Double> {
        let lo = r.lowerBound + m, hi = r.upperBound - m
        return lo <= hi ? lo...hi : (lo + hi) / 2...(lo + hi) / 2
    }

    private func ground(_ dt: Double, _ world: DesktopWorld) -> [Event] {
        // Follow whatever we stand on.
        if case .window(let id) = support {
            let mine = world.ledges.filter { $0.windowID == id }
            guard let old = ledge, let first = mine.first else { return loseSupport() }
            let dx = first.windowMinX - old.windowMinX, x = Double(position.x) + dx
            guard let now = mine.first(where: { $0.minX - 4 <= x && x <= $0.maxX + 4 }) else { return loseSupport() }
            position = CGPoint(x: x, y: now.y); ledge = now
            target = target.map { $0 + dx }
        } else if let s = world.screen(at: Double(position.x), Double(position.y)) {
            let floor = Double(s.visible.minY)
            // The Dock grew or the resolution changed: step up. It shrank: drop.
            if Double(position.y) < floor { position.y = CGFloat(floor) }
            if Double(position.y) > floor + 1 {
                if Double(position.y) - floor < 90 { position.y = CGFloat(floor) } else { return loseSupport() }
            }
        }
        let range = walkRange(in: world)
        if Double(position.x) < range.lowerBound || Double(position.x) > range.upperBound {
            position.x = CGFloat(min(max(Double(position.x), range.lowerBound), range.upperBound))
        }
        guard let want = target else { return [] }
        let goal = min(max(want, range.lowerBound), range.upperBound)
        let d = goal - Double(position.x), dir = d < 0 ? -1.0 : 1.0
        // Speed up over about a third of a second, slow down before the goal.
        let accel = topSpeed * 3.2
        let braking = (2 * accel * abs(d)).squareRoot()
        let v = min(abs(velocity.dx) + accel * dt, topSpeed, max(braking, topSpeed * 0.25))
        velocity.dx = dir * v
        if abs(d) <= max(v * dt, 0.5) {
            position.x = CGFloat(goal); stop()
            return [.arrived]
        }
        position.x += CGFloat(velocity.dx * dt)
        return []
    }

    private func loseSupport() -> [Event] {
        support = .air; fallStart = Double(position.y); velocity = .init(dx: 0, dy: 0); target = nil; ledge = nil; leaping = false
        return [.lostSupport]
    }

    private func fly(_ dt: Double, _ world: DesktopWorld) -> [Event] {
        let y0 = Double(position.y)
        // Exact for constant acceleration, so a leap lands where it aimed whatever the frame rate.
        var vy = velocity.dy + Self.gravity * dt, y1 = y0 + velocity.dy * dt + 0.5 * Self.gravity * dt * dt
        if vy < Self.terminal { vy = Self.terminal; y1 = y0 + vy * dt }
        velocity.dy = vy
        var x = Double(position.x) + velocity.dx * dt
        fallStart = max(fallStart, y1)

        let lo = world.screens.map { Double($0.visible.minX) }.min()! + margin, hi = world.screens.map { Double($0.visible.maxX) }.max()! - margin
        if x < lo || x > hi { x = min(max(x, lo), max(lo, hi)); velocity.dx *= -0.45 }
        if !leaping { velocity.dx *= exp(-dt * 0.8) }

        if vy < 0 {
            // Window edges first, they are higher up.
            let hit = world.ledges.filter { $0.minX + 8 <= x && x <= $0.maxX - 8 && y0 >= $0.y - 0.5 && y1 <= $0.y }.max { $0.y < $1.y }
            if let l = hit { return land(x, l.y, .window(l.windowID), l) }
            if let s = world.screen(at: x, max(y1, y0)), y1 <= Double(s.visible.minY) {
                return land(x, Double(s.visible.minY), .floor, nil)
            }
        }
        position = CGPoint(x: x, y: y1)
        return []
    }

    private func land(_ x: Double, _ y: Double, _ s: Support, _ l: Ledge?) -> [Event] {
        let hard = !leaping && fallStart - y > 150
        position = CGPoint(x: x, y: y); velocity = .init(dx: 0, dy: 0); support = s; ledge = l; leaping = false
        return [.landed(hard: hard)]
    }
}
