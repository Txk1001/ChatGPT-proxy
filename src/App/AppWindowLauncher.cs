using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using ChatGptProxy.Core;

namespace ChatGptProxy.App
{
    public static class AppWindowLauncher
    {
        public static bool OpenConsoleWindow(string urlWithToken)
        {
            if (string.IsNullOrWhiteSpace(urlWithToken))
            {
                return false;
            }

            string edgePath = FindEdgeExecutable();
            if (!string.IsNullOrEmpty(edgePath))
            {
                try
                {
                    string profileDir = Path.Combine(ConfigStore.GetBaseDataDirectory(), "webui-profile");
                    if (!Directory.Exists(profileDir))
                    {
                        Directory.CreateDirectory(profileDir);
                    }

                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = edgePath;
                    psi.Arguments = string.Format(
                        "--app=\"{0}\" --user-data-dir=\"{1}\" --window-size=1080,760",
                        urlWithToken,
                        profileDir);
                    psi.UseShellExecute = false;

                    using (Process proc = Process.Start(psi))
                    {
                        AppLogger.Info("WebUI", "已通过 Edge --app 模式打开侧边栏控制台窗口。");
                        return proc != null;
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("WebUI", "启动 Edge --app 窗口失败，将回退默认浏览器: " + ex.Message);
                }
            }

            try
            {
                ProcessStartInfo fallback = new ProcessStartInfo(urlWithToken);
                fallback.UseShellExecute = true;
                using (Process proc = Process.Start(fallback))
                {
                    AppLogger.Info("WebUI", "已通过默认浏览器打开控制台页面。");
                    return proc != null || true;
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("WebUI", "打开控制台页面失败: " + ex.Message);
                return false;
            }
        }

        public static string FindEdgeExecutable()
        {
            List<string> candidates = new List<string>();

            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            if (!string.IsNullOrEmpty(pf86))
            {
                candidates.Add(Path.Combine(pf86, "Microsoft", "Edge", "Application", "msedge.exe"));
            }
            if (!string.IsNullOrEmpty(pf))
            {
                candidates.Add(Path.Combine(pf, "Microsoft", "Edge", "Application", "msedge.exe"));
            }
            if (!string.IsNullOrEmpty(localApp))
            {
                candidates.Add(Path.Combine(localApp, "Microsoft", "Edge", "Application", "msedge.exe"));
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                if (!string.IsNullOrEmpty(candidates[i]) && File.Exists(candidates[i]))
                {
                    return candidates[i];
                }
            }

            string fromReg = ReadAppPathsRegistry(Registry.LocalMachine);
            if (!string.IsNullOrEmpty(fromReg) && File.Exists(fromReg))
            {
                return fromReg;
            }

            fromReg = ReadAppPathsRegistry(Registry.CurrentUser);
            if (!string.IsNullOrEmpty(fromReg) && File.Exists(fromReg))
            {
                return fromReg;
            }

            return "";
        }

        private static string ReadAppPathsRegistry(RegistryKey root)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe", false))
                {
                    if (key != null)
                    {
                        string val = key.GetValue("") as string;
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            return val.Trim().Trim('"');
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            return "";
        }
    }
}
