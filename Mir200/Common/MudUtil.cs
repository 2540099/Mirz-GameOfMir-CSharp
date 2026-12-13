using System;
using Mir200.Compat;
using static Mir200.Common.HUtil32;

namespace Mir200.Common
{
    /// <summary>MudUtil.TIdInfo（uid: string[20]; uname: string[30]; ridx: integer）。</summary>
    public class TIdInfo
    {
        public ShortString20 uid;
        public ShortString30 uname;
        public int ridx;
    }

    /// <summary>TQuickList：保持有序的 TStringList（不允许重复）。</summary>
    public class TQuickList : TStringList
    {
        public TQuickList()
        {
            CaseSensitive = false;   // TQuickList.Create: CaseSensitive := FALSE
        }

        public bool QAdd(string str) => QAddObject(str, null);

        public bool QAddObject(string str, object obj)
        {
            bool result = true;
            if (Count == 0)
            {
                AddObject(str, obj);
                return true;
            }

            int t, b, n, i;
            if (CaseSensitive)
            {
                if (Count == 1)
                {
                    n = string.CompareOrdinal(str, Strings(0));
                    if (n > 0) AddObject(str, obj);
                    else if (n < 0) InsertObject(0, str, obj);
                    return true;
                }
                t = 0;
                b = Count - 1;
                n = t + (b - t) / 2;
                while (true)
                {
                    if (b - t == 1)
                    {
                        n = string.CompareOrdinal(str, Strings(b));
                        if (n > 0) { InsertObject(b + 1, str, obj); break; }
                        n = string.CompareOrdinal(str, Strings(t));
                        if (n > 0) { InsertObject(t + 1, str, obj); break; }
                        if (n < 0) { InsertObject(t, str, obj); break; }
                        result = false;
                        break;
                    }
                    i = string.CompareOrdinal(str, Strings(n));
                    if (i > 0) { t = n; n = t + (b - t) / 2; }
                    else if (i < 0) { b = n; n = t + (b - t) / 2; }
                    else { result = false; break; }
                }
            }
            else
            {
                if (Count == 1)
                {
                    n = DelphiString.CompareText(str, Strings(0));
                    if (n > 0) AddObject(str, obj);
                    else if (n < 0) InsertObject(0, str, obj);
                    return true;
                }
                t = 0;
                b = Count - 1;
                n = t + (b - t) / 2;
                while (true)
                {
                    if (b - t == 1)
                    {
                        n = DelphiString.CompareText(str, Strings(b));
                        if (n > 0) { InsertObject(b + 1, str, obj); break; }
                        n = DelphiString.CompareText(str, Strings(t));
                        if (n > 0) { InsertObject(t + 1, str, obj); break; }
                        if (n < 0) { InsertObject(t, str, obj); break; }
                        result = false;
                        break;
                    }
                    i = DelphiString.CompareText(str, Strings(n));
                    if (i > 0) { t = n; n = t + (b - t) / 2; }
                    else if (i < 0) { b = n; n = t + (b - t) / 2; }
                    else { result = false; break; }
                }
            }
            return result;
        }

        /// <summary>返回下标，找不到返回 -1。</summary>
        public int FFind(string str)
        {
            if (Count == 0) return -1;

            int t, b, n, i;
            if (CaseSensitive)
            {
                if (Count == 1)
                    return string.CompareOrdinal(str, Strings(0)) == 0 ? 0 : -1;
                t = 0; b = Count - 1; n = t + (b - t) / 2;
                while (true)
                {
                    if (b - t == 1)
                    {
                        if (string.CompareOrdinal(str, Strings(b)) == 0) return b;
                        if (string.CompareOrdinal(str, Strings(t)) == 0) return t;
                        return -1;
                    }
                    i = string.CompareOrdinal(str, Strings(n));
                    if (i > 0) { t = n; n = t + (b - t) / 2; }
                    else if (i < 0) { b = n; n = t + (b - t) / 2; }
                    else return n;
                }
            }
            else
            {
                if (Count == 1)
                    return DelphiString.CompareText(str, Strings(0)) == 0 ? 0 : -1;
                t = 0; b = Count - 1; n = t + (b - t) / 2;
                while (true)
                {
                    if (b - t == 1)
                    {
                        if (DelphiString.CompareText(str, Strings(b)) == 0) return b;
                        if (DelphiString.CompareText(str, Strings(t)) == 0) return t;
                        return -1;
                    }
                    i = DelphiString.CompareText(str, Strings(n));
                    if (i > 0) { t = n; n = t + (b - t) / 2; }
                    else if (i < 0) { b = n; n = t + (b - t) / 2; }
                    else return n;
                }
            }
        }
    }

