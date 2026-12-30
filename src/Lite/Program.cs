using System;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using ChatGptProxy.Core;

namespace ChatGptProxy.Lite
{
    internal class LiteDryRunOutput
    {
        public LiteDryRunOutput()
        {
            Command = "dry-run";
            ConfigPath = "";
            DataDirectory = "";
            ProxyType = "";
            ProxyHost = "";
            BridgeListenHost = "";
            TargetMode = "";
            EffectiveProxyUrl = "";
            ChromiumArgs = "";
            ComplianceNote = "";
        }

        public bool Success { get; set; }
        public string Command { get; set; }
        public bool DryRun { get; set; }
        public string ConfigPath { get; set; }
        public string DataDirectory { get; set; }
        public bool ProxyEnabled { get; set; }
        public string ProxyType { get; set; }
        public string ProxyHost { get; set; }
        public int ProxyPort { get; set; }
        public bool ProxyHasAuth { get; set; }
        public bool BridgeEnabled { get; set; }
        public string BridgeListenHost { get; set; }
        public int BridgeListenPort { get; set; }
        public bool KillSwitch { get; set; }
        public string TargetMode { get; set; }
        public string EffectiveProxyUrl { get; set; }
        public string ChromiumArgs { get; set; }
        public bool ModifiesUserEnv { get; set; }
        public bool ModifiesSystemProxy { get; set; }
        public bool ModifiesShortcuts { get; set; }
        public bool ModifiesCodexToml { get; set; }
        public string ComplianceNote { get; set; }
        public ChatGptInstallInfo ChatGpt { get; set; }
    }

    internal class LiteErrorOutput
    {
        public LiteErrorOutput()
        {
            Error = "";
        }

        public bool Success { get; set; }
        public int ExitCode { get; set; }
        public string Error { get; set; }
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

            bool showHelp = false;
            bool dryRun = false;
            bool jsonOut = false;

            if (args != null)
            {
                for (int k = 0; k < args.Length; k++)
                {
                    string rawCheck = args[k];
                    if (!string.IsNullOrWhiteSpace(rawCheck) &&
                        string.Equals(rawCheck.Trim(), "--json", StringComparison.OrdinalIgnoreCase))
                    {
                        jsonOut = true;
                    }
                }

                for (int i = 0; i < args.Length; i++)
                {
                    string raw = args[i];
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string arg = raw.Trim().ToLowerInvariant();
                    if (arg == "--help" || arg == "-h" || arg == "/?")
                    {
                        showHelp = true;
                    }
                    else if (arg == "--dry-run")
                    {
                        dryRun = true;
                    }
                    else if (arg == "--json")
                    {
                        jsonOut = true;
                    }
                    else if (arg == "--launch")
                    {
                        // Compatible explicit launch flag
                    }
                    else
                    {
                        if (jsonOut)
                        {
                            AppLogger.SetConsoleEcho(false);
                            LiteErrorOutput errObj = new LiteErrorOutput();
                            errObj.Success = false;
                            errObj.ExitCode = 2;
                            errObj.Error = "Unknown argument: " + raw;
                            JavaScriptSerializer serializer = new JavaScriptSerializer();
                            Console.WriteLine(serializer.Serialize(errObj));
                        }
                        else
                        {
                            Console.Error.WriteLine("[ERROR] 未知参数: " + raw);
                            Console.Error.WriteLine("使用 --help 查看用法。");
                        }
                        return 2;
                    }
                }
            }

            if (showHelp)
            {
                PrintHelp();
                return 0;
            }

            if (jsonOut)
            {
                AppLogger.SetConsoleEcho(false);
            }

            ProxyConfig cfg = ConfigStore.Load();

            if (dryRun)
            {
                return RunDryRun(cfg, jsonOut);
            }

            return RunLaunchAndGuard(cfg);
        }

