import AppKit
import CoreVideo
import ImageIO
import UniformTypeIdentifiers
import Vision
import DeskMateCore

/// A photo prepared for analysis: upright, at most 1024 pixels, without its metadata.
struct PreparedPhoto: @unchecked Sendable {      // CGImage is immutable
    var image: CGImage
    var jpeg: Data
    static let types: [UTType] = [.jpeg, .png, .webP]

    init(url: URL) throws {
        let access = url.startAccessingSecurityScopedResource()
        defer { if access { url.stopAccessingSecurityScopedResource() } }
        // The thumbnail call reads huge photos cheaply and applies the camera orientation.
        let options: [CFString: Any] = [kCGImageSourceCreateThumbnailFromImageAlways: true, kCGImageSourceCreateThumbnailWithTransform: true, kCGImageSourceThumbnailMaxPixelSize: 1024]
        guard let s = CGImageSourceCreateWithURL(url as CFURL, nil), let id = CGImageSourceGetType(s) as String?, let t = UTType(id), Self.types.contains(where: { t.conforms(to: $0) }),
              let i = CGImageSourceCreateThumbnailAtIndex(s, 0, options as CFDictionary), let j = ImageFiles.encode(i, .jpeg, quality: 0.88) else { throw GenerationError.unreadableImage }
        image = i; jpeg = j
    }

    /// Finds the face and the person's outline with Apple's Vision framework, then reads the colours.
    func readOnDevice() throws -> PhotoReading {
        guard let b = ImageFiles.draw(image), let pixels = ImageFiles.pixels(b) else { throw GenerationError.unreadableImage }
        let faces = VNDetectFaceRectanglesRequest(), person = VNGeneratePersonSegmentationRequest()
        person.qualityLevel = .accurate
        person.outputPixelFormat = kCVPixelFormatType_OneComponent8
        let handler = VNImageRequestHandler(cgImage: image, options: [:])
        try handler.perform([faces])
        guard let face = faces.results?.max(by: { $0.boundingBox.width < $1.boundingBox.width }) else { throw GenerationError.noFace }
        try? handler.perform([person])          // the reader copes without a mask and says so
        let w = CGFloat(pixels.width), h = CGFloat(pixels.height), f = face.boundingBox
        let box = CGRect(x: f.minX * w, y: (1 - f.maxY) * h, width: f.width * w, height: f.height * h)
        return OnDeviceAppearanceReader.read(pixels, PhotoLandmarks(face: box, personMask: person.results?.first.flatMap { Self.mask($0.pixelBuffer, pixels.width, pixels.height) }))
    }

    /// Resizes the segmentation mask to the photo.
    private static func mask(_ b: CVPixelBuffer, _ w: Int, _ h: Int) -> [UInt8]? {
        CVPixelBufferLockBaseAddress(b, .readOnly)
        defer { CVPixelBufferUnlockBaseAddress(b, .readOnly) }
        guard let p = CVPixelBufferGetBaseAddress(b)?.assumingMemoryBound(to: UInt8.self) else { return nil }
        let mw = CVPixelBufferGetWidth(b), mh = CVPixelBufferGetHeight(b), row = CVPixelBufferGetBytesPerRow(b)
        var out = [UInt8](repeating: 0, count: w * h)
        for y in 0..<h { for x in 0..<w { out[y * w + x] = p[y * mh / h * row + x * mw / w] } }
        return out
    }
}
