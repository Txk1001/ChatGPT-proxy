using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ChatGptProxy.Core
{
    public class CodexFixResult
    {
        public CodexFixResult()
        {
            ConfigPath = "";
            ActionTaken = "none";
            Message = "";
        }

        public string ConfigPath { get; set; }
        public bool Exists { get; set; }
        public bool WasCompliant { get; set; }
        public bool Fixed { get; set; }
        public string ActionTaken { get; set; }
        public string Message { get; set; }
    }

    public class ShortcutActionResult
    {
        public ShortcutActionResult()
        {
            Message = "";
        }

        public bool Success { get; set; }
        public int BackedUpCount { get; set; }
        public int CreatedCount { get; set; }
        public int RestoredCount { get; set; }
        public string Message { get; set; }
    }

    public class DoctorCheckItem
    {
        public DoctorCheckItem()
        {
            Id = "";
            Name = "";
            Status = "info";
            Detail = "";
            Suggestion = "";
        }

        public string Id { get; set; }
        public string Name { get; set; }
        public string Status { get; set; }
        public string Detail { get; set; }
        public string Suggestion { get; set; }
    }

    public class DoctorReport
    {
        public DoctorReport()
        {
            Timestamp = "";
            OverallStatus = "ok";
            Checks = new List<DoctorCheckItem>();
            DetectedProxies = new List<DetectedProxy>();
        }

        public string Timestamp { get; set; }
        public string OverallStatus { get; set; }
        public ChatGptInstallInfo ChatGpt { get; set; }
        public CodexFixResult CodexConfig { get; set; }
        public ConnectivityResult UpstreamConnectivity { get; set; }
        public List<DetectedProxy> DetectedProxies { get; set; }
        public List<DoctorCheckItem> Checks { get; set; }
    }

    public static class CodexConfigFixer
    {
        private static readonly Regex RespectSystemProxyRegex = new Regex(
            @"^\s*respect_system_proxy\s*=\s*(.+?)\s*(?:#.*)?$",
            RegexOptions.Compiled);

        public static string GetCodexConfigPath()
        {
            string codexHome = Environment.GetEnvironmentVariable("CODEX_HOME");
            if (!string.IsNullOrWhiteSpace(codexHome))
            {
                return Path.Combine(codexHome.Trim(), "config.toml");
            }

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(userProfile, ".codex", "config.toml");
        }

        public static CodexFixResult InspectAndFix(bool applyFix)
        {
            return InspectAndFix(applyFix, null);
        }

        public static CodexFixResult InspectAndFix(bool applyFix, string customTomlPath)
        {
            CodexFixResult result = new CodexFixResult();
            string path = string.IsNullOrWhiteSpace(customTomlPath)
                ? GetCodexConfigPath()
                : Path.GetFullPath(customTomlPath.Trim());
            result.ConfigPath = path;

            try
            {
                if (!File.Exists(path))
                {
                    result.Exists = false;
                    result.WasCompliant = false;
                    if (!applyFix)
                    {
                        result.Fixed = false;
                        result.ActionTaken = "none";
                        result.Message = "未找到 .codex/config.toml，尚无 respect_system_proxy = true 配置。";
                        return result;
                    }

                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    WriteUtf8NoBom(path, "respect_system_proxy = true\r\n");
                    result.Exists = true;
                    result.Fixed = true;
                    result.ActionTaken = "created";
                    result.Message = "已创建 config.toml（UTF-8 无 BOM）并写入顶层 respect_system_proxy = true。";
                    AppLogger.Info("CodexConfig", result.Message + " -> " + path);
                    return result;
                }

                result.Exists = true;
                string raw = ReadUtf8StripBom(path);
                string lineEnding = raw.Contains("\r\n") ? "\r\n" : "\n";

                string normalized = raw.Replace("\r\n", "\n");
                bool hadTrailingNewline = normalized.EndsWith("\n");
                string[] splitLines = normalized.Split('\n');
                List<string> lines = new List<string>(splitLines);
                if (hadTrailingNewline && lines.Count > 0 && lines[lines.Count - 1] == "")
                {
                    lines.RemoveAt(lines.Count - 1);
                }

                int firstSectionIdx = lines.Count;
                for (int i = 0; i < lines.Count; i++)
                {
                    string trimmed = lines[i].Trim();
                    if (trimmed.StartsWith("[", StringComparison.Ordinal))
                    {
                        firstSectionIdx = i;
                        break;
                    }
                }

                int existingIdx = -1;
                string existingValue = "";
                for (int i = 0; i < firstSectionIdx; i++)
                {
                    string trimmed = lines[i].Trim();
                    if (trimmed.StartsWith("#", StringComparison.Ordinal) || trimmed.Length == 0)
                    {
                        continue;
                    }
                    Match m = RespectSystemProxyRegex.Match(lines[i]);
                    if (m.Success)
                    {
                        existingIdx = i;
                        existingValue = m.Groups[1].Value.Trim();
                        break;
                    }
                }

                if (existingIdx >= 0 && existingValue == "true")
                {
                    result.WasCompliant = true;
                    result.Fixed = false;
                    result.ActionTaken = "already_ok";
                    result.Message = "config.toml 顶层表已包含 respect_system_proxy = true。";
                    return result;
                }

                result.WasCompliant = false;
                if (!applyFix)
                {
                    result.Fixed = false;
                    result.ActionTaken = "none";
                    result.Message = existingIdx >= 0
                        ? string.Format("config.toml 顶层 respect_system_proxy 当前为 '{0}'，需要修正为 true。", existingValue)
                        : "config.toml 顶层表缺少 respect_system_proxy = true。";
                    return result;
                }

                if (existingIdx >= 0)
                {
                    lines[existingIdx] = "respect_system_proxy = true";
                    result.ActionTaken = "updated";
                    result.Message = "已将 config.toml 顶层 respect_system_proxy 更新为 true（UTF-8 无 BOM）。";
                }
                else
                {
                    if (firstSectionIdx == 0)
                    {
                        lines.Insert(0, "respect_system_proxy = true");
                        if (lines.Count > 1 && !string.IsNullOrWhiteSpace(lines[1]))
                        {
                            lines.Insert(1, "");
                        }
                    }
                    else
                    {
                        int insertAt = firstSectionIdx;
                        while (insertAt > 0 && string.IsNullOrWhiteSpace(lines[insertAt - 1]))
                        {
                            insertAt--;
                        }
                        lines.Insert(insertAt, "respect_system_proxy = true");
                    }
                    result.ActionTaken = "inserted";
                    result.Message = "已在 config.toml 第一个 [section] 之前插入 respect_system_proxy = true（UTF-8 无 BOM）。";
                }

                StringBuilder output = new StringBuilder();
                for (int i = 0; i < lines.Count; i++)
                {
                    output.Append(lines[i]);
                    if (i < lines.Count - 1 || hadTrailingNewline || lines.Count > 0)
                    {
                        output.Append(lineEnding);
                    }
                }

                WriteUtf8NoBom(path, output.ToString());
                result.Fixed = true;
                AppLogger.Info("CodexConfig", result.Message + " -> " + path);
                return result;
            }
            catch (Exception ex)
            {
                result.Fixed = false;
                result.ActionTaken = "error";
                result.Message = "检查/修复 config.toml 失败: " + ex.Message;
                AppLogger.Error("CodexConfig", result.Message);
                return result;
            }
        }

        private static string ReadUtf8StripBom(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            int offset = 0;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                offset = 3;
            }
            return Encoding.UTF8.GetString(bytes, offset, bytes.Length - offset);
        }

        private static void WriteUtf8NoBom(string path, string content)
        {
            string tmpPath = path + ".tmp";
            byte[] bytes = new UTF8Encoding(false).GetBytes(content);
            using (FileStream fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tmpPath, path, null, true);
                }
                catch (Exception)
                {
                    File.Copy(tmpPath, path, true);
                    try { File.Delete(tmpPath); } catch (Exception) { }
                }
            }
            else
            {
                File.Move(tmpPath, path);
            }
        }
    }

    public static class ShortcutManager
    {
        private class ShortcutBackupEntry
        {
            public ShortcutBackupEntry()
            {
                OriginalPath = "";
                BackupFileName = "";
                CreatedShortcutPath = "";
                Action = "";
            }

            public string OriginalPath { get; set; }
            public string BackupFileName { get; set; }
            public string CreatedShortcutPath { get; set; }
            public string Action { get; set; }
        }

        private class ShortcutBackupManifest
        {
            public ShortcutBackupManifest()
            {
                Entries = new List<ShortcutBackupEntry>();
            }

            public List<ShortcutBackupEntry> Entries { get; set; }
        }

        public static string GetBackupDirectory()
        {
            return Path.Combine(ConfigStore.GetBaseDataDirectory(), "shortcut-backups");
        }

        private static string GetManifestPath()
        {
            return Path.Combine(GetBackupDirectory(), "manifest.json");
        }

        public static ShortcutActionResult TakeOverShortcuts(string launcherExePath)
        {
            ShortcutActionResult result = new ShortcutActionResult();
            string exePath = launcherExePath;
            if (string.IsNullOrWhiteSpace(exePath))
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                exePath = Path.Combine(baseDir ?? ".", "ChatGPTProxy.exe");
            }
            exePath = Path.GetFullPath(exePath);

            if (!File.Exists(exePath))
            {
                result.Success = false;
                result.Message = "未找到启动器可执行文件: " + exePath;
                return result;
            }

            try
            {
                string backupDir = GetBackupDirectory();
                if (!Directory.Exists(backupDir))
                {
                    Directory.CreateDirectory(backupDir);
                }

                ShortcutBackupManifest manifest = LoadManifest();
                List<string> foundLinks = FindChatGptShortcuts();
                string workDir = Path.GetDirectoryName(exePath) ?? "";

                for (int i = 0; i < foundLinks.Count; i++)
                {
                    string lnkPath = foundLinks[i];
                    try
                    {
                        ShortcutBackupEntry existing = FindEntryByOriginalPath(manifest, lnkPath);
                        string iconLoc = ReadShortcutIconOrTarget(lnkPath);
                        if (string.IsNullOrWhiteSpace(iconLoc))
                        {
                            iconLoc = exePath + ",0";
                        }

                        if (existing == null)
                        {
                            string backupFileName = string.Format("{0}_{1}.bak",
                                manifest.Entries.Count + 1,
                                SanitizeFileName(Path.GetFileName(lnkPath)));
                            string backupFullPath = Path.Combine(backupDir, backupFileName);
                            File.Copy(lnkPath, backupFullPath, true);

                            existing = new ShortcutBackupEntry();
                            existing.OriginalPath = lnkPath;
                            existing.BackupFileName = backupFileName;
                            existing.Action = "replaced";
                            manifest.Entries.Add(existing);
                            result.BackedUpCount++;
                        }

                        WriteShortcut(lnkPath, exePath, "--launch", workDir, iconLoc, "ChatGPT (via ChatGPT-proxy)");
                    }
                    catch (UnauthorizedAccessException)
                    {
                        AppLogger.Warn("Shortcut", "无权限修改系统公共快捷方式，已跳过: " + lnkPath);
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Warn("Shortcut", string.Format("接管快捷方式失败 ({0}): {1}", lnkPath, ex.Message));
                    }
                }

                string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (!string.IsNullOrEmpty(desktopDir) && Directory.Exists(desktopDir))
                {
                    string proxyShortcutPath = Path.Combine(desktopDir, "ChatGPT (代理).lnk");
                    string iconPath = exePath + ",0";
                    WriteShortcut(proxyShortcutPath, exePath, "--launch", workDir, iconPath, "通过 ChatGPT-proxy 启动 ChatGPT");

                    if (FindEntryByCreatedPath(manifest, proxyShortcutPath) == null)
                    {
                        ShortcutBackupEntry created = new ShortcutBackupEntry();
                        created.CreatedShortcutPath = proxyShortcutPath;
                        created.Action = "created";
                        manifest.Entries.Add(created);
                    }
                    result.CreatedCount++;
                }

                SaveManifest(manifest);
                result.Success = true;
                result.Message = string.Format(
                    "快捷方式接管完成：已备份原快捷方式 {0} 个，已创建代理快捷方式 {1} 个。",
                    result.BackedUpCount,
                    result.CreatedCount);
                AppLogger.Info("Shortcut", result.Message);
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "快捷方式接管失败: " + ex.Message;
                AppLogger.Error("Shortcut", result.Message);
                return result;
            }
        }

        public static ShortcutActionResult RestoreShortcuts()
        {
            ShortcutActionResult result = new ShortcutActionResult();
            string manifestPath = GetManifestPath();
            string backupDir = GetBackupDirectory();

            if (!File.Exists(manifestPath))
            {
                result.Success = true;
                result.RestoredCount = 0;
                result.Message = "未检测到快捷方式备份清单，无需还原。";
                return result;
            }

            try
            {
                ShortcutBackupManifest manifest = LoadManifest();
                for (int i = 0; i < manifest.Entries.Count; i++)
                {
                    ShortcutBackupEntry entry = manifest.Entries[i];
                    if (entry.Action == "replaced" &&
                        !string.IsNullOrEmpty(entry.OriginalPath) &&
                        !string.IsNullOrEmpty(entry.BackupFileName))
                    {
                        string backupFullPath = Path.Combine(backupDir, entry.BackupFileName);
                        if (File.Exists(backupFullPath))
                        {
                            try
                            {
                                string parent = Path.GetDirectoryName(entry.OriginalPath);
                                if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
                                {
                                    Directory.CreateDirectory(parent);
                                }
                                File.Copy(backupFullPath, entry.OriginalPath, true);
                                File.Delete(backupFullPath);
                                result.RestoredCount++;
                            }
                            catch (Exception ex)
                            {
                                AppLogger.Warn("Shortcut", string.Format("还原快捷方式失败 ({0}): {1}", entry.OriginalPath, ex.Message));
                            }
                        }
                    }
                    else if (entry.Action == "created" && !string.IsNullOrEmpty(entry.CreatedShortcutPath))
                    {
                        try
                        {
                            if (File.Exists(entry.CreatedShortcutPath))
                            {
                                File.Delete(entry.CreatedShortcutPath);
                            }
                        }
                        catch (Exception ex)
                        {
                            AppLogger.Warn("Shortcut", string.Format("删除代理快捷方式失败 ({0}): {1}", entry.CreatedShortcutPath, ex.Message));
                        }
                    }
                }

                try { File.Delete(manifestPath); } catch (Exception) { }
                try
                {
                    if (Directory.Exists(backupDir) && Directory.GetFileSystemEntries(backupDir).Length == 0)
                    {
                        Directory.Delete(backupDir);
                    }
                }
                catch (Exception)
                {
                }

                result.Success = true;
                result.Message = string.Format("已无损还原 {0} 个原始快捷方式，并清理新增代理快捷方式。", result.RestoredCount);
                AppLogger.Info("Shortcut", result.Message);
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "还原快捷方式失败: " + ex.Message;
                AppLogger.Error("Shortcut", result.Message);
                return result;
            }
        }

        private static List<string> FindChatGptShortcuts()
        {
            List<string> results = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            List<string> roots = new List<string>();
            AddIfValid(roots, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            AddIfValid(roots, Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));
            AddIfValid(roots, Environment.GetFolderPath(Environment.SpecialFolder.Programs));

            for (int i = 0; i < roots.Count; i++)
            {
                ScanDirectoryForShortcuts(roots[i], results, seen);
            }
            return results;
        }

        private static void AddIfValid(List<string> list, string dir)
        {
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
            {
                list.Add(dir);
            }
        }

        private static void ScanDirectoryForShortcuts(string dir, List<string> results, HashSet<string> seen)
        {
            try
            {
                string[] files = Directory.GetFiles(dir, "*.lnk", SearchOption.TopDirectoryOnly);
                for (int i = 0; i < files.Length; i++)
                {
                    string file = files[i];
                    if (seen.Contains(file))
                    {
                        continue;
                    }
                    if (IsTargetChatGptShortcut(file))
                    {
                        seen.Add(file);
                        results.Add(file);
                    }
                }

                string[] subDirs = Directory.GetDirectories(dir);
                for (int i = 0; i < subDirs.Length; i++)
                {
                    ScanDirectoryForShortcuts(subDirs[i], results, seen);
                }
            }
            catch (Exception)
            {
            }
        }

        private static bool IsTargetChatGptShortcut(string lnkPath)
        {
            string name = Path.GetFileNameWithoutExtension(lnkPath) ?? "";
            if (name.IndexOf("ChatGPT-proxy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("ChatGPTProxy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("ChatGPT (代理)", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            if (name.IndexOf("ChatGPT", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            try
            {
                byte[] raw = File.ReadAllBytes(lnkPath);
                string ascii = Encoding.ASCII.GetString(raw);
                string utf16 = Encoding.Unicode.GetString(raw);
                if (ascii.IndexOf("OpenAI.Codex", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    utf16.IndexOf("OpenAI.Codex", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        private static string ReadShortcutIconOrTarget(string lnkPath)
        {
            object shell = null;
            object shortcut = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell", true);
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type scType = shortcut.GetType();

                string icon = scType.InvokeMember("IconLocation", BindingFlags.GetProperty, null, shortcut, null) as string;
                if (!string.IsNullOrWhiteSpace(icon) && !icon.StartsWith(",", StringComparison.Ordinal))
                {
                    return icon;
                }

                string target = scType.InvokeMember("TargetPath", BindingFlags.GetProperty, null, shortcut, null) as string;
                if (!string.IsNullOrWhiteSpace(target) && File.Exists(target))
                {
                    return target + ",0";
                }
                return "";
            }
            catch (Exception)
            {
                return "";
            }
            finally
            {
                ReleaseComQuiet(shortcut);
                ReleaseComQuiet(shell);
            }
        }

        private static void WriteShortcut(
            string lnkPath,
            string targetPath,
            string arguments,
            string workingDirectory,
            string iconLocation,
            string description)
        {
            object shell = null;
            object shortcut = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell", true);
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type scType = shortcut.GetType();

                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments ?? "" });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDirectory ?? "" });
                if (!string.IsNullOrWhiteSpace(iconLocation))
                {
                    scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconLocation });
                }
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description ?? "" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            finally
            {
                ReleaseComQuiet(shortcut);
                ReleaseComQuiet(shell);
            }
        }

        private static ShortcutBackupManifest LoadManifest()
        {
            string path = GetManifestPath();
            if (!File.Exists(path))
            {
                return new ShortcutBackupManifest();
            }
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                ShortcutBackupManifest m = serializer.Deserialize<ShortcutBackupManifest>(json);
                return m ?? new ShortcutBackupManifest();
            }
            catch (Exception)
            {
                return new ShortcutBackupManifest();
            }
        }

        private static void SaveManifest(ShortcutBackupManifest manifest)
        {
            string path = GetManifestPath();
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string json = ConfigStore.FormatJson(serializer.Serialize(manifest));
            File.WriteAllText(path, json, new UTF8Encoding(false));
        }

        private static ShortcutBackupEntry FindEntryByOriginalPath(ShortcutBackupManifest manifest, string originalPath)
        {
            for (int i = 0; i < manifest.Entries.Count; i++)
            {
                if (string.Equals(manifest.Entries[i].OriginalPath, originalPath, StringComparison.OrdinalIgnoreCase))
                {
                    return manifest.Entries[i];
                }
            }
            return null;
        }

        private static ShortcutBackupEntry FindEntryByCreatedPath(ShortcutBackupManifest manifest, string createdPath)
        {
            for (int i = 0; i < manifest.Entries.Count; i++)
            {
                if (string.Equals(manifest.Entries[i].CreatedShortcutPath, createdPath, StringComparison.OrdinalIgnoreCase))
                {
                    return manifest.Entries[i];
                }
            }
            return null;
        }

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                bool bad = false;
                for (int j = 0; j < invalid.Length; j++)
                {
                    if (c == invalid[j])
                    {
                        bad = true;
                        break;
                    }
                }
                sb.Append(bad ? '_' : c);
            }
            return sb.ToString();
        }

        private static void ReleaseComQuiet(object obj)
        {
            if (obj != null && Marshal.IsComObject(obj))
            {
                try
                {
                    Marshal.ReleaseComObject(obj);
                }
                catch (Exception)
                {
                }
            }
        }
    }

    public static class DoctorService
    {
        public static DoctorReport RunDiagnostics(ProxyConfig cfg, bool applyFixes)
        {
            ProxyConfig effective = cfg ?? ConfigStore.Load();
            effective.Normalize();

            DoctorReport report = new DoctorReport();
            report.Timestamp = DateTime.UtcNow.ToString("o");

            // 1. ChatGPT installation check
            ChatGptInstallInfo install = ChatGptLocator.DetectWithMode(
                effective.launch.custom_exe_path,
                effective.launch.target_mode);
            report.ChatGpt = install;

            DoctorCheckItem installCheck = new DoctorCheckItem();
            installCheck.Id = "chatgpt_install";
            installCheck.Name = "ChatGPT Desktop 安装检测";
            if (install.IsInstalled)
            {
                installCheck.Status = "ok";
                installCheck.Detail = string.Format("已检测到 {0} 版本 {1} ({2})",
                    install.InstallType,
                    string.IsNullOrEmpty(install.Version) ? "unknown" : install.Version,
                    install.InstallType == "msix" ? install.AppUserModelId : install.ExecutablePath);
            }
            else
            {
                installCheck.Status = "fail";
                installCheck.Detail = "未检测到 Microsoft Store MSIX (OpenAI.Codex) 或独立版 ChatGPT.exe。";
                installCheck.Suggestion = "请从 Microsoft Store 安装 ChatGPT Desktop，或在配置中设置 launch.custom_exe_path。";
            }
            report.Checks.Add(installCheck);

            // 2. Codex config.toml check & optional fix
            bool shouldFixToml = applyFixes && effective.guard.auto_fix_codex_toml;
            CodexFixResult codexFix = CodexConfigFixer.InspectAndFix(shouldFixToml, null);
            report.CodexConfig = codexFix;

            DoctorCheckItem codexCheck = new DoctorCheckItem();
            codexCheck.Id = "codex_toml";
            codexCheck.Name = "Codex config.toml 代理配置";
            if (codexFix.ActionTaken == "error")
            {
                codexCheck.Status = "fail";
                codexCheck.Detail = codexFix.Message;
                codexCheck.Suggestion = "请检查 " + codexFix.ConfigPath + " 的文件权限或编码格式。";
            }
            else if (codexFix.WasCompliant || codexFix.Fixed)
            {
                codexCheck.Status = "ok";
                codexCheck.Detail = codexFix.Message;
            }
            else
            {
                codexCheck.Status = "warn";
                codexCheck.Detail = codexFix.Message;
                codexCheck.Suggestion = "运行 ChatGPTProxyCli.exe --doctor --fix，或在 config.toml 顶层添加 respect_system_proxy = true。";
            }
            report.Checks.Add(codexCheck);

            // 3. Local proxy port scan
            List<DetectedProxy> proxies = ProxyScanner.ScanLocalProxies();
            report.DetectedProxies = proxies;

            DoctorCheckItem scanCheck = new DoctorCheckItem();
            scanCheck.Id = "local_proxies";
            scanCheck.Name = "本机常见代理端口扫描";
            if (proxies.Count > 0)
            {
                scanCheck.Status = "ok";
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < proxies.Count; i++)
                {
                    if (i > 0) sb.Append("; ");
                    sb.AppendFormat("{0}:{1} ({2}, {3})",
                        proxies[i].Host,
                        proxies[i].Port,
                        proxies[i].ProtocolGuess,
                        string.IsNullOrEmpty(proxies[i].ProcessName) ? "pid=" + proxies[i].Pid : proxies[i].ProcessName);
                }
                scanCheck.Detail = "发现可用本机代理: " + sb.ToString();
            }
            else
            {
                scanCheck.Status = effective.proxy.enabled ? "warn" : "info";
                scanCheck.Detail = "常见本地代理端口 (7897/7890/10808/1080 等) 均未监听。";
                scanCheck.Suggestion = "若使用远程/自定义端口代理请忽略；否则请先启动您的代理客户端（Clash/v2rayN/sing-box 等）。";
            }
            report.Checks.Add(scanCheck);

            // 4. Upstream connectivity & TLS check
            DoctorCheckItem connCheck = new DoctorCheckItem();
            connCheck.Id = "upstream_connectivity";
            connCheck.Name = "上游代理至 chatgpt.com:443 连通性";

            if (effective.proxy.enabled && !string.Equals(effective.proxy.type, "direct", StringComparison.OrdinalIgnoreCase))
            {
                ConnectivityResult conn = ConnectivityTester.TestUpstream(effective.proxy, "chatgpt.com", 443, 6000, true);
                report.UpstreamConnectivity = conn;
                if (conn.Success && conn.TlsVerified)
                {
                    connCheck.Status = "ok";
                    connCheck.Detail = string.Format("通过 {0}://{1}:{2} 成功完成 TLS 握手，延迟 {3} ms。",
                        effective.proxy.type, effective.proxy.host, effective.proxy.port, conn.LatencyMs);
                }
                else
                {
                    connCheck.Status = "fail";
                    connCheck.Detail = string.Format("无法通过 {0}://{1}:{2} 连通 chatgpt.com:443: {3}",
                        effective.proxy.type, effective.proxy.host, effective.proxy.port, conn.ErrorMessage);
                    connCheck.Suggestion = "请确认代理客户端已运行、端口与协议类型(http/socks5)正确且节点可用。";
                }
            }
            else if (effective.guard.kill_switch)
            {
                ConnectivityResult blocked = new ConnectivityResult();
                blocked.Success = false;
                blocked.TargetHost = "chatgpt.com";
                blocked.TargetPort = 443;
                blocked.ProtocolDetected = "direct";
                blocked.ErrorMessage = "上游代理已禁用且 Kill Switch 已开启，本地桥接将阻止直连。";
                report.UpstreamConnectivity = blocked;

                connCheck.Status = "warn";
                connCheck.Detail = blocked.ErrorMessage;
                connCheck.Suggestion = "如需联网请启用上游代理，或按需关闭 guard.kill_switch。";
            }
            else
            {
                ConnectivityResult directConn = ConnectivityTester.TestUpstream(effective.proxy, "chatgpt.com", 443, 6000, true);
                report.UpstreamConnectivity = directConn;
                connCheck.Status = directConn.Success ? "ok" : "warn";
                connCheck.Detail = directConn.Success
                    ? string.Format("直连模式可到达 chatgpt.com:443，延迟 {0} ms。", directConn.LatencyMs)
                    : ("直连模式未连通 chatgpt.com:443: " + directConn.ErrorMessage);
                if (!directConn.Success)
                {
                    connCheck.Suggestion = "请配置并启用上游代理。";
                }
            }
            report.Checks.Add(connCheck);

            // 5. Leftover temp system proxy check
            DoctorCheckItem sysProxyCheck = new DoctorCheckItem();
            sysProxyCheck.Id = "temp_sysproxy_residual";
            sysProxyCheck.Name = "临时系统代理残留检查";
            if (TempSystemProxyGuard.IsBackupPresent())
            {
                if (applyFixes)
                {
                    bool restored = TempSystemProxyGuard.RestoreIfBackedUp();
                    sysProxyCheck.Status = restored ? "ok" : "warn";
                    sysProxyCheck.Detail = restored
                        ? "检测到遗留临时系统代理备份，已自动恢复原始系统代理设置。"
                        : "检测到遗留临时系统代理备份，但自动恢复未成功。";
                }
                else
                {
                    sysProxyCheck.Status = "warn";
                    sysProxyCheck.Detail = "检测到上次运行遗留的临时系统代理备份 (sysproxy-backup.json)。";
                    sysProxyCheck.Suggestion = "请运行 ChatGPTProxyCli.exe --restore 或 --doctor --fix 恢复原始系统代理。";
                }
            }
            else
            {
                sysProxyCheck.Status = "ok";
                sysProxyCheck.Detail = "未发现临时系统代理残留。";
            }
            report.Checks.Add(sysProxyCheck);

            // 6. Bridge config check
            DoctorCheckItem bridgeCheck = new DoctorCheckItem();
            bridgeCheck.Id = "bridge_config";
            bridgeCheck.Name = "本地透明桥接配置";
            bridgeCheck.Status = "ok";
            bridgeCheck.Detail = effective.bridge.enabled
                ? string.Format("已启用本地透明桥接 ({0}:{1}, kill_switch={2})",
                    effective.bridge.listen_host,
                    effective.bridge.listen_port == 0 ? "auto" : effective.bridge.listen_port.ToString(),
                    effective.guard.kill_switch)
                : "已禁用本地透明桥接，将直接向 ChatGPT 传递上游代理地址。";
            report.Checks.Add(bridgeCheck);

            // Compute OverallStatus
            string overall = "ok";
            for (int i = 0; i < report.Checks.Count; i++)
            {
                string st = report.Checks[i].Status;
                if (st == "fail")
                {
                    overall = "fail";
                    break;
                }
                if (st == "warn")
                {
                    overall = "warn";
                }
            }
            report.OverallStatus = overall;

            AppLogger.Info("Doctor", string.Format("诊断完成: overall={0}, checks={1}", report.OverallStatus, report.Checks.Count));
            return report;
        }
    }
}
