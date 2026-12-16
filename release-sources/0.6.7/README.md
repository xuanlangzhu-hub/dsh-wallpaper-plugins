# Whale 外观 0.6.7 发行来源

`package/` 保存 npm 与 GitHub 安装包的完整载荷，`native/` 保存对应原生助手源码。基于 0.6.6 新增采集清晰度两档（默认 `1080p` / `2K`）与采集帧率两档开关（`30 FPS` / `60 FPS`）、修复固定取景播放中点选其他壁纸误停问题，并对 `WallpaperProbe.exe` 与切换链路引入 `staging-direct` 零拷贝直出编码、全模式默认 `TurboJPEG FastDct`、WGC `FrameArrived` 事件唤醒与单次 `--we-open --wait-window-ms` + 原生 `startUtc` 快速切换优化。`WallpaperProbe.exe` / `WallpaperProbe.dll` 已基于更新后的 `native/wallpaper-probe/` 源码使用 .NET 10 SDK 重新构建；`DailyFixedCanvas` 与第三方组件与 0.6.6 逐字节一致。

## 重建安装包

从仓库根目录运行 PowerShell。使用 Node.js 24、npm 11 和 Python 3。

```powershell
$npmCli = Join-Path (Split-Path (Get-Command npm.cmd).Source) 'node_modules/npm/bin/npm-cli.js'
python release-sources/0.6.7/build-release.py --npm-cli $npmCli --output release/whale-0.6.7-rebuild
```

输出目录应尚未存在。配方校验包成员、第三方 DLL 和原生源码指纹，生成 npm tgz、内含同一 tgz 的 Windows ZIP 与校验文件。`package-manifest.json` 记录发布载荷的摘要。

原生助手使用 Windows x64 的 .NET 10 SDK 构建，项目直接引用随包 DLL，源码和构建指纹见 `package/BUILD_PROVENANCE.json`。TurboJPEG 使用未修改的 libjpeg-turbo 3.1.4.1 源码构建，来源和构建选项同样记录在该文件中。原始许可随包分发。

[发行说明](RELEASE_NOTES.md) · [安装说明](INSTALL.md)

GitHub ZIP 内的 tgz 与 npm 公开下载的 tgz 已逐字节核对。 [发布记录](publication.json)
