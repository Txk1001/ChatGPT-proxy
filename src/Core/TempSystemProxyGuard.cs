using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace ChatGptProxy.Core
{
    public class TempSysProxyStatus
    {
        public TempSysProxyStatus()
        {
            BackupFile = "";
            OriginalServer = "";
            ExpiresAtUtc = "";
        }

        public bool Active { get; set; }
        public string BackupFile { get; set; }
        public int OriginalEnable { get; set; }
        public string OriginalServer { get; set; }
        public string ExpiresAtUtc { get; set; }
    }

    public static class TempSystemProxyGuard
    {
        private const string InternetSettingsSubKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
        private const int INTERNET_OPTION_REFRESH = 37;
        private const int INTERNET_OPTION_SETTINGS_CHANGED = 39;

        private static readonly object _lock = new object();

        [DllImport("wininet.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool InternetSetOption(
            IntPtr hInternet,
            int dwOption,
            IntPtr lpBuffer,
            int dwBufferLength);

        private class SysProxyBackupRecord
        {
            public SysProxyBackupRecord()
            {
                OriginalServer = "";
                OriginalOverride = "";
                ExpiresAtUtc = "";
                AppliedProxy = "";
            }

            public int OriginalEnable { get; set; }
            public bool OriginalEnableExisted { get; set; }
            public string OriginalServer { get; set; }
            public bool OriginalServerExisted { get; set; }
            public string OriginalOverride { get; set; }
            public bool OriginalOverrideExisted { get; set; }
            public string ExpiresAtUtc { get; set; }
            public string AppliedProxy { get; set; }
        }

        public static string GetBackupFilePath()
        {
            return Path.Combine(ConfigStore.GetBaseDataDirectory(), "sysproxy-backup.json");
        }

        public static bool IsBackupPresent()
        {
            return File.Exists(GetBackupFilePath());
        }

        public static TempSysProxyStatus GetStatus()
        {
            string backupPath = GetBackupFilePath();
            TempSysProxyStatus status = new TempSysProxyStatus();
            status.BackupFile = backupPath;

            lock (_lock)
            {
                if (!File.Exists(backupPath))
                {
                    status.Active = false;
                    return status;
                }

                SysProxyBackupRecord rec = ReadBackupRecord(backupPath);
                status.Active = true;
                if (rec != null)
                {
                    status.OriginalEnable = rec.OriginalEnable;
                    status.OriginalServer = rec.OriginalServer ?? "";
                    status.ExpiresAtUtc = rec.ExpiresAtUtc ?? "";
                }
                return status;
            }
        }

        public static TempSysProxyStatus EnableTempProxy(string proxyHostPort, int durationSeconds)
        {
            if (string.IsNullOrWhiteSpace(proxyHostPort))
            {
                throw new ArgumentException("proxyHostPort cannot be empty.", "proxyHostPort");
            }
            int effectiveSeconds = durationSeconds <= 0 ? 20 : durationSeconds;
            string cleanProxy = proxyHostPort.Trim();
            string backupPath = GetBackupFilePath();
            string expiresUtc = DateTime.UtcNow.AddSeconds(effectiveSeconds).ToString("o");

            lock (_lock)
            {
                SysProxyBackupRecord record = null;
                if (File.Exists(backupPath))
                {
                    record = ReadBackupRecord(backupPath);
                }

                if (record == null)
                {
                    record = CaptureCurrentInternetSettings();
                }

                record.ExpiresAtUtc = expiresUtc;
                record.AppliedProxy = cleanProxy;
                WriteBackupRecord(backupPath, record);

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(InternetSettingsSubKey))
                {
                    if (key != null)
                    {
                        key.SetValue("ProxyEnable", 1, RegistryValueKind.DWord);
                        key.SetValue("ProxyServer", cleanProxy, RegistryValueKind.String);
                        key.SetValue("ProxyOverride", "localhost;127.*;10.*;172.16.*;192.168.*;<local>", RegistryValueKind.String);
                    }
                }

                RefreshWinINetSettings();

                AppLogger.Info("SysProxyGuard", string.Format(
                    "已启用临时系统代理: {0} (duration={1}s, original_enable={2}, original_server={3})",
                    cleanProxy,
                    effectiveSeconds,
                    record.OriginalEnable,
                    string.IsNullOrEmpty(record.OriginalServer) ? "<empty>" : record.OriginalServer));

                TempSysProxyStatus status = new TempSysProxyStatus();
                status.Active = true;
                status.BackupFile = backupPath;
                status.OriginalEnable = record.OriginalEnable;
                status.OriginalServer = record.OriginalServer ?? "";
                status.ExpiresAtUtc = expiresUtc;
                return status;
            }
        }

        public static bool RestoreIfBackedUp()
        {
            string backupPath = GetBackupFilePath();
            lock (_lock)
            {
                if (!File.Exists(backupPath))
                {
                    return false;
                }

                SysProxyBackupRecord record = ReadBackupRecord(backupPath);
                if (record == null)
                {
                    record = new SysProxyBackupRecord();
                    record.OriginalEnable = 0;
                    record.OriginalEnableExisted = true;
                    record.OriginalServerExisted = false;
                    record.OriginalOverrideExisted = false;
                }

                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(InternetSettingsSubKey, true))
                {
                    if (key != null)
                    {
                        if (record.OriginalEnableExisted)
                        {
                            key.SetValue("ProxyEnable", record.OriginalEnable, RegistryValueKind.DWord);
                        }
                        else
                        {
                            key.SetValue("ProxyEnable", 0, RegistryValueKind.DWord);
                        }

                        if (record.OriginalServerExisted)
                        {
                            key.SetValue("ProxyServer", record.OriginalServer ?? "", RegistryValueKind.String);
                        }
                        else
                        {
                            try { key.DeleteValue("ProxyServer", false); } catch (Exception) { }
                        }

                        if (record.OriginalOverrideExisted)
                        {
                            key.SetValue("ProxyOverride", record.OriginalOverride ?? "", RegistryValueKind.String);
                        }
                        else
                        {
                            try { key.DeleteValue("ProxyOverride", false); } catch (Exception) { }
                        }
                    }
                }

                RefreshWinINetSettings();

                try
                {
                    File.Delete(backupPath);
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("SysProxyGuard", "删除系统代理备份文件失败: " + ex.Message);
                }

                AppLogger.Info("SysProxyGuard", string.Format(
                    "已还原系统代理设置 (ProxyEnable={0}, ProxyServer={1})",
                    record.OriginalEnable,
                    string.IsNullOrEmpty(record.OriginalServer) ? "<empty>" : record.OriginalServer));
                return true;
            }
        }

        public static void SpawnDetachedRestoreWatchdog(string cliExePath, int delaySeconds)
        {
            string exePath = cliExePath;
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                if (!string.IsNullOrEmpty(baseDir))
                {
                    exePath = Path.Combine(baseDir, "ChatGPTProxyCli.exe");
                }
            }

            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            {
                AppLogger.Warn("SysProxyGuard", "未找到 ChatGPTProxyCli.exe，无法拉起临时系统代理看门狗进程。");
                return;
            }

            int delay = Math.Max(1, delaySeconds);
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exePath;
                psi.Arguments = string.Format("--restore-sysproxy --delay {0}", delay);
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.UseShellExecute = false;

                Process proc = Process.Start(psi);
                int pid = proc != null ? proc.Id : 0;
                if (proc != null)
                {
                    proc.Dispose();
                }

                AppLogger.Info("SysProxyGuard", string.Format(
                    "已拉起独立系统代理恢复看门狗 (PID={0}, delay={1}s)", pid, delay));
            }
            catch (Exception ex)
            {
                AppLogger.Error("SysProxyGuard", "拉起系统代理恢复看门狗失败: " + ex.Message);
            }
        }

        private static SysProxyBackupRecord CaptureCurrentInternetSettings()
        {
            SysProxyBackupRecord rec = new SysProxyBackupRecord();
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(InternetSettingsSubKey, false))
            {
                if (key != null)
                {
                    object enableObj = key.GetValue("ProxyEnable", null);
                    if (enableObj != null)
                    {
                        rec.OriginalEnableExisted = true;
                        try
                        {
                            rec.OriginalEnable = Convert.ToInt32(enableObj);
                        }
                        catch (Exception)
                        {
                            rec.OriginalEnable = 0;
                        }
                    }

                    object serverObj = key.GetValue("ProxyServer", null);
                    if (serverObj != null)
                    {
                        rec.OriginalServerExisted = true;
                        rec.OriginalServer = serverObj.ToString();
                    }

                    object overrideObj = key.GetValue("ProxyOverride", null);
                    if (overrideObj != null)
                    {
                        rec.OriginalOverrideExisted = true;
                        rec.OriginalOverride = overrideObj.ToString();
                    }
                }
            }
            return rec;
        }

        private static SysProxyBackupRecord ReadBackupRecord(string backupPath)
        {
            try
            {
                string json = File.ReadAllText(backupPath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return null;
                }
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                return serializer.Deserialize<SysProxyBackupRecord>(json);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("SysProxyGuard", "读取 sysproxy-backup.json 失败: " + ex.Message);
                return null;
            }
        }

        private static void WriteBackupRecord(string backupPath, SysProxyBackupRecord record)
        {
            string dir = Path.GetDirectoryName(backupPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string json = ConfigStore.FormatJson(serializer.Serialize(record));
            string tmpPath = backupPath + ".tmp";
            byte[] bytes = new UTF8Encoding(false).GetBytes(json);

            using (FileStream fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }

            if (File.Exists(backupPath))
            {
                try
                {
                    File.Replace(tmpPath, backupPath, null, true);
                }
                catch (Exception)
                {
                    File.Copy(tmpPath, backupPath, true);
                    try { File.Delete(tmpPath); } catch (Exception) { }
                }
            }
            else
            {
                File.Move(tmpPath, backupPath);
            }
        }

        private static void RefreshWinINetSettings()
        {
            try
            {
                InternetSetOption(IntPtr.Zero, INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
                InternetSetOption(IntPtr.Zero, INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("SysProxyGuard", "WinINet InternetSetOption 刷新失败: " + ex.Message);
            }
        }
    }
}
