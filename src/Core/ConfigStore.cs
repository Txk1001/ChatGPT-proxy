using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ChatGptProxy.Core
{
    public static class ConfigStore
    {
        private static readonly object _fileLock = new object();

        public static string GetBaseDataDirectory()
        {
            string envHome = Environment.GetEnvironmentVariable("CHATGPT_PROXY_HOME");
            if (!string.IsNullOrWhiteSpace(envHome))
            {
                return Path.GetFullPath(envHome.Trim());
            }

            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(appDir))
            {
                appDir = appDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (File.Exists(Path.Combine(appDir, "portable.flag")) ||
                    File.Exists(Path.Combine(appDir, "config.json")))
                {
                    return appDir;
                }
            }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(localAppData))
            {
                return Path.Combine(localAppData, "ChatGPT-proxy");
            }

            return Path.Combine(string.IsNullOrEmpty(appDir) ? "." : appDir, "data");
        }

        public static string GetConfigPath()
        {
            return Path.Combine(GetBaseDataDirectory(), "config.json");
        }

        public static ProxyConfig CreateDefault()
        {
            ProxyConfig cfg = new ProxyConfig();
            cfg.Normalize();
            return cfg;
        }

        public static ProxyConfig Load()
        {
            string configPath = GetConfigPath();
            lock (_fileLock)
            {
                try
                {
                    if (!File.Exists(configPath))
                    {
                        return CreateDefault();
                    }

                    string raw = File.ReadAllText(configPath, Encoding.UTF8);
                    if (string.IsNullOrWhiteSpace(raw))
                    {
                        return CreateDefault();
                    }

                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    ProxyConfig loaded = serializer.Deserialize<ProxyConfig>(raw);
                    if (loaded == null)
                    {
                        return CreateDefault();
                    }

                    loaded.Normalize();
                    return loaded;
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("ConfigStore", string.Format("读取配置失败，已回退默认配置: {0}", ex.Message));
                    return CreateDefault();
                }
            }
        }

        public static void Save(ProxyConfig cfg)
        {
            if (cfg == null)
            {
                cfg = CreateDefault();
            }
            cfg.Normalize();

            string configPath = GetConfigPath();
            string dir = Path.GetDirectoryName(configPath);
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string compactJson = serializer.Serialize(cfg);
            string prettyJson = FormatJson(compactJson);

            lock (_fileLock)
            {
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string tmpPath = configPath + ".tmp";
                byte[] bytes = new UTF8Encoding(false).GetBytes(prettyJson);
                using (FileStream fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }

                if (File.Exists(configPath))
                {
                    try
                    {
                        File.Replace(tmpPath, configPath, null, true);
                    }
                    catch (Exception)
                    {
                        File.Copy(tmpPath, configPath, true);
                        try
                        {
                            File.Delete(tmpPath);
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
                else
                {
                    File.Move(tmpPath, configPath);
                }
            }

            string authFlag = string.IsNullOrEmpty(cfg.proxy.username) ? "no-auth" : "auth";
            AppLogger.Info("ConfigStore", string.Format(
                "已保存配置到 {0} (upstream={1}://{2}:{3} enabled={4} {5}, bridge={6}:{7} enabled={8}, kill_switch={9})",
                configPath,
                cfg.proxy.type,
                cfg.proxy.host,
                cfg.proxy.port,
                cfg.proxy.enabled,
                authFlag,
                cfg.bridge.listen_host,
                cfg.bridge.listen_port,
                cfg.bridge.enabled,
                cfg.guard.kill_switch));
        }

        internal static string FormatJson(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return "{}";
            }

            StringBuilder sb = new StringBuilder(json.Length * 2);
            bool inQuotes = false;
            int indent = 0;

            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && (i == 0 || !IsEscaped(json, i)))
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                    continue;
                }

                if (inQuotes)
                {
                    sb.Append(ch);
                    continue;
                }

                if (ch == '{' || ch == '[')
                {
                    sb.Append(ch);
                    int next = SkipWhitespace(json, i + 1);
                    if (next < json.Length && ((ch == '{' && json[next] == '}') || (ch == '[' && json[next] == ']')))
                    {
                        sb.Append(json[next]);
                        i = next;
                    }
                    else
                    {
                        indent++;
                        sb.Append(Environment.NewLine);
                        AppendIndent(sb, indent);
                    }
                }
                else if (ch == '}' || ch == ']')
                {
                    indent = Math.Max(0, indent - 1);
                    sb.Append(Environment.NewLine);
                    AppendIndent(sb, indent);
                    sb.Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(ch);
                    sb.Append(Environment.NewLine);
                    AppendIndent(sb, indent);
                }
                else if (ch == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(ch))
                {
                    sb.Append(ch);
                }
            }

            sb.Append(Environment.NewLine);
            return sb.ToString();
        }

        private static bool IsEscaped(string s, int index)
        {
            int backslashes = 0;
            for (int i = index - 1; i >= 0 && s[i] == '\\'; i--)
            {
                backslashes++;
            }
            return (backslashes % 2) == 1;
        }

        private static int SkipWhitespace(string s, int index)
        {
            while (index < s.Length && char.IsWhiteSpace(s[index]))
            {
                index++;
            }
            return index;
        }

        private static void AppendIndent(StringBuilder sb, int indent)
        {
            for (int i = 0; i < indent; i++)
            {
                sb.Append("  ");
            }
        }
    }
}
