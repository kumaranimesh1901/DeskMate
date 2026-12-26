import Foundation

/// A generated character that has not been approved yet. Its files are in a temporary folder.
public struct CharacterDraft: Sendable, Equatable {
    public var appearance: Appearance
    public var clips: [String: ClipInfo]
    public var sheetExtension: String
    public var folder: URL
    public var hasPortrait: Bool
    public var warnings: [String]
}

/// Photo in, animated character out. Every step says honestly when it fell back to something simpler.
public struct CharacterGenerationService: Sendable {
    let assets: AnimationAssetService
    let claude: ClaudeAppearanceService?
    let portrait: PortraitService?
    /// Asks the person before a photo leaves the Mac. Gets the name of the server.
    let mayUpload: @Sendable (String) async -> Bool
    public init(assets: AnimationAssetService, claude: ClaudeAppearanceService?, portrait: PortraitService?, mayUpload: @escaping @Sendable (String) async -> Bool) {
        self.assets = assets; self.claude = claude; self.portrait = portrait; self.mayUpload = mayUpload
    }

    /// Reads the photo. If Claude is on but fails, the on-device reading is used and a note says why.
    public func read(jpeg: Data, onDevice: () throws -> PhotoReading) async throws -> PhotoReading {
        guard let claude else { return try onDevice() }
        guard await mayUpload(ClaudeAppearanceService.host) else {
            var r = try onDevice()
            r.notes.insert("The photo was not sent to Claude. It was read on this Mac.", at: 0)
            return r
        }
        do { return try await claude.read(jpeg: jpeg) } catch is CancellationError { throw CancellationError() } catch {
            var r = try onDevice()
            r.notes.insert("Claude could not read the photo, so this uses on-device analysis. \(error.localizedDescription)", at: 0)
            return r
        }
    }

    /// Removes drafts that were left behind, for example when the app was closed before saving.
    public static func clearDrafts(in workFolder: URL) {
        for f in (try? FileManager.default.contentsOfDirectory(at: workFolder, includingPropertiesForKeys: nil)) ?? [] where f.lastPathComponent.hasPrefix("draft-") {
            try? FileManager.default.removeItem(at: f)
        }
    }

    public func generate(_ a: Appearance, jpeg: Data?, workFolder: URL, progress: @escaping @Sendable (String, Double) -> Void) async throws -> CharacterDraft {
        let folder = workFolder.appendingPathComponent("draft-" + UUID().uuidString)
        do { try PrivateFolder.create(folder) } catch { throw GenerationError.cannotWrite(error.localizedDescription) }
        do {
            var warnings: [String] = [], painted = false
            if let portrait, jpeg != nil, let host = (try? ServiceAddress(portrait.baseURL))?.host, await !mayUpload(host) {
                warnings.append("No portrait was painted, because the photo was not sent.")
            } else if let portrait, let jpeg {
                progress("Painting the portrait", 0)
                do {
                    try await portrait.paint(jpeg: jpeg, appearance: a).write(to: folder.appendingPathComponent("portrait.png"))
                    painted = true
                } catch is CancellationError { throw CancellationError() } catch {
                    warnings.append("No portrait was painted. \(error.localizedDescription)")
                }
            }
            progress("Animating", 0)
            let r = try await assets.build(a, into: folder) { progress("Animating", $0) }
            return CharacterDraft(appearance: a, clips: r.clips, sheetExtension: r.ext, folder: folder, hasPortrait: painted, warnings: warnings)
        } catch {
            try? FileManager.default.removeItem(at: folder)
            throw error
        }
    }
}
