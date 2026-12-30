<h1 align="center">ChatGPT-proxy</h1>

<p align="center">
  <a href="#简介">简介</a> ·
  <a href="#安装">安装</a> ·
  <a href="#核心特性">核心特性</a> ·
  <a href="#配置说明">配置说明</a> ·
  <a href="#体检与命令行工具">体检与 CLI</a> ·
  <a href="#从源码编译">编译</a> ·
  <a href="#常见问题">常见问题</a>
</p>

<p align="center">
  <b>🚀 让 Windows 版 ChatGPT 桌面端（Store MSIX / 独立版）与 Codex 不开全局系统代理、不开 TUN 模式也能稳定走代理</b>
</p>

<p align="center">
  <a href="https://github.com/Txk1001/ChatGPT-proxy/actions"><img src="https://github.com/Txk1001/ChatGPT-proxy/actions/workflows/build.yml/badge.svg" alt="Build Status"/></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue.svg" alt="License"/></a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20x64-lightgrey.svg" alt="Platform"/>
  <img src="https://img.shields.io/badge/runtime-.NET%204.8%20Zero--Deps-brightgreen.svg" alt="Runtime"/>
</p>

<p align="center">
  🇨🇳 中文 |
  <a href="README_EN.md">🇬🇧 English</a>
</p>

---

## 简介

Windows 版 ChatGPT 桌面端（尤其是 Microsoft Store 分发的 MSIX 包 `OpenAI.Codex` 以及内置 Codex 后端）在代理网络下有几个典型痛点：

- **无法直接传参**：MSIX 应用打包在沙箱容器中，普通桌面快捷方式无法直接传递 `--proxy-server` 等 Chromium 启动参数；
- **不支持 SOCKS5 账号密码认证**：Chromium 原生 `--proxy-server` 不支持带用户名/密码的 SOCKS5 上游；
- **Codex 频繁「正在重新连接 1/5 → 5/5」**：内嵌 Rust/Node 后端若未配置 `respect_system_proxy = true` 或缺少代理环境变量，会绕过代理直连并反复断线；
- **静默直连风险与 OAuth 登录痛点**：上游代理断连后客户端可能退回直连触发风控，而登录跳转默认浏览器时又只认系统代理。

**ChatGPT-proxy** 专为解决上述问题而设计（纯 C# 5 / .NET Framework 4.8 零外部依赖，Windows 10/11 开箱即用）：

- **Agy-Proxy 风格左侧边栏 WebUI 控制台（v1.1.0）**：`ChatGPTProxy.exe` 托管本地 `HttpListener` 服务并拉起 **Microsoft Edge `--app` 无边框独立窗口**（辅以系统托盘常驻），集配置、端口扫描、TLS 测速、实时隧道日志与一键启动于一体；
- 通过 Windows COM `IApplicationActivationManager` 精准激活 `OpenAI.Codex` MSIX（自动适应 Store 更新后的版本号）及独立版 `ChatGPT.exe`；
- 内置单端口多协议本地透明代理桥（同时识别入站 `HTTP CONNECT` 与 `SOCKS5`，向上游转发支持 **SOCKS5 RFC 1929 认证** / **HTTP Basic 认证**）；
- 支持 **Kill Switch 防直连熔断**：上游代理禁用或断开时保持桥接端口监听并立即返回 `503` / `SOCKS5 0x01`，绝不允许客户端 fallback 直连；
- 自动修复 `~/.codex/config.toml`（顶层写入 `respect_system_proxy = true`，严格 UTF-8 无 BOM），解决 Codex 1/5 → 5/5 重连；
- 提供 **20 秒临时系统代理窗口 + 独立看门狗**：OAuth 浏览器登录跳转自动护航，超时或异常退出必恢复原系统代理。

---

## 安装

### 方式零：让 AI 帮你安装（小白推荐）

不熟悉命令行？把下面整段提示词复制，发给你平时使用的 AI 助手（ChatGPT、Claude、Gemini、豆包、Kimi 等）。具备命令行能力的 AI 客户端会直接帮你完成安装；纯聊天 AI 会一步步引导你执行。`____` 处填你自己的信息，不知道就保留，让 AI 帮你自动检测。

