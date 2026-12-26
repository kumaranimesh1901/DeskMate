import Foundation

/// One sprite to draw.
public struct Frame: Equatable, Sendable {
    public var clip: String
    public var index: Int
    public var mirrored: Bool
}

/// The animation state machine.
///
/// A request for a new state becomes a queue of steps: the clips that carry the body from its current
/// posture to the new one, then the state's own clip. A transition that has started always finishes,
/// so nothing pops, and the rest of the queue is planned again from where it ends.
public final class AnimationController {
    struct Step: Equatable {
        enum Mode: Equatable { case once, loop, hold, look }
        var state: AnimationState
        var clip: String
        var from: Int
        var to: Int            // inclusive; from > to plays backwards
        var mode: Mode
        var facing: Facing?    // applied when the step starts
        var ends: Posture
        var isTransition: Bool
    }

    public private(set) var state: AnimationState = .idle
    public private(set) var facing: Facing = .right
    /// Extra height of the sprite above its feet position, in points at size 1.
    public private(set) var hop: Double = 0
    /// Playback speed of walk and run, so that the feet match the ground.
    public var locomotionRate = 1.0

    private var character: DeskCharacter
    private var steps: [Step] = []
    private var clock = 0.0                 // seconds into the current step
    private var look = (x: 0.0, y: 0.0)     // current gaze, -1...1
    private var lookTarget = (x: 0.0, y: 0.0)

    public init(character: DeskCharacter) {
        self.character = character
        steps = [main(.idle)]
    }

    public func setCharacter(_ c: DeskCharacter) {
        character = c; state = .idle; steps = [main(.idle)]; clock = 0; hop = 0; locomotionRate = 1
    }

    /// Where the body is once the current step is done.
    public var posture: Posture { steps.first?.ends ?? .standing }
    public var isInTransition: Bool { steps.first?.isTransition ?? false }

    // MARK: Requests

    public func play(_ new: AnimationState, facing newFacing: Facing? = nil) {
        let target = character.supports(new) ? new : .idle
        let wanted = newFacing ?? facing
        if target == state, steps.first?.state == target, steps.last.map({ $0.mode != .once }) ?? false,
           wanted == facing || character.posture(for: target) != .moving { return }

        if target.interrupts {
            facing = wanted; steps = interrupting(target); state = target; clock = 0; hop = 0
            return
        }
        // Keep a running transition, replace everything after it.
        var kept: [Step] = []
        if let s = steps.first, s.isTransition { kept = [s] }
        let start = kept.last?.ends ?? (steps.first.map { $0.ends } ?? .standing)
        let end = character.posture(for: target)
        var plan: [Step] = []
        let turning = start == .moving && end == .moving && wanted != facing
        if turning {
            plan += route(.moving, .standing, for: target)
            var back = route(.standing, .moving, for: target)
            if !back.isEmpty { back[0].facing = wanted }
            plan += back
        } else {
            plan += route(start, end, for: target)
            if end == .moving, wanted != facing, !plan.isEmpty { plan[0].facing = wanted }
        }
        var last = main(target)
        if end == .moving || newFacing != nil { last.facing = wanted }
        plan.append(last)
        steps = kept + plan
        state = target
        if kept.isEmpty { clock = 0; begin() }
    }

    /// The air phase of a leap is over.
    public func touchDown() {
        guard state == .leap else { return }
        let n = frames("jump")
        steps = [Step(state: .leap, clip: "jump", from: at(0.70, n), to: n - 1, mode: .once, facing: nil, ends: .standing, isTransition: true)]
        clock = 0; hop = 0
    }

    /// Gaze direction, each axis -1...1. x is to the right, y is up.
    public func lookToward(x: Double, y: Double) { lookTarget = (min(max(x, -1), 1), min(max(y, -1), 1)) }

    // MARK: Time

    /// Advances the animation. Returns the state that has just finished, if any.
    @discardableResult
    public func advance(_ dt: Double) -> AnimationState? {
        let ease = 1 - exp(-dt * 7)
        look.x += (lookTarget.x - look.x) * ease; look.y += (lookTarget.y - look.y) * ease
        clock += dt * rate
        var finished: AnimationState?
        while let s = steps.first, s.mode == .once, clock >= length(s) {
            clock -= length(s)
            steps.removeFirst()
            if steps.isEmpty {
                finished = s.state
                state = .idle
                steps = [main(.idle)]; clock = 0
            }
            begin()
        }
        hop = jumpHeight()
        return finished
    }

    public var frame: Frame {
        guard let s = steps.first else { return Frame(clip: "idle", index: 0, mirrored: false) }
        // Front views are never mirrored, or props and partings would switch sides while standing still.
        // Clips that show a side do follow the facing.
        let sided = Self.sidedClips.contains(s.clip) || character.id == "bolt"
        return Frame(clip: s.clip, index: index(s), mirrored: sided && s.clip != "look" && facing == .left)
    }

