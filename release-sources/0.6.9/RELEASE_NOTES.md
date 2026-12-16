## Whale 外观 0.6.9

- **修复开启壁纸时在输入框按 `Backspace` / 空格 / 打字导致聊天记录自动往下翻页的问题**（纯前端 `client.js` 修复）：
  - 在开启壁纸的防透字布局（`[data-wm-message-port]` + `[data-wm-fixed-composer]`）下，为输入框内的点击聚焦、按键（`Backspace` / 空格 / 删除 / 方向键等）、文本编辑与输入法组合期间加入聊天滚动区瞬时位置锁定保护，拦截 Chromium 内核因 `RevealSelection` 引发的误滚动；
  - 滚轮/触控板滚动、拖动滚动条、点击滚动区按钮或按 `Enter` 发送消息时立即解除锁定，完全不影响正常翻页与发送消息自动滚底，同时保留原有的零拖影防透字效果。

面向 Windows x64，桌面实测使用 DSH 0.3.0-rc.2（兼容 0.2.2-rc.5）。本次为纯前端修复，全部原生二进制与第三方组件与 0.6.7 / 0.6.8 保持逐字节一致。Wallpaper Engine 集成需要 .NET 10 x64 运行时。

下载 `dsh-whale-mist-0.6.9-windows-x64.zip` 及同名校验文件，按包内 `INSTALL.md` 安装。
