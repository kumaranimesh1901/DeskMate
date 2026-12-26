import Foundation

/// What the character is doing, as far as animation is concerned.
public enum AnimationState: String, Codable, CaseIterable, Sendable {
    case idle, walk, run, sit, stand, dance, sleep, work, eat, jump, wave
    case lookAtCursor, interact, dragged
    // From the reference: sitting on windows, falling when the seat disappears, complaining.
    case perch, leap, fall, land, annoyed
    // Signature activities that only some characters have.
    case game, read, sing, play, float

    /// Sprite clip that shows this state.
    public var clip: String {
        switch self {
        case .stand: return "idle"
        case .lookAtCursor: return "look"
        case .leap: return "jump"
        default: return rawValue
        }
    }

    public var defaultPosture: Posture {
        switch self {
        case .sit, .work, .eat, .game, .read: return .sitting
        case .perch: return .perched
        case .sleep: return .lying
        case .walk, .run: return .moving
        case .dragged, .fall, .leap: return .airborne
        default: return .standing
        }
    }

    /// States that take over at once, without finishing the current transition.
    public var interrupts: Bool {
        switch self {
        case .dragged, .fall, .land, .leap: return true
        default: return false
        }
    }
}

/// Body posture. Transitions between postures have their own clips.
public enum Posture: String, Codable, Sendable {
    case standing, sitting, lying, perched, moving, airborne
}

public enum Facing: String, Codable, Sendable {
    case left, right
    public var sign: Double { self == .right ? 1 : -1 }
    public var flipped: Facing { self == .right ? .left : .right }
}
