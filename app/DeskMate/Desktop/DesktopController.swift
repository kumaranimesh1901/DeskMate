import AppKit
import SpriteKit
import DeskMateCore

/// Runs the character: feeds input to the Companion once per frame and shows the result.
@MainActor
final class DesktopController {
    private let model: AppModel
    private let view = CharacterView(frame: NSRect(x: 0, y: 0, width: 200, height: 200))
    private let window: FloatingCharacterWindow
    private let scene = CharacterScene(size: CGSize(width: 200, height: 200))
    private let screens = ScreenManager()
    private let sounds = SoundPlayer()
    private var companion: Companion?
    private var lastTick: TimeInterval?
    private var pausedTimer: Timer?
    private var watchers: [NSObjectProtocol] = []

    init(model: AppModel) {
        self.model = model
        window = FloatingCharacterWindow(content: view)
        view.allowsTransparency = true
        view.ignoresSiblingOrder = true
        view.preferredFramesPerSecond = 30
        scene.onUpdate = { [weak self] t in self?.tick(t) }
        view.onPoke = { [weak self] in self?.companion?.poke() }
        view.onGrab = { [weak self] p in self?.companion?.grab(at: p) }
        view.onDrag = { [weak self] p in self?.companion?.drag(to: p) }
        view.onRelease = { [weak self] in guard let self else { return }; self.companion?.release(world: self.screens.world) }
        view.menuItems = { [weak model] in model.map { CharacterMenu.items($0) } ?? [] }
    }

    func start() {
        screens.update(now: 0, windowsNeeded: false, usingWindow: false)
        load()
        let center = NotificationCenter.default, workspace = NSWorkspace.shared.notificationCenter
        watchers.append(center.addObserver(forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main) { [weak self] _ in
            MainActor.assumeIsolated { self?.screens.invalidate() }
        })
        // No drawing while nobody can see it.
        for (name, asleep) in [(NSWorkspace.screensDidSleepNotification, true), (NSWorkspace.screensDidWakeNotification, false),
                               (NSWorkspace.sessionDidResignActiveNotification, true), (NSWorkspace.sessionDidBecomeActiveNotification, false)] {
            watchers.append(workspace.addObserver(forName: name, object: nil, queue: .main) { [weak self] _ in
                MainActor.assumeIsolated { self?.isScreenAsleep = asleep; self?.applyRunning() }
            })
        }
        view.presentScene(scene)
        applyRunning()
    }
    private var isScreenAsleep = false

    // MARK: Model changes

    func perform(_ a: Activity) { companion?.perform(a, world: screens.world) }
    func setFollowsCursor(_ on: Bool) { companion?.setFollowsCursor(on) }

    func settingsChanged(from old: AppSettings) {
        let s = model.settings
        companion?.settings = s
        if s.activeCharacterID != old.activeCharacterID { load() }
        if s.characterSize != old.characterSize { layout() }
        if s.characterOpacity != old.characterOpacity { window.alphaValue = s.characterOpacity }
        if s.alwaysOnTop != old.alwaysOnTop { window.setAlwaysOnTop(s.alwaysOnTop) }
        if s.hidden != old.hidden || s.paused != old.paused { applyRunning() }
    }

    private func load() {
        guard let c = model.active else { return }
        scene.sheets = SpriteSheetCache(folder: model.folder(of: c), character: c)
        let seed = UInt64.random(in: 1 ... .max)
        if let companion { companion.setCharacter(c, seed: seed) } else {
            // The first time, drop in from above the middle of the main screen.
            let v = NSScreen.main?.visibleFrame ?? .zero
            companion = Companion(character: c, settings: model.settings, position: CGPoint(x: v.midX, y: v.minY + 90), seed: seed)
        }
        layout()
        window.alphaValue = model.settings.characterOpacity
        window.setAlwaysOnTop(model.settings.alwaysOnTop)
    }

    private func layout() {
        guard let c = model.active else { return }
        scene.configure(character: c, size: model.settings.characterSize)
        window.setContentSize(scene.size)
        view.frame = NSRect(origin: .zero, size: scene.size)
    }

    private func applyRunning() {
        let s = model.settings
        if s.hidden { window.orderOut(nil) } else { window.orderFrontRegardless() }
        view.isPaused = s.hidden || s.paused || isScreenAsleep
        // While paused there are no frames, but clicks beside the body must still reach what is behind it.
        pausedTimer?.invalidate(); pausedTimer = nil
        if s.paused, !s.hidden {
            pausedTimer = .scheduledTimer(withTimeInterval: 0.1, repeats: true) { [weak self] _ in MainActor.assumeIsolated { self?.updateClickThrough() } }
        }
        lastTick = nil
    }

    /// Clicks beside the body go to whatever is behind it.
    private func updateClickThrough() {
        let cursor = NSEvent.mouseLocation, origin = window.frame.origin
        let touches = view.isDragging || scene.isBody(at: CGPoint(x: cursor.x - origin.x, y: cursor.y - origin.y))
        if window.ignoresMouseEvents == touches { window.ignoresMouseEvents = !touches }
    }

    // MARK: The frame loop

    private func tick(_ time: TimeInterval) {
        guard let companion else { return }
        let dt = min(time - (lastTick ?? time), 0.1)
        lastTick = time
        let cursor = NSEvent.mouseLocation, s = model.settings
        var onWindow = companion.movement.isAirborne || companion.currentActivity == .perch
        if case .window = companion.movement.support { onWindow = true }
        screens.update(now: time, windowsNeeded: s.sitOnWindows, usingWindow: onWindow)
        companion.cursorMoved(to: cursor, dt: dt)
        let out = companion.tick(dt, world: screens.world)

        let origin = CGPoint(x: out.position.x - scene.feet.x, y: out.position.y - scene.feet.y)
        if hypot(window.frame.origin.x - origin.x, window.frame.origin.y - origin.y) > 0.24 { window.setFrameOrigin(origin) }
        let visible = NSScreen.screens.first { $0.frame.contains(out.position) }?.visibleFrame
        scene.show(out, origin: origin, screen: visible, asleep: companion.isAsleep)

        updateClickThrough()

        // Sprites change 6 to 22 times a second, so only real movement needs 60.
        let rate = companion.needsSmoothMotion ? 60 : companion.isAsleep ? 10 : 24
        if view.preferredFramesPerSecond != rate { view.preferredFramesPerSecond = rate }
        for x in companion.takeSounds() where s.soundEnabled { sounds.play(x) }
    }
}
