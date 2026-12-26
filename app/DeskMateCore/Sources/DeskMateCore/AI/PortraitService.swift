import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif

/// Paints a stylised full-body portrait of the character with an image model. Works with OpenAI's images API and
/// with local servers that offer the same endpoint. The portrait is a picture for the gallery: animation frames
/// never come from it, they come from the wardrobe (see AnimationAssetService).
public struct PortraitService: Sendable {
    let transport: HTTPTransport, key: String, model: String, baseURL: String
    public init(transport: HTTPTransport, key: String, model: String, baseURL: String) {
        self.transport = transport; self.key = key; self.model = model; self.baseURL = baseURL
    }

    static func prompt(_ a: Appearance) -> String {
        let hair = a.hairStyle == .bald ? "no hair" : "\(a.hairStyle.rawValue) hair (\(a.hair.hex))"
        let extras = [a.glasses ? "round glasses" : nil, a.beard ? "a short beard" : nil].compactMap { $0 }.joined(separator: " and ")
        return """
        Turn the person in the photo into an original chibi character, as a soft 3D vinyl figure: large head, compact body, big expressive eyes, matte materials, soft light. \
        Full body, standing, facing the viewer, centred. Keep the person's recognisable features: \(hair), skin tone \(a.skin.hex)\(extras.isEmpty ? "" : ", \(extras)"). \
        Clothes: \(a.outfit.label.lowercased()), top \(a.top.hex), bottom \(a.bottom.hex), shoes \(a.shoes.hex). \
        Transparent background, no text, no logo, no existing cartoon or film character.
        """
    }

    func request(jpeg: Data, appearance: Appearance) throws -> URLRequest {
        let address = try ServiceAddress(baseURL)
        guard !key.isEmpty || address.isLocal else { throw GenerationError.missingKey("image generation") }
        var r = URLRequest(url: address.url.appendingPathComponent("images/edits"), timeoutInterval: 300)
        r.httpMethod = "POST"
        r.setValue("application/json", forHTTPHeaderField: "Content-Type")
        if !key.isEmpty { r.setValue("Bearer \(key)", forHTTPHeaderField: "Authorization") }
        r.httpBody = try JSONSerialization.data(withJSONObject: [
            "model": model, "prompt": Self.prompt(appearance), "images": [["image_url": "data:image/jpeg;base64," + jpeg.base64EncodedString()]],
            "background": "transparent", "output_format": "png", "size": "1024x1536", "quality": "medium",
        ] as [String: Any])
        return r
    }

    /// Returns PNG data.
    public func paint(jpeg: Data, appearance: Appearance) async throws -> Data {
        let (data, status) = try await transport.send(request(jpeg: jpeg, appearance: appearance))
        guard status == 200 else { throw serviceError("The image service", data, status) }
        guard let o = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any], let b64 = (o["data"] as? [[String: Any]])?.first?["b64_json"] as? String,
              let png = Data(base64Encoded: b64), Self.isPNG(png) else { throw GenerationError.badResponse("The image service") }
        return png
    }

    /// The picture comes from outside and is opened by the system's image code, so anything but a PNG of a sensible size stops here.
    static func isPNG(_ d: Data) -> Bool {
        let b = [UInt8](d.prefix(24))
        guard b.count == 24, PhotoIntake.format(of: d) == .png, Array(b[12..<16]) == Array("IHDR".utf8) else { return false }
        func number(_ i: Int) -> Int { b[i..<i + 4].reduce(0) { $0 << 8 | Int($1) } }
        return (1...4096).contains(number(16)) && (1...4096).contains(number(20))
    }
}
