## Whale 外观 0.6.3

- **适配 DeepSeek Harness `0.3.0-rc.2`**：更新 `engines.dsh` 与前端 `peerDependencies` 声明，支持 DSH `0.3.0-rc.2`（同时保留 `0.2.2-rc.5` 兼容）。
- **适配新版 UI 样式与 DOM 结构**：更新 `ui-layout`、`ui-conversation`、`ui-sidebar` 在 `0.3.0-rc.2` 中的 CSS Modules 选择器（含侧栏底部 `scrollFade` 改名与容错匹配），并适配 `conversation.content:views` 包装层以保持消息区防穿透裁剪生效。
- **修复 Windows 顶栏与右上角按钮区域透明显示**：壁纸启用时顶部标题栏跟随界面透明度呈现半透明，并同步刷新 Windows 原生 `titleBarOverlay`（最小化/最大化/关闭区域）使其透明融合。
- **兼容新版 WebServer 鉴权**：`/whale-appearance/sidebar-bootstrap` 优先识别 `0.3.0-rc.2` `webServer.register` 传入的已鉴权 `peer`，同时保留旧版 `connection.admit` 兜底。

面向 Windows x64，桌面实测使用 DSH 0.3.0-rc.2。原生助手（WallpaperProbe、DailyFixedCanvas、DesktopRuntimeQuery、whale-icon-helper）及第三方组件与 0.6.2 保持逐字节一致。Wallpaper Engine 集成需要 .NET 10 x64 运行时。

下载 `dsh-whale-mist-0.6.3-windows-x64.zip` 及同名校验文件，按包内 `INSTALL.md` 安装。
