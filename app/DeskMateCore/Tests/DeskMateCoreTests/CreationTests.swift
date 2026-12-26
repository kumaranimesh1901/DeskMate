import XCTest
#if canImport(CoreGraphics)
import CoreGraphics      // CGPoint and CGRect members; on Linux they come with Foundation
#endif
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif
@testable import DeskMateCore

final class FakeTransport: HTTPTransport, @unchecked Sendable {
    var requests: [URLRequest] = []; let status: Int, body: String
    init(_ status: Int, _ body: String) { self.status = status; self.body = body }
    func send(_ r: URLRequest) async throws -> (Data, Int) { requests.append(r); return (Data(body.utf8), status) }
}
struct FakeWardrobe: WardrobeSource {
    var clipNames = ["idle", "walk"]; var broken: String?
    func info(folder: String, clip: String) throws -> ClipInfo { ClipInfo(name: clip, fps: 12, loop: true, width: 4, height: 4, columns: 2, frames: 3, anchorX: 2, anchorY: 1) }
    func image(folder: String, file: String) throws -> PixelImage {
        if file == broken { throw GenerationError.missingAsset(file) }
        var i = PixelImage(width: 8, height: 8); for k in 0..<64 { i.data[k * 4] = file.hasSuffix(".mask") ? 255 : 204; i.data[k * 4 + 1] = file.hasSuffix(".mask") ? 0 : 204; i.data[k * 4 + 2] = file.hasSuffix(".mask") ? 0 : 204; i.data[k * 4 + 3] = 255 }
        return i
    }
}
struct FakeWriter: SheetWriter { func write(_ i: PixelImage, clip: String, to f: URL) throws -> String { try Data(i.data).write(to: f.appendingPathComponent(clip + ".raw")); return "raw" } }

