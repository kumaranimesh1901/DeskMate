import Foundation
#if canImport(ImageIO)
import CoreGraphics
import ImageIO
#endif

/// Everything that is checked before a photo reaches the system's image code. A photo can come from anywhere.
public enum PhotoIntake {
    public static let maxBytes = 60 << 20, maxPixels = 120_000_000, maxSide = 30_000
    public enum Format: String, Sendable { case jpeg = "public.jpeg", png = "public.png", webP = "org.webmproject.webp" }

    /// Decided by the content. The file name proves nothing.
    public static func format(of d: Data) -> Format? {
        let b = [UInt8](d.prefix(12))
        if b.starts(with: [0xFF, 0xD8, 0xFF]) { return .jpeg }
        if b.starts(with: [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) { return .png }
        if b.count == 12, b.starts(with: Array("RIFF".utf8)), b.suffix(4) == Array("WEBP".utf8)[...] { return .webP }
        return nil
    }

    /// Reads a photo once, so that the checked bytes are the decoded bytes.
    public static func read(_ url: URL) throws -> Data {
        let file = url.resolvingSymlinksInPath()
        guard file.isFileURL, let a = try? FileManager.default.attributesOfItem(atPath: file.path), a[.type] as? FileAttributeType == .typeRegular,
              let h = try? FileHandle(forReadingFrom: file) else { throw GenerationError.unreadableImage }
        defer { try? h.close() }
        guard (a[.size] as? NSNumber)?.intValue ?? .max <= maxBytes else { throw GenerationError.imageTooLarge }
        guard let d = try? h.read(upToCount: maxBytes + 1), format(of: d) != nil else { throw GenerationError.unreadableImage }
        guard d.count <= maxBytes else { throw GenerationError.imageTooLarge }
        return d
    }

    public static func check(width: Int, height: Int) throws {
        guard width > 0, height > 0 else { throw GenerationError.unreadableImage }
        guard width <= maxSide, height <= maxSide, width * height <= maxPixels else { throw GenerationError.imageTooLarge }
    }

    #if canImport(ImageIO)
    /// An upright copy of at most 1024 pixels, and the same as a JPEG. Location and camera data are left behind.
    public static func prepare(_ data: Data) throws -> (image: CGImage, jpeg: Data) {
        let thumbnail: [CFString: Any] = [kCGImageSourceCreateThumbnailFromImageAlways: true, kCGImageSourceCreateThumbnailWithTransform: true, kCGImageSourceThumbnailMaxPixelSize: 1024]
        guard let format = format(of: data), let s = CGImageSourceCreateWithData(data as CFData, [kCGImageSourceShouldCache: false] as CFDictionary),
              CGImageSourceGetType(s) as String? == format.rawValue,
              let p = CGImageSourceCopyPropertiesAtIndex(s, 0, nil) as? [CFString: Any],
              let w = (p[kCGImagePropertyPixelWidth] as? NSNumber)?.intValue, let h = (p[kCGImagePropertyPixelHeight] as? NSNumber)?.intValue else { throw GenerationError.unreadableImage }
        try check(width: w, height: h)          // read from the header, before anything is decoded
        let out = NSMutableData()
        guard let image = CGImageSourceCreateThumbnailAtIndex(s, 0, thumbnail as CFDictionary),
              let d = CGImageDestinationCreateWithData(out, Format.jpeg.rawValue as CFString, 1, nil) else { throw GenerationError.unreadableImage }
        CGImageDestinationAddImage(d, image, [kCGImageDestinationLossyCompressionQuality: 0.88] as CFDictionary)
        guard CGImageDestinationFinalize(d) else { throw GenerationError.unreadableImage }
        return (image, out as Data)
    }
    #endif
}
