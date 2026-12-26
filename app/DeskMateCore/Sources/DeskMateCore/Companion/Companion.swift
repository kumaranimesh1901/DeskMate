import Foundation
#if canImport(CoreGraphics)
import CoreGraphics      // CGPoint and CGRect members; on Linux they come with Foundation
#endif

/// The living character: joins behaviour, movement, animation and speech.
///
/// The app calls `tick` once per frame and draws the result. All input arrives through the methods below,
/// so the whole companion runs without a screen in tests.
public final class Companion {
    public struct Output: Equatable, Sendable {
        public var frame: Frame
        /// Feet position in global coordinates.
        public var position: CGPoint
        /// Extra height of the sprite in points, already scaled.
        public var hop: Double
        public var bubble: String?
        /// 0...1, the annoyed orange flush from the reference.
        public var flush: Double
        public var isGrounded: Bool
        public var state: AnimationState
    }
    public enum Sound: String, Sendable { case hop, land, thud, pop, chime }

    public private(set) var character: DeskCharacter
    public var settings: AppSettings
    public let animation: AnimationController
    public let movement: MovementEngine
    public private(set) var brain: BehaviourEngine
    public private(set) var followsCursor = false
    /// Sounds to play since the last call to `takeSounds`.
    private var sounds: [Sound] = []

    private enum Plan: Equatable {
        case resting(until: Double)
        case doing(Activity, until: Double?)         // nil: ends by itself
        case travelling(Activity, then: CGPoint?)    // walking, then leaping to a point
        case manual(AnimationState, until: Double?)
        case airborne(voluntary: Bool, then: Activity?)
        case recovering
        case held
        case watching(until: Double)
    }
    private var plan: Plan
    private var now = 0.0
    private var speech = SpeechEngine()
    private var bubble: (text: String, until: Double)?
    private var flush = 0.0
    private var cursor = CGPoint(x: -1e6, y: -1e6), cursorSpeed = 0.0
    private var nextWatch = 6.0
    private var trail: [(t: Double, p: CGPoint)] = []
    private var grabOffset = CGPoint.zero
    private var greeted = false
    /// Whether the last fall came from the user's hand and not from a closed window.
    private var wasDropped = false
    /// Hour of the day, replaceable in tests.
    public var hour: () -> Int = { Calendar.current.component(.hour, from: Date()) }

    public init(character: DeskCharacter, settings: AppSettings, position: CGPoint, seed: UInt64) {
        self.character = character; self.settings = settings
        animation = AnimationController(character: character); movement = MovementEngine(position: position)
        brain = BehaviourEngine(personality: character.personality, seed: seed)
        plan = .airborne(voluntary: true, then: nil)
    }

    public func setCharacter(_ c: DeskCharacter, seed: UInt64) {
        character = c; animation.setCharacter(c); brain = BehaviourEngine(personality: c.personality, seed: seed)
        movement.stop(); bubble = nil; flush = 0; greeted = false; followsCursor = false
        plan = movement.isAirborne ? .airborne(voluntary: true, then: nil) : .resting(until: now + 2)
        sounds.append(.chime)
    }

    public func takeSounds() -> [Sound] { defer { sounds = [] }; return sounds }
    public var isAsleep: Bool { animation.state == .sleep && !animation.isInTransition }
    /// True when something moves across the screen and needs a high frame rate.
    public var needsSmoothMotion: Bool { movement.isMoving || movement.isAirborne || movement.support == .held || animation.state == .jump }

    // MARK: Commands from the user

    /// Actions from the panel and the context menu.
    public func perform(_ a: Activity, world: DesktopWorld) {
        guard movement.support != .held, !movement.isAirborne else { return }
        followsCursor = false
        brain.note(a)
        start(a, world: world, asked: true)
    }

    public func setFollowsCursor(_ on: Bool) {
        followsCursor = on
        if on { say(.cursor, urgent: true) } else if case .travelling = plan { rest() }
    }

    public func poke() {
        guard movement.support != .held, !movement.isAirborne else { return }
        if case .recovering = plan { return }
        movement.stop()
        // Perched characters stay seated, the others react with their whole body.
        if case .window = movement.support, animation.posture == .perched { say(.poked, urgent: true); sounds.append(.pop); return }
        plan = .manual(.interact, until: nil); animation.play(.interact)
        say(.poked, urgent: true); sounds.append(.pop)
    }

    public func grab(at p: CGPoint) {
        grabOffset = CGPoint(x: movement.position.x - p.x, y: movement.position.y - p.y)
        movement.grab(); trail = [(now, p)]; plan = .held
        animation.play(.dragged); bubble = nil
        say(.dragged, urgent: true, chance: 0.5)
    }

