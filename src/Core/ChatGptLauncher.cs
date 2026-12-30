using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Xml;
using Microsoft.Win32;

namespace ChatGptProxy.Core
{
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
        public string InstallType { get; set; }
        public string PackageFullName { get; set; }
        public string PackageFamilyName { get; set; }
        public string AppUserModelId { get; set; }
        public string InstallLocation { get; set; }
        public string ExecutablePath { get; set; }
        public string Version { get; set; }
        public bool IsRunning { get; set; }
        public int[] RunningPids { get; set; }
    }

    public class LaunchResult
    {
        public LaunchResult()
        {
            ModeUsed = "";
            EffectiveProxyUrl = "";
            Message = "";
        }

        public bool Success { get; set; }
        public string ModeUsed { get; set; }
        public string EffectiveProxyUrl { get; set; }
        public uint LaunchedPid { get; set; }
        public string Message { get; set; }
    }

    public static class ChatGptLocator
    {
        private static readonly string[] PackagePrefixes = new string[]
        {
            "OpenAI.Codex_",
            "OpenAI.ChatGPT_"
        };

        public static ChatGptInstallInfo Detect()
        {
            return Detect("");
        }

        public static ChatGptInstallInfo Detect(string customExePath)
        {
            return DetectWithMode(customExePath, "auto");
        }

        internal static ChatGptInstallInfo DetectWithMode(string customExePath, string targetMode)
        {
            int[] runningPids = GetRunningChatGptPids();
            string mode = string.IsNullOrWhiteSpace(targetMode) ? "auto" : targetMode.Trim().ToLowerInvariant();

            if (mode == "msix")
            {
                ChatGptInstallInfo msixOnly = DetectMsix(runningPids);
                if (msixOnly != null)
                {
                    return msixOnly;
                }
                return EmptyInfo(runningPids);
            }

            if (!string.IsNullOrWhiteSpace(customExePath))
            {
                string fullCustom = Path.GetFullPath(customExePath.Trim());
                if (File.Exists(fullCustom))
                {
                    ChatGptInstallInfo customInfo = BuildStandaloneInfo(fullCustom, runningPids);
                    return customInfo;
                }
            }

            if (mode == "standalone")
            {
                ChatGptInstallInfo standaloneOnly = DetectStandalone(runningPids);
                if (standaloneOnly != null)
                {
                    return standaloneOnly;
                }
                return EmptyInfo(runningPids);
            }

            ChatGptInstallInfo msix = DetectMsix(runningPids);
            if (msix != null)
            {
                return msix;
            }

            ChatGptInstallInfo standalone = DetectStandalone(runningPids);
            if (standalone != null)
            {
                return standalone;
            }

            return EmptyInfo(runningPids);
        }

        private static ChatGptInstallInfo EmptyInfo(int[] runningPids)
        {
            ChatGptInstallInfo info = new ChatGptInstallInfo();
            info.IsInstalled = false;
            info.InstallType = "none";
            info.RunningPids = runningPids;
            info.IsRunning = runningPids.Length > 0;
            return info;
        }

        private static int[] GetRunningChatGptPids()
        {
            List<int> pids = new List<int>();
            try
            {
                Process[] procs = Process.GetProcessesByName("ChatGPT");
                for (int i = 0; i < procs.Length; i++)
                {
                    try
                    {
                        pids.Add(procs[i].Id);
                    }
                    catch (Exception)
                    {
                    }
                    finally
                    {
                        try { procs[i].Dispose(); } catch (Exception) { }
                    }
                }
            }
            catch (Exception)
            {
            }
            return pids.ToArray();
        }

        private static ChatGptInstallInfo DetectMsix(int[] runningPids)
        {
            List<ChatGptInstallInfo> candidates = new List<ChatGptInstallInfo>();

            CollectMsixFromRegistry(Registry.CurrentUser,
                @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages",
                candidates);
            CollectMsixFromRegistry(Registry.CurrentUser,
                @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\PackageRepository\Packages",
                candidates);

            if (candidates.Count == 0)
            {
                try
                {
                    using (RegistryKey hklm64 = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                    {
                        CollectMsixFromRegistry(hklm64,
                            @"SOFTWARE\Microsoft\Windows\CurrentVersion\AppModel\PackageRepository\Packages",
                            candidates);
                    }
                }
                catch (Exception)
                {
                }
            }

            if (candidates.Count == 0)
            {
                CollectMsixFromWindowsApps(candidates);
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            ChatGptInstallInfo best = candidates[0];
            for (int i = 1; i < candidates.Count; i++)
            {
                if (CompareVersionStrings(candidates[i].Version, best.Version) > 0)
                {
                    best = candidates[i];
                }
            }

            best.RunningPids = runningPids;
            best.IsRunning = runningPids.Length > 0;
            return best;
        }

        private static void CollectMsixFromRegistry(RegistryKey root, string subKeyPath, List<ChatGptInstallInfo> candidates)
        {
            try
            {
                using (RegistryKey packagesKey = root.OpenSubKey(subKeyPath, false))
                {
                    if (packagesKey == null)
                    {
                        return;
                    }

                    string[] subNames = packagesKey.GetSubKeyNames();
                    for (int i = 0; i < subNames.Length; i++)
                    {
                        string fullName = subNames[i];
                        if (!MatchesKnownPackagePrefix(fullName))
                        {
                            continue;
                        }

                        using (RegistryKey pkgKey = packagesKey.OpenSubKey(fullName, false))
                        {
                            if (pkgKey == null)
                            {
                                continue;
                            }

                            string rootFolder = pkgKey.GetValue("PackageRootFolder") as string;
                            if (string.IsNullOrWhiteSpace(rootFolder))
                            {
                                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                                if (!string.IsNullOrEmpty(pf))
                                {
                                    rootFolder = Path.Combine(pf, "WindowsApps", fullName);
                                }
                            }

                            ChatGptInstallInfo info = BuildMsixInfo(fullName, rootFolder);
                            if (info != null)
                            {
                                candidates.Add(info);
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static void CollectMsixFromWindowsApps(List<ChatGptInstallInfo> candidates)
        {
            try
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                if (string.IsNullOrEmpty(pf))
                {
                    return;
                }
                string windowsApps = Path.Combine(pf, "WindowsApps");
                if (!Directory.Exists(windowsApps))
                {
                    return;
                }

                string[] dirs = Directory.GetDirectories(windowsApps, "OpenAI.Codex_*");
                for (int i = 0; i < dirs.Length; i++)
                {
                    string fullName = Path.GetFileName(dirs[i]);
                    ChatGptInstallInfo info = BuildMsixInfo(fullName, dirs[i]);
                    if (info != null)
                    {
                        candidates.Add(info);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static bool MatchesKnownPackagePrefix(string packageFullName)
        {
            if (string.IsNullOrEmpty(packageFullName))
            {
                return false;
            }
            for (int i = 0; i < PackagePrefixes.Length; i++)
            {
                if (packageFullName.StartsWith(PackagePrefixes[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static ChatGptInstallInfo BuildMsixInfo(string fullName, string installLocation)
        {
            string familyName = DerivePackageFamilyName(fullName);
            string version = ExtractVersionFromFullName(fullName);
            string appId = "App";
            string executableRel = "";

            string manifestPath = string.IsNullOrEmpty(installLocation)
                ? ""
                : Path.Combine(installLocation, "AppxManifest.xml");

            if (!string.IsNullOrEmpty(manifestPath) && File.Exists(manifestPath))
            {
                try
                {
                    XmlDocument doc = new XmlDocument();
                    doc.XmlResolver = null;
                    doc.Load(manifestPath);

                    XmlNode identityNode = doc.SelectSingleNode("//*[local-name()='Identity']");
                    if (identityNode != null && identityNode.Attributes != null)
                    {
                        XmlAttribute verAttr = identityNode.Attributes["Version"];
                        if (verAttr != null && !string.IsNullOrWhiteSpace(verAttr.Value))
                        {
                            version = verAttr.Value.Trim();
                        }
                    }

                    XmlNode appNode = doc.SelectSingleNode("//*[local-name()='Application' and @Id='App']");
                    if (appNode == null)
                    {
                        appNode = doc.SelectSingleNode("//*[local-name()='Application']");
                    }
                    if (appNode != null && appNode.Attributes != null)
                    {
                        XmlAttribute idAttr = appNode.Attributes["Id"];
                        if (idAttr != null && !string.IsNullOrWhiteSpace(idAttr.Value))
                        {
                            appId = idAttr.Value.Trim();
                        }

                        XmlAttribute exeAttr = appNode.Attributes["Executable"];
                        if (exeAttr != null && !string.IsNullOrWhiteSpace(exeAttr.Value))
                        {
                            executableRel = exeAttr.Value.Trim().Replace('/', '\\').TrimStart('\\');
                        }
                    }
                }
                catch (Exception)
                {
                }
            }
            else if (string.IsNullOrEmpty(installLocation) || !Directory.Exists(installLocation))
            {
                // Keep registry-discovered package even if WindowsApps ACL restricts direct directory listing,
                // as long as PackageFamilyName is valid, unless directory obviously doesn't exist in tests.
                if (string.IsNullOrEmpty(familyName))
                {
                    return null;
                }
            }

            string exePath = "";
            if (!string.IsNullOrEmpty(installLocation) && !string.IsNullOrEmpty(executableRel))
            {
                exePath = Path.Combine(installLocation, executableRel);
            }

            ChatGptInstallInfo info = new ChatGptInstallInfo();
            info.IsInstalled = true;
            info.InstallType = "msix";
            info.PackageFullName = fullName;
            info.PackageFamilyName = familyName;
            info.AppUserModelId = string.IsNullOrEmpty(familyName) ? "" : (familyName + "!" + appId);
            info.InstallLocation = installLocation ?? "";
            info.ExecutablePath = exePath;
            info.Version = version;
            return info;
        }

        private static string DerivePackageFamilyName(string packageFullName)
        {
            if (string.IsNullOrEmpty(packageFullName))
            {
                return "";
            }
            int firstUnderscore = packageFullName.IndexOf('_');
            int lastUnderscore = packageFullName.LastIndexOf('_');
            if (firstUnderscore <= 0 || lastUnderscore <= firstUnderscore)
            {
                return "";
            }
            string name = packageFullName.Substring(0, firstUnderscore);
            string publisherId = packageFullName.Substring(lastUnderscore + 1);
            return name + "_" + publisherId;
        }

        private static string ExtractVersionFromFullName(string packageFullName)
        {
            if (string.IsNullOrEmpty(packageFullName))
            {
                return "";
            }
            string[] parts = packageFullName.Split('_');
            if (parts.Length >= 2)
            {
                return parts[1];
            }
            return "";
        }

        private static ChatGptInstallInfo DetectStandalone(int[] runningPids)
        {
            List<string> candidates = new List<string>();

            for (int i = 0; i < runningPids.Length; i++)
            {
                try
                {
                    using (Process p = Process.GetProcessById(runningPids[i]))
                    {
                        string file = p.MainModule != null ? p.MainModule.FileName : "";
                        if (!string.IsNullOrEmpty(file) &&
                            file.IndexOf("WindowsApps", StringComparison.OrdinalIgnoreCase) < 0 &&
                            File.Exists(file))
                        {
                            candidates.Add(file);
                        }
                    }
                }
                catch (Exception)
                {
                }
            }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            if (!string.IsNullOrEmpty(localAppData))
            {
                candidates.Add(Path.Combine(localAppData, "Programs", "ChatGPT", "ChatGPT.exe"));
                candidates.Add(Path.Combine(localAppData, "ChatGPT", "ChatGPT.exe"));
            }
            if (!string.IsNullOrEmpty(progFiles))
            {
                candidates.Add(Path.Combine(progFiles, "ChatGPT", "ChatGPT.exe"));
                candidates.Add(Path.Combine(progFiles, "OpenAI", "ChatGPT", "ChatGPT.exe"));
            }
            if (!string.IsNullOrEmpty(progFilesX86))
            {
                candidates.Add(Path.Combine(progFilesX86, "ChatGPT", "ChatGPT.exe"));
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                if (!string.IsNullOrEmpty(candidates[i]) && File.Exists(candidates[i]))
                {
                    return BuildStandaloneInfo(candidates[i], runningPids);
                }
            }
            return null;
        }

        private static ChatGptInstallInfo BuildStandaloneInfo(string exePath, int[] runningPids)
        {
            string version = "";
            try
            {
                FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(exePath);
                version = fvi.FileVersion ?? fvi.ProductVersion ?? "";
            }
            catch (Exception)
            {
            }

            ChatGptInstallInfo info = new ChatGptInstallInfo();
            info.IsInstalled = true;
            info.InstallType = "standalone";
            info.InstallLocation = Path.GetDirectoryName(exePath) ?? "";
            info.ExecutablePath = exePath;
            info.Version = version;
            info.RunningPids = runningPids;
            info.IsRunning = runningPids.Length > 0;
            return info;
        }

        private static int CompareVersionStrings(string a, string b)
        {
            Version va;
            Version vb;
            bool pa = Version.TryParse(a, out va);
            bool pb = Version.TryParse(b, out vb);
            if (pa && pb)
            {
                return va.CompareTo(vb);
            }
            return string.Compare(a ?? "", b ?? "", StringComparison.OrdinalIgnoreCase);
        }
    }

    public static class ComLauncher
    {
        private const int HWND_BROADCAST = 0xffff;
        private const uint WM_SETTINGCHANGE = 0x001A;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        private static readonly string[] ProxyEnvVarNames = new string[]
        {
            "HTTP_PROXY",
            "HTTPS_PROXY",
            "ALL_PROXY",
            "NO_PROXY",
            "NODE_USE_ENV_PROXY"
        };

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd,
            uint Msg,
            IntPtr wParam,
            string lParam,
            uint fuFlags,
            uint uTimeout,
            out UIntPtr lpdwResult);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("ntdll.dll")]
        private static extern int NtQueryInformationProcess(
            IntPtr processHandle,
            int processInformationClass,
            byte[] processInformation,
            int processInformationLength,
            out int returnLength);

        private enum ActivateOptions
        {
            None = 0x00000000,
            DesignMode = 0x00000001,
            NoErrorUI = 0x00000002,
            NoSplashScreen = 0x00000004
        }

        [ComImport]
        [Guid("2e941141-7f97-4756-ba1d-9decde894a3d")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IApplicationActivationManager
        {
            [PreserveSig]
            int ActivateApplication(
                [In, MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
                [In, MarshalAs(UnmanagedType.LPWStr)] string arguments,
                [In] ActivateOptions options,
                [Out] out uint processId);

            [PreserveSig]
            int ActivateForFile(
                [In, MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
                [In] IntPtr itemArray,
                [In, MarshalAs(UnmanagedType.LPWStr)] string verb,
                [Out] out uint processId);

            [PreserveSig]
            int ActivateForProtocol(
                [In, MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
                [In] IntPtr itemArray,
                [Out] out uint processId);
        }

        public static string BuildChromiumArgs(ProxyConfig cfg, int effectiveProxyPort)
        {
            ProxyConfig effective = cfg ?? new ProxyConfig();
            effective.Normalize();

            string proxyUrl = BuildEffectiveProxyUrl(effective, effectiveProxyPort);
            StringBuilder sb = new StringBuilder();

            if (!string.IsNullOrEmpty(proxyUrl))
            {
                List<string> bypassList = effective.launch.bypass_list;
                string bypassJoined = (bypassList != null && bypassList.Count > 0)
                    ? string.Join(";", bypassList.ToArray())
                    : "localhost;127.0.0.1;::1";
                sb.AppendFormat("--proxy-server=\"{0}\" --proxy-bypass-list=\"{1}\"", proxyUrl, bypassJoined);
            }

            if (effective.launch.disable_quic)
            {
                if (sb.Length > 0)
                {
                    sb.Append(' ');
                }
                sb.Append("--disable-quic");
            }
            return sb.ToString();
        }

        public static void ApplyUserProxyEnv(int effectiveProxyPort, List<string> bypassList)
        {
            if (effectiveProxyPort < 1 || effectiveProxyPort > 65535)
            {
                throw new ArgumentOutOfRangeException("effectiveProxyPort", "Port must be between 1 and 65535.");
            }

            string proxyUrl = string.Format("http://127.0.0.1:{0}", effectiveProxyPort);
            ApplyUserProxyEnv(proxyUrl, bypassList);
        }

        public static void ApplyUserProxyEnv(string proxyUrl, List<string> bypassList)
        {
            if (string.IsNullOrWhiteSpace(proxyUrl))
            {
                throw new ArgumentException("proxyUrl cannot be empty.", "proxyUrl");
            }

            string cleanUrl = proxyUrl.Trim();
            string noProxy = (bypassList != null && bypassList.Count > 0)
                ? string.Join(",", bypassList.ToArray())
                : "localhost,127.0.0.1,::1";

            string[,] pairs = new string[,]
            {
                { "HTTP_PROXY", cleanUrl },
                { "HTTPS_PROXY", cleanUrl },
                { "ALL_PROXY", cleanUrl },
                { "NO_PROXY", noProxy },
                { "NODE_USE_ENV_PROXY", "1" }
            };
            WriteUserEnvVarBatch(pairs);

            BroadcastEnvironmentChange();
            AppLogger.Info("Launcher", string.Format("已写入用户级代理环境变量: {0} (NO_PROXY={1})", cleanUrl, noProxy));
        }

        public static void ClearUserProxyEnv()
        {
            string[,] pairs = new string[ProxyEnvVarNames.Length, 2];
            for (int i = 0; i < ProxyEnvVarNames.Length; i++)
            {
                pairs[i, 0] = ProxyEnvVarNames[i];
                pairs[i, 1] = null;
            }
            WriteUserEnvVarBatch(pairs);

            BroadcastEnvironmentChange();
            AppLogger.Info("Launcher", "已清理用户级代理环境变量 (HTTP_PROXY/HTTPS_PROXY/ALL_PROXY/NO_PROXY/NODE_USE_ENV_PROXY)。");
        }

        private static void WriteUserEnvVarBatch(string[,] pairs)
        {
            // Direct HKCU\Environment write avoids .NET SetEnvironmentVariable(..., User) running a synchronous
            // 5s+ HWND_BROADCAST WM_SETTINGCHANGE stall per variable, followed by a single async broadcast.
            using (RegistryKey envKey = Registry.CurrentUser.CreateSubKey("Environment"))
            {
                for (int i = 0; i < pairs.GetLength(0); i++)
                {
                    string name = pairs[i, 0];
                    string val = pairs[i, 1];
                    try
                    {
                        Environment.SetEnvironmentVariable(name, val, EnvironmentVariableTarget.Process);
                    }
                    catch (Exception)
                    {
                    }

                    if (envKey != null)
                    {
                        if (val == null)
                        {
                            envKey.DeleteValue(name, false);
                        }
                        else
                        {
                            envKey.SetValue(name, val, RegistryValueKind.String);
                        }
                    }
                }
            }
        }

        public static LaunchResult Launch(ProxyConfig cfg, int effectiveProxyPort, bool modifyUserEnv)
        {
            LaunchResult result = new LaunchResult();
            ProxyConfig effective = cfg ?? new ProxyConfig();
            effective.Normalize();

            string proxyUrl = BuildEffectiveProxyUrl(effective, effectiveProxyPort);
            result.EffectiveProxyUrl = proxyUrl;

            if (modifyUserEnv && effective.launch.inject_env && !string.IsNullOrEmpty(proxyUrl))
            {
                try
                {
                    ApplyUserProxyEnv(proxyUrl, effective.launch.bypass_list);
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("Launcher", "写入用户级代理环境变量失败: " + ex.Message);
                }
            }

            ChatGptInstallInfo install = ChatGptLocator.DetectWithMode(
                effective.launch.custom_exe_path,
                effective.launch.target_mode);

            if (!install.IsInstalled)
            {
                result.Success = false;
                result.ModeUsed = "none";
                result.Message = "未检测到已安装的 ChatGPT Desktop（MSIX 或独立版），请在设置中指定 custom_exe_path。";
                AppLogger.Error("Launcher", result.Message);
                return result;
            }

            string args = BuildChromiumArgs(effective, effectiveProxyPort);
            AppLogger.Info("Launcher", string.Format("准备启动 ChatGPT ({0}): args={1}", install.InstallType, args));

            bool isChatGptProcess = install.InstallType == "msix" ||
                string.Equals(Path.GetFileNameWithoutExtension(install.ExecutablePath), "ChatGPT", StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(proxyUrl) && isChatGptProcess)
            {
                EnsureRunningChatGptUsesProxy(proxyUrl);
            }

            if (install.InstallType == "msix")
            {
                return LaunchMsixViaCom(install.AppUserModelId, args, proxyUrl);
            }
            else
            {
                return LaunchStandalone(install.ExecutablePath, args, proxyUrl, effective);
            }
        }

        public static bool StopRunningChatGpt(int timeoutMs)
        {
            int effectiveTimeout = timeoutMs <= 0 ? 5000 : timeoutMs;
            Process[] procs = Process.GetProcessesByName("ChatGPT");
            if (procs.Length == 0)
            {
                return true;
            }

            for (int i = 0; i < procs.Length; i++)
            {
                try
                {
                    procs[i].CloseMainWindow();
                }
                catch (Exception)
                {
                }
            }

            int gracefulWait = Math.Min(effectiveTimeout, 2000);
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < gracefulWait)
            {
                Process[] remaining = Process.GetProcessesByName("ChatGPT");
                bool anyAlive = remaining.Length > 0;
                DisposeProcessArray(remaining);
                if (!anyAlive)
                {
                    DisposeProcessArray(procs);
                    return true;
                }
                Thread.Sleep(150);
            }

            bool allExited = true;
            for (int i = 0; i < procs.Length; i++)
            {
                try
                {
                    if (!procs[i].HasExited)
                    {
                        procs[i].Kill();
                        int left = Math.Max(500, effectiveTimeout - (int)sw.ElapsedMilliseconds);
                        if (!procs[i].WaitForExit(left))
                        {
                            allExited = false;
                        }
                    }
                }
                catch (Exception)
                {
                }
            }
            DisposeProcessArray(procs);

            if (allExited)
            {
                AppLogger.Info("Launcher", "已关闭正在运行的 ChatGPT 进程。");
            }
            else
            {
                AppLogger.Warn("Launcher", "部分 ChatGPT 进程在超时时间内未能完全退出。");
            }
            return allExited;
        }

        private static LaunchResult LaunchMsixViaCom(string aumid, string args, string proxyUrl)
        {
            LaunchResult result = new LaunchResult();
            result.ModeUsed = "msix-com";
            result.EffectiveProxyUrl = proxyUrl;

            if (string.IsNullOrWhiteSpace(aumid))
            {
                result.Success = false;
                result.Message = "MSIX AppUserModelId 为空，无法通过 COM 激活。";
                AppLogger.Error("Launcher", result.Message);
                return result;
            }

            IApplicationActivationManager aam = null;
            try
            {
                Type aamType = Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"), true);
                aam = (IApplicationActivationManager)Activator.CreateInstance(aamType);

                uint pid;
                int hr = aam.ActivateApplication(aumid, args, ActivateOptions.None, out pid);
                if (hr != 0)
                {
                    Exception comEx = Marshal.GetExceptionForHR(hr);
                    result.Success = false;
                    result.Message = string.Format("COM ActivateApplication 失败 (HRESULT=0x{0:X8}): {1}",
                        hr, comEx != null ? comEx.Message : "Unknown COM error");
                    AppLogger.Error("Launcher", result.Message);
                    return result;
                }

                result.Success = true;
                result.LaunchedPid = pid;
                result.Message = string.Format("已通过 COM IApplicationActivationManager 启动 {0} (PID={1})", aumid, pid);
                AppLogger.Info("Launcher", result.Message);
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "COM ActivateApplication 异常: " + ex.Message;
                AppLogger.Error("Launcher", result.Message);
                return result;
            }
            finally
            {
                if (aam != null)
                {
                    try
                    {
                        Marshal.ReleaseComObject(aam);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        private static LaunchResult LaunchStandalone(string exePath, string args, string proxyUrl, ProxyConfig cfg)
        {
            LaunchResult result = new LaunchResult();
            result.ModeUsed = "standalone";
            result.EffectiveProxyUrl = proxyUrl;

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exePath;
                psi.Arguments = args;
                psi.WorkingDirectory = Path.GetDirectoryName(exePath) ?? "";
                psi.UseShellExecute = false;

                if (cfg.launch.inject_env && !string.IsNullOrEmpty(proxyUrl))
                {
                    string noProxy = (cfg.launch.bypass_list != null && cfg.launch.bypass_list.Count > 0)
                        ? string.Join(",", cfg.launch.bypass_list.ToArray())
                        : "localhost,127.0.0.1,::1";
                    psi.EnvironmentVariables["HTTP_PROXY"] = proxyUrl;
                    psi.EnvironmentVariables["HTTPS_PROXY"] = proxyUrl;
                    psi.EnvironmentVariables["ALL_PROXY"] = proxyUrl;
                    psi.EnvironmentVariables["NO_PROXY"] = noProxy;
                    psi.EnvironmentVariables["NODE_USE_ENV_PROXY"] = "1";
                }

                using (Process proc = Process.Start(psi))
                {
                    result.Success = true;
                    result.LaunchedPid = proc != null ? (uint)proc.Id : 0;
                    result.Message = string.Format("已启动独立版 ChatGPT: {0} (PID={1})", exePath, result.LaunchedPid);
                    AppLogger.Info("Launcher", result.Message);
                    return result;
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "启动独立版 ChatGPT 失败: " + ex.Message;
                AppLogger.Error("Launcher", result.Message);
                return result;
            }
        }

        private static string BuildEffectiveProxyUrl(ProxyConfig cfg, int effectiveProxyPort)
        {
            if (cfg != null && cfg.bridge != null && !cfg.bridge.enabled)
            {
                if (cfg.proxy != null && cfg.proxy.enabled && !string.Equals(cfg.proxy.type, "direct", StringComparison.OrdinalIgnoreCase))
                {
                    string scheme = string.Equals(cfg.proxy.type, "socks5", StringComparison.OrdinalIgnoreCase) ? "socks5" : "http";
                    string host = string.IsNullOrWhiteSpace(cfg.proxy.host) ? "127.0.0.1" : cfg.proxy.host.Trim();
                    int port = effectiveProxyPort > 0 ? effectiveProxyPort : cfg.proxy.port;
                    if (port > 0)
                    {
                        return string.Format("{0}://{1}:{2}", scheme, host, port);
                    }
                    return "";
                }

                if (effectiveProxyPort > 0)
                {
                    return string.Format("http://127.0.0.1:{0}", effectiveProxyPort);
                }
                return "";
            }

            if (effectiveProxyPort > 0)
            {
                return string.Format("http://127.0.0.1:{0}", effectiveProxyPort);
            }
            if (cfg != null && cfg.bridge != null && cfg.bridge.listen_port > 0)
            {
                return string.Format("http://127.0.0.1:{0}", cfg.bridge.listen_port);
            }
            return "";
        }

        private static void EnsureRunningChatGptUsesProxy(string expectedProxyUrl)
        {
            if (string.IsNullOrWhiteSpace(expectedProxyUrl))
            {
                return;
            }

            Process[] procs = Process.GetProcessesByName("ChatGPT");
            if (procs == null || procs.Length == 0)
            {
                return;
            }

            bool hasMatchingProxy = false;
            try
            {
                for (int i = 0; i < procs.Length; i++)
                {
                    string cmd = TryGetProcessCommandLine(procs[i].Id);
                    if (!string.IsNullOrEmpty(cmd) &&
                        cmd.IndexOf("--proxy-server", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        cmd.IndexOf(expectedProxyUrl, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        hasMatchingProxy = true;
                        break;
                    }
                }
            }
            finally
            {
                DisposeProcessArray(procs);
            }

            if (hasMatchingProxy)
            {
                AppLogger.Info("Launcher", string.Format("检测到 ChatGPT 已携带目标代理参数 ({0}) 运行，将直接前置激活窗口。", expectedProxyUrl));
                return;
            }

            AppLogger.Info("Launcher", string.Format("检测到运行中的 ChatGPT 未配置目标代理 ({0})，正在重启以注入代理参数...", expectedProxyUrl));
            StopRunningChatGpt(5000);
            Thread.Sleep(250);
        }

        internal static string TryGetProcessCommandLine(int pid)
        {
            if (pid <= 0)
            {
                return null;
            }

            const uint ProcessQueryLimitedInformation = 0x1000;
            const int ProcessCommandLineInformation = 60;
            IntPtr hProcess = OpenProcess(ProcessQueryLimitedInformation, false, pid);
            if (hProcess == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                int needed = 0;
                byte[] buf = new byte[4096];
                int status = NtQueryInformationProcess(hProcess, ProcessCommandLineInformation, buf, buf.Length, out needed);
                if (status != 0 && needed > buf.Length && needed <= 65536)
                {
                    buf = new byte[needed];
                    status = NtQueryInformationProcess(hProcess, ProcessCommandLineInformation, buf, buf.Length, out needed);
                }

                int headerSize = IntPtr.Size == 8 ? 16 : 8;
                if (status != 0 || needed < headerSize)
                {
                    return null;
                }

                ushort byteLen = BitConverter.ToUInt16(buf, 0);
                if (byteLen == 0)
                {
                    return "";
                }
                if (headerSize + byteLen > needed || headerSize + byteLen > buf.Length)
                {
                    return null;
                }

                return Encoding.Unicode.GetString(buf, headerSize, byteLen);
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                CloseHandle(hProcess);
            }
        }

        private static void BroadcastEnvironmentChange()
        {
            // Async fire-and-forget: HWND_BROADCAST sends sequentially across hung top-level windows
            // and can block Launch/UI threads for 25+ seconds if done synchronously.
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                try
                {
                    UIntPtr ignored;
                    SendMessageTimeout(
                        new IntPtr(HWND_BROADCAST),
                        WM_SETTINGCHANGE,
                        IntPtr.Zero,
                        "Environment",
                        SMTO_ABORTIFHUNG,
                        500,
                        out ignored);
                }
                catch (Exception)
                {
                }
            });
        }

        private static void DisposeProcessArray(Process[] procs)
        {
            if (procs == null)
            {
                return;
            }
            for (int i = 0; i < procs.Length; i++)
            {
                try { procs[i].Dispose(); } catch (Exception) { }
            }
        }
    }
}