    /// <summary>TFindList：线性查找的 TStringList（大小写可选）。</summary>
    public class TFindList : TStringList
    {
        public TFindList(bool csensitive)
        {
            CaseSensitive = csensitive;
        }

        public int FFind(string str)
        {
            for (int i = 0; i < Count; i++)
            {
                if (CaseSensitive ? str == Strings(i)
                                  : DelphiString.CompareText(str, Strings(i)) == 0)
                    return i;
            }
            return -1;
        }

        public int FindObject(string str, object obj)
        {
            for (int i = 0; i < Count; i++)
            {
                if (ReferenceEquals(obj, Objects[i]))
                {
                    if (CaseSensitive ? str == Strings(i)
                                      : DelphiString.CompareText(str, Strings(i)) == 0)
                        return i;
                }
            }
            return -1;
        }
    }

    /// <summary>TQuickIdList：uid 有序、同名 uid 聚合成 TList。</summary>
    public class TQuickIdList : TStringList
    {
        public void QAdd(string uid, string uname, int idx)
        {
            var pid = new TIdInfo { ridx = idx };
            pid.uid.Value = uid;
            pid.uname.Value = uname;

            if (Count == 0)
            {
                var list0 = new TList();
                list0.Add(pid);
                AddObject(uid, list0);
                return;
            }

            int t, b, n, i, k;
            if (Count == 1)
            {
                n = string.CompareOrdinal(uid, Strings(0));
                if (n > 0)
                {
                    var l = new TList(); l.Add(pid); AddObject(uid, l);
                }
                else if (n < 0)
                {
                    var l = new TList(); l.Add(pid); InsertObject(0, uid, l);
                }
                else
                {
                    var l = (TList)Objects[0]; l.Add(pid);
                }
                return;
            }

            t = 0;
            b = Count - 1;
            n = t + (b - t) / 2;
            while (true)
            {
                if (b - t == 1)
                {
                    k = string.CompareOrdinal(uid, Strings(b));
                    if (k > 0)
                    {
                        var l = new TList(); l.Add(pid); InsertObject(b + 1, uid, l);
                        break;
                    }
                    if (string.CompareOrdinal(uid, Strings(b)) == 0)
                    {
                        var l = (TList)Objects[b]; l.Add(pid);
                    }
                    else
                    {
                        k = string.CompareOrdinal(uid, Strings(t));
                        if (k > 0)
                        {
                            var l = new TList(); l.Add(pid); InsertObject(t + 1, uid, l);
                        }
                        else if (k < 0)
                        {
                            var l = new TList(); l.Add(pid); InsertObject(t, uid, l);
                        }
                        else
                        {
                            // 【事实】原文此处用的是 Objects[k]（k 为比较结果 0），照原文保留。
                            var l = (TList)Objects[k]; l.Add(pid);
                        }
                    }
                    break;
                }
                i = string.CompareOrdinal(uid, Strings(n));
                if (i > 0) { t = n; n = t + (b - t) / 2; }
                else if (i < 0) { b = n; n = t + (b - t) / 2; }
                else
                {
                    var l = (TList)Objects[n]; l.Add(pid);
                    break;
                }
            }
        }

