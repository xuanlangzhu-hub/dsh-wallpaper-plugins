## Whale 外观 0.6.5

- **修复视频与网页壁纸无法使用「固定取景」的问题**：重编 `DailyFixedCanvas.exe`（[WallpaperClientProof.cs](native/fixed-canvas/WallpaperClientProof.cs)），使 `--prove-client` 与场景壁纸 `--prove-source-geometry` 一致，不再对已被 `WallpaperProbe.exe` 捕获的 Wallpaper Engine 离屏窗口重复调用 WGC `CreateForWindow`（解决 `source-proof` 阶段 `0x80070057 / ArgumentException` 失败），同时继续通过 DWM 客户区核验与主捕获实时帧尺寸校验保证裁剪边界准确。
- **加固固定取景偶发快速闪黑防护**：
  - 宿主侧（`fixed-canvas-service.mjs`）对单帧瞬态 `'native-unavailable'` 不再立即下发 `available: false` 强制撤画，避免高频 Win32 窗口采样抖动引发 ~65ms 瞬闪；最小化、停止、渲染进程替换等明确撤画仍立即生效。
  - 前端（`client.js`）在窗口位置（`screenX/screenY`）、尺寸、DPI 与视口完全一致时，合入最多 150ms 的有界定格保护（`frameHold`），并将已绑定同版本坐标迟到容忍放宽至 400ms；明确撤画、移动/缩放、最小化与帧过期仍按原契约立即生效。

面向 Windows x64，桌面实测使用 DSH 0.3.0-rc.2（兼容 0.2.2-rc.5）。第三方组件与 0.6.4 保持逐字节一致；`DailyFixedCanvas.exe` / `DailyFixedCanvas.dll` 已基于 .NET 10 SDK 重编并通过全部 74 项原生自检。Wallpaper Engine 集成需要 .NET 10 x64 运行时。

下载 `dsh-whale-mist-0.6.5-windows-x64.zip` 及同名校验文件，按包内 `INSTALL.md` 安装。
