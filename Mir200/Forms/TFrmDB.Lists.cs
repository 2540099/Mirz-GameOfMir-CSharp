using System;
using System.IO;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200.Forms
{
    /// <summary>
    /// LocalDB.pas 645-1002：地图 NPC / 商人 / 守卫的名单装载。
    ///
    /// 文件格式（空白分隔）：
    ///   Merchant.txt : 市场名 地图 X Y "NPC名" 形象 外观 [城堡管理]
    ///   Npcs.txt     : "NPC名" Race 地图 X Y 形象 外观
    ///   GuardList.txt: "名字" 地图 X,Y 方向
    /// </summary>
    public partial class TFrmDB
    {
        public const string MERCHANTFILE = "Merchant.txt";
        public const string NPCLISTFILE = "Npcs.txt";
        public const string GUARDLISTFILE = "GuardList.txt";

        /// <summary>LoadMerchants（645）：首次装载商人列表（不 PlaceInMap / Initialize）。</summary>
        public static int LoadMerchants()
        {
            string flname = Globals.EnvirDir + MERCHANTFILE;
            if (File.Exists(Compat.Ansi.RealPath(flname)))
            {
                var strlist = new TStringList();
                strlist.LoadFromFile(flname);
                for (int i = 0; i < strlist.Count; i++)
                {
                    string str = DelphiString.Trim(strlist[i]);
                    if (str == "") continue;
                    if (str[0] == ';') continue;

                    str = GetValidStr3(str, out string marketname, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string map, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string xstr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string ystr, new[] { ' ', '\t' });

                    str = GetValidStrCap(str, out string seller, new[] { ' ', '\t' });
                    if (seller != "" && seller[0] == '"')
                    {
                        ArrestStringEx(seller, "\"", "\"", out string q);
                        seller = q;
                    }

                    str = GetValidStr3(str, out string facestr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string apprstr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string castlestr, new[] { ' ', '\t' });

                    if (marketname != "" && map != "" && apprstr != "")
                    {
                        var merchant = new TMerchant
                        {
                            MarketName = marketname
                        };
                        merchant.MapName.Value = DelphiString.UpperCase(map);
                        merchant.CX = Str_ToInt(xstr, 0);
                        merchant.CY = Str_ToInt(ystr, 0);
                        merchant.UserName.Value = seller;
                        merchant.NpcFace = (byte)Str_ToInt(facestr, 0);
                        merchant.Appearance = (ushort)Str_ToInt(apprstr, 0);
                        if (Str_ToInt(castlestr, 0) != 0)
                            merchant.BoCastleManage = true;

                        Globals.UserEngine.MerchantList.Add(merchant);
                    }
                }
            }
            return 1;
        }

        /// <summary>
        /// ReloadMerchants（696）：热重载。
        /// 【事实】先把所有商人 `NpcFace := 255` 作标记；名单里同地图同坐标的复用旧对象并更新字段，
        /// 新坐标才 `Create` + `Penvir` 检查 + `Initialize`；最后把仍是 255 的标 `BoGhost` 并移除。
        /// </summary>
        public static int ReloadMerchants()
        {
            string flname = Globals.EnvirDir + MERCHANTFILE;
            if (File.Exists(Compat.Ansi.RealPath(flname)))
            {
                for (int i = 0; i < Globals.UserEngine.MerchantList.Count; i++)
                {
                    var merchant = (TMerchant)Globals.UserEngine.MerchantList[i];
                    merchant.NpcFace = 255;
                }

                var strlist = new TStringList();
                strlist.LoadFromFile(flname);
                for (int i = 0; i < strlist.Count; i++)
                {
                    string str = DelphiString.Trim(strlist[i]);
                    if (str == "") continue;
                    if (str[0] == ';') continue;

                    str = GetValidStr3(str, out string marketname, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string map, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string xstr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string ystr, new[] { ' ', '\t' });

                    str = GetValidStrCap(str, out string seller, new[] { ' ', '\t' });
                    if (seller != "" && seller[0] == '"')
                    {
                        ArrestStringEx(seller, "\"", "\"", out string q);
                        seller = q;
                    }

                    str = GetValidStr3(str, out string facestr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string apprstr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string castlestr, new[] { ' ', '\t' });

                    if (marketname != "" && map != "" && apprstr != "")
                    {
                        int xx = Str_ToInt(xstr, 0);
                        int yy = Str_ToInt(ystr, 0);
                        map = DelphiString.UpperCase(map);

                        bool newone = true;
                        for (int k = 0; k < Globals.UserEngine.MerchantList.Count; k++)
                        {
                            var merchant = (TMerchant)Globals.UserEngine.MerchantList[k];
                            if (map == merchant.MapName.Value && xx == merchant.CX && yy == merchant.CY)
                            {
                                newone = false;
                                merchant.MarketName = marketname;
                                merchant.UserName.Value = seller;
                                merchant.NpcFace = (byte)Str_ToInt(facestr, 0);
                                merchant.Appearance = (ushort)Str_ToInt(apprstr, 0);
                                if (Str_ToInt(castlestr, 0) != 0)
                                    merchant.BoCastleManage = true;
                                break;
                            }
                        }

                        if (newone)
                        {
                            var merchant = new TMerchant();
                            merchant.MapName.Value = map;
                            merchant.PEnvir = Globals.GetEnvir(merchant.MapName.Value);
                            if (merchant.PEnvir != null)
                            {
                                merchant.MarketName = marketname;
                                merchant.CX = xx;
                                merchant.CY = yy;
                                merchant.UserName.Value = seller;
                                merchant.NpcFace = (byte)Str_ToInt(facestr, 0);
                                merchant.Appearance = (ushort)Str_ToInt(apprstr, 0);
                                if (Str_ToInt(castlestr, 0) != 0)
                                    merchant.BoCastleManage = true;

                                Globals.UserEngine.MerchantList.Add(merchant);
                                merchant.Initialize();
                            }
                        }
                    }
                }

                for (int i = Globals.UserEngine.MerchantList.Count - 1; i >= 0; i--)
                {
                    var merchant = (TMerchant)Globals.UserEngine.MerchantList[i];
                    if (merchant.NpcFace == 255)
                    {
                        merchant.BoGhost = true;
                        Globals.UserEngine.MerchantList.Delete(i);
                    }
                }
            }
            return 1;
        }

        /// <summary>
        /// LoadNpcs（798）：装载 Npcs.txt。
        /// 【事实】race：0=TMerchant、1=TGuildOfficial、2=TCastleManager，其它忽略。
        /// 这里**不**调 `Initialize`（与 Reload 不同）。
        /// </summary>
        public static int LoadNpcs()
        {
            string flname = Globals.EnvirDir + NPCLISTFILE;
            if (File.Exists(Compat.Ansi.RealPath(flname)))
            {
                var strlist = new TStringList();
                strlist.LoadFromFile(flname);
                for (int i = 0; i < strlist.Count; i++)
                {
                    string str = DelphiString.Trim(strlist[i]);
                    if (str == "") continue;
                    if (str[0] == ';') continue;

                    str = GetValidStrCap(str, out string nname, new[] { ' ', '\t' });
                    if (nname != "" && nname[0] == '"')
                    {
                        ArrestStringEx(nname, "\"", "\"", out string q);
                        nname = q;
                    }

                    str = GetValidStr3(str, out string racestr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string map, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string xstr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string ystr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string facestr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string body, new[] { ' ', '\t' });

                    if (nname != "" && map != "" && body != "")
                    {
                        int race = Str_ToInt(racestr, 0);
                        TNormNpc npc = null;
                        if (race == 0) npc = new TMerchant();
                        else if (race == 1) npc = Globals.CreateGuildOfficial();
                        else if (race == 2) npc = Globals.CreateCastleManager();

                        if (npc != null)
                        {
                            npc.MapName.Value = DelphiString.UpperCase(map);
                            npc.CX = Str_ToInt(xstr, 0);
                            npc.CY = Str_ToInt(ystr, 0);
                            npc.UserName.Value = nname;
                            npc.NpcFace = (byte)Str_ToInt(facestr, 0);
                            npc.Appearance = (ushort)Str_ToInt(body, 0);

                            Globals.UserEngine.NpcList.Add(npc);
                        }
                    }
                }
            }
            return 1;
        }

        /// <summary>ReloadNpcs（856）：热重载，逻辑同 ReloadMerchants。</summary>
        public static int ReloadNpcs()
        {
            string flname = Globals.EnvirDir + NPCLISTFILE;
            if (File.Exists(Compat.Ansi.RealPath(flname)))
            {
                for (int i = 0; i < Globals.UserEngine.NpcList.Count; i++)
                    ((TNormNpc)Globals.UserEngine.NpcList[i]).NpcFace = 255;

                var strlist = new TStringList();
                strlist.LoadFromFile(flname);
                for (int i = 0; i < strlist.Count; i++)
                {
                    string str = DelphiString.Trim(strlist[i]);
                    if (str == "") continue;
                    if (str[0] == ';') continue;

                    str = GetValidStrCap(str, out string nname, new[] { ' ', '\t' });
                    if (nname != "" && nname[0] == '"')
                    {
                        ArrestStringEx(nname, "\"", "\"", out string q);
                        nname = q;
                    }

                    str = GetValidStr3(str, out string racestr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string map, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string xstr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string ystr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string facestr, new[] { ' ', '\t' });
                    str = GetValidStr3(str, out string body, new[] { ' ', '\t' });

                    if (nname != "" && map != "" && body != "")
                    {
                        int xx = Str_ToInt(xstr, 0);
                        int yy = Str_ToInt(ystr, 0);
                        map = DelphiString.UpperCase(map);

                        bool newone = true;
                        for (int k = 0; k < Globals.UserEngine.NpcList.Count; k++)
                        {
                            var npc0 = (TNormNpc)Globals.UserEngine.NpcList[k];
                            if (map == npc0.MapName.Value && xx == npc0.CX && yy == npc0.CY)
                            {
                                newone = false;
                                npc0.UserName.Value = nname;
                                npc0.NpcFace = (byte)Str_ToInt(facestr, 0);
                                npc0.Appearance = (ushort)Str_ToInt(body, 0);
                                break;
                            }
                        }

                        if (newone)
                        {
                            int race = Str_ToInt(racestr, 0);
                            TNormNpc npc = null;
                            if (race == 0) npc = new TMerchant();
                            else if (race == 1) npc = Globals.CreateGuildOfficial();
                            else if (race == 2) npc = Globals.CreateCastleManager();

                            if (npc != null)
                            {
                                npc.MapName.Value = map;
                                npc.PEnvir = Globals.GetEnvir(npc.MapName.Value);
                                if (npc.PEnvir != null)
                                {
                                    npc.CX = xx;
                                    npc.CY = yy;
                                    npc.UserName.Value = nname;
                                    npc.NpcFace = (byte)Str_ToInt(facestr, 0);
                                    npc.Appearance = (ushort)Str_ToInt(body, 0);

                                    Globals.UserEngine.NpcList.Add(npc);
                                    npc.Initialize();
                                }
                            }
                        }
                    }
                }

                for (int i = Globals.UserEngine.NpcList.Count - 1; i >= 0; i--)
                {
                    var npc = (TNormNpc)Globals.UserEngine.NpcList[i];
                    if (npc.NpcFace == 255)
                    {
                        npc.BoGhost = true;
                        Globals.UserEngine.NpcList.Delete(i);
                    }
                }
            }
            return 1;
        }

        /// <summary>
        /// LoadGuards（963）：装载 GuardList.txt。
        /// 【事实】行**不做 Trim**；分隔符依次是 `' '` / `' '` / `' ',','` / `' ',',',':'` / `' ',':'`。
        /// </summary>
        public static int LoadGuards()
        {
            string flname = Globals.EnvirDir + GUARDLISTFILE;
            if (!File.Exists(Compat.Ansi.RealPath(flname))) return -1;

            var strlist = new TStringList();
            strlist.LoadFromFile(flname);
            for (int i = 0; i < strlist.Count; i++)
            {
                string str = strlist[i];
                if (str == "") continue;
                if (str[0] == ';') continue;

                str = GetValidStrCap(str, out string mname, new[] { ' ' });
                if (mname != "" && mname[0] == '"')
                {
                    ArrestStringEx(mname, "\"", "\"", out string q);
                    mname = q;
                }

                str = GetValidStr3(str, out string map, new[] { ' ' });
                str = GetValidStr3(str, out string xstr, new[] { ' ', ',' });
                str = GetValidStr3(str, out string ystr, new[] { ' ', ',', ':' });
                str = GetValidStr3(str, out string dirstr, new[] { ' ', ':' });

                if (mname != "" && map != "" && dirstr != "")
                {
                    var cret = Globals.UserEngine.AddCreatureSysop(map,
                        Str_ToInt(xstr, 0), Str_ToInt(ystr, 0), mname);
                    if (cret != null)
                        cret.Dir = (byte)Str_ToInt(dirstr, 0);
                }
            }
            return 1;
        }
    }
}
