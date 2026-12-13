using System;
using System.Globalization;
using System.IO;
using LoginGate.Compat;

namespace LoginGate.Common
{
    /// <summary>
    /// HUtil32.pas 的移植。
    ///
    /// 说明：
    ///  - 本文件覆盖 M2Server 实际调用的全部函数（Str_ToInt/GetValidStr3/ArrestStringEx/
    ///    CompareLStr/_MIN/_MAX/GetValidStrCap/IsStringNumber/ReplaceChar/BoolToInt/
    ///    Str_ToInt64/Str_ToFloat/FloatToString/GetValidStrNoVal/SolveDouble/PackDouble/
    ///    CompareBackLStr），以及其余可在服务端安全复用的字符串/文件工具。
    ///  - 【未移植】依赖 VCL 画布的绘图函数：CountGarbage、ClearWindow、DrawTileImage、
    ///    DrawingGhost、TiledImage、SpliteBitmap、ConvertToShortName、IsEqualFont；
    ///    以及纯 PChar 操作且全项目无调用点的：MemPCopy/MemCpy/memcpy2/memset/PCharSet/
    ///    ShlStr/ShrStr/Str256PCopy/_StrPas/Str_PCopy/Str_PCopyEx/CreateMask/GetValueFromMask。
    ///    （M2Server 中这些函数的调用次数均为 0，见 PORTING_STATUS.md）
    ///
    /// 所有 string 均为 AnsiString 字节语义（Latin-1），见 Compat.Ansi。
    /// </summary>
    public static class HUtil32
    {
        // TColor 常量（Delphi: 0x00BBGGRR）
        public const int clBlack = 0x00000000;
        public const int clMaroon = 0x00000080;
        public const int clGreen = 0x00008000;
        public const int clOlive = 0x00008080;
        public const int clNavy = 0x00800000;
        public const int clPurple = 0x00800080;
        public const int clTeal = 0x00808000;
        public const int clSilver = 0x00C0C0C0;
        public const int clGray = 0x00808080;
        public const int clFuchsia = 0x00FF00FF;
        public const int clLime = 0x0000FF00;
        public const int clYellow = 0x0000FFFF;
        public const int clBlue = 0x00FF0000;
        public const int clAqua = 0x00FFFF00;
        public const int clWhite = 0x00FFFFFF;
        public const int clRed = 0x000000FF;

        private const int MAXDEFCOLOR = 16;
        private const int MAXLISTMARKER = 3;
        private const int MAXPREDEFINE = 3;

        private static readonly (string Name, int Value)[] ColorNames =
        {
            ("BLACK", clBlack), ("BROWN", clMaroon), ("MARGENTA", clFuchsia), ("GREEN", clGreen),
            ("LTGREEN", clOlive), ("BLUE", clNavy), ("LTBLUE", clBlue), ("PURPLE", clPurple),
            ("CYAN", clTeal), ("LTCYAN", clAqua), ("GRAY", clGray), ("LTGRAY", clSilver),
            ("YELLOW", clYellow), ("LIME", clLime), ("WHITE", clWhite), ("RED", clRed),
        };

        private static readonly (string Name, int Value)[] LiMarkerNames =
        {
            ("DISC", 0), ("CIRCLE", 1), ("SQUARE", 2),
        };

        private static readonly (string Name, int Value)[] PreDefineNames =
        {
            ("LEFT", 0), ("RIGHT", 1), ("CENTER", 2),
        };

        // ---- TDouble ----
        public static TDouble PackDouble(double d)
        {
            TDouble r;
            r.d0 = BitConverter.ToInt32(BitConverter.GetBytes(d), 0);
            r.d1 = BitConverter.ToInt32(BitConverter.GetBytes(d), 4);
            return r;
        }

        public static double SolveDouble(TDouble d)
        {
            byte[] b = new byte[8];
            BitConverter.GetBytes(d.d0).CopyTo(b, 0);
            BitConverter.GetBytes(d.d1).CopyTo(b, 4);
            return BitConverter.ToDouble(b, 0);
        }

        // ---- 字符串捕获 ----
        public static string CaptureString(string source, out string rdstr)
        {
            rdstr = "";
            if (source == "") return "";

            int c = 1;
            int len = source.Length;
            while (c <= len && source[c - 1] == ' ')
            {
                if (c < len) c++;
                else break;
            }

            int st, et;
            if (c <= len && source[c - 1] == '"' && c < len)
            {
                st = c + 1;
                et = len;
                for (int i = c + 1; i <= len; i++)
                {
                    if (source[i - 1] == '"')
                    {
                        et = i - 1;
                        break;
                    }
                }
            }
            else
            {
                st = c;
                et = len;
                for (int i = c; i <= len; i++)
                {
                    if (source[i - 1] == ' ')
                    {
                        et = i - 1;
                        break;
                    }
                }
            }

            rdstr = DelphiString.Copy(source, st, et - st + 1);
            return len >= et + 2 ? DelphiString.Copy(source, et + 2, len - (et + 1)) : "";
        }

