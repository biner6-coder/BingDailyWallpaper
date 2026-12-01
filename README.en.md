<div align="center">

<img src="assets/logo.png" width="96" alt="BingDailyWallpaper icon">

# BingDailyWallpaper

**Bing's photo of the day for Windows 10 and 11, quietly kept fresh.**

A lightweight desktop app for Windows 10 and Windows 11 with no ads, no feeds, and no extra clutter:<br>
fetches Microsoft Bing's daily wallpaper in 1080P and 4K UHD on your schedule, saves each resolution to its own folder, and catches up automatically if your PC was off.

[中文](README.md) · **English**

<a href="https://github.com/fengbiner6-coder/BingDailyWallpaper/releases/latest"><img alt="Download EXE" src="https://img.shields.io/badge/Download%20EXE-0d9f6e?style=for-the-badge&logo=windows&logoColor=white"></a>
<a href="#install"><img alt="Install" src="https://img.shields.io/badge/Install-1f6feb?style=for-the-badge&logo=powershell&logoColor=white"></a>

<a href="https://github.com/fengbiner6-coder/BingDailyWallpaper/releases/latest"><img alt="Version" src="https://img.shields.io/github/v/release/pengchujin/BingDailyWallpaper?style=flat-square&label=version&color=2997ff"></a>
<a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-555555?style=flat-square"></a>
<img alt="Windows 10 / 11" src="https://img.shields.io/badge/Windows-10%20%2F%2011-0078d4?style=flat-square&logo=windows&logoColor=white">
<img alt="Zero Extra Dependencies" src="https://img.shields.io/badge/runtime-self--contained-0d9f6e?style=flat-square">

![BingDailyWallpaper Today view](docs/img/today.png)

</div>

## Features

<p align="center">
  <img src="docs/img/history.png" width="49%" alt="Local wallpaper history with one-click desktop and lock screen switching">
  <img src="docs/img/settings.png" width="49%" alt="Resolution, separate folders, daily schedule, region, and auto-cleanup settings">
</p>

- **Official Microsoft Bing feed**: pulls the daily photo, title, and photographer story straight from Microsoft Bing's official archive endpoint, with automatic endpoint failover.
- **Separate 1080P and 4K folders**: download `1080P` only, `4K UHD` only, or both at once (when both are downloaded, the 4K image is applied to your desktop first). Each resolution has its own configurable folder, defaulting to your system `Pictures` directory.
- **Scheduled updates & missed-boot catch-up**: updates daily at `08:00` by default (configurable to any minute of the day). If your PC is powered off, asleep, or offline at the scheduled time, it automatically catches up once the machine wakes and reconnects.
- **15 Bing regions**: defaults to China (`zh-CN`), with built-in switching for the US (`en-US`), Japan (`ja-JP`), UK (`en-GB`), Germany (`de-DE`), France (`fr-FR`), Hong Kong (`zh-HK`), Taiwan (`zh-TW`), Canada, Australia, and more.
- **Automatic cleanup**: keeps the last `30` days of wallpapers by default, accepts any custom day count, and can be turned off completely if you want to keep every photo forever (the active desktop wallpaper is always protected).
- **Local history & Lock Screen sync**: browse previously downloaded wallpapers inside the app and apply any of them to your desktop or Windows Lock Screen in one click, or sync the Lock Screen automatically on every daily change.
- **System tray & startup**: starts quietly in the system tray at login so daily schedules keep running when you close the main window.

<a id="install"></a>

## Install

The installer bundles a self-contained runtime — no separate `.NET` download is required on a clean Windows 10 or Windows 11 PC.

1. Download `BingDailyWallpaper_v0.1.exe` from [Releases](https://github.com/fengbiner6-coder/BingDailyWallpaper/releases/latest).
2. Run the setup wizard:
   - Choose any installation folder (defaults to `C:\Program Files\BingDailyWallpaper`).
   - Choose whether to create a **Desktop** shortcut, a **Start Menu** shortcut, and **Start with Windows**.
3. Click **Install** and launch the app to fetch today's Bing wallpaper right away.

### Uninstall

Open **Control Panel → Programs and Features** (or **Windows Settings → Apps → Installed apps**), select `BingDailyWallpaper`, and click **Uninstall**. The uninstaller removes the app, shortcuts, and registry entries while **preserving all wallpapers you have already downloaded** in your Pictures folders.

## Development

Written in native C# / WPF with **zero third-party NuGet dependencies**. Building from source requires Windows 10/11 and the `.NET 8 SDK`.

```powershell
# Run the automated unit & integration test suite
dotnet run --project tests/BingDailyWallpaper.Tests/BingDailyWallpaper.Tests.csproj -c Release

# Restore the win-x64 runtime and build the standalone BingDailyWallpaper_v0.1.exe installer
dotnet restore BingDailyWallpaper.sln -r win-x64
powershell -ExecutionPolicy Bypass -File .\build_installer.ps1
```

Project layout:

- `src/BingDailyWallpaper/`: main desktop app (WPF UI, system tray, Bing API client, Win32/WinRT wallpaper & lock screen setters, scheduler, cleanup, history)
- `src/BingDailyWallpaper.Setup/`: setup wizard project producing the single-file `BingDailyWallpaper_v0.1.exe` installer
- `src/BingDailyWallpaper.Uninstaller/`: Control Panel uninstaller (`Uninstall.exe`)
- `tests/BingDailyWallpaper.Tests/`: automated tests for settings, archive parsing, missed-boot scheduling, retention cleanup, and history discovery

## License

[MIT](LICENSE).

BingDailyWallpaper is an independent open-source project and is not affiliated with Microsoft. Daily featured photographs and captions belong to Microsoft Bing and their respective photographers and agencies, and are intended for personal desktop wallpaper use only.
