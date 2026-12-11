# 一键还原：桌面图标重新显示 + 任务栏恢复常驻 + 关闭 Dock 自启
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class TrayRestore {
  [StructLayout(LayoutKind.Sequential)]
  public struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public RECT rc; public int lParam; }
  [StructLayout(LayoutKind.Sequential)]
  public struct RECT { public int left, top, right, bottom; }
  [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string win);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
}
"@
# 1) 桌面图标恢复显示
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced' -Name HideIcons -Value 0 -Type DWord

# 2) 任务栏重新显示出来（Dock 把它藏过），并取消自动隐藏（ABS_ALWAYSONTOP）
$h = [TrayRestore]::FindWindow("Shell_TrayWnd", $null)
if ($h -ne [IntPtr]::Zero) {
    [TrayRestore]::ShowWindow($h, 5) | Out-Null
    $d = New-Object TrayRestore+APPBARDATA
    $d.cbSize = [System.Runtime.InteropServices.Marshal]::SizeOf($d)
    $d.hWnd = $h
    $d.lParam = 2
    [TrayRestore]::SHAppBarMessage(0x0000000A, [ref]$d) | Out-Null
}

# 3) 关闭 Dock 开机自启并结束进程
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'DoubaoDock' -ErrorAction SilentlyContinue
Get-Process DoubaoDock -ErrorAction SilentlyContinue | Stop-Process -Force

# 4) 重启资源管理器让桌面图标立即回来
Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 800
Start-Process explorer.exe
"已还原：桌面图标显示、任务栏常驻、Dock 已退出且不再自启"
