<div align="center">

<img src="assets/logo.png" width="96" alt="BingDailyWallpaper 图标">

# BingDailyWallpaper

**把微软必应的每日高清风景带到你的桌面与掌心，安静无打扰。**

面向 **Windows 10 / 11**、**macOS（Apple Silicon & Intel）** 与 **Android（竖屏手机 / 折叠屏 / Pad）** 的必应每日壁纸工具：没有广告，没有多余打扰。<br>
桌面端支持按设定时间自动拉取 1080P 与 4K 原图更换壁纸；安卓端支持官方竖版与横版图源、四种屏幕形态适配与触控手动三选一设壁纸。<br>
<sub>本软件使用 <b>Google Antigravity</b> 辅助开发。</sub>

**中文** · [English](README.en.md)

<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="下载 Windows EXE" src="https://img.shields.io/badge/%E4%B8%8B%E8%BD%BD%20Windows%20EXE-0d9f6e?style=for-the-badge&logo=windows&logoColor=white"></a>
<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="下载 macOS DMG" src="https://img.shields.io/badge/%E4%B8%8B%E8%BD%BD%20macOS%20DMG-111827?style=for-the-badge&logo=apple&logoColor=white"></a>
<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="下载 Android APK" src="https://img.shields.io/badge/%E4%B8%8B%E8%BD%BD%20Android%20APK-2563eb?style=for-the-badge&logo=android&logoColor=white"></a>

<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="版本" src="https://img.shields.io/github/v/release/biner6-coder/BingDailyWallpaper?style=flat-square&label=%E7%89%88%E6%9C%AC&color=2997ff"></a>
<a href="LICENSE"><img alt="许可证 MIT" src="https://img.shields.io/badge/%E8%AE%B8%E5%8F%AF%E8%AF%81-MIT-555555?style=flat-square"></a>
<img alt="Windows 10 / 11 x64" src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078d4?style=flat-square&logo=windows&logoColor=white">
<img alt="macOS 13+ arm64 & x86_64" src="https://img.shields.io/badge/macOS%2013%2B-arm64%20%7C%20x86__64-111827?style=flat-square&logo=apple&logoColor=white">
<img alt="Android 8.0+" src="https://img.shields.io/badge/Android-8.0%2B%20APK-3ddc84?style=flat-square&logo=android&logoColor=black">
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
- **桌面端（Windows & macOS）自动更新与分目录保存**：支持 `1080P`、`4K UHD` 或两个都下（优先用 4K 设为桌面壁纸）并分目录保存在系统「图片」文件夹；支持启动后延迟 `x` 分钟自动获取以及手动设定 24 小时制每日定时更换时间。
- **移动端（Android）四种屏幕形态与三选一设壁纸**：采用零后台常驻的轻量化触控交互设计，内置 **普通竖屏**（官方 `1080×1920` 焦点竖版图源）、**左右折叠屏**（同时拉取竖版外屏与横版大屏图源，动态双栏响应式界面）、**上下折叠屏**（Flip 修长竖屏比例智能居中满屏适配）与 **Pad 模式**（支持 `1080P` 与 `4K` 横版多列画廊）；手动点击“设为壁纸”时支持选择 **单独设为桌面壁纸 / 单独设为锁屏壁纸 / 桌面壁纸 + 锁屏壁纸**。
- **拉取前几天的壁纸**：在设置里选择前 3 / 7 / 14 天并点击下载，即可把近期的必应壁纸批量拉到本地历史壁纸库随时切换。
- **16 个地区图源切换**：默认使用中国区（`zh-CN`），支持切换美国（`en-US`）、日本（`ja-JP`）、韩国（`ko-KR`）、英国（`en-GB`）、德国（`de-DE`）、法国（`fr-FR`）、中国香港（`zh-HK`）、中国台湾（`zh-TW`）等必应地区源。
- **五国语言与白天/黑夜主题**：全平台内置 **简体中文、繁體中文、English、日本語、한국어** 五种语言实时切换（连同今日壁纸标题与版权介绍一并纯正本地化），并提供白天/黑夜两套配色主题。
- **过期自动清理与在线检查更新**：默认保留最近 `30` 天的壁纸（可自定义天数或关闭自动清理，当前正在使用的壁纸受保护不会被删）；设置页内置版本信息、GitHub 仓库直达与在线检查更新功能。

