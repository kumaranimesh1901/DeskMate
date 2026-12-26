import AppKit
import Observation
import DeskMateCore

/// The steps of making a character from a photo.
@MainActor
@Observable
final class CreationModel {
    enum Stage: Equatable {
        case empty
        case reading
        case editing
        case generating(String, Double)
        case review(CharacterDraft)
    }
    private(set) var stage: Stage = .empty
    private(set) var photo: NSImage?
    private(set) var source: PhotoReading.Source = .onDevice
    private(set) var notes: [String] = []
    private(set) var error: String?
    var name = ""
    var look: Appearance = .placeholder { didSet { if look != oldValue { refreshPreview() } } }
    /// The idle animation in the current look, before the full build.
    private(set) var preview: SpriteSheet?

    @ObservationIgnored weak var model: AppModel?
    @ObservationIgnored private var prepared: PreparedPhoto?
    /// Servers the person has allowed to receive the current photo.
    @ObservationIgnored private var allowed: Set<String> = []
    @ObservationIgnored private var job: Task<Void, Never>?
    @ObservationIgnored private var previewJob: Task<Void, Never>?
    @ObservationIgnored private let assets = AnimationAssetService(source: BundledWardrobe(), writer: HEICSheetWriter())

    var usesClaude: Bool { model?.settings.useClaudeAnalysis ?? false }

    func choosePhoto() {
        let p = NSOpenPanel()
        p.allowedContentTypes = PreparedPhoto.types
        p.message = "Choose a photo of one person with a clearly visible face."
        if p.runModal() == .OK, let url = p.url { load(url) }
    }

    func load(_ url: URL) {
        reset()
        do {
            let p = try PreparedPhoto(url: url)
            prepared = p
            photo = NSImage(cgImage: p.image, size: .zero)
            read()
        } catch { self.error = error.localizedDescription }
    }

    /// Analyses the photo again, for example after switching Claude on.
    func read() {
        guard let photo = prepared else { return }
        discardDraft(); error = nil; stage = .reading
        let s = service()
        job = Task {
            do {
                let r = try await s.read(jpeg: photo.jpeg) { try photo.readOnDevice() }
                try Task.checkCancellation()
                notes = r.notes; source = r.source; look = r.appearance; stage = .editing; refreshPreview()
            } catch is CancellationError {} catch { self.error = error.localizedDescription; stage = .empty }
        }
    }

    func generate() {
        discardDraft(); error = nil; stage = .generating("Preparing", 0)
        let s = service(), look = look, jpeg = prepared?.jpeg
        job = Task {
            do {
                let d = try await s.generate(look, jpeg: jpeg, workFolder: AppPaths.drafts) { step, x in
                    Task { @MainActor [weak self] in if case .generating = self?.stage { self?.stage = .generating(step, x) } }
                }
                if Task.isCancelled { try? FileManager.default.removeItem(at: d.folder); return }
                stage = .review(d)
            } catch is CancellationError {} catch { self.error = error.localizedDescription; stage = .editing }
        }
    }

    func cancel() { job?.cancel(); stage = prepared == nil ? .empty : .editing }
    func edit() { discardDraft(); stage = .editing }

    func save() {
        guard case .review(let d) = stage, let model else { return }
        do {
            try model.save(d, name: name)
            stage = .empty                       // the files now belong to the library
            reset()
            model.section = .characters
        } catch { self.error = error.localizedDescription }
    }

    func reset() {
        job?.cancel(); previewJob?.cancel(); discardDraft()
        stage = .empty; photo = nil; prepared = nil; allowed = []; notes = []; error = nil; preview = nil; name = ""
    }

    private func discardDraft() { if case .review(let d) = stage { try? FileManager.default.removeItem(at: d.folder) } }

    private func service() -> CharacterGenerationService {
        let s = model?.settings ?? AppSettings(), keys = model?.secrets, net = URLSessionTransport()
        return CharacterGenerationService(
            assets: assets,
            claude: s.useClaudeAnalysis ? ClaudeAppearanceService(transport: net, key: keys?.secret(.claude) ?? "", model: s.claudeModel) : nil,
            portrait: s.usePortraitGeneration ? PortraitService(transport: net, key: SecretName.portrait(for: s.portraitBaseURL).flatMap { keys?.secret($0) } ?? "", model: s.portraitModel, baseURL: s.portraitBaseURL) : nil,
            mayUpload: { [weak self] host in await self?.askToUpload(host) ?? false })
    }

    /// Asked once for each photo and server.
    private func askToUpload(_ host: String) -> Bool {
        if allowed.contains(host) { return true }
        guard !Task.isCancelled else { return false }
        let a = NSAlert()
        a.messageText = "Send this photo to \(host)?"
        a.informativeText = "You turned this online service on in Settings. The provider receives the photo without its location data. If you don’t send it, DeskMate continues on this Mac."
        a.addButton(withTitle: "Send Photo"); a.addButton(withTitle: "Don’t Send")
        guard a.runModal() == .alertFirstButtonReturn else { return false }
        allowed.insert(host)
        return true
    }

    private func refreshPreview() {
        previewJob?.cancel()
        guard prepared != nil else { return }
        let look = look, assets = assets
        previewJob = Task {
            try? await Task.sleep(for: .milliseconds(120))
            guard !Task.isCancelled else { return }
            let result = await Task.detached { try? assets.composeClip("idle", look) }.value
            guard !Task.isCancelled else { return }
            if let (info, pixels) = result { preview = SpriteSheet(pixels: pixels, info: info) } else { error = GenerationError.missingAsset("idle").localizedDescription }
        }
    }
}
