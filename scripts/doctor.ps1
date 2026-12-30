<#
.SYNOPSIS
    ChatGPT-proxy 一键体检、部署、修复与还原工具（兼容 Windows PowerShell 5.1）。

.DESCRIPTION
    覆盖四种运行模式（-Action）：
      -Action Inspect   只读体检（默认）：检查系统版本、OpenAI.Codex MSIX / 独立版、本地代理协议
                        (HTTP vs SOCKS5)、chatgpt.com:443 真实 TLS 连通性、~/.codex/config.toml、
                        用户环境变量、快捷方式及 sysproxy-backup.json 残留。
      -Action Setup     首次部署与环境初始化：恢复残留系统代理备份、探测本机可用代理并生成
                        config.json（已有配置不覆盖）；Full 模式还会修复 ~/.codex/config.toml
                        并创建桌面「ChatGPT (代理)」入口；-Lite 模式绝不改动环境变量/快捷方式/TOML。
      -Action Repair    故障修复：清理残留 sysproxy-backup.json、修补失效代理配置（改前备份）、
                        清理悬空代理环境变量（Full）并修复 ~/.codex/config.toml（Full）。
      -Action Restore   完全还原：恢复 sysproxy-backup.json 系统代理、还原被接管快捷方式并删除
                        「ChatGPT (代理)」、清理用户级代理环境变量。

.PARAMETER Action
    执行动作：Inspect | Setup | Repair | Restore（默认 Inspect）。

.PARAMETER Lite
    按 Lite 精简版约束运行：绝不修改用户环境变量、系统代理、快捷方式或 ~/.codex/config.toml。

.PARAMETER Json
    仅向 stdout 输出单个 JSON 诊断报告对象（无额外文本），便于脚本与 CI 消费。

.PARAMETER InstallDir
    指定 ChatGPT-proxy 安装目录（默认优先脚本所在目录，否则 %LOCALAPPDATA%\ChatGPT-proxy）。

.PARAMETER ProxyHost / ProxyPort / ProxyType
    Setup 时手动指定上游代理；未指定时自动探测本机可用代理。

.PARAMETER Yes
    非交互模式，自动确认修复操作。

.PARAMETER NoRun
    仅加载函数定义而不执行主流程，供测试脚本点源引用。
#>
[CmdletBinding()]
param(
    [ValidateSet("Inspect", "Setup", "Repair", "Restore")]
    [string]$Action = "Inspect",
    [switch]$Lite,
    [switch]$Json,
    [string]$InstallDir = "",
    [string]$ProxyHost = "",
    [int]$ProxyPort = 0,
    [ValidateSet("", "http", "socks5")]
    [string]$ProxyType = "",
    [switch]$Yes,
    [switch]$NoRun
)

$ErrorActionPreference = "Stop"

