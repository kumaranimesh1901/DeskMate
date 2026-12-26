// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "DeskSim",
    platforms: [.macOS(.v14)],
    dependencies: [.package(path: "../../DeskMateCore")],
    targets: [.executableTarget(name: "DeskSim", dependencies: ["DeskMateCore"], path: "Sources")]
)