<a id="安装"></a>

## 安装

前往 [Releases](https://github.com/biner6-coder/BingDailyWallpaper/releases/latest) 根据你的系统选择对应安装包：

### 1. Windows 10 / 11（`x64`）

安装包内置了完整运行时，不需要额外安装 `.NET` 或任何运行库。

1. 下载 `BingDailyWallpaper_v0.3-windows-x64.exe` 并双击运行。
2. 右上角可切换安装界面语言（简体中文 / 繁體中文 / English / 日本語 / 한국어），选择安装目录（默认 `C:\Program Files\BingDailyWallpaper`），按需勾选桌面快捷方式、开始菜单快捷方式与开机自启。
3. 点击「立即安装」即可使用。可在 **控制面板 → 程序和功能** 中随时干净卸载（默认保留已下载壁纸）。

### 2. macOS 13+（Apple Silicon `arm64` / Intel `x86_64`）

采用原生 Swift + SwiftUI 编写，按芯片架构拆分为两个独立 `.dmg` 安装包：

- **Apple M1 / M2 / M3 / M4 芯片 Mac**：下载 `BingDailyWallpaper_v0.3-macos-arm64.dmg`
- **Intel 芯片 Mac**：下载 `BingDailyWallpaper_v0.3-macos-x86_64.dmg`

1. 双击打开 `.dmg` 镜像，将 `BingDailyWallpaper.app` 拖入 `Applications`（应用程序）文件夹。
2. 若首次启动提示“无法验证开发者”，可在终端执行一次放行命令（或在 **系统设置 → 隐私与安全性** 中点击“仍要打开”）：
   ```bash
   sudo xattr -rd com.apple.quarantine /Applications/BingDailyWallpaper.app
   ```

### 3. Android 8.0+（手机 / 左右折叠屏 / 上下折叠屏 / Pad 平板）

采用原生 Kotlin + Jetpack Compose（Material 3）编写，无任何后台常驻服务：

1. 下载 `BingDailyWallpaper_v0.3-android.apk` 到手机、折叠屏或安卓平板直接点击安装。
2. 首次启动会自动根据屏幕比例匹配默认设备模式，也可在 **设置 → 设备屏幕适配模式** 中随时手动切换 **普通竖屏 / 左右折叠屏 / 上下折叠屏 / Pad 模式**。
3. 下载的壁纸自动同步至系统相册 `Pictures/BingDailyWallpaper/` 目录；在「今日壁纸」或「本地历史」点选壁纸即可弹出 **单独设为桌面 / 单独设为锁屏 / 桌面+锁屏** 选项一键应用。

## 开发

- **Windows 端**：原生 C# / WPF（零第三方 NuGet 包依赖），执行 `powershell -ExecutionPolicy Bypass -File .\build_installer.ps1` 构建 `.exe` 安装包。
- **macOS 端**：原生 Swift / SwiftUI（零第三方 Swift Package 依赖），执行 `bash macos/build_dmg.sh v0.3` 同时构建 `x86_64` 与 `arm64` 双 `.dmg` 安装包（GitHub Actions 工作流：[`.github/workflows/build-macos.yml`](.github/workflows/build-macos.yml)）。
- **Android 端**：原生 Kotlin / Jetpack Compose（Material 3），执行 `bash android/build_apk.sh v0.3` 运行单元测试并构建已签名的 Release `.apk`（GitHub Actions 工作流：[`.github/workflows/build-android.yml`](.github/workflows/build-android.yml)）。

工程目录说明：

- `src/` & `tests/`：Windows 主程序、安装向导、卸载程序及自动化测试套件
- `macos/`：macOS 原生 Swift + SwiftUI 工程与双架构 `.dmg` 打包脚本
- `android/`：Android 原生 Kotlin + Jetpack Compose 工程、JUnit 测试与 `.apk` 签名打包脚本
- `.github/workflows/`：macOS 双架构 `.dmg` 与 Android `.apk` 云端自动编译发布工作流

## 许可

[MIT](LICENSE)。

BingDailyWallpaper 是独立的开源项目，与 Microsoft、Apple 或 Google 无关。每日精选壁纸图片及说明文字版权归微软必应（Microsoft Bing）及各摄影师、图库原作者所有，仅供个人设备壁纸使用。
