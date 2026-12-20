// swift-tools-version: 5.9
import PackageDescription

let package = Package(
    name: "HoverPop",
    platforms: [.macOS(.v13)],
    targets: [
        .executableTarget(name: "HoverPop"),
        .testTarget(
            name: "HoverPopTests",
            dependencies: ["HoverPop"],
            resources: [.copy("links.json")]
        )
    ]
)
