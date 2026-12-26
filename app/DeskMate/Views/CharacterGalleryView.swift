import SwiftUI
import DeskMateCore

struct CharacterGalleryView: View {
    @Environment(AppModel.self) private var model
    @State private var renaming: DeskCharacter?
    @State private var deleting: DeskCharacter?
    @State private var newName = ""
    private let columns = [GridItem(.adaptive(minimum: 190, maximum: 260), spacing: 16)]

    var body: some View {
        let mine = model.characters.filter { $0.kind == .custom }
        ScrollView {
            LazyVGrid(columns: columns, spacing: 16) {
                ForEach(model.characters.filter { $0.kind == .builtIn }) { card($0) }
            }
            HStack {
                Text("Your characters").font(.title3.bold())
                Spacer()
                Button("Create", systemImage: "plus") { model.section = .create }
            }
            .padding(.top, 20)
            if mine.isEmpty {
                Text("Turn a photo into a character. It will appear here.").foregroundStyle(.secondary).frame(maxWidth: .infinity, alignment: .leading)
            } else {
                LazyVGrid(columns: columns, spacing: 16) { ForEach(mine) { card($0) } }
            }
        }
        .contentMargins(24, for: .scrollContent)
        .alert("Rename character", isPresented: Binding(get: { renaming != nil }, set: { if !$0 { renaming = nil } })) {
            TextField("Name", text: $newName)
            Button("Rename") { if let c = renaming { model.rename(c, to: newName) } }
            Button("Cancel", role: .cancel) {}
        }
        .confirmationDialog("Delete \(deleting?.name ?? "character")?", isPresented: Binding(get: { deleting != nil }, set: { if !$0 { deleting = nil } })) {
            Button("Delete", role: .destructive) { if let c = deleting { model.delete(c) } }
        } message: { Text("Its files are removed from this Mac. This cannot be undone.") }
    }

    private func card(_ c: DeskCharacter) -> some View {
        CharacterCard(character: c, isActive: c.id == model.settings.activeCharacterID) { model.select(c) }
            .contextMenu {
                Button("Put on Desktop") { model.select(c) }
                if c.kind == .custom {
                    Button("Rename…") { newName = c.name; renaming = c }
                    Button("Delete…", role: .destructive) { deleting = c }
                }
            }
            .overlay(alignment: .topTrailing) {
                if c.kind == .custom {
                    Menu {
                        Button("Rename…") { newName = c.name; renaming = c }
                        Button("Delete…", role: .destructive) { deleting = c }
                    } label: { Image(systemName: "ellipsis.circle") }
                        .menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize().padding(10)
                }
            }
    }
}

private struct CharacterCard: View {
    let character: DeskCharacter
    let isActive: Bool
    let select: () -> Void
    @State private var hovering = false

    /// On hover, the character shows its favourite activity.
    private var favourite: String {
        character.personality.likes.filter { character.supports($0.key.state) && ![.stroll, .lookAround, .perch, .sleep].contains($0.key) }
            .max { ($0.value, $1.key.rawValue) < ($1.value, $0.key.rawValue) }?.key.state.clip ?? "idle"
    }

    var body: some View {
        let tint = Color(accent: character.accentHex)
        Button(action: select) {
            VStack(spacing: 4) {
                ZStack(alignment: .bottom) {
                    Ellipse().fill(.black.opacity(0.15)).frame(width: 70, height: 9).blur(radius: 2).offset(y: 2)
                    CharacterPreview(character: character, clip: hovering ? favourite : "idle")
                }
                .frame(maxWidth: .infinity).frame(height: 158, alignment: .bottom).padding(.bottom, 8)
                Text(character.name).font(.headline)
                Text(character.tagline).font(.caption).foregroundStyle(.secondary).lineLimit(1)
                Text(character.personality.summary).font(.caption).foregroundStyle(.secondary).lineLimit(1)
            }
            .padding(12)
            .background(LinearGradient(colors: [tint.opacity(0.30), tint.opacity(0.07)], startPoint: .top, endPoint: .bottom), in: RoundedRectangle(cornerRadius: 18))
            .overlay(RoundedRectangle(cornerRadius: 18).strokeBorder(isActive ? tint : Color.primary.opacity(0.08), lineWidth: isActive ? 2.5 : 1))
            .overlay(alignment: .topLeading) {
                if isActive { Label("Active", systemImage: "checkmark.circle.fill").font(.caption.bold()).foregroundStyle(tint).padding(10) }
            }
            .contentShape(RoundedRectangle(cornerRadius: 18))
        }
        .buttonStyle(.plain)
        .onHover { hovering = $0 }
        .accessibilityLabel("\(character.name), \(character.tagline)")
        .accessibilityAddTraits(isActive ? .isSelected : [])
    }
}
