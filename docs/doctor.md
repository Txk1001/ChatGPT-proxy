# 体检、部署与故障排查手册 (`doctor.ps1` / `doctor.bat`)

`scripts/doctor.ps1` 与 `scripts/doctor.bat` 提供一键只读诊断、首次初始化部署、常见故障自动修复及环境完全还原能力，不依赖第三方运行库，严格兼容 Windows PowerShell 5.1 与 PowerShell 7。日常也可在 `ChatGPTProxy.exe` 的 **Agy-Proxy 风格左侧边栏 WebUI 控制台**（Edge `--app` 无边框独立窗口 + 系统托盘）中查看同名诊断项与实时隧道日志。

---

## 1. 四种运行模式 (`-Action`)

| 命令 / 参数 | 行为边界 | 适用场景 |
|:--|:--|:--|
| `doctor.bat` 或 `.\doctor.ps1 -Action Inspect` | **严格只读**：不改任何文件、注册表或环境变量 | 日常排查「为什么连不上 / Codex 一直重连 1/5 → 5/5」 |
| `setup.bat` 或 `.\doctor.ps1 -Action Setup` | 恢复残留临时系统代理备份；探测本机活跃代理生成 `config.json`（不覆盖已有配置）；Full 模式下修复 `~/.codex/config.toml` 并创建桌面「ChatGPT (代理)」快捷方式 | 解压离线包后的首次初始化部署 |
| `.\doctor.ps1 -Action Repair` | 清理残留 `sysproxy-backup.json`；当配置代理失效时备份原 `config.json` 并自动切换到本机可用端口；清理指向离线端口的悬空代理环境变量；修复 `~/.codex/config.toml` | 代理客户端改过端口、系统异常断电或更新后配置异常 |
| `.\doctor.ps1 -Action Restore` | 恢复 `sysproxy-backup.json` 系统代理设置、无损还原被接管 `.lnk` 快捷方式并删除「ChatGPT (代理)」、清理 `HTTP_PROXY` 等用户级环境变量 | 停用工具、恢复系统原始状态 |

常用附加参数：

- `-Lite`：严格按 Lite 约束运行（`Setup` / `Repair` 绝不改动用户环境变量、快捷方式或 `~/.codex/config.toml`）。
- `-Json`：向 `stdout` 仅输出单个标准 JSON 报告对象，方便自动化脚本与 CI 读取。
- `-InstallDir <目录>`：显式指定安装/数据目录（默认优先脚本同级目录，否则 `%LOCALAPPDATA%\ChatGPT-proxy`）。
- `-ProxyHost` / `-ProxyPort` / `-ProxyType`：`Setup` 时显式指定上游代理。

---

## 2. 检查项明细

当同目录存在 `ChatGPTProxyCli.exe` 时，`doctor.ps1` 会优先联动 `ChatGPTProxyCli.exe --doctor --json` 获取核心引擎诊断结果；若在 Lite 目录或纯脚本环境中运行，则自动启用纯 PowerShell 兜底探针：

1. **系统与 .NET 运行时 (`os_environment`)**
   - 检查 Windows 版本号与 `.NET Framework 4.8+`（注册表 `Release >= 528040`）。
2. **ChatGPT Desktop 安装检测 (`chatgpt_install`)**
   - 毫秒级扫描注册表 `AppModel\Repository\Packages` 匹配 `OpenAI.Codex_*` 并解析 `AppxManifest.xml` 提取 `AppUserModelId`（如 `OpenAI.Codex_2p2nqsd0c76g0!App`）；
   - 同时回退 `Get-AppxPackage` 与独立版 `ChatGPT.exe` 常见路径，以及当前运行中的 `ChatGPT` 进程 PID。
3. **程序文件完整度 (`install_files`)**
   - Full 模式核验 `ChatGPTProxy.exe`、`ChatGPTProxyCli.exe`、`START-HERE.html`；
   - Lite 模式核验 `ChatGPTProxyLite.exe`、`START-HERE.html`。
4. **本地代理端口与协议探测 (`proxy_scan` & `proxy_protocol_match`)**
   - 探测常见本地端口 `7897, 7890, 7891, 10808, 10809, 1080, 1081, 2080, 8118, 20171, 20172`；
   - 发送 SOCKS5 握手（`05 02 00 02`）与 HTTP 请求（`OPTIONS`）双探针，精确区分 `http`、`socks5` 与 `mixed`（混合端口）；
   - 若 `config.json` 配置了 `http` 但端口实测仅为 `socks5`（或相反），直接标红提示协议不匹配。
5. **真实 TLS 隧道连通性 (`upstream_connectivity`)**
   - 真实通过配置的代理建立到 `chatgpt.com:443` 的隧道（支持 HTTP `CONNECT` Basic 认证与 SOCKS5 RFC 1929 认证），并在隧道内完成 `SslStream` TLS 1.2 握手，测量端到端延迟。
6. **Codex 配置检查 (`codex_config`)**
   - 检查 `%USERPROFILE%\.codex\config.toml`（或 `$env:CODEX_HOME\config.toml`）是否在**顶层表**（第一个 `[section]` 之前）包含 `respect_system_proxy = true`，并检测文件是否错误携带了 UTF-8 BOM。
7. **用户级代理环境变量 (`user_env`)**
   - 检查 `HTTP_PROXY` / `HTTPS_PROXY` / `ALL_PROXY` / `NO_PROXY` / `NODE_USE_ENV_PROXY`，识别指向未监听本地回环端口的悬空残留。
8. **快捷方式与临时系统代理守护残留 (`shortcuts` / `sysproxy_backup`)**
   - 核对桌面「ChatGPT (代理).lnk」与 `shortcut-backups\manifest.json`；
   - 检查是否存在上次登录兜底窗口异常退出遗留的 `sysproxy-backup.json`。

---

## 3. 退出码规范

| 退出码 | 含义 |
|:--:|:--|
| `0` | 体检全部通过（或仅存在 `info`/`warn` 提示），或维护动作执行成功 |
| `1` | 体检发现至少一项 `fail`（如 ChatGPT 未安装、端口不可达、协议不匹配、`chatgpt.com:443` TLS 握手失败） |
| `2` | 命令行参数无效或缺少同目录 `doctor.ps1` |

---

## 4. 常见排障命令速查

```powershell
# 1. 只读体检并输出 JSON（适合给 AI 排障或自动化检查）
.\doctor.ps1 -Action Inspect -Json

# 2. 指定代理端口重新初始化（不覆盖已有 config.json 时需先删或用 Repair）
.\doctor.ps1 -Action Setup -ProxyPort 7897

# 3. 代理端口已变更或异常断电后自动修复
.\doctor.ps1 -Action Repair -Yes

# 4. 完全还原快捷方式、环境变量与系统代理
.\doctor.ps1 -Action Restore -Yes

# 5. 使用 CLI 直接测试带密码的 SOCKS5 代理到 chatgpt.com:443
.\ChatGPTProxyCli.exe --test --host 127.0.0.1 --port 10808 --type socks5 --user myuser --pass mypass --json
```
