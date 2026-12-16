## Whale 外观 0.6.7

- **新增采集帧率分档（30 FPS 省电 / 60 FPS 流畅）**：在右侧「Whale 外观 → 壁纸 → 播放选项」中新增「采集帧率」两档切换（默认 `30 FPS（省电）`，可切换 `60 FPS（流畅）`），对手动播放、自动播放、跟随桌面壁纸与固定取景全部生效；后台/最小化仍自动降频至 3 FPS 省电。
- **大幅提速壁纸切换与启动响应**：
  - 原生 `SourceWindowHelper.Inspect` 直接返回进程 `startUtc`，彻底消除每次开/切壁纸冷启动 `powershell.exe` + WMI 查询造成的 0.6~1.2 秒卡顿。
  - `--we-open --wait-window-ms` 将打开壁纸、25ms 高频等待窗口就绪与离屏校验合并为单次原生调用（实测窗口就绪仅 ~240ms）；收紧关窗轮询间隔（250ms → 35ms）并在旧采集进程已确认关窗时跳过冗余二次进程启动。
- **修复固定取景播放时点选其他壁纸导致当前壁纸误停的问题**：分离「启动前选中校验」与「播放中保活策略」，浏览/选中图库里的其他壁纸（未点播放）时不再中断当前正在播放的固定取景壁纸。
- **大幅优化原生采集管线性能与帧步调（`WallpaperProbe.exe` 重编）**：
  - **零中间拷贝直出编码（`staging-direct`）**：复用的 D3D11 Staging 纹理映射指针直接送入 `TurboJPEG`（`Q85 + FastDct`），跳过每帧 `SoftwareBitmap` 分配与整帧逐行内存拷贝，且普通模式与固定取景统一默认启用 `turbojpeg.dll`。
  - **WGC `FrameArrived` 事件驱动唤醒与无漂移节拍**：消除空帧等待 `Task.Delay(2)` 带来的 15ms 系统时钟粒度抖动，自动贴合壁纸与 Wallpaper Engine 本体的实际出帧节奏。
  - **桌面实测（Windows x64）**：720p 单帧采集编码从 ~14.5ms 降至 ~6.0ms（CPU 从 17.8% 降至 6.6%）；2K 固定取景单帧从 ~24.0ms 降至 ~10.8ms、体积降 40%，60 FPS 档下实测可稳跑 60.0 FPS（CPU 约 12.9%）。

面向 Windows x64，桌面实测使用 DSH 0.3.0-rc.2（兼容 0.2.2-rc.5）。第三方组件与 `DailyFixedCanvas.exe` 与 0.6.6 逐字节一致；`WallpaperProbe.exe` / `WallpaperProbe.dll` 已基于 .NET 10 SDK 重编并通过全部原生自检。Wallpaper Engine 集成需要 .NET 10 x64 运行时。

下载 `dsh-whale-mist-0.6.7-windows-x64.zip` 及同名校验文件，按包内 `INSTALL.md` 安装。
