using System;
using System.IO;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200.Forms
{
    /// <summary>
    /// LocalDB.pas 156-206（怪物掉落文件）、609-643（GM 名单）、1136-1199（地图任务）。
    /// </summary>
    public partial class TFrmDB
    {
        public const string MONBAGDIR = "MonItems\\";
        public const string ADMINDEFFILE = "AdminList.txt";
        public const string MAPQUESTFILE = "MapQuest.txt";

        /// <summary>
        /// LoadMonItems（156）：`Envir\MonItems\&lt;怪物名&gt;.txt`。
        /// 行格式：`概率 上限 "物品名" 数量`（前两个用 `/` 或空格分隔）。
        /// 【事实】
        ///   - 文件不存在返回 0；重载时先清空 `ilist`；
        ///   - `SelPoint := n - 1`、`MaxPoint := m`；
        ///   - `n &lt;= 0` / `m &lt;= 0` / 物品名为空 → 跳过该行；
        ///   - 返回实际加入的条数。
        /// </summary>
        public static int LoadMonItems(string monname, ref TList ilist)
        {
            int result = 0;
            string flname = Globals.EnvirDir + MONBAGDIR + monname + ".txt";
            if (!File.Exists(Compat.Ansi.RealPath(flname))) return result;

            if (ilist != null)
                ilist.Clear();

            var strlist = new TStringList();
            strlist.LoadFromFile(flname);
            for (int i = 0; i < strlist.Count; i++)
            {
                string str = strlist[i];
                if (str == "") continue;
                if (str[0] == ';') continue;

                str = GetValidStr3(str, out string data, new[] { ' ', '/', '\t' });
                int n = Str_ToInt(data, -1);
                str = GetValidStr3(str, out data, new[] { ' ', '/', '\t' });
                int m = Str_ToInt(data, -1);

                str = GetValidStrCap(str, out data, new[] { ' ', '\t' });
                if (data != "" && data[0] == '"')
                {
                    ArrestStringEx(data, "\"", "\"", out string q);
                    data = q;
                }
                string iname = data;

                str = GetValidStr3(str, out data, new[] { ' ', '\t' });
                int cnt = Str_ToInt(data, 1);

                if (n > 0 && m > 0 && iname != "")
                {
                    if (ilist == null) ilist = new TList();
                    var pmi = new TMonItemInfo
                    {
                        SelPoint = n - 1,
                        MaxPoint = m,
                        Count = cnt
                    };
                    pmi.ItemName.Value = iname;
                    ilist.Add(pmi);
                    result++;
                }
            }
            return result;
        }

        /// <summary>
        /// LoadAdminFiles（609）：`AdminList.txt`。
        /// 【事实】行首标记：`*` → UD_ADMIN、`1` → UD_SYSOP、`2` → UD_OBSERVER，
        /// 其余行忽略；名字取首词之后的剩余部分并 Trim（即整行剩余）。
        /// </summary>
        public static int LoadAdminFiles()
        {
            string flname = Globals.EnvirDir + ADMINDEFFILE;
            Globals.UserEngine.AdminList.Clear();
            if (File.Exists(Compat.Ansi.RealPath(flname)))
            {
                var strlist = new TStringList();
                strlist.LoadFromFile(flname);
                for (int i = 0; i < strlist.Count; i++)
                {
                    string str = strlist[i];
                    if (str == "") continue;
                    if (str[0] == ';') continue;

                    if (str[0] == '*')
                    {
                        str = GetValidStrCap(str, out string temp, new[] { ' ', '\t' });
                        Globals.UserEngine.AdminList.AddObject(DelphiString.Trim(str), UD_ADMIN);
                    }
                    else if (str[0] == '1')
                    {
                        str = GetValidStrCap(str, out string temp, new[] { ' ', '\t' });
                        Globals.UserEngine.AdminList.AddObject(DelphiString.Trim(str), UD_SYSOP);
                    }
                    else if (str[0] == '2')
                    {
                        str = GetValidStrCap(str, out string temp, new[] { ' ', '\t' });
                        Globals.UserEngine.AdminList.AddObject(DelphiString.Trim(str), UD_OBSERVER);
                    }
                }
            }
            return 1;
        }

        /// <summary>
        /// LoadMapQuestInfos（1136）：`MapQuest.txt`。
        /// 行格式：`地图 [设置号] 值 "怪物名" "物品名" 脚本文件 [GROUP]`。
        /// 【事实】三项校验任一失败（缺字段 / 地图不存在 / AddMapQuest 失败）都会
        /// `Result := -i` 并**立即中断**（负数返回 = 出错行下标）。
        /// </summary>
        public static int LoadMapQuestInfos()
        {
            int Result = 1;
            string flname = Globals.EnvirDir + MAPQUESTFILE;
            if (!File.Exists(Compat.Ansi.RealPath(flname))) return Result;

            var strlist = new TStringList();
            strlist.LoadFromFile(flname);
            for (int i = 0; i < strlist.Count; i++)
            {
                string str = strlist[i];
                if (str == "") continue;
                if (str[0] == ';') continue;

                str = GetValidStr3(str, out string mapstr, new[] { ' ', '\t' });
                str = GetValidStr3(str, out string constr1, new[] { ' ', '\t' });
                str = GetValidStr3(str, out string constr2, new[] { ' ', '\t' });

                str = GetValidStrCap(str, out string monname, new[] { ' ', '\t' });
                if (monname != "" && monname[0] == '"')
                {
                    ArrestStringEx(monname, "\"", "\"", out string q1);
                    monname = q1;
                }

                str = GetValidStrCap(str, out string iname, new[] { ' ', '\t' });
                if (iname != "" && iname[0] == '"')
                {
                    ArrestStringEx(iname, "\"", "\"", out string q2);
                    iname = q2;
                }

                str = GetValidStr3(str, out string qfile, new[] { ' ', '\t' });
                str = GetValidStr3(str, out string gflag, new[] { ' ', '\t' });

                if (mapstr != "" && monname != "" && qfile != "")
                {
                    var envir = Globals.GrobalEnvir.GetEnvir(mapstr);
                    if (envir != null)
                    {
                        ArrestStringEx(constr1, "[", "]", out string str1);
                        int set1 = Str_ToInt(str1, -1);
                        int val1 = Str_ToInt(constr2, 0);
                        bool enablegroup = CompareLStr(gflag, "GROUP", 2);

                        if (!envir.AddMapQuest(set1, val1, monname, iname, qfile, enablegroup))
                        {
                            Result = -i;
                            break;
                        }
                    }
                    else
                    {
                        Result = -i;
                        break;
                    }
                }
                else
                {
                    Result = -i;
                    break;
                }
            }
            return Result;
        }
    }
}
