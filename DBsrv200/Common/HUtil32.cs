using System;
using System.Collections.Generic;
using System.Text;

namespace DBServer.Common
{
    /// <summary>
    /// HUtil32.pas — 工具函数
    /// </summary>
    public static class HUtil32
    {
        public static int Lobyte(int w) => w & 0xFF;
        public static int Hibyte(int w) => (w >> 8) & 0xFF;

        public static int Str_ToInt(string s, int def)
        {
            if (int.TryParse(s, out int v)) return v;
            return def;
        }

        public static string GetValidStr3(string s, out string data, char[] separators)
        {
            data = "";
            int p = -1;
            for (int i = 0; i < s.Length; i++)
            {
                if (Array.IndexOf(separators, s[i]) >= 0) { p = i; break; }
            }
            if (p < 0) { data = s; return ""; }
            data = s.Substring(0, p);
            return s.Substring(p + 1);
        }

        public static bool CompareLStr(string s1, string s2, int len)
        {
            if (s1 == null || s2 == null) return false;
            int n = Math.Min(len, Math.Min(s1.Length, s2.Length));
            return string.Compare(s1, 0, s2, 0, n, true) == 0;
        }

        // 对齐台湾 HUtil32.pas:1223 CompareBackLStr —— 从结尾往前比较 compn 个字符（不区分大小写）
        public static bool CompareBackLStr(string src, string targ, int compn)
        {
            if (src == null || targ == null) return false;
            if (compn <= 0) return false;
            if (src.Length < compn || targ.Length < compn) return false;
            int slen = src.Length, tlen = targ.Length;
            for (int i = 0; i < compn; i++)
            {
                if (char.ToUpperInvariant(src[slen - 1 - i]) != char.ToUpperInvariant(targ[tlen - 1 - i]))
                    return false;
            }
            return true;
        }

        public static double PackDateTime(DateTime dt)
        {
            return dt.ToOADate();
        }

        public static DateTime SolveDouble(double d)
        {
            try { return DateTime.FromOADate(d); }
            catch { return DateTime.Now; }
        }

        public static int MakeLong(int low, int high) => (high << 16) | (low & 0xFFFF);

        public static void QuickSortStrListNoCase(List<string> list, int left, int right)
        {
            if (left >= right) return;
            string pivot = list[(left + right) / 2];
            int i = left, j = right;
            while (i <= j)
            {
                while (string.Compare(list[i], pivot, true) < 0) i++;
                while (string.Compare(list[j], pivot, true) > 0) j--;
                if (i <= j) { var t = list[i]; list[i] = list[j]; list[j] = t; i++; j--; }
            }
            if (left < j) QuickSortStrListNoCase(list, left, j);
            if (i < right) QuickSortStrListNoCase(list, i, right);
        }

        public static int CalcDay(DateTime d1, DateTime d2)
        {
            return (int)(d2 - d1).TotalDays;
        }

        public static bool IsObservedChar(char ch)
        {
            return ch >= 0x20 && ch < 0x7F || ch >= 0x80;
        }
    }
}
