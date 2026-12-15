# 当前项目状态

更新于 2026-12-15。[0.6.4 发行材料](../release-sources/0.6.4/README.md) · [0.6.3 历史发版](../release-sources/0.6.3/publication.json) · [历史快照](history/20261102/README.md)

| 功能 | 实测范围 |
| --- | --- |
| 原生侧栏 | 左栏入口可以在空白会话打开右侧外观设置。窄窗时侧栏和会话显示正常 |
| Steam 库 | 用「目录」选文件夹后保存，重开生效。已核对图库、Lucy 缩略图和自选库的固定取景入口 |
| 壁纸参数 | 场景壁纸验证了音量、速度、对齐、翻转、图像筛选、颜色和音频监听等内置项与原作者参数 |
| 跟随桌面 | DSH 前台和最小化时实测切换，按主屏选择独立播放，查询限于已验证的 Wallpaper Engine 版本 |
| 固定取景 | 单屏 2560 × 1440 验证了场景、MP4、网页代表。绯雪实测首点出画、一次停止以及最小化降频和恢复 |

0.6.4 基于 0.6.3 修复 Windows 下运行中原生二进制锁定 `node_modules\dsh-whale-mist\assets\` 导致 pnpm 报 `ERR_PNPM_EPERM` 并破坏壁纸组件目录的问题：新增 `src/runtime-assets.js` 将全部原生资产按内容 SHA-256 镜像至 `%LOCALAPPDATA%\Whale Appearance\runtime-assets\<group>-<hash16>\` 后启动。0.6.3 已完成 DeepSeek Harness `0.3.0-rc.2` 适配（版本声明、CSS Modules 与对话区 DOM 包装层、Windows 顶栏与 `titleBarOverlay` 透明同步及 WebServer 鉴权兼容）。原生二进制与 0.6.2 一致。固定取景曾报告启动时短暂闪黑，后续两次坐标诊断未捕捉到复现。鼠标输入转发仍属实验路线。