```text
你是我的 Windows 安装助手。请帮我安装 ChatGPT-proxy（让 Windows 版 ChatGPT 桌面端和 Codex 不开 TUN 模式也能稳定走代理的工具），一步一步做，做完告诉我结果。

【项目】https://github.com/Txk1001/ChatGPT-proxy （仅 Windows 10/11 x64；支持 Microsoft Store MSIX 版 OpenAI.Codex 与独立版 ChatGPT.exe）
【我的情况】我的本地代理地址和端口：____（不知道就帮我检测本机代理软件端口与协议）；我想装的版本：完整版 Full / 精简版 Lite（不确定就默认装完整版 Full）

【步骤】
1. 打开 PowerShell（普通权限即可），运行在线安装脚本（默认直连 GitHub，8 秒超时并校验脚本结尾）：
& { [Net.ServicePointManager]::SecurityProtocol=3072; $u='https://raw.githubusercontent.com/Txk1001/ChatGPT-proxy/main/scripts/install-online.ps1'; $r=[Net.WebRequest]::Create($u); $r.Timeout=8000; $r.ReadWriteTimeout=8000; $p=$r.GetResponse(); try{$t=(New-Object IO.StreamReader($p.GetResponseStream(),[Text.Encoding]::UTF8)).ReadToEnd()}finally{$p.Dispose()}; if(-not $t -or -not $t.TrimEnd().EndsWith('# cgp-eof')){throw '脚本不完整或非预期响应'}; $s=[scriptblock]::Create($t); Write-Host $u -ForegroundColor DarkGray; & $s @args }
   如果要跳过交互直接完整安装：在命令末尾加 -Yes；如果只需不改系统的精简版：加 -Lite -Yes；如果要指定代理端口：加 -ProxyPort 7897。如果直连 GitHub 超时，先确认我同意后再使用下方「方式一」里的镜像命令。
2. 脚本会自动探测本机活跃代理与已安装的 ChatGPT 客户端，下载路线按「本地代理 → GitHub 镜像 → 直连」回退，并对下载包强制做 SHA256 校验后部署到 %LOCALAPPDATA%\ChatGPT-proxy。镜像地址列表：https://wget.la/ 、https://gh-proxy.com/ 、https://rapidgit.jjda.de5.net/ 、https://fastgit.cc/ 、https://github.boki.moe/ 、https://github.ednovas.xyz/
3. 如果在线脚本失败：打开 https://github.com/Txk1001/ChatGPT-proxy/releases 下载最新 ChatGPT-proxy-v*-win-x64.zip（或 lite 包）与 SHA256SUMS.txt，解压到 %LOCALAPPDATA%\ChatGPT-proxy 后运行包内的 doctor.bat（或 powershell -ExecutionPolicy Bypass -File .\doctor.ps1 -Action Setup）。
4. 安装完成后，运行 %LOCALAPPDATA%\ChatGPT-proxy\doctor.bat 做一次只读体检，确认本机代理端口、chatgpt.com:443 连通性与 ~/.codex/config.toml 全部通过。
5. 通过桌面「ChatGPT (代理)」快捷方式或 ChatGPTProxy.exe 启动 ChatGPT 即可；如果是 OAuth 首次登录且浏览器打不开登录页，在界面里点一下「20 秒临时系统代理」窗口再完成登录。

【规则】
- 每一步先用一句话告诉我要做什么，再执行；不要修改与本项目无关的文件；需要关闭或重启我正在运行的 ChatGPT 时先问我。
- 如果某一步失败，把完整报错原文发给我，并改用上面的备选方案继续，不要自己编造命令或跳过 SHA256 校验。
- 全部完成后用一句话告诉我：安装目录、检测到的 ChatGPT 类型、生效的代理地址与端口、体检是否全部通过。
```

> 提示词与本仓库的 `scripts/install-online.ps1` 与 `scripts/doctor.bat` 严格对应。若 AI 遇到网络问题，也可直接看下面的方式一与方式二。

### 方式一：PowerShell 单行在线安装

在 Windows PowerShell 5.1 或 PowerShell 7 中粘贴运行（直连 GitHub，8 秒超时并校验脚本结尾标识 `# cgp-eof`）：

```powershell
& { [Net.ServicePointManager]::SecurityProtocol=3072; $u='https://raw.githubusercontent.com/Txk1001/ChatGPT-proxy/main/scripts/install-online.ps1'; $r=[Net.WebRequest]::Create($u); $r.Timeout=8000; $r.ReadWriteTimeout=8000; $p=$r.GetResponse(); try{$t=(New-Object IO.StreamReader($p.GetResponseStream(),[Text.Encoding]::UTF8)).ReadToEnd()}finally{$p.Dispose()}; if(-not $t -or -not $t.TrimEnd().EndsWith('# cgp-eof')){throw '脚本不完整或非预期响应'}; $s=[scriptblock]::Create($t); Write-Host $u -ForegroundColor DarkGray; & $s @args }
```