$script:Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$script:CommonProxyPorts = @(7897, 7890, 7891, 10808, 10809, 1080, 1081, 2080, 8118, 20171, 20172)
$script:ProxyEnvVarNames = @("HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "NO_PROXY", "NODE_USE_ENV_PROXY")

$script:Checks = New-Object System.Collections.ArrayList

function Write-DocLine {
    param([string]$Text, [string]$Color = "Gray")
    if ($Json) { return }
    Write-Host $Text -ForegroundColor $Color
}

function Write-DocSection {
    param([string]$Title)
    if ($Json) { return }
    Write-Host ""
    Write-Host "== $Title ==" -ForegroundColor White
}

function Add-DocCheck {
    param(
        [Parameter(Mandatory = $true)][string]$Id,
        [Parameter(Mandatory = $true)][string]$Name,
        [Parameter(Mandatory = $true)][ValidateSet("ok", "warn", "fail", "info")][string]$Status,
        [Parameter(Mandatory = $true)][string]$Detail,
        [string]$Suggestion = ""
    )
    $item = [pscustomobject]@{
        Id         = $Id
        Name       = $Name
        Status     = $Status
        Detail     = $Detail
        Suggestion = $Suggestion
    }
    [void]$script:Checks.Add($item)
    if (-not $Json) {
        $label = switch ($Status) {
            "ok"   { "[PASS]" }
            "warn" { "[WARN]" }
            "fail" { "[FAIL]" }
            default { "[INFO]" }
        }
        $color = switch ($Status) {
            "ok"   { "Green" }
            "warn" { "Yellow" }
            "fail" { "Red" }
            default { "Cyan" }
        }
        Write-Host ("  {0} {1}: {2}" -f $label, $Name, $Detail) -ForegroundColor $color
        if (-not [string]::IsNullOrWhiteSpace($Suggestion)) {
            Write-Host ("         建议: {0}" -f $Suggestion) -ForegroundColor DarkGray
        }
    }
}

function Resolve-TargetInstallDir {
    param([string]$ExplicitDir)
    if (-not [string]::IsNullOrWhiteSpace($ExplicitDir)) {
        return [System.IO.Path]::GetFullPath($ExplicitDir).TrimEnd([char[]]@('\', '/'))
    }
    $scriptDir = $PSScriptRoot
    if (-not [string]::IsNullOrWhiteSpace($scriptDir)) {
        foreach ($marker in @("ChatGPTProxy.exe", "ChatGPTProxyCli.exe", "ChatGPTProxyLite.exe", "config.json", "config.example.json")) {
            if (Test-Path -LiteralPath (Join-Path $scriptDir $marker) -PathType Leaf) {
                return $scriptDir.TrimEnd([char[]]@('\', '/'))
            }
        }
    }
    $localApp = $env:LOCALAPPDATA
    if ([string]::IsNullOrWhiteSpace($localApp)) {
        $localApp = Join-Path $env:USERPROFILE "AppData\Local"
    }
    return (Join-Path $localApp "ChatGPT-proxy")
}

function Read-JsonFileSafe {
    param([string]$Path)
    if ([string]::IsNullOrWhiteSpace($Path) -or -not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        return $null
    }
    try {
        $raw = [System.IO.File]::ReadAllText($Path, [System.Text.Encoding]::UTF8)
        if ([string]::IsNullOrWhiteSpace($raw)) { return $null }
        return ($raw | ConvertFrom-Json)
    } catch {
        return $null
    }
}

function Normalize-ProxyType {
    param(
        [AllowNull()][string]$RawType,
        [string]$Fallback = "http"
    )
    if ([string]::IsNullOrWhiteSpace($RawType)) { return $Fallback }
    $lower = $RawType.Trim().ToLowerInvariant()
    switch ($lower) {
        "socks"   { return "socks5" }
        "socks5"  { return "socks5" }
        "socks5h" { return "socks5" }
        "http"    { return "http" }
        "https"   { return "http" }
        "direct"  { return "direct" }
        default   { return $Fallback }
    }
}

function Set-NotePropertySafe {
    param(
        [Parameter(Mandatory = $true)]$TargetObject,
        [Parameter(Mandatory = $true)][string]$Name,
        $Value
    )
    $TargetObject | Add-Member -MemberType NoteProperty -Name $Name -Value $Value -Force
}

function Write-DefaultConfigObject {
    param(
        [string]$HostName = "127.0.0.1",
        [int]$Port = 7897,
        [string]$Type = "http",
        [bool]$Enabled = $true
    )
    if ([string]::IsNullOrWhiteSpace($HostName)) { $HostName = "127.0.0.1" }
    if ($Port -lt 1 -or $Port -gt 65535) { $Port = 7897 }
    if ($Type -notin @("http", "socks5", "direct")) { $Type = "http" }

    return [ordered]@{
        version  = 1
        language = "auto"
        theme    = "system"
        proxy    = [ordered]@{
            enabled  = $Enabled
            type     = $Type
            host     = $HostName
            port     = $Port
            username = ""
            password = ""
        }
        bridge   = [ordered]@{
            enabled     = $true
            listen_host = "127.0.0.1"
            listen_port = 0
        }
        launch   = [ordered]@{
            target_mode            = "auto"
            custom_exe_path        = ""
            disable_quic           = $true
            inject_env             = $true
            bypass_list            = @("localhost", "127.0.0.1", "::1", "10.*", "172.16.*", "192.168.*", "*.local")
            temp_sys_proxy_seconds = 20
        }
        guard    = [ordered]@{
            kill_switch         = $false
            auto_fix_codex_toml = $true
            hijack_shortcuts    = $false
        }
    }
}

function Save-ConfigJsonAtomically {
    param(
        [Parameter(Mandatory = $true)][string]$ConfigPath,
        [Parameter(Mandatory = $true)]$ConfigObject
    )
    $parent = Split-Path -Parent $ConfigPath
    if (-not (Test-Path -LiteralPath $parent -PathType Container)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }
    $tmp = "$ConfigPath.tmp." + [System.Guid]::NewGuid().ToString("N")
    $jsonText = ($ConfigObject | ConvertTo-Json -Depth 8)
    $normalized = ($jsonText -replace "`r`n", "`n") -replace "`n", "`r`n"
    [System.IO.File]::WriteAllText($tmp, $normalized + "`r`n", $script:Utf8NoBom)
    if (Test-Path -LiteralPath $ConfigPath -PathType Leaf) {
        Remove-Item -LiteralPath $ConfigPath -Force
    }
    Move-Item -LiteralPath $tmp -Destination $ConfigPath -Force
}

function Backup-ConfigJsonIfPresent {
    param(
        [Parameter(Mandatory = $true)][string]$ConfigPath,
        [Parameter(Mandatory = $true)][string]$BaseDir
    )
    if (-not (Test-Path -LiteralPath $ConfigPath -PathType Leaf)) { return "" }
    $backupDir = Join-Path $BaseDir "config-backups"
    New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
    $stamp = Get-Date -Format "yyyyMMdd-HHmmss"
    $dest = Join-Path $backupDir ("config-{0}.json" -f $stamp)
    Copy-Item -LiteralPath $ConfigPath -Destination $dest -Force
    return $dest
}

# ---------------------------------------------------------------------------
# 1. 系统与运行环境检测
# ---------------------------------------------------------------------------

function Get-WindowsEnvInfo {
    $osVer = [System.Environment]::OSVersion.Version
    $productName = "Windows"
    $displayVer = ""
    $buildStr = [string]$osVer.Build
    try {
        $cv = Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion" -ErrorAction SilentlyContinue
        if ($cv) {
            if ($cv.ProductName) { $productName = [string]$cv.ProductName }
            if ($cv.DisplayVersion) { $displayVer = [string]$cv.DisplayVersion }
            if ($cv.CurrentBuildNumber) { $buildStr = [string]$cv.CurrentBuildNumber }
        }
    } catch { }

    $netRelease = 0
    try {
        $ndp = Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" -ErrorAction SilentlyContinue
        if ($ndp -and $ndp.Release) { $netRelease = [int]$ndp.Release }
    } catch { }

    $buildInt = 0
    [void][int]::TryParse($buildStr, [ref]$buildInt)

    return [pscustomobject]@{
        ProductName     = $productName
        DisplayVersion  = $displayVer
        BuildNumber     = $buildInt
        Is64BitOS       = [System.Environment]::Is64BitOperatingSystem
        Net48Installed  = ($netRelease -ge 528040)
        NetRelease      = $netRelease
        PowerShellVer   = [string]$PSVersionTable.PSVersion
    }
}

# ---------------------------------------------------------------------------
# 2. OpenAI.Codex MSIX 与独立版 ChatGPT 探测（纯 PS 兜底）
# ---------------------------------------------------------------------------

function Get-OpenAiCodexPackageInfo {
    param([string]$CustomExePath = "")

    $info = [pscustomobject]@{
        IsInstalled       = $false
        InstallType       = "none"
        PackageFullName   = ""
        PackageFamilyName = ""
        AppUserModelId    = ""
        InstallLocation   = ""
        ExecutablePath    = ""
        Version           = ""
        IsRunning         = $false
        RunningPids       = @()
    }

    try {
        $procs = @(Get-Process -Name "ChatGPT" -ErrorAction SilentlyContinue)
        if (@($procs).Count -gt 0) {
            $info.IsRunning = $true
            $info.RunningPids = @($procs | ForEach-Object { [int]$_.Id })
        }
    } catch { }

    # 优先读取注册表 AppModel Packages（毫秒级，避免调用高开销 Get-AppxPackage）
    $regBase = "HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"
    if (Test-Path -LiteralPath $regBase) {
        try {
            $pkgKeys = @(Get-ChildItem -LiteralPath $regBase -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -like "OpenAI.Codex_*" })
            foreach ($k in $pkgKeys) {
                $props = Get-ItemProperty -LiteralPath $k.PSPath -ErrorAction SilentlyContinue
                $root = if ($props -and $props.PackageRootFolder) { [string]$props.PackageRootFolder } else { "" }
                if ([string]::IsNullOrWhiteSpace($root) -or -not (Test-Path -LiteralPath $root -PathType Container)) { continue }

                $pkgFull = $k.PSChildName
                $pfn = ""
                if ($props.PackageIDs) { $pfn = "" }
                $parts = @($pkgFull -split '_')
                if (@($parts).Count -ge 5) {
                    $pfn = "{0}_{1}" -f @($parts)[0], @($parts)[@($parts).Count - 1]
                }

                $appId = "App"
                $ver = if (@($parts).Count -ge 2) { @($parts)[1] } else { "" }
                $manifestPath = Join-Path $root "AppxManifest.xml"
                if (Test-Path -LiteralPath $manifestPath -PathType Leaf) {
                    try {
                        [xml]$xml = [System.IO.File]::ReadAllText($manifestPath, [System.Text.Encoding]::UTF8)
                        $ns = New-Object System.Xml.XmlNamespaceManager($xml.NameTable)
                        $ns.AddNamespace("m", "http://schemas.microsoft.com/appx/manifest/foundation/windows10")
                        $idNode = $xml.SelectSingleNode("//m:Identity", $ns)
                        if ($idNode -and $idNode.Attributes["Version"]) {
                            $ver = [string]$idNode.Attributes["Version"].Value
                        }
                        $appNode = $xml.SelectSingleNode("//m:Applications/m:Application", $ns)
                        if ($appNode -and $appNode.Attributes["Id"]) {
                            $appId = [string]$appNode.Attributes["Id"].Value
                        }
                    } catch { }
                }

                $info.IsInstalled = $true
                $info.InstallType = "msix"
                $info.PackageFullName = $pkgFull
                $info.PackageFamilyName = $pfn
                $info.AppUserModelId = if ($pfn) { "$pfn!$appId" } else { "" }
                $info.InstallLocation = $root
                $info.Version = $ver
                $candidateExe = Join-Path $root "app\ChatGPT.exe"
                if (Test-Path -LiteralPath $candidateExe -PathType Leaf) {
                    $info.ExecutablePath = $candidateExe
                }
                return $info
            }
        } catch { }
    }

    # 兜底：Get-AppxPackage
    try {
        $appx = Get-AppxPackage -Name "OpenAI.Codex" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($appx) {
            $info.IsInstalled = $true
            $info.InstallType = "msix"
            $info.PackageFullName = [string]$appx.PackageFullName
            $info.PackageFamilyName = [string]$appx.PackageFamilyName
            $info.AppUserModelId = "$($appx.PackageFamilyName)!App"
            $info.InstallLocation = [string]$appx.InstallLocation
            $info.Version = [string]$appx.Version
            return $info
        }
    } catch { }

    # 检查独立版 ChatGPT.exe
    $standaloneCandidates = New-Object System.Collections.Generic.List[string]
    if (-not [string]::IsNullOrWhiteSpace($CustomExePath)) {
        $standaloneCandidates.Add($CustomExePath)
    }
    if ($env:LOCALAPPDATA) {
        $standaloneCandidates.Add((Join-Path $env:LOCALAPPDATA "Programs\ChatGPT\ChatGPT.exe"))
        $standaloneCandidates.Add((Join-Path $env:LOCALAPPDATA "ChatGPT\ChatGPT.exe"))
    }
    if ($env:ProgramFiles) {
        $standaloneCandidates.Add((Join-Path $env:ProgramFiles "ChatGPT\ChatGPT.exe"))
    }
    foreach ($cand in $standaloneCandidates) {
        if (-not [string]::IsNullOrWhiteSpace($cand) -and (Test-Path -LiteralPath $cand -PathType Leaf)) {
            $info.IsInstalled = $true
            $info.InstallType = "standalone"
            $info.ExecutablePath = $cand
            $info.InstallLocation = Split-Path -Parent $cand
            try {
                $vi = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($cand)
                if ($vi.ProductVersion) { $info.Version = [string]$vi.ProductVersion }
            } catch { }
            return $info
        }
    }

    return $info
}

# ---------------------------------------------------------------------------
# 3. 本地代理端口探测（区分 HTTP vs SOCKS5）与真实 TLS 连通性验证
# ---------------------------------------------------------------------------

function Test-TcpConnectTimeout {
    param(
        [Parameter(Mandatory = $true)][string]$HostName,
        [Parameter(Mandatory = $true)][int]$Port,
        [int]$TimeoutMs = 1500
    )
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $iar = $client.BeginConnect($HostName, $Port, $null, $null)
        if (-not $iar.AsyncWaitHandle.WaitOne($TimeoutMs)) {
            return $false
        }
        $client.EndConnect($iar)
        return $true
    } catch {
        return $false
    } finally {
        $client.Close()
    }
}

function Test-Socks5HandshakeProbe {
    param([string]$HostName, [int]$Port, [int]$TimeoutMs = 1500)
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $iar = $client.BeginConnect($HostName, $Port, $null, $null)
        if (-not $iar.AsyncWaitHandle.WaitOne($TimeoutMs)) { return $false }
        $client.EndConnect($iar)
        $client.SendTimeout = $TimeoutMs
        $client.ReceiveTimeout = $TimeoutMs
        $stream = $client.GetStream()
        # SOCKS5 greeting: VER=5, NMETHODS=2, METHODS=[0x00(NoAuth), 0x02(UserPass)]
        $hello = [byte[]]@(0x05, 0x02, 0x00, 0x02)
        $stream.Write($hello, 0, $hello.Length)
        $stream.Flush()
        $buf = New-Object byte[] 2
        $read = $stream.Read($buf, 0, 2)
        if ($read -eq 2 -and $buf[0] -eq 0x05 -and ($buf[1] -eq 0x00 -or $buf[1] -eq 0x02 -or $buf[1] -eq 0xFF)) {
            return $true
        }
        return $false
    } catch {
        return $false
    } finally {
        $client.Close()
    }
}

function Test-HttpProxyProbe {
    param([string]$HostName, [int]$Port, [int]$TimeoutMs = 1500)
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $iar = $client.BeginConnect($HostName, $Port, $null, $null)
        if (-not $iar.AsyncWaitHandle.WaitOne($TimeoutMs)) { return $false }
        $client.EndConnect($iar)
        $client.SendTimeout = $TimeoutMs
        $client.ReceiveTimeout = $TimeoutMs
        $stream = $client.GetStream()
        $req = "OPTIONS http://example.com/ HTTP/1.1`r`nHost: example.com`r`nConnection: close`r`n`r`n"
        $bytes = [System.Text.Encoding]::ASCII.GetBytes($req)
        $stream.Write($bytes, 0, $bytes.Length)
        $stream.Flush()
        $buf = New-Object byte[] 16
        $read = $stream.Read($buf, 0, $buf.Length)
        if ($read -ge 5) {
            $prefix = [System.Text.Encoding]::ASCII.GetString($buf, 0, $read)
            if ($prefix -match '^HTTP/\d+\.\d+\s+\d{3}') {
                return $true
            }
        }
        return $false
    } catch {
        return $false
    } finally {
        $client.Close()
    }
}

function Test-ProxyPortProtocol {
    param(
        [Parameter(Mandatory = $true)][string]$HostName,
        [Parameter(Mandatory = $true)][int]$Port,
        [int]$TimeoutMs = 1500
    )
    if (-not (Test-TcpConnectTimeout -HostName $HostName -Port $Port -TimeoutMs $TimeoutMs)) {
        return "closed"
    }
    $isSocks5 = Test-Socks5HandshakeProbe -HostName $HostName -Port $Port -TimeoutMs $TimeoutMs
    $isHttp = Test-HttpProxyProbe -HostName $HostName -Port $Port -TimeoutMs $TimeoutMs
    if ($isSocks5 -and $isHttp) { return "mixed" }
    if ($isSocks5) { return "socks5" }
    if ($isHttp) { return "http" }
    return "unknown"
}

function Get-OpenLocalPorts {
    param([int[]]$CandidatePorts)
    $open = New-Object System.Collections.Generic.List[int]
    if (-not $CandidatePorts -or $CandidatePorts.Count -eq 0) { return @() }

    # 优先使用 IPGlobalProperties 毫秒级枚举本机监听端口
    try {
        $listeners = [System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
        $listeningSet = @{}
        foreach ($ep in $listeners) {
            $addr = $ep.Address.ToString()
            if ($addr -eq "0.0.0.0" -or $addr -eq "127.0.0.1" -or $addr -eq "::" -or $addr -eq "::1") {
                $listeningSet[[int]$ep.Port] = $true
            }
        }
        foreach ($p in $CandidatePorts) {
            if ($listeningSet.ContainsKey($p) -and -not $open.Contains($p)) {
                $open.Add($p)
            }
        }
        return @($open)
    } catch { }

    # 兜底：并发非阻塞 TCP 探测（400ms 封顶），避免串行阻塞超时
    $pending = New-Object System.Collections.ArrayList
    foreach ($p in $CandidatePorts) {
        $c = New-Object System.Net.Sockets.TcpClient
        try {
            $iar = $c.BeginConnect("127.0.0.1", $p, $null, $null)
            [void]$pending.Add([pscustomobject]@{ Port = $p; Client = $c; Iar = $iar })
        } catch {
            $c.Close()
        }
    }
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        while ($sw.ElapsedMilliseconds -lt 400) {
            $allDone = $true
            foreach ($item in $pending) {
                if (-not $item.Iar.IsCompleted) { $allDone = $false; break }
            }
            if ($allDone) { break }
            Start-Sleep -Milliseconds 25
        }
        foreach ($item in $pending) {
            try {
                if ($item.Iar.IsCompleted) {
                    $item.Client.EndConnect($item.Iar)
                    if (-not $open.Contains($item.Port)) { $open.Add($item.Port) }
                }
            } catch { }
        }
    } finally {
        foreach ($item in $pending) {
            try { $item.Client.Close() } catch { }
        }
    }
    return @($open)
}

function Find-LocalProxyCandidates {
    param([int[]]$ExtraPorts = @())
    $portsToCheck = New-Object System.Collections.Generic.List[int]
    foreach ($p in $ExtraPorts) {
        if ($p -ge 1 -and $p -le 65535 -and -not $portsToCheck.Contains($p)) { $portsToCheck.Add($p) }
    }
    foreach ($p in $script:CommonProxyPorts) {
        if (-not $portsToCheck.Contains($p)) { $portsToCheck.Add($p) }
    }

    $openPorts = @(Get-OpenLocalPorts -CandidatePorts ($portsToCheck.ToArray()))
    $found = New-Object System.Collections.ArrayList
    foreach ($port in $openPorts) {
        $proto = Test-ProxyPortProtocol -HostName "127.0.0.1" -Port $port -TimeoutMs 800
        if ($proto -ne "closed") {
            [void]$found.Add([pscustomobject]@{
                Host          = "127.0.0.1"
                Port          = $port
                ProtocolGuess = $proto
                ProcessName   = ""
                Pid           = 0
            })
        }
    }
    return @($found)
}

function Read-HttpHeadersFromStream {
    param([System.IO.Stream]$Stream)
    $ms = New-Object System.IO.MemoryStream
    $buf = New-Object byte[] 1
    $tail = 0
    while ($ms.Length -lt 16384) {
        $n = $Stream.Read($buf, 0, 1)
        if ($n -le 0) { break }
        $ms.WriteByte($buf[0])
        if ($buf[0] -eq 10) {
            $arr = $ms.ToArray()
            $len = $arr.Length
            if ($len -ge 4 -and $arr[$len - 4] -eq 13 -and $arr[$len - 3] -eq 10 -and $arr[$len - 2] -eq 13 -and $arr[$len - 1] -eq 10) {
                return [System.Text.Encoding]::ASCII.GetString($arr)
            }
            if ($len -ge 2 -and $arr[$len - 2] -eq 10 -and $arr[$len - 1] -eq 10) {
                return [System.Text.Encoding]::ASCII.GetString($arr)
            }
        }
        $tail++
    }
    return [System.Text.Encoding]::ASCII.GetString($ms.ToArray())
}

function Read-ExactBytes {
    param([System.IO.Stream]$Stream, [int]$Count)
    $buf = New-Object byte[] $Count
    $offset = 0
    while ($offset -lt $Count) {
        $n = $Stream.Read($buf, $offset, $Count - $offset)
        if ($n -le 0) { throw "流提前结束 (期望 $Count 字节，实际 $offset 字节)" }
        $offset += $n
    }
    return , $buf
}

function Test-UpstreamTlsConnectivity {
    param(
        [string]$ProxyHostName = "127.0.0.1",
        [int]$ProxyPortNum = 7897,
        [ValidateSet("http", "socks5", "direct")][string]$ProxyTypeName = "http",
        [string]$Username = "",
        [string]$Password = "",
        [string]$TargetHost = "chatgpt.com",
        [int]$TargetPort = 443,
        [int]$TimeoutMs = 6000
    )

    $result = [pscustomobject]@{
        Success          = $false
        LatencyMs        = 0
        ProtocolDetected = $ProxyTypeName
        TargetHost       = $TargetHost
        TargetPort       = $TargetPort
        TlsVerified      = $false
        ErrorMessage     = ""
    }

    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $connectHost = if ($ProxyTypeName -eq "direct") { $TargetHost } else { $ProxyHostName }
        $connectPort = if ($ProxyTypeName -eq "direct") { $TargetPort } else { $ProxyPortNum }

        $iar = $client.BeginConnect($connectHost, $connectPort, $null, $null)
        if (-not $iar.AsyncWaitHandle.WaitOne($TimeoutMs)) {
            throw "连接 $connectHost`:$connectPort 超时 ($TimeoutMs ms)"
        }
        $client.EndConnect($iar)
        $client.SendTimeout = $TimeoutMs
        $client.ReceiveTimeout = $TimeoutMs
        $netStream = $client.GetStream()

        if ($ProxyTypeName -eq "http") {
            $sb = New-Object System.Text.StringBuilder
            [void]$sb.AppendFormat("CONNECT {0}:{1} HTTP/1.1`r`nHost: {0}:{1}`r`n", $TargetHost, $TargetPort)
            if (-not [string]::IsNullOrEmpty($Username) -or -not [string]::IsNullOrEmpty($Password)) {
                $credBytes = [System.Text.Encoding]::UTF8.GetBytes("${Username}:${Password}")
                $b64 = [System.Convert]::ToBase64String($credBytes)
                [void]$sb.AppendFormat("Proxy-Authorization: Basic {0}`r`n", $b64)
            }
            [void]$sb.Append("Proxy-Connection: Keep-Alive`r`n`r`n")
            $reqBytes = [System.Text.Encoding]::ASCII.GetBytes($sb.ToString())
            $netStream.Write($reqBytes, 0, $reqBytes.Length)
            $netStream.Flush()

            $respText = Read-HttpHeadersFromStream -Stream $netStream
            if ($respText -notmatch '^HTTP/\d+\.\d+\s+200\b') {
                $firstLine = ($respText -split "`r?`n")[0]
                throw "HTTP CONNECT 隧道失败: $firstLine"
            }
        } elseif ($ProxyTypeName -eq "socks5") {
            $hasAuth = (-not [string]::IsNullOrEmpty($Username)) -or (-not [string]::IsNullOrEmpty($Password))
            if ($hasAuth) {
                $hello = [byte[]]@(0x05, 0x02, 0x00, 0x02)
            } else {
                $hello = [byte[]]@(0x05, 0x01, 0x00)
            }
            $netStream.Write($hello, 0, $hello.Length)
            $netStream.Flush()

            $sel = Read-ExactBytes -Stream $netStream -Count 2
            if ($sel[0] -ne 0x05) { throw "SOCKS5 握手响应版本号异常: $($sel[0])" }
            if ($sel[1] -eq 0xFF) { throw "SOCKS5 代理拒绝可用认证方式" }
            if ($sel[1] -eq 0x02) {
                $uBytes = [System.Text.Encoding]::UTF8.GetBytes($Username)
                $pBytes = [System.Text.Encoding]::UTF8.GetBytes($Password)
                if ($uBytes.Length -gt 255 -or $pBytes.Length -gt 255) { throw "SOCKS5 用户名或密码过长" }
                $authReq = New-Object byte[] (3 + $uBytes.Length + $pBytes.Length)
                $authReq[0] = 0x01
                $authReq[1] = [byte]$uBytes.Length
                if ($uBytes.Length -gt 0) { [Array]::Copy($uBytes, 0, $authReq, 2, $uBytes.Length) }
                $authReq[2 + $uBytes.Length] = [byte]$pBytes.Length
                if ($pBytes.Length -gt 0) { [Array]::Copy($pBytes, 0, $authReq, 3 + $uBytes.Length, $pBytes.Length) }
                $netStream.Write($authReq, 0, $authReq.Length)
                $netStream.Flush()
                $authResp = Read-ExactBytes -Stream $netStream -Count 2
                if ($authResp[1] -ne 0x00) { throw "SOCKS5 用户名或密码认证失败 (status=$($authResp[1]))" }
            } elseif ($sel[1] -ne 0x00) {
                throw "SOCKS5 不支持的认证方法: $($sel[1])"
            }

            $hostBytes = [System.Text.Encoding]::ASCII.GetBytes($TargetHost)
            $req = New-Object byte[] (7 + $hostBytes.Length)
            $req[0] = 0x05; $req[1] = 0x01; $req[2] = 0x00; $req[3] = 0x03
            $req[4] = [byte]$hostBytes.Length
            [Array]::Copy($hostBytes, 0, $req, 5, $hostBytes.Length)
            $req[5 + $hostBytes.Length] = [byte](($TargetPort -shr 8) -band 0xFF)
            $req[6 + $hostBytes.Length] = [byte]($TargetPort -band 0xFF)
            $netStream.Write($req, 0, $req.Length)
            $netStream.Flush()

            $repHead = Read-ExactBytes -Stream $netStream -Count 4
            if ($repHead[1] -ne 0x00) { throw "SOCKS5 CONNECT 失败 (REP=$($repHead[1]))" }
            switch ($repHead[3]) {
                0x01 { [void](Read-ExactBytes -Stream $netStream -Count 6) }
                0x04 { [void](Read-ExactBytes -Stream $netStream -Count 18) }
                0x03 {
                    $lenByte = Read-ExactBytes -Stream $netStream -Count 1
                    [void](Read-ExactBytes -Stream $netStream -Count ([int]$lenByte[0] + 2))
                }
                default { throw "SOCKS5 响应 ATYP 未知: $($repHead[3])" }
            }
        }

        $ssl = New-Object System.Net.Security.SslStream($netStream, $false)
        try {
            $ssl.AuthenticateAsClient($TargetHost, $null, [System.Security.Authentication.SslProtocols]::Tls12, $false)
            $result.TlsVerified = $true
            $result.Success = $true
        } finally {
            $ssl.Dispose()
        }
    } catch {
        $result.ErrorMessage = $_.Exception.Message
    } finally {
        $sw.Stop()
        $result.LatencyMs = [int]$sw.ElapsedMilliseconds
        $client.Close()
    }
    return $result
}

