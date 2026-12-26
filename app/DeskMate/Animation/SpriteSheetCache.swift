import AppKit
import SpriteKit
import ImageIO
import DeskMateCore

/// A decoded sprite sheet.
final class SpriteSheet {
    let info: ClipInfo
    let image: CGImage
    private let alpha: [UInt8]             // one byte per 4x4 pixels, for hit tests
    private let alphaWidth: Int
    private lazy var texture: SKTexture = { let t = SKTexture(cgImage: image); t.filteringMode = .linear; return t }()
    private var frames: [Int: SKTexture] = [:]

    convenience init?(url: URL, info: ClipInfo) {
        guard let b = ImageFiles.decode(url) else { return nil }
        self.init(bitmap: b, info: info)
    }
    convenience init?(pixels: PixelImage, info: ClipInfo) {
        guard let i = ImageFiles.image(pixels), let b = ImageFiles.draw(i) else { return nil }
        self.init(bitmap: b, info: info)
    }

    init?(bitmap: ImageFiles.Bitmap, info: ClipInfo) {
        guard let ctx = bitmap.context, let image = ctx.makeImage(),
              bitmap.width >= info.width * info.columns, bitmap.height >= info.height * info.rows else { return nil }
        self.info = info; self.image = image
        alphaWidth = bitmap.width / 4
        var a = [UInt8](repeating: 0, count: alphaWidth * (bitmap.height / 4))
        if let p = ctx.data?.assumingMemoryBound(to: UInt8.self) {
            for y in 0..<bitmap.height / 4 { for x in 0..<alphaWidth { a[y * alphaWidth + x] = p[y * 4 * ctx.bytesPerRow + x * 16 + 3] } }
        }
        alpha = a
    }

    func frame(_ i: Int) -> SKTexture {
        if let t = frames[i] { return t }
        let c = info.cell(i), W = CGFloat(image.width), H = CGFloat(image.height)
        // Texture space starts at the bottom left.
        let r = CGRect(x: CGFloat(c.x) / W, y: 1 - CGFloat(c.y + info.height) / H, width: CGFloat(info.width) / W, height: CGFloat(info.height) / H)
        let t = SKTexture(rect: r, in: texture)
        frames[i] = t
        return t
    }

    func picture(_ i: Int) -> CGImage? {
        let c = info.cell(i)
        return image.cropping(to: CGRect(x: c.x, y: c.y, width: info.width, height: info.height))
    }

    /// x, y in cell pixels from the top left.
    func isOpaque(frame i: Int, x: Int, y: Int) -> Bool {
        guard x >= 0, y >= 0, x < info.width, y < info.height else { return false }
        let c = info.cell(i), k = (c.y + y) / 4 * alphaWidth + (c.x + x) / 4
        return k < alpha.count && alpha[k] > 40
    }
}

/// Keeps the few most recently used sheets of one character in memory. All of them together would take over 100 MB.
final class SpriteSheetCache {
    let folder: URL, character: DeskCharacter
    private var sheets: [(name: String, sheet: SpriteSheet)] = []
    private let limit: Int

    init(folder: URL, character: DeskCharacter, limit: Int = 5) { self.folder = folder; self.character = character; self.limit = limit }

    func sheet(_ clip: String) -> SpriteSheet? {
        if let i = sheets.firstIndex(where: { $0.name == clip }) {
            if i > 0 { sheets.insert(sheets.remove(at: i), at: 0) }
            return sheets[0].sheet
        }
        guard let info = character.clips[clip], let s = SpriteSheet(url: folder.appendingPathComponent("\(clip).\(character.sheetExtension)"), info: info) else { return nil }
        sheets.insert((clip, s), at: 0)
        if sheets.count > limit { sheets.removeLast() }
        return s
    }
}
