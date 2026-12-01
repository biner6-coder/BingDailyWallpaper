<div align="center">

<img src="assets/logo.png" width="96" alt="BingDailyWallpaper 图标">

# BingDailyWallpaper

**每天自动换上微软必应的高清壁纸，安静待在托盘里。**

面向 Windows 10 和 Windows 11 的必应每日壁纸工具：没有广告，没有多余打扰，只有每天一张高清风景。<br>
按设定时间自动拉取 1080P 与 4K 原图、换好桌面与锁屏；电脑没开也会在开机联网后自动补上。

**中文** · [English](README.en.md)

<a href="https://github.com/fengbiner6-coder/BingDailyWallpaper/releases/latest"><img alt="下载安装包" src="https://img.shields.io/badge/%E4%B8%8B%E8%BD%BD%20EXE-0d9f6e?style=for-the-badge&logo=windows&logoColor=white"></a>
<a href="#安装"><img alt="安装说明" src="https://img.shields.io/badge/%E5%AE%89%E8%A3%85%E8%AF%B4%E6%98%8E-1f6feb?style=for-the-badge&logo=powershell&logoColor=white"></a>

<a href="https://github.com/fengbiner6-coder/BingDailyWallpaper/releases/latest"><img alt="版本" src="https://img.shields.io/github/v/release/pengchujin/BingDailyWallpaper?style=flat-square&label=%E7%89%88%E6%9C%AC&color=2997ff"></a>
<a href="LICENSE"><img alt="许可证 MIT" src="https://img.shields.io/badge/%E8%AE%B8%E5%8F%AF%E8%AF%81-MIT-555555?style=flat-square"></a>
<img alt="Windows 10 / 11" src="https://img.shields.io/badge/Windows-10%20%2F%2011-0078d4?style=flat-square&logo=windows&logoColor=white">
<img alt="零第三方依赖" src="https://img.shields.io/badge/%E4%BE%9D%E8%B5%96-%E8%87%AA%E5%8C%85%E5%90%AB%E5%85%8D%E8%A3%85%E7%8E%AF%E5%A2%83-0d9f6e?style=flat-square">

![BingDailyWallpaper 今日壁纸界面](docs/img/today.png)

</div>

## 功能

<p align="center">
  <img src="docs/img/history.png" width="49%" alt="本地历史壁纸列表，可一键切换桌面与锁屏">
  <img src="docs/img/settings.png" width="49%" alt="分辨率、独立双目录、定时获取与自动清理设置">
</p>

- **微软必应官方图源**：直接从微软 Bing 官方每日壁纸接口获取图片、标题与拍摄地版权故事，内置主备节点自动切换，国内和海外网络都能稳定拉取。
- **1080P 与 4K 分目录保存**：可以选只下 `1080P`、只下 `4K UHD`，或者两个都下（两个都下时默认优先用 4K 设为壁纸）。两个清晰度各自存进独立的文件夹，默认放在系统「图片」目录下，也能分别改成任意盘符路径。
- **定时更新与开机补更**：默认每天早上 `08:00` 自动更新，可在设置里改成任意时间；如果到点时电脑关着或休眠，下次开机、唤醒或连上网后会自动补更当天的壁纸。
- **多地区图源切换**：默认使用中国区（`zh-CN`），支持切换美国（`en-US`）、日本（`ja-JP`）、英国（`en-GB`）、德国（`de-DE`）、法国（`fr-FR`）、中国香港（`zh-HK`）、中国台湾（`zh-TW`）等 15 个必应地区源。
- **过期自动清理**：默认保留最近 `30` 天的壁纸，超期的旧图自动清掉；天数可以自己填，想永久收藏也可以直接关掉自动清理（当前正在用的壁纸不会被删）。
- **历史画廊与锁屏同步**：主界面带本地历史壁纸列表，以前下载过的壁纸点一下就能换回桌面或设为 Windows 锁屏；支持更换壁纸时自动同步锁屏。
- **托盘常驻与开机自启**：开机静默缩在右下角系统托盘运行，关闭主窗口不会中断后台定时任务；右键托盘图标可以随时立即更新或打开壁纸文件夹。

<a id="安装"></a>

## 安装

安装包内置了完整运行时，不需要额外安装 `.NET` 或任何运行库，装完也能随时干净卸载。

1. 到 [Releases](https://github.com/fengbiner6-coder/BingDailyWallpaper/releases/latest) 下载最新的 `BingDailyWallpaper_v0.1.exe`。
2. 双击运行安装向导：
   - 选择安装目录（默认 `C:\Program Files\BingDailyWallpaper`，也可以改到其他盘）。
   - 按需勾选「生成桌面快速启动图标」「在开始菜单建立快速启动图标」和「开机自动启动」。
3. 点「立即安装」，完成后启动即可自动拉取并换上今天的必应壁纸。

### 卸载

打开 Windows **控制面板 → 程序和功能（卸载程序）** 或 **系统设置 → 应用 → 安装的应用**，找到 `BingDailyWallpaper` 点卸载即可。卸载程序只清理软件本身、快捷方式和注册表项，**默认保留你已经下载在照片目录里的所有壁纸图片**。

## 开发

代码采用原生 C# / WPF 编写，**零第三方 NuGet 包依赖**。本地构建需要 Windows 10/11 与 `.NET 8 SDK`。

```powershell
# 运行单元测试与集成测试
dotnet run --project tests/BingDailyWallpaper.Tests/BingDailyWallpaper.Tests.csproj -c Release

# 还原 win-x64 运行时并一键打包生成 BingDailyWallpaper_v0.1.exe
dotnet restore BingDailyWallpaper.sln -r win-x64
powershell -ExecutionPolicy Bypass -File .\build_installer.ps1
```

工程目录说明：

- `src/BingDailyWallpaper/`：主程序（WPF 界面、系统托盘、必应接口、壁纸/锁屏原生调用、定时补更与自动清理）
- `src/BingDailyWallpaper.Setup/`：安装向导工程（打包生成单文件 `BingDailyWallpaper_v0.1.exe`）
- `src/BingDailyWallpaper.Uninstaller/`：控制面板卸载程序（`Uninstall.exe`）
- `tests/BingDailyWallpaper.Tests/`：配置、接口解析、定时补更、保留期清理与历史画廊自动化测试

## 许可

[MIT](LICENSE)。

BingDailyWallpaper 是独立的开源项目，与 Microsoft 无关。每日精选壁纸图片及说明文字版权归微软必应（Microsoft Bing）及各摄影师、图库原作者所有，仅供个人桌面壁纸使用。
