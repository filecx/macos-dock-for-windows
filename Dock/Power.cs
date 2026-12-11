using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;

namespace DoubaoDock
{
    // 电源相关：锁屏 / 睡眠 / 重启 / 关机。
    // 重启和关机先弹一次确认框，避免手滑。
    internal static class Power
    {
        [DllImport("user32.dll")] private static extern bool LockWorkStation();
        [DllImport("powrprof.dll")] private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

        internal static void Lock()
        {
            try { LockWorkStation(); } catch { }
        }

        internal static void Sleep()
        {
            try { SetSuspendState(false, false, false); } catch { }
        }

        internal static void Restart() { Run("shutdown.exe", "-r -t 0"); }
        internal static void Shutdown() { Run("shutdown.exe", "-s -t 0"); }

        // 这两个不可撤销，先问一句
        internal static void Confirm(string what, Action act)
        {
            try
            {
                var r = MessageBox.Show("确定要" + what + "吗？", "豆包 Dock",
                    MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
                if (r != MessageBoxResult.OK) return;
            }
            catch { return; }
            act();
        }

        private static void Run(string exe, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
            }
            catch { }
        }
    }
}
