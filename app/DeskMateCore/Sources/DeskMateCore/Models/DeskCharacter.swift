import Foundation

/// Geometry and timing of one sprite sheet. Pixels are sheet pixels, 2 per point at size 1.
public struct ClipInfo: Codable, Equatable, Sendable {
    public var name: String
    public var fps: Double
    public var loop: Bool
    public var width: Int
    public var height: Int
    public var columns: Int
    public var frames: Int
    /// The point between the feet, from the left and from the bottom of a cell.
    public var anchorX: Double
    public var anchorY: Double

    public init(name: String, fps: Double, loop: Bool, width: Int, height: Int, columns: Int, frames: Int, anchorX: Double, anchorY: Double) {
        self.name = name; self.fps = fps; self.loop = loop; self.width = width; self.height = height
        self.columns = columns; self.frames = frames; self.anchorX = anchorX; self.anchorY = anchorY
    }

    public var rows: Int { (frames + columns - 1) / max(columns, 1) }
    /// Cell origin in sheet pixels, measured from the top left.
    public func cell(_ index: Int) -> (x: Int, y: Int) {
        let i = min(max(index, 0), max(frames - 1, 0))
        return ((i % max(columns, 1)) * width, (i / max(columns, 1)) * height)
    }
    /// Whether the numbers can be used without overflowing or asking for absurd amounts of memory.
    var isSane: Bool {
        (1...2048).contains(width) && (1...2048).contains(height) && (1...64).contains(columns) && (1...512).contains(frames)
            && (0...240).contains(fps) && (-4096...4096).contains(anchorX) && (-4096...4096).contains(anchorY)
    }
    public var duration: Double { fps > 0 ? Double(frames) / fps : 0 }
}

/// Speeds at which the feet do not slide, in points per second at size 1.
public struct Locomotion: Codable, Equatable, Sendable {
    public var walk: Double
    public var run: Double
    public init(walk: Double, run: Double) { self.walk = walk; self.run = run }
}

public struct DeskCharacter: Codable, Identifiable, Equatable, Sendable {
    public enum Kind: String, Codable, Sendable { case builtIn, custom }

    public var id: String
    public var name: String
    public var tagline: String
    public var kind: Kind
    public var accentHex: String
    public var personality: Personality
    public var locomotion: Locomotion
    /// Clips whose posture differs from the usual one, such as a dog that eats standing up.
    public var postures: [AnimationState: Posture]
    public var clips: [String: ClipInfo]
    public var sheetExtension: String
    /// Drawn height of the standing body in points at size 1. Used to place speech bubbles.
    public var height: Double
    /// Only for characters made from a photo.
    public var appearance: Appearance?
    public var createdAt: Date?

    public init(id: String, name: String, tagline: String, kind: Kind, accentHex: String, personality: Personality, locomotion: Locomotion,
                postures: [AnimationState: Posture] = [:], clips: [String: ClipInfo] = [:], sheetExtension: String = "webp",
                height: Double = 118, appearance: Appearance? = nil, createdAt: Date? = nil) {
        self.id = id; self.name = name; self.tagline = tagline; self.kind = kind; self.accentHex = accentHex
        self.personality = personality; self.locomotion = locomotion; self.postures = postures; self.clips = clips
        self.sheetExtension = sheetExtension; self.height = height; self.appearance = appearance; self.createdAt = createdAt
    }

    public func supports(_ state: AnimationState) -> Bool { clips[state.clip] != nil }
    public func posture(for state: AnimationState) -> Posture { postures[state] ?? state.defaultPosture }
}
