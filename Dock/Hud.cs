using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DoubaoDock
{
    // 音量 HUD：改音量时在屏幕下方闪一块小横条，1.1 秒后自己淡掉。
    // 点不穿的问题靠 WS_EX_TRANSPARENT + WS_EX_NOACTIVATE 解决，不抢前台、不吃鼠标。
    internal static class Hud
    {
        private static HudWindow _w;
        private static DispatcherTimer _hold, _guard, _poll;
        private static int _lastPct = -2;
        private static bool _lastMuted;

        // 每 240ms 读一次系统音量，变了就亮。不用 IAudioEndpointVolumeCallback：
        // 那个 CCW 回调在第二枪必 0xC0000005（进程直接死），换成轻量轮询，代价是 0.24 秒延迟。
        internal static void Poll()
        {
            try
            {
                if (_poll != null) return;
                _poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(240) };
                _poll.Tick += delegate
                {
                    int p = AudioControl.Volume;
                    if (p < 0) return;
                    bool m = AudioControl.Muted;
                    if (p == _lastPct && m == _lastMuted) return;
                    bool first = _lastPct == -2;
                    _lastPct = p;
                    _lastMuted = m;
                    if (first) return;                       // 第一拍只记基线
                    // 控制中心自己开着的时候不弹：那边已经有滑块和百分比了，
                    // 拖滑块时每 240ms 弹一次 HUD 是纯噪音
                    if (MenuBarWindow.PanelOpen) return;
                    ShowVolume();
                };
                _poll.Start();
            }
            catch { }
        }

        internal static void ShowVolume()
        {
            try
            {
                if (_w == null) _w = new HudWindow();
                _w.Refresh();
                // 上一轮的淡出动画可能还挂着 FillBehavior=HoldEnd，不清掉的话
                // 之后给 Opacity 赋 1 会被动画值压回去（症状：第二次之后 HUD 再也不出现）
                _w.BeginAnimation(UIElement.OpacityProperty, null);
                _w.Opacity = 1;
                _w.ShowNoActivate();

                // 定时器只建一次；回调里一律读「当前」状态，不再捕获某一次的局部变量，
                // 否则第一次之后 gen 对不上，淡出永远不执行 → HUD 挂在屏幕上不下来
                if (_hold == null)
                {
                    _hold = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1100) };
                    _hold.Tick += delegate
                    {
                        _hold.Stop();
                        StartFade();
                    };
                }
                if (_guard == null)
                {
                    _guard = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) };
                    _guard.Tick += delegate
                    {
                        _guard.Stop();
                        HideNow();
                    };
                }
                _guard.Stop();
                _hold.Stop();
                _hold.Start();
            }
            catch { }
        }

        // 淡出交给动画，真正隐藏交给兜底定时器——动画 Completed 在某些情况下不会来
        private static void StartFade()
        {
            try
            {
                if (_w == null || !_w.IsVisible) return;
                var a = new DoubleAnimation(_w.Opacity, 0, TimeSpan.FromMilliseconds(180));
                a.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn };
                _w.BeginAnimation(UIElement.OpacityProperty, a);
                _guard.Stop();
                _guard.Start();
            }
            catch { }
        }

        private static void HideNow()
        {
            try
            {
                if (_w == null) return;
                _w.BeginAnimation(UIElement.OpacityProperty, null);
                _w.Opacity = 0;
                if (_w.IsVisible) _w.Hide();
            }
            catch { }
        }

        internal static void CloseForQuit()
        {
            try
            {
                if (_hold != null) _hold.Stop();
                if (_guard != null) _guard.Stop();
                if (_w != null) { _w.Close(); _w = null; }
            }
            catch { }
        }
    }

    internal class HudWindow : Window
    {
        private const double W = 252, H = 66;
        private TextBlock _icon, _pct;
        private Border _fill, _track;

        public HudWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            Width = W;
            Height = H;
            Opacity = 0;

            _icon = new TextBlock
            {
                Text = "\uE767",
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 15,
                Foreground = new SolidColorBrush(Color.FromArgb(240, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center
            };

            _track = new Border
            {
                Width = 140,
                Height = 5,
                CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center
            };
            _fill = new Border
            {
                Height = 5,
                CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(Color.FromArgb(242, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Width = 0
            };
            var trackGrid = new Grid { Width = 140, Height = 14, VerticalAlignment = VerticalAlignment.Center };
            trackGrid.Children.Add(_track);
            trackGrid.Children.Add(_fill);

            _pct = new TextBlock
            {
                Text = "0%",
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 11.5,
                Width = 34,
                TextAlignment = TextAlignment.Right,
                Foreground = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(_icon);
            row.Children.Add(new Border { Width = 12 });
            row.Children.Add(trackGrid);
            row.Children.Add(new Border { Width = 12 });
            row.Children.Add(_pct);

            var box = new Border
            {
                CornerRadius = new CornerRadius(17),
                Background = new LinearGradientBrush(
                    Color.FromArgb(248, 40, 43, 52),
                    Color.FromArgb(246, 24, 26, 33), 90),
                BorderBrush = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Child = row
            };
            // 内外留白靠 Margin：Window 是透明的，Border 撑不满才不会画出方角
            box.Margin = new Thickness(0);
            box.Padding = new Thickness(16, 0, 16, 0);
            Content = box;

            SourceInitialized += delegate
            {
                try
                {
                    var h = new WindowInteropHelper(this).Handle;
                    int ex = (int)NativeMethods.GetWindowLong(h, -20);          // GWL_EXSTYLE
                    NativeMethods.SetWindowLong(h, -20, (IntPtr)(ex | 0x20 | 0x08000000));  // WS_EX_TRANSPARENT | WS_EX_NOACTIVATE
                }
                catch { }
                Place();
            };
        }

        internal void ShowNoActivate()
        {
            Place();
            try { if (!IsVisible) Show(); } catch { }
        }

        // 屏幕下方居中，压在 Dock 上方一点
        private void Place()
        {
            try
            {
                double sw = SystemParameters.PrimaryScreenWidth;
                double sh = SystemParameters.PrimaryScreenHeight;
                Left = Math.Max(0, (sw - Width) / 2);
                Top = Math.Max(0, sh - 196);
            }
            catch { }
        }

        internal void Refresh()
        {
            try
            {
                int pct = AudioControl.Volume;
                bool muted = AudioControl.Muted;
                if (pct < 0) pct = 0;
                _icon.Text = (muted || pct == 0) ? "\uE74F" : "\uE767";
                _fill.Width = Math.Max(0, Math.Min(140, 140.0 * pct / 100.0));
                _pct.Text = muted ? "静音" : pct + "%";
            }
            catch { }
        }
    }
}
