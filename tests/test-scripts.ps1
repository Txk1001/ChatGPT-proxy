<#
.SYNOPSIS
    ChatGPT-proxy PowerShell 脚本自动化验证套件（严格兼容 Windows PowerShell 5.1）。

.DESCRIPTION
    测试范围：
      1. 所有 .ps1 文件的 PS 5.1 AST 语法、UTF-8 BOM 检查与 .bat 无 BOM 检查；
      2. scripts/install-online.ps1 (-NoRun 函数、镜像前缀剥离、SHA256SUMS 解析、高危目录 -Purge 安全锁、-DryRun)；
      3. scripts/doctor.ps1 (Inspect -Json 纯净输出、残缺 config.json 修复、协议别名归一化、Lite 零副作用、Codex TOML 修复)；
      4. build.ps1 与 scripts/package-release.ps1 接口门禁。
#>
[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"

$script:RepoRoot = Split-Path -Parent $PSScriptRoot
$script:Passed = 0
$script:Failed = 0
$script:Failures = New-Object System.Collections.Generic.List[string]
$script:TempRoot = Join-Path $env:TEMP ("cgp-script-tests-" + [System.Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $script:TempRoot -Force | Out-Null

function Get-PowerShellHostExe {
    $hostExe = [System.Diagnostics.Process]::GetCurrentProcess().MainModule.FileName
    if ([string]::IsNullOrWhiteSpace($hostExe) -or -not (Test-Path -LiteralPath $hostExe -PathType Leaf)) {
        return "powershell.exe"
    }
    return $hostExe
}

function Invoke-ScriptTest {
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

function Invoke-ChildPs {
    param(
        [Parameter(Mandatory = $true)][string]$Code,
        [hashtable]$EnvOverrides = @{}
    )
    $scriptFile = Join-Path $script:TempRoot ("child-" + [System.Guid]::NewGuid().ToString("N") + ".ps1")
    $utf8Bom = New-Object System.Text.UTF8Encoding($true)
    [System.IO.File]::WriteAllText($scriptFile, $Code, $utf8Bom)

    $savedEnv = @{}
    foreach ($k in $EnvOverrides.Keys) {
        $savedEnv[$k] = [System.Environment]::GetEnvironmentVariable($k)
        [System.Environment]::SetEnvironmentVariable($k, $EnvOverrides[$k])
    }

    try {
        $hostExe = Get-PowerShellHostExe
        $psi = New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName = $hostExe
        $psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$scriptFile`""
        $psi.UseShellExecute = $false
        $psi.RedirectStandardOutput = $true
        $psi.RedirectStandardError = $true
        $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
        $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8
        $psi.CreateNoWindow = $true

        $proc = [System.Diagnostics.Process]::Start($psi)
        $stdout = $proc.StandardOutput.ReadToEnd()
        $stderr = $proc.StandardError.ReadToEnd()
        $proc.WaitForExit()

        return [pscustomobject]@{
            ExitCode = $proc.ExitCode
            StdOut   = $stdout
            StdErr   = $stderr
        }
    } finally {
        foreach ($k in $savedEnv.Keys) {
            [System.Environment]::SetEnvironmentVariable($k, $savedEnv[$k])
        }
        Remove-Item -LiteralPath $scriptFile -Force -ErrorAction SilentlyContinue
    }
}

function Invoke-ExternalPsFile {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [string[]]$Arguments = @(),
        [hashtable]$EnvOverrides = @{}
    )
    $savedEnv = @{}
    foreach ($k in $EnvOverrides.Keys) {
        $savedEnv[$k] = [System.Environment]::GetEnvironmentVariable($k)
        [System.Environment]::SetEnvironmentVariable($k, $EnvOverrides[$k])
    }

    try {
        $hostExe = Get-PowerShellHostExe
        $quotedArgs = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "`"$FilePath`"")
        foreach ($a in $Arguments) {
            if ($a -match '\s') {
                $quotedArgs += "`"$a`""
            } else {
                $quotedArgs += $a
            }
        }

        $psi = New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName = $hostExe
        $psi.Arguments = ($quotedArgs -join " ")
        $psi.UseShellExecute = $false
        $psi.RedirectStandardOutput = $true
        $psi.RedirectStandardError = $true
        $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
        $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8
        $psi.CreateNoWindow = $true

        $proc = [System.Diagnostics.Process]::Start($psi)
        $stdout = $proc.StandardOutput.ReadToEnd()
        $stderr = $proc.StandardError.ReadToEnd()
        $proc.WaitForExit()

        return [pscustomobject]@{
            ExitCode = $proc.ExitCode
            StdOut   = $stdout
            StdErr   = $stderr
        }
    } finally {
        foreach ($k in $savedEnv.Keys) {
            [System.Environment]::SetEnvironmentVariable($k, $savedEnv[$k])
        }
    }
}

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host "  ChatGPT-proxy PowerShell Scripts Verification Suite" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

$totalSw = [System.Diagnostics.Stopwatch]::StartNew()

try {
    Invoke-ScriptTest -Name "Test-AllPs1AstAndBomAndBatEncoding" -Body {
        $psFiles = @(Get-ChildItem -Path $script:RepoRoot -Filter "*.ps1" -Recurse -File | Where-Object {
            $_.FullName -notmatch '\\(bin|output|output-lite|dist|\.git)\\'
        })
        Assert-True ($psFiles.Count -ge 6) "Expected at least 6 .ps1 files in repo (build, scripts, tests)"

        foreach ($f in $psFiles) {
            $bytes = [System.IO.File]::ReadAllBytes($f.FullName)
            $hasBom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
            Assert-True $hasBom ("Missing UTF-8 BOM in $($f.FullName)")

            $tokens = $null
            $errors = $null
            [void][System.Management.Automation.Language.Parser]::ParseFile($f.FullName, [ref]$tokens, [ref]$errors)
            if ($errors -and $errors.Count -gt 0) {
                $errText = ($errors | ForEach-Object { "L$($_.Extent.StartLineNumber): $($_.Message)" }) -join "; "
                throw "PS 5.1 AST parse error in $($f.FullName): $errText"
            }
        }

        foreach ($batRel in @("scripts\doctor.bat", "scripts\setup.bat")) {
            $batPath = Join-Path $script:RepoRoot $batRel
            Assert-True (Test-Path -LiteralPath $batPath -PathType Leaf) "Missing $batRel"
            $b = [System.IO.File]::ReadAllBytes($batPath)
            $hasBom = ($b.Length -ge 3 -and $b[0] -eq 0xEF -and $b[1] -eq 0xBB -and $b[2] -eq 0xBF)
            Assert-True (-not $hasBom) "Batch file must NOT have UTF-8 BOM: $batRel"
        }

        $installerPath = Join-Path $script:RepoRoot "scripts\install-online.ps1"
        $installerText = [System.IO.File]::ReadAllText($installerPath, [System.Text.Encoding]::UTF8)
        Assert-True ($installerText.TrimEnd().EndsWith("# cgp-eof")) "install-online.ps1 must end with # cgp-eof"
    }

    Invoke-ScriptTest -Name "Test-InstallOnlineDotSourcedFunctions" -Body {
        $installerPath = Join-Path $script:RepoRoot "scripts\install-online.ps1"
        $cfgTestDir = Join-Path $script:TempRoot "inst-cfg"
        New-Item -ItemType Directory -Path $cfgTestDir -Force | Out-Null

        $code = @"
`$ErrorActionPreference = 'Stop'
. '$($installerPath.Replace("'", "''"))' -NoRun

# 1. Remove-MirrorPrefix: empty, direct, single mirror, multi-layer mirrors
if ((Remove-MirrorPrefix -Url '') -ne '') { throw 'empty failed' }
if ((Remove-MirrorPrefix -Url `$null) -ne '') { throw 'null failed' }
`$direct = 'https://github.com/Txk1001/ChatGPT-proxy/releases/latest/download/SHA256SUMS.txt'
if ((Remove-MirrorPrefix -Url `$direct) -ne `$direct) { throw 'direct url altered' }

`$single = 'https://wget.la/' + `$direct
if ((Remove-MirrorPrefix -Url `$single) -ne `$direct) { throw 'single mirror strip failed' }

`$multi = 'https://wget.la/https://gh-proxy.com/https://fastgit.cc/' + `$direct
if ((Remove-MirrorPrefix -Url `$multi) -ne `$direct) { throw 'multi mirror strip failed' }

# 2. Parse-Sha256SumsText
`$sampleSums = "# comment ignored`n" + ('A' * 64) + "  ChatGPT-proxy-v1.0.0-win-x64.zip`r`n`r`n" + ('b' * 64) + " *ChatGPT-proxy-v1.0.0-lite-win-x64.zip`nbadline"
`$map = Parse-Sha256SumsText -Text `$sampleSums
if (`$map.Count -ne 2) { throw "Expected 2 checksums, got `$(`$map.Count)" }
if (`$map['ChatGPT-proxy-v1.0.0-win-x64.zip'] -ne ('a' * 64)) { throw 'uppercase hex not lowercased' }
if (`$map['ChatGPT-proxy-v1.0.0-lite-win-x64.zip'] -ne ('b' * 64)) { throw 'asterisk entry failed' }

# 3. Write-DefaultConfigIfMissing (creates when missing, never overwrites existing)
`$dir = '$($cfgTestDir.Replace("'", "''"))'
`$created = Write-DefaultConfigIfMissing -TargetDir `$dir
if (-not `$created) { throw 'Expected true on initial config creation' }
`$cfgPath = Join-Path `$dir 'config.json'
if (-not (Test-Path -LiteralPath `$cfgPath)) { throw 'config.json missing' }
`$rawBytes = [System.IO.File]::ReadAllBytes(`$cfgPath)
if (`$rawBytes.Length -ge 3 -and `$rawBytes[0] -eq 0xEF -and `$rawBytes[1] -eq 0xBB -and `$rawBytes[2] -eq 0xBF) {
    throw 'config.json must be UTF-8 without BOM'
}
`$parsed = (Get-Content -LiteralPath `$cfgPath -Raw -Encoding UTF8) | ConvertFrom-Json
if (`$parsed.proxy.port -ne 7897) { throw 'default port mismatch' }

[System.IO.File]::WriteAllText(`$cfgPath, '{"custom":true}', (New-Object System.Text.UTF8Encoding(`$false)))
`$created2 = Write-DefaultConfigIfMissing -TargetDir `$dir
if (`$created2) { throw 'Expected false when config.json already exists' }
`$after = Get-Content -LiteralPath `$cfgPath -Raw -Encoding UTF8
if (`$after -ne '{"custom":true}') { throw 'Existing config.json was overwritten!' }
Write-Output 'INSTALL_FUNCS_OK'
"@
        $res = Invoke-ChildPs -Code $code
        Assert-Equal 0 $res.ExitCode ("install-online function test failed: $($res.StdErr) $($res.StdOut)")
        Assert-True ($res.StdOut -match 'INSTALL_FUNCS_OK') "Expected INSTALL_FUNCS_OK marker"
    }

    Invoke-ScriptTest -Name "Test-InstallOnlinePurgeSafetyLockAndNormalUninstall" -Body {
        $installerPath = Join-Path $script:RepoRoot "scripts\install-online.ps1"

        # Snapshot user proxy env vars so nothing on host can be altered
        $envNames = @("HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "NO_PROXY", "NODE_USE_ENV_PROXY")
        $savedUserEnv = @{}
        foreach ($en in $envNames) {
            $savedUserEnv[$en] = [System.Environment]::GetEnvironmentVariable($en, "User")
        }

        try {
            # A. Dedicated dir uninstall WITHOUT -Purge preserves config.json & logs
            $dedDir = Join-Path $script:TempRoot "ChatGPT-proxy"
            New-Item -ItemType Directory -Path (Join-Path $dedDir "logs") -Force | Out-Null
            [System.IO.File]::WriteAllText((Join-Path $dedDir "ChatGPTProxy.exe"), "stub", [System.Text.Encoding]::ASCII)
            [System.IO.File]::WriteAllText((Join-Path $dedDir "config.json"), '{"keep":1}', [System.Text.Encoding]::UTF8)
            [System.IO.File]::WriteAllText((Join-Path $dedDir "logs\proxy-test.log"), "log", [System.Text.Encoding]::UTF8)

            $codeNoPurge = @"
`$ErrorActionPreference = 'Stop'
. '$($installerPath.Replace("'", "''"))' -NoRun -Uninstall -Yes
Invoke-UninstallFlow -TargetDir '$($dedDir.Replace("'", "''"))'
Write-Output 'NO_PURGE_OK'
"@
            $r1 = Invoke-ChildPs -Code $codeNoPurge
            Assert-Equal 0 $r1.ExitCode ("Uninstall without Purge failed: $($r1.StdErr)")
            Assert-True (-not (Test-Path -LiteralPath (Join-Path $dedDir "ChatGPTProxy.exe"))) "Program exe should be removed"
            Assert-True (Test-Path -LiteralPath (Join-Path $dedDir "config.json")) "config.json must be preserved without -Purge"
            Assert-True (Test-Path -LiteralPath (Join-Path $dedDir "logs\proxy-test.log")) "logs must be preserved without -Purge"

            # B. Non-dedicated sandbox directory with unrelated personal files must NOT be recursively wiped by -Purge
            $nonDedDir = Join-Path $script:TempRoot "MyPersonalDocs"
            New-Item -ItemType Directory -Path (Join-Path $nonDedDir "logs") -Force | Out-Null
            [System.IO.File]::WriteAllText((Join-Path $nonDedDir "unrelated-user-file.txt"), "IMPORTANT USER DATA", [System.Text.Encoding]::UTF8)
            [System.IO.File]::WriteAllText((Join-Path $nonDedDir "ChatGPTProxy.exe"), "stub", [System.Text.Encoding]::ASCII)
            [System.IO.File]::WriteAllText((Join-Path $nonDedDir "config.json"), '{"x":1}', [System.Text.Encoding]::UTF8)

            $codeNonDedPurge = @"
`$ErrorActionPreference = 'Stop'
. '$($installerPath.Replace("'", "''"))' -NoRun -Uninstall -Purge -Yes
try {
    Invoke-UninstallFlow -TargetDir '$($nonDedDir.Replace("'", "''"))'
    Write-Output 'NON_DED_FINISHED'
} catch {
    Write-Output ('NON_DED_REFUSED: ' + `$_.Exception.Message)
}
"@
            $r2 = Invoke-ChildPs -Code $codeNonDedPurge
            Assert-True (Test-Path -LiteralPath (Join-Path $nonDedDir "unrelated-user-file.txt")) "SAFETY VIOLATION: -Purge deleted unrelated user file inside non-dedicated directory '$nonDedDir'!"
            Assert-True (-not (Test-Path -LiteralPath (Join-Path $nonDedDir "ChatGPTProxy.exe"))) "Project exe should still be cleaned in non-dedicated directory"
            Assert-True (-not (Test-Path -LiteralPath (Join-Path $nonDedDir "config.json"))) "Project config.json should be cleaned by -Purge in non-dedicated directory"

            # C. High-risk Desktop, UserProfile, LocalAppData, Drive root, and RepoRoot safety checks + Remove-Item trap
            $desktopCandidate = [System.Environment]::GetFolderPath('Desktop')
            if ([string]::IsNullOrWhiteSpace($desktopCandidate) -and $env:USERPROFILE) {
                $desktopCandidate = Join-Path $env:USERPROFILE 'Desktop'
            }
            $highRiskList = @(
                $desktopCandidate,
                $env:USERPROFILE,
                (Join-Path $env:USERPROFILE 'Downloads'),
                $env:LOCALAPPDATA,
                'C:\',
                $script:RepoRoot
            ) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }

            $highRiskLiteral = ($highRiskList | ForEach-Object { "'" + $_.Replace("'", "''") + "'" }) -join ", "
            $codeHighRiskTrap = @"
`$ErrorActionPreference = 'Stop'
`$script:UnsafeDeleteTriggered = ''
`$script:HighRiskSet = @($highRiskLiteral)
function global:Remove-Item {
    param(
        [Parameter(ValueFromRemainingArguments = `$true)]`$Remaining,
        [string]`$LiteralPath,
        [string]`$Path,
        [switch]`$Recurse,
        [switch]`$Force,
        `$ErrorAction
    )
    `$target = if (`$LiteralPath) { `$LiteralPath } else { `$Path }
    foreach (`$hr in `$script:HighRiskSet) {
        if (`$target -and `$target.TrimEnd('\','/').Equals(`$hr.TrimEnd('\','/'), [System.StringComparison]::OrdinalIgnoreCase)) {
            `$script:UnsafeDeleteTriggered = "ATTEMPTED_DANGEROUS_DELETE: target=`$target recurse=`$Recurse"
            throw `$script:UnsafeDeleteTriggered
        }
    }
}
. '$($installerPath.Replace("'", "''"))' -NoRun -Uninstall -Purge -Yes
foreach (`$badPath in `$script:HighRiskSet) {
    `$chk = Test-SafePurgeDirectory -TargetDir `$badPath
    if (`$chk.AllowWholeDelete) {
        throw "Test-SafePurgeDirectory MUST disallow whole delete for high-risk path: `$badPath"
    }
    try {
        Invoke-UninstallFlow -TargetDir `$badPath
    } catch {
        if (`$script:UnsafeDeleteTriggered) {
            throw `$script:UnsafeDeleteTriggered
        }
    }
    if (`$script:UnsafeDeleteTriggered) {
        throw `$script:UnsafeDeleteTriggered
    }
}
Write-Output 'HIGH_RISK_GUARD_OK'
"@
            $r3 = Invoke-ChildPs -Code $codeHighRiskTrap
            Assert-Equal 0 $r3.ExitCode ("High-risk directory -Purge safety lock failed: $($r3.StdErr) $($r3.StdOut)")
            Assert-True ($r3.StdOut -match 'HIGH_RISK_GUARD_OK') "Expected HIGH_RISK_GUARD_OK"
        } finally {
            foreach ($en in $envNames) {
                $curVal = [System.Environment]::GetEnvironmentVariable($en, "User")
                if ($curVal -ne $savedUserEnv[$en]) {
                    [System.Environment]::SetEnvironmentVariable($en, $savedUserEnv[$en], "User")
                }
            }
        }
    }

    Invoke-ScriptTest -Name "Test-InstallOnlineDryRunFullAndLite" -Body {
        $installerPath = Join-Path $script:RepoRoot "scripts\install-online.ps1"
        $dryFull = Join-Path $script:TempRoot "dry-full"
        $dryLite = Join-Path $script:TempRoot "dry-lite"

        $rFull = Invoke-ExternalPsFile -FilePath $installerPath -Arguments @("-DryRun", "-InstallDir", $dryFull, "-ProxyPort", "7897", "-Yes")
        Assert-Equal 0 $rFull.ExitCode ("DryRun Full failed: $($rFull.StdErr)")
        Assert-True ($rFull.StdOut -match '\[DryRun\]') "Missing [DryRun] output"
        Assert-True ($rFull.StdOut -match 'win-x64\.zip') "Missing full zip asset preview"
        Assert-True (-not (Test-Path -LiteralPath $dryFull)) "DryRun must not create target directory"

        $rLite = Invoke-ExternalPsFile -FilePath $installerPath -Arguments @("-DryRun", "-Lite", "-InstallDir", $dryLite, "-ProxyPort", "7897", "-Yes")
        Assert-Equal 0 $rLite.ExitCode ("DryRun Lite failed: $($rLite.StdErr)")
        Assert-True ($rLite.StdOut -match 'lite-win-x64\.zip') "Missing lite zip asset preview"
        Assert-True (-not (Test-Path -LiteralPath $dryLite)) "DryRun Lite must not create target directory"
    }

    Invoke-ScriptTest -Name "Test-DoctorInspectJsonAndRealCodexDetection" -Body {
        $doctorPath = Join-Path $script:RepoRoot "scripts\doctor.ps1"
        $inspectDir = Join-Path $script:TempRoot "doc-inspect"
        $codexSandbox = Join-Path $script:TempRoot "doc-inspect-codex"
        New-Item -ItemType Directory -Path $inspectDir -Force | Out-Null
        New-Item -ItemType Directory -Path $codexSandbox -Force | Out-Null

        # Write a kill-switch config so Inspect won't fail due to missing offline upstream network, while still testing JSON purity
        $cfgJson = '{"version":1,"proxy":{"enabled":false,"type":"http","host":"127.0.0.1","port":7897},"guard":{"kill_switch":true}}'
        [System.IO.File]::WriteAllText((Join-Path $inspectDir "config.json"), $cfgJson, (New-Object System.Text.UTF8Encoding($false)))

        $r = Invoke-ExternalPsFile -FilePath $doctorPath `
            -Arguments @("-Action", "Inspect", "-Lite", "-InstallDir", $inspectDir, "-Json") `
            -EnvOverrides @{ "CODEX_HOME" = $codexSandbox }

        Assert-True ($r.ExitCode -eq 0 -or $r.ExitCode -eq 1) ("Unexpected doctor exit code $($r.ExitCode): $($r.StdErr)")
        $rawJson = $r.StdOut.Trim()
        Assert-True ($rawJson.StartsWith("{") -and $rawJson.EndsWith("}")) "doctor -Json stdout must be a single pure JSON object"

        $obj = $rawJson | ConvertFrom-Json
        Assert-True ($null -ne $obj.ChatGpt) "Missing ChatGpt field"
        if ($env:GITHUB_ACTIONS -ne "true") {
            Assert-True ($obj.ChatGpt.IsInstalled -eq $true) "Expected real OpenAI.Codex MSIX detected"
            Assert-Equal "msix" $obj.ChatGpt.InstallType "Expected msix install type"
            Assert-True ($obj.ChatGpt.PackageFullName -like "OpenAI.Codex_*") "Expected OpenAI.Codex_* package"
        } else {
            Assert-True ($obj.ChatGpt.InstallType -in @("msix", "standalone", "none")) "Unexpected InstallType on CI: $($obj.ChatGpt.InstallType)"
            $dummyApp = Join-Path $inspectDir "ChatGPT.exe"
            [System.IO.File]::WriteAllBytes($dummyApp, [byte[]](0x4D, 0x5A, 0x00, 0x00))
            $cfgStandalone = '{"version":1,"proxy":{"enabled":false,"type":"http","host":"127.0.0.1","port":7897},"launch":{"custom_exe_path":"' + $dummyApp.Replace('\', '\\') + '"},"guard":{"kill_switch":true}}'
            [System.IO.File]::WriteAllText((Join-Path $inspectDir "config.json"), $cfgStandalone, (New-Object System.Text.UTF8Encoding($false)))
            $rCi = Invoke-ExternalPsFile -FilePath $doctorPath `
                -Arguments @("-Action", "Inspect", "-Lite", "-InstallDir", $inspectDir, "-Json") `
                -EnvOverrides @{ "CODEX_HOME" = $codexSandbox }
            Assert-True ($rCi.ExitCode -eq 0 -or $rCi.ExitCode -eq 1) "CI standalone doctor inspect failed"
            $ciObj = $rCi.StdOut.Trim() | ConvertFrom-Json
            Assert-True ($ciObj.ChatGpt.IsInstalled -eq $true) "CI doctor must detect ChatGPT target"
            if ($obj.ChatGpt.InstallType -eq "none") {
                Assert-Equal "standalone" $ciObj.ChatGpt.InstallType "CI doctor expected standalone install type when MSIX absent"
            } else {
                Assert-True ($ciObj.ChatGpt.InstallType -in @("standalone", "msix")) "CI doctor expected standalone or msix install type"
            }
        }
        Assert-True ($obj.Checks.Count -ge 5) "Expected at least 5 diagnostic checks"
    }

    Invoke-ScriptTest -Name "Test-DoctorIncompleteConfigRepair" -Body {
        $doctorPath = Join-Path $script:RepoRoot "scripts\doctor.ps1"
        $repairDir = Join-Path $script:TempRoot "doc-repair"
        $codexSandbox = Join-Path $script:TempRoot "doc-repair-codex"
        New-Item -ItemType Directory -Path $repairDir -Force | Out-Null
        New-Item -ItemType Directory -Path $codexSandbox -Force | Out-Null

        # Deliberately incomplete proxy node (missing enabled, host, type) -> reproduces OPS-P1-01
        [System.IO.File]::WriteAllText((Join-Path $repairDir "config.json"), '{"proxy":{"port":12345}}', (New-Object System.Text.UTF8Encoding($false)))

        $r = Invoke-ExternalPsFile -FilePath $doctorPath `
            -Arguments @("-Action", "Setup", "-Lite", "-InstallDir", $repairDir, "-ProxyHost", "127.0.0.1", "-ProxyPort", "18888", "-ProxyType", "http", "-Yes") `
            -EnvOverrides @{ "CODEX_HOME" = $codexSandbox }

        if ($r.StdErr -match 'SetValueInvocationException|cannot be found on this object') {
            throw "doctor.ps1 crashed updating incomplete config.json (OPS-P1-01): $($r.StdErr)"
        }
        Assert-True ($r.ExitCode -eq 0 -or $r.ExitCode -eq 1) ("doctor.ps1 exited unexpectedly ($($r.ExitCode)): $($r.StdErr)")

        $updated = (Get-Content -LiteralPath (Join-Path $repairDir "config.json") -Raw -Encoding UTF8) | ConvertFrom-Json
        Assert-Equal $true ([bool]$updated.proxy.enabled) "Updated proxy.enabled must be true"
        Assert-Equal "127.0.0.1" ([string]$updated.proxy.host) "Updated proxy.host must be 127.0.0.1"
        Assert-Equal 18888 ([int]$updated.proxy.port) "Updated proxy.port must be 18888"
        Assert-Equal "http" ([string]$updated.proxy.type) "Updated proxy.type must be http"

        $bakDir = Join-Path $repairDir "config-backups"
        Assert-True ((Test-Path -LiteralPath $bakDir) -and (@(Get-ChildItem -LiteralPath $bakDir -File).Count -ge 1)) "Expected backup of original incomplete config.json"
    }

    Invoke-ScriptTest -Name "Test-DoctorProtocolAliasNormalization" -Body {
        $doctorPath = Join-Path $script:RepoRoot "scripts\doctor.ps1"
        $codexSandbox = Join-Path $script:TempRoot "doc-alias-codex"
        New-Item -ItemType Directory -Path $codexSandbox -Force | Out-Null

        foreach ($aliasCase in @(
            @{ Alias = "socks5h"; Port = 19991 },
            @{ Alias = "socks";   Port = 19992 },
            @{ Alias = "https";   Port = 19993 },
            @{ Alias = "HTTP";    Port = 19994 }
        )) {
            $dir = Join-Path $script:TempRoot ("doc-alias-" + $aliasCase.Alias)
            New-Item -ItemType Directory -Path $dir -Force | Out-Null
            $cfg = '{"version":1,"proxy":{"enabled":true,"type":"' + $aliasCase.Alias + '","host":"127.0.0.1","port":' + $aliasCase.Port + '}}'
            [System.IO.File]::WriteAllText((Join-Path $dir "config.json"), $cfg, (New-Object System.Text.UTF8Encoding($false)))

            $r = Invoke-ExternalPsFile -FilePath $doctorPath `
                -Arguments @("-Action", "Inspect", "-Lite", "-InstallDir", $dir, "-Json") `
                -EnvOverrides @{ "CODEX_HOME" = $codexSandbox }

            if ($r.StdErr -match 'ParameterValidationException|ValidateSet|ProxyTypeName') {
                throw "doctor.ps1 failed to normalize proxy.type='$($aliasCase.Alias)' (OPS-P1-02): $($r.StdErr)"
            }
            $trimmed = $r.StdOut.Trim()
            Assert-True ($trimmed.StartsWith("{")) ("Expected valid JSON output for proxy.type='$($aliasCase.Alias)', stderr=$($r.StdErr)")
            $parsed = $trimmed | ConvertFrom-Json
            Assert-True ($parsed.Checks.Count -ge 5) "Expected checks in JSON output for alias $($aliasCase.Alias)"
        }
    }

    Invoke-ScriptTest -Name "Test-DoctorLiteModeZeroSideEffects" -Body {
        $doctorPath = Join-Path $script:RepoRoot "scripts\doctor.ps1"
        $liteDir = Join-Path $script:TempRoot "doc-lite-sandbox"
        $codexSandbox = Join-Path $script:TempRoot "doc-lite-codex"
        New-Item -ItemType Directory -Path $liteDir -Force | Out-Null
        New-Item -ItemType Directory -Path $codexSandbox -Force | Out-Null

        $tomlPath = Join-Path $codexSandbox "config.toml"
        $origToml = "[demo]`r`nkey = `"val`"`r`n"
        [System.IO.File]::WriteAllText($tomlPath, $origToml, (New-Object System.Text.UTF8Encoding($false)))

        $envNames = @("HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "NO_PROXY", "NODE_USE_ENV_PROXY")
        $beforeEnv = @{}
        foreach ($en in $envNames) { $beforeEnv[$en] = [System.Environment]::GetEnvironmentVariable($en, "User") }

        $desktopLnk = ""
        $lnkExistedBefore = $false
        $lnkTimeBefore = $null
        try {
            $desktopDir = [System.Environment]::GetFolderPath("Desktop")
            if ([string]::IsNullOrWhiteSpace($desktopDir) -and $env:USERPROFILE) {
                $candidateDesktop = Join-Path $env:USERPROFILE "Desktop"
                if (Test-Path -LiteralPath $candidateDesktop -PathType Container -ErrorAction SilentlyContinue) {
                    $desktopDir = $candidateDesktop
                }
            }
            if (-not [string]::IsNullOrWhiteSpace($desktopDir)) {
                $desktopLnk = Join-Path $desktopDir "ChatGPT (代理).lnk"
                $lnkExistedBefore = Test-Path -LiteralPath $desktopLnk -PathType Leaf -ErrorAction SilentlyContinue
                if ($lnkExistedBefore) {
                    $lnkTimeBefore = (Get-Item -LiteralPath $desktopLnk -ErrorAction Stop).LastWriteTimeUtc
                }
            }
        } catch {
            $desktopLnk = ""
        }

        $r = Invoke-ExternalPsFile -FilePath $doctorPath `
            -Arguments @("-Action", "Setup", "-Lite", "-InstallDir", $liteDir, "-ProxyPort", "7897", "-Yes") `
            -EnvOverrides @{ "CODEX_HOME" = $codexSandbox }

        Assert-True ($r.ExitCode -eq 0 -or $r.ExitCode -eq 1) ("doctor Setup -Lite failed: $($r.StdErr)")
        Assert-True (Test-Path -LiteralPath (Join-Path $liteDir "config.json")) "Lite Setup should create config.json in InstallDir"

        $afterToml = [System.IO.File]::ReadAllText($tomlPath, [System.Text.Encoding]::UTF8)
        Assert-Equal $origToml $afterToml "Lite mode must NOT modify Codex config.toml"

        foreach ($en in $envNames) {
            Assert-Equal $beforeEnv[$en] ([System.Environment]::GetEnvironmentVariable($en, "User")) "Lite mode must NOT alter User env $en"
        }

        if ($desktopLnk) {
            $lnkExistsAfter = Test-Path -LiteralPath $desktopLnk -PathType Leaf
            if (-not $lnkExistedBefore) {
                Assert-True (-not $lnkExistsAfter) "Lite mode must NOT create Desktop shortcut"
            } else {
                Assert-Equal $lnkTimeBefore ((Get-Item -LiteralPath $desktopLnk).LastWriteTimeUtc) "Lite mode must NOT overwrite Desktop shortcut"
            }
        }
    }

    Invoke-ScriptTest -Name "Test-DoctorCodexTomlHelpersInSandbox" -Body {
        $doctorPath = Join-Path $script:RepoRoot "scripts\doctor.ps1"
        $tomlDir = Join-Path $script:TempRoot "doc-toml-unit"
        New-Item -ItemType Directory -Path $tomlDir -Force | Out-Null
        $tomlPath = Join-Path $tomlDir "config.toml"

        $code = @"
`$ErrorActionPreference = 'Stop'
. '$($doctorPath.Replace("'", "''"))' -NoRun
`$p = '$($tomlPath.Replace("'", "''"))'

# 1. Missing file inspect -> not compliant
`$i1 = Inspect-CodexConfigToml -CustomPath `$p
if (`$i1.Exists -or `$i1.WasCompliant) { throw 'Expected missing file' }

# 2. Repair creates without BOM
`$a1 = Repair-CodexConfigToml -CustomPath `$p
if (`$a1 -ne 'created') { throw "Expected created, got `$a1" }
`$b1 = [System.IO.File]::ReadAllBytes(`$p)
if (`$b1.Length -ge 3 -and `$b1[0] -eq 0xEF -and `$b1[1] -eq 0xBB -and `$b1[2] -eq 0xBF) { throw 'Created TOML has BOM!' }

# 3. BOM + false -> updated and BOM stripped
[System.IO.File]::WriteAllText(`$p, "respect_system_proxy = false`r`n[sec]`r`na = 1`r`n", (New-Object System.Text.UTF8Encoding(`$true)))
`$i2 = Inspect-CodexConfigToml -CustomPath `$p
if (`$i2.WasCompliant -or -not `$i2.HasBom) { throw 'Expected HasBom and non-compliant' }
`$a2 = Repair-CodexConfigToml -CustomPath `$p
if (`$a2 -ne 'updated') { throw "Expected updated, got `$a2" }
`$b2 = [System.IO.File]::ReadAllBytes(`$p)
if (`$b2.Length -ge 3 -and `$b2[0] -eq 0xEF -and `$b2[1] -eq 0xBB -and `$b2[2] -eq 0xBF) { throw 'BOM was not stripped!' }

# 4. Section only -> inserted before [section]
[System.IO.File]::WriteAllText(`$p, "[sec]`r`na = 1`r`n", (New-Object System.Text.UTF8Encoding(`$false)))
`$a3 = Repair-CodexConfigToml -CustomPath `$p
if (`$a3 -ne 'inserted') { throw "Expected inserted, got `$a3" }
`$txt = [System.IO.File]::ReadAllText(`$p, [System.Text.Encoding]::UTF8)
if (`$txt.IndexOf('respect_system_proxy = true') -gt `$txt.IndexOf('[sec]')) { throw 'Inserted after [sec]!' }
`$i3 = Inspect-CodexConfigToml -CustomPath `$p
if (-not `$i3.WasCompliant) { throw 'Expected compliant after insert' }
Write-Output 'TOML_HELPERS_OK'
"@
        $res = Invoke-ChildPs -Code $code
        Assert-Equal 0 $res.ExitCode ("Doctor TOML helper test failed: $($res.StdErr) $($res.StdOut)")
        Assert-True ($res.StdOut -match 'TOML_HELPERS_OK') "Expected TOML_HELPERS_OK"
    }

    Invoke-ScriptTest -Name "Test-SingleElementProxyArrayPS51Safety" -Body {
        $doctorPath = Join-Path $script:RepoRoot "scripts\doctor.ps1"
        $installerPath = Join-Path $script:RepoRoot "scripts\install-online.ps1"
        $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
        $listener.Start()
        $testPort = ([System.Net.IPEndPoint]$listener.LocalEndpoint).Port
        try {
            $code = @"
`$ErrorActionPreference = 'Stop'
. '$($doctorPath.Replace("'", "''"))' -NoRun
`$openEmpty = @(Get-OpenLocalPorts -CandidatePorts @())
if (`$openEmpty.Count -ne 0) { throw "Expected 0 open ports, got `$(`$openEmpty.Count)" }
`$openOne = @(Get-OpenLocalPorts -CandidatePorts @($testPort))
if (`$openOne.Count -ne 1 -or `$openOne[0] -ne $testPort) { throw "Expected single port $testPort, got count=`$(`$openOne.Count)" }

# Verify 1-element PSCustomObject array inside if/else wrapped in @(...) preserves Count=1
`$singleCli = [pscustomobject]@{ DetectedProxies = @([pscustomobject]@{ Host = '127.0.0.1'; Port = $testPort; ProtocolGuess = 'mixed' }) }
`$dp = @(if (`$singleCli -and `$singleCli.DetectedProxies) { `$singleCli.DetectedProxies } else { @() })
if (`$dp.Count -ne 1 -or `$dp[0].Port -ne $testPort) { throw "Expected dp.Count=1, got `$(`$dp.Count)" }

. '$($installerPath.Replace("'", "''"))' -NoRun
`$instOpen = @(Get-OpenLocalPorts -CandidatePorts @($testPort))
if (`$instOpen.Count -ne 1 -or `$instOpen[0] -ne $testPort) { throw "Installer Get-OpenLocalPorts mismatch" }
`$routes = @(Get-DownloadRoutes)
if (`$routes.Count -lt 2 -or (`$routes[0] -is [System.Array])) { throw "Get-DownloadRoutes returned nested array" }
Write-Output 'PS51_ARRAY_OK'
"@
            $res = Invoke-ChildPs -Code $code
            Assert-Equal 0 $res.ExitCode ("PS 5.1 array safety test failed: $($res.StdErr) $($res.StdOut)")
            Assert-True ($res.StdOut -match 'PS51_ARRAY_OK') "Expected PS51_ARRAY_OK"
        } finally {
            try { $listener.Stop() } catch { }
        }
    }

    Invoke-ScriptTest -Name "Test-BuildScriptHelpAndGateChecks" -Body {
        $buildPs1 = Join-Path $script:RepoRoot "build.ps1"
        $rHelp = Invoke-ExternalPsFile -FilePath $buildPs1 -Arguments @("-Help")
        Assert-Equal 0 $rHelp.ExitCode ("build.ps1 -Help failed: $($rHelp.StdErr)")
        Assert-True ($rHelp.StdOut -match 'ChatGPT-proxy') "build.ps1 -Help missing title"

        # Check whether App/Cli/Lite/HTML already exist
        $hasAllSources = (
            (Test-Path -LiteralPath (Join-Path $script:RepoRoot "src\App")) -and
            (Test-Path -LiteralPath (Join-Path $script:RepoRoot "src\Cli")) -and
            (Test-Path -LiteralPath (Join-Path $script:RepoRoot "src\Lite")) -and
            (Test-Path -LiteralPath (Join-Path $script:RepoRoot "resources\config-web\index.html"))
        )
        if (-not $hasAllSources) {
            # Verify build.ps1 fails fast with missing-files error instead of silently skipping
            $sandboxOut = Join-Path $script:TempRoot "build-gate-out"
            $rGate = Invoke-ExternalPsFile -FilePath $buildPs1 -Arguments @("-OutputDir", $sandboxOut)
            Assert-True ($rGate.ExitCode -ne 0) "build.ps1 must fail fast when App/Cli/Lite sources are missing"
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
    Write-Host "Failed script tests:" -ForegroundColor Red
    foreach ($f in $script:Failures) {
        Write-Host ("  - {0}" -f $f) -ForegroundColor Red
    }
    exit 1
}
exit 0