final class CreationTests: XCTestCase {
    private var dir = URL(fileURLWithPath: NSTemporaryDirectory())
    override func setUpWithError() throws { dir = URL(fileURLWithPath: NSTemporaryDirectory()).appendingPathComponent(UUID().uuidString); try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true) }
    override func tearDown() { try? FileManager.default.removeItem(at: dir) }

    // MARK: On-device analysis, on a drawn person with known colours

    private let skin = RGB(hex: "#D9A583")!, hair = RGB(hex: "#5A2D1C")!, top = RGB(hex: "#2E7D5B")!, legs = RGB(hex: "#2B3553")!
    private func person(longHair: Bool, beard: Bool = false, legsShown: Bool = true) -> (PixelImage, PhotoLandmarks) {
        let h = legsShown ? 800 : 420; var im = PixelImage(width: 400, height: h), mask = [UInt8](repeating: 0, count: 400 * h)
        func box(_ x: Range<Int>, _ y: Range<Int>, _ c: RGB, person: Bool = true) {
            for py in y where py < h { for px in x { let i = (py * 400 + px) * 4, n = Double((px * 7 + py * 13) % 9 - 4) / 255
                im.data[i] = UInt8(min(max(c.r + n, 0), 1) * 255); im.data[i + 1] = UInt8(min(max(c.g + n, 0), 1) * 255); im.data[i + 2] = UInt8(min(max(c.b + n, 0), 1) * 255); im.data[i + 3] = 255; if person { mask[py * 400 + px] = 255 } } }
        }
        box(0..<400, 0..<h, RGB(0.8, 0.85, 0.9), person: false)
        box(135..<265, 60..<(longHair ? 340 : 150), hair)                  // hair behind the face
        box(110..<290, 255..<520, top); box(150..<250, 110..<230, skin); box(180..<220, 230..<258, skin)
        if longHair { box(130..<150, 100..<300, hair); box(250..<270, 100..<300, hair) }
        if beard { box(165..<235, 205..<230, RGB(0.32, 0.18, 0.13)) }
        if h > 520 { box(120..<280, 520..<h, legs) }
        return (im, PhotoLandmarks(face: CGRect(x: 150, y: 120, width: 100, height: 110), personMask: mask))
    }
    private func near(_ a: RGB, _ b: RGB, line: UInt = #line) { XCTAssertLessThan(a.distance(b), 0.05, "\(a.hex) \(b.hex)", line: line) }

    func testReadsColoursAndHairLength() {
        let (im, m) = person(longHair: true); let r = OnDeviceAppearanceReader.read(im, m).appearance
        near(r.skin, skin); near(r.hair, hair); near(r.top, top); near(r.bottom, legs); XCTAssertEqual(r.hairStyle, .long); XCTAssertFalse(r.beard)
    }
    func testShortHairAndBeard() {
        let (im, m) = person(longHair: false, beard: true); let r = OnDeviceAppearanceReader.read(im, m).appearance
        XCTAssertEqual(r.hairStyle, .short); XCTAssertTrue(r.beard)
    }
    func testSaysWhenLegsAreNotInThePhoto() {
        let (im, m) = person(longHair: false, legsShown: false); let r = OnDeviceAppearanceReader.read(im, m)
        XCTAssertTrue(r.notes.contains { $0.contains("legs") }); XCTAssertEqual(r.appearance.bottom, Appearance.placeholder.bottom)
    }

    // MARK: Services

    private let answer = ##"{"stop_reason":"end_turn","content":[{"type":"thinking","thinking":""},{"type":"text","text":"{\"person_visible\":true,\"skin_hex\":\"#C68A5E\",\"hair_hex\":\"#2A1A14\",\"top_hex\":\"#2F6B4F\",\"bottom_hex\":\"#35435E\",\"shoes_hex\":\"#F0F0F0\",\"accent_hex\":\"#FFCC55\",\"hair_style\":\"curly\",\"outfit\":\"jacket\",\"glasses\":true,\"beard\":false,\"bottom_visible\":false}"}]}"##

    func testClaudeRequestAndAnswer() async throws {
        let t = FakeTransport(200, answer), s = ClaudeAppearanceService(transport: t, key: "k", model: "claude-opus-5-6")
        let r = try await s.read(jpeg: Data([1, 2, 3]))
        XCTAssertEqual(r.appearance.hairStyle, .curly); XCTAssertEqual(r.appearance.outfit, .jacket); XCTAssertTrue(r.appearance.glasses); XCTAssertEqual(r.appearance.skin.hex, "#C68A5E"); XCTAssertEqual(r.notes.count, 1)
        let q = t.requests[0], b = try JSONSerialization.jsonObject(with: q.httpBody!) as! [String: Any]
        XCTAssertEqual(q.value(forHTTPHeaderField: "x-api-key"), "k"); XCTAssertEqual(b["model"] as? String, "claude-opus-5-6"); XCTAssertNil(b["temperature"])
        XCTAssertFalse(String(data: q.httpBody!, encoding: .utf8)!.contains("\"k\""))
    }
    func testClaudeRefusalIsNotASuccess() {
        XCTAssertThrowsError(try ClaudeAppearanceService.parse(Data(#"{"stop_reason":"refusal","content":[]}"#.utf8))) { XCTAssertEqual($0 as? GenerationError, .declined("Claude")) }
        XCTAssertThrowsError(try ClaudeAppearanceService.parse(Data(#"{"stop_reason":"max_tokens","content":[{"type":"text","text":"{"}]}"#.utf8)))
    }
    func testFallsBackOnDeviceAndSaysSo() async throws {
        let s = CharacterGenerationService(assets: .init(source: FakeWardrobe(), writer: FakeWriter()), claude: .init(transport: FakeTransport(401, #"{"error":{"message":"invalid x-api-key"}}"#), key: "bad", model: "m"), portrait: nil, mayUpload: { _ in true })
        let r = try await s.read(jpeg: Data()) { PhotoReading(appearance: .placeholder, source: .onDevice, notes: []) }
        XCTAssertEqual(r.source, .onDevice); XCTAssertTrue(r.notes[0].contains("invalid x-api-key"))
    }
    func testPortraitEndpointRules() throws {
        func req(_ url: String, _ key: String) throws -> URLRequest { try PortraitService(transport: FakeTransport(200, ""), key: key, model: "m", baseURL: url).request(jpeg: Data(), appearance: .placeholder) }
        XCTAssertEqual(try req("https://api.openai.com/v1/", "k").url?.absoluteString, "https://api.openai.com/v1/images/edits")
        XCTAssertThrowsError(try req("http://example.com/v1", "k")) { XCTAssertEqual($0 as? GenerationError, .insecureEndpoint) }
        XCTAssertThrowsError(try req("https://example.com/v1", "")); XCTAssertNoThrow(try req("http://localhost:8080/v1", ""))
    }

    // MARK: Pipeline

    func testDraftSaveRenameDelete() async throws {
        let portrait = PortraitService(transport: FakeTransport(500, "{}"), key: "k", model: "m", baseURL: "https://x.test/v1")
        let s = CharacterGenerationService(assets: .init(source: FakeWardrobe(), writer: FakeWriter()), claude: nil, portrait: portrait, mayUpload: { _ in true })
        let d = try await s.generate(.placeholder, jpeg: Data([1]), workFolder: dir) { _, _ in }
        XCTAssertFalse(d.hasPortrait); XCTAssertEqual(d.warnings.count, 1); XCTAssertEqual(Set(d.clips.keys), ["idle", "walk"])
        let store = CharacterStorage(root: dir.appendingPathComponent("lib")); var c = try store.save(d, name: "  Asha ")
        XCTAssertEqual(c.name, "Asha"); XCTAssertEqual(store.load().map(\.id), [c.id]); XCTAssertEqual(store.load()[0].appearance, .placeholder); XCTAssertEqual(store.load()[0].personality, BuiltInCast.customPersonality)
        c = try store.rename(c, to: "Riya"); XCTAssertEqual(store.load()[0].name, "Riya")
        var evil = c; evil.id = "../lib"; try store.delete(evil); XCTAssertEqual(store.load().count, 1)
        try FileManager.default.removeItem(at: store.folder(for: c.id).appendingPathComponent("walk.raw")); XCTAssertEqual(store.load().count, 0)
        try store.delete(c); XCTAssertFalse(FileManager.default.fileExists(atPath: store.folder(for: c.id).path))
    }
    func testFailedClipLeavesNothingBehind() async throws {
        let s = CharacterGenerationService(assets: .init(source: FakeWardrobe(broken: "walk"), writer: FakeWriter()), claude: nil, portrait: nil, mayUpload: { _ in true })
        do { _ = try await s.generate(.placeholder, jpeg: nil, workFolder: dir) { _, _ in }; XCTFail("should fail") } catch { XCTAssertEqual(error as? GenerationError, .missingAsset("walk")) }
        XCTAssertEqual(try FileManager.default.contentsOfDirectory(atPath: dir.path), [])
    }
    func testCompositorTintsRegionsAndAligns() throws {
        let src = FakeWardrobe(), info = try src.info(folder: "", clip: "idle"), red = RGB(0.8, 0.1, 0.1)
        let a = LayerSheet(info: info, color: try src.image(folder: "", file: "idle"), mask: try src.image(folder: "", file: "idle.mask"), tints: [red, red, red])
        var wide = info; wide.width = 8; wide.height = 8; wide.columns = 2; wide.anchorX = 5; wide.anchorY = 3
        let b = LayerSheet(info: wide, color: PixelImage(width: 16, height: 16), mask: nil, tints: [])
        let (i, im) = SpriteCompositor.compose([b, a])!
        XCTAssertEqual([i.width, i.height, Int(i.anchorX), Int(i.anchorY)], [8, 8, 5, 3]); XCTAssertLessThan(im.color(3, 2).distance(red), 0.01); XCTAssertEqual(im.data[3], 0)
    }

    // MARK: Settings

    func testSettingsSurviveOldAndBrokenFiles() throws {
        let f = dir.appendingPathComponent("s/settings.json"), st = SettingsStorage(file: f); XCTAssertEqual(st.load(), AppSettings())
        var s = AppSettings(); s.characterSize = 1.5; s.activeCharacterID = "luna"; try st.save(s); XCTAssertEqual(st.load(), s)
        try Data(#"{"characterSize": 99, "movementSpeed": "fast", "soundEnabled": true}"#.utf8).write(to: f)
        XCTAssertEqual(st.load().characterSize, 2); XCTAssertEqual(st.load().movementSpeed, 1); XCTAssertTrue(st.load().soundEnabled)
        try Data("nope".utf8).write(to: f); XCTAssertEqual(st.load(), AppSettings())
    }
}
