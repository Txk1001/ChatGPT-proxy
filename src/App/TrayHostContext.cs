using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using ChatGptProxy.Core;

namespace ChatGptProxy.App
{
    internal sealed class TrayHostContext : ApplicationContext, IWebUiController
    {
        private enum TrayIconState
        {
            Active = 0,
            Stopped = 1,
            Broken = 2
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private readonly object _stateLock = new object();
        private ProxyConfig _config;
        private readonly LocalBridgeServer _bridge;
        private readonly LocalWebUiServer _webUi;
        private readonly Control _syncControl;

        private readonly System.Windows.Forms.Timer _tickTimer;
        private int _loginRemainingSeconds;
        private bool _lastBrokenNotified;
        private bool _disposed;

        private Icon _iconActive;
        private Icon _iconStopped;
        private Icon _iconBroken;
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _miOpenConsole;
        private ToolStripMenuItem _miLaunch;
        private ToolStripMenuItem _miLoginWindow;
        private ToolStripMenuItem _miBridgeToggle;
        private ToolStripMenuItem _miKillSwitch;
        private ToolStripMenuItem _miOpenLogs;
        private ToolStripMenuItem _miExit;

        public TrayHostContext(bool autoLaunch, bool startMinimized, bool forceOpenUi, bool headlessUi, bool jsonOut)
        {
            _config = ConfigStore.Load();
            _bridge = new LocalBridgeServer(_config);
            if (_config.bridge.enabled)
            {
                try
                {
                    _bridge.Start(_config.bridge.listen_host, _config.bridge.listen_port);
                }
                catch (Exception ex)
                {
                    AppLogger.Error("Tray", "启动本地透明代理桥失败: " + ex.Message);
                }
            }

            _webUi = new LocalWebUiServer(this, _bridge);
            _webUi.Start(0);

            _syncControl = new Control();
            IntPtr h = _syncControl.Handle;
            if (h == IntPtr.Zero)
            {
                throw new InvalidOperationException("Failed to initialize UI sync handle.");
            }

            InitializeTray();

            _tickTimer = new System.Windows.Forms.Timer();
            _tickTimer.Interval = 1000;
            _tickTimer.Tick += HandleTickTimer;
            _tickTimer.Start();

            RefreshTrayUiState();

            if (headlessUi)
            {
                if (jsonOut)
                {
                    EmitHeadlessReadyJson();
                }
                return;
            }

            if (autoLaunch)
            {
                BeginOnUiThread(delegate
                {
                    LaunchResult res = LaunchChatGpt();
                    if (res.Success)
                    {
                        ShowBalloon(IsZh(), "ChatGPT-proxy", res.Message, ToolTipIcon.Info);
                    }
                    else
                    {
                        ShowBalloon(IsZh(), "ChatGPT-proxy", res.Message, ToolTipIcon.Warning);
                        OpenConsoleWindow();
                    }
                });
            }
            else if (forceOpenUi || !startMinimized)
            {
                BeginOnUiThread(delegate
                {
                    OpenConsoleWindow();
                });
            }
        }

        private void EmitHeadlessReadyJson()
        {
            BridgeStats st = _bridge.GetStats();
            var info = new System.Collections.Generic.Dictionary<string, object>();
            info["ok"] = true;
            info["port"] = _webUi.ListenPort;
            info["baseUrl"] = _webUi.BaseUrl;
            info["bridgePort"] = st.IsRunning ? st.ListenPort : 0;
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Console.WriteLine(serializer.Serialize(info));
            Console.Out.Flush();
        }

