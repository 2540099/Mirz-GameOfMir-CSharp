using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Mir200.Compat
{
    /// <summary>
    /// Delphi IniFiles.TIniFile 的移植。
    ///
    /// 【事实】Delphi 的 TIniFile 走 Windows 的 GetPrivateProfileString/WritePrivateProfileString，
    /// 文件内容是系统 ANSI 编码、节名/键名大小写不敏感、值为 `key=value` 单行。
    /// 本移植按 AnsiString 字节语义（Latin-1 ↔ 1 字节）自行读写，保证 Big5 字节原样往返，
    /// 不依赖运行机器的系统代码页。
    ///
    /// 【待确认】WriteDateTime 的文本格式：Delphi 用 DateTimeToStr（随系统区域设置变化），
    /// 这里固定为 `yyyy/MM/dd HH:mm:ss`；读取时同时尝试 Invariant / CurrentCulture。
    /// </summary>
    public sealed class TIniFile
    {
        private readonly string _path;
        // [section][key] = value；保持插入顺序，section/key 大小写不敏感
        private readonly List<string> _sections = new List<string>();
        private readonly Dictionary<string, Dictionary<string, string>> _data =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        public TIniFile(string path)
        {
            _path = path ?? "";
            Load();
        }

        private void Load()
        {
            if (_path == "" || !File.Exists(Compat.Ansi.RealPath(_path))) return;
            string text;
            try { text = Ansi.GetString(File.ReadAllBytes(Compat.Ansi.RealPath(_path))); }
            catch { return; }

            Dictionary<string, string> cur = null;
            foreach (string raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string line = raw.Trim();
                if (line == "") continue;
                if (line[0] == ';') continue;
                if (line[0] == '[')
                {
                    int end = line.IndexOf(']');
                    if (end < 0) continue;
                    string sec = line.Substring(1, end - 1);
                    cur = GetSection(sec);
                    continue;
                }
                if (cur == null) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();
                // 现场配置把字符串值写成成对单引号包裹（如 Dragon='神兽'），
                // 而怪物/物品表名字不带引号；这里剥掉首尾成对的单引号，保证按名匹配一致。
                if (val.Length >= 2 && val[0] == '\'' && val[val.Length - 1] == '\'')
                    val = val.Substring(1, val.Length - 2);
                cur[key] = val;
            }
        }

        private Dictionary<string, string> GetSection(string name, bool create = true)
        {
            if (_data.TryGetValue(name, out var sec)) return sec;
            if (!create) return null;
            sec = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _data[name] = sec;
            _sections.Add(name);
            return sec;
        }

        private void Flush()
        {
            try
            {
                var sb = new StringBuilder();
                foreach (string secname in _sections)
                {
                    sb.Append('[').Append(secname).Append(']').Append("\r\n");
                    foreach (var kv in _data[secname])
                        sb.Append(kv.Key).Append('=').Append(kv.Value).Append("\r\n");
                    sb.Append("\r\n");
                }
                File.WriteAllBytes(Compat.Ansi.RealPath(_path), Ansi.GetBytes(sb.ToString()));
            }
            catch { /* 与 Delphi 一致：写失败不抛出 */ }
        }

        public string ReadString(string section, string ident, string defvalue)
        {
            var sec = GetSection(section, false);
            if (sec != null && sec.TryGetValue(ident, out string v)) return v;
            return defvalue;
        }

        public int ReadInteger(string section, string ident, int defvalue)
        {
            string s = ReadString(section, ident, null);
            if (s == null) return defvalue;
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) return v;
            return defvalue;
        }

        public bool ReadBool(string section, string ident, bool defvalue)
        {
            string s = ReadString(section, ident, null);
            if (s == null) return defvalue;
            s = s.Trim();
            if (s == "1" || string.Equals(s, "True", StringComparison.OrdinalIgnoreCase)) return true;
            if (s == "0" || string.Equals(s, "False", StringComparison.OrdinalIgnoreCase)) return false;
            return defvalue;
        }

        public double ReadDateTime(string section, string ident, double defvalue)
        {
            string s = ReadString(section, ident, null);
            if (string.IsNullOrEmpty(s)) return defvalue;
            try { return DelphiSys.StrToDateTime(s); }
            catch { return defvalue; }
        }

        public void WriteString(string section, string ident, string value)
        {
            GetSection(section)[ident] = value ?? "";
            Flush();
        }

        public void WriteInteger(string section, string ident, int value)
        {
            WriteString(section, ident, value.ToString(CultureInfo.InvariantCulture));
        }

        public void WriteBool(string section, string ident, bool value)
        {
            WriteString(section, ident, value ? "1" : "0");
        }

        public void WriteDateTime(string section, string ident, double value)
        {
            WriteString(section, ident, DelphiSys.DateTimeToStr(value));
        }

        public void UpdateFile() => Flush();
        public void Free() { }
    }
}
