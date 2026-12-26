import Foundation

public struct RGB: Codable, Equatable, Hashable, Sendable {
    public var r: Double, g: Double, b: Double      // 0...1, sRGB
    public init(_ r: Double, _ g: Double, _ b: Double) { self.r = r; self.g = g; self.b = b }

    public init?(hex: String) {
        let h = hex.hasPrefix("#") ? String(hex.dropFirst()) : hex
        guard h.count == 6, let v = UInt32(h, radix: 16) else { return nil }
        self.init(Double(v >> 16 & 255) / 255, Double(v >> 8 & 255) / 255, Double(v & 255) / 255)
    }

    public var hex: String {
        func c(_ x: Double) -> Int { Int((min(max(x, 0), 1) * 255).rounded()) }
        return String(format: "#%02X%02X%02X", c(r), c(g), c(b))
    }

    public var luminance: Double { 0.2126 * r + 0.7152 * g + 0.0722 * b }
    public func distance(_ o: RGB) -> Double { (((r - o.r) * (r - o.r) + (g - o.g) * (g - o.g) + (b - o.b) * (b - o.b)) / 3).squareRoot() }

    public init(from decoder: Decoder) throws {
        let s = try decoder.singleValueContainer().decode(String.self)
        guard let v = RGB(hex: s) else { throw DecodingError.dataCorrupted(.init(codingPath: decoder.codingPath, debugDescription: "Not a hex colour: \(s)")) }
        self = v
    }
    public func encode(to encoder: Encoder) throws { var c = encoder.singleValueContainer(); try c.encode(hex) }
}

public enum HairStyle: String, Codable, CaseIterable, Sendable {
    case bald, buzz, short, messy, swept, curly, bob, long, ponytail
    public var label: String { rawValue.capitalized }
    /// Long styles have a second layer behind the body.
    public var hasBackLayer: Bool { self == .bob || self == .long || self == .ponytail }
}

public enum Outfit: String, Codable, CaseIterable, Sendable {
    case hoodie, tee, jacket, dress, shorts
    public var label: String {
        switch self {
        case .hoodie: return "Hoodie and trousers"
        case .tee: return "T-shirt and trousers"
        case .jacket: return "Open jacket"
        case .dress: return "Sweater and skirt"
        case .shorts: return "T-shirt and shorts"
        }
    }
}

/// A person's look, reduced to what the DeskMate wardrobe can show.
public struct Appearance: Codable, Equatable, Sendable {
    public var skin: RGB
    public var hair: RGB
    public var hairStyle: HairStyle
    public var outfit: Outfit
    public var top: RGB
    public var bottom: RGB
    public var shoes: RGB
    public var accent: RGB
    public var glasses: Bool
    public var beard: Bool

    public init(skin: RGB, hair: RGB, hairStyle: HairStyle, outfit: Outfit, top: RGB, bottom: RGB, shoes: RGB, accent: RGB, glasses: Bool = false, beard: Bool = false) {
        self.skin = skin; self.hair = hair; self.hairStyle = hairStyle; self.outfit = outfit
        self.top = top; self.bottom = bottom; self.shoes = shoes; self.accent = accent; self.glasses = glasses; self.beard = beard
    }

    public static let placeholder = Appearance(
        skin: RGB(hex: "E6B899")!, hair: RGB(hex: "2E211C")!, hairStyle: .short, outfit: .hoodie,
        top: RGB(hex: "406B8F")!, bottom: RGB(hex: "333D52")!, shoes: RGB(hex: "F0F0F0")!, accent: RGB(1, 1, 1))
}
