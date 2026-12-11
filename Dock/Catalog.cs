using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace DoubaoDock
{
    // 应用清单：开始菜单 / 桌面 / 任务栏固定项 + shell:AppsFolder（UWP 与没建快捷方式的 Win32 都在这）
    // 统一归类，启动台按分类分组显示
    internal static class AppCatalog
    {
        internal static readonly string[] CatOrder = { "办公", "开发", "设计", "影音", "网络", "工具", "系统", "游戏", "其他" };

        private static List<DockItem> _cache = null;
        private static long _cacheAt = 0;

        private static readonly string[] Skip =
        {
            "uninstall", "卸载", "安装程序", "setup", "installer", "help", "帮助", "readme", "说明",
            "release notes", "faq", "文档", "docs", "website", "官网", "licen", "更新程序", "手册",
            "support center", "distiller", "module docs", "manuals", "license", "changelog", "发送至", "send to", "what's new"
        };

        internal static List<DockItem> Scan()
        {
            long now = DateTime.Now.Ticks;
            if (_cache != null && (now - _cacheAt) / TimeSpan.TicksPerSecond < 90)
                return new List<DockItem>(_cache);

            var list = new List<DockItem>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var r in Roots())
                if (!string.IsNullOrEmpty(r) && Directory.Exists(r)) CollectDir(r, list, seen, 0);

            CollectAppsFolder(list, seen);
            DedupAliases(list);
            DedupSameApp(list);
            CleanNames(list);

            var cmp = StringComparer.Create(new System.Globalization.CultureInfo("zh-CN"), true);
            list.Sort(delegate (DockItem a, DockItem b)
            {
                int ca = Array.IndexOf(CatOrder, a.Category), cb = Array.IndexOf(CatOrder, b.Category);
                if (ca < 0) ca = CatOrder.Length;
                if (cb < 0) cb = CatOrder.Length;
                if (ca != cb) return ca.CompareTo(cb);
                return cmp.Compare(a.Name, b.Name);
            });

            _cache = list;
            _cacheAt = now;
            return new List<DockItem>(_cache);
        }

        internal static List<DockItem> All() { return Scan(); }

        private static IEnumerable<string> Roots()
        {
            var roots = new List<string>();
            try { roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.Programs)); } catch { }
            try { roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)); } catch { }
            try { roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)); } catch { }
            roots.Add(@"C:\Users\Public\Desktop");
            try
            {
                roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"));
            }
            catch { }
            return roots;
        }

        private static void CollectDir(string dir, List<DockItem> list, HashSet<string> seen, int depth)
        {
            if (depth > 4) return;
            try
            {
                foreach (var pat in new[] { "*.lnk", "*.url" })
                {
                    foreach (var f in Directory.GetFiles(dir, pat))
                    {
                        var name = Path.GetFileNameWithoutExtension(f);
                        if (Skipped(name)) continue;
                        if (!seen.Add(Norm(name))) continue;
                        list.Add(new DockItem { Name = name, Path = f, Target = "", Category = Classify(name, f) });
                    }
                }
                foreach (var d in Directory.GetDirectories(dir)) CollectDir(d, list, seen, depth + 1);
            }
            catch { }
        }

        // shell:AppsFolder 里既有 UWP，也有装了但没进开始菜单的 Win32 应用
        private static void CollectAppsFolder(List<DockItem> list, HashSet<string> seen)
        {
            object shell = null, ns = null, items = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                if (shell == null) return;
                ns = shell.GetType().InvokeMember("NameSpace", BindingFlags.InvokeMethod, null, shell,
                    new object[] { "shell:AppsFolder" });
                if (ns == null) return;
                items = ns.GetType().InvokeMember("Items", BindingFlags.InvokeMethod, null, ns, null);
                if (items == null) return;
                int n = (int)items.GetType().InvokeMember("Count", BindingFlags.GetProperty, null, items, null);

                for (int i = 0; i < n; i++)
                {
                    object it = null;
                    try { it = items.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, items, new object[] { i }); }
                    catch
                    {
                        try { it = items.GetType().InvokeMember("Item", BindingFlags.GetProperty, null, items, new object[] { i }); }
                        catch { continue; }
                    }
                    if (it == null) continue;

                    string name = "", pid = "";
                    try { name = (string)it.GetType().InvokeMember("Name", BindingFlags.GetProperty, null, it, null); } catch { }
                    try { pid = (string)it.GetType().InvokeMember("Path", BindingFlags.GetProperty, null, it, null); } catch { }
                    if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(pid)) continue;
                    if (Skipped(name)) continue;
                    if (pid.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;   // 文档链接
                    if (pid.StartsWith("::", StringComparison.Ordinal)) continue;               // 此电脑 / 控制面板这类壳命名空间
                    if (pid.Length == 3 && pid[1] == ':') continue;                             // C:\ D:\ 驱动器
                    if (Directory.Exists(pid)) continue;                                       // 桌面文件夹

                    bool isUwp = pid.IndexOf('\\') < 0 && !pid.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
                    if (!isUwp && !File.Exists(pid)) continue;
                    if (!seen.Add(Norm(name))) continue;

                    list.Add(new DockItem
                    {
                        Name = name,
                        Path = isUwp ? "uwp:" + pid : pid,
                        Target = isUwp ? "" : pid,
                        Category = Classify(name, pid)
                    });
                }
            }
            catch { }
            finally
            {
                foreach (var o in new[] { items, ns, shell })
                    if (o != null) { try { System.Runtime.InteropServices.Marshal.ReleaseComObject(o); } catch { } }
            }
        }

        private static string Norm(string s) { return (s ?? "").Trim().ToLowerInvariant(); }

        // 同一个系统工具在 AppsFolder 里常有中英文两条（事件查看器 / Event Viewer），
        // 有中文那条就把英文那条去掉，避免一份应用出现两次
        private static readonly string[][] Aliases =
        {
            new[] { "事件查看器", "event viewer" },
            new[] { "控制面板", "control panel" },
            new[] { "任务管理器", "task manager" },
            new[] { "计算机管理", "computer management" },
            new[] { "磁盘清理", "disk cleanup" },
            new[] { "文件资源管理器", "file explorer" },
            new[] { "性能监视器", "performance monitor" },
            new[] { "资源监视器", "resource monitor" },
            new[] { "任务计划程序", "task scheduler" },
            new[] { "远程桌面连接", "remote desktop connection" },
            new[] { "系统配置", "system configuration" },
            new[] { "系统信息", "system information" },
            new[] { "打印管理", "print management" },
            new[] { "注册表编辑器", "registry editor" },
            new[] { "服务", "services" },
            new[] { "语音识别", "speech recognition" },
            new[] { "管理工具", "administrative tools" },
            new[] { "windows 工具", "windows tools" },
            new[] { "hyper-v 管理器", "hyper-v manager" },
            new[] { "恢复驱动器", "recoverydrive" },
            new[] { "内存诊断工具", "memory diagnostics tool" },
            new[] { "设置", "settings" },
            new[] { "屏幕键盘", "on-screen keyboard" },
            new[] { "放大镜", "magnify" },
            new[] { "讲述人", "narrator" }
        };

        // 去掉系统塞在应用名后面的技术标记：(WAS) / (Beta) / (Desktop) 之类
        private static void CleanNames(List<DockItem> list)
        {
            string[] junk = { " (WAS)", "(WAS)", " (Beta)", "(Beta)", " (Desktop)", "(Desktop)", " (Preview)", "(Preview)" };
            foreach (var it in list)
            {
                if (string.IsNullOrEmpty(it.Name)) continue;
                string n = it.Name;
                foreach (var j in junk) n = n.Replace(j, "");
                n = n.Trim();
                if (n.Length > 0) it.Name = n;
            }
        }

        // 同一个应用常有两条（菜单里的 .lnk 与 UWP 的 AUMID，或带“汉化 by xxx”后缀）——按名字主干去重
        private static void DedupSameApp(List<DockItem> list)
        {
            var keep = new Dictionary<string, DockItem>();
            var outList = new List<DockItem>();
            foreach (var it in list)
            {
                string k = NameKey(it.Name);
                DockItem old;
                if (keep.TryGetValue(k, out old))
                {
                    // 优先保留不带括号后缀的那个
                    if (HasParty(old.Name) && !HasParty(it.Name))
                    {
                        outList.Remove(old);
                        keep[k] = it;
                        outList.Add(it);
                    }
                    continue;
                }
                keep[k] = it;
                outList.Add(it);
            }
            list.Clear();
            list.AddRange(outList);
        }

        private static bool HasParty(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf('(') >= 0 || name.IndexOf('（') >= 0 || name.IndexOf('【') >= 0 || name.IndexOf('[') >= 0;
        }

        private static string NameKey(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var sb = new System.Text.StringBuilder();
            int depth = 0;
            foreach (char c in name)
            {
                if (c == '(' || c == '（' || c == '[' || c == '【') { depth++; continue; }
                if (c == ')' || c == '）' || c == ']' || c == '】') { if (depth > 0) depth--; continue; }
                if (depth > 0) continue;
                if (char.IsWhiteSpace(c)) continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            string s = sb.ToString();
            foreach (var junk in new[] { "汉化", "官方版", "正式版", "beta", "x64", "64位", "32位" }) s = s.Replace(junk, "");
            return s;
        }

        private static void DedupAliases(List<DockItem> list)
        {
            foreach (var pair in Aliases)
            {
                bool hasCn = false;
                foreach (var it in list) if (Norm(it.Name) == Norm(pair[0])) { hasCn = true; break; }
                if (!hasCn) continue;
                string en = Norm(pair[1]);
                list.RemoveAll(delegate (DockItem x) { return Norm(x.Name) == en; });
            }
        }
        private static bool Skipped(string name)
        {
            string low = Norm(name);
            if (low == "此电脑" || low == "回收站" || low == "运行" || low == "run" || low == "入门") return true;
            if (IsDrive(name)) return true;                 // “Windows (C)”这种盘符快捷方式
            foreach (var s in Skip) if (low.Contains(s)) return true;
            return false;
        }

        // 名字形如 “xxx (C)” 的盘符项
        private static bool IsDrive(string name)
        {
            if (string.IsNullOrEmpty(name) || !name.EndsWith(")")) return false;
            int p = name.LastIndexOf(" (");
            if (p < 0 || name.Length - p != 4) return false;
            char d = name[p + 2];
            return name[p + 3] == ')' && char.IsLetter(d);
        }

        // 分类规则：从上往下第一个命中即生效，顺序就是优先级
        private static readonly string[][] Rules =
        {
            new[] { "办公", "word", "excel", "powerpoint", "onenote", "outlook", "office", "wps", "typora",
                    "notion", "obsidian", "xmind", "visio", "mindmaster", "acrobat", "pdf", "foxit", "福昕",
                    "石墨", "语雀", "teams", "飞书", "feishu", "钉钉", "dingtalk", "wps office",
                    "to do", "whiteboard", "power automate", "sticky notes", "便笺", "bandizip", "7-zip",
                    "winrar", "压缩", "workbuddy" },
            new[] { "设计", "photoshop", "illustrator", "indesign", "lightroom", "premiere", "after effects",
                    "axure", "blender", "figma", "sketch", "coreldraw", "canva", "adobe xd", "adobe", "即梦",
                    "cinema 4d", "c4d", "zbrush", "krita", "gimp", "inkscape", "剪映", "capcut", "美图",
                    "paint 3d", "3d 查看器", "3d viewer", "ooosplat", "splat", "高斯" },
            new[] { "影音", "qq音乐", "网易云", "spotify", "music", "potplayer", "vlc", "mpc", "obs",
                    "audition", "audacity", "格式工厂", "酷狗", "爱奇艺", "bilibili", "哔哩", "libretv",
                    "听歌识曲", "foobar", "kmplayer", "录屏", "播放器", "影音", "音频", "视频",
                    "movies", "电影和电视", "groove", "media player", "媒体播放器", "录音机", "voice recorder",
                    "照片", "photos", "相机", "camera", "图片", "图库", "clipchamp" },
            new[] { "开发", "visual studio", "vscode", "vs code", "code", "git", "github", "python", "idle",
                    "pycharm", "intellij", "idea", "webstorm", "android studio", "docker", "node", "npm",
                    "terminal", "powershell", "命令提示符", "command prompt", "xshell", "putty", "navicat",
                    "mysql", "postgres", "redis", "mongo", "postman", "jupyter", "anaconda", "conda",
                    "unity", "unreal", "vmware", "virtualbox", "winscp", "filezilla", "fiddler",
                    "charles", "devc", "clion", "goland", "rider", "sublime", "notepad++", "emacs", "vim",
                    "dbeaver", "sqlite", "mysqlworkbench", "steamcmd", "wsl", "ubuntu", "开发", "调试",
                    "nvm", "node", "supercollider", "orca", "deepseek", "harness", "jdk", "maven", "gradle" },
            new[] { "网络", "chrome", "edge", "firefox", "brave", "opera", "浏览器", "微信", "wechat", "qq",
                    "telegram", "discord", "zoom", "腾讯会议", "tencent meeting", "whatsapp", "line",
                    "向日葵", "todesk", "anydesk", "teamviewer", "迅雷", "thunder", "bitcomet", "qbittorrent",
                    "clash", "v2ray", "shadowrocket", "onedrive", "dropbox", "百度网盘", "阿里云盘",
                    "steamcommunity", "邮件", "mail", "outlook express", "wireguard", "vpn",
                    "豆包", "doubao", "chatgpt", "copilot", "新闻", "news" },
            new[] { "游戏", "steam", "epic", "wegame", "ubisoft", "battle.net", "origin", "xbox",
                    "solitaire", "纸牌", "扫雷", "桌宠", "wallpaper engine", "壁纸", "原神", "minecraft" },
            new[] { "工具", "计算器", "calculator", "画图", "paint", "记事本", "notepad", "截图", "snip",
                    "便笺", "sticky notes", "时钟", "闹钟", "字符映射", "character map", "xps", "fax", "传真",
                    "步骤记录", "steps recorder", "压缩", "bandizip", "winrar", "7-zip", "translucenttb",
                    "录音", "翻译", "词典", "剪贴板", "clipboard", "取色", "powertoys", "everything",
                    "snore", "calculator", "wordpad", "写字板", "文件管理器", "资源管理器", "explorer", "rx" },
            new[] { "系统", "设置", "settings", "store", "商店", "xbox game bar", "资源管理器", "explorer",
                    "文件管理器", "控制面板", "control panel",
                    "任务管理器", "task manager", "事件查看器", "event viewer", "注册表", "regedit",
                    "服务", "service", "磁盘", "disk", "设备管理器", "device manager", "字体", "font",
                    "管理工具", "administrative", "windows 工具", "windows tools", "系统信息", "碎片",
                    "还原", "性能监视器", "资源监视器", "任务计划", "组策略", "安全策略", "hyper-v",
                    "辅助功能", "accessibility", "疑难解答", "反馈", "windows 安全", "defender",
                    "远程桌面", "remote desktop", "系统配置", "计算机管理", "cortana",
                    "语音识别", "混合现实", "手机连接", "备份", "提示", "tips",
                    "hp", "omen", "intel", "管家", "电脑管家", "quickdrop", "闪传" }
        };

        // 统一的启动入口：UWP 走 explorer shell:AppsFolder，其余交给 ShellExecute
        internal static void Launch(DockItem it, string workingHint)
        {
            try
            {
                string p = it.Path ?? "";
                if (p.StartsWith("uwp:", StringComparison.OrdinalIgnoreCase))
                {
                    var psi = new System.Diagnostics.ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + p.Substring(4));
                    psi.UseShellExecute = true;
                    System.Diagnostics.Process.Start(psi);
                    return;
                }
                var pi = new System.Diagnostics.ProcessStartInfo(p);
                pi.UseShellExecute = true;
                if (!string.IsNullOrEmpty(workingHint)) pi.WorkingDirectory = workingHint;
                System.Diagnostics.Process.Start(pi);
            }
            catch { }
        }

        // 这些关键词太短、容易误命中（charlesmilette 里的 charles、online 里的 line），要求整词命中
        private static readonly string[] WordOnly =
        {
            "charles", "code", "idea", "git", "vim", "node", "npm", "obs", "hp", "tips",
            "disk", "font", "service", "line", "steam", "music", "photos", "word", "run"
        };

        private static bool WordHit(string text, string kw)
        {
            int i = 0;
            while ((i = text.IndexOf(kw, i, StringComparison.Ordinal)) >= 0)
            {
                bool leftOk = i == 0 || !char.IsLetterOrDigit(text[i - 1]);
                int e = i + kw.Length;
                bool rightOk = e >= text.Length || !char.IsLetterOrDigit(text[e]);
                if (leftOk && rightOk) return true;
                i = e;
            }
            return false;
        }

        internal static string Classify(string name, string path)
        {
            string t = Norm(name) + " " + Norm(path);
            foreach (var rule in Rules)
            {
                for (int i = 1; i < rule.Length; i++)
                {
                    string k = rule[i];
                    if (string.IsNullOrEmpty(k)) continue;
                    bool hit = Array.IndexOf(WordOnly, k) >= 0 ? WordHit(t, k) : t.Contains(k);
                    if (hit) return rule[0];
                }
            }
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "unknown.txt"),
                    DateTime.Now.ToString("MM-dd HH:mm") + "\t" + name + "\t" + path + "\r\n", Encoding.UTF8);
            }
            catch { }
            return "其他";
        }
    }
}