        private static int RunDryRun(ProxyConfig cfg, bool jsonOut)
        {
            ChatGptInstallInfo chatGpt = ChatGptLocator.Detect(cfg.launch.custom_exe_path);

            int simulatedPort = cfg.bridge.enabled
                ? (cfg.bridge.listen_port > 0 ? cfg.bridge.listen_port : 18080)
                : cfg.proxy.port;

            string chromiumArgs = ComLauncher.BuildChromiumArgs(cfg, simulatedPort);
            string effectiveProxyUrl = BuildPreviewProxyUrl(cfg, simulatedPort);

            LiteDryRunOutput output = new LiteDryRunOutput();
            output.Success = true;
            output.DryRun = true;
            output.ConfigPath = ConfigStore.GetConfigPath();
            output.DataDirectory = ConfigStore.GetBaseDataDirectory();
            output.ProxyEnabled = cfg.proxy.enabled;
            output.ProxyType = cfg.proxy.type;
            output.ProxyHost = cfg.proxy.host;
            output.ProxyPort = cfg.proxy.port;
            output.ProxyHasAuth = !string.IsNullOrEmpty(cfg.proxy.username);
            output.BridgeEnabled = cfg.bridge.enabled;
            output.BridgeListenHost = cfg.bridge.listen_host;
            output.BridgeListenPort = cfg.bridge.listen_port;
            output.KillSwitch = cfg.guard.kill_switch;
            output.TargetMode = cfg.launch.target_mode;
            output.EffectiveProxyUrl = effectiveProxyUrl;
            output.ChromiumArgs = chromiumArgs;
            output.ModifiesUserEnv = false;
            output.ModifiesSystemProxy = false;
            output.ModifiesShortcuts = false;
            output.ModifiesCodexToml = false;
            output.ComplianceNote = "Lite 模式严守只读系统边界：不写入用户环境变量、不修改系统代理、不接管快捷方式、不修改 .codex/config.toml。";
            output.ChatGpt = chatGpt;

            if (jsonOut)
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                Console.WriteLine(serializer.Serialize(output));
                return 0;
            }

