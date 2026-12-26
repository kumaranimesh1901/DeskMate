import AppKit
import ImageIO
import Accelerate
import UniformTypeIdentifiers
import DeskMateCore

/// Conversions between image files, CoreGraphics and plain pixels.
enum ImageFiles {
    struct Bitmap { var width: Int, height: Int; var context: CGContext? }

    static func context(_ w: Int, _ h: Int) -> CGContext? {
        CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w * 4, space: CGColorSpace(name: CGColorSpace.sRGB)!,
                  bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    }

    /// Decodes to premultiplied RGBA in sRGB.
    static func decode(_ url: URL) -> Bitmap? {
        guard let s = CGImageSourceCreateWithURL(url as CFURL, nil), let i = CGImageSourceCreateImageAtIndex(s, 0, nil) else { return nil }
        return draw(i)
    }
    static func draw(_ i: CGImage) -> Bitmap? {
        guard let c = context(i.width, i.height) else { return nil }
        c.setBlendMode(.copy)
        c.draw(i, in: CGRect(x: 0, y: 0, width: i.width, height: i.height))
        return Bitmap(width: i.width, height: i.height, context: c)
    }

    static func pixels(_ b: Bitmap) -> PixelImage? {
        guard let c = b.context, let p = c.data else { return nil }
        var src = vImage_Buffer(data: p, height: vImagePixelCount(b.height), width: vImagePixelCount(b.width), rowBytes: c.bytesPerRow)
        var out = [UInt8](repeating: 0, count: b.width * b.height * 4)
        let err = out.withUnsafeMutableBytes { m -> vImage_Error in
            var dst = vImage_Buffer(data: m.baseAddress, height: vImagePixelCount(b.height), width: vImagePixelCount(b.width), rowBytes: b.width * 4)
            return vImageUnpremultiplyData_RGBA8888(&src, &dst, vImage_Flags(kvImageNoFlags))
        }
        return err == kvImageNoError ? PixelImage(width: b.width, height: b.height, data: out) : nil
    }

    static func image(_ p: PixelImage) -> CGImage? {
        guard let c = context(p.width, p.height), let d = c.data else { return nil }
        var pixels = p.data
        let err = pixels.withUnsafeMutableBytes { m -> vImage_Error in
            var src = vImage_Buffer(data: m.baseAddress, height: vImagePixelCount(p.height), width: vImagePixelCount(p.width), rowBytes: p.width * 4)
            var dst = vImage_Buffer(data: d, height: vImagePixelCount(p.height), width: vImagePixelCount(p.width), rowBytes: c.bytesPerRow)
            return vImagePremultiplyData_RGBA8888(&src, &dst, vImage_Flags(kvImageNoFlags))
        }
        return err == kvImageNoError ? c.makeImage() : nil
    }

    static func encode(_ i: CGImage, _ type: UTType, quality: Double) -> Data? {
        let d = NSMutableData()
        guard let dst = CGImageDestinationCreateWithData(d, type.identifier as CFString, 1, nil) else { return nil }
        CGImageDestinationAddImage(dst, i, [kCGImageDestinationLossyCompressionQuality: quality] as CFDictionary)
        return CGImageDestinationFinalize(dst) ? d as Data : nil
    }
}

/// Reads the wardrobe layers shipped inside the app.
struct BundledWardrobe: WardrobeSource {
    let root: URL
    private let infos: [String: [String: ClipInfo]]

    init(root: URL = AppPaths.wardrobe) {
        self.root = root
        let folders = (try? FileManager.default.contentsOfDirectory(at: root, includingPropertiesForKeys: nil)) ?? []
        infos = Dictionary(uniqueKeysWithValues: folders.compactMap { f in
            (try? Data(contentsOf: f.appendingPathComponent("clips.json"))).flatMap { try? JSONDecoder().decode([String: ClipInfo].self, from: $0) }.map { (f.lastPathComponent, $0) }
        })
    }

    var clipNames: [String] { (infos["base"] ?? [:]).keys.sorted() }

    func info(folder: String, clip: String) throws -> ClipInfo {
        guard let i = infos[folder]?[clip] else { throw GenerationError.missingAsset("\(folder)/\(clip)") }
        return i
    }
    func image(folder: String, file: String) throws -> PixelImage {
        let url = root.appendingPathComponent("\(folder)/\(file).webp")
        guard let b = ImageFiles.decode(url), let p = ImageFiles.pixels(b) else { throw GenerationError.missingAsset("\(folder)/\(file).webp") }
        return p
    }
}

/// Writes HEIC with transparency, about a tenth of the size of PNG.
struct HEICSheetWriter: SheetWriter {
    func write(_ image: PixelImage, clip: String, to folder: URL) throws -> String {
        guard let cg = ImageFiles.image(image), let data = ImageFiles.encode(cg, .heic, quality: 0.9) else { throw GenerationError.cannotWrite("\(clip) could not be encoded") }
        do { try data.write(to: folder.appendingPathComponent("\(clip).heic")) } catch { throw GenerationError.cannotWrite(error.localizedDescription) }
        return "heic"
    }
}
