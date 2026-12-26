import SwiftUI
import DeskMateCore

struct BehaviourView: View {
    @Environment(AppModel.self) private var model

    var body: some View {
        @Bindable var model = model
        Form {
            Section("Life of its own") {
                Toggle("Random activities", isOn: $model.settings.randomActivities)
                SliderRow("Activity frequency", $model.settings.activityFrequency, 0.25...3) { $0 < 0.7 ? "Lazy" : $0 < 1.5 ? "Normal" : "Busy" }
                    .disabled(!model.settings.randomActivities)
                SliderRow("Idle time between activities", $model.settings.idleDuration, 2...60) { "about \(Int($0)) s" }
                    .disabled(!model.settings.randomActivities)
                SliderRow("Movement frequency", $model.settings.movementFrequency, 0...3, label: Self.amount)
                    .disabled(!model.settings.randomActivities)
                    .help("How often it walks, runs or climbs onto windows")
                SliderRow("Animation frequency", $model.settings.animationFrequency, 0...3, label: Self.amount)
                    .disabled(!model.settings.randomActivities)
                    .help("How often it dances, waves and does other things in one place")
            }
            Section("Movement") {
                SliderRow("Movement speed", $model.settings.movementSpeed, 0.5...2) { String(format: "%.1f×", $0) }
                Toggle(isOn: $model.settings.sitOnWindows) {
                    Text("Sit on windows")
                    Text("Characters climb onto window edges, and fall when you close the window.")
                }
            }
            Section("Cursor") {
                Toggle(isOn: $model.settings.cursorInteraction) {
                    Text("React to the cursor")
                    Text("Characters look at the cursor when it moves nearby.")
                }
                SliderRow("Sensitivity", $model.settings.interactionSensitivity, 0.25...3) { $0 < 0.7 ? "Calm" : $0 < 1.5 ? "Normal" : "Curious" }
                    .disabled(!model.settings.cursorInteraction)
            }
            if let c = model.active {
                Section("\(c.name)'s personality") {
                    Text(c.personality.summary)
                    ForEach(c.personality.likes.filter { c.supports($0.key.state) }.sorted { ($0.value, $1.key.rawValue) > ($1.value, $0.key.rawValue) }.prefix(5), id: \.key) { a, v in
                        LabeledContent(a.title) { ProgressView(value: min(v / 3, 1)).frame(width: 160) }
                    }
                }
            }
        }
        .formStyle(.grouped)
    }

    private static func amount(_ x: Double) -> String { x < 0.05 ? "Never" : x < 0.7 ? "Seldom" : x < 1.5 ? "Normal" : "Often" }
}

struct SliderRow: View {
    let title: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let label: (Double) -> String

    init(_ title: String, _ value: Binding<Double>, _ range: ClosedRange<Double>, label: @escaping (Double) -> String) {
        self.title = title; _value = value; self.range = range; self.label = label
    }

    var body: some View {
        LabeledContent(title) {
            HStack {
                Slider(value: $value, in: range).frame(width: 200).accessibilityLabel(title)
                Text(label(value)).monospacedDigit().foregroundStyle(.secondary).frame(width: 84, alignment: .trailing)
            }
        }
    }
}

extension Activity {
    @MainActor var title: String {
        if let known = (CharacterMenu.actions + CharacterMenu.extras).first(where: { $0.0 == self }) { return known.1 }
        return self == .lookAround ? "Look Around" : rawValue.capitalized
    }
}