    public func drag(to p: CGPoint) {
        guard movement.support == .held else { return }
        movement.drag(to: CGPoint(x: p.x + grabOffset.x, y: p.y + grabOffset.y))
        trail.append((now, p)); trail.removeAll { now - $0.t > 0.12 }
    }

    public func release(world: DesktopWorld) {
        guard movement.support == .held else { return }
        var v = Velocity(dx: 0, dy: 0)
        if let a = trail.first, let b = trail.last, b.t - a.t > 0.01 { v = Velocity(dx: Double(b.p.x - a.p.x) / (b.t - a.t), dy: Double(b.p.y - a.p.y) / (b.t - a.t)) }
        let floor = world.screen(at: Double(movement.position.x), Double(movement.position.y)).map { Double($0.visible.minY) } ?? 0
        movement.release(velocity: v); wasDropped = true
        // Put down gently near the ground, otherwise fall.
        let gentle = Double(movement.position.y) - floor < 40
        plan = .airborne(voluntary: gentle, then: nil)
        animation.play(gentle ? .leap : .fall, facing: v.dx < -40 ? .left : v.dx > 40 ? .right : nil)
    }

    public func cursorMoved(to p: CGPoint, dt: Double) {
        if dt > 0 { let d = hypot(p.x - cursor.x, p.y - cursor.y); cursorSpeed = cursorSpeed * 0.8 + min(Double(d) / dt, 4000) * 0.2 }
        cursor = p
    }

    // MARK: Time

    public func tick(_ dt: Double, world: DesktopWorld) -> Output {
        let dt = min(max(dt, 0), 0.1)          // after a pause or a sleep of the Mac, do not jump ahead
        now += dt
        for e in movement.update(dt, world: world) { handle(e, world: world) }
        updateFacingAndRate()
        look()
        let finished = animation.advance(dt)
        think(finished, world: world)
        brain.spend(currentActivity, dt)
        if let b = bubble, now >= b.until { bubble = nil }
        let hot = animation.state == .annoyed
        flush += ((hot ? 1 : 0) - flush) * (1 - exp(-dt * (hot ? 5 : 2)))
        return Output(frame: animation.frame, position: movement.position, hop: animation.hop * settings.characterSize,
                      bubble: settings.speechBubbles ? bubble?.text : nil, flush: flush < 0.01 ? 0 : flush, isGrounded: !movement.isAirborne && movement.support != .held, state: animation.state)
    }

    public var currentActivity: Activity? {
        switch plan {
        case .doing(let a, _), .travelling(let a, _): return a
        default: return nil
        }
    }

    // MARK: Decisions

    private func think(_ finished: AnimationState?, world: DesktopWorld) {
        switch plan {
        case .held, .airborne: break
        case .recovering:
            if finished == .land {
                plan = .manual(.annoyed, until: now + 3.6); animation.play(.annoyed)
                if !wasDropped { say(.annoyed, urgent: true) }
            }
        case .manual(_, let end):
            if let e = end { if now >= e { rest() } } else if finished != nil { rest() }
        case .doing(let a, let end):
            if let e = end { if now >= e { rest() } } else if finished == a.state { rest() }
        case .travelling(_, let next):
            if !movement.isMoving && next == nil { rest() }
            else if followsCursor { follow(world) }
        case .watching(let end):
            if followsCursor { follow(world) } else if now >= end { rest() }
        case .resting(let until):
            if !greeted, now > 1.2 { greeted = true; greet(); return }
            if followsCursor { follow(world); return }
            if settings.cursorInteraction, now >= nextWatch, cursorDistance < 260 * settings.characterSize * settings.interactionSensitivity,
               cursorSpeed > 60 / settings.interactionSensitivity, animation.posture == .standing {
                plan = .watching(until: now + brain.random(2.5...6)); nextWatch = now + brain.random(14...40) / settings.interactionSensitivity
                animation.play(.lookAtCursor); say(.cursor, urgent: false)
                return
            }
            guard now >= until else { return }
            guard settings.randomActivities else { plan = .resting(until: now + 3); return }
            let can = Set(Activity.allCases.filter { character.supports($0.state) })
            let c = BehaviourEngine.Context(hour: hour(), canPerch: settings.sitOnWindows && !reachable(world).isEmpty, available: can, movement: settings.movementFrequency, animation: settings.animationFrequency)
            if let choice = brain.choose(c) { start(choice.activity, duration: choice.duration, world: world, asked: false) } else { rest() }
        }
    }

