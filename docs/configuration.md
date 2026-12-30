# 配置说明 (`config.json` 与 Codex TOML)

本文档说明 `ChatGPT-proxy` 的配置文件定位规则、全量字段含义、离线配置向导使用方法以及 Codex CLI/后端配置文件修复机制。

---

## 1. 数据与配置文件路径解析顺序

`ChatGPTProxy.exe`、`ChatGPTProxyCli.exe` 与 `ChatGPTProxyLite.exe` 均按以下优先级解析数据根目录（`ConfigStore.GetBaseDataDirectory()`）：

1. **环境变量 `CHATGPT_PROXY_HOME`**：若已设置且非空，优先将该目录作为配置与日志根目录；
2. **便携模式（运行目录同级）**：若可执行文件同级目录下存在 `portable.flag` 或已存在 `config.json`，则直接使用程序所在目录；
3. **默认用户数据目录**：`%LOCALAPPDATA%\ChatGPT-proxy\`。

该目录下常见文件结构如下：

```text
%LOCALAPPDATA%\ChatGPT-proxy\
├── config.json              # 主配置文件（UTF-8 无 BOM）
├── config-backups\          # doctor -Action Repair 修改前的配置备份
├── logs\proxy-YYYYMMDD.log  # 脱敏运行日志
├── shortcut-backups\        # 原始 .lnk 快捷方式二进制备份与 manifest.json
└── sysproxy-backup.json     # 临时系统代理状态备份（正常退出或超时后自动删除）
```

---

## 2. 完整配置结构示例 (`config.json`)

发布包内附带 `config.example.json`，也可使用离线向导页面 `START-HERE.html` 可视化编辑并导出：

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
    "bypass_list": [
      "localhost",
      "127.0.0.1",
      "::1",
      "10.*",
      "172.16.*",
      "192.168.*",
      "*.local"
    ],
    "temp_sys_proxy_seconds": 20
  },
  "guard": {
    "kill_switch": false,
    "auto_fix_codex_toml": true,
    "hijack_shortcuts": false
  }
}
```

---

## 3. 配置字段详解

### 基础与外观字段

| 字段 | 类型 | 默认值 | 说明 |
|:--|:--|:--|:--|
| `version` | int | `1` | 配置文件格式版本号 |
| `language` | string | `"auto"` | 界面语言：`auto`（跟随系统）/ `zh-cn` / `en` |
| `theme` | string | `"system"` | 界面主题：`system`（跟随 Windows 浅/深色）/ `light` / `dark` |

### `proxy`（上游代理配置）

| 字段 | 类型 | 默认值 | 说明 |
|:--|:--|:--|:--|
| `proxy.enabled` | bool | `true` | 是否启用代理。设为 `false` 时：若 `guard.kill_switch` 为 `false` 则直连；若 `kill_switch` 为 `true` 则本地桥接熔断阻断直连 |
| `proxy.type` | string | `"http"` | 上游协议：`http` / `socks5` / `direct`（别名 `socks`/`socks5h` 自动归一化为 `socks5`，`https` 归一化为 `http`） |
| `proxy.host` | string | `"127.0.0.1"` | 上游代理服务器主机名或 IP |
| `proxy.port` | int | `7897` | 上游代理端口（1–65535；常见 Clash Verge 为 `7897`、Clash/Mihomo 为 `7890`、v2rayN HTTP 为 `10809` / SOCKS5 为 `10808`） |
| `proxy.username` | string | `""` | 上游认证用户名（支持 HTTP Basic 与 SOCKS5 RFC 1929；日志中自动脱敏） |
| `proxy.password` | string | `""` | 上游认证密码（日志中自动脱敏，绝不写入明文） |

### `bridge`（内置本地透明代理桥）

| 字段 | 类型 | 默认值 | 说明 |
|:--|:--|:--|:--|
| `bridge.enabled` | bool | `true` | 是否启用本地单端口多协议桥接。开启后 Chromium 与环境变量统一指向本地回环桥接端口，彻底解决 Chromium 原生不支持 SOCKS5 账号密码认证及无法熔断的问题 |
| `bridge.listen_host` | string | `"127.0.0.1"` | 本地桥接监听地址 |
| `bridge.listen_port` | int | `0` | 本地桥接端口；`0` 表示每次启动由系统自动分配空闲端口（推荐，避免端口冲突） |

