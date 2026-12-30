<#
.SYNOPSIS
    ChatGPT-proxy Windows 构建与测试脚本（严格兼容 Windows PowerShell 5.1 与 PowerShell 7）。

.DESCRIPTION
    使用系统内置 .NET Framework 4.8 C# 5 编译器 (csc.exe) 编译全量或精简版产物，
    并在启用 -RunTests 时编译并执行 C# 单元测试及 PowerShell 测试脚本。

.PARAMETER Lite
    仅编译 Lite 精简版产物至 output-lite\（或 -OutputDir 指定目录）。
    未指定 -Lite 时执行全量构建，同时生成 Full (output\) 与 Lite (output-lite\)。

.PARAMETER RunTests
    编译并运行 tests\RunTests.cs，并执行 tests\test-scripts.ps1 与 tests\test-e2e.ps1。

.PARAMETER Clean
    构建前清理中间目录 bin\ 及对应输出目录。

.PARAMETER OutputDir
    自定义主输出目录（默认 Full 为 .\output，Lite 为 .\output-lite）。

.PARAMETER Version
    覆盖构建版本号（如 1.1.3 或 v1.1.3，默认读取脚本内 $DefaultVersion）。

.PARAMETER Help
    显示帮助信息并退出。
#>
[CmdletBinding()]
param(
    [switch]$Lite,
    [switch]$RunTests,
    [switch]$Clean,
    [string]$OutputDir = "",
    [string]$Version = "",
    [switch]$Help
)

$ErrorActionPreference = "Stop"

# 由 release.yml 自动同步的版本号锚点（请勿更改变量名与格式）
$DefaultVersion = "1.1.3"

if ($Help) {
    Write-Host @"
ChatGPT-proxy 构建脚本

用法:
  .\build.ps1 [-Clean] [-RunTests] [-Lite] [-OutputDir <dir>] [-Version <ver>] [-Help]

参数说明:
  -Lite             仅构建 Lite 精简版 (output-lite\ChatGPTProxyLite.exe)
                    默认不加 -Lite 时全量构建 Full (output\) 与 Lite (output-lite\)
  -RunTests         编译并运行 tests\RunTests.cs 与 tests\*.ps1 测试脚本
  -Clean            构建前清理 bin\ 及目标输出目录
  -OutputDir <dir>  指定输出目录（全量构建时 Lite 目录为 <OutputDir>-lite）
  -Version <ver>    指定版本号，例如 1.1.3 或 v1.1.3（默认 $DefaultVersion）
  -Help             显示本帮助信息

示例:
  .\build.ps1 -Clean -RunTests
  .\build.ps1 -Lite -Clean
"@
    exit 0
}

$script:RepoRoot = $PSScriptRoot
$script:Utf8Bom = New-Object System.Text.UTF8Encoding($true)
$script:Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = $DefaultVersion
}

$normalizedVersion = $Version.Trim()
if ($normalizedVersion.StartsWith("v", [System.StringComparison]::OrdinalIgnoreCase)) {
    $normalizedVersion = $normalizedVersion.Substring(1)
}
if ($normalizedVersion -notmatch '^(\d+)\.(\d+)(?:\.(\d+))?(?:\.(\d+))?(?:[-+].*)?$') {
    throw "版本号格式无效: '$Version'（期望如 1.0.0 或 v1.0.0）"
}
$verMajor = [int]$Matches[1]
$verMinor = [int]$Matches[2]
$verBuild = if ($Matches[3]) { [int]$Matches[3] } else { 0 }
$verRev = if ($Matches[4]) { [int]$Matches[4] } else { 0 }
$script:NumericVersion = "$verMajor.$verMinor.$verBuild.$verRev"
$script:DisplayVersion = $normalizedVersion

function Write-BuildStep {
    param([string]$Message)
    Write-Host "[build] $Message" -ForegroundColor Cyan
}

function Write-BuildOk {
    param([string]$Message)
    Write-Host "[ok]    $Message" -ForegroundColor Green
}

function Find-CscCompiler {
    $candidates = @()
    if ($env:WINDIR) {
        $candidates += (Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe")
        $candidates += (Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe")
    }
    $candidates += "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate -PathType Leaf)) {
            return $candidate
        }
    }
    throw "未找到 .NET Framework 4.8 C# 5 编译器 (csc.exe)。请确认系统已安装 .NET Framework 4.x。"
}

