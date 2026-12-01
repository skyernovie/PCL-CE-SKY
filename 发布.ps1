# 发布 PCL-CE-SKY 单文件成品，并生成后台发布填写表单
# 用法：在 PCL-CE-SKY 目录执行  powershell -ExecutionPolicy Bypass -File .\发布.ps1
#      需要指定输出目录时： -Out "D:\某个目录"

param(
    [string]$Out = ""
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path

function New-ReleaseForm {
    param(
        [string]$Product,
        [string]$ProductKey,
        [string]$ExePath,
        [string]$FormPath,
        [string]$ProjectRoot
    )

    $metaPath = Join-Path $ProjectRoot "PCL.Launcher\Resources\metadata.json"
    $meta = Get-Content $metaPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $base = $meta.version.base
    $suffix = $meta.version.suffix
    $version = if ([string]::IsNullOrWhiteSpace($suffix)) { $base } else { "$base-$suffix" }
    $code = [int]$meta.version.code
    $nextCode = $code + 1

    $file = Get-Item $ExePath
    $size = $file.Length
    $sizeMb = [math]::Round($size / 1MB, 2)
    $hash = (Get-FileHash -Path $ExePath -Algorithm SHA256).Hash.ToLowerInvariant()
    $name = $file.Name
    $today = Get-Date -Format "yyyy-MM-dd"
    $stamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    $homeUrl = "https://bomod.cn/$ProductKey"

    $md = @()
    $md += "# 发布填写表单 · $Product"
    $md += ""
    $md += "> 由 ``发布.ps1`` 于 $stamp 自动生成，可直接把下面各段复制到 <https://bomod.cn/admin/> 对应面板。"
    $md += "> 表单里的 versionCode 已按「当前代码内版本 + 1」给出，确认无误后照填，不要回退数字。"
    $md += ""
    $md += "## 一、后台字段"
    $md += ""
    $md += "| 字段 | 填写内容 |"
    $md += "| --- | --- |"
    $md += "| 版本号 version | ``$version`` |"
    $md += "| 版本序号 versionCode | ``$nextCode``（代码内当前为 $code） |"
    $md += "| 发布日期 publishedAt | ``$today`` |"
    $md += "| 更新日志 changelog | 见下方「二、更新日志」 |"
    $md += "| 安装包文件 | ``$name``（$sizeMb MB） |"
    $md += "| 立即发布 | 勾选 |"
    $md += ""
    $md += "## 二、更新日志（复制粘贴）"
    $md += ""
    $md += '```text'
    $md += "1. "
    $md += "2. "
    $md += '```'
    $md += ""
    $md += "## 三、待上传文件"
    $md += ""
    $md += "- 路径：``$ExePath``"
    $md += "- 文件名：``$name``"
    $md += "- 大小：$size 字节（$sizeMb MB）"
    $md += "- SHA-256：``$hash``"
    $md += ""
    $md += "## 四、发布后自检"
    $md += ""
    $md += "| 检查项 | 期望值 |"
    $md += "| --- | --- |"
    $md += "| 清单地址 | $homeUrl/latest.json |"
    $md += "| versionCode | $nextCode |"
    $md += "| version | $version |"
    $md += "| sha256 | ``$hash`` |"
    $md += "| 下载地址 | $homeUrl/download/$name |"
    $md += ""
    $md += "浏览器打开清单地址核对，一致后再通知用户更新。"
    $md += ""

    Set-Content -Path $FormPath -Value $md -Encoding UTF8
}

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

$formPath = Join-Path $Out "发布填写表单.md"
New-ReleaseForm -Product "特供版 PCL-CE-SKY" -ProductKey "pclsky" -ExePath $target `
    -FormPath $formPath -ProjectRoot $root

Get-ChildItem $Out -File |
    Select-Object Name, @{ n = "MB"; e = { [math]::Round($_.Length / 1MB, 2) } }, LastWriteTime |
    Format-Table -AutoSize

Write-Host "已生成发布填写表单：$formPath" -ForegroundColor Green
