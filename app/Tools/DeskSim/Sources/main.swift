import Foundation
#if canImport(CoreGraphics)
import CoreGraphics      // CGPoint and CGRect members; on Linux they come with Foundation
#endif
import DeskMateCore

// Runs the real companion logic on a made-up desktop, without a screen.
//   swift run DeskSim soak            six simulated hours per character, checks that nothing goes wrong
//   swift run DeskSim story > run.jsonl   a scripted minute, one line per frame, for film.py

let root = URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()

func cast() -> [DeskCharacter] {
    BuiltInCast.all.map { c in
        var c = c
        let file = root.appendingPathComponent("Resources/Characters/\(c.id)/clips.json")
        guard let d = try? Data(contentsOf: file), let clips = try? JSONDecoder().decode([String: ClipInfo].self, from: d) else { fatalError("Cannot read \(file.path)") }
        c.clips = clips
        return c
    }
}

func soak() -> Bool {
    let screens = [Screen(id: 1, frame: CGRect(x: 0, y: 0, width: 1512, height: 982), visible: CGRect(x: 0, y: 70, width: 1512, height: 875)),
                   Screen(id: 2, frame: CGRect(x: 1512, y: -200, width: 1920, height: 1080), visible: CGRect(x: 1512, y: -200, width: 1920, height: 1055))]
    var ok = true
    for (n, c) in cast().enumerated() {
        var rng = SeededGenerator(seed: UInt64(n) + 7)
        var windows = [WindowInfo(id: 1, frame: CGRect(x: 200, y: 300, width: 600, height: 400)), WindowInfo(id: 2, frame: CGRect(x: 1800, y: 100, width: 700, height: 500))]
        var world = DesktopWorld(screens: screens, ledges: DesktopWorld.ledges(windows: windows, screens: screens))
        let k = Companion(character: c, settings: AppSettings(), position: CGPoint(x: 700, y: 160), seed: UInt64(n) + 1)
        var seconds: [String: Double] = [:], problems = Set<String>(), bubbles = 0, last: String?, biggestStep = 0.0, was: CGPoint?
        let dt = 1.0 / 30
        for i in 0..<(6 * 3600 * 30) {
            // Now and then a window moves, closes or opens, and the user pokes or throws the character.
            if i % 1800 == 0 {
                if windows.count > 1, Bool.random(using: &rng) { windows.removeLast() } else {
                    windows = [1, 2].map { WindowInfo(id: $0, frame: CGRect(x: .random(in: 0...2600, using: &rng), y: .random(in: 0...500, using: &rng), width: .random(in: 200...900, using: &rng), height: 300)) }
                }
                world.ledges = DesktopWorld.ledges(windows: windows, screens: screens)
            }
            if i % 9000 == 4000 { k.poke() }
            if i % 9000 == 6000 { k.grab(at: k.movement.position) }
            if i % 9000 > 6000, i % 9000 < 6030 { k.drag(to: CGPoint(x: k.movement.position.x + 12, y: k.movement.position.y + 9)) }
            if i % 9000 == 6030 { k.release(world: world) }
            let o = k.tick(dt, world: world)
            seconds[o.state.rawValue, default: 0] += dt
            if let b = o.bubble, b != last { bubbles += 1 }; last = o.bubble
            guard let info = c.clips[o.frame.clip] else { problems.insert("no clip \(o.frame.clip)"); continue }
            if o.frame.index < 0 || o.frame.index >= info.frames { problems.insert("frame \(o.frame.index) of \(o.frame.clip)") }
            if o.isGrounded, world.screen(at: Double(o.position.x), Double(o.position.y)) == nil { problems.insert("off screen") }
            if !o.position.x.isFinite || !o.position.y.isFinite { problems.insert("not a number") }
            if let w = was, o.isGrounded, i % 1800 != 0 {      // a window that jumps takes the character along
                biggestStep = max(biggestStep, Double(abs(w.x - o.position.x))) }
            was = o.position; _ = k.takeSounds()
        }
        let total = seconds.values.reduce(0, +)
        let mix = seconds.sorted { $0.value > $1.value }.map { "\($0.key) \(String(format: "%.1f", $0.value / total * 100))%" }.joined(separator: ", ")
        print("\(c.name): \(problems.isEmpty ? "ok" : problems.sorted().joined(separator: "; ")); \(bubbles) bubbles; largest ground step \(String(format: "%.1f", biggestStep)) pt\n   \(mix)")
        ok = ok && problems.isEmpty
    }
    return ok
}

