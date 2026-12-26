import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif

/// Sends requests. Replaced by a fake in tests.
public protocol HTTPTransport: Sendable {
    func send(_ request: URLRequest) async throws -> (Data, Int)
}

/// Requests carry a photo and an API key, so this keeps nothing on disk, stops at redirects instead of taking both to
/// another server, and refuses answers that are larger than any real one.
public struct URLSessionTransport: HTTPTransport {
    let limit: Int
    public init(limit: Int = 40 << 20) { self.limit = limit }

    static func configuration() -> URLSessionConfiguration {
        let c = URLSessionConfiguration.ephemeral
        c.urlCache = nil; c.httpCookieStorage = nil; c.httpShouldSetCookies = false; c.urlCredentialStorage = nil
        c.timeoutIntervalForResource = 360
        #if canImport(Darwin)
        c.tlsMinimumSupportedProtocolVersion = .TLSv12
        #endif
        return c
    }

    public func send(_ request: URLRequest) async throws -> (Data, Int) {
        let load = GuardedLoad(limit: limit), session = URLSession(configuration: Self.configuration(), delegate: load, delegateQueue: nil)
        defer { session.finishTasksAndInvalidate() }
        let task = session.dataTask(with: request)
        do {
            return try await withTaskCancellationHandler {
                try await withCheckedThrowingContinuation { load.start(task, $0) }
            } onCancel: { task.cancel() }
        } catch { throw Task.isCancelled ? CancellationError() : error }
    }
}

private final class GuardedLoad: NSObject, URLSessionDataDelegate, @unchecked Sendable {
    private let limit: Int, lock = NSLock()
    private var data = Data(), tooLarge = false, waiting: CheckedContinuation<(Data, Int), Error>?
    init(limit: Int) { self.limit = limit }

    func start(_ task: URLSessionDataTask, _ c: CheckedContinuation<(Data, Int), Error>) { lock.withLock { waiting = c }; task.resume() }

    func urlSession(_ session: URLSession, task: URLSessionTask, willPerformHTTPRedirection response: HTTPURLResponse, newRequest request: URLRequest,
                    completionHandler: @escaping (URLRequest?) -> Void) { completionHandler(nil) }

    func urlSession(_ session: URLSession, dataTask: URLSessionDataTask, didReceive chunk: Data) {
        let stop = lock.withLock { () -> Bool in
            if data.count + chunk.count > limit { tooLarge = true; data = Data() } else if !tooLarge { data.append(chunk) }
            return tooLarge
        }
        if stop { dataTask.cancel() }
    }

    func urlSession(_ session: URLSession, task: URLSessionTask, didCompleteWithError error: Error?) {
        let (c, body, large) = lock.withLock { () -> (CheckedContinuation<(Data, Int), Error>?, Data, Bool) in defer { waiting = nil }; return (waiting, data, tooLarge) }
        if large { c?.resume(throwing: GenerationError.badResponse("The service")) }
        else if let error { c?.resume(throwing: error) }
        else { c?.resume(returning: (body, (task.response as? HTTPURLResponse)?.statusCode ?? 0)) }
    }
}

/// Where API keys live. The app uses the Keychain.
public protocol SecretStore: Sendable {
    func secret(_ name: SecretName) -> String?
    func setSecret(_ value: String?, for name: SecretName) throws
}
/// A key belongs to the server it was entered for. Changing the address must not send it somewhere else.
public struct SecretName: Hashable, Sendable {
    public let account: String
    public static let claude = SecretName(account: "claude-api-key")
    /// Nil when the address cannot be used at all.
    public static func portrait(for baseURL: String) -> SecretName? {
        guard let a = try? ServiceAddress(baseURL) else { return nil }
        // Keys saved by version 1.0.0 have no address. They were meant for OpenAI, the default.
        return SecretName(account: a.origin == "https://api.openai.com" ? "portrait-api-key" : "portrait-api-key@" + a.origin)
    }
}

/// The address of an image service: https, or http on this Mac.
public struct ServiceAddress: Equatable, Sendable {
    public let url: URL, host: String, isLocal: Bool
    /// Scheme, host and port.
    public let origin: String

    public init(_ text: String) throws {
        guard let c = URLComponents(string: text.trimmingCharacters(in: CharacterSet(charactersIn: "/ "))), let scheme = c.scheme?.lowercased(), let host = c.host?.lowercased(), !host.isEmpty,
              c.user == nil, c.password == nil, c.query == nil, c.fragment == nil, let url = c.url else { throw GenerationError.insecureEndpoint }
        isLocal = ["localhost", "127.0.0.1", "::1", "[::1]"].contains(host)
        guard scheme == "https" || (scheme == "http" && isLocal) else { throw GenerationError.insecureEndpoint }
        let port = c.port.flatMap { $0 == (scheme == "https" ? 443 : 80) ? nil : $0 }
        self.url = url; self.host = host; origin = "\(scheme)://\(host)" + (port.map { ":\($0)" } ?? "")
    }
}

public enum GenerationError: LocalizedError, Equatable {
    case unreadableImage
    case imageTooLarge
    case noFace
    case missingKey(String)
    case insecureEndpoint
    case service(String, status: Int, message: String)
    case declined(String)
    case badResponse(String)
    case missingAsset(String)
    case cannotWrite(String)

    public var errorDescription: String? {
        switch self {
        case .unreadableImage: return "DeskMate could not read this image. Try a JPG, PNG or WEBP file."
        case .imageTooLarge: return "This image is too large. Use a photo of up to 60 MB and 120 megapixels."
        case .noFace: return "No face was found. Try a photo where the face is clearly visible."
        case .missingKey(let s): return "Add an API key for \(s) in Settings first."
        case .insecureEndpoint: return "The image service address must start with https, or point to this Mac."
        case .service(let s, let code, let m): return "\(s) answered with an error (\(code)): \(m)"
        case .declined(let s): return "\(s) declined this photo. You can continue with on-device analysis."
        case .badResponse(let s): return "\(s) sent an answer DeskMate could not use."
        case .missingAsset(let s): return "A wardrobe file is missing from the app: \(s)"
        case .cannotWrite(let s): return "The character could not be saved: \(s)"
        }
    }
}

func serviceError(_ name: String, _ data: Data, _ status: Int) -> GenerationError {
    let o = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any]
    let m = (o?["error"] as? [String: Any])?["message"] as? String
    // The text comes from outside: one short line is enough.
    let line = m.map { String(String.UnicodeScalarView($0.unicodeScalars.map { CharacterSet.controlCharacters.contains($0) ? " " : $0 }).prefix(300)) }
    return .service(name, status: status, message: line ?? "no details")
}