        public int FFind(string str, out TList findlist)
        {
            findlist = null;
            if (Count == 0) return -1;

            int t, b, n, i, rr;
            if (Count == 1)
            {
                if (string.CompareOrdinal(str, Strings(0)) == 0)
                {
                    findlist = (TList)Objects[0];
                    return 0;
                }
                return -1;
            }

            t = 0; b = Count - 1; n = t + (b - t) / 2; rr = -1;
            while (true)
            {
                if (b - t == 1)
                {
                    if (string.CompareOrdinal(str, Strings(b)) == 0) rr = b;
                    if (string.CompareOrdinal(str, Strings(t)) == 0) rr = t;
                    break;
                }
                i = string.CompareOrdinal(str, Strings(n));
                if (i > 0) { t = n; n = t + (b - t) / 2; }
                else if (i < 0) { b = n; n = t + (b - t) / 2; }
                else { rr = n; break; }
            }
            if (rr != -1) findlist = (TList)Objects[rr];
            return rr;
        }

        public void DDelete(int n, string uname)
        {
            if (n > Count - 1) return;
            var list = (TList)Objects[n];
            for (int i = 0; i < list.Count; i++)
            {
                if (uname == "" || uname == ((TIdInfo)list[i]).uname.Value)
                {
                    list.Delete(i);
                    break;
                }
            }
            if (list.Count == 0)
            {
                Delete(n);
            }
        }
    }

    /// <summary>MudUtil.pas 的 unit 级函数与全局变量。</summary>
    public static class MudUtil
    {
        public static readonly TStringList AbusiveList = new TStringList();

        public static void QuickSortStrListCase(TStringList list, int L, int R)
        {
            int I, J;
            string P;
            do
            {
                I = L;
                J = R;
                P = list[(L + R) >> 1];
                do
                {
                    while (string.CompareOrdinal(list[I], P) < 0) I++;
                    while (string.CompareOrdinal(list[J], P) > 0) J--;
                    if (I <= J)
                    {
                        list.Exchange(I, J);
                        I++;
                        J--;
                    }
                } while (I <= J);
                if (L < J) QuickSortStrListCase(list, L, J);
                L = I;
            } while (I < R);
        }

        public static void QuickSortStrListNoCase(TStringList list, int L, int R)
        {
            if (list.Count <= 0) return;
            int I, J;
            string P;
            do
            {
                I = L;
                J = R;
                P = list[(L + R) >> 1];
                do
                {
                    while (DelphiString.CompareText(list[I], P) < 0) I++;
                    while (DelphiString.CompareText(list[J], P) > 0) J--;
                    if (I <= J)
                    {
                        list.Exchange(I, J);
                        I++;
                        J--;
                    }
                } while (I <= J);
                if (L < J) QuickSortStrListNoCase(list, L, J);
                L = I;
            } while (I < R);
        }

        public static string fmStr(string str, int len)
        {
            try
            {
                string result = str + " ";
                for (int i = 1; i <= len - str.Length - 1; i++) result += " ";
                return result;
            }
            catch
            {
                return str + " ";
            }
        }

        public static string fmStr2(string str, int len)
        {
            try
            {
                if (str == "") str = ".";
                string result = str + " ";
                for (int i = 1; i <= len - str.Length - 1; i++) result += " ";
                return result;
            }
            catch
            {
                return str + " ";
            }
        }

        public static void LoadItemNameList(string flname, TStringList nmlist)
        {
            nmlist.LoadFromFile(flname);
            int i = 0;
            while (true)
            {
                if (i >= nmlist.Count) break;
                if (DelphiString.Trim(nmlist[i]) == "")
                {
                    nmlist.Delete(i);
                    continue;
                }
                i++;
            }
        }

        /// <summary>GetDistanceHour：按 30 天/月、24 小时/天折算的小时差。</summary>
        public static int GetDistanceHour(double aaday, double aatime)
        {
            DateTime od = DateTime.FromOADate(aaday);
            DateTime now = DateTime.Now;
            int result = (now.Year - od.Year) * 24 * 30 * 12 +
                         (now.Month - od.Month) * 24 * 30 +
                         (now.Day - od.Day) * 24;

            TimeSpan ot = TimeSpan.FromDays(aatime % 1.0);
            if (now.Hour >= ot.Hours) result += now.Hour - ot.Hours;
            else result += now.Hour - ot.Hours;
            return result;
        }

        public static int LeftDir(int dir)
        {
            switch (dir)
            {
                case 0: return 4;
                case 1: return 5;
                case 2: return 6;
                case 3: return 7;
                case 4: return 3;
                case 5: return 0;
                case 6: return 1;
                case 7: return 2;
                default: return 0;
            }
        }

