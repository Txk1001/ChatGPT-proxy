# ChatGPT-proxy 独立桌面窗口 UI 与风格优化设计方案

> **适用目标**：供后续开发者或 AI 直接基于现有原生独立窗口代码（`src/App/MainForm.cs`、`src/App/ThemePalette.cs`、`src/App/UiControls.cs`、`src/App/I18nStrings.cs`、`src/App/Program.cs`）进行高 DPI 排版重构与视觉体验升级。

---

## 1. 现状诊断与核心缺陷（基于 `v1.0.0` / `v1.1.4` 原生 WinForms 独立窗口）

当前独立窗口（`MainForm`）已经完整打通了托盘常驻、透明代理桥、端口扫描、TLS 连通性实测、Codex 修复与快捷方式接管等业务能力，但在视觉层级与高分屏（125% / 150% DPI）适配上存在以下 **4 类明确的架构缺陷**：

1. **固定像素坐标与 `AutoScaleMode.Dpi` 冲突（最严重）**
   - 例如 `_cardProxy`、`_cardLaunch`、`_cardGuard` 内部大量控件硬编码了 `Location = new Point(320, y)`、`Size = new Size(440, 28)` 配合 `Anchor = Top | Right`；在 150% DPI 下，部分按钮被右边界裁切（如“一键扫描端口”、“显示”、“复制桥接”、“浏览...”）。
2. **多行动态文本叠加固定 `y` 步长导致上下文字重叠**
   - 例如 `_cardGuard` 中 `_lblClientStatus`（展示完整包名 `OpenAI.Codex_2p2nqsd0c76g0!App` 时会自动换行）下方紧接固定步长 `gy += 26`，直接与下方 `_chkKillSwitch` 开关文字相互重叠。
3. **卡片写死 `MinimumSize` 与固定尺寸流容器导致底部按钮裁切**
   - 例如 `_cardProxy`（`420x480`）、`_cardLaunch`（`420x310`）、`_cardGuard`（`420x210`）以及 `guardBtnFlow`（`456x118`）未采用动态 `AutoSize` 行高，导致长文案或系统放大字体时底部操作按钮被卡片下边沿剪掉。
4. **双栏密集多卡片信息负载偏重**
   - 首屏同时堆叠 4 个 KPI 卡片 + 3 大配置卡片（共 30+ 表单项与按钮），主次动作不够聚焦，缺少左侧边栏导航与渐进式视觉层级。

---

## 2. 技术与工程硬约束（改版不得违反）

任何 AI 在重构 `src/App/*.cs` 时**必须遵守**：
1. **语法与框架**：严格 **C# 5**（不可使用 `$""` 字符串插值、`?.` 空传播、`nameof()`、模式匹配、表达式体成员 `=>`）；目标运行时为 **.NET Framework 4.8**（使用系统内置 `csc.exe -warn:4 -warnaserror+` 编译，**零警告、零错误**）。
2. **零第三方依赖**：仅允许引用 `System.dll`、`System.Core.dll`、`System.Drawing.dll`、`System.Windows.Forms.dll`（及按需 `System.Web.Extensions.dll`）。禁止引入 NuGet、WebView2、WinUI SDK、MaterialSkin 等外部 DLL。
3. **核心模块隔离**：不得将任何 UI 引用写进 `src/Core/`（`build.ps1` 会校验 `src/Core` 无 UI 依赖独立编译门禁）。
4. **编码与生命周期兼容性**：
   - 所有 `.cs` 文件保存为 **UTF-8 with BOM**；
   - 保留单实例 `Mutex`（`Local\ChatGPTProxy_SingleInstance_Mutex`）与 `EventWaitHandle`（`ShowUiEvent` / `LaunchEvent`）；
   - 保留启动参数 `--launch`、`--minimized`、`--tray`；
   - 窗口关闭默认最小化到托盘而非退出桥接，唯有托盘「退出」才停止 `LocalBridgeServer`；异常退出务必调用 `TempSystemProxyGuard.RestoreIfBackedUp()`。

---

## 3. 整体信息架构与布局重构方案

建议将现有「顶部 KPI 条 + 三卡片挤压布局」升级为 **“独立桌面窗口内的极简左导航 + 单列流式设置区”**（或精简顶部单栏标签页）：

