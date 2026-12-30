<#
.SYNOPSIS
    ChatGPT-proxy Release 资产打包与 SHA256SUMS.txt 生成脚本（兼容 Windows PowerShell 5.1）。

.DESCRIPTION
    从 output\ 与 output-lite\ 打包生成以下发布资产至 dist\（或 -DestinationDir）：
      - ChatGPT-proxy-v<ver>-win-x64.zip
      - ChatGPT-proxy-v<ver>-lite-win-x64.zip
      - ChatGPT-proxy-v<ver>-portable-cli-x64.zip
      - SHA256SUMS.txt（小写 SHA256 + 两个空格 + 文件名）
#>
[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$OutputDir = "",
    [string]$LiteOutputDir = "",
    [string]$DestinationDir = ""
)

$ErrorActionPreference = "Stop"

$script:RepoRoot = Split-Path -Parent $PSScriptRoot
$script:Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

function Resolve-PackageVersion {
    param([string]$RequestedVersion)
    $raw = $RequestedVersion
    if ([string]::IsNullOrWhiteSpace($raw)) {
        $buildScript = Join-Path $script:RepoRoot "build.ps1"
        if (-not (Test-Path -LiteralPath $buildScript -PathType Leaf)) {
            throw "未传入 -Version 且未找到 build.ps1: $buildScript"
        }
        $match = Select-String -LiteralPath $buildScript -Pattern '^\s*\$DefaultVersion\s*=\s*"([^"]+)"'
        if (-not $match) {
            throw "无法从 build.ps1 解析 `$DefaultVersion"
        }
        $raw = $match.Matches[0].Groups[1].Value
    }
    $normalized = $raw.Trim()
    if ($normalized.StartsWith("v", [System.StringComparison]::OrdinalIgnoreCase)) {
        $normalized = $normalized.Substring(1)
    }
    if ($normalized -notmatch '^\d+\.\d+(?:\.\d+)?(?:\.\d+)?$') {
        throw "发布版本号格式无效: '$raw'（期望如 1.0.0 或 v1.0.0）"
    }
    return $normalized
}

function Assert-DirectoryFiles {
    param(
        [Parameter(Mandatory = $true)][string]$Dir,
        [Parameter(Mandatory = $true)][string[]]$RequiredFiles,
        [string[]]$ForbiddenFiles = @(),
        [Parameter(Mandatory = $true)][string]$Label
    )
    if (-not (Test-Path -LiteralPath $Dir -PathType Container)) {
        throw "$Label 目录不存在: $Dir（请先运行 build.ps1）"
    }
    foreach ($rel in $RequiredFiles) {
        $full = Join-Path $Dir $rel
        if (-not (Test-Path -LiteralPath $full -PathType Leaf)) {
            throw "$Label 缺少必需文件: $full"
        }
    }
    foreach ($rel in $ForbiddenFiles) {
        $full = Join-Path $Dir $rel
        if (Test-Path -LiteralPath $full -PathType Leaf) {
            throw "$Label 目录发现禁止混装文件: $full"
        }
    }
}

function New-ZipFromDirectory {
    param(
        [Parameter(Mandatory = $true)][string]$SourceDir,
        [Parameter(Mandatory = $true)][string]$ZipPath
    )
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    if (Test-Path -LiteralPath $ZipPath -PathType Leaf) {
        Remove-Item -LiteralPath $ZipPath -Force
    }
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $SourceDir,
        $ZipPath,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false
    )
    # 校验 ZIP 魔数 PK (0x50 0x4B)
    $fs = [System.IO.File]::OpenRead($ZipPath)
    try {
        $b1 = $fs.ReadByte()
        $b2 = $fs.ReadByte()
        if ($b1 -ne 0x50 -or $b2 -ne 0x4B) {
            throw "生成的归档文件魔数校验失败: $ZipPath"
        }
    } finally {
        $fs.Dispose()
    }
}

function Get-LowerSha256Hex {
    param([Parameter(Mandatory = $true)][string]$FilePath)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    $fs = [System.IO.File]::OpenRead($FilePath)
    try {
        $hashBytes = $sha.ComputeHash($fs)
        return ([System.BitConverter]::ToString($hashBytes)).Replace("-", "").ToLowerInvariant()
    } finally {
        $fs.Dispose()
        $sha.Dispose()
    }
}

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $script:RepoRoot "output"
}
if ([string]::IsNullOrWhiteSpace($LiteOutputDir)) {
    $LiteOutputDir = Join-Path $script:RepoRoot "output-lite"
}
if ([string]::IsNullOrWhiteSpace($DestinationDir)) {
    $DestinationDir = Join-Path $script:RepoRoot "dist"
}

$ver = Resolve-PackageVersion -RequestedVersion $Version
$tag = "v$ver"

