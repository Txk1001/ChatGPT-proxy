using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using ChatGptProxy.Core;

namespace ChatGptProxy.App
{
    public interface IWebUiController
    {
        ProxyConfig GetConfigSnapshot();
        ProxyConfig SaveConfig(ProxyConfig newConfig);
        ProxyConfig ResetConfig();
        ProxyConfig ReloadConfig();
        BridgeStats GetBridgeStats();
        BridgeStats ToggleBridge(string requestedAction);
        BridgeStats SetCircuitBreaker(bool? broken);
        LaunchResult LaunchChatGpt();
        int GetLoginWindowRemainingSeconds();
        TempSysProxyStatus StartLoginWindow(int requestedSeconds, out int actualSeconds, out string error);
        bool RestoreLoginWindow();
        void SyncShortcutFlag(bool hijacked);
    }

    internal sealed class DefaultWebUiController : IWebUiController
    {
        private readonly LocalBridgeServer _bridge;
        private readonly object _lock = new object();
        private ProxyConfig _config;

        public DefaultWebUiController(LocalBridgeServer bridge)
        {
            _bridge = bridge ?? new LocalBridgeServer();
            _config = ConfigStore.Load();
        }

        public ProxyConfig GetConfigSnapshot()
        {
            lock (_lock)
            {
                return CloneConfig(_config);
            }
        }

        public ProxyConfig SaveConfig(ProxyConfig newConfig)
        {
            if (newConfig == null) newConfig = ConfigStore.CreateDefault();
            newConfig.Normalize();
            ConfigStore.Save(newConfig);
            lock (_lock)
            {
                _config = CloneConfig(newConfig);
            }
            _bridge.UpdateConfig(newConfig);
            return GetConfigSnapshot();
        }

        public ProxyConfig ResetConfig()
        {
            ProxyConfig def = ConfigStore.CreateDefault();
            return SaveConfig(def);
        }

        public ProxyConfig ReloadConfig()
        {
            ProxyConfig loaded = ConfigStore.Load();
            lock (_lock)
            {
                _config = CloneConfig(loaded);
            }
            _bridge.UpdateConfig(loaded);
            return GetConfigSnapshot();
        }

        public BridgeStats GetBridgeStats()
        {
            return _bridge.GetStats();
        }

        public BridgeStats ToggleBridge(string requestedAction)
        {
            string act = (requestedAction ?? "").Trim().ToLowerInvariant();
            bool shouldStart = act == "start" || (act != "stop" && !_bridge.IsRunning);
            if (shouldStart)
            {
                if (!_bridge.IsRunning)
                {
                    ProxyConfig snap = GetConfigSnapshot();
                    _bridge.UpdateConfig(snap);
                    _bridge.Start(snap.bridge.listen_host, snap.bridge.listen_port);
                }
            }
            else
            {
                if (_bridge.IsRunning)
                {
                    _bridge.Stop();
                }
            }
            return _bridge.GetStats();
        }

        public BridgeStats SetCircuitBreaker(bool? broken)
        {
            BridgeStats st = _bridge.GetStats();
            bool target = broken.HasValue ? broken.Value : !st.IsCircuitBroken;
            if (target)
            {
                _bridge.SetCircuitBroken(true, "Manual Kill Switch circuit breaker tripped.");
            }
            else
            {
                _bridge.SetCircuitBroken(false, "");
                ProxyConfig cfg = GetConfigSnapshot();
                if (cfg.guard.kill_switch && !cfg.proxy.enabled)
                {
                    cfg.proxy.enabled = true;
                    SaveConfig(cfg);
                }
            }
            return _bridge.GetStats();
        }

        public LaunchResult LaunchChatGpt()
        {
            ProxyConfig cfg = GetConfigSnapshot();
            if (cfg.guard.auto_fix_codex_toml)
            {
                CodexConfigFixer.InspectAndFix(true, null);
            }
            int port = cfg.proxy.port;
            if (cfg.bridge.enabled)
            {
                if (!_bridge.IsRunning)
                {
                    _bridge.UpdateConfig(cfg);
                    _bridge.Start(cfg.bridge.listen_host, cfg.bridge.listen_port);
                }
                port = _bridge.ListenPort;
            }
            return ComLauncher.Launch(cfg, port, true);
        }

        public int GetLoginWindowRemainingSeconds()
        {
            return 0;
        }

