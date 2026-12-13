using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace RunGate.Common
{
    /// <summary>
    /// Delphi IniFiles.TIniFile 的最小等价物（GetPrivateProfileString 封装）。
    /// </summary>
    public sealed class IniFile
    {
        private readonly string _path;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = false)]
        private static extern int GetPrivateProfileString(
            string lpAppName,
            string lpKeyName,
            string lpDefault,
            StringBuilder lpReturnedString,
            int nSize,
            string lpFileName);

        public IniFile(string path)
        {
            _path = Path.GetFullPath(path);
        }

        public string ReadString(string section, string key, string def)
        {
            var sb = new StringBuilder(4096);
            GetPrivateProfileString(section, key, def ?? "", sb, sb.Capacity, _path);
            return sb.ToString();
        }

        /// <summary>TIniFile.ReadInteger 内部就是 StrToIntDef(ReadString(...), Default)。</summary>
        public int ReadInteger(string section, string key, int def)
        {
            string s = ReadString(section, key, def.ToString(CultureInfo.InvariantCulture));
            return HUtil32.Str_ToInt(s, def);
        }
    }
}