$fullRequired = @(
    "ChatGPTProxy.exe",
    "ChatGPTProxyCli.exe",
    "START-HERE.html",
    "doctor.ps1",
    "doctor.bat",
    "setup.bat",
    "config.example.json"
)
$liteRequired = @(
    "ChatGPTProxyLite.exe",
    "START-HERE.html",
    "doctor.ps1",
    "doctor.bat",
    "config.example.json"
)

Assert-DirectoryFiles -Dir $OutputDir -RequiredFiles $fullRequired -ForbiddenFiles @("ChatGPTProxyLite.exe") -Label "Full 输出"
Assert-DirectoryFiles -Dir $LiteOutputDir -RequiredFiles $liteRequired -ForbiddenFiles @("ChatGPTProxy.exe", "ChatGPTProxyCli.exe", "setup.bat") -Label "Lite 输出"

New-Item -ItemType Directory -Path $DestinationDir -Force | Out-Null
$stagingRoot = Join-Path $DestinationDir (".staging-" + [System.Guid]::NewGuid().ToString("N"))

$fullZipName = "ChatGPT-proxy-$tag-win-x64.zip"
$liteZipName = "ChatGPT-proxy-$tag-lite-win-x64.zip"
$portableZipName = "ChatGPT-proxy-$tag-portable-cli-x64.zip"

$fullZipPath = Join-Path $DestinationDir $fullZipName
$liteZipPath = Join-Path $DestinationDir $liteZipName
$portableZipPath = Join-Path $DestinationDir $portableZipName
$sumsPath = Join-Path $DestinationDir "SHA256SUMS.txt"

try {
    # 1. Full Release 包
    $fullStage = Join-Path $stagingRoot "full"
    New-Item -ItemType Directory -Path $fullStage -Force | Out-Null
    foreach ($file in $fullRequired) {
        Copy-Item -LiteralPath (Join-Path $OutputDir $file) -Destination (Join-Path $fullStage $file) -Force
    }
    New-ZipFromDirectory -SourceDir $fullStage -ZipPath $fullZipPath
    Write-Host "[package] 生成 Full 压缩包: $fullZipPath" -ForegroundColor Green

    # 2. Lite Release 包
    $liteStage = Join-Path $stagingRoot "lite"
    New-Item -ItemType Directory -Path $liteStage -Force | Out-Null
    foreach ($file in $liteRequired) {
        Copy-Item -LiteralPath (Join-Path $LiteOutputDir $file) -Destination (Join-Path $liteStage $file) -Force
    }
    New-ZipFromDirectory -SourceDir $liteStage -ZipPath $liteZipPath
    Write-Host "[package] 生成 Lite 压缩包: $liteZipPath" -ForegroundColor Green

    # 3. Portable CLI Release 包（附带 portable.flag，使 ConfigStore 默认使用程序同级目录）
    $portableStage = Join-Path $stagingRoot "portable-cli"
    New-Item -ItemType Directory -Path $portableStage -Force | Out-Null
    foreach ($file in @("ChatGPTProxyCli.exe", "config.example.json", "START-HERE.html", "doctor.ps1", "doctor.bat")) {
        Copy-Item -LiteralPath (Join-Path $OutputDir $file) -Destination (Join-Path $portableStage $file) -Force
    }
    [System.IO.File]::WriteAllText((Join-Path $portableStage "portable.flag"), "portable=1`r`n", $script:Utf8NoBom)
    New-ZipFromDirectory -SourceDir $portableStage -ZipPath $portableZipPath
    Write-Host "[package] 生成 Portable CLI 压缩包: $portableZipPath" -ForegroundColor Green

    # 4. 生成 SHA256SUMS.txt（小写 hex + 两个空格 + 文件名）
    $assetNames = @($fullZipName, $liteZipName, $portableZipName) | Sort-Object
    $sumLines = New-Object System.Collections.Generic.List[string]
    foreach ($assetName in $assetNames) {
        $assetFull = Join-Path $DestinationDir $assetName
        $hex = Get-LowerSha256Hex -FilePath $assetFull
        $sumLines.Add("$hex  $assetName")
    }
    $sumsContent = ($sumLines.ToArray() -join "`n") + "`n"
    [System.IO.File]::WriteAllText($sumsPath, $sumsContent, $script:Utf8NoBom)
    Write-Host "[package] 生成校验清单: $sumsPath" -ForegroundColor Green
    foreach ($line in $sumLines) {
        Write-Host "  $line" -ForegroundColor DarkGray
    }
} finally {
    if (Test-Path -LiteralPath $stagingRoot) {
        Remove-Item -LiteralPath $stagingRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

[PSCustomObject]@{
    Version        = $tag
    FullZip        = $fullZipPath
    LiteZip        = $liteZipPath
    PortableCliZip = $portableZipPath
    ChecksumsFile  = $sumsPath
}
