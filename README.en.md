<div align="center">

<img src="assets/logo.png" width="96" alt="BingDailyWallpaper icon">

# BingDailyWallpaper

**Bing's photo of the day for Windows and macOS, quietly kept fresh.**

A lightweight native desktop app for **Windows 10 / 11** and **macOS (Apple Silicon & Intel)** with no ads, no feeds, and no extra clutter:<br>
fetches Microsoft Bing's daily wallpaper in 1080P and 4K UHD on your schedule, saves each resolution to its own folder, and keeps your desktop fresh automatically.<br>
<sub>Developed with the assistance of <b>Google Antigravity</b>.</sub>

[中文](README.md) · **English**

<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="Download Windows EXE" src="https://img.shields.io/badge/Download%20Windows%20EXE-0d9f6e?style=for-the-badge&logo=windows&logoColor=white"></a>
<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="Download macOS DMG" src="https://img.shields.io/badge/Download%20macOS%20DMG-111827?style=for-the-badge&logo=apple&logoColor=white"></a>
<a href="#install"><img alt="Install" src="https://img.shields.io/badge/Install-1f6feb?style=for-the-badge&logo=github&logoColor=white"></a>

<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="Version" src="https://img.shields.io/github/v/release/biner6-coder/BingDailyWallpaper?style=flat-square&label=version&color=2997ff"></a>
<a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-555555?style=flat-square"></a>
<img alt="Windows 10 / 11 x64" src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078d4?style=flat-square&logo=windows&logoColor=white">
<img alt="macOS 13+ arm64 & x86_64" src="https://img.shields.io/badge/macOS%2013%2B-arm64%20%7C%20x86__64-111827?style=flat-square&logo=apple&logoColor=white">
<img alt="Built with Google Antigravity" src="https://img.shields.io/badge/Built%20with-Google%20Antigravity-4285F4?style=flat-square&logo=google&logoColor=white">

![BingDailyWallpaper Today view](docs/img/today.png)

| Light Theme (Day) | Dark Theme (Night) |
|:---:|:---:|
| <img src="docs/img/settings.png" alt="Light theme settings view"> | <img src="docs/img/dark.png" alt="Dark theme settings view"> |

</div>

## Features

<p align="center">
  <img src="docs/img/history.png" width="88%" alt="Local wallpaper history with one-click desktop switching">
</p>

- **Official Microsoft Bing feed**: pulls the daily photo, title, and photographer story straight from Microsoft Bing's official archive endpoint, with automatic endpoint failover.
- **Separate 1080P and 4K folders**: download `1080P` only, `4K UHD` only, or both at once (when both are downloaded, the 4K image is applied to your desktop first). Each resolution has its own configurable folder, defaulting to your system `Pictures` directory.
- **Startup-delayed fetch & manual daily schedule**: optionally fetch and apply the latest wallpaper `x` minute(s) after launching the app (default `1` min), and manually set any 24-hour `HH:mm` daily change time (always fetches the latest Bing wallpaper right before updating your desktop).
- **Fetch wallpapers from past days**: grab the past `3`, `7`, or `14` days of Bing wallpapers in one click from Settings to populate your local wallpaper history right away.
- **16 Bing regions**: defaults to China (`zh-CN`), with built-in switching for the US (`en-US`), Japan (`ja-JP`), South Korea (`ko-KR`), UK (`en-GB`), Germany (`de-DE`), France (`fr-FR`), Hong Kong (`zh-HK`), Taiwan (`zh-TW`), Canada, Australia, and more.
- **5 UI languages & Day/Night themes**: live switching between **Simplified Chinese, Traditional Chinese, English, Japanese, and Korean** (including localized pure-language wallpaper titles, stories, and region names), plus **Light (Day)** and **Dark (Night)** themes.
- **Automatic cleanup & update checker**: keeps the last `30` days of wallpapers by default (customizable or toggleable off, protecting the active wallpaper), and checks GitHub Releases for new versions directly in Settings.

<a id="install"></a>

## Install

