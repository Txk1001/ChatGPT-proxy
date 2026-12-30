<#
.SYNOPSIS
    ChatGPT-proxy Windows 在线安装、Lite 切换与完全卸载脚本（兼容 Windows PowerShell 5.1）。

.DESCRIPTION
    复刻 antigravity-proxy 在线安装体验：
      1. 启用 TLS 1.2，自动探测本机活跃代理（环境变量 / Windows 系统代理 / 常见端口）
      2. 下载路线：本地活跃代理 -> 多 GitHub 镜像回退（自动剥离外层镜像前缀防双层嵌套）-> 直连 GitHub
      3. 版本解析优先读取 releases/latest/download/SHA256SUMS.txt，取不到再回退 GitHub API
      4. 下载发布包后强制执行 ZIP 魔数与 SHA256 完整性校验
      5. 自动检测 OpenAI.Codex MSIX 与独立版 ChatGPT，部署至 %LOCALAPPDATA%\ChatGPT-proxy
      6. 生成默认 config.json（绝不覆盖已有配置），并调用 doctor.ps1 完成环境配置

    在线一行安装命令（直连 GitHub）：
      & { [Net.ServicePointManager]::SecurityProtocol=3072; $u='https://raw.githubusercontent.com/Txk1001/ChatGPT-proxy/main/scripts/install-online.ps1'; $r=[Net.WebRequest]::Create($u); $r.Timeout=8000; $r.ReadWriteTimeout=8000; $p=$r.GetResponse(); try{$t=(New-Object IO.StreamReader($p.GetResponseStream(),[Text.Encoding]::UTF8)).ReadToEnd()}finally{$p.Dispose()}; if(-not $t -or -not $t.TrimEnd().EndsWith('# cgp-eof')){throw '脚本不完整或非预期响应'}; $s=[scriptblock]::Create($t); Write-Host $u -ForegroundColor DarkGray; & $s @args }

.PARAMETER ProxyHost
    手动指定上游代理主机（写入新建的 config.json；若为 HTTP 代理也用于下载加速）。

.PARAMETER ProxyPort
    手动指定上游代理端口（如 7897 / 10808）。

.PARAMETER ProxyType
    手动指定上游代理协议：http 或 socks5。

.PARAMETER Version
    指定要安装的版本号（如 1.0.0 或 v1.0.0），默认自动获取最新 Release。

.PARAMETER InstallDir
    自定义安装目录（默认为 %LOCALAPPDATA%\ChatGPT-proxy）。

.PARAMETER Lite
    仅安装 Lite 精简版（ChatGPTProxyLite.exe），不修改环境变量、系统代理、快捷方式与 ~/.codex/config.toml。

.PARAMETER Uninstall
    完全卸载：恢复快捷方式、环境变量与系统代理备份，清理程序文件（默认保留 config.json 与日志）。

.PARAMETER Purge
    配合 -Uninstall（单独传入时等价于 -Uninstall -Purge）：连同 config.json、备份与日志一并彻底删除。

.PARAMETER Yes
    跳过交互确认菜单，直接执行默认安装或指定模式。

.PARAMETER DryRun
    演练模式：完整探测本机 ChatGPT、代理端口、下载路由与操作计划，但不写入任何磁盘文件或系统配置。

.PARAMETER NoRun
    仅加载函数定义而不执行主流程，供测试脚本点源引用。
#>
[CmdletBinding()]
param(
    [string]$ProxyHost = "",
    [int]$ProxyPort = 0,
    [ValidateSet("", "http", "socks5")]
    [string]$ProxyType = "",
    [string]$Version = "",
    [string]$InstallDir = "",
    [switch]$Lite,
    [switch]$Uninstall,
    [switch]$Purge,
    [switch]$Yes,
    [switch]$DryRun,
    [switch]$NoRun
)

$ErrorActionPreference = "Stop"

try {
    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
} catch { }

# Windows PowerShell 5.1 默认未启用 TLS 1.2，必须显式开启
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$script:Repo = "Txk1001/ChatGPT-proxy"
$script:Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$script:RequestTimeoutMs = 60000
$script:MaxAttemptsPerSource = 3
$script:CommonProxyPorts = @(7897, 7890, 7891, 10808, 10809, 1080, 1081, 2080, 8118, 20171, 20172)
$script:ProxyEnvVarNames = @("HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "NO_PROXY", "NODE_USE_ENV_PROXY")

$script:Mirrors = @(
    "https://wget.la/",
    "https://gh-proxy.com/",
    "https://rapidgit.jjda.de5.net/",
    "https://fastgit.cc/",
    "https://github.boki.moe/",
    "https://github.ednovas.xyz/"
)

$script:DownloadWebProxy = $null
$script:DownloadProxyLabel = ""
$script:PreferredRoute = ""
$script:ReleaseAssets = @()
$script:DetectedChatGptProxy = $null

function Write-Step { param([string]$Text) Write-Host $Text -ForegroundColor Cyan }
function Write-Ok   { param([string]$Text) Write-Host $Text -ForegroundColor Green }
function Write-Warn { param([string]$Text) Write-Host $Text -ForegroundColor Yellow }
function Write-Err  { param([string]$Text) Write-Host $Text -ForegroundColor Red }
function Write-Dim  { param([string]$Text) Write-Host $Text -ForegroundColor DarkGray }

# ---------------------------------------------------------------------------
# 网络探测与防双层镜像嵌套下载引擎
# ---------------------------------------------------------------------------

function Remove-MirrorPrefix {
    param([AllowNull()][string]$Url)
    if ([string]::IsNullOrWhiteSpace($Url)) { return "" }
    $current = $Url.Trim()
    # 剥离可能被第三方镜像改写的多层外层前缀（如 https://wget.la/https://gh-proxy.com/https://github.com/...）
    while ($current -match '^https?://[^/]+/(https?://.+)$') {
        $current = $Matches[1]
    }
    return $current
}

function Test-TcpPort {
    param(
        [Parameter(Mandatory = $true)][string]$HostName,
        [Parameter(Mandatory = $true)][int]$Port,
        [int]$TimeoutMs = 2000
    )
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $iar = $client.BeginConnect($HostName, $Port, $null, $null)
        if (-not $iar.AsyncWaitHandle.WaitOne($TimeoutMs)) { return $false }
        $client.EndConnect($iar)
        return $true
    } catch {
        return $false
    } finally {
        $client.Close()
    }
}