        public static int GetSpaceCount(string str)
        {
            int n = 0;
            for (int i = 0; i < str.Length; i++)
                if (str[i] == ' ') n++;
            return n;
        }

        public static string RemoveSpace(string str)
        {
            var sb = new System.Text.StringBuilder(str.Length);
            for (int i = 0; i < str.Length; i++)
                if (str[i] != ' ') sb.Append(str[i]);
            return sb.ToString();
        }

        public static int KillFirstSpace(ref string str)
        {
            for (int c = 0; c < str.Length; c++)
            {
                if (str[c] != ' ')
                {
                    str = str.Substring(c);
                    return c;
                }
            }
            return 0;
        }

        public static void KillGabageSpace(ref string str)
        {
            for (int c = str.Length; c >= 1; c--)
            {
                if (str[c - 1] != ' ')
                {
                    str = DelphiString.Copy(str, 1, c);
                    KillFirstSpace(ref str);
                    break;
                }
            }
        }

        public static string GetFirstWord(string str, out string sWord, out int frontSpace)
        {
            frontSpace = 0;
            sWord = "";
            int len = str.Length;
            if (len <= 0) return "";

            int cnt = 0;
            for (cnt = 1; cnt <= len; cnt++)
            {
                if (str[cnt - 1] == ' ') frontSpace++;
                else break;
            }

            var buf = new System.Text.StringBuilder();
            for (; cnt <= len; cnt++)
            {
                if (str[cnt - 1] != ' ')
                {
                    buf.Append(str[cnt - 1]);
                }
                else
                {
                    sWord = buf.ToString();
                    return DelphiString.Copy(str, cnt, len - cnt + 1);
                }
            }
            sWord = buf.ToString();
            return "";
        }

        // ---- 进制 ----
        public static int HexToIntEx(string shap_str)
            => HexToInt(DelphiString.Copy(shap_str, 2, shap_str.Length - 1));

        public static int HexToInt(string str)
        {
            int val = 0;
            int count = str.Length;
            for (int i = 1; i <= count; i++)
            {
                char digit = str[i - 1];
                int cur;
                if (digit >= '0' && digit <= '9') cur = digit - '0';
                else if (digit >= 'A' && digit <= 'F') cur = digit - 'A' + 10;
                else if (digit >= 'a' && digit <= 'f') cur = digit - 'a' + 10;
                else cur = 0;
                val |= cur << (4 * (count - i));
            }
            return val;
        }

        // ---- 数值转换 ----
        public static int Str_ToInt(string str, int def)
        {
            int result = def;
            if (!string.IsNullOrEmpty(str))
            {
                char c = str[0];
                if ((c >= '0' && c <= '9') || c == '+' || c == '-')
                {
                    try { result = int.Parse(str, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture); }
                    catch { }
                }
            }
            return result;
        }

        public static long Str_ToInt64(string str, int def)
        {
            long result = def;
            if (!string.IsNullOrEmpty(str))
            {
                char c = str[0];
                if ((c >= '0' && c <= '9') || c == '+' || c == '-')
                {
                    try { result = long.Parse(str, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture); }
                    catch { }
                }
            }
            return result;
        }

        /// <summary>Delphi TDateTime（天数，1899-12-30 起）。</summary>
        public static double Str_ToDate(string str)
        {
            if (DelphiString.Trim(str) == "") return DateTime.Today.ToOADate();
            try { return DateTime.Parse(str, CultureInfo.InvariantCulture).ToOADate(); }
            catch { return 0; }
        }

        public static double Str_ToTime(string str)
        {
            if (DelphiString.Trim(str) == "") return DateTime.Now.TimeOfDay.TotalDays;
            try { return DateTime.Parse(str, CultureInfo.InvariantCulture).TimeOfDay.TotalDays; }
            catch { return 0; }
        }

        public static double Str_ToFloat(string str)
        {
            if (str != "")
            {
                try { return double.Parse(str, NumberStyles.Float, CultureInfo.InvariantCulture); }
                catch { }
            }
            return 0;
        }

        public static string FloatToString(double f) => FloatToStrFixFmt(f, 5, 2);

