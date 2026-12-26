// swift-tools-version:5.9
import PackageDescription

// Lets Scripts/build-app.sh build DeskMate without opening Xcode. The Xcode project does not use this file.
let package = Package(
    name: "DeskMate",
    platforms: [.macOS(.v14)],
    dependencies: [.package(path: "DeskMateCore")],
    targets: [.executableTarget(name: "DeskMate", dependencies: ["DeskMateCore"], path: "DeskMate")]
)