    private func start(_ a: Activity, duration: Double? = nil, world: DesktopWorld, asked: Bool) {
        let time = duration ?? brain.random(a.duration)
        switch a {
        case .stroll, .run:
            stroll(a, world: world)
        case .perch:
            guard let l = brain.pick(reachable(world)) else {
                // Nothing to sit on: the ground will do.
                start(.sit, duration: time, world: world, asked: asked); return
            }
            climb(l)
        case .lookAround:
            movement.stop(); plan = .doing(a, until: now + time); animation.play(.lookAtCursor)
        case .jump, .wave:
            movement.stop(); plan = .doing(a, until: nil); animation.play(a.state)
            if a == .jump { sounds.append(.hop) }
        default:
            movement.stop()
            let onWindow = if case .window = movement.support { true } else { false }
            plan = .doing(a, until: now + (asked ? max(time, 12) : time))
            animation.play(a == .sit && onWindow && character.supports(.perch) ? .perch : a.state)
        }
        switch a {
        case .dance: say(.dance, urgent: asked, chance: asked ? 0.6 : 1)
        case .sleep: say(.sleepy, urgent: asked)
        case .work: say(.work, urgent: false)
        case .eat: say(.eat, urgent: false)
        case .game, .read, .sing, .play, .float: say(.favourite, urgent: false)
        case .sit, .lookAround, .perch: say(.chat, urgent: false)
        default: break
        }
    }

    private func rest() {
        movement.stop()
        plan = .resting(until: now + brain.pause(settings: settings))
        let onWindow = if case .window = movement.support { true } else { false }
        animation.play(onWindow && animation.posture == .perched ? .perch : .idle)
    }

    private func greet() {
        plan = .doing(.wave, until: nil); animation.play(.wave); say(.greeting, urgent: true)
    }

    // MARK: Going places

    private func stroll(_ a: Activity, world: DesktopWorld) {
        // From a window, go down first or wander along the edge.
        let r = movement.walkRange(in: world), x = Double(movement.position.x)
        if case .window = movement.support {
            if r.upperBound - r.lowerBound < 160 || brain.chance(0.6) { hopDown(world); return }
        } else if brain.chance(0.25), let p = otherFloor(world) {
            head(a, to: p.edge, then: p.landing); return
        }
        // Mostly short walks, sometimes all the way. Never a step or two.
        let span = r.upperBound - r.lowerBound
        let far = a == .run || brain.chance(0.25)
        let lo = min(110, span * 0.4), d = far ? brain.random(min(span * 0.45, 400)...max(span, 401)) : brain.random(lo...max(min(span * 0.4, 460), lo + 1))
        let roomRight = r.upperBound - x, roomLeft = x - r.lowerBound
        let right = roomRight < lo ? false : roomLeft < lo ? true : brain.chance(roomRight / max(span, 1) * 0.7 + 0.15)
        head(a, to: min(max(x + (right ? d : -d), r.lowerBound), r.upperBound), then: nil)
    }

    private func head(_ a: Activity, to x: Double, then p: CGPoint?) {
        let run = a == .run && character.supports(.run)
        let base = run ? character.locomotion.run : character.locomotion.walk
        plan = .travelling(a, then: p)
        if abs(x - Double(movement.position.x)) < 3 { arrive(); return }
        movement.walk(to: x, speed: base * settings.characterSize * settings.movementSpeed * character.personality.pace)
        animation.play(run ? .run : .walk, facing: x < Double(movement.position.x) ? .left : .right)
    }

    private func climb(_ l: Ledge) {
        // Run up from beside the landing spot, then one big jump.
        let x = min(max(brain.random(l.minX + 40...max(l.maxX - 40, l.minX + 41)), l.minX + 30), l.maxX - 30)
        let side = Double(movement.position.x) < x ? -1.0 : 1.0
        head(.perch, to: x + side * brain.random(60...130), then: CGPoint(x: x, y: l.y))
    }

    private func hopDown(_ world: DesktopWorld) {
        guard let s = world.screen(at: Double(movement.position.x), Double(movement.position.y)) else { return }
        let r = Double(s.visible.minX) + movement.margin...Double(s.visible.maxX) - movement.margin
        let dx = brain.random(50...120) * (brain.chance(0.5) ? 1 : -1)
        launch(to: CGPoint(x: min(max(Double(movement.position.x) + dx, r.lowerBound), r.upperBound), y: Double(s.visible.minY)), then: nil)
    }

