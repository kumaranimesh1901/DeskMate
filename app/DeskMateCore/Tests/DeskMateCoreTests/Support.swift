import Foundation
import XCTest
#if canImport(CoreGraphics)
import CoreGraphics      // CGPoint and CGRect members; on Linux they come with Foundation
#endif
@testable import DeskMateCore

func clip(_ n: String, _ frames: Int, _ fps: Double, _ loop: Bool) -> ClipInfo {
    ClipInfo(name: n, fps: fps, loop: loop, width: 200, height: 260, columns: 8, frames: frames, anchorX: 100, anchorY: 10)
}

/// Same timing as the rendered human clips.
let testClips: [String: ClipInfo] = Dictionary(uniqueKeysWithValues: [
    clip("idle", 30, 12, true), clip("look", 27, 0, false), clip("turn", 5, 20, false), clip("walk", 16, 20, true), clip("run", 12, 22, true),
    clip("sit_down", 9, 16, false), clip("sit", 20, 10, true), clip("perch", 20, 12, true), clip("lie_down", 9, 14, false), clip("sleep", 16, 6, true),
    clip("dance", 32, 16, true), clip("work", 16, 12, true), clip("eat", 20, 10, true), clip("jump", 13, 18, false), clip("wave", 20, 15, false),
    clip("interact", 14, 14, false), clip("dragged", 14, 14, true), clip("fall", 8, 14, true), clip("land", 24, 13, false), clip("annoyed", 18, 12, true),
].map { ($0.name, $0) })

func kai() -> DeskCharacter { var c = BuiltInCast.kai; c.clips = testClips; return c }

let main = Screen(id: 1, frame: CGRect(x: 0, y: 0, width: 1512, height: 982), visible: CGRect(x: 0, y: 70, width: 1512, height: 874))
let world = DesktopWorld(screens: [main])

func companion(_ c: DeskCharacter = kai(), seed: UInt64 = 7, at p: CGPoint = CGPoint(x: 700, y: 70), _ edit: (inout AppSettings) -> Void = { _ in }) -> Companion {
    var s = AppSettings(); edit(&s)
    let k = Companion(character: c, settings: s, position: p, seed: seed); k.hour = { 14 }; return k
}

extension Companion {
    @discardableResult
    func run(_ seconds: Double, _ w: DesktopWorld = world, fps: Double = 60, each: (Output) -> Void = { _ in }) -> Output {
        var o = tick(0, world: w)
        for _ in 0..<Int(seconds * fps) { o = tick(1 / fps, world: w); each(o) }
        return o
    }
}
