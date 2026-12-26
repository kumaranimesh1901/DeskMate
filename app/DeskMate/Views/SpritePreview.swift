import AppKit
import SwiftUI
import DeskMateCore

/// Plays one clip in the control panel.
struct SpritePreview: View {
    let sheet: SpriteSheet?
    var playing = true
    /// Points per sheet pixel.
    var scale = 0.5

    var body: some View {
        if let sheet {
            TimelineView(.animation(minimumInterval: 1 / max(sheet.info.fps, 1), paused: !playing)) { t in
                let i = sheet.info, n = max(i.frames, 1)
                let k = playing ? Int(t.date.timeIntervalSinceReferenceDate * max(i.fps, 1)) % n : 0
                if let cg = sheet.picture(k) {
                    Image(decorative: cg, scale: 1).resizable().interpolation(.high)
                        .frame(width: Double(i.width) * scale, height: Double(i.height) * scale)
                }
            }
        } else {
            Image(systemName: "questionmark.square.dashed").font(.largeTitle).foregroundStyle(.tertiary)
        }
    }
}

/// Loads a character's clip once and plays it.
struct CharacterPreview: View {
    @Environment(AppModel.self) private var model
    let character: DeskCharacter
    var clip = "idle"
    var playing = true
    var scale = 0.5
    @State private var sheet: SpriteSheet?

    var body: some View {
        SpritePreview(sheet: sheet, playing: playing && model.isPanelOpen, scale: scale)
            .task(id: character.id + clip) {
                sheet = SpriteSheetCache(folder: model.folder(of: character), character: character, limit: 1).sheet(clip)
            }
    }
}

extension Color {
    init(_ c: RGB) { self.init(.sRGB, red: c.r, green: c.g, blue: c.b, opacity: 1) }
    init(accent hex: String) { self.init(RGB(hex: hex) ?? RGB(0.5, 0.5, 0.6)) }
}
extension RGB {
    init(_ c: Color) {
        let n = NSColor(c).usingColorSpace(.sRGB) ?? .gray
        self.init(n.redComponent, n.greenComponent, n.blueComponent)
    }
}