    /// The nearest screen whose floor is at another height, with the place to jump from and to.
    private func otherFloor(_ world: DesktopWorld) -> (edge: Double, landing: CGPoint)? {
        guard let s = world.screen(at: Double(movement.position.x), Double(movement.position.y)) else { return nil }
        let r = world.floorRange(of: s), m = movement.margin
        for o in world.screens where abs(o.visible.minY - s.visible.minY) >= 2 && abs(o.visible.minY - s.visible.minY) < 700 {
            if abs(Double(o.visible.minX) - r.upperBound) < 2 { return (r.upperBound - m, CGPoint(x: Double(o.visible.minX) + m + 50, y: Double(o.visible.minY))) }
            if abs(Double(o.visible.maxX) - r.lowerBound) < 2 { return (r.lowerBound + m, CGPoint(x: Double(o.visible.maxX) - m - 50, y: Double(o.visible.minY))) }
        }
        return nil
    }

    private func reachable(_ world: DesktopWorld) -> [Ledge] {
        guard case .floor = movement.support, let s = world.screen(at: Double(movement.position.x), Double(movement.position.y)) else { return [] }
        return world.ledges.filter { $0.minX >= Double(s.frame.minX) - 1 && $0.maxX <= Double(s.frame.maxX) + 1 }
    }

    private func launch(to p: CGPoint, then a: Activity?) {
        plan = .airborne(voluntary: true, then: a)
        animation.play(.leap, facing: p.x < movement.position.x ? .left : .right)
        movement.leap(to: p); sounds.append(.hop)
    }

    private func arrive() {
        guard case .travelling(let a, let next) = plan else { return }
        if let p = next { launch(to: p, then: a == .perch ? .perch : nil) } else { rest() }
    }

    private func follow(_ world: DesktopWorld) {
        let dx = Double(cursor.x - movement.position.x), gap = 70 * settings.characterSize
        if case .window = movement.support { hopDown(world); return }
        let r = movement.walkRange(in: world), goal = min(max(Double(cursor.x) - (dx < 0 ? -1 : 1) * gap, r.lowerBound), r.upperBound)
        if abs(dx) > gap * 1.6, abs(goal - Double(movement.position.x)) > 20 {
            head(abs(dx) > 420 ? .run : .stroll, to: goal, then: nil)
        } else {
            if movement.isMoving { movement.stop() }
            if animation.state != .lookAtCursor { animation.play(.lookAtCursor) }
            plan = .watching(until: now + 1)
        }
    }

    // MARK: Reactions

    private func handle(_ e: MovementEngine.Event, world: DesktopWorld) {
        switch e {
        case .arrived: arrive()
        case .lostSupport:
            // Someone closed the window we sat on.
            wasDropped = false
            plan = .airborne(voluntary: false, then: nil); bubble = nil; animation.play(.fall)
        case .landed(let hard):
            var voluntary = true, next: Activity?
            if case .airborne(let v, let a) = plan { voluntary = v; next = a }
            if hard && !voluntary {
                plan = .recovering; animation.play(.land); say(wasDropped ? .dropped : .fell, urgent: true); sounds.append(.thud)
                return
            }
            sounds.append(.land)
            if animation.state == .leap { animation.touchDown() } else { animation.play(.idle) }
            if next == .perch, character.supports(.perch) {
                plan = .doing(.perch, until: now + brain.random(Activity.perch.duration)); animation.play(.perch)
            } else { plan = .resting(until: now + brain.random(0.8...3)); animation.play(.idle) }
        }
    }

    private func updateFacingAndRate() {
        let natural = (animation.state == .run ? character.locomotion.run : character.locomotion.walk) * settings.characterSize
        animation.locomotionRate = movement.isMoving ? min(max(movement.speed / max(natural, 1), 0.55), 2) : 1
    }

    private var cursorDistance: Double { Double(hypot(cursor.x - movement.position.x, cursor.y - movement.position.y - CGFloat(character.height * 0.7 * settings.characterSize))) }

    private func look() {
        guard animation.state == .lookAtCursor else { return }
        if case .doing(.lookAround, _) = plan {
            // Looking around by itself: slow sweeps with pauses.
            let t = now * 0.9; animation.lookToward(x: max(-1, min(1, 1.5 * sin(t))), y: 0.55 * sin(t * 0.53)); return
        }
        let eye = Double(movement.position.y) + character.height * 0.72 * settings.characterSize
        let dx = Double(cursor.x - movement.position.x), dy = Double(cursor.y) - eye
        let reach = 190 * settings.characterSize
        animation.lookToward(x: dx / reach, y: dy / reach)
    }

    private func say(_ m: Moment, urgent: Bool, chance: Double = 1) {
        guard settings.speechBubbles, brain.chance(chance) else { return }
        if let s = speech.line(for: m, personality: character.personality, now: now, urgent: urgent, brain: &brain) {
            bubble = (s, now + SpeechEngine.readingTime(s))
        }
    }
}
