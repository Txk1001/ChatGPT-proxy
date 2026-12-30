using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using ChatGptProxy.App;
using ChatGptProxy.Core;

namespace ChatGptProxy.Tests
{
    internal static class Program
    {
        private static int _passed = 0;
        private static int _failed = 0;
        private static readonly List<string> _failures = new List<string>();
        private static string _tempRoot = "";

        private static int Main(string[] args)
        {
            Stopwatch totalSw = Stopwatch.StartNew();
            _tempRoot = Path.Combine(Path.GetTempPath(), "cgp-runtests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);

            Console.WriteLine("============================================================");
            Console.WriteLine("  ChatGPT-proxy Core C# Unit & Integration Tests (Round 1)");
            Console.WriteLine("============================================================");

            string origProxyHome = Environment.GetEnvironmentVariable("CHATGPT_PROXY_HOME");
            string origCodexHome = Environment.GetEnvironmentVariable("CODEX_HOME");

            try
            {
                AppLogger.SetConsoleEcho(false);

                RunSuite("Test Suite 1: Config & Logger", new Action[]
                {
                    TestConfigDefaultsAndNormalization,
                    TestConfigStoreIsolationAndRoundTrip,
                    TestAppLoggerRedactionAndPersistence
                });

                RunSuite("Test Suite 2: Real Network Mock & LocalBridgeServer E2E", new Action[]
                {
                    TestBridgeHttpConnectViaSocks5AuthAndRejectWrongPass,
                    TestBridgeSocks5ViaSocks5NoAuthAndDomainTarget,
                    TestBridgeSocks5ViaHttpConnectAuthAndRejectWrongPass,
                    TestBridgeHttpForwardAbsoluteUriViaHttpAndSocks5,
                    TestBridgeProtocolGuardsAndSelfLoopRejection,
                    TestBridgeKillSwitchCircuitBreakerAndRecovery,
                    TestBridgeRapidStopStartConcurrencyActiveConnections
                });

                RunSuite("Test Suite 3: ConnectivityTester, Launcher, CodexFixer, Guards & Doctor", new Action[]
                {
                    TestConnectivityTesterClosedSilentAndOversizeHeaders,
                    TestConnectivityTesterSuccessAndAuthFailureWithMocks,
                    TestComLauncherBuildChromiumArgs,
                    TestChatGptLocatorRealDetectionAndModes,
                    TestCodexConfigFixerCasesAndNoBom,
                    TestTempSystemProxyGuardAndShortcutManagerSafeBoundaries,
                    TestDoctorServiceInIsolatedSandbox
                });

                RunSuite("Test Suite 4: LocalWebUiServer & ConsoleAssets", new Action[]
                {
                    TestConsoleAssetsHtmlSecurityAndSidebarStructure,
                    TestLocalWebUiServerSecurityHeadersAndAuthDefense,
                    TestLocalWebUiServerApiCrudHotReloadAndActions
                });
            }
            finally
            {
                RestoreEnvVar("CHATGPT_PROXY_HOME", origProxyHome);
                RestoreEnvVar("CODEX_HOME", origCodexHome);
                AppLogger.SetConsoleEcho(true);

                try
                {
                    if (Directory.Exists(_tempRoot))
                    {
                        Directory.Delete(_tempRoot, true);
                    }
                }
                catch (Exception)
                {
                }
            }

            totalSw.Stop();
            Console.WriteLine("");
            Console.WriteLine("============================================================");
            Console.WriteLine(string.Format("  Summary: Passed={0}, Failed={1}, Elapsed={2} ms",
                _passed, _failed, totalSw.ElapsedMilliseconds));
            Console.WriteLine("============================================================");

            if (_failed > 0)
            {
                Console.WriteLine("Failed test cases:");
                for (int i = 0; i < _failures.Count; i++)
                {
                    Console.WriteLine("  - " + _failures[i]);
                }
                return 1;
            }
            return 0;
        }

        private static void RunSuite(string suiteName, Action[] tests)
        {
            Console.WriteLine("");
            Console.WriteLine("[SUITE] " + suiteName);
            for (int i = 0; i < tests.Length; i++)
            {
                Action test = tests[i];
                string testName = test.Method.Name;
                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    test();
                    sw.Stop();
                    _passed++;
                    Console.WriteLine(string.Format("  [PASS] {0} ({1} ms)", testName, sw.ElapsedMilliseconds));
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    _failed++;
                    string msg = string.Format("{0}: {1}", testName, ex.Message);
                    _failures.Add(msg);
                    Console.WriteLine(string.Format("  [FAIL] {0} ({1} ms) -> {2}", testName, sw.ElapsedMilliseconds, ex.ToString()));
                }
            }
        }

