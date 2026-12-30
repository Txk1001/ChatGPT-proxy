using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using ChatGptProxy.Core;

namespace ChatGptProxy.Cli
{
    internal class DetectOutput
    {
        public DetectOutput()
        {
            Command = "detect";
            ConfigPath = "";
            DataDirectory = "";
            DetectedProxies = new List<DetectedProxy>();
        }

        public bool Success { get; set; }
        public string Command { get; set; }
        public string ConfigPath { get; set; }
        public string DataDirectory { get; set; }
        public ChatGptInstallInfo ChatGpt { get; set; }
        public List<DetectedProxy> DetectedProxies { get; set; }
    }

    internal class TestProxySummary
    {
        public TestProxySummary()
        {
            Type = "";
            Host = "";
        }

        public bool Enabled { get; set; }
        public string Type { get; set; }
        public string Host { get; set; }
        public int Port { get; set; }
        public bool HasAuth { get; set; }
    }

    internal class TestOutput
    {
        public TestOutput()
        {
            Command = "test";
            ProtocolDetected = "";
            TargetHost = "";
            ErrorMessage = "";
        }

        public bool Success { get; set; }
        public string Command { get; set; }
        public int LatencyMs { get; set; }
        public string ProtocolDetected { get; set; }
        public string TargetHost { get; set; }
        public int TargetPort { get; set; }
        public bool TlsVerified { get; set; }
        public string ErrorMessage { get; set; }
        public TestProxySummary Proxy { get; set; }
    }

    internal class LaunchOutput
    {
        public LaunchOutput()
        {
            Command = "launch";
            ModeUsed = "";
            EffectiveProxyUrl = "";
            Message = "";
        }

        public bool Success { get; set; }
        public string Command { get; set; }
        public bool BridgeUsed { get; set; }
        public int BridgePort { get; set; }
        public string ModeUsed { get; set; }
        public string EffectiveProxyUrl { get; set; }
        public uint LaunchedPid { get; set; }
        public string Message { get; set; }
        public CodexFixResult CodexConfig { get; set; }
    }

    internal class EnableOutput
    {
        public EnableOutput()
        {
            Command = "enable";
            ConfigPath = "";
            Message = "";
        }

        public bool Success { get; set; }
        public string Command { get; set; }
        public string ConfigPath { get; set; }
        public CodexFixResult CodexConfig { get; set; }
        public ShortcutActionResult Shortcuts { get; set; }
        public string Message { get; set; }
    }

    internal class RestoreOutput
    {
        public RestoreOutput()
        {
            Command = "restore";
            Message = "";
        }

        public bool Success { get; set; }
        public string Command { get; set; }
        public bool SystemProxyRestored { get; set; }
        public bool UserEnvCleared { get; set; }
        public ShortcutActionResult Shortcuts { get; set; }
        public string Message { get; set; }
    }

    internal class BridgeStartOutput
    {
        public BridgeStartOutput()
        {
            Command = "bridge";
            ListenHost = "";
            UpstreamType = "";
            UpstreamHost = "";
            Message = "";
        }

        public bool Success { get; set; }
        public string Command { get; set; }
        public string ListenHost { get; set; }
        public int ListenPort { get; set; }
        public bool KillSwitch { get; set; }
        public string UpstreamType { get; set; }
        public string UpstreamHost { get; set; }
        public int UpstreamPort { get; set; }
        public string Message { get; set; }
    }

    internal class LoginWindowOutput
    {
        public LoginWindowOutput()
        {
            Command = "login-window";
            TempProxyServer = "";
            ExpiresAtUtc = "";
            Message = "";
        }

        public bool Success { get; set; }
        public string Command { get; set; }
        public int DurationSeconds { get; set; }
        public string TempProxyServer { get; set; }
        public string ExpiresAtUtc { get; set; }
        public bool Restored { get; set; }
        public string Message { get; set; }
    }

    internal class RestoreSysProxyOutput
    {
        public RestoreSysProxyOutput()
        {
            Command = "restore-sysproxy";
            Message = "";
        }

        public bool Success { get; set; }
        public string Command { get; set; }
        public int DelaySeconds { get; set; }
        public bool Restored { get; set; }
        public string Message { get; set; }
    }

    internal class ErrorOutput
    {
        public ErrorOutput()
        {
            Command = "";
            Error = "";
        }

        public bool Success { get; set; }
        public int ExitCode { get; set; }
        public string Command { get; set; }
        public string Error { get; set; }
    }

    internal class CliOptions
    {
        public CliOptions()
        {
            Command = "";
            Host = "";
            Type = "";
            User = "";
            Pass = "";
            Target = "chatgpt.com:443";
            HasPort = false;
            HasListenPort = false;
            HasDuration = false;
            HasDelay = false;
        }

