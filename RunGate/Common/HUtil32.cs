using System;
using System.Drawing;
using System.Globalization;

namespace RunGate.Common
{
    /// <summary>
    /// HUtil32.pas 的移植（只包含 RunGate 实际调用的函数）。
    ///
    /// 注意：所有 string 参数都遵循 <see cref="Ansi"/> 的 Latin-1 字节语义，
    /// 因此 Pos / Copy / Length 与 Delphi AnsiString 完全一致。
    /// </summary>
    public static class HUtil32
    {
        /// <summary>Delphi 的 Copy(Str, Index1, Count)（Index1 从 1 开始）。</summary>
        public static string DelphiCopy(string s, int index1, int count)
        {
            if (s == null) return "";
            if (count <= 0) return "";
            if (index1 < 1) index1 = 1;
            int start = index1 - 1;
            if (start >= s.Length) return "";
            if (count > s.Length - start) count = s.Length - start;
            return s.Substring(start, count);
        }

        /// <summary>
        /// function Str_ToInt (Str: string; def: Longint): Longint;
        /// </summary>
        public static int Str_ToInt(string str, int def)
        {
            int result = def;
            if (!string.IsNullOrEmpty(str))
            {
                char c = str[0];
                if ((c >= '0' && c <= '9') || c == '+' || c == '-')
                {
                    try
                    {
                        result = int.Parse(str, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                    }
                    catch
                    {
                        // 保留 def
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// function GetValidStr3 (Str: string; var Dest: string; const Divider: array of Char): string;
        /// Result = 分隔符之后的剩余部分；Dest = 分隔符之前的部分。
        /// 原实现（含前导分隔符被跳过的细节）逐行保留。
        /// </summary>
        public static string GetValidStr3(string str, out string dest, char[] divider)
        {
            const int BUF_SIZE = 20480;
            char[] buf = new char[BUF_SIZE];
            int bufCount, count, srcLen, i, arrCount;
            char ch;
            string result = "";

            dest = "";
            try
            {
                srcLen = str.Length;
                bufCount = 0;
                count = 1;
                ch = '\0';

                if (srcLen >= BUF_SIZE - 1)
                {
                    dest = "";
                    return "";
                }

                if (str == "")
                {
                    dest = "";
                    return str;
                }
                arrCount = divider.Length;

                while (true)
                {
                    bool catchDiv = false;
                    if (count <= srcLen)
                    {
                        ch = str[count - 1];
                        for (i = 0; i < arrCount; i++)
                        {
                            if (ch == divider[i])
                            {
                                catchDiv = true;
                                break;
                            }
                        }
                    }

                    if (count > srcLen || catchDiv)
                    {
                        // CATCH_DIV:
                        if (bufCount > 0)
                        {
                            if (bufCount < BUF_SIZE - 1)
                            {
                                buf[bufCount] = '\0';
                                dest = new string(buf, 0, bufCount);
                                result = DelphiCopy(str, count + 1, srcLen - count);
                            }
                            break;
                        }
                        else
                        {
                            if (count > srcLen)
                            {
                                dest = "";
                                result = DelphiCopy(str, count + 2, srcLen - 1);
                                break;
                            }
                            // 前导分隔符：跳过，继续收集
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

        /// <summary>
        /// function ArrestStringEx (Source, SearchAfter, ArrestBefore: string;
        ///                         var ArrestStr: string): string;
        ///
        /// 返回“被取走一段之后剩余的字符串”；ArrestStr 取回 # 与 ! 之间的内容。
        /// </summary>
        public static string ArrestStringEx(string source, string searchAfter, string arrestBefore, out string arrestStr)
        {
            arrestStr = "";   // {result string}
            if (source == "")
                return "";

            try
            {
                int srcLen = source.Length;
                bool goodData = false;
                int n;

                if (srcLen >= 2)
                {
                    if (source[0] == searchAfter[0])
                    {
                        source = DelphiCopy(source, 2, srcLen - 1);
                        srcLen = source.Length;
                        goodData = true;
                    }
                    else
                    {
                        n = source.IndexOf(searchAfter, StringComparison.Ordinal) + 1;
                        if (n > 0)
                        {
                            source = DelphiCopy(source, n + 1, srcLen - n);
                            srcLen = source.Length;
                            goodData = true;
                        }
                    }
                }

                if (goodData)
                {
                    n = source.IndexOf(arrestBefore, StringComparison.Ordinal) + 1;
                    if (n > 0)
                    {
                        arrestStr = DelphiCopy(source, 1, n - 1);
                        return DelphiCopy(source, n + 1, srcLen - n);
                    }
                    else
                    {
                        return searchAfter + source;
                    }
                }
                else
                {
                    n = source.IndexOf(arrestBefore, StringComparison.Ordinal) + 1;
                    if (n > 0)
                    {
                        return DelphiCopy(source, n + 1, srcLen - n);
                    }
                    else
                    {
                        return "";
                    }
                }
            }
            catch
            {
                arrestStr = "";
                return "";
            }
        }

        // ------------------------------------------------------------------
        // function GetDefColorByName (Str: string): TColor;
        // ------------------------------------------------------------------
        private struct TyNameTable
        {
            public string Name;
            public Color Value;
        }

        // HUtil32.pas: ColorNames: array[1..MAXDEFCOLOR] of TyNameTable
        private static readonly TyNameTable[] ColorNames =
        {
            new TyNameTable { Name = "BLACK",    Value = Color.Black },    // clBlack
            new TyNameTable { Name = "BROWN",    Value = Color.Maroon },   // clMaroon
            new TyNameTable { Name = "MARGENTA", Value = Color.Fuchsia },  // clFuchsia
            new TyNameTable { Name = "GREEN",    Value = Color.Green },    // clGreen
            new TyNameTable { Name = "LTGREEN",  Value = Color.Olive },    // clOlive
            new TyNameTable { Name = "BLUE",     Value = Color.Navy },     // clNavy
            new TyNameTable { Name = "LTBLUE",   Value = Color.Blue },     // clBlue
            new TyNameTable { Name = "PURPLE",   Value = Color.Purple },   // clPurple
            new TyNameTable { Name = "CYAN",     Value = Color.Teal },     // clTeal
            new TyNameTable { Name = "LTCYAN",   Value = Color.Aqua },     // clAqua
            new TyNameTable { Name = "GRAY",     Value = Color.Gray },     // clGray
            new TyNameTable { Name = "LTGRAY",   Value = Color.Silver },   // clSilver
            new TyNameTable { Name = "YELLOW",   Value = Color.Yellow },   // clYellow
            new TyNameTable { Name = "LIME",     Value = Color.Lime },     // clLime
            new TyNameTable { Name = "WHITE",    Value = Color.White },    // clWhite
            new TyNameTable { Name = "RED",      Value = Color.Red },      // clRed
        };

        public static Color GetDefColorByName(string str)
        {
            string compStr = (str ?? "").ToUpperInvariant();
            for (int cnt = 0; cnt < ColorNames.Length; cnt++)
            {
                if (compStr == ColorNames[cnt].Name)
                    return ColorNames[cnt].Value;
            }
            return Color.FromArgb(0, 0, 0);   // result := $0  (clBlack)
        }
    }
}
