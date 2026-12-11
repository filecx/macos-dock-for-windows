using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Ellipse = System.Windows.Shapes.Ellipse;

namespace DoubaoDock
{
    // 壁纸磨砂底：直接拿系统壁纸做底，缩到 1/6 再二级降采样模糊，缓存复用
    internal static class Backdrop
    {
        private static ImageSource _cache = null;
        private static string _key = "";

        internal static ImageSource Get(int pxW, int pxH)
        {
            string wp = WallpaperPath();
            string key = (wp == null ? "screen" : wp) + "|" + (wp != null ? SafeTicks(wp) : "0") + "|" + pxW + "x" + pxH;
            if (_cache != null && key == _key) return _cache;

            ImageSource src = null;
            if (wp != null) src = FromFile(wp, pxW, pxH);
            if (src == null) src = FromScreen(pxW, pxH);
            _cache = src;
            _key = key;
            return src;
        }

        // 启动台关掉后丢掉壁纸底图：整屏 BGRA 是十几 MB 的大对象，留着白占内存
        internal static void Drop()
        {
            _cache = null;
            _key = "";
        }

        private static string SafeTicks(string p)
        {
            try { return File.GetLastWriteTimeUtc(p).Ticks.ToString(); } catch { return "0"; }
        }

        private static string WallpaperPath()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
                {
                    if (k != null)
                    {
                        string v = k.GetValue("WallPaper") as string;
                        if (!string.IsNullOrEmpty(v) && File.Exists(v)) return v;
                    }
                }
            }
            catch { }
            try
            {
                string tp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Windows\Themes\TranscodedWallpaper");
                if (File.Exists(tp)) return tp;
            }
            catch { }
            return null;
        }

        private static ImageSource FromFile(string file, int pxW, int pxH)
        {
            try
            {
                // 按 640 宽解码，不碰原图（4K 壁纸整张解码要几百毫秒）
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.UriSource = new Uri(file, UriKind.Absolute);
                bi.DecodePixelWidth = 640;
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.EndInit();
                int w = bi.PixelWidth, h = bi.PixelHeight;
                if (w <= 0 || h <= 0) return null;
                var buf = new byte[w * h * 4];
                bi.CopyPixels(buf, w * 4, 0);

                var bmp = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                var data = bmp.LockBits(new System.Drawing.Rectangle(0, 0, w, h),
                    System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                System.Runtime.InteropServices.Marshal.Copy(buf, 0, data.Scan0, buf.Length);
                bmp.UnlockBits(data);

                ImageSource r = Build(bmp, pxW, pxH);
                bmp.Dispose();
                return r;
            }
            catch { return null; }
        }

        private static ImageSource FromScreen(int pxW, int pxH)
        {
            try
            {
                using (var b = new System.Drawing.Bitmap(pxW, pxH, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                {
                    using (var g = System.Drawing.Graphics.FromImage(b))
                        g.CopyFromScreen(0, 0, 0, 0, new System.Drawing.Size(pxW, pxH));
                    return Build(b, pxW, pxH);
                }
            }
            catch { return null; }
        }

        // 缩到 1/6 → 多轮“缩小再放大”当成柔化 → 输出 32bpp 的 BitmapSource
        private static ImageSource Build(System.Drawing.Bitmap src, int pxW, int pxH)
        {
            int tw = Math.Max(8, pxW / 10), th = Math.Max(8, pxH / 10);
            System.Drawing.Bitmap cur = ResizeCover(src, tw, th);
            try
            {
                for (int pass = 0; pass < 4; pass++)
                {
                    int sw = Math.Max(4, cur.Width / 2), sh = Math.Max(4, cur.Height / 2);
                    System.Drawing.Bitmap half = ResizePlain(cur, sw, sh);
                    System.Drawing.Bitmap back = ResizePlain(half, cur.Width, cur.Height);
                    half.Dispose();
                    cur.Dispose();
                    cur = back;
                }
                return ToSource(cur);
            }
            finally
            {
                cur.Dispose();
            }
        }

        // 等比铺满（裁切多余），避免启动台里壁纸被拉伸变形
        private static System.Drawing.Bitmap ResizeCover(System.Drawing.Bitmap src, int w, int h)
        {
            var dst = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = System.Drawing.Graphics.FromImage(dst))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.Clear(System.Drawing.Color.Black);
                double sx = (double)w / src.Width, sy = (double)h / src.Height;
                double s = Math.Max(sx, sy);
                int dw = Math.Max(1, (int)(src.Width * s)), dh = Math.Max(1, (int)(src.Height * s));
                g.DrawImage(src, new System.Drawing.Rectangle((w - dw) / 2, (h - dh) / 2, dw, dh));
            }
            return dst;
        }

        private static System.Drawing.Bitmap ResizePlain(System.Drawing.Bitmap src, int w, int h)
        {
            var dst = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = System.Drawing.Graphics.FromImage(dst))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
                g.DrawImage(src, new System.Drawing.Rectangle(0, 0, w, h));
            }
            return dst;
        }

        private static ImageSource ToSource(System.Drawing.Bitmap bmp)
        {
            IntPtr hb = bmp.GetHbitmap();
            try
            {
                var bs = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                    hb, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                bs.Freeze();
                return bs;
            }
            finally
            {
                try { DeleteObject(hb); } catch { }
            }
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr h);
    }

    // 图标后台线程提取：界面先出格子，图标晚几十毫秒补上，用户感受不到等待
    internal static class IconLoader
    {
        private static readonly Queue<object[]> Q = new Queue<object[]>();
        private static readonly object L = new object();
        private static Thread _t;
        private static int _threads = 0;
        private static string _dir;
        private static readonly Dictionary<string, string> TgtCache = new Dictionary<string, string>();

        private static string CacheDir
        {
            get
            {
                if (_dir == null)
                {
                    _dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icons");
                    try { if (!Directory.Exists(_dir)) Directory.CreateDirectory(_dir); } catch { }
                }
                return _dir;
            }
        }

        // 快捷方式路径 + 修改时间 决定缓存文件名，快捷方式变了缓存自动失效
        internal static string CacheKey(string path)
        {
            long ticks = 0;
            try { ticks = File.GetLastWriteTimeUtc(path).Ticks; } catch { }
            using (var md5 = System.Security.Cryptography.MD5.Create())
            {
                var buf = System.Text.Encoding.UTF8.GetBytes(path.ToLowerInvariant() + "|" + ticks);
                var h = md5.ComputeHash(buf);
                var sb = new StringBuilder();
                foreach (var b in h) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        internal static ImageSource LoadFromDisk(string key)
        {
            try
            {
                string f = Path.Combine(CacheDir, key + ".png");
                if (!File.Exists(f)) return null;
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.UriSource = new Uri(f);
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch { return null; }
        }

        private static void SaveToDisk(string key, ImageSource src)
        {
            try
            {
                var bs = src as BitmapSource;
                if (bs == null) return;
                int w = 96, h = Math.Max(1, (int)(96.0 * bs.PixelHeight / Math.Max(1, bs.PixelWidth)));
                var tb = new TransformedBitmap(bs, new ScaleTransform(96.0 / Math.Max(1, bs.PixelWidth), 96.0 / Math.Max(1, bs.PixelWidth)));
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(tb));
                using (var fs = File.Create(Path.Combine(CacheDir, key + ".png")))
                    enc.Save(fs);
            }
            catch { }
        }

        public static void Request(string key, DockItem it, Image img)
        {
            lock (L)
            {
                Q.Enqueue(new object[] { key, it.Path, it.Target ?? "", new WeakReference(img) });
                if (_threads < 3)
                {
                    _threads++;
                    var t = new Thread(Loop);
                    t.IsBackground = true;
                    t.Priority = ThreadPriority.BelowNormal;
                    t.SetApartmentState(ApartmentState.STA);   // 壳接口要求 STA
                    t.Start();
                }
                Monitor.PulseAll(L);
            }
        }

        private static void Loop()
        {
            while (true)
            {
                object[] job;
                lock (L)
                {
                    while (Q.Count == 0) Monitor.Wait(L);
                    job = Q.Dequeue();
                }
                try
                {
                    var imgRef = (WeakReference)job[3];
                    if (imgRef.Target == null) continue;

                    string path = (string)job[1];
                    string tgt = (string)job[2];
                    string key = (string)job[0];

                    // 先看磁盘缓存，命中就完全跳过取图标
                    ImageSource src = LoadFromDisk(key);
                    if (src == null)
                    {
                        // 直接把快捷方式本身交给壳接口，.lnk 里的图标位置会被一起解析；
                        // 只有壳接口拿不到时才去解析目标 exe，省掉一百多次 COM 调用
                        src = DockWindow.LoadIcon(path, "");
                        if (src == null && !string.IsNullOrEmpty(tgt))
                            src = DockWindow.LoadIcon(path, tgt);
                        if (src == null) continue;
                        if (!src.IsFrozen) src.Freeze();
                        SaveToDisk(key, src);
                    }

                    ImageSource frozen = src;
                    Application.Current.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        LaunchpadWindow.PutIcon(key, frozen);
                        var im = imgRef.Target as Image;
                        if (im != null)
                        {
                            im.Source = frozen;
                            im.Clip = new RectangleGeometry(
                                new Rect(0, 0, LaunchpadWindow.IconSize, LaunchpadWindow.IconSize),
                                LaunchpadWindow.IconSize * 0.22, LaunchpadWindow.IconSize * 0.22);
                            // 真图标到了就把字母占位撤掉
                            var host = im.Parent as Panel;
                            if (host != null)
                            {
                                foreach (var ch in host.Children)
                                {
                                    var b = ch as Border;
                                    if (b != null && "ph".Equals(b.Tag as string)) b.Visibility = Visibility.Collapsed;
                                }
                            }
                        }
                    }), DispatcherPriority.Background);
                }
                catch { }
            }
        }
    }

    // 全屏启动台：顶部分类条 + 可滚动分类网格；Esc 或点空白退出
    internal class LaunchpadWindow : Window
    {
        private const double TileW = 112;
        private const double TileH = 106;
        private const double IconS = 70;
        private const double GapX = 4;
        private const double GapY = 8;
        private const double SectHead = 34;
        private const double SectGap = 18;
        private const double ContentTop = 156;

        private static readonly Dictionary<string, ImageSource> IconCache = new Dictionary<string, ImageSource>();
        internal const double IconSize = IconS;

        internal static void PutIcon(string key, ImageSource src)
        {
            if (!IconCache.ContainsKey(key)) IconCache[key] = src;
        }

        private List<DockItem> _all = new List<DockItem>();
        private List<DockItem> _result = new List<DockItem>();
        private string _cat = "全部";

        private Canvas _root;
        private Canvas _content;
        private Grid _view;
        private Canvas _chipHost;
        private TextBox _search;
        private TextBlock _placeholder;
        private TextBlock _empty;
        private Border _bar;
        private readonly List<Border> _chips = new List<Border>();
        private readonly List<string> _chipNames = new List<string>();

        private double _W, _H, _X, _Y, _viewH;
        private double _scroll, _scrollTarget, _contentH;
        private DispatcherTimer _scrollTimer;
        private Border _scrimTop, _scrimBot;
        private readonly List<double> _rowTops = new List<double>();
        private int _cols = 8;
        private bool _closing, _dimDown, _armed;

        // 淡出中的窗口 IsVisible 还是 true，这时候再来一次「打开」会被当成“已开着”，
        // 于是新的启动台永远不出来。外面必须先看这个。
        internal bool IsClosing { get { return _closing; } }
        private readonly Stopwatch _sw = Stopwatch.StartNew();

        private struct Slot { public DockItem Item; public double X, Y; }
        private List<Slot> _queue = new List<Slot>();
        private int _qi, _pumpGen;

        private string _initialQuery;

        public LaunchpadWindow(double dipX, double dipY, double dipW, double dipH, int pxW, int pxH)
            : this(dipX, dipY, dipW, dipH, pxW, pxH, null) { }

        public LaunchpadWindow(double dipX, double dipY, double dipW, double dipH, int pxW, int pxH, string initialQuery)
        {
            _X = dipX; _Y = dipY; _W = dipW; _H = dipH;
            _initialQuery = initialQuery;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = _X; Top = _Y; Width = _W; Height = _H;
            Opacity = 0;

            var root = new Canvas { Background = null };
            Content = root;
            _root = root;

            var shot = Backdrop.Get(pxW, pxH);
            if (shot != null)
            {
                var bg = new Image { Width = _W, Height = _H, Stretch = Stretch.Fill, Source = shot, IsHitTestVisible = false };
                RenderOptions.SetBitmapScalingMode(bg, BitmapScalingMode.HighQuality);
                root.Children.Add(bg);
            }
            var dim = new Border
            {
                Width = _W,
                Height = _H,
                Background = new LinearGradientBrush(
                    Color.FromArgb(shot != null ? (byte)170 : (byte)242, 11, 12, 16),
                    Color.FromArgb(shot != null ? (byte)212 : (byte)250, 4, 5, 8), 90)
            };
            // 「点空白关闭」只认窗口站稳之后真正按下又抬起的点击。
            // 窗口刚出现时系统可能补发一个成对的按下/抬起（上个窗口结束点击的余波），
            // 以前会被当成真实点击，一开就关，还留下透明的僵尸窗口。
            dim.MouseLeftButtonDown += (s, e) => { if (_armed) _dimDown = true; };
            dim.MouseLeftButtonUp += (s, e) =>
            {
                bool real = _dimDown; _dimDown = false;
                if (real && _armed) CloseWithFade(0);
            };
            root.Children.Add(dim);

            // 搜索框
            var boxBg = new Border
            {
                Width = 420, Height = 42,
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 0, 16, 0)
            };
            var g = new Grid();
            _search = new TextBox
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = Brushes.White, CaretBrush = Brushes.White, FontSize = 14.5,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(0)
            };
            _placeholder = new TextBlock
            {
                Text = "搜索应用", Foreground = new SolidColorBrush(Color.FromArgb(105, 255, 255, 255)),
                FontSize = 14.5, FontFamily = new FontFamily("Microsoft YaHei UI"),
                VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
            };
            g.Children.Add(_search);
            g.Children.Add(_placeholder);
            boxBg.Child = g;
            Canvas.SetLeft(boxBg, (_W - 420) / 2);
            Canvas.SetTop(boxBg, 44);
            root.Children.Add(boxBg);

            // 分类条
            _chipHost = new Canvas { Width = _W, Height = 40 };
            Canvas.SetLeft(_chipHost, 0);
            Canvas.SetTop(_chipHost, 98);
            root.Children.Add(_chipHost);

            // 内容区（滚动）
            _viewH = _H - ContentTop - 46;
            _view = new Grid { Width = _W, Height = _viewH, ClipToBounds = true, Background = Brushes.Transparent };
            Canvas.SetLeft(_view, 0);
            Canvas.SetTop(_view, ContentTop);
            root.Children.Add(_view);

            _content = new Canvas { Width = _W, Height = _viewH };
            var trans = new TranslateTransform(0, 0);
            _content.RenderTransform = trans;
            _view.Children.Add(_content);

            // 上下边缘的柔和遮罩：内容滚到边上不会突兀地被切断
            _scrimTop = new Border
            {
                Width = _W, Height = 30, IsHitTestVisible = false, Opacity = 0,
                VerticalAlignment = VerticalAlignment.Top,
                Background = new LinearGradientBrush(Color.FromArgb(172, 8, 9, 12), Color.FromArgb(0, 8, 9, 12), 90)
            };
            _view.Children.Add(_scrimTop);

            _scrimBot = new Border
            {
                Width = _W, Height = 46, IsHitTestVisible = false, Opacity = 0,
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = new LinearGradientBrush(Color.FromArgb(0, 8, 9, 12), Color.FromArgb(226, 8, 9, 12), 90)
            };
            _view.Children.Add(_scrimBot);

            _empty = new TextBlock
            {
                Text = "没有找到应用", Foreground = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)),
                FontSize = 16, FontFamily = new FontFamily("Microsoft YaHei UI"), Visibility = Visibility.Collapsed
            };
            Canvas.SetLeft(_empty, _W / 2 - 50);
            Canvas.SetTop(_empty, ContentTop + 120);
            root.Children.Add(_empty);

            // 滚动指示条
            _bar = new Border
            {
                Width = 4,
                Height = 60,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)),
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            root.Children.Add(_bar);

            var tip = new TextBlock
            {
                Text = "点空白或 Esc 退出   ·   滚轮滚动   ·   ← → 切分类   ·   输入即搜索",
                Foreground = new SolidColorBrush(Color.FromArgb(94, 255, 255, 255)),
                FontSize = 11.5, FontFamily = new FontFamily("Microsoft YaHei UI")
            };
            Canvas.SetLeft(tip, 26);
            Canvas.SetTop(tip, _H - 30);
            root.Children.Add(tip);

            _search.TextChanged += (s, e) =>
            {
                _placeholder.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                ApplyFilter();
            };
            PreviewKeyDown += OnKey;

            // 搜索框、胶囊这些子控件会先把滚轮吃掉，所以提前在窗口层接管
            PreviewMouseWheel += (s, e) =>
            {
                ScrollRows(e.Delta > 0 ? -1 : 1, 1);
                e.Handled = true;
            };

            Loaded += (s, e) =>
            {
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
                // 站稳 600ms 之后才接受「点空白关闭」
                var arm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
                arm.Tick += delegate { arm.Stop(); _armed = true; };
                arm.Start();
                Activate();
                Keyboard.Focus(_search);
                // 从图标右键「在启动台里搜索」进来时，先把关键词填好
                if (!string.IsNullOrEmpty(_initialQuery))
                {
                    _search.Text = _initialQuery;
                    _search.CaretIndex = _search.Text.Length;
                }
                // 扫描已装应用要一两秒甚至更久（枚举 shell:AppsFolder 会卡），不能放在 Show 的
                // 消息泵里同步跑，否则窗口十几秒不出现。先让空启动台出来，再后台扫。
                var scanTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
                scanTimer.Tick += delegate
                {
                    scanTimer.Stop();
                    if (_closing) return;
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate
                    {
                        List<DockItem> list = null;
                        try { list = AppCatalog.Scan(); } catch { }
                        try
                        {
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                if (_closing) return;
                                _all = list ?? new List<DockItem>();
                                ApplyFilter();
                            }));
                        }
                        catch { }
                    });
                };
                scanTimer.Start();
            };
        }

        // 让「在启动台里搜索」这种外部入口能把关键词塞进来（窗口已经开着时走这里）
        public void SetQuery(string q)
        {
            if (_search == null) { _initialQuery = q; return; }
            _search.Text = q ?? "";
            try { _search.CaretIndex = _search.Text.Length; Keyboard.Focus(_search); } catch { }
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { CloseWithFade(0); e.Handled = true; return; }
            if (e.Key == Key.Enter)
            {
                if (_result.Count > 0) { Launch(_result[0]); CloseWithFade(120); }
                e.Handled = true; return;
            }
            if (e.Key == Key.Right) { StepChip(1); e.Handled = true; return; }
            if (e.Key == Key.Left) { StepChip(-1); e.Handled = true; return; }
            if (e.Key == Key.Down || e.Key == Key.PageDown) { ScrollRows(1, 3); e.Handled = true; return; }
            if (e.Key == Key.Up || e.Key == Key.PageUp) { ScrollRows(-1, 3); e.Handled = true; return; }
        }

        private void ScrollBy(double delta)
        {
            int dir = delta < 0 ? 1 : -1;
            ScrollRows(dir, 1);
        }

        // 滚轮/翻页都按“行”走：一格一行，永远停在整行，不会半截图标也不会跳远
        private void ScrollRows(int dir, int count)
        {
            double max = Math.Max(0, _contentH - _viewH);
            if (max < 1 || _rowTops.Count == 0) return;
            double cur = _scrollTarget;
            for (int k = 0; k < count; k++)
            {
                double next = cur;
                if (dir > 0)
                {
                    for (int i = 0; i < _rowTops.Count; i++)
                        if (_rowTops[i] > cur + 6) { next = _rowTops[i]; break; }
                }
                else
                {
                    for (int i = _rowTops.Count - 1; i >= 0; i--)
                        if (_rowTops[i] < cur - 6) { next = _rowTops[i]; break; }
                }
                if (Math.Abs(next - cur) < 0.5) break;
                cur = next;
            }
            _scrollTarget = Math.Max(0, Math.Min(max, cur));
            if (_scrollTimer == null)
            {
                _scrollTimer = new DispatcherTimer(DispatcherPriority.Render);
                _scrollTimer.Interval = TimeSpan.FromMilliseconds(16);
                _scrollTimer.Tick += delegate { AnimScroll(); };
            }
            if (!_scrollTimer.IsEnabled) _scrollTimer.Start();
        }

        // 逐帧缓动，连续滚轮不打架（旧实现每次重新起动画会来回跳）
        private void AnimScroll()
        {
            double max = Math.Max(0, _contentH - _viewH);
            if (_scrollTarget > max) _scrollTarget = max;
            double d = _scrollTarget - _scroll;
            if (Math.Abs(d) < 0.4)
            {
                _scroll = _scrollTarget;
                ApplyScrollY();
                if (_scrollTimer != null) _scrollTimer.Stop();
                return;
            }
            _scroll += d * 0.30;
            ApplyScrollY();
        }

        // 吸附到最近的行首 / 分组标题，保证停下来时永远是完整的一行
        private double SnapRow(double target)
        {
            if (_rowTops.Count == 0) return target;
            double best = target, bestD = double.MaxValue;
            foreach (var v in _rowTops)
            {
                double d = Math.Abs(v - target);
                if (d < bestD) { bestD = d; best = v; }
            }
            return best;
        }

        private void ApplyScrollY()
        {
            var tt = _content.RenderTransform as TranslateTransform;
            if (tt != null) tt.Y = -_scroll;
            // 滚到哪儿就把那一带的 tile 补出来（已建过的不会重复建）
            EnsureBuilt(VisibleLimit());
            double max = Math.Max(0, _contentH - _viewH);
            if (_scrimTop != null)
                _scrimTop.Opacity = _scroll > 6 ? 1 : _scroll / 6.0;
            if (_scrimBot != null)
            {
                double left = max - _scroll;
                _scrimBot.Opacity = left > 8 ? 1 : Math.Max(0, left / 8.0);
            }
            UpdateScrollBar();
        }

        private void StepChip(int dir)
        {
            if (_chips.Count == 0) return;
            int i = _chipNames.IndexOf(_cat);
            if (i < 0) i = 0;
            i = (i + dir + _chips.Count) % _chips.Count;
            _cat = _chipNames[i];
            ApplyFilter();
        }

        // 分类条 + 内容一次算完
        private void ApplyFilter()
        {
            string q = (_search.Text ?? "").Trim().ToLowerInvariant();
            var sections = new List<KeyValuePair<string, List<DockItem>>>();

            if (q.Length > 0)
            {
                var hit = new List<DockItem>();
                foreach (var it in _all)
                {
                    if (it.Name.ToLowerInvariant().Contains(q)) { hit.Add(it); continue; }
                    string t = (it.Path ?? "") + " " + (it.Target ?? "");
                    if (t.ToLowerInvariant().Contains(q)) hit.Add(it);
                }
                sections.Add(new KeyValuePair<string, List<DockItem>>("搜索结果  " + hit.Count, hit));
                _result = hit;
            }
            else if (_cat == "全部")
            {
                // 最近用过的放最上面，找常用软件不用翻列表
                var recent = new List<DockItem>();
                foreach (var it in _all)
                    if (Usage.LastUsed(it.Path) > 0) recent.Add(it);
                recent.Sort(delegate (DockItem a, DockItem b)
                { return Usage.LastUsed(b.Path).CompareTo(Usage.LastUsed(a.Path)); });
                if (recent.Count > 10) recent.RemoveRange(10, recent.Count - 10);
                if (recent.Count > 0)
                    sections.Add(new KeyValuePair<string, List<DockItem>>("最近使用  " + recent.Count, recent));

                foreach (var c in AppCatalog.CatOrder)
                {
                    var g = new List<DockItem>();
                    foreach (var it in _all) if ((it.Category ?? "其他") == c) g.Add(it);
                    if (g.Count > 0) sections.Add(new KeyValuePair<string, List<DockItem>>(c + "  " + g.Count, g));
                }
                _result = new List<DockItem>(_all);
            }
            else
            {
                var g = new List<DockItem>();
                foreach (var it in _all) if ((it.Category ?? "其他") == _cat) g.Add(it);
                sections.Add(new KeyValuePair<string, List<DockItem>>(_cat + "  " + g.Count, g));
                _result = g;
            }

            DrawChips();
            Relayout(sections);
        }

        private void DrawChips()
        {
            _chipHost.Children.Clear();
            _chips.Clear();
            _chipNames.Clear();

            var names = new List<string> { "全部" };
            var counts = new List<int> { _all.Count };
            foreach (var c in AppCatalog.CatOrder)
            {
                int n = 0;
                foreach (var it in _all) if ((it.Category ?? "其他") == c) n++;
                if (n > 0) { names.Add(c); counts.Add(n); }
            }

            var blocks = new List<FrameworkElement>();
            double total = 0;
            for (int i = 0; i < names.Count; i++)
            {
                bool on = names[i] == _cat;
                var txt = new TextBlock
                {
                    Text = names[i] + (i == 0 ? "" : " " + counts[i]),
                    FontSize = 13,
                    FontFamily = new FontFamily("Microsoft YaHei UI"),
                    Foreground = new SolidColorBrush(on ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(168, 255, 255, 255))
                };
                var pill = new Border
                {
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(14, 6, 14, 7),
                    Background = new SolidColorBrush(on ? Color.FromArgb(58, 255, 255, 255) : Color.FromArgb(20, 255, 255, 255)),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(on ? Color.FromArgb(80, 255, 255, 255) : Color.FromArgb(24, 255, 255, 255)),
                    Cursor = Cursors.Hand,
                    Child = txt
                };
                string nm = names[i];
                pill.MouseLeftButtonUp += (s, e) => { _cat = nm; _search.Text = ""; ApplyFilter(); e.Handled = true; };
                pill.MouseEnter += (s, e) => { if (nm != _cat) pill.Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)); };
                pill.MouseLeave += (s, e) => { if (nm != _cat) pill.Background = new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)); };
                blocks.Add(pill);
                _chips.Add(pill);
                _chipNames.Add(nm);
            }

            // 量一下宽度再居中排
            double gap = 8;
            var sizes = new List<double>();
            foreach (var b in blocks)
            {
                b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                sizes.Add(b.DesiredSize.Width);
            }
            foreach (var s in sizes) total += s;
            total += gap * (blocks.Count - 1);
            double x = Math.Max(30, (_W - total) / 2);
            for (int i = 0; i < blocks.Count; i++)
            {
                Canvas.SetLeft(blocks[i], x);
                Canvas.SetTop(blocks[i], 0);
                _chipHost.Children.Add(blocks[i]);
                x += sizes[i] + gap;
            }
        }

        private void Relayout(List<KeyValuePair<string, List<DockItem>>> sections)
        {
            _rowTops.Clear();
            _content.Children.Clear();
            _queue = new List<Slot>();
            _qi = 0;
            _pumpGen++;
            _scroll = 0;
            _scrollTarget = 0;
            if (_scrollTimer != null) _scrollTimer.Stop();
            _content.RenderTransform.BeginAnimation(TranslateTransform.YProperty, null);
            ((TranslateTransform)_content.RenderTransform).Y = 0;

            _cols = Math.Max(4, Math.Min(11, (int)Math.Floor((_W - 200) / TileW)));
            double totalW = _cols * TileW + (_cols - 1) * GapX;
            double left0 = (_W - totalW) / 2;
            double y = 4;

            _empty.Visibility = (_result.Count == 0) ? Visibility.Visible : Visibility.Collapsed;

            foreach (var sec in sections)
            {
                if (sec.Value.Count == 0) continue;

                // 分组标题
                var cap = new Canvas { Width = _W, Height = SectHead };
                var t1 = new TextBlock
                {
                    Text = sec.Key,
                    FontSize = 15.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromArgb(226, 255, 255, 255)),
                    FontFamily = new FontFamily("Microsoft YaHei UI")
                };
                var line = new Border
                {
                    Height = 1,
                    Width = Math.Max(40, _W - 200 - 150),
                    Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(t1, left0);
                Canvas.SetTop(t1, 6);
                Canvas.SetLeft(line, left0 + 165);
                Canvas.SetTop(line, 20);
                cap.Children.Add(t1);
                cap.Children.Add(line);
                Canvas.SetLeft(cap, 0);
                Canvas.SetTop(cap, y);
                _content.Children.Add(cap);
                _rowTops.Add(y);                 // 分组标题也可以作为停靠点
                y += SectHead;

                for (int i = 0; i < sec.Value.Count; i++)
                {
                    int c = i % _cols, r = i / _cols;
                    if (c == 0) _rowTops.Add(y + r * (TileH + GapY));
                    _queue.Add(new Slot
                    {
                        Item = sec.Value[i],
                        X = left0 + c * (TileW + GapX),
                        Y = y + r * (TileH + GapY)
                    });
                }
                int rows = (sec.Value.Count + _cols - 1) / _cols;
                y += rows * (TileH + GapY) + SectGap;
            }

            _contentH = Math.Max(0, y);
            _content.Height = Math.Max(_viewH, _contentH + 8);
            _built = 0;
            PumpTiles(_pumpGen);
            EnsureBuilt(VisibleLimit());
            UpdateScrollBar();
        }

        // 已经建到第几个 slot。位置信息全在 _queue 里，元素按需创建，
        // 143 个应用不用一次性建满（首屏大约 40 个），往下滚再补。
        private int _built = 0;

        private int VisibleLimit()
        {
            double bottom = _scroll + _viewH + (TileH + GapY) * 2;   // 多留两行做滚动缓冲
            int n = 0;
            for (int i = 0; i < _queue.Count; i++)
            {
                if (_queue[i].Y > bottom) break;                     // 队列按 y 递增，可以提前退出
                n = i + 1;
            }
            return n;
        }

        private void EnsureBuilt(int upto)
        {
            if (_queue == null) return;
            if (upto > _queue.Count) upto = _queue.Count;
            if (upto <= _built) return;
            for (int i = _built; i < upto; i++)
            {
                var s = _queue[i];
                var tile = MakeTile(s.Item);
                Canvas.SetLeft(tile, s.X);
                Canvas.SetTop(tile, s.Y);
                _content.Children.Add(tile);
            }
            _built = upto;
        }

        private void PumpTiles(int gen)
        {
            if (gen != _pumpGen || _closing) return;
            // 首屏只建可见的那几十个，带一点淡入；剩下的滚到才建
            int limit = VisibleLimit();
            int budget = 12, done = 0;
            while (_built < limit && done < budget)
            {
                var s = _queue[_built];
                _built++;
                var tile = MakeTile(s.Item);
                tile.Opacity = 0;
                Canvas.SetLeft(tile, s.X);
                Canvas.SetTop(tile, s.Y);
                _content.Children.Add(tile);
                var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160));
                a.BeginTime = TimeSpan.FromMilliseconds(done * 12);
                tile.BeginAnimation(OpacityProperty, a);
                done++;
            }
            if (_built < limit)
                Dispatcher.BeginInvoke(new Action(delegate { PumpTiles(gen); }), DispatcherPriority.Background);
        }

        private FrameworkElement MakeTile(DockItem it)
        {
            var host = new Grid { Width = TileW, Height = TileH, Background = Brushes.Transparent, Cursor = Cursors.Hand };

            // 投影：悬浮时变大变淡，给一点“抬起来”的立体感
            var shadow = new System.Windows.Shapes.Ellipse
            {
                Width = IconS * 0.78,
                Height = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, IconS - 4, 0, 0),
                IsHitTestVisible = false,
                Opacity = 0.26,
                Fill = new RadialGradientBrush(Color.FromArgb(170, 0, 0, 0), Color.FromArgb(0, 0, 0, 0))
            };
            host.Children.Add(shadow);

            var wrap = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 2, 0, 0)
            };
            var tg = new TransformGroup();
            var sc = new ScaleTransform(1, 1);
            var tr = new TranslateTransform(0, 0);
            tg.Children.Add(sc);
            tg.Children.Add(tr);
            wrap.RenderTransform = tg;
            wrap.RenderTransformOrigin = new Point(0.5, 0.55);

            var img = new Image { Width = IconS, Height = IconS, Stretch = Stretch.Uniform, SnapsToDevicePixels = true };
            string key = IconLoader.CacheKey(it.Path);
            ImageSource src = null;
            if (!IconCache.TryGetValue(key, out src) || src == null) src = IconLoader.LoadFromDisk(key);
            if (src != null) { IconCache[key] = src; img.Source = src; }
            else IconLoader.Request(key, it, img);
            img.Clip = new RectangleGeometry(new Rect(0, 0, IconS, IconS), IconS * 0.22, IconS * 0.22);

            // 图标拿不到（少数 UWP）先垫一个字母块，别留空洞
            var tileBase = new Border
            {
                Width = IconS, Height = IconS,
                CornerRadius = new CornerRadius(IconS * 0.22),
                Background = new LinearGradientBrush(
                    Color.FromArgb(255, 62, 68, 82), Color.FromArgb(255, 40, 44, 56), 90),
                IsHitTestVisible = false,
                Tag = "ph",
                Visibility = src != null ? Visibility.Collapsed : Visibility.Visible,
                Child = new TextBlock
                {
                    Text = (it.Name ?? "?").Substring(0, 1).ToUpperInvariant(),
                    FontSize = IconS * 0.38,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromArgb(210, 255, 255, 255)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    FontFamily = new FontFamily("Microsoft YaHei UI")
                }
            };

            var iconHost = new Grid { Width = IconS, Height = IconS };
            iconHost.Children.Add(tileBase);
            iconHost.Children.Add(img);
            wrap.Children.Add(iconHost);

            var label = new TextBlock
            {
                Text = it.Name,
                FontSize = 11.5,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                Foreground = new SolidColorBrush(Color.FromArgb(226, 255, 255, 255)),
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 14.5,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                MaxHeight = 30,
                Width = TileW - 6,
                Margin = new Thickness(0, 5, 0, 0)
            };
            wrap.Children.Add(label);
            host.Children.Add(wrap);

            host.MouseEnter += (s, e) =>
            {
                var a1 = new DoubleAnimation(1, 1.14, TimeSpan.FromMilliseconds(130));
                a1.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, a1);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, a1);
                var a2 = new DoubleAnimation(0, -5, TimeSpan.FromMilliseconds(130));
                a2.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                tr.BeginAnimation(TranslateTransform.YProperty, a2);
                shadow.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.26, 0.5, TimeSpan.FromMilliseconds(130)));
                label.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 1, TimeSpan.Zero));
            };
            host.MouseLeave += (s, e) =>
            {
                var a1 = new DoubleAnimation(sc.ScaleX, 1, TimeSpan.FromMilliseconds(150));
                a1.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, a1);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, a1);
                var a2 = new DoubleAnimation(tr.Y, 0, TimeSpan.FromMilliseconds(150));
                a2.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                tr.BeginAnimation(TranslateTransform.YProperty, a2);
                shadow.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(shadow.Opacity, 0.26, TimeSpan.FromMilliseconds(150)));
            };
            host.MouseLeftButtonUp += (s, e) =>
            {
                Launch(it);
                CloseWithFade(110);
                e.Handled = true;
            };
            return host;
        }

        private void UpdateScrollBar()
        {
            if (_bar == null) return;
            double max = Math.Max(0, _contentH - _viewH);
            if (max < 8) { _bar.Visibility = Visibility.Collapsed; return; }
            _bar.Visibility = Visibility.Visible;
            double h = Math.Max(48, _viewH * (_viewH / Math.Max(1, _contentH)));
            _bar.Height = h;
            _bar.Width = 4;
            Canvas.SetLeft(_bar, _W - 18);
            double t = max <= 0 ? 0 : _scroll / max;
            Canvas.SetTop(_bar, ContentTop + 6 + t * (_viewH - h - 12));
        }

        private void Launch(DockItem it)
        {
            string tgt = string.IsNullOrEmpty(it.Target) ? it.Path : it.Target;
            string wd = "";
            try { wd = Path.GetDirectoryName(tgt) ?? ""; } catch { }
            AppCatalog.Launch(it, wd);
            Usage.Bump(it.Path);
        }

        private bool _closedDone = false;

        // 关窗只有这一条出口：动画走完走 Completed，走不完走兜底定时器，谁先到谁执行
        private void FinishClose()
        {
            if (_closedDone) return;
            _closedDone = true;
            try { Close(); } catch { }
            try { Backdrop.Drop(); } catch { }
        }

        private void CloseWithFade(int delayMs)
        {
            if (_closing) return;
            _closing = true;
            var a = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(140));
            a.BeginTime = TimeSpan.FromMilliseconds(delayMs);
            a.Completed += (s, e) => FinishClose();
            BeginAnimation(OpacityProperty, a);

            // 兜底：窗口被判定为不可见时动画时钟可能根本不推进，Completed 永远不来，
            // 就会留下一个透明的僵尸窗口占着整屏、Dock 也一直不回来。到点强行关。
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delayMs + 320) };
            t.Tick += (s, e) => { t.Stop(); FinishClose(); };
            t.Start();
        }
    }
}