# ---------------------------------------------------------------------------
# 4. ~/.codex/config.toml 检测与修复（UTF-8 无 BOM，顶层表）
# ---------------------------------------------------------------------------

function Get-CodexConfigTomlPath {
    if (-not [string]::IsNullOrWhiteSpace($env:CODEX_HOME)) {
        return (Join-Path $env:CODEX_HOME "config.toml")
    }
    return (Join-Path $env:USERPROFILE ".codex\config.toml")
}

function Inspect-CodexConfigToml {
    param([string]$CustomPath = "")
    $path = if (-not [string]::IsNullOrWhiteSpace($CustomPath)) { $CustomPath } else { Get-CodexConfigTomlPath }
    $res = [pscustomobject]@{
        ConfigPath   = $path
        Exists       = $false
        WasCompliant = $false
        HasBom       = $false
        CurrentValue = ""
        Message      = ""
    }
    try {
        if (-not (Test-Path -LiteralPath $path -PathType Leaf -ErrorAction Stop)) {
            $res.Message = "未找到 .codex\config.toml"
            return $res
        }
        $res.Exists = $true
        $rawBytes = [System.IO.File]::ReadAllBytes($path)
    } catch {
        $res.Message = "无法读取 ${path}: $($_.Exception.Message)"
        return $res
    }
    if ($rawBytes.Length -ge 3 -and $rawBytes[0] -eq 0xEF -and $rawBytes[1] -eq 0xBB -and $rawBytes[2] -eq 0xBF) {
        $res.HasBom = $true
        $text = [System.Text.Encoding]::UTF8.GetString($rawBytes, 3, $rawBytes.Length - 3)
    } else {
        $text = [System.Text.Encoding]::UTF8.GetString($rawBytes)
    }
    $lines = $text -split "`r?`n"
    foreach ($line in $lines) {
        $trimmed = $line.Trim()
        if ($trimmed -match '^\[') { break }
        if ($trimmed -match '^\s*respect_system_proxy\s*=\s*(.+?)\s*(?:#.*)?$') {
            $val = $Matches[1].Trim().ToLowerInvariant()
            $res.CurrentValue = $val
            if ($val -eq "true" -and -not $res.HasBom) {
                $res.WasCompliant = $true
                $res.Message = "顶层表已配置 respect_system_proxy = true（UTF-8 无 BOM）"
            } elseif ($val -eq "true" -and $res.HasBom) {
                $res.Message = "包含 respect_system_proxy = true，但文件带有 UTF-8 BOM（可能导致 Codex TOML 解析失败）"
            } else {
                $res.Message = "顶层 respect_system_proxy 当前值为 '$val'，需设为 true"
            }
            return $res
        }
    }
    $res.Message = "顶层表缺少 respect_system_proxy = true"
    return $res
}

