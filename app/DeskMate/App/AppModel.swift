import AppKit
import Observation
import DeskMateCore

enum PanelSection: String, CaseIterable, Identifiable {
    case characters, create, actions, behaviour, settings
    var id: String { rawValue }
    var title: String {
        switch self {
        case .characters: return "Characters"
        case .create: return "Create Your Own"
        case .actions: return "Actions"
        case .behaviour: return "Behaviour"
        case .settings: return "Settings"
        }
    }
    var symbol: String {
        switch self {
        case .characters: return "person.2.fill"
        case .create: return "wand.and.stars"
        case .actions: return "figure.dance"
        case .behaviour: return "slider.horizontal.3"
        case .settings: return "gearshape.fill"
        }
    }
}

/// Shared state between the control panel, the menus and the desktop.
@MainActor
@Observable
final class AppModel {
    private(set) var characters: [DeskCharacter] = []
    var settings: AppSettings { didSet { if settings != oldValue { settingsChanged(oldValue) } } }
    var section: PanelSection = .characters
    var isPanelOpen = false
    /// Shown as an alert in the panel.
    var message: String?
    private(set) var followsCursor = false
    let creation: CreationModel

    @ObservationIgnored weak var desktop: DesktopController?
    @ObservationIgnored var openPanel: (PanelSection?) -> Void = { _ in }
    @ObservationIgnored let isFirstLaunch: Bool
    @ObservationIgnored let secrets = KeychainStore()
    @ObservationIgnored private let library: CharacterStorage
    @ObservationIgnored private let settingsFile: SettingsStorage
    @ObservationIgnored private var pendingSave: Task<Void, Never>?

    init() {
        let support = AppPaths.support
        isFirstLaunch = !FileManager.default.fileExists(atPath: support.appendingPathComponent("settings.json").path)
        library = CharacterStorage(root: support.appendingPathComponent("Characters", isDirectory: true))
        settingsFile = SettingsStorage(file: support.appendingPathComponent("settings.json"))
        settings = settingsFile.load()
        creation = CreationModel()
        characters = Self.builtIns() + library.load()
        creation.model = self
        if active == nil, let first = characters.first { settings.activeCharacterID = first.id }
        // A hidden or paused character after a restart looks like a broken app.
        settings.hidden = false; settings.paused = false
        CharacterGenerationService.clearDrafts(in: AppPaths.drafts)
        if characters.isEmpty { message = "The character files are missing from the app. Download DeskMate again." }
    }

    private static func builtIns() -> [DeskCharacter] {
        BuiltInCast.all.compactMap { c in
            guard let data = try? Data(contentsOf: AppPaths.builtIn(c.id).appendingPathComponent("clips.json")),
                  let clips = try? JSONDecoder().decode([String: ClipInfo].self, from: data), clips["idle"] != nil else { return nil }
            var c = c; c.clips = clips; return c
        }
    }

    var active: DeskCharacter? { characters.first { $0.id == settings.activeCharacterID } }

    func folder(of c: DeskCharacter) -> URL { c.kind == .builtIn ? AppPaths.builtIn(c.id) : library.folder(for: c.id) }

    // MARK: Characters

    func select(_ c: DeskCharacter) {
        settings.activeCharacterID = c.id
        settings.hidden = false
    }

    func save(_ draft: CharacterDraft, name: String) throws {
        let c = try library.save(draft, name: name)
        characters.append(c)
        select(c)
    }

    func rename(_ c: DeskCharacter, to name: String) {
        do {
            let new = try library.rename(c, to: name)
            if let i = characters.firstIndex(where: { $0.id == c.id }) { characters[i] = new }
        } catch { message = "\(c.name) could not be renamed. \(error.localizedDescription)" }
    }

    func delete(_ c: DeskCharacter) {
        guard c.kind == .custom else { return }
        if c.id == settings.activeCharacterID, let first = characters.first(where: { $0.kind == .builtIn }) { settings.activeCharacterID = first.id }
        do {
            try library.delete(c)
            characters.removeAll { $0.id == c.id }
        } catch { message = "\(c.name) could not be deleted. \(error.localizedDescription)" }
    }

    /// Photo characters, settings and API keys. The built-in characters stay.
    func deleteEverything() {
        creation.reset()
        CharacterGenerationService.clearDrafts(in: AppPaths.drafts)
        settings = AppSettings()
        do {
            try library.deleteAll()
            characters.removeAll { $0.kind == .custom }
            try secrets.removeAll()
            message = "Your characters, settings and API keys were deleted from this Mac."
        } catch { message = "Not everything could be deleted. \(error.localizedDescription)" }
    }

    // MARK: Actions

    func perform(_ a: Activity) {
        settings.hidden = false; settings.paused = false
        followsCursor = false
        desktop?.perform(a)
    }

    func setFollowsCursor(_ on: Bool) {
        followsCursor = on
        if on { settings.hidden = false; settings.paused = false }
        desktop?.setFollowsCursor(on)
    }

    // MARK: Updates

    static let version = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? ""
    private(set) var newVersion: NewVersion?
    private(set) var updateStatus: String?
    private(set) var isLookingForUpdate = false

    /// Looks shortly after the start and then once a day, as long as the setting is on.
    func lookForUpdatesDaily() {
        Task { [weak self] in
            try? await Task.sleep(for: .seconds(30))
            while let self {
                if self.settings.checkForUpdates { await self.lookForUpdate(quietly: true) }
                try? await Task.sleep(for: .seconds(86_400))
            }
        }
    }

    func lookForUpdate(quietly: Bool = false) async {
        guard !isLookingForUpdate else { return }
        isLookingForUpdate = true; defer { isLookingForUpdate = false }
        do {
            newVersion = try await NewVersion.check(current: Self.version)
            updateStatus = newVersion == nil ? "This is the newest version." : nil
        } catch { if !quietly { updateStatus = "GitHub could not be reached. Try again later." } }
    }

    // MARK: Settings

    private func settingsChanged(_ old: AppSettings) {
        if old.activeCharacterID != settings.activeCharacterID { followsCursor = false }
        desktop?.settingsChanged(from: old)
        // Sliders change many times a second; write once they rest.
        pendingSave?.cancel()
        pendingSave = Task { [weak self] in
            try? await Task.sleep(for: .milliseconds(600))
            if !Task.isCancelled { self?.saveNow() }
        }
    }

    func saveNow() {
        pendingSave?.cancel()
        do { try settingsFile.save(settings) } catch { message = "Settings could not be saved. \(error.localizedDescription)" }
    }
}

enum AppPaths {
    static var support: URL {
        FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0].appendingPathComponent("DeskMate", isDirectory: true)
    }
    /// Characters that have not been saved yet.
    static var drafts: URL { FileManager.default.temporaryDirectory.appendingPathComponent("DeskMate", isDirectory: true) }
    static var resources: URL { Bundle.main.resourceURL ?? Bundle.main.bundleURL }
    static func builtIn(_ id: String) -> URL { resources.appendingPathComponent("Characters/\(id)", isDirectory: true) }
    static var wardrobe: URL { resources.appendingPathComponent("Wardrobe", isDirectory: true) }
}