如果直连超时且未开启系统代理，可使用下方镜像回退命令（经第三方镜像拉取脚本，随后安装包仍会强制校验官方 `SHA256SUMS.txt`）：

```powershell
& { [Net.ServicePointManager]::SecurityProtocol=3072; $s=$null; foreach($x in @('https://wget.la/https://raw.githubusercontent.com/Txk1001/ChatGPT-proxy/main/scripts/install-online.ps1','https://gh-proxy.com/https://raw.githubusercontent.com/Txk1001/ChatGPT-proxy/main/scripts/install-online.ps1')){try{$r=[Net.WebRequest]::Create($x); $r.Timeout=8000; $r.ReadWriteTimeout=8000; $p=$r.GetResponse(); try{$t=(New-Object IO.StreamReader($p.GetResponseStream(),[Text.Encoding]::UTF8)).ReadToEnd()}finally{$p.Dispose()}; if($t -and $t.TrimEnd().EndsWith('# cgp-eof')){$s=[scriptblock]::Create($t); Write-Host $x -ForegroundColor DarkGray; break}}catch{}}; if(-not $s){throw '镜像下载失败或脚本不完整'}; & $s @args }
```

不带 `-Yes` / `-Lite` / `-Uninstall` 运行时会显示交互菜单：**`1 完整安装 / 2 只用 Lite / 3 完全卸载 / 0 退出`**。  
下载顺序：**本地活跃代理（环境变量 / 系统代理 / 常用端口）→ GitHub 镜像（自动剥离外层镜像前缀防双层嵌套）→ 直连 GitHub**；下载后**强制执行 SHA256 校验**，已有的 `config.json` **绝不覆盖**。

需要传参时把参数加在命令末尾，例如 `... & $s @args } -ProxyPort 7897 -Yes`：

| 参数 | 说明 |
|:--|:--|
| `-ProxyHost <主机>` | 手动指定上游代理地址（默认 `127.0.0.1`） |
| `-ProxyPort <端口>` | 手动指定上游代理端口（默认自动探测本机端口） |
| `-ProxyType http\|socks5` | 手动指定上游代理协议（默认自动探测区分） |
| `-Version <版本>` | 安装指定版本（如 `1.1.0`，默认自动解析最新 Release） |
| `-InstallDir <目录>` | 自定义安装目录（默认 `%LOCALAPPDATA%\ChatGPT-proxy`） |
| `-Lite` | 只装 Lite 精简版（不改环境变量、系统代理、快捷方式与 Codex TOML） |
| `-Uninstall` | 完全卸载：恢复快捷方式 / 环境变量 / 系统代理备份并清理程序（保留 `config.json`） |
| `-Purge` | 配合 `-Uninstall`（或单独使用）：连同 `config.json`、日志与备份彻底删除 |
| `-Yes` | 跳过交互菜单与确认提示 |
| `-DryRun` | 演练模式：只输出探测结果与安装计划，不修改任何文件或系统配置 |

### 方式二：下载 Release 离线包（Full / Lite / Portable CLI）