function Repair-CodexConfigToml {
    param([string]$CustomPath = "")
    $path = if (-not [string]::IsNullOrWhiteSpace($CustomPath)) { $CustomPath } else { Get-CodexConfigTomlPath }
    $dir = Split-Path -Parent $path
    if (-not (Test-Path -LiteralPath $dir -PathType Container)) {
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
    }
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        [System.IO.File]::WriteAllText($path, "respect_system_proxy = true`r`n", $script:Utf8NoBom)
        return "created"
    }
    $rawBytes = [System.IO.File]::ReadAllBytes($path)
    $startIdx = 0
    if ($rawBytes.Length -ge 3 -and $rawBytes[0] -eq 0xEF -and $rawBytes[1] -eq 0xBB -and $rawBytes[2] -eq 0xBF) {
        $startIdx = 3
    }
    $text = [System.Text.Encoding]::UTF8.GetString($rawBytes, $startIdx, $rawBytes.Length - $startIdx)
    $list = New-Object System.Collections.Generic.List[string]
    foreach ($l in ($text -split "`r?`n")) { $list.Add($l) }

    $firstSectionIdx = -1
    $foundIdx = -1
    for ($i = 0; $i -lt $list.Count; $i++) {
        $trim = $list[$i].Trim()
        if ($trim -match '^\[') {
            $firstSectionIdx = $i
            break
        }
        if ($trim -match '^\s*respect_system_proxy\s*=') {
            $foundIdx = $i
            break
        }
    }

    if ($foundIdx -ge 0) {
        $list[$foundIdx] = "respect_system_proxy = true"
        $action = "updated"
    } elseif ($firstSectionIdx -ge 0) {
        $list.Insert($firstSectionIdx, "respect_system_proxy = true")
        $action = "inserted"
    } else {
        $list.Insert(0, "respect_system_proxy = true")
        $action = "inserted"
    }
    $outText = (($list.ToArray()) -join "`r`n").TrimEnd() + "`r`n"
    [System.IO.File]::WriteAllText($path, $outText, $script:Utf8NoBom)
    return $action
}

# ---------------------------------------------------------------------------
# 5. 系统代理备份恢复、环境变量清理与快捷方式管理（纯 PS 兜底）
# ---------------------------------------------------------------------------

function Invoke-WinINetAndEnvBroadcast {
    try {
        $sig = @'
using System;
using System.Runtime.InteropServices;
using System.Threading;
public static class CgpNativeRefresh {
    [DllImport("wininet.dll", SetLastError = true)]
    public static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

    public static void BroadcastEnvAsync() {
        ThreadPool.QueueUserWorkItem(delegate(object state) {
            try {
                UIntPtr res = UIntPtr.Zero;
                SendMessageTimeout((IntPtr)0xffff, 0x001A, UIntPtr.Zero, "Environment", 2, 500, out res);
            } catch { }
        });
    }
}
'@
        if (-not ([System.Management.Automation.PSTypeName]"CgpNativeRefresh").Type) {
            Add-Type -TypeDefinition $sig -Language CSharp -ErrorAction SilentlyContinue
        }
        [void][CgpNativeRefresh]::InternetSetOption([IntPtr]::Zero, 39, [IntPtr]::Zero, 0)
        [void][CgpNativeRefresh]::InternetSetOption([IntPtr]::Zero, 37, [IntPtr]::Zero, 0)
        [CgpNativeRefresh]::BroadcastEnvAsync()
    } catch { }
}

