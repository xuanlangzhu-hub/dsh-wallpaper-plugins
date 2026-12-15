## Whale 外观 0.6.4

- **修复 Windows 下在线安装/更新插件触发 `EPERM` 导致壁纸组件丢失的问题**：新增内容寻址运行时资产镜像（`src/runtime-assets.js`），Host 启动时将 `assets/` 下的全部原生二进制（`whale-icon-helper.exe`、`DeepSeek-Harness.ico`、`WallpaperProbe.exe`、`DailyFixedCanvas.exe`、`DesktopRuntimeQuery.exe` 及同目录 DLL）按 SHA-256 指纹镜像至 `%LOCALAPPDATA%\Whale Appearance\runtime-assets\<group>-<hash16>\` 后再启动。
- **零占用 `node_modules\dsh-whale-mist\assets\`**：插件运行、播放壁纸或开启桌面跟随期间，包目录内不再存在被 Windows 锁定的运行中 `.exe`/`.dll`；在 DeepSeek Harness 运行中通过插件管理器安装其他插件或在线更新 `dsh-whale-mist` 时，不再发生 `ERR_PNPM_EPERM` 导致的半截删除与「播放异常 / 未能开始播放」。
- **原子写入、完整性校验与旧缓存清理**：镜像写入采用临时目录 + 逐文件 SHA-256 校验 + 原子重命名，复用已校验目录，并在启动时尽力清理不再使用的旧哈希目录。

面向 Windows x64，桌面实测使用 DSH 0.3.0-rc.2（兼容 0.2.2-rc.5）。原生助手（WallpaperProbe、DailyFixedCanvas、DesktopRuntimeQuery、whale-icon-helper）及第三方组件与 0.6.3 保持逐字节一致。Wallpaper Engine 集成需要 .NET 10 x64 运行时。

下载 `dsh-whale-mist-0.6.4-windows-x64.zip` 及同名校验文件，按包内 `INSTALL.md` 安装。
