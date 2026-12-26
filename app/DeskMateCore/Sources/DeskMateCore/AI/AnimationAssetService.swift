import Foundation

/// One rendered layer of one clip.
public struct LayerSheet: Sendable {
    public var info: ClipInfo
    public var color: PixelImage
    /// How much of each recolourable region covers a pixel, in the R, G and B channels.
    public var mask: PixelImage?
    public var tints: [RGB]
    public init(info: ClipInfo, color: PixelImage, mask: PixelImage?, tints: [RGB]) { self.info = info; self.color = color; self.mask = mask; self.tints = tints }
}

/// Which wardrobe layers make up a look, back to front.
public struct WardrobeLayer: Equatable, Sendable {
    public var folder: String
    public var suffix: String         // "" or ".back"
    public var hasMask: Bool
    public var tints: [RGB]

    public static func layers(for a: Appearance) -> [WardrobeLayer] {
        var out: [WardrobeLayer] = []
        let hair = "hair-" + a.hairStyle.rawValue
        if a.hairStyle.hasBackLayer { out.append(.init(folder: hair, suffix: ".back", hasMask: false, tints: [a.hair])) }
        out.append(.init(folder: "base", suffix: "", hasMask: true, tints: [a.skin, a.shoes, a.hair]))
        out.append(.init(folder: "outfit-" + a.outfit.rawValue, suffix: "", hasMask: true, tints: [a.top, a.bottom, a.accent]))
        if a.beard { out.append(.init(folder: "beard", suffix: "", hasMask: false, tints: [a.hair])) }
        if a.hairStyle != .bald { out.append(.init(folder: hair, suffix: "", hasMask: false, tints: [a.hair])) }
        if a.glasses { out.append(.init(folder: "glasses", suffix: "", hasMask: false, tints: [])) }
        return out
    }
}

public enum SpriteCompositor {
    /// Region materials were rendered in this grey (#CCCCCC).
    static let neutral: Float = 0.8

    /// Tints and stacks layers of one clip. All layers share frame count and timing, only their crops differ.
    public static func compose(_ layers: [LayerSheet]) -> (ClipInfo, PixelImage)? {
        guard let first = layers.first?.info, layers.allSatisfy({ $0.info.frames == first.frames && $0.info.columns == first.columns }) else { return nil }
        // Smallest cell that holds every layer, measured from the shared anchor.
        let left = layers.map { Int($0.info.anchorX.rounded()) }.max()!, right = layers.map { $0.info.width - Int($0.info.anchorX.rounded()) }.max()!
        let below = layers.map { Int($0.info.anchorY.rounded()) }.max()!, above = layers.map { $0.info.height - Int($0.info.anchorY.rounded()) }.max()!
        var info = first
        info.width = left + right; info.height = above + below; info.anchorX = Double(left); info.anchorY = Double(below)
        let W = info.width * info.columns, H = info.height * info.rows
        // Premultiplied floats would be simpler but need four times the memory; bytes are accurate enough here.
        var out = [UInt8](repeating: 0, count: W * H * 4)
        let toLinear: [Float] = (0...255).map { pow(Float($0) / 255, 2.2) }

        out.withUnsafeMutableBufferPointer { dst in
            for l in layers {
                let i = l.info, dx = left - Int(i.anchorX.rounded()), dy = above - (i.height - Int(i.anchorY.rounded()))
                let t = l.tints.map { (Float($0.r) / neutral, Float($0.g) / neutral, Float($0.b) / neutral) }
                l.color.data.withUnsafeBufferPointer { src in
                    (l.mask?.data ?? []).withUnsafeBufferPointer { msk in
                        for f in 0..<i.frames {
                            let sc = i.cell(f), dc = info.cell(f)
                            for y in 0..<i.height {
                                var s = ((sc.y + y) * l.color.width + sc.x) * 4, d = ((dc.y + dy + y) * W + dc.x + dx) * 4
                                for _ in 0..<i.width {
                                    let a = src[s + 3]
                                    if a > 0 {
                                        var r = Float(src[s]), g = Float(src[s + 1]), b = Float(src[s + 2])
                                        if !msk.isEmpty, t.count == 3 {
                                            var w0 = toLinear[Int(msk[s])], w1 = toLinear[Int(msk[s + 1])], w2 = toLinear[Int(msk[s + 2])]
                                            let sum = w0 + w1 + w2
                                            if sum > 0.6 { w0 /= sum; w1 /= sum; w2 /= sum }   // edges between two regions
                                            let rest = max(1 - (w0 + w1 + w2), 0)
                                            r *= rest + w0 * t[0].0 + w1 * t[1].0 + w2 * t[2].0
                                            g *= rest + w0 * t[0].1 + w1 * t[1].1 + w2 * t[2].1
                                            b *= rest + w0 * t[0].2 + w1 * t[1].2 + w2 * t[2].2
                                        } else if let c = t.first { r *= c.0; g *= c.1; b *= c.2 }
                                        // Source over destination, straight alpha.
                                        let sa = Float(a) / 255, da = Float(dst[d + 3]) / 255, oa = sa + da * (1 - sa), k = da * (1 - sa)
                                        dst[d] = UInt8(min((r * sa + Float(dst[d]) * k) / oa + 0.5, 255))
                                        dst[d + 1] = UInt8(min((g * sa + Float(dst[d + 1]) * k) / oa + 0.5, 255))
                                        dst[d + 2] = UInt8(min((b * sa + Float(dst[d + 2]) * k) / oa + 0.5, 255))
                                        dst[d + 3] = UInt8(min(oa * 255 + 0.5, 255))
                                    }
                                    s += 4; d += 4
                                }
                            }
                        }
                    }
                }
            }
        }
        return (info, PixelImage(width: W, height: H, data: out)!)
    }
}

