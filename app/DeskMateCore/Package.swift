// swift-tools-version:5.9
import PackageDescription

// Everything in DeskMate that does not need AppKit. It builds and tests on any Swift platform.
let package = Package(
    name: "DeskMateCore",
    platforms: [.macOS(.v14)],
    products: [.library(name: "DeskMateCore", targets: ["DeskMateCore"])],
    targets: [
        .target(name: "DeskMateCore"),
        .testTarget(name: "DeskMateCoreTests", dependencies: ["DeskMateCore"], resources: [.copy("Fixtures")]),
    ]
)
