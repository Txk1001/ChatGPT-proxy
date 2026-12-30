using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ChatGptProxy.Core
{
    public class DetectedProxy
    {
        public DetectedProxy()
        {
            Host = "127.0.0.1";
            ProtocolGuess = "unknown";
            ProcessName = "";
        }

        public string Host { get; set; }
        public int Port { get; set; }
        public string ProtocolGuess { get; set; }
        public string ProcessName { get; set; }
        public int Pid { get; set; }
    }

    public class ConnectivityResult
    {
        public ConnectivityResult()
        {
            ProtocolDetected = "";
            TargetHost = "";
            ErrorMessage = "";
        }

        public bool Success { get; set; }
        public int LatencyMs { get; set; }
        public string ProtocolDetected { get; set; }
        public string TargetHost { get; set; }
        public int TargetPort { get; set; }
        public bool TlsVerified { get; set; }
        public string ErrorMessage { get; set; }
    }

    public static class ProxyScanner
    {
        private static readonly int[] CandidatePorts = new int[]
        {
            7897, 7890, 7891, 10808, 10809, 1080, 1081, 2080, 20171, 20172
        };

        private const int AF_INET = 2;
        private const int AF_INET6 = 23;
        private const int TCP_TABLE_OWNER_PID_LISTENER = 3;
        private const uint MIB_TCP_STATE_LISTEN = 2;

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedTcpTable(
            IntPtr pTcpTable,
            ref int dwOutBufLen,
            [MarshalAs(UnmanagedType.Bool)] bool sort,
            int ipVersion,
            int tblClass,
            uint reserved);

        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_TCPROW_OWNER_PID
        {
            public uint dwState;
            public uint dwLocalAddr;
            public uint dwLocalPort;
            public uint dwRemoteAddr;
            public uint dwRemotePort;
            public uint dwOwningPid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_TCP6ROW_OWNER_PID
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
            public byte[] ucLocalAddr;
            public uint dwLocalScopeId;
            public uint dwLocalPort;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
            public byte[] ucRemoteAddr;
            public uint dwRemoteScopeId;
            public uint dwRemotePort;
            public uint dwState;
            public uint dwOwningPid;
        }

        public static List<DetectedProxy> ScanLocalProxies()
        {
            Dictionary<int, int> portPidMap = GetListeningPortPidMap();
            Task<DetectedProxy>[] tasks = new Task<DetectedProxy>[CandidatePorts.Length];

            for (int i = 0; i < CandidatePorts.Length; i++)
            {
                int port = CandidatePorts[i];
                tasks[i] = Task.Run<DetectedProxy>(delegate
                {
                    return ScanSinglePort("127.0.0.1", port, 450, portPidMap);
                });
            }

            try
            {
                Task.WaitAll(tasks);
            }
            catch (Exception)
            {
            }

            List<DetectedProxy> detected = new List<DetectedProxy>();
            for (int i = 0; i < tasks.Length; i++)
            {
                if (tasks[i].Status == TaskStatus.RanToCompletion && tasks[i].Result != null)
                {
                    detected.Add(tasks[i].Result);
                }
            }

            return detected;
        }

        private static DetectedProxy ScanSinglePort(string host, int port, int timeoutMs, Dictionary<int, int> portPidMap)
        {
            if (!CanTcpConnect(host, port, timeoutMs))
            {
                return null;
            }

            string proto = ProbePortProtocol(host, port, timeoutMs);
            int pid = 0;
            if (portPidMap != null)
            {
                portPidMap.TryGetValue(port, out pid);
            }

            string procName = "";
            if (pid > 0)
            {
                try
                {
                    Process p = Process.GetProcessById(pid);
                    procName = p.ProcessName;
                }
                catch (Exception)
                {
                    procName = "";
                }
            }

            DetectedProxy item = new DetectedProxy();
            item.Host = host;
            item.Port = port;
            item.ProtocolGuess = proto;
            item.Pid = pid;
            item.ProcessName = procName;
            return item;
        }

        public static string ProbePortProtocol(string host, int port, int timeoutMs)
        {
            if (string.IsNullOrWhiteSpace(host))
            {
                host = "127.0.0.1";
            }
            if (timeoutMs <= 0)
            {
                timeoutMs = 500;
            }

            Task<bool> socksTask = Task.Run<bool>(delegate { return ProbeSocks5(host, port, timeoutMs); });
            Task<bool> httpTask = Task.Run<bool>(delegate { return ProbeHttp(host, port, timeoutMs); });

            try
            {
                Task.WaitAll(new Task[] { socksTask, httpTask });
            }
            catch (Exception)
            {
            }

            bool isSocks5 = socksTask.Status == TaskStatus.RanToCompletion && socksTask.Result;
            bool isHttp = httpTask.Status == TaskStatus.RanToCompletion && httpTask.Result;

            if (isSocks5 && isHttp)
            {
                return "mixed";
            }
            if (isSocks5)
            {
                return "socks5";
            }
            if (isHttp)
            {
                return "http";
            }
            return "unknown";
        }

        private static bool CanTcpConnect(string host, int port, int timeoutMs)
        {
            TcpClient client = null;
            try
            {
                client = new TcpClient();
                IAsyncResult ar = client.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(timeoutMs))
                {
                    return false;
                }
                client.EndConnect(ar);
                return client.Connected;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (client != null)
                {
                    try { client.Close(); } catch (Exception) { }
                }
            }
        }

        private static bool ProbeSocks5(string host, int port, int timeoutMs)
        {
            TcpClient client = null;
            try
            {
                client = new TcpClient();
                IAsyncResult ar = client.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(timeoutMs))
                {
                    return false;
                }
                client.EndConnect(ar);
                client.ReceiveTimeout = timeoutMs;
                client.SendTimeout = timeoutMs;

                NetworkStream stream = client.GetStream();
                byte[] greeting = new byte[] { 0x05, 0x01, 0x00 };
                stream.Write(greeting, 0, greeting.Length);
                stream.Flush();

                byte[] reply = new byte[2];
                int read = ReadExactSync(stream, reply, 0, 2);
                if (read < 2)
                {
                    return false;
                }

                return reply[0] == 0x05 && (reply[1] == 0x00 || reply[1] == 0x02 || reply[1] == 0xFF);
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (client != null)
                {
                    try { client.Close(); } catch (Exception) { }
                }
            }
        }

        private static bool ProbeHttp(string host, int port, int timeoutMs)
        {
            TcpClient client = null;
            try
            {
                client = new TcpClient();
                IAsyncResult ar = client.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(timeoutMs))
                {
                    return false;
                }
                client.EndConnect(ar);
                client.ReceiveTimeout = timeoutMs;
                client.SendTimeout = timeoutMs;

                NetworkStream stream = client.GetStream();
                byte[] req = Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: 127.0.0.1\r\nConnection: close\r\n\r\n");
                stream.Write(req, 0, req.Length);
                stream.Flush();

                byte[] prefix = new byte[5];
                int read = ReadExactSync(stream, prefix, 0, 5);
                if (read < 5)
                {
                    return false;
                }
                string s = Encoding.ASCII.GetString(prefix, 0, read);
                return s.StartsWith("HTTP/", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (client != null)
                {
                    try { client.Close(); } catch (Exception) { }
                }
            }
        }

        private static int ReadExactSync(Stream stream, byte[] buffer, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int n = stream.Read(buffer, offset + total, count - total);
                if (n <= 0)
                {
                    break;
                }
                total += n;
            }
            return total;
        }

        private static Dictionary<int, int> GetListeningPortPidMap()
        {
            Dictionary<int, int> map = new Dictionary<int, int>();
            bool ipv4Ok = PopulateTcp4Listeners(map);
            bool ipv6Ok = PopulateTcp6Listeners(map);

            if (!ipv4Ok && !ipv6Ok)
            {
                PopulateFromNetstatFallback(map);
            }
            return map;
        }

        private static bool PopulateTcp4Listeners(Dictionary<int, int> map)
        {
            int bufferSize = 0;
            uint res = GetExtendedTcpTable(IntPtr.Zero, ref bufferSize, true, AF_INET, TCP_TABLE_OWNER_PID_LISTENER, 0);
            if ((res != 0 && res != 122) || bufferSize <= 4)
            {
                return false;
            }

            IntPtr ptr = Marshal.AllocHGlobal(bufferSize);
            try
            {
                res = GetExtendedTcpTable(ptr, ref bufferSize, true, AF_INET, TCP_TABLE_OWNER_PID_LISTENER, 0);
                if (res != 0 || bufferSize < 4)
                {
                    return false;
                }

                int rowCount = Marshal.ReadInt32(ptr);
                int rowSize = Marshal.SizeOf(typeof(MIB_TCPROW_OWNER_PID));
                if (rowCount < 0 || 4L + (long)rowCount * rowSize > bufferSize)
                {
                    return false;
                }
                IntPtr rowPtr = IntPtr.Add(ptr, 4);

                for (int i = 0; i < rowCount; i++)
                {
                    MIB_TCPROW_OWNER_PID row = (MIB_TCPROW_OWNER_PID)Marshal.PtrToStructure(rowPtr, typeof(MIB_TCPROW_OWNER_PID));
                    if (row.dwState == MIB_TCP_STATE_LISTEN)
                    {
                        int port = (int)(((row.dwLocalPort & 0xFF) << 8) | ((row.dwLocalPort >> 8) & 0xFF));
                        int pid = (int)row.dwOwningPid;
                        if (port > 0 && pid > 0 && !map.ContainsKey(port))
                        {
                            map[port] = pid;
                        }
                    }
                    rowPtr = IntPtr.Add(rowPtr, rowSize);
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        private static bool PopulateTcp6Listeners(Dictionary<int, int> map)
        {
            int bufferSize = 0;
            uint res = GetExtendedTcpTable(IntPtr.Zero, ref bufferSize, true, AF_INET6, TCP_TABLE_OWNER_PID_LISTENER, 0);
            if ((res != 0 && res != 122) || bufferSize <= 4)
            {
                return false;
            }

            IntPtr ptr = Marshal.AllocHGlobal(bufferSize);
            try
            {
                res = GetExtendedTcpTable(ptr, ref bufferSize, true, AF_INET6, TCP_TABLE_OWNER_PID_LISTENER, 0);
                if (res != 0 || bufferSize < 4)
                {
                    return false;
                }

                int rowCount = Marshal.ReadInt32(ptr);
                int rowSize = Marshal.SizeOf(typeof(MIB_TCP6ROW_OWNER_PID));
                if (rowCount < 0 || 4L + (long)rowCount * rowSize > bufferSize)
                {
                    return false;
                }
                IntPtr rowPtr = IntPtr.Add(ptr, 4);

                for (int i = 0; i < rowCount; i++)
                {
                    MIB_TCP6ROW_OWNER_PID row = (MIB_TCP6ROW_OWNER_PID)Marshal.PtrToStructure(rowPtr, typeof(MIB_TCP6ROW_OWNER_PID));
                    if (row.dwState == MIB_TCP_STATE_LISTEN)
                    {
                        int port = (int)(((row.dwLocalPort & 0xFF) << 8) | ((row.dwLocalPort >> 8) & 0xFF));
                        int pid = (int)row.dwOwningPid;
                        if (port > 0 && pid > 0 && !map.ContainsKey(port))
                        {
                            map[port] = pid;
                        }
                    }
                    rowPtr = IntPtr.Add(rowPtr, rowSize);
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        private static void PopulateFromNetstatFallback(Dictionary<int, int> map)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("netstat", "-ano -p tcp");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;

                using (Process proc = Process.Start(psi))
                {
                    string output = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(2000);
                    string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string trimmed = lines[i].Trim();
                        if (!trimmed.StartsWith("TCP", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        string[] parts = trimmed.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length < 5)
                        {
                            continue;
                        }
                        if (!string.Equals(parts[3], "LISTENING", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        int colonIdx = parts[1].LastIndexOf(':');
                        int port;
                        int pid;
                        if (colonIdx > 0 &&
                            int.TryParse(parts[1].Substring(colonIdx + 1), out port) &&
                            int.TryParse(parts[4], out pid))
                        {
                            if (port > 0 && pid > 0 && !map.ContainsKey(port))
                            {
                                map[port] = pid;
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }

    public static class ConnectivityTester
    {
        private const SslProtocols Tls13Protocol = (SslProtocols)12288;
        private const SslProtocols PreferredTlsProtocols = Tls13Protocol | SslProtocols.Tls12;
        private static volatile bool _tls13ProbeUnsupported;

        private class TlsAttemptOutcome
        {
            public bool Success;
            public bool TlsAttempted;
            public bool TlsVerified;
            public Exception Error;
        }

        public static ConnectivityResult TestUpstream(
            ProxySettings settings,
            string targetHost,
            int targetPort,
            int timeoutMs)
        {
            return TestUpstream(settings, targetHost, targetPort, timeoutMs, true);
        }

        public static ConnectivityResult TestUpstream(
            ProxySettings settings,
            string targetHost,
            int targetPort,
            int timeoutMs,
            bool performTlsHandshake)
        {
            return TestUpstreamAsync(settings, targetHost, targetPort, timeoutMs, performTlsHandshake)
                .GetAwaiter()
                .GetResult();
        }

        public static Task<ConnectivityResult> TestUpstreamAsync(
            ProxySettings settings,
            string targetHost,
            int targetPort,
            int timeoutMs)
        {
            return TestUpstreamAsync(settings, targetHost, targetPort, timeoutMs, true);
        }

        public static async Task<ConnectivityResult> TestUpstreamAsync(
            ProxySettings settings,
            string targetHost,
            int targetPort,
            int timeoutMs,
            bool performTlsHandshake)
        {
            ConnectivityResult result = new ConnectivityResult();
            string host = string.IsNullOrWhiteSpace(targetHost) ? "chatgpt.com" : targetHost.Trim();
            int port = targetPort <= 0 ? 443 : targetPort;
            int effectiveTimeout = timeoutMs <= 0 ? 8000 : timeoutMs;

            result.TargetHost = host;
            result.TargetPort = port;
            result.ProtocolDetected = "unknown";

            if (settings == null)
            {
                result.ErrorMessage = "ProxySettings is null.";
                return result;
            }

            string mode = (!settings.enabled || string.Equals(settings.type, "direct", StringComparison.OrdinalIgnoreCase))
                ? "direct"
                : (string.Equals(settings.type, "socks5", StringComparison.OrdinalIgnoreCase) ? "socks5" : "http");

            result.ProtocolDetected = mode;

            if (mode != "direct")
            {
                if (string.IsNullOrWhiteSpace(settings.host))
                {
                    result.ErrorMessage = "Proxy host is empty.";
                    return result;
                }
                if (settings.port < 1 || settings.port > 65535)
                {
                    result.ErrorMessage = "Proxy port is out of range: " + settings.port;
                    return result;
                }
            }

            Stopwatch sw = Stopwatch.StartNew();
            CancellationTokenSource cts = null;

            try
            {
                cts = new CancellationTokenSource(effectiveTimeout);
                SslProtocols initialProtocols = (!performTlsHandshake || _tls13ProbeUnsupported)
                    ? SslProtocols.Tls12
                    : PreferredTlsProtocols;

                TlsAttemptOutcome outcome = await TestSingleAttemptAsync(
                    settings, mode, host, port, performTlsHandshake, initialProtocols, cts.Token).ConfigureAwait(false);

                bool cacheGlobalUnsupported;
                if (!outcome.Success &&
                    performTlsHandshake &&
                    outcome.TlsAttempted &&
                    initialProtocols == PreferredTlsProtocols &&
                    !cts.IsCancellationRequested &&
                    IsTls13DowngradeCandidate(outcome.Error, out cacheGlobalUnsupported))
                {
                    if (cacheGlobalUnsupported)
                    {
                        _tls13ProbeUnsupported = true;
                    }
                    AppLogger.Info("ProxyNetwork", string.Format(
                        "TLS 1.3 握手不可用 ({0})，正在新建连接并降级重试 TLS 1.2。",
                        outcome.Error != null ? outcome.Error.Message : "unsupported"));

                    outcome = await TestSingleAttemptAsync(
                        settings, mode, host, port, true, SslProtocols.Tls12, cts.Token).ConfigureAwait(false);
                }

                sw.Stop();
                if (outcome.Success)
                {
                    result.Success = true;
                    result.TlsVerified = outcome.TlsVerified;
                    result.LatencyMs = (int)Math.Max(1, sw.ElapsedMilliseconds);
                    return result;
                }

                result.Success = false;
                result.LatencyMs = (int)sw.ElapsedMilliseconds;
                if (cts.IsCancellationRequested || outcome.Error is OperationCanceledException)
                {
                    result.ErrorMessage = string.Format("Connection timed out after {0} ms ({1}).", effectiveTimeout, mode);
                }
                else
                {
                    AuthenticationException authEx = outcome.Error as AuthenticationException;
                    if (authEx != null)
                    {
                        string inner = authEx.InnerException != null ? (" (" + authEx.InnerException.Message + ")") : "";
                        result.ErrorMessage = "TLS handshake failed: " + authEx.Message + inner;
                    }
                    else
                    {
                        result.ErrorMessage = outcome.Error != null ? outcome.Error.Message : "Unknown connectivity error.";
                    }
                }
                return result;
            }
            catch (OperationCanceledException)
            {
                sw.Stop();
                result.Success = false;
                result.LatencyMs = (int)sw.ElapsedMilliseconds;
                result.ErrorMessage = string.Format("Connection timed out after {0} ms ({1}).", effectiveTimeout, mode);
                return result;
            }
            catch (Exception ex)
            {
                sw.Stop();
                result.Success = false;
                result.LatencyMs = (int)sw.ElapsedMilliseconds;
                if (cts != null && cts.IsCancellationRequested)
                {
                    result.ErrorMessage = string.Format("Connection timed out after {0} ms ({1}).", effectiveTimeout, mode);
                }
                else
                {
                    result.ErrorMessage = ex.Message;
                }
                return result;
            }
            finally
            {
                if (cts != null)
                {
                    try { cts.Dispose(); } catch (Exception) { }
                }
            }
        }

        private static async Task<TlsAttemptOutcome> TestSingleAttemptAsync(
            ProxySettings settings,
            string mode,
            string host,
            int port,
            bool performTlsHandshake,
            SslProtocols tlsProtocols,
            CancellationToken token)
        {
            TlsAttemptOutcome outcome = new TlsAttemptOutcome();
            TcpClient tcp = new TcpClient();
            SslStream ssl = null;

            try
            {
                using (token.Register(delegate
                {
                    try { tcp.Close(); } catch (Exception) { }
                }))
                {
                    string connectHost = mode == "direct" ? host : settings.host;
                    int connectPort = mode == "direct" ? port : settings.port;

                    await ConnectWithTimeoutAsync(tcp, connectHost, connectPort, token).ConfigureAwait(false);

                    NetworkStream netStream = tcp.GetStream();
                    if (mode == "http")
                    {
                        await PerformHttpConnectAsync(netStream, host, port, settings.username, settings.password, token).ConfigureAwait(false);
                    }
                    else if (mode == "socks5")
                    {
                        await PerformSocks5ConnectAsync(netStream, host, port, settings.username, settings.password, token).ConfigureAwait(false);
                    }

                    if (performTlsHandshake)
                    {
                        ssl = new SslStream(netStream, false);
                        outcome.TlsAttempted = true;
                        await ssl.AuthenticateAsClientAsync(host, null, tlsProtocols, false).ConfigureAwait(false);
                        outcome.TlsVerified = true;
                    }
                }

                outcome.Success = true;
                return outcome;
            }
            catch (Exception ex)
            {
                outcome.Success = false;
                outcome.Error = ex;
                return outcome;
            }
            finally
            {
                if (ssl != null)
                {
                    try { ssl.Dispose(); } catch (Exception) { }
                }
                try { tcp.Close(); } catch (Exception) { }
            }
        }

        private static bool IsTls13DowngradeCandidate(Exception ex, out bool cacheGlobalUnsupported)
        {
            cacheGlobalUnsupported = false;
            if (ex == null || ex is OperationCanceledException)
            {
                return false;
            }

            Exception curr = ex;
            while (curr != null)
            {
                if (curr is ArgumentException || curr is NotSupportedException)
                {
                    cacheGlobalUnsupported = true;
                    return true;
                }

                if (!(curr is SocketException))
                {
                    Win32Exception wex = curr as Win32Exception;
                    if (wex != null)
                    {
                        int code = wex.NativeErrorCode;
                        if (code == unchecked((int)0x80090302) ||
                            code == 50 ||
                            code == 87)
                        {
                            cacheGlobalUnsupported = true;
                            return true;
                        }
                        if (code == unchecked((int)0x80090331))
                        {
                            return true;
                        }
                    }
                }

                string msg = curr.Message ?? "";
                if (msg.IndexOf("not supported", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    msg.IndexOf("unsupported", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    msg.IndexOf("不支持请求的", StringComparison.Ordinal) >= 0 ||
                    msg.IndexOf("不支持安全协议", StringComparison.Ordinal) >= 0)
                {
                    cacheGlobalUnsupported = true;
                    return true;
                }

                curr = curr.InnerException;
            }

            return false;
        }

        internal static async Task ConnectWithTimeoutAsync(TcpClient tcp, string host, int port, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Task connectTask = tcp.ConnectAsync(host, port);
            TaskCompletionSource<bool> cancelTcs = new TaskCompletionSource<bool>();
            using (token.Register(delegate { cancelTcs.TrySetResult(true); }))
            {
                Task completed = await Task.WhenAny(connectTask, cancelTcs.Task).ConfigureAwait(false);
                if (completed != connectTask)
                {
                    ObserveFault(connectTask);
                    throw new OperationCanceledException("Connect timed out.");
                }
            }
            await connectTask.ConfigureAwait(false);
        }

        internal static async Task PerformHttpConnectAsync(
            Stream stream,
            string targetHost,
            int targetPort,
            string username,
            string password,
            CancellationToken token)
        {
            string formattedHost = FormatAuthorityHost(targetHost);
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat("CONNECT {0}:{1} HTTP/1.1\r\n", formattedHost, targetPort);
            sb.AppendFormat("Host: {0}:{1}\r\n", formattedHost, targetPort);
            sb.Append("Proxy-Connection: Keep-Alive\r\n");

            if (!string.IsNullOrEmpty(username))
            {
                string rawCreds = username + ":" + (password == null ? "" : password);
                string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(rawCreds));
                sb.AppendFormat("Proxy-Authorization: Basic {0}\r\n", b64);
            }
            sb.Append("\r\n");

            byte[] reqBytes = Encoding.ASCII.GetBytes(sb.ToString());
            await stream.WriteAsync(reqBytes, 0, reqBytes.Length, token).ConfigureAwait(false);
            await stream.FlushAsync(token).ConfigureAwait(false);

            string headers = await ReadHttpHeadersExactAsync(stream, 16384, token).ConfigureAwait(false);
            int lineEnd = headers.IndexOf("\r\n", StringComparison.Ordinal);
            string statusLine = lineEnd > 0 ? headers.Substring(0, lineEnd) : headers.Trim();
            string[] parts = statusLine.Split(new char[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries);
            int statusCode;
            if (parts.Length < 2 || !parts[0].StartsWith("HTTP/", StringComparison.OrdinalIgnoreCase) || !int.TryParse(parts[1], out statusCode))
            {
                throw new IOException("Invalid HTTP proxy CONNECT response: " + statusLine);
            }

            if (statusCode == 407)
            {
                throw new IOException("HTTP proxy authentication failed or required (407).");
            }
            if (statusCode < 200 || statusCode >= 300)
            {
                throw new IOException("HTTP proxy CONNECT failed: " + statusLine);
            }
        }

        internal static async Task PerformSocks5ConnectAsync(
            Stream stream,
            string targetHost,
            int targetPort,
            string username,
            string password,
            CancellationToken token)
        {
            bool hasCreds = !string.IsNullOrEmpty(username);
            byte[] greeting = hasCreds
                ? new byte[] { 0x05, 0x02, 0x00, 0x02 }
                : new byte[] { 0x05, 0x01, 0x00 };

            await stream.WriteAsync(greeting, 0, greeting.Length, token).ConfigureAwait(false);
            await stream.FlushAsync(token).ConfigureAwait(false);

            byte[] methodReply = new byte[2];
            await ReadExactAsync(stream, methodReply, 0, 2, token).ConfigureAwait(false);
            if (methodReply[0] != 0x05)
            {
                throw new IOException("Invalid SOCKS5 version in handshake: " + methodReply[0]);
            }

            if (methodReply[1] == 0xFF)
            {
                throw new IOException("SOCKS5 proxy rejected all offered authentication methods.");
            }
            else if (methodReply[1] == 0x02)
            {
                if (!hasCreds)
                {
                    throw new IOException("SOCKS5 proxy requires username/password authentication (RFC 1929).");
                }
                byte[] userBytes = Encoding.UTF8.GetBytes(username);
                byte[] passBytes = Encoding.UTF8.GetBytes(password == null ? "" : password);
                if (userBytes.Length > 255 || passBytes.Length > 255)
                {
                    throw new ArgumentException("SOCKS5 username/password exceeds 255 bytes.");
                }

                byte[] authPacket = new byte[3 + userBytes.Length + passBytes.Length];
                authPacket[0] = 0x01;
                authPacket[1] = (byte)userBytes.Length;
                Buffer.BlockCopy(userBytes, 0, authPacket, 2, userBytes.Length);
                authPacket[2 + userBytes.Length] = (byte)passBytes.Length;
                Buffer.BlockCopy(passBytes, 0, authPacket, 3 + userBytes.Length, passBytes.Length);

                await stream.WriteAsync(authPacket, 0, authPacket.Length, token).ConfigureAwait(false);
                await stream.FlushAsync(token).ConfigureAwait(false);

                byte[] authReply = new byte[2];
                await ReadExactAsync(stream, authReply, 0, 2, token).ConfigureAwait(false);
                if (authReply[1] != 0x00)
                {
                    throw new IOException("SOCKS5 authentication failed (RFC 1929 status=" + authReply[1] + ").");
                }
            }
            else if (methodReply[1] != 0x00)
            {
                throw new IOException("Unsupported SOCKS5 authentication method selected: " + methodReply[1]);
            }

            List<byte> req = new List<byte>(32);
            req.Add(0x05);
            req.Add(0x01); // CONNECT
            req.Add(0x00); // RSV

            IPAddress ip;
            if (IPAddress.TryParse(targetHost, out ip))
            {
                byte[] ipBytes = ip.GetAddressBytes();
                if (ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    req.Add(0x01);
                    req.AddRange(ipBytes);
                }
                else
                {
                    req.Add(0x04);
                    req.AddRange(ipBytes);
                }
            }
            else
            {
                byte[] hostBytes = Encoding.UTF8.GetBytes(targetHost);
                if (hostBytes.Length == 0 || hostBytes.Length > 255)
                {
                    throw new ArgumentException("Invalid SOCKS5 target host length: " + targetHost);
                }
                req.Add(0x03);
                req.Add((byte)hostBytes.Length);
                req.AddRange(hostBytes);
            }

            req.Add((byte)((targetPort >> 8) & 0xFF));
            req.Add((byte)(targetPort & 0xFF));

            byte[] reqBytes = req.ToArray();
            await stream.WriteAsync(reqBytes, 0, reqBytes.Length, token).ConfigureAwait(false);
            await stream.FlushAsync(token).ConfigureAwait(false);

            byte[] replyHead = new byte[4];
            await ReadExactAsync(stream, replyHead, 0, 4, token).ConfigureAwait(false);
            if (replyHead[0] != 0x05)
            {
                throw new IOException("Invalid SOCKS5 version in CONNECT reply: " + replyHead[0]);
            }

            byte atyp = replyHead[3];
            int extraLen = 0;
            if (atyp == 0x01)
            {
                extraLen = 4 + 2;
            }
            else if (atyp == 0x04)
            {
                extraLen = 16 + 2;
            }
            else if (atyp == 0x03)
            {
                byte[] lenBuf = new byte[1];
                await ReadExactAsync(stream, lenBuf, 0, 1, token).ConfigureAwait(false);
                extraLen = lenBuf[0] + 2;
            }
            else
            {
                throw new IOException("Unknown SOCKS5 address type in reply: " + atyp);
            }

            byte[] discard = new byte[extraLen];
            await ReadExactAsync(stream, discard, 0, extraLen, token).ConfigureAwait(false);

            if (replyHead[1] != 0x00)
            {
                throw new IOException(DescribeSocks5Error(replyHead[1]));
            }
        }

        private static string DescribeSocks5Error(byte code)
        {
            switch (code)
            {
                case 0x01: return "SOCKS5 general failure (0x01)";
                case 0x02: return "SOCKS5 connection not allowed by ruleset (0x02)";
                case 0x03: return "SOCKS5 network unreachable (0x03)";
                case 0x04: return "SOCKS5 host unreachable (0x04)";
                case 0x05: return "SOCKS5 connection refused (0x05)";
                case 0x06: return "SOCKS5 TTL expired (0x06)";
                case 0x07: return "SOCKS5 command not supported (0x07)";
                case 0x08: return "SOCKS5 address type not supported (0x08)";
                default: return string.Format("SOCKS5 connect error (0x{0:X2})", code);
            }
        }

        private static async Task<string> ReadHttpHeadersExactAsync(Stream stream, int maxBytes, CancellationToken token)
        {
            byte[] oneByte = new byte[1];
            MemoryStream ms = new MemoryStream();
            int matchState = 0;
            bool foundTerminator = false;

            while (ms.Length < maxBytes)
            {
                int n = await stream.ReadAsync(oneByte, 0, 1, token).ConfigureAwait(false);
                if (n <= 0)
                {
                    throw new EndOfStreamException("Unexpected EOF while reading HTTP CONNECT response.");
                }

                byte b = oneByte[0];
                ms.WriteByte(b);

                if (b == '\r')
                {
                    matchState = (matchState == 2) ? 3 : 1;
                }
                else if (b == '\n')
                {
                    if (matchState == 1)
                    {
                        matchState = 2;
                    }
                    else if (matchState == 3)
                    {
                        foundTerminator = true;
                        break;
                    }
                    else
                    {
                        matchState = 0;
                    }
                }
                else
                {
                    matchState = 0;
                }
            }

            if (!foundTerminator)
            {
                throw new IOException(string.Format("HTTP proxy CONNECT response headers exceeded {0} bytes without terminator.", maxBytes));
            }

            return Encoding.ASCII.GetString(ms.ToArray());
        }

        internal static async Task ReadExactAsync(Stream stream, byte[] buffer, int offset, int count, CancellationToken token)
        {
            int total = 0;
            while (total < count)
            {
                int n = await stream.ReadAsync(buffer, offset + total, count - total, token).ConfigureAwait(false);
                if (n <= 0)
                {
                    throw new EndOfStreamException("Unexpected EOF while reading from stream.");
                }
                total += n;
            }
        }

        internal static string FormatAuthorityHost(string host)
        {
            if (host != null && host.IndexOf(':') >= 0 && !host.StartsWith("[", StringComparison.Ordinal))
            {
                return "[" + host + "]";
            }
            return host;
        }

        private static void ObserveFault(Task task)
        {
            if (task == null)
            {
                return;
            }
            task.ContinueWith(
                delegate(Task t) { Exception ignored = t.Exception; },
                TaskContinuationOptions.OnlyOnFaulted);
        }
    }
}