        /// <summary>
        /// FloatToStrFixFmt：小数点前最多 prec 个字符、小数点后最多 digit 位。
        /// 【说明】Delphi 的 FloatToStrF(ffGeneral,15,3) 用 .NET "G15" 近似。
        /// </summary>
        public static string FloatToStrFixFmt(double fVal, int prec, int digit)
        {
            string fstr = fVal.ToString("G15", CultureInfo.InvariantCulture);
            var sb = new System.Text.StringBuilder();
            int cnt = 0;
            bool done = false;

            for (int i = 0; i < fstr.Length && !done; i++)
            {
                if (fstr[i] == '.')
                {
                    sb.Append('.');
                    cnt = 0;
                    for (int j = i + 1; j < fstr.Length; j++)
                    {
                        if (cnt < digit) sb.Append(fstr[j]);
                        else { done = true; break; }
                        cnt++;
                    }
                    done = true;
                    break;
                }
                if (cnt < prec) sb.Append(fstr[i]);
                cnt++;
            }
            return sb.ToString();
        }

        public static string ExtractFileNameOnly(string fname)
        {
            string ext = Path.GetExtension(fname);
            string fn = Path.GetFileName(fname);
            if (ext != "")
            {
                int extpos = DelphiString.Pos(ext, fn);
                return DelphiString.Copy(fn, 1, extpos - 1);
            }
            return fn;
        }

        public static long FileSize(string fname)
        {
            try { return new FileInfo(fname).Length; }
            catch { return -1; }
        }

        public static bool FileCopy(string source, string dest)
        {
            try { File.Copy(Compat.Ansi.RealPath(source), Compat.Ansi.RealPath(dest), true); return true; }
            catch { return false; }
        }

        public static bool FileCopyEx(string source, string dest) => FileCopy(source, dest);

        public static int GetDefColorByName(string str)
        {
            string compStr = DelphiString.UpperCase(str);
            for (int i = 0; i < MAXDEFCOLOR; i++)
                if (compStr == ColorNames[i].Name) return ColorNames[i].Value;
            return 0;
        }

        public static int GetULMarkerType(string str)
        {
            string compStr = DelphiString.UpperCase(str);
            for (int i = 0; i < MAXLISTMARKER; i++)
                if (compStr == LiMarkerNames[i].Name) return LiMarkerNames[i].Value;
            return 1;
        }

        public static int GetDefines(string str)
        {
            string compStr = DelphiString.UpperCase(str);
            for (int i = 0; i < MAXPREDEFINE; i++)
                if (compStr == PreDefineNames[i].Name) return PreDefineNames[i].Value;
            return -1;
        }

        // ---- 分隔 ----
        public static string GetValidStr3(string str, out string dest, char[] divider)
        {
            const int BUF_SIZE = 20480;
            char[] buf = new char[BUF_SIZE];
            string result = "";
            dest = "";
            try
            {
                int srcLen = str.Length;
                int bufCount = 0;
                int count = 1;
                char ch = '\0';

                if (srcLen >= BUF_SIZE - 1) { dest = ""; return ""; }
                if (str == "") { dest = ""; return str; }
                int arrCount = divider.Length;

                while (true)
                {
                    bool catchDiv = false;
                    if (count <= srcLen)
                    {
                        ch = str[count - 1];
                        for (int i = 0; i < arrCount; i++)
                            if (ch == divider[i]) { catchDiv = true; break; }
                    }

                    if (count > srcLen || catchDiv)
                    {
                        if (bufCount > 0)
                        {
                            if (bufCount < BUF_SIZE - 1)
                            {
                                buf[bufCount] = '\0';
                                dest = new string(buf, 0, bufCount);
                                result = DelphiString.Copy(str, count + 1, srcLen - count);
                            }
                            break;
                        }
                        else
                        {
                            if (count > srcLen)
                            {
                                dest = "";
                                result = DelphiString.Copy(str, count + 2, srcLen - 1);
                                break;
                            }
                        }
                    }
                    else
                    {
                        if (bufCount < BUF_SIZE - 1)
                        {
                            buf[bufCount] = ch;
                            bufCount++;
                        }
                    }
                    count++;
                }
            }
            catch
            {
                dest = "";
                return "";
            }
            return result;
        }

        public static string GetValidStrCap(string str, out string dest, char[] divider)
        {
            dest = "";
            str = DelphiString.TrimLeft(str);
            if (str != "")
            {
                if (str[0] == '"')
                    return CaptureString(str, out dest);
                return GetValidStr3(str, out dest, divider);
            }
            return "";
        }

