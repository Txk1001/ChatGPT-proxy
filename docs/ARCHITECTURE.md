# ChatGPT-proxy 架构与跨模块接口契约 (Architecture Contract v2 - Frozen)

> 本契约经 Wave 0 总审查智能体审定并冻结。所有子智能体必须 **100% 严格遵守** 以下模型、签名、编码、CLI 参数与行为边界。

---

## 1. 严格语法、编译器与编码门禁

### 1.1 C# 5 (.NET Framework 4.8 `csc.exe`) 强制门禁
- 编译器：`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（C# 5，`.NET Framework 4.8`）。
- 构建必须显式附带 `-utf8output -codepage:65001`。
- **绝对禁止的 C# 6+ 语法**：
  - 禁止 `$"..."` 字符串插值（一律使用 `string.Format(...)`）
  - 禁止 `?.`、`?[]` 空条件运算符（一律显式判断 `!= null`）
  - 禁止 `nameof(...)`（一律使用字符串字面量）
  - 禁止属性或方法的 `=>` 表达式体（仅允许 Lambda 使用 `=>`）
  - 禁止属性初始化器 `public int Port { get; set; } = 7897;`（一律在无参构造函数中赋值！）
  - 禁止 `out var x`、元组 `(a, b)`、模式匹配 `is Type x`、`switch` 表达式、目标类型 `new()`、文件范围命名空间
  - 禁止在 `catch` 或 `finally` 块中使用 `await`
  - 禁止 `using static` 与异常过滤器 `catch (...) when (...)`
- **分层隔离**：`src/Core/` **绝对禁止引用 `System.Windows.Forms` / `System.Drawing` / `PresentationFramework`**（保持纯后台无 UI 依赖，仅允许 `System`、`System.Core`、`System.Net.Http`、`System.Web.Extensions`、`System.Management`、`System.Xml`）。
- **JSON 序列化**：统一使用 `System.Web.Script.Serialization.JavaScriptSerializer`（`System.Web.Extensions.dll`）。所有模型类必须提供 **public 无参构造函数**，所有公开字段一律采用 **public 自动属性 `{ get; set; }`**，且属性名直接与 JSON 字段名一致（避免 `JavaScriptSerializer` 映射不一致）。

### 1.2 PowerShell 5.1 强制门禁
- 所有 `.ps1` 文件（`build.ps1`、`scripts/*.ps1`、`tests/*.ps1`）必须兼容 Windows 10/11 自带的 **Windows PowerShell 5.1** 与 PowerShell 7。
- 禁止 `??`、三元运算符 `? :`、`&&` / `||` 管道链、`-Parallel`。
- 所有包含中文的 `.ps1` / `.cs` 文件必须使用 **UTF-8 with BOM** 保存（`[System.Text.Encoding]::UTF8`）。
- **例外**：向 `%USERPROFILE%\.codex\config.toml` 写入 TOML 时，必须使用 **UTF-8 无 BOM (`new System.Text.UTF8Encoding(false)`)**，确保 Rust TOML 解析器正常读取。
- PowerShell 网络请求前必须设置 `[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::Tls12`。

---

## 2. 核心模型与公共 API (`namespace ChatGptProxy.Core`)

### 2.1 配置模型 (`src/Core/ConfigModel.cs` & `src/Core/ConfigStore.cs`)
所有属性名与 JSON 字段完全一致（`JavaScriptSerializer` 直接映射）：

```csharp
public class ProxyConfig
{
    public ProxyConfig() { /* 初始化默认值并调用 Normalize() */ }
    public int version { get; set; }
    public string language { get; set; } // "auto" | "zh-cn" | "en"
    public string theme { get; set; }    // "system" | "light" | "dark"
    public ProxySettings proxy { get; set; }
    public BridgeSettings bridge { get; set; }
    public LaunchSettings launch { get; set; }
    public GuardSettings guard { get; set; }
    public void Normalize() { ... }
}

public class ProxySettings
{
    public ProxySettings() { /* enabled=true, type="http", host="127.0.0.1", port=7897, username="", password="" */ }
    public bool enabled { get; set; }
    public string type { get; set; }     // "http" | "socks5"
    public string host { get; set; }
    public int port { get; set; }
    public string username { get; set; }
    public string password { get; set; }
}

