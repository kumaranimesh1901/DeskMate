import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif

/// Sends requests. Replaced by a fake in tests.
public protocol HTTPTransport: Sendable {
    func send(_ request: URLRequest) async throws -> (Data, Int)
}

public struct URLSessionTransport: HTTPTransport {
    public init() {}
    public func send(_ request: URLRequest) async throws -> (Data, Int) {
        let (data, response) = try await URLSession.shared.data(for: request)
        return (data, (response as? HTTPURLResponse)?.statusCode ?? 0)
    }
}

/// Where API keys live. The app uses the Keychain.
public protocol SecretStore: Sendable {
    func secret(_ name: SecretName) -> String?
    func setSecret(_ value: String?, for name: SecretName) throws
}
public enum SecretName: String, CaseIterable, Sendable { case claude = "claude-api-key", portrait = "portrait-api-key" }

public enum GenerationError: LocalizedError, Equatable {
    case unreadableImage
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
    return .service(name, status: status, message: m ?? "no details")
}
