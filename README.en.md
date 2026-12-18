# Whale Appearance · DSH Wallpaper Plugins

[![GitHub Release](https://img.shields.io/github/v/release/xuanlangzhu-hub/dsh-wallpaper-plugins?label=GitHub%20Release)](https://github.com/xuanlangzhu-hub/dsh-wallpaper-plugins/releases/tag/dsh-whale-mist-v0.6.9)
[![npm](https://img.shields.io/npm/v/dsh-whale-mist?label=npm)](https://www.npmjs.com/package/dsh-whale-mist/v/0.6.9)
![Platform](https://img.shields.io/badge/platform-Windows%20x64-0078D6)
[![License: MIT](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)

[简体中文](README.md) | **English**

Brings dual Light/Dark themes (*Whale Mist* / *Whale Abyss*), customizable color palettes, translucent layered backgrounds, and **Wallpaper Engine** live wallpaper & **Fixed Canvas** integration to **DeepSeek Harness (DSH) Desktop on Windows**.

<p align="center">
  <img src="https://github.com/xuanlangzhu-hub/dsh-wallpaper-plugins/releases/download/dsh-whale-mist-v0.6.2/whale-0.6.2-demo.webp" alt="Whale Appearance 0.6.2 Demo: translucent live wallpaper, author properties, and Fixed Canvas window dragging" width="880" />
</p>

> Demo highlights: live wallpaper playback & author property controls, translucent UI layers, library switching, and **Fixed Canvas** keeping the wallpaper aligned with the desktop while dragging the window.
>
> [Download HD Demo Video (MP4)](https://github.com/xuanlangzhu-hub/dsh-wallpaper-plugins/releases/download/dsh-whale-mist-v0.6.2/whale-0.6.2-demo-github.mp4)

## Highlights

- **Dual Themes & Custom Colors**: Includes *Whale Mist* (light) and *Whale Abyss* (dark) themes. Dark mode provides built-in presets plus custom dark palette and accent color pickers (applied consistently across buttons, selections, user message bubbles, blockquotes, and more), enhanced text readability, local image/video backgrounds, and real-time brightness, scrim, blur, and UI opacity controls.
- **Wallpaper Engine Library & Properties**: Browse with keyword search, rating filters, and a native folder picker for custom Steam libraries. Offers **1080p / 2K** resolution tiers and **30 / 60 FPS** frame-rate presets, along with live author property controls and supported Wallpaper Engine playback settings (volume, playback rate, alignment, horizontal flip, image filters, etc.).
- **Fixed Canvas**: Crops and renders the wallpaper region matching the real-time screen coordinates of the DSH window—supporting Scene, MP4 video, and Web wallpapers—so the background stays seamlessly aligned with your desktop while moving or resizing the window. Powered by TurboJPEG encoding with smooth minimize / `Alt+Tab` restore handling and automatic background throttling.
- **Follow Desktop Wallpaper**: Automatically detects and independently plays the active Wallpaper Engine selection from your primary monitor inside DSH.
- **Works in Empty Sessions**: Open **Whale Appearance** directly from the DSH left sidebar to preview and configure themes or wallpapers even in a blank session.

## Requirements

| Item | Requirement | Notes |
| --- | --- | --- |
| OS | Windows x64 | Windows 64-bit desktop only |
| Host Version | DeepSeek Harness `^0.3.0-rc.2` (compatible with `0.2.2-rc.5`) | 0.6.9 verified on `0.3.0-rc.2` – `0.3.0-rc.3` Desktop |
| .NET Runtime | **.NET 10 x64 Runtime** | Required only for Wallpaper Engine integration |
| Wallpaper Engine | Official Steam version + wallpapers | Required only for Wallpaper Engine integration; not needed for local image/video backgrounds |

## Installation

> Before installing or upgrading, **quit DSH cleanly and back up your current settings**.

### Option 1: Install from npm (Recommended)

Run the following command in PowerShell to install [dsh-whale-mist@0.6.9](https://www.npmjs.com/package/dsh-whale-mist/v/0.6.9):

```powershell
dsh plugin --profile desktop add dsh-whale-mist@0.6.9
```

### Option 2: Download & Verify from GitHub Releases

<details>
<summary>Expand GitHub ZIP download and SHA-256 verification steps</summary>

1. Go to the [0.6.9 Release page](https://github.com/xuanlangzhu-hub/dsh-wallpaper-plugins/releases/tag/dsh-whale-mist-v0.6.9) and download `dsh-whale-mist-0.6.9-windows-x64.zip` along with its matching `.zip.sha256` checksum file.
2. Verify the SHA-256 checksum, extract the archive, and follow the included `INSTALL.md`.

</details>

## Quick Start

1. Relaunch DSH and click **Whale Appearance** in the left sidebar to open the right-side panel.
2. To use a custom Steam library, click the folder selector button on the Wallpaper tab, pick the folder containing `steamapps`, and restart DSH.
3. Choose a local image/video or a Wallpaper Engine wallpaper, then tune brightness, scrim, blur, UI opacity, resolution/FPS, and wallpaper properties in the panel.
4. Before enabling **Fixed Canvas**, turn off **Follow Desktop Wallpaper**.

## Tested Scope & Known Limitations

- **Fixed Canvas**: Verified on a single `2560 × 1440` display with representative Scene, MP4 video, and Web wallpapers.
- **Follow Desktop Wallpaper**: Mirrors the primary monitor's selection via independent playback. Detection depends on verified Wallpaper Engine executables; if auto-follow is unavailable, select and play wallpapers manually.
- **Changelog & Issues**: See the [0.6.9 Release Notes](release-sources/0.6.9/RELEASE_NOTES.md) for full changes and known limitations. When reporting issues, please include the plugin version, wallpaper title, and reproduction steps.

## Development & Build

- Release runtime sources, native helper sources, and reproducible build recipe: [0.6.9 Release Sources](release-sources/0.6.9/README.md).
- Test coverage and project progress: [Project Status](docs/PROJECT_STATUS.md).
- Legacy manifests in the shared `dsh-whale-mist/` development directory are kept for development checks only.

## License

Source code is licensed under the [MIT License](LICENSE). Bundled third-party components and terms are documented in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

Split from the [dsh-desktop](https://github.com/xuanlangzhu-hub/dsh-desktop) workspace.