        private void InitializeTray()
        {
            _iconActive = CreateStatusIcon(TrayIconState.Active, 32);
            _iconStopped = CreateStatusIcon(TrayIconState.Stopped, 32);
            _iconBroken = CreateStatusIcon(TrayIconState.Broken, 32);

            _trayMenu = new ContextMenuStrip();

            _miOpenConsole = new ToolStripMenuItem();
            _miOpenConsole.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            _miOpenConsole.Click += delegate { OpenConsoleWindow(); };

            _miLaunch = new ToolStripMenuItem();
            _miLaunch.Click += delegate
            {
                LaunchResult res = LaunchChatGpt();
                ShowBalloon(IsZh(), "ChatGPT-proxy", res.Message, res.Success ? ToolTipIcon.Info : ToolTipIcon.Error);
            };

            _miLoginWindow = new ToolStripMenuItem();
            _miLoginWindow.Click += delegate
            {
                if (GetLoginWindowRemainingSeconds() > 0)
                {
                    RestoreLoginWindow();
                    ShowBalloon(IsZh(), "ChatGPT-proxy", IsZh() ? "已恢复原始系统代理设置。" : "Original system proxy restored.", ToolTipIcon.Info);
                }
                else
                {
                    int actual;
                    string err;
                    TempSysProxyStatus st = StartLoginWindow(0, out actual, out err);
                    if (st != null)
                    {
                        string msg = IsZh()
                            ? string.Format("已开启 {0} 秒登录临时系统代理。", actual)
                            : string.Format("Enabled {0}s temporary login system proxy.", actual);
                        ShowBalloon(IsZh(), "ChatGPT-proxy", msg, ToolTipIcon.Info);
                    }
                    else
                    {
                        ShowBalloon(IsZh(), "ChatGPT-proxy", err, ToolTipIcon.Warning);
                    }
                }
            };

            _miBridgeToggle = new ToolStripMenuItem();
            _miBridgeToggle.Click += delegate { ToggleBridge(""); };

            _miKillSwitch = new ToolStripMenuItem();
            _miKillSwitch.Click += delegate
            {
                ProxyConfig cfg = GetConfigSnapshot();
                cfg.guard.kill_switch = !cfg.guard.kill_switch;
                SaveConfig(cfg);
            };

            _miOpenLogs = new ToolStripMenuItem();
            _miOpenLogs.Click += delegate
            {
                try
                {
                    string dir = AppLogger.GetLogDirectory();
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    using (Process p = Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true })) { }
                }
                catch (Exception)
                {
                }
            };

            _miExit = new ToolStripMenuItem();
            _miExit.Click += delegate { ExitApplicationCleanly(); };

            _trayMenu.Items.AddRange(new ToolStripItem[]
            {
                _miOpenConsole,
                new ToolStripSeparator(),
                _miLaunch,
                _miLoginWindow,
                _miBridgeToggle,
                _miKillSwitch,
                new ToolStripSeparator(),
                _miOpenLogs,
                _miExit
            });

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _iconActive;
            _trayIcon.Text = "ChatGPT-proxy";
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { OpenConsoleWindow(); };
        }

        public void OpenConsoleFromWakeup()
        {
            BeginOnUiThread(delegate { OpenConsoleWindow(); });
        }

        public void TriggerLaunchFromWakeup()
        {
            BeginOnUiThread(delegate
            {
                LaunchResult res = LaunchChatGpt();
                ShowBalloon(IsZh(), "ChatGPT-proxy", res.Message, res.Success ? ToolTipIcon.Info : ToolTipIcon.Warning);
                if (!res.Success)
                {
                    OpenConsoleWindow();
                }
            });
        }

        public void OpenConsoleWindow()
        {
            AppWindowLauncher.OpenConsoleWindow(_webUi.UrlWithToken);
        }

        public ProxyConfig GetConfigSnapshot()
        {
            lock (_stateLock)
            {
                return CloneConfig(_config);
            }
        }

        public ProxyConfig SaveConfig(ProxyConfig newConfig)
        {
            ProxyConfig effective = newConfig == null ? ConfigStore.CreateDefault() : CloneConfig(newConfig);
            effective.Normalize();
            ConfigStore.Save(effective);

            bool shouldBeRunning;
            lock (_stateLock)
            {
                _config = CloneConfig(effective);
                shouldBeRunning = _config.bridge.enabled;
            }

            _bridge.UpdateConfig(effective);
            if (shouldBeRunning && !_bridge.IsRunning)
            {
                try { _bridge.Start(effective.bridge.listen_host, effective.bridge.listen_port); }
                catch (Exception ex) { AppLogger.Warn("Bridge", "配置保存后启动桥接失败: " + ex.Message); }
            }
            else if (!shouldBeRunning && _bridge.IsRunning)
            {
                _bridge.Stop();
            }

            BeginOnUiThread(RefreshTrayUiState);
            return GetConfigSnapshot();
        }

