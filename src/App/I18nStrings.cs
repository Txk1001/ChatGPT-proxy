using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChatGptProxy.App
{
    public static class I18n
    {
        private static readonly Dictionary<string, string> ZhStrings = CreateZh();
        private static readonly Dictionary<string, string> EnStrings = CreateEn();

        public static bool ResolveIsChinese(string languageSetting)
        {
            if (string.IsNullOrWhiteSpace(languageSetting) ||
                string.Equals(languageSetting.Trim(), "auto", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string ui = CultureInfo.CurrentUICulture.Name;
                    return !string.IsNullOrEmpty(ui) && ui.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception)
                {
                    return true;
                }
            }
            return string.Equals(languageSetting.Trim(), "zh-cn", StringComparison.OrdinalIgnoreCase);
        }

        public static string Get(bool isZh, string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return "";
            }
            Dictionary<string, string> dict = isZh ? ZhStrings : EnStrings;
            string val;
            if (dict.TryGetValue(key, out val))
            {
                return val;
            }
            return key;
        }

        public static string Format(bool isZh, string key, params object[] args)
        {
            string fmt = Get(isZh, key);
            if (args == null || args.Length == 0)
            {
                return fmt;
            }
            try
            {
                return string.Format(fmt, args);
            }
            catch (Exception)
            {
                return fmt;
            }
        }

        private static Dictionary<string, string> CreateZh()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            d["app_title"] = "ChatGPT-proxy 控制台";
            d["app_subtitle"] = "Windows ChatGPT 桌面端 & Codex 本地透明代理桥";
            d["btn_launch_chatgpt"] = "启动代理并运行 ChatGPT";
            d["btn_login_window"] = "20秒登录临时系统代理";
            d["btn_login_window_fmt"] = "{0}秒登录临时系统代理";
            d["btn_login_active_fmt"] = "登录代理窗口 {0}s (点击恢复)";
            d["lbl_theme"] = "主题:";
            d["theme_system"] = "跟随系统";
            d["theme_light"] = "浅色";
            d["theme_dark"] = "深色";
            d["lbl_lang"] = "语言:";
            d["lang_auto"] = "自动";
            d["lang_zh"] = "简体中文";
            d["lang_en"] = "English";

            d["tab_overview"] = "控制台总览";
            d["tab_doctor"] = "环境体检";
            d["tab_logs"] = "实时隧道与日志";

            d["kill_banner_title"] = "Kill Switch 熔断保护触发中：";
            d["kill_banner_desc"] = "本地桥接正拦截所有直连请求（返回 503/0x01）以防真实 IP 暴露，请启用/修复上游代理或重置熔断状态。";
            d["kill_banner_reset"] = "重置/解除熔断";

            d["kpi_bridge_title"] = "本地透明代理桥";
            d["kpi_bridge_running"] = "监听中 :{0}";
            d["kpi_bridge_stopped"] = "已停止";
            d["kpi_conn_title"] = "连接统计 (活跃 / 累计 / 拦截)";
            d["kpi_traffic_title"] = "累计隧道流量 (上行 / 下行)";
            d["kpi_guard_title"] = "Kill Switch 防直连保护";
            d["kpi_guard_broken"] = "已熔断拦截";
            d["kpi_guard_armed"] = "防护开启中";
            d["kpi_guard_off"] = "未开启";

            d["card_proxy_title"] = "上游代理与本地端口扫描";
            d["lbl_proxy_enabled"] = "启用上游代理（关闭时按 Kill Switch 决定直连或熔断）";
            d["lbl_scan_local"] = "本机可用代理:";
            d["btn_scan_ports"] = "一键扫描端口";
            d["scan_placeholder"] = "点击右侧「一键扫描端口」自动探测本地代理...";
            d["scan_none"] = "未在常见端口探测到监听代理，请确认代理客户端已启动";
            d["scan_found_fmt"] = "探测到 {0} 个活跃本地代理，请选择或直接测试";
            d["lbl_proto"] = "代理协议:";
            d["lbl_host"] = "服务器地址:";
            d["lbl_port"] = "端口:";
            d["lbl_username"] = "认证用户名:";
            d["lbl_password"] = "认证密码:";
            d["btn_show_pwd"] = "显示";
            d["btn_hide_pwd"] = "隐藏";
            d["btn_test_conn"] = "测试连通性 (chatgpt.com:443)";
            d["btn_testing"] = "正在测试 TLS...";
            d["btn_save_cfg"] = "保存配置";
            d["btn_reload_cfg"] = "重新读取";
            d["test_idle"] = "点击「测试连通性」将真实连接 chatgpt.com:443 并验证 TLS 握手。";
            d["test_ok_fmt"] = "[PASS] 成功通过 {0} 完成 TLS 握手 | 延迟 {1} ms";
            d["test_fail_fmt"] = "[FAIL] 连通失败 ({0}): {1}";

            d["card_launch_title"] = "本地桥接与客户端启动选项";
            d["lbl_bridge_enabled"] = "启用内置本地多协议代理桥（推荐：支持 SOCKS5 认证与防直连熔断）";
            d["lbl_bridge_port"] = "桥接监听端口 (0=自动):";
            d["btn_bridge_start"] = "启动本地桥";
            d["btn_bridge_stop"] = "停止本地桥";
            d["btn_copy_bridge"] = "复制桥地址";
            d["lbl_target_mode"] = "客户端目标:";
            d["mode_auto"] = "自动优先 (MSIX -> 独立版)";
            d["mode_msix"] = "Store MSIX (OpenAI.Codex)";
            d["mode_standalone"] = "独立版 ChatGPT.exe";
            d["lbl_custom_exe"] = "自定义路径:";
            d["btn_browse"] = "浏览...";
            d["lbl_disable_quic"] = "注入 --disable-quic（防 UDP/HTTP3 绕过代理）";
            d["lbl_inject_env"] = "写入用户级代理环境变量 (支持 MSIX & Codex CLI)";
            d["lbl_sys_proxy_sec"] = "登录临时系统代理秒数:";
            d["lbl_bypass"] = "绕过列表 (Bypass):";

            d["card_guard_title"] = "安全熔断与一键运维修复";
            d["lbl_kill_switch"] = "启用 Kill Switch 防直连熔断（上游禁用或不可用时拒绝直连）";
            d["lbl_auto_fix_toml"] = "启动/修复时自动确保 ~/.codex/config.toml 顶层开启代理支持";
            d["btn_toggle_break"] = "手动触发/解除熔断演练";
            d["btn_fix_codex"] = "Codex 重连修复 (config.toml)";
            d["btn_takeover_shortcuts"] = "接管桌面快捷方式";
            d["btn_restore_all"] = "一键还原所有系统修改";
            d["btn_open_wizard"] = "打开离线配置向导";
            d["btn_open_logs_dir"] = "打开日志目录";
            d["lbl_client_status_prefix"] = "客户端状态:";
            d["client_not_found"] = "未检测到 ChatGPT Desktop（MSIX 或独立版）";
            d["client_found_fmt"] = "已就绪 [{0}] v{1} | {2}";
            d["client_running_suffix"] = " (运行中)";

            d["doctor_header_title"] = "系统与代理环境健康看板 (8 项全面检测)";
            d["btn_run_doctor"] = "重新运行全面体检";
            d["btn_doctor_fix"] = "一键自动修复";
            d["doctor_overall_ok"] = "健康通过 (ALL PASS)";
            d["doctor_overall_warn"] = "存在警告 (WARNINGS)";
            d["doctor_overall_fail"] = "检测到故障 (FAILED)";
            d["doctor_running"] = "正在并行探测系统、MSIX、端口协议与 chatgpt.com TLS 连通性...";
            d["doc_card_env_name"] = "Windows 与 .NET 运行时及用户代理环境变量";
            d["doc_card_shortcut_name"] = "桌面快捷方式接管与备份状态";
            d["doc_card_suggestion_prefix"] = "建议: ";

            d["logs_tunnel_title"] = "实时代理隧道连接流";
            d["logs_app_title"] = "脱敏应用运行日志";
            d["btn_clear_tunnel"] = "清空连接流";
            d["btn_pause_scroll"] = "暂停自动滚动";
            d["btn_resume_scroll"] = "恢复自动滚动";
            d["btn_copy_logs"] = "复制脱敏日志";
            d["col_time"] = "时间";
            d["col_proto"] = "入站协议";
            d["col_target"] = "目标主机";
            d["col_status"] = "状态";
            d["col_latency"] = "耗时";
            d["col_detail"] = "详情";

            d["tray_show"] = "显示主控制台";
            d["tray_launch"] = "带代理启动 ChatGPT";
            d["tray_bridge_toggle"] = "启动 / 停止本地代理桥";
            d["tray_login_window"] = "开启登录临时系统代理窗口";
            d["tray_kill_switch"] = "Kill Switch 防直连熔断";
            d["tray_open_logs"] = "打开日志目录";
            d["tray_exit"] = "停止桥接并完全退出";
            d["tray_minimized_title"] = "ChatGPT-proxy 已最小化到托盘";
            d["tray_minimized_body"] = "本地代理桥继续在后台守护，右键托盘图标可快速操作或退出。";
            d["tray_broken_title"] = "Kill Switch 熔断告警";
            d["tray_broken_body"] = "已阻断一次直连尝试，上游代理可能不可用或已关闭。";

            d["msg_saved"] = "配置已保存并热更新到本地代理桥。";
            d["msg_copied"] = "已复制到剪贴板。";
            d["msg_restore_confirm"] = "确认一键还原所有系统修改？\n将恢复：临时系统代理备份、桌面/开始菜单原始快捷方式、并清理用户级代理环境变量。";
            d["msg_confirm_title"] = "确认操作";
            d["msg_error_title"] = "操作失败";
            d["msg_info_title"] = "提示";
            d["status_ready"] = "就绪";
            return d;
        }

        private static Dictionary<string, string> CreateEn()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            d["app_title"] = "ChatGPT-proxy Console";
            d["app_subtitle"] = "Local Transparent Proxy Bridge for ChatGPT Desktop & Codex";
            d["btn_launch_chatgpt"] = "Start Proxy & Launch ChatGPT";
            d["btn_login_window"] = "20s Login SysProxy";
            d["btn_login_window_fmt"] = "{0}s Login SysProxy";
            d["btn_login_active_fmt"] = "Login Window {0}s (Click to Restore)";
            d["lbl_theme"] = "Theme:";
            d["theme_system"] = "System";
            d["theme_light"] = "Light";
            d["theme_dark"] = "Dark";
            d["lbl_lang"] = "Language:";
            d["lang_auto"] = "Auto";
            d["lang_zh"] = "简体中文";
            d["lang_en"] = "English";

            d["tab_overview"] = "Overview";
            d["tab_doctor"] = "Diagnostics";
            d["tab_logs"] = "Live Tunnel & Logs";

            d["kill_banner_title"] = "Kill Switch Circuit Breaker Active:";
            d["kill_banner_desc"] = "Local bridge is blocking direct fallback (503 / 0x01) to prevent IP leak. Enable/fix upstream proxy or reset.";
            d["kill_banner_reset"] = "Reset Breaker";

            d["kpi_bridge_title"] = "Local Proxy Bridge";
            d["kpi_bridge_running"] = "Listening :{0}";
            d["kpi_bridge_stopped"] = "Stopped";
            d["kpi_conn_title"] = "Connections (Active / Total / Blocked)";
            d["kpi_traffic_title"] = "Tunnel Traffic (Sent / Recv)";
            d["kpi_guard_title"] = "Kill Switch Protection";
            d["kpi_guard_broken"] = "CIRCUIT BROKEN";
            d["kpi_guard_armed"] = "Armed";
            d["kpi_guard_off"] = "Disabled";

            d["card_proxy_title"] = "Upstream Proxy & Local Port Scanner";
            d["lbl_proxy_enabled"] = "Enable Upstream Proxy (when disabled, Kill Switch blocks direct traffic)";
            d["lbl_scan_local"] = "Detected Proxies:";
            d["btn_scan_ports"] = "Scan Local Ports";
            d["scan_placeholder"] = "Click 'Scan Local Ports' to auto-detect local proxies...";
            d["scan_none"] = "No active proxy detected on common local ports.";
            d["scan_found_fmt"] = "Found {0} active local proxies; select one to fill settings";
            d["lbl_proto"] = "Protocol:";
            d["lbl_host"] = "Host:";
            d["lbl_port"] = "Port:";
            d["lbl_username"] = "Username:";
            d["lbl_password"] = "Password:";
            d["btn_show_pwd"] = "Show";
            d["btn_hide_pwd"] = "Hide";
            d["btn_test_conn"] = "Test Connectivity (chatgpt.com:443)";
            d["btn_testing"] = "Testing TLS...";
            d["btn_save_cfg"] = "Save Config";
            d["btn_reload_cfg"] = "Reload";
            d["test_idle"] = "Click 'Test Connectivity' to establish a real tunnel and verify TLS handshake to chatgpt.com:443.";
            d["test_ok_fmt"] = "[PASS] TLS verified via {0} | Latency {1} ms";
            d["test_fail_fmt"] = "[FAIL] Connectivity failed ({0}): {1}";

            d["card_launch_title"] = "Bridge & Client Launch Settings";
            d["lbl_bridge_enabled"] = "Enable Built-in Local Multi-Protocol Bridge (recommended for SOCKS5 auth & Kill Switch)";
            d["lbl_bridge_port"] = "Bridge Port (0=Auto):";
            d["btn_bridge_start"] = "Start Bridge";
            d["btn_bridge_stop"] = "Stop Bridge";
            d["btn_copy_bridge"] = "Copy URL";
            d["lbl_target_mode"] = "Target Mode:";
            d["mode_auto"] = "Auto (MSIX -> Standalone)";
            d["mode_msix"] = "Store MSIX (OpenAI.Codex)";
            d["mode_standalone"] = "Standalone ChatGPT.exe";
            d["lbl_custom_exe"] = "Custom Exe:";
            d["btn_browse"] = "Browse...";
            d["lbl_disable_quic"] = "Pass --disable-quic (prevent UDP/HTTP3 proxy bypass)";
            d["lbl_inject_env"] = "Inject User Proxy Env Vars (for MSIX & Codex CLI)";
            d["lbl_sys_proxy_sec"] = "Login Window Seconds:";
            d["lbl_bypass"] = "Bypass List:";

            d["card_guard_title"] = "Kill Switch & Maintenance Actions";
            d["lbl_kill_switch"] = "Enable Kill Switch (block direct connections when upstream is disabled/down)";
            d["lbl_auto_fix_toml"] = "Auto-ensure respect_system_proxy = true in ~/.codex/config.toml";
            d["btn_toggle_break"] = "Test / Reset Circuit Breaker";
            d["btn_fix_codex"] = "Fix Codex Reconnect (config.toml)";
            d["btn_takeover_shortcuts"] = "Take Over Desktop Shortcuts";
            d["btn_restore_all"] = "Restore All System Changes";
            d["btn_open_wizard"] = "Open Offline Config Wizard";
            d["btn_open_logs_dir"] = "Open Logs Folder";
            d["lbl_client_status_prefix"] = "Client:";
            d["client_not_found"] = "ChatGPT Desktop not detected (MSIX or standalone)";
            d["client_found_fmt"] = "Ready [{0}] v{1} | {2}";
            d["client_running_suffix"] = " (Running)";

            d["doctor_header_title"] = "Environment Diagnostics Dashboard (8 Checks)";
            d["btn_run_doctor"] = "Run Diagnostics";
            d["btn_doctor_fix"] = "Auto-Fix Issues";
            d["doctor_overall_ok"] = "ALL PASS";
            d["doctor_overall_warn"] = "WARNINGS";
            d["doctor_overall_fail"] = "FAILED";
            d["doctor_running"] = "Probing OS, MSIX, local ports and chatgpt.com:443 TLS connectivity...";
            d["doc_card_env_name"] = "Windows / .NET Runtime & User Proxy Env";
            d["doc_card_shortcut_name"] = "Desktop Shortcut Takeover & Backup Status";
            d["doc_card_suggestion_prefix"] = "Suggestion: ";

            d["logs_tunnel_title"] = "Live Proxy Tunnel Connections";
            d["logs_app_title"] = "Redacted Application Logs";
            d["btn_clear_tunnel"] = "Clear List";
            d["btn_pause_scroll"] = "Pause Scroll";
            d["btn_resume_scroll"] = "Resume Scroll";
            d["btn_copy_logs"] = "Copy Redacted Logs";
            d["col_time"] = "Time";
            d["col_proto"] = "Protocol";
            d["col_target"] = "Target";
            d["col_status"] = "Status";
            d["col_latency"] = "Latency";
            d["col_detail"] = "Detail";

            d["tray_show"] = "Show Console";
            d["tray_launch"] = "Launch ChatGPT with Proxy";
            d["tray_bridge_toggle"] = "Start / Stop Local Bridge";
            d["tray_login_window"] = "Enable 20s Login SysProxy";
            d["tray_kill_switch"] = "Kill Switch Protection";
            d["tray_open_logs"] = "Open Logs Folder";
            d["tray_exit"] = "Stop Bridge & Exit";
            d["tray_minimized_title"] = "ChatGPT-proxy Minimized to Tray";
            d["tray_minimized_body"] = "Local proxy bridge stays running in the background. Right-click the tray icon for options or exit.";
            d["tray_broken_title"] = "Kill Switch Alert";
            d["tray_broken_body"] = "Blocked a direct connection attempt because upstream proxy is disabled or unreachable.";

            d["msg_saved"] = "Configuration saved and hot-reloaded into local bridge.";
            d["msg_copied"] = "Copied to clipboard.";
            d["msg_restore_confirm"] = "Restore all system modifications?\nThis restores any temp system proxy backup, original shortcuts, and clears user proxy env vars.";
            d["msg_confirm_title"] = "Confirm";
            d["msg_error_title"] = "Error";
            d["msg_info_title"] = "Info";
            d["status_ready"] = "Ready";
            return d;
        }
    }
}