public class BridgeSettings
{
    public BridgeSettings() { /* enabled=true, listen_host="127.0.0.1", listen_port=0 */ }
    public bool enabled { get; set; }
    public string listen_host { get; set; }
    public int listen_port { get; set; } // 0 = 自动分配空闲端口
}

public class LaunchSettings
{
    public LaunchSettings() { /* target_mode="auto", custom_exe_path="", disable_quic=true, inject_env=true, bypass_list=..., temp_sys_proxy_seconds=20 */ }
    public string target_mode { get; set; } // "auto" | "msix" | "standalone"
    public string custom_exe_path { get; set; }
    public bool disable_quic { get; set; }
    public bool inject_env { get; set; }
    public List<string> bypass_list { get; set; }
    public int temp_sys_proxy_seconds { get; set; }
}

public class GuardSettings
{
    public GuardSettings() { /* kill_switch=false, auto_fix_codex_toml=true, hijack_shortcuts=false */ }
    public bool kill_switch { get; set; }
    public bool auto_fix_codex_toml { get; set; }
    public bool hijack_shortcuts { get; set; }
}
```

- `ConfigStore` 公共方法（支持单元测试注入环境变量 `CHATGPT_PROXY_HOME` 覆盖配置根目录）：
  - `public static string GetBaseDataDirectory()`（若存在 `CHATGPT_PROXY_HOME` 环境变量则用之；否则若运行目录存在 `portable.flag` 或同目录存在 `config.json` 则用运行目录；否则用 `%LOCALAPPDATA%\ChatGPT-proxy`）
  - `public static string GetConfigPath()`
  - `public static ProxyConfig CreateDefault()`
  - `public static ProxyConfig Load()`（反序列化后必调用 `Normalize()` 补齐缺失字段、修正越界端口/枚举）
  - `public static void Save(ProxyConfig cfg)`（原子写入：先写 `.tmp` 再替换，脱敏日志记录）

### 2.2 `AppLogger` (`src/Core/AppLogger.cs`)
- 日志路径：`Path.Combine(ConfigStore.GetBaseDataDirectory(), "logs", "proxy-YYYYMMDD.log")`。
- 公共方法（内部均自动调用 `RedactSensitive`）：
  - `public static string GetLogDirectory()`
  - `public static string GetCurrentLogPath()`
  - `public static void SetConsoleEcho(bool enabled)`（`--json` 模式下设为 `false`，确保 `stdout` 零污染）
  - `public static void Info(string category, string message)`
  - `public static void Warn(string category, string message)`
  - `public static void Error(string category, string message)`
  - `public static string RedactSensitive(string text)`（遮蔽 `password`/`token`/`Authorization: Basic ...`/`http://user:pass@` 等）
  - `public static List<string> GetRecentLines(int maxCount)`
  - `public static event Action<string> OnLogLine;`

### 2.3 `ProxyScanner` & `ConnectivityTester` (`src/Core/ProxyNetwork.cs`)
```csharp
public class DetectedProxy
{
    public DetectedProxy() { Host = "127.0.0.1"; ProtocolGuess = "unknown"; ProcessName = ""; }
    public string Host { get; set; }
    public int Port { get; set; }
    public string ProtocolGuess { get; set; } // "http" | "socks5" | "mixed" | "unknown"
    public string ProcessName { get; set; }
    public int Pid { get; set; }
}

public class ConnectivityResult
{
    public ConnectivityResult() { ProtocolDetected = ""; TargetHost = ""; ErrorMessage = ""; }
    public bool Success { get; set; }
    public int LatencyMs { get; set; }
    public string ProtocolDetected { get; set; } // "http" | "socks5" | "direct" | "unknown"
    public string TargetHost { get; set; }
    public int TargetPort { get; set; }
    public bool TlsVerified { get; set; }
    public string ErrorMessage { get; set; }
}
```
- `ProxyScanner`：
  - `public static List<DetectedProxy> ScanLocalProxies()`（探测常见端口：`7897, 7890, 7891, 10808, 10809, 1080, 1081, 2080, 20171, 20172`，并尝试关联监听 PID 与进程名，且探测协议类型）。
  - `public static string ProbePortProtocol(string host, int port, int timeoutMs)`