        public string Command { get; set; }
        public bool Json { get; set; }
        public bool Fix { get; set; }
        public bool NoBridge { get; set; }
        public bool KeepAlive { get; set; }
        public string Host { get; set; }
        public int Port { get; set; }
        public bool HasPort { get; set; }
        public string Type { get; set; }
        public string User { get; set; }
        public string Pass { get; set; }
        public string Target { get; set; }
        public int ListenPort { get; set; }
        public bool HasListenPort { get; set; }
        public int DurationSeconds { get; set; }
        public bool HasDuration { get; set; }
        public int DelaySeconds { get; set; }
        public bool HasDelay { get; set; }
    }

    internal static class Program
    {
        private static readonly ManualResetEventSlim _exitSignal = new ManualResetEventSlim(false);
        private static volatile bool _stopRequested = false;

        public static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch (Exception)
            {
            }

            ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol | SecurityProtocolType.Tls12;

            Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;
                _stopRequested = true;
                _exitSignal.Set();
            };

            string parseError;
            CliOptions opts = ParseArgs(args, out parseError);
            if (!string.IsNullOrEmpty(parseError))
            {
                if (opts != null && opts.Json)
                {
                    AppLogger.SetConsoleEcho(false);
                    ErrorOutput errObj = new ErrorOutput();
                    errObj.Success = false;
                    errObj.ExitCode = 2;
                    errObj.Command = opts.Command;
                    errObj.Error = parseError;
                    WriteJson(errObj);
                }
                else
                {
                    Console.Error.WriteLine("[ERROR] " + parseError);
                    Console.Error.WriteLine("使用 --help 查看全部命令行参数说明。");
                }
                return 2;
            }

            if (opts.Json)
            {
                AppLogger.SetConsoleEcho(false);
            }

            try
            {
                switch (opts.Command)
                {
                    case "help":
                        PrintHelp();
                        return 0;
                    case "detect":
                        return RunDetect(opts);
                    case "test":
                        return RunTest(opts);
                    case "launch":
                        return RunLaunch(opts);
                    case "enable":
                        return RunEnable(opts);
                    case "restore":
                        return RunRestore(opts);
                    case "doctor":
                        return RunDoctor(opts);
                    case "bridge":
                        return RunBridge(opts);
                    case "login-window":
                        return RunLoginWindow(opts);
                    case "restore-sysproxy":
                        return RunRestoreSysProxy(opts);
                    default:
                        PrintHelp();
                        return 0;
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("CLI", string.Format("命令 {0} 执行异常: {1}", opts.Command, ex.Message));
                if (opts.Json)
                {
                    ErrorOutput errObj = new ErrorOutput();
                    errObj.Success = false;
                    errObj.ExitCode = 1;
                    errObj.Command = opts.Command;
                    errObj.Error = AppLogger.RedactSensitive(ex.Message);
                    WriteJson(errObj);
                }
                else
                {
                    Console.Error.WriteLine("[ERROR] " + AppLogger.RedactSensitive(ex.Message));
                }
                return 1;
            }
        }

