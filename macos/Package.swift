// swift-tools-version: 5.9
import PackageDescription

let package = Package(
    name: "BingDailyWallpaper",
    platforms: [
        .macOS(.v13)
    ],
    products: [
        .executable(name: "BingDailyWallpaper", targets: ["BingDailyWallpaper"])
    ],
    targets: [
        .executableTarget(
            name: "BingDailyWallpaper",
            path: "Sources/BingDailyWallpaper"
        )
    ]
)
