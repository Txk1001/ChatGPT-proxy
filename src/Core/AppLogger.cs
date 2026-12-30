using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ChatGptProxy.Core
{
    public static class AppLogger
    {
        private static readonly object _lock = new object();
        private static readonly List<string> _recentLines = new List<string>();
        private static string _lastLogPath = "";
        private static bool _consoleEcho = true;
        private const int MaxBufferedLines = 1000;

        private static readonly Regex UrlCredentialRegex = new Regex(
            @"([a-zA-Z][a-zA-Z0-9+.\-]*://)([^:\s@/]+):([^\s/]+)@(\[[^\]]+\]|[^\s/:@]+)",
            RegexOptions.Compiled);

        private static readonly Regex AuthHeaderRegex = new Regex(
            @"(?i)\b((?:Proxy-)?Authorization\s*:\s*(?:Basic|Bearer|Digest|Negotiate|Token)\s+)([^\r\n\s;]+)",
            RegexOptions.Compiled);

        private static readonly Regex AuthSchemeRegex = new Regex(
            @"\b((?i:Bearer)\s+)([A-Za-z0-9._\-+/=]{6,})|\b((?i:Basic)\s+)((?:[A-Za-z0-9+/]{4,}={1,2}|(?=[A-Za-z0-9+/]{12,}(?:\s|$|[,;.]))(?=(?:[A-Za-z0-9+/]*[0-9+/]|[A-Za-z0-9+/]+[A-Z][a-z]|[A-Za-z0-9+/]*[a-z][A-Z]))[A-Za-z0-9+/]{12,}))",
            RegexOptions.Compiled);

        private static readonly Regex JsonSecretRegex = new Regex(
            @"(?i)(""(?:password|passwd|pass|pwd|token|secret|api_key|apikey|access_token|refresh_token|client_secret|proxy_pass)""\s*:\s*"")((?:[^""\\]|\\.)+)("")",
            RegexOptions.Compiled);

        private static readonly Regex KvSecretRegex = new Regex(
            @"(?i)(\b(?:password|passwd|pass|pwd|token|secret|api_key|apikey|access_token|refresh_token|client_secret|proxy_pass)\s*[=:]\s*)(""[^""]*""|'[^']*'|[^\s,;\]}]+)",
            RegexOptions.Compiled);

        private static readonly Regex CliSecretFlagRegex = new Regex(
            @"(?i)(--(?:pass|password|token|secret)\s+)([^\s""']+|""[^""]*""|'[^']*')",
            RegexOptions.Compiled);

        private static readonly Regex OpenAiKeyRegex = new Regex(
            @"\bsk-[A-Za-z0-9_\-]{12,}",
            RegexOptions.Compiled);

        public static event Action<string> OnLogLine;

        public static string GetLogDirectory()
        {
            return Path.Combine(ConfigStore.GetBaseDataDirectory(), "logs");
        }

        public static string GetCurrentLogPath()
        {
            string fileName = string.Format("proxy-{0}.log", DateTime.Now.ToString("yyyyMMdd"));
            return Path.Combine(GetLogDirectory(), fileName);
        }

        public static void SetConsoleEcho(bool enabled)
        {
            lock (_lock)
            {
                _consoleEcho = enabled;
            }
        }

        public static void Info(string category, string message)
        {
            Write("INFO", category, message);
        }

        public static void Warn(string category, string message)
        {
            Write("WARN", category, message);
        }

        public static void Error(string category, string message)
        {
            Write("ERROR", category, message);
        }

        public static string RedactSensitive(string text)
        {
            if (text == null)
            {
                return string.Empty;
            }
            if (text.Length == 0)
            {
                return string.Empty;
            }

            string result = text;
            result = UrlCredentialRegex.Replace(result, "$1***:***@$4");
            result = AuthHeaderRegex.Replace(result, "$1***");
            result = AuthSchemeRegex.Replace(result, "$1$3***");
            result = JsonSecretRegex.Replace(result, "$1***$3");
            result = KvSecretRegex.Replace(result, "$1***");
            result = CliSecretFlagRegex.Replace(result, "$1***");
            result = OpenAiKeyRegex.Replace(result, "sk-***");
            return result;
        }

        public static List<string> GetRecentLines(int maxCount)
        {
            if (maxCount <= 0)
            {
                return new List<string>();
            }

            lock (_lock)
            {
                string currentPath = GetCurrentLogPath();
                if (!string.Equals(_lastLogPath, currentPath, StringComparison.OrdinalIgnoreCase))
                {
                    _recentLines.Clear();
                    _lastLogPath = currentPath;
                    LoadTailFromFile(currentPath, MaxBufferedLines);
                }
                else if (_recentLines.Count == 0 && File.Exists(currentPath))
                {
                    LoadTailFromFile(currentPath, MaxBufferedLines);
                }

                int take = Math.Min(maxCount, _recentLines.Count);
                int start = _recentLines.Count - take;
                List<string> result = new List<string>(take);
                for (int i = start; i < _recentLines.Count; i++)
                {
                    result.Add(_recentLines[i]);
                }
                return result;
            }
        }

        private static void Write(string level, string category, string message)
        {
            string safeCategory = string.IsNullOrWhiteSpace(category) ? "Core" : category.Trim();
            string safeMessage = RedactSensitive(message);
            string line = string.Format("[{0}] [{1}] [{2}] {3}",
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"),
                level,
                safeCategory,
                safeMessage);

            bool echoConsole = false;
            lock (_lock)
            {
                echoConsole = _consoleEcho;
                string logPath = GetCurrentLogPath();
                if (!string.Equals(_lastLogPath, logPath, StringComparison.OrdinalIgnoreCase))
                {
                    _recentLines.Clear();
                    _lastLogPath = logPath;
                    if (File.Exists(logPath))
                    {
                        LoadTailFromFile(logPath, MaxBufferedLines - 1);
                    }
                }

                _recentLines.Add(line);
                if (_recentLines.Count > MaxBufferedLines)
                {
                    _recentLines.RemoveRange(0, _recentLines.Count - MaxBufferedLines);
                }

                try
                {
                    string dir = Path.GetDirectoryName(logPath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    File.AppendAllText(logPath, line + Environment.NewLine, new UTF8Encoding(false));
                }
                catch (Exception)
                {
                }
            }

            if (echoConsole)
            {
                try
                {
                    Console.WriteLine(line);
                }
                catch (Exception)
                {
                }
            }

            Action<string> handler = OnLogLine;
            if (handler != null)
            {
                try
                {
                    handler(line);
                }
                catch (Exception)
                {
                }
            }
        }

        private static void LoadTailFromFile(string path, int maxLines)
        {
            try
            {
                if (!File.Exists(path) || maxLines <= 0)
                {
                    return;
                }

                string[] allLines = File.ReadAllLines(path, Encoding.UTF8);
                int start = Math.Max(0, allLines.Length - maxLines);
                for (int i = start; i < allLines.Length; i++)
                {
                    if (!string.IsNullOrEmpty(allLines[i]))
                    {
                        _recentLines.Add(allLines[i]);
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
