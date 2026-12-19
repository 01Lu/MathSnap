using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MathSnap
{
    // All methods run on the thread owning hwnd. No keyboard hooks or system settings.
    internal sealed class Hotkeys : IDisposable
    {
        private const uint Alt = 1, Ctrl = 2, Shift = 4, NoRepeat = 0x4000;
        private const int FirstId = 0x4800, LastId = 0xBFFF;
        private static readonly string[] Fields = { "Capture", "Preview", "Clipboard", "Last" };

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hwnd, int id);

        private readonly IntPtr window;
        private readonly string file;
        private string[] keys = Defaults;
        private int[] ids = new int[Fields.Length];
        private int nextId = FirstId;
        private string readWarning = "";
        private bool disposed, suspended;
        private bool useFallback;
        private readonly string[] alternates = new string[Fields.Length];
        internal string AlternateInfo { get { return string.Join("，", Array.FindAll(alternates, s => s != null)); } }

        internal static string[] Defaults
        {
            get { return new[] { "Alt + Q", "Alt + W", "Alt + E", "Alt + R" }; }
        }
        internal string[] Keys { get { return (string[])keys.Clone(); } }
        internal bool[] Active { get { return Array.ConvertAll(ids, id => id != 0); } }
        internal string Warning { get; private set; }

        internal Hotkeys(IntPtr hwnd, string settingsPath)
        {
            if (hwnd == IntPtr.Zero) throw new ArgumentException("窗口尚未创建。", "hwnd");
            window = hwnd;
            file = Path.GetFullPath(settingsPath);
            try
            {
                if (File.Exists(file)) keys = Load();
                else useFallback = true;
            }
            catch (Exception ex)
            {
                readWarning = "无法读取快捷键配置，已采用默认值。" + ex.Message;
            }
            Warning = readWarning;
        }

        private static string Parse(string input, out uint modifiers, out uint vk)
        {
            modifiers = 0;
            vk = 0;
            string symbol = null;
            foreach (string part in (input ?? "").Split('+'))
            {
                string word = part.Trim().ToUpperInvariant();
                uint flag = word == "ALT" ? Alt : word == "CTRL" || word == "CONTROL" ? Ctrl
                          : word == "SHIFT" ? Shift : 0;
                if (flag != 0)
                {
                    if ((modifiers & flag) != 0) throw new FormatException("修饰键不能重复。");
                    modifiers |= flag;
                }
                else
                {
                    if (symbol != null || word.Length == 0) throw new FormatException("每个组合只能包含一个主键。");
                    symbol = word;
                }
            }
            if (symbol == null) throw new FormatException("请选择字母、数字或 F1 至 F11。");
            int f;
            if (symbol.Length == 1 && ((symbol[0] >= 'A' && symbol[0] <= 'Z') ||
                                       (symbol[0] >= '0' && symbol[0] <= '9')))
            {
                if ((modifiers & (Ctrl | Alt)) == 0)
                    throw new FormatException("字母或数字需要搭配 Ctrl 或 Alt 使用。");
                vk = symbol[0];
            }
            else if (symbol.StartsWith("F", StringComparison.Ordinal) &&
                     int.TryParse(symbol.Substring(1), out f) && f >= 1 && f <= 11)
            {
                symbol = "F" + f;
                vk = (uint)(0x70 + f - 1);
            }
            else throw new FormatException("主键仅支持 A 至 Z、0 至 9 和 F1 至 F11。");
            return ((modifiers & Ctrl) != 0 ? "Ctrl + " : "") +
                   ((modifiers & Alt) != 0 ? "Alt + " : "") +
                   ((modifiers & Shift) != 0 ? "Shift + " : "") + symbol;
        }

        private static string[] Normalize(string[] input)
        {
            if (input == null || input.Length != Fields.Length) throw new FormatException("需要设置四个快捷键。");
            var result = new string[input.Length];
            for (int i = 0; i < result.Length; i++)
            {
                uint modifiers, vk;
                result[i] = Parse(input[i], out modifiers, out vk);
                if (Array.IndexOf(result, result[i]) != i)
                    throw new FormatException(result[i] + " 已分配给其他操作。");
            }
            return result;
        }

        private string[] Load()
        {
            var values = new string[Fields.Length];
            foreach (string line in File.ReadLines(file, Encoding.UTF8))
            {
                string s = line.Trim();
                if (s.Length == 0 || s.StartsWith(";") || s.StartsWith("#") ||
                    s.Equals("[Hotkeys]", StringComparison.OrdinalIgnoreCase)) continue;
                int split = s.IndexOf('=');
                if (split < 1) throw new FormatException("快捷键文件格式不正确。");
                string name = s.Substring(0, split).Trim();
                int i = Array.FindIndex(Fields, x => x.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (i < 0 || values[i] != null) throw new FormatException("配置项无效或重复。");
                values[i] = s.Substring(split + 1);
            }
            return Normalize(values);
        }

        private void Save(string[] values)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var content = new StringBuilder("[Hotkeys]\r\n");
            for (int i = 0; i < Fields.Length; i++)
                content.Append(Fields[i]).Append('=').AppendLine(values[i]);
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, content.ToString(), new UTF8Encoding(false));
                if (File.Exists(file)) File.Replace(temp, file, null);
                else File.Move(temp, file);
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private int Register(string key, out string failure)
        {
            uint modifiers, vk;
            Parse(key, out modifiers, out vk);
            // Rotate IDs so a queued WM_HOTKEY from a previous binding is ignored.
            int id;
            do
            {
                id = nextId;
                nextId = nextId == LastId ? FirstId : nextId + 1;
            } while (Array.IndexOf(ids, id) >= 0);
            if (!RegisterHotKey(window, id, modifiers | NoRepeat, vk))
            {
                int code = Marshal.GetLastWin32Error();
                failure = key + (code == 1409 ? " 已被占用" : " 注册失败（系统错误 " + code + "）");
                return 0;
            }
            failure = "";
            return id;
        }

        internal void Start()
        {
            if (disposed || suspended) return;
            var warnings = new List<string>();
            if (readWarning.Length != 0) warnings.Add(readWarning);
            for (int i = 0; i < keys.Length; i++)
            {
                if (ids[i] != 0) continue;
                string failure;
                ids[i] = Register(keys[i], out failure);
                if (ids[i] == 0 && useFallback && alternates[i] == null)
                {
                    var original=keys[i];
                    foreach (var prefix in new[] {"Ctrl + Alt + ","Alt + Shift + ","Ctrl + Alt + Shift + "})
                    {
                        string alternative = prefix + original.Substring(original.Length-1);
                        string ignored;
                        int id = Register(alternative, out ignored);
                        if (id == 0) continue;
                        ids[i] = id;
                        alternates[i] = original + " → " + alternative;
                        keys[i] = alternative;
                        break;
                    }
                }
                if (ids[i] == 0) warnings.Add(failure);
            }
            Warning = string.Join("；", warnings);
        }

        internal int Match(IntPtr wParam)
        {
            long value = wParam.ToInt64();
            if (disposed || suspended || value < FirstId || value > LastId) return -1;
            return Array.IndexOf(ids, (int)value);
        }

        // Retain existing registrations, including permutations. Reserve every new
        // combination before committing the INI and releasing obsolete registrations.
        internal bool Apply(string[] proposed, out string error)
        {
            error = "";
            if (disposed) { error = "快捷键服务已关闭。"; return false; }
            if (suspended) Resume();
            var pending = new int[Fields.Length];
            try
            {
                string[] values = Normalize(proposed);
                for (int i = 0; i < values.Length; i++)
                {
                    int old = Array.IndexOf(keys, values[i]);
                    if (old >= 0 && ids[old] != 0) pending[i] = ids[old];
                    else
                    {
                        string failure;
                        pending[i] = Register(values[i], out failure);
                        if (pending[i] == 0) throw new InvalidOperationException(failure + "，请更换组合键。");
                    }
                }
                Save(values);
                foreach (int id in ids)
                    if (id != 0 && Array.IndexOf(pending, id) < 0) UnregisterHotKey(window, id);
                keys = values;
                useFallback = false;
                Array.Clear(alternates,0,alternates.Length);
                ids = pending;
                readWarning = Warning = "";
                return true;
            }
            catch (Exception ex)
            {
                foreach (int id in pending)
                    if (id != 0 && Array.IndexOf(ids, id) < 0) UnregisterHotKey(window, id);
                error = "未更改快捷键。" + ex.Message;
                return false;
            }
        }

        internal void Suspend()
        {
            if (disposed || suspended) return;
            suspended = true;
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] != 0) UnregisterHotKey(window, ids[i]);
                ids[i] = 0;
            }
        }

        internal void Resume()
        {
            if (disposed || !suspended) return;
            suspended = false;
            Start();
        }

        public void Dispose()
        {
            Suspend();
            disposed = true;
        }
    }
}