        public static int RightDir(int dir)
        {
            switch (dir)
            {
                case 0: return 5;
                case 1: return 6;
                case 2: return 7;
                case 3: return 4;
                case 4: return 0;
                case 5: return 1;
                case 6: return 2;
                case 7: return 3;
                default: return 0;
            }
        }

        public static int GetPower(int power, int trainrate)
            => DelphiSys.Round((10 + trainrate * 0.9) * (power / 100.0));

        public static int Get5Power(int power, int trainrate)
            => DelphiSys.Round((50 + trainrate * 0.5) * (power / 100.0));

        public static bool IsValidExName(string str)
        {
            if (DelphiString.Pos("{", str) > 0) return false;
            if (DelphiString.Pos("<", str) > 0) return false;
            if (DelphiString.Pos(">", str) > 0) return false;
            return true;
        }

        public static bool IsValidUserName(string str)
        {
            if (str == "") return false;
            bool result = true;
            int len = str.Length;
            int i = 1;
            while (true)
            {
                if (i > len) break;
                byte ch = (byte)str[i - 1];
                if (ch < 48 || ch > 122)
                {
                    result = false;
                    if (ch >= 0xB0 && ch <= 0xC8)
                    {
                        i++;
                        if (i <= len)
                        {
                            byte ch2 = (byte)str[i - 1];
                            if (ch2 >= 0xA1 && ch2 <= 0xFE) result = true;
                        }
                    }
                    if (!result) break;
                }
                i++;
            }
            return result;
        }

        public static bool IsValidFileName(string str)
        {
            for (int i = 0; i < str.Length; i++)
            {
                byte ch = (byte)str[i];
                if (ch < (byte)'0' || ch == (byte)'/' || ch == (byte)'\\' || ch == (byte)':' ||
                    ch == (byte)'<' || ch == (byte)'|' || ch == (byte)'?' || ch == (byte)'>')
                    return false;
            }
            return true;
        }

        public static int CharCount(string str, char chr)
        {
            int n = 0;
            for (int i = 0; i < str.Length; i++) if (str[i] == chr) n++;
            return n;
        }

        public static bool CheckValidUserName(string uname)
        {
            bool result = true;
            byte han = 0;
            for (int i = 0; i < uname.Length; i++)
            {
                byte ch = (byte)uname[i];
                if (han == 1)
                {
                    if (ch < 0xA1) result = false;
                    han = 0;
                }
                else
                {
                    if (ch >= 0xB0 && ch <= 0xC8)
                    {
                        han = 1;
                    }
                    else if (!((ch >= (byte)'0' && ch <= (byte)'9') ||
                               (ch >= (byte)'a' && ch <= (byte)'z') ||
                               (ch >= (byte)'A' && ch <= (byte)'Z')))
                    {
                        result = false;
                    }
                }
                if (!result) break;
            }
            return result;
        }

