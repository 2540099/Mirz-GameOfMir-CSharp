using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace DBServer.Common
{
    /// <summary>
    /// Delphi IniFiles.TIniFile 的移植。
    ///
    /// 【关键】Delphi TIniFile 返回的是 AnsiString（原始 ANSI 字节，GBK/Big5 字节原样保留）。
    /// 如果走 Win32 GetPrivateProfileStringW（Unicode 版），API 会按系统代码页把 ANSI 字节
    /// 转成真正的 Unicode 字符串；后续 SendIDSMsg 用 Encoding.Latin1.GetBytes 发包时，
    /// 汉字码点 >0xFF 会被 Latin1 替换成 '?'(0x3F) —— 这就是 DBServer 上报 ServerName 变成
    /// "????" 的根因。
    ///
    /// 本移植改为自己读文件字节，用 Latin-1（1 字节↔1 char）映射，保持 Delphi AnsiString
    /// 的字节语义：ReadString 返回的每个 char 都在 0x00-0xFF，后续 Latin1.GetBytes 能
    /// 原样还原文件里的字节。与 Logsrv.Compat.TIniFile 行为一致。
    /// </summary>
    public class IniFile
    {
        private readonly string _path;
        private readonly Dictionary<string, Dictionary<string, string>> _data =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        public IniFile(string path)
        {
            _path = path ?? "";
            Load();
        }

        public string Path { get { return _path; } }

        private void Load()
        {
            if (_path == "" || !File.Exists(_path)) return;
            string text;
            try { text = Encoding.Latin1.GetString(File.ReadAllBytes(_path)); }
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
                cur[key] = val;
            }
        }

        private Dictionary<string, string> GetSection(string name)
        {
            if (!_data.TryGetValue(name, out var sec))
            {
                sec = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _data[name] = sec;
            }
            return sec;
        }

        public string ReadString(string section, string key, string defvalue)
        {
            if (_data.TryGetValue(section, out var sec) && sec.TryGetValue(key, out string v))
                return v;
            return defvalue;
        }

        public int ReadInteger(string section, string key, int defvalue)
        {
            string s = ReadString(section, key, null);
            if (s == null) return defvalue;
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) return v;
            return defvalue;
        }

        public bool ReadBool(string section, string key, bool defvalue)
        {
            string s = ReadString(section, key, null);
            if (s == null) return defvalue;
            s = s.Trim();
            if (s == "1" || string.Equals(s, "True", StringComparison.OrdinalIgnoreCase)) return true;
            if (s == "0" || string.Equals(s, "False", StringComparison.OrdinalIgnoreCase)) return false;
            return defvalue;
        }

        public void WriteString(string section, string key, string value)
        {
            GetSection(section)[key] = value ?? "";
        }

        public void WriteInteger(string section, string key, int value)
        {
            WriteString(section, key, value.ToString(CultureInfo.InvariantCulture));
        }

        public void WriteBool(string section, string key, bool value)
        {
            WriteString(section, key, value ? "1" : "0");
        }
    }
}
