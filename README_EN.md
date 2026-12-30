<h1 align="center">ChatGPT-proxy</h1>

<p align="center">
  <a href="#introduction">Introduction</a> ·
  <a href="#installation">Installation</a> ·
  <a href="#features">Features</a> ·
  <a href="#configuration">Configuration</a> ·
  <a href="#doctor--cli">Doctor &amp; CLI</a> ·
  <a href="#build-from-source">Build</a> ·
  <a href="#faq">FAQ</a>
</p>

<p align="center">
  <b>🚀 Route Windows ChatGPT Desktop (Store MSIX / Standalone) &amp; Codex through your proxy reliably — no global system proxy or TUN mode required</b>
</p>

<p align="center">
  <a href="https://github.com/Txk1001/ChatGPT-proxy/actions"><img src="https://github.com/Txk1001/ChatGPT-proxy/actions/workflows/build.yml/badge.svg" alt="Build Status"/></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue.svg" alt="License"/></a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20x64-lightgrey.svg" alt="Platform"/>
  <img src="https://img.shields.io/badge/runtime-.NET%204.8%20Zero--Deps-brightgreen.svg" alt="Runtime"/>
</p>

<p align="center">
  <a href="README.md">🇨🇳 中文</a> |
  🇬🇧 English
</p>

---

## Introduction

Using Windows ChatGPT Desktop (especially the Microsoft Store MSIX package `OpenAI.Codex` and its embedded Codex backend) behind a local or authenticated proxy brings several practical issues:

- **No direct CLI arguments for MSIX**: Store-packaged MSIX apps live in AppModel containers and cannot simply take `--proxy-server` via a regular executable path;
- **No native SOCKS5 username/password in Chromium**: Chromium's `--proxy-server` does not support authenticated SOCKS5 proxies;
- **Codex "Reconnecting 1/5 → 5/5" loops**: Without top-level `respect_system_proxy = true` (UTF-8 without BOM) and scoped proxy environment variables, the embedded Codex backend drops connections or bypasses the proxy;
- **Silent direct fallback & OAuth login gaps**: If an upstream proxy dies, apps may silently fall back to direct connections, while browser-based OAuth login requires temporary system proxy routing.