function Get-LocalPortProtocol {
    param([string]$HostName, [int]$Port)
    if (-not (Test-TcpPort -HostName $HostName -Port $Port -TimeoutMs 1200)) {
        return "closed"
    }
    $isSocks5 = $false
    $isHttp = $false

    # 探测 SOCKS5
    $c1 = New-Object System.Net.Sockets.TcpClient
    try {
        $iar = $c1.BeginConnect($HostName, $Port, $null, $null)
        if ($iar.AsyncWaitHandle.WaitOne(1200)) {
            $c1.EndConnect($iar)
            $c1.SendTimeout = 1200; $c1.ReceiveTimeout = 1200
            $s1 = $c1.GetStream()
            $hello = [byte[]]@(0x05, 0x02, 0x00, 0x02)
            $s1.Write($hello, 0, $hello.Length)
            $s1.Flush()
            $buf = New-Object byte[] 2
            $n = $s1.Read($buf, 0, 2)
            if ($n -eq 2 -and $buf[0] -eq 0x05 -and ($buf[1] -eq 0x00 -or $buf[1] -eq 0x02 -or $buf[1] -eq 0xFF)) {
                $isSocks5 = $true
            }
        }
    } catch { } finally { $c1.Close() }

    # 探测 HTTP
    $c2 = New-Object System.Net.Sockets.TcpClient
    try {
        $iar = $c2.BeginConnect($HostName, $Port, $null, $null)
        if ($iar.AsyncWaitHandle.WaitOne(1200)) {
            $c2.EndConnect($iar)
            $c2.SendTimeout = 1200; $c2.ReceiveTimeout = 1200
            $s2 = $c2.GetStream()
            $req = [System.Text.Encoding]::ASCII.GetBytes("OPTIONS http://example.com/ HTTP/1.1`r`nHost: example.com`r`nConnection: close`r`n`r`n")
            $s2.Write($req, 0, $req.Length)
            $s2.Flush()
            $buf2 = New-Object byte[] 16
            $n2 = $s2.Read($buf2, 0, $buf2.Length)
            if ($n2 -ge 5) {
                $line = [System.Text.Encoding]::ASCII.GetString($buf2, 0, $n2)
                if ($line -match '^HTTP/\d+\.\d+\s+\d{3}') { $isHttp = $true }
            }
        }
    } catch { } finally { $c2.Close() }

    if ($isSocks5 -and $isHttp) { return "mixed" }
    if ($isSocks5) { return "socks5" }
    if ($isHttp) { return "http" }
    return "unknown"
}

