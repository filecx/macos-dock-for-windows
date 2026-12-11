param([int]$x,[int]$y,[string]$btn='left',[int]$wait=600)
Add-Type -TypeDefinition @'
using System;using System.Runtime.InteropServices;
public class MK {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f,uint dx,uint dy,int d,IntPtr e);
  public static void Click(int x,int y,bool right){
    SetCursorPos(x,y);
    System.Threading.Thread.Sleep(120);
    uint down = right?0x0008u:0x0002u, up = right?0x0010u:0x0004u;
    mouse_event(down,0,0,0,IntPtr.Zero);
    System.Threading.Thread.Sleep(60);
    mouse_event(up,0,0,0,IntPtr.Zero);
  }
  public static void Move(int x,int y){ SetCursorPos(x,y); }
}
'@
[MK]::SetProcessDPIAware() | Out-Null
if ($btn -eq 'move') { [MK]::Move($x,$y) } else { [MK]::Click($x,$y,($btn -eq 'right')) }
Start-Sleep -Milliseconds $wait
"ok at $x,$y ($btn)"