        public ProxyConfig ResetConfig()
        {
            return SaveConfig(ConfigStore.CreateDefault());
        }

        public ProxyConfig ReloadConfig()
        {
            ProxyConfig loaded = ConfigStore.Load();
            lock (_stateLock)
            {
                _config = CloneConfig(loaded);
            }
            _bridge.UpdateConfig(loaded);
            BeginOnUiThread(RefreshTrayUiState);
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
            BeginOnUiThread(RefreshTrayUiState);
            return _bridge.GetStats();
        }

        public BridgeStats SetCircuitBreaker(bool? broken)
        {
            BridgeStats st = _bridge.GetStats();
            bool target = broken.HasValue ? broken.Value : !st.IsCircuitBroken;
            if (target)
            {
                _bridge.SetCircuitBroken(true, IsZh() ? "手动触发 Kill Switch 熔断保护。" : "Manual Kill Switch circuit breaker tripped.");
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
            BeginOnUiThread(RefreshTrayUiState);
            return _bridge.GetStats();
        }

        public LaunchResult LaunchChatGpt()
        {
            ProxyConfig cfg = GetConfigSnapshot();
            if (cfg.guard.auto_fix_codex_toml)
            {
                CodexConfigFixer.InspectAndFix(true, null);
            }

            int effectivePort = cfg.proxy.port;
            if (cfg.bridge.enabled)
            {
                if (!_bridge.IsRunning)
                {
                    _bridge.UpdateConfig(cfg);
                    _bridge.Start(cfg.bridge.listen_host, cfg.bridge.listen_port);
                }
                effectivePort = _bridge.ListenPort;
            }

            LaunchResult res = ComLauncher.Launch(cfg, effectivePort, true);
            BeginOnUiThread(RefreshTrayUiState);
            return res;
        }

        public int GetLoginWindowRemainingSeconds()
        {
            lock (_stateLock)
            {
                return _loginRemainingSeconds;
            }
        }

        public TempSysProxyStatus StartLoginWindow(int requestedSeconds, out int actualSeconds, out string error)
        {
            error = "";
            ProxyConfig cfg = GetConfigSnapshot();
            actualSeconds = requestedSeconds >= 5 && requestedSeconds <= 3600
                ? requestedSeconds
                : cfg.launch.temp_sys_proxy_seconds;
            if (actualSeconds < 5) actualSeconds = 20;

            if (!cfg.proxy.enabled && cfg.guard.kill_switch)
            {
                error = IsZh()
                    ? "上游代理已禁用且 Kill Switch 开启，无法启用登录临时系统代理。"
                    : "Upstream proxy is disabled while Kill Switch is active.";
                return null;
            }

            if (cfg.bridge.enabled && !_bridge.IsRunning)
            {
                _bridge.UpdateConfig(cfg);
                _bridge.Start(cfg.bridge.listen_host, cfg.bridge.listen_port);
            }

            string targetAddr = _bridge.IsRunning
                ? ("127.0.0.1:" + _bridge.ListenPort)
                : (cfg.proxy.host + ":" + cfg.proxy.port);

            TempSysProxyStatus st = TempSystemProxyGuard.EnableTempProxy(targetAddr, actualSeconds);
            string cliExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory ?? ".", "ChatGPTProxyCli.exe");
            TempSystemProxyGuard.SpawnDetachedRestoreWatchdog(cliExe, actualSeconds + 2);

            lock (_stateLock)
            {
                _loginRemainingSeconds = actualSeconds;
            }
            BeginOnUiThread(RefreshTrayUiState);
            return st;
        }

