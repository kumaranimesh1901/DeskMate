import XCTest
import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif
@testable import DeskMateCore

private struct Answer: HTTPTransport {
    let body: String, status: Int
    func send(_ request: URLRequest) async throws -> (Data, Int) {
        XCTAssertNil(request.httpBody); XCTAssertEqual(request.url?.host, "api.github.com")
        return (Data(body.utf8), status)
    }
}

final class SettingsTests: XCTestCase {
    private func ask(_ body: String, _ status: Int = 200, current: String = "1.0.9") async throws -> NewVersion? {
        try await NewVersion.check(current: current, transport: Answer(body: body, status: status))
    }
    private func release(_ tag: String, _ file: String = "DeskMate.dmg") -> String { #"{"tag_name":"\#(tag)","body":"New things","assets":[{"name":"\#(file)"}]}"# }

    func testOnlyNewerMacVersionsAreAnnounced() async throws {
        let new = try await ask(release("v1.0.10"))
        XCTAssertEqual(new, NewVersion(version: "1.0.10", notes: "New things"))
        for (tag, file) in [("v1.0.9", "a.dmg"), ("v1.0.8", "a.dmg"), ("v0.9.10", "a.dmg"), ("v2.0.0", "a.exe")] {
            let none = try await ask(release(tag, file)); XCTAssertNil(none, tag)
        }
    }

    func testDamagedAnswersAreNotBelieved() async {
        for (body, status) in [("", 200), ("[]", 200), (release("v1.0"), 200), (release("v9.9.9<script>"), 200), (release("2.0.0"), 200), (release("v2.0.0"), 403), (release("v99999.0.0"), 200)] {
            do { _ = try await ask(body, status); XCTFail(body) } catch {}
        }
    }

    func testFrequenciesDecideWhatHappens() {
        func seen(_ edit: (inout AppSettings) -> Void) -> Set<AnimationState> {
            var s = Set<AnimationState>()
            companion(seed: 3, at: CGPoint(x: 700, y: 70)) { $0.idleDuration = 2; $0.activityFrequency = 3; edit(&$0) }.run(900, fps: 20) { s.insert($0.state) }
            return s
        }
        XCTAssertTrue(seen { _ in }.isSuperset(of: [.walk, .dance]))
        XCTAssertTrue(seen { $0.movementFrequency = 0 }.isDisjoint(with: [.walk, .run]))
        XCTAssertTrue(seen { $0.animationFrequency = 0 }.isDisjoint(with: [.dance, .jump]))      // a wave is also a greeting
    }

    func testOldSettingsFilesGetTheDefaults() throws {
        let s = try JSONDecoder().decode(AppSettings.self, from: Data(#"{"movementSpeed":2,"movementFrequency":99,"interactionSensitivity":"high"}"#.utf8))
        XCTAssertEqual([s.movementSpeed, s.movementFrequency, s.animationFrequency, s.interactionSensitivity], [2, 3, 1, 1]); XCTAssertTrue(s.checkForUpdates)
    }
}
