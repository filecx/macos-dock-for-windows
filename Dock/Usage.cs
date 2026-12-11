using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DoubaoDock
{
    // 使用计数：只用来给搜索结果排序（用得多/最近用的排前面），全部应用顺序保持稳定
    internal static class Usage
    {
        private static Dictionary<string, int> _map = null;
        private static Dictionary<string, long> _last = null;

        private static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "usage.ini"); }
        }

        private static void Ensure()
        {
            if (_map != null) return;
            _map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            _last = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    var p = line.Split('|');
                    if (p.Length < 3) continue;
                    int c;
                    long t;
                    if (!int.TryParse(p[0], out c)) continue;
                    if (!long.TryParse(p[1], out t)) t = 0;
                    _map[p[2]] = c;
                    _last[p[2]] = t;
                }
            }
            catch { }
        }

        internal static int Count(string path)
        {
            Ensure();
            int c;
            return _map.TryGetValue(path ?? "", out c) ? c : 0;
        }

        internal static long LastUsed(string path)
        {
            Ensure();
            long t;
            return _last.TryGetValue(path ?? "", out t) ? t : 0;
        }

        internal static void Bump(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            Ensure();
            int c;
            _map.TryGetValue(path, out c);
            _map[path] = c + 1;
            _last[path] = DateTime.Now.Ticks;
            try
            {
                var sb = new StringBuilder();
                foreach (var kv in _map)
                {
                    long t;
                    _last.TryGetValue(kv.Key, out t);
                    sb.AppendLine(kv.Value + "|" + t + "|" + kv.Key);
                }
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }
    }
}
