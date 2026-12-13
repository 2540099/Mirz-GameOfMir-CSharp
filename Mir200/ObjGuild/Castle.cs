using System;
using System.Collections.Generic;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// Castle.pas 101-105：TCastleDoor / TWallStructure 的「城堡侧」接口。
    /// ObjMon2.pas 的 TCastleDoor / TWallStructure 实现它（ObjMon/ObjMon2.cs）；
    /// 门格子上挂的不是这类对象时 `as` 返回 null，调用处跳过。
    /// 【待确认】接口拆分依据 Castle.pas 里对这些类成员的实际使用。
    /// </summary>
    public interface ICastleDoorUnit
    {
        bool BoOpenState { get; set; }
        void OpenDoor();
        void CloseDoor();
        uint StruckTime { get; }
        uint BrokenTime { get; }
        void RepairStructure();
    }

    public interface ICastleWallUnit
    {
        uint StruckTime { get; }
        uint BrokenTime { get; }
        void RepairStructure();
    }

    public interface IGuardUnit
    {
        TUserCastle Castle { get; set; }
        int OriginX { get; set; }
        int OriginY { get; set; }
        int OriginDir { get; set; }
    }

    /// <summary>Castle.pas TDefenseUnit（原文 record，含可变的 UnitObj → 用 class）。</summary>
    public class TDefenseUnit
    {
        public int X;
        public int Y;
        public string UnitName = "";
        public bool BoDoorOpen;
        public int HP;
        public TCreature UnitObj;
    }

    /// <summary>Castle.pas TAttackerInfo（PTAttackerInfo 指针语义）。</summary>
    public class TAttackerInfo
    {
        public double AttackDate;
        public string GuildName = "";
        public TGuild Guild;
    }

    /// <summary>
    /// Castle.pas 106-1047：TUserCastle（沙巴克城堡）。
    /// 地图/守卫的实体由 ObjMon2.pas 的守卫类提供，本文件只负责城堡状态与流程。
    /// </summary>
    public class TUserCastle
    {
        public const string CASTLEFILENAME = "SabukW.txt";
        public const string CASTLEATTACERS = "AttackSabukWall.txt";
        public const int CASTLEMAXGOLD = 100000000;
        public const int TODAYGOLD = 5000000;
        public const string CASTLECOREMAP = "0150";
        public const string CASTLEBASEMAP = "D701";
        public const int COREDOORX = 631;
        public const int COREDOORY = 274;
        public const int MAXARCHER = 12;
        public const int MAXGUARD = 4;

        /// <summary>【事实】源码是台湾版，ENGLISHVERSION 未定义（false）。
        /// 用 static readonly 以免编译器把 if (ENGLISHVERSION) 分支判成不可达（CS0162）。</summary>
        private static readonly bool ENGLISHVERSION = false;

        private static readonly string S_DEFAULT_CASTLENAME = Globals.Zh("伈匙亲");                    // 伈匙親（构造器默认值）
        private static readonly string S_ARCHER = Globals.Zh("弓箭手");                                // 弓箭手
        private static readonly string S_GUARD = Globals.Zh("卫士");                                             // 衛士
        private static readonly string S_GOLD = Globals.Zh("金币");                                              // 金幣
        private static readonly string S_YEAR = Globals.Zh("年");                                                          // 年
        private static readonly string S_MONTH = Globals.Zh("月");                                                         // 月
        private static readonly string S_DAY = Globals.Zh("日");                                                           // 日
        private static readonly string S_DATE_SUFFIX = Globals.Zh("日期\\ ");                           // 日期\
        private static readonly string S_DEFAULT_CASTLE = Globals.Zh("沙巴克");                        // 沙巴克
        private static readonly string S_WAR_STARTED = Globals.Zh("[沙巴克攻城战已经开始]");  // [沙巴克攻城戰已經開始]
        private static readonly string S_WAR_10MIN = Globals.Zh("[离沙巴克城攻城战结束还有十分钟]"); // [離沙巴克城攻城戰結束還有十分鐘]
        private static readonly string S_WAR_ENDED = Globals.Zh("[沙巴克攻城战已经结束]");  // [沙巴克攻城戰已經結束]
        private static readonly string S_OCCUPIED = Globals.Zh("沙巴克已被占领！！"); // 沙巴克已被佔領！！
        private static readonly string S_LOAD_FAIL = Globals.Zh("读取失败……"); // 讀取失敗……
        private static readonly string S_SAVE_ERR = Globals.Zh("存档错误……");  // 存檔錯誤……

        public TEnvirnoment CastlePEnvir;
        public TEnvirnoment CorePEnvir;
        public TEnvirnoment BasementEnvir;
        public TDoorCore CoreCastlePDoorCore;
        public string CastleMapName = "";
        public string CastleName = S_DEFAULT_CASTLENAME;
        public string OwnerGuildName = "";
        public TGuild OwnerGuild;
        public string CastleMap = "3";
        public int CastleStartX = 644;
        public int CastleStartY = 290;

        public double LatestOwnerChangeDateTime;
        public double LatestWarDateTime;
        public bool BoCastleWarChecked;
        public bool BoCastleUnderAttack;
        public bool BoCastleWarTimeOut10min;
        public uint CastleAttackStarted;
        public uint SaveCastleGoldTime;

        public TList AttackerList = new TList();      // of TAttackerInfo
        public TList RushGuildList = new TList();     // of TGuild

        public TDefenseUnit MainDoor = new TDefenseUnit();
        public TDefenseUnit LeftWall = new TDefenseUnit();
        public TDefenseUnit CenterWall = new TDefenseUnit();
        public TDefenseUnit RightWall = new TDefenseUnit();
        public TDefenseUnit[] Guards = new TDefenseUnit[MAXGUARD];
        public TDefenseUnit[] Archers = new TDefenseUnit[MAXARCHER];

        public double IncomeToday;
        public int TotalGold;
        public int TodayIncome;

        public TUserCastle()
        {
            for (int i = 0; i < MAXGUARD; i++) Guards[i] = new TDefenseUnit();
            for (int i = 0; i < MAXARCHER; i++) Archers[i] = new TDefenseUnit();
            SaveCastleGoldTime = GetTickCount();
        }

        private static void ShowMessage(string s) => Globals.MainOutMessage(s);

        public void Initialize()
        {
            LoadFromFile(CASTLEFILENAME);
            LoadAttackerList();

            // 只有拥有城堡地图的服务器才创建守卫
            if (Globals.ServerIndex != Globals.GrobalEnvir.GetServer(CastleMapName))
                return;

            CorePEnvir = Globals.GrobalEnvir.GetEnvir(CASTLECOREMAP);
            if (CorePEnvir == null)
                ShowMessage(CASTLECOREMAP + "找不到地图。");

            BasementEnvir = Globals.GrobalEnvir.GetEnvir(CASTLEBASEMAP);
            // 【原文】这里判断的仍是 CorePEnvir（照抄）
            if (CorePEnvir == null)
                ShowMessage(CASTLEBASEMAP + " - map not found !!");

            CastlePEnvir = Globals.GrobalEnvir.GetEnvir(CastleMapName);
            if (CastlePEnvir != null)
            {
                SpawnDefense(MainDoor, true);
                SpawnDefense(LeftWall, false);
                SpawnDefense(CenterWall, false);
                SpawnDefense(RightWall, false);

                for (int i = 0; i < MAXARCHER; i++)
                {
                    var d = Archers[i];
                    if (d.HP <= 0) continue;
                    d.UnitObj = Globals.UserEngine.AddCreatureSysop(CastleMapName, d.X, d.Y, d.UnitName);
                    if (d.UnitObj != null)
                    {
                        if (d.UnitObj is IGuardUnit gi)
                        {
                            gi.Castle = this;
                            gi.OriginX = d.X;
                            gi.OriginY = d.Y;
                            gi.OriginDir = 3;
                        }
                        d.UnitObj.WAbil.HP = (ushort)d.HP;
                    }
                    else
                        ShowMessage("[Error] UserCastle.Initialize Archer -> UnitObj = nil");
                }

                for (int i = 0; i < MAXGUARD; i++)
                {
                    var d = Guards[i];
                    if (d.HP <= 0) continue;
                    d.UnitObj = Globals.UserEngine.AddCreatureSysop(CastleMapName, d.X, d.Y, d.UnitName);
                    if (d.UnitObj != null)
                        d.UnitObj.WAbil.HP = (ushort)d.HP;
                    else
                        ShowMessage("[Error] UserCastle.Initialize Archer -> UnitObj = nil");
                }
            }
            else
                ShowMessage("<Critical Error> UserCastle : [Defense]->CastleMap is invalid value");

            // 顶门（核心门）
            if (CastlePEnvir != null)
            {
                for (int i = 0; i < CastlePEnvir.DoorList.Count; i++)
                {
                    var pd = (TDoorInfo)CastlePEnvir.DoorList[i];
                    if (Math.Abs(pd.DoorX - COREDOORX) <= 3 && Math.Abs(pd.DoorY - COREDOORY) <= 3)
                        CoreCastlePDoorCore = pd.PCore;
                }
            }
        }

        private void SpawnDefense(TDefenseUnit d, bool isDoor)
        {
            d.UnitObj = Globals.UserEngine.AddCreatureSysop(CastleMapName, d.X, d.Y, d.UnitName);
            if (d.UnitObj != null)
            {
                d.UnitObj.WAbil.HP = (ushort)d.HP;
                if (d.UnitObj is IGuardUnit gi) gi.Castle = this;
                if (isDoor && d.BoDoorOpen && d.UnitObj is ICastleDoorUnit cd)
                    cd.OpenDoor();
            }
            else
                ShowMessage("[Error] UserCastle.Initialize " + d.UnitName + ".UnitObj = nil");
        }

        public void SaveAll() => SaveToFile(CASTLEFILENAME);

        private void SaveAttackerList()
        {
            string flname = Globals.CastleDir + CASTLEATTACERS;
            var strlist = new TStringList();
            for (int i = 0; i < AttackerList.Count; i++)
            {
                var pa = (TAttackerInfo)AttackerList[i];
                strlist.Add(pa.GuildName + "       \"" + DateToStr(pa.AttackDate) + "\"");
            }
            try { strlist.SaveToFile(flname); }
            catch { Globals.MainOutMessage(flname + S_SAVE_ERR); }
        }

        public void LoadAttackerList()
        {
            string flname = Globals.CastleDir + CASTLEATTACERS;
            if (!System.IO.File.Exists(Compat.Ansi.RealPath(flname))) return;
            var strlist = new TStringList();
            try
            {
                strlist.LoadFromFile(flname);
                AttackerList.Clear();
                for (int i = 0; i < strlist.Count; i++)
                {
                    string adate = GetValidStr3(strlist[i], out string gname, new[] { ' ', '\t' });
                    var aguild = Globals.GuildMan.GetGuild(gname);
                    if (aguild != null)
                    {
                        var pa = new TAttackerInfo();
                        ArrestStringEx(adate, "\"", "\"", out adate);
                        try { pa.AttackDate = StrToDate(adate); }
                        catch { pa.AttackDate = Date; }
                        pa.GuildName = gname;
                        pa.Guild = aguild;
                        AttackerList.Add(pa);
                    }
                }
            }
            catch { Globals.MainOutMessage(flname + S_LOAD_FAIL); }
        }

        private void SaveToFile(string flname)
        {
            if (Globals.ServerIndex == Globals.GrobalEnvir.GetServer(CastleMapName))
            {
                var ini = new TIniFile(Globals.CastleDir + flname);
                ini.WriteString("setup", "CastleName", CastleName);
                ini.WriteString("setup", "OwnGuild", OwnerGuildName);
                ini.WriteDateTime("setup", "ChangeDate", LatestOwnerChangeDateTime);
                ini.WriteDateTime("setup", "WarDate", LatestWarDateTime);
                ini.WriteDateTime("setup", "IncomeToday", IncomeToday);
                ini.WriteInteger("setup", "TotalGold", TotalGold);
                ini.WriteInteger("setup", "TodayIncome", TodayIncome);

                if (MainDoor.UnitObj != null)
                {
                    ini.WriteBool("defense", "MainDoorOpen",
                        MainDoor.UnitObj is ICastleDoorUnit md ? md.BoOpenState : MainDoor.BoDoorOpen);
                    ini.WriteInteger("defense", "MainDoorHP", MainDoor.UnitObj.WAbil.HP);
                }

                if (LeftWall.UnitObj != null)
                    ini.WriteInteger("defense", "LeftWallHP", LeftWall.UnitObj.WAbil.HP);
                if (CenterWall.UnitObj != null)
                    ini.WriteInteger("defense", "CenterWallHP", CenterWall.UnitObj.WAbil.HP);
                if (RightWall.UnitObj != null)
                    ini.WriteInteger("defense", "RightWallHP", RightWall.UnitObj.WAbil.HP);

                for (int i = 0; i < MAXARCHER; i++)
                {
                    var d = Archers[i];
                    ini.WriteInteger("defense", "Archer_" + DelphiString.IntToStr(i + 1) + "_X", d.X);
                    ini.WriteInteger("defense", "Archer_" + DelphiString.IntToStr(i + 1) + "_Y", d.Y);
                    ini.WriteInteger("defense", "Archer_" + DelphiString.IntToStr(i + 1) + "_HP",
                        d.UnitObj != null ? d.UnitObj.WAbil.HP : 0);
                }

                for (int i = 0; i < MAXGUARD; i++)
                {
                    var d = Guards[i];
                    ini.WriteInteger("defense", "Guard_" + DelphiString.IntToStr(i + 1) + "_X", d.X);
                    ini.WriteInteger("defense", "Guard_" + DelphiString.IntToStr(i + 1) + "_Y", d.Y);
                    ini.WriteInteger("defense", "Guard_" + DelphiString.IntToStr(i + 1) + "_HP",
                        d.UnitObj != null ? d.UnitObj.WAbil.HP : d.HP);
                }
            }
        }

        private void LoadFromFile(string flname)
        {
            var ini = new TIniFile(Globals.CastleDir + flname);
            CastleName = ini.ReadString("setup", "CastleName", S_DEFAULT_CASTLE);
            OwnerGuildName = ini.ReadString("setup", "OwnGuild", "");
            LatestOwnerChangeDateTime = ini.ReadDateTime("setup", "ChangeDate", Now);
            LatestWarDateTime = ini.ReadDateTime("setup", "WarDate", Now);
            IncomeToday = ini.ReadDateTime("setup", "IncomeToday", Now);
            TotalGold = ini.ReadInteger("setup", "TotalGold", 0);
            TodayIncome = ini.ReadInteger("setup", "TodayIncome", 0);

            CastleMapName = ini.ReadString("defense", "CastleMap", "3");

            MainDoor.X = ini.ReadInteger("defense", "MainDoorX", 0);
            MainDoor.Y = ini.ReadInteger("defense", "MainDoorY", 0);
            MainDoor.UnitName = ini.ReadString("defense", "MainDoorName", "");
            MainDoor.BoDoorOpen = ini.ReadBool("defense", "MainDoorOpen", true);
            MainDoor.HP = ini.ReadInteger("defense", "MainDoorHP", 2000);
            MainDoor.UnitObj = null;

            LeftWall.X = ini.ReadInteger("defense", "LeftWallX", 0);
            LeftWall.Y = ini.ReadInteger("defense", "LeftWallY", 0);
            LeftWall.UnitName = ini.ReadString("defense", "LeftWallName", "");
            LeftWall.HP = ini.ReadInteger("defense", "LeftWallHP", 2000);
            LeftWall.UnitObj = null;

            CenterWall.X = ini.ReadInteger("defense", "CenterWallX", 0);
            CenterWall.Y = ini.ReadInteger("defense", "CenterWallY", 0);
            CenterWall.UnitName = ini.ReadString("defense", "CenterWallName", "");
            CenterWall.HP = ini.ReadInteger("defense", "CenterWallHP", 2000);
            CenterWall.UnitObj = null;

            RightWall.X = ini.ReadInteger("defense", "RightWallX", 0);
            RightWall.Y = ini.ReadInteger("defense", "RightWallY", 0);
            RightWall.UnitName = ini.ReadString("defense", "RightWallName", "");
            RightWall.HP = ini.ReadInteger("defense", "RightWallHP", 2000);
            RightWall.UnitObj = null;

            for (int i = 0; i < MAXARCHER; i++)
            {
                var d = Archers[i];
                d.X = ini.ReadInteger("defense", "Archer_" + DelphiString.IntToStr(i + 1) + "_X", 0);
                d.Y = ini.ReadInteger("defense", "Archer_" + DelphiString.IntToStr(i + 1) + "_Y", 0);
                d.HP = ini.ReadInteger("defense", "Archer_" + DelphiString.IntToStr(i + 1) + "_HP", 0);
                d.UnitName = S_ARCHER;
                d.UnitObj = null;
            }

            for (int i = 0; i < MAXGUARD; i++)
            {
                var d = Guards[i];
                d.X = ini.ReadInteger("defense", "Guard_" + DelphiString.IntToStr(i + 1) + "_X", 0);
                d.Y = ini.ReadInteger("defense", "Guard_" + DelphiString.IntToStr(i + 1) + "_Y", 0);
                d.HP = ini.ReadInteger("defense", "Guard_" + DelphiString.IntToStr(i + 1) + "_HP", 0);
                d.UnitName = S_GUARD;
                d.UnitObj = null;
            }

            OwnerGuild = Globals.GuildMan.GetGuild(OwnerGuildName);
        }

        /// <summary>每 10 分钟调用一次（Castle.pas 486）。</summary>
        public void Run()
        {
            if (Globals.ServerIndex != Globals.GrobalEnvir.GetServer(CastleMapName))
                return;

            DecodeDate(Date, out ushort ayear, out ushort amon, out ushort aday);
            DecodeDate(IncomeToday, out ushort ayear2, out ushort amon2, out ushort aday2);

            // 跨天：清空当日收入、允许再次检查攻城
            if (ayear != ayear2 || amon != amon2 || aday != aday2)
            {
                TodayIncome = 0;
                IncomeToday = Now;
                BoCastleWarChecked = false;
            }

            // 每天 20 点检查请战列表
            if (!BoCastleWarChecked && !BoCastleUnderAttack)
            {
                DecodeTime(Time, out ushort ahour, out _, out _, out _);
                if (ahour == 20)
                {
                    BoCastleWarChecked = true;
                    RushGuildList.Clear();
                    for (int i = AttackerList.Count - 1; i >= 0; i--)
                    {
                        var pa = (TAttackerInfo)AttackerList[i];
                        DecodeDate(pa.AttackDate, out ushort y2, out ushort m2, out ushort d2);
                        if (ayear == y2 && amon == m2 && aday == d2)
                        {
                            BoCastleUnderAttack = true;
                            BoCastleWarTimeOut10min = false;
                            LatestWarDateTime = Now;
                            CastleAttackStarted = GetTickCount();
                            RushGuildList.Add(pa.Guild);
                            AttackerList.Delete(i);
                        }
                    }

                    if (BoCastleUnderAttack)
                    {
                        RushGuildList.Add(OwnerGuild);   // 守方也算攻城方（原文）
                        StartCastleWar();
                        SaveAttackerList();
                        Globals.SendInterMsg(ISM_RELOADCASTLEINFO, Globals.ServerIndex, "");
                        Globals.SysMsgAll(S_WAR_STARTED);
                        Globals.SendInterMsg(ISM_SYSOPMSG, Globals.ServerIndex, S_WAR_STARTED);
                        ActivateMainDoor(true);
                    }
                }
            }

            // 清理已被销毁的守卫
            for (int i = 0; i < MAXGUARD; i++)
                if (Guards[i].UnitObj != null && Guards[i].UnitObj.BoGhost) Guards[i].UnitObj = null;
            for (int i = 0; i < MAXARCHER; i++)
                if (Archers[i].UnitObj != null && Archers[i].UnitObj.BoGhost) Archers[i].UnitObj = null;

            if (BoCastleUnderAttack)
            {
                if (LeftWall.UnitObj != null) LeftWall.UnitObj.BoStoneMode = false;
                if (CenterWall.UnitObj != null) CenterWall.UnitObj.BoStoneMode = false;
                if (RightWall.UnitObj != null) RightWall.UnitObj.BoStoneMode = false;

                if (!BoCastleWarTimeOut10min)
                {
                    if (GetTickCount() - CastleAttackStarted > (3 * 60 * 60 * 1000 - (10 * 60 * 1000)))
                    {
                        BoCastleWarTimeOut10min = true;
                        Globals.SysMsgAll(S_WAR_10MIN);
                        Globals.SendInterMsg(ISM_SYSOPMSG, Globals.ServerIndex, S_WAR_10MIN);
                    }
                }
                if (GetTickCount() - CastleAttackStarted > 3 * 60 * 60 * 1000)
                    FinishCastleWar();
            }
            else
            {
                if (LeftWall.UnitObj != null) LeftWall.UnitObj.BoStoneMode = true;
                if (CenterWall.UnitObj != null) CenterWall.UnitObj.BoStoneMode = true;
                if (RightWall.UnitObj != null) RightWall.UnitObj.BoStoneMode = true;
            }
        }

        public string GetCastleStartMap() => CastleMapName;
        public int GetCastleStartX() => CastleStartX - 4 + Random(9);
        public int GetCastleStartY() => CastleStartY - 4 + Random(9);

        public bool CanEnteranceCoreCastle(int xx, int yy, TUserHuman hum)
        {
            bool Result = IsOurCastle(hum.MyGuild as TGuild);
            if (!Result)
            {
                if (WallDeadAt(LeftWall, xx, yy) || WallDeadAt(CenterWall, xx, yy) || WallDeadAt(RightWall, xx, yy))
                    Result = true;
            }
            return Result;
        }

        private static bool WallDeadAt(TDefenseUnit d, int xx, int yy)
            => d.UnitObj != null && d.UnitObj.Death && d.UnitObj.CX == xx && d.UnitObj.CY == yy;

        public bool IsOurCastle(TGuild g) => OwnerGuild != null && OwnerGuild == g;

        public bool IsCastleMember(TUserHuman hum) => IsOurCastle(hum.MyGuild as TGuild);

        public void ActivateDefeseUnits(bool active)
        {
            if (MainDoor.UnitObj != null) MainDoor.UnitObj.HideMode = active;
            if (LeftWall.UnitObj != null) LeftWall.UnitObj.HideMode = active;
            if (CenterWall.UnitObj != null) CenterWall.UnitObj.HideMode = active;
            if (RightWall.UnitObj != null) RightWall.UnitObj.HideMode = active;
        }

        public void ActivateMainDoor(bool active)
        {
            if (MainDoor.UnitObj == null) return;
            if (MainDoor.UnitObj.Death) return;
            var door = MainDoor.UnitObj as ICastleDoorUnit;
            if (active)
            {
                if (door != null && door.BoOpenState) door.CloseDoor();
            }
            else
            {
                if (door != null && !door.BoOpenState) door.OpenDoor();
            }
        }

        /// <summary>PayTax（Castle.pas 672）：交易抽 5% 税，日上限 TODAYGOLD，总上限 CASTLEMAXGOLD。</summary>
        public void PayTax(int goodsprice)
        {
            int tax = Round(goodsprice * 0.05);
            if (TodayIncome + tax <= TODAYGOLD)
            {
                TodayIncome += tax;
            }
            else
            {
                if (TodayIncome >= TODAYGOLD)
                {
                    tax = 0;
                }
                else
                {
                    tax = TODAYGOLD - TodayIncome;
                    TodayIncome = TODAYGOLD;
                }
            }
            if (tax > 0)
            {
                if ((long)TotalGold + tax <= CASTLEMAXGOLD) TotalGold += tax;
                else TotalGold = CASTLEMAXGOLD;
            }

            if (GetTickCount() - SaveCastleGoldTime > 10 * 60 * 1000)
            {
                SaveCastleGoldTime = GetTickCount();
                Globals.AddUserLog("23\t" + "0\t" + "0\t" + "0\t" + "autosave\t" + S_GOLD + "\t" +
                                   DelphiString.IntToStr(TotalGold) + "\t" + "0\t" + "0");
            }
        }

        /// <summary>GetBackCastleGold（713）：城主从城堡金库取钱。1 成功 / -1 -2 -3。</summary>
        public int GetBackCastleGold(TUserHuman hum, int howmuch)
        {
            int Result = -1;
            if (hum.MyGuild == OwnerGuild && hum.GuildRank == 1)
            {
                if (howmuch <= TotalGold)
                {
                    if (hum.Gold + howmuch <= hum.AvailableGold)
                    {
                        TotalGold -= howmuch;
                        hum.IncGold(howmuch);
                        Globals.AddUserLog("22\t" + hum.MapName.Value + "\t" +
                                           DelphiString.IntToStr(hum.CX) + "\t" +
                                           DelphiString.IntToStr(hum.CY) + "\t" +
                                           hum.UserName.Value + "\t" + S_GOLD + "\t" +
                                           DelphiString.IntToStr(howmuch) + "\t" + "1\t" + "0");
                        hum.GoldChanged();
                        Result = 1;
                    }
                    else Result = -3;
                }
                else Result = -2;
            }
            return Result;
        }

        /// <summary>TakeInCastleGold（745）：城主向金库存钱。</summary>
        public int TakeInCastleGold(TUserHuman hum, int howmuch)
        {
            int Result = -1;
            if (hum.MyGuild == OwnerGuild && hum.GuildRank == 1)
            {
                if (howmuch <= hum.Gold)
                {
                    if ((long)howmuch + TotalGold <= CASTLEMAXGOLD)
                    {
                        hum.DecGold(howmuch);
                        TotalGold += howmuch;
                        Globals.AddUserLog("23\t" + hum.MapName.Value + "\t" +
                                           DelphiString.IntToStr(hum.CX) + "\t" +
                                           DelphiString.IntToStr(hum.CY) + "\t" +
                                           hum.UserName.Value + "\t" + S_GOLD + "\t" +
                                           DelphiString.IntToStr(howmuch) + "\t" + "0\t" + "0");
                        hum.GoldChanged();
                        Result = 1;
                    }
                    else Result = -3;
                }
                else Result = -2;
            }
            return Result;
        }

        /// <summary>RepairCastleDoor（774）：攻城期间不能修；受击/被毁 1 分钟后可修。</summary>
        public bool RepairCastleDoor()
        {
            bool Result = false;
            var d = MainDoor;
            if (d.UnitObj != null && !BoCastleUnderAttack)
            {
                if (d.UnitObj.WAbil.HP < d.UnitObj.WAbil.MaxHP)
                {
                    var door = d.UnitObj as ICastleDoorUnit;
                    if (!d.UnitObj.Death)
                    {
                        if (door != null && GetTickCount() - door.StruckTime > 1 * 60 * 1000)
                        {
                            d.UnitObj.WAbil.HP = d.UnitObj.WAbil.MaxHP;
                            door.RepairStructure();
                            Result = true;
                        }
                    }
                    else
                    {
                        if (door != null && GetTickCount() - door.BrokenTime > 1 * 60 * 1000)
                        {
                            d.UnitObj.WAbil.HP = d.UnitObj.WAbil.MaxHP;
                            d.UnitObj.Death = false;
                            door.BoOpenState = false;
                            door.RepairStructure();
                            Result = true;
                        }
                    }
                }
            }
            return Result;
        }

        /// <summary>RepairCoreCastleWall（803）：1/2/3 = 左/中/右墙。</summary>
        public int RepairCoreCastleWall(int wallnum)
        {
            int Result = 0;
            TDefenseUnit d;
            switch (wallnum)
            {
                case 1: d = LeftWall; break;
                case 2: d = CenterWall; break;
                case 3: d = RightWall; break;
                default: return 0;
            }
            var wall = d.UnitObj as ICastleWallUnit;
            if (d.UnitObj != null && wall != null && !BoCastleUnderAttack)
            {
                if (d.UnitObj.WAbil.HP < d.UnitObj.WAbil.MaxHP)
                {
                    if (!d.UnitObj.Death)
                    {
                        if (GetTickCount() - wall.StruckTime > 1 * 60 * 1000)
                        {
                            d.UnitObj.WAbil.HP = d.UnitObj.WAbil.MaxHP;
                            wall.RepairStructure();
                            Result = 1;
                        }
                    }
                    else
                    {
                        if (GetTickCount() - wall.BrokenTime > 1 * 60 * 1000)
                        {
                            d.UnitObj.WAbil.HP = d.UnitObj.WAbil.MaxHP;
                            d.UnitObj.Death = false;
                            wall.RepairStructure();
                            Result = 1;
                        }
                    }
                }
            }
            return Result;
        }

        public bool IsAttackGuild(TGuild aguild)
        {
            for (int i = 0; i < AttackerList.Count; i++)
                if (ReferenceEquals(((TAttackerInfo)AttackerList[i]).Guild, aguild)) return true;
            return false;
        }

        /// <summary>ProposeCastleWar（853）：登记请战，日期 = 今天 + 3 天。</summary>
        public bool ProposeCastleWar(TGuild aguild)
        {
            if (IsAttackGuild(aguild)) return false;
            var pa = new TAttackerInfo
            {
                AttackDate = MudUtil.CalcDay(Date, 1 + 3),
                GuildName = aguild.GuildName,
                Guild = aguild
            };
            AttackerList.Add(pa);
            SaveAttackerList();
            Globals.SendInterMsg(ISM_RELOADCASTLEINFO, Globals.ServerIndex, "");
            return true;
        }

        public string GetNextWarDateTimeStr()
        {
            string Result = "";
            if (AttackerList.Count > 0)
            {
                if (ENGLISHVERSION)
                {
                    Result = DateToStr(((TAttackerInfo)AttackerList[0]).AttackDate);
                }
                else
                {
                    DecodeDate(((TAttackerInfo)AttackerList[0]).AttackDate, out ushort y, out ushort m, out ushort d);
                    Result = DelphiString.IntToStr(y) + S_YEAR + DelphiString.IntToStr(m) + S_MONTH +
                             DelphiString.IntToStr(d) + S_DAY;
                }
            }
            return Result;
        }

        public string GetListOfWars()
        {
            string Result = "";
            ushort ayear = 0, amon = 0, aday = 0;
            int len = 0;
            for (int i = 0; i < AttackerList.Count; i++)
            {
                var pa = (TAttackerInfo)AttackerList[i];
                DecodeDate(pa.AttackDate, out ushort y, out ushort m, out ushort d);
                if (y != ayear || m != amon || d != aday)
                {
                    ayear = y; amon = m; aday = d;
                    if (Result != "") Result += "\\";
                    if (ENGLISHVERSION)
                        Result = Result + DateToStr(pa.AttackDate) + "\\";
                    else
                        Result = Result + DelphiString.IntToStr(ayear) + S_YEAR + DelphiString.IntToStr(amon) +
                                 S_MONTH + DelphiString.IntToStr(aday) + S_DATE_SUFFIX;
                    len = 0;
                }
                if (len > 40)
                {
                    Result += "\\";
                    len = 0;
                }
                string str = "\"" + pa.GuildName + "\" ";
                len += str.Length;
                Result += str;
            }
            return Result;
        }

        public void StartCastleWar()
        {
            var ulist = new TList();
            Globals.GetAreaUsers(CastlePEnvir, CastleStartX, CastleStartY, 100, ulist);
            for (int i = 0; i < ulist.Count; i++)
                ((TUserHuman)ulist[i]).UserNameChanged();
        }

        public bool IsCastleWarArea(TEnvirnoment penvir, int x, int y)
        {
            bool Result = false;
            if (ReferenceEquals(penvir, CastlePEnvir))
            {
                if (Math.Abs(CastleStartX - x) < 100 && Math.Abs(CastleStartY - y) < 100)
                    Result = true;
            }
            if (ReferenceEquals(penvir, CorePEnvir) || ReferenceEquals(penvir, BasementEnvir))
                Result = true;
            return Result;
        }

        public bool IsRushCastleGuild(TGuild aguild)
        {
            for (int i = 0; i < RushGuildList.Count; i++)
                if (ReferenceEquals(RushGuildList[i], aguild)) return true;
            return false;
        }

        public int GetRushGuildCount() => RushGuildList.Count;

        /// <summary>CheckCastleWarWinCondition（974）：开战 10 分钟后核心区只剩该行会的人。</summary>
        public bool CheckCastleWarWinCondition(TGuild aguild)
        {
            bool Result = false;
            bool flag = false;
            if (GetTickCount() - CastleAttackStarted > 10 * 60 * 1000)
            {
                var ulist = new TList();
                Globals.GetAreaUsers(CorePEnvir, 0, 0, 1000, ulist);
                flag = true;
                for (int i = 0; i < ulist.Count; i++)
                {
                    var cret = (TCreature)ulist[i];
                    if (!cret.Death && !ReferenceEquals(cret.MyGuild, aguild))
                    {
                        flag = false;
                        break;
                    }
                }
            }
            Result = flag;
            return Result;
        }

        /// <summary>ChangeCastleOwner（997）：换城主并存盘、全服公告。</summary>
        public void ChangeCastleOwner(TGuild guild)
        {
            var oldguild = OwnerGuild;
            OwnerGuild = guild;
            OwnerGuildName = guild.GuildName;
            LatestOwnerChangeDateTime = Now;
            SaveToFile(CASTLEFILENAME);

            if (oldguild != null) oldguild.MemberNameChanged();
            if (OwnerGuild != null) OwnerGuild.MemberNameChanged();

            string str = "(*) \"" + OwnerGuildName + "\"" + S_OCCUPIED;
            Globals.SysMsgAll(str);
            Globals.SendInterMsg(ISM_SYSOPMSG, Globals.ServerIndex, str);
            Globals.MainOutMessage("[沙巴克] " + OwnerGuildName + "佔領");
        }

        /// <summary>FinishCastleWar（1020）：结束攻城，非城主行会成员被送回主城。</summary>
        public void FinishCastleWar()
        {
            BoCastleUnderAttack = false;
            RushGuildList.Clear();

            var ulist = new TList();
            Globals.GetAreaUsers(CastlePEnvir, CastleStartX, CastleStartY, 100, ulist);
            for (int i = 0; i < ulist.Count; i++)
            {
                var hum = (TUserHuman)ulist[i];
                hum.BoInFreePKArea = false;
                if (!ReferenceEquals(hum.MyGuild, OwnerGuild))
                    hum.RandomSpaceMove(hum.HomeMap.Value, 0);
            }

            Globals.SysMsgAll(S_WAR_ENDED);
            Globals.SendInterMsg(ISM_SYSOPMSG, Globals.ServerIndex, S_WAR_ENDED);
        }
    }
}
