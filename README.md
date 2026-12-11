# macOS Dock for Windows

把 Windows 11 的桌面改成 macOS 那种「干净」的形态：**桌面零图标**，底下一条**毛玻璃 Dock**，顶上一条**菜单栏**，加上启动台、控制中心、音量 HUD。

纯 C# / WPF 手写，**没有 XAML、没有 NuGet 依赖**，用系统自带的 `csc.exe` 编译成两个小 exe（各 ~170 KB），不需要装 .NET SDK、不需要 Visual Studio。

![整屏效果](docs/01-desktop.png)

## 它长什么样

| 顶部菜单栏 | 控制中心 |
| --- | --- |
| ![菜单栏](docs/02-menubar.png) | ![控制中心](docs/03-control-center.png) |

![Dock](docs/04-dock.png)

Dock 的底是**壁纸模糊的毛玻璃**：取当前壁纸、缩小模糊、按 Dock 在屏幕上的位置切片当背景，再叠一层浅上深下的暗色着色，所以壁纸的颜色和纹理能从条子里透出来。没有走 DWM 亚克力——亚克力要求窗口不能 `AllowsTransparency`，和圆角 + 投影冲突。

## 功能

**Dock**
- 图标 38px、悬停整排一起放大、点击启动、运行中图标下方有指示点
- 右键菜单：打开、打开所在文件夹、在启动台里搜索、移到最左/最右、从 Dock 移除
- 拖拽排序：其余图标像抽积木一样让出一格，松手即生效，不重启进程
- 最大化窗口时整条下潜到屏幕外，指针碰到屏幕底边再升起来
- 毛玻璃底可以在设置里关掉，换成深色实心底

**启动台**
- 整屏网格 + 搜索 + 分类，数据来自开始菜单（`shell:AppsFolder`）
- 从 Dock 最左边那颗进入，或 `Ctrl + Alt + Space`
- 点空白关闭，也支持从 Dock 拖进去

**顶部菜单栏**
- 左边：当前应用名 + 窗口 / 工具 / 帮助（窗口菜单里最多 15 条真实窗口，点了直接切过去）
- 右边：Wi‑Fi、音量、控制中心、时钟
- 自动收起（鼠标离开就滑走，碰到屏幕上沿 6px 滑回来），真全屏应用时整条滑出屏幕
- 菜单开着时点另一个标题，一下就切过去（不用点两次）

**控制中心**
- 网络状态 / 蓝牙入口 / 音量滑块（拖的是系统真音量）/ 锁屏、睡眠、截屏、设置
- 底部实时 `CPU · 内存 · C: 剩余`，只在面板打开时刷新，点一下开任务管理器

**其他**
- 全局快捷键：`Ctrl+Alt+Space` 启动台、`Ctrl+Alt+K` 截屏、`Ctrl+Alt+L` 锁屏、`Ctrl+Alt+M` 静音
- 音量 HUD：任何人改系统音量都会在屏幕下方亮一块胶囊，1.1 秒后自己淡掉
- 隐藏 Windows 任务栏（`DockGuard.exe` 每 3 秒守护一次，Dock 挂了也会被拉起来）
- 桌面零图标（`HKCU\...\Explorer\Advanced\HideIcons=1`）

## 怎么用

**直接跑**：双击 `Dock\DockGuard.exe`（带 `--guard` 参数时是守护进程，会先拉起 `DoubaoDock.exe` 再盯着它）。想让它开机自启，把 `DockGuard.exe` 的快捷方式丢进 `shell:startup`。

**自己编**：

```powershell
pwsh -NoProfile -File .\Dock\build.ps1
```

`build.ps1` 只是把下面这行拼出来执行，编译器用的是系统自带的 .NET Framework 4.x：

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /platform:x64 /optimize ^
  /win32manifest:app.manifest /win32icon:dock.ico /out:DoubaoDock.exe ^
  DockApp.cs Catalog.cs Launchpad.cs Settings.cs Usage.cs MenuBar.cs Audio.cs Power.cs Hotkey.cs Hud.cs
```

改完源码要**先停进程再编译**（`build.ps1` 开头会 `Stop-Process DoubaoDock, DockGuard`），编完记得把 `DockGuard.exe` 再启动起来——忘了启动守护，桌面上就什么都没有。

**配置**：`Dock\dock.ini`，改完右键 Dock 选「重载配置」即可生效，不用重启。

```ini
[设置]
图标大小=38          # 28–56
自动隐藏=0
隐藏任务栏=1
全屏让位=1
最大化让位=1
任务栏顶部=0
顶部菜单栏=1
菜单栏自动隐藏=1
Dock透明=1           # 1 = 壁纸模糊的毛玻璃底，0 = 深色实心底

[应用]
# 显示名称|文件路径|图标来源(可留空)；单独一行 - 表示分隔线
启动台|shell:AppsFolder|...\launchpad.png
豆包|C:\Users\你\Desktop\豆包.lnk|...\Doubao.exe
```

## 想还原

跑根目录的 `还原桌面.ps1`：把任务栏叫回来、`HideIcons` 改回 0、清掉工作区改动；然后把 `DockGuard` / `DoubaoDock` 两个进程结束、删掉启动项即可。

## 目录

```
Dock/
  DockApp.cs      Dock 主程序：窗口、图标格、拖拽、右键菜单、毛玻璃、配置、守护、多屏
  MenuBar.cs      顶部菜单栏：菜单、窗口列表、控制中心、系统状态、自动收起、全屏让位
  Launchpad.cs    启动台：壁纸模糊底图、网格、搜索、分类
  Settings.cs     设置面板
  Catalog.cs      开始菜单应用枚举与图标提取
  Hud.cs          音量 HUD
  Audio.cs        系统音量（Core Audio）
  Hotkey.cs       全局快捷键
  Power.cs        锁屏 / 睡眠 / 重启 / 关机
  Usage.cs        使用频率统计（启动台「最近使用」）
  build.ps1       一行 csc 编译
  使用说明.md      完整说明：每个交互怎么用、踩过的坑、已知限制
  dev/            调试小工具（音量测试、截图、合成点击）
docs/             截图
```

## 已知限制

- 只做了 Windows（在 Win 11 22H2 / 150% 缩放下实测）；多显示器会给每块屏各建一条 Dock，但菜单栏只建在主屏
- 蓝牙只有「打开系统设置」的入口，真正的开关要管理员权限的 radio 接口，做了就得每次弹 UAC
- 「正在播放」（SMTC 媒体信息）没做：本机没有 Windows SDK / `Windows.winmd`，`csc` 引用 WinRT 报 `CS0012`
- 动态壁纸（Wallpaper Engine）下，启动台和 Dock 的模糊底取的是系统壁纸文件，可能和正在播放的画面不一致
- 切换分辨率 / 缩放后 Dock 会自己重建尺寸，但正在全屏的应用可能需要手动切一下

---

详细说明（每个交互、每个坑的成因和修法、故障排查）见 [`Dock/使用说明.md`](Dock/使用说明.md)。