从 [Releases](https://github.com/Txk1001/ChatGPT-proxy/releases) 下载所需压缩包：

| 发布资产 | 内容与适用场景 |
|:--|:--|
| `ChatGPT-proxy-vX-win-x64.zip` | **Full 完整版**：`ChatGPTProxy.exe`（Agy-Proxy 风格左侧边栏 WebUI 控制台 + Edge App 窗口 + 系统托盘）、`ChatGPTProxyCli.exe`、`START-HERE.html`、`doctor.ps1`、`doctor.bat`、`setup.bat`、`config.example.json` |
| `ChatGPT-proxy-vX-lite-win-x64.zip` | **Lite 精简版**：`ChatGPTProxyLite.exe`（无驻留单次启动器）、`START-HERE.html`、`doctor.ps1`、`doctor.bat`、`config.example.json` |
| `ChatGPT-proxy-vX-portable-cli-x64.zip` | **便携 CLI 版**：`ChatGPTProxyCli.exe` + `portable.flag` + 体检与配置向导（配置与日志保存在同目录） |
| `SHA256SUMS.txt` | 所有压缩包的 SHA256 校验清单 |

离线部署步骤：

1. 将压缩包解压到专用目录（例如 `%LOCALAPPDATA%\ChatGPT-proxy\`）；
2. **Full 版**：双击 **`setup.bat`**（自动探测本机代理写入 `config.json`、修复 `~/.codex/config.toml`、创建桌面「ChatGPT (代理)」快捷方式），之后运行 `ChatGPTProxy.exe`；
3. **Lite 版**：双击 **`doctor.bat`** 检查并生成 `config.json`（或用 `START-HERE.html` 导出配置），然后直接运行 `ChatGPTProxyLite.exe`；
4. 随时可双击 **`doctor.bat`** 进行只读健康体检。

---

## 核心特性

### 为什么比单纯开系统代理更稳？

| 痛点场景 | 仅靠 Windows 系统代理 / 手动配置 | 使用 ChatGPT-proxy |
|:--|:--|:--|
| **Store MSIX (`OpenAI.Codex`) 传参** | 无现成入口给 MSIX 容器传 `--proxy-server` | COM `IApplicationActivationManager` 精准激活并注入参数，Store 自动更新不失效 |
| **带密码的 SOCKS5 上游** | Chromium `--proxy-server` 原生不支持 SOCKS5 认证 | 内置本地桥接统一对外提供免认证入口，上游支持 SOCKS5 RFC 1929 & HTTP Basic |
| **Codex 1/5 → 5/5 断线重连** | Codex 忽略系统代理且环境变量缺失 | 自动写入 `~/.codex/config.toml` 顶层 `respect_system_proxy = true`（UTF-8 无 BOM）+ 注入 `NODE_USE_ENV_PROXY=1` |
| **代理掉线防直连风控** | 端口拒绝后客户端可能回退直连暴露真实 IP | **Kill Switch** 保持本地监听并返回 `503` / `SOCKS5 0x01` 熔断阻断 |
| **浏览器 OAuth 登录跳转** | 仅代理客户端时，系统默认浏览器打不开登录回调 | 一键开启 **20 秒临时系统代理窗口** + 独立看门狗进程兜底恢复 |

### Full vs Lite 选择建议

详见 [docs/lite-build.md](docs/lite-build.md)：

- **Full 完整版**：适合日常主力使用，提供 **Agy-Proxy 风格左侧边栏 WebUI 控制台**（`ChatGPTProxy.exe` 内置 `HttpListener` + Edge `--app` 无边框独立窗口 + 系统托盘），集成实时隧道日志、一键 20 秒登录系统代理窗口、Kill Switch 开关、Codex 配置修复及桌面快捷方式管理。
- **Lite 精简版**：适合受控环境或临时使用，**绝不修改用户环境变量、系统代理、桌面快捷方式或 `~/.codex/config.toml`**；拉起 ChatGPT 后托管本地代理桥，待 ChatGPT 退出即自动退出。

---

## 配置说明

配置文件位于 `%LOCALAPPDATA%\ChatGPT-proxy\config.json`（若设置 `CHATGPT_PROXY_HOME` 环境变量或同目录存在 `portable.flag` / `config.json`，则优先使用对应目录）。

常用字段摘要（完整说明见 [docs/configuration.md](docs/configuration.md)）：

```json
{
  "version": 1,
  "language": "auto",
  "theme": "system",
  "proxy": {
    "enabled": true,
    "type": "http",
    "host": "127.0.0.1",
    "port": 7897,
    "username": "",
    "password": ""
  },
  "bridge": {
    "enabled": true,
    "listen_host": "127.0.0.1",
    "listen_port": 0
  },
  "launch": {
    "target_mode": "auto",
    "custom_exe_path": "",
    "disable_quic": true,
    "inject_env": true,
    "bypass_list": ["localhost", "127.0.0.1", "::1", "10.*", "172.16.*", "192.168.*", "*.local"],
    "temp_sys_proxy_seconds": 20
  },
  "guard": {
    "kill_switch": false,
    "auto_fix_codex_toml": true,
    "hijack_shortcuts": false
  }
}
```

> 运行 `ChatGPTProxy.exe` 会直接打开内置 `HttpListener` 驱动的 **Agy-Proxy 风格左侧边栏 WebUI 控制台**（Edge `--app` 无边框窗口）在线修改并热保存配置；离线包内的 `START-HERE.html` 亦可脱离主程序以纯静态模式打开并导入/导出 `config.json`。

---

## 体检与命令行工具

### `doctor.bat` / `doctor.ps1`

详细检查项与故障排查见 [docs/doctor.md](docs/doctor.md)：

```powershell
.\scripts\doctor.ps1 -Action Inspect          # 只读体检：系统/MSIX/端口协议/TLS连通性/Codex TOML/残留检测
.\scripts\doctor.ps1 -Action Inspect -Json    # 输出纯净 JSON 报告
.\scripts\doctor.ps1 -Action Setup            # 首次初始化部署（不覆盖已有 config.json）
.\scripts\doctor.ps1 -Action Repair -Yes      # 自动修复失效代理端口、Codex 配置与残留备份
.\scripts\doctor.ps1 -Action Restore -Yes     # 完全还原系统代理、快捷方式与用户环境变量
```

### `ChatGPTProxyCli.exe`

```powershell
.\ChatGPTProxyCli.exe --detect --json
.\ChatGPTProxyCli.exe --test --host 127.0.0.1 --port 7897 --type http --target chatgpt.com:443 --json
.\ChatGPTProxyCli.exe --doctor --json
.\ChatGPTProxyCli.exe --doctor --fix
.\ChatGPTProxyCli.exe --launch --keep-alive
.\ChatGPTProxyCli.exe --login-window 20
.\ChatGPTProxyCli.exe --restore
```

---

## 从源码编译

本仓库零外部依赖，直接使用 Windows 内置 `.NET Framework 4.8` C# 5 编译器 (`csc.exe`) 与 PowerShell 5.1/7 构建：

```powershell
# 全量编译 Full (output\) + Lite (output-lite\) 并执行 C# 与 PowerShell 全量测试
.\build.ps1 -Clean -RunTests

# 仅编译 Lite 精简版 (output-lite\)
.\build.ps1 -Lite -Clean

# 打包发布 ZIP 资产与 SHA256SUMS.txt 至 dist\
.\scripts\package-release.ps1
```

---

## 常见问题

<details>
<summary><b>1. Codex 一直显示「正在重新连接 1/5 → 5/5」怎么办？</b></summary>

1. 运行 `doctor.bat` 确认 `~/.codex/config.toml` 顶层（任何 `[section]` 之前）已写入 `respect_system_proxy = true` 且文件为 **UTF-8 无 BOM**（可直接运行 `.\doctor.ps1 -Action Repair -Yes` 自动修复）；
2. 确认 Full 版配置中 `launch.inject_env` 为 `true`，通过 `ChatGPTProxy.exe` 或桌面「ChatGPT (代理)」启动客户端，让其写入 `HTTP_PROXY` / `HTTPS_PROXY` / `NODE_USE_ENV_PROXY=1` 后再重启 ChatGPT；
3. 使用 `ChatGPTProxyCli.exe --test` 确认当前代理能正常完成对 `chatgpt.com:443` 的 TLS 握手。

</details>

<details>
<summary><b>2. 点击登录跳转到浏览器后，网页打不开怎么处理？</b></summary>

浏览器默认只读取 Windows 系统代理。如果你平时不开全局系统代理，只需在 `ChatGPTProxy.exe` 界面点击「20 秒临时系统代理」（或运行 `ChatGPTProxyCli.exe --login-window 20`），在 20 秒内完成浏览器登录即可，到期后（即使主程序异常退出）独立看门狗都会自动恢复你原来的系统代理设置。

</details>

<details>
<summary><b>3. 提示「Kill Switch 已熔断」且无法联网？</b></summary>

说明你开启了 `guard.kill_switch = true`，而当前 `proxy.enabled = false` 或上游代理不可达。此时本地代理桥刻意返回 `HTTP 503` / `SOCKS5 0x01` 防止直连。请启动你的代理软件并恢复端口连通，或在确认允许直连时关闭 `kill_switch`。

</details>

<details>
<summary><b>4. 为什么不用系统代理直接连，还要启用本地透明桥？</b></summary>

一方面 Chromium 原生 `--proxy-server` 不支持带账号密码的 SOCKS5 代理，另一方面只有通过内置本地代理桥才能实现「端口不断但拒绝直连」的 Kill Switch 熔断，以及实时统计连接域名和字节数。

</details>

<details>
<summary><b>5. 企业终端对环境变量或快捷方式管控较严怎么办？</b></summary>

请使用 **Lite 精简版**（`install-online.ps1 -Lite -Yes` 或下载 `ChatGPT-proxy-vX-lite-win-x64.zip`）。Lite 版不写任何用户环境变量、不接管快捷方式、不修改 `~/.codex/config.toml`，仅在运行期间托管内存态代理桥并在 ChatGPT 退出后自动结束。

</details>

---

## 文档导航

- [完整配置项说明](docs/configuration.md)
- [体检与故障排查手册](docs/doctor.md)
- [Full 与 Lite 差异说明](docs/lite-build.md)
- [架构与模块契约](docs/ARCHITECTURE.md)

## 开源许可

[MIT License](LICENSE) © 2026 Txk1001