/// A minute that shows walking, sitting on a window, falling when it closes, the cursor, dragging and other characters.
func story() {
    let screens = [Screen(id: 1, frame: CGRect(x: 0, y: 0, width: 1280, height: 800), visible: CGRect(x: 0, y: 64, width: 1280, height: 712))]
    let all = cast(), who = Dictionary(uniqueKeysWithValues: all.map { ($0.id, $0) })
    var windows = [WindowInfo(id: 1, frame: CGRect(x: 640, y: 250, width: 460, height: 300))]
    var settings = AppSettings()
    settings.randomActivities = false; settings.cursorInteraction = false
    let k = Companion(character: who["mika"]!, settings: settings, position: CGPoint(x: 420, y: 330), seed: 5)
    var cursor = CGPoint(x: 1000, y: 700), goal = cursor, dragging = false
    var at: [(Double, () -> Void)] = []
    var world: DesktopWorld { DesktopWorld(screens: screens, ledges: DesktopWorld.ledges(windows: windows, screens: screens)) }
    at.append((5, { k.perform(.perch, world: world) }))
    at.append((13, { goal = CGPoint(x: 661, y: 531) }))                    // to the close button
    at.append((14.6, { windows = [] }))
    at.append((23, { goal = CGPoint(x: 250, y: 260); k.setFollowsCursor(true) }))
    at.append((29, { goal = CGPoint(x: 420, y: 330) }))
    at.append((32, { k.setFollowsCursor(false); k.setCharacter(who["kai"]!, seed: 3) }))
    at.append((34, { k.perform(.dance, world: world) }))
    at.append((40, { goal = CGPoint(x: k.movement.position.x, y: k.movement.position.y + 70) }))
    at.append((41, { k.grab(at: cursor); dragging = true; goal = CGPoint(x: 760, y: 420) }))
    at.append((43.5, { k.release(world: world); dragging = false }))
    at.append((51, { goal = CGPoint(x: 1100, y: 600); k.setCharacter(who["luna"]!, seed: 4); k.perform(.sleep, world: world) }))
    at.append((58, { k.setCharacter(who["bolt"]!, seed: 5); k.perform(.run, world: world) }))
    at.append((62, { k.perform(.play, world: world) }))
    at.append((67, { k.setCharacter(who["nyx"]!, seed: 6); k.perform(.float, world: world) }))
    at.append((73, { k.setCharacter(who["ren"]!, seed: 7); k.perform(.work, world: world) }))
    let dt = 1.0 / 30
    for i in 0..<(80 * 30) {
        let t = Double(i) * dt
        while let e = at.first, t >= e.0 { at.removeFirst(); e.1() }
        cursor.x += (goal.x - cursor.x) * 0.09; cursor.y += (goal.y - cursor.y) * 0.09
        k.cursorMoved(to: cursor, dt: dt)
        if dragging { k.drag(to: cursor) }
        let o = k.tick(dt, world: world)
        let line: [String: Any] = ["who": k.character.id, "clip": o.frame.clip, "frame": o.frame.index, "mirrored": o.frame.mirrored, "x": Double(o.position.x), "y": Double(o.position.y), "hop": o.hop,
                                   "bubble": o.bubble ?? "", "flush": o.flush, "grounded": o.isGrounded, "state": o.state.rawValue, "asleep": k.isAsleep, "height": k.character.height,
                                   "cursor": [Double(cursor.x), Double(cursor.y)], "window": windows.first.map { [$0.frame.minX, $0.frame.minY, $0.frame.width, $0.frame.height].map { Double($0) } } ?? []]
        print(String(data: try! JSONSerialization.data(withJSONObject: line, options: .sortedKeys), encoding: .utf8)!)
    }
}

switch CommandLine.arguments.dropFirst().first {
case "soak": exit(soak() ? 0 : 1)
case "story": story()
default: print("Use soak or story.")
}
