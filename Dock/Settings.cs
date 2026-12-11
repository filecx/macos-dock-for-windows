using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace DoubaoDock
{
    // 极简设置面板：尺寸、开关、应用清单（上移/下移/删除/添加），保存即写回 dock.ini
    internal class SettingsWindow : Window
    {
        private DockConfig _cfg;
        private double _iconSize;
        private bool _autoHide;
        private bool _hideTaskbar;
        private bool _yield;
        private bool _maxYield;
        private bool _taskbarTop;
        private bool _menuBar;
        private bool _menuBarAutoHide;
        private bool _glass;
        private List<DockItem> _items;
        private StackPanel _listHost;
        private TextBlock _sizeText;
        public bool Saved = false;

        private static readonly Brush PanelBrush = new SolidColorBrush(Color.FromRgb(30, 33, 41));
        private static readonly Brush TextBrush = new SolidColorBrush(Color.FromRgb(238, 240, 245));
        private static readonly Brush DimBrush = new SolidColorBrush(Color.FromRgb(150, 156, 168));

        public SettingsWindow(DockConfig cfg)
        {
            _cfg = cfg;
            _iconSize = cfg.IconSize;
            _autoHide = cfg.AutoHide;
            _hideTaskbar = cfg.HideTaskbar;
            _yield = cfg.FullscreenYield;
            _maxYield = cfg.MaxYield;
            _taskbarTop = cfg.TaskbarTop;
        _menuBar = cfg.MenuBar;
        _menuBarAutoHide = cfg.MenuBarAutoHide;
            _glass = cfg.Glass;
            _items = new List<DockItem>();
            foreach (var it in cfg.Items) _items.Add(new DockItem { Name = it.Name, Path = it.Path, Target = it.Target, IsSeparator = it.IsSeparator });

            Title = "Dock 设置";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Width = 560;
            Height = 655;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            Topmost = true;

            var shell = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = PanelBrush,
                BorderBrush = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            shell.Child = grid;
            Content = shell;

            // 标题条（可拖动）
            var title = new Border { Height = 52, Background = Brushes.Transparent };
            var tbar = new TextBlock
            {
                Text = "Dock 设置",
                Foreground = TextBrush,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(22, 0, 0, 0)
            };
            title.Child = tbar;
            title.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            Grid.SetRow(title, 0);
            grid.Children.Add(title);

            // 主体
            var body = new StackPanel { Margin = new Thickness(22, 0, 22, 0) };
            Grid.SetRow(body, 1);
            grid.Children.Add(body);

            // 图标尺寸
            var sizeRow = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
            var lbl = Label("图标大小");
            Grid.SetColumn(lbl, 0);
            sizeRow.Children.Add(lbl);

            var slider = new Slider
            {
                Minimum = 28, Maximum = 56, SmallChange = 1, LargeChange = 2,
                Value = _iconSize, IsSnapToTickEnabled = true, TickFrequency = 1,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 8, 0)
            };
            Grid.SetColumn(slider, 1);
            sizeRow.Children.Add(slider);

            _sizeText = new TextBlock
            {
                Text = ((int)_iconSize).ToString(),
                Foreground = TextBrush,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Right
            };
            Grid.SetColumn(_sizeText, 2);
            sizeRow.Children.Add(_sizeText);
            slider.ValueChanged += (s, e) =>
            {
                _iconSize = Math.Round(slider.Value);
                _sizeText.Text = ((int)_iconSize).ToString();
            };
            body.Children.Add(sizeRow);

            body.Children.Add(Toggle("鼠标离开时自动隐藏", _autoHide, delegate(bool v) { _autoHide = v; }));
            body.Children.Add(Toggle("隐藏 Windows 任务栏", _hideTaskbar, delegate(bool v) { _hideTaskbar = v; }));
            body.Children.Add(Toggle("顶部菜单栏（macOS 风格）", _menuBar, delegate(bool v) { _menuBar = v; }));
            body.Children.Add(Toggle("菜单栏鼠标离开自动收起", _menuBarAutoHide, delegate(bool v) { _menuBarAutoHide = v; }));
            body.Children.Add(Toggle("Dock 半透明毛玻璃底", _glass, delegate(bool v) { _glass = v; }));
            body.Children.Add(Toggle("全屏应用时自动让位", _yield, delegate(bool v) { _yield = v; }));
            body.Children.Add(Toggle("最大化窗口时自动让位（触底弹出）", _maxYield, delegate(bool v) { _maxYield = v; }));
            body.Children.Add(Toggle("把任务栏挪到屏幕顶部（需重载）", _taskbarTop, delegate(bool v) { _taskbarTop = v; }));

            var sepLabel = new TextBlock
            {
                Text = "Dock 上的应用",
                Foreground = DimBrush,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 12.5,
                Margin = new Thickness(0, 12, 0, 8)
            };
            body.Children.Add(sepLabel);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Height = 212,
                Background = new SolidColorBrush(Color.FromArgb(14, 255, 255, 255)),
                Padding = new Thickness(6)
            };
            _listHost = new StackPanel();
            scroll.Content = _listHost;
            body.Children.Add(scroll);

            var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            tools.Children.Add(SmallButton("添加应用…", delegate { AddApps(); }));
            tools.Children.Add(SmallButton("上移", delegate { Move(-1); }));
            tools.Children.Add(SmallButton("下移", delegate { Move(1); }));
            tools.Children.Add(SmallButton("分隔线", delegate
            {
                _items.Add(new DockItem { Name = "-", Path = "-", IsSeparator = true });
                RefreshList();
            }));
            tools.Children.Add(SmallButton("删除", delegate { Remove(); }));
            body.Children.Add(tools);

            // 底部按钮
            var footer = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(22, 12, 22, 18)
            };
            var cancel = SmallButton("取消", delegate { Close(); });
            var save = SmallButton("保存并应用", delegate { SaveAndClose(); });
            save.Background = new SolidColorBrush(Color.FromArgb(255, 58, 108, 235));
            footer.Children.Add(cancel);
            footer.Children.Add(save);
            Grid.SetRow(footer, 2);
            grid.Children.Add(footer);

            RefreshList();
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };

            // 位置兜底：窗口比工作区高时先压矮，再保证整窗落在工作区里，
            // 免得出现「只剩左上角一条黑边挂在屏幕边上」的那种碎片。
            Loaded += (s, e) =>
            {
                var wa = SystemParameters.WorkArea;
                if (ActualHeight > wa.Height - 16) Height = wa.Height - 16;
                if (Left < wa.Left) Left = wa.Left;
                if (Top < wa.Top) Top = wa.Top;
                if (Left + ActualWidth > wa.Right) Left = Math.Max(wa.Left, wa.Right - ActualWidth);
                if (Top + ActualHeight > wa.Bottom) Top = Math.Max(wa.Top, wa.Bottom - ActualHeight);
            };
        }

        private TextBlock Label(string t)
        {
            return new TextBlock
            {
                Text = t,
                Foreground = TextBrush,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 13.5,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private UIElement Toggle(string text, bool value, Action<bool> onChange)
        {
            var cb = new CheckBox
            {
                Content = text,
                IsChecked = value,
                Foreground = TextBrush,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 13.5,
                Margin = new Thickness(0, 0, 0, 9)
            };
            cb.Click += (s, e) => onChange(cb.IsChecked == true);
            return cb;
        }

        private Button SmallButton(string text, Action act)
        {
            var b = new Button
            {
                Content = text,
                Padding = new Thickness(12, 6, 12, 7),
                Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromArgb(255, 44, 48, 58)),
                Foreground = TextBrush,
                BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 12.5,
                Cursor = Cursors.Hand
            };
            b.Click += (s, e) => act();
            return b;
        }

        private void RefreshList()
        {
            _listHost.Children.Clear();
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                var row = new Border
                {
                    Padding = new Thickness(8, 5, 8, 5),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Tag = i
                };
                var h = new StackPanel { Orientation = Orientation.Horizontal };
                h.Children.Add(new TextBlock
                {
                    Text = (i + 1).ToString().PadLeft(2, ' ') + "  " + (it.IsSeparator ? "—— 分隔线 ——" : it.Name),
                    Foreground = it.IsSeparator ? DimBrush : TextBrush,
                    FontFamily = new FontFamily("Microsoft YaHei UI"),
                    FontSize = 13,
                    VerticalAlignment = VerticalAlignment.Center
                });
                row.Child = h;
                row.MouseEnter += (s, e) => ((Border)s).Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255));
                row.MouseLeave += (s, e) => ((Border)s).Background = Brushes.Transparent;
                row.MouseLeftButtonUp += (s, e) =>
                {
                    _selected = (int)((Border)s).Tag;
                    RefreshList();
                };
                if (_selected == i) row.Background = new SolidColorBrush(Color.FromArgb(48, 90, 130, 240));
                _listHost.Children.Add(row);
            }
        }

        private int _selected = -1;

        private void Move(int d)
        {
            if (_selected < 0) return;
            int t = _selected + d;
            if (t < 0 || t >= _items.Count) return;
            var tmp = _items[_selected];
            _items[_selected] = _items[t];
            _items[t] = tmp;
            _selected = t;
            RefreshList();
        }

        private void Remove()
        {
            if (_selected < 0) return;
            _items.RemoveAt(_selected);
            if (_selected >= _items.Count) _selected = _items.Count - 1;
            RefreshList();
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
                _items.Add(new DockItem
                {
                    Name = Path.GetFileNameWithoutExtension(f),
                    Path = f,
                    Target = f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? DockConfig.ResolveTarget(f) : f
                });
            }
            RefreshList();
        }

        private void SaveAndClose()
        {
            _cfg.IconSize = _iconSize;
            _cfg.AutoHide = _autoHide;
            _cfg.HideTaskbar = _hideTaskbar;
            _cfg.FullscreenYield = _yield;
            _cfg.MaxYield = _maxYield;
            _cfg.TaskbarTop = _taskbarTop;
            _cfg.MenuBar = _menuBar;
            _cfg.MenuBarAutoHide = _menuBarAutoHide;
            _cfg.Glass = _glass;
            _cfg.Items = _items;
            _cfg.Save();
            Saved = true;
            Close();
        }
    }
}
