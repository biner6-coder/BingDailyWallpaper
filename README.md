<div align="center">

<img src="assets/logo.png" width="96" alt="BingDailyWallpaper 图标">

# BingDailyWallpaper

**每天自动换上微软必应的高清壁纸，安静待在托盘与菜单栏里。**

面向 **Windows 10 / 11** 与 **macOS（Apple Silicon & Intel）** 的必应每日壁纸工具：没有广告，没有多余打扰，只有每天一张高清风景。<br>
按设定时间自动拉取 1080P 与 4K 原图并换好桌面壁纸；支持启动后延迟获取与每日定时自动更新。<br>
<sub>本软件使用 <b>Google Antigravity</b> 辅助开发。</sub>

**中文** · [English](README.en.md)

<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="下载 Windows EXE" src="https://img.shields.io/badge/%E4%B8%8B%E8%BD%BD%20Windows%20EXE-0d9f6e?style=for-the-badge&logo=windows&logoColor=white"></a>
<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="下载 macOS DMG" src="https://img.shields.io/badge/%E4%B8%8B%E8%BD%BD%20macOS%20DMG-111827?style=for-the-badge&logo=apple&logoColor=white"></a>
<a href="#安装"><img alt="安装说明" src="https://img.shields.io/badge/%E5%AE%89%E8%A3%85%E8%AF%B4%E6%98%8E-1f6feb?style=for-the-badge&logo=github&logoColor=white"></a>

<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="版本" src="https://img.shields.io/github/v/release/biner6-coder/BingDailyWallpaper?style=flat-square&label=%E7%89%88%E6%9C%AC&color=2997ff"></a>
<a href="LICENSE"><img alt="许可证 MIT" src="https://img.shields.io/badge/%E8%AE%B8%E5%8F%AF%E8%AF%81-MIT-555555?style=flat-square"></a>
<img alt="Windows 10 / 11 x64" src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078d4?style=flat-square&logo=windows&logoColor=white">
<img alt="macOS 13+ arm64 & x86_64" src="https://img.shields.io/badge/macOS%2013%2B-arm64%20%7C%20x86__64-111827?style=flat-square&logo=apple&logoColor=white">
<img alt="Built with Google Antigravity" src="https://img.shields.io/badge/Built%20with-Google%20Antigravity-4285F4?style=flat-square&logo=google&logoColor=white">

![BingDailyWallpaper 今日壁纸界面](docs/img/today.png)

| 白天主题 | 黑夜主题 |
|:---:|:---:|
| <img src="docs/img/settings.png" alt="白天主题设置界面"> | <img src="docs/img/dark.png" alt="黑夜主题设置界面"> |

</div>

## 功能

<p align="center">
  <img src="docs/img/history.png" width="88%" alt="本地历史壁纸列表，可一键切换为当前桌面壁纸">
</p>

- **微软必应官方图源**：直接从微软 Bing 官方每日壁纸接口获取图片、标题与拍摄地版权故事，内置主备节点自动切换，国内和海外网络都能稳定拉取。
- **1080P 与 4K 分目录保存**：可以选只下 `1080P`、只下 `4K UHD`，或者两个都下（两个都下时默认优先用 4K 设为桌面壁纸）。两个清晰度各自存进独立的文件夹，默认放在系统「图片 (Pictures)」目录下，也能分别改成任意路径。
- **启动延迟更新与手动定时更换**：支持设置「启动本软件 `x` 分钟后自动获取一次最新壁纸并设为当前桌面壁纸」（默认 1 分钟），同时支持手动输入每日更换最新壁纸的时间（默认 `08:00`，更换前自动拉取一次最新壁纸）。
- **拉取前几天的壁纸**：在设置里选择前 3 / 7 / 14 天并点击下载，即可把近期的必应壁纸批量拉到本地历史壁纸库随时切换。
- **16 个地区图源切换**：默认使用中国区（`zh-CN`），支持切换美国（`en-US`）、日本（`ja-JP`）、韩国（`ko-KR`）、英国（`en-GB`）、德国（`de-DE`）、法国（`fr-FR`）、中国香港（`zh-HK`）、中国台湾（`zh-TW`）等必应地区源。
- **五国语言与白天/黑夜主题**：内置 **简体中文、繁體中文、English、日本語、한국어** 五种语言实时切换（连同今日壁纸标题与版权介绍一并纯正本地化），并提供白天/黑夜两套配色主题。
- **过期自动清理与在线检查更新**：默认保留最近 `30` 天的壁纸（可自定义天数或关闭自动清理，当前正在使用的壁纸受保护不会被删）；设置页内置版本信息、GitHub 仓库直达与在线检查更新功能。