        private static CliOptions ParseArgs(string[] args, out string error)
        {
            error = "";
            CliOptions opts = new CliOptions();

            if (args == null || args.Length == 0)
            {
                opts.Command = "help";
                return opts;
            }

            // Pre-scan --json so even invalid/early-failing argument orders emit clean JSON
            for (int k = 0; k < args.Length; k++)
            {
                if (!string.IsNullOrEmpty(args[k]) &&
                    string.Equals(args[k].Trim(), "--json", StringComparison.OrdinalIgnoreCase))
                {
                    opts.Json = true;
                }
            }

            for (int i = 0; i < args.Length; i++)
            {
                string raw = args[i];
                if (string.IsNullOrEmpty(raw))
                {
                    continue;
                }
                string lower = raw.Trim().ToLowerInvariant();

                if (lower == "--help" || lower == "-h" || lower == "/?")
                {
                    opts.Command = "help";
                    return opts;
                }
                else if (lower == "--json")
                {
                    opts.Json = true;
                }
                else if (lower == "--fix")
                {
                    opts.Fix = true;
                }
                else if (lower == "--no-bridge")
                {
                    opts.NoBridge = true;
                }
                else if (lower == "--keep-alive")
                {
                    opts.KeepAlive = true;
                }
                else if (lower == "--detect" || lower == "--test" || lower == "--launch" ||
                         lower == "--enable" || lower == "--restore" || lower == "--doctor" ||
                         lower == "--bridge" || lower == "--login-window" || lower == "--restore-sysproxy")
                {
                    string cmd = lower.Substring(2);
                    if (!string.IsNullOrEmpty(opts.Command) && opts.Command != cmd)
                    {
                        error = string.Format("冲突的主命令参数: --{0} 与 --{1}", opts.Command, cmd);
                        return opts;
                    }
                    opts.Command = cmd;

                    if (cmd == "login-window" && i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal))
                    {
                        int secs;
                        if (!int.TryParse(args[i + 1], out secs) || secs < 1 || secs > 3600)
                        {
                            error = "--login-window 秒数无效，期望 1-3600 之间的整数: " + args[i + 1];
                            return opts;
                        }
                        opts.DurationSeconds = secs;
                        opts.HasDuration = true;
                        i++;
                    }
                }
                else if (lower == "--host")
                {
                    string val;
                    if (!TryConsumeValue(args, ref i, "--host", out val, out error)) return opts;
                    opts.Host = val;
                }
                else if (lower == "--port")
                {
                    string val;
                    if (!TryConsumeValue(args, ref i, "--port", out val, out error)) return opts;
                    int port;
                    if (!int.TryParse(val, out port) || port < 1 || port > 65535)
                    {
                        error = "--port 端口号无效，期望 1-65535: " + val;
                        return opts;
                    }
                    opts.Port = port;
                    opts.HasPort = true;
                }
                else if (lower == "--type")
                {
                    string val;
                    if (!TryConsumeValue(args, ref i, "--type", out val, out error)) return opts;
                    string t = val.Trim().ToLowerInvariant();
                    if (t == "socks" || t == "socks5h") t = "socks5";
                    if (t == "https") t = "http";
                    if (t != "http" && t != "socks5" && t != "direct")
                    {
                        error = "--type 协议类型无效（仅支持 http / socks5 / direct）: " + val;
                        return opts;
                    }
                    opts.Type = t;
                }
                else if (lower == "--user")
                {
                    string val;
                    if (!TryConsumeValue(args, ref i, "--user", out val, out error)) return opts;
                    opts.User = val;
                }
                else if (lower == "--pass")
                {
                    string val;
                    if (!TryConsumeValue(args, ref i, "--pass", out val, out error)) return opts;
                    opts.Pass = val;
                }
                else if (lower == "--target")
                {
                    string val;
                    if (!TryConsumeValue(args, ref i, "--target", out val, out error)) return opts;
                    opts.Target = val;
                }
                else if (lower == "--listen-port")
                {
                    string val;
                    if (!TryConsumeValue(args, ref i, "--listen-port", out val, out error)) return opts;
                    int lp;
                    if (!int.TryParse(val, out lp) || lp < 0 || lp > 65535)
                    {
                        error = "--listen-port 端口号无效，期望 0-65535: " + val;
                        return opts;
                    }
                    opts.ListenPort = lp;
                    opts.HasListenPort = true;
                }
                else if (lower == "--delay")
                {
                    string val;
                    if (!TryConsumeValue(args, ref i, "--delay", out val, out error)) return opts;
                    int delay;
                    if (!int.TryParse(val, out delay) || delay < 0 || delay > 86400)
                    {
                        error = "--delay 秒数无效，期望 0-86400: " + val;
                        return opts;
                    }
                    opts.DelaySeconds = delay;
                    opts.HasDelay = true;
                }
                else
                {
                    error = "未知或无效的命令行参数: " + raw;
                    return opts;
                }
            }

            if (string.IsNullOrEmpty(opts.Command))
            {
                error = "未指定命令操作（请使用 --detect / --test / --launch / --doctor / --help 等）";
                return opts;
            }

            if (opts.Fix && opts.Command != "doctor")
            {
                error = "--fix 只能配合 --doctor 使用";
                return opts;
            }
            if ((opts.NoBridge || opts.KeepAlive) && opts.Command != "launch")
            {
                error = "--no-bridge 与 --keep-alive 只能配合 --launch 使用";
                return opts;
            }
            if (opts.HasListenPort && opts.Command != "bridge")
            {
                error = "--listen-port 只能配合 --bridge 使用";
                return opts;
            }
            if (opts.HasDelay && opts.Command != "restore-sysproxy")
            {
                error = "--delay 只能配合 --restore-sysproxy 使用";
                return opts;
            }

