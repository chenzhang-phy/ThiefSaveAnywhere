# 构建「小偷模拟器·随时存档」一键安装程序
# 用法： pwsh -File .\build-installer.ps1
# 产物： release\小偷模拟器随时存档_v1.2.0_安装.exe
#        release\小偷模拟器随时存档_手动安装包.zip
#        release\使用说明.md
#
# 依赖：本机 .NET Framework 4.x 自带的 csc.exe（C:\Windows\Microsoft.NET\Framework64\v4.0.30319），
#       不需要 .NET SDK，也不需要联网（BepInEx 压缩包已在 _download 里）。

param(
    [string]$GameDir = 'D:\AppGallery\Downloads\game\steam\steamapps\common\Thief Simulator',
    [string]$Version = '1.2.0'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.Drawing

$root    = $PSScriptRoot
$work    = Join-Path $root '_build'
$release = Join-Path $root 'release'

function Step($msg) { Write-Host ""; Write-Host "== $msg" -ForegroundColor Cyan }

# ------------------------------------------------------------------ 准备
Step '清理构建目录'
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Force -Path $work, $release | Out-Null
$stage = Join-Path $work 'payload'
New-Item -ItemType Directory -Force -Path $stage | Out-Null

$bepZip = Join-Path $root '_download\BepInEx_win_x64_5.4.23.6.zip'
if (-not (Test-Path $bepZip)) { throw "缺少 BepInEx 压缩包：$bepZip" }
$bepExt = Join-Path $work 'bepinex'
Expand-Archive -Path $bepZip -DestinationPath $bepExt -Force

$pluginDll = Join-Path $root 'bin\Release\ThiefSaveAnywhere.dll'
if (-not (Test-Path $pluginDll)) { throw "缺少插件 DLL：$pluginDll（先跑一次 build-and-install.ps1 或从旧备份取回）" }

Step '组装 payload（BepInEx 运行时 + 插件）'
Copy-Item (Join-Path $bepExt 'winhttp.dll')         $stage -Force
Copy-Item (Join-Path $bepExt 'doorstop_config.ini') $stage -Force
Copy-Item (Join-Path $bepExt '.doorstop_version')   $stage -Force
Copy-Item (Join-Path $bepExt 'changelog.txt')       $stage -Force
Copy-Item (Join-Path $bepExt 'BepInEx')             $stage -Recurse -Force

$pluginDir = Join-Path $stage 'BepInEx\plugins\ThiefSaveAnywhere'
New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
Copy-Item $pluginDll $pluginDir -Force

# 默认配置：优先用安装包里存的模板，保证每次构建结果一致
$cfgName = 'dsh.thiefsimulator.saveanywhere.cfg'
$cfgTpl  = Join-Path $root "installer\$cfgName"
$cfgLive = Join-Path $GameDir "BepInEx\config\$cfgName"
$cfgDir  = Join-Path $stage 'BepInEx\config'
New-Item -ItemType Directory -Force -Path $cfgDir | Out-Null
if (Test-Path $cfgTpl) {
    Copy-Item $cfgTpl (Join-Path $cfgDir $cfgName) -Force
    Write-Host "配置模板：installer\$cfgName"
} elseif (Test-Path $cfgLive) {
    Copy-Item $cfgLive (Join-Path $cfgDir $cfgName) -Force
    Copy-Item $cfgLive $cfgTpl -Force
    Write-Host "从游戏目录取回配置，并存为 installer\$cfgName"
} else {
    Write-Host "⚠ 没有配置模板，首次启动游戏时会自动生成" -ForegroundColor Yellow
}

$fileCount = (Get-ChildItem $stage -Recurse -File).Count
Write-Host "payload 文件数：$fileCount"

# ------------------------------------------------------------------ 打包 payload
Step '压缩 payload.zip'
$payload = Join-Path $work 'payload.zip'
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $stage, $payload, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Write-Host ("payload.zip {0:N0} 字节" -f (Get-Item $payload).Length)

# ------------------------------------------------------------------ 图标
Step '生成图标'
$icoPath = Join-Path $work 'app.ico'
try {
    $sizes = @(256, 128, 64, 48, 32, 16)
    $pngs  = @()
    foreach ($s in $sizes) {
        $bmp = New-Object System.Drawing.Bitmap($s, $s)
        $g   = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode     = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
        $g.Clear([System.Drawing.Color]::Transparent)

        $pad = [Math]::Max(1, [int]($s * 0.06))
        $rect = New-Object System.Drawing.Rectangle($pad, $pad, ($s - 2*$pad), ($s - 2*$pad))
        $r = [Math]::Max(2, [int]($s * 0.22))
        $path = New-Object System.Drawing.Drawing2D.GraphicsPath
        $d = $r * 2
        $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
        $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
        $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
        $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
        $path.CloseFigure()

        $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            $rect,
            [System.Drawing.Color]::FromArgb(255, 34, 160, 90),
            [System.Drawing.Color]::FromArgb(255, 20, 110, 60),
            [System.Drawing.Drawing2D.LinearGradientMode]::ForwardDiagonal)
        $g.FillPath($brush, $path)

        $font = New-Object System.Drawing.Font('Consolas', [single]($s * 0.66), [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
        $sf = New-Object System.Drawing.StringFormat
        $sf.Alignment = [System.Drawing.StringAlignment]::Center
        $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
        $g.DrawString(';', $font, [System.Drawing.Brushes]::White, (New-Object System.Drawing.RectangleF(0, 0, $s, $s)), $sf)

        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $pngs += ,$ms.ToArray()

        $g.Dispose(); $bmp.Dispose(); $ms.Dispose(); $font.Dispose(); $brush.Dispose(); $path.Dispose(); $sf.Dispose()
    }

    $out = New-Object System.IO.MemoryStream
    $bw  = New-Object System.IO.BinaryWriter($out)
    $bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
        $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
        $bw.Write([UInt16]1); $bw.Write([UInt16]32)
        $bw.Write([UInt32]$pngs[$i].Length); $bw.Write([UInt32]$offset)
        $offset += $pngs[$i].Length
    }
    foreach ($p in $pngs) { $bw.Write($p) }
    $bw.Flush()
    [System.IO.File]::WriteAllBytes($icoPath, $out.ToArray())
    Write-Host "图标已生成（$($sizes.Count) 种尺寸）"
} catch {
    Write-Host "⚠ 图标生成失败，改用无图标编译：$($_.Exception.Message)" -ForegroundColor Yellow
    if (Test-Path $icoPath) { Remove-Item $icoPath -Force }
}

# ------------------------------------------------------------------ 编译
Step '编译安装程序'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "找不到 csc.exe：$csc" }