    static let sidedClips: Set<String> = ["walk", "run", "turn", "fall", "land", "sleep", "lie_down", "eat", "play"]

    // MARK: Planning

    private func frames(_ clip: String) -> Int { max(character.clips[clip]?.frames ?? 1, 1) }
    private func at(_ t: Double, _ n: Int) -> Int { min(max(Int((t * Double(n)).rounded(.down)), 0), n - 1) }

    private func main(_ s: AnimationState) -> Step {
        let info = character.clips[s.clip]
        let mode: Step.Mode = s == .lookAtCursor ? .look : (info?.loop ?? true) ? .loop : .once
        return Step(state: s, clip: s.clip, from: 0, to: frames(s.clip) - 1, mode: mode, facing: nil, ends: character.posture(for: s), isTransition: false)
    }

    private func interrupting(_ s: AnimationState) -> [Step] {
        guard s == .leap else {
            var m = main(s)
            if s == .land { m.ends = .standing }
            return [m]
        }
        let n = frames("jump")
        return [Step(state: .leap, clip: "jump", from: 0, to: at(0.33, n), mode: .once, facing: nil, ends: .airborne, isTransition: true),
                Step(state: .leap, clip: "jump", from: at(0.50, n), to: at(0.50, n), mode: .hold, facing: nil, ends: .airborne, isTransition: false)]
    }

    /// Clips that carry the body between two postures.
    private func route(_ a: Posture, _ b: Posture, for s: AnimationState) -> [Step] {
        func clip(_ name: String, _ reversed: Bool, _ end: Posture) -> [Step] {
            guard character.clips[name] != nil else { return [] }
            let n = frames(name)
            return [Step(state: s, clip: name, from: reversed ? n - 1 : 0, to: reversed ? 0 : n - 1, mode: .once, facing: nil, ends: end, isTransition: true)]
        }
        if a == b { return [] }
        switch (a, b) {
        case (.standing, .sitting): return clip("sit_down", false, .sitting)
        case (.sitting, .standing): return clip("sit_down", true, .standing)
        case (.sitting, .lying): return clip("lie_down", false, .lying)
        case (.lying, .sitting): return clip("lie_down", true, .sitting)
        case (.standing, .moving): return clip("turn", false, .moving)
        case (.moving, .standing): return clip("turn", true, .standing)
        case (.sitting, .perched), (.perched, .sitting), (.airborne, _): return []
        case (.perched, _): return route(.sitting, b, for: s)
        case (_, .perched): return route(a, .sitting, for: s)
        case (.moving, _): return route(.moving, .standing, for: s) + route(.standing, b, for: s)
        case (_, .moving): return route(a, .standing, for: s) + route(.standing, .moving, for: s)
        case (.standing, .lying): return route(.standing, .sitting, for: s) + route(.sitting, .lying, for: s)
        case (.lying, .standing): return route(.lying, .sitting, for: s) + route(.sitting, .standing, for: s)
        default: return []
        }
    }

    // MARK: Playback

    private func begin() { if let f = steps.first?.facing { facing = f } }

    private var rate: Double {
        guard let s = steps.first else { return 1 }
        if s.clip == "walk" || s.clip == "run" { return locomotionRate }
        // Hurry through a transition when something else is waiting behind it.
        return s.isTransition && steps.count > 2 ? 1.35 : 1
    }

    private func length(_ s: Step) -> Double {
        let fps = character.clips[s.clip]?.fps ?? 12
        return Double(abs(s.to - s.from) + 1) / max(fps, 1)
    }

    private func index(_ s: Step) -> Int {
        let fps = character.clips[s.clip]?.fps ?? 12, i = Int(clock * fps + 1e-6), n = abs(s.to - s.from) + 1
        switch s.mode {
        case .hold: return s.from
        case .look: return LookGrid.index(x: look.x, y: look.y)
        case .loop: return s.from + (i % n)
        case .once: return s.from + min(i, n - 1) * (s.to >= s.from ? 1 : -1)
        }
    }

    private func jumpHeight() -> Double {
        guard let s = steps.first, s.state == .jump, s.clip == "jump", s.mode == .once else { return 0 }
        let t = (clock / length(s) - 0.30) / 0.46
        return t > 0 && t < 1 ? 36 * 4 * t * (1 - t) : 0
    }
}

/// The "look" clip is a grid of head turns: 9 directions by 3 heights (down, level, up).
public enum LookGrid {
    public static let columns = 9, rows = 3
    public static func index(x: Double, y: Double) -> Int {
        let c = min(max(Int(((x + 1) / 2 * Double(columns - 1)).rounded()), 0), columns - 1)
        let r = min(max(Int(((y + 1) / 2 * Double(rows - 1)).rounded()), 0), rows - 1)
        return r * columns + c
    }
}
