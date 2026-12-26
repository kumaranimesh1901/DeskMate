import SwiftUI
import DeskMateCore

struct DashboardView: View {
    @Environment(AppModel.self) private var model

    var body: some View {
        @Bindable var model = model
        NavigationSplitView {
            List(PanelSection.allCases, selection: $model.section) { s in
                Label(s.title, systemImage: s.symbol).tag(s)
            }
            .navigationSplitViewColumnWidth(min: 190, ideal: 210, max: 240)
            .safeAreaInset(edge: .bottom) { NowPlayingCard().padding(12) }
        } detail: {
            Group {
                switch model.section {
                case .characters: CharacterGalleryView()
                case .create: CharacterCreationView(creation: model.creation)
                case .actions: ActionsView()
                case .behaviour: BehaviourView()
                case .settings: SettingsView()
                }
            }
            .navigationTitle(model.section.title)
        }
        .alert("DeskMate", isPresented: Binding(get: { model.message != nil }, set: { if !$0 { model.message = nil } })) {
            Button("OK") { model.message = nil }
        } message: { Text(model.message ?? "") }
    }
}

/// Who is on the desktop, with quick pause and hide.
private struct NowPlayingCard: View {
    @Environment(AppModel.self) private var model

    var body: some View {
        if let c = model.active {
            HStack(spacing: 10) {
                CharacterPreview(character: c, playing: false, scale: 0.2)
                    .frame(width: 44, height: 50)
                    .background(Color(accent: c.accentHex).opacity(0.2), in: RoundedRectangle(cornerRadius: 10))
                VStack(alignment: .leading, spacing: 1) {
                    Text(c.name).font(.headline).lineLimit(1)
                    Text(model.settings.hidden ? "Hidden" : model.settings.paused ? "Paused" : "On your desktop").font(.caption).foregroundStyle(.secondary)
                }
                Spacer(minLength: 0)
                Button { model.settings.hidden.toggle() } label: { Image(systemName: model.settings.hidden ? "eye.slash" : "eye") }
                    .buttonStyle(.borderless).help(model.settings.hidden ? "Show character" : "Hide character")
            }
            .padding(8)
            .background(.quaternary.opacity(0.5), in: RoundedRectangle(cornerRadius: 14))
        }
    }
}