        public static string GetValidStrNoVal(string str, out string dest)
        {
            dest = "";
            string result = "";
            bool flag = false;
            for (int i = 1; i <= str.Length; i++)
            {
                char c = str[i - 1];
                if ((c >= '0' && c <= '9') || c == '-')
                {
                    dest = DelphiString.Copy(str, 1, i - 1);
                    result = DelphiString.Copy(str, i, str.Length);
                    flag = true;
                    break;
                }
            }
            if (!flag)
            {
                dest = str;
                result = "";
            }
            return result;
        }

        public static string CombineDirFile(string srcDir, string targName)
        {
            if (srcDir == "" || targName == "") return srcDir + targName;
            if (srcDir[srcDir.Length - 1] == '\\') return srcDir + targName;
            return srcDir + "\\" + targName;
        }

        public static string ArrestStringEx(string source, string searchAfter, string arrestBefore, out string arrestStr)
        {
            arrestStr = "";
            if (source == "") return "";

            try
            {
                int srcLen = source.Length;
                bool goodData = false;
                int n;

                if (srcLen >= 2)
                {
                    if (source[0] == searchAfter[0])
                    {
                        source = DelphiString.Copy(source, 2, srcLen - 1);
                        srcLen = source.Length;
                        goodData = true;
                    }
                    else
                    {
                        n = DelphiString.Pos(searchAfter, source);
                        if (n > 0)
                        {
                            source = DelphiString.Copy(source, n + 1, srcLen - n);
                            srcLen = source.Length;
                            goodData = true;
                        }
                    }
                }

                if (goodData)
                {
                    n = DelphiString.Pos(arrestBefore, source);
                    if (n > 0)
                    {
                        arrestStr = DelphiString.Copy(source, 1, n - 1);
                        return DelphiString.Copy(source, n + 1, srcLen - n);
                    }
                    return searchAfter + source;
                }
                else
                {
                    n = DelphiString.Pos(arrestBefore, source);
                    if (n > 0) return DelphiString.Copy(source, n + 1, srcLen - n);
                    return "";
                }
            }
            catch
            {
                arrestStr = "";
                return "";
            }
        }

        public static string SkipStr(string src, char[] skips)
        {
            int i = 0;
            while (i < src.Length)
            {
                bool found = false;
                for (int k = 0; k < skips.Length; k++)
                    if (src[i] == skips[k]) { found = true; break; }
                if (!found) break;
                i++;
            }
            return src.Substring(i);
        }

        /// <summary>HUtil32.CharCount：统计字符出现次数。</summary>
        public static int CharCount(string src, char c)
        {
            if (src == null) return 0;
            int n = 0;
            for (int i = 0; i < src.Length; i++)
                if (src[i] == c) n++;
            return n;
        }

        // ---- 比较/判断 ----
        public static bool CompareLStr(string src, string targ, int compn)
        {
            if (compn <= 0) return false;
            if (src.Length < compn) return false;
            if (targ.Length < compn) return false;
            for (int i = 0; i < compn; i++)
                if (char.ToUpperInvariant(src[i]) != char.ToUpperInvariant(targ[i])) return false;
            return true;
        }

        public static bool CompareBackLStr(string src, string targ, int compn)
        {
            if (compn <= 0) return false;
            if (src.Length < compn) return false;
            if (targ.Length < compn) return false;
            int slen = src.Length, tlen = targ.Length;
            for (int i = 0; i < compn; i++)
                if (char.ToUpperInvariant(src[slen - i - 1]) != char.ToUpperInvariant(targ[tlen - i - 1])) return false;
            return true;
        }

        public static bool IsStringNumber(string str)
        {
            for (int i = 1; i <= str.Length; i++)
            {
                char c = str[i - 1];
                if (c < '0' || c > '9')
                {
                    if (i == 1 && (c == '+' || c == '-')) continue;
                    return false;
                }
            }
            return true;
        }

