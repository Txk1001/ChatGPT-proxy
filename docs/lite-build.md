# Full 完整版与 Lite 精简版对比说明

`ChatGPT-proxy` 同时提供 **Full 完整版** 与 **Lite 精简版** 两种构建形态。两者共用同一套核心代理桥与 COM 启动引擎，但在系统修改边界与运行方式上有严格区分。

---

## 1. 核心差异对比

| 特性 / 行为边界 | Full 完整版 | Lite 精简版 (`ChatGPTProxyLite.exe`) |
|:--|:--:|:--:|
| **本地多协议代理桥**（HTTP CONNECT + SOCKS5 入站 → 上游 HTTP/SOCKS5 认证） | ✅ | ✅ |
| **Kill Switch 防直连熔断** | ✅ | ✅ |
| **MSIX COM (`IApplicationActivationManager`) 与独立版拉起** | ✅ | ✅ |
| **Agy-Proxy 风格左侧边栏 WebUI 控制台**（内置 `HttpListener` + Edge `--app` 无边框独立窗口 + 系统托盘 + 实时隧道日志） | ✅ (`ChatGPTProxy.exe`) | ❌ |
| **独立 CLI 诊断与工具集** | ✅ (`ChatGPTProxyCli.exe`) | ❌ |
| **离线配置向导 (`START-HERE.html`) 与体检脚本 (`doctor.bat`)** | ✅ | ✅ |
| **修改用户级代理环境变量 (`HTTP_PROXY` / `HTTPS_PROXY` 等)** | 按配置 (`launch.inject_env`) | ❌ **绝对禁止** |
| **修改桌面 / 开始菜单快捷方式** | 按需 (`--enable` / `setup.bat`) | ❌ **绝对禁止** |
| **写入临时系统代理 (`sysproxy-backup.json`)** | 按需（20 秒 OAuth 登录窗口） | ❌ **绝对禁止** |
| **修改 `%USERPROFILE%\.codex\config.toml`** | 按配置 (`guard.auto_fix_codex_toml`) | ❌ **绝对禁止** |
| **进程生命周期** | 托盘常驻或单次启动 | **随用随启守护**：拉起 ChatGPT 并在后台托管本地代理桥，检测到所有 `ChatGPT` 进程退出（或收到关闭信号）后自动清理退出 |

---

## 2. 如何选择？

- **推荐绝大多数用户选择 Full 完整版**：
  - 提供 **Agy-Proxy 风格左侧边栏 WebUI 控制台**（Edge `--app` 无边框独立窗口 + 系统托盘）、实时隧道连接日志、一键 20 秒 OAuth 登录系统代理窗口、Kill Switch 开关与 Codex `config.toml` 自动修复。
- **以下场景建议选择 Lite 精简版**：
  - 公司终端 / 受控环境（如严格 EDR 审计），要求**零注册表改动、零环境变量写入、零快捷方式修改**；
  - 只需要临时通过带密码的 SOCKS5 / HTTP 代理启动一次 ChatGPT Desktop，关掉 ChatGPT 后希望工具自动退出、不留后台常驻进程；
  - 不希望工具触碰 `~/.codex/config.toml`。

---

## 3. 安装、切换与卸载

### 在线安装或从 Full 切换到 Lite

```powershell
# 在线安装（仅部署 Lite；若曾安装 Full 会先自动还原快捷方式、环境变量与系统代理，并保留 config.json）
.\scripts\install-online.ps1 -Lite -Yes
```

### 离线包使用 Lite

1. 从 [Releases](https://github.com/Txk1001/ChatGPT-proxy/releases) 下载 `ChatGPT-proxy-vX-lite-win-x64.zip`；
2. 解压到任意目录（例如 `%LOCALAPPDATA%\ChatGPT-proxy\`）；
3. 复制 `config.example.json` 为 `config.json`（或双击 `doctor.bat` 自动探测本机代理生成，也可使用 `START-HERE.html` 生成）；
4. 双击或运行 `ChatGPTProxyLite.exe` 即可启动。

### 从源码单独编译 Lite

```powershell
.\build.ps1 -Lite -Clean
```

编译产物位于 `output-lite\`，包含：
- `ChatGPTProxyLite.exe`
- `START-HERE.html`
- `doctor.ps1`
- `doctor.bat`
- `config.example.json`