**ChatGPT-proxy** solves all of these with zero external runtime dependencies (pure C# 5 / .NET Framework 4.8, works out-of-the-box on Windows 10/11):

- **Agy-Proxy style left-sidebar WebUI console (v1.1.0)**: `ChatGPTProxy.exe` hosts a local `HttpListener` server and opens a **Microsoft Edge `--app` frameless desktop window** alongside a persistent system tray icon for configuration, port scanning, TLS probing, live tunnel logs, and one-click launch;
- Dynamically resolves `OpenAI.Codex` MSIX (`AppxManifest.xml` AUMID) and launches it via Windows COM `IApplicationActivationManager` with Chromium proxy flags (survives Store auto-updates), plus standalone `ChatGPT.exe` support;
- Built-in single-port multi-protocol **Local Proxy Bridge**: auto-detects inbound `HTTP CONNECT` and `SOCKS5`, forwarding to upstream **SOCKS5 (with RFC 1929 auth)**, **HTTP CONNECT (with Basic auth)**, or direct;
- **Kill Switch circuit breaker**: keeps the local bridge socket open and rejects connections with `HTTP 503` / `SOCKS5 0x01` whenever upstream is disabled or broken — never letting clients silently fall back to direct connections;
- **Codex config fixer**: ensures top-level `respect_system_proxy = true` in `~/.codex/config.toml` written strictly as **UTF-8 without BOM**;
- **20-second temporary system proxy window + detached watchdog**: automatically enables and restores Windows system proxy (`sysproxy-backup.json`) for OAuth browser logins even if the main app crashes.

---

## Installation

### Option 0: Let AI Install It for You (Beginner-Friendly)

Not comfortable with terminals? Copy and paste the prompt below to your AI assistant (ChatGPT, Claude, Gemini, etc.). Tool-enabled AI clients can run the steps directly; chat-only AIs will guide you step by step. Replace `____` if you know your proxy details, or leave it blank to let the AI auto-detect.

```text
You are my Windows installation assistant. Please help me install ChatGPT-proxy (a proxy bridge and launcher for Windows ChatGPT Desktop & Codex that works without TUN mode), step by step, and summarize the result when done.

[Project] https://github.com/Txk1001/ChatGPT-proxy (Windows 10/11 x64; supports Microsoft Store MSIX OpenAI.Codex and standalone ChatGPT.exe)
[My setup] My local proxy address & port: ____ (if blank, detect active proxy ports/protocols on my machine); Desired edition: Full / Lite (default to Full if unsure)

[Steps]
1. Open PowerShell (normal user permissions are fine) and run the online installer (direct GitHub by default, 8s timeout with # cgp-eof integrity check):
& { [Net.ServicePointManager]::SecurityProtocol=3072; $u='https://raw.githubusercontent.com/Txk1001/ChatGPT-proxy/main/scripts/install-online.ps1'; $r=[Net.WebRequest]::Create($u); $r.Timeout=8000; $r.ReadWriteTimeout=8000; $p=$r.GetResponse(); try{$t=(New-Object IO.StreamReader($p.GetResponseStream(),[Text.Encoding]::UTF8)).ReadToEnd()}finally{$p.Dispose()}; if(-not $t -or -not $t.TrimEnd().EndsWith('# cgp-eof')){throw 'Incomplete or unexpected install script'}; $s=[scriptblock]::Create($t); Write-Host $u -ForegroundColor DarkGray; & $s @args }
   To install non-interactively append -Yes; for Lite edition append -Lite -Yes; to specify a proxy port append -ProxyPort 7897. If direct GitHub times out, ask me before using the mirror command in Option 1.
2. The script auto-detects active local proxies and installed ChatGPT packages, falls back across Local Proxy -> GitHub Mirrors -> Direct GitHub, enforces mandatory SHA256 verification, and deploys to %LOCALAPPDATA%\ChatGPT-proxy. Mirror list: https://wget.la/ , https://gh-proxy.com/ , https://rapidgit.jjda.de5.net/ , https://fastgit.cc/ , https://github.boki.moe/ , https://github.ednovas.xyz/
3. If the online script fails: open https://github.com/Txk1001/ChatGPT-proxy/releases , download ChatGPT-proxy-v*-win-x64.zip (or lite zip) and SHA256SUMS.txt, extract to %LOCALAPPDATA%\ChatGPT-proxy, and run doctor.bat (or doctor.ps1 -Action Setup).
4. After installation, run %LOCALAPPDATA%\ChatGPT-proxy\doctor.bat to verify proxy port, TLS connectivity to chatgpt.com:443, and ~/.codex/config.toml.
5. Launch ChatGPT via the Desktop "ChatGPT (代理)" shortcut or ChatGPTProxy.exe. If OAuth browser login fails to load without a global proxy, use the 20s temporary system proxy button in the UI.

[Rules]
- Before each step, state in one sentence what you will do; never touch unrelated files; ask me first before closing any running ChatGPT process.
- If a step fails, show me the full error text and use the fallbacks above; never invent commands or skip SHA256 verification.
- When finished, report in one sentence: install path, detected ChatGPT type, configured proxy address/port, and doctor check status.
```

### Option 1: PowerShell One-Line Online Installer

Run in Windows PowerShell 5.1 or PowerShell 7 (fetches directly from GitHub with an 8s timeout and `# cgp-eof` end-of-script check):

```powershell
& { [Net.ServicePointManager]::SecurityProtocol=3072; $u='https://raw.githubusercontent.com/Txk1001/ChatGPT-proxy/main/scripts/install-online.ps1'; $r=[Net.WebRequest]::Create($u); $r.Timeout=8000; $r.ReadWriteTimeout=8000; $p=$r.GetResponse(); try{$t=(New-Object IO.StreamReader($p.GetResponseStream(),[Text.Encoding]::UTF8)).ReadToEnd()}finally{$p.Dispose()}; if(-not $t -or -not $t.TrimEnd().EndsWith('# cgp-eof')){throw 'Incomplete or unexpected install script'}; $s=[scriptblock]::Create($t); Write-Host $u -ForegroundColor DarkGray; & $s @args }
```

If direct access to GitHub times out and you choose to use third-party mirrors (release archives are still strictly verified against `SHA256SUMS.txt`):

```powershell
& { [Net.ServicePointManager]::SecurityProtocol=3072; $s=$null; foreach($x in @('https://wget.la/https://raw.githubusercontent.com/Txk1001/ChatGPT-proxy/main/scripts/install-online.ps1','https://gh-proxy.com/https://raw.githubusercontent.com/Txk1001/ChatGPT-proxy/main/scripts/install-online.ps1')){try{$r=[Net.WebRequest]::Create($x); $r.Timeout=8000; $r.ReadWriteTimeout=8000; $p=$r.GetResponse(); try{$t=(New-Object IO.StreamReader($p.GetResponseStream(),[Text.Encoding]::UTF8)).ReadToEnd()}finally{$p.Dispose()}; if($t -and $t.TrimEnd().EndsWith('# cgp-eof')){$s=[scriptblock]::Create($t); Write-Host $x -ForegroundColor DarkGray; break}}catch{}}; if(-not $s){throw 'Failed to download valid script from mirrors'}; & $s @args }
```

Without `-Yes` / `-Lite` / `-Uninstall`, an interactive menu appears: **`1 Full Install / 2 Lite Only / 3 Uninstall / 0 Exit`**.  
Download fallback order: **Local Active Proxy (env / system proxy / common ports) → GitHub Mirrors (automatically stripping rewritten outer mirror prefixes) → Direct GitHub**, followed by **mandatory SHA256 verification**. Existing `config.json` files are **never overwritten**.

Append parameters after `& $s @args }`, e.g., `... & $s @args } -ProxyPort 7897 -Yes`:

| Parameter | Description |
|:--|:--|
| `-ProxyHost <host>` | Override upstream proxy host (default `127.0.0.1`) |
| `-ProxyPort <port>` | Override upstream proxy port (default: auto-detect) |
| `-ProxyType http\|socks5` | Override upstream proxy protocol (default: auto-probe) |
| `-Version <ver>` | Install a specific version (e.g. `1.1.0`; default: latest Release) |
| `-InstallDir <dir>` | Custom install folder (default: `%LOCALAPPDATA%\ChatGPT-proxy`) |
| `-Lite` | Deploy Lite edition only (never modifies env vars, shortcuts, or `~/.codex/config.toml`) |
| `-Uninstall` | Full uninstall: restore shortcuts, env vars, and sysproxy backups; keep `config.json` |
| `-Purge` | Combine with `-Uninstall` (or standalone) to permanently delete `config.json`, logs, and backups |
| `-Yes` | Skip interactive menu and prompts |
| `-DryRun` | Preview detected ChatGPT, local proxies, download routes, and plan without modifying disk |

### Option 2: Offline Release Archives (Full / Lite / Portable CLI)

Download from [Releases](https://github.com/Txk1001/ChatGPT-proxy/releases):

| Release Asset | Contents & Use Case |
|:--|:--|
| `ChatGPT-proxy-vX-win-x64.zip` | **Full Edition**: `ChatGPTProxy.exe` (Agy-Proxy style left-sidebar WebUI console + Edge App window + system tray), `ChatGPTProxyCli.exe`, `START-HERE.html`, `doctor.ps1`, `doctor.bat`, `setup.bat`, `config.example.json` |
| `ChatGPT-proxy-vX-lite-win-x64.zip` | **Lite Edition**: `ChatGPTProxyLite.exe` (non-resident single-run launcher), `START-HERE.html`, `doctor.ps1`, `doctor.bat`, `config.example.json` |
| `ChatGPT-proxy-vX-portable-cli-x64.zip` | **Portable CLI**: `ChatGPTProxyCli.exe` + `portable.flag` + wizard & doctor tools (stores config/logs alongside EXE) |
| `SHA256SUMS.txt` | Lowercase SHA256 checksum manifest |

Extract to `%LOCALAPPDATA%\ChatGPT-proxy\` (or any directory):
- **Full**: double-click **`setup.bat`** to generate `config.json`, fix `~/.codex/config.toml`, and create the Desktop shortcut, then run `ChatGPTProxy.exe`.
- **Lite**: run **`doctor.bat`** (or open `START-HERE.html` to export `config.json`), then run `ChatGPTProxyLite.exe`.

---

## Features

| Capability | Plain Windows System Proxy | ChatGPT-proxy |
|:--|:--|:--|
| **Store MSIX (`OpenAI.Codex`) launch args** | Cannot pass `--proxy-server` via normal shortcut | COM `IApplicationActivationManager` injects args & tracks Store updates |
| **Authenticated SOCKS5 upstream** | Rejected by Chromium `--proxy-server` | Built-in local bridge translates HTTP/SOCKS5 → SOCKS5 RFC 1929 / HTTP Basic |
| **Codex 1/5 → 5/5 reconnect fix** | Codex ignores registry proxy / lacks env vars | Enforces UTF-8 no-BOM top-level `respect_system_proxy = true` + scoped env |
| **Kill Switch against leaks** | Clients fall back to direct if port refuses | Keeps bridge open and responds with `HTTP 503` / `SOCKS5 0x01` |
| **OAuth browser login** | Fails if system proxy is off | One-click **20s temporary system proxy** + detached watchdog restore |

See [docs/lite-build.md](docs/lite-build.md) for a detailed comparison between Full and Lite.

---

## Configuration

Default location: `%LOCALAPPDATA%\ChatGPT-proxy\config.json` (overridden by `CHATGPT_PROXY_HOME`, or side-by-side `portable.flag` / `config.json`). Launch `ChatGPTProxy.exe` to edit and apply settings live in the **Agy-Proxy style left-sidebar WebUI console** (`HttpListener` + Edge `--app` frameless window + system tray), or open `START-HERE.html` offline to import/export `config.json`. See [docs/configuration.md](docs/configuration.md) for every field.

---

## Doctor & CLI

See [docs/doctor.md](docs/doctor.md) for diagnostics and troubleshooting:

```powershell
.\scripts\doctor.ps1 -Action Inspect          # Read-only health check
.\scripts\doctor.ps1 -Action Inspect -Json    # Pure JSON diagnostic report
.\scripts\doctor.ps1 -Action Setup            # Initial setup (preserves existing config.json)
.\scripts\doctor.ps1 -Action Repair -Yes      # Fix unreachable proxy config, Codex TOML, and stale backups
.\scripts\doctor.ps1 -Action Restore -Yes     # Restore sysproxy, shortcuts, and user env vars
```

CLI examples (`ChatGPTProxyCli.exe`):

```powershell
.\ChatGPTProxyCli.exe --detect --json
.\ChatGPTProxyCli.exe --test --host 127.0.0.1 --port 7897 --type http --target chatgpt.com:443 --json
.\ChatGPTProxyCli.exe --doctor --json
.\ChatGPTProxyCli.exe --launch --keep-alive
.\ChatGPTProxyCli.exe --login-window 20
.\ChatGPTProxyCli.exe --restore
```

---

## Build from Source

Requires only Windows 10/11 built-in `.NET Framework 4.8` (`csc.exe`) and PowerShell 5.1/7:

```powershell
# Build Full (output\) + Lite (output-lite\) and run all C# & PowerShell tests
.\build.ps1 -Clean -RunTests

# Build Lite only (output-lite\)
.\build.ps1 -Lite -Clean

# Package release ZIPs and SHA256SUMS.txt into dist\
.\scripts\package-release.ps1
```

---

## FAQ

- **Codex stuck on "Reconnecting 1/5 → 5/5"?** Run `doctor.bat` or `.\scripts\doctor.ps1 -Action Repair -Yes` so `~/.codex/config.toml` has top-level `respect_system_proxy = true` (UTF-8 without BOM), and launch via `ChatGPTProxy.exe` with `launch.inject_env = true`.
- **Browser OAuth login page won't load?** Trigger the 20-second temporary system proxy window (`ChatGPTProxy.exe` UI or `ChatGPTProxyCli.exe --login-window 20`) during login; the detached watchdog guarantees restoration.
- **Enterprise device restricts env vars or shortcuts?** Use **Lite** (`install-online.ps1 -Lite -Yes` or `ChatGPT-proxy-vX-lite-win-x64.zip`). It never modifies env vars, shortcuts, system proxy, or `config.toml`.

---

## Documentation

- [Configuration Reference](docs/configuration.md)
- [Doctor & Troubleshooting](docs/doctor.md)
- [Full vs Lite Build](docs/lite-build.md)
- [Architecture Contract](docs/ARCHITECTURE.md)

## License

[MIT License](LICENSE) © 2026 Txk1001
