import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif

/// Asks Claude to describe hairstyle, clothes and colours. Optional; the photo leaves the Mac only when this is on.
/// Swift has no official Anthropic SDK, so this talks to the Messages API directly.
public struct ClaudeAppearanceService: Sendable {
    static let host = "api.anthropic.com"
    let transport: HTTPTransport, key: String, model: String
    public init(transport: HTTPTransport, key: String, model: String) { self.transport = transport; self.key = key; self.model = model }

    struct Answer: Decodable {
        var person_visible: Bool
        var skin_hex, hair_hex, top_hex, bottom_hex, shoes_hex, accent_hex: String
        var hair_style: HairStyle
        var outfit: Outfit
        var glasses, beard, bottom_visible: Bool
    }

    static let prompt = """
    This photo will be turned into a small cartoon desktop character. Describe only what is visible about the main person's look, \
    so that the character resembles them. Do not identify the person.
    Give colours as #RRGGBB, corrected for the photo's lighting, as they would look in neutral daylight. \
    For anything not visible, choose a plausible neutral colour that goes with the rest.
    Pick the closest hair_style: bald, buzz, short, messy (tousled or spiky), swept (side part or long fringe), curly, bob (chin length), long, ponytail.
    Pick the closest outfit: hoodie, tee (T-shirt or shirt with trousers), jacket (open jacket, blazer or cardigan), dress (dress or skirt), shorts.
    accent is a small detail such as a print, drawstring or the shirt under a jacket.
    If no person is visible, set person_visible to false.
    """

    static let schema: [String: Any] = {
        let color: [String: Any] = ["type": "string", "description": "#RRGGBB"], bool: [String: Any] = ["type": "boolean"]
        let props: [String: Any] = [
            "person_visible": bool, "skin_hex": color, "hair_hex": color, "top_hex": color, "bottom_hex": color, "shoes_hex": color, "accent_hex": color,
            "hair_style": ["type": "string", "enum": HairStyle.allCases.map(\.rawValue)], "outfit": ["type": "string", "enum": Outfit.allCases.map(\.rawValue)],
            "glasses": bool, "beard": bool, "bottom_visible": bool,
        ]
        return ["type": "object", "properties": props, "required": props.keys.sorted(), "additionalProperties": false]
    }()

    func request(jpeg: Data) throws -> URLRequest {
        var r = URLRequest(url: URL(string: "https://\(Self.host)/v1/messages")!, timeoutInterval: 120)
        r.httpMethod = "POST"
        r.setValue("application/json", forHTTPHeaderField: "content-type")
        r.setValue(key, forHTTPHeaderField: "x-api-key")
        r.setValue("2026-10-21", forHTTPHeaderField: "anthropic-version")
        r.setValue("server-side-fallback-2026-07-01", forHTTPHeaderField: "anthropic-beta")
        r.httpBody = try JSONSerialization.data(withJSONObject: [
            "model": model, "max_tokens": 16000, "fallbacks": "default",
            "output_config": ["effort": "low", "format": ["type": "json_schema", "schema": Self.schema] as [String: Any]] as [String: Any],
            "messages": [["role": "user", "content": [
                ["type": "image", "source": ["type": "base64", "media_type": "image/jpeg", "data": jpeg.base64EncodedString()]] as [String: Any],
                ["type": "text", "text": Self.prompt],
            ]] as [String: Any]],
        ] as [String: Any])
        return r
    }

    public func read(jpeg: Data) async throws -> PhotoReading {
        guard !key.isEmpty else { throw GenerationError.missingKey("Claude") }
        let (data, status) = try await transport.send(request(jpeg: jpeg))
        guard status == 200 else { throw serviceError("Claude", data, status) }
        return try Self.parse(data)
    }

    static func parse(_ data: Data) throws -> PhotoReading {
        guard let o = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] else { throw GenerationError.badResponse("Claude") }
        // The stop reason comes first: a declined or cut off answer can still contain text.
        switch o["stop_reason"] as? String {
        case "end_turn": break
        case "refusal": throw GenerationError.declined("Claude")
        default: throw GenerationError.badResponse("Claude")
        }
        let text = (o["content"] as? [[String: Any]] ?? []).filter { $0["type"] as? String == "text" }.compactMap { $0["text"] as? String }.joined()
        guard let a = try? JSONDecoder().decode(Answer.self, from: Data(text.utf8)) else { throw GenerationError.badResponse("Claude") }
        guard a.person_visible else { throw GenerationError.noFace }
        guard let skin = RGB(hex: a.skin_hex), let hair = RGB(hex: a.hair_hex), let top = RGB(hex: a.top_hex), let bottom = RGB(hex: a.bottom_hex),
              let shoes = RGB(hex: a.shoes_hex), let accent = RGB(hex: a.accent_hex) else { throw GenerationError.badResponse("Claude") }
        return PhotoReading(
            appearance: Appearance(skin: skin, hair: hair, hairStyle: a.hair_style, outfit: a.outfit, top: top, bottom: bottom, shoes: shoes, accent: accent, glasses: a.glasses, beard: a.beard),
            source: .claude, notes: a.bottom_visible ? [] : ["The photo does not show the legs, so their colour is a guess."])
    }
}