- `ConnectivityTester`：
  - `public static Task<ConnectivityResult> TestUpstreamAsync(ProxySettings settings, string targetHost, int targetPort, int timeoutMs, bool performTlsHandshake)`
  - `public static ConnectivityResult TestUpstream(ProxySettings settings, string targetHost, int targetPort, int timeoutMs, bool performTlsHandshake)`（同步包装，默认可通过 `TestUpstreamAsync(settings, "chatgpt.com", 443, 8000, true)` 真实建立隧道并完成 `SslStream` TLS 握手）。

### 2.4 `LocalBridgeServer` (`src/Core/LocalBridgeServer.cs`)
```csharp
public class BridgeStats
{
    public BridgeStats() { CircuitBreakReason = ""; }
    public bool IsRunning { get; set; }
    public int ListenPort { get; set; }
    public long ActiveConnections { get; set; }
    public long TotalConnections { get; set; }
    public long FailedConnections { get; set; }
    public long BlockedByKillSwitch { get; set; }
    public long BytesSent { get; set; }
    public long BytesReceived { get; set; }
    public bool IsCircuitBroken { get; set; }
    public string CircuitBreakReason { get; set; }
}

public class BridgeConnectionEvent
{
    public BridgeConnectionEvent() { Timestamp = ""; ClientProtocol = ""; TargetHost = ""; Status = ""; Error = ""; }
    public string Timestamp { get; set; }
    public string ClientProtocol { get; set; } // "HTTP-CONNECT" | "HTTP-FORWARD" | "SOCKS5"
    public string TargetHost { get; set; }
    public int TargetPort { get; set; }
    public string Status { get; set; }         // "CONNECTED" | "CLOSED" | "FAILED" | "KILL_SWITCH_BLOCKED"
    public int LatencyMs { get; set; }
    public string Error { get; set; }
}
```
- **核心协议与熔断要求**：
  - 单回环端口同时识别入站首字节：`0x05` 走 **SOCKS5 服务端**（支持无需认证，接收 CONNECT `ATYP=1/3/4`），`ASCII` HTTP 方法走 **HTTP 代理服务端**（支持 `CONNECT host:port` 隧道及常规 HTTP 绝对 URI 请求）；
  - 上游支持：`http`（`CONNECT` 含可选 `Proxy-Authorization: Basic`）、`socks5`（RFC 1928 无认证 + RFC 1929 `0x02` 用户名/密码认证）；当 `upstream.enabled == false` 时若未启用 `kill_switch` 则允许直连，若 `kill_switch == true` 则触发熔断拒绝直连；
  - **Kill Switch 行为**：触发熔断时**保持本地监听端口开启**，不关闭 Socket，对所有新请求立即返回 `HTTP/1.1 503 Service Unavailable` 或 SOCKS5 `0x01`（general failure）并记录 `KILL_SWITCH_BLOCKED`，绝不允许客户端因端口拒绝而 fallback 直连！
  - `Start(string bindHost, int bindPort)` 立即绑定 `TcpListener` 并可马上读取 `ListenPort`，后台线程 accept 循环处理。

