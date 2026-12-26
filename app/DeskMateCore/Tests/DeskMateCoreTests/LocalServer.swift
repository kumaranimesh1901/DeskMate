import Foundation

/// Answers every request on 127.0.0.1 with one fixed reply and remembers what it was sent.
final class LocalServer: @unchecked Sendable {
    private let socketID: Int32, lock = NSLock()
    private var seen: [String] = []
    let port: UInt16
    var requests: [String] { lock.withLock { seen } }

    init(_ reply: @escaping @Sendable () -> (head: String, body: Data)) throws {
        #if canImport(Glibc)
        let s = socket(AF_INET, Int32(SOCK_STREAM.rawValue), 0)
        #else
        let s = socket(AF_INET, SOCK_STREAM, 0)
        #endif
        var a = sockaddr_in(), n = socklen_t(MemoryLayout<sockaddr_in>.size)
        a.sin_family = sa_family_t(AF_INET); a.sin_addr.s_addr = UInt32(0x7F00_0001).bigEndian
        let ok = withUnsafeMutablePointer(to: &a) { p in
            p.withMemoryRebound(to: sockaddr.self, capacity: 1) { bind(s, $0, n) == 0 && listen(s, 8) == 0 && getsockname(s, $0, &n) == 0 }
        }
        guard ok else { close(s); throw POSIXError(.EADDRNOTAVAIL) }
        socketID = s; port = UInt16(bigEndian: a.sin_port)
        Thread.detachNewThread { [weak self] in
            while true {
                let c = accept(s, nil, nil)
                guard c >= 0 else { return }
                #if canImport(Darwin)
                var on: Int32 = 1; setsockopt(c, SOL_SOCKET, SO_NOSIGPIPE, &on, socklen_t(MemoryLayout<Int32>.size))
                #endif
                self?.answer(c, reply())
                close(c)
            }
        }
    }

    private func answer(_ c: Int32, _ reply: (head: String, body: Data)) {
        var got = Data(), buffer = [UInt8](repeating: 0, count: 65536)
        while true {
            let n = recv(c, &buffer, buffer.count, 0)
            guard n > 0 else { break }
            got.append(contentsOf: buffer[0..<n])
            let text = String(decoding: got, as: UTF8.self)
            guard let end = text.range(of: "\r\n\r\n") else { continue }
            let length = text[..<end.lowerBound].lowercased().components(separatedBy: "content-length: ").dropFirst().first.flatMap { Int($0.prefix { $0.isNumber }) } ?? 0
            if text[end.upperBound...].utf8.count >= length { break }
        }
        lock.withLock { seen.append(String(decoding: got, as: UTF8.self)) }
        #if canImport(Darwin)
        let flags: Int32 = 0
        #else
        let flags = Int32(MSG_NOSIGNAL)
        #endif
        let out = [UInt8](Data((reply.head + "\r\nConnection: close\r\n\r\n").utf8) + reply.body)
        var sent = 0
        while sent < out.count {
            let n = out[sent...].withUnsafeBytes { send(c, $0.baseAddress, $0.count, flags) }
            guard n > 0 else { return }
            sent += n
        }
    }

    func stop() { shutdown(socketID, Int32(2)); close(socketID) }
}
