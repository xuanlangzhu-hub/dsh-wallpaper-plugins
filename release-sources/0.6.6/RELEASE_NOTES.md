## Whale 外观 0.6.6

- **深色配色支持自定义底色**：在鲸渊（深色）主题的「深色配色」中保留原有 4 套预设（深海、石墨、暗紫、墨绿），新增第 5 项「自定义」与取色器（支持任意 Hex 底色输入与实时预览）。底层按 HSL 安全明度梯度自动派生 `base / primary / l1~l3 / sidebar / border / accent / glow` 全套深色阶，保证前景可读性并与自定义强调色自动联动对比度校核。
- **扩展强调色联动范围（Codex / Antigravity 风格）**：
  - **用户消息气泡**：用户发送的对话框气泡背景（`--dsw-specific-bubble` / `--dsw-specific-bubble-highlight`）随强调色自动匹配（深色模式自动压暗控饱和保证白色文字高对比，鲸雾浅色模式派生柔和浅色气泡）。
  - **对话语义装饰**：引用块左竖线（`blockquote`）、列表项目符号（`li::marker`）、文本选中高亮（`::selection`）、轨迹强调与轻提示按钮均随强调色联动；行内代码、代码块语法高亮与普通加粗文字（`<strong>`）保持官方默认风格。

面向 Windows x64，桌面实测使用 DSH 0.3.0-rc.2（兼容 0.2.2-rc.5）。本次为纯前端外观升级，原生二进制与第三方组件与 0.6.5 保持逐字节一致。Wallpaper Engine 集成需要 .NET 10 x64 运行时。

下载 `dsh-whale-mist-0.6.6-windows-x64.zip` 及同名校验文件，按包内 `INSTALL.md` 安装。