        public bool RestoreLoginWindow()
        {
            lock (_stateLock)
            {
                _loginRemainingSeconds = 0;
            }
            bool restored = TempSystemProxyGuard.RestoreIfBackedUp();
            BeginOnUiThread(RefreshTrayUiState);
            return restored;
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

        public void ExitApplicationCleanly()
        {
            if (_disposed) return;
            CleanupResources();
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CleanupResources();
            }
            base.Dispose(disposing);
        }

        private void CleanupResources()
        {
            if (_disposed) return;
            _disposed = true;

            if (_tickTimer != null)
            {
                try { _tickTimer.Stop(); } catch (Exception) { }
                try { _tickTimer.Dispose(); } catch (Exception) { }
            }

            try { TempSystemProxyGuard.RestoreIfBackedUp(); } catch (Exception) { }
            try { _webUi.Dispose(); } catch (Exception) { }
            try { _bridge.Dispose(); } catch (Exception) { }

            if (_trayIcon != null)
            {
                try { _trayIcon.Visible = false; } catch (Exception) { }
                try { _trayIcon.Dispose(); } catch (Exception) { }
            }
            if (_trayMenu != null)
            {
                try { _trayMenu.Dispose(); } catch (Exception) { }
            }
            if (_iconActive != null) _iconActive.Dispose();
            if (_iconStopped != null) _iconStopped.Dispose();
            if (_iconBroken != null) _iconBroken.Dispose();
            if (_syncControl != null) _syncControl.Dispose();
        }

        private void HandleTickTimer(object sender, EventArgs e)
        {
            bool shouldRestore = false;
            lock (_stateLock)
            {
                if (_loginRemainingSeconds > 0)
                {
                    _loginRemainingSeconds--;
                    if (_loginRemainingSeconds <= 0)
                    {
                        shouldRestore = true;
                    }
                }
            }

            if (shouldRestore)
            {
                try
                {
                    TempSystemProxyGuard.RestoreIfBackedUp();
                }
                catch (Exception)
                {
                }
            }

            RefreshTrayUiState();
        }

        private void RefreshTrayUiState()
        {
            if (_disposed || _trayIcon == null) return;

            bool zh = IsZh();
            ProxyConfig cfg = GetConfigSnapshot();
            BridgeStats st = _bridge.GetStats();
            int loginRem = GetLoginWindowRemainingSeconds();

            _miOpenConsole.Text = zh ? "打开侧边栏控制台" : "Open Console";
            _miLaunch.Text = zh ? "启动代理并运行 ChatGPT" : "Start Proxy & Launch ChatGPT";
            _miLoginWindow.Text = loginRem > 0
                ? (zh ? string.Format("恢复临时登录系统代理 ({0}s)", loginRem) : string.Format("Restore Login SysProxy ({0}s)", loginRem))
                : (zh ? string.Format("{0} 秒登录临时系统代理", cfg.launch.temp_sys_proxy_seconds) : string.Format("{0}s Login Temp SysProxy", cfg.launch.temp_sys_proxy_seconds));
            _miBridgeToggle.Text = st.IsRunning
                ? (zh ? string.Format("停止本地代理桥 (:{0})", st.ListenPort) : string.Format("Stop Local Bridge (:{0})", st.ListenPort))
                : (zh ? "启动本地代理桥" : "Start Local Bridge");
            _miKillSwitch.Text = zh ? "Kill Switch 防直连熔断" : "Kill Switch Protection";
            _miKillSwitch.Checked = cfg.guard.kill_switch;
            _miOpenLogs.Text = zh ? "打开日志目录" : "Open Logs Folder";
            _miExit.Text = zh ? "停止桥接并退出" : "Stop Bridge & Exit";

            _trayIcon.Icon = st.IsCircuitBroken ? _iconBroken : (st.IsRunning ? _iconActive : _iconStopped);
            string tip = st.IsCircuitBroken
                ? "ChatGPT-proxy [KILL SWITCH]"
                : (st.IsRunning ? string.Format("ChatGPT-proxy :{0}", st.ListenPort) : "ChatGPT-proxy (Stopped)");
            _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;

            if (st.IsCircuitBroken && !_lastBrokenNotified)
            {
                _lastBrokenNotified = true;
                ShowBalloon(zh, "ChatGPT-proxy",
                    zh ? "Kill Switch 熔断已拦截直连尝试。" : "Kill Switch blocked direct fallback.",
                    ToolTipIcon.Warning);
            }
            else if (!st.IsCircuitBroken)
            {
                _lastBrokenNotified = false;
            }
        }