/// Reads wardrobe files. The app decodes WebP with ImageIO.
public protocol WardrobeSource: Sendable {
    var clipNames: [String] { get }
    func info(folder: String, clip: String) throws -> ClipInfo
    func image(folder: String, file: String) throws -> PixelImage
}
/// Writes finished sheets. Returns the file extension used.
public protocol SheetWriter: Sendable {
    func write(_ image: PixelImage, clip: String, to folder: URL) throws -> String
}

/// Dresses the shared animated body in a person's look and writes one sprite sheet per clip.
public struct AnimationAssetService: Sendable {
    let source: WardrobeSource, writer: SheetWriter
    public init(source: WardrobeSource, writer: SheetWriter) { self.source = source; self.writer = writer }

    public func composeClip(_ clip: String, _ a: Appearance) throws -> (ClipInfo, PixelImage) {
        let sheets = try WardrobeLayer.layers(for: a).map { l in
            LayerSheet(info: try source.info(folder: l.folder, clip: clip),
                       color: try source.image(folder: l.folder, file: clip + l.suffix),
                       mask: l.hasMask ? try source.image(folder: l.folder, file: clip + ".mask") : nil, tints: l.tints)
        }
        guard let r = SpriteCompositor.compose(sheets) else { throw GenerationError.missingAsset(clip) }
        return r
    }

    /// Builds every clip. A clip that fails stops the whole job, so a character is never saved half finished.
    public func build(_ a: Appearance, into folder: URL, progress: @escaping @Sendable (Double) -> Void) async throws -> (clips: [String: ClipInfo], ext: String) {
        let names = source.clipNames
        guard !names.isEmpty else { throw GenerationError.missingAsset("wardrobe") }
        return try await withThrowingTaskGroup(of: (String, ClipInfo, String).self) { group in
            var next = 0, done = 0, clips: [String: ClipInfo] = [:], ext = "png"
            func add() {
                guard next < names.count else { return }
                let n = names[next]; next += 1
                group.addTask {
                    try Task.checkCancellation()
                    let (info, image) = try composeClip(n, a)
                    return (n, info, try writer.write(image, clip: n, to: folder))
                }
            }
            for _ in 0..<4 { add() }       // a few at a time keeps memory low
            while let (n, info, e) = try await group.next() {
                clips[n] = info; ext = e; done += 1; progress(Double(done) / Double(names.count)); add()
            }
            return (clips, ext)
        }
    }
}
