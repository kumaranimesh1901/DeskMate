import XCTest
@testable import DeskMateCore

final class AnimationTests: XCTestCase {
    /// Collapses the played frames into the order of clips.
    private func clips(_ a: AnimationController, _ seconds: Double) -> [String] {
        var out: [String] = []
        for _ in 0..<Int(seconds * 60) { a.advance(1 / 60); if out.last != a.frame.clip { out.append(a.frame.clip) } }
        return out
    }

    func testWalkGoesThroughTurnAndBack() {
        let a = AnimationController(character: kai())
        a.play(.walk, facing: .right)
        XCTAssertEqual(clips(a, 1), ["turn", "walk"])
        a.play(.idle)
        XCTAssertEqual(clips(a, 1), ["turn", "idle"])
    }

    func testSleepAndWakeUpPassThroughSitting() {
        let a = AnimationController(character: kai())
        a.play(.sleep)
        XCTAssertEqual(clips(a, 3), ["sit_down", "lie_down", "sleep"])
        a.play(.idle)
        XCTAssertEqual(clips(a, 3), ["lie_down", "sit_down", "idle"])
    }

    func testReversedTransitionPlaysBackwards() {
        let a = AnimationController(character: kai())
        a.play(.sit); _ = clips(a, 2); a.play(.idle)
        XCTAssertEqual(a.frame, Frame(clip: "sit_down", index: 8, mirrored: false))
        a.advance(0.2)
        XCTAssertLessThan(a.frame.index, 8)
    }

    func testInterruptedTransitionFinishesBeforeTheNextOne() {
        let a = AnimationController(character: kai())
        a.play(.sit); a.advance(0.1)
        a.play(.dance)
        XCTAssertEqual(clips(a, 3), ["sit_down", "dance"])
    }

    func testTurningAroundFlipsOnlyInTheFrontView() {
        let a = AnimationController(character: kai())
        a.play(.walk, facing: .right); _ = clips(a, 1)
        a.play(.walk, facing: .left)
        var flips: [(String, Int)] = [], last = a.frame.mirrored
        for _ in 0..<120 { a.advance(1 / 60); if a.frame.mirrored != last { flips.append((a.frame.clip, a.frame.index)); last = a.frame.mirrored } }
        XCTAssertEqual(flips.count, 1)
        XCTAssertEqual(flips.first?.0, "turn"); XCTAssertEqual(flips.first?.1, 0)
        XCTAssertEqual(a.frame.clip, "walk"); XCTAssertTrue(a.frame.mirrored)
    }

    func testDraggingInterruptsAtOnce() {
        let a = AnimationController(character: kai())
        a.play(.sleep); a.advance(0.1); a.play(.dragged)
        XCTAssertEqual(a.frame.clip, "dragged")
    }

    func testJumpLeavesTheGroundAndReturns() {
        let a = AnimationController(character: kai()); a.play(.jump)
        var top = 0.0, done: AnimationState?
        for _ in 0..<90 { done = a.advance(1 / 60) ?? done; top = max(top, a.hop) }
        XCTAssertGreaterThan(top, 30); XCTAssertEqual(a.hop, 0); XCTAssertEqual(done, .jump); XCTAssertEqual(a.state, .idle)
    }

    func testMissingClipFallsBackToIdle() {
        let a = AnimationController(character: kai()); a.play(.sing)
        XCTAssertEqual(a.state, .idle)
    }

    func testGazeGrid() {
        XCTAssertEqual(LookGrid.index(x: 0, y: 0), 13)
        XCTAssertEqual(LookGrid.index(x: -1, y: -1), 0)
        XCTAssertEqual(LookGrid.index(x: 1, y: 1), 26)
    }

    func testFramesStayInsideEveryClip() {
        for start in AnimationState.allCases { for next in AnimationState.allCases {
            let a = AnimationController(character: kai()); a.play(start); _ = clips(a, 0.4); a.play(next, facing: .left)
            for _ in 0..<150 { a.advance(1 / 60); let f = a.frame; XCTAssertTrue((0..<testClips[f.clip]!.frames).contains(f.index), "\(start) \(next) \(f)") }
        } }
    }
}
