# Whale 外观 0.6.8

为 DeepSeek Harness Windows 桌面端提供鲸雾、鲸渊主题和壁纸背景。支持本地图片、视频与 Wallpaper Engine 壁纸。

```powershell
dsh plugin --profile desktop add dsh-whale-mist@0.6.8
```

安装前正常退出 DSH 并备份设置。实测使用 DSH 0.3.0-rc.2，同时兼容 0.2.2-rc.5。Wallpaper Engine 集成需要 .NET 10 x64 运行时。

从左栏点「Whale 外观」打开会话右栏。使用其它 Steam 库时，在壁纸页点「目录」选择包含 `steamapps` 的文件夹，重开 DSH 后生效。播放中的场景壁纸可通过「壁纸参数」调整支持的 Wallpaper Engine 设置和作者参数。

「跟随桌面壁纸」根据主显示器选择独立播放，查询需要匹配已验证的 Wallpaper Engine 版本。「固定取景」在单屏 2560 × 1440 的场景、MP4 和网页代表壁纸上实测。

[使用与下载](https://github.com/xuanlangzhu-hub/dsh-wallpaper-plugins/releases/tag/dsh-whale-mist-v0.6.8) · [问题反馈](https://github.com/xuanlangzhu-hub/dsh-wallpaper-plugins/issues)

项目采用 MIT。第三方组件的许可见 `THIRD_PARTY_NOTICES.md`。