### 2.5 `ChatGptLocator` & `ComLauncher` (`src/Core/ChatGptLauncher.cs`)
```csharp
public class ChatGptInstallInfo
{
    public ChatGptInstallInfo()
    {
        InstallType = "none";
        PackageFullName = "";
        PackageFamilyName = "";
        AppUserModelId = "";
        InstallLocation = "";
        ExecutablePath = "";
        Version = "";
        RunningPids = new int[0];
    }
    public bool IsInstalled { get; set; }
    public string InstallType { get; set; } // "msix" | "standalone" | "none"
    public string PackageFullName { get; set; }
    public string PackageFamilyName { get; set; }
    public string AppUserModelId { get; set; } // e.g. "OpenAI.Codex_2p2nqsd0c76g0!App"
    public string InstallLocation { get; set; }
    public string ExecutablePath { get; set; }
    public string Version { get; set; }
    public bool IsRunning { get; set; }
    public int[] RunningPids { get; set; }
}

public class LaunchResult
{
    public LaunchResult() { ModeUsed = ""; EffectiveProxyUrl = ""; Message = ""; }
    public bool Success { get; set; }
    public string ModeUsed { get; set; }
    public string EffectiveProxyUrl { get; set; }
    public uint LaunchedPid { get; set; }
    public string Message { get; set; }
}
```
- `ChatGptLocator.Detect(string customExePath)`：优先查注册表 `HKCU\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages`（或 `PackageRepository\Packages`）匹配 `OpenAI.Codex` 并解析 `AppxManifest.xml` 提取 `PackageFamilyName` + `Id="App"` -> `AppUserModelId`，无需每次拉起昂贵的 `powershell.exe`；同时检查常见 standalone 路径及 `customExePath`，并枚举 `ChatGPT` 进程 PID。
- `ComLauncher`：
  - `public static string BuildChromiumArgs(ProxyConfig cfg, int effectiveProxyPort)`（构造 `--proxy-server="http://127.0.0.1:<port>" --proxy-bypass-list="..."` + 可选 `--disable-quic`）
  - `public static void ApplyUserProxyEnv(int effectiveProxyPort, List<string> bypassList)`（写入用户级环境变量 `HTTP_PROXY`, `HTTPS_PROXY`, `ALL_PROXY`, `NO_PROXY`, `NODE_USE_ENV_PROXY` 并广播 `WM_SETTINGCHANGE`）
  - `public static void ClearUserProxyEnv()`
  - `public static LaunchResult Launch(ProxyConfig cfg, int effectiveProxyPort, bool modifyUserEnv)`：
    - MSIX 通过 COM `IApplicationActivationManager` (`CLSID 45BA127D-10A8-46EA-8AB7-56EA9078943C`, `IID 2e941141-7f97-4756-ba1d-9decde894a3d`) 调用 `ActivateApplication(aumid, args, ActivateOptions.None, out pid)`；
    - **Lite 版调用时 `modifyUserEnv` 必须传 `false`（严禁写用户环境变量或快捷方式）**！
  - `public static bool StopRunningChatGpt(int timeoutMs)`

### 2.6 `TempSystemProxyGuard` (`src/Core/TempSystemProxyGuard.cs`)
```csharp
public class TempSysProxyStatus
{
    public TempSysProxyStatus() { BackupFile = ""; OriginalServer = ""; }
    public bool Active { get; set; }
    public string BackupFile { get; set; }
    public int OriginalEnable { get; set; }
    public string OriginalServer { get; set; }
    public string ExpiresAtUtc { get; set; }
}
```
- 公共方法：
  - `public static string GetBackupFilePath()`（`Path.Combine(ConfigStore.GetBaseDataDirectory(), "sysproxy-backup.json")`）
  - `public static bool IsBackupPresent()`
  - `public static TempSysProxyStatus EnableTempProxy(string proxyHostPort, int durationSeconds)`（若已有未恢复备份则保留原始备份不覆盖；写入 `HKCU\...\Internet Settings` 并调用 WinINet `InternetSetOption` 刷新）
  - `public static bool RestoreIfBackedUp()`（恢复原 `ProxyEnable`/`ProxyServer`/`ProxyOverride`，刷新 WinINet，删除备份文件）
  - `public static void SpawnDetachedRestoreWatchdog(string cliExePath, int delaySeconds)`（拉起独立隐藏子进程 `ChatGPTProxyCli.exe --restore-sysproxy --delay <sec>` 防止主程序崩溃遗留系统代理）

