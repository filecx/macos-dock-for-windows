# 重新编译 DoubaoDock.exe（多源文件：主程序 + 启动台 + 设置 + 使用统计）
# 编译完再复制一份 DockGuard.exe：同代码、不同文件名，只结束 DoubaoDock 时守护还活着
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
Get-Process DoubaoDock, DockGuard -ErrorAction SilentlyContinue | Stop-Process -Force
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize "/out:$dir\DoubaoDock.exe" `
  /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.dll `
  "/lib:$fw" "/lib:$fw\WPF" "/win32manifest:$dir\app.manifest" "/win32icon:$dir\dock.ico" `
  "$dir\DockApp.cs" "$dir\Catalog.cs" "$dir\Launchpad.cs" "$dir\Settings.cs" "$dir\Usage.cs" "$dir\MenuBar.cs" "$dir\Audio.cs" "$dir\Power.cs" "$dir\Hotkey.cs" "$dir\Hud.cs"
if ($LASTEXITCODE -eq 0) {
  Copy-Item "$dir\DoubaoDock.exe" "$dir\DockGuard.exe" -Force
  "编译成功: $dir\DoubaoDock.exe (+ DockGuard.exe)"
} else { "编译失败: $LASTEXITCODE" }