function Get-OpenLocalPorts {
    param([int[]]$CandidatePorts)
    $open = New-Object System.Collections.Generic.List[int]
    if (-not $CandidatePorts -or $CandidatePorts.Count -eq 0) { return @() }
    try {
        $listeners = [System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
        $set = @{}
        foreach ($ep in $listeners) {
            $a = $ep.Address.ToString()
            if ($a -eq "0.0.0.0" -or $a -eq "127.0.0.1" -or $a -eq "::" -or $a -eq "::1") {
                $set[[int]$ep.Port] = $true
            }
        }
        foreach ($p in $CandidatePorts) {
            if ($set.ContainsKey($p) -and -not $open.Contains($p)) { $open.Add($p) }
        }
        return @($open)
    } catch { }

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

function New-WebProxyFromUri {
    param([Parameter(Mandatory = $true)][Uri]$ProxyUri)
    $cleanUrl = "{0}://{1}" -f $ProxyUri.Scheme, $ProxyUri.Authority
    $wp = New-Object System.Net.WebProxy($cleanUrl, $true)
    if (-not [string]::IsNullOrEmpty($ProxyUri.UserInfo)) {
        $rawInfo = $ProxyUri.UserInfo
        $sep = $rawInfo.IndexOf(':')
        if ($sep -ge 0) {
            $u = [Uri]::UnescapeDataString($rawInfo.Substring(0, $sep))
            $p = [Uri]::UnescapeDataString($rawInfo.Substring($sep + 1))
        } else {
            $u = [Uri]::UnescapeDataString($rawInfo)
            $p = ""
        }
        $wp.Credentials = New-Object System.Net.NetworkCredential($u, $p)
    }
    return $wp
}

function Initialize-LocalProxyDiscovery {
    $script:DownloadWebProxy = $null
    $script:DownloadProxyLabel = ""
    $script:DetectedChatGptProxy = $null

    $httpDownloadCandidates = New-Object System.Collections.ArrayList

    # 0. 用户显式传入的代理参数
    if ($ProxyPort -ge 1 -and $ProxyPort -le 65535) {
        $explicitHost = if (-not [string]::IsNullOrWhiteSpace($ProxyHost)) { $ProxyHost.Trim() } else { "127.0.0.1" }
        $proto = Get-LocalPortProtocol -HostName $explicitHost -Port $ProxyPort
        $resolvedType = if (-not [string]::IsNullOrWhiteSpace($ProxyType)) {
            $ProxyType
        } elseif ($proto -eq "socks5") {
            "socks5"
        } else {
            "http"
        }
        $script:DetectedChatGptProxy = [pscustomobject]@{
            Host   = $explicitHost
            Port   = $ProxyPort
            Type   = $resolvedType
            Source = "命令行参数"
        }
        if ($resolvedType -eq "http" -or $proto -eq "mixed" -or $proto -eq "http") {
            [void]$httpDownloadCandidates.Add([pscustomobject]@{
                Url  = "http://${explicitHost}:${ProxyPort}"
                From = "命令行参数"
            })
        }
    }

    # 1. 环境变量 (HTTPS_PROXY / HTTP_PROXY / ALL_PROXY)
    foreach ($name in @("HTTPS_PROXY", "HTTP_PROXY", "ALL_PROXY")) {
        $rawVal = [System.Environment]::GetEnvironmentVariable($name)
        if ([string]::IsNullOrWhiteSpace($rawVal)) { continue }
        $val = $rawVal.Trim()
        if ($val -notmatch '^[a-zA-Z][a-zA-Z0-9+.-]*://') { $val = "http://$val" }
        try {
            $u = [Uri]$val
            if ($u.Scheme -match '^https?$' -and $u.Port -gt 0) {
                [void]$httpDownloadCandidates.Add([pscustomobject]@{ Url = $val; From = "环境变量 $name" })
                if (-not $script:DetectedChatGptProxy -and (Test-TcpPort -HostName $u.Host -Port $u.Port)) {
                    $script:DetectedChatGptProxy = [pscustomobject]@{
                        Host = $u.Host; Port = $u.Port; Type = "http"; Source = "环境变量 $name"
                    }
                }
            } elseif ($u.Scheme -match '^socks5h?$' -and $u.Port -gt 0 -and -not $script:DetectedChatGptProxy) {
                if (Test-TcpPort -HostName $u.Host -Port $u.Port) {
                    $script:DetectedChatGptProxy = [pscustomobject]@{
                        Host = $u.Host; Port = $u.Port; Type = "socks5"; Source = "环境变量 $name"
                    }
                }
            }
        } catch { }
    }

    # 2. Windows 系统代理注册表 (ProxyEnable=1 / ProxyServer)
    try {
        $ie = Get-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings" -ErrorAction SilentlyContinue
        if ($ie -and $ie.ProxyEnable -eq 1 -and -not [string]::IsNullOrWhiteSpace([string]$ie.ProxyServer)) {
            $server = [string]$ie.ProxyServer
            if ($server -match '=') {
                $map = @{}
                foreach ($part in ($server -split ';')) {
                    if ($part -match '^\s*(\w+)=(.+?)\s*$') {
                        $map[$Matches[1].ToLowerInvariant()] = $Matches[2].Trim()
                    }
                }
                if ($map["https"]) { $server = $map["https"] }
                elseif ($map["http"]) { $server = $map["http"] }
                elseif ($map["socks"]) { $server = "socks5://" + $map["socks"] }
                else { $server = "" }
            }
            if ($server) {
                if ($server -notmatch '^[a-zA-Z][a-zA-Z0-9+.-]*://') { $server = "http://$server" }
                try {
                    $u = [Uri]$server
                    if ($u.Scheme -match '^https?$' -and $u.Port -gt 0) {
                        [void]$httpDownloadCandidates.Add([pscustomobject]@{ Url = $server; From = "Windows 系统代理" })
                        if (-not $script:DetectedChatGptProxy -and (Test-TcpPort -HostName $u.Host -Port $u.Port)) {
                            $script:DetectedChatGptProxy = [pscustomobject]@{
                                Host = $u.Host; Port = $u.Port; Type = "http"; Source = "Windows 系统代理"
                            }
                        }
                    }
                } catch { }
            }
        }
    } catch { }

    # 3. 常用本地代理端口扫描（Clash Verge 7897 / Mihomo 7890 / v2rayN 10808-10809 等）
    $openCommonPorts = @(Get-OpenLocalPorts -CandidatePorts $script:CommonProxyPorts)
    foreach ($port in $openCommonPorts) {
        $proto = Get-LocalPortProtocol -HostName "127.0.0.1" -Port $port
        if ($proto -eq "closed") { continue }
        $guessedType = if ($proto -eq "socks5") { "socks5" } else { "http" }
        if (-not $script:DetectedChatGptProxy) {
            $script:DetectedChatGptProxy = [pscustomobject]@{
                Host   = "127.0.0.1"
                Port   = $port
                Type   = $guessedType
                Source = "本地端口扫描 ($proto)"
            }
        }
        if ($proto -eq "http" -or $proto -eq "mixed") {
            [void]$httpDownloadCandidates.Add([pscustomobject]@{
                Url  = "http://127.0.0.1:$port"
                From = "本地端口 $port ($proto)"
            })
        }
    }

    # 选出第一个真正可达的 HTTP 代理作为下载加速代理
    foreach ($cand in $httpDownloadCandidates) {
        try {
            $uri = [Uri]$cand.Url
            if (Test-TcpPort -HostName $uri.Host -Port $uri.Port -TimeoutMs 1500) {
                $script:DownloadWebProxy = New-WebProxyFromUri -ProxyUri $uri
                $script:DownloadProxyLabel = "$($uri.Authority) ($($cand.From))"
                Write-Dim ("下载将优先尝试本地代理: {0}" -f $script:DownloadProxyLabel)
                return
            }
        } catch { }
    }

    # PAC 兜底
    try {
        $iePac = Get-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings" -ErrorAction SilentlyContinue
        if ($iePac -and -not [string]::IsNullOrWhiteSpace([string]$iePac.AutoConfigURL)) {
            $script:DownloadWebProxy = [Net.WebRequest]::GetSystemWebProxy()
            $script:DownloadProxyLabel = "PAC ($($iePac.AutoConfigURL))"
            Write-Dim ("检测到系统 PAC 自动代理: {0}" -f $iePac.AutoConfigURL)
            return
        }
    } catch { }

    Write-Dim "未检测到可用的本地 HTTP 下载代理，将使用 GitHub 镜像与直连回退。"
}

function Get-DownloadRoutes {
    $routes = @()
    if ($script:DownloadWebProxy) {
        $routes += [pscustomobject]@{
            Prefix = ""
            Proxy  = $script:DownloadWebProxy
            Label  = "本地代理 ($($script:DownloadProxyLabel))"
        }
    }
    foreach ($m in $script:Mirrors) {
        $routes += [pscustomobject]@{
            Prefix = $m
            Proxy  = $null
            Label  = ([Uri]$m).Host
        }
    }
    $routes += [pscustomobject]@{
        Prefix = ""
        Proxy  = $null
        Label  = "直连 github.com"
    }
    return $routes
}

function Get-InnerErrorMessage {
    param($ErrorRecord)
    $e = $ErrorRecord.Exception
    while ($e.InnerException) { $e = $e.InnerException }
    return $e.Message
}

function Get-WebBytes {
    param([string]$Url, $Proxy)
    $req = [Net.WebRequest]::Create($Url)
    $req.Timeout = $script:RequestTimeoutMs
    $req.ReadWriteTimeout = $script:RequestTimeoutMs
    $req.UserAgent = "ChatGPT-proxy-online-installer"
    $req.Proxy = $Proxy
    $resp = $req.GetResponse()
    $respStream = $null
    $ms = $null
    try {
        $respStream = $resp.GetResponseStream()
        $ms = New-Object System.IO.MemoryStream
        $respStream.CopyTo($ms)
        $bytes = $ms.ToArray()
        if ($resp.ContentLength -gt 0 -and $bytes.Length -ne $resp.ContentLength) {
            throw ("下载内容被截断（收到 {0} 字节，期望 {1} 字节）" -f $bytes.Length, $resp.ContentLength)
        }
        return , $bytes
    } finally {
        if ($null -ne $ms) { $ms.Dispose() }
        if ($null -ne $respStream) { $respStream.Dispose() }
        $resp.Close()
    }
}

function Invoke-DownloadWithFallback {
    param(
        [Parameter(Mandatory = $true)][string]$TargetUrl,
        [Parameter(Mandatory = $true)][scriptblock]$Validate,
        $State = $null
    )
    $cleanTarget = Remove-MirrorPrefix -Url $TargetUrl
    $routes = @(Get-DownloadRoutes)
    if ($script:PreferredRoute) {
        $routes = @($routes | Where-Object { $_.Label -eq $script:PreferredRoute }) +
                  @($routes | Where-Object { $_.Label -ne $script:PreferredRoute })
    }

    foreach ($route in $routes) {
        for ($attempt = 1; $attempt -le $script:MaxAttemptsPerSource; $attempt++) {
            try {
                $fullUrl = $route.Prefix + $cleanTarget
                $bytes = Get-WebBytes -Url $fullUrl -Proxy $route.Proxy
                $problem = & $Validate $bytes $State
                if ($problem) {
                    Write-Dim ("  {0} 第 {1}/{2} 次校验未通过: {3}" -f $route.Label, $attempt, $script:MaxAttemptsPerSource, $problem)
                    if ($attempt -lt $script:MaxAttemptsPerSource) { Start-Sleep -Seconds 2 }
                    continue
                }
                $script:PreferredRoute = $route.Label
                return [pscustomobject]@{
                    Bytes  = $bytes
                    Source = $route.Label
                    Url    = $fullUrl
                }
            } catch {
                $msg = Get-InnerErrorMessage $_
                Write-Dim ("  {0} 第 {1}/{2} 次失败: {3}" -f $route.Label, $attempt, $script:MaxAttemptsPerSource, $msg)
                $status = 0
                for ($e = $_.Exception; $e; $e = $e.InnerException) {
                    if ($e -is [Net.WebException] -and $e.Response) {
                        $status = [int]$e.Response.StatusCode
                        break
                    }
                }
                # HTTP 4xx（非 429）说明该源不支持或无此资源，直接切换下一个路线
                if ($status -ge 400 -and $status -lt 500 -and $status -ne 429) { break }
                if ($attempt -lt $script:MaxAttemptsPerSource) { Start-Sleep -Seconds 2 }
            }
        }
    }
    return $null
}

function Get-BytesSha256Lower {
    param([byte[]]$Bytes)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        return ([System.BitConverter]::ToString($sha.ComputeHash($Bytes))).Replace("-", "").ToLowerInvariant()
    } finally {
        $sha.Dispose()
    }
}

function Parse-Sha256SumsText {
    param([string]$Text)
    $map = @{}
    if ([string]::IsNullOrWhiteSpace($Text)) { return $map }
    foreach ($line in ($Text -split "`r?`n")) {
        if ($line -match '^\s*([0-9a-fA-F]{64})\s+\*?(\S.*?)\s*$') {
            $map[$Matches[2].Trim()] = $Matches[1].ToLowerInvariant()
        }
    }
    return $map
}

function Resolve-LatestReleaseTag {
    if (-not [string]::IsNullOrWhiteSpace($Version)) {
        $v = $Version.Trim() -replace '^[vV]', ''
        if ($v -notmatch '^\d+\.\d+(?:\.\d+)?$') {
            throw "版本号格式无效: '$Version'（期望如 1.0.0 或 v1.0.0）"
        }
        return "v$v"
    }

    Write-Step "解析最新 Release 版本号..."
    $tagPattern = '(?m)^[0-9a-fA-F]{64}\s+\*?ChatGPT-proxy-(v\d+\.\d+(?:\.\d+)?)-(?:lite-)?win-x64\.zip'
    $ghBase = "https://" + "github.com"
    $sumsTarget = "$ghBase/$($script:Repo)/releases/latest/download/SHA256SUMS.txt"

    $sumsRes = Invoke-DownloadWithFallback -TargetUrl $sumsTarget -State $tagPattern -Validate {
        param($b, $pattern)
        $txt = [System.Text.Encoding]::ASCII.GetString($b)
        if ($txt -match $pattern) { return "" }
        return "SHA256SUMS.txt 中未找到版本标识"
    }
    if ($sumsRes) {
        $txt = [System.Text.Encoding]::ASCII.GetString($sumsRes.Bytes)
        if ($txt -match $tagPattern) {
            Write-Dim ("  从 SHA256SUMS.txt 解析最新版本: {0}（来源: {1}）" -f $Matches[1], $sumsRes.Source)
            return $Matches[1]
        }
    }

    Write-Dim "  未能从最新 SHA256SUMS.txt 解析版本号，回退查询 GitHub API..."
    $apiBase = "https://" + "api.github.com"
    $apiTarget = "$apiBase/repos/$($script:Repo)/releases/latest"
    $apiRes = Invoke-DownloadWithFallback -TargetUrl $apiTarget -Validate {
        param($b, $s)
        try {
            $obj = [System.Text.Encoding]::UTF8.GetString($b) | ConvertFrom-Json
            if ([string]$obj.tag_name -match '^v\d') { return "" }
        } catch { }
        return "无效的 GitHub Release API 响应"
    }
    if (-not $apiRes) {
        throw "无法获取最新版本（本地代理、GitHub 镜像与直连均失败）。请检查网络或通过 -Version 指定版本。"
    }
    $releaseObj = [System.Text.Encoding]::UTF8.GetString($apiRes.Bytes) | ConvertFrom-Json
    $script:ReleaseAssets = @($releaseObj.assets | ForEach-Object { [string]$_.name })
    return [string]$releaseObj.tag_name
}

function Get-MandatoryChecksums {
    param([Parameter(Mandatory = $true)][string]$Tag)
    $ghBase = "https://" + "github.com"
    $url = "$ghBase/$($script:Repo)/releases/download/$Tag/SHA256SUMS.txt"
    $res = Invoke-DownloadWithFallback -TargetUrl $url -Validate {
        param($b, $s)
        $txt = [System.Text.Encoding]::ASCII.GetString($b)
        if ($txt -match '(?m)^[0-9a-fA-F]{64}\s+\*?\S+') { return "" }
        return "不是有效的 SHA256SUMS.txt"
    }
    if (-not $res) {
        throw "无法获取 $Tag 的 SHA256SUMS.txt，出于安全要求中止安装（禁止部署未经校验的程序）。"
    }
    $map = Parse-Sha256SumsText -Text ([System.Text.Encoding]::ASCII.GetString($res.Bytes))
    if ($map.Count -eq 0) {
        throw "$Tag 的 SHA256SUMS.txt 为空或格式无法解析，中止安装。"
    }
    return $map
}

function Get-VerifiedReleaseZip {
    param(
        [Parameter(Mandatory = $true)][string]$Tag,
        [Parameter(Mandatory = $true)][string]$AssetName,
        [Parameter(Mandatory = $true)][hashtable]$Checksums
    )
    if (-not $Checksums.ContainsKey($AssetName)) {
        throw "SHA256SUMS.txt 中缺少资产校验条目: $AssetName"
    }
    $expectedHash = $Checksums[$AssetName]
    $ghBase = "https://" + "github.com"
    $url = "$ghBase/$($script:Repo)/releases/download/$Tag/$AssetName"

    Write-Step ("下载 {0}（强制 SHA256 校验）..." -f $AssetName)
    $res = Invoke-DownloadWithFallback -TargetUrl $url -State $expectedHash -Validate {
        param($b, $hash)
        if ($b.Length -lt 4 -or $b[0] -ne 0x50 -or $b[1] -ne 0x4B) {
            return "返回内容不是有效的 ZIP 文件"
        }
        $actual = Get-BytesSha256Lower -Bytes $b
        if ($actual -ne $hash) {
            return ("SHA256 校验不匹配 (期望 $hash, 实际 $actual)")
        }
        return ""
    }
    if (-not $res) {
        throw "所有下载源均未能获取并通过校验: $AssetName"
    }
    Write-Ok ("  已下载并通过 SHA256 校验 (来源: {0} | sha256: {1})" -f $res.Source, $expectedHash)
    return , $res.Bytes
}

# ---------------------------------------------------------------------------
# ChatGPT Desktop 检测与本地配置/卸载辅助
# ---------------------------------------------------------------------------

function Detect-ChatGptDesktop {
    $regBase = "HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"
    if (Test-Path -LiteralPath $regBase) {
        try {
            $keys = @(Get-ChildItem -LiteralPath $regBase -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -like "OpenAI.Codex_*" })
            foreach ($k in $keys) {
                $props = Get-ItemProperty -LiteralPath $k.PSPath -ErrorAction SilentlyContinue
                $root = if ($props -and $props.PackageRootFolder) { [string]$props.PackageRootFolder } else { "" }
                if ([string]::IsNullOrWhiteSpace($root) -or -not (Test-Path -LiteralPath $root -PathType Container)) { continue }
                $parts = @($k.PSChildName -split '_')
                $pfn = if (@($parts).Count -ge 5) { "{0}_{1}" -f @($parts)[0], @($parts)[@($parts).Count - 1] } else { "" }
                return [pscustomobject]@{
                    Found       = $true
                    Type        = "msix"
                    Name        = "Microsoft Store ChatGPT (OpenAI.Codex)"
                    Detail      = $k.PSChildName
                    Aumid       = if ($pfn) { "$pfn!App" } else { "" }
                    InstallPath = $root
                }
            }
        } catch { }
    }
    try {
        $appx = Get-AppxPackage -Name "OpenAI.Codex" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($appx) {
            return [pscustomobject]@{
                Found       = $true
                Type        = "msix"
                Name        = "Microsoft Store ChatGPT (OpenAI.Codex)"
                Detail      = [string]$appx.PackageFullName
                Aumid       = "$($appx.PackageFamilyName)!App"
                InstallPath = [string]$appx.InstallLocation
            }
        }
    } catch { }

    $candidates = @()
    if ($env:LOCALAPPDATA) {
        $candidates += (Join-Path $env:LOCALAPPDATA "Programs\ChatGPT\ChatGPT.exe")
        $candidates += (Join-Path $env:LOCALAPPDATA "ChatGPT\ChatGPT.exe")
    }
    if ($env:ProgramFiles) {
        $candidates += (Join-Path $env:ProgramFiles "ChatGPT\ChatGPT.exe")
    }
    foreach ($exe in $candidates) {
        if (Test-Path -LiteralPath $exe -PathType Leaf) {
            return [pscustomobject]@{
                Found       = $true
                Type        = "standalone"
                Name        = "独立版 ChatGPT"
                Detail      = $exe
                Aumid       = ""
                InstallPath = (Split-Path -Parent $exe)
            }
        }
    }

    return [pscustomobject]@{
        Found = $false; Type = "none"; Name = "未检测到"; Detail = ""; Aumid = ""; InstallPath = ""
    }
}