### 2.7 `CodexConfigFixer`、`ShortcutManager` & `DoctorService` (`src/Core/DoctorService.cs`)
```csharp
public class CodexFixResult
{
    public CodexFixResult() { ConfigPath = ""; ActionTaken = "none"; Message = ""; }
    public string ConfigPath { get; set; }
    public bool Exists { get; set; }
    public bool WasCompliant { get; set; }
    public bool Fixed { get; set; }
    public string ActionTaken { get; set; } // "none" | "already_ok" | "inserted" | "updated" | "created" | "error"
    public string Message { get; set; }
}

public class ShortcutActionResult
{
    public ShortcutActionResult() { Message = ""; }
    public bool Success { get; set; }
    public int BackedUpCount { get; set; }
    public int CreatedCount { get; set; }
    public int RestoredCount { get; set; }
    public string Message { get; set; }
}

public class DoctorCheckItem
{
    public DoctorCheckItem() { Id = ""; Name = ""; Status = "info"; Detail = ""; Suggestion = ""; }
    public string Id { get; set; }
    public string Name { get; set; }
    public string Status { get; set; } // "ok" | "warn" | "fail" | "info"
    public string Detail { get; set; }
    public string Suggestion { get; set; }
}

public class DoctorReport
{
    public DoctorReport() { Timestamp = ""; OverallStatus = "ok"; Checks = new List<DoctorCheckItem>(); DetectedProxies = new List<DetectedProxy>(); }
    public string Timestamp { get; set; }
    public string OverallStatus { get; set; } // "ok" | "warn" | "fail"
    public ChatGptInstallInfo ChatGpt { get; set; }
    public CodexFixResult CodexConfig { get; set; }
    public ConnectivityResult UpstreamConnectivity { get; set; }
    public List<DetectedProxy> DetectedProxies { get; set; }
    public List<DoctorCheckItem> Checks { get; set; }
}
```
- `CodexConfigFixer`：
  - `public static string GetCodexConfigPath()`（支持 `CODEX_HOME` 环境变量或 `%USERPROFILE%\.codex\config.toml`）
  - `public static CodexFixResult InspectAndFix(bool applyFix, string customTomlPath)`：确保 `respect_system_proxy = true` 位于顶层表（第一个 `[section]` 之前），并强制以 **UTF-8 无 BOM (`new UTF8Encoding(false)`)** 写盘！
- `ShortcutManager`：
  - `public static string GetBackupDirectory()`（`Path.Combine(ConfigStore.GetBaseDataDirectory(), "shortcut-backups")`）
  - `public static ShortcutActionResult TakeOverShortcuts(string launcherExePath)`（扫描桌面与开始菜单 ChatGPT `.lnk`，保留二进制 `.lnk` 原文件备份到备份目录并写入索引，创建指向 `launcherExePath --launch` 的快捷方式及「ChatGPT (代理)」独立快捷方式）
  - `public static ShortcutActionResult RestoreShortcuts()`（无损恢复原二进制 `.lnk` 备份，删除新增代理快捷方式）
- `DoctorService`：
  - `public static DoctorReport RunDiagnostics(ProxyConfig cfg, bool applyFixes)`

---

## 3. CLI 规范 (`ChatGPTProxyCli.exe`)
- 退出码契约：`0` = 成功 / 体检通过，`1` = 失败 / 体检存在 `fail`，`2` = 命令行参数无效。
- `--json` 模式下：`AppLogger.SetConsoleEcho(false)`，仅向 `stdout` 输出单一完整 JSON 对象，不得混杂 banner 或进度文字。
- 支持参数：
  - `--detect [--json]`
  - `--test [--host H] [--port P] [--type http|socks5] [--user U] [--pass W] [--target chatgpt.com:443] [--json]`
  - `--launch [--no-bridge] [--keep-alive] [--json]`
  - `--enable [--json]`
  - `--restore [--json]`
  - `--doctor [--fix] [--json]`
  - `--bridge [--listen-port P]`
  - `--login-window [seconds]`
  - `--restore-sysproxy [--delay seconds]`
  - `--help` / `-h`

## 4. Lite 启动器生命周期契约 (`ChatGPTProxyLite.exe`)
- 严禁修改用户环境变量、系统代理、桌面快捷方式或 `%USERPROFILE%\.codex\config.toml`；
- 启动本地内存态 `LocalBridgeServer`（若配置开启桥接）→ 通过 COM `ActivateApplication` 或直接进程拉起 ChatGPT 并传 `--proxy-server` → 若启动了本地桥接，**守护进程持续存活**直到检测到所有目标 `ChatGPT` 进程退出（或收到关闭信号）再优雅停止桥接并退出。

---