### 3.1 推荐窗口尺寸与骨架比例
- **默认窗口尺寸**：`1060 x 740`（逻辑像素，96 DPI 基准；`MinimumSize = 900 x 620`，允许最大化）。
- **主骨架结构（自顶向下 + 自左向右全 `Dock`/`TableLayoutPanel`）**：
  1. **顶部标题与主行动区（`HeaderBar`，高度 `64px`）**：
     - 左侧：应用图标（`32x32`）+ 标题 `ChatGPT-proxy` + 单行副标题/当前配置文件路径提示（过长自动省略号 `AutoEllipsis = true`）。
     - 右侧（`FlowLayoutPanel` `RightToLeft` 零截断）：**语言切换**（`Auto / 简体中文 / English`）→ **主题切换**（`跟随系统 / 深色 / 浅色`）→ **20 秒登录临时代理按钮** → **高亮主 CTA 按钮「启动代理并运行 ChatGPT」**。
  2. **实时状态摘要带（`StatusStripBand`，高度 `38px`，取代高大 4 张 KPI 卡片）**：
     - 使用 4 个紧凑状态徽章（Pill Badge），横向等比或自流排布，不占高度：
       - `代理桥`：`监听中 :端口` / `已停止` / `熔断`
       - `客户端`：`MSIX 26.x [运行中]` / `独立版`
       - `连接/流量`：`活跃 0 / 累计 12` & `上行 / 下行`
       - `Codex 与系统保护`：`TOML 正常` | `Kill Switch`
  3. **异常警示横幅（`KillBanner`，仅熔断或配置冲突时显示，`AutoSize = true`）**：
     - 显示熔断原因 + 右侧一键「重置熔断恢复代理」按钮。
  4. **主体分栏区（`MainBody`，`Dock = Fill`）**：
     - **左侧导航边栏（`LeftNavPanel`，固定逻辑宽 `176px`，背景略深/区分于主内容区）**：
       - `代理设置`（开关、协议、地址/端口、快捷预设、认证、测速与扫描）
       - `桥接与启动`（透明桥端口、复制桥址、`--disable-quic`、环境变量注入、绕过列表、登录窗口时长、客户端路径）
       - `安全与接管`（Kill Switch 防直连熔断、`~/.codex/config.toml` 自动修复、快捷方式接管/还原、打开离线向导/日志目录）
       - `环境体检`（`DoctorService` 结构化检查项列表 + 一键修复）
       - `实时日志`（隧道连接列表 + `LocalBridgeServer` / `AppLogger` 日志流 + 清空/暂停滚动/打开文件）
     - **右侧单列滚动配置区（`ContentScrollPanel`，`AutoScroll = true`, `Padding = 24, 20, 28, 24`）**：
       - 每条配置项采用 **单列分组块（Section Group）**：上方组标题 + 细底线，组内每一行均采用 **上方标签说明 + 下方输入/操作控件** 或 **左文案+右开关** 的纯结构化布局，彻底杜绝双栏宽度不够引发的挤压。
  5. **底部状态栏（`FooterStatusBar`，高度 `28px`）**：
     - 左侧显示即时反馈消息（保存成功 / 测试延迟 / 扫描数量）；右侧显示当前生效的 `config.json` 全路径。

---

## 4. 视觉系统与 Design Tokens（深色为主导参考 + 浅色）

延续 `Agy-Proxy` 的低噪、克制、工程级开发工具质感，建议直接在 `ThemePalette.cs` 中更新以下颜色矩阵：

### 4.1 调色板规范（Color Tokens）

