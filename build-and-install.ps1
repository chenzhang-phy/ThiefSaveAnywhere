# 编译并部署「随时存档」插件到小偷模拟器
# 用法： powershell -ExecutionPolicy Bypass -File .\build-and-install.ps1
# 可选参数：
#   -GameDir    游戏安装目录
#   -DotnetRoot 便携版 .NET SDK 根目录（本次用的是 D:\Temp\dsh-thief-tools\dotnet）

param(
    [string]$GameDir = 'D:\AppGallery\Downloads\game\Steam\steamapps\common\Thief Simulator',
    [string]$DotnetRoot = 'D:\Temp\dsh-thief-tools\dotnet'
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $GameDir)) { throw "找不到游戏目录：$GameDir（用 -GameDir 指定）" }
if (-not (Test-Path "$GameDir\thief_Data\Managed\Assembly-CSharp.dll")) { throw "游戏目录里找不到 thief_Data\Managed\Assembly-CSharp.dll" }
if (-not (Test-Path "$GameDir\BepInEx\core\BepInEx.dll")) { throw "游戏目录里还没装 BepInEx（缺少 BepInEx\core\BepInEx.dll）" }

# ---- 找 dotnet ----
$dotnet = $null
$cmd = Get-Command dotnet -ErrorAction SilentlyContinue
if ($cmd) { $dotnet = $cmd.Source }
if (-not $dotnet) {
    $candidate = Join-Path $DotnetRoot 'dotnet.exe'
    if (Test-Path $candidate) {
        $dotnet = $candidate
        $env:DOTNET_ROOT = $DotnetRoot
        $env:PATH = "$DotnetRoot;$env:PATH"
    }
}
if (-not $dotnet) { throw '找不到 dotnet SDK。请安装 .NET 8 SDK，或用 -DotnetRoot 指定便携版 SDK 目录' }

Write-Host "使用 dotnet: $dotnet" -ForegroundColor Cyan

# ---- 编译 ----
& $dotnet build "$PSScriptRoot\ThiefSaveAnywhere.csproj" -c Release "-p:GameDir=$GameDir"
if ($LASTEXITCODE -ne 0) { throw '编译失败' }

$dll = "$PSScriptRoot\bin\Release\ThiefSaveAnywhere.dll"
if (-not (Test-Path $dll)) { throw "编译产物不存在：$dll" }

# ---- 部署 ----
if (Get-Process thief -ErrorAction SilentlyContinue) { throw '游戏正在运行，请先退出游戏再部署' }

$dst = Join-Path $GameDir 'BepInEx\plugins\ThiefSaveAnywhere'
New-Item -ItemType Directory -Force -Path $dst | Out-Null
Copy-Item $dll $dst -Force

Write-Host ''
Write-Host "已部署： $dst\ThiefSaveAnywhere.dll" -ForegroundColor Green
Write-Host "配置文件（首次启动游戏后生成）： $GameDir\BepInEx\config\dsh.thiefsimulator.saveanywhere.cfg"
Write-Host "日志： $GameDir\BepInEx\LogOutput.log"
Write-Host '进游戏读档后按 分号 ; 即可随时存档。'
Write-Host '注意：编译需要 .NET SDK（本机重装后已没有，D:\Temp\dsh-thief-tools 已不存在）。'
Write-Host '只想恢复功能、不改代码的话，直接复用 bin\Release\ThiefSaveAnywhere.dll，不必运行本脚本。'