            return opts;
        }

        private static bool TryConsumeValue(string[] args, ref int index, string flagName, out string value, out string error)
        {
            value = "";
            error = "";
            if (index + 1 >= args.Length)
            {
                error = string.Format("参数 {0} 缺少取值", flagName);
                return false;
            }
            index++;
            value = args[index] ?? "";
            return true;
        }

        private static int RunDetect(CliOptions opts)
        {
            ProxyConfig cfg = ConfigStore.Load();
            ChatGptInstallInfo chatGpt = ChatGptLocator.Detect(cfg.launch.custom_exe_path);
            List<DetectedProxy> proxies = ProxyScanner.ScanLocalProxies();

            DetectOutput output = new DetectOutput();
            output.Success = true;
            output.ConfigPath = ConfigStore.GetConfigPath();
            output.DataDirectory = ConfigStore.GetBaseDataDirectory();
            output.ChatGpt = chatGpt;
            output.DetectedProxies = proxies;

            if (opts.Json)
            {
                WriteJson(output);
            }
            else
            {
                Console.WriteLine("== 环境与客户端探测 ==");
                Console.WriteLine("数据目录: " + output.DataDirectory);
                Console.WriteLine("配置文件: " + output.ConfigPath);
                if (chatGpt.IsInstalled)
                {
                    Console.WriteLine(string.Format("ChatGPT Desktop: 已安装 ({0}) | 版本={1} | 入口={2}",
                        chatGpt.InstallType,
                        string.IsNullOrEmpty(chatGpt.Version) ? "unknown" : chatGpt.Version,
                        chatGpt.InstallType == "msix" ? chatGpt.AppUserModelId : chatGpt.ExecutablePath));
                }
                else
                {
                    Console.WriteLine("ChatGPT Desktop: 未检测到 MSIX 或独立版安装");
                }
                Console.WriteLine("运行状态: " + (chatGpt.IsRunning ? ("运行中 (PID=" + JoinInts(chatGpt.RunningPids) + ")") : "未运行"));

                Console.WriteLine("本地代理端口探测:");
                if (proxies.Count == 0)
                {
                    Console.WriteLine("  (未发现常见本地代理端口监听)");
                }
                else
                {
                    for (int i = 0; i < proxies.Count; i++)
                    {
                        DetectedProxy p = proxies[i];
                        Console.WriteLine(string.Format("  - {0}:{1}  协议={2}  进程={3} (PID={4})",
                            p.Host, p.Port, p.ProtocolGuess,
                            string.IsNullOrEmpty(p.ProcessName) ? "unknown" : p.ProcessName, p.Pid));
                    }
                }
            }
            return 0;
        }

        private static int RunTest(CliOptions opts)
        {
            ProxyConfig cfg = ConfigStore.Load();
            ProxySettings settings = new ProxySettings();
            settings.enabled = cfg.proxy.enabled;
            settings.type = cfg.proxy.type;
            settings.host = cfg.proxy.host;
            settings.port = cfg.proxy.port;
            settings.username = cfg.proxy.username;
            settings.password = cfg.proxy.password;

            if (!string.IsNullOrEmpty(opts.Host)) settings.host = opts.Host.Trim();
            if (opts.HasPort) settings.port = opts.Port;
            if (!string.IsNullOrEmpty(opts.Type))
            {
                settings.type = opts.Type;
                settings.enabled = (opts.Type != "direct");
            }
            if (!string.IsNullOrEmpty(opts.User)) settings.username = opts.User;
            if (!string.IsNullOrEmpty(opts.Pass)) settings.password = opts.Pass;

            string targetHost;
            int targetPort;
            if (!TryParseTarget(opts.Target, 443, out targetHost, out targetPort))
            {
                if (opts.Json)
                {
                    ErrorOutput err = new ErrorOutput();
                    err.Success = false;
                    err.ExitCode = 2;
                    err.Command = "test";
                    err.Error = "无效的 --target 目标地址: " + opts.Target;
                    WriteJson(err);
                }
                else
                {
                    Console.Error.WriteLine("[ERROR] 无效的 --target 目标地址: " + opts.Target);
                }
                return 2;
            }

            ConnectivityResult res = ConnectivityTester.TestUpstream(settings, targetHost, targetPort, 8000, true);

            TestOutput output = new TestOutput();
            output.Success = res.Success;
            output.LatencyMs = res.LatencyMs;
            output.ProtocolDetected = res.ProtocolDetected;
            output.TargetHost = res.TargetHost;
            output.TargetPort = res.TargetPort;
            output.TlsVerified = res.TlsVerified;
            output.ErrorMessage = AppLogger.RedactSensitive(res.ErrorMessage);
            output.Proxy = new TestProxySummary();
            output.Proxy.Enabled = settings.enabled;
            output.Proxy.Type = settings.type;
            output.Proxy.Host = settings.host;
            output.Proxy.Port = settings.port;
            output.Proxy.HasAuth = !string.IsNullOrEmpty(settings.username);

            if (opts.Json)
            {
                WriteJson(output);
            }
            else
            {
                string proxyLabel = output.Proxy.Enabled
                    ? string.Format("{0}://{1}:{2}", output.Proxy.Type, output.Proxy.Host, output.Proxy.Port)
                    : "direct";
                if (res.Success)
                {
                    Console.WriteLine(string.Format("[PASS] 连通测试成功: {0} -> {1}:{2} | TLS={3} | 延迟={4} ms",
                        proxyLabel, res.TargetHost, res.TargetPort, res.TlsVerified, res.LatencyMs));
                }
                else
                {
                    Console.Error.WriteLine(string.Format("[FAIL] 连通测试失败: {0} -> {1}:{2} | 原因={3}",
                        proxyLabel, res.TargetHost, res.TargetPort, output.ErrorMessage));
                }
            }

            return res.Success ? 0 : 1;
        }

        private static int RunLaunch(CliOptions opts)
        {
            ProxyConfig cfg = ConfigStore.Load();

            CodexFixResult codexRes = null;
            if (cfg.guard.auto_fix_codex_toml)
            {
                codexRes = CodexConfigFixer.InspectAndFix(true, null);
            }

            bool useBridge = cfg.bridge.enabled && !opts.NoBridge;
            LocalBridgeServer bridge = null;
            try
            {
                int effectivePort = cfg.proxy.port;
                if (useBridge)
                {
                    bridge = new LocalBridgeServer(cfg);
                    bridge.Start(cfg.bridge.listen_host, cfg.bridge.listen_port);
                    effectivePort = bridge.ListenPort;
                }

                LaunchResult launchRes = ComLauncher.Launch(cfg, effectivePort, true);

                LaunchOutput output = new LaunchOutput();
                output.Success = launchRes.Success;
                output.BridgeUsed = useBridge;
                output.BridgePort = useBridge ? effectivePort : 0;
                output.ModeUsed = launchRes.ModeUsed;
                output.EffectiveProxyUrl = launchRes.EffectiveProxyUrl;
                output.LaunchedPid = launchRes.LaunchedPid;
                output.Message = launchRes.Message;
                output.CodexConfig = codexRes;

                if (opts.Json)
                {
                    WriteJson(output);
                    Console.Out.Flush();
                }
                else
                {
                    if (launchRes.Success)
                    {
                        Console.WriteLine("[OK] " + launchRes.Message);
                        Console.WriteLine("生效代理: " + (string.IsNullOrEmpty(launchRes.EffectiveProxyUrl) ? "直连" : launchRes.EffectiveProxyUrl));
                    }
                    else
                    {
                        Console.Error.WriteLine("[FAIL] " + launchRes.Message);
                    }
                }

                if (!launchRes.Success)
                {
                    return 1;
                }

                if (useBridge || opts.KeepAlive)
                {
                    if (!opts.Json)
                    {
                        Console.WriteLine(opts.KeepAlive
                            ? "持续守护模式已启动（按 Ctrl+C 停止桥接并退出）..."
                            : "本地透明桥接运行中，将在 ChatGPT 退出后自动停止（按 Ctrl+C 可立即退出）...");
                    }
                    WaitForChatGptOrCancel(launchRes.LaunchedPid, opts.KeepAlive);
                }

                return 0;
            }
            finally
            {
                if (bridge != null)
                {
                    bridge.Stop();
                    bridge.Dispose();
                }
            }
        }

        private static int RunEnable(CliOptions opts)
        {
            ProxyConfig cfg = ConfigStore.Load();
            string configPath = ConfigStore.GetConfigPath();
            if (!File.Exists(configPath))
            {
                ConfigStore.Save(cfg);
            }

            CodexFixResult codexRes = null;
            if (cfg.guard.auto_fix_codex_toml)
            {
                codexRes = CodexConfigFixer.InspectAndFix(true, null);
            }
            else
            {
                codexRes = CodexConfigFixer.InspectAndFix(false, null);
            }

            string launcherExe = ResolveGuiOrSelfExePath();
            ShortcutActionResult shortcutRes = ShortcutManager.TakeOverShortcuts(launcherExe);

            if (shortcutRes.Success && !cfg.guard.hijack_shortcuts)
            {
                cfg.guard.hijack_shortcuts = true;
                ConfigStore.Save(cfg);
            }

            EnableOutput output = new EnableOutput();
            output.Success = shortcutRes.Success;
            output.ConfigPath = configPath;
            output.CodexConfig = codexRes;
            output.Shortcuts = shortcutRes;
            output.Message = shortcutRes.Message;

            if (opts.Json)
            {
                WriteJson(output);
            }
            else
            {
                Console.WriteLine(shortcutRes.Success ? ("[OK] " + shortcutRes.Message) : ("[FAIL] " + shortcutRes.Message));
                if (codexRes != null)
                {
                    Console.WriteLine("[INFO] Codex config.toml: " + codexRes.Message);
                }
            }

            return shortcutRes.Success ? 0 : 1;
        }

        private static int RunRestore(CliOptions opts)
        {
            bool sysRestored = TempSystemProxyGuard.RestoreIfBackedUp();
            ShortcutActionResult shortcutRes = ShortcutManager.RestoreShortcuts();
            bool envCleared = false;
            try
            {
                ComLauncher.ClearUserProxyEnv();
                envCleared = true;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("CLI", "清理用户代理环境变量失败: " + ex.Message);
            }

            RestoreOutput output = new RestoreOutput();
            output.Success = shortcutRes.Success;
            output.SystemProxyRestored = sysRestored;
            output.UserEnvCleared = envCleared;
            output.Shortcuts = shortcutRes;
            output.Message = string.Format("系统代理恢复={0}, 用户环境变量清理={1}, {2}",
                sysRestored, envCleared, shortcutRes.Message);

            if (opts.Json)
            {
                WriteJson(output);
            }
            else
            {
                Console.WriteLine("[OK] " + output.Message);
            }

            return output.Success ? 0 : 1;
        }

        private static int RunDoctor(CliOptions opts)
        {
            ProxyConfig cfg = ConfigStore.Load();
            DoctorReport report = DoctorService.RunDiagnostics(cfg, opts.Fix);

            if (opts.Json)
            {
                WriteJson(report);
            }
            else
            {
                Console.WriteLine(string.Format("== ChatGPT-proxy 诊断报告 ({0}) ==", report.OverallStatus.ToUpperInvariant()));
                for (int i = 0; i < report.Checks.Count; i++)
                {
                    DoctorCheckItem item = report.Checks[i];
                    string tag = item.Status == "ok" ? "[PASS]" : (item.Status == "fail" ? "[FAIL]" : (item.Status == "warn" ? "[WARN]" : "[INFO]"));
                    Console.WriteLine(string.Format("  {0} {1}: {2}", tag, item.Name, item.Detail));
                    if (!string.IsNullOrEmpty(item.Suggestion))
                    {
                        Console.WriteLine("         建议: " + item.Suggestion);
                    }
                }
            }

            return report.OverallStatus == "fail" ? 1 : 0;
        }

        private static int RunBridge(CliOptions opts)
        {
            ProxyConfig cfg = ConfigStore.Load();
            int port = opts.HasListenPort ? opts.ListenPort : cfg.bridge.listen_port;

            using (LocalBridgeServer bridge = new LocalBridgeServer(cfg))
            {
                if (!opts.Json)
                {
                    bridge.OnConnectionEvent += delegate(BridgeConnectionEvent evt)
                    {
                        if (evt != null)
                        {
                            Console.WriteLine(string.Format("[{0}] {1} {2}:{3} -> {4} ({5}ms){6}",
                                DateTime.Now.ToString("HH:mm:ss"),
                                evt.ClientProtocol,
                                evt.TargetHost,
                                evt.TargetPort,
                                evt.Status,
                                evt.LatencyMs,
                                string.IsNullOrEmpty(evt.Error) ? "" : (" | " + evt.Error)));
                        }
                    };
                }

                bridge.Start(cfg.bridge.listen_host, port);

                if (opts.Json)
                {
                    BridgeStartOutput info = new BridgeStartOutput();
                    info.Success = true;
                    info.ListenHost = cfg.bridge.listen_host;
                    info.ListenPort = bridge.ListenPort;
                    info.KillSwitch = cfg.guard.kill_switch;
                    info.UpstreamType = cfg.proxy.enabled ? cfg.proxy.type : "direct";
                    info.UpstreamHost = cfg.proxy.host;
                    info.UpstreamPort = cfg.proxy.port;
                    info.Message = string.Format("本地透明代理桥已就绪: {0}:{1}", cfg.bridge.listen_host, bridge.ListenPort);
                    WriteJson(info);
                    Console.Out.Flush();
                }
                else
                {
                    Console.WriteLine(string.Format("本地透明代理桥监听中: http://{0}:{1} (同时支持 HTTP/SOCKS5 入站)",
                        cfg.bridge.listen_host, bridge.ListenPort));
                    Console.WriteLine(string.Format("上游代理: {0} | Kill Switch: {1}",
                        cfg.proxy.enabled ? string.Format("{0}://{1}:{2}", cfg.proxy.type, cfg.proxy.host, cfg.proxy.port) : "direct",
                        cfg.guard.kill_switch));
                    Console.WriteLine("按 Ctrl+C 停止桥接服务...");
                }

                _exitSignal.Wait();
                bridge.Stop();
            }

            return 0;
        }

        private static int RunLoginWindow(CliOptions opts)
        {
            ProxyConfig cfg = ConfigStore.Load();
            int seconds = opts.HasDuration ? opts.DurationSeconds : cfg.launch.temp_sys_proxy_seconds;
            if (seconds < 1) seconds = 20;

            if (!cfg.proxy.enabled && cfg.guard.kill_switch)
            {
                string msg = "上游代理已禁用且 Kill Switch 开启，无法启用临时系统代理登录窗口。";
                if (opts.Json)
                {
                    ErrorOutput err = new ErrorOutput();
                    err.Success = false;
                    err.ExitCode = 1;
                    err.Command = "login-window";
                    err.Error = msg;
                    WriteJson(err);
                }
                else
                {
                    Console.Error.WriteLine("[FAIL] " + msg);
                }
                return 1;
            }

            LocalBridgeServer bridge = null;
            try
            {
                string sysProxyAddr;
                if (cfg.bridge.enabled || string.Equals(cfg.proxy.type, "socks5", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(cfg.proxy.username))
                {
                    bridge = new LocalBridgeServer(cfg);
                    bridge.Start("127.0.0.1", 0);
                    sysProxyAddr = "127.0.0.1:" + bridge.ListenPort;
                }
                else
                {
                    sysProxyAddr = cfg.proxy.host + ":" + cfg.proxy.port;
                }

                TempSysProxyStatus status = TempSystemProxyGuard.EnableTempProxy(sysProxyAddr, seconds);
                string selfExe = Assembly.GetExecutingAssembly().Location;
                TempSystemProxyGuard.SpawnDetachedRestoreWatchdog(selfExe, seconds + 2);

                if (opts.Json)
                {
                    LoginWindowOutput outObj = new LoginWindowOutput();
                    outObj.Success = true;
                    outObj.DurationSeconds = seconds;
                    outObj.TempProxyServer = sysProxyAddr;
                    outObj.ExpiresAtUtc = status.ExpiresAtUtc;
                    outObj.Restored = false;
                    outObj.Message = string.Format("临时系统代理已开启 {0} 秒 ({1})", seconds, sysProxyAddr);
                    WriteJson(outObj);
                    Console.Out.Flush();
                }
                else
                {
                    Console.WriteLine(string.Format("[OK] 已启用 {0} 秒临时系统代理: {1}", seconds, sysProxyAddr));
                    Console.WriteLine("请在浏览器中完成登录，到期或按 Ctrl+C 将自动恢复原始系统代理...");
                }

                _exitSignal.Wait(seconds * 1000);
                bool restored = TempSystemProxyGuard.RestoreIfBackedUp();
                if (!opts.Json)
                {
                    Console.WriteLine(restored ? "[OK] 已恢复原始系统代理设置。" : "[INFO] 临时系统代理已还原。");
                }
                return 0;
            }
            finally
            {
                TempSystemProxyGuard.RestoreIfBackedUp();
                if (bridge != null)
                {
                    bridge.Stop();
                    bridge.Dispose();
                }
            }
        }

        private static int RunRestoreSysProxy(CliOptions opts)
        {
            int delay = opts.HasDelay ? opts.DelaySeconds : 0;
            if (delay > 0)
            {
                _exitSignal.Wait(delay * 1000);
            }

            bool restored = TempSystemProxyGuard.RestoreIfBackedUp();

            RestoreSysProxyOutput output = new RestoreSysProxyOutput();
            output.Success = true;
            output.DelaySeconds = delay;
            output.Restored = restored;
            output.Message = restored ? "已根据 sysproxy-backup.json 恢复原始系统代理。" : "未检测到临时系统代理备份，无需恢复。";

            if (opts.Json)
            {
                WriteJson(output);
            }
            else
            {
                Console.WriteLine("[OK] " + output.Message);
            }
            return 0;
        }

        private static void WaitForChatGptOrCancel(uint launchedPid, bool keepAlive)
        {
            if (keepAlive)
            {
                _exitSignal.Wait();
                return;
            }

            Stopwatch startupGrace = Stopwatch.StartNew();
            bool sawTargetProcess = false;

            while (!_stopRequested)
            {
                bool alive = IsAnyChatGptAlive(launchedPid);
                if (alive)
                {
                    sawTargetProcess = true;
                }
                else if (sawTargetProcess || startupGrace.ElapsedMilliseconds > 12000)
                {
                    break;
                }

                if (_exitSignal.Wait(1000))
                {
                    break;
                }
            }
        }

        private static bool IsAnyChatGptAlive(uint launchedPid)
        {
            if (launchedPid > 0)
            {
                try
                {
                    using (Process p = Process.GetProcessById((int)launchedPid))
                    {
                        if (!p.HasExited)
                        {
                            return true;
                        }
                    }
                }
                catch (Exception)
                {
                }
            }

            try
            {
                Process[] procs = Process.GetProcessesByName("ChatGPT");
                bool any = procs.Length > 0;
                for (int i = 0; i < procs.Length; i++)
                {
                    try { procs[i].Dispose(); } catch (Exception) { }
                }
                return any;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string ResolveGuiOrSelfExePath()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(baseDir))
            {
                string guiExe = Path.Combine(baseDir, "ChatGPTProxy.exe");
                if (File.Exists(guiExe))
                {
                    return guiExe;
                }
            }
            return Assembly.GetExecutingAssembly().Location;
        }

        private static bool TryParseTarget(string target, int defaultPort, out string host, out int port)
        {
            host = "";
            port = defaultPort;
            if (string.IsNullOrWhiteSpace(target))
            {
                return false;
            }

            string trimmed = target.Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal))
            {
                int close = trimmed.IndexOf(']');
                if (close <= 1) return false;
                host = trimmed.Substring(1, close - 1);
                if (close + 1 < trimmed.Length && trimmed[close + 1] == ':')
                {
                    return int.TryParse(trimmed.Substring(close + 2), out port) && port >= 1 && port <= 65535;
                }
                return true;
            }

            int colon = trimmed.LastIndexOf(':');
            if (colon > 0 && trimmed.IndexOf(':') == colon)
            {
                host = trimmed.Substring(0, colon).Trim();
                return !string.IsNullOrEmpty(host) && int.TryParse(trimmed.Substring(colon + 1), out port) && port >= 1 && port <= 65535;
            }

            host = trimmed;
            return !string.IsNullOrWhiteSpace(host);
        }

        private static string JoinInts(int[] values)
        {
            if (values == null || values.Length == 0) return "";
            string[] strs = new string[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                strs[i] = values[i].ToString();
            }
            return string.Join(",", strs);
        }

        private static void WriteJson(object obj)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string compact = serializer.Serialize(obj);
            string pretty = FormatJsonReadable(compact);
            Console.WriteLine(pretty);
        }

        private static string FormatJsonReadable(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return "{}";
            }
            StringBuilder sb = new StringBuilder(json.Length * 2);
            bool inQuotes = false;
            int indent = 0;

            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && (i == 0 || !IsEscapedQuote(json, i)))
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                    continue;
                }
                if (inQuotes)
                {
                    sb.Append(ch);
                    continue;
                }
                if (ch == '{' || ch == '[')
                {
                    sb.Append(ch);
                    int next = SkipWs(json, i + 1);
                    if (next < json.Length && ((ch == '{' && json[next] == '}') || (ch == '[' && json[next] == ']')))
                    {
                        sb.Append(json[next]);
                        i = next;
                    }
                    else
                    {
                        indent++;
                        sb.Append(Environment.NewLine);
                        AppendSpaces(sb, indent);
                    }
                }
                else if (ch == '}' || ch == ']')
                {
                    indent = Math.Max(0, indent - 1);
                    sb.Append(Environment.NewLine);
                    AppendSpaces(sb, indent);
                    sb.Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(ch);
                    sb.Append(Environment.NewLine);
                    AppendSpaces(sb, indent);
                }
                else if (ch == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(ch))
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }

        private static bool IsEscapedQuote(string s, int index)
        {
            int count = 0;
            for (int i = index - 1; i >= 0 && s[i] == '\\'; i--)
            {
                count++;
            }
            return (count % 2) == 1;
        }

        private static int SkipWs(string s, int index)
        {
            while (index < s.Length && char.IsWhiteSpace(s[index])) index++;
            return index;
        }

        private static void AppendSpaces(StringBuilder sb, int indent)
        {
            for (int i = 0; i < indent; i++) sb.Append("  ");
        }

        private static void PrintHelp()
        {
            Console.WriteLine("ChatGPT-proxy CLI 工具 (ChatGPTProxyCli.exe)");
            Console.WriteLine("用法:");
            Console.WriteLine("  ChatGPTProxyCli.exe <命令> [选项]");
            Console.WriteLine();
            Console.WriteLine("主要命令:");
            Console.WriteLine("  --detect [--json]                    探测 ChatGPT 安装 (MSIX/独立版) 与本机活跃代理端口");
            Console.WriteLine("  --test [选项] [--json]               测试通过上游代理访问目标并校验 TLS 握手");
            Console.WriteLine("      --host <H>                       代理主机 (默认读取 config.json)");
            Console.WriteLine("      --port <P>                       代理端口");
            Console.WriteLine("      --type <http|socks5|direct>      代理协议");
            Console.WriteLine("      --user <U> --pass <W>            代理认证用户名与密码");
            Console.WriteLine("      --target <host:port>             目标地址 (默认 chatgpt.com:443)");
            Console.WriteLine("  --launch [--no-bridge] [--keep-alive] [--json]");
            Console.WriteLine("                                       启动本地透明代理桥并拉起 ChatGPT Desktop");
            Console.WriteLine("  --enable [--json]                    修复 Codex 配置并接管桌面/开始菜单快捷方式");
            Console.WriteLine("  --restore [--json]                   恢复临时系统代理、快捷方式与用户环境变量");
            Console.WriteLine("  --doctor [--fix] [--json]            执行全面环境诊断 (--fix 可自动修复已知问题)");
            Console.WriteLine("  --bridge [--listen-port P] [--json]  前台运行本地 HTTP/SOCKS5 透明代理桥");
            Console.WriteLine("  --login-window [seconds] [--json]    开启临时系统代理窗口用于 OAuth 登录 (默认 20s)");
            Console.WriteLine("  --restore-sysproxy [--delay S] [--json]");
            Console.WriteLine("                                       延迟恢复临时系统代理备份 (看门狗内部调用)");
            Console.WriteLine("  --help, -h                           显示本帮助信息");
            Console.WriteLine();
            Console.WriteLine("退出码: 0 = 成功/通过 | 1 = 失败/存在诊断 FAIL | 2 = 参数无效");
        }
    }
}
