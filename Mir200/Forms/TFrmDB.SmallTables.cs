using System;
using System.IO;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200.Forms
{
    /// <summary>
    /// LocalDB.pas 1004-1134：四张小配置表的装载。
    /// </summary>
    public partial class TFrmDB
    {
        public const string MAKEITEMFILE = "MakeItem.txt";
        public const string STARTPOINTFILE = "StartPoint.txt";
        public const string MINIMAPFILE = "MiniMap.txt";
        public const string UNBINDFILE = "UnbindList.txt";

        /// <summary>
        /// LoadMakeItemList（1004）：`MakeItem.txt`。
        /// 格式：`[成品名]` 段，段内每行 `材料名 数量`。
        /// 【事实】`MakeItemList` 的值是 `TStringList`（材料名 → 数量）；
        /// 数量解析失败默认 **1**；末尾若还有未提交的段会补提交。
        /// </summary>
        public static int LoadMakeItemList()
        {
            string flname = Globals.EnvirDir + MAKEITEMFILE;
            if (!File.Exists(Compat.Ansi.RealPath(flname))) return -1;

            var strlist = new TStringList();
            strlist.LoadFromFile(flname);
            TStringList slist = null;
            string makeitemname = "";

            for (int i = 0; i < strlist.Count; i++)
            {
                string str = DelphiString.Trim(strlist[i]);
                if (str == "") continue;
                if (str[0] == ';') continue;

                if (str[0] == '[')
                {
                    if (slist != null)
                        Globals.MakeItemList.AddObject(makeitemname, slist);
                    slist = new TStringList();
                    ArrestStringEx(str, "[", "]", out makeitemname);
                }
                else
                {
                    if (slist != null)
                    {
                        str = GetValidStr3(str, out string itemname, new[] { ' ', '\t' });
                        int count = Str_ToInt(DelphiString.Trim(str), 1);
                        slist.AddObject(itemname, count);
                    }
                }
            }
            if (slist != null)
                Globals.MakeItemList.AddObject(makeitemname, slist);

            return 1;
        }

        /// <summary>
        /// LoadStartPoints（1043）：`StartPoint.txt`，`地图 X Y`。
        /// 【事实】值用 `MakeLong(X, Y)` 打包成一个整数。
        /// </summary>
        public static int LoadStartPoints()
        {
            int result = 0;
            string flname = Globals.EnvirDir + STARTPOINTFILE;
            if (!File.Exists(Compat.Ansi.RealPath(flname))) return result;

            var strlist = new TStringList();
            strlist.LoadFromFile(flname);
            for (int i = 0; i < strlist.Count; i++)
            {
                string str = DelphiString.Trim(strlist[i]);
                if (str == "") continue;

                str = GetValidStr3(str, out string smap, new[] { ' ', '\t' });
                str = GetValidStr3(str, out string xstr, new[] { ' ', '\t' });
                str = GetValidStr3(str, out string ystr, new[] { ' ', '\t' });
                if (smap != "" && xstr != "" && ystr != "")
                {
                    Globals.StartPoints.AddObject(smap,
                        MakeLong(Str_ToInt(xstr, 0), Str_ToInt(ystr, 0)));
                    result = 1;
                }
            }
            return result;
        }

        /// <summary>
        /// LoadMiniMapInfos（1071）：`MiniMap.txt`，`地图 编号`。
        /// 【事实】行**不 Trim**；只跳过空行和 `;` 开头的行；编号 &gt; 0 才加入。
        /// </summary>
        public static int LoadMiniMapInfos()
        {
            int result = 0;
            string flname = Globals.EnvirDir + MINIMAPFILE;
            if (!File.Exists(Compat.Ansi.RealPath(flname))) return result;

            var strlist = new TStringList();
            strlist.LoadFromFile(flname);
            for (int i = 0; i < strlist.Count; i++)
            {
                string str = strlist[i];
                if (str == "") continue;
                if (str[0] == ';') continue;

                str = GetValidStr3(str, out string smap, new[] { ' ', '\t' });
                str = GetValidStr3(str, out string idxstr, new[] { ' ', '\t' });
                int index = Str_ToInt(idxstr, 0);
                if (index > 0)
                    Globals.MiniMapList.AddObject(smap, index);
            }
            return result;
        }

        /// <summary>
        /// LoadUnbindItemLists（1099）：`UnbindList.txt`，`Shape "物品名"`。
        /// 【事实】`Shape &lt;= 0` 时 `Result := -i` 并**立即中断**（负数下标，原文如此）。
        /// </summary>
        public static int LoadUnbindItemLists()
        {
            int result = 0;
            string flname = Globals.EnvirDir + UNBINDFILE;
            if (!File.Exists(Compat.Ansi.RealPath(flname))) return result;

            var strlist = new TStringList();
            strlist.LoadFromFile(flname);
            for (int i = 0; i < strlist.Count; i++)
            {
                string str = strlist[i];
                if (str == "") continue;
                if (str[0] == ';') continue;

                str = GetValidStr3(str, out string shapestr, new[] { ' ', '\t' });

                str = GetValidStrCap(str, out string itmname, new[] { ' ', '\t' });
                if (itmname != "" && itmname[0] == '"')
                {
                    ArrestStringEx(itmname, "\"", "\"", out string q);
                    itmname = q;
                }

                int shape = Str_ToInt(shapestr, 0);
                if (shape > 0)
                {
                    Globals.UnbindItemList.AddObject(itmname, shape);
                }
                else
                {
                    result = -i;   // 【原文】负数下标，随后 break
                    break;
                }
            }
            return result;
        }
    }
}
