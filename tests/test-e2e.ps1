<#
.SYNOPSIS
    ChatGPT-proxy 端到端构建、打包、校验与解压冒烟验证脚本（兼容 Windows PowerShell 5.1）。

.DESCRIPTION
    需在 src/App、src/Cli、src/Lite 与 resources/config-web/index.html 就位后执行完整流水线：
      1. 调用 build.ps1 -Clean（Full + Lite，或仅 -Lite）
      2. 调用 scripts/package-release.ps1 生成 Full/Lite/Portable ZIP 与 SHA256SUMS.txt
      3. 校验 SHA256SUMS.txt 格式与所有归档 SHA256 值
      4. 解压 Full / Lite / Portable ZIP 至独立临时目录，核验文件完整度与隔离性
      5. 在隔离环境中冒烟运行：
         - ChatGPTProxyCli.exe --help / --detect --json / --doctor --json / --test / 无效参数退出码 2
         - ChatGPTProxyLite.exe --help / --dry-run（带超时安全守护）
         - 解压目录内的 doctor.ps1 -Action Inspect -Json（验证真实探测 OpenAI.Codex）
#>
[CmdletBinding()]
param(
    [switch]$Lite,
    [string]$Version = ""
)

$ErrorActionPreference = "Stop"

$script:RepoRoot = Split-Path -Parent $PSScriptRoot
$script:Passed = 0
$script:Failed = 0
$script:Failures = New-Object System.Collections.Generic.List[string]
$script:TempRoot = Join-Path $env:TEMP ("cgp-e2e-tests-" + [System.Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $script:TempRoot -Force | Out-Null

function Get-PowerShellHostExe {
    $hostExe = [System.Diagnostics.Process]::GetCurrentProcess().MainModule.FileName
    if ([string]::IsNullOrWhiteSpace($hostExe) -or -not (Test-Path -LiteralPath $hostExe -PathType Leaf)) {
        return "powershell.exe"
    }
    return $hostExe
}

function Invoke-E2eTest {
    param(
        [Parameter(Mandatory = $true)][string]$Name,
        [Parameter(Mandatory = $true)][scriptblock]$Body
    )
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        & $Body
        $sw.Stop()
        $script:Passed++
        Write-Host ("  [PASS] {0} ({1} ms)" -f $Name, $sw.ElapsedMilliseconds) -ForegroundColor Green
    } catch {
        $sw.Stop()
        $script:Failed++
        $msg = "{0}: {1}" -f $Name, $_.Exception.Message
        [void]$script:Failures.Add($msg)
        Write-Host ("  [FAIL] {0} ({1} ms) -> {2}" -f $Name, $sw.ElapsedMilliseconds, $_.Exception.Message) -ForegroundColor Red
    }
}

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw "Assert-True failed: $Message" }
}

function Assert-Equal {
    param($Expected, $Actual, [string]$Message)
    if ($Expected -ne $Actual) {
        throw ("Assert-Equal failed ({0}): expected <{1}>, actual <{2}>" -f $Message, $Expected, $Actual)
    }
}

