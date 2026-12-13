using System;
using System.IO;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200.Forms
{
    /// <summary>
    /// LocalDB.pas 361-607：刷怪配置（MonGen.txt）与地图定义（MapInfo.txt）。
    /// </summary>
    public partial class TFrmDB
    {
        public const string ZENFILE = "MonGen.txt";
        public const string MAPDEFFILE = "MapInfo.txt";
        public const string MAPQUESTDIR = "MapQuest_def\\";

        /// <summary>
        /// LoadZenLists（361）：读 MonGen.txt 到 `UserEngine.MonList`。
        /// 行格式：`地图 X Y "怪物名" 范围 数量 分钟 小怪率`。
        /// 【事实】
        ///   - 行**不 Trim**，空行和 `;` 跳过；
        ///   - `ZenTime = longword(分钟 * 60 * 1000)`，为 0 的条目不加入；
        ///   - 只有 `GrobalEnvir.ServerGetEnvir(ServerIndex, 地图)` 存在的地图才会加入；
        ///   - 结尾**额外追加一个空条目**（MapName/MonName 为空、Mons 为新建列表）当哨兵。
        /// </summary>
        public static int LoadZenLists()
        {
            string flname = Globals.EnvirDir + ZENFILE;
            if (!File.Exists(Compat.Ansi.RealPath(flname))) return -1;

            var strlist = new TStringList();
            strlist.LoadFromFile(flname);
            for (int i = 0; i < strlist.Count; i++)
            {
                string str = strlist[i];
                if (str == "") continue;
                if (str[0] == ';') continue;

                var pz = new TZenInfo();

                str = GetValidStr3(str, out string data, new[] { ' ', '\t' });
                pz.MapName.Value = DelphiString.UpperCase(data);
                str = GetValidStr3(str, out data, new[] { ' ', '\t' });
                pz.X = Str_ToInt(data, 0);
                str = GetValidStr3(str, out data, new[] { ' ', '\t' });
                pz.Y = Str_ToInt(data, 0);

                str = GetValidStrCap(str, out data, new[] { ' ', '\t' });
                if (data != "" && data[0] == '"')
                {
                    ArrestStringEx(data, "\"", "\"", out string q);
                    data = q;
                }
                pz.MonName.Value = data;

                str = GetValidStr3(str, out data, new[] { ' ', '\t' });
                pz.Area = Str_ToInt(data, 0);
                str = GetValidStr3(str, out data, new[] { ' ', '\t' });
                pz.Count = Str_ToInt(data, 0);
                str = GetValidStr3(str, out data, new[] { ' ', '\t' });
                pz.ZenTime = unchecked((uint)(Str_ToInt(data, -1) * 60 * 1000));
                str = GetValidStr3(str, out data, new[] { ' ', '\t' });
                pz.SmallZenRate = Str_ToInt(data, 0);

                if (pz.MapName.Value != "" && pz.MonName.Value != "" && pz.ZenTime != 0)
                {
                    if (Globals.GrobalEnvir.ServerGetEnvir(Globals.ServerIndex, pz.MapName.Value) != null)
                    {
                        pz.StartTime = 0;
                        pz.Mons = new TList();
                        Globals.UserEngine.MonList.Add(pz);
                    }
                }
            }

            // 哨兵条目（原文注释：刷怪列表结束标记）
            var sentinel = new TZenInfo();
            sentinel.MapName.Value = "";
            sentinel.MonName.Value = "";
            sentinel.Mons = new TList();
            Globals.UserEngine.MonList.Add(sentinel);

            return 1;
        }

        /// <summary>
        /// LoadMapFiles（423）：读 MapInfo.txt，注册地图与传送点。
        /// 【事实】
        ///   - `[地图名 标题 服务器号]` 行定义地图，后面的空白分隔开关逐个生效；
        ///   - `NORECONNECT(回城图)` 缺失参数时 `Result := -11`（但不中断）；
        ///   - `AddEnvir` 返回 nil（地图文件打不开）时 `Result := -10`；
        ///   - 第二次遍历处理 `地图 X Y -> 目标图 X Y` 的传送点。
        /// </summary>
        public static int LoadMapFiles()
        {
            string flname = Globals.EnvirDir + MAPDEFFILE;
            if (!File.Exists(Compat.Ansi.RealPath(flname))) return -1;
            var strlist = new TStringList();
            strlist.LoadFromFile(flname);
            if (strlist.Count < 1) return -1;

            int Result = 1;
            string frmcap = TServerMain.MainCaptionText;

            TMerchant GetMapNpc(string mqfile)
            {
                var npc = new TMerchant();
                npc.MapName.Value = "0";
                npc.CX = 0;
                npc.CY = 0;
                npc.UserName.Value = mqfile;
                npc.NpcFace = 0;
                npc.Appearance = 0;
                npc.DefineDirectory = MAPQUESTDIR;
                npc.BoInvisible = true;
                npc.BoUseMapFileName = false;

                Globals.UserEngine.NpcList.Add(npc);
                return npc;
            }

            // ---- 第一遍：地图定义 ----
            for (int i = 0; i < strlist.Count; i++)
            {
                string str = strlist[i];
                if (str == "") continue;
                if (str[0] != '[') continue;

                int needlevel = 1;
                string map = "";
                bool law = false;
                string backmap = "";
                bool needhole = false, norecall = false, norandommove = false, nodrug = false;
                bool nopositionmove = false;
                int minemap = 0;
                TNormNpc npc = null;
                int setnum = -1, setval = -1;

                str = ArrestStringEx(str, "[", "]", out map);

                // 【原文】`maptitle := GetValidStrCap(map, map, ...)`：dest 是 map（取首词），返回值是剩余部分
                string maptitle = GetValidStrCap(map, out map, new[] { ' ', ',', '\t' });
                if (maptitle != "" && maptitle[0] == '"')
                {
                    ArrestStringEx(maptitle, "\"", "\"", out string q);
                    maptitle = q;
                }

                string servernum = DelphiString.Trim(GetValidStr3(maptitle, out maptitle, new[] { ' ', ',', '\t' }));
                int svindex = Str_ToInt(servernum, 0);

                if (map != "")
                {
                    bool fight = false, fight3 = false, dark = false, sunny = false, quiz = false, norecon = false;

                    while (true)
                    {
                        if (str == "") break;
                        str = GetValidStr3(str, out string data, new[] { ' ', ',', '\t' });
                        if (data == "") break;

                        if (DelphiString.CompareText(data, "SAFE") == 0) law = true;
                        if (DelphiString.CompareText(data, "DARK") == 0) dark = true;
                        if (DelphiString.CompareText(data, "FIGHT") == 0) fight = true;
                        if (DelphiString.CompareText(data, "FIGHT3") == 0) fight3 = true;
                        if (DelphiString.CompareText(data, "DAY") == 0) sunny = true;
                        if (DelphiString.CompareText(data, "QUIZ") == 0) quiz = true;
                        if (CompareLStr(data, "NORECONNECT", 8))
                        {
                            norecon = true;
                            ArrestStringEx(data, "(", ")", out backmap);
                            if (backmap == "") Result = -11;
                        }
                        if (CompareLStr(data, "CHECKQUEST", 10))
                        {
                            ArrestStringEx(data, "(", ")", out string tmp);
                            npc = GetMapNpc(tmp);
                        }
                        if (CompareLStr(data, "NEEDSET_ON", 10))
                        {
                            setval = 1;
                            ArrestStringEx(data, "(", ")", out string tmp);
                            setnum = Str_ToInt(tmp, -1);
                        }
                        if (CompareLStr(data, "NEEDSET_OFF", 10))
                        {
                            setval = 0;
                            ArrestStringEx(data, "(", ")", out string tmp);
                            setnum = Str_ToInt(tmp, -1);
                        }
                        if (CompareLStr(data, "NEEDHOLE", 7)) needhole = true;
                        if (CompareLStr(data, "NORECALL", 7)) norecall = true;
                        if (CompareLStr(data, "NORANDOMMOVE", 11)) norandommove = true;
                        if (CompareLStr(data, "NODRUG", 6)) nodrug = true;
                        if (CompareLStr(data, "MINE", 4)) minemap = 1;
                        if (CompareLStr(data, "MINE2", 5)) minemap = 2;
                        if (CompareLStr(data, "NOPOSITIONMOVE", 13)) nopositionmove = true;
                        if (data[0] == 'L')
                            needlevel = Str_ToInt(DelphiString.Copy(data, 2, data.Length - 1), 1);
                    }

                    var env = Globals.GrobalEnvir.AddEnvir(
                        DelphiString.UpperCase(map), maptitle, svindex, needlevel,
                        law, fight, fight3, dark, sunny, quiz, norecon, needhole,
                        norecall, norandommove, nodrug, minemap, nopositionmove,
                        backmap, npc, setnum, setval);
                    if (env == null)
                        Result = -10;
                }

                Globals.SetMainCaption("Map loading.. " + (i + 1) + "/" + strlist.Count);
                Globals.RefreshMainForm();
            }

            Globals.SetMainCaption(frmcap);

            // ---- 第二遍：传送点 ----
            for (int i = 0; i < strlist.Count; i++)
            {
                string str = strlist[i];
                if (str == "") continue;
                if (str[0] == '[' || str[0] == ';') continue;

                str = GetValidStr3(str, out string data, new[] { ' ', ',', '\t' });
                string map = data;
                str = GetValidStr3(str, out data, new[] { ' ', ',', '\t' });
                int xx = Str_ToInt(data, 0);
                str = GetValidStr3(str, out data, new[] { ' ', ',', '\t' });
                int yy = Str_ToInt(data, 0);
                str = GetValidStr3(str, out data, new[] { ' ', ',', '-', '>', '\t' });
                string entermap = data;
                str = GetValidStr3(str, out data, new[] { ' ', ',', '\t' });
                int ex = Str_ToInt(data, 0);
                str = GetValidStr3(str, out data, new[] { ' ', ',', ';', '\t' });
                int ey = Str_ToInt(data, 0);

                Globals.GrobalEnvir.AddGate(DelphiString.UpperCase(map), xx, yy, entermap, ex, ey);
            }

            return Result;
        }
    }
}