        // ===================================================================
        // Assertion Helpers
        // ===================================================================

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException("AssertTrue failed: " + message);
            }
        }

        private static void AssertFalse(bool condition, string message)
        {
            if (condition)
            {
                throw new InvalidOperationException("AssertFalse failed: " + message);
            }
        }

        private static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (!object.Equals(expected, actual))
            {
                throw new InvalidOperationException(string.Format(
                    "AssertEqual failed ({0}): expected <{1}>, actual <{2}>",
                    message,
                    expected == null ? "null" : expected.ToString(),
                    actual == null ? "null" : actual.ToString()));
            }
        }

        private static void AssertContains(string haystack, string needle, string message)
        {
            if (haystack == null || needle == null || haystack.IndexOf(needle, StringComparison.Ordinal) < 0)
            {
                throw new InvalidOperationException(string.Format(
                    "AssertContains failed ({0}): expected substring <{1}> in <{2}>",
                    message, needle ?? "null", haystack ?? "null"));
            }
        }

        private static void AssertNotContains(string haystack, string needle, string message)
        {
            if (haystack != null && needle != null && haystack.IndexOf(needle, StringComparison.Ordinal) >= 0)
            {
                throw new InvalidOperationException(string.Format(
                    "AssertNotContains failed ({0}): unexpected substring <{1}> found in <{2}>",
                    message, needle, haystack));
            }
        }

        private static void AssertBytesEqual(byte[] expected, byte[] actual, string message)
        {
            if (expected == null || actual == null)
            {
                throw new InvalidOperationException("AssertBytesEqual failed (null array): " + message);
            }
            if (expected.Length != actual.Length)
            {
                throw new InvalidOperationException(string.Format(
                    "AssertBytesEqual length mismatch ({0}): expected {1}, actual {2}",
                    message, expected.Length, actual.Length));
            }
            for (int i = 0; i < expected.Length; i++)
            {
                if (expected[i] != actual[i])
                {
                    throw new InvalidOperationException(string.Format(
                        "AssertBytesEqual byte mismatch at offset {0} ({1}): expected 0x{2:X2}, actual 0x{3:X2}",
                        i, message, expected[i], actual[i]));
                }
            }
        }

        private static string CreateSubDir(string name)
        {
            string dir = Path.Combine(_tempRoot, name + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void RestoreEnvVar(string name, string originalValue)
        {
            Environment.SetEnvironmentVariable(name, originalValue);
        }

        private static bool HasUtf8Bom(byte[] bytes)
        {
            return bytes != null && bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        }

        private static int GetUnusedTcpPort()
        {
            TcpListener temp = new TcpListener(IPAddress.Loopback, 0);
            temp.Start();
            int port = ((IPEndPoint)temp.LocalEndpoint).Port;
            temp.Stop();
            return port;
        }

        // ===================================================================
        // Test Suite 1: Config & Logger
        // ===================================================================

        private static void TestConfigDefaultsAndNormalization()
        {
            ProxyConfig def = ConfigStore.CreateDefault();
            AssertEqual(1, def.version, "default version");
            AssertEqual("auto", def.language, "default language");
            AssertEqual("system", def.theme, "default theme");
            AssertTrue(def.proxy.enabled, "default proxy.enabled");
            AssertEqual("http", def.proxy.type, "default proxy.type");
            AssertEqual("127.0.0.1", def.proxy.host, "default proxy.host");
            AssertEqual(7897, def.proxy.port, "default proxy.port");
            AssertEqual("", def.proxy.username, "default proxy.username");
            AssertEqual("", def.proxy.password, "default proxy.password");
            AssertTrue(def.bridge.enabled, "default bridge.enabled");
            AssertEqual("127.0.0.1", def.bridge.listen_host, "default bridge.listen_host");
            AssertEqual(0, def.bridge.listen_port, "default bridge.listen_port");
            AssertEqual("auto", def.launch.target_mode, "default launch.target_mode");
            AssertTrue(def.launch.disable_quic, "default launch.disable_quic");
            AssertTrue(def.launch.inject_env, "default launch.inject_env");
            AssertEqual(20, def.launch.temp_sys_proxy_seconds, "default temp_sys_proxy_seconds");
            AssertTrue(def.launch.bypass_list.Contains("localhost"), "default bypass localhost");
            AssertTrue(def.launch.bypass_list.Contains("127.0.0.1"), "default bypass 127.0.0.1");
            AssertFalse(def.guard.kill_switch, "default guard.kill_switch");
            AssertTrue(def.guard.auto_fix_codex_toml, "default guard.auto_fix_codex_toml");
            AssertFalse(def.guard.hijack_shortcuts, "default guard.hijack_shortcuts");

            ProxyConfig edge = new ProxyConfig();
            edge.version = -3;
            edge.language = "  ZH-CN ";
            edge.theme = "InvalidTheme";
            edge.proxy = new ProxySettings();
            edge.proxy.type = "  SOCKS5H ";
            edge.proxy.host = "   ";
            edge.proxy.port = 70000;
            edge.proxy.username = null;
            edge.proxy.password = null;
            edge.bridge.listen_host = "";
            edge.bridge.listen_port = -10;
            edge.launch.target_mode = "MSIX";
            edge.launch.custom_exe_path = null;
            edge.launch.bypass_list = new List<string>(new string[] { " localhost ", "", "10.*", "localhost", "  " });
            edge.launch.temp_sys_proxy_seconds = 99999;
            edge.guard = null;
            edge.Normalize();

            AssertEqual(1, edge.version, "normalized version");
            AssertEqual("zh-cn", edge.language, "normalized language");
            AssertEqual("system", edge.theme, "fallback theme");
            AssertEqual("socks5", edge.proxy.type, "socks5h -> socks5");
            AssertEqual("127.0.0.1", edge.proxy.host, "blank proxy host fallback");
            AssertEqual(7897, edge.proxy.port, "out-of-range port fallback");
            AssertEqual("", edge.proxy.username, "null username -> empty");
            AssertEqual("", edge.proxy.password, "null password -> empty");
            AssertEqual("127.0.0.1", edge.bridge.listen_host, "blank bridge host fallback");
            AssertEqual(0, edge.bridge.listen_port, "negative bridge port -> 0");
            AssertEqual("msix", edge.launch.target_mode, "MSIX -> msix");
            AssertEqual("", edge.launch.custom_exe_path, "null custom_exe_path -> empty");
            AssertEqual(2, edge.launch.bypass_list.Count, "dedup & trim bypass_list");
            AssertEqual(3600, edge.launch.temp_sys_proxy_seconds, "clamped temp_sys_proxy_seconds");
            AssertTrue(edge.guard != null, "null guard recreated");

            edge.proxy.type = "https";
            edge.proxy.port = 0;
            edge.launch.temp_sys_proxy_seconds = 0;
            edge.Normalize();
            AssertEqual("http", edge.proxy.type, "https -> http");
            AssertEqual(7897, edge.proxy.port, "port 0 -> 7897");
            AssertEqual(20, edge.launch.temp_sys_proxy_seconds, "0s -> 20s");

            edge.proxy.type = "socks";
            edge.proxy.port = 65535;
            edge.Normalize();
            AssertEqual("socks5", edge.proxy.type, "socks -> socks5");
            AssertEqual(65535, edge.proxy.port, "port 65535 preserved");

            edge.proxy.type = "ftp";
            edge.proxy.host = " 10.0.0.2 ";
            edge.Normalize();
            AssertEqual("http", edge.proxy.type, "unknown protocol -> http");
            AssertEqual("10.0.0.2", edge.proxy.host, "proxy host trimmed");
        }

        private static void TestConfigStoreIsolationAndRoundTrip()
        {
            string home = CreateSubDir("cfg-home");
            string prevHome = Environment.GetEnvironmentVariable("CHATGPT_PROXY_HOME");
            try
            {
                Environment.SetEnvironmentVariable("CHATGPT_PROXY_HOME", home);
                AssertEqual(Path.GetFullPath(home), ConfigStore.GetBaseDataDirectory(), "CHATGPT_PROXY_HOME base dir");
                AssertEqual(Path.Combine(Path.GetFullPath(home), "config.json"), ConfigStore.GetConfigPath(), "config path");

                ProxyConfig initial = ConfigStore.Load();
                AssertEqual(7897, initial.proxy.port, "missing file loads defaults");

                ProxyConfig toSave = new ProxyConfig();
                toSave.language = "en";
                toSave.theme = "dark";
                toSave.proxy.type = "socks5h";
                toSave.proxy.host = "127.0.0.1";
                toSave.proxy.port = 10808;
                toSave.proxy.username = "alice";
                toSave.proxy.password = "sec\"ret\\pass";
                toSave.bridge.listen_port = 17890;
                toSave.guard.kill_switch = true;
                toSave.guard.hijack_shortcuts = true;
                ConfigStore.Save(toSave);

                string cfgPath = ConfigStore.GetConfigPath();
                AssertTrue(File.Exists(cfgPath), "config.json written");
                AssertFalse(File.Exists(cfgPath + ".tmp"), "temp file cleaned up");
                byte[] rawBytes = File.ReadAllBytes(cfgPath);
                AssertFalse(HasUtf8Bom(rawBytes), "config.json must be UTF-8 without BOM");

                ProxyConfig reloaded = ConfigStore.Load();
                AssertEqual("en", reloaded.language, "reloaded language");
                AssertEqual("dark", reloaded.theme, "reloaded theme");
                AssertEqual("socks5", reloaded.proxy.type, "reloaded normalized type");
                AssertEqual(10808, reloaded.proxy.port, "reloaded port");
                AssertEqual("alice", reloaded.proxy.username, "reloaded username");
                AssertEqual("sec\"ret\\pass", reloaded.proxy.password, "reloaded password with quotes");
                AssertEqual(17890, reloaded.bridge.listen_port, "reloaded bridge port");
                AssertTrue(reloaded.guard.kill_switch, "reloaded kill_switch");
                AssertTrue(reloaded.guard.hijack_shortcuts, "reloaded hijack_shortcuts");

                // Ensure ConfigStore.Save did NOT leak plaintext password into logs
                string logText = File.ReadAllText(AppLogger.GetCurrentLogPath(), Encoding.UTF8);
                AssertNotContains(logText, "sec\"ret\\pass", "password must not appear in log");

                // Corrupted JSON fallback
                File.WriteAllText(cfgPath, "{ invalid json !!!", new UTF8Encoding(false));
                ProxyConfig fallback = ConfigStore.Load();
                AssertEqual(7897, fallback.proxy.port, "corrupted JSON falls back to default");
            }
            finally
            {
                RestoreEnvVar("CHATGPT_PROXY_HOME", prevHome);
            }
        }

        private static void TestAppLoggerRedactionAndPersistence()
        {
            // Normal English phrases containing "Basic" must NOT be falsely redacted
            AssertEqual("Use Basic settings for proxy", AppLogger.RedactSensitive("Use Basic settings for proxy"), "Basic settings untouched");
            AssertEqual("Basic configuration guide", AppLogger.RedactSensitive("Basic configuration guide"), "Basic configuration untouched");

            // Proxy-Authorization & Authorization headers
            AssertEqual(
                "Proxy-Authorization: Basic ***",
                AppLogger.RedactSensitive("Proxy-Authorization: Basic dXNlcjpwYXNz"),
                "Proxy-Authorization Basic");
            AssertEqual(
                "Authorization: Bearer ***",
                AppLogger.RedactSensitive("Authorization: Bearer eyJhbGciOiJIUzI1NiJ9.abc.def"),
                "Authorization Bearer");
            AssertEqual(
                "Header Bearer *** done",
                AppLogger.RedactSensitive("Header Bearer tokenValue12345 done"),
                "Standalone Bearer token");
            AssertEqual(
                "Token Basic *** ok",
                AppLogger.RedactSensitive("Token Basic dXNlcjpwYXNz ok"),
                "Standalone Basic base64");
            AssertEqual(
                "Token Basic *** ok",
                AppLogger.RedactSensitive("Token Basic YWJj= ok"),
                "Standalone Basic base64 with padding");

            // URL credentials
            AssertEqual(
                "upstream=http://***:***@127.0.0.1:7897/path",
                AppLogger.RedactSensitive("upstream=http://myuser:mySecretPass99@127.0.0.1:7897/path"),
                "URL user:pass redaction");
            AssertEqual(
                "socks5://***:***@127.0.0.1:10808",
                AppLogger.RedactSensitive("socks5://user1:p123@127.0.0.1:10808"),
                "SOCKS5 URL user:pass redaction");
            AssertEqual(
                "http://***:***@127.0.0.1:7897/path",
                AppLogger.RedactSensitive("http://user:myP@ss@123@127.0.0.1:7897/path"),
                "URL password containing unencoded @ redaction");
            AssertEqual(
                "http://***:***@[::1]:7897/api",
                AppLogger.RedactSensitive("http://user:p@ss@[::1]:7897/api"),
                "IPv6 URL password containing @ redaction");
            AssertEqual(
                "https://example.com:8443/@profile",
                AppLogger.RedactSensitive("https://example.com:8443/@profile"),
                "URL with port and path @ must not be altered");
            AssertEqual(
                "a=http://***:***@h1 b=socks5://***:***@h2",
                AppLogger.RedactSensitive("a=http://u1:p@1@h1 b=socks5://u2:p@2@h2"),
                "Multiple URLs on same line redaction");

            // JSON secret with escaped quotes \"
            string jsonWithEscapedQuotes = "{\"username\":\"alice\",\"password\":\"ab\\\"cd\\\\ef\",\"token\":\"tok\\\"123\"}";
            string redactedJson = AppLogger.RedactSensitive(jsonWithEscapedQuotes);
            AssertEqual("{\"username\":\"alice\",\"password\":\"***\",\"token\":\"***\"}", redactedJson, "JSON escaped quotes redaction");

            // KV and CLI flags and OpenAI key
            AssertEqual("password=***, host=127.0.0.1", AppLogger.RedactSensitive("password=superSecret99, host=127.0.0.1"), "KV password redaction");
            AssertEqual("--pass *** --host 127.0.0.1", AppLogger.RedactSensitive("--pass secretPass1 --host 127.0.0.1"), "CLI --pass redaction");
            AssertEqual("key=sk-***", AppLogger.RedactSensitive("key=sk-proj1234567890abcdef"), "OpenAI key redaction");

            // Log file persistence & event callback in isolated home
            string home = CreateSubDir("log-home");
            string prevHome = Environment.GetEnvironmentVariable("CHATGPT_PROXY_HOME");
            string observedLine = "";
            Action<string> handler = delegate(string line)
            {
                if (line != null && line.IndexOf("UNITTEST_MARK", StringComparison.Ordinal) >= 0)
                {
                    observedLine = line;
                }
            };

            try
            {
                Environment.SetEnvironmentVariable("CHATGPT_PROXY_HOME", home);
                AppLogger.SetConsoleEcho(false);
                AppLogger.OnLogLine += handler;

                AppLogger.Info("UnitTest", "UNITTEST_MARK http://u99:secret99@127.0.0.1:7897 Basic settings {\"password\":\"p\\\"q\"}");
                string logPath = AppLogger.GetCurrentLogPath();
                AssertTrue(logPath.StartsWith(Path.GetFullPath(home), StringComparison.OrdinalIgnoreCase), "log path inside CHATGPT_PROXY_HOME");
                AssertTrue(File.Exists(logPath), "log file created");

                string fileContent = File.ReadAllText(logPath, Encoding.UTF8);
                AssertContains(fileContent, "UNITTEST_MARK", "log file contains marker");
                AssertContains(fileContent, "http://***:***@127.0.0.1:7897", "log file redacted URL creds");
                AssertContains(fileContent, "Basic settings", "log file preserved Basic settings");
                AssertContains(fileContent, "\"password\":\"***\"", "log file redacted JSON escaped password");
                AssertNotContains(fileContent, "secret99", "log file leaked URL secret");
                AssertNotContains(fileContent, "p\\\"q", "log file leaked JSON password");

                AssertContains(observedLine, "UNITTEST_MARK", "OnLogLine fired");
                AssertNotContains(observedLine, "secret99", "OnLogLine redacted");

                List<string> recent = AppLogger.GetRecentLines(5);
                AssertTrue(recent.Count >= 1, "GetRecentLines returned entries");
                AssertContains(recent[recent.Count - 1], "UNITTEST_MARK", "last recent line matches");
            }
            finally
            {
                AppLogger.OnLogLine -= handler;
                RestoreEnvVar("CHATGPT_PROXY_HOME", prevHome);
            }
        }

        // ===================================================================
        // Test Suite 2: Real Network Mock & LocalBridgeServer E2E
        // ===================================================================

        private static void TestBridgeHttpConnectViaSocks5AuthAndRejectWrongPass()
        {
            using (MockTargetServer target = new MockTargetServer())
            using (MockSocks5UpstreamProxy socksUpstream = new MockSocks5UpstreamProxy(true, "alice", "s3cr3t!Pass"))
            using (LocalBridgeServer bridge = new LocalBridgeServer())
            {
                target.Start();
                socksUpstream.Start();

                ProxySettings upstream = new ProxySettings();
                upstream.enabled = true;
                upstream.type = "socks5";
                upstream.host = "127.0.0.1";
                upstream.port = socksUpstream.Port;
                upstream.username = "alice";
                upstream.password = "s3cr3t!Pass";

                bridge.UpdateUpstream(upstream, false);
                bridge.Start("127.0.0.1", 0);
                AssertTrue(bridge.ListenPort > 0, "bridge assigned free port");

                // 1. Successful HTTP CONNECT -> SOCKS5 (RFC 1929 auth) -> Mock Target
                byte[] payload = BuildDeterministicPayload(70000);
                byte[] echoed = SendViaHttpConnectTunnel("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port, payload);
                AssertBytesEqual(payload, echoed, "HTTP CONNECT -> SOCKS5 auth bidirectional payload");
                AssertTrue(socksUpstream.AuthSuccessCount >= 1, "SOCKS5 RFC 1929 auth succeeded");
                AssertTrue(target.AcceptedCount >= 1, "target reached");

                BridgeStats stats = bridge.GetStats();
                AssertTrue(stats.TotalConnections >= 1, "TotalConnections >= 1");
                AssertTrue(stats.BytesSent >= payload.Length, "BytesSent tracked");
                AssertTrue(stats.BytesReceived >= payload.Length, "BytesReceived tracked");

                // 2. Wrong password must be rejected
                upstream.password = "wrongPassword";
                bridge.UpdateUpstream(upstream, false);

                string resp = SendRawHttpConnectExpectError("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port);
                AssertContains(resp, "HTTP/1.1 502", "wrong SOCKS5 password triggers 502");
                AssertTrue(socksUpstream.AuthFailCount >= 1, "SOCKS5 mock rejected wrong credentials");
            }
        }

        private static void TestBridgeSocks5ViaSocks5NoAuthAndDomainTarget()
        {
            using (MockTargetServer target = new MockTargetServer())
            using (MockSocks5UpstreamProxy socksUpstream = new MockSocks5UpstreamProxy(false, "", ""))
            using (LocalBridgeServer bridge = new LocalBridgeServer())
            {
                target.Start();
                socksUpstream.Start();

                ProxySettings upstream = new ProxySettings();
                upstream.enabled = true;
                upstream.type = "socks5";
                upstream.host = "127.0.0.1";
                upstream.port = socksUpstream.Port;

                bridge.UpdateUpstream(upstream, false);
                bridge.Start("127.0.0.1", 0);

                // IPv4 ATYP=0x01
                byte[] payload1 = BuildDeterministicPayload(8192);
                byte[] echoed1 = SendViaSocks5Tunnel("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port, false, payload1);
                AssertBytesEqual(payload1, echoed1, "SOCKS5 IPv4 -> SOCKS5 no-auth");

                // Domain ATYP=0x03 ("localhost")
                byte[] payload2 = BuildDeterministicPayload(4096);
                byte[] echoed2 = SendViaSocks5Tunnel("127.0.0.1", bridge.ListenPort, "localhost", target.Port, true, payload2);
                AssertBytesEqual(payload2, echoed2, "SOCKS5 Domain -> SOCKS5 no-auth");
            }
        }

        private static void TestBridgeSocks5ViaHttpConnectAuthAndRejectWrongPass()
        {
            using (MockTargetServer target = new MockTargetServer())
            using (MockHttpUpstreamProxy httpUpstream = new MockHttpUpstreamProxy("bob", "p@ss:123"))
            using (LocalBridgeServer bridge = new LocalBridgeServer())
            {
                target.Start();
                httpUpstream.Start();

                ProxySettings upstream = new ProxySettings();
                upstream.enabled = true;
                upstream.type = "http";
                upstream.host = "127.0.0.1";
                upstream.port = httpUpstream.Port;
                upstream.username = "bob";
                upstream.password = "p@ss:123";

                bridge.UpdateUpstream(upstream, false);
                bridge.Start("127.0.0.1", 0);

                byte[] payload = BuildDeterministicPayload(72000);
                byte[] echoed = SendViaSocks5Tunnel("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port, false, payload);
                AssertBytesEqual(payload, echoed, "SOCKS5 -> HTTP CONNECT Basic Auth payload");
                AssertTrue(httpUpstream.AuthSuccessCount >= 1, "HTTP upstream Basic Auth accepted");

                // Wrong password must fail
                upstream.password = "bad-pass";
                bridge.UpdateUpstream(upstream, false);
                byte rep = SendSocks5ConnectExpectReplyCode("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port);
                AssertEqual((byte)0x05, rep, "wrong HTTP Basic Auth returns SOCKS5 failure 0x05");
                AssertTrue(httpUpstream.AuthFailCount >= 1, "HTTP upstream rejected wrong credentials with 407");
            }
        }

        private static void TestBridgeHttpForwardAbsoluteUriViaHttpAndSocks5()
        {
            using (MockTargetServer target = new MockTargetServer())
            using (MockHttpUpstreamProxy httpUpstream = new MockHttpUpstreamProxy("uhttp", "phttp"))
            using (MockSocks5UpstreamProxy socksUpstream = new MockSocks5UpstreamProxy(true, "us5", "ps5"))
            using (LocalBridgeServer bridge = new LocalBridgeServer())
            {
                target.Start();
                httpUpstream.Start();
                socksUpstream.Start();

                // Case A: HTTP forward via authenticated HTTP upstream
                ProxySettings upHttp = new ProxySettings();
                upHttp.enabled = true;
                upHttp.type = "http";
                upHttp.host = "127.0.0.1";
                upHttp.port = httpUpstream.Port;
                upHttp.username = "uhttp";
                upHttp.password = "phttp";

                bridge.UpdateUpstream(upHttp, false);
                bridge.Start("127.0.0.1", 0);

                string reqA = string.Format(
                    "GET http://127.0.0.1:{0}/echo?via=http HTTP/1.1\r\nHost: 127.0.0.1:{0}\r\nProxy-Authorization: Basic ZmFrZQ==\r\nX-Custom: abc\r\nProxy-Connection: keep-alive\r\n\r\n",
                    target.Port);
                string respA = SendRawHttpRequest("127.0.0.1", bridge.ListenPort, reqA);
                AssertContains(respA, "HTTP/1.1 200 OK", "HTTP forward via HTTP upstream status 200");
                AssertContains(respA, "TARGET_HTTP_OK:/echo?via=http", "HTTP forward reached mock target");
                AssertContains(respA, "X-Custom: abc", "custom header forwarded");
                AssertTrue(httpUpstream.ForwardCount >= 1, "HTTP upstream handled absolute URI forward");
                AssertTrue(httpUpstream.AuthSuccessCount >= 1, "HTTP upstream replaced client Proxy-Authorization with upstream creds");

                // Case B: HTTP forward via authenticated SOCKS5 upstream
                ProxySettings upSocks = new ProxySettings();
                upSocks.enabled = true;
                upSocks.type = "socks5";
                upSocks.host = "127.0.0.1";
                upSocks.port = socksUpstream.Port;
                upSocks.username = "us5";
                upSocks.password = "ps5";

                bridge.UpdateUpstream(upSocks, false);
                string reqB = string.Format(
                    "GET http://127.0.0.1:{0}/echo?via=socks5 HTTP/1.1\r\nHost: 127.0.0.1:{0}\r\n\r\n",
                    target.Port);
                string respB = SendRawHttpRequest("127.0.0.1", bridge.ListenPort, reqB);
                AssertContains(respB, "HTTP/1.1 200 OK", "HTTP forward via SOCKS5 upstream status 200");
                AssertContains(respB, "TARGET_HTTP_OK:/echo?via=socks5", "HTTP forward via SOCKS5 reached target");
            }
        }

        private static void TestBridgeProtocolGuardsAndSelfLoopRejection()
        {
            using (MockTargetServer target = new MockTargetServer())
            using (LocalBridgeServer bridge = new LocalBridgeServer())
            {
                target.Start();
                ProxySettings direct = new ProxySettings();
                direct.enabled = false;
                bridge.UpdateUpstream(direct, false);
                bridge.Start("127.0.0.1", 0);

                // 1. Half-packet EOF before \r\n\r\n -> 400 Bad Request
                using (TcpClient c1 = new TcpClient("127.0.0.1", bridge.ListenPort))
                {
                    c1.ReceiveTimeout = 5000;
                    NetworkStream s1 = c1.GetStream();
                    byte[] partial = Encoding.ASCII.GetBytes("CONNECT 127.0.0.1:443 HTTP/1.1\r\nHost: partial");
                    s1.Write(partial, 0, partial.Length);
                    s1.Flush();
                    c1.Client.Shutdown(SocketShutdown.Send);
                    string r1 = ReadAllAscii(s1);
                    AssertContains(r1, "HTTP/1.1 400", "partial EOF must return 400");
                }

                // 2. Oversized headers (> 64KB) -> 431 Request Header Fields Too Large
                using (TcpClient c2 = new TcpClient("127.0.0.1", bridge.ListenPort))
                {
                    c2.ReceiveTimeout = 5000;
                    NetworkStream s2 = c2.GetStream();
                    string big = "GET http://127.0.0.1:80/ HTTP/1.1\r\nX-Big: " + new string('A', 66000) + "\r\n\r\n";
                    byte[] bigBytes = Encoding.ASCII.GetBytes(big);
                    try
                    {
                        s2.Write(bigBytes, 0, bigBytes.Length);
                        s2.Flush();
                    }
                    catch (Exception)
                    {
                    }
                    string r2 = ReadHttpHeadersFromStream(s2);
                    AssertContains(r2, "HTTP/1.1 431", "oversized >64KB headers must return 431");
                }

                // 3. SOCKS5 port 0 rejected with 0x01
                byte zeroPortRep = SendSocks5ConnectExpectReplyCode("127.0.0.1", bridge.ListenPort, "127.0.0.1", 0);
                AssertEqual((byte)0x01, zeroPortRep, "SOCKS5 port 0 must be rejected with 0x01");

                // 4. Relative URI on HTTP proxy -> 400 Bad Request
                string relResp = SendRawHttpRequest(
                    "127.0.0.1",
                    bridge.ListenPort,
                    "GET /relative-path HTTP/1.1\r\nHost: example.com\r\n\r\n");
                AssertContains(relResp, "HTTP/1.1 400", "non-absolute HTTP URI must return 400");

                // 5. Invalid CONNECT port -> 400 Bad Request
                string badPortResp = SendRawHttpRequest(
                    "127.0.0.1",
                    bridge.ListenPort,
                    "CONNECT 127.0.0.1:99999 HTTP/1.1\r\nHost: 127.0.0.1:99999\r\n\r\n");
                AssertContains(badPortResp, "HTTP/1.1 400", "invalid CONNECT port >65535 must return 400");

                // 6. SOCKS5 unsupported auth method -> 0x05 0xFF
                using (TcpClient cs = new TcpClient("127.0.0.1", bridge.ListenPort))
                {
                    cs.ReceiveTimeout = 5000;
                    NetworkStream ss = cs.GetStream();
                    ss.Write(new byte[] { 0x05, 0x01, 0x02 }, 0, 3);
                    ss.Flush();
                    byte[] sel = ReadExactBytes(ss, 2);
                    AssertEqual((byte)0x05, sel[0], "SOCKS5 ver on reject");
                    AssertEqual((byte)0xFF, sel[1], "SOCKS5 rejects non-noauth greeting with 0xFF");
                }

                // 7. Self-loop upstream pointing to bridge's own listen port rejected
                ProxySettings selfLoop = new ProxySettings();
                selfLoop.enabled = true;
                selfLoop.type = "http";
                selfLoop.host = "127.0.0.1";
                selfLoop.port = bridge.ListenPort;
                bridge.UpdateUpstream(selfLoop, false);

                string loopHttpResp = SendRawHttpConnectExpectError("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port);
                AssertContains(loopHttpResp, "HTTP/1.1 502", "self-loop HTTP CONNECT rejected with 502");

                string loopForwardResp = SendRawHttpRequest(
                    "127.0.0.1",
                    bridge.ListenPort,
                    string.Format("GET http://127.0.0.1:{0}/echo HTTP/1.1\r\nHost: 127.0.0.1:{0}\r\n\r\n", target.Port));
                AssertContains(loopForwardResp, "HTTP/1.1 502", "self-loop HTTP FORWARD rejected with 502");

                selfLoop.host = "localhost";
                bridge.UpdateUpstream(selfLoop, false);
                byte loopSocksRep = SendSocks5ConnectExpectReplyCode("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port);
                AssertEqual((byte)0x01, loopSocksRep, "self-loop SOCKS5 rejected with 0x01");

                AssertEqual(0, target.AcceptedCount, "target must receive zero connections during guard tests");
            }
        }

        private static void TestBridgeKillSwitchCircuitBreakerAndRecovery()
        {
            using (MockTargetServer target = new MockTargetServer())
            using (MockSocks5UpstreamProxy socksUpstream = new MockSocks5UpstreamProxy(false, "", ""))
            using (LocalBridgeServer bridge = new LocalBridgeServer())
            {
                target.Start();
                socksUpstream.Start();

                List<BridgeConnectionEvent> events = new List<BridgeConnectionEvent>();
                object evtLock = new object();
                bridge.OnConnectionEvent += delegate(BridgeConnectionEvent evt)
                {
                    lock (evtLock)
                    {
                        events.Add(evt);
                    }
                };

                ProxySettings upstream = new ProxySettings();
                upstream.enabled = true;
                upstream.type = "socks5";
                upstream.host = "127.0.0.1";
                upstream.port = socksUpstream.Port;

                bridge.UpdateUpstream(upstream, true);
                bridge.Start("127.0.0.1", 0);

                // Trip Kill Switch manually
                bridge.SetCircuitBroken(true, "unit-test-trip");
                BridgeStats statsBefore = bridge.GetStats();
                AssertTrue(statsBefore.IsRunning, "bridge stays listening during Kill Switch");
                AssertTrue(statsBefore.IsCircuitBroken, "IsCircuitBroken is true");

                string http503 = SendRawHttpConnectExpectError("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port);
                AssertContains(http503, "HTTP/1.1 503", "Kill Switch returns 503 for HTTP CONNECT");

                string fwd503 = SendRawHttpRequest(
                    "127.0.0.1",
                    bridge.ListenPort,
                    string.Format("GET http://127.0.0.1:{0}/echo HTTP/1.1\r\nHost: 127.0.0.1:{0}\r\n\r\n", target.Port));
                AssertContains(fwd503, "HTTP/1.1 503", "Kill Switch returns 503 for HTTP FORWARD");

                byte socksRep = SendSocks5ConnectExpectReplyCode("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port);
                AssertEqual((byte)0x01, socksRep, "Kill Switch returns 0x01 for SOCKS5");

                BridgeStats statsBlocked = bridge.GetStats();
                AssertEqual(3L, statsBlocked.BlockedByKillSwitch, "BlockedByKillSwitch incremented by 3");
                AssertEqual(0, target.AcceptedCount, "no direct leak to target when circuit broken");

                // Auto-trip when upstream disabled + kill_switch = true
                bridge.SetCircuitBroken(false, "");
                upstream.enabled = false;
                bridge.UpdateUpstream(upstream, true);
                AssertTrue(bridge.GetStats().IsCircuitBroken, "disabled upstream + kill_switch auto-trips circuit breaker");
                string auto503 = SendRawHttpConnectExpectError("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port);
                AssertContains(auto503, "HTTP/1.1 503", "auto-tripped Kill Switch blocks direct fallback");
                AssertEqual(4L, bridge.GetStats().BlockedByKillSwitch, "BlockedByKillSwitch == 4");

                // Unreachable upstream + kill_switch = true blocks fallback
                int closedPort = GetUnusedTcpPort();
                upstream.enabled = true;
                upstream.port = closedPort;
                bridge.UpdateUpstream(upstream, true);
                string unreach503 = SendRawHttpConnectExpectError("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port);
                AssertContains(unreach503, "HTTP/1.1 503", "unreachable upstream with Kill Switch returns 503");
                AssertEqual(5L, bridge.GetStats().BlockedByKillSwitch, "BlockedByKillSwitch == 5");
                AssertEqual(0, target.AcceptedCount, "still zero leaks to target");

                // Reset via SetKillSwitch(false) and restore real upstream -> connectivity resumes
                upstream.port = socksUpstream.Port;
                bridge.UpdateUpstream(upstream, true);
                bridge.SetCircuitBroken(true, "reset-via-setkillswitch");
                AssertTrue(bridge.GetStats().IsCircuitBroken, "manual trip active before SetKillSwitch(false)");
                bridge.SetKillSwitch(false);
                AssertFalse(bridge.GetStats().IsCircuitBroken, "circuit breaker cleared by SetKillSwitch(false)");

                byte[] payload = Encoding.UTF8.GetBytes("RECOVERED_AFTER_KILL_SWITCH");
                byte[] echoed = SendViaHttpConnectTunnel("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port, payload);
                AssertBytesEqual(payload, echoed, "HTTP CONNECT recovered after Kill Switch reset");
                byte[] echoedS5 = SendViaSocks5Tunnel("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port, false, payload);
                AssertBytesEqual(payload, echoedS5, "SOCKS5 recovered after Kill Switch reset");

                lock (evtLock)
                {
                    bool sawKillSwitchEvt = false;
                    for (int i = 0; i < events.Count; i++)
                    {
                        if (events[i].Status == "KILL_SWITCH_BLOCKED")
                        {
                            sawKillSwitchEvt = true;
                            break;
                        }
                    }
                    AssertTrue(sawKillSwitchEvt, "OnConnectionEvent emitted KILL_SWITCH_BLOCKED");
                }
            }
        }

        private static void TestBridgeRapidStopStartConcurrencyActiveConnections()
        {
            using (MockTargetServer target = new MockTargetServer())
            using (LocalBridgeServer bridge = new LocalBridgeServer())
            {
                target.Start();
                ProxySettings direct = new ProxySettings();
                direct.enabled = false;
                bridge.UpdateUpstream(direct, false);

                int[] stopFlag = new int[1];
                int[] currentPort = new int[1];
                bridge.Start("127.0.0.1", 0);
                Volatile.Write(ref currentPort[0], bridge.ListenPort);

                List<Thread> workers = new List<Thread>();
                for (int w = 0; w < 6; w++)
                {
                    Thread t = new Thread(delegate()
                    {
                        while (Volatile.Read(ref stopFlag[0]) == 0)
                        {
                            int p = Volatile.Read(ref currentPort[0]);
                            if (p <= 0)
                            {
                                Thread.Sleep(5);
                                continue;
                            }
                            try
                            {
                                using (TcpClient c = new TcpClient())
                                {
                                    IAsyncResult ar = c.BeginConnect("127.0.0.1", p, null, null);
                                    if (ar.AsyncWaitHandle.WaitOne(150))
                                    {
                                        c.EndConnect(ar);
                                        NetworkStream s = c.GetStream();
                                        string req = string.Format("CONNECT 127.0.0.1:{0} HTTP/1.1\r\nHost: 127.0.0.1:{0}\r\n\r\n", target.Port);
                                        byte[] bytes = Encoding.ASCII.GetBytes(req);
                                        s.Write(bytes, 0, bytes.Length);
                                        s.Flush();
                                        Thread.Sleep(15);
                                    }
                                }
                            }
                            catch (Exception)
                            {
                            }
                        }
                    });
                    t.IsBackground = true;
                    t.Start();
                    workers.Add(t);
                }

                for (int cycle = 0; cycle < 10; cycle++)
                {
                    Thread.Sleep(25);
                    bridge.Stop();
                    AssertTrue(bridge.GetStats().ActiveConnections >= 0, "ActiveConnections >= 0 right after Stop");
                    bridge.Start("127.0.0.1", 0);
                    Volatile.Write(ref currentPort[0], bridge.ListenPort);
                    AssertTrue(bridge.GetStats().ActiveConnections >= 0, "ActiveConnections >= 0 right after Start");
                }

                Volatile.Write(ref stopFlag[0], 1);
                for (int i = 0; i < workers.Count; i++)
                {
                    workers[i].Join(2000);
                }

                bridge.Stop();
                Thread.Sleep(150);
                AssertTrue(bridge.GetStats().ActiveConnections >= 0, "ActiveConnections never negative after churn");

                // Clean final start & connection check
                bridge.Start("127.0.0.1", 0);
                byte[] msg = Encoding.UTF8.GetBytes("POST_CHURN_OK");
                byte[] echoed = SendViaHttpConnectTunnel("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port, msg);
                AssertBytesEqual(msg, echoed, "bridge clean after stop/start churn");

                Stopwatch waitZero = Stopwatch.StartNew();
                while (waitZero.ElapsedMilliseconds < 2000 && bridge.GetStats().ActiveConnections > 0)
                {
                    Thread.Sleep(20);
                }
                AssertEqual(0L, bridge.GetStats().ActiveConnections, "ActiveConnections returns cleanly to 0");
            }
        }

        // ===================================================================
        // Test Suite 3: ConnectivityTester, Launcher, CodexFixer, Guards & Doctor
        // ===================================================================

        private static void TestConnectivityTesterClosedSilentAndOversizeHeaders()
        {
            int closedPort = GetUnusedTcpPort();
            ProxySettings closedCfg = new ProxySettings();
            closedCfg.enabled = true;
            closedCfg.type = "http";
            closedCfg.host = "127.0.0.1";
            closedCfg.port = closedPort;

            ConnectivityResult rClosed = ConnectivityTester.TestUpstream(closedCfg, "127.0.0.1", 443, 1500, false);
            AssertFalse(rClosed.Success, "closed port must fail");
            AssertTrue(!string.IsNullOrEmpty(rClosed.ErrorMessage), "closed port has error message");

            // Silent hang server -> must return "timed out" for both HTTP and SOCKS5
            using (SilentHangServer silent = new SilentHangServer())
            {
                silent.Start();

                ProxySettings httpSilent = new ProxySettings();
                httpSilent.enabled = true;
                httpSilent.type = "http";
                httpSilent.host = "127.0.0.1";
                httpSilent.port = silent.Port;

                ConnectivityResult rHttpTimeout = ConnectivityTester.TestUpstream(httpSilent, "example.com", 443, 450, false);
                AssertFalse(rHttpTimeout.Success, "silent HTTP proxy must fail");
                AssertContains(rHttpTimeout.ErrorMessage.ToLowerInvariant(), "timed out", "silent HTTP reports timed out");

                ProxySettings s5Silent = new ProxySettings();
                s5Silent.enabled = true;
                s5Silent.type = "socks5";
                s5Silent.host = "127.0.0.1";
                s5Silent.port = silent.Port;

                ConnectivityResult rS5Timeout = ConnectivityTester.TestUpstream(s5Silent, "example.com", 443, 450, false);
                AssertFalse(rS5Timeout.Success, "silent SOCKS5 proxy must fail");
                AssertContains(rS5Timeout.ErrorMessage.ToLowerInvariant(), "timed out", "silent SOCKS5 reports timed out");
            }

            // Oversized (>16KB) HTTP CONNECT response header guard
            using (OversizeHttpResponseServer bigResp = new OversizeHttpResponseServer(18000))
            {
                bigResp.Start();
                ProxySettings bigCfg = new ProxySettings();
                bigCfg.enabled = true;
                bigCfg.type = "http";
                bigCfg.host = "127.0.0.1";
                bigCfg.port = bigResp.Port;

                ConnectivityResult rBig = ConnectivityTester.TestUpstream(bigCfg, "example.com", 443, 2000, false);
                AssertFalse(rBig.Success, "oversize >16KB CONNECT header must fail");
                AssertContains(rBig.ErrorMessage, "16384", "error mentions 16384 byte limit");
            }
        }

        private static void TestConnectivityTesterSuccessAndAuthFailureWithMocks()
        {
            using (MockTargetServer target = new MockTargetServer())
            using (MockHttpUpstreamProxy httpMock = new MockHttpUpstreamProxy("u1", "p1"))
            using (MockSocks5UpstreamProxy s5Mock = new MockSocks5UpstreamProxy(true, "u2", "p2"))
            {
                target.Start();
                httpMock.Start();
                s5Mock.Start();

                ProxySettings httpOk = new ProxySettings();
                httpOk.enabled = true;
                httpOk.type = "http";
                httpOk.host = "127.0.0.1";
                httpOk.port = httpMock.Port;
                httpOk.username = "u1";
                httpOk.password = "p1";

                ConnectivityResult rHttpOk = ConnectivityTester.TestUpstream(httpOk, "127.0.0.1", target.Port, 3000, false);
                AssertTrue(rHttpOk.Success, "HTTP CONNECT with auth succeeded: " + rHttpOk.ErrorMessage);
                AssertEqual("http", rHttpOk.ProtocolDetected, "protocol http");
                AssertTrue(rHttpOk.LatencyMs >= 1, "latency >= 1ms");

                httpOk.password = "wrong";
                ConnectivityResult rHttpFail = ConnectivityTester.TestUpstream(httpOk, "127.0.0.1", target.Port, 3000, false);
                AssertFalse(rHttpFail.Success, "HTTP CONNECT wrong auth must fail");
                AssertContains(rHttpFail.ErrorMessage, "407", "HTTP 407 detected");

                ProxySettings s5Ok = new ProxySettings();
                s5Ok.enabled = true;
                s5Ok.type = "socks5";
                s5Ok.host = "127.0.0.1";
                s5Ok.port = s5Mock.Port;
                s5Ok.username = "u2";
                s5Ok.password = "p2";

                ConnectivityResult rS5Ok = ConnectivityTester.TestUpstream(s5Ok, "127.0.0.1", target.Port, 3000, false);
                AssertTrue(rS5Ok.Success, "SOCKS5 CONNECT with RFC 1929 auth succeeded: " + rS5Ok.ErrorMessage);
                AssertEqual("socks5", rS5Ok.ProtocolDetected, "protocol socks5");

                s5Ok.password = "bad";
                ConnectivityResult rS5Fail = ConnectivityTester.TestUpstream(s5Ok, "127.0.0.1", target.Port, 3000, false);
                AssertFalse(rS5Fail.Success, "SOCKS5 wrong auth must fail");
                AssertContains(rS5Fail.ErrorMessage, "RFC 1929", "SOCKS5 RFC 1929 failure reported");

                // TLS handshake check against plain echo target must fail TLS handshake cleanly (verifies TLS path entered)
                httpOk.password = "p1";
                ConnectivityResult rTlsFail = ConnectivityTester.TestUpstream(httpOk, "127.0.0.1", target.Port, 2000, true);
                AssertFalse(rTlsFail.Success, "plain echo target cannot complete TLS handshake");
                AssertFalse(rTlsFail.TlsVerified, "TlsVerified is false");
                AssertTrue(!string.IsNullOrEmpty(rTlsFail.ErrorMessage), "TLS error populated");

                // TLS ClientHello inspection: verify client offers TLS 1.2+ (client_version >= 0x0303), never TLS 1.0-only quirks
                using (TlsClientHelloInspectorServer tlsInspector = new TlsClientHelloInspectorServer())
                {
                    tlsInspector.Start();
                    ConnectivityResult rHello = ConnectivityTester.TestUpstream(httpOk, "127.0.0.1", tlsInspector.Port, 3000, true);
                    AssertFalse(rHello.Success, "inspector closes without TLS ServerHello so test fails cleanly");
                    AssertFalse(rHello.TlsVerified, "inspector does not complete TLS handshake");
                    AssertTrue(tlsInspector.SawClientHello, "client sent TLS ClientHello record");
                    AssertTrue(tlsInspector.OfferedModernTls, "client offered TLS 1.2/1.3 (0x0303+) instead of TLS 1.0-only");
                }
            }
        }

        private static void TestComLauncherBuildChromiumArgs()
        {
            ProxyConfig cfg = ConfigStore.CreateDefault();
            cfg.bridge.enabled = true;
            cfg.launch.disable_quic = true;
            string args1 = ComLauncher.BuildChromiumArgs(cfg, 18080);
            AssertContains(args1, "--proxy-server=\"http://127.0.0.1:18080\"", "bridge HTTP proxy-server arg");
            AssertContains(args1, "--proxy-bypass-list=\"localhost;127.0.0.1;", "bypass list arg");
            AssertContains(args1, "--disable-quic", "disable-quic included");

            cfg.launch.disable_quic = false;
            string args2 = ComLauncher.BuildChromiumArgs(cfg, 18080);
            AssertNotContains(args2, "--disable-quic", "disable-quic omitted when false");

            cfg.bridge.enabled = false;
            cfg.proxy.enabled = true;
            cfg.proxy.type = "socks5";
            cfg.proxy.host = "127.0.0.1";
            cfg.proxy.port = 10808;
            cfg.launch.disable_quic = true;
            string args3 = ComLauncher.BuildChromiumArgs(cfg, 0);
            AssertContains(args3, "--proxy-server=\"socks5://127.0.0.1:10808\"", "direct socks5 upstream arg when bridge disabled");
            AssertContains(args3, "--disable-quic", "disable-quic present");

            // Disabled proxy & disabled bridge must NOT inject --proxy-server
            cfg.bridge.enabled = false;
            cfg.proxy.enabled = false;
            cfg.launch.disable_quic = true;
            string args4 = ComLauncher.BuildChromiumArgs(cfg, 0);
            AssertNotContains(args4, "--proxy-server", "no proxy-server when proxy & bridge disabled");
            AssertEqual("--disable-quic", args4, "only --disable-quic when proxy disabled");

            cfg.launch.disable_quic = false;
            string args5 = ComLauncher.BuildChromiumArgs(cfg, 0);
            AssertEqual("", args5, "empty args when proxy & bridge & disable_quic all off");
        }

        private static void TestChatGptLocatorRealDetectionAndModes()
        {
            bool isCi = string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase);
            ChatGptInstallInfo realInfo = ChatGptLocator.Detect("");
            AssertTrue(realInfo != null, "Detect returned info");
            if (!isCi)
            {
                AssertTrue(realInfo.IsInstalled, "Expected OpenAI.Codex MSIX installed on this Windows host");
                AssertEqual("msix", realInfo.InstallType, "Expected msix install type");
                AssertContains(realInfo.PackageFullName, "OpenAI.Codex_", "PackageFullName starts with OpenAI.Codex_");
                AssertContains(realInfo.AppUserModelId, "!App", "AppUserModelId contains !App");
                AssertTrue(!string.IsNullOrEmpty(realInfo.PackageFamilyName), "PackageFamilyName non-empty");
                AssertTrue(!string.IsNullOrEmpty(realInfo.InstallLocation), "InstallLocation non-empty");
            }
            else
            {
                AssertTrue(
                    realInfo.InstallType == "msix" || realInfo.InstallType == "standalone" || realInfo.InstallType == "none",
                    "Valid InstallType on CI");
            }

            // Custom standalone exe path detection
            string tempDir = CreateSubDir("locator-dummy");
            string dummyExe = Path.Combine(tempDir, "ChatGPT.exe");
            File.WriteAllBytes(dummyExe, new byte[] { 0x4D, 0x5A, 0x00, 0x00 });

            ChatGptInstallInfo customAuto = ChatGptLocator.Detect(dummyExe);
            AssertTrue(customAuto.IsInstalled, "custom exe detected in auto mode");
            AssertEqual("standalone", customAuto.InstallType, "custom exe install type standalone");
            AssertEqual(Path.GetFullPath(dummyExe), customAuto.ExecutablePath, "custom exe path matches");

            // Verify mode == "msix" is NOT hijacked by custom_exe_path
            ChatGptInstallInfo forcedMsix = ChatGptLocator.DetectWithMode(dummyExe, "msix");
            if (!isCi)
            {
                AssertTrue(forcedMsix.IsInstalled, "forced msix mode finds OpenAI.Codex");
            }
            AssertTrue(forcedMsix.InstallType != "standalone", "forced msix mode must not be hijacked by custom_exe_path");
            if (forcedMsix.IsInstalled)
            {
                AssertEqual("msix", forcedMsix.InstallType, "installed forced msix has InstallType=msix");
            }

            // Verify Win32 ProcessCommandLineInformation inspection on current process
            string selfCmd = ComLauncher.TryGetProcessCommandLine(Process.GetCurrentProcess().Id);
            AssertTrue(!string.IsNullOrWhiteSpace(selfCmd), "TryGetProcessCommandLine returns non-empty for current process");
            AssertContains(selfCmd.ToLowerInvariant(), "runtests", "current test process cmdline contains RunTests");
        }

        private static void TestCodexConfigFixerCasesAndNoBom()
        {
            string codexDir = CreateSubDir("codex-home");
            string tomlPath = Path.Combine(codexDir, "config.toml");

            // Verify CODEX_HOME support
            string prevCodexHome = Environment.GetEnvironmentVariable("CODEX_HOME");
            try
            {
                Environment.SetEnvironmentVariable("CODEX_HOME", codexDir);
                AssertEqual(Path.Combine(codexDir, "config.toml"), CodexConfigFixer.GetCodexConfigPath(), "CODEX_HOME path");
            }
            finally
            {
                RestoreEnvVar("CODEX_HOME", prevCodexHome);
            }

            // 1. Missing file, applyFix=false
            CodexFixResult rMissingRead = CodexConfigFixer.InspectAndFix(false, tomlPath);
            AssertFalse(rMissingRead.Exists, "missing file Exists=false");
            AssertFalse(rMissingRead.WasCompliant, "missing file WasCompliant=false");
            AssertFalse(rMissingRead.Fixed, "missing file read-only Fixed=false");
            AssertEqual("none", rMissingRead.ActionTaken, "missing file read-only action=none");
            AssertFalse(File.Exists(tomlPath), "missing file not created on inspect");

            // 2. Missing file, applyFix=true -> creates UTF-8 NO BOM
            CodexFixResult rCreate = CodexConfigFixer.InspectAndFix(true, tomlPath);
            AssertTrue(rCreate.Exists, "created Exists=true");
            AssertTrue(rCreate.Fixed, "created Fixed=true");
            AssertEqual("created", rCreate.ActionTaken, "created action");
            byte[] createdBytes = File.ReadAllBytes(tomlPath);
            AssertFalse(HasUtf8Bom(createdBytes), "created config.toml must have NO UTF-8 BOM");
            AssertContains(Encoding.UTF8.GetString(createdBytes), "respect_system_proxy = true", "created content");

            // 3. Existing [section] without respect_system_proxy -> insert BEFORE first [section]
            string withSection = "[mcp_servers.alpha]\r\ncommand = \"npx\"\r\n";
            File.WriteAllBytes(tomlPath, new UTF8Encoding(false).GetBytes(withSection));
            CodexFixResult rInsert = CodexConfigFixer.InspectAndFix(true, tomlPath);
            AssertTrue(rInsert.Fixed, "inserted Fixed=true");
            AssertEqual("inserted", rInsert.ActionTaken, "inserted action");
            byte[] insertedBytes = File.ReadAllBytes(tomlPath);
            AssertFalse(HasUtf8Bom(insertedBytes), "inserted config.toml must have NO UTF-8 BOM");
            string insertedText = Encoding.UTF8.GetString(insertedBytes);
            int idxProxy = insertedText.IndexOf("respect_system_proxy = true", StringComparison.Ordinal);
            int idxSection = insertedText.IndexOf("[mcp_servers.alpha]", StringComparison.Ordinal);
            AssertTrue(idxProxy >= 0 && idxSection > idxProxy, "respect_system_proxy inserted before first [section]");

            // 4. Existing respect_system_proxy = false WITH UTF-8 BOM -> updated & BOM stripped
            string bomFalse = "\r\nrespect_system_proxy = false\r\n\r\n[features]\r\nfoo = 1\r\n";
            File.WriteAllBytes(tomlPath, new UTF8Encoding(true).GetBytes(bomFalse));
            CodexFixResult rInspectFalse = CodexConfigFixer.InspectAndFix(false, tomlPath);
            AssertFalse(rInspectFalse.WasCompliant, "respect_system_proxy = false is not compliant");

            CodexFixResult rUpdate = CodexConfigFixer.InspectAndFix(true, tomlPath);
            AssertTrue(rUpdate.Fixed, "updated Fixed=true");
            AssertEqual("updated", rUpdate.ActionTaken, "updated action");
            byte[] updatedBytes = File.ReadAllBytes(tomlPath);
            AssertFalse(HasUtf8Bom(updatedBytes), "updated config.toml must strip UTF-8 BOM");
            string updatedText = Encoding.UTF8.GetString(updatedBytes);
            AssertContains(updatedText, "respect_system_proxy = true", "updated to true");
            AssertNotContains(updatedText, "respect_system_proxy = false", "old false replaced");

            // 5. Already compliant -> already_ok
            CodexFixResult rOk = CodexConfigFixer.InspectAndFix(true, tomlPath);
            AssertTrue(rOk.WasCompliant, "compliant WasCompliant=true");
            AssertFalse(rOk.Fixed, "compliant Fixed=false");
            AssertEqual("already_ok", rOk.ActionTaken, "compliant action=already_ok");

            // 6. respect_system_proxy = true ONLY inside a [section] must NOT count as top-level compliant
            string underSectionOnly = "[other_section]\r\nrespect_system_proxy = true\r\n";
            File.WriteAllBytes(tomlPath, new UTF8Encoding(false).GetBytes(underSectionOnly));
            CodexFixResult rUnderSection = CodexConfigFixer.InspectAndFix(false, tomlPath);
            AssertFalse(rUnderSection.WasCompliant, "setting under [section] is not top-level compliant");
            CodexFixResult rFixUnderSection = CodexConfigFixer.InspectAndFix(true, tomlPath);
            AssertEqual("inserted", rFixUnderSection.ActionTaken, "inserts top-level setting before [other_section]");
            string fixedSectionText = Encoding.UTF8.GetString(File.ReadAllBytes(tomlPath));
            AssertTrue(
                fixedSectionText.IndexOf("respect_system_proxy = true", StringComparison.Ordinal) <
                fixedSectionText.IndexOf("[other_section]", StringComparison.Ordinal),
                "top-level setting placed before [other_section]");
        }

        private static void TestTempSystemProxyGuardAndShortcutManagerSafeBoundaries()
        {
            // Strictly isolated to CHATGPT_PROXY_HOME; NEVER mutates host Internet Settings registry or real Desktop shortcuts!
            string home = CreateSubDir("guard-home");
            string prevHome = Environment.GetEnvironmentVariable("CHATGPT_PROXY_HOME");
            try
            {
                Environment.SetEnvironmentVariable("CHATGPT_PROXY_HOME", home);

                string expectedBackupPath = Path.Combine(Path.GetFullPath(home), "sysproxy-backup.json");
                AssertEqual(expectedBackupPath, TempSystemProxyGuard.GetBackupFilePath(), "sysproxy backup path isolated");
                AssertFalse(TempSystemProxyGuard.IsBackupPresent(), "no sysproxy backup present");

                TempSysProxyStatus status = TempSystemProxyGuard.GetStatus();
                AssertFalse(status.Active, "TempSystemProxyGuard status inactive");
                AssertEqual(expectedBackupPath, status.BackupFile, "status backup file path");
                AssertFalse(TempSystemProxyGuard.RestoreIfBackedUp(), "RestoreIfBackedUp returns false when no backup");

                bool threwArgEx = false;
                try
                {
                    TempSystemProxyGuard.EnableTempProxy("   ", 10);
                }
                catch (ArgumentException)
                {
                    threwArgEx = true;
                }
                AssertTrue(threwArgEx, "EnableTempProxy rejects empty hostPort with ArgumentException");

                string expectedShortcutDir = Path.Combine(Path.GetFullPath(home), "shortcut-backups");
                AssertEqual(expectedShortcutDir, ShortcutManager.GetBackupDirectory(), "shortcut backup dir isolated");

                ShortcutActionResult restoreEmpty = ShortcutManager.RestoreShortcuts();
                AssertTrue(restoreEmpty.Success, "RestoreShortcuts succeeds as no-op when no manifest exists");
                AssertEqual(0, restoreEmpty.RestoredCount, "0 shortcuts restored when no manifest");

                ShortcutActionResult takeOverMissing = ShortcutManager.TakeOverShortcuts(Path.Combine(home, "missing-launcher.exe"));
                AssertFalse(takeOverMissing.Success, "TakeOverShortcuts fails safely on nonexistent launcher exe");
            }
            finally
            {
                RestoreEnvVar("CHATGPT_PROXY_HOME", prevHome);
            }
        }

        private static void TestDoctorServiceInIsolatedSandbox()
        {
            bool isCi = string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase);
            string home = CreateSubDir("doctor-home");
            string codexDir = CreateSubDir("doctor-codex");
            string prevHome = Environment.GetEnvironmentVariable("CHATGPT_PROXY_HOME");
            string prevCodex = Environment.GetEnvironmentVariable("CODEX_HOME");
            try
            {
                Environment.SetEnvironmentVariable("CHATGPT_PROXY_HOME", home);
                Environment.SetEnvironmentVariable("CODEX_HOME", codexDir);

                ProxyConfig cfg = ConfigStore.CreateDefault();
                cfg.proxy.enabled = false;
                cfg.guard.kill_switch = true; // Avoids live external network dependency while verifying full diagnostics flow

                if (isCi)
                {
                    string dummyDir = CreateSubDir("doctor-dummy-app");
                    string dummyExe = Path.Combine(dummyDir, "ChatGPT.exe");
                    File.WriteAllBytes(dummyExe, new byte[] { 0x4D, 0x5A, 0x00, 0x00 });
                    cfg.launch.custom_exe_path = dummyExe;
                }

                DoctorReport report = DoctorService.RunDiagnostics(cfg, false);
                AssertTrue(report != null, "DoctorReport not null");
                AssertTrue(report.ChatGpt != null && report.ChatGpt.IsInstalled, "Doctor detected ChatGPT target");
                AssertTrue(report.CodexConfig != null && !report.CodexConfig.Exists, "Doctor inspected isolated CODEX_HOME");
                AssertTrue(report.Checks != null && report.Checks.Count >= 6, "Doctor produced >= 6 checks");
                AssertTrue(report.OverallStatus == "warn" || report.OverallStatus == "ok", "OverallStatus valid without fail");
            }
            finally
            {
                RestoreEnvVar("CHATGPT_PROXY_HOME", prevHome);
                RestoreEnvVar("CODEX_HOME", prevCodex);
            }
        }

        // ===================================================================
        // Test Suite 4: LocalWebUiServer & ConsoleAssets
        // ===================================================================

        private static void TestConsoleAssetsHtmlSecurityAndSidebarStructure()
        {
            string html = ConsoleAssets.GetIndexHtml();
            AssertTrue(!string.IsNullOrWhiteSpace(html), "ConsoleAssets HTML must not be empty");
            AssertContains(html, "<!DOCTYPE html>", "HTML doctype present");
            AssertContains(html, "</html>", "HTML closing tag present");

            // Zero external CDN / URL references
            AssertTrue(html.IndexOf("http://", StringComparison.OrdinalIgnoreCase) < 0, "HTML must not contain http:// URLs");
            AssertTrue(html.IndexOf("https://", StringComparison.OrdinalIgnoreCase) < 0, "HTML must not contain https:// URLs");
            AssertTrue(html.IndexOf("<script src=", StringComparison.OrdinalIgnoreCase) < 0, "HTML must not load external scripts");
            AssertTrue(html.IndexOf("<link rel=\"stylesheet\"", StringComparison.OrdinalIgnoreCase) < 0, "HTML must not load external stylesheets");

            // No hardcoded token; reads ?token= and strips from history
            AssertContains(html, "urlParams.get(\"token\")", "HTML reads token from query string");
            AssertContains(html, "history.replaceState", "HTML strips token from URL bar via history.replaceState");
            AssertContains(html, "function escapeHtml(", "HTML implements escapeHtml XSS helper");
            AssertContains(html, "escapeHtml(", "HTML invokes escapeHtml when rendering dynamic fields");

            // Agy-Proxy style left sidebar navigation & key controls
            AssertContains(html, "class=\"toc\" id=\"tocNav\"", "Left sidebar tocNav present");
            AssertContains(html, "id=\"sec-proxy\"", "Proxy section present");
            AssertContains(html, "id=\"sec-bridge\"", "Bridge & Guard section present");
            AssertContains(html, "id=\"sec-launch\"", "Launch & Shortcuts section present");
            AssertContains(html, "id=\"sec-doctor\"", "Diagnostics section present");
            AssertContains(html, "id=\"sec-logs\"", "Live Logs section present");
            AssertContains(html, "id=\"statusBand\"", "Statusband chips present");
            AssertContains(html, "id=\"jsonDrawer\"", "JSON drawer present");
            AssertContains(html, "7890", "Preset 7890 present");
            AssertContains(html, "7897", "Preset 7897 present");
            AssertContains(html, "10808", "Preset 10808 present");
            AssertContains(html, "1080", "Preset 1080 present");
            AssertContains(html, "SOCKS5", "SOCKS5 segmented option present");
        }

        private static void TestLocalWebUiServerSecurityHeadersAndAuthDefense()
        {
            string home = CreateSubDir("webui-sec-home");
            string codexDir = CreateSubDir("webui-sec-codex");
            string prevHome = Environment.GetEnvironmentVariable("CHATGPT_PROXY_HOME");
            string prevCodex = Environment.GetEnvironmentVariable("CODEX_HOME");

            try
            {
                Environment.SetEnvironmentVariable("CHATGPT_PROXY_HOME", home);
                Environment.SetEnvironmentVariable("CODEX_HOME", codexDir);

                using (LocalBridgeServer bridge = new LocalBridgeServer())
                using (LocalWebUiServer webUi = new LocalWebUiServer(bridge))
                {
                    webUi.Start(0);
                    AssertTrue(webUi.IsRunning, "WebUI server started");
                    AssertTrue(webUi.ListenPort > 0, "WebUI assigned port > 0");
                    AssertEqual(64, webUi.AuthToken.Length, "AuthToken is 32-byte hex (64 chars)");

                    string validHost = string.Format("127.0.0.1:{0}", webUi.ListenPort);

                    // 1. GET / -> 200, Cache-Control: no-store, X-Content-Type-Options: nosniff, body excludes AuthToken
                    RawHttpResult rootResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "GET", "/", validHost, null, null, null, null);
                    AssertEqual(200, rootResp.StatusCode, "GET / must return 200");
                    AssertContains(GetHeaderValue(rootResp.Headers, "Cache-Control"), "no-store", "GET / Cache-Control contains no-store");
                    AssertEqual("nosniff", GetHeaderValue(rootResp.Headers, "X-Content-Type-Options"), "GET / X-Content-Type-Options is nosniff");
                    AssertNotContains(rootResp.Body, webUi.AuthToken, "GET / HTML body must never contain AuthToken");
                    AssertContains(rootResp.Body, "id=\"tocNav\"", "GET / returns sidebar HTML");

                    // 2. Missing X-CGP-Token -> 403
                    RawHttpResult noTok = SendRawLoopbackHttp(
                        webUi.ListenPort, "GET", "/api/state", validHost, null, null, null, null);
                    AssertEqual(403, noTok.StatusCode, "GET /api/state without token must return 403");

                    // 3. Wrong X-CGP-Token -> 403
                    RawHttpResult badTok = SendRawLoopbackHttp(
                        webUi.ListenPort, "GET", "/api/state", validHost, null, null, new string('0', 64), null);
                    AssertEqual(403, badTok.StatusCode, "GET /api/state with wrong token must return 403");

                    // 4. Forged Host: evil.com (even with valid token) -> 403
                    RawHttpResult badHost = SendRawLoopbackHttp(
                        webUi.ListenPort, "GET", "/api/state", "evil.com", null, null, webUi.AuthToken, null);
                    AssertEqual(403, badHost.StatusCode, "GET /api/state with forged Host must return 403");

                    // 5. Forged Origin: http://evil.com (even with valid token & Host) -> 403
                    RawHttpResult badOrigin = SendRawLoopbackHttp(
                        webUi.ListenPort, "GET", "/api/state", validHost, "http://evil.com", null, webUi.AuthToken, null);
                    AssertEqual(403, badOrigin.StatusCode, "GET /api/state with forged Origin must return 403");

                    // 6. Forged Referer: http://evil.com/ (even with valid token & Host) -> 403
                    RawHttpResult badReferer = SendRawLoopbackHttp(
                        webUi.ListenPort, "GET", "/api/state", validHost, null, "http://evil.com/", webUi.AuthToken, null);
                    AssertEqual(403, badReferer.StatusCode, "GET /api/state with forged Referer must return 403");

                    // 7. Cross-port Origin must also be rejected -> 403
                    RawHttpResult badPortOrigin = SendRawLoopbackHttp(
                        webUi.ListenPort, "GET", "/api/state", validHost, "http://127.0.0.1:65534", null, webUi.AuthToken, null);
                    AssertEqual(403, badPortOrigin.StatusCode, "GET /api/state with mismatched Origin port must return 403");

                    // 8. Verify AuthToken never leaked into log file
                    string logPath = AppLogger.GetCurrentLogPath();
                    if (File.Exists(logPath))
                    {
                        string logTxt = File.ReadAllText(logPath, Encoding.UTF8);
                        AssertNotContains(logTxt, webUi.AuthToken, "Log file must never contain AuthToken");
                    }
                }
            }
            finally
            {
                RestoreEnvVar("CHATGPT_PROXY_HOME", prevHome);
                RestoreEnvVar("CODEX_HOME", prevCodex);
            }
        }

        private static void TestLocalWebUiServerApiCrudHotReloadAndActions()
        {
            bool isCi = string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase);
            string home = CreateSubDir("webui-api-home");
            string codexDir = CreateSubDir("webui-api-codex");
            string prevHome = Environment.GetEnvironmentVariable("CHATGPT_PROXY_HOME");
            string prevCodex = Environment.GetEnvironmentVariable("CODEX_HOME");

            try
            {
                Environment.SetEnvironmentVariable("CHATGPT_PROXY_HOME", home);
                Environment.SetEnvironmentVariable("CODEX_HOME", codexDir);

                string ciDummyExe = "";
                if (isCi)
                {
                    string dummyDir = CreateSubDir("webui-ci-app");
                    ciDummyExe = Path.Combine(dummyDir, "ChatGPT.exe");
                    File.WriteAllBytes(ciDummyExe, new byte[] { 0x4D, 0x5A, 0x00, 0x00 });
                    ProxyConfig initCfg = ConfigStore.CreateDefault();
                    initCfg.launch.custom_exe_path = ciDummyExe;
                    ConfigStore.Save(initCfg);
                }

                using (MockTargetServer target = new MockTargetServer())
                using (MockSocks5UpstreamProxy socksMock = new MockSocks5UpstreamProxy(true, "webu", "webp"))
                using (MockHttpUpstreamProxy httpAuthMock = new MockHttpUpstreamProxy("expectedU", "expectedP"))
                using (LocalBridgeServer bridge = new LocalBridgeServer())
                using (LocalWebUiServer webUi = new LocalWebUiServer(bridge))
                {
                    target.Start();
                    socksMock.Start();
                    httpAuthMock.Start();
                    bridge.Start("127.0.0.1", 0);
                    webUi.Start(0);

                    string validHost = string.Format("127.0.0.1:{0}", webUi.ListenPort);
                    JavaScriptSerializer ser = new JavaScriptSerializer();

                    // 1. GET /api/state
                    RawHttpResult stResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "GET", "/api/state", validHost, webUi.BaseUrl, webUi.BaseUrl + "/", webUi.AuthToken, null);
                    AssertEqual(200, stResp.StatusCode, "GET /api/state returns 200");
                    Dictionary<string, object> stObj = ser.Deserialize<Dictionary<string, object>>(stResp.Body);
                    AssertTrue(stObj != null && (bool)stObj["ok"], "/api/state ok=true");
                    AssertTrue(stObj.ContainsKey("config"), "/api/state has config");
                    AssertTrue(stObj.ContainsKey("bridge"), "/api/state has bridge");
                    AssertTrue(stObj.ContainsKey("chatGpt"), "/api/state has chatGpt");
                    Dictionary<string, object> chatGptObj = stObj["chatGpt"] as Dictionary<string, object>;
                    AssertTrue(chatGptObj != null && (bool)chatGptObj["IsInstalled"], "/api/state detects installed ChatGPT");
                    if (!isCi)
                    {
                        AssertEqual("msix", Convert.ToString(chatGptObj["InstallType"]), "Non-CI host detects OpenAI.Codex MSIX");
                    }

                    // 2. POST /api/save -> persists config.json AND hot-reloads LocalBridgeServer
                    ProxyConfig updatedCfg = ConfigStore.CreateDefault();
                    if (isCi)
                    {
                        updatedCfg.launch.custom_exe_path = ciDummyExe;
                    }
                    updatedCfg.proxy.enabled = true;
                    updatedCfg.proxy.type = "socks5";
                    updatedCfg.proxy.host = "127.0.0.1";
                    updatedCfg.proxy.port = socksMock.Port;
                    updatedCfg.proxy.username = "webu";
                    updatedCfg.proxy.password = "webp";
                    updatedCfg.guard.kill_switch = true;

                    RawHttpResult saveResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "POST", "/api/save", validHost, webUi.BaseUrl, null, webUi.AuthToken, ser.Serialize(updatedCfg));
                    AssertEqual(200, saveResp.StatusCode, "POST /api/save returns 200");

                    ProxyConfig diskCfg = ConfigStore.Load();
                    AssertEqual(socksMock.Port, diskCfg.proxy.port, "disk config.json port updated");
                    AssertEqual("socks5", diskCfg.proxy.type, "disk config.json type updated");
                    AssertTrue(diskCfg.guard.kill_switch, "disk config.json kill_switch updated");

                    byte[] payload = Encoding.UTF8.GetBytes("WEBUI_HOT_RELOAD_OK");
                    byte[] echoed = SendViaHttpConnectTunnel("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port, payload);
                    AssertBytesEqual(payload, echoed, "LocalBridgeServer hot-reloaded new upstream port & creds immediately");
                    AssertTrue(socksMock.AuthSuccessCount >= 1, "SOCKS5 mock authenticated hot-reloaded credentials");

                    // Save proxy.enabled=false + kill_switch=true -> bridge immediately blocks with 503
                    updatedCfg.proxy.enabled = false;
                    updatedCfg.guard.kill_switch = true;
                    RawHttpResult saveKsResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "POST", "/api/save", validHost, webUi.BaseUrl, null, webUi.AuthToken, ser.Serialize(updatedCfg));
                    AssertEqual(200, saveKsResp.StatusCode, "POST /api/save kill switch config returns 200");
                    string ksErrResp = SendRawHttpConnectExpectError("127.0.0.1", bridge.ListenPort, "127.0.0.1", target.Port);
                    AssertContains(ksErrResp, "HTTP/1.1 503", "LocalBridgeServer hot-reloaded Kill Switch active");

                    // 3. POST /api/test -> tests mock HTTP proxy (deterministic 407 failure) & closed port
                    ProxySettings testMockProxy = new ProxySettings();
                    testMockProxy.enabled = true;
                    testMockProxy.type = "http";
                    testMockProxy.host = "127.0.0.1";
                    testMockProxy.port = httpAuthMock.Port;
                    testMockProxy.username = "wrongU";
                    testMockProxy.password = "wrongSecretP";

                    RawHttpResult testResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "POST", "/api/test", validHost, webUi.BaseUrl, null, webUi.AuthToken, ser.Serialize(testMockProxy));
                    AssertEqual(200, testResp.StatusCode, "POST /api/test returns 200 JSON");
                    Dictionary<string, object> testObj = ser.Deserialize<Dictionary<string, object>>(testResp.Body);
                    AssertTrue((bool)testObj["ok"], "/api/test ok=true");
                    Dictionary<string, object> testRes = testObj["result"] as Dictionary<string, object>;
                    AssertTrue(testRes != null, "/api/test has result");
                    AssertFalse((bool)testRes["Success"], "/api/test detects 407 auth failure");
                    AssertTrue(Convert.ToInt32(testRes["LatencyMs"]) >= 0, "/api/test returns LatencyMs");
                    AssertContains(Convert.ToString(testRes["ErrorMessage"]), "407", "/api/test reports 407 from mock proxy");

                    int closedPort = GetUnusedTcpPort();
                    testMockProxy.port = closedPort;
                    testMockProxy.username = "";
                    testMockProxy.password = "";
                    RawHttpResult testClosedResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "POST", "/api/test", validHost, webUi.BaseUrl, null, webUi.AuthToken, ser.Serialize(testMockProxy));
                    AssertEqual(200, testClosedResp.StatusCode, "POST /api/test closed port returns 200 JSON");
                    Dictionary<string, object> closedObj = ser.Deserialize<Dictionary<string, object>>(testClosedResp.Body);
                    Dictionary<string, object> closedRes = closedObj["result"] as Dictionary<string, object>;
                    AssertFalse((bool)closedRes["Success"], "/api/test closed port Success=false");

                    // 4. POST /api/scan
                    RawHttpResult scanResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "POST", "/api/scan", validHost, webUi.BaseUrl, null, webUi.AuthToken, "{}");
                    AssertEqual(200, scanResp.StatusCode, "POST /api/scan returns 200");
                    Dictionary<string, object> scanObj = ser.Deserialize<Dictionary<string, object>>(scanResp.Body);
                    AssertTrue((bool)scanObj["ok"] && scanObj.ContainsKey("proxies"), "/api/scan has proxies");

                    // 5. POST /api/doctor (offline-safe because saved config has proxy.enabled=false, kill_switch=true)
                    RawHttpResult docResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "POST", "/api/doctor", validHost, webUi.BaseUrl, null, webUi.AuthToken, "{\"fix\":false}");
                    AssertEqual(200, docResp.StatusCode, "POST /api/doctor returns 200");
                    Dictionary<string, object> docObj = ser.Deserialize<Dictionary<string, object>>(docResp.Body);
                    AssertTrue((bool)docObj["ok"] && docObj.ContainsKey("report"), "/api/doctor has report");
                    Dictionary<string, object> reportObj = docObj["report"] as Dictionary<string, object>;
                    Dictionary<string, object> docChatGpt = reportObj["ChatGpt"] as Dictionary<string, object>;
                    AssertTrue(docChatGpt != null && (bool)docChatGpt["IsInstalled"], "/api/doctor report detects ChatGPT");
                    IList checksArr = reportObj["Checks"] as IList;
                    AssertTrue(checksArr != null && checksArr.Count >= 8, "/api/doctor report contains >= 8 checks");

                    // 6. POST /api/bridge/toggle (stop then start)
                    RawHttpResult stopResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "POST", "/api/bridge/toggle", validHost, webUi.BaseUrl, null, webUi.AuthToken, "{\"action\":\"stop\"}");
                    AssertEqual(200, stopResp.StatusCode, "POST /api/bridge/toggle stop returns 200");
                    AssertFalse(bridge.IsRunning, "bridge stopped via API");

                    RawHttpResult startResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "POST", "/api/bridge/toggle", validHost, webUi.BaseUrl, null, webUi.AuthToken, "{\"action\":\"start\"}");
                    AssertEqual(200, startResp.StatusCode, "POST /api/bridge/toggle start returns 200");
                    AssertTrue(bridge.IsRunning && bridge.ListenPort > 0, "bridge restarted via API");

                    // 7. POST /api/bridge/breaker (trip & reset)
                    RawHttpResult tripResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "POST", "/api/bridge/breaker", validHost, webUi.BaseUrl, null, webUi.AuthToken, "{\"broken\":true}");
                    AssertEqual(200, tripResp.StatusCode, "POST /api/bridge/breaker trip returns 200");
                    AssertTrue(bridge.GetStats().IsCircuitBroken, "breaker tripped via API");

                    RawHttpResult untripResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "POST", "/api/bridge/breaker", validHost, webUi.BaseUrl, null, webUi.AuthToken, "{\"broken\":false}");
                    AssertEqual(200, untripResp.StatusCode, "POST /api/bridge/breaker reset returns 200");

                    // 8. GET /api/logs (redacted logs + tunnel records)
                    AppLogger.Info("WebUiTest", "WEBUI_REDACT_MARK http://u1:superSecretPw@127.0.0.1:7897");
                    RawHttpResult logsResp = SendRawLoopbackHttp(
                        webUi.ListenPort, "GET", "/api/logs", validHost, webUi.BaseUrl, null, webUi.AuthToken, null);
                    AssertEqual(200, logsResp.StatusCode, "GET /api/logs returns 200");
                    AssertContains(logsResp.Body, "WEBUI_REDACT_MARK", "/api/logs contains recent log");
                    AssertContains(logsResp.Body, "http://***:***@127.0.0.1:7897", "/api/logs redacted sensitive credentials");
                    AssertNotContains(logsResp.Body, "superSecretPw", "/api/logs must not expose plaintext password");
                    AssertNotContains(logsResp.Body, webUi.AuthToken, "/api/logs must not expose AuthToken");
                    Dictionary<string, object> logsObj = ser.Deserialize<Dictionary<string, object>>(logsResp.Body);
                    IList tunnelsArr = logsObj["tunnels"] as IList;
                    AssertTrue(tunnelsArr != null && tunnelsArr.Count >= 1, "/api/logs recorded bridge tunnel events");

                    // 9. POST /api/open-path rejects illegal/arbitrary paths (400/403)
                    RawHttpResult badPath1 = SendRawLoopbackHttp(
                        webUi.ListenPort, "POST", "/api/open-path", validHost, webUi.BaseUrl, null, webUi.AuthToken, "{\"target\":\"C:\\\\Windows\\\\System32\"}");
                    AssertTrue(badPath1.StatusCode == 400 || badPath1.StatusCode == 403, "Illegal open-path System32 rejected with 400/403");

                    RawHttpResult badPath2 = SendRawLoopbackHttp(
                        webUi.ListenPort, "POST", "/api/open-path", validHost, webUi.BaseUrl, null, webUi.AuthToken, "{\"target\":\"..\\\\..\\\\secret\"}");
                    AssertTrue(badPath2.StatusCode == 400 || badPath2.StatusCode == 403, "Path traversal open-path rejected with 400/403");
                }
            }
            finally
            {
                RestoreEnvVar("CHATGPT_PROXY_HOME", prevHome);
                RestoreEnvVar("CODEX_HOME", prevCodex);
            }
        }

        private sealed class RawHttpResult
        {
            public int StatusCode;
            public Dictionary<string, string> Headers;
            public string Body;
        }

        private static string GetHeaderValue(Dictionary<string, string> headers, string name)
        {
            string val;
            if (headers != null && headers.TryGetValue(name, out val))
            {
                return val;
            }
            return "";
        }

        private static RawHttpResult SendRawLoopbackHttp(
            int port,
            string method,
            string path,
            string hostHeader,
            string originHeader,
            string refererHeader,
            string tokenHeader,
            string body)
        {
            using (TcpClient client = new TcpClient("127.0.0.1", port))
            {
                client.ReceiveTimeout = 15000;
                client.SendTimeout = 5000;
                NetworkStream stream = client.GetStream();

                byte[] bodyBytes = string.IsNullOrEmpty(body) ? new byte[0] : Encoding.UTF8.GetBytes(body);
                StringBuilder req = new StringBuilder();
                req.AppendFormat("{0} {1} HTTP/1.1\r\n", method, path);
                if (hostHeader != null)
                {
                    req.AppendFormat("Host: {0}\r\n", hostHeader);
                }
                if (originHeader != null)
                {
                    req.AppendFormat("Origin: {0}\r\n", originHeader);
                }
                if (refererHeader != null)
                {
                    req.AppendFormat("Referer: {0}\r\n", refererHeader);
                }
                if (tokenHeader != null)
                {
                    req.AppendFormat("X-CGP-Token: {0}\r\n", tokenHeader);
                }
                if (bodyBytes.Length > 0)
                {
                    req.Append("Content-Type: application/json; charset=utf-8\r\n");
                    req.AppendFormat("Content-Length: {0}\r\n", bodyBytes.Length);
                }
                req.Append("Connection: close\r\n\r\n");

                byte[] headBytes = Encoding.ASCII.GetBytes(req.ToString());
                stream.Write(headBytes, 0, headBytes.Length);
                if (bodyBytes.Length > 0)
                {
                    stream.Write(bodyBytes, 0, bodyBytes.Length);
                }
                stream.Flush();

                MemoryStream rawMs = new MemoryStream();
                byte[] buf = new byte[8192];
                while (true)
                {
                    int n = stream.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    rawMs.Write(buf, 0, n);
                }

                byte[] all = rawMs.ToArray();
                int sep = FindHeaderEnd(all);
                string headerText = sep >= 0 ? Encoding.ASCII.GetString(all, 0, sep) : Encoding.ASCII.GetString(all);
                int bodyStart = sep >= 0 ? sep + 4 : all.Length;
                string respBody = Encoding.UTF8.GetString(all, bodyStart, all.Length - bodyStart);

                RawHttpResult res = new RawHttpResult();
                res.Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                res.Body = respBody;

                string[] lines = headerText.Split(new string[] { "\r\n" }, StringSplitOptions.None);
                if (lines.Length > 0)
                {
                    string[] statusParts = lines[0].Split(new char[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries);
                    int code;
                    if (statusParts.Length >= 2 && int.TryParse(statusParts[1], out code))
                    {
                        res.StatusCode = code;
                    }
                }
                for (int i = 1; i < lines.Length; i++)
                {
                    int colon = lines[i].IndexOf(':');
                    if (colon > 0)
                    {
                        string k = lines[i].Substring(0, colon).Trim();
                        string v = lines[i].Substring(colon + 1).Trim();
                        res.Headers[k] = v;
                    }
                }
                return res;
            }
        }

        private static int FindHeaderEnd(byte[] data)
        {
            for (int i = 0; i <= data.Length - 4; i++)
            {
                if (data[i] == '\r' && data[i + 1] == '\n' && data[i + 2] == '\r' && data[i + 3] == '\n')
                {
                    return i;
                }
            }
            return -1;
        }

        // ===================================================================
        // Network Client & Mock Server Helpers
        // ===================================================================

        private static byte[] BuildDeterministicPayload(int length)
        {
            byte[] data = new byte[length];
            for (int i = 0; i < length; i++)
            {
                data[i] = (byte)((i * 31 + 7) & 0xFF);
            }
            return data;
        }

        private static byte[] SendViaHttpConnectTunnel(string proxyHost, int proxyPort, string targetHost, int targetPort, byte[] payload)
        {
            using (TcpClient client = new TcpClient(proxyHost, proxyPort))
            {
                client.ReceiveTimeout = 8000;
                client.SendTimeout = 8000;
                NetworkStream stream = client.GetStream();

                string req = string.Format("CONNECT {0}:{1} HTTP/1.1\r\nHost: {0}:{1}\r\n\r\n", targetHost, targetPort);
                byte[] reqBytes = Encoding.ASCII.GetBytes(req);
                stream.Write(reqBytes, 0, reqBytes.Length);
                stream.Flush();

                string headers = ReadHttpHeadersFromStream(stream);
                AssertContains(headers, "HTTP/1.1 200", "CONNECT tunnel established");

                stream.Write(payload, 0, payload.Length);
                stream.Flush();
                client.Client.Shutdown(SocketShutdown.Send);

                return ReadExactBytesAllowEof(stream, payload.Length);
            }
        }

        private static string SendRawHttpConnectExpectError(string proxyHost, int proxyPort, string targetHost, int targetPort)
        {
            using (TcpClient client = new TcpClient(proxyHost, proxyPort))
            {
                client.ReceiveTimeout = 8000;
                client.SendTimeout = 8000;
                NetworkStream stream = client.GetStream();

                string req = string.Format("CONNECT {0}:{1} HTTP/1.1\r\nHost: {0}:{1}\r\n\r\n", targetHost, targetPort);
                byte[] reqBytes = Encoding.ASCII.GetBytes(req);
                stream.Write(reqBytes, 0, reqBytes.Length);
                stream.Flush();

                return ReadAllAscii(stream);
            }
        }

        private static string SendRawHttpRequest(string proxyHost, int proxyPort, string rawHttp)
        {
            using (TcpClient client = new TcpClient(proxyHost, proxyPort))
            {
                client.ReceiveTimeout = 8000;
                client.SendTimeout = 8000;
                NetworkStream stream = client.GetStream();

                byte[] reqBytes = Encoding.ASCII.GetBytes(rawHttp);
                stream.Write(reqBytes, 0, reqBytes.Length);
                stream.Flush();

                return ReadAllAscii(stream);
            }
        }

        private static byte[] SendViaSocks5Tunnel(
            string proxyHost,
            int proxyPort,
            string targetHost,
            int targetPort,
            bool forceDomainAtyp,
            byte[] payload)
        {
            using (TcpClient client = new TcpClient(proxyHost, proxyPort))
            {
                client.ReceiveTimeout = 8000;
                client.SendTimeout = 8000;
                NetworkStream stream = client.GetStream();

                byte rep = PerformSocks5InboundHandshake(stream, targetHost, targetPort, forceDomainAtyp);
                AssertEqual((byte)0x00, rep, "SOCKS5 CONNECT reply 0x00");

                stream.Write(payload, 0, payload.Length);
                stream.Flush();
                client.Client.Shutdown(SocketShutdown.Send);

                return ReadExactBytesAllowEof(stream, payload.Length);
            }
        }

        private static byte SendSocks5ConnectExpectReplyCode(string proxyHost, int proxyPort, string targetHost, int targetPort)
        {
            using (TcpClient client = new TcpClient(proxyHost, proxyPort))
            {
                client.ReceiveTimeout = 8000;
                client.SendTimeout = 8000;
                NetworkStream stream = client.GetStream();
                return PerformSocks5InboundHandshake(stream, targetHost, targetPort, false);
            }
        }

        private static byte PerformSocks5InboundHandshake(NetworkStream stream, string targetHost, int targetPort, bool forceDomainAtyp)
        {
            byte[] greeting = new byte[] { 0x05, 0x01, 0x00 };
            stream.Write(greeting, 0, greeting.Length);
            stream.Flush();

            byte[] methodSel = ReadExactBytes(stream, 2);
            AssertEqual((byte)0x05, methodSel[0], "SOCKS5 server ver");
            AssertEqual((byte)0x00, methodSel[1], "SOCKS5 server selected no-auth");

            List<byte> req = new List<byte>();
            req.Add(0x05);
            req.Add(0x01); // CONNECT
            req.Add(0x00);

            IPAddress ip;
            if (!forceDomainAtyp && IPAddress.TryParse(targetHost, out ip))
            {
                byte[] ipBytes = ip.GetAddressBytes();
                req.Add((byte)(ipBytes.Length == 4 ? 0x01 : 0x04));
                req.AddRange(ipBytes);
            }
            else
            {
                byte[] hostBytes = Encoding.UTF8.GetBytes(targetHost);
                req.Add(0x03);
                req.Add((byte)hostBytes.Length);
                req.AddRange(hostBytes);
            }
            req.Add((byte)((targetPort >> 8) & 0xFF));
            req.Add((byte)(targetPort & 0xFF));

            byte[] reqBytes = req.ToArray();
            stream.Write(reqBytes, 0, reqBytes.Length);
            stream.Flush();

            byte[] repHead = ReadExactBytes(stream, 4);
            AssertEqual((byte)0x05, repHead[0], "SOCKS5 reply ver");
            int extraLen = 0;
            if (repHead[3] == 0x01) extraLen = 6;
            else if (repHead[3] == 0x04) extraLen = 18;
            else if (repHead[3] == 0x03)
            {
                byte[] lb = ReadExactBytes(stream, 1);
                extraLen = lb[0] + 2;
            }
            ReadExactBytes(stream, extraLen);
            return repHead[1];
        }

        private static string ReadHttpHeadersFromStream(Stream stream)
        {
            MemoryStream ms = new MemoryStream();
            byte[] one = new byte[1];
            int state = 0;
            while (ms.Length < 65536)
            {
                int n = stream.Read(one, 0, 1);
                if (n <= 0)
                {
                    break;
                }
                byte b = one[0];
                ms.WriteByte(b);
                if (b == '\r') state = (state == 2) ? 3 : 1;
                else if (b == '\n')
                {
                    if (state == 1) state = 2;
                    else if (state == 3) break;
                    else state = 0;
                }
                else state = 0;
            }
            return Encoding.ASCII.GetString(ms.ToArray());
        }

        private static byte[] ReadExactBytes(Stream stream, int count)
        {
            byte[] buf = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int n = stream.Read(buf, offset, count - offset);
                if (n <= 0)
                {
                    throw new EndOfStreamException(string.Format("Unexpected EOF: expected {0}, read {1}", count, offset));
                }
                offset += n;
            }
            return buf;
        }

        private static byte[] ReadExactBytesAllowEof(Stream stream, int maxCount)
        {
            MemoryStream ms = new MemoryStream();
            byte[] buf = new byte[8192];
            while (ms.Length < maxCount)
            {
                int toRead = Math.Min(buf.Length, maxCount - (int)ms.Length);
                int n = stream.Read(buf, 0, toRead);
                if (n <= 0)
                {
                    break;
                }
                ms.Write(buf, 0, n);
            }
            return ms.ToArray();
        }

        private static string ReadAllAscii(Stream stream)
        {
            MemoryStream ms = new MemoryStream();
            byte[] buf = new byte[4096];
            while (true)
            {
                int n = stream.Read(buf, 0, buf.Length);
                if (n <= 0)
                {
                    break;
                }
                ms.Write(buf, 0, n);
            }
            return Encoding.ASCII.GetString(ms.ToArray());
        }

        private static void RelayStreams(TcpClient a, TcpClient b)
        {
            NetworkStream sa = a.GetStream();
            NetworkStream sb = b.GetStream();

            Thread t = new Thread(delegate()
            {
                CopyLoop(sb, sa, a);
            });
            t.IsBackground = true;
            t.Start();

            CopyLoop(sa, sb, b);
            t.Join(5000);
        }

        private static void CopyLoop(Stream src, Stream dst, TcpClient dstTcp)
        {
            byte[] buf = new byte[16384];
            try
            {
                while (true)
                {
                    int n = src.Read(buf, 0, buf.Length);
                    if (n <= 0)
                    {
                        break;
                    }
                    dst.Write(buf, 0, n);
                    dst.Flush();
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                try
                {
                    if (dstTcp != null && dstTcp.Client != null && dstTcp.Connected)
                    {
                        dstTcp.Client.Shutdown(SocketShutdown.Send);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        // ===================================================================
        // Real Loopback Mock Servers
        // ===================================================================

        private abstract class LoopbackTcpMock : IDisposable
        {
            private TcpListener _listener;
            private Thread _thread;
            private volatile bool _running;
            private readonly List<TcpClient> _clients = new List<TcpClient>();

            public int Port { get; private set; }

            public void Start()
            {
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start(64);
                Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                _running = true;
                _thread = new Thread(AcceptLoop);
                _thread.IsBackground = true;
                _thread.Start();
            }

            protected bool IsRunning
            {
                get { return _running; }
            }

            private void AcceptLoop()
            {
                while (_running)
                {
                    try
                    {
                        TcpClient c = _listener.AcceptTcpClient();
                        lock (_clients)
                        {
                            _clients.Add(c);
                        }
                        Thread clientThread = new Thread(delegate(object state)
                        {
                            TcpClient client = (TcpClient)state;
                            try
                            {
                                HandleClient(client);
                            }
                            catch (Exception)
                            {
                            }
                            finally
                            {
                                lock (_clients)
                                {
                                    _clients.Remove(client);
                                }
                                try { client.Close(); } catch (Exception) { }
                            }
                        });
                        clientThread.IsBackground = true;
                        clientThread.Start(c);
                    }
                    catch (Exception)
                    {
                        if (!_running)
                        {
                            break;
                        }
                    }
                }
            }

            protected abstract void HandleClient(TcpClient client);

            public void Dispose()
            {
                _running = false;
                if (_listener != null)
                {
                    try { _listener.Stop(); } catch (Exception) { }
                    _listener = null;
                }
                lock (_clients)
                {
                    for (int i = 0; i < _clients.Count; i++)
                    {
                        try { _clients[i].Close(); } catch (Exception) { }
                    }
                    _clients.Clear();
                }
                if (_thread != null && _thread != Thread.CurrentThread)
                {
                    try { _thread.Join(1000); } catch (Exception) { }
                }
            }
        }

        private sealed class MockTargetServer : LoopbackTcpMock
        {
            private int _acceptedCount;

            public int AcceptedCount
            {
                get { return Thread.VolatileRead(ref _acceptedCount); }
            }

            protected override void HandleClient(TcpClient client)
            {
                Interlocked.Increment(ref _acceptedCount);
                client.ReceiveTimeout = 8000;
                client.SendTimeout = 8000;
                NetworkStream stream = client.GetStream();

                byte[] firstBuf = new byte[16384];
                int n = stream.Read(firstBuf, 0, firstBuf.Length);
                if (n <= 0)
                {
                    return;
                }

                // Detect simple HTTP GET request for HTTP forward test vs raw binary echo
                if (n >= 4 && firstBuf[0] == 'G' && firstBuf[1] == 'E' && firstBuf[2] == 'T' && firstBuf[3] == ' ')
                {
                    MemoryStream reqMs = new MemoryStream();
                    reqMs.Write(firstBuf, 0, n);
                    string soFar = Encoding.ASCII.GetString(reqMs.ToArray());
                    while (soFar.IndexOf("\r\n\r\n", StringComparison.Ordinal) < 0 && reqMs.Length < 32768)
                    {
                        int m = stream.Read(firstBuf, 0, firstBuf.Length);
                        if (m <= 0) break;
                        reqMs.Write(firstBuf, 0, m);
                        soFar = Encoding.ASCII.GetString(reqMs.ToArray());
                    }

                    string[] lines = soFar.Split(new string[] { "\r\n" }, StringSplitOptions.None);
                    string[] parts = lines[0].Split(' ');
                    string reqPath = parts.Length >= 2 ? parts[1] : "/";
                    string body = "TARGET_HTTP_OK:" + reqPath + "\r\n" + soFar;
                    byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
                    string respHead = string.Format(
                        "HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {0}\r\nConnection: close\r\n\r\n",
                        bodyBytes.Length);
                    byte[] headBytes = Encoding.ASCII.GetBytes(respHead);
                    stream.Write(headBytes, 0, headBytes.Length);
                    stream.Write(bodyBytes, 0, bodyBytes.Length);
                    stream.Flush();
                    return;
                }

                // Pure TCP echo loop
                stream.Write(firstBuf, 0, n);
                stream.Flush();
                while (IsRunning)
                {
                    int m = stream.Read(firstBuf, 0, firstBuf.Length);
                    if (m <= 0)
                    {
                        break;
                    }
                    stream.Write(firstBuf, 0, m);
                    stream.Flush();
                }
            }
        }

        private sealed class MockHttpUpstreamProxy : LoopbackTcpMock
        {
            private readonly string _expectedUser;
            private readonly string _expectedPass;
            private int _authSuccessCount;
            private int _authFailCount;
            private int _forwardCount;

            public MockHttpUpstreamProxy(string expectedUser, string expectedPass)
            {
                _expectedUser = expectedUser ?? "";
                _expectedPass = expectedPass ?? "";
            }

            public int AuthSuccessCount { get { return Thread.VolatileRead(ref _authSuccessCount); } }
            public int AuthFailCount { get { return Thread.VolatileRead(ref _authFailCount); } }
            public int ForwardCount { get { return Thread.VolatileRead(ref _forwardCount); } }

            protected override void HandleClient(TcpClient client)
            {
                client.ReceiveTimeout = 8000;
                client.SendTimeout = 8000;
                NetworkStream stream = client.GetStream();

                string headers = ReadHttpHeadersFromStream(stream);
                if (string.IsNullOrEmpty(headers))
                {
                    return;
                }

                string[] lines = headers.Split(new string[] { "\r\n" }, StringSplitOptions.None);
                string[] reqParts = lines[0].Split(new char[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries);
                if (reqParts.Length < 3)
                {
                    return;
                }

                if (!string.IsNullOrEmpty(_expectedUser))
                {
                    string expectedB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(_expectedUser + ":" + _expectedPass));
                    string expectedHeader = "Basic " + expectedB64;
                    bool authOk = false;
                    for (int i = 1; i < lines.Length; i++)
                    {
                        if (lines[i].StartsWith("Proxy-Authorization:", StringComparison.OrdinalIgnoreCase))
                        {
                            string val = lines[i].Substring("Proxy-Authorization:".Length).Trim();
                            if (string.Equals(val, expectedHeader, StringComparison.Ordinal))
                            {
                                authOk = true;
                                break;
                            }
                        }
                    }
                    if (!authOk)
                    {
                        Interlocked.Increment(ref _authFailCount);
                        byte[] deny = Encoding.ASCII.GetBytes(
                            "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Basic realm=\"mock\"\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                        stream.Write(deny, 0, deny.Length);
                        stream.Flush();
                        return;
                    }
                    Interlocked.Increment(ref _authSuccessCount);
                }

                string method = reqParts[0].ToUpperInvariant();
                string target = reqParts[1];
                string version = reqParts[2];

                if (method == "CONNECT")
                {
                    int colon = target.LastIndexOf(':');
                    if (colon <= 0)
                    {
                        return;
                    }
                    string host = target.Substring(0, colon);
                    int port = int.Parse(target.Substring(colon + 1));
                    using (TcpClient remote = new TcpClient(host, port))
                    {
                        remote.ReceiveTimeout = 8000;
                        remote.SendTimeout = 8000;
                        byte[] ok = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n");
                        stream.Write(ok, 0, ok.Length);
                        stream.Flush();
                        RelayStreams(client, remote);
                    }
                }
                else
                {
                    Interlocked.Increment(ref _forwardCount);
                    Uri uri = new Uri(target);
                    using (TcpClient remote = new TcpClient(uri.Host, uri.Port))
                    {
                        remote.ReceiveTimeout = 8000;
                        remote.SendTimeout = 8000;
                        StringBuilder fwd = new StringBuilder();
                        fwd.AppendFormat("{0} {1} {2}\r\n", method, uri.PathAndQuery, version);
                        for (int i = 1; i < lines.Length; i++)
                        {
                            string l = lines[i];
                            if (string.IsNullOrEmpty(l)) continue;
                            if (l.StartsWith("Proxy-", StringComparison.OrdinalIgnoreCase)) continue;
                            fwd.Append(l).Append("\r\n");
                        }
                        fwd.Append("\r\n");
                        byte[] fwdBytes = Encoding.ASCII.GetBytes(fwd.ToString());
                        NetworkStream rs = remote.GetStream();
                        rs.Write(fwdBytes, 0, fwdBytes.Length);
                        rs.Flush();
                        RelayStreams(client, remote);
                    }
                }
            }
        }

        private sealed class MockSocks5UpstreamProxy : LoopbackTcpMock
        {
            private readonly bool _requireAuth;
            private readonly string _expectedUser;
            private readonly string _expectedPass;
            private int _authSuccessCount;
            private int _authFailCount;

            public MockSocks5UpstreamProxy(bool requireAuth, string expectedUser, string expectedPass)
            {
                _requireAuth = requireAuth;
                _expectedUser = expectedUser ?? "";
                _expectedPass = expectedPass ?? "";
            }

            public int AuthSuccessCount { get { return Thread.VolatileRead(ref _authSuccessCount); } }
            public int AuthFailCount { get { return Thread.VolatileRead(ref _authFailCount); } }

            protected override void HandleClient(TcpClient client)
            {
                client.ReceiveTimeout = 8000;
                client.SendTimeout = 8000;
                NetworkStream stream = client.GetStream();

                byte[] verNm = ReadExactBytes(stream, 2);
                if (verNm[0] != 0x05)
                {
                    return;
                }
                byte[] methods = ReadExactBytes(stream, verNm[1]);

                byte chosenMethod = 0xFF;
                byte desired = _requireAuth ? (byte)0x02 : (byte)0x00;
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i] == desired)
                    {
                        chosenMethod = desired;
                        break;
                    }
                }

                stream.Write(new byte[] { 0x05, chosenMethod }, 0, 2);
                stream.Flush();
                if (chosenMethod == 0xFF)
                {
                    return;
                }

                if (chosenMethod == 0x02)
                {
                    byte[] authHead = ReadExactBytes(stream, 2);
                    if (authHead[0] != 0x01)
                    {
                        stream.Write(new byte[] { 0x01, 0x01 }, 0, 2);
                        stream.Flush();
                        return;
                    }
                    byte[] uBytes = ReadExactBytes(stream, authHead[1]);
                    byte[] plen = ReadExactBytes(stream, 1);
                    byte[] pBytes = ReadExactBytes(stream, plen[0]);

                    string u = Encoding.UTF8.GetString(uBytes);
                    string p = Encoding.UTF8.GetString(pBytes);
                    if (u != _expectedUser || p != _expectedPass)
                    {
                        Interlocked.Increment(ref _authFailCount);
                        stream.Write(new byte[] { 0x01, 0x01 }, 0, 2);
                        stream.Flush();
                        return;
                    }
                    Interlocked.Increment(ref _authSuccessCount);
                    stream.Write(new byte[] { 0x01, 0x00 }, 0, 2);
                    stream.Flush();
                }

                byte[] reqHead = ReadExactBytes(stream, 4);
                if (reqHead[0] != 0x05 || reqHead[1] != 0x01)
                {
                    stream.Write(new byte[] { 0x05, 0x07, 0x00, 0x01, 0, 0, 0, 0, 0, 0 }, 0, 10);
                    stream.Flush();
                    return;
                }

                string targetHost;
                byte atyp = reqHead[3];
                if (atyp == 0x01)
                {
                    targetHost = new IPAddress(ReadExactBytes(stream, 4)).ToString();
                }
                else if (atyp == 0x03)
                {
                    byte[] lb = ReadExactBytes(stream, 1);
                    targetHost = Encoding.UTF8.GetString(ReadExactBytes(stream, lb[0]));
                }
                else if (atyp == 0x04)
                {
                    targetHost = new IPAddress(ReadExactBytes(stream, 16)).ToString();
                }
                else
                {
                    stream.Write(new byte[] { 0x05, 0x08, 0x00, 0x01, 0, 0, 0, 0, 0, 0 }, 0, 10);
                    stream.Flush();
                    return;
                }

                byte[] portBytes = ReadExactBytes(stream, 2);
                int targetPort = (portBytes[0] << 8) | portBytes[1];

                using (TcpClient remote = new TcpClient(targetHost, targetPort))
                {
                    remote.ReceiveTimeout = 8000;
                    remote.SendTimeout = 8000;
                    stream.Write(new byte[] { 0x05, 0x00, 0x00, 0x01, 0, 0, 0, 0, 0, 0 }, 0, 10);
                    stream.Flush();
                    RelayStreams(client, remote);
                }
            }
        }

        private sealed class SilentHangServer : LoopbackTcpMock
        {
            protected override void HandleClient(TcpClient client)
            {
                while (IsRunning)
                {
                    Thread.Sleep(50);
                }
            }
        }

        private sealed class OversizeHttpResponseServer : LoopbackTcpMock
        {
            private readonly int _headerPadSize;

            public OversizeHttpResponseServer(int headerPadSize)
            {
                _headerPadSize = headerPadSize;
            }

            protected override void HandleClient(TcpClient client)
            {
                NetworkStream stream = client.GetStream();
                ReadHttpHeadersFromStream(stream);
                byte[] prefix = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\nX-Pad: ");
                byte[] pad = Encoding.ASCII.GetBytes(new string('X', _headerPadSize));
                stream.Write(prefix, 0, prefix.Length);
                stream.Write(pad, 0, pad.Length);
                stream.Flush();
            }
        }

        private sealed class TlsClientHelloInspectorServer : LoopbackTcpMock
        {
            private volatile bool _sawClientHello;
            private volatile bool _offeredModernTls;

            public bool SawClientHello { get { return _sawClientHello; } }
            public bool OfferedModernTls { get { return _offeredModernTls; } }

            protected override void HandleClient(TcpClient client)
            {
                NetworkStream stream = client.GetStream();
                byte[] buf = new byte[512];
                int n = stream.Read(buf, 0, buf.Length);
                if (n >= 11 && buf[0] == 0x16 && buf[5] == 0x01)
                {
                    _sawClientHello = true;
                    // Legacy ClientHello.client_version is TLS 1.2 (0x03, 0x03) whenever TLS 1.2 or 1.3 is enabled
                    if (buf[9] > 0x03 || (buf[9] == 0x03 && buf[10] >= 0x03))
                    {
                        _offeredModernTls = true;
                    }
                }
            }
        }
    }
}
