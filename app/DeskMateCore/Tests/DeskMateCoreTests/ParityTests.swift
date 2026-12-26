import Foundation
import XCTest
#if canImport(CoreGraphics)
import CoreGraphics      // CGPoint and CGRect members; on Linux they come with Foundation
#endif
@testable import DeskMateCore

/// The Windows app has its own copy of this engine in C#. Both are checked against the files in `shared/`:
/// the cast, and recordings of ten minutes in each character's life.
///
/// After changing a character or the engine on purpose, write the files again and run the Windows tests too:
///     DESKMATE_WRITE_SHARED=1 swift test --filter ParityTests
final class ParityTests: XCTestCase {
    private static let repo = URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
        .deletingLastPathComponent().deletingLastPathComponent()
    private static let shared = ProcessInfo.processInfo.environment["DESKMATE_SHARED"].map { URL(fileURLWithPath: $0) } ?? repo.appendingPathComponent("shared")
    private static let characters = ProcessInfo.processInfo.environment["DESKMATE_CHARACTERS"].map { URL(fileURLWithPath: $0) } ?? repo.appendingPathComponent("app/Resources/Characters")
    private var writes: Bool { ProcessInfo.processInfo.environment["DESKMATE_WRITE_SHARED"] == "1" }

    struct Cast: Codable, Equatable { var builtIn: [DeskCharacter]; var customPersonality: Personality; var customLocomotion: Locomotion }
    struct Sample: Codable, Equatable { var t: Double, x: Double, y: Double, clip: String, frame: Int, mirrored: Bool, state: AnimationState, bubble: String? }

    override func setUpWithError() throws {
        try XCTSkipUnless(FileManager.default.fileExists(atPath: Self.shared.path), "The shared folder is only in the full repository.")
    }

    func testCastMatchesTheSharedFile() throws {
        let cast = Cast(builtIn: BuiltInCast.all, customPersonality: BuiltInCast.customPersonality, customLocomotion: BuiltInCast.human)
        let file = Self.shared.appendingPathComponent("cast.json")
        if writes { try CharacterStorage.encoder.encode(cast).write(to: file) }
        XCTAssertEqual(try JSONDecoder().decode(Cast.self, from: Data(contentsOf: file)), cast)
    }

    func testTenMinutesOfEveryCharacterMatchTheRecording() throws {
        for c in BuiltInCast.all {
            let now = try live(c), file = Self.shared.appendingPathComponent("parity/\(c.id).json")
            if writes {
                let e = JSONEncoder(); e.outputFormatting = [.sortedKeys]
                let lines = try now.map { String(decoding: try e.encode($0), as: UTF8.self) }
                try Data(("[\n" + lines.joined(separator: ",\n") + "\n]\n").utf8).write(to: file)
            }
            let old = try JSONDecoder().decode([Sample].self, from: Data(contentsOf: file))
            XCTAssertEqual(now.count, old.count)
            for (a, b) in zip(now, old) where abs(a.x - b.x) > 0.01 || abs(a.y - b.y) > 0.01 || a.clip != b.clip || a.frame != b.frame || a.mirrored != b.mirrored || a.state != b.state || a.bubble != b.bubble {
                XCTFail("\(c.id) differs from the recording: \(a) instead of \(b)"); break
            }
        }
    }

    // MARK: The script. The Windows tests contain the same one.

    private func live(_ c: DeskCharacter) throws -> [Sample] {
        var c = c
        c.clips = try JSONDecoder().decode([String: ClipInfo].self, from: Data(contentsOf: Self.characters.appendingPathComponent("\(c.id)/clips.json")))
        var s = AppSettings(); s.idleDuration = 4
        let k = Companion(character: c, settings: s, position: CGPoint(x: 700, y: 160), seed: 42)
        k.hour = { 14 }
        var out: [Sample] = []
        for i in 0..<36_000 {
            let t = Double(i) / 60, w = Self.desktop(t)
            k.cursorMoved(to: CGPoint(x: 760 + 500 * sin(t / 7), y: 300 + 200 * sin(t / 3)), dt: 1 / 60)
            switch i {
            case 6_000: k.perform(.dance, world: w)
            case 7_800: k.perform(.perch, world: w)
            case 12_000: k.poke()
            case 13_000: k.grab(at: k.movement.position)
            case 13_001...13_030: k.drag(to: CGPoint(x: 600 + Double(i - 13_000) * 5, y: 500))
            case 13_031: k.release(world: w)
            case 18_000: k.setFollowsCursor(true)
            case 20_400: k.setFollowsCursor(false)
            case 24_000: k.perform(.sleep, world: w)
            case 27_000: k.perform(.jump, world: w)
            default: break
            }
            let o = k.tick(1 / 60, world: w)
            if i % 30 == 0 { out.append(Sample(t: t, x: r(o.position.x), y: r(o.position.y), clip: o.frame.clip, frame: o.frame.index, mirrored: o.frame.mirrored, state: o.state, bubble: o.bubble)) }
        }
        return out
    }
    private func r(_ v: CGFloat) -> Double { (Double(v) * 1000).rounded() / 1000 }

    /// Two screens with different floors, and windows that open, move, overlap and close.
    private static func desktop(_ t: Double) -> DesktopWorld {
        let screens = [Screen(id: 1, frame: CGRect(x: 0, y: 0, width: 1512, height: 982), visible: CGRect(x: 0, y: 70, width: 1512, height: 874)),
                       Screen(id: 2, frame: CGRect(x: 1512, y: 0, width: 1920, height: 1080), visible: CGRect(x: 1512, y: 0, width: 1920, height: 1050))]
        var windows: [WindowInfo] = []
        let m = t.truncatingRemainder(dividingBy: 120)
        if m >= 60, m < 80 { windows.append(WindowInfo(id: 6, frame: CGRect(x: 420, y: 260, width: 240, height: 400))) }
        if m >= 20, m < 95 { windows.append(WindowInfo(id: 5, frame: CGRect(x: 300 + min(max(m - 50, 0), 5) * 20, y: 200, width: 700, height: 360))) }
        windows.append(WindowInfo(id: 7, frame: CGRect(x: 1900, y: 100, width: 800, height: 500)))
        return DesktopWorld(screens: screens, ledges: DesktopWorld.ledges(windows: windows, screens: screens))
    }
}