function Invoke-ProcessCaptured {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [string[]]$Arguments = @(),
        [hashtable]$EnvOverrides = @{},
        [int]$TimeoutMs = 15000,
        [string]$WorkingDirectory = ""
    )
    $savedEnv = @{}
    foreach ($k in $EnvOverrides.Keys) {
        $savedEnv[$k] = [System.Environment]::GetEnvironmentVariable($k)
        [System.Environment]::SetEnvironmentVariable($k, $EnvOverrides[$k])
    }

    try {
        $quotedArgs = New-Object System.Collections.Generic.List[string]
        foreach ($a in $Arguments) {
            if ($a -match '\s') {
                $quotedArgs.Add("`"$a`"")
            } else {
                $quotedArgs.Add($a)
            }
        }

        $psi = New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName = $FilePath
        $psi.Arguments = ($quotedArgs.ToArray() -join " ")
        if (-not [string]::IsNullOrWhiteSpace($WorkingDirectory)) {
            $psi.WorkingDirectory = $WorkingDirectory
        } else {
            $psi.WorkingDirectory = Split-Path -Parent $FilePath
        }
        $psi.UseShellExecute = $false
        $psi.RedirectStandardOutput = $true
        $psi.RedirectStandardError = $true
        $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
        $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8
        $psi.CreateNoWindow = $true

        $proc = [System.Diagnostics.Process]::Start($psi)
        $stdoutTask = $proc.StandardOutput.ReadToEndAsync()
        $stderrTask = $proc.StandardError.ReadToEndAsync()
        if (-not $proc.WaitForExit($TimeoutMs)) {
            try { $proc.Kill() } catch { }
            throw "Process timed out after $TimeoutMs ms: $FilePath $($psi.Arguments)"
        }
        $proc.WaitForExit()

        return [pscustomobject]@{
            ExitCode = $proc.ExitCode
            StdOut   = $stdoutTask.GetAwaiter().GetResult()
            StdErr   = $stderrTask.GetAwaiter().GetResult()
        }
    } finally {
        foreach ($k in $savedEnv.Keys) {
            [System.Environment]::SetEnvironmentVariable($k, $savedEnv[$k])
        }
    }
}

function Get-UnusedLoopbackPort {
    $listener = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 0)
    $listener.Start()
    $p = ([System.Net.IPEndPoint]$listener.LocalEndpoint).Port
    $listener.Stop()
    return $p
}

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host "  ChatGPT-proxy End-to-End Build, Package & Smoke Suite" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

$totalSw = [System.Diagnostics.Stopwatch]::StartNew()

try {
    Invoke-E2eTest -Name "Test-E2E-PrerequisitesAndBuild" -Body {
        $missing = New-Object System.Collections.Generic.List[string]
        foreach ($reqDir in @("src\Core", "src\Lite")) {
            $p = Join-Path $script:RepoRoot $reqDir
            if (-not (Test-Path -LiteralPath $p -PathType Container) -or @(Get-ChildItem -LiteralPath $p -Filter "*.cs" -File).Count -eq 0) {
                [void]$missing.Add("$reqDir\*.cs")
            }
        }
        if (-not $Lite) {
            foreach ($reqDir in @("src\App", "src\Cli")) {
                $p = Join-Path $script:RepoRoot $reqDir
                if (-not (Test-Path -LiteralPath $p -PathType Container) -or @(Get-ChildItem -LiteralPath $p -Filter "*.cs" -File).Count -eq 0) {
                    [void]$missing.Add("$reqDir\*.cs")
                }
            }
        }
        $htmlPath = Join-Path $script:RepoRoot "resources\config-web\index.html"
        if (-not (Test-Path -LiteralPath $htmlPath -PathType Leaf)) {
            [void]$missing.Add("resources\config-web\index.html")
        }
        if ($missing.Count -gt 0) {
            throw ("E2E 前置源码/资源尚未就位: " + ($missing.ToArray() -join ", "))
        }

        $buildPs1 = Join-Path $script:RepoRoot "build.ps1"
        $buildArgs = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $buildPs1, "-Clean")
        if ($Lite) { $buildArgs += "-Lite" }
        if (-not [string]::IsNullOrWhiteSpace($Version)) { $buildArgs += @("-Version", $Version) }

        $res = Invoke-ProcessCaptured -FilePath (Get-PowerShellHostExe) -Arguments $buildArgs -TimeoutMs 120000 -WorkingDirectory $script:RepoRoot
        Assert-Equal 0 $res.ExitCode ("build.ps1 failed:`n$($res.StdOut)`n$($res.StdErr)")

        $liteOut = Join-Path $script:RepoRoot "output-lite"
        foreach ($f in @("ChatGPTProxyLite.exe", "START-HERE.html", "doctor.ps1", "doctor.bat", "config.example.json")) {
            Assert-True (Test-Path -LiteralPath (Join-Path $liteOut $f) -PathType Leaf) "Lite output missing $f"
        }
        foreach ($forbidden in @("ChatGPTProxy.exe", "ChatGPTProxyCli.exe", "setup.bat")) {
            Assert-True (-not (Test-Path -LiteralPath (Join-Path $liteOut $forbidden))) "Lite output contains forbidden $forbidden"
        }

        if (-not $Lite) {
            $fullOut = Join-Path $script:RepoRoot "output"
            foreach ($f in @("ChatGPTProxy.exe", "ChatGPTProxyCli.exe", "START-HERE.html", "doctor.ps1", "doctor.bat", "setup.bat", "config.example.json")) {
                Assert-True (Test-Path -LiteralPath (Join-Path $fullOut $f) -PathType Leaf) "Full output missing $f"
            }
            Assert-True (-not (Test-Path -LiteralPath (Join-Path $fullOut "ChatGPTProxyLite.exe"))) "Full output contains forbidden ChatGPTProxyLite.exe"
        }
    }

    if (-not $Lite) {
        $script:PackageResult = $null
        $script:DistDir = Join-Path $script:TempRoot "dist"

        Invoke-E2eTest -Name "Test-E2E-PackageReleaseAndVerifySha256Sums" -Body {
            $pkgPs1 = Join-Path $script:RepoRoot "scripts\package-release.ps1"
            $pkgArgs = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $pkgPs1, "-DestinationDir", $script:DistDir)
            if (-not [string]::IsNullOrWhiteSpace($Version)) { $pkgArgs += @("-Version", $Version) }

            $res = Invoke-ProcessCaptured -FilePath (Get-PowerShellHostExe) -Arguments $pkgArgs -TimeoutMs 60000 -WorkingDirectory $script:RepoRoot
            Assert-Equal 0 $res.ExitCode ("package-release.ps1 failed:`n$($res.StdOut)`n$($res.StdErr)")

            $sumsPath = Join-Path $script:DistDir "SHA256SUMS.txt"
            Assert-True (Test-Path -LiteralPath $sumsPath -PathType Leaf) "Missing SHA256SUMS.txt"

            $lines = @(Get-Content -LiteralPath $sumsPath -Encoding UTF8 | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
            Assert-Equal 3 $lines.Count "Expected 3 entries in SHA256SUMS.txt"

            foreach ($line in $lines) {
                if ($line -notmatch '^([0-9a-f]{64})  (\S+)$') {
                    throw "Invalid SHA256SUMS.txt line format: '$line'"
                }
                $expectedHash = $Matches[1]
                $fileName = $Matches[2]
                $zipFile = Join-Path $script:DistDir $fileName
                Assert-True (Test-Path -LiteralPath $zipFile -PathType Leaf) "Missing archive referenced in SHA256SUMS.txt: $fileName"

                $actualHash = (Get-FileHash -LiteralPath $zipFile -Algorithm SHA256).Hash.ToLowerInvariant()
                Assert-Equal $expectedHash $actualHash "SHA256 mismatch for $fileName"
            }
        }

        Invoke-E2eTest -Name "Test-E2E-ExtractAndSmokeFullCliAndDoctor" -Body {
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            $fullZip = Get-ChildItem -LiteralPath $script:DistDir -Filter "ChatGPT-proxy-v*-win-x64.zip" -File |
                Where-Object { $_.Name -notlike "*-lite-*" -and $_.Name -notlike "*-portable-*" } | Select-Object -First 1
            Assert-True ($null -ne $fullZip) "Full release ZIP not found"

            $extractFull = Join-Path $script:TempRoot "extract-full"
            $script:ExtractedFullDir = $extractFull
            [System.IO.Compression.ZipFile]::ExtractToDirectory($fullZip.FullName, $extractFull)

            foreach ($f in @("ChatGPTProxy.exe", "ChatGPTProxyCli.exe", "START-HERE.html", "doctor.ps1", "doctor.bat", "setup.bat", "config.example.json")) {
                Assert-True (Test-Path -LiteralPath (Join-Path $extractFull $f) -PathType Leaf) "Extracted Full ZIP missing $f"
            }

            $htmlContent = Get-Content -LiteralPath (Join-Path $extractFull "START-HERE.html") -Raw -Encoding UTF8
            Assert-True ($htmlContent.Length -gt 200 -and ($htmlContent -match '<html')) "START-HERE.html looks invalid"
            Assert-True ($htmlContent -match 'class="toc"' -and $htmlContent -match 'id="tocNav"') "START-HERE.html missing sidebar tocNav"
            Assert-True ($htmlContent -match 'id="sec-proxy"' -and $htmlContent -match 'id="sec-bridge"' -and $htmlContent -match 'id="sec-launch"' -and $htmlContent -match 'id="sec-commands"') "START-HERE.html missing sidebar sections"
            Assert-True ($htmlContent -match 'id="jsonDrawer"' -and $htmlContent -match 'function escapeHtml\(') "START-HERE.html missing jsonDrawer or escapeHtml"
            Assert-True ($htmlContent -notmatch 'https?://') "START-HERE.html must contain zero external http/https URLs"

            $homeSandbox = Join-Path $script:TempRoot "cli-home"
            $codexSandbox = Join-Path $script:TempRoot "cli-codex"
            New-Item -ItemType Directory -Path $homeSandbox -Force | Out-Null
            New-Item -ItemType Directory -Path $codexSandbox -Force | Out-Null
            $envIso = @{ "CHATGPT_PROXY_HOME" = $homeSandbox; "CODEX_HOME" = $codexSandbox }

            $cliExe = Join-Path $extractFull "ChatGPTProxyCli.exe"

            # 1. --help
            $rHelp = Invoke-ProcessCaptured -FilePath $cliExe -Arguments @("--help") -EnvOverrides $envIso
            Assert-Equal 0 $rHelp.ExitCode "CLI --help exit code must be 0"

            # 2. --detect --json
            $rDetect = Invoke-ProcessCaptured -FilePath $cliExe -Arguments @("--detect", "--json") -EnvOverrides $envIso
            Assert-Equal 0 $rDetect.ExitCode ("CLI --detect --json failed: $($rDetect.StdErr) $($rDetect.StdOut)")
            $detectJson = $rDetect.StdOut.Trim()
            Assert-True ($detectJson.StartsWith("{") -and $detectJson.EndsWith("}")) "CLI --detect --json stdout must be pure JSON"
            $detectObj = $detectJson | ConvertFrom-Json
            Assert-Equal $true ([bool]$detectObj.Success) "CLI --detect Success must be true"
            Assert-Equal "detect" ([string]$detectObj.Command) "CLI --detect Command must be detect"
            Assert-True ($null -ne $detectObj.ChatGpt) "CLI --detect must include ChatGpt object"
            Assert-True ($null -ne $detectObj.ChatGpt) "CLI --detect must include ChatGpt object"
            if ($env:GITHUB_ACTIONS -ne "true") {
                Assert-True ($detectObj.ChatGpt.IsInstalled -eq $true) "CLI --detect must detect OpenAI.Codex on this host"
                Assert-Equal "msix" $detectObj.ChatGpt.InstallType "Expected msix install type"
                Assert-True ($detectObj.ChatGpt.PackageFullName -like "OpenAI.Codex_*") "Expected OpenAI.Codex_*"
            } else {
                Assert-True ($detectObj.ChatGpt.InstallType -in @("msix", "standalone", "none")) "CLI --detect valid InstallType on CI"
            }

            # 3. --doctor --json (with kill_switch config to keep test offline-safe)
            $dummyCiExe = Join-Path $script:TempRoot "ci-dummy-chatgpt\ChatGPT.exe"
            if ($env:GITHUB_ACTIONS -eq "true") {
                New-Item -ItemType Directory -Path (Split-Path -Parent $dummyCiExe) -Force | Out-Null
                [System.IO.File]::WriteAllBytes($dummyCiExe, [byte[]](0x4D, 0x5A, 0x00, 0x00))
                $docCfgJson = '{"version":1,"proxy":{"enabled":false},"launch":{"custom_exe_path":"' + $dummyCiExe.Replace('\', '\\') + '"},"guard":{"kill_switch":true}}'
            } else {
                $docCfgJson = '{"version":1,"proxy":{"enabled":false},"guard":{"kill_switch":true}}'
            }
            [System.IO.File]::WriteAllText((Join-Path $homeSandbox "config.json"), $docCfgJson, (New-Object System.Text.UTF8Encoding($false)))
            $rDoc = Invoke-ProcessCaptured -FilePath $cliExe -Arguments @("--doctor", "--json") -EnvOverrides $envIso
            Assert-True ($rDoc.ExitCode -eq 0 -or $rDoc.ExitCode -eq 1) "CLI --doctor --json unexpected exit code $($rDoc.ExitCode)"
            $docJson = $rDoc.StdOut.Trim()
            Assert-True ($docJson.StartsWith("{") -and $docJson.EndsWith("}")) "CLI --doctor --json stdout must be pure JSON"
            $docObj = $docJson | ConvertFrom-Json
            Assert-True ($docObj.ChatGpt.IsInstalled -eq $true) "CLI --doctor detected ChatGPT target"
            Assert-True ($docObj.Checks.Count -ge 6) "CLI --doctor returned >= 6 checks"

            # 4. --test against closed port -> exit 1 + valid JSON
            $closedPort = Get-UnusedLoopbackPort
            $rTest = Invoke-ProcessCaptured -FilePath $cliExe -Arguments @("--test", "--host", "127.0.0.1", "--port", "$closedPort", "--type", "http", "--json") -EnvOverrides $envIso
            Assert-Equal 1 $rTest.ExitCode "CLI --test against closed port must return 1"
            $testObj = $rTest.StdOut.Trim() | ConvertFrom-Json
            Assert-Equal $false ([bool]$testObj.Success) "CLI --test closed port Success must be false"

            # 5. Invalid CLI argument -> exit 2
            $rBad = Invoke-ProcessCaptured -FilePath $cliExe -Arguments @("--nonexistent-invalid-arg") -EnvOverrides $envIso
            Assert-Equal 2 $rBad.ExitCode "CLI invalid arg must exit 2"

            # 6. Extracted doctor.ps1 -Action Inspect -Json
            $extractedDoctor = Join-Path $extractFull "doctor.ps1"
            $rPsDoc = Invoke-ProcessCaptured -FilePath (Get-PowerShellHostExe) `
                -Arguments @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $extractedDoctor, "-Action", "Inspect", "-InstallDir", $homeSandbox, "-Json") `
                -EnvOverrides $envIso -TimeoutMs 30000
            Assert-True ($rPsDoc.ExitCode -eq 0 -or $rPsDoc.ExitCode -eq 1) "Extracted doctor.ps1 failed ($($rPsDoc.ExitCode)): $($rPsDoc.StdErr)"
            $psDocObj = $rPsDoc.StdOut.Trim() | ConvertFrom-Json
            Assert-True ($psDocObj.ChatGpt.IsInstalled -eq $true) "Extracted doctor.ps1 detected ChatGPT target"
            # 7. Real black-box background bridge process Kill Switch test (--bridge --listen-port 0 --json)
            $bridgeHome = Join-Path $script:TempRoot "cli-bridge-ks"
            New-Item -ItemType Directory -Path $bridgeHome -Force | Out-Null
            $ksConfig = '{"version":1,"proxy":{"enabled":false,"type":"http","host":"127.0.0.1","port":7897},"bridge":{"enabled":true,"listen_host":"127.0.0.1","listen_port":0},"guard":{"kill_switch":true}}'
            [System.IO.File]::WriteAllText((Join-Path $bridgeHome "config.json"), $ksConfig, (New-Object System.Text.UTF8Encoding($false)))

            $psiBridge = New-Object System.Diagnostics.ProcessStartInfo
            $psiBridge.FileName = $cliExe
            $psiBridge.Arguments = "--bridge --listen-port 0 --json"
            $psiBridge.WorkingDirectory = $extractFull
            $psiBridge.UseShellExecute = $false
            $psiBridge.RedirectStandardOutput = $true
            $psiBridge.RedirectStandardError = $true
            $psiBridge.StandardOutputEncoding = [System.Text.Encoding]::UTF8
            $psiBridge.StandardErrorEncoding = [System.Text.Encoding]::UTF8
            $psiBridge.CreateNoWindow = $true
            $psiBridge.EnvironmentVariables["CHATGPT_PROXY_HOME"] = $bridgeHome

            $bridgeProc = [System.Diagnostics.Process]::Start($psiBridge)
            try {
                $sbJson = New-Object System.Text.StringBuilder
                $bridgeInfo = $null
                $readSw = [System.Diagnostics.Stopwatch]::StartNew()
                while ($readSw.ElapsedMilliseconds -lt 10000) {
                    if ($bridgeProc.HasExited) {
                        $errTail = $bridgeProc.StandardError.ReadToEnd()
                        throw "Bridge process exited unexpectedly (code=$($bridgeProc.ExitCode)): $errTail"
                    }
                    $lineTask = $bridgeProc.StandardOutput.ReadLineAsync()
                    if (-not $lineTask.Wait(3000)) {
                        throw "Timed out waiting for --bridge --json startup output"
                    }
                    $line = $lineTask.GetAwaiter().GetResult()
                    if ($null -eq $line) { break }
                    [void]$sbJson.AppendLine($line)
                    if ($line.Trim() -eq "}") {
                        try {
                            $bridgeInfo = $sbJson.ToString().Trim() | ConvertFrom-Json
                            break
                        } catch { }
                    }
                }
                Assert-True ($null -ne $bridgeInfo) "Failed to parse BridgeStartOutput JSON from --bridge --json"
                Assert-Equal $true ([bool]$bridgeInfo.Success) "Bridge startup Success must be true"
                Assert-Equal "bridge" ([string]$bridgeInfo.Command) "Bridge startup Command must be bridge"
                Assert-Equal $true ([bool]$bridgeInfo.KillSwitch) "Bridge KillSwitch must be true"
                Assert-True ([int]$bridgeInfo.ListenPort -gt 0) "Bridge ListenPort must be > 0"

                # Connect via raw TCP and send HTTP CONNECT -> must receive exact 503 Service Unavailable
                $tcp = New-Object System.Net.Sockets.TcpClient
                try {
                    $tcp.ReceiveTimeout = 5000
                    $tcp.SendTimeout = 5000
                    $tcp.Connect("127.0.0.1", [int]$bridgeInfo.ListenPort)
                    $ns = $tcp.GetStream()
                    $reqBytes = [System.Text.Encoding]::ASCII.GetBytes("CONNECT chatgpt.com:443 HTTP/1.1`r`nHost: chatgpt.com:443`r`n`r`n")
                    $ns.Write($reqBytes, 0, $reqBytes.Length)
                    $ns.Flush()

                    $respBuf = New-Object byte[] 4096
                    $respMs = New-Object System.IO.MemoryStream
                    while ($true) {
                        $n = $ns.Read($respBuf, 0, $respBuf.Length)
                        if ($n -le 0) { break }
                        $respMs.Write($respBuf, 0, $n)
                    }
                    $respText = [System.Text.Encoding]::ASCII.GetString($respMs.ToArray())
                    Assert-True ($respText -match '^HTTP/1\.1 503 Service Unavailable') ("Expected 503 Service Unavailable under Kill Switch, got: $respText")
                } finally {
                    $tcp.Close()
                }
            } finally {
                if ($bridgeProc -and -not $bridgeProc.HasExited) {
                    try { $bridgeProc.Kill() } catch { }
                    try { [void]$bridgeProc.WaitForExit(3000) } catch { }
                }
                if ($bridgeProc) { $bridgeProc.Dispose() }
            }
        }

        Invoke-E2eTest -Name "Test-E2E-ExtractAndSmokeHeadlessWebUi" -Body {
            Assert-True (-not [string]::IsNullOrWhiteSpace($script:ExtractedFullDir)) "ExtractedFullDir not set"
            $guiExe = Join-Path $script:ExtractedFullDir "ChatGPTProxy.exe"
            Assert-True (Test-Path -LiteralPath $guiExe -PathType Leaf) "Missing extracted ChatGPTProxy.exe"

            $guiHome = Join-Path $script:TempRoot "gui-headless-home"
            $guiCodex = Join-Path $script:TempRoot "gui-headless-codex"
            New-Item -ItemType Directory -Path $guiHome -Force | Out-Null
            New-Item -ItemType Directory -Path $guiCodex -Force | Out-Null
            $cfgJson = '{"version":1,"proxy":{"enabled":false,"type":"http","host":"127.0.0.1","port":7897},"bridge":{"enabled":true,"listen_host":"127.0.0.1","listen_port":0},"guard":{"kill_switch":true}}'
            [System.IO.File]::WriteAllText((Join-Path $guiHome "config.json"), $cfgJson, (New-Object System.Text.UTF8Encoding($false)))

            $psiGui = New-Object System.Diagnostics.ProcessStartInfo
            $psiGui.FileName = $guiExe
            $psiGui.Arguments = "--headless-ui --json"
            $psiGui.WorkingDirectory = $script:ExtractedFullDir
            $psiGui.UseShellExecute = $false
            $psiGui.RedirectStandardOutput = $true
            $psiGui.RedirectStandardError = $true
            $psiGui.StandardOutputEncoding = [System.Text.Encoding]::UTF8
            $psiGui.StandardErrorEncoding = [System.Text.Encoding]::UTF8
            $psiGui.CreateNoWindow = $true
            $psiGui.EnvironmentVariables["CHATGPT_PROXY_HOME"] = $guiHome
            $psiGui.EnvironmentVariables["CODEX_HOME"] = $guiCodex

            $guiProc = [System.Diagnostics.Process]::Start($psiGui)
            Add-Type -AssemblyName System.Net.Http
            $httpClient = New-Object System.Net.Http.HttpClient
            $httpClient.Timeout = [System.TimeSpan]::FromSeconds(8)
            try {
                $lineTask = $guiProc.StandardOutput.ReadLineAsync()
                if (-not $lineTask.Wait(10000)) {
                    throw "Timed out waiting for ChatGPTProxy.exe --headless-ui --json stdout"
                }
                $rawLine = $lineTask.GetAwaiter().GetResult()
                if ([string]::IsNullOrWhiteSpace($rawLine)) {
                    $errOut = if ($guiProc.HasExited) { $guiProc.StandardError.ReadToEnd() } else { "" }
                    throw "ChatGPTProxy.exe --headless-ui --json produced empty stdout (exited=$($guiProc.HasExited), stderr=$errOut)"
                }

                Assert-True ($rawLine.Trim().StartsWith("{") -and $rawLine.Trim().EndsWith("}")) "Headless UI stdout must be a valid JSON object: $rawLine"
                Assert-True ($rawLine -notmatch '(?i)token') "Headless UI stdout must never leak AuthToken/token: $rawLine"

                $uiInfo = $rawLine | ConvertFrom-Json
                Assert-Equal $true ([bool]$uiInfo.ok) "Headless UI ok must be true"
                Assert-True ([int]$uiInfo.port -gt 0) "Headless UI ListenPort (port) must be > 0"
                Assert-True ([int]$uiInfo.bridgePort -gt 0) "Headless UI bridgePort must be > 0"
                Assert-Equal ("http://127.0.0.1:" + [int]$uiInfo.port) ([string]$uiInfo.baseUrl) "Headless UI baseUrl mismatch"

                # 1. GET / -> 200 + Cache-Control: no-store + X-Content-Type-Options: nosniff + zero external URLs
                $rootResp = $httpClient.GetAsync($uiInfo.baseUrl + "/").GetAwaiter().GetResult()
                Assert-Equal 200 ([int]$rootResp.StatusCode) "WebUI GET / must return 200"
                $cacheCtl = if ($rootResp.Headers.CacheControl) { $rootResp.Headers.CacheControl.ToString() } else { "" }
                Assert-True ($cacheCtl -match 'no-store') "WebUI GET / missing Cache-Control: no-store"
                $noSniffVals = @($rootResp.Headers.GetValues("X-Content-Type-Options"))
                Assert-True ($noSniffVals -contains "nosniff") "WebUI GET / missing X-Content-Type-Options: nosniff"
                $rootHtml = $rootResp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                Assert-True ($rootHtml -match 'id="tocNav"' -and $rootHtml -match 'id="sec-proxy"') "WebUI HTML missing sidebar"
                Assert-True ($rootHtml -notmatch 'https?://') "WebUI HTML must contain zero external URLs"

                # 2. GET /api/state without X-CGP-Token -> 403
                $apiResp = $httpClient.GetAsync($uiInfo.baseUrl + "/api/state").GetAwaiter().GetResult()
                Assert-Equal 403 ([int]$apiResp.StatusCode) "WebUI GET /api/state without token must return 403"
            } finally {
                $httpClient.Dispose()
                if ($guiProc -and -not $guiProc.HasExited) {
                    try {
                        if (-not $guiProc.CloseMainWindow()) {
                            $guiProc.Kill()
                        } elseif (-not $guiProc.WaitForExit(1500)) {
                            $guiProc.Kill()
                        }
                    } catch {
                        try { $guiProc.Kill() } catch { }
                    }
                    try { [void]$guiProc.WaitForExit(3000) } catch { }
                }
                if ($guiProc) { $guiProc.Dispose() }
            }
        }

        Invoke-E2eTest -Name "Test-E2E-ExtractAndSmokePortableCliZip" -Body {
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            $portZip = Get-ChildItem -LiteralPath $script:DistDir -Filter "ChatGPT-proxy-v*-portable-cli-x64.zip" -File | Select-Object -First 1
            Assert-True ($null -ne $portZip) "Portable CLI ZIP not found"

            $extractPort = Join-Path $script:TempRoot "extract-portable"
            [System.IO.Compression.ZipFile]::ExtractToDirectory($portZip.FullName, $extractPort)

            foreach ($f in @("ChatGPTProxyCli.exe", "config.example.json", "START-HERE.html", "doctor.ps1", "doctor.bat", "portable.flag")) {
                Assert-True (Test-Path -LiteralPath (Join-Path $extractPort $f) -PathType Leaf) "Portable CLI ZIP missing $f"
            }

            $cliExe = Join-Path $extractPort "ChatGPTProxyCli.exe"
            $rDetect = Invoke-ProcessCaptured -FilePath $cliExe -Arguments @("--detect", "--json") -EnvOverrides @{ "CHATGPT_PROXY_HOME" = $null }
            Assert-Equal 0 $rDetect.ExitCode "Portable CLI --detect --json failed"
            $obj = $rDetect.StdOut.Trim() | ConvertFrom-Json
            Assert-Equal $true ([bool]$obj.Success) "Portable CLI --detect Success must be true"
            Assert-True ($null -ne $obj.ChatGpt) "Portable CLI --detect must include ChatGpt"
            if ($env:GITHUB_ACTIONS -ne "true") {
                Assert-True ($obj.ChatGpt.IsInstalled -eq $true) "Portable CLI detected OpenAI.Codex"
                Assert-Equal "msix" $obj.ChatGpt.InstallType "Portable CLI expected msix install type"
                Assert-True ($obj.ChatGpt.PackageFullName -like "OpenAI.Codex_*") "Portable CLI expected OpenAI.Codex_*"
            } else {
                Assert-True ($obj.ChatGpt.InstallType -in @("msix", "standalone", "none")) "Portable CLI valid InstallType on CI"
            }
            Assert-Equal ([System.IO.Path]::GetFullPath($extractPort).TrimEnd('\')) ([System.IO.Path]::GetFullPath([string]$obj.DataDirectory).TrimEnd('\')) "Portable CLI must resolve DataDirectory to portable.flag dir"
        }

        Invoke-E2eTest -Name "Test-E2E-ExtractAndSmokeLiteZip" -Body {
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            $liteZip = Get-ChildItem -LiteralPath $script:DistDir -Filter "ChatGPT-proxy-v*-lite-win-x64.zip" -File | Select-Object -First 1
            Assert-True ($null -ne $liteZip) "Lite ZIP not found"

            $extractLite = Join-Path $script:TempRoot "extract-lite"
            [System.IO.Compression.ZipFile]::ExtractToDirectory($liteZip.FullName, $extractLite)

            foreach ($f in @("ChatGPTProxyLite.exe", "START-HERE.html", "doctor.ps1", "doctor.bat", "config.example.json")) {
                Assert-True (Test-Path -LiteralPath (Join-Path $extractLite $f) -PathType Leaf) "Extracted Lite ZIP missing $f"
            }
            foreach ($forbidden in @("ChatGPTProxy.exe", "ChatGPTProxyCli.exe", "setup.bat")) {
                Assert-True (-not (Test-Path -LiteralPath (Join-Path $extractLite $forbidden))) "Lite ZIP must NOT contain $forbidden"
            }

            $liteHome = Join-Path $script:TempRoot "lite-home"
            $codexSandbox = Join-Path $script:TempRoot "lite-codex"
            New-Item -ItemType Directory -Path $liteHome -Force | Out-Null
            New-Item -ItemType Directory -Path $codexSandbox -Force | Out-Null
            $envIso = @{ "CHATGPT_PROXY_HOME" = $liteHome; "CODEX_HOME" = $codexSandbox }

            $liteExe = Join-Path $extractLite "ChatGPTProxyLite.exe"
            if ($env:GITHUB_ACTIONS -eq "true") {
                $dummyLiteApp = Join-Path $script:TempRoot "ci-dummy-lite\ChatGPT.exe"
                New-Item -ItemType Directory -Path (Split-Path -Parent $dummyLiteApp) -Force | Out-Null
                [System.IO.File]::WriteAllBytes($dummyLiteApp, [byte[]](0x4D, 0x5A, 0x00, 0x00))
                $liteCiCfg = '{"version":1,"proxy":{"enabled":true,"type":"http","host":"127.0.0.1","port":7897},"launch":{"custom_exe_path":"' + $dummyLiteApp.Replace('\', '\\') + '"}}'
                [System.IO.File]::WriteAllText((Join-Path $liteHome "config.json"), $liteCiCfg, (New-Object System.Text.UTF8Encoding($false)))
            }
            $rHelp = Invoke-ProcessCaptured -FilePath $liteExe -Arguments @("--help") -EnvOverrides $envIso -TimeoutMs 8000
            Assert-Equal 0 $rHelp.ExitCode ("ChatGPTProxyLite.exe --help failed: $($rHelp.StdErr)")

            $rDry = Invoke-ProcessCaptured -FilePath $liteExe -Arguments @("--dry-run") -EnvOverrides $envIso -TimeoutMs 8000
            Assert-Equal 0 $rDry.ExitCode ("ChatGPTProxyLite.exe --dry-run failed: $($rDry.StdErr)")

            $rDryJson = Invoke-ProcessCaptured -FilePath $liteExe -Arguments @("--dry-run", "--json") -EnvOverrides $envIso -TimeoutMs 8000
            Assert-Equal 0 $rDryJson.ExitCode ("ChatGPTProxyLite.exe --dry-run --json failed: $($rDryJson.StdErr)")
            $dryRaw = $rDryJson.StdOut.Trim()
            Assert-True ($dryRaw.StartsWith("{") -and $dryRaw.EndsWith("}")) "Lite --dry-run --json stdout must be pure JSON"
            $dryObj = $dryRaw | ConvertFrom-Json
            Assert-Equal $true ([bool]$dryObj.Success) "Lite --dry-run --json Success must be true"
            Assert-Equal $true ([bool]$dryObj.DryRun) "Lite --dry-run --json DryRun must be true"
            foreach ($isoProp in @("ModifiesUserEnv", "ModifiesSystemProxy", "ModifiesShortcuts", "ModifiesCodexToml")) {
                Assert-True ($null -ne $dryObj.PSObject.Properties[$isoProp]) "Lite --dry-run --json missing property $isoProp"
                Assert-Equal $false ([bool]$dryObj.$isoProp) "Lite $isoProp must be false"
            }
            Assert-True ($dryObj.ChatGpt.IsInstalled -eq $true) "Lite --dry-run --json detected ChatGPT target"
            Assert-True ($dryObj.ChromiumArgs -match '--proxy-server=') "Lite --dry-run --json ChromiumArgs includes --proxy-server"

            $rBadLite = Invoke-ProcessCaptured -FilePath $liteExe -Arguments @("--unknown-lite-flag") -EnvOverrides $envIso -TimeoutMs 8000
            Assert-Equal 2 $rBadLite.ExitCode "Lite invalid arg must exit 2"

            $extractedDoctor = Join-Path $extractLite "doctor.ps1"
            $rDoc = Invoke-ProcessCaptured -FilePath (Get-PowerShellHostExe) `
                -Arguments @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $extractedDoctor, "-Action", "Inspect", "-Lite", "-InstallDir", $liteHome, "-Json") `
                -EnvOverrides $envIso -TimeoutMs 30000
            Assert-True ($rDoc.ExitCode -eq 0 -or $rDoc.ExitCode -eq 1) "Lite doctor.ps1 failed"
            $docObj = $rDoc.StdOut.Trim() | ConvertFrom-Json
            Assert-True ($docObj.ChatGpt.IsInstalled -eq $true) "Lite doctor.ps1 detected ChatGPT target"
        }
    } else {
        Invoke-E2eTest -Name "Test-E2E-LiteOutputSmoke" -Body {
            $liteOut = Join-Path $script:RepoRoot "output-lite"
            $liteHome = Join-Path $script:TempRoot "lite-only-home"
            $codexSandbox = Join-Path $script:TempRoot "lite-only-codex"
            New-Item -ItemType Directory -Path $liteHome -Force | Out-Null
            New-Item -ItemType Directory -Path $codexSandbox -Force | Out-Null
            $envIso = @{ "CHATGPT_PROXY_HOME" = $liteHome; "CODEX_HOME" = $codexSandbox }

            $liteExe = Join-Path $liteOut "ChatGPTProxyLite.exe"
            $rHelp = Invoke-ProcessCaptured -FilePath $liteExe -Arguments @("--help") -EnvOverrides $envIso -TimeoutMs 8000
            Assert-Equal 0 $rHelp.ExitCode "ChatGPTProxyLite.exe --help failed"

            $rDry = Invoke-ProcessCaptured -FilePath $liteExe -Arguments @("--dry-run") -EnvOverrides $envIso -TimeoutMs 8000
            Assert-Equal 0 $rDry.ExitCode "ChatGPTProxyLite.exe --dry-run failed"

            $rDryJson = Invoke-ProcessCaptured -FilePath $liteExe -Arguments @("--dry-run", "--json") -EnvOverrides $envIso -TimeoutMs 8000
            Assert-Equal 0 $rDryJson.ExitCode "ChatGPTProxyLite.exe --dry-run --json failed"
            $dryObj = $rDryJson.StdOut.Trim() | ConvertFrom-Json
            foreach ($isoProp in @("ModifiesUserEnv", "ModifiesSystemProxy", "ModifiesShortcuts", "ModifiesCodexToml")) {
                Assert-True ($null -ne $dryObj.PSObject.Properties[$isoProp]) "Lite --dry-run --json missing property $isoProp"
                Assert-Equal $false ([bool]$dryObj.$isoProp) "Lite $isoProp must be false"
            }
        }
    }
} finally {
    $totalSw.Stop()
    if (Test-Path -LiteralPath $script:TempRoot) {
        Remove-Item -LiteralPath $script:TempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Host ""
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host ("  Summary: Passed={0}, Failed={1}, Elapsed={2} ms" -f $script:Passed, $script:Failed, $totalSw.ElapsedMilliseconds) -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

if ($script:Failed -gt 0) {
    Write-Host "Failed E2E tests:" -ForegroundColor Red
    foreach ($f in $script:Failures) {
        Write-Host ("  - {0}" -f $f) -ForegroundColor Red
    }
    exit 1
}
exit 0
