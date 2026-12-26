import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif

/// A newer version on GitHub. The Mac app runs in the sandbox and cannot replace itself, so it only opens the download page.
public struct NewVersion: Equatable, Sendable {
    public let version: String, notes: String

    public static let website = URL(string: "https://deskmate-c9r.pages.dev/download/")!
    static let source = URL(string: "https://api.github.com/repos/kumaranimesh1901/DeskMate/releases/latest")!

    public enum Failure: Error { case noAnswer }

    /// Asks GitHub for the newest version. Nil when `current` is the newest. The question contains nothing about the person or the Mac.
    public static func check(current: String, transport: HTTPTransport = URLSessionTransport(limit: 1 << 20)) async throws -> NewVersion? {
        var r = URLRequest(url: source, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 20)
        r.setValue("DeskMate", forHTTPHeaderField: "User-Agent")
        r.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")
        let (data, status) = try await transport.send(r)
        guard status == 200 else { throw Failure.noAnswer }
        return try read(data, current: current)
    }

    static func read(_ data: Data, current: String) throws -> NewVersion? {
        struct Release: Decodable { struct Asset: Decodable { let name: String }; let tag_name: String, body: String?, assets: [Asset] }
        guard let r = try? JSONDecoder().decode(Release.self, from: data), r.tag_name.hasPrefix("v"),
              let new = numbers(String(r.tag_name.dropFirst())), let old = numbers(current) else { throw Failure.noAnswer }
        // A release without a Mac app, or an older one, is nothing to tell people about.
        guard old.lexicographicallyPrecedes(new), r.assets.contains(where: { $0.name.hasSuffix(".dmg") }) else { return nil }
        return NewVersion(version: new.map(String.init).joined(separator: "."), notes: String((r.body ?? "").prefix(4000)))
    }

    private static func numbers(_ s: String) -> [Int]? {
        let p = s.split(separator: ".", omittingEmptySubsequences: false)
        let n = p.compactMap { $0.count <= 4 && $0.allSatisfy { $0.isASCII && $0.isNumber } ? Int($0) : nil }
        return p.count == 3 && n.count == 3 ? n : nil
    }
}
