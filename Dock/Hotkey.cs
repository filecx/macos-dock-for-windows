using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace DoubaoDock
{
    // 全局快捷键：统一 Ctrl + Alt + X。
    //    Space 启动台 / K 截屏 / L 锁屏 / M 静音开关
    // 用一个 message-only 窗口收 WM_HOTKEY，不占任何可见窗口。
    internal static class Hotkey
    {
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_NOREPEAT = 0x4000;
        private const uint VK_SPACE = 0x20;

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private static HwndSource _src;
        private static bool _ok;
        private static int _next = 1;
        // 虚键 → id，id → 动作：重复调用 Bind 只换动作，不会重复注册
        private static readonly System.Collections.Generic.Dictionary<uint, int> _ids = new System.Collections.Generic.Dictionary<uint, int>();
        private static readonly System.Collections.Generic.Dictionary<int, Action> _acts = new System.Collections.Generic.Dictionary<int, Action>();

        // 保留原签名：第一次调用建窗口并绑好启动台
        internal static void Start(Action onLaunchpad)
        {
            if (_src != null)
            {
                Bind(VK_SPACE, onLaunchpad);
                return;
            }
            try
            {
                var p = new HwndSourceParameters("DoubaoDockHotkey");
                p.Width = 0;
                p.Height = 0;
                p.WindowStyle = 0;
                p.ParentWindow = new IntPtr(-3);      // HWND_MESSAGE
                _src = new HwndSource(p);
                _src.AddHook(WndProc);
                _ok = true;
                Bind(VK_SPACE, onLaunchpad);
            }
            catch { _ok = false; }
        }

        // 绑一个 Ctrl+Alt+<vk>；被别的程序占了就返回 false
        internal static bool Bind(uint vk, Action act)
        {
            if (_src == null || !_ok) return false;
            try
            {
                int id;
                if (_ids.TryGetValue(vk, out id))
                {
                    _acts[id] = act;
                    return true;
                }
                id = _next++;
                if (!RegisterHotKey(_src.Handle, id, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, vk)) return false;
                _ids[vk] = id;
                _acts[id] = act;
                return true;
            }
            catch { return false; }
        }

        // 该组合键是不是已经抢到了（给「工具」菜单标状态用）
        internal static bool Bound(uint vk)
        {
            return _ids.ContainsKey(vk);
        }

        internal static void Stop()
        {
            try
            {
                if (_src == null) return;
                foreach (var id in _ids.Values)
                {
                    try { UnregisterHotKey(_src.Handle, id); } catch { }
                }
                _ids.Clear();
                _acts.Clear();
                _next = 1;
                _src.Dispose();
                _src = null;
                _ok = false;
            }
            catch { }
        }

        private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            try
            {
                if (msg == WM_HOTKEY)
                {
                    Action act;
                    if (_acts.TryGetValue(wParam.ToInt32(), out act) && act != null)
                    {
                        handled = true;
                        act();
                    }
                }
            }
            catch { }
            return IntPtr.Zero;
        }
    }
}