| Token 名称 | 深色模式 (Dark，推荐默认/精调) | 浅色模式 (Light) | 用途说明 |
| :--- | :--- | :--- | :--- |
| `WindowBg` | `#1E2227` (`30, 34, 39`) | `#F6F7F9` (`246, 247, 249`) | 主内容区画布底色 |
| `NavSidebarBg` | `#181B20` (`24, 27, 32`) | `#ECEFF3` (`236, 239, 243`) | 左侧导航栏 & 标题栏底色 |
| `CardBg` | `#23272E` (`35, 39, 46`) | `#FFFFFF` (`255, 255, 255`) | 分组容器 / 状态胶囊 / 输入面板底色 |
| `InputBg` | `#16191D` (`22, 25, 29`) | `#FFFFFF` (`255, 255, 255`) | 输入框 / 下拉框底色 |
| `Border` | `#2F353F` (`47, 53, 63`) | `#E2E8F0` (`226, 232, 240`) | 极细 1px 分割线与控件描边 |
| `TextPrimary` | `#E6EDF3` (`230, 237, 243`) | `#0F172A` (`15, 23, 42`) | 标题与主要字段文本 |
| `TextSecondary` | `#9CA3AF` (`156, 163, 175`) | `#475569` (`71, 85, 105`) | 描述文字、配置 key 名（如 `proxy.port`） |
| `Accent` | `#3B82F6` 或 `#10A37F`（建议保留品牌绿 `#10A37F` 或切换蓝 `#5AA2FF`） | `#10A37F` (`16, 163, 127`) | 主启动 CTA、选中导航竖条、激活切换胶囊 |
| `Success / Warn / Danger` | `#22C55E` / `#F59E0B` / `#EF4444` | `#16A34A` / `#D97706` / `#DC2626` | 连通状态、Kill Switch 告警、还原危险操作 |
| `TerminalBg / Fg` | `#111317` / `#D1D5DB` | `#0F172A` / `#E2E8F0` | 实时隧道与日志控制台字体与底色 |

> 注：继续调用 `ThemePalette.ApplyWindowDarkTitleBar(Handle, _palette.IsDark)`，使 Windows 10/11 原生标题栏与主题一体化。

### 4.2 字体与间距规范（Typography & Spacing）
- **字体族**：主 UI 统一 `Microsoft YaHei UI`，路径/端口/日志区使用 `Consolas`。
- **字阶规范**（全基于 96 DPI 点数由 GDI/WinForms 按 DPI 自动等比缩放）：
  - 应用标题：`13pt Bold`
  - 区域标题（Section Header）：`11pt Bold`
  - 设置项标题 / 按钮文本：`9.5pt Bold` / `9.25pt Regular`
  - 配置路径键名与辅助说明：`8.5pt Regular`（使用 `TextSecondary`）
  - 日志等宽输出：`9pt Consolas`
- **间距体系**：采用 `4px` 倍数基准（控件间距 `8px`、组内行距 `12px`、分组块间距 `20px`、页面内边距 `24px`）。

---

## 5. WinForms 高 DPI 零截断与零重叠工程实现铁律

为了**彻底杜绝**截图中的裁切与重叠问题，要求重构代码严格遵守以下 WinForms 实现规范：

1. **禁止静态 `Point(x, y)` 混排，全面使用流式与表格布局**
   - 表单行与左右对齐行全部使用 `TableLayoutPanel`（`AutoSize = true`, `AutoSizeMode = GrowAndShrink`, `Dock = DockStyle.Top`），列宽只使用 `SizeType.Percent`（例如 `100%` 自适应输入框列）或 `SizeType.AutoSize`（文字与按钮列）。
   - 多行说明 `Label` 设置 `AutoSize = true`，并在父容器 `Layout` / `SizeChanged` 时同步更新 `lbl.MaximumSize = new Size(availableWidth, 0)`，确保换行后父 `TableLayoutPanel` 自动撑高，**绝不会压住下一行控件**。
2. **自定义控件重写动态测量（`GetPreferredSize`）**
   - `ModernButton`：在重构中根据 `TextRenderer.MeasureText(Text, Font)` 计算推荐最小宽度 + 水平留白（如 `paddingX = 28`），在 `AutoSize = true` 或表格 `AutoSize` 列中自动扩宽，再也不出现“一键扫描端[口]”、“显[示]”。
   - `ModernToggleSwitch`：重写 `GetPreferredSize(Size proposedSize)`，根据开关胶囊宽度（`40px`）+ 间距 + 文案多行换行的真实 `TextRenderer.MeasureText` 高度返回值，彻底避免长文本开关在右端截断。
3. **无闪烁滚动与双缓冲**
   - 右侧 `ContentScrollPanel` 开启双缓冲或统一分组重绘，卡片面板尽量减少多层半透明叠加引起的 WinForms GDI 闪烁；可在列表切换时使用 `SuspendLayout()` / `ResumeLayout(true)`。