            Console.WriteLine("== ChatGPT-proxy Lite 演练预览 (--dry-run) ==");
            Console.WriteLine("数据目录: " + output.DataDirectory);
            Console.WriteLine("配置文件: " + output.ConfigPath);
            Console.WriteLine("上游代理: " + (cfg.proxy.enabled
                ? string.Format("{0}://{1}:{2} (auth={3})", cfg.proxy.type, cfg.proxy.host, cfg.proxy.port, output.ProxyHasAuth)
                : "direct (disabled)"));
            Console.WriteLine("内存代理桥: " + (cfg.bridge.enabled
                ? string.Format("启用 ({0}:{1}, 0=自动分配)", cfg.bridge.listen_host, cfg.bridge.listen_port)
                : "禁用（直传上游代理）"));
            Console.WriteLine("Kill Switch: " + (cfg.guard.kill_switch ? "已开启" : "未开启"));
            Console.WriteLine("目标客户端: " + (chatGpt.IsInstalled
                ? string.Format("{0} ({1})", chatGpt.InstallType, chatGpt.InstallType == "msix" ? chatGpt.AppUserModelId : chatGpt.ExecutablePath)
                : "未检测到安装"));
            Console.WriteLine("预计代理地址: " + (string.IsNullOrEmpty(effectiveProxyUrl) ? "(直连)" : effectiveProxyUrl));
            Console.WriteLine("预计启动参数: " + chromiumArgs);
            Console.WriteLine("安全边界确认: 不修改用户环境变量 / 不改系统代理 / 不改快捷方式 / 不改 config.toml");
            return 0;
        }

        private static int RunLaunchAndGuard(ProxyConfig cfg)
        {
            AppLogger.Info("Lite", "启动 ChatGPTProxyLite（无系统改动模式）...");

            LocalBridgeServer bridge = null;
            try
            {
                int effectivePort = cfg.proxy.port;
                if (cfg.bridge.enabled)
                {
                    bridge = new LocalBridgeServer(cfg);
                    bridge.Start(cfg.bridge.listen_host, cfg.bridge.listen_port);
                    effectivePort = bridge.ListenPort;
                    Console.WriteLine(string.Format("[Lite] 内存本地代理桥已启动: http://{0}:{1}",
                        cfg.bridge.listen_host, effectivePort));
                }

                // Lite 契约强制要求 modifyUserEnv = false，绝不写入用户级环境变量
                LaunchResult res = ComLauncher.Launch(cfg, effectivePort, false);
                if (!res.Success)
                {
                    Console.Error.WriteLine("[FAIL] " + res.Message);
                    return 1;
                }

                Console.WriteLine("[OK] " + res.Message);
                Console.WriteLine("[Lite] 生效代理: " + (string.IsNullOrEmpty(res.EffectiveProxyUrl) ? "直连" : res.EffectiveProxyUrl));

                if (bridge != null)
                {
                    Console.WriteLine("[Lite] 正在守护代理桥生命周期，将在所有 ChatGPT 进程退出后自动停止退出（按 Ctrl+C 可提前停止）...");
                    WaitUntilChatGptExitsOrCancel(res.LaunchedPid);
                }

                return 0;
            }
            catch (Exception ex)
            {
                AppLogger.Error("Lite", "Lite 启动失败: " + ex.Message);
                Console.Error.WriteLine("[ERROR] " + AppLogger.RedactSensitive(ex.Message));
                return 1;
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

        private static void WaitUntilChatGptExitsOrCancel(uint launchedPid)
        {
            Stopwatch graceWatch = Stopwatch.StartNew();
            bool observedAlive = false;

            while (!_stopRequested)
            {
                bool alive = IsChatGptProcessAlive(launchedPid);
                if (alive)
                {
                    observedAlive = true;
                }
                else if (observedAlive || graceWatch.ElapsedMilliseconds > 15000)
                {
                    break;
                }

                if (_exitSignal.Wait(1000))
                {
                    break;
                }
            }
        }

        private static bool IsChatGptProcessAlive(uint launchedPid)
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

        private static string BuildPreviewProxyUrl(ProxyConfig cfg, int effectivePort)
        {
            if (cfg.bridge.enabled)
            {
                if (cfg.bridge.listen_port > 0)
                {
                    return string.Format("http://127.0.0.1:{0}", cfg.bridge.listen_port);
                }
                return string.Format("http://127.0.0.1:<auto> (示例参数端口 {0})", effectivePort);
            }
            if (cfg.proxy.enabled && !string.Equals(cfg.proxy.type, "direct", StringComparison.OrdinalIgnoreCase))
            {
                return string.Format("{0}://{1}:{2}", cfg.proxy.type, cfg.proxy.host, cfg.proxy.port);
            }
            return "";
        }

        private static void PrintHelp()
        {
            Console.WriteLine("ChatGPT-proxy Lite 精简启动器 (ChatGPTProxyLite.exe)");
            Console.WriteLine("定位: 零系统修改、零常驻后台，随 ChatGPT 启停而自动退出的极简启动器。");
            Console.WriteLine();
            Console.WriteLine("用法:");
            Console.WriteLine("  ChatGPTProxyLite.exe              读取 config.json，启动内存代理桥并拉起 ChatGPT");
            Console.WriteLine("  ChatGPTProxyLite.exe --dry-run    演练模式：输出将使用的配置、客户端与启动参数但不实际拉起");
            Console.WriteLine("  ChatGPTProxyLite.exe --dry-run --json");
            Console.WriteLine("                                    以 JSON 格式输出演练信息");
            Console.WriteLine("  ChatGPTProxyLite.exe --help       显示本帮助信息");
            Console.WriteLine();
            Console.WriteLine("安全边界:");
            Console.WriteLine("  - 绝不写入用户级环境变量 (HTTP_PROXY 等)");
            Console.WriteLine("  - 绝不修改 Windows 系统代理注册表");
            Console.WriteLine("  - 绝不接管或改动桌面/开始菜单快捷方式");
            Console.WriteLine("  - 绝不修改 %USERPROFILE%\\.codex\\config.toml");
        }
    }
}
