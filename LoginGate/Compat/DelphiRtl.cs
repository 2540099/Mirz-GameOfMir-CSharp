using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace LoginGate.Compat
{
    /// <summary>
    /// Delphi AnsiString 的字节语义适配。
    ///
    /// 【事实】M2Server 是 Delphi 7 AnsiString 程序（代码页为 GBK）：
    /// Length 返回字节数，Copy/Pos 按字节，DB 与网络收发的都是原始 ANSI 字节。
    /// 移植版把所有字符串按 Latin-1（1 字节 ↔ 1 字符）映射，保证逐字节等价。
    /// </summary>
    public static class Ansi
    {
        public static readonly Encoding Latin1 = Encoding.Latin1;

        /// <summary>
        /// UI 显示用 ANSI 编解码器。仅用于窗口标题/日志框显示，网络与文件字节层仍按 Latin-1 保持字节一致。
        /// 当前运行时（C:\mirserver\Mir200）数据文件为 GBK(936)；若切回台服原版 Big5(950) 数据，改这里的数字即可。
        /// 懒加载：取不到时回退 Latin-1，不能让它炸静态构造。
        /// </summary>
        private static Encoding _uiAnsi;
        public static Encoding UiAnsi
        {
            get
            {
                if (_uiAnsi == null)
                {
                    Encoding e;
                    try
                    {
                        // .NET Core/5+ 默认不带 GBK/Big5 代码页，必须先注册 CodePages 提供程序
                        Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
                        e = Encoding.GetEncoding(936);
                    }
                    catch { e = Encoding.Latin1; }
                    _uiAnsi = e;
                }
                return _uiAnsi;
            }
        }

        public static byte[] GetBytes(string s) => Latin1.GetBytes(s ?? "");

        public static string GetString(byte[] b, int offset, int count) => Latin1.GetString(b, offset, count);

        public static string GetString(byte[] b) => Latin1.GetString(b ?? Array.Empty<byte>());

        /// <summary>把 Latin-1 存串还原为原始字节后按 UI ANSI 解码为 Unicode（WinForms UI 显示用）。ASCII 段不受影响。</summary>
        public static string BytesToUi(string s)
        {
            if (string.IsNullOrEmpty(s)) return s ?? "";
            return UiAnsi.GetString(Latin1.GetBytes(s));
        }

        /// <summary>
        /// 把 Latin1-mojibake 路径转成真 Unicode 路径再交给 .NET File/Directory API。
        /// Delphi AnsiString 路径直接被 Win32 按本地代码页转 UTF-16，所以不需要这一步；
        /// C# 的 File.Exists/Open 按 Unicode 比较，中文部分必须先转回 GBK→UTF-16。
        /// 纯 ASCII 路径原样返回；已经是真 Unicode（含 >255 字符）的路径也原样返回。
        /// </summary>
        public static string RealPath(string s)
        {
            if (string.IsNullOrEmpty(s)) return s ?? "";
            foreach (char c in s) { if (c > 255) return s; }
            return BytesToUi(s);
        }

        /// <summary>
        /// 反向：把一个正常 .NET Unicode 串（含真正的中文/双字节字符）按 UI ANSI 编码成字节，
        /// 再按 Latin-1 解码回字符串。这样存进 MainMsg 后，FlushMessages 用 Latin1 写盘得到的就是原始 GBK 字节。
        /// 纯 ASCII 或已经是 Latin1 字节语义的串（所有 char ≤ 255）原样返回。
        /// </summary>
        public static string UiToString(string s)
        {
            if (string.IsNullOrEmpty(s)) return s ?? "";
            bool need = false;
            foreach (char c in s) { if (c > 255) { need = true; break; } }
            if (!need) return s;
            return Latin1.GetString(UiAnsi.GetBytes(s));
        }

        /// <summary>等价于 @s[1] 起 Length(s)+1 字节（含结尾 #0）。</summary>
        public static byte[] GetBytesWithNul(string s)
        {
            if (s == null) return new byte[1];
            byte[] b = new byte[s.Length + 1];
            Latin1.GetBytes(s, 0, s.Length, b, 0);
            return b;
        }
    }

    /// <summary>Delphi RTL 字符串/数字函数。</summary>
    public static class DelphiString
    {
        /// <summary>Delphi Copy(Str, Index1, Count)（Index1 从 1 开始）。</summary>
        public static string Copy(string s, int index1, int count)
        {
            if (s == null) return "";
            if (count <= 0) return "";
            if (index1 < 1) index1 = 1;
            int start = index1 - 1;
            if (start >= s.Length) return "";
            if (count > s.Length - start) count = s.Length - start;
            return s.Substring(start, count);
        }

        /// <summary>Delphi Pos(SubStr, Str)（返回 1 基下标，找不到返回 0）。</summary>
        public static int Pos(string sub, string s)
        {
            if (string.IsNullOrEmpty(sub) || string.IsNullOrEmpty(s)) return 0;
            return s.IndexOf(sub, StringComparison.Ordinal) + 1;
        }

        /// <summary>Delphi Trim：去掉两端 &lt;= ' ' 的字符。</summary>
        public static string Trim(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int a = 0, b = s.Length - 1;
            while (a <= b && s[a] <= ' ') a++;
            while (b >= a && s[b] <= ' ') b--;
            return a > b ? "" : s.Substring(a, b - a + 1);
        }

        public static string TrimLeft(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int a = 0;
            while (a < s.Length && s[a] <= ' ') a++;
            return s.Substring(a);
        }

        public static string TrimRight(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int b = s.Length - 1;
            while (b >= 0 && s[b] <= ' ') b--;
            return b < 0 ? "" : s.Substring(0, b + 1);
        }

        /// <summary>Delphi CompareText：仅对 ASCII 字母做大小写无关比较。</summary>
        public static int CompareText(string a, string b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return -1;
            if (b == null) return 1;
            int n = a.Length < b.Length ? a.Length : b.Length;
            for (int i = 0; i < n; i++)
            {
                char ca = a[i], cb = b[i];
                if (ca == cb) continue;
                char ua = (ca >= 'a' && ca <= 'z') ? (char)(ca - 32) : ca;
                char ub = (cb >= 'a' && cb <= 'z') ? (char)(cb - 32) : cb;
                if (ua != ub) return ua < ub ? -1 : 1;
            }
            return a.Length == b.Length ? 0 : (a.Length < b.Length ? -1 : 1);
        }

        public static bool SameText(string a, string b) => CompareText(a, b) == 0;

        public static string UpperCase(string s) => (s ?? "").ToUpperInvariant();

        public static string LowerCase(string s) => (s ?? "").ToLowerInvariant();

        public static string IntToStr(int v) => v.ToString(CultureInfo.InvariantCulture);

        public static string Int64ToStr(long v) => v.ToString(CultureInfo.InvariantCulture);

        public static string IntToHex(long v, int digits) => v.ToString("X" + digits, CultureInfo.InvariantCulture);

        public static string FloatToStr(double v) => v.ToString("G", CultureInfo.InvariantCulture);

        public static int StrToIntDef(string s, int def)
        {
            if (string.IsNullOrEmpty(s)) return def;
            char c = s[0];
            if ((c >= '0' && c <= '9') || c == '+' || c == '-')
            {
                try { return int.Parse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture); }
                catch { }
            }
            return def;
        }

        public static int Str_ToInt(string s, int def) => StrToIntDef(s, def);

        /// <summary>Delphi SysUtils.StrToFloatDef：首字符非法则返回 def（不抛异常）。</summary>
        public static double StrToFloatDef(string s, double def)
        {
            if (string.IsNullOrEmpty(s)) return def;
            char c = s[0];
            if ((c >= '0' && c <= '9') || c == '+' || c == '-' || c == '.')
            {
                try { return double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture); }
                catch { }
            }
            return def;
        }

        /// <summary>Delphi Delete(var S, Index, Count)（Index 从 1 开始）。</summary>
        public static string Delete(string s, int index, int count)
        {
            if (s == null || count <= 0) return s ?? "";
            if (index < 1) index = 1;
            int start = index - 1;
            if (start >= s.Length) return s;
            if (start + count > s.Length) count = s.Length - start;
            return s.Remove(start, count);
        }

        /// <summary>
        /// Delphi Format 的最小实现：支持 %d %u %x %X %s %f %%，含宽度/精度。
        /// （Delphi 的格式串与 .NET 的 {0} 不同，直接逐个单元翻译时用它更省事。）
        /// </summary>
        public static string Format(string fmt, params object[] args)
        {
            if (fmt == null) return "";
            var sb = new StringBuilder(fmt.Length + 16);
            int ai = 0;
            for (int i = 0; i < fmt.Length; i++)
            {
                char c = fmt[i];
                if (c != '%') { sb.Append(c); continue; }

                int start = i;
                i++;
                if (i < fmt.Length && fmt[i] == '%') { sb.Append('%'); continue; }

                // 读取 标志/宽度/精度
                while (i < fmt.Length && (fmt[i] == '-' || fmt[i] == '+' || fmt[i] == ' ' ||
                                          fmt[i] == '#' || fmt[i] == '0' || char.IsDigit(fmt[i]) ||
                                          fmt[i] == '.'))
                    i++;
                if (i >= fmt.Length) { sb.Append(fmt.Substring(start)); break; }

                char conv = char.ToLowerInvariant(fmt[i]);
                string spec = fmt.Substring(start + 1, i - start - 1);   // 宽度/精度部分
                object v = (args != null && ai < args.Length) ? args[ai++] : null;

                switch (conv)
                {
                    case 'd':
                    case 'u':
                        sb.Append(ToInt(v).ToString(CultureInfo.InvariantCulture));
                        break;
                    case 'x':
                        sb.Append(ToLong(v).ToString(spec.Length > 0 ? "X" + StripFlags(spec) : "X", CultureInfo.InvariantCulture));
                        break;
                    case 'f':
                        {
                            int prec = 2;
                            int dot = spec.IndexOf('.');
                            if (dot >= 0 && int.TryParse(spec.Substring(dot + 1), out int p)) prec = p;
                            sb.Append(ToDouble(v).ToString("F" + prec, CultureInfo.InvariantCulture));
                            break;
                        }
                    case 's':
                        sb.Append(v == null ? "" : v.ToString());
                        break;
                    default:
                        sb.Append(fmt.Substring(start, i - start + 1));
                        break;
                }
            }
            return sb.ToString();
        }

        private static string StripFlags(string spec)
        {
            int n = 0;
            foreach (char c in spec) if (char.IsDigit(c)) n = n * 10 + (c - '0');
            return n > 0 ? n.ToString(CultureInfo.InvariantCulture) : "";
        }

        private static int ToInt(object v)
        {
            if (v == null) return 0;
            if (v is int i) return i;
            if (v is uint u) return unchecked((int)u);
            if (v is short s) return s;
            if (v is ushort us) return us;
            if (v is byte b) return b;
            if (v is long l) return unchecked((int)l);
            return Convert.ToInt32(v, CultureInfo.InvariantCulture);
        }

        private static long ToLong(object v)
        {
            if (v == null) return 0;
            if (v is long l) return l;
            if (v is int i) return i;
            if (v is uint u) return u;
            return Convert.ToInt64(v, CultureInfo.InvariantCulture);
        }

        private static double ToDouble(object v)
        {
            if (v == null) return 0;
            if (v is double d) return d;
            if (v is float f) return f;
            if (v is int i) return i;
            return Convert.ToDouble(v, CultureInfo.InvariantCulture);
        }
    }

    public enum TDuplicates { dupIgnore, dupAccept, dupError }

    /// <summary>
    /// Delphi TStringList 的等价物（按 ANSI 字节读写文件、行语义与 TStrings 一致，
    /// 并保留 Objects[] 对象关联与 Sorted/Duplicates 行为）。
    /// </summary>
    public class TStringList : IEnumerable<string>
    {
        private readonly List<string> _items = new List<string>();
        private readonly List<object> _objects = new List<object>();
        private bool _sorted;

        public TDuplicates Duplicates = TDuplicates.dupIgnore;
        public bool CaseSensitive = true;

        public TStringList() { }
        public TStringList(TStringList other) { Assign(other); }

        public int Count => _items.Count;

        public string this[int index]
        {
            get => _items[index];
            set => _items[index] = value ?? "";
        }

        /// <summary>TStrings.Objects[]（与字符串一一对应）。</summary>
        public IList<object> Objects => _objects;

        public bool Sorted
        {
            get => _sorted;
            set
            {
                if (value && !_sorted) SortExisting();
                _sorted = value;
            }
        }

        public string Strings(int index) => (index >= 0 && index < Count) ? _items[index] : "";

        public void SetStrings(int index, string value)
        {
            if (index >= 0 && index < Count) _items[index] = value ?? "";
        }

        public int Add(string s)
        {
            s = s ?? "";
            if (!_sorted)
            {
                _items.Add(s);
                _objects.Add(null);
                return _items.Count - 1;
            }

            int i = IndexOf(s);
            if (i >= 0)
            {
                if (Duplicates == TDuplicates.dupError)
                    throw new InvalidOperationException("TStringList: duplicate string");
                if (Duplicates == TDuplicates.dupIgnore) return i;
            }

            int pos = 0;
            while (pos < _items.Count && Compare(_items[pos], s) < 0) pos++;
            _items.Insert(pos, s);
            _objects.Insert(pos, null);
            return pos;
        }

        public int AddObject(string s, object o)
        {
            int i = Add(s);
            _objects[i] = o;
            return i;
        }

        public void Insert(int index, string s)
        {
            _items.Insert(index, s ?? "");
            _objects.Insert(index, null);
        }

        public void InsertObject(int index, string s, object o)
        {
            _items.Insert(index, s ?? "");
            _objects.Insert(index, o);
        }

        public void Delete(int index)
        {
            if (index >= 0 && index < Count)
            {
                _items.RemoveAt(index);
                _objects.RemoveAt(index);
            }
        }

        public void Clear()
        {
            _items.Clear();
            _objects.Clear();
        }

        public void Exchange(int i, int j)
        {
            string s = _items[i]; _items[i] = _items[j]; _items[j] = s;
            object o = _objects[i]; _objects[i] = _objects[j]; _objects[j] = o;
        }

        public int IndexOf(string s)
        {
            for (int i = 0; i < Count; i++)
            {
                if (string.Equals(_items[i], s, CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        public int IndexOfObject(object o)
        {
            for (int i = 0; i < Count; i++)
                if (ReferenceEquals(_objects[i], o)) return i;
            return -1;
        }

        public void AddRange(IEnumerable<string> other)
        {
            foreach (string s in other) Add(s);
        }

        public void AddStrings(TStringList other)
        {
            if (other != null) AddRange(other);
        }

        public void Assign(TStringList other)
        {
            Clear();
            if (other != null)
            {
                for (int i = 0; i < other.Count; i++)
                {
                    _items.Add(other[i]);
                    _objects.Add(other.Objects[i]);
                }
            }
        }

        public string Text
        {
            get
            {
                var sb = new StringBuilder();
                for (int i = 0; i < Count; i++) { sb.Append(_items[i]); sb.Append("\r\n"); }
                return sb.ToString();
            }
            set
            {
                Clear();
                AddRange(SplitLines(value ?? ""));
            }
        }

        public string Values(string name)
        {
            string prefix = (name ?? "") + "=";
            for (int i = 0; i < Count; i++)
                if (_items[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return _items[i].Substring(prefix.Length);
            return "";
        }

        public string Names(int index)
        {
            if (index < 0 || index >= Count) return "";
            int p = _items[index].IndexOf('=');
            return p < 0 ? _items[index] : _items[index].Substring(0, p);
        }

        public void LoadFromFile(string path)
        {
            byte[] all = File.ReadAllBytes(Compat.Ansi.RealPath(path));
            Clear();
            AddRange(SplitLines(Ansi.Latin1.GetString(all)));
        }

        public void SaveToFile(string path)
        {
            File.WriteAllBytes(Compat.Ansi.RealPath(path), Ansi.GetBytes(Text));
        }

        private int Compare(string a, string b)
            => string.Compare(a, b, CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

        private void SortExisting()
        {
            int n = Count;
            var pairs = new List<(string S, object O)>(n);
            for (int i = 0; i < n; i++) pairs.Add((_items[i], _objects[i]));
            pairs.Sort((x, y) => Compare(x.S, y.S));
            for (int i = 0; i < n; i++) { _items[i] = pairs[i].S; _objects[i] = pairs[i].O; }
        }

        private static IEnumerable<string> SplitLines(string text)
        {
            var lines = new List<string>();
            int p = 0;
            while (p < text.Length)
            {
                int e = p;
                while (e < text.Length && text[e] != '\r' && text[e] != '\n') e++;
                lines.Add(text.Substring(p, e - p));
                if (e < text.Length)
                {
                    if (text[e] == '\r' && e + 1 < text.Length && text[e + 1] == '\n') e++;
                    e++;
                }
                p = e;
            }
            return lines;
        }

        public IEnumerator<string> GetEnumerator() => _items.GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _items.GetEnumerator();
    }

    /// <summary>Delphi TList（元素为 object），保留 Add/Delete/IndexOf 语义。</summary>
    public class TList : List<object>
    {
        public new int Add(object o)
        {
            base.Add(o);
            return Count - 1;
        }

        public void Delete(int index)
        {
            if (index >= 0 && index < Count) RemoveAt(index);
        }

        /// <summary>Delphi TList.Exchange。</summary>
        public void Exchange(int i, int j)
        {
            if (i < 0 || j < 0 || i >= Count || j >= Count) return;
            (this[i], this[j]) = (this[j], this[i]);
        }
    }

    /// <summary>Delphi TCriticalSection。</summary>
    public sealed class TCriticalSection : IDisposable
    {
        private readonly object _lock = new object();

        public void Enter() => Monitor.Enter(_lock);

        public void Leave() => Monitor.Exit(_lock);

        public void Dispose() { }
    }

    /// <summary>Windows 与 Delphi 常用杂项。</summary>
    public static class DelphiSys
    {
        public static uint GetTickCount() => unchecked((uint)Environment.TickCount);

        public static void Sleep(int ms) => Thread.Sleep(ms);

        public static int Random(int range) => range <= 0 ? 0 : System.Random.Shared.Next(range);

        public static double Random() => System.Random.Shared.NextDouble();

        // Delphi 7 的 Round 走 x87 默认舍入模式（round half to even），不是四舍五入。
        public static int Round(double v) => (int)Math.Round(v, MidpointRounding.ToEven);

        public static int Trunc(double v) => (int)Math.Truncate(v);

        // ---- Delphi 日期时间（TDateTime = OLE 自动化日期）----
        /// <summary>Delphi 的 Date：当天 0 点。</summary>
        public static double Date => Math.Floor(DateTime.Now.ToOADate());

        /// <summary>Delphi 的 Time：当天时间部分（0..1）。</summary>
        public static double Time => DateTime.Now.ToOADate() - Math.Floor(DateTime.Now.ToOADate());

        /// <summary>Delphi 的 Now：当前日期时间。</summary>
        public static double Now => DateTime.Now.ToOADate();

        /// <summary>Delphi 的 DayOfWeek：周日 = 1 … 周六 = 7。</summary>
        public static int DayOfWeek(double d) => (int)DateTime.FromOADate(d).DayOfWeek + 1;

        /// <summary>Delphi 的 DecodeDate。</summary>
        public static void DecodeDate(double d, out ushort year, out ushort month, out ushort day)
        {
            var dt = DateTime.FromOADate(Math.Floor(d));
            year = (ushort)dt.Year;
            month = (ushort)dt.Month;
            day = (ushort)dt.Day;
        }

        /// <summary>【待确认】Delphi DateToStr 依赖系统 ShortDateFormat；这里固定为 yyyy/MM/dd。</summary>
        public static string DateToStr(double d) => DateTime.FromOADate(d).ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

        /// <summary>【待确认】Delphi DateTimeToStr；这里固定为 yyyy/MM/dd HH:mm:ss。</summary>
        public static string DateTimeToStr(double d) => DateTime.FromOADate(d).ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture);

        /// <summary>Delphi StrToDate：解析失败抛 FormatException（调用方 try/except）。</summary>
        public static double StrToDate(string s)
        {
            if (!DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) &&
                !DateTime.TryParse(s, CultureInfo.CurrentCulture, DateTimeStyles.None, out dt))
                throw new FormatException("StrToDate: " + s);
            return Math.Floor(dt.ToOADate());
        }

        /// <summary>Delphi StrToDateTime。</summary>
        public static double StrToDateTime(string s)
        {
            if (!DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) &&
                !DateTime.TryParse(s, CultureInfo.CurrentCulture, DateTimeStyles.None, out dt))
                throw new FormatException("StrToDateTime: " + s);
            return dt.ToOADate();
        }

        /// <summary>Delphi 的 DecodeTime（毫秒取整到 word）。</summary>
        public static void DecodeTime(double t, out ushort hour, out ushort min, out ushort sec, out ushort msec)
        {
            var ts = TimeSpan.FromDays(t - Math.Floor(t));
            hour = (ushort)ts.Hours;
            min = (ushort)ts.Minutes;
            sec = (ushort)ts.Seconds;
            msec = (ushort)ts.Milliseconds;
        }

        public static ushort MakeWord(byte lo, byte hi) => (ushort)(lo | (hi << 8));

        public static short MakeWord(short lo, short hi) => unchecked((short)((lo & 0xFF) | ((hi & 0xFF) << 8)));

        public static int MakeLong(ushort lo, ushort hi) => unchecked((int)((uint)lo | ((uint)hi << 16)));

        public static int MakeLong(int lo, int hi) => (lo & 0xFFFF) | (hi << 16);

        public static byte LoByte(int v) => (byte)(v & 0xFF);

        public static byte HiByte(int v) => (byte)((v >> 8) & 0xFF);

        public static ushort LoWord(int v) => (ushort)(v & 0xFFFF);

        public static ushort HiWord(int v) => (ushort)((v >> 16) & 0xFFFF);
    }

    /// <summary>HUtil32.pas 中的 TDouble（按两个 longint 解释的 8 字节）。</summary>
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, Pack = 4)]
    public struct TDouble
    {
        public int d0;
        public int d1;
    }
}
