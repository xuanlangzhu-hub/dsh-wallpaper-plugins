# Whale 外观 · DSH Wallpaper Plugins

[![GitHub Release](https://img.shields.io/github/v/release/xuanlangzhu-hub/dsh-wallpaper-plugins?label=GitHub%20Release)](https://github.com/xuanlangzhu-hub/dsh-wallpaper-plugins/releases/tag/dsh-whale-mist-v0.6.9)
[![npm](https://img.shields.io/npm/v/dsh-whale-mist?label=npm)](https://www.npmjs.com/package/dsh-whale-mist/v/0.6.9)
![Platform](https://img.shields.io/badge/platform-Windows%20x64-0078D6)
[![License: MIT](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)

**简体中文** | [English](README.en.md)

为 **DeepSeek Harness (DSH) Windows 桌面端** 提供鲸雾/鲸渊双主题、自定义配色与透明层次背景，以及 Wallpaper Engine 动态壁纸与「固定取景」集成。

<p align="center">
  <img src="https://github.com/xuanlangzhu-hub/dsh-wallpaper-plugins/releases/download/dsh-whale-mist-v0.6.2/whale-0.6.2-demo.webp" alt="Whale 外观 0.6.2 演示：透明动态壁纸、壁纸参数与固定取景拖窗" width="880" />
</p>

> 演示包含：壁纸播放与作者参数调节、透明主界面、图库切换、以及「固定取景」下拖动窗口与桌面背景无缝对齐。
>
> [下载高清演示视频（MP4）](https://github.com/xuanlangzhu-hub/dsh-wallpaper-plugins/releases/download/dsh-whale-mist-v0.6.2/whale-0.6.2-demo-github.mp4)

## 功能亮点

- **双主题与自定义配色**：提供「鲸雾」（浅色）与「鲸渊」（深色）主题；深色模式内置多款预设并支持自定义深色配色与强调色（同步应用于按钮、选中态、用户消息气泡、引用块等界面细节），支持文字可读性增强、本地图片/视频背景，以及亮度、遮罩、模糊、界面透明度实时调节。
- **Wallpaper Engine 图库与参数**：支持关键词搜索、分级筛选和系统文件夹选择器指定 Steam 库（「目录」按钮）；提供 **1080p / 2K** 清晰度与 **30 / 60 FPS** 帧率分档；播放中可调节作者参数以及音量、播放速度、对齐、翻转、图像筛选等支持的 Wallpaper Engine 播放设置。
- **固定取景（Fixed Canvas）**：按 DSH 窗口在屏幕上的实时位置裁剪显示壁纸对应区域，支持场景、MP4 视频与网页壁纸，拖动与缩放窗口时与桌面背景保持对齐；采用 TurboJPEG 编码，并在最小化及 `Alt+Tab` 切回时保持平滑衔接、自动降频省电。
- **跟随桌面壁纸**：根据主显示器的 Wallpaper Engine 当前选择在 DSH 内独立播放并自动同步。
- **空白会话可用**：从 DSH 左栏直接进入「Whale 外观」，在空白会话中也可展开右侧外观面板即时预览。

## 环境要求

| 项目 | 要求 | 说明 |
| --- | --- | --- |
| 操作系统 | Windows x64 | 仅支持 Windows 64 位桌面端 |
| 宿主版本 | DeepSeek Harness `^0.3.0-rc.2`（兼容 `0.2.2-rc.5`） | 0.6.9 已在 `0.3.0-rc.2` – `0.3.0-rc.3` 桌面端实测 |
| .NET 运行时 | **.NET 10 x64 运行时** | 仅使用 Wallpaper Engine 集成时需要 |
| Wallpaper Engine | Steam 正版 + 对应壁纸 | 仅使用 Wallpaper Engine 集成时需要；本地图片/视频背景无需安装 |

## 安装

> 安装或升级前，请先**正常退出 DSH 并备份当前设置**。

### 方式一：从 npm 安装（推荐）

在终端运行以下命令安装 [dsh-whale-mist@0.6.9](https://www.npmjs.com/package/dsh-whale-mist/v/0.6.9)：

```powershell
dsh plugin --profile desktop add dsh-whale-mist@0.6.9
```

### 方式二：从 GitHub Release 下载校验安装

<details>
<summary>展开查看 GitHub ZIP 下载与 SHA-256 校验步骤</summary>

1. 前往 [0.6.9 发行页](https://github.com/xuanlangzhu-hub/dsh-wallpaper-plugins/releases/tag/dsh-whale-mist-v0.6.9)，下载 `dsh-whale-mist-0.6.9-windows-x64.zip` 与同名 `.zip.sha256` 校验文件。
2. 核对校验值后解压，按包内 `INSTALL.md` 说明安装。

</details>

## 快速上手

1. 重新打开 DSH，点击左侧栏 **Whale 外观** 展开右侧面板。
2. 如需使用自定义 Steam 库，点击壁纸页的 **「目录」** 选择包含 `steamapps` 的文件夹，重启 DSH 后生效。
3. 选择本地图片/视频或 Wallpaper Engine 壁纸，在右侧调整亮度、遮罩、模糊、界面透明度、清晰度/帧率及「壁纸参数」。
4. 使用 **「固定取景」** 时，请先关闭**跟随桌面壁纸**。

## 实测范围与已知限制

- **固定取景**：当前在单屏 `2560 × 1440` 下验证了场景、MP4 和网页代表壁纸。
- **跟随桌面壁纸**：跟随主显示器选择独立播放；跟随查询限于已验证的 Wallpaper Engine 可执行文件版本，跟随不可用时，可尝试手动选择壁纸播放。
- **变更与问题反馈**：完整版本变更与已知限制见 [0.6.9 发行说明](release-sources/0.6.9/RELEASE_NOTES.md)。提交反馈时请附上插件版本、壁纸名称与复现步骤。

## 开发与构建

- 当前交付的运行源码、原生源码与构建配方见 [0.6.9 发行材料](release-sources/0.6.9/README.md)。
- 实测范围与项目进展见 [项目状态](docs/PROJECT_STATUS.md)。
- 共享开发目录 `dsh-whale-mist/` 中的旧 manifest 仅用于开发检查。

## 许可

项目源码采用 [MIT](LICENSE) 许可，随包第三方组件与条款见 [第三方声明](THIRD_PARTY_NOTICES.md)。

本项目从 [dsh-desktop](https://github.com/xuanlangzhu-hub/dsh-desktop) 工作区拆分。