$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$exeName = "小偷模拟器随时存档_v$Version`_安装.exe"
$exePath = Join-Path $release $exeName
if (Test-Path $exePath) { Remove-Item $exePath -Force }

$cscArgs = @(
    '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+',
    '/codepage:65001',
    "/out:$exePath",
    "/resource:$payload,payload.zip",
    "/r:$fw\System.dll",
    "/r:$fw\System.Core.dll",
    "/r:$fw\System.Windows.Forms.dll",
    "/r:$fw\System.Drawing.dll",
    "/r:$fw\System.IO.Compression.dll",
    "/r:$fw\System.IO.Compression.FileSystem.dll"
)
if (Test-Path $icoPath) { $cscArgs += "/win32icon:$icoPath" }
$cscArgs += (Join-Path $root 'installer\Installer.cs')

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "编译失败（exit $LASTEXITCODE）" }
$exeSize = (Get-Item $exePath).Length
Write-Host ("EXE: {0}  {1:N0} 字节" -f $exePath, $exeSize)

# ------------------------------------------------------------------ 手动安装包
Step '生成手动安装包（解压即用）'
$manualStage = Join-Path $work 'manual'
Copy-Item $stage $manualStage -Recurse -Force

$readme = @"
小偷模拟器（Thief Simulator 1）· 随时存档插件 v$Version
=========================================================

【这是什么】
BepInEx 5.4.23.6 加载器 + 「随时存档」插件，已经在同一个包里配好，解压覆盖即可。
游戏版本：Unity 2022.3.7f1（Steam 版）。插件按分号 ; 存档。

【手动安装（解压即用）】
1. 完全退出游戏。
2. 把本压缩包里的全部内容（winhttp.dll、doorstop_config.ini、.doorstop_version、
   changelog.txt、BepInEx 文件夹）解压到游戏根目录，也就是有 thief.exe 的那个文件夹。
   常见位置：
     ...\Steam\steamapps\common\Thief Simulator
3. 启动游戏，确认 <游戏目录>\BepInEx\LogOutput.log 里出现：
     [Info   :   BepInEx] Loading [Save Anywhere 1.2.0]
   就说明装好了。

【游戏里怎么用】
- 读档进入游戏后，任意时刻按 ; （分号）存档，屏幕上方弹绿字提示。
- 读档：暂停菜单 → Load Checkpoint（原版按钮，读的就是最近一次存档）。
- 被警察/电工追捕时默认拒绝存档；想强制存，把配置里 AllowDuringPoliceChase 改成 true。

【配置】
<游戏目录>\BepInEx\config\dsh.thiefsimulator.saveanywhere.cfg
可改：存档热键、定时自动存档、暂停时自动存档、退出前自动存档、是否允许追捕中存档等。
（包内已附带一份默认配置，首次启动不会覆盖你的修改。）

【卸载】
删除游戏目录里的 winhttp.dll、doorstop_config.ini、.doorstop_version、changelog.txt
和整个 BepInEx 文件夹。存档不受影响。

【存档位置】
%USERPROFILE%\AppData\LocalLow\Noble Muffins\Thief Simulator\Profile_0\
重装系统前请备份这个目录（开着 Steam 云存档的话会自动同步回来）。
"@
Set-Content -Path (Join-Path $manualStage '使用说明.txt') -Value $readme -Encoding UTF8

$manualZip = Join-Path $release "小偷模拟器随时存档_v$Version`_手动安装包.zip"
if (Test-Path $manualZip) { Remove-Item $manualZip -Force }
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $manualStage, $manualZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Write-Host ("ZIP: {0}  {1:N0} 字节" -f $manualZip, (Get-Item $manualZip).Length)

# ------------------------------------------------------------------ 汇总
Step '完成'
Get-ChildItem $release | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