## 5. v1.1.0 UI 架构升级契约（Agy-Proxy 风格左侧边栏控制台）

1. **彻底废除旧版 WinForms 多卡片界面**：
   - 删除 `src/App/MainForm.cs`、`src/App/ThemePalette.cs`、`src/App/UiControls.cs`、`src/App/I18nStrings.cs`。
2. **`src/App/` 新组成（严格 C# 5 / UTF-8 with BOM / `-warn:4 -warnaserror+`）**：
   - `src/App/Program.cs`：单实例 `Mutex` + `EventWaitHandle`（支持 `--launch`、`--minimized`、`--tray`、`--open-ui`、`--headless-ui`、`--json`）；异常退出自动恢复 `TempSystemProxyGuard.RestoreIfBackedUp()`；
   - `src/App/TrayHostContext.cs`：WinForms `ApplicationContext` + `NotifyIcon` 托盘菜单（打开侧边栏控制台、带代理启动 ChatGPT、20s 登录窗口、启停本地桥、切换 Kill Switch、打开日志目录、退出）；关闭 Edge `--app` 窗口不退出托盘与本地桥；
   - `src/App/LocalWebUiServer.cs`：仅绑定 `http://127.0.0.1:<port>/` 的 `HttpListener` 本地控制台与 REST API 服务：
     - 使用 `RNGCryptoServiceProvider` 生成随机 32 字节 Hex `AuthToken`；除 `GET /` 外所有 `/api/*` 路由均校验请求头 `X-CGP-Token`（与 `AuthToken` 固定时间比对）、回环 `Host`（仅 `127.0.0.1:<port>`/`localhost:<port>`）以及同源 `Origin`/`Referer` 防护（非法或未授权返回 `403`）；所有响应均附加 `Cache-Control: no-store` 与 `X-Content-Type-Options: nosniff`；日志严禁打印 `AuthToken`；
     - 公开属性与方法（供单测直接实例化测试）：`public int ListenPort { get; }`、`public string AuthToken { get; }`、`public string BaseUrl { get; }`、`public void Start(int port)`、`public void Stop()`、`public void Dispose()`；
     - 完整路由：`GET /`、`GET /api/state`、`POST /api/save`、`POST /api/reset`、`POST /api/reload`、`POST /api/test`、`POST /api/scan`、`POST /api/bridge/toggle`、`POST /api/bridge/breaker`、`POST /api/launch`、`POST /api/login-window`、`POST /api/login-restore`、`POST /api/codex/fix`、`POST /api/shortcuts/takeover`、`POST /api/shortcuts/restore`、`POST /api/doctor`、`GET /api/logs`、`POST /api/open-path`；
     - 订阅 `LocalBridgeServer.OnConnectionEvent` 与 `AppLogger.OnLogLine` 环形缓冲最近 300 条脱敏日志与隧道记录；
   - `src/App/AppWindowLauncher.cs`：优先调用本地 Microsoft Edge `--app="http://127.0.0.1:<port>/?token=<tok>" --user-data-dir="%LOCALAPPDATA%\ChatGPT-proxy\webui-profile" --window-size=1080,760` 打开无地址栏、无标签页的独立应用窗口，未找到 Edge 时回退默认浏览器；
   - `src/App/ConsoleAssets.cs`：内嵌高精度 **Agy-Proxy 风格左侧边栏控制台**（默认深色 `#1e2227`/`#23272e`/`#5aa2ff`，支持浅色 `#ffffff`/`#f6f7f9` 与跟随系统；顶栏展示配置路径+状态带+语言/主题/还原/保存/`{}` JSON 抽屉/启动 ChatGPT；左侧 176px 导航栏：`代理` / `桥接与防护` / `启动与快捷方式` / `环境体检` / `实时日志`；单列设置行 + `SOCKS5 | HTTP | 直连` 与 `7890·Clash` / `7897·Clash Verge` / `10808·v2rayN` / `1080·SOCKS` 快捷胶囊；零外链 CDN、完整 `escapeHtml` XSS 防护与双语支持）。
3. **`resources/config-web/index.html`**：同步重构为完全统一的 `Agy-Proxy` 左侧边栏视觉与布局。
