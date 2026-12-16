## Whale 外观 0.6.8

- **修复最小化恢复与 `Alt+Tab` 切回 DSH 时壁纸闪黑/晚亮的问题**（纯前端 `client.js` 优化）：
  - **视口校验无缝保画（Restore Hold）**：窗口最小化或被全屏遮挡进入 `document.hidden` 时，保留已绘制且对齐的壁纸画布层，切回 DSH 瞬间立即呈现壁纸、在 700ms 有界宽限内无缝衔接最新实时帧；若最小化期间窗口位置/尺寸/DPI 发生变化，仍会立刻撤画避免错位。同时对最小化瞬间 `IsIconic` 早于 `visibilitychange` 触发的 15ms 竞态与偶发瞬态抖动提供 150ms 有界缓冲。
  - **1.5 秒切后台防抖**：短时间 `Alt+Tab` 切窗不再立刻将原生采集降频到 3 FPS，切回零唤醒延迟；持续最小化/后台超过 1.5 秒仍正常降频至 3 FPS 省电。
  - **恢复瞬间立即解码**：`visibilitychange` 恢复可见时直接启动缓存最新帧的 `createImageBitmap` 解码，省去额外等待一帧 `rAF` 的空窗。

面向 Windows x64，桌面实测使用 DSH 0.3.0-rc.2（兼容 0.2.2-rc.5）。本次为纯前端修复，全部原生二进制与第三方组件与 0.6.7 保持逐字节一致。Wallpaper Engine 集成需要 .NET 10 x64 运行时。

下载 `dsh-whale-mist-0.6.8-windows-x64.zip` 及同名校验文件，按包内 `INSTALL.md` 安装。