function Get-CSharpFiles {
    param(
        [Parameter(Mandatory = $true)][string]$Directory,
        [Parameter(Mandatory = $true)][string]$Label
    )
    if (-not (Test-Path -LiteralPath $Directory -PathType Container)) {
        return @()
    }
    $files = @(Get-ChildItem -LiteralPath $Directory -Filter "*.cs" -Recurse -File | Sort-Object FullName)
    return @($files)
}

function Assert-RequiredPaths {
    param(
        [AllowEmptyCollection()]
        [AllowNull()]
        [string[]]$MissingItems = @(),
        [Parameter(Mandatory = $true)][string]$Context
    )
    if ($MissingItems -and $MissingItems.Count -gt 0) {
        $list = ($MissingItems | ForEach-Object { "  - $_" }) -join [Environment]::NewLine
        throw "${Context}失败，缺少必需源文件或资源（请确认对应模块已完成提交，脚本不会静默跳过）：$([Environment]::NewLine)$list"
    }
}

function Invoke-CscCompile {
    param(
        [Parameter(Mandatory = $true)][string]$CscPath,
        [Parameter(Mandatory = $true)][ValidateSet("exe", "winexe", "library")][string]$Target,
        [Parameter(Mandatory = $true)][string]$OutFile,
        [Parameter(Mandatory = $true)][string[]]$SourceFiles,
        [Parameter(Mandatory = $true)][string[]]$References,
        [switch]$DebugBuild
    )
    $outParent = Split-Path -Parent $OutFile
    if (-not (Test-Path -LiteralPath $outParent -PathType Container)) {
        New-Item -ItemType Directory -Path $outParent -Force | Out-Null
    }

    $argsList = New-Object System.Collections.Generic.List[string]
    $argsList.Add("-nologo")
    $argsList.Add("-utf8output")
    $argsList.Add("-codepage:65001")
    $argsList.Add("-platform:x64")
    $argsList.Add("-warn:4")
    $argsList.Add("-warnaserror+")
    $argsList.Add("-target:$Target")
    if ($DebugBuild) {
        $argsList.Add("-debug+")
    } else {
        $argsList.Add("-optimize+")
        $argsList.Add("-debug:pdbonly")
    }
    $argsList.Add("-out:$OutFile")
    foreach ($ref in $References) {
        $argsList.Add("-reference:$ref")
    }
    foreach ($src in $SourceFiles) {
        $argsList.Add($src)
    }

    $output = & $CscPath @argsList 2>&1
    $exitCode = $LASTEXITCODE
    if ($output) {
        foreach ($line in $output) {
            Write-Host "  $line"
        }
    }
    if ($exitCode -ne 0) {
        throw "csc.exe 编译失败 (退出码 $exitCode): $OutFile"
    }
    if (-not (Test-Path -LiteralPath $OutFile -PathType Leaf)) {
        throw "csc.exe 返回成功但未生成产物: $OutFile"
    }
}

function Write-DefaultConfigExample {
    param([Parameter(Mandatory = $true)][string]$DestinationPath)

    $repoExample = Join-Path $script:RepoRoot "resources\config.example.json"
    if (Test-Path -LiteralPath $repoExample -PathType Leaf) {
        Copy-Item -LiteralPath $repoExample -Destination $DestinationPath -Force
        return
    }

    $json = @"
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
"@
    $normalizedJson = ($json -replace "`r`n", "`n") -replace "`n", "`r`n"
    [System.IO.File]::WriteAllText($DestinationPath, $normalizedJson, $script:Utf8NoBom)
}

