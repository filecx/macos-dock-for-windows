using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DoubaoDock
{
    // macOS 风格的顶部菜单栏：左边是前台应用名 + 菜单，右边是电量 / 时钟。
    // 用真正的 AppBar 注册（SHAppBarMessage），让 Windows 自己把工作区让出上面这一条，
    // 最大化窗口自然停在菜单栏下面——不再靠 SPI_SETWORKAREA 硬改工作区。
    internal class MenuBarWindow : Window
    {
        internal const double BarH = 26;      // DIP
        private const double BodyFont = 12.5;

        // 控制中心是不是开着。开着的时候音量 HUD 不弹（面板里有滑块，弹了是重复抖动）
        internal static volatile bool PanelOpen;

        private readonly ScreenArea _area;
        private TextBlock _appName, _clock, _batt;
        private TextBlock _wifiGlyph, _volGlyph, _volBig, _volPct, _muteText, _netText;
        private Grid _volTrack;
        private Border _volFill, _volKnob, _muteBtn;
        private Popup _volPopup;
        private FrameworkElement _volAnchor;
        private bool _dragging;
        private bool _autoHidden, _animRunning;
        private int _menuOpen;
        private DispatcherTimer _auto;
        private int _lastPct = -2, _volTick;
        private DateTime _volClosedAt = DateTime.MinValue;
        private bool _hasBattery;
        private DispatcherTimer _tick;
        private TextBlock _statCpu, _statMem, _statDisk;
        private DispatcherTimer _statTimer;
        
        private bool _slideHidden;
        private DateTime _animAt = DateTime.MinValue;
        private bool _fsFull;      // 有真全屏应用（游戏、全屏视频），不是最大化
        private bool _fsPeek;      // 全屏时鼠标碰到顶边，临时把条子露出来（和 macOS 一样）
        private string _lastClock = "";
        private double _barPx;                // 物理高度

        public MenuBarWindow(ScreenArea area)
        {
            _area = area;
            double scale = area.W > 0 ? area.PxW / area.W : 1.0;
            _barPx = Math.Max(18, Math.Round(BarH * scale));

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            Left = area.X;
            Top = area.Y;
            Width = area.W;
            Height = BarH;

            var root = new Border
            {
                // 近乎全不透明：留一点点透明度会有壁纸上的白字透上来，看着像脏点
                Background = new LinearGradientBrush(
                    Color.FromArgb(253, 19, 21, 27),
                    Color.FromArgb(250, 11, 12, 17), 90),
                BorderBrush = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            Content = root;

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            root.Child = grid;

            // ---- 左：应用名 + 菜单 ----
            var left = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            _appName = new TextBlock
            {
                Text = "桌面",
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = BodyFont,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromArgb(246, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center
            };
            left.Children.Add(TitleButton(_appName, BuildAppMenu, 9));
            left.Children.Add(TitleButton(Plain("窗口"), BuildWindowMenu, 7));
            left.Children.Add(TitleButton(Plain("工具"), BuildToolsMenu, 7));
            left.Children.Add(TitleButton(Plain("帮助"), BuildHelpMenu, 7));
            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            // ---- 右：网络 / 音量 / 电量 / 时钟 ----
            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            _wifiGlyph = GlyphText("\uE701", 14);      // WiFi
            var wifiBtn = GlyphButton(_wifiGlyph);
            wifiBtn.MouseLeftButtonUp += (s, e) => { OpenNetworkPanel(); e.Handled = true; };
            right.Children.Add(wifiBtn);
            right.Children.Add(new Border { Width = 6 });

            _volGlyph = GlyphText("\uE767", 14);       // 音量
            var volBtn = GlyphButton(_volGlyph);
            volBtn.MouseLeftButtonUp += (s, e) => { ToggleVolumePopup(volBtn); e.Handled = true; };
            right.Children.Add(volBtn);
            right.Children.Add(new Border { Width = 6 });

            _batt = GlyphText("", 13);
            _clock = new TextBlock
            {
                Text = "",
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = BodyFont,
                Foreground = new SolidColorBrush(Color.FromArgb(232, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center
            };
            try
            {
                var ps0 = new NativeMethods.POWERSTATUS();
                ps0.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.POWERSTATUS));
                if (NativeMethods.GetSystemPowerStatus(ref ps0))
                {
                    // 台机没有电池：BatteryFlag 128 = 无电池，255 = 未知
                    _hasBattery = ps0.BatteryFlag != 128 && ps0.BatteryFlag != 255 && ps0.BatteryLifePercent <= 100;
                }
            }
            catch { }
            if (!_hasBattery) _batt.Visibility = Visibility.Collapsed;
            right.Children.Add(_batt);
            right.Children.Add(new Border { Width = 8 });

            // 控制中心（macOS 那颗两拨杆图标）：点开同一个控制中心面板
            var ccBtn = GlyphButton(ControlCenterGlyph());
            ccBtn.MouseLeftButtonUp += (s, e) => { ToggleVolumePopup(ccBtn); e.Handled = true; };
            right.Children.Add(ccBtn);
            right.Children.Add(new Border { Width = 8 });
            right.Children.Add(_clock);
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);

            SourceInitialized += (s, e) => InitBounds();

            _auto = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
            _auto.Tick += (s2, e2) => AutoTick();
            _auto.Start();

            _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            _tick.Tick += (s, e) => Refresh();
            _tick.Start();

            // 菜单开着时的「点另一个标题直接切」检测，30ms 一次，闲着只读一个键状态
            _menuTick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            _menuTick.Tick += (s, e) => MenuSwitchTick();
            _menuTick.Start();
            Refresh();
        }

        private static TextBlock Plain(string t)
        {
            return new TextBlock
            {
                Text = t,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = BodyFont,
                Foreground = new SolidColorBrush(Color.FromArgb(226, 236, 238, 244)),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static TextBlock GlyphText(string glyph, double size)
        {
            return new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = size,
                Foreground = new SolidColorBrush(Color.FromArgb(230, 240, 242, 246)),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        // 右上的小图标按钮：平时透明，鼠标移上来点一层浅白（和左侧菜单标题一致）
        private static Border GlyphButton(UIElement glyph)
        {
            var bd = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(5, 3, 5, 3),
                Background = Brushes.Transparent,
                Child = glyph,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            bd.MouseEnter += (s, e) => bd.Background = new SolidColorBrush(Color.FromArgb(34, 255, 255, 255));
            bd.MouseLeave += (s, e) => bd.Background = Brushes.Transparent;
            return bd;
        }

        // 控制中心图标：两条拨杆轨道 + 两个圆点，自己画（Segoe MDL2 里没有对应的那颗）
        private static FrameworkElement ControlCenterGlyph()
        {
            var cv = new Canvas { Width = 17, Height = 13, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < 2; i++)
            {
                var track = new Border
                {
                    Width = 17,
                    Height = 4.6,
                    CornerRadius = new CornerRadius(2.3),
                    Background = new SolidColorBrush(Color.FromArgb(210, 240, 242, 246))
                };
                Canvas.SetTop(track, i == 0 ? 0 : 8.4);
                var knob = new System.Windows.Shapes.Ellipse
                {
                    Width = 3.8,
                    Height = 3.8,
                    Fill = new SolidColorBrush(Color.FromArgb(255, 26, 29, 36))
                };
                Canvas.SetLeft(knob, i == 0 ? 10.4 : 2.6);
                Canvas.SetTop(knob, (i == 0 ? 0 : 8.4) + 0.4);
                cv.Children.Add(track);
                cv.Children.Add(knob);
            }
            return cv;
        }

        // ---------------- 网络 ----------------

        private void OpenNetworkPanel()
        {
            try { Process.Start(new ProcessStartInfo("ms-availablenetworks:") { UseShellExecute = true }); }
            catch
            {
                try { Process.Start(new ProcessStartInfo("ms-settings:network") { UseShellExecute = true }); }
                catch { }
            }
        }


        // ---------------- 控制中心（网络 / 蓝牙 / 音量 / 快捷） ----------------

        private void ToggleVolumePopup(FrameworkElement anchor)
        {
            if (_volPopup == null) { _volPopup = BuildVolumePopup(); _volPopup.Closed += delegate { PanelOpen = false; _volClosedAt = DateTime.Now; StopWatch(); }; }
            if (_volPopup.IsOpen) { ClosePanel(); return; }
            if ((DateTime.Now - _volClosedAt).TotalMilliseconds < 250) return;
            _volAnchor = anchor;
            _volPopup.PlacementTarget = anchor;
            SyncSliderToVolume();
            RefreshPanelStatus();
            StartStat();
            // 推迟一帧再开，避开「打开用到的这次鼠标事件」被当成点击外部
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    if (_volPopup != null && !_volPopup.IsOpen)
                    {
                        _volPopup.IsOpen = true;
                        PanelOpen = true;
                        StartWatch();
                    }
                }
                catch { }
            }), DispatcherPriority.Background);
        }

        // 面板自己关自己（StaysOpen=false 的时序太脆：有时刚开就被自己的“点外面”逻辑关掉）
        internal void ClosePanel()
        {
            if (_volPopup != null && _volPopup.IsOpen) _volPopup.IsOpen = false;
            PanelOpen = false;
            StopWatch();
        }

        // 面板开着的时候盯着鼠标：点到面板和图标以外的地方就关
        private DispatcherTimer _popWatch;

        private void StartWatch()
        {
            if (_popWatch == null)
            {
                _popWatch = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
                _popWatch.Tick += WatchTick;
            }
            _popWatch.Start();
        }

        private void StopWatch() { if (_popWatch != null) _popWatch.Stop(); }

        private void WatchTick(object s, EventArgs e)
        {
            if (_volPopup == null || !_volPopup.IsOpen) { StopWatch(); return; }
            bool down = (NativeMethods.GetAsyncKeyState(0x01) & 0x8000) != 0;
            if (!down) return;
            bool inPanel = _volPopup.Child != null && _volPopup.Child.IsMouseOver;
            bool inAnchor = _volAnchor != null && _volAnchor.IsMouseOver;
            if (!inPanel && !inAnchor) ClosePanel();
        }

        private Popup BuildVolumePopup()
        {
            var pop = new Popup
            {
                Placement = PlacementMode.Bottom,
                VerticalOffset = 2,
                StaysOpen = true,
                AllowsTransparency = true,
                // 不要 Fade：Popup 的淡入是给弹出层窗口做 Opacity 动画，窗口刚建出来时
                // 动画时钟未必推进，属性就被「握」在 0 —— 面板开了、窗口在、屏幕上什么都看不见。
                PopupAnimation = PopupAnimation.None
            };

            var panel = new StackPanel { Width = 230 };

            // 1) 网络：显示当前是否有网，点一下开系统网络列表
            panel.Children.Add(InfoRow("\uE701", "网络", out _netText, delegate { ClosePanel(); OpenNetworkPanel(); }));
            // 2) 蓝牙：开关要管理员权限的 radio API，这里直接给系统设置入口
            TextBlock btVal;
            panel.Children.Add(InfoRow("\uE702", "蓝牙", out btVal, delegate
            {
                ClosePanel();
                try { Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); } catch { }
            }));
            btVal.Text = "设置";

            // 3) 音量
            var volCard = Card();
            var volSp = new StackPanel();
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            _volBig = GlyphText("\uE767", 15);
            row.Children.Add(_volBig);
            row.Children.Add(new Border { Width = 10 });

            // 轨道：自己画，不用 WPF 的 Slider（默认样式太亮，和深色面板打架）
            var trackGrid = new Grid { Width = 132, Height = 16, VerticalAlignment = VerticalAlignment.Center };
            var trackBg = new Border
            {
                Height = 5,
                CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center
            };
            _volFill = new Border
            {
                Height = 5,
                CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(Color.FromArgb(240, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Width = 0
            };
            _volKnob = new Border
            {
                Width = 13,
                Height = 13,
                CornerRadius = new CornerRadius(6.5),
                Background = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            trackGrid.Children.Add(trackBg);
            trackGrid.Children.Add(_volFill);
            trackGrid.Children.Add(_volKnob);
            _volTrack = trackGrid;
            trackGrid.Cursor = System.Windows.Input.Cursors.Hand;
            trackGrid.Background = Brushes.Transparent;
            trackGrid.MouseLeftButtonDown += (s, e) => { _dragging = true; trackGrid.CaptureMouse(); DragVolume(e.GetPosition(trackGrid).X); e.Handled = true; };
            trackGrid.MouseMove += (s, e) => { if (_dragging) DragVolume(e.GetPosition(trackGrid).X); };
            trackGrid.MouseLeftButtonUp += (s, e) => { _dragging = false; trackGrid.ReleaseMouseCapture(); e.Handled = true; };
            row.Children.Add(trackGrid);
            row.Children.Add(new Border { Width = 10 });

            _volPct = new TextBlock
            {
                Text = "0%",
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 11.5,
                Width = 34,
                TextAlignment = TextAlignment.Right,
                Foreground = new SolidColorBrush(Color.FromArgb(210, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(_volPct);
            volSp.Children.Add(row);

            // 静音：小胶囊，右侧跟一行说明
            _muteBtn = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(0, 8, 0, 0),
                Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
                Cursor = System.Windows.Input.Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _muteText = new TextBlock
            {
                Text = "静音",
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromArgb(228, 240, 242, 246))
            };
            _muteBtn.Child = _muteText;
            _muteBtn.MouseEnter += (s, e) => _muteBtn.Background = new SolidColorBrush(Color.FromArgb(48, 255, 255, 255));
            _muteBtn.MouseLeave += (s, e) => _muteBtn.Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255));
            _muteBtn.MouseLeftButtonUp += (s, e) => { AudioControl.SetMute(!AudioControl.Muted); SyncSliderToVolume(); e.Handled = true; };
            volSp.Children.Add(_muteBtn);
            volCard.Child = volSp;
            panel.Children.Add(volCard);

            // 4) 快捷四项：两列等宽（用 Grid 而不是 WrapPanel，列宽才不会一条宽一条窄）
            var g4 = new Grid();
            g4.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g4.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g4.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g4.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var t1 = Tile("\uE72E", "锁屏", delegate { _volPopup.IsOpen = false; Power.Lock(); });
            t1.Margin = new Thickness(0, 0, 4, 6);
            var t2 = Tile("\uE7E8", "睡眠", delegate { _volPopup.IsOpen = false; Power.Sleep(); });
            t2.Margin = new Thickness(4, 0, 0, 6);
            var t3 = Tile("\uE722", "截屏", delegate
            {
                _volPopup.IsOpen = false;
                try { Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true }); } catch { }
            });
            t3.Margin = new Thickness(0, 0, 4, 0);
            var t4 = Tile("\uE713", "设置", delegate
            {
                _volPopup.IsOpen = false;
                try { Process.Start(new ProcessStartInfo("ms-settings:") { UseShellExecute = true }); } catch { }
            });
            t4.Margin = new Thickness(4, 0, 0, 0);

            Grid.SetColumn(t2, 1);
            Grid.SetRow(t3, 1);
            Grid.SetRow(t4, 1); Grid.SetColumn(t4, 1);
            g4.Children.Add(t1); g4.Children.Add(t2); g4.Children.Add(t3); g4.Children.Add(t4);
            panel.Children.Add(g4);

            // 5) 系统状态：CPU / 内存 / C 盘剩余。只在面板开着时刷新，点一下开任务管理器
            var statCard = Card();
            statCard.Padding = new Thickness(10, 7, 10, 7);
            statCard.Cursor = System.Windows.Input.Cursors.Hand;
            statCard.ToolTip = "打开任务管理器";
            _statCpu = StatText("CPU --");
            _statMem = StatText("内存 --");
            _statDisk = StatText("C: --");
            var statRow = new StackPanel { Orientation = Orientation.Horizontal };
            statRow.Children.Add(_statCpu);
            statRow.Children.Add(StatDot());
            statRow.Children.Add(_statMem);
            statRow.Children.Add(StatDot());
            statRow.Children.Add(_statDisk);
            statCard.Child = statRow;
            statCard.MouseEnter += (s, e) => statCard.Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
            statCard.MouseLeave += (s, e) => statCard.Background = new SolidColorBrush(Color.FromArgb(14, 255, 255, 255));
            statCard.MouseLeftButtonUp += (s, e) =>
            {
                _volPopup.IsOpen = false;
                try { Process.Start("taskmgr.exe"); } catch { }
            };
            panel.Children.Add(statCard);

            var box = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = new LinearGradientBrush(
                    Color.FromArgb(253, 32, 34, 42),
                    Color.FromArgb(252, 19, 20, 26), 90),
                BorderBrush = new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 12, 12, 8),
                Child = panel
            };
            pop.Child = box;
            pop.Closed += delegate
            {
                _dragging = false;
                _volClosedAt = DateTime.Now;
                PanelOpen = false;
                if (_statTimer != null) _statTimer.Stop();   // 面板关了就别再算了
            };
            return pop;
        }

        private static TextBlock StatText(string t)
        {
            return new TextBlock
            {
                Text = t,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromArgb(205, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static TextBlock StatDot()
        {
            return new TextBlock
            {
                Text = "·",
                FontSize = 11,
                Margin = new Thickness(6, 0, 6, 0),
                Foreground = new SolidColorBrush(Color.FromArgb(85, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private void StartStat()
        {
            RefreshStat();
            if (_statTimer == null)
            {
                _statTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
                _statTimer.Tick += delegate { RefreshStat(); };
            }
            _statTimer.Start();
        }

        private void RefreshStat()
        {
            try
            {
                if (_statCpu == null) return;
                _statCpu.Text = "CPU " + (int)Math.Round(SysStat.CpuPercent()) + "%";
                ulong used, total;
                SysStat.Memory(out used, out total);
                _statMem.Text = total > 0 ? "内存 " + (int)Math.Round(used * 100.0 / total) + "%" : "内存 --";
                _statDisk.Text = "C: 剩 " + SysStat.FreeGB("C") + "G";
            }
            catch { }
        }

        // 面板里的浅色小卡片
        private static Border Card()        {
            var bd = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(Color.FromArgb(16, 255, 255, 255)),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 0, 0, 7)
            };
            bd.MouseEnter += (s, e) => bd.Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
            bd.MouseLeave += (s, e) => bd.Background = new SolidColorBrush(Color.FromArgb(16, 255, 255, 255));
            return bd;
        }

        private FrameworkElement InfoRow(string glyph, string title, out TextBlock value, Action onClick)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var g = GlyphText(glyph, 15);
            Grid.SetColumn(g, 0);
            grid.Children.Add(g);

            var t = new TextBlock
            {
                Text = title,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromArgb(236, 242, 244, 248)),
                Margin = new Thickness(9, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(t, 1);
            grid.Children.Add(t);

            value = new TextBlock
            {
                Text = "",
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromArgb(172, 224, 229, 238)),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(value, 2);
            grid.Children.Add(value);

            var bd = Card();
            bd.Cursor = System.Windows.Input.Cursors.Hand;
            bd.Child = grid;
            if (onClick != null) bd.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return bd;
        }

        private static FrameworkElement Tile(string glyph, string text, Action onClick)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(GlyphText(glyph, 14));
            sp.Children.Add(new Border { Width = 8 });
            sp.Children.Add(new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromArgb(232, 240, 243, 248)),
                VerticalAlignment = VerticalAlignment.Center
            });
            var bd = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(Color.FromArgb(16, 255, 255, 255)),
                Padding = new Thickness(11, 8, 11, 8),
                Cursor = System.Windows.Input.Cursors.Hand,
                Child = sp
            };
            bd.MouseEnter += (s, e) => bd.Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
            bd.MouseLeave += (s, e) => bd.Background = new SolidColorBrush(Color.FromArgb(16, 255, 255, 255));
            bd.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return bd;
        }

        // 打开面板时刷一次网络状态：有 Wi-Fi 连着就写 Wi-Fi，否则看到有线就写有线
        private void RefreshPanelStatus()
        {
            if (_netText == null) return;
            string s = "未连接";
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211) { s = "Wi-Fi 已连接"; break; }
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Ethernet) s = "有线已连接";
                }
            }
            catch { }
            _netText.Text = s;
        }


        private void DragVolume(double x)
        {
            double w = _volTrack != null ? _volTrack.Width : 132;
            if (w <= 0) return;
            int pct = (int)Math.Round(Math.Max(0, Math.Min(1, x / w)) * 100);
            if (pct == _lastPct) return;
            _lastPct = pct;
            AudioControl.SetVolume(pct);
            if (AudioControl.Muted && pct > 0) AudioControl.SetMute(false);
            PaintVolume(pct, AudioControl.Muted);
        }

        // 把界面刷成当前音量（不写系统，只画）
        private void PaintVolume(int pct, bool muted)
        {
            if (pct < 0) pct = 0;
            double w = _volTrack != null ? _volTrack.Width : 132;
            if (_volFill != null) _volFill.Width = Math.Max(0, Math.Min(w, w * pct / 100.0));
            if (_volKnob != null) _volKnob.Margin = new Thickness(Math.Max(-6, Math.Min(w - 7, w * pct / 100.0 - 6.5)), 0, 0, 0);
            if (_volPct != null) _volPct.Text = muted ? "静音" : pct + "%";
            if (_volGlyph != null) _volGlyph.Text = muted || pct == 0 ? "\uE74F" : "\uE767";
            if (_volBig != null) _volBig.Text = _volGlyph != null ? _volGlyph.Text : "\uE767";
            if (_muteText != null) _muteText.Text = muted ? "取消静音" : "静音";
        }

        private void SyncSliderToVolume()
        {
            int pct = AudioControl.Volume;
            _lastPct = pct;
            PaintVolume(pct, AudioControl.Muted);
        }

        // 菜单标题：平时透明，鼠标移上来给一层浅白，点开后面的深色菜单
        private FrameworkElement TitleButton(TextBlock text, Func<ContextMenu> build, double padX)
        {
            var bd = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(padX, 3, padX, 3),
                Background = Brushes.Transparent,
                Child = text,
                Cursor = System.Windows.Input.Cursors.Arrow
            };
            bd.Tag = build;
            _titles.Add(bd);
            bd.MouseEnter += (s, e) => bd.Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
            bd.MouseLeave += (s, e) => { if (_curTitle != bd) bd.Background = Brushes.Transparent; };
            bd.MouseLeftButtonUp += (s, e) =>
            {
                if (_swallowNextOpen) { _swallowNextOpen = false; e.Handled = true; return; }
                OpenTitleMenu(bd);
                e.Handled = true;
            };
            return bd;
        }

        private readonly List<Border> _titles = new List<Border>();
        private DispatcherTimer _menuTick;
        private ContextMenu _curMenu;
        private Border _curTitle;
        private bool _swallowNextOpen;
        private bool _lmbWas;

        // 点开某个标题的菜单；已经开着别的就先关掉（macOS 菜单栏的行为）
        private void OpenTitleMenu(Border bd)
        {
            if (_curMenu != null && _curMenu.IsOpen)
            {
                var old = _curMenu;
                _curMenu = null;
                _curTitle = null;
                try { old.IsOpen = false; } catch { }
            }
            if (bd == null) return;
            var build = bd.Tag as Func<ContextMenu>;
            if (build == null) return;

            var cm = build();
            DarkMenu.Apply(cm);
            cm.PlacementTarget = bd;
            cm.Placement = PlacementMode.Bottom;
            cm.HorizontalOffset = 0;
            cm.VerticalOffset = 2;
            bd.Background = new SolidColorBrush(Color.FromArgb(54, 255, 255, 255));
            _curMenu = cm;
            _curTitle = bd;
            _menuOpen++;
            cm.Closed += delegate
            {
                _menuOpen = Math.Max(0, _menuOpen - 1);
                if (_curMenu == cm) { _curMenu = null; _curTitle = null; }
                bd.Background = Brushes.Transparent;
            };
            cm.IsOpen = true;
        }

        // Windows 的弹出菜单会抢走鼠标，点另一个标题的第一下只落在菜单上（菜单被关掉）。
        // 这里自己轮询：菜单开着时发现左键按在另一个标题上，就直接关旧开新，一下切过去。
        private void MenuSwitchTick()
        {
            if (_curMenu == null || !_curMenu.IsOpen) { _lmbWas = false; return; }
            bool down = (NativeMethods.GetAsyncKeyState(0x01) & 0x8000) != 0;
            bool edge = down && !_lmbWas;
            _lmbWas = down;

            // 菜单刚弹出来那一下的左键还可能按着，等它松开再开始认
            if (!edge) return;
            try
            {
                NativeMethods.POINT mp;
                if (!NativeMethods.GetCursorPos(out mp)) return;
                double dpi = 1.0;
                var src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null) dpi = src.CompositionTarget.TransformToDevice.M11;
                var pt = new Point(mp.X / dpi, mp.Y / dpi);            // 转成 DIP

                if (pt.Y > BarH + 1) return;
                foreach (var b in _titles)
                {
                    if (b == _curTitle) continue;
                    var p0 = b.PointToScreen(new Point(0, 0));
                    var p1 = b.PointToScreen(new Point(b.ActualWidth, b.ActualHeight));
                    if (pt.X >= p0.X / dpi - 2 && pt.X <= p1.X / dpi + 2 && pt.Y >= 0 && pt.Y <= BarH)
                    {
                        _swallowNextOpen = true;                        // 松手那一下别再开一次
                        OpenTitleMenu(b);
                        break;
                    }
                }
            }
            catch { }
        }

        // ---------------- 菜单内容 ----------------

        private ContextMenu NewMenu()
        {
            var cm = new ContextMenu();
            return cm;
        }

        private ContextMenu BuildAppMenu()
        {
            var cm = NewMenu();
            var about = new MenuItem { Header = "关于豆包 Dock" };
            about.Click += (s, e) => ShowAbout();
            cm.Items.Add(about);
            cm.Items.Add(new Separator());

            var set = new MenuItem { Header = "设置…" };
            set.Click += (s, e) => DockManager.OpenSettings(null);
            cm.Items.Add(set);

            var lp = new MenuItem { Header = "打开启动台" };
            lp.Click += (s, e) => DockManager.OpenLaunchpadPrimary();
            cm.Items.Add(lp);
            cm.Items.Add(new Separator());

            var quit = new MenuItem { Header = "退出 Dock" };
            quit.Click += (s, e) => DockManager.Quit();
            cm.Items.Add(quit);
            return cm;
        }

        private ContextMenu BuildWindowMenu()
        {
            var cm = NewMenu();
            var min = new MenuItem { Header = "最小化" };
            min.Click += (s, e) => WithForeground(delegate(IntPtr h) { NativeMethods.ShowWindow(h, 6); });   // SW_MINIMIZE
            cm.Items.Add(min);

            var max = new MenuItem { Header = "最大化 / 还原" };
            max.Click += (s, e) => WithForeground(delegate(IntPtr h) { NativeMethods.ShowWindow(h, NativeMethods.IsZoomed(h) ? 9 : 3); });
            cm.Items.Add(max);
            cm.Items.Add(new Separator());

            var close = new MenuItem { Header = "关闭窗口" };
            close.Click += (s, e) => WithForeground(delegate(IntPtr h) { NativeMethods.PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); });
            cm.Items.Add(close);

            cm.Items.Add(new Separator());
            AddWindowList(cm);
            return cm;
        }

        // 「窗口」菜单下半截：列出当前所有可见窗口，点一条切过去（macOS 的窗口菜单）
        private void AddWindowList(ContextMenu cm)
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            uint me = NativeMethods.GetCurrentProcessId();
            int count = 0;
            var found = new System.Collections.Generic.List<MenuItem>();
            try
            {
                NativeMethods.EnumWindows(delegate(IntPtr h, IntPtr p)
                {
                    if (count >= 15) return false;
                    if (!NativeMethods.IsWindowVisible(h)) return true;

                    int ex = (int)NativeMethods.GetWindowLong(h, -20);        // GWL_EXSTYLE
                    if ((ex & 0x00000080) != 0) return true;                  // WS_EX_TOOLWINDOW：浮动条、提示框
                    if ((ex & 0x00000008) != 0) return true;                  // WS_EX_NOACTIVATE

                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(h, out pid);
                    if (pid == me) return true;                               // 自己的窗口不算

                    var cls = new StringBuilder(64);
                    NativeMethods.GetClassName(h, cls, cls.Capacity);
                    string c = cls.ToString();
                    if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd"
                        || c == "Windows.UI.Core.CoreWindow" || c == "SysShadow" || c == "ForegroundStaging")
                        return true;

                    int len = NativeMethods.GetWindowTextLength(h);
                    if (len <= 0) return true;
                    var sb = new StringBuilder(len + 2);
                    NativeMethods.GetWindowText(h, sb, sb.Capacity);
                    string t = sb.ToString().Trim();
                    if (t.Length == 0) return true;
                    if (t.Length > 34) t = t.Substring(0, 33) + "…";

                    // 勾选态走 Tag：DarkMenu 的模板会用 Tag 画左边那一列 ✓（写在 Header 里会被当成正文，还可能被吃掉前导空格）
                    var mi = new MenuItem { Tag = (h == fg ? "✓" : ""), Header = t.Replace("_", "__") };
                    IntPtr hh = h;
                    mi.Click += (s, e) =>
                    {
                        try
                        {
                            if (NativeMethods.IsIconic(hh)) NativeMethods.ShowWindow(hh, 9);   // SW_RESTORE
                            BringToFront(hh);
                        }
                        catch { }
                    };
                    found.Add(mi);
                    count++;
                    return true;
                }, IntPtr.Zero);
            }
            catch { }

            if (found.Count == 0)
            {
                cm.Items.Add(new MenuItem { Header = "（没有其它窗口）", IsEnabled = false });
                return;
            }
            foreach (var mi in found) cm.Items.Add(mi);
        }

        // 从后台进程抢前台：先把自己和当前前台的输入队列接上，SetForegroundWindow 才不会被系统拦掉
        private static void BringToFront(IntPtr h)
        {
            try
            {
                uint dummy;
                IntPtr fg = NativeMethods.GetForegroundWindow();
                uint fgTid = fg == IntPtr.Zero ? 0 : NativeMethods.GetWindowThreadProcessId(fg, out dummy);
                uint myTid = NativeMethods.GetCurrentThreadId();
                bool join = fgTid != 0 && fgTid != myTid;
                if (join) NativeMethods.AttachThreadInput(fgTid, myTid, true);
                NativeMethods.SetForegroundWindow(h);
                if (join) NativeMethods.AttachThreadInput(fgTid, myTid, false);
            }
            catch { }
        }

        private ContextMenu BuildToolsMenu()
        {
            var cm = NewMenu();

            var lp = new MenuItem { Header = "启动台    Ctrl+Alt+Space" };
            lp.Click += (s, e) => DockManager.OpenLaunchpadPrimary();
            cm.Items.Add(lp);

            var set = new MenuItem { Header = "Dock 设置…" };
            set.Click += (s, e) => DockManager.OpenSettings(null);
            cm.Items.Add(set);
            cm.Items.Add(new Separator());

            var bar = DarkMenu.Toggle("顶部菜单栏", DockManager.Config != null && DockManager.Config.MenuBar, delegate(bool on)
            {
                if (DockManager.Config == null) return;
                DockManager.Config.MenuBar = on;
                try { DockManager.Config.Save(); } catch { }
                DockManager.ReloadAll();
            });
            cm.Items.Add(bar);

            var autoHide = DarkMenu.Toggle("菜单栏鼠标离开自动收起", DockManager.Config != null && DockManager.Config.MenuBarAutoHide, delegate(bool on)
            {
                if (DockManager.Config == null) return;
                DockManager.Config.MenuBarAutoHide = on;
                try { DockManager.Config.Save(); } catch { }
                DockManager.ReloadAll();
            });
            cm.Items.Add(autoHide);

            var tb = DarkMenu.Toggle("隐藏系统任务栏", DockManager.Config != null && DockManager.Config.HideTaskbar, delegate(bool on)
            {
                if (DockManager.Config == null) return;
                DockManager.Config.HideTaskbar = on;
                try { DockManager.Config.Save(); } catch { }
                DockManager.ApplySystemSettings();
            });
            cm.Items.Add(tb);
            cm.Items.Add(new Separator());

            var dir = new MenuItem { Header = "打开 Dock 目录" };
            dir.Click += (s, e) =>
            {
                try { Process.Start("explorer.exe", AppDomain.CurrentDomain.BaseDirectory); } catch { }
            };
            cm.Items.Add(dir);
            cm.Items.Add(new Separator());

            var lockPc = new MenuItem { Header = "锁屏    Ctrl+Alt+L" };
            lockPc.Click += (s, e) => Power.Lock();
            cm.Items.Add(lockPc);

            var mute = new MenuItem { Header = "静音开关    Ctrl+Alt+M" };
            mute.Click += (s, e) => AudioControl.SetMute(!AudioControl.Muted);
            cm.Items.Add(mute);

            var cap = new MenuItem { Header = "截屏    Ctrl+Alt+K" };
            cap.Click += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true }); } catch { }
            };
            cm.Items.Add(cap);
            cm.Items.Add(new Separator());

            var sleep = new MenuItem { Header = "睡眠" };
            sleep.Click += (s, e) => Power.Sleep();
            cm.Items.Add(sleep);

            var rest = new MenuItem { Header = "重启…" };
            rest.Click += (s, e) => Power.Confirm("重启", Power.Restart);
            cm.Items.Add(rest);

            var off = new MenuItem { Header = "关机…" };
            off.Click += (s, e) => Power.Confirm("关机", Power.Shutdown);
            cm.Items.Add(off);
            return cm;
        }

        private ContextMenu BuildHelpMenu()
        {
            var cm = NewMenu();
            // 快捷键直接平铺：自绘的 MenuItem 模板没有 Popup 段，做不了二级子菜单
            cm.Items.Add(KeyRow("Ctrl + Alt + Space", "启动台", 0x20));
            cm.Items.Add(KeyRow("Ctrl + Alt + K", "截屏", 0x4B));
            cm.Items.Add(KeyRow("Ctrl + Alt + L", "锁屏", 0x4C));
            cm.Items.Add(KeyRow("Ctrl + Alt + M", "静音开关", 0x4D));
            cm.Items.Add(new Separator());
            var doc = new MenuItem { Header = "使用说明" };
            doc.Click += (s, e) =>
            {
                try
                {
                    string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "使用说明.md");
                    if (File.Exists(f)) Process.Start("explorer.exe", "\"" + f + "\"");
                }
                catch { }
            };
            cm.Items.Add(doc);

            var about = new MenuItem { Header = "关于豆包 Dock" };
            about.Click += (s, e) => ShowAbout();
            cm.Items.Add(about);
            return cm;
        }

        private static void WithForeground(Action<IntPtr> act)
        {
            try
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                if (fg == IntPtr.Zero) return;
                uint pid;
                NativeMethods.GetWindowThreadProcessId(fg, out pid);
                if (pid == NativeMethods.GetCurrentProcessId()) return;   // 自己的窗口不参与
                act(fg);
            }
            catch { }
        }

        // 快捷键清单里的一行：抢到了打 ✓，被别的程序占了留空并提示（菜单打开时现查一次）
        private static MenuItem KeyRow(string combo, string what, uint vk)
        {
            bool ok = Hotkey.Bound(vk);
            var mi = new MenuItem
            {
                Header = combo + "  ·  " + what + (ok ? "" : "（未注册）"),
                Tag = ok ? "✓" : "",
                IsEnabled = false
            };
            return mi;
        }

        private void ShowAbout()
        {
            try
            {
                var p = Process.GetCurrentProcess();
                string t = "豆包 Dock\n\n"
                    + "仿 macOS 桌面：顶部菜单栏 + 底部 Dock + 启动台\n"
                    + "版本 " + File.GetLastWriteTime(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DoubaoDock.exe")).ToString("yyyy-MM-dd HH:mm") + "\n"
                    + "内存 " + Math.Round(p.WorkingSet64 / 1024.0 / 1024.0, 1) + " MB";
                MessageBox.Show(t, "关于豆包 Dock", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch { }
        }

        // ---------------- 状态刷新 ----------------

        private void Refresh()
        {
            try { UpdateClock(); } catch { }
            try { UpdateAppName(); } catch { }
            try { UpdateFullscreen(); } catch { }
        }

        private void UpdateClock()
        {
            var now = DateTime.Now;
            string wk = "周" + "日一二三四五六"[(int)now.DayOfWeek];
            string t = now.ToString("HH:mm") + "  " + wk;
            if (t != _lastClock) { _lastClock = t; _clock.Text = t; }

            try { UpdateVolumeIcon(); } catch { }
            try { UpdateBattery(); } catch { }
        }

        // 音量图标：每 4 拍（约 3 秒）读一次系统音量，别每 700ms 都去敲 COM
        private void UpdateVolumeIcon()
        {
            if (_dragging) return;
            if ((_volTick++ % 4) != 0) return;
            int pct = AudioControl.Volume;
            if (pct < 0) return;
            bool muted = AudioControl.Muted;
            PaintVolume(pct, muted);       // 顺手把打开着的面板也对齐
            _lastPct = pct;
        }

        private void UpdateBattery()
        {
            // 没有电池的台机整块不显示，免得留一个孤零零的符号
            if (!_hasBattery) { if (_batt.Visibility != Visibility.Collapsed) _batt.Visibility = Visibility.Collapsed; return; }
            var ps = new NativeMethods.POWERSTATUS();
            ps.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.POWERSTATUS));
            if (!NativeMethods.GetSystemPowerStatus(ref ps)) return;
            int pct = ps.BatteryLifePercent;
            if (ps.BatteryFlag == 128 || pct > 100) { _batt.Text = ""; return; }        // 台机没电池
            string glyph = pct >= 95 ? "\uE83F" : pct >= 70 ? "\uE850" : pct >= 40 ? "\uE851"
                           : pct >= 10 ? "\uE852" : "\uE853";
            if (ps.ACLineStatus == 1) glyph = "\uE83E";                     // 充电中
            _batt.Text = glyph + " " + (pct + "%");
        }

        // 前台应用名：取窗口标题最后一段（"文档 - Word" → "Word"），桌面显示「桌面」
        private void UpdateAppName()
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero) return;
            var cls = new StringBuilder(96);
            NativeMethods.GetClassName(fg, cls, 96);
            string c = cls.ToString();
            if (c == "Progman" || c == "WorkerW") { SetApp("桌面"); return; }

            uint pid;
            NativeMethods.GetWindowThreadProcessId(fg, out pid);
            if (pid == NativeMethods.GetCurrentProcessId()) return;   // 自己的窗口不改名字

            var sb = new StringBuilder(256);
            NativeMethods.GetWindowText(fg, sb, 256);
            string title = sb.ToString().Trim();
            if (title.Length == 0) return;

            string name = title;
            int cut = title.LastIndexOf(" - ", StringComparison.Ordinal);
            if (cut > 0) name = title.Substring(cut + 3);
            else
            {
                int cut2 = title.LastIndexOf(" — ", StringComparison.Ordinal);
                if (cut2 > 0) name = title.Substring(cut2 + 3);
            }
            if (name.Length > 28) name = name.Substring(0, 28) + "…";
            SetApp(name);
        }

        private void SetApp(string name)
        {
            if (_appName == null) return;
            if (_appName.Text != name) _appName.Text = name;
        }

        // 真全屏（视频、游戏）时整条滑出屏幕，别压在画面上
        private void UpdateFullscreen()
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            bool full = false;
            if (fg != IntPtr.Zero)
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(fg, out pid);
                if (pid != NativeMethods.GetCurrentProcessId())
                {
                    var r = new NativeMethods.RECT();
                    if (NativeMethods.GetWindowRect(fg, out r))
                    {
                        int style = (int)NativeMethods.GetWindowLong(fg, -16);   // GWL_STYLE
                        bool caption = (style & 0x00C00000) != 0;               // WS_CAPTION
                        // 最大化窗口一律不算全屏：豆包、Chrome 这类无边框自绘标题栏的窗口最大化后
                        // 矩形正好等于屏幕、又没 WS_CAPTION，以前会被当成全屏 → 菜单栏整条滑走就再也不回来。
                        bool zoomed = NativeMethods.IsZoomed(fg);
                        full = !zoomed && !caption
                            && Math.Abs(r.Left - _area.PxX) <= 2 && Math.Abs(r.Top - _area.PxY) <= 2
                            && Math.Abs((r.Right - r.Left) - _area.PxW) <= 2
                            && Math.Abs((r.Bottom - r.Top) - _area.PxH) <= 2;
                    }
                }
            }

            // 真全屏的时候，鼠标碰到屏幕上沿也把条子临时露出来（菜单开着就一直留着）
            bool peek = false;
            if (full)
            {
                bool hold = _menuOpen > 0 || (_volPopup != null && _volPopup.IsOpen);
                NativeMethods.POINT cp;
                bool atTop = NativeMethods.GetCursorPos(out cp) && cp.Y < _barPx;
                peek = hold || atTop;
            }

            bool off = full && !peek;
            bool wasOff = _slideHidden;
            _fsFull = full;
            _fsPeek = peek;
            _slideHidden = off;
            if (off == wasOff) return;

            // 用 SetWindowPos 直接挪，不走动画：全屏切换时动画反而显得拖
            try
            {
                var h = new WindowInteropHelper(this).Handle;
                if (h == IntPtr.Zero) return;
                double scale = _area.W > 0 ? _area.PxW / _area.W : 1.0;
                int y = (int)Math.Round((double)_area.PxY + (off ? -BarH * scale : 0));
                NativeMethods.SetWindowPos(h, IntPtr.Zero, _area.PxX, y,
                    (int)_area.PxW, (int)_barPx,
                    NativeMethods.SWP_NOACTIVATE | 0x0004);   // SWP_NOZORDER
            }
            catch { }
        }

        // ---------------- 定位 ----------------
        // 不走 SHAppBarMessage：工作区本来就是我们自己在管（DockManager.EnsureFullWorkArea），
        // 再注册一个 appbar 会和它互相把位置推来推去（实测会被挤到 y=39）。
        // 这里只负责把自己钉在屏幕顶端。

        private void InitBounds()
        {
            PinTop(false);
        }

        internal void SetBarPos() { PinTop(_slideHidden || _autoHidden); }

        // ---------------- 鼠标离开自动收起 ----------------

        private void AutoTick()
        {
            try
            {
                bool auto = DockManager.Config != null && DockManager.Config.MenuBarAutoHide;

                // 动画标志的看门狗：万一哪次动画没走完，500ms 后强制清掉，不让它卡死后续的显隐
                if (_animRunning && (DateTime.Now - _animAt).TotalMilliseconds > 500)
                {
                    _animRunning = false;
                    try { BeginAnimation(Window.TopProperty, null); } catch { }
                    PinTop(_slideHidden || _autoHidden);
                }

                // 兜底自愈放在最前面：没全屏、也没主动收起、也没在动画里，条子却在屏幕外 → 直接钉回来。
                // 位置状态一旦卡住，用户就会觉得「菜单栏又不见了」，所以这条不看 auto 开关。
                if (!_fsFull && !_autoHidden && !_animRunning && Top < -1)
                {
                    _slideHidden = false;
                    PinTop(false);
                    return;
                }

                if (!auto)
                {
                    if (_autoHidden) { _autoHidden = false; SlideTo(false); }
                    return;
                }
                if (_slideHidden || _animRunning) return;      // 真全屏滑走由 UpdateFullscreen 负责

                NativeMethods.POINT p;
                if (!NativeMethods.GetCursorPos(out p)) return;

                bool hold = _menuOpen > 0 || (_volPopup != null && _volPopup.IsOpen);
                bool overBar = p.Y < _barPx + 2;

                if (!_autoHidden)
                {
                    if (!hold && !overBar) { _autoHidden = true; SlideTo(true); }
                }
                else if (p.Y <= 6)
                {
                    _autoHidden = false;
                    SlideTo(false);
                }
            }
            catch { }
        }

        // 收起就完全移出屏幕（和 macOS 一样），鼠标碰到屏幕最上面 6px 再拉下来。
        // 以前这里用 150ms 的 Top 动画：条子已经在屏幕外的时候，WPF 的动画时钟有时不推进，
        // Completed 永远不来，_animRunning 就卡在 true —— 于是「鼠标碰顶边它也不下来」。
        // 现在直接落位（外加清一次残留动画），一次到位，不再有中间态。
        private void SlideTo(bool hidden)
        {
            try
            {
                BeginAnimation(Window.TopProperty, null);   // 摘掉可能还握着的动画，否则 Top 会被它按住
                double to = _area.Y - (hidden ? BarH : 0);  // Window.Top 是 DIP，用 BarH 不用 _barPx
                Top = to;
                PinTop(hidden);
                _animRunning = false;
            }
            catch { _animRunning = false; }
        }

        private void PinTop(bool offscreen)
        {
            try
            {
                var h = new WindowInteropHelper(this).Handle;
                if (h == IntPtr.Zero) return;
                int y = offscreen ? _area.PxY - (int)_barPx : _area.PxY;
                NativeMethods.SetWindowPos(h, NativeMethods.HWND_TOPMOST, _area.PxX, y, _area.PxW, (int)_barPx,
                    NativeMethods.SWP_NOACTIVATE | 0x0004);   // SWP_NOZORDER == 0x0004，这里用 TOPMOST 定位
            }
            catch { }
        }

        protected override void OnClosed(EventArgs e)
        {
            try { _tick.Stop(); } catch { }
            base.OnClosed(e);
        }
    }
}

