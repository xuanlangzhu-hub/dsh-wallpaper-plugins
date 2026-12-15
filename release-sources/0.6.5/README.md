# Whale 外观 0.6.5 发行来源

`package/` 保存 npm 与 GitHub 安装包的完整载荷，`native/` 保存对应原生助手源码。基于 0.6.4 修复视频/网页壁纸固定取景 `source-proof` `ArgumentException`（`0x80070057`）问题，并加固固定取景偶发瞬时闪黑防护。`DailyFixedCanvas.exe` / `DailyFixedCanvas.dll` 已基于更新后的 `native/fixed-canvas/WallpaperClientProof.cs` 使用 .NET 10 SDK 重新构建；其余原生二进制与第三方组件与 0.6.4 逐字节一致。

## 重建安装包

从仓库根目录运行 PowerShell。使用 Node.js 24、npm 11 和 Python 3。

```powershell
$npmCli = Join-Path (Split-Path (Get-Command npm.cmd).Source) 'node_modules/npm/bin/npm-cli.js'
python release-sources/0.6.5/build-release.py --npm-cli $npmCli --output release/whale-0.6.5-rebuild
```

输出目录应尚未存在。配方校验包成员、第三方 DLL 和原生源码指纹，生成 npm tgz、内含同一 tgz 的 Windows ZIP 与校验文件。`package-manifest.json` 记录发布载荷的摘要。

原生助手使用 Windows x64 的 .NET 10 SDK 构建，项目直接引用随包 DLL，源码和构建指纹见 `package/BUILD_PROVENANCE.json`。TurboJPEG 使用未修改的 libjpeg-turbo 3.1.4.1 源码构建，来源和构建选项同样记录在该文件中。原始许可随包分发。

[发行说明](RELEASE_NOTES.md) · [安装说明](INSTALL.md)

GitHub ZIP 内的 tgz 与 npm 公开下载的 tgz 已逐字节核对。 [发布记录](publication.json)
