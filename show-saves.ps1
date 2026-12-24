# 查看小偷模拟器的存档文件时间戳，用来确认「随时存档」有没有真的写进磁盘
# 用法： powershell -ExecutionPolicy Bypass -File .\show-saves.ps1
#       powershell -ExecutionPolicy Bypass -File .\show-saves.ps1 -ProfileDir Profile_1

param(
    [string]$ProfileDir = 'Profile_0',
    [int]$Top = 12
)

$root = Join-Path $env:USERPROFILE 'AppData\LocalLow\Noble Muffins\Thief Simulator'
if (-not (Test-Path $root)) { Write-Warning "找不到存档目录：$root"; exit 1 }

Write-Host "存档根目录： $root" -ForegroundColor Cyan
Get-ChildItem $root -Directory | Where-Object { $_.Name -like 'Profile_*' } | ForEach-Object {
    $newest = Get-ChildItem $_.FullName -File | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    Write-Host ("  {0,-12} 文件数 {1,4}   最近存档 {2}" -f $_.Name, (Get-ChildItem $_.FullName -File).Count, $(if ($newest) { $newest.LastWriteTime } else { '（空）' }))
}

$dir = Join-Path $root $ProfileDir
if (-not (Test-Path $dir)) { Write-Warning "没有这个存档位：$dir"; exit 1 }

Write-Host ''
Write-Host "=== $ProfileDir 最近修改的文件 ===" -ForegroundColor Cyan
Get-ChildItem $dir -File | Sort-Object LastWriteTime -Descending | Select-Object -First $Top LastWriteTime, Length, Name | Format-Table -AutoSize

$core = @('scene_', 'position_', 'playerdata', 'items', 'slottedItems')
Write-Host '=== 检查点核心文件 ===' -ForegroundColor Cyan
foreach ($name in $core) {
    $f = Join-Path $dir $name
    if (Test-Path $f) {
        $i = Get-Item $f
        $content = ''
        if ($name -eq 'scene_') { $content = ' -> ' + (Get-Content $f -Raw).Trim() }
        Write-Host ("  {0,-16} {1}{2}" -f $name, $i.LastWriteTime, $content)
    }
    else {
        Write-Host ("  {0,-16} （不存在）" -f $name)
    }
}