Download the installer for your platform from [Releases](https://github.com/biner6-coder/BingDailyWallpaper/releases/latest):

### Windows 10 / 11 (`x64`)

The Windows installer bundles a self-contained runtime — no separate `.NET` download is required.

1. Download and run `BingDailyWallpaper_v0.3-windows-x64.exe`.
2. Pick your preferred UI language at the top right (`简体中文` / `繁體中文` / `English` / `日本語` / `한국어`), choose an installation folder (defaults to `C:\Program Files\BingDailyWallpaper`), and select Desktop / Start Menu shortcuts and Start with Windows.
3. Click **Install Now** and launch the app.
4. **Uninstall**: remove `BingDailyWallpaper` from **Control Panel → Programs and Features** or **Windows Settings → Apps → Installed apps** (downloaded wallpapers in your Pictures folders are preserved by default).

### macOS 13+ (Apple Silicon `arm64` & Intel `x86_64`)

Built natively with Swift + SwiftUI and packaged as two standalone architecture-specific `.dmg` installers:

- **Apple Silicon Macs (M1 / M2 / M3 / M4)**: download `BingDailyWallpaper_v0.3-macos-arm64.dmg`
- **Intel Macs (`x86_64`)**: download `BingDailyWallpaper_v0.3-macos-x86_64.dmg`

1. Open the `.dmg` image and drag `BingDailyWallpaper.app` into `Applications`.
2. Because open-source builds use ad-hoc signing rather than a paid Apple Developer ID notarization certificate, if macOS Gatekeeper blocks the first launch, clear the quarantine attribute once in Terminal (or click **Open Anyway** in **System Settings → Privacy & Security**):
   ```bash
   sudo xattr -rd com.apple.quarantine /Applications/BingDailyWallpaper.app
   ```
3. On launch, `BingDailyWallpaper` resides quietly in the top macOS menu bar and saves wallpapers to `~/Pictures/BingDailyWallpaper/1080P` and `4K` by default (custom folders chosen via the native directory picker are persisted with security-scoped bookmarks).

## Development

The Windows app is written in native C# / WPF (**zero third-party NuGet packages**), and the macOS app is written in native Swift / SwiftUI (**zero third-party Swift package dependencies**).

### Build on Windows (requires `.NET 8 SDK`)

```powershell
# Run the automated unit & integration test suite
dotnet run --project tests/BingDailyWallpaper.Tests/BingDailyWallpaper.Tests.csproj -c Release

# Restore the win-x64 runtime and build BingDailyWallpaper_v0.3-windows-x64.exe
dotnet restore BingDailyWallpaper.sln -r win-x64
powershell -ExecutionPolicy Bypass -File .\build_installer.ps1
```

### Build on macOS (requires Xcode 15+ / Swift 5.9+)

```bash
# Build both standalone x86_64 and arm64 .dmg packages (runs built-in --self-test automatically)
bash macos/build_dmg.sh v0.3
```

Cloud builds run automatically on GitHub Actions (`macos-latest`) via [`.github/workflows/build-macos.yml`](.github/workflows/build-macos.yml) and attach both `.dmg` installers to GitHub Releases.

Project layout:

- `src/BingDailyWallpaper/`: Windows WPF desktop app (5-language & Light/Dark theme engine, system tray, localized Bing API client, scheduler, past-days downloader, cleanup, update checker)
- `src/BingDailyWallpaper.Setup/` & `src/BingDailyWallpaper.Uninstaller/`: multi-language Windows setup wizard and Control Panel uninstaller
- `tests/BingDailyWallpaper.Tests/`: automated Windows unit & integration tests
- `macos/`: native macOS Swift + SwiftUI app source and dual-architecture `.dmg` packaging script (`build_dmg.sh`)
- `.github/workflows/build-macos.yml`: GitHub Actions CI/CD workflow building `x86_64` and `arm64` `.dmg` installers

## License

[MIT](LICENSE).

BingDailyWallpaper is an independent open-source project and is not affiliated with Microsoft or Apple. Daily featured photographs and captions belong to Microsoft Bing and their respective photographers and agencies, and are intended for personal desktop wallpaper use only.
