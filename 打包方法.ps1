# 小克窗口管理器 打包脚本（右键 → 使用 PowerShell 运行）
# 用 Windows 自带的 .NET Framework 编译器，不用装任何东西。
# exe 默认放在上一层文件夹；也可以 -Out 路径 指定。
param([string]$Out = '')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$refs = '/r:System.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll'
$ico = Join-Path $PSScriptRoot '小克窗口管理器.ico'
$out = if ($Out) { $Out } else { Join-Path (Split-Path $PSScriptRoot) '小克窗口管理器.exe' }

if (-not (Test-Path $ico)) {
    # 第一次：先编一个没图标的版本，用它画出图标文件
    $tmp = Join-Path $env:TEMP 'cwm_noicon.exe'
    & $csc /nologo /target:winexe /platform:x64 /optimize+ @refs "/out:$tmp" ClaudeWindowManager.cs
    if ($LASTEXITCODE) { exit 1 }
    Start-Process $tmp -ArgumentList '--make-icon', "`"$ico`"" -Wait
    Remove-Item $tmp
}
& $csc /nologo /target:winexe /platform:x64 /optimize+ @refs "/win32icon:$ico" "/resource:$ico,app.ico" "/out:$out" ClaudeWindowManager.cs
if ($LASTEXITCODE) { exit 1 }
Write-Host "编译完成：$out"
