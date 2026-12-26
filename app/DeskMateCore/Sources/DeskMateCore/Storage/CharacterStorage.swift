import Foundation

/// The local library of photo characters: one folder each, with character.json and the sprite sheets.
public struct CharacterStorage: Sendable {
    public let root: URL
    public init(root: URL) { self.root = root }

    public func folder(for id: String) -> URL { root.appendingPathComponent(id, isDirectory: true) }

    public func save(_ draft: CharacterDraft, name: String) throws -> DeskCharacter {
        let id = UUID().uuidString.lowercased()
        let c = DeskCharacter(id: id, name: Self.clean(name), tagline: "Made from your photo", kind: .custom, accentHex: String(draft.appearance.top.hex.dropFirst()),
                              personality: BuiltInCast.customPersonality, locomotion: BuiltInCast.human, clips: draft.clips, sheetExtension: draft.sheetExtension,
                              appearance: draft.appearance, createdAt: Date())
        do {
            try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
            try write(c, in: draft.folder)
            try FileManager.default.moveItem(at: draft.folder, to: folder(for: id))
        } catch { throw GenerationError.cannotWrite(error.localizedDescription) }
        return c
    }

    /// Damaged entries are skipped, never deleted.
    public func load() -> [DeskCharacter] {
        let dirs = (try? FileManager.default.contentsOfDirectory(at: root, includingPropertiesForKeys: nil)) ?? []
        return dirs.compactMap { d -> DeskCharacter? in
            guard let data = try? Data(contentsOf: d.appendingPathComponent("character.json")), let c = try? Self.decoder.decode(DeskCharacter.self, from: data),
                  c.id == d.lastPathComponent, c.clips["idle"] != nil,
                  c.clips.keys.allSatisfy({ FileManager.default.fileExists(atPath: d.appendingPathComponent("\($0).\(c.sheetExtension)").path) }) else { return nil }
            return c
        }.sorted { ($0.createdAt ?? .distantPast) < ($1.createdAt ?? .distantPast) }
    }

    public func rename(_ c: DeskCharacter, to name: String) throws -> DeskCharacter {
        var c = c; c.name = Self.clean(name); try write(c, in: folder(for: c.id)); return c
    }

    public func delete(_ c: DeskCharacter) throws {
        guard c.kind == .custom, UUID(uuidString: c.id) != nil else { return }      // never outside the library
        try FileManager.default.removeItem(at: folder(for: c.id))
    }

    private func write(_ c: DeskCharacter, in folder: URL) throws {
        try Self.encoder.encode(c).write(to: folder.appendingPathComponent("character.json"), options: .atomic)
    }
    static func clean(_ s: String) -> String {
        let t = s.trimmingCharacters(in: .whitespacesAndNewlines); return t.isEmpty ? "My character" : String(t.prefix(40))
    }
    static let encoder: JSONEncoder = { let e = JSONEncoder(); e.outputFormatting = [.prettyPrinted, .sortedKeys]; e.dateEncodingStrategy = .iso8601; return e }()
    static let decoder: JSONDecoder = { let d = JSONDecoder(); d.dateDecodingStrategy = .iso8601; return d }()
}

public struct SettingsStorage: Sendable {
    let file: URL
    public init(file: URL) { self.file = file }
    public func load() -> AppSettings { (try? Data(contentsOf: file)).flatMap { try? JSONDecoder().decode(AppSettings.self, from: $0) } ?? AppSettings() }
    public func save(_ s: AppSettings) throws {
        try FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
        try CharacterStorage.encoder.encode(s).write(to: file, options: .atomic)
    }
}
