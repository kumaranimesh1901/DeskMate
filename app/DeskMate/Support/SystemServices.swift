import AppKit
import AVFoundation
import Security
import ServiceManagement
import DeskMateCore

/// API keys in the login keychain.
struct KeychainStore: SecretStore {
    private func query(_ n: SecretName) -> [String: Any] {
        [kSecClass as String: kSecClassGenericPassword, kSecAttrService as String: "com.deskmate.app", kSecAttrAccount as String: n.rawValue]
    }

    func secret(_ name: SecretName) -> String? {
        var q = query(name); q[kSecReturnData as String] = true; q[kSecMatchLimit as String] = kSecMatchLimitOne
        var out: CFTypeRef?
        guard SecItemCopyMatching(q as CFDictionary, &out) == errSecSuccess, let d = out as? Data else { return nil }
        return String(data: d, encoding: .utf8)
    }

    func setSecret(_ value: String?, for name: SecretName) throws {
        let v = value?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
        if v.isEmpty { SecItemDelete(query(name) as CFDictionary); return }
        let data = [kSecValueData as String: Data(v.utf8)]
        var status = SecItemUpdate(query(name) as CFDictionary, data as CFDictionary)
        if status == errSecItemNotFound {
            var q = query(name); q.merge(data) { $1 }
            q[kSecAttrAccessible as String] = kSecAttrAccessibleWhenUnlockedThisDeviceOnly
            status = SecItemAdd(q as CFDictionary, nil)
        }
        guard status == errSecSuccess else { throw NSError(domain: NSOSStatusErrorDomain, code: Int(status), userInfo: [NSLocalizedDescriptionKey: "The Keychain refused the key (\(status))."]) }
    }
}

/// Launch at login, through the system's own list of login items.
@MainActor
enum LoginItem {
    static var isOn: Bool { SMAppService.mainApp.status == .enabled }
    static var needsApproval: Bool { SMAppService.mainApp.status == .requiresApproval }
    static func set(_ on: Bool) throws { if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() } }
    static func openSystemSettings() { SMAppService.openSystemSettingsLoginItems() }
}

@MainActor
final class SoundPlayer {
    private var players: [Companion.Sound: AVAudioPlayer] = [:]

    func play(_ s: Companion.Sound) {
        let p = players[s] ?? (try? AVAudioPlayer(contentsOf: AppPaths.resources.appendingPathComponent("Sounds/\(s.rawValue).wav")))
        guard let p else { return }
        players[s] = p
        p.volume = 0.35; p.currentTime = 0; p.play()
    }
}