// 控制中心那行系统状态：CPU / 内存 / 磁盘，全部走内核接口，不装性能计数器
internal static class SysStat
{
    [StructLayout(LayoutKind.Sequential)]
    private struct FT { public uint Low; public uint High; }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FT idle, out FT kernel, out FT user);

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile;
        public ulong ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buf);

    private static ulong ToU64(FT f) { return ((ulong)f.High << 32) | f.Low; }

    private static ulong _lastIdle, _lastBusy;
    private static bool _hasSample;

    // 两次采样的差值算占用率；第一次调用只记基线，返回 0
    public static double CpuPercent()
    {
        FT idle, kern, user;
        if (!GetSystemTimes(out idle, out kern, out user)) return 0;
        ulong i = ToU64(idle), k = ToU64(kern), u = ToU64(user);
        ulong busy = k + u - i;          // kernel 里已经含 idle，减掉才是真忙
        double pct = 0;
        if (_hasSample && busy > _lastBusy)
        {
            ulong dIdle = i - _lastIdle, dBusy = busy - _lastBusy;
            ulong dTotal = dIdle + dBusy;
            if (dTotal > 0) pct = dBusy * 100.0 / dTotal;
        }
        _lastIdle = i; _lastBusy = busy; _hasSample = true;
        return Math.Max(0, Math.Min(100, pct));
    }

    public static void Memory(out ulong usedBytes, out ulong totalBytes)
    {
        var m = new MEMORYSTATUSEX();
        m.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
        usedBytes = 0; totalBytes = 0;
        if (!GlobalMemoryStatusEx(ref m)) return;
        totalBytes = m.ullTotalPhys;
        usedBytes = m.ullTotalPhys - m.ullAvailPhys;
    }

    public static string FreeGB(string drive)
    {
        try
        {
            var d = new DriveInfo(drive);
            return Math.Round(d.AvailableFreeSpace / 1073741824.0).ToString("0");
        }
        catch { return "-"; }
    }
}
