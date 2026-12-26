import XCTest
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif
#if canImport(ImageIO)
import CoreGraphics
import ImageIO
#endif
@testable import DeskMateCore

/// Each test guards a finding of the security audit.
final class SecurityTests: XCTestCase {
    private var dir = URL(fileURLWithPath: NSTemporaryDirectory())
    override func setUpWithError() throws { dir = URL(fileURLWithPath: NSTemporaryDirectory()).appendingPathComponent(UUID().uuidString); try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true) }
    override func tearDown() { try? FileManager.default.removeItem(at: dir) }

    // MARK: Network

    private func post(_ port: UInt16) -> URLRequest {
        var r = URLRequest(url: URL(string: "http://127.0.0.1:\(port)/")!, timeoutInterval: 10); r.httpMethod = "POST"
        r.httpBody = Data("PHOTO".utf8); r.setValue("SECRET", forHTTPHeaderField: "x-api-key"); return r
    }
    func testRedirectsDoNotReceiveThePhotoOrTheKey() async throws {
        for status in [302, 307, 308] {
            let other = try LocalServer { ("HTTP/1.1 200 OK\r\nContent-Length: 2", Data("{}".utf8)) }
            let port = other.port, first = try LocalServer { ("HTTP/1.1 \(status) Moved\r\nLocation: http://127.0.0.1:\(port)/\r\nContent-Length: 0", Data()) }
            defer { first.stop(); other.stop() }
            let (_, code) = try await URLSessionTransport().send(post(first.port))
            XCTAssertEqual(code, status); XCTAssertEqual(first.requests.count, 1); XCTAssertEqual(other.requests, [])
            // The system's default does follow, so the check above means something.
            _ = try await URLSession.shared.data(for: post(first.port)); XCTAssertTrue(other.requests.first?.contains("SECRET") ?? false)
        }
    }
    func testHugeAnswersAreCutOff() async throws {
        let s = try LocalServer { ("HTTP/1.1 200 OK\r\nContent-Length: 3000000", Data(count: 3_000_000)) }
        defer { s.stop() }
        do { _ = try await URLSessionTransport(limit: 100_000).send(post(s.port)); XCTFail("accepted") } catch { XCTAssertEqual(error as? GenerationError, .badResponse("The service")) }
        let (d, code) = try await URLSessionTransport().send(post(s.port)); XCTAssertEqual(code, 200); XCTAssertEqual(d.count, 3_000_000)
    }
    func testNothingIsKeptOnDisk() {
        let c = URLSessionTransport.configuration()
        XCTAssertNil(c.urlCache); XCTAssertNil(c.httpCookieStorage); XCTAssertNil(c.urlCredentialStorage); XCTAssertFalse(c.httpShouldSetCookies)
    }
    func testAddressesThatHideTheirServerAreRefused() throws {
        for bad in ["http://example.com/v1", "https://api.openai.com@evil.test/v1", "https://u:p@x.test", "https://x.test/v1?to=", "https://x.test/#a", "file:///etc/passwd", "ftp://localhost", "http://localhost.evil.test/v1", "", "x"] {
            XCTAssertThrowsError(try ServiceAddress(bad), bad) { XCTAssertEqual($0 as? GenerationError, .insecureEndpoint) }
        }
        XCTAssertTrue(try ServiceAddress("http://localhost:8080/v1/").isLocal); XCTAssertTrue(try ServiceAddress("http://[::1]:8080/v1").isLocal)
        XCTAssertEqual(try ServiceAddress("HTTPS://API.OpenAI.com:443/v1").origin, "https://api.openai.com")
    }
    func testAKeyStaysWithItsServer() {
        let openAI = SecretName.portrait(for: "https://api.openai.com/v1")
        XCTAssertEqual(openAI?.account, "portrait-api-key"); XCTAssertEqual(SecretName.portrait(for: "https://api.openai.com/v2/"), openAI)
        for other in ["https://evil.test/v1", "https://api.openai.com:8443/v1", "http://localhost:8080/v1", "https://api.openai.com.evil.test/v1"] {
            XCTAssertNotNil(SecretName.portrait(for: other)); XCTAssertNotEqual(SecretName.portrait(for: other), openAI, other)
        }
        XCTAssertNil(SecretName.portrait(for: "http://evil.test"))
    }
    func testErrorTextFromOutsideIsShortAndPlain() {
        let e = serviceError("S", Data(#"{"error":{"message":"a\nb\u0007\#(String(repeating: "x", count: 9000))"}}"#.utf8), 400)
        guard case .service(_, _, let m) = e else { return XCTFail() }
        XCTAssertEqual(m.count, 300); XCTAssertTrue(m.hasPrefix("a b x"))
    }

    // MARK: Photos

    func testNoPhotoLeavesWithoutConsent() async throws {
        let net = FakeTransport(200, "{}")
        let s = CharacterGenerationService(assets: .init(source: FakeWardrobe(), writer: FakeWriter()), claude: .init(transport: net, key: "k", model: "m"),
                                           portrait: .init(transport: net, key: "k", model: "m", baseURL: "https://images.test/v1"), mayUpload: { _ in false })
        let r = try await s.read(jpeg: Data([1])) { PhotoReading(appearance: .placeholder, source: .onDevice, notes: []) }
        XCTAssertEqual(r.source, .onDevice); XCTAssertTrue(r.notes[0].contains("not sent"))
        let d = try await s.generate(.placeholder, jpeg: Data([1]), workFolder: dir) { _, _ in }
        XCTAssertFalse(d.hasPortrait); XCTAssertTrue(d.warnings[0].contains("not sent")); XCTAssertEqual(net.requests.count, 0)
    }
    func testFormatComesFromTheContent() {
        XCTAssertEqual(PhotoIntake.format(of: Data([0xFF, 0xD8, 0xFF, 0xE0])), .jpeg)
        XCTAssertEqual(PhotoIntake.format(of: Data("RIFF....WEBP".utf8)), .webP)
        for bad in ["", "RIFF....WAVE", "%PDF-1.7 aaaaaaa", "<svg xmlns=''>", "GIF89a......", "8BPS........", "\u{1}\u{2}"] { XCTAssertNil(PhotoIntake.format(of: Data(bad.utf8)), bad) }
    }
    func testOversizedSpoofedAndSpecialFilesAreRefused() throws {
        let f = dir.appendingPathComponent("a.jpg")
        try Data("#!/bin/sh".utf8).write(to: f); XCTAssertThrowsError(try PhotoIntake.read(f)) { XCTAssertEqual($0 as? GenerationError, .unreadableImage) }
        _ = FileManager.default.createFile(atPath: f.path, contents: Data([0xFF, 0xD8, 0xFF])); let h = try FileHandle(forWritingTo: f); try h.truncate(atOffset: UInt64(PhotoIntake.maxBytes) + 1); try h.close()
        XCTAssertThrowsError(try PhotoIntake.read(f)) { XCTAssertEqual($0 as? GenerationError, .imageTooLarge) }
        XCTAssertThrowsError(try PhotoIntake.read(dir)); XCTAssertThrowsError(try PhotoIntake.read(URL(fileURLWithPath: "/dev/zero")))
        XCTAssertThrowsError(try PhotoIntake.check(width: 60_000, height: 60_000)) { XCTAssertEqual($0 as? GenerationError, .imageTooLarge) }
        XCTAssertThrowsError(try PhotoIntake.check(width: 0, height: 5)); XCTAssertNoThrow(try PhotoIntake.check(width: 8064, height: 6048))
    }
    func testAPortraitMustBeAPNG() async throws {
        func png(_ w: UInt8, _ h: UInt8) -> Data { Data([0x89, 0x50, 0x4E, 0x47, 13, 10, 26, 10, 0, 0, 0, 13] + Array("IHDR".utf8) + [0, 0, w, 0, 0, 0, h, 0, 8, 6, 0, 0, 0]) }
        func paint(_ d: Data) async throws -> Data {
            try await PortraitService(transport: FakeTransport(200, #"{"data":[{"b64_json":"\#(d.base64EncodedString())"}]}"#), key: "k", model: "m", baseURL: "https://x.test/v1").paint(jpeg: Data(), appearance: .placeholder)
        }
        for bad in [Data("%PDF-1.7 not a picture at all".utf8), Data([0x89, 0x50]), png(255, 6), png(0, 6)] {
            do { _ = try await paint(bad); XCTFail("accepted") } catch { XCTAssertEqual(error as? GenerationError, .badResponse("The image service")) }
        }
        let good = png(4, 6), back = try await paint(good); XCTAssertEqual(back, good)
    }

    #if canImport(ImageIO)
    /// Runs on macOS, with the image code the app uses.
    private func file(_ type: String, _ w: Int, _ h: Int, _ extra: [CFString: Any] = [:]) -> Data {
        let c = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue)!
        let out = NSMutableData(), d = CGImageDestinationCreateWithData(out, type as CFString, 1, nil)!
        CGImageDestinationAddImage(d, c.makeImage()!, extra as CFDictionary); XCTAssertTrue(CGImageDestinationFinalize(d)); return out as Data
    }
    func testRealImagesAreShrunkAndLoseTheirLocation() throws {
        let gps: [CFString: Any] = [kCGImagePropertyGPSDictionary: [kCGImagePropertyGPSLatitude: 12.5, kCGImagePropertyGPSLatitudeRef: "N", kCGImagePropertyGPSLongitude: 77.5, kCGImagePropertyGPSLongitudeRef: "E"] as [CFString: Any]]
        func location(_ d: Data) -> Any? { (CGImageSourceCopyPropertiesAtIndex(CGImageSourceCreateWithData(d as CFData, nil)!, 0, nil) as? [CFString: Any])?[kCGImagePropertyGPSDictionary] }
        let photo = file("public.jpeg", 3000, 2000, gps); XCTAssertNotNil(location(photo))
        let p = try PhotoIntake.prepare(photo); XCTAssertEqual([p.image.width, p.image.height], [1024, 683]); XCTAssertNil(location(p.jpeg))
        XCTAssertNoThrow(try PhotoIntake.prepare(file("public.png", 40, 30)))
    }
    func testDamagedAndDisguisedImages() throws {
        XCTAssertThrowsError(try PhotoIntake.prepare(file("com.compuserve.gif", 20, 20))); XCTAssertThrowsError(try PhotoIntake.prepare(file("public.tiff", 20, 20)))
        // A small file that claims to be enormous.
        var bomb = file("public.png", 20, 20); bomb.replaceSubrange(16..<24, with: [0, 0, 0xEA, 0x60, 0, 0, 0xEA, 0x60])
        var crc: UInt32 = .max; for b in bomb[12..<29] { crc ^= UInt32(b); for _ in 0..<8 { crc = crc & 1 == 1 ? crc >> 1 ^ 0xEDB8_8320 : crc >> 1 } }
        crc = ~crc; bomb.replaceSubrange(29..<33, with: [24, 16, 8, 0].map { UInt8(truncatingIfNeeded: crc >> $0) })
        XCTAssertThrowsError(try PhotoIntake.prepare(bomb))
        XCTAssertThrowsError(try PhotoIntake.prepare(file("public.png", PhotoIntake.maxSide + 1, 8))) { XCTAssertEqual($0 as? GenerationError, .imageTooLarge) }
        // Random damage must give an error or a picture, never a crash.
        var seed: UInt64 = 42; func next() -> Int { seed = seed &* 6364136223846793005 &+ 1442695040888963407; return Int(seed >> 33) }
        for type in ["public.jpeg", "public.png"] {
            let good = file(type, 200, 150)
            for _ in 0..<300 { var d = good; for _ in 0..<(1 + next() % 12) { d[next() % d.count] = UInt8(next() & 255) }; _ = try? PhotoIntake.prepare(d.prefix(next() % 4 == 0 ? next() % d.count : d.count)) }
        }
    }
    #endif

    // MARK: Files

    private func character(_ edit: (inout DeskCharacter) -> Void) throws -> CharacterStorage {
        let root = dir.appendingPathComponent(UUID().uuidString), id = UUID().uuidString.lowercased(), f = root.appendingPathComponent(id)
        try FileManager.default.createDirectory(at: f, withIntermediateDirectories: true); try Data("private".utf8).write(to: root.appendingPathComponent("outside.heic")); try Data([1]).write(to: f.appendingPathComponent("idle.heic"))
        var c = BuiltInCast.kai; c.id = id; c.kind = .custom; c.sheetExtension = "heic"; c.clips = ["idle": testClips["idle"]!]; edit(&c)
        try CharacterStorage.encoder.encode(c).write(to: f.appendingPathComponent("character.json")); return CharacterStorage(root: root)
    }
    func testTamperedCharactersAreSkipped() throws {
        XCTAssertEqual(try character { _ in }.load().count, 1)
        let edits: [(String, (inout DeskCharacter) -> Void)] = [
            ("path in a clip name", { $0.clips["../outside"] = testClips["idle"]! }), ("path in the file type", { $0.sheetExtension = "heic/../../outside.heic" }), ("built in", { $0.kind = .builtIn }),
            ("no columns", { $0.clips["idle"]!.columns = 0 }), ("negative size", { $0.clips["idle"]!.width = -5 }), ("overflow", { $0.clips["idle"]!.height = .max }), ("speed", { $0.clips["idle"]!.fps = 1e300 }),
            ("pace", { $0.personality.pace = 1e300 }), ("walk", { $0.locomotion.walk = 0 }), ("name", { $0.name = String(repeating: "x", count: 5000) }),
        ]
        for (what, e) in edits { XCTAssertEqual(try character(e).load().count, 0, what) }
        XCTAssertEqual(ClipInfo(name: "", fps: 1, loop: true, width: 1, height: 1, columns: 0, frames: 2, anchorX: 0, anchorY: 0).cell(1).y, 1)
    }
    func testLinksOutOfTheLibraryAreSkipped() throws {
        let s = try character { _ in }, idle = s.folder(for: s.load()[0].id).appendingPathComponent("idle.heic")
        try FileManager.default.removeItem(at: idle); try FileManager.default.createSymbolicLink(at: idle, withDestinationURL: s.root.appendingPathComponent("outside.heic"))
        XCTAssertEqual(s.load().count, 0)
    }
    func testFoldersArePrivateDraftsAreClearedAndEverythingCanBeDeleted() async throws {
        func mode(_ u: URL) throws -> Int { try XCTUnwrap(FileManager.default.attributesOfItem(atPath: u.path)[.posixPermissions] as? NSNumber).intValue & 0o777 }
        let s = CharacterGenerationService(assets: .init(source: FakeWardrobe(), writer: FakeWriter()), claude: nil, portrait: nil, mayUpload: { _ in false }), work = dir.appendingPathComponent("work")
        let left = try await s.generate(.placeholder, jpeg: nil, workFolder: work) { _, _ in }, saved = try await s.generate(.placeholder, jpeg: nil, workFolder: work) { _, _ in }
        XCTAssertEqual(try mode(left.folder), 0o700)
        let store = CharacterStorage(root: dir.appendingPathComponent("app/lib")), c = try store.save(saved, name: "A")
        XCTAssertEqual(try mode(store.root), 0o700); XCTAssertEqual(try mode(store.folder(for: c.id)), 0o700)
        let settings = SettingsStorage(file: dir.appendingPathComponent("app/settings.json")); try settings.save(AppSettings()); XCTAssertEqual(try mode(dir.appendingPathComponent("app")), 0o700)
        try Data().write(to: work.appendingPathComponent("other")); CharacterGenerationService.clearDrafts(in: work)
        XCTAssertEqual(try FileManager.default.contentsOfDirectory(atPath: work.path), ["other"]); XCTAssertEqual(store.load().count, 1)
        try store.deleteAll(); XCTAssertEqual(store.load().count, 0); XCTAssertFalse(FileManager.default.fileExists(atPath: store.root.path)); XCTAssertNoThrow(try store.deleteAll())
    }
}
