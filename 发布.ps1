# 发布 PCL-CE-SKY 单文件成品
# 用法：在 PCL-CE-SKY 目录执行  powershell -ExecutionPolicy Bypass -File .\发布.ps1
#      需要指定输出目录时： -Out "D:\某个目录"

param(
    [string]$Out = ""
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

if ([string]::IsNullOrWhiteSpace($Out)) {
    $Out = Join-Path (Split-Path -Parent $root) "PCL-CE-SKY 编译成品（Windows 版）"
}

$dotnet = Join-Path $env:USERPROFILE ".dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }

$tmp = Join-Path $env:TEMP ("PCL-CE-SKY-publish-" + [Guid]::NewGuid().ToString("N"))

Write-Host "== 构建 Release ==" -ForegroundColor Cyan
& $dotnet build "PCL Community Edition.slnx" -c Release
if ($LASTEXITCODE -ne 0) { throw "构建失败" }

Write-Host "== 发布单文件 ==" -ForegroundColor Cyan
& $dotnet publish "PCL.Launcher\PCL.Launcher.csproj" -c Release -r win-x64 -p:Platform=x64 `
    --no-self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $tmp
if ($LASTEXITCODE -ne 0) { throw "发布失败" }

# 程序的 AssemblyName 仍是 PCL.Launcher（avares 资源地址依赖它），只在输出阶段改名
$exe = Join-Path $tmp "PCL.Launcher.exe"
if (-not (Test-Path $exe)) { throw "未找到发布产物 PCL.Launcher.exe" }

if (-not (Test-Path $Out)) { New-Item -ItemType Directory -Path $Out | Out-Null }

$target = Join-Path $Out "PCL-CE-SKY.exe"
try {
    Copy-Item $exe $target -Force
} catch {
    Write-Host "无法覆盖 $target：启动器可能正在运行，请关闭后重试。" -ForegroundColor Yellow
    Write-Host "新产物保留在：$tmp" -ForegroundColor Yellow
    throw
}

foreach ($file in @("LICENSE", "LICENCE.PCL.Launcher.Core")) {
    $src = Join-Path $tmp $file
    if (Test-Path $src) { Copy-Item $src $Out -Force }
}

# 清掉旧命名遗留的 exe，保证成品目录只有一个启动器
$legacy = Join-Path $Out "PCL.Launcher.exe"
if (Test-Path $legacy) {
    try { Remove-Item $legacy -Force } catch { Write-Host "旧文件 PCL.Launcher.exe 被占用，未删除" -ForegroundColor Yellow }
}

Remove-Item $tmp -Recurse -Force

Get-ChildItem $Out -File |
    Select-Object Name, @{ n = "MB"; e = { [math]::Round($_.Length / 1MB, 2) } }, LastWriteTime |
    Format-Table -AutoSize
