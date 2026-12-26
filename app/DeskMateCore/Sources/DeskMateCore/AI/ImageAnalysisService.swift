import Foundation
#if canImport(CoreGraphics)
import CoreGraphics      // CGPoint and CGRect members; on Linux they come with Foundation
#endif

/// What a photo tells us, and what it does not.
public struct PhotoReading: Equatable, Sendable {
    public enum Source: String, Sendable { case onDevice, claude }
    public var appearance: Appearance
    public var source: Source
    /// Plain sentences for the person: guesses, missing parts, fallbacks.
    public var notes: [String]
    public init(appearance: Appearance, source: Source, notes: [String]) { self.appearance = appearance; self.source = source; self.notes = notes }
}

/// The parts of a photo found by the platform's vision framework.
public struct PhotoLandmarks: Sendable {
    /// Face box in pixels, origin at the top left, from the eyebrows to the chin.
    public var face: CGRect
    /// One byte per pixel, above 127 where the person is. Nil when segmentation is not available.
    public var personMask: [UInt8]?
    public init(face: CGRect, personMask: [UInt8]?) { self.face = face; self.personMask = personMask }
}

/// Reads colours and hair length from the pixels around a face. Runs on the Mac, nothing is uploaded.
public enum OnDeviceAppearanceReader {
    public static func read(_ image: PixelImage, _ marks: PhotoLandmarks) -> PhotoReading {
        let f = marks.face, w = Double(f.width), h = Double(f.height), x0 = Double(f.minX), y0 = Double(f.minY)
        var notes: [String] = []
        let mask = marks.personMask.flatMap { $0.count == image.width * image.height ? $0 : nil }

        /// Samples a box given in face units: (0,0) is the top left of the face, (1,1) the chin line.
        func samples(_ x: ClosedRange<Double>, _ y: ClosedRange<Double>, where keep: (RGB) -> Bool = { _ in true }) -> (colors: [RGB], coverage: Double) {
            let xs = Int(x0 + x.lowerBound * w)...max(Int(x0 + x.upperBound * w), Int(x0 + x.lowerBound * w))
            let ys = Int(y0 + y.lowerBound * h)...max(Int(y0 + y.upperBound * h), Int(y0 + y.lowerBound * h))
            let step = max(1, Int((Double(xs.count * ys.count) / 4000).squareRoot()))
            var out: [RGB] = [], seen = 0
            for py in stride(from: ys.lowerBound, through: ys.upperBound, by: step) where py >= 0 && py < image.height {
                for px in stride(from: xs.lowerBound, through: xs.upperBound, by: step) where px >= 0 && px < image.width {
                    seen += 1
                    if let m = mask, m[py * image.width + px] < 128 { continue }
                    let c = image.color(px, py); if keep(c) { out.append(c) }
                }
            }
            return (out, seen == 0 ? 0 : Double(out.count) / Double(seen))
        }

        // Skin: cheeks and nose bridge. The median ignores shine and shadow.
        let cheeks = samples(0.18...0.38, 0.50...0.68).colors + samples(0.62...0.82, 0.50...0.68).colors
        let skin = median(cheeks) ?? Appearance.placeholder.skin

        // Hair: above and beside the forehead, unlike skin.
        let notSkin: (RGB) -> Bool = { $0.distance(skin) > 0.13 }
        let crown = samples(0.10...0.90, -0.50 ... -0.12, where: notSkin)
        let temples = samples(-0.16 ... -0.02, -0.10...0.30, where: notSkin).colors + samples(1.02...1.16, -0.10...0.30, where: notSkin).colors
        var hair = dominant(crown.colors + temples) ?? RGB(0.2, 0.15, 0.13)
        var style = HairStyle.short
        if mask == nil { notes.append("I could not separate the person from the background, so the colours may be off.") }
        if crown.coverage < 0.12 {
            style = .buzz; hair = dominant(crown.colors) ?? RGB(skin.r * 0.45, skin.g * 0.42, skin.b * 0.42)
        } else {
            let isHair: (RGB) -> Bool = { $0.distance(hair) < 0.15 }
            func side(_ y: ClosedRange<Double>) -> Double {
                max(samples(-0.30 ... -0.02, y, where: isHair).coverage, samples(1.02...1.30, y, where: isHair).coverage)
            }
            if side(1.10...1.55) > 0.30 { style = .long } else if side(0.62...0.95) > 0.32 { style = .bob }
        }

        // Clothes: the torso, without skin and hair.
        let cloth: (RGB) -> Bool = { $0.distance(skin) > 0.10 && (style == .short || $0.distance(hair) > 0.08) }
        let torso = samples(-0.25...1.25, 1.55...2.7, where: cloth)
        var top = Appearance.placeholder.top
        if let c = dominant(torso.colors), torso.colors.count > 40 { top = c } else { notes.append("I could not see the top clearly, so I picked a colour.") }
        let legs = samples(-0.15...1.15, 4.3...5.6, where: { $0.distance(skin) > 0.10 })
        var bottom = Appearance.placeholder.bottom
        if let c = dominant(legs.colors), legs.colors.count > 60, legs.coverage > 0.2 { bottom = c } else { notes.append("The photo does not show the legs, so I picked neutral trousers.") }

        // Beard: the chin is clearly darker than the cheeks and close to the hair colour.
        let chin = median(samples(0.34...0.66, 0.84...0.97).colors) ?? skin
        let beard = skin.luminance - chin.luminance > 0.14 && chin.distance(hair) < chin.distance(skin)

        notes.append("Clothing type and glasses are guesses. Check them below.")
        let a = Appearance(skin: skin, hair: hair, hairStyle: style, outfit: .hoodie, top: top, bottom: bottom,
                           shoes: Appearance.placeholder.shoes, accent: accent(for: top), glasses: false, beard: beard)
        return PhotoReading(appearance: a, source: .onDevice, notes: notes)
    }

    static func accent(for c: RGB) -> RGB { c.luminance > 0.6 ? RGB(0.25, 0.27, 0.33) : RGB(0.97, 0.96, 0.93) }

    static func median(_ c: [RGB]) -> RGB? {
        guard !c.isEmpty else { return nil }
        // Average of the middle fifth by brightness.
        let s = c.sorted { $0.luminance < $1.luminance }
        return mean(Array(s[(s.count * 2 / 5)...min(s.count * 3 / 5, s.count - 1)]))
    }
    static func mean(_ c: [RGB]) -> RGB {
        let n = Double(c.count); return RGB(c.reduce(0) { $0 + $1.r } / n, c.reduce(0) { $0 + $1.g } / n, c.reduce(0) { $0 + $1.b } / n)
    }
    /// The most common colour, found by coarse binning and then averaging the winner's neighbourhood.
    static func dominant(_ c: [RGB]) -> RGB? {
        guard !c.isEmpty else { return nil }
        var bins: [Int: Int] = [:]
        func key(_ v: RGB) -> Int { Int(v.r * 7.99) << 6 | Int(v.g * 7.99) << 3 | Int(v.b * 7.99) }
        for v in c { bins[key(v), default: 0] += 1 }
        let best = bins.max { ($0.value, $1.key) < ($1.value, $0.key) }!.key
        let center = mean(c.filter { key($0) == best })
        let near = c.filter { $0.distance(center) < 0.10 }
        return near.isEmpty ? center : mean(near)
    }
}
