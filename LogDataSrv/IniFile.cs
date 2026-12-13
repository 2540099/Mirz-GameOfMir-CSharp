using System;
using System.IO;
using System.Text;

namespace LogDataSrv;

/// <summary>
/// 极简 INI 读取（对应 Delphi 的 TIniFile.ReadString / ReadInteger）。
/// 只做「按 [section] 找 key=value 并取值」这一件事，不做写回。
///
/// 编码按 Delphi 的规则来：ini 是 ANSI(本地码页) 文本，所以这里先按 UTF-8 严格解码，
/// 失败再按 GBK(936) 解，再失败退回 Latin-1，解码结果留着给后续取值用。
/// 段名/键名按 Delphi 的习惯做不区分大小写比较。
/// </summary>
internal sealed class IniFile
{
    private readonly string _path;
    private string? _text;

    public IniFile(string path)
    {
        _path = path;
    }

    public string ReadString(string section, string key, string defaultValue)
    {
        string? text = Text();
        if (text == null) return defaultValue;

        string current = "";
        foreach (var raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r', ' ', '\t');
            string trimmed = line.TrimStart(' ', '\t', '\uFEFF');

            if (trimmed.Length >= 2 && trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']')
            {
                current = trimmed.Substring(1, trimmed.Length - 2).Trim();
                continue;
            }

            if (!string.Equals(current, section, StringComparison.OrdinalIgnoreCase)) continue;

            int eq = line.IndexOf('=');
            if (eq < 0) continue;

            string k = line.Substring(0, eq).Trim();
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
                return line.Substring(eq + 1).Trim();
        }
        return defaultValue;
    }

    public int ReadInteger(string section, string key, int defaultValue)
    {
        string s = ReadString(section, key, defaultValue.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return int.TryParse(s, System.Globalization.NumberStyles.Integer,
                            System.Globalization.CultureInfo.InvariantCulture, out int v) ? v : defaultValue;
    }

    private string? Text()
    {
        if (_text != null) return _text;
        try
        {
            if (!File.Exists(_path)) return null;
            _text = Decode(File.ReadAllBytes(_path));
            return _text;
        }
        catch
        {
            return null;
        }
    }

    private static string Decode(byte[] bytes)
    {
        try { return new UTF8Encoding(false, true).GetString(bytes); } catch { }
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(936).GetString(bytes);
        }
        catch { }
        return Encoding.Latin1.GetString(bytes);
    }
}