function Restore-TempSystemProxyBackup {
    param([string]$BackupPath)
    if ([string]::IsNullOrWhiteSpace($BackupPath) -or -not (Test-Path -LiteralPath $BackupPath -PathType Leaf)) {
        return $false
    }
    $rec = Read-JsonFileSafe -Path $BackupPath
    $regPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings"
    if ($rec) {
        try {
            if ($rec.OriginalEnableExisted) {
                Set-ItemProperty -LiteralPath $regPath -Name "ProxyEnable" -Value ([int]$rec.OriginalEnable) -Type DWord
            } else {
                Set-ItemProperty -LiteralPath $regPath -Name "ProxyEnable" -Value 0 -Type DWord
            }
            if ($rec.OriginalServerExisted) {
                Set-ItemProperty -LiteralPath $regPath -Name "ProxyServer" -Value ([string]$rec.OriginalServer)
            } else {
                Remove-ItemProperty -LiteralPath $regPath -Name "ProxyServer" -ErrorAction SilentlyContinue
            }
            if ($rec.OriginalOverrideExisted) {
                Set-ItemProperty -LiteralPath $regPath -Name "ProxyOverride" -Value ([string]$rec.OriginalOverride)
            } else {
                Remove-ItemProperty -LiteralPath $regPath -Name "ProxyOverride" -ErrorAction SilentlyContinue
            }
        } catch {
            throw "恢复注册表系统代理失败: $($_.Exception.Message)"
        }
    } else {
        Set-ItemProperty -LiteralPath $regPath -Name "ProxyEnable" -Value 0 -Type DWord -ErrorAction SilentlyContinue
    }
    Remove-Item -LiteralPath $BackupPath -Force -ErrorAction SilentlyContinue
    Invoke-WinINetAndEnvBroadcast
    return $true
}

function Clear-ManagedUserProxyEnv {
    $cleared = 0
    $envKey = $null
    try {
        $envKey = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey("Environment", $true)
    } catch { $envKey = $null }
    try {
        foreach ($name in $script:ProxyEnvVarNames) {
            $cur = [System.Environment]::GetEnvironmentVariable($name, "User")
            if ($null -ne $cur) {
                if ($envKey) {
                    $envKey.DeleteValue($name, $false)
                } else {
                    [System.Environment]::SetEnvironmentVariable($name, $null, "User")
                }
                $cleared++
            }
        }
    } finally {
        if ($envKey) { $envKey.Dispose() }
    }
    if ($cleared -gt 0) { Invoke-WinINetAndEnvBroadcast }
    return $cleared
}

function New-ChatGptProxyShortcut {
    param(
        [Parameter(Mandatory = $true)][string]$LauncherExePath
    )
    $desktop = [System.Environment]::GetFolderPath("Desktop")
    $lnkPath = Join-Path $desktop "ChatGPT (代理).lnk"
    $wsh = $null
    $sc = $null
    try {
        $wsh = New-Object -ComObject WScript.Shell
        $sc = $wsh.CreateShortcut($lnkPath)
        $sc.TargetPath = $LauncherExePath
        $sc.Arguments = "--launch"
        $sc.WorkingDirectory = Split-Path -Parent $LauncherExePath
        $sc.Description = "通过 ChatGPT-proxy 透明代理启动 ChatGPT Desktop"
        $sc.Save()
    } finally {
        if ($null -ne $sc) { [void][System.Runtime.InteropServices.Marshal]::ReleaseComObject($sc) }
        if ($null -ne $wsh) { [void][System.Runtime.InteropServices.Marshal]::ReleaseComObject($wsh) }
    }
    return $lnkPath
}