        public static bool IsEnglish(char ch)
            => (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z');

        public static bool IsEngNumeric(char ch)
            => IsEnglish(ch) || (ch >= '0' && ch <= '9');

        public static bool IsFloatNumeric(string str)
        {
            bool hasDot = false;
            for (int i = 0; i < str.Length; i++)
            {
                char c = str[i];
                if (c == '.')
                {
                    if (hasDot) return false;
                    hasDot = true;
                }
                else if (c < '0' || c > '9')
                {
                    return false;
                }
            }
            return true;
        }

        public static bool IsUniformStr(string src, char ch)
        {
            for (int i = 0; i < src.Length; i++)
                if (src[i] == ch) return false;
            return true;
        }

        public static bool IsInB(string src, int pos, string targ)
        {
            int tlen = targ.Length;
            if (src.Length < pos + tlen) return false;
            for (int i = 0; i < tlen; i++)
                if (char.ToUpperInvariant(src[pos + i - 1]) != char.ToUpperInvariant(targ[i])) return false;
            return true;
        }

        public static bool IsInRect(int x, int y, int left, int top, int right, int bottom)
            => x >= left && x <= right && y >= top && y <= bottom;

        /// <summary>
        /// ReplaceChar。
        /// 【事实】原文循环为 for i:=0 to len-1，而 Delphi 字符串下标从 1 开始、
        /// src[0] 是长度域，因此实际只处理第 1..len-1 个字符（最后一个字符永远不会被替换）。
        /// 这里按 1:1 复刻该行为：C# 下标 0..len-2。
        /// </summary>
        public static string ReplaceChar(string src, char srcchr, char repchr)
        {
            if (src != "")
            {
                char[] a = src.ToCharArray();
                int len = a.Length;
                for (int i = 0; i <= len - 2; i++)
                    if (a[i] == srcchr) a[i] = repchr;
                return new string(a);
            }
            return src;
        }

        /// <summary>NumCopy：取开头连续的数字并转成整数。</summary>
        public static int NumCopy(string str)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < str.Length; i++)
            {
                if (str[i] >= '0' && str[i] <= '9') sb.Append(str[i]);
                else break;
            }
            return Str_ToInt(sb.ToString(), 0);
        }

        /// <summary>
        /// SPos：带双字节（&gt;=$B0 前导字节）判断的子串查找，返回 1 基下标，找不到返回 -1。
        /// 【事实】原文下标从 0 起算，str[i+j]（1 基）对应 C# 的 i+j-1。
        /// </summary>
        public static int SPos(string substr, string str)
        {
            int len = str.Length;
            int slen = substr.Length;
            for (int i = 0; i <= len - slen; i++)
            {
                bool flag = true;
                for (int j = 1; j <= slen; j++)
                {
                    int si = i + j - 1;
                    if ((byte)str[si] >= 0xB0)
                    {
                        if (j < slen && i + j < len)
                        {
                            if (substr[j - 1] != str[si]) { flag = false; break; }
                            if (substr[j] != str[si + 1]) { flag = false; break; }
                        }
                        else
                        {
                            flag = false;
                        }
                    }
                    else
                    {
                        if (substr[j - 1] != str[si]) { flag = false; break; }
                    }
                }
                if (flag) return i + 1;
            }
            return -1;
        }

        public static string IntToStrFill(int num, int len, char fill)
        {
            string s = DelphiString.IntToStr(num);
            if (len <= s.Length) return s;
            return new string(fill, len - s.Length) + s;
        }

        public static string BoolToStr(bool boo) => boo ? "TRUE" : "FALSE";

        public static int BoolToInt(bool boo) => boo ? 1 : 0;

        /// <summary>
        /// TimeIsOut：把 dtime 加上 taghour 小时 / tagmin 分钟后与 Now 比较。
        /// 【事实】原文有一处特殊处理：amin+tagmin &gt;= 60 时把分钟直接归零（而非减 60），
        /// 这里原样保留。
        /// </summary>
        public static bool TimeIsOut(double dtime, int taghour, int tagmin)
        {
            DateTime dt = DateTime.FromOADate(dtime);
            int ayear = dt.Year, amon = dt.Month, aday = dt.Day;
            int ahour = dt.Hour, amin = dt.Minute, asec = dt.Second, amsec = dt.Millisecond;

            amin += tagmin;
            if (amin >= 60) { ahour++; amin = 0; }
            ahour += taghour;
            while (ahour >= 24) { aday++; ahour -= 24; }
            while (aday > MonthDays[amon - 1]) { aday -= MonthDays[amon - 1]; amon++; }
            if (amon > 12) { ayear++; amon = 1; }

            DateTime targ = new DateTime(ayear, amon, aday, ahour, amin, asec, amsec);
            return DateTime.Now >= targ;
        }

        private static readonly int[] MonthDays = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

        public static string TimeStr(double atime)
        {
            TimeSpan ts = TimeSpan.FromDays(atime % 1.0);
            return DelphiString.IntToStr(ts.Hours) + "-" + DelphiString.IntToStr(ts.Minutes) + "-" +
                   DelphiString.IntToStr(ts.Seconds) + "-" + DelphiString.IntToStr(ts.Milliseconds);
        }

        public static int _MIN(int n1, int n2) => n1 < n2 ? n1 : n2;

        public static int _MAX(int n1, int n2) => n1 > n2 ? n1 : n2;
    }
}