        public TempSysProxyStatus StartLoginWindow(int requestedSeconds, out int actualSeconds, out string error)
        {
            error = "";
            ProxyConfig cfg = GetConfigSnapshot();
            actualSeconds = requestedSeconds > 0 ? requestedSeconds : cfg.launch.temp_sys_proxy_seconds;
            if (actualSeconds < 5) actualSeconds = 20;

            if (!cfg.proxy.enabled && cfg.guard.kill_switch)
            {
                error = "Upstream proxy is disabled while Kill Switch is active.";
                return null;
            }

            if (cfg.bridge.enabled && !_bridge.IsRunning)
            {
                _bridge.UpdateConfig(cfg);
                _bridge.Start(cfg.bridge.listen_host, cfg.bridge.listen_port);
            }

            string target = _bridge.IsRunning
                ? ("127.0.0.1:" + _bridge.ListenPort)
                : (cfg.proxy.host + ":" + cfg.proxy.port);

            TempSysProxyStatus st = TempSystemProxyGuard.EnableTempProxy(target, actualSeconds);
            string cliExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory ?? ".", "ChatGPTProxyCli.exe");
            TempSystemProxyGuard.SpawnDetachedRestoreWatchdog(cliExe, actualSeconds + 2);
            return st;
        }

        public bool RestoreLoginWindow()
        {
            return TempSystemProxyGuard.RestoreIfBackedUp();
        }

        public void SyncShortcutFlag(bool hijacked)
        {
            ProxyConfig cfg = GetConfigSnapshot();
            if (cfg.guard.hijack_shortcuts != hijacked)
            {
                cfg.guard.hijack_shortcuts = hijacked;
                SaveConfig(cfg);
            }
        }