        public static void CheckValidFormat(ref string str)
        {
            char[] a = str.ToCharArray();
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == '<' || a[i] == '>' || (a[i] == '[' && i == 0))
                    a[i] = '?';
            }
            str = new string(a);
        }

        /// <summary>【事实】原文循环条件为 i >= Count-1，最后一个元素从不检查。</summary>
        public static void CheckListValid(TStringList alist)
        {
            int i = 0;
            while (true)
            {
                if (i >= alist.Count - 1) break;
                if (DelphiString.Trim(alist[i]) == "")
                {
                    alist.Delete(i);
                    continue;
                }
                i++;
            }
        }

        /// <summary>ShortDateToDate：'99-11-30' 形式。</summary>
        public static double ShortDateToDate(string datestr)
        {
            datestr = GetValidStr3(datestr, out string str, new[] { '/', '-' });
            int year = Str_ToInt(str, 0);
            year = year >= 90 ? 1900 + year : 2000 + year;

            datestr = GetValidStr3(datestr, out str, new[] { '/', '-' });
            int mon = Str_ToInt(str, 0);
            if (mon < 1 || mon > 12) mon = 1;

            int day = Str_ToInt(datestr, 0);
            if (day < 1 || day > 31) day = 1;

            return new DateTime(year, mon, day).ToOADate();
        }

        private static readonly int[] MonthDaysTable = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

        public static double CalcDay(double day, int plus)
        {
            if (plus > 0)
            {
                plus = plus - 1;
                DateTime d = DateTime.FromOADate(day);
                int ayear = d.Year, amon = d.Month, aday = d.Day;
                while (true)
                {
                    if (aday + plus > MonthDaysTable[amon - 1])
                    {
                        plus = aday + plus - MonthDaysTable[amon - 1] - 1;
                        aday = 1;
                        if (amon <= 11) amon++;
                        else
                        {
                            amon = 1;
                            ayear++;
                        }
                    }
                    else
                    {
                        aday += plus;
                        break;
                    }
                }
                return new DateTime(ayear, amon, aday).ToOADate();
            }
            return day;
        }

        public static int GetGoldLooks(int count)
        {
            int result = 112;
            if (count >= 30) result = 113;
            if (count >= 70) result = 114;
            if (count >= 300) result = 115;
            if (count >= 1000) result = 116;
            return result;
        }

        public static int GetRandomLook(int looks, int rand)
            => looks + DelphiSys.Random(rand);

        public static bool LoadAbusiveList(string flname)
        {
            if (System.IO.File.Exists(Compat.Ansi.RealPath(flname)))
            {
                AbusiveList.LoadFromFile(flname);
                CheckListValid(AbusiveList);
                return true;
            }
            return false;
        }

        /// <summary>ChangeAbusiveText（含原始 strstr 的 DBCS 跳字节逻辑）。</summary>
        public static bool ChangeAbusiveText(ref string str)
        {
            bool result = false;
            int dlen = str.Length;

            for (int i = 0; i < AbusiveList.Count; i++)
            {
                string element = AbusiveList[i];
                int slen = element.Length;
                if (slen <= dlen)
                {
                    int pl = element.Length;
                    int dl = str.Length;
                    while (true)
                    {
                        int fptr = StrStr(element, str, pl, dl);
                        if (fptr >= 0)
                        {
                            char[] arr = str.ToCharArray();
                            string before = str;
                            for (int k = 0; k < pl && fptr + k < arr.Length; k++)
                                arr[fptr + k] = '*';
                            str = new string(arr);
                            result = true;
                            if (str == before) break;   // 【保护】避免全 '*' 词条死循环
                        }
                        else break;
                    }
                }
            }
            return result;
        }

        /// <summary>原文内嵌 strstr：返回 d 中下标，找不到 -1。</summary>
        private static int StrStr(string e, string d, int elen, int dlen)
        {
            if (elen <= 0) return -1;

            int result = -1;
            int old = elen;
            int dPos = 0, ePos = 0;
            int el;
            int dl = dlen;

            while (true)
            {
                if (dl <= 0) break;
                if (d[dPos] == e[ePos])
                {
                    int eptr = ePos;
                    result = dPos;
                    el = old;
                    while (true)
                    {
                        if (d[dPos] != e[eptr])
                        {
                            result = -1;
                            break;
                        }
                        dl--;
                        el--;
                        if (dl <= 0 || el <= 0)
                        {
                            if (el > 0) result = -1;
                            return result;
                        }
                        dPos++;
                        eptr++;
                    }
                }
                else
                {
                    if (d[dPos] >= 0xB0)
                    {
                        dPos++;
                        dl--;
                    }
                }
                dPos++;
                dl--;
            }
            return result;
        }

        /// <summary>ReplaceNewLine：把 '\n'（反斜杠+n）换成 #$0A。</summary>
        public static string ReplaceNewLine(string source)
        {
            int len = source.Length;
            if (len < 2) return source;

            string result = "";
            int i = 0;
            while (true)
            {
                if (i == len - 1) result += source[i];
                if (i >= len - 1) break;
                if (source[i] == '\\' && source[i + 1] == 'n')
                {
                    result += (char)0x0A;
                    i++;
                }
                else
                {
                    result += source[i];
                }
                i++;
            }
            return result;
        }
    }
}
