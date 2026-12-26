import XCTest
#if canImport(CoreGraphics)
import CoreGraphics      // CGPoint and CGRect members; on Linux they come with Foundation
#endif
@testable import DeskMateCore

final class MovementTests: XCTestCase {
    private func grounded(_ x: Double, _ w: DesktopWorld = world) -> MovementEngine {
        let m = MovementEngine(position: CGPoint(x: x, y: 80)); for _ in 0..<30 { _ = m.update(1 / 60, world: w) }; XCTAssertEqual(m.support, .floor); return m
    }

    func testWalkArrivesAndStaysOnScreen() {
        let m = grounded(700); m.walk(to: 5000, speed: 200)
        var arrived = false
        for _ in 0..<1200 where !arrived { arrived = m.update(1 / 60, world: world).contains(.arrived) }
        XCTAssertTrue(arrived); XCTAssertEqual(Double(m.position.x), 1512 - m.margin, accuracy: 0.01)
    }

    func testWalkAcceleratesSmoothly() {
        let m = grounded(100); m.walk(to: 900, speed: 100)
        var last = 0.0
        for _ in 0..<60 { _ = m.update(1 / 60, world: world); XCTAssertLessThan(abs(m.speed - last), 8); last = m.speed }
        XCTAssertEqual(last, 100, accuracy: 0.5)
    }

    func testLeapLandsExactlyWhateverTheFrameRate() {
        let l = Ledge(windowID: 9, minX: 400, maxX: 900, y: 500, windowMinX: 400), w = DesktopWorld(screens: [main], ledges: [l])
        for fps in [15.0, 30, 60, 120] {
            let m = grounded(300, w); m.leap(to: CGPoint(x: 600, y: 500))
            var events: [MovementEngine.Event] = []
            for _ in 0..<Int(fps * 3) { events += m.update(1 / fps, world: w) }
            XCTAssertEqual(events, [.landed(hard: false)]); XCTAssertEqual(m.support, .window(9))
            XCTAssertEqual(Double(m.position.x), 600, accuracy: 25); XCTAssertEqual(Double(m.position.y), 500, accuracy: 0.01)
        }
    }

    func testRidesAMovingWindowAndFallsWhenItCloses() {
        func w(_ dx: Double, _ y: Double) -> DesktopWorld { DesktopWorld(screens: [main], ledges: [Ledge(windowID: 9, minX: 400 + dx, maxX: 900 + dx, y: y, windowMinX: 400 + dx)]) }
        let m = grounded(300, w(0, 500)); m.leap(to: CGPoint(x: 600, y: 500)); for _ in 0..<120 { _ = m.update(1 / 60, world: w(0, 500)) }
        let x = Double(m.position.x)
        _ = m.update(1 / 60, world: w(80, 540))
        XCTAssertEqual(Double(m.position.x), x + 80, accuracy: 0.01); XCTAssertEqual(Double(m.position.y), 540, accuracy: 0.01)
        XCTAssertEqual(m.update(1 / 60, world: world), [.lostSupport])
        var landed: MovementEngine.Event?
        for _ in 0..<120 { landed = m.update(1 / 60, world: world).first ?? landed }
        XCTAssertEqual(landed, .landed(hard: true)); XCTAssertEqual(Double(m.position.y), 70, accuracy: 0.01)
    }

    func testResolutionChangeBringsTheCharacterBack() {
        let m = grounded(1450)
        let small = DesktopWorld(screens: [Screen(id: 1, frame: CGRect(x: 0, y: 0, width: 1024, height: 768), visible: CGRect(x: 0, y: 60, width: 1024, height: 680))])
        for _ in 0..<60 { _ = m.update(1 / 60, world: small) }
        XCTAssertEqual(Double(m.position.x), 1024 - m.margin, accuracy: 0.01); XCTAssertEqual(Double(m.position.y), 60, accuracy: 0.01)
    }

    func testWalksAcrossMonitorsWithLevelFloors() {
        let right = Screen(id: 2, frame: CGRect(x: 1512, y: 0, width: 1920, height: 1080), visible: CGRect(x: 1512, y: 70, width: 1920, height: 980))
        let w = DesktopWorld(screens: [main, right]), m = grounded(1400, w); m.walk(to: 2000, speed: 300)
        for _ in 0..<240 { _ = m.update(1 / 60, world: w) }
        XCTAssertEqual(Double(m.position.x), 2000, accuracy: 0.01)
    }

    func testStopsAtTheEdgeOfAMonitorWithADifferentFloor() {
        let right = Screen(id: 2, frame: CGRect(x: 1512, y: 0, width: 1920, height: 1080), visible: CGRect(x: 1512, y: 0, width: 1920, height: 1050))
        let w = DesktopWorld(screens: [main, right]), m = grounded(1400, w); m.walk(to: 2000, speed: 300)
        for _ in 0..<240 { _ = m.update(1 / 60, world: w) }
        XCTAssertEqual(Double(m.position.x), 1512 - m.margin, accuracy: 0.01)
    }

    func testDisconnectingAMonitorReturnsToTheRemainingOne() {
        let right = Screen(id: 2, frame: CGRect(x: 1512, y: 0, width: 1920, height: 1080), visible: CGRect(x: 1512, y: 70, width: 1920, height: 980))
        let m = grounded(2500, DesktopWorld(screens: [main, right]))
        for _ in 0..<60 { _ = m.update(1 / 60, world: world) }
        XCTAssertEqual(Double(m.position.x), 1512 - m.margin, accuracy: 0.01)
    }

    func testThrowsStayOnScreen() {
        let m = grounded(200); m.grab(); m.drag(to: CGPoint(x: 150, y: 600)); m.release(velocity: Velocity(dx: -9000, dy: 9000))
        for _ in 0..<300 { _ = m.update(1 / 60, world: world); XCTAssertGreaterThanOrEqual(Double(m.position.x), m.margin - 0.01) }
        XCTAssertEqual(m.support, .floor)
    }

    // MARK: Ledges

    func testLedgesAreCutByWindowsInFront() {
        let back = WindowInfo(id: 1, frame: CGRect(x: 100, y: 200, width: 1000, height: 400)), front = WindowInfo(id: 2, frame: CGRect(x: 400, y: 300, width: 300, height: 380))
        let l = DesktopWorld.ledges(windows: [front, back], screens: [main])
        XCTAssertEqual(l.filter { $0.windowID == 1 }.map { [$0.minX, $0.maxX] }, [[100, 400], [700, 1100]])
        XCTAssertEqual(l.filter { $0.windowID == 2 }.map(\.y), [680])
    }

    func testNoLedgeOnMaximisedOrTinyWindows() {
        let w = [WindowInfo(id: 1, frame: CGRect(x: 0, y: 70, width: 1512, height: 874)), WindowInfo(id: 2, frame: CGRect(x: 10, y: 200, width: 90, height: 100))]
        XCTAssertEqual(DesktopWorld.ledges(windows: w, screens: [main]), [])
    }
}
