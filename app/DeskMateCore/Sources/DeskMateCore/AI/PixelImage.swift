import Foundation

/// Plain RGBA pixels, 8 bits, straight alpha, top row first. Lets the image code run without CoreGraphics.
public struct PixelImage: Equatable, Sendable {
    public let width: Int, height: Int
    public var data: [UInt8]

    public init(width: Int, height: Int) { self.width = width; self.height = height; data = .init(repeating: 0, count: width * height * 4) }
    public init?(width: Int, height: Int, data: [UInt8]) {
        guard width > 0, height > 0, data.count == width * height * 4 else { return nil }
        self.width = width; self.height = height; self.data = data
    }

    public func color(_ x: Int, _ y: Int) -> RGB {
        let i = (y * width + x) * 4
        return RGB(Double(data[i]) / 255, Double(data[i + 1]) / 255, Double(data[i + 2]) / 255)
    }
}
