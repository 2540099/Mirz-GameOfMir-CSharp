using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 卷轴 / 随机传送 / 武器修理 / 抽奖（ObjBase.pas 2971-3102, 3127-3379, 4992-5010）。
    ///
    /// UseScroll 的 Shape 5（行会回城）在 6aq 里按原文内联实现，依赖 Castle.pas 的
    /// `UserCastle.IsOurCastle` / `CastleMap` / `GetCastleStartX/Y`。
    /// </summary>
    public partial class TCreature
    {
        // ---- Big5 字面量 ----
        private static readonly string SC_NOCAN =
            Globals.Zh("无法使用");                       // 無法使用
        private static readonly string SC_WAITSEC =
            Globals.Zh("秒后 可使用."); // 秒後 可使用.
        private static readonly string SC_INVALID =
            Globals.Zh("无效。");                                     // 無效。
        private static readonly string SC_HERE_DENY =
            Globals.Zh("在这里您无法使用。");                                     // 在這裡您無法使用。
        private static readonly string SC_BLESS =
            Globals.Zh("您的武器得到了祝福。"); // 您的武器得到了祝福。
        private static readonly string SC_REPAIRPART =
            Globals.Zh("武器部分修补"); // 武器部分修補
        private static readonly string SC_REPAIRDONE =
            Globals.Zh("武器修复完成。"); // 武器修復完成。
        private static readonly string SC_LOTTOFAIL =
            Globals.Zh("下次一定会中奖的……"); // 下次一定會中獎的……

        private static string LottoPrizeMsg(int grade)
        {
            switch (grade)
            {
                case 1: return Globals.Zh("恭喜您中了头奖。");
                case 2: return Globals.Zh("恭喜您中了贰奖。");
                case 3: return Globals.Zh("恭喜您中了参奖。");
                case 4: return Globals.Zh("恭喜您中了肆奖。");
                case 5: return Globals.Zh("恭喜您中了伍奖。");
                case 6: return Globals.Zh("恭喜您中了陆奖。");
                case 7: return Globals.Zh("恭喜您中了柒奖。");
                case 8: return Globals.Zh("恭喜您中了捌奖。");
                default: return "";
            }
        }

        // ------------------------------------------------------------------
        // PKLevel（3867）
        // ------------------------------------------------------------------
        public int PKLevel() => PlayerKillingPoint / 100;

        // ------------------------------------------------------------------
        // 传送（2971-3125）
        // ------------------------------------------------------------------
        public void RandomSpaceMove(string mname, int mtype)
        {
            TEnvirnoment nenvir = Globals.GrobalEnvir.GetEnvir(mname);
            if (nenvir == null) return;

            int egdey;
            if (nenvir.MapHeight < 150)
            {
                if (nenvir.MapHeight < 30) egdey = 2;
                else egdey = 20;
            }
            else egdey = 50;

            int nx = egdey + Random(nenvir.MapWidth - egdey - 1);
            int ny = egdey + Random(nenvir.MapHeight - egdey - 1);
            SpaceMove(mname, nx, ny, mtype);
        }

        public void SpaceMove(string mname, int nx, int ny, int mtype)
        {
            bool RandomEnvXY(TEnvirnoment env, ref int nnx, ref int nny)
            {
                bool ok = false;
                int step = env.MapWidth < 80 ? 3 : 10;
                int edge;
                if (env.MapHeight < 150) edge = env.MapHeight < 50 ? 2 : 15;
                else edge = 50;

                for (int i = 0; i <= 200; i++)
                {
                    if (env.CanWalk(nnx, nny, true))
                    {
                        ok = true;
                        break;
                    }
                    else
                    {
                        if (nnx < env.MapWidth - edge - 1) nnx += step;
                        else
                        {
                            nnx = Random(env.MapWidth);
                            if (nny < env.MapHeight - edge - 1) nny += step;
                            else nny = Random(env.MapHeight);
                        }
                    }
                }
                return ok;
            }

            TEnvirnoment nenvir = Globals.GrobalEnvir.GetEnvir(mname);
            if (nenvir == null) return;

            if (Globals.ServerIndex == nenvir.Server)     // 同服务器
            {
                TEnvirnoment oldenvir = PEnvir;
                int oldx = CX, oldy = CY;
                bool success = false;

                PEnvir.DeleteFromMap(CX, CY, OS_MOVINGOBJECT, this);

                MsgTargetList.Clear();
                for (int i = 0; i < VisibleItems.Count; i++)
                    VisibleItems.Delete(i);                  // Dispose(PTVisibleItemInfo)
                VisibleItems.Clear();

                // 2003/03/18：注意原代码里没有 Inc(i)
                int j = 0;
                while (true)
                {
                    if (j >= VisibleActors.Count) break;
                    VisibleActors.Delete(j);
                }
                VisibleActors.Clear();

                PEnvir = nenvir;
                MapName.Value = nenvir.MapName;
                CX = nx;
                CY = ny;

                if (RandomEnvXY(PEnvir, ref CX, ref CY))
                {
                    PEnvir.AddToMap(CX, CY, OS_MOVINGOBJECT, this);
                    SendMsg(this, RM_CLEAROBJECTS, 0, 0, 0, 0, "");
                    SendMsg(this, RM_CHANGEMAP, 0, 0, 0, 0, MapName.Value);
                    if (mtype == 1)
                        SendRefMsg(RM_SPACEMOVE_SHOW2, Dir, CX, CY, 0, "");
                    else
                        SendRefMsg(RM_SPACEMOVE_SHOW, Dir, CX, CY, 0, "");

                    MapMoveTime = GetTickCount();
                    SpaceMoved = true;
                    success = true;
                }

                if (!success)
                {
                    PEnvir = oldenvir;
                    CX = oldx;
                    CY = oldy;
                    PEnvir.AddToMap(CX, CY, OS_MOVINGOBJECT, this);
                }
            }
            else                                          // 跨服务器
            {
                if (RandomEnvXY(nenvir, ref nx, ref ny))
                {
                    if (RaceServer == RC_USERHUMAN)
                    {
                        Disappear();
                        SpaceMoved = true;
                        var hum = (TUserHuman)this;
                        hum.ChangeMapName = nenvir.MapName;
                        hum.ChangeCX = nx;
                        hum.ChangeCY = ny;
                        hum.BoChangeServer = true;
                        hum.ChangeToServerNumber = nenvir.Server;
                        hum.EmergencyClose = true;
                        hum.SoftClosed = true;
                    }
                    else
                    {
                        KickException();
                    }
                }
            }
        }

        public void UserSpaceMove(string mname, string xstr, string ystr)
        {
            TEnvirnoment oldenvir = PEnvir;
            if (mname == "") mname = MapName.Value;

            if (xstr != "" && ystr != "")
            {
                int xx = DelphiString.StrToIntDef(xstr, 0);
                int yy = DelphiString.StrToIntDef(ystr, 0);
                SpaceMove(mname, xx, yy, 0);
            }
            else
            {
                RandomSpaceMove(mname, 0);
            }

            if (oldenvir != PEnvir)
            {
                if (RaceServer == RC_USERHUMAN)
                    ((TUserHuman)this).BoTimeRecall = false;
            }
        }

        // ------------------------------------------------------------------
        // UseScroll（3127）
        // ------------------------------------------------------------------
        public bool UseScroll(int Shape)
        {
            bool Result = false;

            switch (Shape)
            {
                case 1:   // 回城卷：回 HomeMap 原点
                    if (!BoTaiwanEventUser)
                    {
                        SendRefMsg(RM_SPACEMOVE_HIDE, 0, 0, 0, 0, "");
                        UserSpaceMove(HomeMap.Value, "", "");
                        Result = true;
                    }
                    else SysMsg(SC_NOCAN, 0);
                    break;

                case 2:   // 随机传送卷
                    if (!BoTaiwanEventUser)
                    {
                        if (!PEnvir.NoRandomMove)
                        {
                            // 攻城期间在城堡核心地图有 10 秒冷却
                            if (Globals.IsCastleUnderAttack(this) && Globals.IsCastleCoreEnvir(this, PEnvir))
                            {
                                uint now = GetTickCount();
                                if (now - LatestSpaceScrollTime > 10 * 1000)
                                {
                                    LatestSpaceScrollTime = now;
                                    SendRefMsg(RM_SPACEMOVE_HIDE, 0, 0, 0, 0, "");
                                    UserSpaceMove(MapName.Value, "", "");
                                    Result = true;
                                }
                                else
                                {
                                    SysMsg(DelphiString.IntToStr(10 - (int)((now - LatestSpaceScrollTime) / 1000)) + SC_WAITSEC, 0);
                                    Result = false;
                                }
                            }
                            else
                            {
                                SendRefMsg(RM_SPACEMOVE_HIDE, 0, 0, 0, 0, "");
                                UserSpaceMove(MapName.Value, "", "");
                                Result = true;
                            }
                        }
                    }
                    else SysMsg(SC_NOCAN, 0);
                    break;

                case 3:   // 地牢逃脱卷
                    if (!BoTaiwanEventUser)
                    {
                        SendRefMsg(RM_SPACEMOVE_HIDE, 0, 0, 0, 0, "");
                        if (PKLevel() < 2)
                            UserSpaceMove(HomeMap.Value, DelphiString.IntToStr(HomeX), DelphiString.IntToStr(HomeY));
                        else
                            UserSpaceMove(BADMANHOMEMAP, DelphiString.IntToStr(BADMANSTARTX), DelphiString.IntToStr(BADMANSTARTY));
                        Result = true;
                    }
                    else SysMsg(SC_NOCAN, 0);
                    break;

                case 4:   // 祝福油
                    if (MakeWeaponGoodLock())
                        Result = true;
                    break;

                case 5:   // 行会回城卷（ObjBase.pas 3189-3205）
                    if (!BoTaiwanEventUser)
                    {
                        if (MyGuild != null)
                        {
                            if (!BoInFreePKArea)
                            {
                                // 【原文】「not UserCastle.BoCastleUnderAttack」这一层已被注释掉
                                if (Globals.UserCastle.IsOurCastle((TGuild)MyGuild))
                                {
                                    UserSpaceMove(Globals.UserCastle.CastleMap,
                                                  DelphiString.IntToStr(Globals.UserCastle.GetCastleStartX()),
                                                  DelphiString.IntToStr(Globals.UserCastle.GetCastleStartY()));
                                }
                                else
                                    SysMsg(SC_INVALID, 0);        // 無效。
                                Result = true;
                            }
                            else
                                SysMsg(SC_HERE_DENY, 0);          // 在這裡您無法使用。
                        }
                        // 【原文】MyGuild = nil 时不发消息、Result 保持 FALSE
                    }
                    else SysMsg(SC_NOCAN, 0);
                    break;

                case 9:   // 普通修理油
                    if (RepaireWeaponNormaly())
                        Result = true;
                    break;

                case 10:  // 完美修理油
                    if (RepaireWeaponPerfect())
                        Result = true;
                    break;

                case 11:  // 抽奖券
                    if (UseLotto())
                        Result = true;
                    break;
            }

            return Result;
        }

        // ------------------------------------------------------------------
        // MakeWeaponGoodLock（3230）：祝福油
        // ------------------------------------------------------------------
        public bool MakeWeaponGoodLock()
        {
            if (UseItems[U_WEAPON].Value.Index == 0) return false;

            int difficulty = 0;
            TStdItem? pstd = Globals.GetStdItem?.Invoke(UseItems[U_WEAPON].Value.Index);
            if (pstd != null)
                difficulty = Math.Abs(HiByte(pstd.Value.DC) - LoByte(pstd.Value.DC)) / 5;

            if (Random(20) == 1)
            {
                MakeWeaponUnlock();                      // 变成诅咒
            }
            else
            {
                bool flag = false;
                if (UseItems[U_WEAPON].Value.Desc[4] > 0)
                {
                    UseItems[U_WEAPON].Value.Desc[4]--;   // 先消掉诅咒
                    SysMsg(SC_BLESS, 1);
                    flag = true;
                }
                else if (UseItems[U_WEAPON].Value.Desc[3] < 1)
                {
                    UseItems[U_WEAPON].Value.Desc[3]++;
                    SysMsg(SC_BLESS, 1);
                    flag = true;
                }
                else if (UseItems[U_WEAPON].Value.Desc[3] < 3 && Random(6 + difficulty) == 1)
                {
                    UseItems[U_WEAPON].Value.Desc[3]++;
                    SysMsg(SC_BLESS, 1);
                    flag = true;
                }
                else if (UseItems[U_WEAPON].Value.Desc[3] < 7 && Random(30 + difficulty * 5) == 1)
                {
                    UseItems[U_WEAPON].Value.Desc[3]++;
                    SysMsg(SC_BLESS, 1);
                    flag = true;
                }

                if (RaceServer == 0)
                {
                    RecalcAbilitys();
                    SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
                    SendMsg(this, RM_SUBABILITY, 0, 0, 0, 0, "");
                }
                if (!flag)
                    SysMsg(SC_INVALID, 1);
            }

            return true;
        }

        // ------------------------------------------------------------------
        // MakeWeaponUnlock（4992）：武器被诅咒
        // ------------------------------------------------------------------
        public void MakeWeaponUnlock()
        {
            if (UseItems[U_WEAPON].Value.Index == 0) return;

            if (UseItems[U_WEAPON].Value.Desc[3] > 0)
            {
                UseItems[U_WEAPON].Value.Desc[3]--;
                SysMsg(Globals.Zh("您的武器被诅咒了。"), 0); // 您的武器被詛咒了。
            }
            else if (UseItems[U_WEAPON].Value.Desc[4] < 10)
            {
                UseItems[U_WEAPON].Value.Desc[4]++;
                SysMsg(Globals.Zh("您的武器被诅咒了。"), 0);
            }

            if (RaceServer == 0)
            {
                RecalcAbilitys();
                SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
                SendMsg(this, RM_SUBABILITY, 0, 0, 0, 0, "");
            }
        }

        // ------------------------------------------------------------------
        // RepaireWeaponNormaly / RepaireWeaponPerfect（3283 / 3300）
        // ------------------------------------------------------------------
        public bool RepaireWeaponNormaly()
        {
            if (UseItems[U_WEAPON].Value.Index == 0) return false;

            int repair = Math.Min(5000, UseItems[U_WEAPON].Value.DuraMax - UseItems[U_WEAPON].Value.Dura);
            if (repair > 0)
            {
                UseItems[U_WEAPON].Value.DuraMax = unchecked((ushort)(UseItems[U_WEAPON].Value.DuraMax - (repair / 30)));
                UseItems[U_WEAPON].Value.Dura = unchecked((ushort)(UseItems[U_WEAPON].Value.Dura + repair));
                SendMsg(this, RM_DURACHANGE, U_WEAPON, UseItems[U_WEAPON].Value.Dura,
                        UseItems[U_WEAPON].Value.DuraMax, 0, "");
                SysMsg(SC_REPAIRPART, 1);
                return true;
            }
            return false;
        }

        public bool RepaireWeaponPerfect()
        {
            if (UseItems[U_WEAPON].Value.Index == 0) return false;

            UseItems[U_WEAPON].Value.Dura = UseItems[U_WEAPON].Value.DuraMax;
            SendMsg(this, RM_DURACHANGE, U_WEAPON, UseItems[U_WEAPON].Value.Dura,
                    UseItems[U_WEAPON].Value.DuraMax, 0, "");
            SysMsg(SC_REPAIRDONE, 1);
            return true;
        }

        // ------------------------------------------------------------------
        // UseLotto（3312）：抽奖券
        // 【事实】Lotto* 是 svMain.pas 的全局变量，不是 TCreature 字段。
        // ------------------------------------------------------------------
        public bool UseLotto()
        {
            int ngold = 0;
            int grade = 0;

            switch (Random(30000))
            {
                case >= 0 and <= 4999:
                    if (Globals.LottoSuccess < Globals.LottoFail)
                    {
                        ngold = 500; grade = 6; Globals.Lotto6++;
                    }
                    break;
                case >= 14000 and <= 15999:
                    if (Globals.LottoSuccess < Globals.LottoFail)
                    {
                        ngold = 1000; grade = 5; Globals.Lotto5++;
                    }
                    break;
                case >= 16000 and <= 16149:
                    if (Globals.LottoSuccess < Globals.LottoFail)
                    {
                        ngold = 10000; grade = 4; Globals.Lotto4++;
                    }
                    break;
                case >= 16150 and <= 16169:
                    if (Globals.LottoSuccess < Globals.LottoFail)
                    {
                        ngold = 100000; grade = 3; Globals.Lotto3++;
                    }
                    break;
                case >= 16170 and <= 16179:
                    if (Globals.LottoSuccess < Globals.LottoFail)
                    {
                        ngold = 200000; grade = 2; Globals.Lotto2++;
                    }
                    break;
                case 18000:
                    if (Globals.LottoSuccess < Globals.LottoFail)
                    {
                        ngold = 1000000; grade = 1; Globals.Lotto1++;
                    }
                    break;
            }

            if (ngold > 0)
            {
                Globals.LottoSuccess = Globals.LottoSuccess + ngold;
                SysMsg(LottoPrizeMsg(grade), 1);
                if (IncGold(ngold))
                    GoldChanged();
                else
                    DropGoldDown(ngold, true, null, null);
            }
            else
            {
                Globals.LottoFail = Globals.LottoFail + 500;
                SysMsg(SC_LOTTOFAIL, 0);
            }

            return true;
        }
    }
}
