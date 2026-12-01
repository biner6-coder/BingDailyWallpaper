<div align="center">

<img src="assets/logo.png" width="96" alt="BingDailyWallpaper 图标">

# BingDailyWallpaper

**每天自动换上微软必应的高清壁纸，安静待在托盘里。**

面向 Windows 10 和 Windows 11 的必应每日壁纸工具：没有广告，没有多余打扰，只有每天一张高清风景。<br>
按设定时间自动拉取 1080P 与 4K 原图、换好桌面与锁屏；电脑没开也会在开机联网后自动补上。<br>
<sub>本软件使用 <b>Google Antigravity</b> 辅助开发。</sub>

**中文** · [English](README.en.md)

<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="下载安装包" src="https://img.shields.io/badge/%E4%B8%8B%E8%BD%BD%20EXE-0d9f6e?style=for-the-badge&logo=windows&logoColor=white"></a>
<a href="#安装"><img alt="安装说明" src="https://img.shields.io/badge/%E5%AE%89%E8%A3%85%E8%AF%B4%E6%98%8E-1f6feb?style=for-the-badge&logo=powershell&logoColor=white"></a>

<a href="https://github.com/biner6-coder/BingDailyWallpaper/releases/latest"><img alt="版本" src="https://img.shields.io/github/v/release/biner6-coder/BingDailyWallpaper?style=flat-square&label=%E7%89%88%E6%9C%AC&color=2997ff"></a>
<a href="LICENSE"><img alt="许可证 MIT" src="https://img.shields.io/badge/%E8%AE%B8%E5%8F%AF%E8%AF%81-MIT-555555?style=flat-square"></a>
<img alt="Windows 10 / 11 x64" src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078d4?style=flat-square&logo=windows&logoColor=white">
<img alt="Built with Google Antigravity" src="https://img.shields.io/badge/Built%20with-Google%20Antigravity-4285F4?style=flat-square&logo=google&logoColor=white">

![BingDailyWallpaper 今日壁纸界面](docs/img/today.png)

| 白天主题 | 黑夜主题 |
|:---:|:---:|
| <img src="docs/img/settings.png" alt="白天主题设置界面"> | <img src="docs/img/dark.png" alt="黑夜主题设置界面"> |

</div>

## 功能

<p align="center">
  <img src="docs/img/history.png" width="88%" alt="本地历史壁纸列表，可一键切换桌面与锁屏">
</p>

- **微软必应官方图源**：直接从微软 Bing 官方每日壁纸接口获取图片、标题与拍摄地版权故事，内置主备节点自动切换，国内和海外网络都能稳定拉取。
- **1080P 与 4K 分目录保存**：可以选只下 `1080P`、只下 `4K UHD`，或者两个都下（两个都下时默认优先用 4K 设为壁纸）。两个清晰度各自存进独立的文件夹，默认放在系统「图片」目录下，也能分别改成任意盘符路径。
- **一键下载前几天壁纸**：刚装好还没有历史壁纸时，在设置里点一下「下载前几天壁纸」（可选前 3 / 7 / 14 天），就能把近期的必应壁纸一次性拉到本地壁纸库随时切换。
- **定时更新与开机补更**：默认每天早上 `08:00` 自动更新，可在设置里改成任意时间；如果到点时电脑关着或休眠，下次开机、唤醒或连上网后会自动补更当天的壁纸。
- **多地区图源切换**：默认使用中国区（`zh-CN`），支持切换美国（`en-US`）、日本（`ja-JP`）、英国（`en-GB`）、德国（`de-DE`）、法国（`fr-FR`）、中国香港（`zh-HK`）、中国台湾（`zh-TW`）等 15 个必应地区源。
- **五国语言与白天/黑夜主题**：安装向导和主程序均内置 **简体中文、繁體中文、English、日本語、한국어** 五种语言实时切换，并提供白天/黑夜两套配色主题（同步适配系统深色标题栏）。
- **过期自动清理**：默认保留最近 `30` 天的壁纸，超期的旧图自动清掉；天数可以自己填，想永久收藏也可以直接关掉自动清理（当前正在用的壁纸不会被删）。
- **历史画廊、锁屏同步与在线更新**：主界面带本地历史壁纸列表，点一下就能换回桌面或设为 Windows 锁屏；设置页内置版本信息、GitHub 仓库直达与在线检查更新功能。

<a id="安装"></a>

## 安装

安装包内置了完整运行时，不需要额外安装 `.NET` 或任何运行库，装完也能随时干净卸载。

1. 到 [Releases](https://github.com/biner6-coder/BingDailyWallpaper/releases/latest) 下载最新的 `BingDailyWallpaper_v0.2-windows-x64.exe`。
2. 双击运行安装向导：
   - 右上角可切换安装界面语言（简体中文 / 繁體中文 / English / 日本語 / 한국어），选好的语言会自动同步给安装后的主程序。
   - 选择安装目录（默认 `C:\Program Files\BingDailyWallpaper`，也可以改到其他盘）。
   - 按需勾选「生成桌面快速启动图标」「在开始菜单建立快速启动图标」和「开机自动启动」。
3. 点「立即安装」，完成后启动即可自动拉取并换上今天的必应壁纸。

### 卸载

打开 Windows **控制面板 → 程序和功能（卸载程序）** 或 **系统设置 → 应用 → 安装的应用**，找到 `BingDailyWallpaper` 点卸载即可。卸载程序只清理软件本身、快捷方式和注册表项，**默认保留你已经下载在照片目录里的所有壁纸图片**。

## 开发

代码采用原生 C# / WPF 编写，**零第三方 NuGet 包依赖**。本地构建需要 Windows 10/11 与 `.NET 8 SDK`。

```powershell
# 运行自动化测试套件
dotnet run --project tests/BingDailyWallpaper.Tests/BingDailyWallpaper.Tests.csproj -c Release

# 还原 win-x64 运行时并一键打包生成 BingDailyWallpaper_v0.2-windows-x64.exe
dotnet restore BingDailyWallpaper.sln -r win-x64
powershell -ExecutionPolicy Bypass -File .\build_installer.ps1
```

工程目录说明：

- `src/BingDailyWallpaper/`：主程序（WPF 界面、五国语言与深浅色主题引擎、系统托盘、必应接口、往期下载、定时补更、自动清理与在线检查更新）
- `src/BingDailyWallpaper.Setup/`：多语言安装向导工程（打包生成单文件 `BingDailyWallpaper_v0.2-windows-x64.exe`）
- `src/BingDailyWallpaper.Uninstaller/`：控制面板多语言卸载程序（`Uninstall.exe`）
- `tests/BingDailyWallpaper.Tests/`：配置、多语言字典、深浅主题、往期拉取、定时补更、保留期清理与版本检查自动化测试

## 许可

[MIT](LICENSE)。

BingDailyWallpaper 是独立的开源项目，与 Microsoft 无关。每日精选壁纸图片及说明文字版权归微软必应（Microsoft Bing）及各摄影师、图库原作者所有，仅供个人桌面壁纸使用。
