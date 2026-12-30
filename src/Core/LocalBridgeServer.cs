using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ChatGptProxy.Core
{
    public class BridgeStats
    {
        public BridgeStats()
        {
            CircuitBreakReason = "";
        }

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
        public BridgeConnectionEvent()
        {
            Timestamp = "";
            ClientProtocol = "";
            TargetHost = "";
            Status = "";
            Error = "";
        }

        public string Timestamp { get; set; }
        public string ClientProtocol { get; set; }
        public string TargetHost { get; set; }
        public int TargetPort { get; set; }
        public string Status { get; set; }
        public int LatencyMs { get; set; }
        public string Error { get; set; }
    }

    public class LocalBridgeServer : IDisposable
    {
        private class UpstreamSnapshot
        {
            public bool Enabled;
            public string Type;
            public string Host;
            public int Port;
            public string Username;
            public string Password;
            public bool KillSwitch;
            public bool CircuitBroken;
            public string CircuitBreakReason;
            public int BridgeListenPort;
        }

        private class ClientWorkItem
        {
            public ClientWorkItem(TcpClient client, long generation)
            {
                Client = client;
                Generation = generation;
            }

            public TcpClient Client;
            public long Generation;
        }

        private readonly object _stateLock = new object();
        private readonly HashSet<TcpClient> _activeClients = new HashSet<TcpClient>();

        private TcpListener _listener;
        private Thread _acceptThread;
        private volatile bool _isRunning;
        private int _listenPort;
        private long _generation;

        private ProxySettings _upstream;
        private bool _killSwitch;
        private bool _manualCircuitBroken;
        private string _manualCircuitReason;

        private long _activeConnections;
        private long _totalConnections;
        private long _failedConnections;
        private long _blockedByKillSwitch;
        private long _bytesSent;
        private long _bytesReceived;

        public LocalBridgeServer()
            : this(new ProxySettings(), false)
        {
        }

        public LocalBridgeServer(ProxyConfig config)
        {
            ProxyConfig effective = config == null ? new ProxyConfig() : config;
            effective.Normalize();
            _upstream = CloneProxySettings(effective.proxy);
            _killSwitch = effective.guard != null && effective.guard.kill_switch;
            _manualCircuitBroken = false;
            _manualCircuitReason = "";
        }

        public LocalBridgeServer(ProxySettings upstream, bool killSwitch)
        {
            _upstream = CloneProxySettings(upstream);
            _killSwitch = killSwitch;
            _manualCircuitBroken = false;
            _manualCircuitReason = "";
        }

        public event Action<BridgeConnectionEvent> OnConnectionEvent;

        public int ListenPort
        {
            get
            {
                lock (_stateLock)
                {
                    return _listenPort;
                }
            }
        }

        public bool IsRunning
        {
            get { return _isRunning; }
        }

        public void UpdateConfig(ProxyConfig config)
        {
            if (config == null)
            {
                return;
            }
            config.Normalize();
            UpdateUpstream(config.proxy, config.guard != null && config.guard.kill_switch);
        }

        public void UpdateUpstream(ProxySettings upstream, bool killSwitch)
        {
            string logType;
            string logHost;
            int logPort;
            bool logEnabled;
            bool logKillSwitch;

            lock (_stateLock)
            {
                _upstream = CloneProxySettings(upstream);
                _killSwitch = killSwitch;
                logType = _upstream.type;
                logHost = _upstream.host;
                logPort = _upstream.port;
                logEnabled = _upstream.enabled;
                logKillSwitch = _killSwitch;
            }
            AppLogger.Info("Bridge", string.Format(
                "已更新桥接上游配置: {0}://{1}:{2} enabled={3} kill_switch={4}",
                logType, logHost, logPort, logEnabled, logKillSwitch));
        }

        public void SetKillSwitch(bool enabled)
        {
            lock (_stateLock)
            {
                _killSwitch = enabled;
                if (!enabled)
                {
                    _manualCircuitBroken = false;
                    _manualCircuitReason = "";
                }
            }
        }

        public void SetCircuitBroken(bool broken, string reason)
        {
            string effectiveReason;
            lock (_stateLock)
            {
                _manualCircuitBroken = broken;
                _manualCircuitReason = broken ? (string.IsNullOrEmpty(reason) ? "Circuit breaker tripped." : reason) : "";
                effectiveReason = _manualCircuitReason;
            }
            if (broken)
            {
                AppLogger.Warn("Bridge", "Kill Switch 熔断已触发: " + effectiveReason);
            }
            else
            {
                AppLogger.Info("Bridge", "Kill Switch 熔断已解除");
            }
        }

        public void Start()
        {
            Start("127.0.0.1", 0);
        }

        public void Start(int bindPort)
        {
            Start("127.0.0.1", bindPort);
        }

        public void Start(string bindHost, int bindPort)
        {
            int assignedPort;
            string hostDisplay = string.IsNullOrWhiteSpace(bindHost) ? "127.0.0.1" : bindHost.Trim();

            lock (_stateLock)
            {
                if (_isRunning)
                {
                    StopInternal();
                }

                IPAddress ip = ParseBindAddress(bindHost);
                TcpListener listener = new TcpListener(ip, bindPort);
                listener.Start(128);

                long gen = Interlocked.Increment(ref _generation);
                _listener = listener;
                _listenPort = ((IPEndPoint)listener.LocalEndpoint).Port;
                assignedPort = _listenPort;
                _isRunning = true;

                Interlocked.Exchange(ref _activeConnections, 0);
                Interlocked.Exchange(ref _totalConnections, 0);
                Interlocked.Exchange(ref _failedConnections, 0);
                Interlocked.Exchange(ref _blockedByKillSwitch, 0);
                Interlocked.Exchange(ref _bytesSent, 0);
                Interlocked.Exchange(ref _bytesReceived, 0);

                _acceptThread = new Thread(AcceptLoop);
                _acceptThread.IsBackground = true;
                _acceptThread.Name = "LocalBridgeAccept";
                _acceptThread.Start(gen);
            }

            AppLogger.Info("Bridge", string.Format("本地透明桥接已启动: {0}:{1}", hostDisplay, assignedPort));
        }

        public void Stop()
        {
            Thread acceptThreadToJoin = null;
            lock (_stateLock)
            {
                acceptThreadToJoin = _acceptThread;
                StopInternal();
            }

            if (acceptThreadToJoin != null && acceptThreadToJoin != Thread.CurrentThread)
            {
                try
                {
                    acceptThreadToJoin.Join(1000);
                }
                catch (Exception)
                {
                }
            }

            AppLogger.Info("Bridge", "本地透明桥接已停止。");
        }

        public void Dispose()
        {
            Stop();
        }

        public BridgeStats GetStats()
        {
            UpstreamSnapshot snap = GetSnapshot();
            BridgeStats stats = new BridgeStats();
            stats.IsRunning = _isRunning;
            stats.ListenPort = snap.BridgeListenPort;
            stats.ActiveConnections = Math.Max(0, Interlocked.Read(ref _activeConnections));
            stats.TotalConnections = Interlocked.Read(ref _totalConnections);
            stats.FailedConnections = Interlocked.Read(ref _failedConnections);
            stats.BlockedByKillSwitch = Interlocked.Read(ref _blockedByKillSwitch);
            stats.BytesSent = Interlocked.Read(ref _bytesSent);
            stats.BytesReceived = Interlocked.Read(ref _bytesReceived);
            stats.IsCircuitBroken = snap.CircuitBroken;
            stats.CircuitBreakReason = snap.CircuitBreakReason;
            return stats;
        }

        private void StopInternal()
        {
            _isRunning = false;
            if (_listener != null)
            {
                try
                {
                    _listener.Stop();
                }
                catch (Exception)
                {
                }
                _listener = null;
            }

            List<TcpClient> clientsCopy;
            lock (_activeClients)
            {
                clientsCopy = new List<TcpClient>(_activeClients);
                _activeClients.Clear();
            }

            for (int i = 0; i < clientsCopy.Count; i++)
            {
                try
                {
                    clientsCopy[i].Close();
                }
                catch (Exception)
                {
                }
            }
        }

        private UpstreamSnapshot GetSnapshot()
        {
            lock (_stateLock)
            {
                UpstreamSnapshot s = new UpstreamSnapshot();
                ProxySettings u = _upstream ?? new ProxySettings();
                s.Enabled = u.enabled;
                s.Type = string.IsNullOrWhiteSpace(u.type) ? "http" : u.type.Trim().ToLowerInvariant();
                s.Host = string.IsNullOrWhiteSpace(u.host) ? "127.0.0.1" : u.host.Trim();
                s.Port = u.port;
                s.Username = u.username ?? "";
                s.Password = u.password ?? "";
                s.KillSwitch = _killSwitch;
                s.BridgeListenPort = _listenPort;

                bool upstreamDisabledOrDirect = !s.Enabled || s.Type == "direct";
                if (_manualCircuitBroken)
                {
                    s.CircuitBroken = true;
                    s.CircuitBreakReason = _manualCircuitReason;
                }
                else if (s.KillSwitch && upstreamDisabledOrDirect)
                {
                    s.CircuitBroken = true;
                    s.CircuitBreakReason = "Kill Switch active: upstream proxy is disabled or direct mode is blocked.";
                }
                else
                {
                    s.CircuitBroken = false;
                    s.CircuitBreakReason = "";
                }
                return s;
            }
        }

        private void AcceptLoop(object genObj)
        {
            long myGen = (long)genObj;
            while (_isRunning && Interlocked.Read(ref _generation) == myGen)
            {
                TcpListener listener = _listener;
                if (listener == null)
                {
                    break;
                }

                try
                {
                    TcpClient client = listener.AcceptTcpClient();
                    if (!_isRunning || Interlocked.Read(ref _generation) != myGen)
                    {
                        try { client.Close(); } catch (Exception) { }
                        break;
                    }
                    RegisterClient(client);
                    Thread clientThread = new Thread(HandleClientWorkItem);
                    clientThread.IsBackground = true;
                    clientThread.Name = "LocalBridgeClient";
                    clientThread.Start(new ClientWorkItem(client, myGen));
                }
                catch (SocketException)
                {
                    if (!_isRunning || Interlocked.Read(ref _generation) != myGen)
                    {
                        break;
                    }
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (_isRunning && Interlocked.Read(ref _generation) == myGen)
                    {
                        AppLogger.Warn("Bridge", "AcceptLoop 异常: " + ex.Message);
                    }
                }
            }
        }

        private void HandleClientWorkItem(object state)
        {
            ClientWorkItem item = (ClientWorkItem)state;
            TcpClient client = item.Client;
            long connGen = item.Generation;

            if (!_isRunning || Interlocked.Read(ref _generation) != connGen)
            {
                UnregisterAndCloseClient(client);
                return;
            }

            Interlocked.Increment(ref _totalConnections);
            Interlocked.Increment(ref _activeConnections);

            try
            {
                client.NoDelay = true;
                client.ReceiveTimeout = 15000;
                client.SendTimeout = 15000;

                NetworkStream clientStream = client.GetStream();
                int firstByte = clientStream.ReadByte();
                if (firstByte < 0)
                {
                    return;
                }

                if (firstByte == 0x05)
                {
                    HandleSocks5Inbound(client, clientStream);
                }
                else if (IsAsciiLetter(firstByte))
                {
                    HandleHttpInbound(client, clientStream, (byte)firstByte);
                }
                else
                {
                    Interlocked.Increment(ref _failedConnections);
                    EmitEvent("UNKNOWN", "", 0, "FAILED", 0, string.Format("Unsupported protocol first byte: 0x{0:X2}", firstByte));
                }
            }
            catch (Exception ex)
            {
                if (_isRunning && Interlocked.Read(ref _generation) == connGen)
                {
                    Interlocked.Increment(ref _failedConnections);
                    AppLogger.Warn("Bridge", "处理客户端连接异常: " + ex.Message);
                }
            }
            finally
            {
                if (Interlocked.Read(ref _generation) == connGen)
                {
                    Interlocked.Decrement(ref _activeConnections);
                }
                UnregisterAndCloseClient(client);
            }
        }

        private void HandleSocks5Inbound(TcpClient client, NetworkStream clientStream)
        {
            int nMethods = clientStream.ReadByte();
            if (nMethods <= 0)
            {
                return;
            }

            byte[] methods = new byte[nMethods];
            if (!ReadExactSync(clientStream, methods, 0, nMethods))
            {
                return;
            }

            bool supportsNoAuth = false;
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i] == 0x00)
                {
                    supportsNoAuth = true;
                    break;
                }
            }

            if (!supportsNoAuth)
            {
                byte[] reject = new byte[] { 0x05, 0xFF };
                clientStream.Write(reject, 0, 2);
                clientStream.Flush();
                return;
            }

            byte[] acceptMethod = new byte[] { 0x05, 0x00 };
            clientStream.Write(acceptMethod, 0, 2);
            clientStream.Flush();

            byte[] reqHead = new byte[4];
            if (!ReadExactSync(clientStream, reqHead, 0, 4))
            {
                return;
            }

            if (reqHead[0] != 0x05)
            {
                return;
            }

            if (reqHead[1] != 0x01)
            {
                SendSocks5Reply(clientStream, 0x07);
                Interlocked.Increment(ref _failedConnections);
                EmitEvent("SOCKS5", "", 0, "FAILED", 0, "Unsupported SOCKS5 command: " + reqHead[1]);
                return;
            }

            string targetHost = "";
            byte atyp = reqHead[3];
            if (atyp == 0x01)
            {
                byte[] addr = new byte[4];
                if (!ReadExactSync(clientStream, addr, 0, 4))
                {
                    return;
                }
                targetHost = new IPAddress(addr).ToString();
            }
            else if (atyp == 0x03)
            {
                int len = clientStream.ReadByte();
                if (len <= 0)
                {
                    SendSocks5Reply(clientStream, 0x01);
                    return;
                }
                byte[] domainBytes = new byte[len];
                if (!ReadExactSync(clientStream, domainBytes, 0, len))
                {
                    return;
                }
                targetHost = Encoding.UTF8.GetString(domainBytes);
            }
            else if (atyp == 0x04)
            {
                byte[] addr = new byte[16];
                if (!ReadExactSync(clientStream, addr, 0, 16))
                {
                    return;
                }
                targetHost = new IPAddress(addr).ToString();
            }
            else
            {
                SendSocks5Reply(clientStream, 0x08);
                Interlocked.Increment(ref _failedConnections);
                EmitEvent("SOCKS5", "", 0, "FAILED", 0, "Unsupported SOCKS5 address type: " + atyp);
                return;
            }

            byte[] portBytes = new byte[2];
            if (!ReadExactSync(clientStream, portBytes, 0, 2))
            {
                return;
            }
            int targetPort = (portBytes[0] << 8) | portBytes[1];
            if (targetPort < 1 || targetPort > 65535 || string.IsNullOrWhiteSpace(targetHost))
            {
                SendSocks5Reply(clientStream, 0x01);
                Interlocked.Increment(ref _failedConnections);
                EmitEvent("SOCKS5", targetHost, targetPort, "FAILED", 0, "Invalid SOCKS5 target host or port: " + targetPort);
                return;
            }

            UpstreamSnapshot snap = GetSnapshot();
            if (snap.CircuitBroken)
            {
                SendSocks5Reply(clientStream, 0x01);
                Interlocked.Increment(ref _blockedByKillSwitch);
                EmitEvent("SOCKS5", targetHost, targetPort, "KILL_SWITCH_BLOCKED", 0, snap.CircuitBreakReason);
                return;
            }

            if (IsSelfLoopTarget(snap))
            {
                string loopErr = string.Format("Upstream proxy ({0}:{1}) points to local bridge port {2} (self-loop rejected).", snap.Host, snap.Port, snap.BridgeListenPort);
                SendSocks5Reply(clientStream, 0x01);
                Interlocked.Increment(ref _failedConnections);
                EmitEvent("SOCKS5", targetHost, targetPort, "FAILED", 0, loopErr);
                return;
            }

            Stopwatch sw = Stopwatch.StartNew();
            TcpClient upstreamClient = null;
            try
            {
                upstreamClient = OpenUpstreamTunnel(snap, targetHost, targetPort, 10000);
                sw.Stop();
            }
            catch (Exception ex)
            {
                sw.Stop();
                if (snap.KillSwitch)
                {
                    SendSocks5Reply(clientStream, 0x01);
                    Interlocked.Increment(ref _blockedByKillSwitch);
                    EmitEvent("SOCKS5", targetHost, targetPort, "KILL_SWITCH_BLOCKED", (int)sw.ElapsedMilliseconds, "Kill Switch prevented direct fallback: " + ex.Message);
                }
                else
                {
                    SendSocks5Reply(clientStream, 0x05);
                    Interlocked.Increment(ref _failedConnections);
                    EmitEvent("SOCKS5", targetHost, targetPort, "FAILED", (int)sw.ElapsedMilliseconds, ex.Message);
                }
                return;
            }

            RegisterClient(upstreamClient);
            try
            {
                SendSocks5Reply(clientStream, 0x00);
                EmitEvent("SOCKS5", targetHost, targetPort, "CONNECTED", (int)sw.ElapsedMilliseconds, "");

                client.ReceiveTimeout = 0;
                client.SendTimeout = 0;
                upstreamClient.ReceiveTimeout = 0;
                upstreamClient.SendTimeout = 0;

                RelayBidirectional(client, clientStream, upstreamClient, upstreamClient.GetStream());
                EmitEvent("SOCKS5", targetHost, targetPort, "CLOSED", (int)sw.ElapsedMilliseconds, "");
            }
            finally
            {
                UnregisterAndCloseClient(upstreamClient);
            }
        }

        private void HandleHttpInbound(TcpClient client, NetworkStream clientStream, byte firstByte)
        {
            bool headersComplete;
            bool tooLarge;
            string rawHeaders = ReadHttpHeadersFromFirstByte(clientStream, firstByte, 65536, out headersComplete, out tooLarge);
            if (tooLarge)
            {
                WriteHttpResponseAndClose(clientStream, "431 Request Header Fields Too Large", "HTTP request headers exceeded maximum size.");
                Interlocked.Increment(ref _failedConnections);
                EmitEvent("HTTP-FORWARD", "", 0, "FAILED", 0, "HTTP request headers too large (>64KB)");
                return;
            }
            if (!headersComplete || string.IsNullOrEmpty(rawHeaders))
            {
                WriteHttpResponseAndClose(clientStream, "400 Bad Request", "Incomplete HTTP request headers.");
                Interlocked.Increment(ref _failedConnections);
                EmitEvent("HTTP-FORWARD", "", 0, "FAILED", 0, "Incomplete HTTP request headers (EOF before CRLFCRLF)");
                return;
            }

            string[] lines = rawHeaders.Split(new string[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0)
            {
                return;
            }

            string requestLine = lines[0].Trim();
            string[] reqParts = requestLine.Split(new char[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries);
            if (reqParts.Length < 3)
            {
                WriteHttpResponseAndClose(clientStream, "400 Bad Request", "Malformed HTTP request line.");
                Interlocked.Increment(ref _failedConnections);
                EmitEvent("HTTP-FORWARD", "", 0, "FAILED", 0, "Malformed HTTP request line");
                return;
            }

            string method = reqParts[0].ToUpperInvariant();
            string target = reqParts[1];
            string version = reqParts[2];

            if (method == "CONNECT")
            {
                HandleHttpConnect(client, clientStream, target);
            }
            else
            {
                HandleHttpForward(client, clientStream, method, target, version, lines);
            }
        }

        private void HandleHttpConnect(TcpClient client, NetworkStream clientStream, string target)
        {
            string targetHost;
            int targetPort;
            if (!TryParseHostPort(target, 443, out targetHost, out targetPort) || targetPort < 1 || targetPort > 65535)
            {
                WriteHttpResponseAndClose(clientStream, "400 Bad Request", "Invalid CONNECT authority.");
                Interlocked.Increment(ref _failedConnections);
                EmitEvent("HTTP-CONNECT", target, 0, "FAILED", 0, "Invalid CONNECT authority");
                return;
            }

            UpstreamSnapshot snap = GetSnapshot();
            if (snap.CircuitBroken)
            {
                WriteKillSwitch503(clientStream);
                Interlocked.Increment(ref _blockedByKillSwitch);
                EmitEvent("HTTP-CONNECT", targetHost, targetPort, "KILL_SWITCH_BLOCKED", 0, snap.CircuitBreakReason);
                return;
            }

            if (IsSelfLoopTarget(snap))
            {
                string loopErr = string.Format("Upstream proxy ({0}:{1}) points to local bridge port {2} (self-loop rejected).", snap.Host, snap.Port, snap.BridgeListenPort);
                WriteHttpResponseAndClose(clientStream, "502 Bad Gateway", loopErr);
                Interlocked.Increment(ref _failedConnections);
                EmitEvent("HTTP-CONNECT", targetHost, targetPort, "FAILED", 0, loopErr);
                return;
            }

            Stopwatch sw = Stopwatch.StartNew();
            TcpClient upstreamClient = null;
            try
            {
                upstreamClient = OpenUpstreamTunnel(snap, targetHost, targetPort, 10000);
                sw.Stop();
            }
            catch (Exception ex)
            {
                sw.Stop();
                if (snap.KillSwitch)
                {
                    WriteKillSwitch503(clientStream);
                    Interlocked.Increment(ref _blockedByKillSwitch);
                    EmitEvent("HTTP-CONNECT", targetHost, targetPort, "KILL_SWITCH_BLOCKED", (int)sw.ElapsedMilliseconds, "Kill Switch prevented direct fallback: " + ex.Message);
                }
                else
                {
                    WriteHttpResponseAndClose(clientStream, "502 Bad Gateway", "Upstream connect failed: " + ex.Message);
                    Interlocked.Increment(ref _failedConnections);
                    EmitEvent("HTTP-CONNECT", targetHost, targetPort, "FAILED", (int)sw.ElapsedMilliseconds, ex.Message);
                }
                return;
            }

            RegisterClient(upstreamClient);
            try
            {
                byte[] established = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n");
                clientStream.Write(established, 0, established.Length);
                clientStream.Flush();

                EmitEvent("HTTP-CONNECT", targetHost, targetPort, "CONNECTED", (int)sw.ElapsedMilliseconds, "");

                client.ReceiveTimeout = 0;
                client.SendTimeout = 0;
                upstreamClient.ReceiveTimeout = 0;
                upstreamClient.SendTimeout = 0;

                RelayBidirectional(client, clientStream, upstreamClient, upstreamClient.GetStream());
                EmitEvent("HTTP-CONNECT", targetHost, targetPort, "CLOSED", (int)sw.ElapsedMilliseconds, "");
            }
            finally
            {
                UnregisterAndCloseClient(upstreamClient);
            }
        }

        private void HandleHttpForward(
            TcpClient client,
            NetworkStream clientStream,
            string method,
            string target,
            string version,
            string[] headerLines)
        {
            Uri uri;
            if (!Uri.TryCreate(target, UriKind.Absolute, out uri) || string.IsNullOrWhiteSpace(uri.Host))
            {
                WriteHttpResponseAndClose(clientStream, "400 Bad Request", "Absolute URI required for HTTP proxy requests.");
                Interlocked.Increment(ref _failedConnections);
                EmitEvent("HTTP-FORWARD", "", 0, "FAILED", 0, "Non-absolute URI: " + target);
                return;
            }

            string targetHost = uri.Host;
            int targetPort = uri.Port;

            UpstreamSnapshot snap = GetSnapshot();
            if (snap.CircuitBroken)
            {
                WriteKillSwitch503(clientStream);
                Interlocked.Increment(ref _blockedByKillSwitch);
                EmitEvent("HTTP-FORWARD", targetHost, targetPort, "KILL_SWITCH_BLOCKED", 0, snap.CircuitBreakReason);
                return;
            }

            if (IsSelfLoopTarget(snap))
            {
                string loopErr = string.Format("Upstream proxy ({0}:{1}) points to local bridge port {2} (self-loop rejected).", snap.Host, snap.Port, snap.BridgeListenPort);
                WriteHttpResponseAndClose(clientStream, "502 Bad Gateway", loopErr);
                Interlocked.Increment(ref _failedConnections);
                EmitEvent("HTTP-FORWARD", targetHost, targetPort, "FAILED", 0, loopErr);
                return;
            }

            Stopwatch sw = Stopwatch.StartNew();
            TcpClient upstreamClient = null;
            bool upstreamIsHttpProxy = snap.Enabled && snap.Type == "http";

            try
            {
                if (upstreamIsHttpProxy)
                {
                    upstreamClient = ConnectTcpWithTimeout(snap.Host, snap.Port, 10000);
                }
                else
                {
                    upstreamClient = OpenUpstreamTunnel(snap, targetHost, targetPort, 10000);
                }
                sw.Stop();
            }
            catch (Exception ex)
            {
                sw.Stop();
                if (snap.KillSwitch)
                {
                    WriteKillSwitch503(clientStream);
                    Interlocked.Increment(ref _blockedByKillSwitch);
                    EmitEvent("HTTP-FORWARD", targetHost, targetPort, "KILL_SWITCH_BLOCKED", (int)sw.ElapsedMilliseconds, "Kill Switch prevented direct fallback: " + ex.Message);
                }
                else
                {
                    WriteHttpResponseAndClose(clientStream, "502 Bad Gateway", "Upstream connect failed: " + ex.Message);
                    Interlocked.Increment(ref _failedConnections);
                    EmitEvent("HTTP-FORWARD", targetHost, targetPort, "FAILED", (int)sw.ElapsedMilliseconds, ex.Message);
                }
                return;
            }

            RegisterClient(upstreamClient);
            try
            {
                StringBuilder outReq = new StringBuilder();
                if (upstreamIsHttpProxy)
                {
                    outReq.AppendFormat("{0} {1} {2}\r\n", method, target, version);
                }
                else
                {
                    string pathAndQuery = string.IsNullOrEmpty(uri.PathAndQuery) ? "/" : uri.PathAndQuery;
                    outReq.AppendFormat("{0} {1} {2}\r\n", method, pathAndQuery, version);
                }

                for (int i = 1; i < headerLines.Length; i++)
                {
                    string line = headerLines[i];
                    if (string.IsNullOrEmpty(line))
                    {
                        continue;
                    }
                    int colon = line.IndexOf(':');
                    if (colon <= 0)
                    {
                        continue;
                    }
                    string headerName = line.Substring(0, colon).Trim();
                    if (string.Equals(headerName, "Proxy-Connection", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(headerName, "Connection", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(headerName, "Proxy-Authorization", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    outReq.Append(line).Append("\r\n");
                }

                if (upstreamIsHttpProxy && !string.IsNullOrEmpty(snap.Username))
                {
                    string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(snap.Username + ":" + snap.Password));
                    outReq.AppendFormat("Proxy-Authorization: Basic {0}\r\n", b64);
                }
                outReq.Append("Connection: close\r\n");
                if (upstreamIsHttpProxy)
                {
                    outReq.Append("Proxy-Connection: close\r\n");
                }
                outReq.Append("\r\n");

                NetworkStream upstreamStream = upstreamClient.GetStream();
                byte[] headerBytes = Encoding.ASCII.GetBytes(outReq.ToString());
                upstreamStream.Write(headerBytes, 0, headerBytes.Length);
                upstreamStream.Flush();
                Interlocked.Add(ref _bytesSent, headerBytes.Length);

                EmitEvent("HTTP-FORWARD", targetHost, targetPort, "CONNECTED", (int)sw.ElapsedMilliseconds, "");

                client.ReceiveTimeout = 0;
                client.SendTimeout = 0;
                upstreamClient.ReceiveTimeout = 0;
                upstreamClient.SendTimeout = 0;

                RelayBidirectional(client, clientStream, upstreamClient, upstreamStream);
                EmitEvent("HTTP-FORWARD", targetHost, targetPort, "CLOSED", (int)sw.ElapsedMilliseconds, "");
            }
            finally
            {
                UnregisterAndCloseClient(upstreamClient);
            }
        }

        private TcpClient OpenUpstreamTunnel(UpstreamSnapshot snap, string targetHost, int targetPort, int timeoutMs)
        {
            if (!snap.Enabled || snap.Type == "direct")
            {
                if (snap.KillSwitch)
                {
                    throw new InvalidOperationException("Kill Switch disallows direct connection.");
                }
                return ConnectTcpWithTimeout(targetHost, targetPort, timeoutMs);
            }

            TcpClient upstream = ConnectTcpWithTimeout(snap.Host, snap.Port, timeoutMs);
            try
            {
                upstream.ReceiveTimeout = timeoutMs;
                upstream.SendTimeout = timeoutMs;
                NetworkStream stream = upstream.GetStream();

                using (CancellationTokenSource cts = new CancellationTokenSource(timeoutMs))
                {
                    using (cts.Token.Register(delegate { try { upstream.Close(); } catch (Exception) { } }))
                    {
                        if (snap.Type == "socks5")
                        {
                            ConnectivityTester.PerformSocks5ConnectAsync(
                                stream, targetHost, targetPort, snap.Username, snap.Password, cts.Token)
                                .GetAwaiter()
                                .GetResult();
                        }
                        else
                        {
                            ConnectivityTester.PerformHttpConnectAsync(
                                stream, targetHost, targetPort, snap.Username, snap.Password, cts.Token)
                                .GetAwaiter()
                                .GetResult();
                        }
                    }
                }
                return upstream;
            }
            catch
            {
                try { upstream.Close(); } catch (Exception) { }
                throw;
            }
        }

        private static TcpClient ConnectTcpWithTimeout(string host, int port, int timeoutMs)
        {
            TcpClient client = new TcpClient();
            try
            {
                IAsyncResult ar = client.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(timeoutMs))
                {
                    try { client.Close(); } catch (Exception) { }
                    throw new TimeoutException(string.Format("TCP connect to {0}:{1} timed out.", host, port));
                }
                client.EndConnect(ar);
                client.NoDelay = true;
                return client;
            }
            catch
            {
                try { client.Close(); } catch (Exception) { }
                throw;
            }
        }

        private void RelayBidirectional(TcpClient client, NetworkStream clientStream, TcpClient upstream, NetworkStream upstreamStream)
        {
            Thread upstreamToClient = new Thread((ThreadStart)delegate
            {
                PumpStream(upstreamStream, clientStream, upstream, client, false);
            });
            upstreamToClient.IsBackground = true;
            upstreamToClient.Name = "LocalBridgePumpIn";
            upstreamToClient.Start();

            PumpStream(clientStream, upstreamStream, client, upstream, true);

            try
            {
                upstreamToClient.Join();
            }
            catch (Exception)
            {
            }
        }

        private void PumpStream(Stream src, Stream dst, TcpClient srcTcp, TcpClient dstTcp, bool isOutbound)
        {
            byte[] buffer = new byte[65536];
            try
            {
                while (_isRunning)
                {
                    int read = src.Read(buffer, 0, buffer.Length);
                    if (read <= 0)
                    {
                        break;
                    }
                    dst.Write(buffer, 0, read);
                    dst.Flush();

                    if (isOutbound)
                    {
                        Interlocked.Add(ref _bytesSent, read);
                    }
                    else
                    {
                        Interlocked.Add(ref _bytesReceived, read);
                    }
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

        private static string ReadHttpHeadersFromFirstByte(
            Stream stream,
            byte firstByte,
            int maxBytes,
            out bool headersComplete,
            out bool tooLarge)
        {
            MemoryStream ms = new MemoryStream();
            ms.WriteByte(firstByte);

            int matchState = 0;
            bool foundTerminator = false;
            byte[] one = new byte[1];
            while (ms.Length < maxBytes)
            {
                int n = stream.Read(one, 0, 1);
                if (n <= 0)
                {
                    break;
                }
                byte b = one[0];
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

            headersComplete = foundTerminator;
            tooLarge = !foundTerminator && ms.Length >= maxBytes;
            return Encoding.ASCII.GetString(ms.ToArray());
        }

        private static bool IsSelfLoopTarget(UpstreamSnapshot snap)
        {
            if (snap == null || !snap.Enabled || snap.Type == "direct")
            {
                return false;
            }
            if (snap.BridgeListenPort <= 0 || snap.Port != snap.BridgeListenPort)
            {
                return false;
            }
            return IsLoopbackOrWildcardHost(snap.Host);
        }

        private static bool IsLoopbackOrWildcardHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host))
            {
                return false;
            }
            string clean = host.Trim();
            if (clean.StartsWith("[", StringComparison.Ordinal) && clean.EndsWith("]", StringComparison.Ordinal) && clean.Length > 2)
            {
                clean = clean.Substring(1, clean.Length - 2);
            }
            if (string.Equals(clean, "localhost", StringComparison.OrdinalIgnoreCase) ||
                clean == "0.0.0.0" ||
                clean == "::")
            {
                return true;
            }
            IPAddress ip;
            if (IPAddress.TryParse(clean, out ip))
            {
                return IPAddress.IsLoopback(ip) || IPAddress.Any.Equals(ip) || IPAddress.IPv6Any.Equals(ip);
            }
            return false;
        }

        private static bool TryParseHostPort(string authority, int defaultPort, out string host, out int port)
        {
            host = "";
            port = defaultPort;
            if (string.IsNullOrWhiteSpace(authority))
            {
                return false;
            }

            string trimmed = authority.Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal))
            {
                int closeBracket = trimmed.IndexOf(']');
                if (closeBracket <= 1)
                {
                    return false;
                }
                host = trimmed.Substring(1, closeBracket - 1);
                if (closeBracket + 1 < trimmed.Length && trimmed[closeBracket + 1] == ':')
                {
                    return int.TryParse(trimmed.Substring(closeBracket + 2), out port);
                }
                return true;
            }

            int colonIdx = trimmed.LastIndexOf(':');
            if (colonIdx > 0 && trimmed.IndexOf(':') == colonIdx)
            {
                host = trimmed.Substring(0, colonIdx);
                return int.TryParse(trimmed.Substring(colonIdx + 1), out port);
            }

            host = trimmed;
            return !string.IsNullOrWhiteSpace(host);
        }

        private static void WriteKillSwitch503(Stream stream)
        {
            const string body = "Blocked by ChatGPT-proxy Kill Switch (503).\r\n";
            byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
            string headers = string.Format(
                "HTTP/1.1 503 Service Unavailable\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: {0}\r\nConnection: close\r\nProxy-Connection: close\r\n\r\n",
                bodyBytes.Length);
            byte[] headerBytes = Encoding.ASCII.GetBytes(headers);
            byte[] combined = new byte[headerBytes.Length + bodyBytes.Length];
            Buffer.BlockCopy(headerBytes, 0, combined, 0, headerBytes.Length);
            Buffer.BlockCopy(bodyBytes, 0, combined, headerBytes.Length, bodyBytes.Length);
            try
            {
                stream.Write(combined, 0, combined.Length);
                stream.Flush();
            }
            catch (Exception)
            {
            }
        }

        private static void WriteHttpResponseAndClose(Stream stream, string status, string body)
        {
            byte[] bodyBytes = Encoding.UTF8.GetBytes((body ?? "") + "\r\n");
            string headers = string.Format(
                "HTTP/1.1 {0}\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: {1}\r\nConnection: close\r\nProxy-Connection: close\r\n\r\n",
                status,
                bodyBytes.Length);
            byte[] headerBytes = Encoding.ASCII.GetBytes(headers);
            byte[] combined = new byte[headerBytes.Length + bodyBytes.Length];
            Buffer.BlockCopy(headerBytes, 0, combined, 0, headerBytes.Length);
            Buffer.BlockCopy(bodyBytes, 0, combined, headerBytes.Length, bodyBytes.Length);
            try
            {
                stream.Write(combined, 0, combined.Length);
                stream.Flush();
            }
            catch (Exception)
            {
            }
        }

        private static void SendSocks5Reply(Stream stream, byte rep)
        {
            byte[] reply = new byte[] { 0x05, rep, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
            try
            {
                stream.Write(reply, 0, reply.Length);
                stream.Flush();
            }
            catch (Exception)
            {
            }
        }

        private static bool ReadExactSync(Stream stream, byte[] buffer, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int n = stream.Read(buffer, offset + total, count - total);
                if (n <= 0)
                {
                    return false;
                }
                total += n;
            }
            return true;
        }

        private static bool IsAsciiLetter(int b)
        {
            return (b >= 'A' && b <= 'Z') || (b >= 'a' && b <= 'z');
        }

        private static IPAddress ParseBindAddress(string bindHost)
        {
            if (string.IsNullOrWhiteSpace(bindHost) ||
                string.Equals(bindHost.Trim(), "localhost", StringComparison.OrdinalIgnoreCase))
            {
                return IPAddress.Loopback;
            }
            IPAddress parsed;
            if (IPAddress.TryParse(bindHost.Trim(), out parsed))
            {
                return parsed;
            }
            return IPAddress.Loopback;
        }

        private static ProxySettings CloneProxySettings(ProxySettings src)
        {
            ProxySettings copy = new ProxySettings();
            if (src != null)
            {
                copy.enabled = src.enabled;
                copy.type = src.type ?? "http";
                copy.host = src.host ?? "127.0.0.1";
                copy.port = src.port;
                copy.username = src.username ?? "";
                copy.password = src.password ?? "";
            }
            return copy;
        }

        private void RegisterClient(TcpClient client)
        {
            if (client == null)
            {
                return;
            }
            lock (_activeClients)
            {
                _activeClients.Add(client);
            }
        }

        private void UnregisterAndCloseClient(TcpClient client)
        {
            if (client == null)
            {
                return;
            }
            lock (_activeClients)
            {
                _activeClients.Remove(client);
            }
            try
            {
                client.Close();
            }
            catch (Exception)
            {
            }
        }

        private void EmitEvent(string proto, string host, int port, string status, int latencyMs, string error)
        {
            BridgeConnectionEvent evt = new BridgeConnectionEvent();
            evt.Timestamp = DateTime.UtcNow.ToString("o");
            evt.ClientProtocol = proto ?? "";
            evt.TargetHost = host ?? "";
            evt.TargetPort = port;
            evt.Status = status ?? "";
            evt.LatencyMs = latencyMs;
            evt.Error = AppLogger.RedactSensitive(error ?? "");

            if (status == "KILL_SWITCH_BLOCKED")
            {
                AppLogger.Warn("Bridge", string.Format("[{0}] {1}:{2} -> {3} ({4})",
                    evt.ClientProtocol, evt.TargetHost, evt.TargetPort, evt.Status, evt.Error));
            }
            else if (status == "FAILED")
            {
                AppLogger.Warn("Bridge", string.Format("[{0}] {1}:{2} -> {3} ({4})",
                    evt.ClientProtocol, evt.TargetHost, evt.TargetPort, evt.Status, evt.Error));
            }

            Action<BridgeConnectionEvent> handler = OnConnectionEvent;
            if (handler != null)
            {
                try
                {
                    handler(evt);
                }
                catch (Exception)
                {
                }
            }
        }
    }
}