<a id="安装"></a>

## 安装

前往 [Releases](https://github.com/biner6-coder/BingDailyWallpaper/releases/latest) 根据你的系统选择对应安装包：

### Windows 10 / 11（x64）

安装包内置了完整运行时，不需要额外安装 `.NET` 或任何运行库。

1. 下载 `BingDailyWallpaper_v0.3-windows-x64.exe` 并双击运行。
2. 右上角可切换安装界面语言（简体中文 / 繁體中文 / English / 日本語 / 한국어），选择安装目录（默认 `C:\Program Files\BingDailyWallpaper`），按需勾选桌面快捷方式、开始菜单快捷方式与开机自启。
3. 点击「立即安装」，完成后启动即可自动拉取并换上必应壁纸。
4. **卸载**：在 **控制面板 → 程序和功能** 或 **系统设置 → 应用 → 安装的应用** 中卸载 `BingDailyWallpaper`（默认保留你已下载在图片目录里的所有壁纸文件）。

### macOS 13+（Apple Silicon `arm64` / Intel `x86_64`）

采用原生 Swift + SwiftUI 编写，按芯片架构拆分为两个独立 `.dmg` 安装包，无需安装任何第三方依赖：

- **Apple M1 / M2 / M3 / M4 芯片 Mac**：下载 `BingDailyWallpaper_v0.3-macos-arm64.dmg`
- **Intel 芯片 Mac**：下载 `BingDailyWallpaper_v0.3-macos-x86_64.dmg`

1. 双击打开 `.dmg` 镜像，将 `BingDailyWallpaper.app` 拖入 `Applications`（应用程序）文件夹。
2. 由于开源版本未附加付费 Apple Developer ID 公证签名，若首次打开时 macOS 提示“无法验证开发者”或“已损坏”，可在终端执行一行命令放行，或在 **系统设置 → 隐私与安全性** 中点击“仍要打开”：
   ```bash
   sudo xattr -rd com.apple.quarantine /Applications/BingDailyWallpaper.app
   ```
3. 启动后应用会在顶部菜单栏常驻，默认将壁纸保存在 `~/Pictures/BingDailyWallpaper/1080P` 与 `4K` 目录（若在设置中自选其他目录，将通过 macOS 原生文件面板自动持久化读写授权）。

## 开发

Windows 端采用原生 C# / WPF（零第三方 NuGet 包依赖），macOS 端采用原生 Swift / SwiftUI（零第三方 Swift Package 依赖）。

### Windows 本地构建（需 `.NET 8 SDK`）

```powershell
# 运行自动化测试套件
dotnet run --project tests/BingDailyWallpaper.Tests/BingDailyWallpaper.Tests.csproj -c Release

# 还原 win-x64 运行时并打包生成 BingDailyWallpaper_v0.3-windows-x64.exe
dotnet restore BingDailyWallpaper.sln -r win-x64
powershell -ExecutionPolicy Bypass -File .\build_installer.ps1
```

### macOS 本地 / 云端构建（需 Xcode 15+ / Swift 5.9+）

```bash
# 同时编译并打包 x86_64 与 arm64 两个独立 .dmg 安装包（自动执行内置 --self-test 自检）
bash macos/build_dmg.sh v0.3
```

仓库亦内置了 [`.github/workflows/build-macos.yml`](.github/workflows/build-macos.yml) 工作流，由 GitHub Actions `macos-latest` 云端节点自动编译生成 `x86_64` 与 `arm64` 双安装包并上传至 GitHub Releases。

工程目录说明：

- `src/BingDailyWallpaper/`：Windows 主程序（WPF 界面、五国语言与深浅色主题、系统托盘、必应多语种接口、定时调度、往期拉取与自动清理）
- `src/BingDailyWallpaper.Setup/` & `src/BingDailyWallpaper.Uninstaller/`：Windows 多语言安装向导与控制面板卸载程序
- `tests/BingDailyWallpaper.Tests/`：Windows 端自动化单元测试与集成测试套件
- `macos/`：macOS 原生 Swift + SwiftUI 工程与双架构 `.dmg` 打包脚本（`build_dmg.sh`）
- `.github/workflows/build-macos.yml`：GitHub Actions macOS 双架构 `.dmg` 自动编译与发布工作流

## 许可

[MIT](LICENSE)。

BingDailyWallpaper 是独立的开源项目，与 Microsoft 或 Apple 无关。每日精选壁纸图片及说明文字版权归微软必应（Microsoft Bing）及各摄影师、图库原作者所有，仅供个人桌面壁纸使用。