function Write-DefaultConfigIfMissing {
    param(
        [Parameter(Mandatory = $true)][string]$TargetDir
    )
    $configPath = Join-Path $TargetDir "config.json"
    if (Test-Path -LiteralPath $configPath -PathType Leaf) {
        Write-Dim ("保留已有配置（不覆盖）: {0}" -f $configPath)
        return $false
    }

    $pHost = "127.0.0.1"
    $pPort = 7897
    $pType = "http"
    if ($script:DetectedChatGptProxy) {
        $pHost = [string]$script:DetectedChatGptProxy.Host
        $pPort = [int]$script:DetectedChatGptProxy.Port
        $pType = [string]$script:DetectedChatGptProxy.Type
    }

    $cfg = [ordered]@{
        version  = 1
        language = "auto"
        theme    = "system"
        proxy    = [ordered]@{
            enabled  = $true
            type     = $pType
            host     = $pHost
            port     = $pPort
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

    $jsonText = (($cfg | ConvertTo-Json -Depth 8) -replace "`r`n", "`n") -replace "`n", "`r`n"
    [System.IO.File]::WriteAllText($configPath, $jsonText + "`r`n", $script:Utf8NoBom)
    Write-Ok ("已写入默认配置: {0}（上游代理 {1}://{2}:{3}）" -f $configPath, $pType, $pHost, $pPort)
    return $true
}

function Stop-ProxyHelperProcesses {
    foreach ($procName in @("ChatGPTProxy", "ChatGPTProxyCli", "ChatGPTProxyLite")) {
        $procs = @(Get-Process -Name $procName -ErrorAction SilentlyContinue)
        foreach ($p in $procs) {
            try {
                Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
                Write-Dim ("已结束运行中的辅助进程: {0} (PID={1})" -f $procName, $p.Id)
            } catch { }
        }
    }
}

function Test-SafePurgeDirectory {
    param([AllowNull()][AllowEmptyString()][string]$TargetDir = "")

    $knownFiles = @(
        "ChatGPTProxy.exe", "ChatGPTProxyCli.exe", "ChatGPTProxyLite.exe",
        "START-HERE.html", "doctor.ps1", "doctor.bat", "setup.bat",
        "config.example.json", "portable.flag", "config.json", "sysproxy-backup.json"
    )
    $knownDirs = @("logs", "config-backups", "shortcut-backups")

    try {
        $full = [System.IO.Path]::GetFullPath($TargetDir).TrimEnd([char[]]@('\', '/'))
    } catch {
        return [pscustomobject]@{ AllowWholeDelete = $false; Reason = "路径格式无效" }
    }
    if ([string]::IsNullOrWhiteSpace($full) -or $full.Length -le 3 -or $full.StartsWith("\\")) {
        return [pscustomobject]@{ AllowWholeDelete = $false; Reason = "禁止递归删除驱动器根目录或 UNC 路径 ($full)" }
    }

    $protected = New-Object System.Collections.Generic.List[string]
    foreach ($sf in @(
        [System.Environment+SpecialFolder]::UserProfile,
        [System.Environment+SpecialFolder]::Desktop,
        [System.Environment+SpecialFolder]::DesktopDirectory,
        [System.Environment+SpecialFolder]::MyDocuments,
        [System.Environment+SpecialFolder]::Programs,
        [System.Environment+SpecialFolder]::StartMenu,
        [System.Environment+SpecialFolder]::Startup,
        [System.Environment+SpecialFolder]::ApplicationData,
        [System.Environment+SpecialFolder]::LocalApplicationData,
        [System.Environment+SpecialFolder]::CommonApplicationData,
        [System.Environment+SpecialFolder]::ProgramFiles,
        [System.Environment+SpecialFolder]::ProgramFilesX86,
        [System.Environment+SpecialFolder]::Windows,
        [System.Environment+SpecialFolder]::System
    )) {
        try {
            $p = [System.Environment]::GetFolderPath($sf)
            if (-not [string]::IsNullOrWhiteSpace($p)) { $protected.Add($p.TrimEnd([char[]]@('\', '/'))) }
        } catch { }
    }
    foreach ($envDir in @($env:USERPROFILE, $env:LOCALAPPDATA, $env:APPDATA, $env:TEMP, $env:TMP, $env:ProgramFiles, ${env:ProgramFiles(x86)}, $env:WINDIR, $env:SystemDrive)) {
        if (-not [string]::IsNullOrWhiteSpace($envDir)) { $protected.Add($envDir.TrimEnd([char[]]@('\', '/'))) }
    }
    if ($env:USERPROFILE) {
        $protected.Add((Join-Path $env:USERPROFILE "Downloads").TrimEnd([char[]]@('\', '/')))
        $protected.Add((Join-Path $env:USERPROFILE "Desktop").TrimEnd([char[]]@('\', '/')))
    }
    foreach ($pp in $protected) {
        if ($full.Equals($pp, [System.StringComparison]::OrdinalIgnoreCase)) {
            return [pscustomobject]@{ AllowWholeDelete = $false; Reason = "命中受保护系统/用户目录 ($full)" }
        }
    }

    if ((Test-Path -LiteralPath (Join-Path $full ".git")) -or (Test-Path -LiteralPath (Join-Path $full "build.ps1"))) {
        return [pscustomobject]@{ AllowWholeDelete = $false; Reason = "检测到源码/Git 仓库目录 ($full)" }
    }

    $leafName = Split-Path -Leaf $full
    $isDedicatedName = $leafName.Equals("ChatGPT-proxy", [System.StringComparison]::OrdinalIgnoreCase)

    if (Test-Path -LiteralPath $full -PathType Container) {
        $children = @(Get-ChildItem -LiteralPath $full -Force -ErrorAction SilentlyContinue)
        foreach ($item in $children) {
            if ($item.PSIsContainer) {
                if ($knownDirs -notcontains $item.Name) {
                    return [pscustomobject]@{ AllowWholeDelete = $false; Reason = "目录内包含非本项目子目录 '$($item.Name)'" }
                }
            } else {
                if ($knownFiles -notcontains $item.Name) {
                    return [pscustomobject]@{ AllowWholeDelete = $false; Reason = "目录内包含非本项目文件 '$($item.Name)'" }
                }
            }
        }
        if (-not $isDedicatedName -and @($children).Count -gt 0) {
            return [pscustomobject]@{ AllowWholeDelete = $true; Reason = "仅含本项目文件的自定义目录" }
        }
    }

    if (-not $isDedicatedName) {
        return [pscustomobject]@{ AllowWholeDelete = $false; Reason = "非专用 ChatGPT-proxy 目录且未通过空/纯项目内容校验" }
    }
    return [pscustomobject]@{ AllowWholeDelete = $true; Reason = "专用 ChatGPT-proxy 目录" }
}

function Invoke-UninstallFlow {
    param([Parameter(Mandatory = $true)][string]$TargetDir)

    $purgeCheck = if ($Purge) { Test-SafePurgeDirectory -TargetDir $TargetDir } else { $null }

    Write-Step ("准备卸载 ChatGPT-proxy（目录: {0} | Purge={1}）..." -f $TargetDir, [bool]$Purge)
    if ($DryRun) {
        Write-Warn "[DryRun] 演练模式：将执行以下操作（不修改磁盘/注册表）："
        Write-Host "  1. 恢复系统代理备份 (sysproxy-backup.json)、被接管快捷方式与用户代理环境变量"
        Write-Host "  2. 结束运行中的 ChatGPTProxy / ChatGPTProxyLite / ChatGPTProxyCli 进程"
        Write-Host "  3. 删除程序文件 (ChatGPTProxy*.exe, START-HERE.html, doctor.*, setup.bat, config.example.json)"
        if ($Purge) {
            if ($purgeCheck.AllowWholeDelete) {
                Write-Host "  4. [-Purge] 安全校验通过，将彻底删除专用目录 $TargetDir"
            } else {
                Write-Host "  4. [-Purge] 目录保护触发 ($($purgeCheck.Reason))：仅精准删除本项目配置/日志/备份，保留 $TargetDir 及其余文件"
            }
        } else {
            Write-Host "  4. 保留 config.json、logs 与用户备份数据"
        }
        return
    }

    if (-not $Yes) {
        $msg = if ($Purge) { "确认彻底卸载并删除所有配置、日志与备份？[y/N]" } else { "确认卸载程序并恢复快捷方式/环境变量/系统代理（保留 config.json）？[Y/n]" }
        $ans = Read-Host $msg
        if ($Purge) {
            if ($ans -notmatch '^(y|yes)$') { Write-Warn "已取消。"; return }
        } else {
            if ($ans -match '^(n|no)$') { Write-Warn "已取消。"; return }
        }
    }

    Stop-ProxyHelperProcesses

    $doctorPath = Join-Path $TargetDir "doctor.ps1"
    if (Test-Path -LiteralPath $doctorPath -PathType Leaf) {
        Write-Step "运行 doctor.ps1 -Action Restore 还原快捷方式、环境变量与系统代理..."
        & $doctorPath -Action Restore -InstallDir $TargetDir -Yes
    } else {
        # 兜底调用 CLI 或直接清理用户代理环境变量
        $cliExe = Join-Path $TargetDir "ChatGPTProxyCli.exe"
        if (Test-Path -LiteralPath $cliExe -PathType Leaf) {
            & $cliExe --restore | Out-Null
        }
        $envKey = $null
        try {
            $envKey = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey("Environment", $true)
        } catch { $envKey = $null }
        try {
            foreach ($ev in $script:ProxyEnvVarNames) {
                if ($null -ne [System.Environment]::GetEnvironmentVariable($ev, "User")) {
                    if ($envKey) {
                        $envKey.DeleteValue($ev, $false)
                    } else {
                        [System.Environment]::SetEnvironmentVariable($ev, $null, "User")
                    }
                }
            }
        } finally {
            if ($envKey) { $envKey.Dispose() }
        }
    }

    $programFiles = @(
        "ChatGPTProxy.exe",
        "ChatGPTProxyCli.exe",
        "ChatGPTProxyLite.exe",
        "START-HERE.html",
        "doctor.ps1",
        "doctor.bat",
        "setup.bat",
        "config.example.json",
        "portable.flag"
    )
    if (Test-Path -LiteralPath $TargetDir -PathType Container) {
        foreach ($pf in $programFiles) {
            $full = Join-Path $TargetDir $pf
            if (Test-Path -LiteralPath $full -PathType Leaf) {
                Remove-Item -LiteralPath $full -Force -ErrorAction SilentlyContinue
                Write-Dim ("  已删除: {0}" -f $pf)
            }
        }
        if ($Purge) {
            foreach ($df in @("config.json", "sysproxy-backup.json")) {
                $dfFull = Join-Path $TargetDir $df
                if (Test-Path -LiteralPath $dfFull -PathType Leaf) {
                    Remove-Item -LiteralPath $dfFull -Force -ErrorAction SilentlyContinue
                    Write-Dim ("  已删除数据文件: {0}" -f $df)
                }
            }
            foreach ($dd in @("logs", "config-backups", "shortcut-backups")) {
                $ddFull = Join-Path $TargetDir $dd
                if (Test-Path -LiteralPath $ddFull -PathType Container) {
                    Remove-Item -LiteralPath $ddFull -Recurse -Force -ErrorAction SilentlyContinue
                    Write-Dim ("  已删除数据目录: {0}" -f $dd)
                }
            }
            $remaining = @(Get-ChildItem -LiteralPath $TargetDir -Force -ErrorAction SilentlyContinue)
            if ($purgeCheck.AllowWholeDelete -and @($remaining).Count -eq 0) {
                Remove-Item -LiteralPath $TargetDir -Recurse -Force -ErrorAction SilentlyContinue
                Write-Ok ("已彻底清理安装与数据目录: {0}" -f $TargetDir)
            } else {
                $reasonText = if (-not $purgeCheck.AllowWholeDelete) { $purgeCheck.Reason } else { "目录内仍有未识别残留文件" }
                Write-Warn ("已按安全保护策略仅清理 ChatGPT-proxy 相关文件（保留宿主目录 {0}，原因: {1}）" -f $TargetDir, $reasonText)
            }
        } else {
            Write-Ok ("已完成卸载（config.json 与日志已保留在 {0}）" -f $TargetDir)
        }
    } else {
        Write-Warn ("未找到安装目录 {0}，已完成系统还原清理。" -f $TargetDir)
    }
}

# ---------------------------------------------------------------------------
# 主入口
# ---------------------------------------------------------------------------

function Invoke-InstallerMain {
    if ($Lite -and ($Uninstall -or $Purge)) {
        throw "-Lite 与 -Uninstall / -Purge 互斥，不能同时指定。"
    }
    if ($Purge) {
        $Uninstall = $true
    }
    if ($ProxyPort -lt 0 -or $ProxyPort -gt 65535) {
        throw "ProxyPort 超出有效范围 (1-65535): $ProxyPort"
    }

    $targetDir = if (-not [string]::IsNullOrWhiteSpace($InstallDir)) {
        [System.IO.Path]::GetFullPath($InstallDir).TrimEnd([char[]]@('\', '/'))
    } else {
        $localApp = if ($env:LOCALAPPDATA) { $env:LOCALAPPDATA } else { Join-Path $env:USERPROFILE "AppData\Local" }
        Join-Path $localApp "ChatGPT-proxy"
    }

    Write-Host ""
    Write-Host "============================================================" -ForegroundColor Cyan
    Write-Host "  ChatGPT-proxy 在线安装与维护工具 ($($script:Repo))" -ForegroundColor Cyan
    Write-Host "============================================================" -ForegroundColor Cyan

    # 交互菜单（未传 -Yes/-Lite/-Uninstall 且非 -DryRun 无交互时提供）
    if (-not $Yes -and -not $Lite -and -not $Uninstall -and -not $DryRun) {
        Write-Host ""
        Write-Host "请选择操作:" -ForegroundColor White
        Write-Host "  [1] 完整安装（推荐：Agy-Proxy 风格 WebUI 控制台 + 系统托盘 + CLI + 代理桥 + Codex 修复）"
        Write-Host "  [2] 只用 Lite（单次无驻留启动器，绝不修改环境变量/快捷方式/TOML）"
        Write-Host "  [3] 完全卸载（恢复快捷方式/环境变量/系统代理备份并清理程序）"
        Write-Host "  [0] 退出"
        $choice = Read-Host "请输入编号 [默认 1]"
        if ([string]::IsNullOrWhiteSpace($choice)) { $choice = "1" }
        switch ($choice.Trim()) {
            "0" { Write-Dim "已退出。"; return }
            "1" { }
            "2" { $Lite = $true }
            "3" { $Uninstall = $true }
            default { throw "无效选项: $choice" }
        }
    }

    if ($Uninstall) {
        Invoke-UninstallFlow -TargetDir $targetDir
        return
    }

    # 探测 ChatGPT Desktop 与本机代理
    $chatGpt = Detect-ChatGptDesktop
    if ($chatGpt.Found) {
        Write-Ok ("检测到 ChatGPT: {0} ({1})" -f $chatGpt.Name, $chatGpt.Detail)
    } else {
        Write-Warn "未检测到 OpenAI.Codex MSIX 或独立版 ChatGPT.exe（仍可预先安装工具，稍后在配置中指定路径）。"
    }

    Initialize-LocalProxyDiscovery
    if ($script:DetectedChatGptProxy) {
        Write-Ok ("探测到可用代理候选: {0}://{1}:{2}（来源: {3}）" -f `
            $script:DetectedChatGptProxy.Type, $script:DetectedChatGptProxy.Host, $script:DetectedChatGptProxy.Port, $script:DetectedChatGptProxy.Source)
    } else {
        Write-Warn "未探测到本机活跃代理端口，新建 config.json 将使用默认 127.0.0.1:7897（安装后可随时修改）。"
    }

    $modeLabel = if ($Lite) { "Lite 精简版" } else { "Full 完整版" }

    if ($DryRun) {
        $previewTag = if (-not [string]::IsNullOrWhiteSpace($Version)) { "v" + ($Version.Trim() -replace '^[vV]', '') } else { "<latest>" }
        $previewAsset = if ($Lite) { "ChatGPT-proxy-$previewTag-lite-win-x64.zip" } else { "ChatGPT-proxy-$previewTag-win-x64.zip" }
        Write-Host ""
        Write-Warn "[DryRun] 演练模式：以下为计划执行清单（不会下载部署或改动任何系统状态）"
        Write-Host ("  目标模式   : {0}" -f $modeLabel)
        Write-Host ("  目标目录   : {0}" -f $targetDir)
        Write-Host ("  资产包名   : {0}" -f $previewAsset)
        Write-Host ("  SHA256清单 : https://github.com/{0}/releases/latest/download/SHA256SUMS.txt" -f $script:Repo)
        Write-Host "  下载路线顺序:"
        foreach ($rt in @(Get-DownloadRoutes)) {
            $prefixLabel = if ($rt.Prefix) { $rt.Prefix } else { "<direct>" }
            Write-Host ("    - {0} (前缀: {1})" -f $rt.Label, $prefixLabel)
        }
        $cfgExists = Test-Path -LiteralPath (Join-Path $targetDir "config.json") -PathType Leaf
        Write-Host ("  config.json: {0}" -f $(if ($cfgExists) { "已存在，保留不覆盖" } else { "将生成默认配置" }))
        Write-Host ("  后续配置   : {0}" -f $(if ($Lite) { "doctor.ps1 -Action Inspect -Lite (只读体检)" } else { "doctor.ps1 -Action Setup (环境初始化)" }))
        return
    }

    $tag = Resolve-LatestReleaseTag
    $assetName = if ($Lite) { "ChatGPT-proxy-$tag-lite-win-x64.zip" } else { "ChatGPT-proxy-$tag-win-x64.zip" }

    Write-Host ""
    Write-Step ("即将安装 ChatGPT-proxy {0} ({1}) -> {2}" -f $tag, $modeLabel, $targetDir)
    if (-not $Yes) {
        $confirm = Read-Host "确认继续安装？[Y/n]"
        if ($confirm -match '^(n|no)$') {
            Write-Warn "已取消安装。"
            return
        }
    }

    $checksums = Get-MandatoryChecksums -Tag $tag
    $zipBytes = Get-VerifiedReleaseZip -Tag $tag -AssetName $assetName -Checksums $checksums

    Stop-ProxyHelperProcesses

    # 如果从完整版切换到 Lite，先执行还原避免残留快捷方式或环境变量
    if ($Lite) {
        $oldDoctor = Join-Path $targetDir "doctor.ps1"
        if (Test-Path -LiteralPath $oldDoctor -PathType Leaf) {
            Write-Step "切换到 Lite 前先恢复完整版快捷方式与代理环境变量..."
            & $oldDoctor -Action Restore -InstallDir $targetDir -Yes
        }
        foreach ($fullOnly in @("ChatGPTProxy.exe", "ChatGPTProxyCli.exe", "setup.bat")) {
            $oldFullPath = Join-Path $targetDir $fullOnly
            if (Test-Path -LiteralPath $oldFullPath -PathType Leaf) {
                Remove-Item -LiteralPath $oldFullPath -Force -ErrorAction SilentlyContinue
            }
        }
    } else {
        $oldLitePath = Join-Path $targetDir "ChatGPTProxyLite.exe"
        if (Test-Path -LiteralPath $oldLitePath -PathType Leaf) {
            Remove-Item -LiteralPath $oldLitePath -Force -ErrorAction SilentlyContinue
        }
    }

    New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
    $stagingDir = Join-Path $env:TEMP ("cgp-install-" + [System.Guid]::NewGuid().ToString("N"))
    $zipTempPath = "$stagingDir.zip"
    try {
        [System.IO.File]::WriteAllBytes($zipTempPath, $zipBytes)
        New-Item -ItemType Directory -Path $stagingDir -Force | Out-Null
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [System.IO.Compression.ZipFile]::ExtractToDirectory($zipTempPath, $stagingDir)

        $files = @(Get-ChildItem -LiteralPath $stagingDir -File)
        foreach ($f in $files) {
            # 防御性跳过任何包内 config.json（若存在），确保永不覆盖用户配置
            if ($f.Name -ieq "config.json") { continue }
            Copy-Item -LiteralPath $f.FullName -Destination (Join-Path $targetDir $f.Name) -Force
        }
        Write-Ok ("已部署文件至: {0}" -f $targetDir)
    } finally {
        Remove-Item -LiteralPath $zipTempPath -Force -ErrorAction SilentlyContinue
        if (Test-Path -LiteralPath $stagingDir) {
            Remove-Item -LiteralPath $stagingDir -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    [void](Write-DefaultConfigIfMissing -TargetDir $targetDir)

    $deployedDoctor = Join-Path $targetDir "doctor.ps1"
    if (Test-Path -LiteralPath $deployedDoctor -PathType Leaf) {
        if ($Lite) {
            Write-Step "运行 Lite 只读体检..."
            & $deployedDoctor -Action Inspect -Lite -InstallDir $targetDir
        } else {
            Write-Step "运行环境配置向导 (doctor.ps1 -Action Setup)..."
            & $deployedDoctor -Action Setup -InstallDir $targetDir -Yes
        }
    }

    Write-Host ""
    Write-Ok "安装完成！"
    if ($Lite) {
        Write-Host ("  启动方式: {0}" -f (Join-Path $targetDir "ChatGPTProxyLite.exe")) -ForegroundColor White
    } else {
        Write-Host ("  WebUI 控制台: {0}" -f (Join-Path $targetDir "ChatGPTProxy.exe")) -ForegroundColor White
        Write-Host ("  命令行工具: {0}" -f (Join-Path $targetDir "ChatGPTProxyCli.exe")) -ForegroundColor White
        Write-Host ("  配置向导页: {0}" -f (Join-Path $targetDir "START-HERE.html")) -ForegroundColor White
    }
}

if (-not $NoRun) {
    Invoke-InstallerMain
}
# cgp-eof
