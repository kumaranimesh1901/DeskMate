import AppKit
import DeskMateCore

/// A menu item that runs a closure.
final class ActionMenuItem: NSMenuItem {
    private let run: () -> Void
    init(_ title: String, symbol: String? = nil, key: String = "", on: Bool = false, run: @escaping () -> Void) {
        self.run = run
        super.init(title: title, action: #selector(fire), keyEquivalent: key)
        target = self
        state = on ? .on : .off
        if let symbol { image = NSImage(systemSymbolName: symbol, accessibilityDescription: nil) }
    }
    @available(*, unavailable) required init(coder: NSCoder) { fatalError("not used") }
    @objc private func fire() { run() }
}

/// The menu shown by a right click on the character, also used in the menu bar.
@MainActor
enum CharacterMenu {
    static let actions: [(Activity, String, String)] = [
        (.sit, "Sit", "chair.lounge"), (.stroll, "Walk", "figure.walk"), (.dance, "Dance", "figure.dance"), (.sleep, "Sleep", "moon.zzz"),
        (.work, "Work", "laptopcomputer"), (.eat, "Eat", "fork.knife"), (.wave, "Wave", "hand.wave"), (.jump, "Jump", "figure.jumprope"),
    ]
    /// Extra actions some characters have.
    static let extras: [(Activity, String, String)] = [
        (.run, "Run", "figure.run"), (.perch, "Sit on a Window", "macwindow.on.rectangle"), (.game, "Play a Game", "gamecontroller"), (.read, "Read", "book"),
        (.sing, "Sing", "music.mic"), (.play, "Play Ball", "tennisball"), (.float, "Float", "wind"),
    ]

    static func items(_ model: AppModel) -> [NSMenuItem] {
        var out: [NSMenuItem] = []
        let who = NSMenuItem(title: "Change Character", action: nil, keyEquivalent: "")
        who.image = NSImage(systemSymbolName: "person.2", accessibilityDescription: nil)
        who.submenu = NSMenu()
        for c in model.characters {
            who.submenu?.addItem(ActionMenuItem(c.name, on: c.id == model.settings.activeCharacterID) { model.select(c) })
        }
        let what = NSMenuItem(title: "Change Action", action: nil, keyEquivalent: "")
        what.image = NSImage(systemSymbolName: "sparkles", accessibilityDescription: nil)
        what.submenu = NSMenu()
        for (a, title, symbol) in actions { what.submenu?.addItem(ActionMenuItem(title, symbol: symbol) { model.perform(a) }) }
        what.submenu?.addItem(.separator())
        for (a, title, symbol) in extras where model.active?.supports(a.state) ?? false { what.submenu?.addItem(ActionMenuItem(title, symbol: symbol) { model.perform(a) }) }
        out += [who, what, .separator()]
        for (a, title, symbol) in actions where [.dance, .sit, .sleep].contains(a) { out.append(ActionMenuItem(title, symbol: symbol) { model.perform(a) }) }
        out.append(ActionMenuItem("Follow Cursor", symbol: "cursorarrow.motionlines", on: model.followsCursor) { model.setFollowsCursor(!model.followsCursor) })
        out.append(.separator())
        out.append(ActionMenuItem("Create Character…", symbol: "wand.and.stars") { model.openPanel(.create) })
        out.append(ActionMenuItem("Settings…", symbol: "gearshape") { model.openPanel(.settings) })
        out.append(.separator())
        if model.settings.hidden {
            out.append(ActionMenuItem("Show Character", symbol: "eye") { model.settings.hidden = false })
        } else {
            out.append(ActionMenuItem("Hide Character", symbol: "eye.slash") { model.settings.hidden = true })
        }
        out.append(ActionMenuItem("Quit DeskMate", symbol: "power") { NSApp.terminate(nil) })
        return out
    }
}