        private bool IsZh()
        {
            ProxyConfig cfg = GetConfigSnapshot();
            string lang = (cfg.language ?? "auto").Trim().ToLowerInvariant();
            if (lang == "zh-cn") return true;
            if (lang == "en") return false;
            try
            {
                return CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return true;
            }
        }

        private void ShowBalloon(bool zhIgnored, string title, string text, ToolTipIcon icon)
        {
            if (_disposed || _trayIcon == null || string.IsNullOrEmpty(text)) return;
            try
            {
                _trayIcon.ShowBalloonTip(2500, title, text, icon);
            }
            catch (Exception)
            {
            }
        }

        private void BeginOnUiThread(MethodInvoker action)
        {
            if (_disposed || _syncControl == null || _syncControl.IsDisposed || !_syncControl.IsHandleCreated)
            {
                return;
            }
            try
            {
                _syncControl.BeginInvoke(action);
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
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

        private static Icon CreateStatusIcon(TrayIconState state, int size)
        {
            int px = Math.Max(16, size);
            using (Bitmap bmp = new Bitmap(px, px))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    Color c1;
                    Color c2;
                    if (state == TrayIconState.Broken)
                    {
                        c1 = Color.FromArgb(220, 38, 38);
                        c2 = Color.FromArgb(185, 28, 28);
                    }
                    else if (state == TrayIconState.Stopped)
                    {
                        c1 = Color.FromArgb(100, 116, 139);
                        c2 = Color.FromArgb(71, 85, 105);
                    }
                    else
                    {
                        c1 = Color.FromArgb(90, 162, 255);
                        c2 = Color.FromArgb(61, 220, 151);
                    }

                    Rectangle rect = new Rectangle(1, 1, px - 2, px - 2);
                    using (GraphicsPath path = CreateRoundedRect(rect, Math.Max(3, px / 4)))
                    using (LinearGradientBrush brush = new LinearGradientBrush(rect, c1, c2, 45f))
                    {
                        g.FillPath(brush, path);
                    }

                    float s = px / 32f;
                    using (Pen pen = new Pen(Color.White, Math.Max(1.8f, 2.5f * s)))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        pen.LineJoin = LineJoin.Round;

                        if (state == TrayIconState.Broken)
                        {
                            g.DrawLine(pen, 9f * s, 9f * s, 23f * s, 23f * s);
                            g.DrawLine(pen, 23f * s, 9f * s, 9f * s, 23f * s);
                        }
                        else
                        {
                            PointF[] pts = new PointF[]
                            {
                                new PointF(8f * s, 21f * s),
                                new PointF(14f * s, 11f * s),
                                new PointF(24f * s, 11f * s)
                            };
                            g.DrawLines(pen, pts);
                            g.DrawLine(pen, 20f * s, 7.5f * s, 24.5f * s, 11f * s);
                            g.DrawLine(pen, 20f * s, 14.5f * s, 24.5f * s, 11f * s);
                            using (SolidBrush dotBrush = new SolidBrush(Color.White))
                            {
                                float r = 2.6f * s;
                                g.FillEllipse(dotBrush, 8f * s - r, 21f * s - r, r * 2f, r * 2f);
                                g.FillEllipse(dotBrush, 22f * s - r, 21f * s - r, r * 2f, r * 2f);
                            }
                            g.DrawLine(pen, 11f * s, 21f * s, 19f * s, 21f * s);
                        }
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            Rectangle arc = new Rectangle(bounds.Location, new Size(d, d));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