        private static ProxyConfig CloneConfig(ProxyConfig src)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            ProxyConfig clone = serializer.Deserialize<ProxyConfig>(serializer.Serialize(src ?? new ProxyConfig()));
            if (clone == null) clone = new ProxyConfig();
            clone.Normalize();
            return clone;
        }
    }

    internal class OpenPathRequest
    {
        public OpenPathRequest() { target = ""; }
        public string target { get; set; }
    }

    internal class DoctorRequest
    {
        public bool fix { get; set; }
    }

    internal class BridgeToggleRequest
    {
        public BridgeToggleRequest() { action = ""; }
        public string action { get; set; }
    }

    internal class BreakerRequest
    {
        public bool? broken { get; set; }
    }

    internal class LoginWindowRequest
    {
        public int seconds { get; set; }
    }

    public sealed class LocalWebUiServer : IDisposable
    {
        private const int MaxBufferedItems = 300;
        private const int MaxRequestBodyBytes = 524288;

        private readonly IWebUiController _controller;
        private readonly LocalBridgeServer _bridge;
        private readonly bool _ownsBridge;
        private readonly string _authToken;
        private readonly object _bufferLock = new object();
        private readonly List<string> _appLogs = new List<string>();
        private readonly List<BridgeConnectionEvent> _tunnels = new List<BridgeConnectionEvent>();
        private readonly object _cacheLock = new object();

        private HttpListener _listener;
        private Thread _acceptThread;
        private volatile bool _isRunning;
        private int _listenPort;
        private ConnectivityResult _lastTest;
        private DoctorReport _lastDoctor;

        public LocalWebUiServer()
            : this(null, new LocalBridgeServer(), true)
        {
        }

        public LocalWebUiServer(LocalBridgeServer bridge)
            : this(null, bridge ?? new LocalBridgeServer(), bridge == null)
        {
        }

        public LocalWebUiServer(IWebUiController controller, LocalBridgeServer bridge)
            : this(controller, bridge, false)
        {
        }

        private LocalWebUiServer(IWebUiController controller, LocalBridgeServer bridge, bool ownsBridge)
        {
            if (bridge == null) throw new ArgumentNullException("bridge");

            _bridge = bridge;
            _ownsBridge = ownsBridge;
            _controller = controller ?? new DefaultWebUiController(bridge);
            _authToken = GenerateRandomHexToken(32);

            List<string> initialLogs = AppLogger.GetRecentLines(MaxBufferedItems);
            lock (_bufferLock)
            {
                for (int i = 0; i < initialLogs.Count; i++)
                {
                    _appLogs.Add(AppLogger.RedactSensitive(initialLogs[i]));
                }
            }

            _bridge.OnConnectionEvent += HandleBridgeEvent;
            AppLogger.OnLogLine += HandleLogLine;
        }

        public int ListenPort
        {
            get { return _listenPort; }
        }

        public string AuthToken
        {
            get { return _authToken; }
        }

        public string BaseUrl
        {
            get { return string.Format("http://127.0.0.1:{0}", _listenPort); }
        }

        public string UrlWithToken
        {
            get { return string.Format("http://127.0.0.1:{0}/?token={1}", _listenPort, _authToken); }
        }

        public bool IsRunning
        {
            get { return _isRunning; }
        }

        public void Start()
        {
            Start(0);
        }

        public void Start(int port)
        {
            if (_isRunning)
            {
                return;
            }

            if (port < 0 || port > 65535)
            {
                throw new ArgumentOutOfRangeException("port", "Port must be between 0 and 65535.");
            }

            Exception lastEx = null;
            int maxAttempts = port > 0 ? 1 : 5;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                int candidatePort = port > 0 ? port : ReserveFreeLoopbackPort();
                HttpListener candidate = new HttpListener();
                string prefix = string.Format("http://127.0.0.1:{0}/", candidatePort);
                candidate.Prefixes.Add(prefix);
                try
                {
                    candidate.Start();
                    _listener = candidate;
                    _listenPort = candidatePort;
                    _isRunning = true;

                    _acceptThread = new Thread(AcceptLoop);
                    _acceptThread.IsBackground = true;
                    _acceptThread.Name = "WebUiHttpAccept";
                    _acceptThread.Start();

                    AppLogger.Info("WebUI", string.Format("本地 Web UI 服务已启动: {0}", BaseUrl));
                    return;
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                    try { candidate.Close(); } catch (Exception) { }
                }
            }

            throw new InvalidOperationException("无法启动本地 Web UI HttpListener 服务。", lastEx);
        }

        public void Stop()
        {
            _isRunning = false;

            if (_listener != null)
            {
                try { _listener.Stop(); } catch (Exception) { }
                try { _listener.Close(); } catch (Exception) { }
                _listener = null;
            }

            if (_acceptThread != null && _acceptThread != Thread.CurrentThread)
            {
                try { _acceptThread.Join(800); } catch (Exception) { }
                _acceptThread = null;
            }
        }

        public void Dispose()
        {
            try { _bridge.OnConnectionEvent -= HandleBridgeEvent; } catch (Exception) { }
            try { AppLogger.OnLogLine -= HandleLogLine; } catch (Exception) { }
            Stop();
            if (_ownsBridge)
            {
                try { _bridge.Dispose(); } catch (Exception) { }
            }
        }

        private void HandleBridgeEvent(BridgeConnectionEvent evt)
        {
            if (evt == null) return;
            BridgeConnectionEvent copy = new BridgeConnectionEvent();
            copy.Timestamp = evt.Timestamp ?? "";
            copy.ClientProtocol = evt.ClientProtocol ?? "";
            copy.TargetHost = evt.TargetHost ?? "";
            copy.TargetPort = evt.TargetPort;
            copy.Status = evt.Status ?? "";
            copy.LatencyMs = evt.LatencyMs;
            copy.Error = AppLogger.RedactSensitive(evt.Error ?? "");

            lock (_bufferLock)
            {
                _tunnels.Add(copy);
                if (_tunnels.Count > MaxBufferedItems)
                {
                    _tunnels.RemoveRange(0, _tunnels.Count - MaxBufferedItems);
                }
            }
        }

        private void HandleLogLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            string safe = AppLogger.RedactSensitive(line);
            lock (_bufferLock)
            {
                _appLogs.Add(safe);
                if (_appLogs.Count > MaxBufferedItems)
                {
                    _appLogs.RemoveRange(0, _appLogs.Count - MaxBufferedItems);
                }
            }
        }

        private void AcceptLoop()
        {
            while (_isRunning)
            {
                HttpListener listener = _listener;
                if (listener == null) break;

                try
                {
                    HttpListenerContext ctx = listener.GetContext();
                    ThreadPool.QueueUserWorkItem(ProcessContextWorkItem, ctx);
                }
                catch (HttpListenerException)
                {
                    if (!_isRunning) break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (_isRunning)
                    {
                        AppLogger.Warn("WebUI", "AcceptLoop 异常: " + ex.Message);
                    }
                }
            }
        }

        private void ProcessContextWorkItem(object state)
        {
            HttpListenerContext ctx = (HttpListenerContext)state;
            try
            {
                HandleContext(ctx);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("WebUI", "处理 HTTP 请求异常: " + ex.Message);
                try
                {
                    WriteJsonError(ctx.Response, 500, "Internal Server Error");
                }
                catch (Exception)
                {
                }
            }
        }

        private void HandleContext(HttpListenerContext ctx)
        {
            HttpListenerRequest req = ctx.Request;
            HttpListenerResponse resp = ctx.Response;
            ApplySecurityHeaders(resp);

            if (!IsValidLoopbackRequest(req))
            {
                WriteJsonError(resp, 403, "Forbidden: invalid host, origin, or referer");
                return;
            }

            string path = (req.Url != null ? req.Url.AbsolutePath : "/").Trim();
            if (string.IsNullOrEmpty(path)) path = "/";
            string method = (req.HttpMethod ?? "GET").ToUpperInvariant();

            if (method == "OPTIONS")
            {
                resp.StatusCode = 204;
                resp.Close();
                return;
            }

            if (method == "GET" && (path == "/" || path == "/index.html"))
            {
                byte[] htmlBytes = Encoding.UTF8.GetBytes(ConsoleAssets.GetIndexHtml());
                resp.StatusCode = 200;
                resp.ContentType = "text/html; charset=utf-8";
                resp.ContentLength64 = htmlBytes.Length;
                resp.OutputStream.Write(htmlBytes, 0, htmlBytes.Length);
                resp.Close();
                return;
            }

            if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            {
                string headerToken = req.Headers["X-CGP-Token"];
                if (!FixedTimeEquals(_authToken, headerToken))
                {
                    WriteJsonError(resp, 403, "Forbidden: invalid or missing X-CGP-Token");
                    return;
                }

                RouteApiRequest(method, path, req, resp);
                return;
            }

            WriteJsonError(resp, 404, "Not Found");
        }

        private void RouteApiRequest(string method, string path, HttpListenerRequest req, HttpListenerResponse resp)
        {
            string body = (method == "POST" || method == "PUT") ? ReadBodyLimited(req, MaxRequestBodyBytes) : "";

            if (method == "GET" && path == "/api/state")
            {
                WriteJsonOk(resp, BuildStatePayload());
                return;
            }

            if (method == "POST" && path == "/api/save")
            {
                ProxyConfig parsed = Deserialize<ProxyConfig>(body);
                if (parsed == null)
                {
                    WriteJsonError(resp, 400, "Invalid config payload");
                    return;
                }
                _controller.SaveConfig(parsed);
                WriteJsonOk(resp, BuildStatePayload());
                return;
            }

            if (method == "POST" && path == "/api/reset")
            {
                _controller.ResetConfig();
                WriteJsonOk(resp, BuildStatePayload());
                return;
            }

            if (method == "POST" && path == "/api/reload")
            {
                _controller.ReloadConfig();
                WriteJsonOk(resp, BuildStatePayload());
                return;
            }

            if (method == "POST" && path == "/api/test")
            {
                ProxyConfig cfg = _controller.GetConfigSnapshot();
                ProxySettings settings = cfg.proxy;
                if (!string.IsNullOrWhiteSpace(body))
                {
                    ProxySettings customProxy = Deserialize<ProxySettings>(body);
                    if (customProxy != null)
                    {
                        settings = customProxy;
                    }
                }

                ConnectivityResult res = ConnectivityTester.TestUpstream(settings, "chatgpt.com", 443, 8000, true);
                res.ErrorMessage = AppLogger.RedactSensitive(res.ErrorMessage);
                lock (_cacheLock)
                {
                    _lastTest = res;
                }

                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = true;
                payload["result"] = res;
                WriteJsonObject(resp, 200, payload);
                return;
            }

            if (method == "POST" && path == "/api/scan")
            {
                List<DetectedProxy> proxies = ProxyScanner.ScanLocalProxies();
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = true;
                payload["proxies"] = proxies;
                WriteJsonObject(resp, 200, payload);
                return;
            }

            if (method == "POST" && path == "/api/bridge/toggle")
            {
                BridgeToggleRequest toggleReq = Deserialize<BridgeToggleRequest>(body);
                string action = toggleReq != null ? toggleReq.action : "";
                BridgeStats stats = _controller.ToggleBridge(action);
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = true;
                payload["bridge"] = stats;
                payload["state"] = BuildStatePayload();
                WriteJsonObject(resp, 200, payload);
                return;
            }

            if (method == "POST" && path == "/api/bridge/breaker")
            {
                BreakerRequest brReq = Deserialize<BreakerRequest>(body);
                bool? broken = brReq != null ? brReq.broken : null;
                BridgeStats stats = _controller.SetCircuitBreaker(broken);
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = true;
                payload["bridge"] = stats;
                payload["state"] = BuildStatePayload();
                WriteJsonObject(resp, 200, payload);
                return;
            }

            if (method == "POST" && path == "/api/launch")
            {
                if (!string.IsNullOrWhiteSpace(body))
                {
                    ProxyConfig maybeCfg = Deserialize<ProxyConfig>(body);
                    if (maybeCfg != null && maybeCfg.proxy != null)
                    {
                        _controller.SaveConfig(maybeCfg);
                    }
                }
                LaunchResult launchRes = _controller.LaunchChatGpt();
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = launchRes.Success;
                payload["result"] = launchRes;
                payload["state"] = BuildStatePayload();
                WriteJsonObject(resp, 200, payload);
                return;
            }

            if (method == "POST" && path == "/api/login-window")
            {
                LoginWindowRequest lwReq = Deserialize<LoginWindowRequest>(body);
                int reqSeconds = lwReq != null ? lwReq.seconds : 0;
                int actualSeconds;
                string err;
                TempSysProxyStatus status = _controller.StartLoginWindow(reqSeconds, out actualSeconds, out err);
                if (status == null)
                {
                    WriteJsonError(resp, 400, string.IsNullOrEmpty(err) ? "Failed to enable temporary system proxy" : err);
                    return;
                }
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = true;
                payload["status"] = status;
                payload["remainingSeconds"] = actualSeconds;
                payload["state"] = BuildStatePayload();
                WriteJsonObject(resp, 200, payload);
                return;
            }

            if (method == "POST" && path == "/api/login-restore")
            {
                bool restored = _controller.RestoreLoginWindow();
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = true;
                payload["restored"] = restored;
                payload["state"] = BuildStatePayload();
                WriteJsonObject(resp, 200, payload);
                return;
            }

            if (method == "POST" && path == "/api/codex/fix")
            {
                CodexFixResult fixRes = CodexConfigFixer.InspectAndFix(true, null);
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = fixRes.ActionTaken != "error";
                payload["result"] = fixRes;
                payload["state"] = BuildStatePayload();
                WriteJsonObject(resp, 200, payload);
                return;
            }

            if (method == "POST" && path == "/api/shortcuts/takeover")
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                ShortcutActionResult scRes = ShortcutManager.TakeOverShortcuts(exePath);
                if (scRes.Success)
                {
                    _controller.SyncShortcutFlag(true);
                }
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = scRes.Success;
                payload["result"] = scRes;
                payload["state"] = BuildStatePayload();
                WriteJsonObject(resp, 200, payload);
                return;
            }

            if (method == "POST" && path == "/api/shortcuts/restore")
            {
                bool sysRestored = _controller.RestoreLoginWindow();
                if (!sysRestored)
                {
                    sysRestored = TempSystemProxyGuard.RestoreIfBackedUp();
                }
                ShortcutActionResult scRes = ShortcutManager.RestoreShortcuts();
                ComLauncher.ClearUserProxyEnv();
                _controller.SyncShortcutFlag(false);

                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = scRes.Success;
                payload["systemProxyRestored"] = sysRestored;
                payload["shortcuts"] = scRes;
                payload["userEnvCleared"] = true;
                payload["state"] = BuildStatePayload();
                WriteJsonObject(resp, 200, payload);
                return;
            }

            if (method == "POST" && path == "/api/doctor")
            {
                DoctorRequest docReq = Deserialize<DoctorRequest>(body);
                bool applyFix = docReq != null && docReq.fix;
                ProxyConfig cfg = _controller.GetConfigSnapshot();
                DoctorReport report = DoctorService.RunDiagnostics(cfg, applyFix);
                AppendExtraDoctorChecks(report);
                lock (_cacheLock)
                {
                    _lastDoctor = report;
                }
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = true;
                payload["report"] = report;
                payload["state"] = BuildStatePayload();
                WriteJsonObject(resp, 200, payload);
                return;
            }

            if (method == "GET" && path == "/api/logs")
            {
                List<string> logsCopy;
                List<BridgeConnectionEvent> tunnelsCopy;
                lock (_bufferLock)
                {
                    logsCopy = new List<string>(_appLogs);
                    tunnelsCopy = new List<BridgeConnectionEvent>(_tunnels);
                }

                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = true;
                payload["appLogs"] = logsCopy;
                payload["tunnels"] = tunnelsCopy;
                WriteJsonObject(resp, 200, payload);
                return;
            }

            if (method == "POST" && path == "/api/open-path")
            {
                OpenPathRequest openReq = Deserialize<OpenPathRequest>(body);
                string target = openReq != null && openReq.target != null ? openReq.target.Trim().ToLowerInvariant() : "";
                string resolvedPath;
                if (target == "logs")
                {
                    resolvedPath = AppLogger.GetLogDirectory();
                    if (!Directory.Exists(resolvedPath)) Directory.CreateDirectory(resolvedPath);
                }
                else if (target == "config" || target == "config_dir" || target == "config-dir")
                {
                    if (target == "config" && File.Exists(ConfigStore.GetConfigPath()))
                    {
                        resolvedPath = ConfigStore.GetConfigPath();
                    }
                    else
                    {
                        resolvedPath = ConfigStore.GetBaseDataDirectory();
                        if (!Directory.Exists(resolvedPath)) Directory.CreateDirectory(resolvedPath);
                    }
                }
                else if (target == "wizard")
                {
                    string baseDir = AppDomain.CurrentDomain.BaseDirectory ?? ".";
                    string startHere = Path.Combine(baseDir, "START-HERE.html");
                    string repoWeb = Path.GetFullPath(Path.Combine(baseDir, "..", "resources", "config-web", "index.html"));
                    resolvedPath = File.Exists(startHere) ? startHere : (File.Exists(repoWeb) ? repoWeb : "");
                    if (string.IsNullOrEmpty(resolvedPath))
                    {
                        WriteJsonError(resp, 404, "START-HERE.html not found");
                        return;
                    }
                }
                else
                {
                    WriteJsonError(resp, 400, "Invalid target (allowed: logs, config, config_dir, wizard)");
                    return;
                }

                using (Process proc = Process.Start(new ProcessStartInfo(resolvedPath) { UseShellExecute = true }))
                {
                }
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["ok"] = true;
                payload["opened"] = resolvedPath;
                WriteJsonObject(resp, 200, payload);
                return;
            }

            WriteJsonError(resp, 404, "Unknown API endpoint");
        }

        private Dictionary<string, object> BuildStatePayload()
        {
            ProxyConfig cfg = _controller.GetConfigSnapshot();
            BridgeStats bridgeStats = _controller.GetBridgeStats();
            ChatGptInstallInfo chatGpt = ChatGptLocator.Detect(cfg.launch.custom_exe_path);
            CodexFixResult codex = CodexConfigFixer.InspectAndFix(false, null);
            TempSysProxyStatus sysProxy = TempSystemProxyGuard.GetStatus();
            int loginRem = _controller.GetLoginWindowRemainingSeconds();

            string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string proxyLnk = string.IsNullOrEmpty(desktopDir) ? "" : Path.Combine(desktopDir, "ChatGPT (代理).lnk");
            bool hasDesktopShortcut = !string.IsNullOrEmpty(proxyLnk) && File.Exists(proxyLnk);
            bool hasShortcutBackup = File.Exists(Path.Combine(ShortcutManager.GetBackupDirectory(), "manifest.json"));

            ConnectivityResult lastTestCopy;
            DoctorReport lastDoctorCopy;
            lock (_cacheLock)
            {
                lastTestCopy = _lastTest;
                lastDoctorCopy = _lastDoctor;
            }

            Dictionary<string, object> paths = new Dictionary<string, object>();
            paths["configPath"] = ConfigStore.GetConfigPath();
            paths["dataDir"] = ConfigStore.GetBaseDataDirectory();
            paths["codexConfigPath"] = CodexConfigFixer.GetCodexConfigPath();
            paths["logDir"] = AppLogger.GetLogDirectory();

            Dictionary<string, object> shortcuts = new Dictionary<string, object>();
            shortcuts["hasDesktopShortcut"] = hasDesktopShortcut;
            shortcuts["hasBackupManifest"] = hasShortcutBackup;

            Dictionary<string, object> loginWin = new Dictionary<string, object>();
            loginWin["active"] = sysProxy.Active || loginRem > 0;
            loginWin["remainingSeconds"] = loginRem;
            loginWin["originalServer"] = sysProxy.OriginalServer;
            loginWin["expiresAtUtc"] = sysProxy.ExpiresAtUtc;

            Dictionary<string, object> bridgeObj = new Dictionary<string, object>();
            bridgeObj["IsRunning"] = bridgeStats.IsRunning;
            bridgeObj["ListenHost"] = cfg.bridge.listen_host;
            bridgeObj["ListenPort"] = bridgeStats.ListenPort;
            bridgeObj["BridgeUrl"] = bridgeStats.IsRunning
                ? string.Format("http://{0}:{1}", cfg.bridge.listen_host, bridgeStats.ListenPort)
                : "";
            bridgeObj["ActiveConnections"] = bridgeStats.ActiveConnections;
            bridgeObj["TotalConnections"] = bridgeStats.TotalConnections;
            bridgeObj["FailedConnections"] = bridgeStats.FailedConnections;
            bridgeObj["BlockedByKillSwitch"] = bridgeStats.BlockedByKillSwitch;
            bridgeObj["BytesSent"] = bridgeStats.BytesSent;
            bridgeObj["BytesReceived"] = bridgeStats.BytesReceived;
            bridgeObj["IsCircuitBroken"] = bridgeStats.IsCircuitBroken;
            bridgeObj["CircuitBreakReason"] = bridgeStats.CircuitBreakReason;

            Dictionary<string, object> state = new Dictionary<string, object>();
            state["ok"] = true;
            state["config"] = cfg;
            state["paths"] = paths;
            state["bridge"] = bridgeObj;
            state["chatGpt"] = chatGpt;
            state["codexConfig"] = codex;
            state["loginWindow"] = loginWin;
            state["shortcuts"] = shortcuts;
            state["systemDark"] = IsSystemDarkTheme();
            state["lastTest"] = lastTestCopy;
            state["lastDoctor"] = lastDoctorCopy;
            return state;
        }

        private static void AppendExtraDoctorChecks(DoctorReport report)
        {
            if (report == null || report.Checks == null) return;

            DoctorCheckItem envItem = new DoctorCheckItem();
            envItem.Id = "runtime_and_env";
            envItem.Name = "Windows / .NET 运行时及用户代理环境变量";
            int releaseVal = 0;
            try
            {
                using (RegistryKey ndp = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", false))
                {
                    if (ndp != null)
                    {
                        object r = ndp.GetValue("Release");
                        if (r != null) releaseVal = Convert.ToInt32(r);
                    }
                }
            }
            catch (Exception)
            {
            }
            string httpEnv = Environment.GetEnvironmentVariable("HTTP_PROXY", EnvironmentVariableTarget.User) ?? "";
            string nodeEnv = Environment.GetEnvironmentVariable("NODE_USE_ENV_PROXY", EnvironmentVariableTarget.User) ?? "";
            envItem.Status = releaseVal >= 528040 ? "ok" : "warn";
            envItem.Detail = string.Format("OS={0} | .NET Release={1} | HTTP_PROXY={2} | NODE_USE_ENV_PROXY={3}",
                Environment.OSVersion.VersionString,
                releaseVal,
                string.IsNullOrEmpty(httpEnv) ? "<unset>" : httpEnv,
                string.IsNullOrEmpty(nodeEnv) ? "<unset>" : nodeEnv);
            report.Checks.Add(envItem);

            DoctorCheckItem scItem = new DoctorCheckItem();
            scItem.Id = "shortcut_status";
            scItem.Name = "桌面快捷方式接管与备份状态";
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string proxyLnk = string.IsNullOrEmpty(desktop) ? "" : Path.Combine(desktop, "ChatGPT (代理).lnk");
            bool hasLnk = !string.IsNullOrEmpty(proxyLnk) && File.Exists(proxyLnk);
            bool hasBak = File.Exists(Path.Combine(ShortcutManager.GetBackupDirectory(), "manifest.json"));
            scItem.Status = hasLnk ? "ok" : "info";
            scItem.Detail = string.Format("Desktop 'ChatGPT (代理).lnk'={0} | Backup Manifest={1}", hasLnk, hasBak);
            if (!hasLnk)
            {
                scItem.Suggestion = "可在「启动与快捷方式」页点击接管桌面快捷方式。";
            }
            report.Checks.Add(scItem);
        }

        private bool IsValidLoopbackRequest(HttpListenerRequest req)
        {
            if (req == null || req.RemoteEndPoint == null || req.RemoteEndPoint.Address == null)
            {
                return false;
            }
            if (!IPAddress.IsLoopback(req.RemoteEndPoint.Address))
            {
                return false;
            }

            string hostHeader = (req.UserHostName ?? "").Trim();
            string expectedIp = string.Format("127.0.0.1:{0}", _listenPort);
            string expectedLocal = string.Format("localhost:{0}", _listenPort);
            if (!string.Equals(hostHeader, expectedIp, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(hostHeader, expectedLocal, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(hostHeader, "127.0.0.1", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(hostHeader, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string origin = req.Headers["Origin"];
            if (!string.IsNullOrEmpty(origin) && !string.Equals(origin, "null", StringComparison.OrdinalIgnoreCase))
            {
                if (!IsAllowedSameOriginUri(origin))
                {
                    return false;
                }
            }

            string referer = req.Headers["Referer"];
            if (!string.IsNullOrEmpty(referer))
            {
                if (!IsAllowedSameOriginUri(referer))
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsAllowedSameOriginUri(string uriText)
        {
            Uri uri;
            if (!Uri.TryCreate(uriText, UriKind.Absolute, out uri))
            {
                return false;
            }
            if (!string.Equals(uri.Scheme, "http", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (uri.Port != _listenPort)
            {
                return false;
            }
            return string.Equals(uri.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase);
        }

        private static void ApplySecurityHeaders(HttpListenerResponse resp)
        {
            resp.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
            resp.Headers["Pragma"] = "no-cache";
            resp.Headers["X-Content-Type-Options"] = "nosniff";
            resp.Headers["X-Frame-Options"] = "DENY";
            resp.Headers["Referrer-Policy"] = "no-referrer";
        }

        private static bool IsSystemDarkTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val != null)
                        {
                            return Convert.ToInt32(val) == 0;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            return true;
        }

        private static int ReserveFreeLoopbackPort()
        {
            TcpListener probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            try
            {
                return ((IPEndPoint)probe.LocalEndpoint).Port;
            }
            finally
            {
                probe.Stop();
            }
        }

        private static string GenerateRandomHexToken(int byteCount)
        {
            byte[] bytes = new byte[byteCount];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(bytes);
            }
            StringBuilder sb = new StringBuilder(byteCount * 2);
            for (int i = 0; i < bytes.Length; i++)
            {
                sb.Append(bytes[i].ToString("x2"));
            }
            return sb.ToString();
        }

        private static bool FixedTimeEquals(string expected, string actual)
        {
            if (string.IsNullOrEmpty(expected) || string.IsNullOrEmpty(actual))
            {
                return false;
            }
            byte[] a = Encoding.UTF8.GetBytes(expected);
            byte[] b = Encoding.UTF8.GetBytes(actual);
            int diff = a.Length ^ b.Length;
            int minLen = Math.Min(a.Length, b.Length);
            for (int i = 0; i < minLen; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }

        private static string ReadBodyLimited(HttpListenerRequest req, int maxBytes)
        {
            if (req == null || !req.HasEntityBody || req.InputStream == null)
            {
                return "";
            }
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] buf = new byte[8192];
                int total = 0;
                while (total < maxBytes)
                {
                    int toRead = Math.Min(buf.Length, maxBytes - total);
                    int n = req.InputStream.Read(buf, 0, toRead);
                    if (n <= 0) break;
                    ms.Write(buf, 0, n);
                    total += n;
                }
                Encoding enc = req.ContentEncoding != null ? req.ContentEncoding : Encoding.UTF8;
                return enc.GetString(ms.ToArray());
            }
        }

        private static T Deserialize<T>(string json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                return serializer.Deserialize<T>(json);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void WriteJsonOk(HttpListenerResponse resp, object payload)
        {
            WriteJsonObject(resp, 200, payload);
        }

        private static void WriteJsonError(HttpListenerResponse resp, int statusCode, string message)
        {
            Dictionary<string, object> err = new Dictionary<string, object>();
            err["ok"] = false;
            err["error"] = AppLogger.RedactSensitive(message ?? "Error");
            WriteJsonObject(resp, statusCode, err);
        }

        private static void WriteJsonObject(HttpListenerResponse resp, int statusCode, object obj)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 8 * 1024 * 1024;
            string json = serializer.Serialize(obj);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            resp.StatusCode = statusCode;
            resp.ContentType = "application/json; charset=utf-8";
            resp.ContentLength64 = bytes.Length;
            resp.OutputStream.Write(bytes, 0, bytes.Length);
            resp.Close();
        }

        private static void WritePlainError(HttpListenerResponse resp, int statusCode, string message)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(message ?? "Error");
            resp.StatusCode = statusCode;
            resp.ContentType = "text/plain; charset=utf-8";
            resp.ContentLength64 = bytes.Length;
            resp.OutputStream.Write(bytes, 0, bytes.Length);
            resp.Close();
        }
    }
}
