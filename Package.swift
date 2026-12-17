// swift-tools-version: 5.9
import PackageDescription

let package = Package(
    name: "HoverClip",
    platforms: [.macOS(.v13)],
    targets: [
        .executableTarget(name: "HoverClip"),
        .testTarget(
            name: "HoverClipTests",
            dependencies: ["HoverClip"],
            resources: [.copy("links.json")]
        )
    ]
)
