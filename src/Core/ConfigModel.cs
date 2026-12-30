using System;
using System.Collections.Generic;

namespace ChatGptProxy.Core
{
    public class ProxyConfig
    {
        public ProxyConfig()
        {
            version = 1;
            language = "auto";
            theme = "system";
            proxy = new ProxySettings();
            bridge = new BridgeSettings();
            launch = new LaunchSettings();
            guard = new GuardSettings();
            Normalize();
        }

        public int version { get; set; }
        public string language { get; set; }
        public string theme { get; set; }
        public ProxySettings proxy { get; set; }
        public BridgeSettings bridge { get; set; }
        public LaunchSettings launch { get; set; }
        public GuardSettings guard { get; set; }

        public void Normalize()
        {
            if (version <= 0)
            {
                version = 1;
            }

            language = NormalizeEnum(language, new string[] { "auto", "zh-cn", "en" }, "auto");
            theme = NormalizeEnum(theme, new string[] { "system", "light", "dark" }, "system");

            if (proxy == null)
            {
                proxy = new ProxySettings();
            }
            NormalizeProxy(proxy);

            if (bridge == null)
            {
                bridge = new BridgeSettings();
            }
            NormalizeBridge(bridge);

            if (launch == null)
            {
                launch = new LaunchSettings();
            }
            NormalizeLaunch(launch);

            if (guard == null)
            {
                guard = new GuardSettings();
            }
        }

        private static string NormalizeEnum(string value, string[] allowed, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return fallback;
            }
            string lower = value.Trim().ToLowerInvariant();
            for (int i = 0; i < allowed.Length; i++)
            {
                if (lower == allowed[i])
                {
                    return lower;
                }
            }
            return fallback;
        }

        private static void NormalizeProxy(ProxySettings p)
        {
            string rawType = string.IsNullOrWhiteSpace(p.type) ? "http" : p.type.Trim().ToLowerInvariant();
            if (rawType == "socks" || rawType == "socks5h")
            {
                rawType = "socks5";
            }
            else if (rawType == "https")
            {
                rawType = "http";
            }

            if (rawType != "http" && rawType != "socks5" && rawType != "direct")
            {
                rawType = "http";
            }
            p.type = rawType;

            if (string.IsNullOrWhiteSpace(p.host))
            {
                p.host = "127.0.0.1";
            }
            else
            {
                p.host = p.host.Trim();
            }

            if (p.port < 1 || p.port > 65535)
            {
                p.port = 7897;
            }

            if (p.username == null)
            {
                p.username = "";
            }
            if (p.password == null)
            {
                p.password = "";
            }
        }

        private static void NormalizeBridge(BridgeSettings b)
        {
            if (string.IsNullOrWhiteSpace(b.listen_host))
            {
                b.listen_host = "127.0.0.1";
            }
            else
            {
                b.listen_host = b.listen_host.Trim();
            }

            if (b.listen_port < 0 || b.listen_port > 65535)
            {
                b.listen_port = 0;
            }
        }

        private static void NormalizeLaunch(LaunchSettings l)
        {
            l.target_mode = NormalizeEnum(l.target_mode, new string[] { "auto", "msix", "standalone" }, "auto");
            if (l.custom_exe_path == null)
            {
                l.custom_exe_path = "";
            }
            else
            {
                l.custom_exe_path = l.custom_exe_path.Trim();
            }

            if (l.bypass_list == null)
            {
                l.bypass_list = CreateDefaultBypassList();
            }
            else
            {
                List<string> cleaned = new List<string>();
                for (int i = 0; i < l.bypass_list.Count; i++)
                {
                    string item = l.bypass_list[i];
                    if (!string.IsNullOrWhiteSpace(item))
                    {
                        string trimmed = item.Trim();
                        if (!cleaned.Contains(trimmed))
                        {
                            cleaned.Add(trimmed);
                        }
                    }
                }
                l.bypass_list = cleaned;
            }

            if (l.temp_sys_proxy_seconds <= 0)
            {
                l.temp_sys_proxy_seconds = 20;
            }
            else if (l.temp_sys_proxy_seconds > 3600)
            {
                l.temp_sys_proxy_seconds = 3600;
            }
        }

        public static List<string> CreateDefaultBypassList()
        {
            List<string> list = new List<string>();
            list.Add("localhost");
            list.Add("127.0.0.1");
            list.Add("::1");
            list.Add("10.*");
            list.Add("172.16.*");
            list.Add("192.168.*");
            list.Add("*.local");
            return list;
        }
    }

    public class ProxySettings
    {
        public ProxySettings()
        {
            enabled = true;
            type = "http";
            host = "127.0.0.1";
            port = 7897;
            username = "";
            password = "";
        }

        public bool enabled { get; set; }
        public string type { get; set; }
        public string host { get; set; }
        public int port { get; set; }
        public string username { get; set; }
        public string password { get; set; }
    }

    public class BridgeSettings
    {
        public BridgeSettings()
        {
            enabled = true;
            listen_host = "127.0.0.1";
            listen_port = 0;
        }

        public bool enabled { get; set; }
        public string listen_host { get; set; }
        public int listen_port { get; set; }
    }

    public class LaunchSettings
    {
        public LaunchSettings()
        {
            target_mode = "auto";
            custom_exe_path = "";
            disable_quic = true;
            inject_env = true;
            bypass_list = ProxyConfig.CreateDefaultBypassList();
            temp_sys_proxy_seconds = 20;
        }

        public string target_mode { get; set; }
        public string custom_exe_path { get; set; }
        public bool disable_quic { get; set; }
        public bool inject_env { get; set; }
        public List<string> bypass_list { get; set; }
        public int temp_sys_proxy_seconds { get; set; }
    }

    public class GuardSettings
    {
        public GuardSettings()
        {
            kill_switch = false;
            auto_fix_codex_toml = true;
            hijack_shortcuts = false;
        }

        public bool kill_switch { get; set; }
        public bool auto_fix_codex_toml { get; set; }
        public bool hijack_shortcuts { get; set; }
    }
}
