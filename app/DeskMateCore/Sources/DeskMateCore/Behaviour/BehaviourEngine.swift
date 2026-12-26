import Foundation

/// Small deterministic generator, so behaviour can be replayed in tests.
public struct SeededGenerator: RandomNumberGenerator, Sendable {
    private var s: UInt64
    public init(seed: UInt64) { s = seed == 0 ? 0x9E3779B97F4A7C15 : seed }
    public mutating func next() -> UInt64 {
        s &+= 0x9E3779B97F4A7C15
        var z = s
        z = (z ^ (z >> 30)) &* 0xBF58476D1CE4E5B9
        z = (z ^ (z >> 27)) &* 0x94D049BB133111EB
        return z ^ (z >> 31)
    }
}

/// Decides what to do next. Each character has its own instance, seed, energy and memory, so no two act alike.
public struct BehaviourEngine: Sendable {
    public struct Context: Sendable {
        public var hour: Int
        public var canPerch: Bool
        public var available: Set<Activity>
        public var movement: Double, animation: Double
        public init(hour: Int, canPerch: Bool, available: Set<Activity>, movement: Double = 1, animation: Double = 1) {
            self.hour = hour; self.canPerch = canPerch; self.available = available; self.movement = movement; self.animation = animation
        }
    }
    public struct Choice: Equatable, Sendable {
        public var activity: Activity
        public var duration: Double
    }

    public private(set) var energy = 0.8
    public private(set) var recent: [Activity] = []
    var rng: SeededGenerator
    public var personality: Personality

    public init(personality: Personality, seed: UInt64) { self.personality = personality; rng = SeededGenerator(seed: seed) }

    public mutating func random(_ r: ClosedRange<Double>) -> Double { Double.random(in: r, using: &rng) }
    public mutating func chance(_ p: Double) -> Bool { random(0...1) < p }
    public mutating func pick<T>(_ a: [T]) -> T? { a.randomElement(using: &rng) }

    /// Pause before the next activity. Skewed: mostly short pauses, now and then a long one.
    public mutating func pause(settings: AppSettings) -> Double {
        let skew = -log(1 - random(0...0.95))                   // exponential, mean about 0.85
        return settings.idleDuration * personality.patience * (0.35 + 0.75 * skew) / max(settings.activityFrequency, 0.1)
    }

    public mutating func spend(_ a: Activity?, _ dt: Double) {
        energy = min(max(energy - (a?.effort ?? -0.002) * dt, 0), 1)
    }

    /// Current likelihoods, exposed for the tests and the control panel.
    public func weights(_ c: Context) -> [Activity: Double] {
        var out: [Activity: Double] = [:]
        for (a, like) in personality.likes where like > 0 && c.available.contains(a) {
            if a == .perch && !c.canPerch { continue }
            var w = like
            // Tired characters rest, rested characters move.
            if a.effort > 0.003 { w *= 0.15 + 1.35 * energy }
            if a.effort < -0.002 { w *= 0.5 + 1.2 * (1 - energy) }
            if a == .sleep { w *= energy < 0.3 ? 2.5 : energy > 0.75 ? 0.25 : 1; if c.hour >= 23 || c.hour < 6 { w *= 2 } }
            // Avoid loops: the last few activities are less attractive.
            for (i, r) in recent.reversed().prefix(4).enumerated() where r == a { w *= [0.08, 0.35, 0.6, 0.8][i] }
            if let last = recent.last { w *= Self.followUp(last, a) }
            // What the person asked for in the settings.
            switch a {
            case .stroll, .run, .perch: w *= c.movement
            case .dance, .jump, .wave, .sing, .play, .float: w *= c.animation
            default: break
            }
            out[a] = w
        }
        return out
    }

    /// What tends to come after what: walk, stop, look around, sit, rest, get up, dance.
    static func followUp(_ last: Activity, _ next: Activity) -> Double {
        switch (last, next) {
        case (.stroll, .lookAround), (.run, .lookAround): return 2.5
        case (.stroll, .sit), (.run, .sit), (.lookAround, .sit), (.lookAround, .stroll): return 1.7
        case (.sit, .sleep), (.read, .sleep), (.eat, .sleep): return 1.8
        case (.sleep, .stroll), (.sleep, .eat), (.sit, .stroll), (.work, .eat), (.work, .dance), (.sit, .dance): return 1.8
        case (.dance, .sit), (.dance, .eat), (.play, .sleep), (.jump, .dance): return 1.6
        case (.sleep, .sit), (.sleep, .work): return 0.4
        default: return 1
        }
    }

    public mutating func choose(_ c: Context) -> Choice? {
        let w = weights(c).sorted { $0.key.rawValue < $1.key.rawValue }
        let total = w.reduce(0) { $0 + $1.value }
        guard total > 0 else { return nil }
        var t = random(0...total)
        let a = w.first { t -= $0.value; return t <= 0 }?.key ?? w.last!.key
        return note(a)
    }

    /// Records an activity, whoever asked for it, and draws its duration.
    @discardableResult
    public mutating func note(_ a: Activity) -> Choice {
        recent.append(a); if recent.count > 8 { recent.removeFirst() }
        return Choice(activity: a, duration: random(a.duration))
    }
}

/// Rations speech so that bubbles stay occasional.
public struct SpeechEngine: Sendable {
    private var readyAt = 12.0
    private var lastLine: String?
    public init() {}

    /// Lines for urgent moments (being poked, falling) skip the long wait but never overlap.
    public mutating func line(for m: Moment, personality p: Personality, now: Double, urgent: Bool, brain: inout BehaviourEngine) -> String? {
        guard let pool = p.lines[m], !pool.isEmpty else { return nil }
        if !urgent && now < readyAt { return nil }
        let fresh = pool.filter { $0 != lastLine }
        guard let s = brain.pick(fresh.isEmpty ? pool : fresh) else { return nil }
        lastLine = s
        readyAt = now + brain.random(50...140) / max(p.talkativeness, 0.1)
        return s
    }
    public static func readingTime(_ s: String) -> Double { min(1.8 + Double(s.count) * 0.065, 6) }
}
