# ChatGPT-proxy 全局审查与质量监控报告 (`AUDIT_REPORT.md`)

> **审查角色**：总审查与监管智能体 (Lead Architect & QA Supervisor)  
> **基准契约**：`docs/ARCHITECTURE.md` (含 v1.1.0 §5) & `EXECUTION_PLAN.md`  
> **实测编译器基线**：Windows PowerShell `5.1.26100.10248` | `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (`14.8.10001.0`, C# 5)  
> **最后更新**：2026-12-30 (`v1.1.4` 回退独立 WinForms 窗口并保留 v1.1.1~v1.1.3 核心修复 + 三轮全量验收通过 — `FINAL_APPROVED`)

---

## 一、`v1.1.4` 回退独立 WinForms 窗口、UI 设计方案归档与三轮复审（2026-12-30）

1. **回退策略**：应用户需求回退 `v1.1.0` 的 Edge `--app` WebUI 改造，移除 `AppWindowLauncher.cs`、`ConsoleAssets.cs`、`LocalWebUiServer.cs`、`TrayHostContext.cs`，从 `03d6062` 精确恢复原版独立 WinForms 控制台（`MainForm.cs`、`ThemePalette.cs`、`UiControls.cs`、`I18nStrings.cs`、`Program.cs`）及配套文档与 `START-HERE.html`，同时**完整保留 `v1.1.1`~`v1.1.3` 修复的所有 Core/Doctor/Launcher 改进**（TLS 1.3/1.2 握手、PS 5.1 单元素数组、异步 `HKCU\Environment` 写入、未代理 ChatGPT 重启注入）与对应回归测试。
2. **新增独立窗口 UI 设计规范**：新增 [docs/UI_DESIGN_SPEC.md](UI_DESIGN_SPEC.md)，系统定位旧版高 DPI 截断/重叠根因并给出完整的设计 Token、表格流式高 DPI 布局及接口契约，供后续其他 AI 直接优化重构。
3. **三轮全量复验结果 (`v1.1.4`) — `FINAL_APPROVED`**：
   - **Round 1** (`.\build.ps1 -Clean -RunTests`)：退出码 `0`；`RunTests.cs` `Passed=17, Failed=0`；`test-scripts.ps1` `Passed=11, Failed=0`；`test-e2e.ps1` `Passed=5, Failed=0`。
   - **Round 2** (`GITHUB_ACTIONS=true` 模拟 CI)：退出码 `0`；`RunTests.cs` `Passed=17, Failed=0`；`test-scripts.ps1` `Passed=11, Failed=0`；`test-e2e.ps1` `Passed=5, Failed=0`。
   - **Round 3** (`.\build.ps1 -Lite -RunTests` + `package-release.ps1`)：Lite 验收 `17 + 11 + 2` 全部通过（退出码 `0`），生成 `v1.1.4` 三端归档包与 `dist/SHA256SUMS.txt`：
     - `ChatGPT-proxy-v1.1.4-win-x64.zip` (`SHA256`: `aa223be60b3e0fa99a7f3d9915053575d7f51592efd26ce7e94df97df8954adf`)
     - `ChatGPT-proxy-v1.1.4-lite-win-x64.zip` (`SHA256`: `8cd753cd7c9f45dd5db728c2a588485840fde77191f31efd9d64b1195f6383b7`)
     - `ChatGPT-proxy-v1.1.4-portable-cli-x64.zip` (`SHA256`: `f3127840cd571cf17e3bde6522b14eaf3cc21cda4cab94fb60654ce43adf4fc5`)

---

### 热修复记录：`v1.1.3` 用户级代理环境变量写入/清理毫秒级优化与三轮复审（2026-12-30）

1. **绕过 `Environment.SetEnvironmentVariable(..., User)` 的 5.4s×5 串行广播卡顿**：
   - **根因**：真机实测基准表明 `.NET` `Environment.SetEnvironmentVariable(name, val, EnvironmentVariableTarget.User)` 单次内部调用同步 `SendMessageTimeout(HWND_BROADCAST)` 耗时约 `5.35s`（写入与清理 5 个变量各耗时约 `27s`），直接卡死 `ChatGPTProxy.exe --launch` UI 线程。
   - **修复**：在 `src/Core/ChatGptLauncher.cs` 新增 `WriteUserEnvVarBatch` 直接批量更新 `HKCU\Environment` 并同步更新当前进程环境，再执行单次异步广播；同步将 `scripts/doctor.ps1` (`Clear-ManagedUserProxyEnv` / `Invoke-WinINetAndEnvBroadcast`) 与 `scripts/install-online.ps1` 改为直接注册表操作与 C# `ThreadPool` 异步广播，并将 `build.ps1` `$DefaultVersion` 升至 `"1.1.3"`。
2. **三轮全量复验结果 (`v1.1.3`) — `FINAL_APPROVED`**：
   - **Round 1** (`.\build.ps1 -Clean -RunTests`)：退出码 `0`；`RunTests.cs` `Passed=20, Failed=0`；`test-scripts.ps1` `Passed=11, Failed=0`；`test-e2e.ps1` `Passed=6, Failed=0`。
   - **Round 2** (`GITHUB_ACTIONS=true` 模拟 CI)：退出码 `0`；`RunTests.cs` `Passed=20, Failed=0`；`test-scripts.ps1` `Passed=11, Failed=0`；`test-e2e.ps1` `Passed=6, Failed=0`。
   - **Round 3** (`.\build.ps1 -Lite -RunTests` + `package-release.ps1`)：Lite 验收 `20 + 11 + 2` 全部通过（退出码 `0`），生成 `v1.1.3` 三端归档包与 `dist/SHA256SUMS.txt`：
     - `ChatGPT-proxy-v1.1.3-win-x64.zip` (`SHA256`: `ca4fd5479802dba3818cda4ac2783d8f49bfe1391affe533375d64781fd8b6c8`)
     - `ChatGPT-proxy-v1.1.3-lite-win-x64.zip` (`SHA256`: `b93a335e87e36afcbcb53e5916dfde92bbc7ec72276dbce8270be6a4ee57611c`)
     - `ChatGPT-proxy-v1.1.3-portable-cli-x64.zip` (`SHA256`: `415572bb54d67be13a3f7c9dafdd7f3e72b3029edcae51a2da21ffb321492340`)

---

### 热修复记录：`v1.1.2` 真机启动实测优化与三轮复审（2026-12-30）

1. **异步环境变量变更广播 (`src/Core/ChatGptLauncher.cs`)**：
   - **根因**：`BroadcastEnvironmentChange()` 使用同步 `SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, ..., 3000)` 依次等待存在无响应顶层窗口的桌面会话，实测导致 `--launch` 启动链路阻塞长达 `26.7s`。
   - **修复**：改为 `ThreadPool.QueueUserWorkItem` 异步触发 `500ms` 超时广播，使 WebUI / 托盘 / CLI 启动即时响应（`< 1s`）。
2. **已运行无代理 ChatGPT 进程检测与注入重启 (`src/Core/ChatGptLauncher.cs`)**：
   - **根因**：若用户预先打开了未携带 `--proxy-server` 的 `ChatGPT.exe`，后续通过 COM 激活 Chromium 单实例会被旧进程吞掉代理参数。
   - **修复**：新增 `TryGetProcessCommandLine`（基于 `NtQueryInformationProcess` `ProcessCommandLineInformation=60`，无额外 `.dll` 依赖）与 `EnsureRunningChatGptUsesProxy`：仅当现有 `ChatGPT.exe` 未携带目标 `--proxy-server` 时优雅重启注入；已携带相同代理端口则直接前置窗口。同步在 `tests/RunTests.cs` 新增 `TryGetProcessCommandLine` 单元测试，并将 `build.ps1` `$DefaultVersion` 升至 `"1.1.2"`。
3. **三轮全量复验结果 (`v1.1.2`) — `FINAL_APPROVED`**：
   - **Round 1** (`.\build.ps1 -Clean -RunTests`)：退出码 `0`；`RunTests.cs` `Passed=20, Failed=0`；`test-scripts.ps1` `Passed=11, Failed=0`；`test-e2e.ps1` `Passed=6, Failed=0`。
   - **Round 2** (`GITHUB_ACTIONS=true` 模拟 CI)：退出码 `0`；`RunTests.cs` `Passed=20, Failed=0`；`test-scripts.ps1` `Passed=11, Failed=0`；`test-e2e.ps1` `Passed=6, Failed=0`。
   - **Round 3** (`.\build.ps1 -Lite -RunTests` + `package-release.ps1`)：Lite 验收 `20 + 11 + 2` 全部通过（退出码 `0`），生成 `v1.1.2` 三端归档包与 `dist/SHA256SUMS.txt`：
     - `ChatGPT-proxy-v1.1.2-win-x64.zip` (`SHA256`: `4be38defd8c54e1984ec3128be7508f9b9a8457e9bac497d6bbf3ce241bbade7`)
     - `ChatGPT-proxy-v1.1.2-lite-win-x64.zip` (`SHA256`: `7e8767912a194112a7475258578b7c6d2c70d7f8796b477911e09255b0c1f4bf`)
     - `ChatGPT-proxy-v1.1.2-portable-cli-x64.zip` (`SHA256`: `0b7c3bdc4e37e760e450764a42a8c72f0fd1666c86d3751785232c7c20c87072`)

---

## 二、`v1.1.1` 真机实测缺陷修复与三轮复审（2026-12-30）

> 在真机运行 `v1.1.0` 在线安装与 `chatgpt.com:443` 实测时定位到两项仅在真实 Windows 客户端环境触发的问题，已完成修复与回归用例补充；注：本轮 `core-engineer` 与 `ops-docs-engineer` 完成代码写入后在回复汇报阶段触发平台模型配额 `429 RESOURCE_EXHAUSTED`，后续由总协调器按规范直接补齐回归测试与 3 轮全量复测验证。

1. **TLS 1.3/1.2 显式协商修复 (`src/Core/ProxyNetwork.cs`)**：
   - **根因**：`csc.exe` 独立编译的无 `.exe.config` 二进制程序在 `.NET Framework 4.8` 默认 quirks 模式下，`SslStream.AuthenticateAsClientAsync(host)` 单参数重载仅发起 SSL 3.0 / TLS 1.0，导致 `chatgpt.com:443`、`github.com:443` 报 `SSPI` 握手失败。
   - **修复**：改用 4 参数重载优先发起 `(SslProtocols)12288 | SslProtocols.Tls12`（TLS 1.3 | TLS 1.2），遇旧系统不支持 TLS 1.3 时通过 `IsTls13DowngradeCandidate` 识别错误后新建连接平滑降级至 `SslProtocols.Tls12`；并在 `tests/RunTests.cs` 新增 `TlsClientHelloInspectorServer` 离线验证客户端发出 `0x0303+` TLS 握手头。
   - **真机验证**：`output\ChatGPTProxyCli.exe --test --host 127.0.0.1 --port 7890 --type http --target chatgpt.com:443 --json` 返回 `Success=true, TlsVerified=true`；`--doctor --json` 返回 `OverallStatus="ok"`。
2. **PowerShell 5.1 单元素 `[PSCustomObject]` 数组解包修复 (`scripts/doctor.ps1`, `scripts/install-online.ps1`, `build.ps1`)**：
   - **根因**：当本机仅运行 1 个代理端口时，`PSCustomObject` 标量解包使 `.Count` 返回 `$null`，导致 `doctor.ps1` 误报 `未在常用端口发现活跃代理`。
   - **修复**：统一在外层使用 `@(...)` 包裹接收集合并用 `@($var).Count` 判空（避免双重 `, @(...)` 嵌套），升级 `build.ps1` `$DefaultVersion = "1.1.1"`，并在 `tests/test-scripts.ps1` 新增 `Test-SingleElementProxyArrayPS51Safety` 回归测试。
3. **三轮全量复验结果 (`v1.1.1`) — `FINAL_APPROVED`**：
   - **Round 1** (`.\build.ps1 -Clean -RunTests`)：退出码 `0`；`RunTests.cs` `Passed=20, Failed=0`；`test-scripts.ps1` `Passed=11, Failed=0`；`test-e2e.ps1` `Passed=6, Failed=0`。
   - **Round 2** (`GITHUB_ACTIONS=true` 模拟 CI)：退出码 `0`；`RunTests.cs` `Passed=20, Failed=0`；`test-scripts.ps1` `Passed=11, Failed=0`；`test-e2e.ps1` `Passed=6, Failed=0`。
   - **Round 3** (`.\build.ps1 -Lite -RunTests` + `package-release.ps1`)：Lite 验收 `20 + 11 + 2` 全部通过（退出码 `0`），生成 `v1.1.1` 三端归档包与 `dist/SHA256SUMS.txt`：
     - `ChatGPT-proxy-v1.1.1-win-x64.zip` (`SHA256`: `ddcf5eefe7330b1669ad86e0983a028b7a562d6333c9bae4a0edf3d34f984e92`)
     - `ChatGPT-proxy-v1.1.1-lite-win-x64.zip` (`SHA256`: `93862f2ab6da9673d4396e632ad52d29d41bd09ed480a161396706b2fbbb0552`)
     - `ChatGPT-proxy-v1.1.1-portable-cli-x64.zip` (`SHA256`: `d204dc24128142cc9f0e1596c16f09b16e3036056f72e74cd9d143389c624c17`)

---

## 三、`v1.1.0` 迭代任务完成度监控看板（WebUI 左侧边栏控制台改造）

> **迭代目标**：移除旧版 DPI 截断的 WinForms 多卡片控制台，改造为 `Agy-Proxy` 风格左侧边栏 WebUI 控制台（本地 `HttpListener` + Edge `--app` + 托盘常驻），完成多轮全量测试与发布打包验收。

| 模块大类 | 负责角色 | `v1.1.0` 规划交付物 | 当前状态 | 完成度 | 审查结论 |
| :--- | :--- | :--- | :--- | :---: | :--- |
| **Architecture §5 架构契约** | 总协调器 / 审定 | `docs/ARCHITECTURE.md` §5 (318–335 行：WebUI API、AuthToken、Edge `--app`、托盘与 ConsoleAssets) | 已正式落盘并完成契约审定 | **100%** | **PASS** |
| **App / WebUI 控制台重构** | `ui-app-engineer` | `src/App/` (`Program.cs`, `TrayHostContext.cs`, `LocalWebUiServer.cs`, `AppWindowLauncher.cs`, `ConsoleAssets.cs`) & `resources/config-web/index.html` | 旧 WinForms 4 文件已删除；`V11-APP-P2-01`（`sessionStorage` 刷新令牌保持）已修复；通过 C# 5 `-warn:4 -warnaserror+` 编译、零 UI 门禁、安全沙盒验证与 `node --check` | **100%** | **PASS** |
| **Ops / Scripts / Build / Docs** | `ops-docs-engineer` | `build.ps1` (`$DefaultVersion = "1.1.0"` + 纳入 WebUI 单测编译), `install-online.ps1`, `release.yml`, `README*`, `docs/*` | 全部文件通过 UTF-8 BOM 与 PS 5.1 AST 校验；`v1.1.0` 构建与打包产出验证全部通过 | **100%** | **PASS** |
| **QA Tests (v1.1.0 WebUI 覆盖)** | `qa-test-engineer` | `tests/RunTests.cs` (Suite 4) / `tests/test-e2e.ps1` (`--headless-ui` & `START-HERE.html`) | `V11-QA-P1-01` 已修复并复审通过；本机与模拟 `GITHUB_ACTIONS=true` 双模式 `20+10+6` 全量通过 | **100%** | **PASS** |
| **`v1.1.0` 迭代总体结论** | 全体 | 全仓代码审查 + 3 轮全量编译与测试验收 + `v1.1.0` 发布包校验 | **全部零编译错误、零警告、零遗留缺陷** | **100%** | **`FINAL_APPROVED`** |

---

## 四、`v1.1.0` Wave 1/2/3 代码审查与整改闭环明细

### 2.1 `docs/ARCHITECTURE.md` §5 契约与 `ops-docs-engineer` 交付：**PASS**
- `build.ps1` (`$DefaultVersion = "1.1.0"`，第 458–464 行纳入 `LocalWebUiServer.cs` 与 `ConsoleAssets.cs` 至 `RunTests.exe`)、`scripts/install-online.ps1`、`.github/workflows/release.yml`、`README.md`、`README_EN.md`、`docs/configuration.md`、`docs/doctor.md`、`docs/lite-build.md` 均通过 UTF-8 BOM 与 PS 5.1 AST 校验。

### 2.2 `src/App/`（5 新文件 + 4 旧文件清理）& `resources/config-web/index.html`：**PASS**
- **清理与编译基线**：`MainForm.cs`、`ThemePalette.cs`、`UiControls.cs`、`I18nStrings.cs` 已全部删除；5 个新 `.cs` 文件均为 UTF-8 with BOM、严格 C# 5 语法、`csc.exe -warn:4 -warnaserror+` 零警告通过；`LocalWebUiServer.cs` + `ConsoleAssets.cs` 零 `WinForms`/`Drawing` 依赖。
- **安全与协议边界**：
  - `LocalWebUiServer` 仅监听 `http://127.0.0.1:<port>/`，32 字节 CSPRNG Hex `AuthToken`，`FixedTimeEquals` 校验 `X-CGP-Token`，校验证书级 `Host` / `Origin` / `Referer` 防重绑定与 CSRF，`ApplySecurityHeaders` 附加 `Cache-Control: no-store`、`X-Content-Type-Options: nosniff`、`X-Frame-Options: DENY`；`/api/open-path` 严格白名单枚举；日志与 `--headless-ui --json` 不暴露 `AuthToken` 及上游密码。
  - `AppWindowLauncher` 隔离 Edge `--user-data-dir` 于 `ConfigStore.GetBaseDataDirectory()\webui-profile`。
  - `ConsoleAssets.cs` 与 `resources/config-web/index.html` 外链 `https?://` 均为 `0`，`node --check` 退出码 `0`，DOM ID 100% 闭合，所有动态数据经 `escapeHtml()` / `.textContent` 渲染。
- **`[V11-APP-P2-01]` 闭环核验**：`src/App/ConsoleAssets.cs` 第 1211–1219 行已使用 `try { if (authToken) sessionStorage.setItem("cgp_token", authToken); else authToken = sessionStorage.getItem("cgp_token") || ""; } catch (e) {}`，随后 `history.replaceState` 抹除 URL 参数；UTF-8 BOM 为 `True`，`node --check` 退出码 `0`。

### 2.3 `tests/RunTests.cs` & `tests/test-e2e.ps1`：**PASS**
- **`[V11-QA-P1-01]` 闭环核验**：`tests/RunTests.cs` 第 1421–1479 行（`TestLocalWebUiServerApiCrudHotReloadAndActions()`）已判断 `GITHUB_ACTIONS == "true"`：在 CI 沙盒提前写入 dummy `ChatGPT.exe` 至 `launch.custom_exe_path`（并在 `POST /api/save` 同步保留），同时仅在 `!isCi` 时强制断言 `InstallType == "msix"`；UTF-8 BOM 为 `True`。

---

## 五、`v1.1.0` Wave 3 多轮全量实机验收记录

### Round 1：正常模式全量构建与测试 (`.\build.ps1 -Clean -RunTests`) — **PASS**
- **构建产物**：`src\Core` 独立门禁通过；`ChatGPTProxy.exe`、`ChatGPTProxyCli.exe`、`ChatGPTProxyLite.exe`（版本 `1.1.0`）全部 `-warn:4 -warnaserror+` 零警告通过。
- **`tests/RunTests.cs`**（Suites 1–4）：`Passed=20, Failed=0, Elapsed=11158 ms`
- **`tests/test-scripts.ps1`**：`Passed=10, Failed=0, Elapsed=40999 ms`
- **`tests/test-e2e.ps1`**：`Passed=6, Failed=0, Elapsed=13907 ms`（含 `Test-E2E-ExtractAndSmokeHeadlessWebUi` 与 `START-HERE.html` 侧边栏检查）
- **退出码**：`0`

### Round 2：模拟 GitHub Actions CI 模式 (`$env:GITHUB_ACTIONS='true'; .\build.ps1 -Clean -RunTests`) — **PASS**
- **`tests/RunTests.cs`**：`Passed=20, Failed=0, Elapsed=11218 ms`
- **`tests/test-scripts.ps1`**：`Passed=10, Failed=0, Elapsed=41534 ms`
- **`tests/test-e2e.ps1`**：`Passed=6, Failed=0, Elapsed=13595 ms`
- **退出码与环境清理**：`0`；测试结束后已执行 `Remove-Item Env:GITHUB_ACTIONS`，确认 `GITHUB_ACTIONS` 为空。

### Round 3：Lite 分支 + Release `v1.1.0` 打包与工作区洁净度复查 — **PASS**
- **`.\build.ps1 -Lite -RunTests`**：
  - `tests/RunTests.cs`：`Passed=20, Failed=0, Elapsed=11165 ms`
  - `tests/test-scripts.ps1`：`Passed=10, Failed=0, Elapsed=40518 ms`
  - `tests/test-e2e.ps1`：`Passed=2, Failed=0, Elapsed=1278 ms`
  - 退出码：`0`
- **`.\build.ps1 -Clean` + `.\scripts\package-release.ps1`**：
  - 生成并逐项校验 `dist\SHA256SUMS.txt` 与 3 个 `v1.1.0` 归档包（退出码 `0`）：
    - `ChatGPT-proxy-v1.1.0-win-x64.zip`：`170291` bytes | SHA256: `6cf817dcd4392249f8ac0750acbbb95c86794f145ee01df399b8bf7d894d37a4`
    - `ChatGPT-proxy-v1.1.0-lite-win-x64.zip`：`80983` bytes | SHA256: `d17e70c06a6ceb0e5c5ec42e56c03d6efb77eb72584394babba23c4f8787ecf0`
    - `ChatGPT-proxy-v1.1.0-portable-cli-x64.zip`：`87496` bytes | SHA256: `97833bef2018c1b066c508bd6409b84b14d3cd624943adc528e1e81c771e82e7`
- **工作区洁净度 (`git status --short`)**：仅包含预期变更的源码、测试、文档、工作流与脚本（4 个已删除旧 WinForms 文件、4 个新 `src/App/*.cs` 文件及对应修改文件）；`output/`、`output-lite/`、`bin/`、`dist/` 均正确由 `.gitignore` 忽略，无多余临时残留。

---

## 六、`v1.1.0` 迭代审查追踪清单（全部闭环）

| ID | 审查项 | 所属波次 | 状态 |
| :---: | :--- | :---: | :---: |
| `V11-W0-01` | 审定 `docs/ARCHITECTURE.md` §5 架构契约与安全联动约束 | v1.1.0 Wave 0 | **RESOLVED (PASS)** |
| `V11-OPS-01` | 审查 `build.ps1` (`$DefaultVersion="1.1.0"` + 接入 WebUI 单测), `install-online.ps1`, `release.yml`, `README*`, `docs/*` | v1.1.0 Wave 1 | **RESOLVED (PASS)** |
| `V11-APP-01` | 审查 `src/App/` (5 新文件 + 4 旧文件清理确认) 与 `resources/config-web/index.html` | v1.1.0 Wave 1/2 | **RESOLVED (PASS)** |
| `V11-APP-P2-01` | `ConsoleAssets.cs` 增加 `sessionStorage` 标签页作用域刷新令牌缓存 | v1.1.0 Wave 2/3 | **RESOLVED (PASS)** |
| `V11-QA-01` / `V11-QA-P1-01` | 修复 `tests/RunTests.cs` L1421–1479 兼容 `GITHUB_ACTIONS=true` 并完成全套审查 | v1.1.0 Wave 2/3 | **RESOLVED (PASS)** |
| `V11-FINAL-01` | Round 1 / Round 2 (CI 模拟) / Round 3 (Lite + Release `v1.1.0` 打包校验) 全量验收 | v1.1.0 Wave 3 | **RESOLVED (`FINAL_APPROVED`)** |

---

## 七、历史基线归档：`v1.0.0` 终审结论 (`FINAL_APPROVED`)

- **`v1.0.0` 审查与验收**：于 2026-12-29 完成全仓 4 大模块代码审查与 Round 1/2/3 多轮全量验收（`17 + 10 + 5` 全部通过），提交 `bec70b6` ~ `03d6062`。
