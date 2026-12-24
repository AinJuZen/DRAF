# 严父 DRAF · 标准构建脚本（.NET Framework 4 csc.exe，零依赖）
# 用法:
#   powershell -ExecutionPolicy Bypass -File scripts\build.ps1
#   powershell -ExecutionPolicy Bypass -File scripts\build.ps1 -Out C:\tmp\DRAF_test.exe
param(
    [string]$Out = '',
    [string]$SrcDir = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $SrcDir) { $SrcDir = Join-Path $root 'src' }
if (-not $Out) { $Out = Join-Path $root 'dist\DRAF.exe' }

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path -LiteralPath $csc)) { throw 'csc.exe not found (.NET Framework 4.x required)' }

$csFiles = @(Get-ChildItem -LiteralPath $SrcDir -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
if ($csFiles.Count -eq 0) { throw "no .cs under $SrcDir" }
$icon = Join-Path $SrcDir 'yanfu_fixed.ico'
$manifest = Join-Path $SrcDir 'app.manifest'
$aiMap = Join-Path $SrcDir 'AI_MAP.md'
foreach ($f in @($icon, $manifest, $aiMap)) { if (-not (Test-Path -LiteralPath $f)) { throw "missing $f" } }

$outDir = Split-Path -Parent $Out
if ($outDir -and -not (Test-Path -LiteralPath $outDir)) { New-Item -ItemType Directory -Force -Path $outDir | Out-Null }

$argsList = @(
    '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001',
    "/out:$Out",
    "/win32icon:$icon",
    "/win32manifest:$manifest",
    "/resource:$aiMap,DRAF.AI_MAP.md",
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll'
) + $csFiles

& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw ("csc exit=" + $LASTEXITCODE) }

$fi = Get-Item -LiteralPath $Out
$hash = (Get-FileHash -LiteralPath $Out -Algorithm SHA256).Hash
$ver = $fi.VersionInfo.FileVersion
Write-Host ("BUILD OK: {0} | {1} B | FileVersion={2} | SHA256={3}" -f $fi.FullName, $fi.Length, $ver, $hash)