4. **快捷高频体验组件（建议从 WebUI 思维反哺原生桌面端）**
   - **协议分段选择控件（Segmented Pill）**：自绘 `SOCKS5 | HTTP | 直连` 三个无缝互斥分段按钮，比传统下拉框更直观，一眼看清当前协议。
   - **常用端口快速胶囊（Preset Chips）**：在端口输入框下方放置 `FlowLayoutPanel` 快捷填充按钮：`7890 · Clash`、`7897 · Clash Verge`、`10808 · v2rayN`、`1080 · SOCKS`，一点即填。
   - **顶部保存状态提示**：保留直接编辑即提示“有未保存改动”或显式「保存并热重载」/「恢复默认」动作按钮。

---

## 6. 核心业务接口对接清单（不可破坏既有功能）

改版后的 UI 仅替换表现层，底层必须原样调用 `ChatGptProxy.Core` 中以下核心类型与事件：

| UI 动作 / 模块 | 对应 Core API / 方法 |
| :--- | :--- |
| 读取 / 保存 / 恢复配置 | `ConfigStore.Load()`, `ConfigStore.Save(cfg)`, `ConfigStore.CreateDefault()` |
| 本地多协议代理桥启停与统计 | `_bridge.Start(host, port)`, `_bridge.Stop()`, `_bridge.UpdateConfig(cfg)`, `_bridge.GetStats()`, `_bridge.SetCircuitBroken(bool, reason)`, `_bridge.OnConnectionEvent` |
| 上游端口扫描与真实 TLS 测试 | `ProxyScanner.ScanLocalProxies()`, `ConnectivityTester.TestUpstreamAsync(settings, "chatgpt.com", 443, 6000, true)` |
| 启动 ChatGPT Desktop | `ComLauncher.Launch(cfg, effectiveBridgePort, true)`（自动重启未带代理的现有单实例 & 毫秒级环境变量写入） |
| 20 秒登录临时系统代理窗口 | `TempSystemProxyGuard.EnableTempProxy(target, seconds)`, `TempSystemProxyGuard.SpawnDetachedRestoreWatchdog(cliExe, seconds + 2)`, `TempSystemProxyGuard.RestoreIfBackedUp()` |
| 客户端检测、Codex 修复与体检 | `ChatGptLocator.DetectWithMode(customExe, targetMode)`, `CodexConfigFixer.InspectAndFix(true, null)`, `DoctorService.RunDiagnostics(cfg, fix)` |
| 快捷方式接管 / 还原 | `ShortcutManager.TakeOverAndCreateEntry(...)`, `ShortcutManager.RestoreBackup(...)` |
| 实时日志与脱敏输出 | `AppLogger.OnLogLine`, `AppLogger.GetRecentLines(...)`, `AppLogger.GetLogDirectory()` |

---

## 7. 给其他 AI 验收重构结果的检查清单（Acceptance Checklist）

请让负责改写 UI 的 AI 在交付代码后逐条验证以下 5 项：
1. **编译零警告**：在仓库根目录运行 `.\build.ps1 -Clean -RunTests` 返回退出码 `0`（`-warn:4 -warnaserror+` 且 `RunTests.cs` + `test-scripts.ps1` + `test-e2e.ps1` 全部通过）。
2. **多 DPI 零截断/零重叠实测**：分别在 **100% (96 DPI)**、**125% (120 DPI)**、**150% (144 DPI)** 系统缩放及最小窗口尺寸（`900x620`）下打开独立窗口，切换 5 个页面，核对任何按钮、标签、输入栏均无截断、无重叠。
3. **双语与主题热切换**：在窗口内实时切换 `简体中文 ↔ English` 与 `跟随系统 ↔ 深色 ↔ 浅色`，确认标题栏、卡片边框、滚动条、状态胶囊及日志文件区配色正确更新且无闪烁残影。
4. **最小化至托盘与热重载**：点击右上角「×」后托盘图标保留且本地透明桥不中断；修改上游端口点保存后 `LocalBridgeServer` 立即切换新端口，无需重启 `ChatGPTProxy.exe`。
5. **UTF-8 BOM 与 Lite 隔离**：所有 `.cs` 文件带 UTF-8 BOM；未对 `src/Core/` 引入任何 `WinForms` 或 `Drawing` 引用。