function Write-AssemblyVersionFile {
    param([Parameter(Mandatory = $true)][string]$Path)
    $parent = Split-Path -Parent $Path
    if (-not (Test-Path -LiteralPath $parent -PathType Container)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }
    $escapedDisplay = $script:DisplayVersion.Replace('"', '\"')
    $code = @"
using System.Reflection;

[assembly: AssemblyTitle("ChatGPT-proxy")]
[assembly: AssemblyProduct("ChatGPT-proxy")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Txk1001")]
[assembly: AssemblyVersion("$($script:NumericVersion)")]
[assembly: AssemblyFileVersion("$($script:NumericVersion)")]
[assembly: AssemblyInformationalVersion("$escapedDisplay")]
"@
    [System.IO.File]::WriteAllText($Path, $code, $script:Utf8Bom)
}

function Copy-CommonOutputAssets {
    param(
        [Parameter(Mandatory = $true)][string]$TargetDir,
        [switch]$IncludeFullScripts
    )
    $webIndex = Join-Path $script:RepoRoot "resources\config-web\index.html"
    $doctorPs1 = Join-Path $script:RepoRoot "scripts\doctor.ps1"
    $doctorBat = Join-Path $script:RepoRoot "scripts\doctor.bat"
    $setupBat = Join-Path $script:RepoRoot "scripts\setup.bat"

    Copy-Item -LiteralPath $webIndex -Destination (Join-Path $TargetDir "START-HERE.html") -Force
    Copy-Item -LiteralPath $doctorPs1 -Destination (Join-Path $TargetDir "doctor.ps1") -Force
    Copy-Item -LiteralPath $doctorBat -Destination (Join-Path $TargetDir "doctor.bat") -Force
    if ($IncludeFullScripts) {
        Copy-Item -LiteralPath $setupBat -Destination (Join-Path $TargetDir "setup.bat") -Force
    }
    Write-DefaultConfigExample -DestinationPath (Join-Path $TargetDir "config.example.json")
}

function Test-UsesWinForms {
    param([Parameter(Mandatory = $true)][object[]]$Files)
    foreach ($f in $Files) {
        $text = Get-Content -LiteralPath $f.FullName -Raw -Encoding UTF8
        if ($text -match 'System\.Windows\.Forms') {
            return $true
        }
    }
    return $false
}

function Invoke-PowerShellScript {
    param(
        [Parameter(Mandatory = $true)][string]$ScriptPath,
        [string[]]$ExtraArgs = @()
    )
    $hostExe = [System.Diagnostics.Process]::GetCurrentProcess().MainModule.FileName
    if ([string]::IsNullOrWhiteSpace($hostExe) -or -not (Test-Path -LiteralPath $hostExe -PathType Leaf)) {
        $hostExe = "powershell.exe"
    }
    $invokeArgs = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $ScriptPath) + $ExtraArgs
    & $hostExe @invokeArgs
    if ($LASTEXITCODE -ne 0) {
        throw "PowerShell 测试脚本执行失败 (退出码 $LASTEXITCODE): $ScriptPath"
    }
}

# ---------------------------------------------------------------------------
# 主构建流程
# ---------------------------------------------------------------------------

$cscPath = Find-CscCompiler
Write-BuildStep "使用编译器: $cscPath (版本 $($script:DisplayVersion))"

