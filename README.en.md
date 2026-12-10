<div align="center">

<img src="assets/logo.png" width="96" alt="BingDailyWallpaper icon">

# BingDailyWallpaper

**Bing's photo of the day for Windows, macOS, and Android — quietly kept fresh.**

A lightweight native app across **Windows 10 / 11**, **macOS (Apple Silicon & Intel)**, and **Android (Phones, Foldables & Tablets)** with no ads, no feeds, and no extra clutter:<br>
automatic 1080P & 4K desktop scheduling on Windows and macOS, plus a zero-background, touch-first manual switcher with official portrait & widescreen feeds on Android.<br>
<sub>Developed with the assistance of <b>Google Antigravity</b>.</sub>

[中文](README.md) · **English**

<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="Download Windows EXE" src="https://img.shields.io/badge/Download%20Windows%20EXE-0d9f6e?style=for-the-badge&logo=windows&logoColor=white"></a>
<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="Download macOS DMG" src="https://img.shields.io/badge/Download%20macOS%20DMG-111827?style=for-the-badge&logo=apple&logoColor=white"></a>
<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="Download Android APK" src="https://img.shields.io/badge/Download%20Android%20APK-2563eb?style=for-the-badge&logo=android&logoColor=white"></a>

<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="Version" src="https://img.shields.io/github/v/release/biner6-coder/BingDailyWallpaper?style=flat-square&label=version&color=2997ff"></a>
<a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-555555?style=flat-square"></a>
<img alt="Windows 10 / 11 x64" src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078d4?style=flat-square&logo=windows&logoColor=white">
<img alt="macOS 13+ arm64 & x86_64" src="https://img.shields.io/badge/macOS%2013%2B-arm64%20%7C%20x86__64-111827?style=flat-square&logo=apple&logoColor=white">
<img alt="Android 8.0+" src="https://img.shields.io/badge/Android-8.0%2B%20APK-3ddc84?style=flat-square&logo=android&logoColor=black">
<img alt="Built with Google Antigravity" src="https://img.shields.io/badge/Built%20with-Google%20Antigravity-4285F4?style=flat-square&logo=google&logoColor=white">

![BingDailyWallpaper Today view](docs/img/today.png)

| Light Theme (Day) | Dark Theme (Night) |
|:---:|:---:|
| <img src="docs/img/settings.png" alt="Light theme settings view"> | <img src="docs/img/dark.png" alt="Dark theme settings view"> |

</div>

## Features

<p align="center">
  <img src="docs/img/history.png" width="88%" alt="Local wallpaper history with one-click switching">
</p>

- **Official Microsoft Bing feed**: pulls daily photos, titles, and photographer stories straight from Microsoft Bing's official archive endpoint with automatic endpoint failover.
- **Desktop automation (Windows & macOS)**: download `1080P` only, `4K UHD` only, or both into separate configurable folders; supports startup-delayed fetch (`x` minutes after launch) and manual 24-hour `HH:mm` daily schedules.
- **Android touch edition (4 screen modes & 3 apply targets)**: zero background services and zero battery drain. Includes **Standard Portrait** (official `1080×1920` Bing portrait feed), **Horizontal Foldable** (downloads both Portrait cover + Landscape inner HD feeds with dynamic foldable UI), **Vertical Foldable** (Flip tall aspect-ratio fitting), and **Pad Mode** (`1080P` & `4K UHD` multi-column tablet gallery). Tapping **Set as Wallpaper** offers **Home Screen Only**, **Lock Screen Only**, or **Home + Lock Screen**.
- **Fetch wallpapers from past days**: grab the past `3`, `7`, or `14` days of Bing wallpapers in one click from Settings to populate your local wallpaper library right away.
- **16 Bing regions, 5 UI languages & Day/Night themes**: live switching between **Simplified Chinese, Traditional Chinese, English, Japanese, and Korean** (with pure localized wallpaper stories and region labels), plus **Light (Day)** and **Dark (Night)** themes.
- **Automatic cleanup & update checker**: keeps the last `30` days of wallpapers by default (customizable or toggleable off, protecting active wallpapers) and checks GitHub Releases for updates directly in Settings.

<a id="install"></a>

## Install

Download the package for your platform from [Releases](https://github.com/biner6-coder/BingDailyWallpaper/releases/latest):

### 1. Windows 10 / 11 (`x64`)

1. Download and run `BingDailyWallpaper_v0.3-windows-x64.exe` (self-contained, no `.NET` download needed).
2. Pick your UI language, installation folder, shortcuts, and Start with Windows, then click **Install Now**.

### 2. macOS 13+ (Apple Silicon `arm64` & Intel `x86_64`)

- **Apple Silicon Macs (M1–M4)**: `BingDailyWallpaper_v0.3-macos-arm64.dmg`
- **Intel Macs (`x86_64`)**: `BingDailyWallpaper_v0.3-macos-x86_64.dmg`

Open the `.dmg`, drag `BingDailyWallpaper.app` to `Applications`, and if macOS Gatekeeper prompts on first launch, run once:
```bash
sudo xattr -rd com.apple.quarantine /Applications/BingDailyWallpaper.app
```

### 3. Android 8.0+ (Phones, Foldables & Tablets)

1. Download and install `BingDailyWallpaper_v0.3-android.apk` on your Android phone, foldable, or tablet.
2. The app auto-detects your screen form factor on first launch, and you can switch anytime in **Settings → Device Screen Mode** between **Standard Portrait**, **Horizontal Foldable**, **Vertical Foldable**, and **Pad Mode**.
3. Downloaded wallpapers are exported to `Pictures/BingDailyWallpaper/` in your system Gallery; tap any wallpaper to apply to **Home Screen Only**, **Lock Screen Only**, or **Home + Lock Screen**.

## Development

- **Windows (C# / WPF, zero NuGet dependencies)**: `powershell -ExecutionPolicy Bypass -File .\build_installer.ps1`
- **macOS (Swift / SwiftUI, zero SwiftPM dependencies)**: `bash macos/build_dmg.sh v0.3` ([`.github/workflows/build-macos.yml`](.github/workflows/build-macos.yml))
- **Android (Kotlin / Jetpack Compose Material 3)**: `bash android/build_apk.sh v0.3` ([`.github/workflows/build-android.yml`](.github/workflows/build-android.yml))

Project layout:

- `src/` & `tests/`: Windows WPF desktop app, multi-language Setup installer, Uninstaller, and automated test suite
- `macos/`: native macOS Swift + SwiftUI app and dual-architecture `.dmg` packager
- `android/`: native Android Kotlin + Jetpack Compose app, JUnit unit tests, and signed `.apk` packager
- `.github/workflows/`: GitHub Actions CI/CD workflows for macOS (`.dmg`) and Android (`.apk`)

## License

[MIT](LICENSE).

BingDailyWallpaper is an independent open-source project and is not affiliated with Microsoft, Apple, or Google. Daily featured photographs and captions belong to Microsoft Bing and their respective photographers and agencies, and are intended for personal wallpaper use only.
