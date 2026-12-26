import Foundation

/// Things a character can decide to do on its own.
public enum Activity: String, Codable, CaseIterable, Sendable {
    case stroll, run, lookAround, sit, dance, sleep, work, eat, jump, wave, perch, game, read, sing, play, float

    public var state: AnimationState {
        switch self {
        case .stroll: return .walk
        case .run: return .run
        case .lookAround: return .lookAtCursor
        case .sit: return .sit
        case .dance: return .dance
        case .sleep: return .sleep
        case .work: return .work
        case .eat: return .eat
        case .jump: return .jump
        case .wave: return .wave
        case .perch: return .perch
        case .game: return .game
        case .read: return .read
        case .sing: return .sing
        case .play: return .play
        case .float: return .float
        }
    }

    /// Energy used (positive) or recovered (negative) per second.
    var effort: Double {
        switch self {
        case .run: return 0.020
        case .dance, .sing, .play, .float: return 0.010
        case .stroll, .jump: return 0.005
        case .sleep: return -0.020
        case .sit, .perch, .read, .game: return -0.004
        case .eat: return -0.010
        default: return 0.001
        }
    }

    /// How long it usually lasts, in seconds.
    var duration: ClosedRange<Double> {
        switch self {
        case .sleep: return 40...140
        case .sit, .perch: return 14...45
        case .work, .read, .game: return 18...55
        case .dance, .sing, .play, .float: return 7...18
        case .eat: return 8...16
        case .lookAround: return 2.5...6
        default: return 0...0      // ends by itself: a walk arrives, a jump lands
        }
    }
}

public enum Moment: String, Codable, CaseIterable, Sendable {
    case greeting, chat, sleepy, dance, work, eat, poked, dragged, annoyed, cursor, favourite
    /// The window underneath went away, or the user let go high above the ground.
    case fell, dropped
}

public struct Personality: Codable, Equatable, Sendable {
    public var summary: String
    /// Relative likelihood of each activity. Missing means never.
    public var likes: [Activity: Double]
    /// 1 is average. Higher rests longer between activities.
    public var patience: Double
    /// 1 is average. Higher talks more often.
    public var talkativeness: Double
    /// Multiplies walking speed.
    public var pace: Double
    public var lines: [Moment: [String]]

    public init(summary: String, likes: [Activity: Double], patience: Double = 1, talkativeness: Double = 1, pace: Double = 1, lines: [Moment: [String]]) {
        self.summary = summary; self.likes = likes; self.patience = patience
        self.talkativeness = talkativeness; self.pace = pace; self.lines = lines
    }
}

// Swift encodes dictionaries with enum keys as arrays unless the key opts in.
extension Activity: CodingKeyRepresentable {}
extension Moment: CodingKeyRepresentable {}
extension AnimationState: CodingKeyRepresentable {}