> 即使同一本地端口同时接收 Chromium HTTP `CONNECT` 与 CLI 工具的 `SOCKS5`（首字节 `0x05`）请求，本地代理桥都能自动识别并统一转发到上游代理。

### `launch`（客户端探测与拉起参数）

| 字段 | 类型 | 默认值 | 说明 |
|:--|:--|:--|:--|
| `launch.target_mode` | string | `"auto"` | 启动目标：`auto`（优先 MSIX，再独立版）/ `msix` / `standalone` |
| `launch.custom_exe_path` | string | `""` | 手动指定独立版 `ChatGPT.exe` 的完整路径（当使用非标准安装路径时填写） |
| `launch.disable_quic` | bool | `true` | 为 Chromium 注入 `--disable-quic`，防止部分网络下 UDP/HTTP3 绕过代理或丢包 |
| `launch.inject_env` | bool | `true` | 在 Full 版启动时写入用户级环境变量 `HTTP_PROXY` / `HTTPS_PROXY` / `ALL_PROXY` / `NO_PROXY` / `NODE_USE_ENV_PROXY=1` 并广播 `WM_SETTINGCHANGE`，让 MSIX DCOM 激活进程及内嵌 Codex/Node 后端统一走桥接端口（**Lite 版强制忽略此开关，绝不修改环境变量**） |
| `launch.bypass_list` | string[] | 内网与回环网段 | 绕过代理的地址列表（会同时映射为 `--proxy-bypass-list` 与 `NO_PROXY`） |
| `launch.temp_sys_proxy_seconds` | int | `20` | 登录跳转临时系统代理窗口秒数（1–3600）。开启 OAuth 浏览器登录兜底后，到期自动还原原系统代理 |

### `guard`（安全熔断与体验增强）

| 字段 | 类型 | 默认值 | 说明 |
|:--|:--|:--|:--|
| `guard.kill_switch` | bool | `false` | **防直连熔断**：上游代理故障或被禁用时，保持本地桥接端口监听并返回 `HTTP 503` / `SOCKS5 0x01` 拒绝连接，绝不允许客户端静默回退直连 |
| `guard.auto_fix_codex_toml` | bool | `true` | 启动与体检修复时确保 Codex 配置文件顶层存在 `respect_system_proxy = true`（仅 Full 版与 `doctor` 修复生效，Lite 版保持只读） |
| `guard.hijack_shortcuts` | bool | `false` | 是否允许 `--enable` 接管原有桌面与开始菜单 `ChatGPT.lnk`（接管前会完整备份原 `.lnk` 二进制文件到 `shortcut-backups\`） |

---

## 4. Agy-Proxy 风格 WebUI 控制台与离线配置向导 (`START-HERE.html`)

- **Full 版 WebUI 控制台（v1.1.0 起）**：直接运行 `ChatGPTProxy.exe`，内置 `HttpListener` 本地服务端会打开 **Agy-Proxy 风格左侧边栏控制台**（通过 Microsoft Edge `--app` 模式呈现无边框独立桌面窗口，并驻留系统托盘；未检测到 Edge 时自动回退默认浏览器）。在控制台中可直接扫描代理端口、测试 TLS 连通性、热保存 `config.json`、管理 Kill Switch、修复 Codex 配置、开启 20 秒临时登录系统代理并查看实时隧道日志。
- **纯静态离线向导 (`START-HERE.html`)**：源码位于 `resources/config-web/index.html`，可脱离 `ChatGPTProxy.exe` 直接双击以 `file://` 打开（适合 Lite 版或预配置阶段）：
  1. 导入现有的 `config.json` 或从预设模板起步；
  2. 填写代理类型、地址、端口、认证信息与 Kill Switch 开关；
  3. 点击导出生成标准 `config.json` 并保存到配置目录，随后运行 `doctor.bat` 验证连通性。

---

## 5. Codex 配置 (`~/.codex/config.toml`) 规范

ChatGPT Desktop 内置的 Codex 后端与独立 Codex CLI 读取 `$env:CODEX_HOME\config.toml`（若未设置则读取 `%USERPROFILE%\.codex\config.toml`）。

- 必须位于**顶层表（第一个 `[section]` 之前）**：

```toml
respect_system_proxy = true
```

- 必须以 **UTF-8 无 BOM** 编码写入（Rust TOML 解析器遇到 BOM 时可能报错）。`doctor.ps1 -Action Setup/Repair` 与 `ChatGPTProxyCli.exe --doctor --fix` 均严格采用 UTF-8 无 BOM 写盘。
