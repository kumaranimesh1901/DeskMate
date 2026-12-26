import AppKit
import SwiftUI
import DeskMateCore

@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate, NSMenuDelegate {
    private let model = AppModel()
    private var desktop: DesktopController?
    private var panel: NSWindow?
    private var statusItem: NSStatusItem?

    func applicationDidFinishLaunching(_ notification: Notification) {
        installMainMenu()
        installStatusItem()
        let desktop = DesktopController(model: model)
        self.desktop = desktop
        model.desktop = desktop
        model.openPanel = { [weak self] section in self?.showPanel(section) }
        desktop.start()
        if model.isFirstLaunch { showPanel(.characters) }
        model.lookForUpdatesDaily()
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        showPanel(nil)
        return false
    }

    func applicationWillTerminate(_ notification: Notification) { model.creation.reset(); model.saveNow() }

    // MARK: Control panel

    func showPanel(_ section: PanelSection?) {
        if let section { model.section = section }
        if panel == nil {
            let w = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 940, height: 640),
                             styleMask: [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView], backing: .buffered, defer: false)
            w.title = "DeskMate"
            w.isReleasedWhenClosed = false
            w.contentMinSize = NSSize(width: 820, height: 560)
            w.contentView = NSHostingView(rootView: DashboardView().environment(model))
            w.setFrameAutosaveName("DeskMatePanel")
            if w.frame.origin == .zero { w.center() }
            w.delegate = self
            panel = w
        }
        NSApp.setActivationPolicy(.regular)
        panel?.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
        model.isPanelOpen = true
    }

    func windowWillClose(_ notification: Notification) {
        model.isPanelOpen = false          // stops the previews
        model.saveNow()
        NSApp.setActivationPolicy(.accessory)
    }

    // MARK: Menus

    private func installStatusItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        item.button?.image = NSImage(systemSymbolName: "figure.wave", accessibilityDescription: "DeskMate")
        let menu = NSMenu()
        menu.delegate = self
        item.menu = menu
        statusItem = item
    }

    /// The menu bar menu is rebuilt each time it opens, so it always shows the current state.
    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()
        menu.addItem(ActionMenuItem("Open DeskMate", symbol: "macwindow") { [weak self] in self?.showPanel(nil) })
        if let v = model.newVersion {
            menu.addItem(ActionMenuItem("DeskMate \(v.version) Is Available…", symbol: "arrow.down.circle") { [weak self] in self?.showPanel(.settings) })
        }
        menu.addItem(.separator())
        for item in CharacterMenu.items(model) { menu.addItem(item) }
    }

    /// Without a main menu, copy and paste would not work in text fields.
    private func installMainMenu() {
        let main = NSMenu()
        let app = NSMenuItem(), edit = NSMenuItem(), window = NSMenuItem()
        app.submenu = NSMenu()
        app.submenu?.addItem(ActionMenuItem("Settings…", key: ",") { [weak self] in self?.showPanel(.settings) })
        app.submenu?.addItem(.separator())
        app.submenu?.addItem(withTitle: "Quit DeskMate", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        edit.submenu = NSMenu(title: "Edit")
        edit.submenu?.addItem(withTitle: "Cut", action: #selector(NSText.cut(_:)), keyEquivalent: "x")
        edit.submenu?.addItem(withTitle: "Copy", action: #selector(NSText.copy(_:)), keyEquivalent: "c")
        edit.submenu?.addItem(withTitle: "Paste", action: #selector(NSText.paste(_:)), keyEquivalent: "v")
        edit.submenu?.addItem(withTitle: "Select All", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
        window.submenu = NSMenu(title: "Window")
        window.submenu?.addItem(withTitle: "Close", action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w")
        window.submenu?.addItem(withTitle: "Minimize", action: #selector(NSWindow.performMiniaturize(_:)), keyEquivalent: "m")
        for i in [app, edit, window] { main.addItem(i) }
        NSApp.mainMenu = main
    }
}