$binDir = Join-Path $script:RepoRoot "bin"
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $fullOutDir = Join-Path $script:RepoRoot "output"
    $liteOutDir = Join-Path $script:RepoRoot "output-lite"
} else {
    $resolvedOut = $OutputDir
    if (-not [System.IO.Path]::IsPathRooted($resolvedOut)) {
        $resolvedOut = Join-Path $script:RepoRoot $resolvedOut
    }
    $resolvedOut = [System.IO.Path]::GetFullPath($resolvedOut).TrimEnd([char[]]@('\', '/'))
    if ($Lite) {
        $fullOutDir = ""
        $liteOutDir = $resolvedOut
    } else {
        $fullOutDir = $resolvedOut
        $liteOutDir = Join-Path (Split-Path -Parent $resolvedOut) ((Split-Path -Leaf $resolvedOut) + "-lite")
    }
}

if ($Clean) {
    Write-BuildStep "清理旧构建产物..."
    foreach ($dirToClean in @($binDir, $fullOutDir, $liteOutDir)) {
        if (-not [string]::IsNullOrWhiteSpace($dirToClean) -and (Test-Path -LiteralPath $dirToClean)) {
            Remove-Item -LiteralPath $dirToClean -Recurse -Force
        }
    }
}

# 收集源码与资源并执行严格缺失检查
$coreDir = Join-Path $script:RepoRoot "src\Core"
$appDir = Join-Path $script:RepoRoot "src\App"
$cliDir = Join-Path $script:RepoRoot "src\Cli"
$liteDir = Join-Path $script:RepoRoot "src\Lite"

$coreFiles = @(Get-CSharpFiles -Directory $coreDir -Label "Core")
$appFiles = @(Get-CSharpFiles -Directory $appDir -Label "App")
$cliFiles = @(Get-CSharpFiles -Directory $cliDir -Label "Cli")
$liteFiles = @(Get-CSharpFiles -Directory $liteDir -Label "Lite")

$missing = New-Object System.Collections.Generic.List[string]
if (@($coreFiles).Count -eq 0) { $missing.Add("src\Core\*.cs") }
if (-not $Lite) {
    if (@($appFiles).Count -eq 0) { $missing.Add("src\App\*.cs") }
    if (@($cliFiles).Count -eq 0) { $missing.Add("src\Cli\*.cs") }
}
if (@($liteFiles).Count -eq 0) { $missing.Add("src\Lite\*.cs") }

$requiredCommonAssets = @(
    "resources\config-web\index.html",
    "scripts\doctor.ps1",
    "scripts\doctor.bat"
)
if (-not $Lite) {
    $requiredCommonAssets += "scripts\setup.bat"
}
foreach ($relAsset in $requiredCommonAssets) {
    $absAsset = Join-Path $script:RepoRoot $relAsset
    if (-not (Test-Path -LiteralPath $absAsset -PathType Leaf)) {
        $missing.Add($relAsset)
    }
}
Assert-RequiredPaths -MissingItems $missing.ToArray() -Context "前置检查"

$asmInfoPath = Join-Path $binDir "AssemblyInfo.g.cs"
Write-AssemblyVersionFile -Path $asmInfoPath

$coreRefs = @(
    "System.dll",
    "System.Core.dll",
    "System.Net.Http.dll",
    "System.Web.Extensions.dll",
    "System.Management.dll",
    "System.Xml.dll"
)
$uiRefs = $coreRefs + @("System.Drawing.dll", "System.Windows.Forms.dll")

# 架构门禁：验证 src\Core 不依赖 WinForms / Drawing / PresentationFramework
Write-BuildStep "校验 src\Core 无 UI 依赖编译门禁..."
$coreSrcPaths = @($coreFiles | ForEach-Object { $_.FullName })
$gateDll = Join-Path $binDir "ChatGptProxy.Core.Gate.dll"
Invoke-CscCompile -CscPath $cscPath -Target "library" -OutFile $gateDll `
    -SourceFiles ($coreSrcPaths + @($asmInfoPath)) -References $coreRefs
Write-BuildOk "src\Core 独立编译门禁通过"

# Full 构建
if (-not $Lite) {
    New-Item -ItemType Directory -Path $fullOutDir -Force | Out-Null

    Write-BuildStep "编译 Full GUI (ChatGPTProxy.exe)..."
    $appSrcPaths = @($appFiles | ForEach-Object { $_.FullName })
    Invoke-CscCompile -CscPath $cscPath -Target "winexe" `
        -OutFile (Join-Path $fullOutDir "ChatGPTProxy.exe") `
        -SourceFiles ($coreSrcPaths + $appSrcPaths + @($asmInfoPath)) `
        -References $uiRefs

    Write-BuildStep "编译 Full CLI (ChatGPTProxyCli.exe)..."
    $cliSrcPaths = @($cliFiles | ForEach-Object { $_.FullName })
    Invoke-CscCompile -CscPath $cscPath -Target "exe" `
        -OutFile (Join-Path $fullOutDir "ChatGPTProxyCli.exe") `
        -SourceFiles ($coreSrcPaths + $cliSrcPaths + @($asmInfoPath)) `
        -References $coreRefs

    Copy-CommonOutputAssets -TargetDir $fullOutDir -IncludeFullScripts
    Write-BuildOk "Full 版构建完成 -> $fullOutDir"
}

# Lite 构建（-Lite 或全量构建时均生成）
New-Item -ItemType Directory -Path $liteOutDir -Force | Out-Null
Write-BuildStep "编译 Lite 启动器 (ChatGPTProxyLite.exe)..."
$liteSrcPaths = @($liteFiles | ForEach-Object { $_.FullName })
$liteUsesWinForms = Test-UsesWinForms -Files $liteFiles
$liteTarget = if ($liteUsesWinForms) { "winexe" } else { "exe" }
$liteRefs = if ($liteUsesWinForms) { $uiRefs } else { $coreRefs }
Invoke-CscCompile -CscPath $cscPath -Target $liteTarget `
    -OutFile (Join-Path $liteOutDir "ChatGPTProxyLite.exe") `
    -SourceFiles ($coreSrcPaths + $liteSrcPaths + @($asmInfoPath)) `
    -References $liteRefs

Copy-CommonOutputAssets -TargetDir $liteOutDir
Write-BuildOk "Lite 版构建完成 -> $liteOutDir"

# 运行测试
if ($RunTests) {
    Write-BuildStep "检查测试套件..."
    $runTestsCs = Join-Path $script:RepoRoot "tests\RunTests.cs"
    $testScriptsPs1 = Join-Path $script:RepoRoot "tests\test-scripts.ps1"
    $testE2ePs1 = Join-Path $script:RepoRoot "tests\test-e2e.ps1"

    $missingTests = New-Object System.Collections.Generic.List[string]
    if (-not (Test-Path -LiteralPath $runTestsCs -PathType Leaf)) { $missingTests.Add("tests\RunTests.cs") }
    if (-not (Test-Path -LiteralPath $testScriptsPs1 -PathType Leaf)) { $missingTests.Add("tests\test-scripts.ps1") }
    if (-not (Test-Path -LiteralPath $testE2ePs1 -PathType Leaf)) { $missingTests.Add("tests\test-e2e.ps1") }
    Assert-RequiredPaths -MissingItems $missingTests.ToArray() -Context "测试检查"

    Write-BuildStep "编译并运行 C# 测试 (tests\RunTests.cs)..."
    $runTestsExe = Join-Path $binDir "RunTests.exe"
    $testCsFiles = @($runTestsCs)
    $extraTestCs = @(Get-ChildItem -LiteralPath (Join-Path $script:RepoRoot "tests") -Filter "*.cs" -File |
        Where-Object { $_.FullName -ne $runTestsCs } | Sort-Object FullName | ForEach-Object { $_.FullName })
    $testCsFiles += $extraTestCs

    # 若存在 WebUI 服务端与静态资源文件（严格零 WinForms/Drawing 依赖），一并纳入 RunTests.exe 以支持无头 API/鉴权/热更新测试
    $webUiTestSources = @()
    foreach ($relWebUiSrc in @("src\App\LocalWebUiServer.cs", "src\App\ConsoleAssets.cs")) {
        $absWebUiSrc = Join-Path $script:RepoRoot $relWebUiSrc
        if (Test-Path -LiteralPath $absWebUiSrc -PathType Leaf) {
            $webUiTestSources += $absWebUiSrc
        }
    }

    $testRefs = $coreRefs
    $testUsesWinForms = Test-UsesWinForms -Files @(Get-Item -LiteralPath $runTestsCs)
    if ($testUsesWinForms) { $testRefs = $uiRefs }

    Invoke-CscCompile -CscPath $cscPath -Target "exe" -OutFile $runTestsExe `
        -SourceFiles ($coreSrcPaths + $webUiTestSources + $testCsFiles + @($asmInfoPath)) `
        -References $testRefs -DebugBuild

    & $runTestsExe
    if ($LASTEXITCODE -ne 0) {
        throw "C# 单元测试失败 (退出码 $LASTEXITCODE)"
    }
    Write-BuildOk "C# 单元测试通过"

    Write-BuildStep "运行 PowerShell 脚本测试 (tests\test-scripts.ps1)..."
    Invoke-PowerShellScript -ScriptPath $testScriptsPs1
    Write-BuildOk "PowerShell 脚本测试通过"

    Write-BuildStep "运行端到端验证测试 (tests\test-e2e.ps1)..."
    $e2eArgs = @()
    if ($Lite) {
        $cmdMeta = Get-Command $testE2ePs1 -ErrorAction SilentlyContinue
        if ($cmdMeta -and $cmdMeta.Parameters.ContainsKey("Lite")) {
            $e2eArgs += "-Lite"
        }
    }
    Invoke-PowerShellScript -ScriptPath $testE2ePs1 -ExtraArgs $e2eArgs
    Write-BuildOk "端到端验证测试通过"
}

Write-BuildOk "全部任务完成。"
