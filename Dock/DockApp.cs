using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Ellipse = System.Windows.Shapes.Ellipse;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DoubaoDock
{
    internal static class NativeMethods
    {
        [DllImport("user32.dll")] internal static extern bool SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out POINT pt);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] internal static extern IntPtr SetWindowLong(IntPtr hWnd, int nIndex, IntPtr newLong);
        [DllImport("user32.dll")] internal static extern IntPtr GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] internal static extern int SHDefExtractIcon(string file, int index, uint flags,
            out IntPtr large, out IntPtr small, uint size);
        [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] internal static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls, string win);
        [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool EnumWindows(EnumWindowsProc cb, IntPtr p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, string lParam,
            uint flags, uint timeout, out IntPtr result);
        internal delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr p);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("kernel32.dll")] internal static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] internal static extern IntPtr MonitorFromRect(ref RECT r, uint flags);
        [DllImport("shell32.dll")] internal static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);
        [DllImport("user32.dll")] internal static extern bool SystemParametersInfo(uint action, uint param, ref RECT data, uint winIni);
        [DllImport("kernel32.dll")] internal static extern IntPtr GetCurrentProcess();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] internal static extern bool GetSystemPowerStatus(ref POWERSTATUS st);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);
        [DllImport("kernel32.dll")] internal static extern uint GetCurrentThreadId();

        [StructLayout(LayoutKind.Sequential)]
        internal struct POWERSTATUS
        {
            public uint cbSize;
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public uint BatteryLifeTime;
            public uint BatteryFullLifeTime;
        }
        [DllImport("kernel32.dll")] internal static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        internal static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        internal const uint SWP_NOMOVE = 0x0002;
        internal const uint SWP_NOSIZE = 0x0001;
        internal const uint SWP_NOACTIVATE = 0x0010;
        internal const uint SWP_SHOWWINDOW = 0x0040;
        internal const int GWL_EXSTYLE = -20;
        internal const int WS_EX_TOOLWINDOW = 0x00000080;
        internal const int SW_HIDE = 0;
        internal const int SW_SHOW = 5;

        [StructLayout(LayoutKind.Sequential)]
        internal struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct APPBARDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public int lParam;
        }
    }

    internal class DockItem
    {
        public string Name = "";
        public string Path = "";
        public string Target = "";
        public bool IsSeparator = false;
        public string Category = "";
    }

    internal class DockConfig
    {
        public double IconSize = 38;
        public bool AutoHide = false;
        public bool HideTaskbar = true;
        public bool FullscreenYield = true;
        public bool MaxYield = true;
        public bool TaskbarTop = false;
        public bool MenuBar = true;
        public bool MenuBarAutoHide = false;     // 菜单栏鼠标离开自动收起
        public bool Glass = true;                // Dock 半透明毛玻璃底（关掉＝原来的深色实心底）
        public List<DockItem> Items = new List<DockItem>();
        public string FilePath = "";

        public static DockConfig Load(string path)
        {
            var cfg = new DockConfig { FilePath = path };
            if (!File.Exists(path)) { cfg.Items = DockConfig.Seed(); if (cfg.Items.Count == 0) cfg.Items = new List<DockItem>(); return cfg; }

            string section = "";
            foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2);
                    continue;
                }
                if (section == "设置")
                {
                    var kv = line.Split('=');
                    if (kv.Length != 2) continue;
                    var k = kv[0].Trim(); var v = kv[1].Trim();
                    try
                    {
                        if (k == "图标大小") cfg.IconSize = Math.Max(28, Math.Min(56, double.Parse(v)));
                        else if (k == "自动隐藏") cfg.AutoHide = v == "1";
                        else if (k == "隐藏任务栏") cfg.HideTaskbar = v == "1";
                        else if (k == "全屏让位") cfg.FullscreenYield = v == "1";
                        else if (k == "最大化让位") cfg.MaxYield = v == "1";
                        else if (k == "任务栏顶部") cfg.TaskbarTop = v == "1";
                        else if (k == "顶部菜单栏") cfg.MenuBar = v == "1";
            else if (k == "菜单栏自动隐藏") cfg.MenuBarAutoHide = v == "1";
                        else if (k == "Dock透明") cfg.Glass = v == "1";
                    }
                    catch { }
                }
                else if (section == "应用")
                {
                    if (line == "-" || line == "-||-") { cfg.Items.Add(new DockItem { Name = "-", Path = "-", IsSeparator = true }); continue; }
                    var p = line.Split('|');
                    if (p.Length >= 2)
                    {
                        var it = new DockItem { Name = p[0].Trim(), Path = p[1].Trim() };
                        if (p.Length >= 3) it.Target = p[2].Trim();
                        cfg.Items.Add(it);
                    }
                }
            }
            if (cfg.Items.Count == 0) cfg.Items = DockConfig.Seed();
            return cfg;
        }

        internal static string ResolveTarget(string lnk)
        {
            if (string.IsNullOrEmpty(lnk)) return "";
            if (!lnk.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return lnk;
            try
            {
                object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                object sc = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                return (string)sc.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null) ?? "";
            }
            catch { return ""; }
        }

        // 首次运行：从桌面/公共桌面/任务栏固定项抓取常用应用，按优先名单排序
        public static List<DockItem> Seed()
        {
            var dirs = new List<string>
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                @"C:\Users\Public\Desktop",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar")
            };

            var found = new Dictionary<string, DockItem>();
            foreach (var d in dirs)
            {
                if (!Directory.Exists(d)) continue;
                foreach (var f in Directory.GetFiles(d, "*.lnk"))
                {
                    var name = Path.GetFileNameWithoutExtension(f);
                    if (found.ContainsKey(name)) continue;
                    found[name] = new DockItem { Name = name, Path = f, Target = ResolveTarget(f) };
                }
            }

            var preferred = new[]
            {
                "豆包", "飞书", "Google Chrome", "微信开发者工具", "Adobe Photoshop 2023",
                "Microsoft Edge", "QQ", "腾讯会议", "Blender 4.5", "Clash Verge",
                "QQ音乐", "LibreTV", "Infinite Canvas", "DeepSeek Harness"
            };
            var shortName = new Dictionary<string, string>
            {
                { "Google Chrome", "Chrome" }, { "Adobe Photoshop 2023", "Photoshop" },
                { "Microsoft Edge", "Edge" }, { "Clash Verge", "Clash" },
                { "Blender 4.5", "Blender" }, { "DeepSeek Harness", "DeepSeek" },
                { "Infinite Canvas", "Canvas" }
            };

            var list = new List<DockItem>();
            foreach (var n in preferred)
            {
                if (!found.ContainsKey(n)) continue;
                var it = found[n];
                it.Name = shortName.ContainsKey(n) ? shortName[n] : n;
                list.Add(it);
            }
            return list;
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# 豆包 Dock 配置文件 —— 可直接编辑，保存后右键 Dock 选“重载配置”生效");
            sb.AppendLine("[设置]");
            sb.AppendLine("图标大小=" + (int)IconSize);
            sb.AppendLine("自动隐藏=" + (AutoHide ? "1" : "0"));
            sb.AppendLine("隐藏任务栏=" + (HideTaskbar ? "1" : "0"));
            sb.AppendLine("全屏让位=" + (FullscreenYield ? "1" : "0"));
            sb.AppendLine("最大化让位=" + (MaxYield ? "1" : "0"));
            sb.AppendLine("任务栏顶部=" + (TaskbarTop ? "1" : "0"));
            sb.AppendLine("顶部菜单栏=" + (MenuBar ? "1" : "0"));
            sb.AppendLine("菜单栏自动隐藏=" + (MenuBarAutoHide ? "1" : "0"));
            sb.AppendLine("Dock透明=" + (Glass ? "1" : "0"));
            sb.AppendLine("");
            sb.AppendLine("[应用]");
            sb.AppendLine("# 格式：显示名称|文件路径|图标来源(可留空)；单独一行 - 表示分隔线");
            foreach (var it in Items)
            {
                if (it.IsSeparator) sb.AppendLine("-");
                else sb.AppendLine(it.Name + "|" + it.Path + "|" + (it.Target ?? ""));
            }
            // 先写临时文件再替换：半路崩掉也不会留下半截 ini（半截 ini 会被当成「全默认」，图标大小就变了）
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), Encoding.UTF8);
            try
            {
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
            }
            catch
            {
                try { File.Copy(tmp, FilePath, true); File.Delete(tmp); } catch { }
            }
        }
    }

    // Dock 的毛玻璃底：底下一层「壁纸模糊切片」+ 一层很淡的深色着色 + 顶边高光 + 1px 发丝边。
    // WPF 的层叠窗口没法让系统做真模糊（DWM 亚克力要求非 AllowsTransparency），
    // 所以拿系统壁纸自己算一张模糊图，按 Dock 在屏幕上的位置裁一块当背景——
    // 静止不动、只在改尺寸/挪位置时重算一次，比挂 BlurEffect 便宜太多。
    internal class GlassPlate : FrameworkElement
    {
        public double Radius = 16;
        public ImageSource Backdrop;
        public double TintAlpha = 0.42;

        private readonly ImageBrush _bg = new ImageBrush
        {
            Stretch = Stretch.Fill,
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
            Viewbox = new Rect(0, 0, 1, 1)
        };

        // 屏幕坐标 → 0..1 的相对切片，壁纸图本身就是整屏比例的
        public void SetSlice(double nx, double ny, double nw, double nh)
        {
            if (nw <= 0 || nh <= 0) return;
            if (double.IsNaN(nx) || double.IsNaN(ny)) return;
            _bg.Viewbox = new Rect(
                Math.Max(0, Math.Min(1, nx)),
                Math.Max(0, Math.Min(1, ny)),
                Math.Max(0.0001, Math.Min(1, nw)),
                Math.Max(0.0001, Math.Min(1, nh)));
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 1 || h <= 1) return;

            var rect = new Rect(0, 0, w, h);
            var clip = new RectangleGeometry(rect, Radius, Radius);
            dc.PushClip(clip);

            if (Backdrop != null)
            {
                _bg.ImageSource = Backdrop;
                dc.DrawRectangle(_bg, null, rect);
            }
            // 着色：压暗壁纸，让图标和文字在浅色壁纸前也看得清；上浅下深，做出玻璃的厚度
            dc.DrawRectangle(new LinearGradientBrush(
                Color.FromArgb(120, 20, 22, 28),
                Color.FromArgb(176, 8, 10, 15), 90), null, rect);
            // 顶部一道很淡的白，模拟玻璃厚度
            dc.DrawRectangle(new LinearGradientBrush(
                Color.FromArgb(30, 255, 255, 255),
                Color.FromArgb(0, 255, 255, 255), 90), null, new Rect(0, 0, w, h * 0.42));
            dc.Pop();

            dc.DrawRoundedRectangle(null,
                new Pen(new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)), 1),
                new Rect(0.5, 0.5, w - 1, h - 1), Radius, Radius);
        }
    }

    // 深色右键菜单：默认 WPF 菜单是系统白底，和 Dock 的深色玻璃完全不搭
    internal static class DarkMenu
    {
        private static readonly Brush Hover = new SolidColorBrush(Color.FromArgb(255, 60, 64, 76));
        private static readonly Brush Fg = new SolidColorBrush(Color.FromArgb(255, 236, 238, 242));

        // 深色菜单：换模板，但触发器只放在 Style 上。
        // 踩过的坑：把 Trigger 塞进 ControlTemplate.Triggers 并用 TargetName 指定子元素，
        // WPF 在 SealTemplate 阶段会抛 InvalidOperationException 直接把进程带走。
        internal static void Apply(ContextMenu menu)
        {
            var root = new FrameworkElementFactory(typeof(Border));
            root.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            root.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(252, 28, 31, 38)));
            root.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)));
            root.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            root.SetValue(Border.PaddingProperty, new Thickness(5));
            root.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
            menu.Template = new ControlTemplate(typeof(ContextMenu)) { VisualTree = root };
            // 关键：不能用 ItemContainerStyle —— 它会把 MenuItem 的样式强套到 Separator 上，
            // 生成容器时抛「样式不能应用于 Separator」的 InvalidOperationException。用隐式资源按类型分发。
            menu.Resources[typeof(MenuItem)] = ItemStyle();
            menu.Resources[typeof(Separator)] = SepStyle();
        }

        private static Style SepStyle()
        {
            var st = new Style(typeof(Separator));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(FrameworkElement.HeightProperty, 1.0);
            bd.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)));
            bd.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 5, 4, 5));
            st.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(Separator)) { VisualTree = bd }));
            st.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            return st;
        }

        private static Style ItemStyle()
        {
            var st = new Style(typeof(MenuItem));
            st.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 172.0));
            st.Setters.Add(new Setter(Control.ForegroundProperty, Fg));
            st.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            st.Setters.Add(new Setter(Control.FontFamilyProperty, new FontFamily("Microsoft YaHei UI")));
            st.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
            st.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            st.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 1)));

            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.PaddingProperty, new Thickness(10, 7, 18, 7));

            var sp = new FrameworkElementFactory(typeof(StackPanel));
            sp.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

            var tick = new FrameworkElementFactory(typeof(TextBlock));
            tick.SetValue(TextBlock.TextProperty, new TemplateBindingExtension(FrameworkElement.TagProperty));
            tick.SetValue(FrameworkElement.WidthProperty, 16.0);
            tick.SetValue(TextBlock.FontSizeProperty, 12.0);
            tick.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush(Color.FromArgb(255, 120, 190, 255)));
            tick.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            sp.AppendChild(tick);

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.ContentSourceProperty, "Header");
            cp.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            sp.AppendChild(cp);

            bd.AppendChild(sp);
            st.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(MenuItem)) { VisualTree = bd }));

            var hi = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
            hi.Setters.Add(new Setter(Control.BackgroundProperty, Hover));
            st.Triggers.Add(hi);
            return st;
        }

        // 自绘勾选：不用 IsCheckable（系统模板会给一个蓝框方块），把 ✓ 放在 Tag 里由模板读出来
        internal static MenuItem Toggle(string header, bool on, Action<bool> onChange)
        {
            var mi = new MenuItem { Header = header, Tag = on ? "✓" : "" };
            mi.Click += (s, e) =>
            {
                bool now = !"✓".Equals(mi.Tag as string);
                mi.Tag = now ? "✓" : "";
                if (onChange != null) onChange(now);
            };
            return mi;
        }
    }

    // 用资源管理器的取图接口（IShellItemImageFactory）拿图标，
    // .lnk 会连同其 IconLocation 一起解析，比 SHDefExtractIcon 准得多
    internal static class ShellIcon
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE { public int cx, cy; }

        [Flags]
        private enum SIIGBF { RESIZETOFIT = 0, BIGGERSIZEOK = 1, MEMORYONLY = 2, ICONONLY = 4 }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig] int GetImage(SIZE size, SIIGBF flags, out IntPtr phbm);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string path, IntPtr pbc,
            [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr h);

        internal static ImageSource From(string path, int size)
        {            if (string.IsNullOrEmpty(path)) return null;
            IShellItemImageFactory f = null;
            IntPtr hb = IntPtr.Zero;
            try
            {
                SHCreateItemFromParsingName(path, IntPtr.Zero,
                    new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), out f);
                if (f == null) return null;
                var sz = new SIZE { cx = size, cy = size };
                if (f.GetImage(sz, SIIGBF.BIGGERSIZEOK | SIIGBF.ICONONLY, out hb) != 0 || hb == IntPtr.Zero)
                    return null;

                // 壳返回的是 32bpp 带 alpha 的 DIB，自己搬一遍才能保住透明边
                var bs = FromHBitmap(hb);
                return CapSize(bs, size);
            }
            catch { return null; }
            finally
            {
                if (hb != IntPtr.Zero) { try { DeleteObject(hb); } catch { } }
                if (f != null) { try { System.Runtime.InteropServices.Marshal.ReleaseComObject(f); } catch { } }
            }
        }

        // 壳接口带 BIGGERSIZEOK 时经常回一张 256×256 的图，实际显示只要 70 多像素。
        // 超过请求尺寸就先压到请求尺寸，别把 256×256×4=256KB 的位图全留在内存里。
        internal static BitmapSource CapSize(BitmapSource bs, int max)
        {
            if (bs == null || max <= 0 || bs.PixelWidth <= max) return bs;
            try
            {
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bs));
                using (var ms = new MemoryStream())
                {
                    enc.Save(ms);
                    ms.Position = 0;
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.StreamSource = ms;
                    bi.DecodePixelWidth = max;
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                }
            }
            catch { return bs; }
        }

        private static BitmapSource FromHBitmap(IntPtr hb)
        {
            var bm = new BITMAP();
            if (GetObject(hb, Marshal.SizeOf(typeof(BITMAP)), ref bm) == 0) return null;
            int w = bm.bmWidth, h = Math.Abs(bm.bmHeight);

            var bmi = new BITMAPINFO();
            bmi.bmiHeader.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
            bmi.bmiHeader.biWidth = w;
            bmi.bmiHeader.biHeight = -h;      // 负数 = 自上而下
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;
            bmi.bmiHeader.biCompression = 0;  // BI_RGB

            var buf = new byte[w * h * 4];
            IntPtr dc = GetDC(IntPtr.Zero);
            try
            {
                if (GetDIBits(dc, hb, 0, (uint)h, buf, ref bmi, 0) == 0) return null;
            }
            finally { ReleaseDC(IntPtr.Zero, dc); }

            // 壳给的位图是预乘 alpha，WPF 需要直通 alpha，这里反预乘一次
            for (int i = 0; i < buf.Length; i += 4)
            {
                byte a = buf[i + 3];
                if (a == 0) { buf[i] = buf[i + 1] = buf[i + 2] = 0; }
                else if (a < 255)
                {
                    buf[i] = (byte)Math.Min(255, buf[i] * 255 / a);
                    buf[i + 1] = (byte)Math.Min(255, buf[i + 1] * 255 / a);
                    buf[i + 2] = (byte)Math.Min(255, buf[i + 2] * 255 / a);
                }
            }

            var src = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, buf, w * 4);
            src.Freeze();
            return src;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAP
        {
            public int bmType, bmWidth, bmHeight, bmWidthBytes;
            public short bmPlanes, bmBitsPixel;
            public IntPtr bmBits;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)]
            public int[] bmiColors;
        }

        [DllImport("gdi32.dll")] private static extern int GetObject(IntPtr h, int c, ref BITMAP b);
        [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr dc, IntPtr hb, uint start, uint lines, byte[] bits, ref BITMAPINFO info, uint usage);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
    }


    // 悬停时的应用名气泡
    internal class LabelPopup : Window
    {
        private TextBlock _text;
        private Border _box;

        public LabelPopup()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            IsHitTestVisible = false;

            _box = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(246, 32, 36, 44)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 5, 12, 6),
                Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 2, Opacity = 0.5, Color = Colors.Black }
            };
            _text = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromArgb(245, 255, 255, 255)),
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                FontFamily = new FontFamily("Microsoft YaHei UI")
            };
            _box.Child = _text;
            Content = _box;
        }

        public void ShowText(string text)
        {
            _text.Text = text;
            if (!IsVisible) Show();
            UpdateLayout();
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
                NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }

        public void Place(double x, double y)
        {
            Left = x - ActualWidth / 2;
            Top = y - ActualHeight;
        }
    }

    // 最大化让位时屏幕底部那条细提示：告诉用户 Dock 还在，戳一下底边就上来
    internal class HintBar : Window
    {
        public HintBar(ScreenArea area)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            IsHitTestVisible = false;
            Width = 64;
            Height = 10;

            Content = new Border
            {
                Width = 56,
                Height = 5,
                CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 2)
            };

            Left = Math.Round(area.X + (area.W - 64) / 2);
            Top = Math.Round(area.Y + area.H - 10);

            // 鼠标穿透 + 不抢焦点：纯提示，点得到下面网页
            SourceInitialized += delegate
            {
                var h = new WindowInteropHelper(this).Handle;
                if (h == IntPtr.Zero) return;
                int ex = (int)NativeMethods.GetWindowLong(h, -20);
                NativeMethods.SetWindowLong(h, -20, (IntPtr)(ex | 0x00000020 | 0x08000000));
            };
        }
    }

    internal class ScreenArea
    {
        public double X, Y, W, H;   // DIP
        public int PxW, PxH;        // 物理像素
        public int PxX, PxY;        // 物理左上角，多屏判断全屏窗口用
        public bool Primary;
    }

    internal static class Displays
    {
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hmon, int type, out uint dpiX, out uint dpiY);

        internal static List<ScreenArea> Enumerate()
        {
            var list = new List<ScreenArea>();
            System.Windows.Forms.Screen[] screens;
            try { screens = System.Windows.Forms.Screen.AllScreens; }
            catch { screens = new System.Windows.Forms.Screen[0]; }

            if (screens.Length == 0)
            {
                // 极端回退：只用 WPF 给的主屏尺寸
                list.Add(new ScreenArea
                {
                    X = 0, Y = 0,
                    W = SystemParameters.PrimaryScreenWidth,
                    H = SystemParameters.PrimaryScreenHeight,
                    PxW = NativeMethods.GetSystemMetrics(0),
                    PxH = NativeMethods.GetSystemMetrics(1),
                    Primary = true
                });
                return list;
            }

            double primaryScale = 1.0;
            foreach (var s in screens)
            {
                if (!s.Primary) continue;
                primaryScale = Scale(s);
            }
            if (primaryScale <= 0.1) primaryScale = 1.0;

            foreach (var s in screens)
            {
                double sc = Scale(s);
                if (sc <= 0.1) sc = primaryScale;
                list.Add(new ScreenArea
                {
                    X = s.Bounds.Left / sc,
                    Y = s.Bounds.Top / sc,
                    W = s.Bounds.Width / sc,
                    H = s.Bounds.Height / sc,
                    PxW = s.Bounds.Width,
                    PxH = s.Bounds.Height,
                    PxX = s.Bounds.Left,
                    PxY = s.Bounds.Top,
                    Primary = s.Primary
                });
            }
            return list;
        }

        private static double Scale(System.Windows.Forms.Screen s)
        {
            try
            {
                var r = new NativeMethods.RECT
                {
                    Left = s.Bounds.Left, Top = s.Bounds.Top,
                    Right = s.Bounds.Right, Bottom = s.Bounds.Bottom
                };
                IntPtr mon = NativeMethods.MonitorFromRect(ref r, 2);
                uint dx, dy;
                if (GetDpiForMonitor(mon, 0, out dx, out dy) == 0 && dx > 0) return dx / 96.0;
            }
            catch { }
            try
            {
                using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
                    return g.DpiX / 96.0;
            }
            catch { return 1.0; }
        }

        internal static List<ScreenArea> WhereCursorIs(List<ScreenArea> all)
        {
            try
            {
                NativeMethods.POINT p;
                if (!NativeMethods.GetCursorPos(out p)) return all;
                foreach (var a in all)
                {
                    // p 是物理坐标，比较时用物理范围
                    if (p.X >= a.X * (a.PxW / a.W) && p.X <= a.X * (a.PxW / a.W) + a.PxW) return new List<ScreenArea> { a };
                }
            }
            catch { }
            return all;
        }
    }

    internal class DockWindow : Window
    {
        internal class Cell
        {
            public DockItem Item;
            public Image Img;
            public Border Sep;
            public ScaleTransform Scale;
            public SkewTransform Skew;
            public TranslateTransform Move;
            public Ellipse Shadow;
            public Ellipse Glow;
            public Image Refl;
            public Ellipse Dot;
            public double Cur = 1.0;
            public double Target = 1.0;
            public double Shift = 0;        // 拖动让位的临时横向位移（不写回布局基准）
            public double ShiftTarget = 0;
            public double Center = 0;
            public double SkewTarget = 0;
            public double LiftTarget = 0;
            public bool Pressed;
            public bool IsSep;
        }

        private const double PillRadius = 30;
        private const double Pad = 20;
        private const double Magnify = 1.30;
        private const double GapRatio = 0.22;
        private const double SepW = 11;

        private double PillHeight { get { return Math.Round(_iconSize * 1.75); } }

        private ScreenArea _area;
        internal ScreenArea Area { get { return _area; } }
        private DockConfig _cfg;
        private Canvas _root;
        private Border _pill;
        private Border _gloss;
        private LabelPopup _label;
        private HintBar _hint;
        private List<Cell> _cells = new List<Cell>();
        private DispatcherTimer _anim;
        private DispatcherTimer _house;
        private DispatcherTimer _cursor;

        private double _iconSize = 38;
        private double _gap = 8;
        private int _hover = -1;
        private double _hideCur = 0;
        private double _hideTarget = 0;
        private bool _fsHide = false;
        private bool _peek = false;
        private bool _ready = false;
        private int _pressIdx = -1;
        private Cell _pressCell;
        private int _suppressLaunchAt = 0;
        private Point _pressPt = new Point(0, 0);

        internal DockWindow(DockConfig cfg, ScreenArea area)
        {
            _cfg = cfg;
            _area = area;
            _iconSize = cfg.IconSize;
            _gap = Math.Round(_iconSize * GapRatio);
            AutoFit();
            InitWindow();
            BuildCells();
            StartTimers();
            try { _hint = new HintBar(_area); } catch { _hint = null; }
        }

        private void AutoFit()
        {
            double n = 0;
            foreach (var it in _cfg.Items) if (!it.IsSeparator) n++;
            n = Math.Max(1, n);
            double avail = _area.W - 24;
            double need = n * (_iconSize * (1 + GapRatio)) * Magnify + Pad * 2;
            if (need > avail)
            {
                _iconSize = Math.Max(20, (avail - Pad * 2) / (n * (1 + GapRatio) * Magnify));
                _gap = _iconSize * GapRatio;
            }
        }

        private void InitWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            AllowDrop = true;
            Height = PillHeight + 12;
            Width = 300;

            _root = new Canvas { Background = null };

            // 毛玻璃底：必须在胶囊下面、阴影上面
            _glass = new GlassPlate { Radius = PillRadius, Height = PillHeight, IsHitTestVisible = false };
            Canvas.SetLeft(_glass, 0);
            Canvas.SetTop(_glass, 6);
            _root.Children.Add(_glass);

            Content = _root;

            _pill = new Border
            {
                CornerRadius = new CornerRadius(PillRadius),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                Background = new LinearGradientBrush(
                    Color.FromArgb(228, 22, 25, 33),
                    Color.FromArgb(205, 9, 11, 16), 90)
            };
            if (_cfg != null && _cfg.Glass)
            {
                // 透明模式：胶囊只留位置和命中范围，实心底交给 _glass
                _pill.Background = Brushes.Transparent;
                _pill.BorderBrush = Brushes.Transparent;
                _glass.Visibility = Visibility.Visible;
            }
            else
            {
                _glass.Visibility = Visibility.Collapsed;
            }
            _pill.Height = PillHeight;
            Canvas.SetLeft(_pill, 0);
            Canvas.SetTop(_pill, 6);
            _root.Children.Add(_pill);

            _gloss = new Border
            {
                CornerRadius = new CornerRadius(PillRadius - 2),
                Height = PillHeight - 4,
                IsHitTestVisible = false,
                Background = new LinearGradientBrush(
                    Color.FromArgb(26, 255, 255, 255),
                    Color.FromArgb(0, 255, 255, 255), 90)
            };
            Canvas.SetLeft(_gloss, 2);
            Canvas.SetTop(_gloss, 8);
            _root.Children.Add(_gloss);

            // 阴影：把「黑胶囊 + BlurRadius 34 模糊」预渲染成三张图（左帽 / 1px 中缝 / 右帽）。
            // 以前是给 Border 挂 DropShadowEffect，胶囊宽度一动就整块重算模糊，
            // 整排放大时等于每帧对 800×90 的区域做一次高斯模糊；现在往中间拉伸 1px 就行。
            _shL = new Image { IsHitTestVisible = false, Stretch = Stretch.Fill };
            _shM = new Image { IsHitTestVisible = false, Stretch = Stretch.Fill };
            _shR = new Image { IsHitTestVisible = false, Stretch = Stretch.Fill };
            _root.Children.Insert(0, _shR);
            _root.Children.Insert(0, _shM);
            _root.Children.Insert(0, _shL);

            _pill.ContextMenu = BuildMenu();
            // 图标是 _root 上的独立元素，不在胶囊里；不给 _root 也挂一份，右键点在图标上就弹不出菜单
            _root.ContextMenu = BuildMenu();
            _label = new LabelPopup();

            Loaded += (s, e) =>
            {
                Reposition();
                _ready = true;
                LayoutDock();
                ApplyRegion();
            };
            SizeChanged += (s, e) => ApplyRegion();
            MouseMove += OnMouseMove;
            MouseLeave += (s, e) => SetHover(-1);
            DragOver += OnDragOver;
            Drop += OnDrop;
            DragLeave += (s, e) => EndDragVisual();
        }

        // 拖拽排序时被拖的那颗：位置跟指针走，其余图标挤开一个格子的空档
        private int _dragFrom = -1;

        private Image _shL, _shM, _shR;
        private double _shH = -1;          // 缓存对应的胶囊高度
        private double _shCapDip = 108;    // 端帽宽（DIP）
        private double _shImgH = 200;      // 端帽图高（DIP，含上下留白）
        private double _shImgTop = -66;    // 端帽图顶边（DIP）

        private const double ShMargin = 72;   // 渲染留白，装得下 3σ
        private const double ShBaseW = 240;   // 渲染时用的胶囊宽度，用来取中缝

        // 预渲染一次阴影，之后只靠拉伸中缝改宽度
        private void EnsureShadow()
        {
            if (_shL == null) return;
            if (_shL.Source != null && Math.Abs(_shH - PillHeight) < 0.5) return;
            try
            {
                double dpi = 1.0;
                try
                {
                    var src = PresentationSource.FromVisual(this);
                    if (src != null && src.CompositionTarget != null)
                        dpi = src.CompositionTarget.TransformToDevice.M11;
                }
                catch { }
                if (dpi < 0.5 || double.IsNaN(dpi)) dpi = 1.0;

                double ph = PillHeight;
                double cw = ShBaseW + ShMargin * 2, ch = ph + ShMargin * 2;

                var host = new Border
                {
                    Width = ShBaseW,
                    Height = ph,
                    CornerRadius = new CornerRadius(PillRadius),
                    Background = Brushes.Black,
                    Effect = new DropShadowEffect { BlurRadius = 34, ShadowDepth = 0, Opacity = 0.55, Color = Colors.Black }
                };
                var cv = new Canvas { Width = cw, Height = ch };
                Canvas.SetLeft(host, ShMargin);
                Canvas.SetTop(host, ShMargin);
                cv.Children.Add(host);
                cv.Measure(new Size(cw, ch));
                cv.Arrange(new Rect(0, 0, cw, ch));
                cv.UpdateLayout();

                var rtb = new RenderTargetBitmap(
                    Math.Max(8, (int)Math.Ceiling(cw * dpi)),
                    Math.Max(8, (int)Math.Ceiling(ch * dpi)),
                    96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
                rtb.Render(cv);
                rtb.Freeze();

                int px = rtb.PixelWidth, py = rtb.PixelHeight;
                int cap = (int)Math.Round((ShMargin + PillRadius + 6) * dpi);
                if (cap * 2 >= px) cap = Math.Max(1, px / 3);
                int midX = px / 2;

                _shL.Source = new CroppedBitmap(rtb, new Int32Rect(0, 0, cap, py));
                _shM.Source = new CroppedBitmap(rtb, new Int32Rect(midX, 0, 1, py));
                _shR.Source = new CroppedBitmap(rtb, new Int32Rect(px - cap, 0, cap, py));

                _shCapDip = cap / dpi;
                _shImgH = ch;
                _shImgTop = 6 - ShMargin;
                _shH = ph;

                // 换源之后旧的模糊图层就没人用了，顺手让位给 GC
                host.Effect = null;
            }
            catch { }
        }

        private void LayoutShadow(double w)
        {
            if (_shL == null || _shL.Source == null) return;
            double inner = _shCapDip - ShMargin;   // 端帽往胶囊里伸进的宽度
            double midW = w - inner * 2;

            _shL.Width = _shCapDip; _shL.Height = _shImgH;
            _shR.Width = _shCapDip; _shR.Height = _shImgH;
            Canvas.SetLeft(_shL, -ShMargin);
            Canvas.SetTop(_shL, _shImgTop);
            Canvas.SetLeft(_shR, w - inner);
            Canvas.SetTop(_shR, _shImgTop);

            if (midW > 0.5)
            {
                _shM.Visibility = Visibility.Visible;
                _shM.Width = midW; _shM.Height = _shImgH;
                Canvas.SetLeft(_shM, inner);
                Canvas.SetTop(_shM, _shImgTop);
            }
            else
            {
                _shM.Visibility = Visibility.Collapsed;
            }
        }

        private void ApplyRegion()
        {
            if (!IsVisible && !_ready) return;
            var src = PresentationSource.FromVisual(this);
            if (src == null) return;
            var m = src.CompositionTarget.TransformToDevice;
            int w = (int)Math.Round(Width * m.M11);
            int h = (int)Math.Round(Height * m.M22);
            if (w <= 0 || h <= 0) return;
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            int r = (int)Math.Round((PillRadius + 6) * m.M11);
            IntPtr rgn = NativeMethods.CreateRoundRectRgn(0, 0, w + 1, h + 1, r * 2, r * 2);
            NativeMethods.SetWindowRgn(hwnd, rgn, true);
        }

        private double HideGoal
        {
            get
            {
                // 让位（全屏 / 最大化）时藏起来，但鼠标顶到屏幕最下边就探头出来
                if (_fsHide && !_peek) return 1;
                return _cfg.AutoHide ? _hideTarget : 0;
            }
        }

        private void Reposition()
        {
            double x = _area.X + (_area.W - Width) / 2;
            if (x < _area.X + 6) x = _area.X + 6;
            Left = Math.Round(x);
            Top = Math.Round(_area.Y + _area.H - Height - 6 + _hideCur * (Height + 6));
            UpdateGlassSlice();
        }

        private GlassPlate _glass;

        // 把「Dock 在屏幕上的那块矩形」换算成 0..1 的相对切片喂给毛玻璃底
        private void UpdateGlassSlice()
        {
            if (_glass == null || _cfg == null || !_cfg.Glass) return;
            try
            {
                if (_glass.Backdrop == null)
                {
                    int pw = (int)Math.Round(SystemParameters.PrimaryScreenWidth);
                    int ph = (int)Math.Round(SystemParameters.PrimaryScreenHeight);
                    _glass.Backdrop = Backdrop.Get(pw, ph);
                    if (_glass.Backdrop == null) return;
                }
                double sw = SystemParameters.PrimaryScreenWidth;
                double sh = SystemParameters.PrimaryScreenHeight;
                if (sw <= 0 || sh <= 0) return;

                // 胶囊在窗口里的位置是 (0,6)，尺寸 (Width, PillHeight)
                double px = Left, py = Top + 6;
                _glass.SetSlice(px / sw, py / sh, Width / sw, PillHeight / sh);
            }
            catch { }
        }

        internal static ImageSource LoadIcon(string path, string target)
        {
            // UWP / 商店应用：用解析名 shell:AppsFolder\<AppUserModelID> 取图标
            if (!string.IsNullOrEmpty(path) && path.StartsWith("uwp:", StringComparison.OrdinalIgnoreCase))
            {
                var uw = ShellIcon.From("shell:AppsFolder\\" + path.Substring(4), 128);
                if (uw != null) return uw;
            }

            string src = (!string.IsNullOrEmpty(target) && File.Exists(target)) ? target : path;

            if (!string.IsNullOrEmpty(src) && src.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && File.Exists(src))
            {
                try
                {
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.UriSource = new Uri(src);
                    bi.DecodePixelWidth = 128;
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                }
                catch { }
            }

            IntPtr large = IntPtr.Zero, small = IntPtr.Zero;
            try
            {
                // 先问资源管理器要图标：.lnk 显示的就是开始菜单里那个，不会退化成蓝色文档
                if (!string.IsNullOrEmpty(src) && File.Exists(src))
                {
                    var shell = ShellIcon.From(path, 128);
                    if (shell != null) return shell;
                }
                if (!string.IsNullOrEmpty(src) && File.Exists(src))
                {
                    NativeMethods.SHDefExtractIcon(src, 0, 0, out large, out small, 128);
                    if (large != IntPtr.Zero)
                    {
                        var bs = Imaging.CreateBitmapSourceFromHIcon(large, Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                        var capped = ShellIcon.CapSize(bs, 128);   // 有的资源只有 256 一档
                        capped.Freeze();
                        return capped;
                    }
                }
            }
            catch { }
            finally
            {
                if (large != IntPtr.Zero) NativeMethods.DestroyIcon(large);
                if (small != IntPtr.Zero) NativeMethods.DestroyIcon(small);
            }

            // 失败就记一笔，方便查是哪个条目路径死了
            try
            {
                string log = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "图标缺失.txt");
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  " + path + "  ->  " + target;
                if (!File.Exists(log) || !File.ReadAllText(log, Encoding.UTF8).Contains(path + "  ->"))
                    File.AppendAllText(log, line + Environment.NewLine, Encoding.UTF8);
            }
            catch { }

            try
            {
                NativeMethods.SHDefExtractIcon(@"C:\Windows\System32\shell32.dll", 2, 0, out large, out small, 256);
                if (large != IntPtr.Zero)
                {
                    var bs = Imaging.CreateBitmapSourceFromHIcon(large, Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    bs.Freeze();
                    NativeMethods.DestroyIcon(large);
                    if (small != IntPtr.Zero) NativeMethods.DestroyIcon(small);
                    return bs;
                }
            }
            catch { }
            return null;
        }

        private void BuildCells()
        {
            foreach (var c in _cells)
            {
                if (c.Img != null) _root.Children.Remove(c.Img);
                if (c.Sep != null) _root.Children.Remove(c.Sep);
                if (c.Dot != null) _root.Children.Remove(c.Dot);
                if (c.Shadow != null) _root.Children.Remove(c.Shadow);
                if (c.Glow != null) _root.Children.Remove(c.Glow);
                if (c.Refl != null) _root.Children.Remove(c.Refl);
            }
            _cells.Clear();

            for (int idx = 0; idx < _cfg.Items.Count; idx++)
            {
                var it = _cfg.Items[idx];

                if (it.IsSeparator)
                {
                    var sepCell = new Cell { Item = it, IsSep = true };
                    var sep = new Border
                    {
                        Width = 1,
                        Height = _iconSize * 0.9,
                        Background = new SolidColorBrush(Color.FromArgb(56, 255, 255, 255)),
                        IsHitTestVisible = false
                    };
                    sepCell.Sep = sep;
                    _root.Children.Add(sep);
                    _cells.Add(sepCell);
                    continue;
                }

                var cell = new Cell { Item = it };
                var img = new Image
                {
                    Width = _iconSize,
                    Height = _iconSize,
                    Stretch = Stretch.Uniform,
                    Cursor = Cursors.Hand,
                    SnapsToDevicePixels = true
                };
                var bmp = LoadIcon(it.Path, it.Target);
                if (bmp != null) img.Source = bmp;
                img.Clip = new RectangleGeometry(new Rect(0, 0, _iconSize, _iconSize), _iconSize * 0.22, _iconSize * 0.22);

                var st = new ScaleTransform(1, 1);
                var sk = new SkewTransform(0, 0);
                var mv = new TranslateTransform(0, 0);
                var tg = new TransformGroup();
                tg.Children.Add(sk);   // 先按光标方向做透视倾斜
                tg.Children.Add(st);   // 再放大（底部锚定 = 抬升感）
                tg.Children.Add(mv);   // 最后位移（悬浮 / 按压下沉）
                img.RenderTransformOrigin = new Point(0.5, 1.0);
                img.RenderTransform = tg;

                cell.Img = img;
                cell.Scale = st;
                cell.Skew = sk;
                cell.Move = mv;

                // 底部接触阴影：图标离“地面”越高越大越淡，落地时收紧
                var shadow = new Ellipse
                {
                    Width = _iconSize * 0.78,
                    Height = Math.Max(4, _iconSize * 0.16),
                    IsHitTestVisible = false,
                    Opacity = 0.30,
                    Fill = new RadialGradientBrush(Color.FromArgb(150, 0, 0, 0), Color.FromArgb(0, 0, 0, 0))
                };
                cell.Shadow = shadow;

                // 悬浮时图标背后的柔光底
                var glow = new Ellipse
                {
                    Width = _iconSize * 1.25,
                    Height = _iconSize * 1.25,
                    IsHitTestVisible = false,
                    Opacity = 0,
                    Fill = new RadialGradientBrush(Color.FromArgb(60, 255, 255, 255), Color.FromArgb(0, 255, 255, 255))
                };
                cell.Glow = glow;

                // 图标下方的玻璃倒影（翻转 + 只留一小条），配合悬浮像"立"在玻璃上
                var refl = new Image
                {
                    Width = _iconSize,
                    Height = _iconSize,
                    Stretch = Stretch.Uniform,
                    IsHitTestVisible = false,
                    Opacity = 0.10,
                    SnapsToDevicePixels = true,
                    Source = img.Source,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = new ScaleTransform(1, -1)
                };
                cell.Refl = refl;

                var dot = new Ellipse
                {
                    Width = 4.5, Height = 4.5,
                    Fill = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)),
                    Visibility = Visibility.Collapsed,
                    IsHitTestVisible = false
                };
                cell.Dot = dot;

                img.MouseLeftButtonUp += (s, e) =>
                {
                    cell.Pressed = false;
                    // 只认「在这颗图标上按下、又在这颗图标上松开」才算点击：
                    // 从别的图标拖过来松手（或者拖完手滑到邻居身上）都不该启动谁
                    bool sameCell = ReferenceEquals(_pressCell, cell);
                    _pressCell = null;
                    _pressIdx = -1;
                    if (!sameCell) { e.Handled = true; return; }
                    // 刚被拖过（哪怕是拖不动的「启动台」），松手也不算点击
                    if (Environment.TickCount - _suppressLaunchAt < 900) { e.Handled = true; return; }
                    Launch(cell);
                    e.Handled = true;
                };
                img.MouseEnter += (s, e) => SetHover(_cells.IndexOf(cell));
                img.MouseLeave += (s, e) => { cell.Pressed = false; };

                // 单个图标的右键菜单：打开 / 打开所在文件夹 / 从 Dock 移除
                img.MouseRightButtonUp += (s, e) =>
                {
                    cell.Pressed = false;
                    ShowIconMenu(cell, img);
                    e.Handled = true;
                };

                // 光标在图标上的横向位置 → 该图标与左右邻居的倾斜量（伪 3D 透视）
                img.MouseMove += (s, e) =>
                {
                    int ci = _cells.IndexOf(cell);
                    if (ci < 0 || cell.IsSep) return;
                    double pos = e.GetPosition(img).X / Math.Max(1, img.ActualWidth) - 0.5; // -0.5..0.5
                    ApplyTilt(ci, pos);
                };

                img.PreviewMouseLeftButtonDown += (s, e) =>
                {
                    cell.Pressed = true;
                    EnsureAnim();
                    _pressIdx = _cells.IndexOf(cell);
                    _pressCell = cell;
                    _pressPt = e.GetPosition(this);
                };
                img.PreviewMouseMove += (s, e) =>
                {
                    if (e.LeftButton != MouseButtonState.Pressed) { _pressIdx = -1; return; }
                    if (_pressIdx < 0) return;
                    var p = e.GetPosition(this);
                    if (Math.Abs(p.X - _pressPt.X) + Math.Abs(p.Y - _pressPt.Y) < 8) return;
                    int idx2 = _pressIdx;
                    _pressIdx = -1;
                    if (idx2 < 0 || idx2 >= _cells.Count) return;
                    var c2 = _cells[idx2];
                    if (c2.IsSep) return;
                    // 「启动台」固定在最左，不让拖；但用户手滑拖了一下，松手也不能算成「点它」
                    string p2 = c2.Item.Path ?? "";
                    if (p2.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                    {
                        c2.Pressed = false;
                        _pressCell = null;
                        _suppressLaunchAt = Environment.TickCount;
                        EnsureAnim();
                        return;
                    }
                    // 后续交给 OLE 拖拽，别再算「点击」
                    _pressCell = null;
                    // 松手时会走 Drop，不会再触发 Launch，所以这里的按下态要自己收掉
                    c2.Pressed = false;
                    img.Opacity = 0.9;
                    _dragFrom = idx2;
                    EnsureAnim();
                    try
                    {
                        DragDrop.DoDragDrop(this, new DataObject("DoubaoDockIndex", idx2), DragDropEffects.Move);
                    }
                    finally
                    {
                        img.Opacity = 1;
                        EndDragVisual();
                    }
                };

                _root.Children.Add(glow);
                _root.Children.Add(shadow);
                _root.Children.Add(refl);
                _root.Children.Add(img);
                _root.Children.Add(dot);
                _cells.Add(cell);
            }

            LayoutDock();
            PollRunning();
        }

        // 单个图标的右键菜单：打开 / 打开所在文件夹 / 从 Dock 移除
        private void ShowIconMenu(Cell cell, FrameworkElement anchor)
        {
            try
            {
                if (cell == null || cell.Item == null || cell.IsSep) return;

                var cm = new ContextMenu();
                var open = new MenuItem { Header = "打开「" + cell.Item.Name + "」" };
                open.Click += (s, e) => Launch(cell);
                cm.Items.Add(open);

                string p = !string.IsNullOrEmpty(cell.Item.Target) ? cell.Item.Target : cell.Item.Path;
                // 「启动台」这种 shell: 虚拟项：Target 指向的是它自己的图标 png，
                // 拿去左边两行（定位文件、搜索自己）都只是噪音，一起收掉
                bool shellItem = (cell.Item.Path ?? "").StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
                              || (cell.Item.Target ?? "").StartsWith("shell:", StringComparison.OrdinalIgnoreCase);

                if (!shellItem && !string.IsNullOrEmpty(p) && File.Exists(p))
                {
                    var dir = new MenuItem { Header = "打开所在文件夹" };
                    dir.Click += (s, e) =>
                    {
                        try { Process.Start("explorer.exe", "/select,\"" + p + "\""); } catch { }
                    };
                    cm.Items.Add(dir);
                }

                // 「启动台」是固定入口，不给挪也不给删（挪走/删掉就没入口了），只留打开和设置
                if (shellItem)
                {
                    cm.Items.Add(new Separator());
                    var lpSet = new MenuItem { Header = "启动台设置…" };
                    lpSet.Click += (s, e) => { try { DockManager.OpenSettings(this); } catch { } };
                    cm.Items.Add(lpSet);
                    DarkMenu.Apply(cm);
                    cm.PlacementTarget = anchor;
                    cm.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
                    cm.VerticalOffset = -6;
                    cm.IsOpen = true;
                    return;
                }

                if (!shellItem)
                {
                    var find = new MenuItem { Header = "在启动台里搜索" };
                    find.Click += (s, e) =>
                    {
                        try { DockManager.OpenLaunchpad(_area, cell.Item.Name); } catch { }
                    };
                    cm.Items.Add(find);
                }

                int selfAt = IndexOf(cell.Item);
                int firstApp = FirstAppIndex();
                if (selfAt > firstApp)
                {
                    var left = new MenuItem { Header = "移到最左" };
                    left.Click += (s, e) => MoveTo(cell, true);
                    cm.Items.Add(left);
                }
                if (selfAt >= 0 && selfAt < _cfg.Items.Count - 1)
                {
                    var right = new MenuItem { Header = "移到最右" };
                    right.Click += (s, e) => MoveTo(cell, false);
                    cm.Items.Add(right);
                }

                cm.Items.Add(new Separator());
                var rm = new MenuItem { Header = "从 Dock 移除" };
                rm.Click += (s, e) => RemoveItem(cell);
                cm.Items.Add(rm);

                DarkMenu.Apply(cm);
                cm.PlacementTarget = anchor;
                cm.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;   // Dock 在屏幕底部，菜单往上弹
                cm.VerticalOffset = -6;
                cm.IsOpen = true;
            }
            catch { }
        }

        private int IndexOf(DockItem it)
        {
            if (_cfg == null || it == null) return -1;
            for (int i = 0; i < _cfg.Items.Count; i++)
            {
                var x = _cfg.Items[i];
                if (!x.IsSeparator && x.Name == it.Name && x.Path == it.Path) return i;
            }
            return -1;
        }

        // 最左边给「启动台」这种 shell: 虚拟项和分隔线留着，真正的第一个应用才是落点
        private int FirstAppIndex()
        {
            if (_cfg == null) return 0;
            int i = 0;
            while (i < _cfg.Items.Count)
            {
                var x = _cfg.Items[i];
                bool virtualItem = x.IsSeparator || (x.Path ?? "").StartsWith("shell:", StringComparison.OrdinalIgnoreCase);
                if (!virtualItem) break;
                i++;
            }
            return i;
        }

        private void MoveTo(Cell cell, bool toLeft)
        {
            try
            {
                if (_cfg == null || cell == null || cell.Item == null) return;
                var it = cell.Item;
                int from = IndexOf(it);
                if (from < 0) return;
                _cfg.Items.RemoveAt(from);
                int to = toLeft ? FirstAppIndex() : _cfg.Items.Count;
                if (to < 0) to = 0;
                if (to > _cfg.Items.Count) to = _cfg.Items.Count;
                _cfg.Items.Insert(to, it);
                _cfg.Save();
                DockManager.ReloadAll();
            }
            catch { }
        }

        private void RemoveItem(Cell cell)
        {
            try
            {
                if (_cfg == null || cell == null || cell.Item == null) return;
                var target = cell.Item;
                _cfg.Items.RemoveAll(delegate(DockItem it)
                {
                    return !it.IsSeparator && it.Name == target.Name && it.Path == target.Path;
                });
                _cfg.Save();
                DockManager.ReloadAll();
            }
            catch { }
        }

        private void Launch(Cell cell)
        {
            try
            {
                string p = cell.Item.Path ?? "";
                if (p.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                {
                    DockManager.OpenLaunchpad(_area);
                    cell.Cur = 1.05;
                    return;
                }
                var psi = new ProcessStartInfo(p);
                psi.UseShellExecute = true;
                psi.WorkingDirectory = Path.GetDirectoryName(
                    !string.IsNullOrEmpty(cell.Item.Target) ? cell.Item.Target : cell.Item.Path) ?? "";
                if (p.StartsWith("uwp:", StringComparison.OrdinalIgnoreCase))
                    AppCatalog.Launch(cell.Item, null);
                else
                    Process.Start(psi);
                Usage.Bump(cell.Item.Path);
                cell.Cur = 1.05;
            }
            catch { }
        }

        private void ApplyTilt(int idx, double pos)
        {
            // pos: -0.5(最左) .. 0.5(最右)，按距离衰减给左右邻居一点顺带倾斜，像一排立起来的卡片
            for (int i = 0; i < _cells.Count; i++)
            {
                var c = _cells[i];
                if (c.IsSep) continue;
                int d = Math.Abs(i - idx);
                double amp = d == 0 ? 10.0 : (d == 1 ? 3.5 : 0);
                c.SkewTarget = pos * amp;
            }
            EnsureAnim();
        }

        private void SetHover(int idx)
        {
            _hover = idx;
            for (int i = 0; i < _cells.Count; i++)
            {
                double t = 1.0;
                if (idx >= 0 && !_cells[i].IsSep)
                {
                    // 整排一起放大：鼠标一进来，全部图标先抬到 1.05，
                    // 指针下那颗冲到 Magnify，左右邻居再按距离加权，越远越接近基准
                    int d = Math.Abs(i - idx);
                    if (d == 0) t = Magnify;
                    else if (d == 1) t = 1 + (Magnify - 1) * 0.52;
                    else if (d == 2) t = 1 + (Magnify - 1) * 0.22;
                    else t = 1.05;
                }
                _cells[i].Target = t;
            }
            foreach (var c in _cells)
            {
                if (c.IsSep) continue;
                if (idx < 0) c.SkewTarget = 0;
            }
            EnsureAnim();

            if (idx >= 0 && idx < _cells.Count && !_cells[idx].IsSep) _label.ShowText(_cells[idx].Item.Name);
            else _label.Hide();
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed) return;
            var p = e.GetPosition(_root);
            int best = -1;
            double bestD = double.MaxValue;
            foreach (var c in _cells)
            {
                if (c.IsSep) continue;
                double d = Math.Abs(p.X - c.Center);
                if (d < bestD) { bestD = d; best = _cells.IndexOf(c); }
            }
            if (best >= 0 && bestD <= (_iconSize + _gap) * 0.85) SetHover(best);
            else SetHover(-1);
        }

        private void LayoutDock()
        {
            EnsureShadow();
            double total = 0;
            foreach (var c in _cells)
                total += c.IsSep ? SepW : (_iconSize + _gap) * c.Cur;
            double w = total + Pad * 2;
            if (Math.Abs(w - Width) > 2)
            {
                Width = w;
                Reposition();
            }
            LayoutShadow(w);
            _pill.Width = w;
            if (_glass != null)
            {
                _glass.Width = w;
                _glass.Height = PillHeight;
                Canvas.SetLeft(_glass, 0);
                Canvas.SetTop(_glass, 6);
                UpdateGlassSlice();
            }
            if (_gloss != null) _gloss.Width = Math.Max(0, w - 4);
            Canvas.SetLeft(_pill, 0);

            double x = Pad;
            double baseBottom = 6 + PillHeight - Math.Round((PillHeight - _iconSize) / 2);
            foreach (var c in _cells)
            {
                if (c.IsSep)
                {
                    Canvas.SetLeft(c.Sep, x + SepW / 2 - 0.5 + c.Shift);
                    Canvas.SetTop(c.Sep, baseBottom - _iconSize * 0.9);
                    c.Center = x + SepW / 2;
                    x += SepW;
                    continue;
                }
                double slotW = (_iconSize + _gap) * c.Cur;
                c.Center = x + slotW / 2;
                double cx = c.Center + c.Shift;
                double pressK = c.Pressed ? 0.94 : 1.0;
                Canvas.SetLeft(c.Img, cx - _iconSize / 2);
                Canvas.SetTop(c.Img, baseBottom - _iconSize);
                c.Scale.ScaleX = c.Cur * pressK;
                c.Scale.ScaleY = c.Cur * pressK;

                if (c.Glow != null)
                {
                    double gs = _iconSize * 1.34 * c.Cur;
                    c.Glow.Width = gs;
                    c.Glow.Height = gs;
                    Canvas.SetLeft(c.Glow, cx - gs / 2);
                    Canvas.SetTop(c.Glow, baseBottom - _iconSize * c.Cur / 2 - gs / 2);
                }
                if (c.Shadow != null)
                {
                    Canvas.SetLeft(c.Shadow, cx - c.Shadow.Width / 2);
                    Canvas.SetTop(c.Shadow, baseBottom - c.Shadow.Height / 2 + 1);
                }
                if (c.Refl != null)
                {
                    double rw = _iconSize * c.Cur;
                    c.Refl.Width = rw;
                    c.Refl.Height = _iconSize * c.Cur;
                    double strip = Math.Max(6, _iconSize * c.Cur * 0.28);
                    c.Refl.Clip = new RectangleGeometry(
                        new Rect(0, _iconSize * c.Cur - strip, rw, strip));
                    Canvas.SetLeft(c.Refl, cx - rw / 2);
                    Canvas.SetTop(c.Refl, baseBottom);
                }

                Canvas.SetLeft(c.Dot, cx - c.Dot.Width / 2);
                Canvas.SetTop(c.Dot, baseBottom + _iconSize * 0.30);
                x += slotW;
            }

            if (_hover >= 0 && _hover < _cells.Count && !_cells[_hover].IsSep)
            {
                var c = _cells[_hover];
                _label.Place(Left + c.Center + c.Shift, Top + baseBottom - _iconSize * c.Cur - 6);
            }
        }

        private void StartTimers()
        {
            _anim = new DispatcherTimer(DispatcherPriority.Render);
            _anim.Interval = TimeSpan.FromMilliseconds(16);
            _anim.Tick += AnimTick;

            _house = new DispatcherTimer();
            _house.Interval = TimeSpan.FromSeconds(3);
            _house.Tick += HouseTick;
            _house.Start();

            _cursor = new DispatcherTimer();
            _cursor.Interval = TimeSpan.FromMilliseconds(90);
            _cursor.Tick += (s, e) => TrackCursor();
            _cursor.Start();   // 常开：让位状态下靠它判断鼠标是否顶到底边
        }

        private void EnsureAnim()
        {
            if (!_anim.IsEnabled) _anim.Start();
        }

        // 让位状态：底部留给用户一条细提示，看得见“Dock 还在，往下戳它”
        private void UpdateHint()
        {
            if (_hint == null) return;
            bool show = _fsHide && !_peek && !_cfg.AutoHide;
            try
            {
                if (show && !_hint.IsVisible) _hint.Show();
                else if (!show && _hint.IsVisible) _hint.Hide();
            }
            catch { }
        }

        private void AnimTick(object s, EventArgs e)
        {
            bool moving = false;
            for (int ci = 0; ci < _cells.Count; ci++)
            {
                var c = _cells[ci];
                if (Math.Abs(c.Cur - c.Target) > 0.002)
                {
                    c.Cur += (c.Target - c.Cur) * 0.22;
                    moving = true;
                }
                else if (c.Cur != c.Target) { c.Cur = c.Target; moving = true; }

                if (Math.Abs(c.Shift - c.ShiftTarget) > 0.15)
                {
                    c.Shift += (c.ShiftTarget - c.Shift) * 0.30;
                    moving = true;
                }
                else if (c.Shift != c.ShiftTarget) { c.Shift = c.ShiftTarget; moving = true; }

                if (c.IsSep || c.Img == null) continue;

                // 透视倾斜（跟光标横向位置）
                if (Math.Abs(c.Skew.AngleX - c.SkewTarget) > 0.05)
                {
                    c.Skew.AngleX += (c.SkewTarget - c.Skew.AngleX) * 0.20;
                    moving = true;
                }
                else if (c.Skew.AngleX != c.SkewTarget) { c.Skew.AngleX = c.SkewTarget; moving = true; }

                // 抬升 / 按压下沉
                int d = _hover < 0 ? 99 : Math.Abs(ci - _hover);
                double liftGoal = c.Pressed ? 3.0 : (d == 0 ? -6.0 : (d == 1 ? -1.6 : 0));
                if (Math.Abs(c.Move.Y - liftGoal) > 0.06)
                {
                    c.Move.Y += (liftGoal - c.Move.Y) * 0.24;
                    moving = true;
                }
                else if (c.Move.Y != liftGoal) { c.Move.Y = liftGoal; moving = true; }

                // 接触阴影：离地越高越大越淡；按下时收紧贴合
                double shGoal = c.Pressed ? 0.52 : (d == 0 ? 0.20 : 0.30);
                double shScale = c.Pressed ? 0.88 : (d == 0 ? 1.18 : 1.0);
                if (c.Shadow != null)
                {
                    if (Math.Abs(c.Shadow.Opacity - shGoal) > 0.005)
                    {
                        c.Shadow.Opacity += (shGoal - c.Shadow.Opacity) * 0.22;
                        moving = true;
                    }
                    c.Shadow.Width = _iconSize * 0.78 * shScale;
                    Canvas.SetLeft(c.Shadow, c.Center - c.Shadow.Width / 2);
                }

                // 背后柔光
                if (c.Glow != null)
                {
                    double glGoal = d == 0 ? 0.85 : (d == 1 ? 0.25 : 0);
                    if (Math.Abs(c.Glow.Opacity - glGoal) > 0.01)
                    {
                        c.Glow.Opacity += (glGoal - c.Glow.Opacity) * 0.20;
                        moving = true;
                    }
                }

                // 玻璃倒影
                if (c.Refl != null)
                {
                    double rfGoal = d == 0 ? 0.34 : (d == 1 ? 0.16 : 0.09);
                    if (Math.Abs(c.Refl.Opacity - rfGoal) > 0.005)
                    {
                        c.Refl.Opacity += (rfGoal - c.Refl.Opacity) * 0.20;
                        moving = true;
                    }
                }
            }
            if (moving) LayoutDock();

            double goal = HideGoal;
            if (Math.Abs(_hideCur - goal) > 0.003)
            {
                _hideCur += (goal - _hideCur) * 0.18;
                Reposition();
                moving = true;
            }
            else if (_hideCur != goal) { _hideCur = goal; Reposition(); moving = true; }

            if (!moving) _anim.Stop();
        }

        private void TrackCursor()
        {
            if (!_ready) return;
            NativeMethods.POINT pt;
            if (!NativeMethods.GetCursorPos(out pt)) return;
            var src = PresentationSource.FromVisual(this);
            if (src == null) return;
            var m = src.CompositionTarget.TransformToDevice;
            double mx = pt.X / m.M11, my = pt.Y / m.M22;
            bool overDock = mx >= Left && mx <= Left + Width && my >= Top && my <= Top + Height;
            if (overDock) DockManager.NoteActivity();
            bool atEdge = my >= _area.Y + _area.H - 8;   // 底边热区 8 DIP，150% 缩放下约 12 像素
            double t = (overDock || atEdge) ? 0 : 1;
            if (t != _hideTarget) { _hideTarget = t; EnsureAnim(); }

            // 让位状态下，鼠标顶到下边缘要能把它叫出来
            bool peek = atEdge || overDock;
            if (peek != _peek) { _peek = peek; EnsureAnim(); UpdateHint(); }
        }

        // 一个定时器包掉运行指示、置顶守卫、任务栏守卫、全屏让位
        private void HouseTick(object s, EventArgs e)
        {
            var hwnd2 = new WindowInteropHelper(this).Handle;
            // 原来每 3 秒无条件 SetWindowPos 一次：即使已经在最上层也会让分层窗口重绘一遍，
            // 白白唤醒渲染线程、刚回收的页又被踩回来。改成先看一眼 WS_EX_TOPMOST，缺了才补。
            if (hwnd2 != IntPtr.Zero)
            {
                int ex = (int)NativeMethods.GetWindowLong(hwnd2, -20);   // GWL_EXSTYLE
                if ((ex & 0x00000008) == 0)                              // WS_EX_TOPMOST
                    NativeMethods.SetWindowPos(hwnd2, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }

            if (_cfg.HideTaskbar) { DockManager.KeepTaskbarHidden(); DockManager.EnsureFullWorkArea(); }

            PollRunning();
            CheckFullscreen();
            DockManager.CheckMenuBarAlive();   // 条子窗口万一没了，这里每拍都会把它重建回来

            // 静下来 90 秒（没在播放大动画、启动台没开）就把工作集还给系统，
            // 不然跑一天会一路涨到 110 MB 以上
            if (!_anim.IsEnabled && !DockManager.LaunchpadOpen && DockManager.IdleFor(90))
                DockManager.TrimMemory(false);
        }

        private void CheckFullscreen()
        {
            // 启动台自己铺满整屏，不能把它当成“全屏应用”而把 Dock 藏起来
            if (DockManager.LaunchpadOpen) { if (_fsHide) { _fsHide = false; EnsureAnim(); } return; }

            bool full = false;
            bool maxed = false;
            try
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                if (fg != IntPtr.Zero)
                {
                    // 自己的窗口（Dock 本体、设置面板、启动台）不参与全屏/最大化判断
                    uint fgPid;
                    NativeMethods.GetWindowThreadProcessId(fg, out fgPid);
                    bool mine = fgPid == NativeMethods.GetCurrentProcessId();
                    var self = new WindowInteropHelper(this).Handle;
                    if (!mine && fg != self)
                    {
                        var sb = new StringBuilder(64);
                        NativeMethods.GetClassName(fg, sb, 64);
                        string cls = sb.ToString();
                        if (cls != "Progman" && cls != "WorkerW" && cls != "Shell_TrayWnd" && cls != "Windows.UI.Core.CoreWindow")
                        {                            NativeMethods.RECT r;
                            if (NativeMethods.GetWindowRect(fg, out r))
                            {
                                int w = r.Right - r.Left, h = r.Bottom - r.Top;
                                // 真全屏：窗口正好等于显示器（全屏视频、游戏）
                                bool fills = Math.Abs(r.Left - _area.PxX) <= 2 && Math.Abs(r.Top - _area.PxY) <= 2
                                    && Math.Abs(w - _area.PxW) <= 2 && Math.Abs(h - _area.PxH) <= 2;
                                // 最大化：系统标记为 zoomed 就算，不看矩形，也不看有没有标题栏——
                                // 豆包、Chrome 这类无边框自绘标题栏的窗口最大化后矩形正好等于屏幕，
                                // 以前会被当成「真全屏」把 Dock 整条藏掉，用户看到的就是 Dock 不见了。
                                bool maximized = NativeMethods.IsZoomed(fg);
                                maxed = maximized;
                                full = fills && !maximized;
                            }
                        }
                    }
                }
            }
            catch { }

            if (!_cfg.FullscreenYield) full = false;
            if (!_cfg.MaxYield) maxed = false;
            bool yieldNow = full || maxed;
            if (yieldNow != _fsHide)
            {
                _fsHide = yieldNow;
                if (!yieldNow) _peek = false;
                EnsureAnim();
                UpdateHint();
            }
        }

        private int _pollN = 0;
        private HashSet<string> _procNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private void PollRunning()
        {
            // 枚举一次全系统进程要建几百个 Process 对象，以前每 3 秒来一遍、而且从不 Dispose，
            // 句柄和托管对象一路堆着。现在 12 秒刷一次，用完立刻 Dispose。
            if (_pollN++ % 4 == 0)
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (var p in Process.GetProcesses())
                    {
                        try { names.Add(p.ProcessName); } catch { }
                        p.Dispose();
                    }
                }
                catch { }
                _procNames = names;
            }
            var names2 = _procNames;

            foreach (var c in _cells)
            {
                if (c.IsSep || c.Dot == null) continue;
                string src = !string.IsNullOrEmpty(c.Item.Target) ? c.Item.Target : c.Item.Path;
                string exe = Path.GetFileNameWithoutExtension(src);
                bool run = exe.Length > 0 && names2.Contains(exe);
                var want = run ? Visibility.Visible : Visibility.Collapsed;
                if (c.Dot.Visibility != want) c.Dot.Visibility = want;
            }
        }

        private void OnDragOver(object s, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent("DoubaoDockIndex"))
            {
                e.Effects = DragDropEffects.Move;
                if (e.Data.GetDataPresent("DoubaoDockIndex")) OpenHole(e.GetPosition(this).X);
                e.Handled = true;
            }
        }

        // 拖动中：在松手会插入的位置把整排挤开一个格子的空档，被拖那颗跟着指针走
        private void OpenHole(double x)
        {
            if (_dragFrom < 0 || _dragFrom >= _cells.Count) return;
            int to = InsertIndexAt(x);
            double slot = _iconSize + _gap;
            for (int i = 0; i < _cells.Count; i++)
            {
                if (i == _dragFrom) continue;
                double t = 0;
                if (_dragFrom < to && i > _dragFrom && i < to) t = -slot;   // 往右拖：中间的往左让
                else if (_dragFrom > to && i >= to && i < _dragFrom) t = slot; // 往左拖：中间的往右让
                _cells[i].ShiftTarget = t;
            }
            var dc = _cells[_dragFrom];
            double want = x - dc.Center;
            double lo = Pad - dc.Center, hi = Width - Pad - dc.Center;
            dc.ShiftTarget = Math.Max(lo, Math.Min(hi, want));
            EnsureAnim();
        }

        private void EndDragVisual()
        {
            _dragFrom = -1;
            foreach (var c in _cells) c.ShiftTarget = 0;
            EnsureAnim();
        }

        // 插入位置按真实图标中心算（趁机放大时排布会变，固定步长的算法会对不上）
        private int InsertIndexAt(double x)
        {
            int to = _cells.Count;
            for (int i = 0; i < _cells.Count; i++)
            {
                if (x < _cells[i].Center) { to = i; break; }
            }
            // 「启动台」固定最左，不能把别的图标丢到它前面
            int min = FirstAppIndex();
            return Math.Max(min, Math.Min(_cells.Count, to));
        }

        private void OnDrop(object s, DragEventArgs e)
        {
            try
            {
                if (e.Data.GetDataPresent("DoubaoDockIndex"))
                {
                    EndDragVisual();
                    int from = (int)e.Data.GetData("DoubaoDockIndex");
                    double x = e.GetPosition(this).X;
                    int to = InsertIndexAt(x);
                    if (to > from) to--;
                    if (from >= 0 && from < _cfg.Items.Count && to >= 0)
                    {
                        if (to > _cfg.Items.Count - 1) to = _cfg.Items.Count - 1;
                        if (to != from)
                        {
                            var it = _cfg.Items[from];
                            _cfg.Items.RemoveAt(from);
                            _cfg.Items.Insert(to, it);
                            _cfg.Save();
                            BuildCells();
                        }
                    }
                    e.Handled = true;
                    return;
                }

                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                    foreach (var f in files)
                    {
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext != ".lnk" && ext != ".exe" && ext != ".url") continue;
                        _cfg.Items.Add(new DockItem
                        {
                            Name = Path.GetFileNameWithoutExtension(f),
                            Path = f,
                            Target = ext == ".lnk" ? DockConfig.ResolveTarget(f) : f
                        });
                    }
                    _cfg.Save();
                    BuildCells();
                    e.Handled = true;
                }
            }
            catch { }
        }

        private int NearestInsertIndex(double x)
        {
            int result = _cfg.Items.Count;
            double cur = Pad;
            for (int i = 0; i < _cells.Count; i++)
            {
                double wdt = _cells[i].IsSep ? SepW : (_iconSize + _gap);
                if (x <= cur + wdt / 2) { result = i; break; }
                cur += wdt;
            }
            return Math.Max(0, Math.Min(_cfg.Items.Count, result));
        }

        private ContextMenu BuildMenu()
        {
            var menu = new ContextMenu();
            menu.Foreground = Brushes.White;
            DarkMenu.Apply(menu);

            var settings = new MenuItem { Header = "设置…" };
            settings.Click += (s, e) => DockManager.OpenSettings(this);
            menu.Items.Add(settings);

            var add = new MenuItem { Header = "添加应用…" };
            add.Click += (s, e) => AddApps();
            menu.Items.Add(add);

            var reload = new MenuItem { Header = "重载配置" };
            reload.Click += (s, e) => DockManager.ReloadAll();
            menu.Items.Add(reload);

            var edit = new MenuItem { Header = "编辑配置文件" };
            edit.Click += (s, e) =>
            {
                try { Process.Start("notepad.exe", "\"" + _cfg.FilePath + "\""); } catch { }
            };
            menu.Items.Add(edit);

            menu.Items.Add(new Separator());

            var auto = DarkMenu.Toggle("自动隐藏", _cfg.AutoHide, delegate (bool on)
            {
                _cfg.AutoHide = on;
                if (!on) { _hideTarget = 0; if (_cursor != null) _cursor.Stop(); }
                else if (_cursor != null) _cursor.Start();
                _cfg.Save();
                EnsureAnim();
            });
            menu.Items.Add(auto);

            var taskbar = DarkMenu.Toggle("隐藏系统任务栏", _cfg.HideTaskbar, delegate (bool on)
            {
                _cfg.HideTaskbar = on;
                _cfg.Save();
                DockManager.ApplySystemSettings();
            });
            menu.Items.Add(taskbar);

            var menuBar = DarkMenu.Toggle("顶部菜单栏", _cfg.MenuBar, delegate (bool on)
            {
                _cfg.MenuBar = on;
                _cfg.Save();
                DockManager.ApplySystemSettings();
            });
            menu.Items.Add(menuBar);

            var yieldItem = DarkMenu.Toggle("全屏应用时让位", _cfg.FullscreenYield, delegate (bool on)
            {
                _cfg.FullscreenYield = on;
                _cfg.Save();
                if (!on) { _fsHide = false; EnsureAnim(); }
            });
            menu.Items.Add(yieldItem);

            var maxYield = DarkMenu.Toggle("最大化窗口时让位", _cfg.MaxYield, delegate (bool on)
            {
                _cfg.MaxYield = on;
                _cfg.Save();
                if (!on) { _fsHide = false; _peek = false; EnsureAnim(); }
            });
            menu.Items.Add(maxYield);

            var boot = DarkMenu.Toggle("开机自启", IsStartupEnabled(), delegate (bool on) { SetStartup(on); });
            menu.Items.Add(boot);

            menu.Items.Add(new Separator());

            var quit = new MenuItem { Header = "退出 Dock" };
            quit.Click += (s, e) => DockManager.Quit();
            menu.Items.Add(quit);

            return menu;
        }

        private void AddApps()
        {
            var dlg = new OpenFileDialog
            {
                Title = "选择要加入 Dock 的应用",
                Multiselect = true,
                Filter = "程序或快捷方式|*.lnk;*.exe;*.url|所有文件|*.*"
            };
            if (dlg.ShowDialog() != true) return;
            foreach (var f in dlg.FileNames)
            {
                _cfg.Items.Add(new DockItem
                {
                    Name = Path.GetFileNameWithoutExtension(f),
                    Path = f,
                    Target = f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? DockConfig.ResolveTarget(f) : f
                });
            }
            _cfg.Save();
            BuildCells();
        }

        internal void Reload(DockConfig cfg)
        {
            _cfg = cfg;
            _iconSize = cfg.IconSize;
            _gap = Math.Round(_iconSize * GapRatio);
            AutoFit();
            Height = PillHeight + 12;
            if (_pill != null) _pill.Height = PillHeight;
            if (_gloss != null) _gloss.Height = PillHeight - 4;
            _shH = -1;          // 高度变了，阴影三张图要重新渲染
            BuildCells();
            Reposition();
            ApplyRegion();

            if (_cursor != null) _cursor.Start();
            EnsureAnim();
        }

        internal void SetDockVisible(bool visible)
        {
            if (this == null) return;
            try { Visibility = visible ? Visibility.Visible : Visibility.Hidden; } catch { }
            if (visible)
            {
                // 关掉启动台后立刻回到原位，不等下一轮全屏检测
                _fsHide = false;
                EnsureAnim();
            }
        }

        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "DoubaoDock";

        private static bool IsStartupEnabled()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue(RunName) != null;
            }
            catch { return false; }
        }

        private static void SetStartup(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    string dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
                    if (on)
                    {
                        k.SetValue(RunName, "\"" + dir + "\\DoubaoDock.exe\" --startup");
                        // 守护单独一个 exe 名：只结束 Dock 不会把它连坐杀掉
                        string guard = Path.Combine(dir, "DockGuard.exe");
                        if (File.Exists(guard)) k.SetValue("DoubaoDockGuard", "\"" + guard + "\" --guard");
                    }
                    else
                    {
                        k.DeleteValue(RunName, false);
                        k.DeleteValue("DoubaoDockGuard", false);
                    }
                }
            }
            catch { }
        }
    }

    // 管所有屏幕上的 Dock 窗口、启动台、设置面板和系统层状态
    internal static class DockManager
    {
        private static DockConfig _cfg;
        private static List<DockWindow> _wins = new List<DockWindow>();
        private static DispatcherTimer _watch;
        private static string _signature = "";
        private static LaunchpadWindow _launchpad = null;
        private static MenuBarWindow _menuBar = null;
        private static bool _taskbarHiddenByUs = false;

        internal static DockConfig Config { get { return _cfg; } }
        internal static bool LaunchpadOpen { get { return _launchpad != null && _launchpad.IsVisible && !_launchpad.IsClosing; } }

        // ---------------- 内存回收 ----------------
        // WPF 不主动把工作集还给系统，长时间挂着会一路涨到 110 MB 以上。
        // 空闲时做一次「GC + SetProcessWorkingSetSize(-1,-1)」，任务管理器里能落到 20 MB 上下。
        internal static DateTime LastActivity = DateTime.UtcNow;
        private static DateTime _lastTrim = DateTime.MinValue;
        private static int _trimBusy = 0;

        internal static void NoteActivity()
        {
            LastActivity = DateTime.UtcNow;
        }

        internal static bool IdleFor(double seconds)
        {
            return (DateTime.UtcNow - LastActivity).TotalSeconds >= seconds;
        }

        // hard=true：GC 走阻塞式 + 压缩 LOH，适合启动台/设置关掉之后
        // hard=false：只做后台 GC，适合平时空闲
        // force=true：跳过 90 秒节流（启动台刚关这种大额释放必须立刻做）
        internal static void TrimMemory(bool hard, bool force = false)
        {
            if (!force && (DateTime.UtcNow - _lastTrim).TotalSeconds < 90) return;
            if (System.Threading.Interlocked.CompareExchange(ref _trimBusy, 1, 0) != 0) return;
            _lastTrim = DateTime.UtcNow;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (hard)
                    {
                        // 整屏底图是 8MB 级大对象，碎片留在 LOH 里不压缩就一直占着 commit
                        System.Runtime.GCSettings.LargeObjectHeapCompactionMode =
                            System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
                        GC.Collect(2, GCCollectionMode.Forced, true, true);
                        GC.WaitForPendingFinalizers();
                        GC.Collect(2, GCCollectionMode.Forced, true, true);
                    }
                    else
                    {
                        GC.Collect(2, GCCollectionMode.Forced, false, false);
                    }
                    // 把已经用不到的页还给系统（-1/-1 就是「立刻修剪一次」）
                    NativeMethods.SetProcessWorkingSetSize(
                        NativeMethods.GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
                }
                catch { }
                finally { System.Threading.Interlocked.Exchange(ref _trimBusy, 0); }
            });
        }

        internal static void Start()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dock.ini");
            _cfg = DockConfig.Load(path);
            if (!File.Exists(path)) { try { _cfg.Save(); } catch { } }
            ApplySystemSettings();
            BuildWindows();

            // 后台预热应用清单：第一次打开启动台就不用等枚举 shell:AppsFolder
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try { AppCatalog.Scan(); } catch { }
            });

            _watch = new DispatcherTimer();
            _watch.Interval = TimeSpan.FromSeconds(3);
            _watch.Tick += (s, e) =>
            {
                string sig = Signature();
                if (sig != _signature)
                {
                    _signature = sig;
                    BuildWindows();
                }
            };
            _watch.Start();
        }

        private static string Signature()
        {
            var sb = new StringBuilder();
            foreach (var a in Displays.Enumerate())
                sb.Append((int)Math.Round(a.W) + "x" + (int)Math.Round(a.H) + "@" + (int)Math.Round(a.X) + "," + (int)Math.Round(a.Y) + ";");
            return sb.ToString();
        }

        // 菜单栏占掉的那条高度（物理像素）。工作区要从它下面开始，
        // 这样最大化窗口的标题栏正好露在菜单栏下方。
        internal static int MenuBarInsetPx
        {
            get
            {
                if (_cfg == null || !_cfg.MenuBar) return 0;
                // 开了「鼠标离开自动收起」就把整块屏幕让出来，菜单栏改成浮在上面，
                // 这样收起时不会在顶上留一条空壁纸，最大化窗口也真的顶到最上面。
                if (_cfg.MenuBarAutoHide) return 0;
                double scale = 1.0;
                try { using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96.0; } catch { }
                return (int)Math.Round(MenuBarWindow.BarH * scale);
            }
        }

        internal static void EnsureMenuBar()
        {
            bool want = _cfg != null && _cfg.MenuBar;
            if (!want)
            {
                if (_menuBar != null) { try { _menuBar.Close(); } catch { } _menuBar = null; }
                return;
            }
            if (_menuBar != null)
            {
                // 引用在、窗口已经没了（被关掉/创建失败）→ 丢掉重建，否则 SetBarPos 一直抛异常，
                // 菜单栏就永久消失，只有重启 Dock 才回来。
                bool alive = false;
                try { alive = _menuBar.IsLoaded && PresentationSource.FromVisual(_menuBar) != null; } catch { }
                if (alive) { try { _menuBar.SetBarPos(); } catch { } return; }
                try { _menuBar.Close(); } catch { }
                _menuBar = null;
            }
            var area = Displays.Enumerate();
            if (area.Count == 0) return;
            ScreenArea primary = area[0];
            foreach (var a in area) if (a.Primary) { primary = a; break; }
            try
            {
                _menuBar = new MenuBarWindow(primary);
                _menuBar.Show();
            }
            catch (Exception ex)
            {
                _menuBar = null;
                // 建窗口失败要留痕，不然就是「菜单栏不见了」但日志什么都没有
                try
                {
                    File.AppendAllText(Path.Combine(Path.GetDirectoryName(_cfg.FilePath), "bar-error.txt"),
                        DateTime.Now.ToString("HH:mm:ss.fff") + " " + ex + "\r\n", Encoding.UTF8);
                }
                catch { }
            }
        }

        // 轻量存活检查：只探窗口还在不在，正常时什么都不做（不碰 SetWindowPos）
        internal static void CheckMenuBarAlive()
        {
            if (_cfg == null || !_cfg.MenuBar) return;
            bool alive = false;
            try { alive = _menuBar != null && _menuBar.IsLoaded && PresentationSource.FromVisual(_menuBar) != null; } catch { }
            if (!alive) EnsureMenuBar();
        }

        private static void BuildWindows()
        {
            foreach (var w in _wins) { try { w.Close(); } catch { } }
            _wins.Clear();

            _signature = Signature();
            var areas = Displays.Enumerate();
            foreach (var a in areas)
            {
                try
                {
                    var w = new DockWindow(_cfg, a);
                    _wins.Add(w);
                    w.Show();
                }
                catch { }
            }
        }

        internal static void ReloadAll()
        {
            try
            {
                _cfg = DockConfig.Load(_cfg.FilePath);
                ApplySystemSettings();
            }
            catch { }
            foreach (var w in _wins)
            {
                try { w.Reload(_cfg); } catch { }
            }
        }

        // 设置面板同一时间只允许存在一个：以前连点两下入口会叠出两个窗口，
        // 关掉其中一个之后另一个停在奇怪的坐标上，屏幕上会剩一条黑的碎片。
        private static SettingsWindow _settingsWin;

        internal static void OpenSettings(DockWindow owner)
        {
            if (_settingsWin != null)
            {
                try { _settingsWin.Activate(); } catch { }
                return;
            }
            var win = new SettingsWindow(_cfg);
            _settingsWin = win;
            try
            {
                if (owner != null) win.Owner = owner;
                win.ShowDialog();
            }
            finally
            {
                _settingsWin = null;
            }
            try { if (win.Saved) ReloadAll(); } catch { }
            NoteActivity();
            TrimMemory(true, true);
        }

        internal static void OpenLaunchpadPrimary()
        {
            if (_wins.Count == 0) return;
            OpenLaunchpad(_wins[0].Area);
        }

        internal static void OpenLaunchpad(ScreenArea area)
        {
            OpenLaunchpad(area, null);
        }

        internal static void OpenLaunchpad(ScreenArea area, string query)
        {
            if (_launchpad != null)
            {
                if (_launchpad.IsVisible && !_launchpad.IsClosing)
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(query)) _launchpad.SetQuery(query);
                        _launchpad.Activate();
                    }
                    catch { }
                    return;
                }
                // 卡在“构造了但没显示”的旧实例会把入口堵死，直接丢掉重开
                try { _launchpad.Close(); } catch { }
                _launchpad = null;
            }

            double lx = area.X, ly = area.Y, lw = area.W, lh = area.H;
            int pxw = area.PxW, pxh = area.PxH;

            LaunchpadWindow lp;
            try
            {
                lp = new LaunchpadWindow(lx, ly, lw, lh, pxw, pxh, query);
            }
            catch (Exception ex)
            {
                try
                {
                    File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "launchpad-error.log"),
                        DateTime.Now.ToString("HH:mm:ss") + " 构造失败: " + ex + "\r\n");
                }
                catch { }
                return;
            }
            _launchpad = lp;
            var mine = lp;
            lp.Closed += (s, e) =>
            {
                // 只有“当前这个”关掉才清理状态：旧实例的 Closed 晚到时会栽赃给新开的窗口
                if (_launchpad == mine)
                {
                    _launchpad = null;
                    ShowDocks(true);
                }
                Backdrop.Drop();
                // 回收丢到后台线程：以前这两轮强制 GC 卡在 UI 线程上，关启动台会顿一下
                NoteActivity();
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    System.Threading.Thread.Sleep(400);
                    TrimMemory(true, true);
                });
            };
            try
            {
                lp.Show();
            }
            catch (Exception ex)
            {
                try
                {
                    File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "launchpad-error.log"),
                        DateTime.Now.ToString("HH:mm:ss") + " Show 失败: " + ex + "\r\n");
                }
                catch { }
                _launchpad = null;
                return;
            }
            ShowDocks(false);
            try { lp.Activate(); } catch { }
        }

        private static void ShowDocks(bool visible)
        {
            foreach (var w in _wins) w.SetDockVisible(visible);
        }

        // 把系统任务栏藏起来 / 放回来 / 挪到顶部
        internal static void KeepTaskbarHidden()
        {
            try
            {
                var h = NativeMethods.FindWindow("Shell_TrayWnd", null);
                if (h != IntPtr.Zero && NativeMethods.IsWindowVisible(h))
                {
                    NativeMethods.ShowWindow(h, NativeMethods.SW_HIDE);
                    _taskbarHiddenByUs = true;
                }
                var h2 = NativeMethods.FindWindow("Shell_SecondaryTrayWnd", null);
                if (h2 != IntPtr.Zero && NativeMethods.IsWindowVisible(h2))
                    NativeMethods.ShowWindow(h2, NativeMethods.SW_HIDE);
            }
            catch { }
        }

        internal static void ShowTaskbarAgain()
        {
            try
            {
                var h = NativeMethods.FindWindow("Shell_TrayWnd", null);
                if (h != IntPtr.Zero) NativeMethods.ShowWindow(h, NativeMethods.SW_SHOW);
                var h2 = NativeMethods.FindWindow("Shell_SecondaryTrayWnd", null);
                if (h2 != IntPtr.Zero) NativeMethods.ShowWindow(h2, NativeMethods.SW_SHOW);
                _taskbarHiddenByUs = false;
            }
            catch { }
        }
        internal static void ApplySystemSettings()
        {
            EnsureMenuBar();
            Hotkey.Start(delegate { try { OpenLaunchpadPrimary(); } catch { } });
            // 统一 Ctrl+Alt+<键>：K 截屏、L 锁屏、M 静音开关（Space 已在 Start 里绑给启动台）
            Hotkey.Bind(0x4B, delegate
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-screenclip:") { UseShellExecute = true }); } catch { }
            });
            Hotkey.Bind(0x4C, delegate { Power.Lock(); });
            Hotkey.Bind(0x4D, delegate { AudioControl.SetMute(!AudioControl.Muted); Hud.ShowVolume(); });
            // 音量 HUD：轮询系统音量，谁改的（键盘音量键、别的程序）都跟着亮
            Hud.Poll();
            if (_cfg.HideTaskbar)
            {
                if (_cfg.TaskbarTop) SetTaskbarEdge(true);
                KeepTaskbarHidden();
                EnsureFullWorkArea();
                return;
            }
            ShowTaskbarAgain();
            SetTaskbarEdge(_cfg.TaskbarTop);
        }

        // 任务栏只是“藏起来”，系统仍然按它占 48px 给最大化窗口留白，
        // 结果最大化后底下露一条壁纸，看起来像“不能全屏”。
        // 先把任务栏改成自动隐藏（自动隐藏的 appbar 不占工作区），
        // 再把工作区设成「菜单栏下沿 → 屏幕最下沿」：上面给菜单栏留一条，下面不留。
        internal static void EnsureFullWorkArea()
        {
            int sw = NativeMethods.GetSystemMetrics(0), sh = NativeMethods.GetSystemMetrics(1);
            int top = MenuBarInsetPx;      // 顶部菜单栏占掉的高度（没开就是 0）
            try
            {
                var cur = new NativeMethods.RECT();
                if (NativeMethods.SystemParametersInfo(0x0030, 0, ref cur, 0) &&
                    cur.Left == 0 && Math.Abs(cur.Top - top) <= 1 && cur.Right == sw && cur.Bottom == sh)
                    return;   // 已经是目标工作区，不动
            }
            catch { }

            try
            {
                var h = NativeMethods.FindWindow("Shell_TrayWnd", null);
                if (h != IntPtr.Zero)
                {
                    var abd = new NativeMethods.APPBARDATA();
                    abd.cbSize = Marshal.SizeOf(typeof(NativeMethods.APPBARDATA));
                    abd.hWnd = h;
                    abd.lParam = 0x1;          // ABS_AUTOHIDE
                    NativeMethods.SHAppBarMessage(0x000A, ref abd);   // ABM_SETSTATE
                }
            }
            catch { }

            try
            {
                // 工作区 = 菜单栏下沿 → 屏幕最下沿（下面不留，因为任务栏是自动隐藏的）
                var full = new NativeMethods.RECT { Left = 0, Top = top, Right = sw, Bottom = sh };
                // 注意：这里不能带 SPIF_SENDCHANGE，explorer 一收到广播就会按 appbar 重算工作区，
                // 把我们设的值立刻抹回「整屏」。带 0 只改不广播，静悄悄生效。
                NativeMethods.SystemParametersInfo(0x002F, 0, ref full, 0);
            }
            catch { }
            if (_menuBar != null) { try { _menuBar.SetBarPos(); } catch { } }
            NudgeMaximized();
        }

        // 工作区变了下沿位置，已经最大化的窗口不会自己挪——它们只在收到 WM_SETTINGCHANGE 时才重新铺。
        // 这里只发给“正在最大化”的那个窗口本身，不广播（广播会让 explorer 重算工作区，把上面设的值抹掉）。
        private static void NudgeMaximized()
        {
            try
            {
                uint me = (uint)NativeMethods.GetCurrentProcessId();
                IntPtr dummy = IntPtr.Zero;
                NativeMethods.EnumWindows(delegate(IntPtr h, IntPtr p)
                {
                    if (!NativeMethods.IsWindowVisible(h)) return true;
                    if (!NativeMethods.IsZoomed(h)) return true;
                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(h, out pid);
                    if (pid == me) return true;
                    NativeMethods.SendMessageTimeout(h, 0x001A /*WM_SETTINGCHANGE*/, (IntPtr)0x2F,
                        "WorkArea", 0x0002 /*SMTO_ABORTIFHUNG*/, 80, out dummy);
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
        }

        // 把任务栏挪到屏幕顶部（底部则还原），失败时什么也不做
        private static bool SetTaskbarEdge(bool top)
        {
            try
            {
                var h = NativeMethods.FindWindow("Shell_TrayWnd", null);
                if (h == IntPtr.Zero) return false;
                int sw = NativeMethods.GetSystemMetrics(0), sh = NativeMethods.GetSystemMetrics(1);
                double scale = 1.0;
                using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96.0;
                int barH = Math.Max(28, (int)Math.Round(40 * scale));

                var abd = new NativeMethods.APPBARDATA();
                abd.cbSize = Marshal.SizeOf(typeof(NativeMethods.APPBARDATA));
                abd.hWnd = h;
                abd.uEdge = (uint)(top ? 1 : 3);
                abd.rc = new NativeMethods.RECT();
                abd.rc.Left = 0;
                abd.rc.Right = sw;
                abd.rc.Top = top ? 0 : sh - barH;
                abd.rc.Bottom = top ? barH : sh;
                NativeMethods.SHAppBarMessage(0x0003, ref abd);
                NativeMethods.SetWindowPos(h, IntPtr.Zero, abd.rc.Left, abd.rc.Top,
                    abd.rc.Right - abd.rc.Left, abd.rc.Bottom - abd.rc.Top,
                    NativeMethods.SWP_SHOWWINDOW | NativeMethods.SWP_NOACTIVATE);
                return true;
            }
            catch { return false; }
        }

        internal static void Quit()
        {
            Quitting = true;   // 先告诉守护“这是用户主动退出”，别再把我拉起来
            try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "quit.flag"), DateTime.Now.ToString("s")); } catch { }
            try
            {
                foreach (var p in Process.GetProcessesByName("DockGuard"))
                {
                    try { p.Kill(); } catch { }
                }
            }
            catch { }
            ShowTaskbarAgain();
            try { SetTaskbarEdge(false); } catch { }
            // HUD 是独立窗口，不随主窗口一起死；退出前自己收，别留一个透明层浮在桌面上
            try { Hud.CloseForQuit(); } catch { }
            Application.Current.Shutdown();
        }

        // 用户从菜单退出时为 true，守护进程看到它就收工
        internal static volatile bool Quitting = false;
    }

    public static class Program
    {
        private static System.Threading.Mutex _mutex;

        private static void TryLogCrash(Exception ex)
        {
            try
            {
                var p = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.txt");
                File.AppendAllText(p, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " +
                    (ex == null ? "(null)" : ex.ToString()) + Environment.NewLine + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        private static void GuardLog(string s)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "guard.txt"),
                    DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine);
            }
            catch { }
        }

        // 守护进程：Dock 万一被结束/崩掉，2 秒内把它拉回来；拉不起来就把任务栏还给用户
        private static System.Threading.Mutex _guardMutex;   // 守护的单实例锁，必须活到进程结束
        private static void RunGuard()
        {
            bool mine;
            // 必须挂静态字段：局部变量被 GC 回收后句柄就关了，锁一放掉，后面的守护全都以为自己是第一个
            _guardMutex = new System.Threading.Mutex(true, "DoubaoDock.Guard", out mine);
            if (!mine) return;                     // 已经有守护在跑
            GuardLog("guard start");
            string dir0 = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? "";
            string exe = Path.Combine(dir0, "DoubaoDock.exe");
            if (!File.Exists(exe)) exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            int fails = 0;
            while (true)
            {
                // 用户从菜单点了“退出 Dock”：守护跟着收工，别再把 Dock 拉起来
                try
                {
                    if (File.Exists(Path.Combine(dir0, "quit.flag")))
                    {
                        File.Delete(Path.Combine(dir0, "quit.flag"));
                        GuardLog("quit flag -> guard exit");
                        return;
                    }
                }
                catch { }

                bool alive;
                try
                {
                    bool created;
                    var probe = new System.Threading.Mutex(false, "DoubaoDock.SingleInstance", out created);
                    alive = !created;
                    probe.Dispose();   // 必须关掉句柄，否则守护自己会把名字撑着，“活着”永远为真
                }
                catch (Exception ex) { alive = false; GuardLog("probe err " + ex.Message); }

                try
                {
                    if (!alive)
                    {
                        var psi = new ProcessStartInfo(exe, "--startup");
                        psi.UseShellExecute = false;
                        psi.WorkingDirectory = Path.GetDirectoryName(exe) ?? "";
                        var pr = Process.Start(psi);
                        GuardLog("dock dead -> start pid=" + (pr == null ? 0 : pr.Id));
                        System.Threading.Thread.Sleep(5000);
                        fails++;
                        if (fails >= 2) DockManager.ShowTaskbarAgain();
                        continue;
                    }
                    fails = 0;
                }
                catch (Exception ex) { fails++; GuardLog("start err " + ex.GetType().Name + ": " + ex.Message); }
                System.Threading.Thread.Sleep(2000);
            }
        }

        [STAThread]
        public static void Main(string[] args)
        {
            if (Array.IndexOf(args, "--guard") >= 0) { RunGuard(); return; }

            // 排查用：导出应用分类清单（放在单实例判断之前，Dock 正在跑也能用）
            if (Array.IndexOf(args, "--dump") >= 0)
            {
                var sbD = new StringBuilder();
                foreach (var itD in AppCatalog.Scan())
                    sbD.AppendLine(itD.Category + "\t" + itD.Name + "\t" + itD.Path);
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog.txt"), sbD.ToString(), Encoding.UTF8);
                return;
            }
            // 正常启动说明用户又想把 Dock 跑起来，清掉上次的退出标记
            try { File.Delete(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "quit.flag")); } catch { }

            // 每个正常实例都确保有一个守护在（守护自己用命名互斥量去重，不会重复）
            try
            {
                bool created;
                var g = new System.Threading.Mutex(true, "DoubaoDock.Guard", out created);
                if (created)
                {
                    string gdir = AppDomain.CurrentDomain.BaseDirectory;
                    string gexe = Path.Combine(gdir, "DockGuard.exe");
                    if (!File.Exists(gexe)) gexe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                    var psi = new ProcessStartInfo(gexe, "--guard");
                    psi.UseShellExecute = false;
                    psi.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                    psi.CreateNoWindow = true;
                    Process.Start(psi);
                }
                g.Dispose();
            }
            catch { }

            // 单实例：重复双击不该叠出第二条 Dock（会互相抢任务栏）。            // 但 --launchpad / --settings 要能转发给已在跑的那条，所以用命名事件当信号。
            bool first;
            var mutex = new System.Threading.Mutex(true, "DoubaoDock.SingleInstance", out first);
            _mutex = mutex;    // 必须挂静态字段：局部变量后面不再使用会被 GC 回收，句柄一放掉锁就没了    // 必须挂静态字段：局部变量后面不再使用会被 GC 回收，句柄一放掉锁就没了
            bool wantLp = Array.IndexOf(args, "--launchpad") >= 0;
            bool wantSet = Array.IndexOf(args, "--settings") >= 0;
            if (!first)
            {
                try
                {
                    if (wantLp) System.Threading.EventWaitHandle.OpenExisting("DoubaoDock.OpenLaunchpad").Set();
                    else if (wantSet) System.Threading.EventWaitHandle.OpenExisting("DoubaoDock.OpenSettings").Set();
                }
                catch { }
                return;
            }

            var lpSignal = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, "DoubaoDock.OpenLaunchpad");
            var setSignal = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, "DoubaoDock.OpenSettings");

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Exit += (s, e) => { try { DockManager.ShowTaskbarAgain(); } catch { } };
            app.DispatcherUnhandledException += (s, e) =>
            {
                TryLogCrash(e.Exception);
                e.Handled = true;   // 单次 UI 异常不该整条 Dock 崩掉
                try { DockManager.ShowTaskbarAgain(); } catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                TryLogCrash(e.ExceptionObject as Exception);
                try { DockManager.ShowTaskbarAgain(); } catch { }
            };

            DockManager.Start();

            // 监听外部信号（第二条进程只负责通知，不自建窗口）
            var lpThread = new System.Threading.Thread(delegate ()
            {
                while (true)
                {
                    if (lpSignal.WaitOne() == false) continue;
                    try { app.Dispatcher.BeginInvoke(new Action(delegate { DockManager.OpenLaunchpadPrimary(); })); } catch { }
                }
            });
            lpThread.IsBackground = true;
            lpThread.SetApartmentState(System.Threading.ApartmentState.MTA);
            lpThread.Start();

            var setThread = new System.Threading.Thread(delegate ()
            {
                while (true)
                {
                    if (setSignal.WaitOne() == false) continue;
                    try { app.Dispatcher.BeginInvoke(new Action(delegate { DockManager.OpenSettings(null); })); } catch { }
                }
            });
            setThread.IsBackground = true;
            setThread.SetApartmentState(System.Threading.ApartmentState.MTA);
            setThread.Start();

            bool settingsCue = false, lpCue = false;
            foreach (var a in args)
            {
                if (a == "--settings") settingsCue = true;
                if (a == "--launchpad") lpCue = true;
            }
            if (settingsCue)
            {
                app.Startup += (s, e) => app.Dispatcher.BeginInvoke(
                    new Action(delegate { DockManager.OpenSettings(null); }),
                    DispatcherPriority.ApplicationIdle);
            }
            if (lpCue)
            {
                app.Startup += (s, e) => app.Dispatcher.BeginInvoke(
                    new Action(delegate { DockManager.OpenLaunchpadPrimary(); }),
                    DispatcherPriority.ApplicationIdle);
            }

            app.Run();
        }
    }
}

