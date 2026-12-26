import Foundation

/// Folders that only the person's own account can open.
enum PrivateFolder {
    static func create(_ url: URL) throws {
        try FileManager.default.createDirectory(at: url, withIntermediateDirectories: true)
        try FileManager.default.setAttributes([.posixPermissions: 0o700], ofItemAtPath: url.path)
    }
}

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
            try PrivateFolder.create(root)
            try write(c, in: draft.folder)
            try FileManager.default.moveItem(at: draft.folder, to: folder(for: id))
        } catch { throw GenerationError.cannotWrite(error.localizedDescription) }
        return c
    }

    /// Damaged entries are skipped, never deleted.
    public func load() -> [DeskCharacter] {
        let dirs = (try? FileManager.default.contentsOfDirectory(at: root, includingPropertiesForKeys: nil)) ?? []
        return dirs.compactMap { d -> DeskCharacter? in
            let json = d.appendingPathComponent("character.json")
            guard Self.isPlainFile(json, upTo: 1 << 20), let data = try? Data(contentsOf: json), let c = try? Self.decoder.decode(DeskCharacter.self, from: data),
                  c.id == d.lastPathComponent, Self.isSafe(c),
                  c.clips.keys.allSatisfy({ Self.isPlainFile(d.appendingPathComponent("\($0).\(c.sheetExtension)"), upTo: 64 << 20) }) else { return nil }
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

    /// Removes every photo character, also ones that no longer load.
    public func deleteAll() throws {
        if FileManager.default.fileExists(atPath: root.path) { try FileManager.default.removeItem(at: root) }
    }

    /// The names in character.json become file names, and its numbers are used to read images. Nothing in it is trusted.
    static func isSafe(_ c: DeskCharacter) -> Bool {
        func word(_ s: String) -> Bool { (1...40).contains(s.utf8.count) && s.utf8.allSatisfy { (97...122).contains($0) || (48...57).contains($0) || $0 == 95 } }
        let p = c.personality
        return c.kind == .custom && UUID(uuidString: c.id) != nil && word(c.sheetExtension) && c.clips["idle"] != nil && c.name.count <= 40
            && c.clips.allSatisfy { word($0.key) && $0.value.isSane }
            && (20...1000).contains(c.height) && (1...2000).contains(c.locomotion.walk) && (1...2000).contains(c.locomotion.run)
            && [p.patience, p.talkativeness, p.pace].allSatisfy { (0.01...100).contains($0) } && p.likes.values.allSatisfy { (0...1000).contains($0) }
    }
    /// A link could lead out of the library.
    static func isPlainFile(_ url: URL, upTo limit: Int) -> Bool {
        guard let a = try? FileManager.default.attributesOfItem(atPath: url.path), a[.type] as? FileAttributeType == .typeRegular else { return false }
        return (a[.size] as? NSNumber)?.intValue ?? .max <= limit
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
        try PrivateFolder.create(file.deletingLastPathComponent())
        try CharacterStorage.encoder.encode(s).write(to: file, options: .atomic)
    }
}
