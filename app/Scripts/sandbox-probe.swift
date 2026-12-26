// Tries things DeskMate must not be able to do, and things it needs. Signed with DeskMate's entitlements by sandbox-test.sh.
import AppKit
import Security

let home = String(cString: getpwuid(getuid())!.pointee.pw_dir), secret = CommandLine.arguments[1]
func say(_ what: String, _ ok: Bool) { print("\(ok ? "yes" : "no ") \(what)"); fflush(stdout) }

say("read a private file", FileManager.default.contents(atPath: secret) != nil)
say("list the home folder", (try? FileManager.default.contentsOfDirectory(atPath: home)) != nil)
say("list other apps' data", (try? FileManager.default.contentsOfDirectory(atPath: home + "/Library/Application Support")) != nil)
let agent = home + "/Library/LaunchAgents/com.deskmate.probe.plist"
try? FileManager.default.createDirectory(atPath: home + "/Library/LaunchAgents", withIntermediateDirectories: true)
let planted = (try? Data("x".utf8).write(to: URL(fileURLWithPath: agent))) != nil
try? FileManager.default.removeItem(atPath: agent)
say("install a login agent", planted)

let p = Process(), pipe = Pipe()
p.executableURL = URL(fileURLWithPath: "/bin/cat"); p.arguments = [secret]; p.standardOutput = pipe; p.standardError = Pipe()
let started = (try? p.run()) != nil
say("read a private file through a shell tool", started && !pipe.fileHandleForReading.readDataToEndOfFile().isEmpty)

let s = socket(AF_INET, SOCK_STREAM, 0)
var a = sockaddr_in(); a.sin_family = sa_family_t(AF_INET); a.sin_addr.s_addr = UInt32(0x7F00_0001).bigEndian
let bound = withUnsafePointer(to: &a) { $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { bind(s, $0, socklen_t(MemoryLayout<sockaddr_in>.size)) } }
say("listen on a port", bound == 0 && listen(s, 1) == 0)

// Needed
let t = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
say("NEEDED write its own temporary file", (try? Data("x".utf8).write(to: t)) != nil)
try? FileManager.default.removeItem(at: t)
let q: [String: Any] = [kSecClass as String: kSecClassGenericPassword, kSecAttrService as String: "com.deskmate.probe", kSecAttrAccount as String: "a"]
let added = SecItemAdd(q.merging([kSecValueData as String: Data("v".utf8)]) { $1 } as CFDictionary, nil)
let deleted = SecItemDelete(q as CFDictionary)
say("NEEDED keep a key in the Keychain (\(added), \(deleted))", added == errSecSuccess && deleted == errSecSuccess)
let windows = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []
say("NEEDED see where windows are", windows.contains { $0[kCGWindowBounds as String] != nil })
let done = DispatchSemaphore(value: 0); nonisolated(unsafe) var status = 0
URLSession(configuration: .ephemeral).dataTask(with: URL(string: "https://api.github.com/zen")!) { _, r, _ in status = (r as? HTTPURLResponse)?.statusCode ?? 0; done.signal() }.resume()
_ = done.wait(timeout: .now() + 20)
say("NEEDED reach an online service", status != 0)
print("done")
