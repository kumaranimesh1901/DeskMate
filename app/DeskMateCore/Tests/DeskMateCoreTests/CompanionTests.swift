import XCTest
#if canImport(CoreGraphics)
import CoreGraphics      // CGPoint and CGRect members; on Linux they come with Foundation
#endif
@testable import DeskMateCore

final class CompanionTests: XCTestCase {
    func testGreetsThenLivesItsOwnLife() {
        let c = companion(); var states: [AnimationState] = [], lines: [String] = []
        c.run(600) { o in
            if states.last != o.state { states.append(o.state) }
            if let b = o.bubble, lines.last != b { lines.append(b) }
            XCTAssertTrue((0...1512).contains(Double(o.position.x)))
        }
        XCTAssertTrue(BuiltInCast.kai.personality.lines[.greeting]!.contains(lines.first!))
        XCTAssertGreaterThan(Set(states).count, 5, "\(states)")
        // About one unprompted line a minute at most.
        XCTAssertLessThan(lines.count, 14, "\(lines)")
    }

    func testCharactersDoNotActAlike() {
        func story(_ c: DeskCharacter, _ seed: UInt64) -> [AnimationState] {
            var c = c; c.clips = testClips; var s: [AnimationState] = []; companion(c, seed: seed).run(300) { if s.last != $0.state { s.append($0.state) } }; return s
        }
        XCTAssertNotEqual(story(BuiltInCast.kai, 1), story(BuiltInCast.mika, 1)); XCTAssertNotEqual(story(BuiltInCast.kai, 1), story(BuiltInCast.kai, 2))
        XCTAssertEqual(story(BuiltInCast.kai, 1), story(BuiltInCast.kai, 1))
    }

    func testEveryPanelActionWorksFromEveryPosture() {
        for a: Activity in [.sit, .stroll, .dance, .sleep, .work, .eat, .wave, .jump] {
            for before: Activity in [.sit, .sleep, .stroll, .dance] {
                let c = companion { $0.randomActivities = false }; c.run(4)
                c.perform(before, world: world); c.run(3); c.perform(a, world: world)
                var seen = false; c.run(3) { if $0.state == a.state { seen = true } }
                XCTAssertTrue(seen, "\(before) then \(a)")
            }
        }
    }

    func testClosingTheWindowMakesItFallLandAndComplain() {
        let l = Ledge(windowID: 5, minX: 500, maxX: 1000, y: 560, windowMinX: 500), w = DesktopWorld(screens: [main], ledges: [l])
        let c = companion(); c.run(4, w); c.perform(.perch, world: w)
        var o = c.run(9, w)
        XCTAssertEqual(o.state, .perch); XCTAssertEqual(Double(o.position.y), 560, accuracy: 0.01)
        var states: [AnimationState] = [], flush = 0.0, said: String?
        o = c.run(7) { o in if states.last != o.state { states.append(o.state) }; flush = max(flush, o.flush); if o.state == .annoyed { said = o.bubble ?? said } }
        XCTAssertEqual(Array(states.prefix(3)), [.fall, .land, .annoyed]); XCTAssertEqual(Double(o.position.y), 70, accuracy: 0.01)
        XCTAssertGreaterThan(flush, 0.9); XCTAssertTrue(BuiltInCast.kai.personality.lines[.annoyed]!.contains(said ?? ""))
    }

    func testDragAndGentleDrop() {
        let c = companion { $0.randomActivities = false }; c.run(5); let p = c.movement.position
        c.grab(at: CGPoint(x: p.x + 5, y: p.y + 60)); XCTAssertEqual(c.run(0.2).state, .dragged)
        c.drag(to: CGPoint(x: 305, y: 150)); XCTAssertEqual(Double(c.run(0.5).position.x), 300, accuracy: 0.01)
        c.release(world: world)
        let o = c.run(3); XCTAssertEqual(o.state, .idle); XCTAssertEqual(Double(o.position.y), 70, accuracy: 0.01)
    }

    func testDroppingFromHighUpIsAHardLanding() {
        let c = companion(); c.run(5); c.grab(at: c.movement.position); c.drag(to: CGPoint(x: 600, y: 800)); c.run(0.5); c.release(world: world)
        var states = Set<AnimationState>(); c.run(5) { states.insert($0.state) }
        XCTAssertTrue(states.isSuperset(of: [.fall, .land, .annoyed]))
    }

