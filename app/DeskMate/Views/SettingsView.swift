import AppKit
import SwiftUI
import DeskMateCore

struct SettingsView: View {
    @Environment(AppModel.self) private var model
    @State private var launchAtLogin = LoginItem.isOn
    @State private var needsApproval = LoginItem.needsApproval
    @State private var isDeleting = false

    var body: some View {
        @Bindable var model = model
        Form {
            Section("General") {
                Toggle("Launch at startup", isOn: Binding(get: { launchAtLogin }, set: setLaunch))
                if needsApproval {
                    HStack {
                        Text("macOS needs your approval in Login Items.").foregroundStyle(.secondary)
                        Spacer()
                        Button("Open Login Items") { LoginItem.openSystemSettings() }
                    }
                }
                Toggle("Always on top", isOn: $model.settings.alwaysOnTop)
                Toggle("Pause animation", isOn: $model.settings.paused)
                Toggle("Hide character", isOn: $model.settings.hidden)
            }
            Section("Appearance") {
                SliderRow("Character size", $model.settings.characterSize, 0.6...2) { "\(Int(($0 * 100).rounded()))%" }
                SliderRow("Character opacity", $model.settings.characterOpacity, 0.3...1) { "\(Int(($0 * 100).rounded()))%" }
            }
            Section("Sound and speech") {
                Toggle("Speech bubbles", isOn: $model.settings.speechBubbles)
                Toggle("Sound", isOn: $model.settings.soundEnabled)
            }
            Section {
                Toggle(isOn: $model.settings.useClaudeAnalysis) {
                    Text("Read photos with Claude")
                    Text("Recognises hairstyle, clothing type and glasses. Your photo is sent to Anthropic. When off, photos are read on this Mac.")
                }
                if model.settings.useClaudeAnalysis {
                    KeyField(title: "Claude API key", name: .claude)
                    TextField("Model", text: $model.settings.claudeModel)
                }
                Toggle(isOn: $model.settings.usePortraitGeneration) {
                    Text("Paint a portrait with an image model")
                    Text("Adds a painted portrait to the review step. Your photo is sent to the address below. Animations always come from DeskMate's own wardrobe.")
                }
                if model.settings.usePortraitGeneration {
                    TextField("Address", text: $model.settings.portraitBaseURL)
                    if let name = SecretName.portrait(for: model.settings.portraitBaseURL) {
                        KeyField(title: "Image API key", name: name).id(name)
                    } else {
                        Text(GenerationError.insecureEndpoint.localizedDescription).foregroundStyle(.orange)
                    }
                    TextField("Model", text: $model.settings.portraitModel)
                }
            } header: { Text("Character creation") } footer: {
                Text("API keys are stored in your Keychain. A key is only sent to the address it was entered for. DeskMate asks before it sends a photo.").font(.caption).foregroundStyle(.secondary)
            }
            Section("Updates") {
                Toggle(isOn: $model.settings.checkForUpdates) {
                    Text("Look for new versions")
                    Text("Asks GitHub once a day for the newest version number. Nothing about you is sent.")
                }
                LabeledContent {
                    if model.newVersion != nil { Button("Open Download Page") { NSWorkspace.shared.open(NewVersion.website) } }
                    else { Button("Check Now") { Task { await model.lookForUpdate() } }.disabled(model.isLookingForUpdate) }
                } label: {
                    Text(model.newVersion.map { "DeskMate \($0.version) is available" } ?? "DeskMate \(AppModel.version)")
                    if let s = model.updateStatus { Text(s) }
                }
                if let notes = model.newVersion?.notes, !notes.isEmpty { Text(verbatim: notes).font(.callout).foregroundStyle(.secondary).textSelection(.enabled) }
            }
            Section("Your data") {
                Button("Delete All My Data…", role: .destructive) { isDeleting = true }
            }
        }
        .formStyle(.grouped)
        .confirmationDialog("Delete all your DeskMate data?", isPresented: $isDeleting) {
            Button("Delete Everything", role: .destructive) { model.deleteEverything() }
        } message: { Text("This removes the characters you made, your settings and your API keys from this Mac. It cannot be undone.") }
        .onAppear(perform: refreshLogin)
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)) { _ in refreshLogin() }
    }

    private func setLaunch(_ on: Bool) {
        do { try LoginItem.set(on) } catch { model.message = "Launch at startup could not be changed. Move DeskMate to the Applications folder and try again. (\(error.localizedDescription))" }
        refreshLogin()
    }
    private func refreshLogin() { launchAtLogin = LoginItem.isOn; needsApproval = LoginItem.needsApproval }
}

/// Saves on Return or when the field loses focus. Never shows a stored key.
private struct KeyField: View {
    @Environment(AppModel.self) private var model
    let title: String
    let name: SecretName
    @State private var text = ""
    @State private var isStored = false
    @FocusState private var focused: Bool

    var body: some View {
        HStack {
            SecureField(title, text: $text, prompt: Text(isStored ? "Saved in Keychain" : "Paste your key"))
                .focused($focused).onSubmit(save).onChange(of: focused) { _, now in if !now { save() } }
            if isStored { Button("Remove") { store(nil) } }
        }
        .onAppear { isStored = model.secrets.secret(name) != nil }
    }
    private func save() { if !text.isEmpty { store(text) } }
    private func store(_ v: String?) {
        do { try model.secrets.setSecret(v, for: name); text = ""; isStored = v != nil } catch { model.message = error.localizedDescription }
    }
}
