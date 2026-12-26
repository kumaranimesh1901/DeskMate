import AppKit
import SwiftUI
import UniformTypeIdentifiers
import DeskMateCore

struct CharacterCreationView: View {
    @Environment(AppModel.self) private var model
    @Bindable var creation: CreationModel
    @State private var isTargeted = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 18) {
                if let e = creation.error {
                    Label(e, systemImage: "exclamationmark.triangle.fill").foregroundStyle(.orange)
                        .frame(maxWidth: .infinity, alignment: .leading).padding(12).background(.orange.opacity(0.12), in: RoundedRectangle(cornerRadius: 12))
                }
                switch creation.stage {
                case .empty: dropZone
                case .reading: progress("Reading the photo", nil)
                case .editing: editor
                case .generating(let step, let x): progress(step, x > 0 ? x : nil)
                case .review(let d): DraftReview(creation: creation, draft: d)
                }
            }
            .frame(maxWidth: .infinity)
        }
        .contentMargins(24, for: .scrollContent)
        .dropDestination(for: URL.self) { urls, _ in
            guard let u = urls.first else { return false }
            creation.load(u); return true
        } isTargeted: { isTargeted = $0 }
    }

    private var dropZone: some View {
        VStack(spacing: 14) {
            Image(systemName: "person.crop.rectangle.badge.plus").font(.system(size: 46)).foregroundStyle(.tint)
            Text("Create Your Own Character").font(.title2.bold())
            Text("Drop a photo here, or choose one. JPG, PNG or WEBP. One person with a clearly visible face works best.")
                .multilineTextAlignment(.center).foregroundStyle(.secondary).frame(maxWidth: 420)
            Button("Choose Photo…") { creation.choosePhoto() }.buttonStyle(.borderedProminent).controlSize(.large)
            Text(model.settings.useClaudeAnalysis || model.settings.usePortraitGeneration
                 ? "An online service is switched on in Settings. DeskMate asks before it sends the photo."
                 : "The photo stays on this Mac.")
                .font(.caption).foregroundStyle(.secondary)
        }
        .frame(maxWidth: .infinity, minHeight: 380)
        .background(isTargeted ? AnyShapeStyle(.tint.opacity(0.12)) : AnyShapeStyle(.quaternary.opacity(0.35)), in: RoundedRectangle(cornerRadius: 20))
        .overlay(RoundedRectangle(cornerRadius: 20).strokeBorder(style: StrokeStyle(lineWidth: 1.5, dash: [7, 5])).foregroundStyle(.tertiary))
    }

    private func progress(_ title: String, _ x: Double?) -> some View {
        VStack(spacing: 16) {
            if let x { ProgressView(value: x).frame(width: 280) } else { ProgressView() }
            Text(title).font(.headline)
            Button("Cancel") { creation.cancel() }
        }
        .frame(maxWidth: .infinity, minHeight: 380)
    }

    private var editor: some View {
        HStack(alignment: .top, spacing: 24) {
            VStack(spacing: 14) {
                if let p = creation.photo {
                    Image(nsImage: p).resizable().scaledToFit().frame(maxWidth: 210, maxHeight: 210).clipShape(RoundedRectangle(cornerRadius: 14))
                }
                SpritePreview(sheet: creation.preview, scale: 0.75).frame(width: 210, height: 220, alignment: .bottom)
                    .background(.quaternary.opacity(0.4), in: RoundedRectangle(cornerRadius: 14))
                Button("Another Photo…") { creation.choosePhoto() }
            }
            VStack(alignment: .leading, spacing: 12) {
                Text(creation.source == .claude ? "Read by Claude" : "Read on this Mac").font(.headline)
                ForEach(creation.notes, id: \.self) { Label($0, systemImage: "info.circle").font(.callout).foregroundStyle(.secondary) }
                Form {
                    Picker("Hairstyle", selection: $creation.look.hairStyle) { ForEach(HairStyle.allCases, id: \.self) { Text($0.label).tag($0) } }
                    Picker("Clothes", selection: $creation.look.outfit) { ForEach(Outfit.allCases, id: \.self) { Text($0.label).tag($0) } }
                    color("Skin", \.skin); color("Hair", \.hair); color("Top", \.top); color("Bottom", \.bottom); color("Shoes", \.shoes); color("Details", \.accent)
                    Toggle("Glasses", isOn: $creation.look.glasses)
                    Toggle("Beard", isOn: $creation.look.beard)
                }
                .formStyle(.grouped).scrollDisabled(true)
                HStack {
                    Button("Read Photo Again") { creation.read() }
                    Spacer()
                    Button("Generate Character") { creation.generate() }.buttonStyle(.borderedProminent).controlSize(.large)
                }
            }
        }
    }

    private func color(_ title: String, _ key: WritableKeyPath<Appearance, RGB>) -> some View {
        ColorPicker(title, selection: Binding(get: { Color(creation.look[keyPath: key]) }, set: { creation.look[keyPath: key] = RGB($0) }), supportsOpacity: false)
    }
}

/// The finished character plays every animation before the person decides.
private struct DraftReview: View {
    @Bindable var creation: CreationModel
    let draft: CharacterDraft
    @State private var clip = "idle"
    @State private var sheet: SpriteSheet?
    private let clips = ["idle", "walk", "run", "sit", "dance", "sleep", "work", "eat", "wave", "jump"]

    var body: some View {
        VStack(spacing: 16) {
            HStack(spacing: 20) {
                if draft.hasPortrait, let p = NSImage(contentsOf: draft.folder.appendingPathComponent("portrait.png")) {
                    VStack { Image(nsImage: p).resizable().scaledToFit().frame(maxHeight: 280); Text("Portrait").font(.caption).foregroundStyle(.secondary) }
                }
                SpritePreview(sheet: sheet, scale: 0.9).frame(maxWidth: .infinity).frame(height: 300, alignment: .bottom).padding(.bottom, 8)
                    .background(.quaternary.opacity(0.4), in: RoundedRectangle(cornerRadius: 18))
            }
            Picker("Animation", selection: $clip) { ForEach(clips.filter { draft.clips[$0] != nil }, id: \.self) { Text($0.capitalized).tag($0) } }
                .pickerStyle(.segmented).labelsHidden()
            ForEach(draft.warnings, id: \.self) { Label($0, systemImage: "exclamationmark.triangle").font(.callout).foregroundStyle(.orange) }
            HStack {
                TextField("Name", text: $creation.name, prompt: Text("Give your character a name")).textFieldStyle(.roundedBorder).frame(maxWidth: 260)
                Spacer()
                Button("Change the Look") { creation.edit() }
                Button("Regenerate") { creation.generate() }
                Button("Save Character") { creation.save() }.buttonStyle(.borderedProminent)
            }
            .controlSize(.large)
        }
        .task(id: clip) {
            if let i = draft.clips[clip] { sheet = SpriteSheet(url: draft.folder.appendingPathComponent("\(clip).\(draft.sheetExtension)"), info: i) }
        }
    }
}