    func testComplaintFitsTheCauseOfTheFall() {
        let c = companion { $0.randomActivities = false }; c.run(5); let p = c.movement.position
        c.grab(at: p); c.drag(to: CGPoint(x: 600, y: 600)); c.run(0.3); c.release(world: world)
        var said: [String] = []; c.run(6) { o in if let b = o.bubble, said.last != b { said.append(b) } }
        let lines = BuiltInCast.kai.personality.lines
        XCTAssertTrue(said.contains { lines[.dropped]!.contains($0) }); XCTAssertFalse(said.contains { lines[.annoyed]!.contains($0) })
    }

    func testPokeReacts() {
        let c = companion { $0.randomActivities = false }; c.run(5); c.poke(); let o = c.run(0.3)
        XCTAssertEqual(o.state, .interact); XCTAssertNotNil(o.bubble); XCTAssertEqual(c.run(5).state, .idle)
    }

    func testFollowsTheCursor() {
        let c = companion { $0.randomActivities = false }; c.run(4); c.setFollowsCursor(true)
        for _ in 0..<900 { c.cursorMoved(to: CGPoint(x: 1300, y: 300), dt: 1 / 60); _ = c.tick(1 / 60, world: world) }
        XCTAssertEqual(Double(c.movement.position.x), 1230, accuracy: 60); XCTAssertEqual(c.animation.state, .lookAtCursor)
        for _ in 0..<900 { c.cursorMoved(to: CGPoint(x: 200, y: 300), dt: 1 / 60); _ = c.tick(1 / 60, world: world) }
        XCTAssertEqual(Double(c.movement.position.x), 270, accuracy: 60)
    }

    func testNoticesACursorNearby() {
        let c = companion { $0.randomActivities = false }; var seen = false
        for i in 0..<1500 { c.cursorMoved(to: CGPoint(x: 760 + 60 * sin(Double(i) / 8), y: 160), dt: 1 / 60); if c.tick(1 / 60, world: world).state == .lookAtCursor { seen = true } }
        XCTAssertTrue(seen)
    }

    func testRandomActivitiesAndBubblesCanBeTurnedOff() {
        let c = companion { $0.randomActivities = false; $0.speechBubbles = false; $0.cursorInteraction = false }; c.run(6)
        c.run(200) { XCTAssertEqual($0.state, .idle); XCTAssertNil($0.bubble) }
    }

    func testChainsAndEnergy() {
        var b = BehaviourEngine(personality: BuiltInCast.mika.personality, seed: 3)
        let ctx = BehaviourEngine.Context(hour: 14, canPerch: false, available: Set(Activity.allCases))
        XCTAssertNil(b.weights(ctx)[.perch])
        let fresh = b.weights(ctx); b.spend(.run, 60)
        XCTAssertLessThan(b.energy, 0.1); XCTAssertGreaterThan(b.weights(ctx)[.sleep]!, fresh[.sleep]! * 4); XCTAssertLessThan(b.weights(ctx)[.dance]!, fresh[.dance]!)
        var last: Activity?, repeats = 0
        for _ in 0..<500 { let a = b.choose(ctx)!.activity; if a == last { repeats += 1 }; last = a }
        XCTAssertLessThan(repeats, 25)
    }

    func testPersonalitiesShowInTheLongRun() {
        func count(_ p: Personality, _ a: Activity) -> Int {
            var b = BehaviourEngine(personality: p, seed: 11), n = 0
            let ctx = BehaviourEngine.Context(hour: 14, canPerch: true, available: Set(Activity.allCases))
            for _ in 0..<2000 { let c = b.choose(ctx)!; b.spend(c.activity, max(c.duration, 4)); if c.activity == a { n += 1 } }
            return n
        }
        XCTAssertGreaterThan(count(BuiltInCast.mika.personality, .wave), 3 * count(BuiltInCast.ren.personality, .wave))
        XCTAssertGreaterThan(count(BuiltInCast.ren.personality, .read), 200); XCTAssertGreaterThan(count(BuiltInCast.kai.personality, .game), 150)
        XCTAssertGreaterThan(count(BuiltInCast.bolt.personality, .run), 100); XCTAssertGreaterThan(count(BuiltInCast.nyx.personality, .float), 100)
    }
}