function Restore-ShortcutBackupsFallback {
    param([Parameter(Mandatory = $true)][string]$BaseDir)
    $restored = 0
    $backupDir = Join-Path $BaseDir "shortcut-backups"
    $manifestPath = Join-Path $backupDir "manifest.json"
    if (Test-Path -LiteralPath $manifestPath -PathType Leaf) {
        $manifest = Read-JsonFileSafe -Path $manifestPath
        if ($manifest -and $manifest.Entries) {
            foreach ($entry in @($manifest.Entries)) {
                $orig = [string]$entry.OriginalPath
                $bakName = [string]$entry.BackupFileName
                $created = [string]$entry.CreatedShortcutPath
                if ($bakName -and $orig) {
                    $bakFull = Join-Path $backupDir $bakName
                    if (Test-Path -LiteralPath $bakFull -PathType Leaf) {
                        $origDir = Split-Path -Parent $orig
                        if (-not (Test-Path -LiteralPath $origDir)) { New-Item -ItemType Directory -Path $origDir -Force | Out-Null }
                        Copy-Item -LiteralPath $bakFull -Destination $orig -Force
                        $restored++
                    }
                }
                if ($created -and ($created -ne $orig) -and (Test-Path -LiteralPath $created -PathType Leaf)) {
                    Remove-Item -LiteralPath $created -Force -ErrorAction SilentlyContinue
                }
            }
        }
        Remove-Item -LiteralPath $backupDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    foreach ($folder in @([System.Environment]::GetFolderPath("Desktop"), [System.Environment]::GetFolderPath("Programs"))) {
        if ($folder -and (Test-Path -LiteralPath $folder)) {
            $proxyLnk = Join-Path $folder "ChatGPT (代理).lnk"
            if (Test-Path -LiteralPath $proxyLnk -PathType Leaf) {
                Remove-Item -LiteralPath $proxyLnk -Force -ErrorAction SilentlyContinue
                $restored++
            }
        }
    }
    return $restored
}

# ---------------------------------------------------------------------------
# 6. CLI 委托辅助（存在同目录 ChatGPTProxyCli.exe 时优先联动）
# ---------------------------------------------------------------------------

function Invoke-CliJson {
    param(
        [Parameter(Mandatory = $true)][string]$CliPath,
        [Parameter(Mandatory = $true)][string[]]$CliArgs,
        [Parameter(Mandatory = $true)][string]$HomeDir
    )
    $prevHome = $env:CHATGPT_PROXY_HOME
    try {
        $env:CHATGPT_PROXY_HOME = $HomeDir
        $rawOut = & $CliPath @CliArgs 2>$null
        $rc = $LASTEXITCODE
        $joined = ($rawOut -join "`n").Trim()
        $parsed = $null
        if ($joined) {
            try { $parsed = $joined | ConvertFrom-Json } catch { $parsed = $null }
        }
        return [pscustomobject]@{
            ExitCode = $rc
            Data     = $parsed
            Raw      = $joined
        }
    } finally {
        if ($null -eq $prevHome) {
            Remove-Item Env:\CHATGPT_PROXY_HOME -ErrorAction SilentlyContinue
        } else {
            $env:CHATGPT_PROXY_HOME = $prevHome
        }
    }
}

# ---------------------------------------------------------------------------
# 7. 主流程：Inspect / Setup / Repair / Restore
# ---------------------------------------------------------------------------

function Invoke-DoctorMain {
    $script:Checks.Clear()
    $resolvedDir = Resolve-TargetInstallDir -ExplicitDir $InstallDir
    $isLiteMode = [bool]$Lite
    if (-not $isLiteMode) {
        $hasLiteExe = Test-Path -LiteralPath (Join-Path $resolvedDir "ChatGPTProxyLite.exe") -PathType Leaf
        $hasFullExe = Test-Path -LiteralPath (Join-Path $resolvedDir "ChatGPTProxy.exe") -PathType Leaf
        if ($hasLiteExe -and -not $hasFullExe) { $isLiteMode = $true }
    }

    $cliExe = Join-Path $resolvedDir "ChatGPTProxyCli.exe"
    $hasCli = (-not $isLiteMode) -and (Test-Path -LiteralPath $cliExe -PathType Leaf)
    $configPath = Join-Path $resolvedDir "config.json"
    $backupSysProxyPath = Join-Path $resolvedDir "sysproxy-backup.json"
    $fallbackSysProxyPath = if ($env:LOCALAPPDATA) { Join-Path $env:LOCALAPPDATA "ChatGPT-proxy\sysproxy-backup.json" } else { "" }

    Write-DocLine ("ChatGPT-proxy 体检与运维工具 | 动作: {0} | 模式: {1} | 目录: {2}" -f $Action, $(if ($isLiteMode) { "Lite" } else { "Full" }), $resolvedDir) "Cyan"

    # 若是修改性动作，先执行动作再做最终复查
    $actionNotes = New-Object System.Collections.ArrayList

    if ($Action -eq "Restore") {
        Write-DocSection "执行还原 (Restore)"
        $restoredSys = $false
        foreach ($bp in @($backupSysProxyPath, $fallbackSysProxyPath) | Select-Object -Unique) {
            if ($bp -and (Test-Path -LiteralPath $bp -PathType Leaf)) {
                if (Restore-TempSystemProxyBackup -BackupPath $bp) {
                    $restoredSys = $true
                    [void]$actionNotes.Add("已恢复系统代理备份: $bp")
                }
            }
        }
        if ($hasCli) {
            $cliRes = Invoke-CliJson -CliPath $cliExe -CliArgs @("--restore", "--json") -HomeDir $resolvedDir
            if ($cliRes.ExitCode -eq 0) {
                [void]$actionNotes.Add("CLI --restore 执行成功")
            }
        }
        $scRestored = Restore-ShortcutBackupsFallback -BaseDir $resolvedDir
        if ($scRestored -gt 0) { [void]$actionNotes.Add("已恢复/清理快捷方式数量: $scRestored") }
        $envCleared = Clear-ManagedUserProxyEnv
        if ($envCleared -gt 0) { [void]$actionNotes.Add("已清理用户代理环境变量数量: $envCleared") }
        if ($actionNotes.Count -eq 0) { [void]$actionNotes.Add("未发现需要还原的代理或快捷方式改动") }
        foreach ($n in $actionNotes) { Write-DocLine "  [OK] $n" "Green" }
    }
    elseif ($Action -eq "Setup" -or $Action -eq "Repair") {
        Write-DocSection ("执行{0} ({1})" -f $(if ($Action -eq "Setup") { "初始化部署" } else { "故障修复" }), $Action)

        # 1. 恢复任何异常遗留的系统代理备份
        foreach ($bp in @($backupSysProxyPath, $fallbackSysProxyPath) | Select-Object -Unique) {
            if ($bp -and (Test-Path -LiteralPath $bp -PathType Leaf)) {
                if (Restore-TempSystemProxyBackup -BackupPath $bp) {
                    [void]$actionNotes.Add("已清理并恢复残留系统代理备份: $bp")
                }
            }
        }

        # 2. 处理 config.json
        $existingCfg = Read-JsonFileSafe -Path $configPath
        $needNewCfg = ($null -eq $existingCfg)
        $explicitProxyGiven = (-not [string]::IsNullOrWhiteSpace($ProxyHost)) -or ($ProxyPort -gt 0) -or (-not [string]::IsNullOrWhiteSpace($ProxyType))

        $chosenHost = if (-not [string]::IsNullOrWhiteSpace($ProxyHost)) { $ProxyHost } else { "127.0.0.1" }
        $chosenPort = $ProxyPort
        $chosenType = $ProxyType

        if ($needNewCfg -or $explicitProxyGiven -or $Action -eq "Repair") {
            $currentReachable = $false
            $hasProxyObj = ($existingCfg -and $existingCfg.PSObject.Properties["proxy"] -and ($existingCfg.proxy -is [PSCustomObject]))
            if ($hasProxyObj) {
                $px = $existingCfg.proxy
                $curEnabled = if ($px.PSObject.Properties["enabled"] -and ($null -ne $px.enabled)) { [bool]$px.enabled } else { $true }
                $curHost = if ($px.PSObject.Properties["host"] -and $px.host) { [string]$px.host } else { "" }
                $curPort = 0
                if ($px.PSObject.Properties["port"] -and ($null -ne $px.port)) {
                    [void][int]::TryParse([string]$px.port, [ref]$curPort)
                }
                $rawCurType = if ($px.PSObject.Properties["type"] -and $px.type) { [string]$px.type } else { "" }
                $curType = Normalize-ProxyType -RawType $rawCurType -Fallback ""
                if ($curEnabled) {
                    if ($curType -eq "direct") {
                        $currentReachable = $true
                    } elseif ($curHost -and $curPort -ge 1 -and $curPort -le 65535 -and $curType) {
                        $curUser = if ($px.PSObject.Properties["username"] -and $px.username) { [string]$px.username } else { "" }
                        $curPass = if ($px.PSObject.Properties["password"] -and $px.password) { [string]$px.password } else { "" }
                        $t = Test-UpstreamTlsConnectivity -ProxyHostName $curHost -ProxyPortNum $curPort -ProxyTypeName $curType `
                            -Username $curUser -Password $curPass -TargetHost "chatgpt.com" -TargetPort 443 -TimeoutMs 4000
                        $currentReachable = $t.Success
                    }
                }
            }

            if ($needNewCfg -or $explicitProxyGiven -or (-not $currentReachable -and $Action -eq "Repair")) {
                $selectedCandidate = $null
                if ($chosenPort -gt 0) {
                    $proto = Test-ProxyPortProtocol -HostName $chosenHost -Port $chosenPort -TimeoutMs 1500
                    if ([string]::IsNullOrWhiteSpace($chosenType)) {
                        $chosenType = if ($proto -eq "socks5") { "socks5" } else { "http" }
                    } else {
                        $chosenType = Normalize-ProxyType -RawType $chosenType -Fallback "http"
                    }
                    $selectedCandidate = [pscustomobject]@{ Host = $chosenHost; Port = $chosenPort; Type = $chosenType }
                } else {
                    $scanned = @(Find-LocalProxyCandidates)
                    foreach ($cand in $scanned) {
                        $tryTypes = if ($cand.ProtocolGuess -eq "socks5") { @("socks5") } elseif ($cand.ProtocolGuess -eq "http") { @("http") } else { @("http", "socks5") }
                        foreach ($tt in $tryTypes) {
                            $probeConn = Test-UpstreamTlsConnectivity -ProxyHostName $cand.Host -ProxyPortNum $cand.Port -ProxyTypeName $tt -TargetHost "chatgpt.com" -TargetPort 443 -TimeoutMs 4000
                            if ($probeConn.Success) {
                                $selectedCandidate = [pscustomobject]@{ Host = $cand.Host; Port = $cand.Port; Type = $tt }
                                break
                            }
                        }
                        if ($selectedCandidate) { break }
                    }
                    if (-not $selectedCandidate -and @($scanned).Count -gt 0) {
                        $first = @($scanned)[0]
                        $ft = if ($first.ProtocolGuess -eq "socks5") { "socks5" } else { "http" }
                        $selectedCandidate = [pscustomobject]@{ Host = $first.Host; Port = $first.Port; Type = $ft }
                    }
                }

                if ($needNewCfg -or -not ($existingCfg -is [PSCustomObject])) {
                    if ($selectedCandidate) {
                        $cfgObj = Write-DefaultConfigObject -HostName $selectedCandidate.Host -Port $selectedCandidate.Port -Type $selectedCandidate.Type -Enabled $true
                        [void]$actionNotes.Add("已生成 config.json（自动匹配代理 $($selectedCandidate.Type)://$($selectedCandidate.Host):$($selectedCandidate.Port)）")
                    } else {
                        $cfgObj = Write-DefaultConfigObject -HostName $chosenHost -Port 7897 -Type "http" -Enabled $true
                        [void]$actionNotes.Add("未探测到活跃代理，已生成默认 config.json (127.0.0.1:7897)，请稍后修改")
                    }
                    Save-ConfigJsonAtomically -ConfigPath $configPath -ConfigObject $cfgObj
                } elseif ($selectedCandidate) {
                    $bak = Backup-ConfigJsonIfPresent -ConfigPath $configPath -BaseDir $resolvedDir
                    if (-not $hasProxyObj) {
                        $newProxyObj = New-Object PSCustomObject
                        Set-NotePropertySafe -TargetObject $existingCfg -Name "proxy" -Value $newProxyObj
                    }
                    Set-NotePropertySafe -TargetObject $existingCfg.proxy -Name "enabled" -Value $true
                    Set-NotePropertySafe -TargetObject $existingCfg.proxy -Name "type" -Value (Normalize-ProxyType -RawType $selectedCandidate.Type -Fallback "http")
                    Set-NotePropertySafe -TargetObject $existingCfg.proxy -Name "host" -Value $selectedCandidate.Host
                    Set-NotePropertySafe -TargetObject $existingCfg.proxy -Name "port" -Value ([int]$selectedCandidate.Port)
                    if (-not $existingCfg.proxy.PSObject.Properties["username"]) {
                        Set-NotePropertySafe -TargetObject $existingCfg.proxy -Name "username" -Value ""
                    }
                    if (-not $existingCfg.proxy.PSObject.Properties["password"]) {
                        Set-NotePropertySafe -TargetObject $existingCfg.proxy -Name "password" -Value ""
                    }
                    Save-ConfigJsonAtomically -ConfigPath $configPath -ConfigObject $existingCfg
                    [void]$actionNotes.Add("已更新代理配置为 $($selectedCandidate.Type)://$($selectedCandidate.Host):$($selectedCandidate.Port)（旧配置已备份至 $bak）")
                }
            }
        }

        # 3. Full 模式独有操作（Lite 严禁修改环境变量、快捷方式与 ~/.codex/config.toml）
        if (-not $isLiteMode) {
            $codexCheck = Inspect-CodexConfigToml
            if (-not $codexCheck.WasCompliant) {
                $fixAct = Repair-CodexConfigToml
                [void]$actionNotes.Add("已修复 Codex 配置 ($($codexCheck.ConfigPath)): $fixAct respect_system_proxy = true (UTF-8 无 BOM)")
            }

            if ($Action -eq "Repair") {
                # 清理指向不可达本地回环端口的悬空代理环境变量（仅当 ChatGPT 与 ChatGPTProxy 均未运行时）
                $guiProc = Get-Process -Name "ChatGPTProxy" -ErrorAction SilentlyContinue
                $chatProc = Get-Process -Name "ChatGPT" -ErrorAction SilentlyContinue
                if (-not $guiProc -and -not $chatProc) {
                    $httpEnv = [System.Environment]::GetEnvironmentVariable("HTTP_PROXY", "User")
                    if ($httpEnv -match '^https?://127\.0\.0\.1:(\d+)') {
                        $envPort = [int]$Matches[1]
                        if (-not (Test-TcpConnectTimeout -HostName "127.0.0.1" -Port $envPort -TimeoutMs 500)) {
                            $cnt = Clear-ManagedUserProxyEnv
                            if ($cnt -gt 0) { [void]$actionNotes.Add("已清理指向离线端口 $envPort 的悬空代理环境变量") }
                        }
                    }
                }
            }

            $guiExe = Join-Path $resolvedDir "ChatGPTProxy.exe"
            if (Test-Path -LiteralPath $guiExe -PathType Leaf) {
                try {
                    $lnk = New-ChatGptProxyShortcut -LauncherExePath $guiExe
                    [void]$actionNotes.Add("已确保桌面快捷方式就绪: $lnk")
                } catch {
                    [void]$actionNotes.Add("创建桌面快捷方式跳过: $($_.Exception.Message)")
                }
            }
        } else {
            [void]$actionNotes.Add("Lite 模式：严格保持用户环境变量、快捷方式与 ~/.codex/config.toml 不变")
        }

        foreach ($n in $actionNotes) { Write-DocLine "  [OK] $n" "Green" }
    }

    # -----------------------------------------------------------------------
    # 最终完整只读体检（所有 Action 均输出最新状态）
    # -----------------------------------------------------------------------
    Write-DocSection "环境与组件诊断"

    $envInfo = Get-WindowsEnvInfo
    if ($envInfo.Net48Installed) {
        Add-DocCheck -Id "os_environment" -Name "系统与 .NET 环境" -Status "ok" `
            -Detail ("{0} {1} (Build {2}) | .NET 4.8+ (Release {3}) | PS {4}" -f $envInfo.ProductName, $envInfo.DisplayVersion, $envInfo.BuildNumber, $envInfo.NetRelease, $envInfo.PowerShellVer)
    } else {
        Add-DocCheck -Id "os_environment" -Name "系统与 .NET 环境" -Status "fail" `
            -Detail ("当前 .NET Release=$($envInfo.NetRelease)，低于 .NET Framework 4.8 (528040)" ) `
            -Suggestion "请安装 .NET Framework 4.8 运行时后再运行本工具。"
    }

    $cfg = Read-JsonFileSafe -Path $configPath
    $customExe = if ($cfg -and $cfg.launch -and $cfg.launch.custom_exe_path) { [string]$cfg.launch.custom_exe_path } else { "" }

    $cliDoctorData = $null
    if ($hasCli) {
        $cliRes = Invoke-CliJson -CliPath $cliExe -CliArgs @("--doctor", "--json") -HomeDir $resolvedDir
        $cliDoctorData = $cliRes.Data
    }

    $chatGptInfo = if ($cliDoctorData -and $cliDoctorData.ChatGpt) { $cliDoctorData.ChatGpt } else { Get-OpenAiCodexPackageInfo -CustomExePath $customExe }
    if ($chatGptInfo.IsInstalled) {
        $runLabel = if ($chatGptInfo.IsRunning) { "运行中 (PID: $(($chatGptInfo.RunningPids -join ',')))" } else { "未运行" }
        $locLabel = if ($chatGptInfo.AppUserModelId) { $chatGptInfo.AppUserModelId } else { $chatGptInfo.ExecutablePath }
        Add-DocCheck -Id "chatgpt_install" -Name "ChatGPT Desktop 安装" -Status "ok" `
            -Detail ("类型=$($chatGptInfo.InstallType) | 版本=$($chatGptInfo.Version) | 入口=$locLabel | 状态=$runLabel")
    } else {
        Add-DocCheck -Id "chatgpt_install" -Name "ChatGPT Desktop 安装" -Status "fail" `
            -Detail "未检测到 Microsoft Store MSIX (OpenAI.Codex) 或独立版 ChatGPT.exe" `
            -Suggestion "请先安装 ChatGPT Desktop，或在 config.json 的 launch.custom_exe_path 中指定程序路径。"
    }

    # 安装目录产物完整度
    $expectedBin = if ($isLiteMode) { @("ChatGPTProxyLite.exe", "START-HERE.html") } else { @("ChatGPTProxy.exe", "ChatGPTProxyCli.exe", "START-HERE.html") }
    $missingBin = @($expectedBin | Where-Object { -not (Test-Path -LiteralPath (Join-Path $resolvedDir $_) -PathType Leaf) })
    if (@($missingBin).Count -eq 0) {
        Add-DocCheck -Id "install_files" -Name "程序文件完整度" -Status "ok" -Detail ("目录 $resolvedDir 必需文件齐全 ($($expectedBin -join ', '))")
    } else {
        Add-DocCheck -Id "install_files" -Name "程序文件完整度" -Status "warn" `
            -Detail ("目录 $resolvedDir 缺少: $($missingBin -join ', ')") `
            -Suggestion "请重新解压发布包或运行在线安装脚本以补全文件。"
    }

    # 配置与本地代理端口/协议核验
    $cfgProxy = if ($cfg -and $cfg.PSObject.Properties["proxy"] -and ($cfg.proxy -is [PSCustomObject])) { $cfg.proxy } else { $null }
    $cfgGuard = if ($cfg -and $cfg.PSObject.Properties["guard"] -and ($cfg.guard -is [PSCustomObject])) { $cfg.guard } else { $null }

    $configuredHost = if ($cfgProxy -and $cfgProxy.PSObject.Properties["host"] -and $cfgProxy.host) { [string]$cfgProxy.host } else { "127.0.0.1" }
    $configuredPort = 7897
    if ($cfgProxy -and $cfgProxy.PSObject.Properties["port"] -and ($null -ne $cfgProxy.port)) {
        $parsedPort = 0
        if ([int]::TryParse([string]$cfgProxy.port, [ref]$parsedPort) -and $parsedPort -ge 1 -and $parsedPort -le 65535) {
            $configuredPort = $parsedPort
        }
    }
    $rawConfiguredType = if ($cfgProxy -and $cfgProxy.PSObject.Properties["type"] -and $cfgProxy.type) { [string]$cfgProxy.type } else { "http" }
    $configuredType = Normalize-ProxyType -RawType $rawConfiguredType -Fallback ""
    $unknownProxyType = $false
    if ([string]::IsNullOrWhiteSpace($configuredType)) {
        $unknownProxyType = $true
        $configuredType = "http"
    }
    $proxyEnabled = if ($cfgProxy -and $cfgProxy.PSObject.Properties["enabled"] -and ($null -ne $cfgProxy.enabled)) { [bool]$cfgProxy.enabled } else { $true }
    $killSwitch = if ($cfgGuard -and $cfgGuard.PSObject.Properties["kill_switch"] -and ($null -ne $cfgGuard.kill_switch)) { [bool]$cfgGuard.kill_switch } else { $false }

    if ($cfg) {
        if ($unknownProxyType) {
            Add-DocCheck -Id "config_file" -Name "配置文件 (config.json)" -Status "warn" `
                -Detail ("已加载 $configPath | proxy.type 值 '$rawConfiguredType' 无效，已按 'http' 兜底探测") `
                -Suggestion "请将 config.json 中的 proxy.type 改为 'http'、'socks5' 或 'direct'。"
        } else {
            Add-DocCheck -Id "config_file" -Name "配置文件 (config.json)" -Status "ok" `
                -Detail ("已加载 $configPath | enabled=$proxyEnabled | upstream=${configuredType}://${configuredHost}:${configuredPort} | kill_switch=$killSwitch")
        }
    } else {
        Add-DocCheck -Id "config_file" -Name "配置文件 (config.json)" -Status "warn" `
            -Detail ("未找到有效的 $configPath") `
            -Suggestion "运行 .\doctor.ps1 -Action Setup 自动生成 config.json，或打开 START-HERE.html 导出配置。"
    }

    $detectedProxies = @(if ($cliDoctorData -and $cliDoctorData.DetectedProxies) {
        $cliDoctorData.DetectedProxies
    } else {
        Find-LocalProxyCandidates -ExtraPorts @($configuredPort)
    })
    if (@($detectedProxies).Count -gt 0) {
        $summaryList = (@($detectedProxies) | ForEach-Object { "$($_.Host):$($_.Port)[$($_.ProtocolGuess)]" }) -join ", "
        Add-DocCheck -Id "proxy_scan" -Name "本地代理端口与协议探测" -Status "ok" -Detail ("发现活跃端口: $summaryList")
    } else {
        Add-DocCheck -Id "proxy_scan" -Name "本地代理端口与协议探测" -Status "warn" `
            -Detail "未在常用端口 (7897/7890/10808/10809/1080...) 发现活跃代理" `
            -Suggestion "请确认代理客户端（Clash Verge / Mihomo / v2rayN 等）已启动。"
    }

    # 协议匹配检查 & 真实 TLS 连通性测试
    $upstreamConn = $null
    if (-not $proxyEnabled -and $killSwitch) {
        Add-DocCheck -Id "upstream_connectivity" -Name "上游代理与 chatgpt.com:443 连通性" -Status "warn" `
            -Detail "upstream 已禁用且启用了 Kill Switch：本地代理桥将按预期阻断所有直连请求。"
    } else {
        $effectiveType = if ($proxyEnabled) { $configuredType } else { "direct" }
        if ($proxyEnabled -and ($configuredType -eq "http" -or $configuredType -eq "socks5")) {
            $portProto = Test-ProxyPortProtocol -HostName $configuredHost -Port $configuredPort -TimeoutMs 1500
            if ($portProto -eq "closed") {
                Add-DocCheck -Id "proxy_protocol_match" -Name "配置代理端口可达性" -Status "fail" `
                    -Detail "配置的 ${configuredHost}:${configuredPort} 端口不可达" `
                    -Suggestion "请启动代理软件，或运行 doctor.ps1 -Action Repair 自动切换到本机活跃代理端口。"
            } elseif (($portProto -eq "http" -and $configuredType -eq "socks5") -or ($portProto -eq "socks5" -and $configuredType -eq "http")) {
                Add-DocCheck -Id "proxy_protocol_match" -Name "配置代理协议匹配" -Status "fail" `
                    -Detail ("config.json 配置为 '$configuredType'，但端口 ${configuredHost}:${configuredPort} 实测协议为 '$portProto'") `
                    -Suggestion "请将 config.json 的 proxy.type 改为 '$portProto'，或运行 doctor.ps1 -Action Repair。"
            } else {
                Add-DocCheck -Id "proxy_protocol_match" -Name "配置代理协议匹配" -Status "ok" `
                    -Detail ("${configuredHost}:${configuredPort} 实测协议 '$portProto' 与配置 '$configuredType' 兼容")
            }
        }

        if ($cliDoctorData -and $cliDoctorData.UpstreamConnectivity) {
            $upstreamConn = $cliDoctorData.UpstreamConnectivity
        } else {
            $uName = if ($cfg -and $cfg.proxy -and $cfg.proxy.username) { [string]$cfg.proxy.username } else { "" }
            $uPass = if ($cfg -and $cfg.proxy -and $cfg.proxy.password) { [string]$cfg.proxy.password } else { "" }
            $upstreamConn = Test-UpstreamTlsConnectivity -ProxyHostName $configuredHost -ProxyPortNum $configuredPort `
                -ProxyTypeName $effectiveType -Username $uName -Password $uPass -TargetHost "chatgpt.com" -TargetPort 443 -TimeoutMs 6000
        }

        if ($upstreamConn.Success) {
            Add-DocCheck -Id "upstream_connectivity" -Name "chatgpt.com:443 TLS 隧道连通性" -Status "ok" `
                -Detail ("通过 $($upstreamConn.ProtocolDetected) 隧道完成 TLS 握手，延迟 $($upstreamConn.LatencyMs) ms")
        } else {
            Add-DocCheck -Id "upstream_connectivity" -Name "chatgpt.com:443 TLS 隧道连通性" -Status "fail" `
                -Detail ("无法连通 chatgpt.com:443: $($upstreamConn.ErrorMessage)") `
                -Suggestion "请核对代理节点可用性、端口协议与用户名密码，或运行 doctor.ps1 -Action Repair。"
        }
    }

    # Codex config.toml 检查
    $codexInfo = Inspect-CodexConfigToml
    if ($codexInfo.WasCompliant) {
        Add-DocCheck -Id "codex_config" -Name "Codex 配置 (~/.codex/config.toml)" -Status "ok" -Detail $codexInfo.Message
    } elseif ($isLiteMode) {
        Add-DocCheck -Id "codex_config" -Name "Codex 配置 (~/.codex/config.toml)" -Status "info" `
            -Detail ("$($codexInfo.Message)（Lite 模式不修改此文件）")
    } else {
        Add-DocCheck -Id "codex_config" -Name "Codex 配置 (~/.codex/config.toml)" -Status "warn" `
            -Detail $codexInfo.Message `
            -Suggestion "运行 .\doctor.ps1 -Action Setup 或 ChatGPTProxyCli.exe --doctor --fix 写入 respect_system_proxy = true。"
    }

    # 用户级环境变量检查
    $setEnvItems = New-Object System.Collections.Generic.List[string]
    $staleEnv = $false
    foreach ($ev in $script:ProxyEnvVarNames) {
        $v = [System.Environment]::GetEnvironmentVariable($ev, "User")
        if (-not [string]::IsNullOrWhiteSpace($v)) {
            $setEnvItems.Add("$ev=$v")
            if ($ev -eq "HTTP_PROXY" -and $v -match '^https?://127\.0\.0\.1:(\d+)') {
                $pNum = [int]$Matches[1]
                if (-not (Test-TcpConnectTimeout -HostName "127.0.0.1" -Port $pNum -TimeoutMs 400)) {
                    $staleEnv = $true
                }
            }
        }
    }
    if ($setEnvItems.Count -eq 0) {
        Add-DocCheck -Id "user_env" -Name "用户代理环境变量" -Status "ok" -Detail "当前未设置常驻用户级代理环境变量"
    } elseif ($staleEnv) {
        Add-DocCheck -Id "user_env" -Name "用户代理环境变量" -Status "warn" `
            -Detail ("检测到指向未监听本地端口的环境变量: " + ($setEnvItems -join "; ")) `
            -Suggestion "若 ChatGPT 未运行且其它命令行受影响，请运行 .\doctor.ps1 -Action Restore 清理。"
    } else {
        Add-DocCheck -Id "user_env" -Name "用户代理环境变量" -Status "info" -Detail ($setEnvItems -join "; ")
    }

    # 快捷方式检查
    $hasProxyShortcut = $false
    $hasShortcutBak = $false
    try {
        $desktopPath = [System.Environment]::GetFolderPath("Desktop")
        if ($desktopPath) {
            $desktopLnk = Join-Path $desktopPath "ChatGPT (代理).lnk"
            $hasProxyShortcut = Test-Path -LiteralPath $desktopLnk -PathType Leaf -ErrorAction SilentlyContinue
        }
        $hasShortcutBak = Test-Path -LiteralPath (Join-Path $resolvedDir "shortcut-backups\manifest.json") -PathType Leaf -ErrorAction SilentlyContinue
    } catch { }
    Add-DocCheck -Id "shortcuts" -Name "快捷方式状态" -Status "info" `
        -Detail ("桌面「ChatGPT (代理)」={0} | 原始快捷方式接管备份={1}" -f $hasProxyShortcut, $hasShortcutBak)

    # sysproxy-backup.json 残留与当前 Windows 系统代理状态
    $ieSettings = $null
    try { $ieSettings = Get-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings" -ErrorAction SilentlyContinue } catch { }
    $ieEnable = if ($ieSettings -and ($null -ne $ieSettings.ProxyEnable)) { [int]$ieSettings.ProxyEnable } else { 0 }
    $ieServer = if ($ieSettings -and $ieSettings.ProxyServer) { [string]$ieSettings.ProxyServer } else { "" }

    $staleSysBackup = ""
    foreach ($bp in @($backupSysProxyPath, $fallbackSysProxyPath)) {
        try {
            if ($bp -and (Test-Path -LiteralPath $bp -PathType Leaf -ErrorAction SilentlyContinue)) { $staleSysBackup = $bp; break }
        } catch { }
    }
    if ($staleSysBackup) {
        Add-DocCheck -Id "sysproxy_backup" -Name "临时系统代理守护残留" -Status "warn" `
            -Detail ("发现残留 sysproxy-backup.json ($staleSysBackup)，当前系统代理 ProxyEnable=$ieEnable, ProxyServer='$ieServer'") `
            -Suggestion "运行 .\doctor.ps1 -Action Restore 或 Repair 恢复原始系统代理设置。"
    } else {
        Add-DocCheck -Id "sysproxy_backup" -Name "Windows 系统代理状态" -Status "ok" `
            -Detail ("无临时代理残留 | 当前系统代理 ProxyEnable=$ieEnable, ProxyServer='$ieServer'")
    }

    $failCount = @($script:Checks | Where-Object { $_.Status -eq "fail" }).Count
    $warnCount = @($script:Checks | Where-Object { $_.Status -eq "warn" }).Count
    $overall = if ($failCount -gt 0) { "fail" } elseif ($warnCount -gt 0) { "warn" } else { "ok" }

    $report = [pscustomobject]@{
        Timestamp            = (Get-Date).ToUniversalTime().ToString("o")
        Action               = $Action
        Mode                 = if ($isLiteMode) { "lite" } else { "full" }
        InstallDir           = $resolvedDir
        OverallStatus        = $overall
        ActionNotes          = @($actionNotes)
        Environment          = $envInfo
        ChatGpt              = $chatGptInfo
        CodexConfig          = $codexInfo
        DetectedProxies      = @($detectedProxies)
        UpstreamConnectivity = $upstreamConn
        Checks               = @($script:Checks)
    }

    $script:DoctorExitCode = if ($failCount -gt 0) { 1 } else { 0 }
    if ($Json) {
        $jsonOut = $report | ConvertTo-Json -Depth 8
        Write-Output $jsonOut
    } else {
        Write-DocSection "诊断结论"
        $summaryColor = if ($overall -eq "ok") { "Green" } elseif ($overall -eq "warn") { "Yellow" } else { "Red" }
        Write-Host ("  总体状态: {0} (fail={1}, warn={2})" -f $overall.ToUpperInvariant(), $failCount, $warnCount) -ForegroundColor $summaryColor
    }
}

if (-not $NoRun) {
    $script:DoctorExitCode = 0
    Invoke-DoctorMain
    exit $script:DoctorExitCode
}
