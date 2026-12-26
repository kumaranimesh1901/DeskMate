import SwiftUI
import DeskMateCore

struct ActionsView: View {
    @Environment(AppModel.self) private var model
    private let columns = [GridItem(.adaptive(minimum: 130), spacing: 14)]

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 18) {
                Text("Ask \(model.active?.name ?? "your character") to do something.").foregroundStyle(.secondary)
                grid(CharacterMenu.actions)
                Text("More").font(.title3.bold())
                grid(CharacterMenu.extras.filter { a in model.active?.supports(a.0.state) ?? false })
                Toggle("Follow the cursor", isOn: Binding(get: { model.followsCursor }, set: { model.setFollowsCursor($0) })).toggleStyle(.switch)
                Text("You can also right-click the character, drag it, or click it to say hello.").font(.callout).foregroundStyle(.secondary)
            }
        }
        .contentMargins(24, for: .scrollContent)
    }

    private func grid(_ items: [(Activity, String, String)]) -> some View {
        LazyVGrid(columns: columns, spacing: 14) {
            ForEach(items, id: \.0) { item in
                Button { model.perform(item.0) } label: {
                    VStack(spacing: 8) {
                        Image(systemName: item.2).font(.system(size: 26)).frame(height: 32)
                        Text(item.1)
                    }
                    .frame(maxWidth: .infinity).padding(.vertical, 14)
                }
                .buttonStyle(.bordered).controlSize(.large)
            }
        }
    }
}
