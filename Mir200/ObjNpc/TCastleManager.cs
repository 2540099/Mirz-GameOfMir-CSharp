using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjNpc.pas 207-220 / 3316-3560：TCastleManager —— 沙巴克城堡管理员。
    /// 只有城主行会成员可用：存取金币、开关城门、修理城门/城墙、雇佣卫士/弓箭手。
    /// </summary>
    public class TCastleManager : TMerchant
    {
        private static readonly string MSG_DOOR_DESTROYED =
            Globals.Zh("已被破坏");   // 已被破壞
        private static readonly string MSG_DOOR_OPEN =
            Globals.Zh("开启");                            // 開啟
        private static readonly string MSG_DOOR_CLOSED =
            Globals.Zh("关闭");                            // 關閉
        private static readonly string MSG_REPAIR_OK =
            Globals.Zh("修理完成");   // 修理完成
        private static readonly string MSG_CANT_REPAIR =
            Globals.Zh("您现在无法修理");
            // 您現在無法修理
        private static readonly string MSG_NO_FUNDS =
            Globals.Zh("城内资金不足");
            // 城內資金不足
        private static readonly string MSG_HIRE_GUARD =
            Globals.Zh("雇用卫士。");  // 雇用衛士。
        private static readonly string MSG_CANT_HIRE =
            Globals.Zh("现在无法雇用。");
            // 現在無法雇用。
        private static readonly string MSG_ALREADY_GUARD =
            Globals.Zh("那里已经有卫士了。");   // 那裡已經有衛士了。
        private static readonly string MSG_BAD_COMMAND =
            Globals.Zh("错误的命令");   // 錯誤的命令
        private static readonly string MSG_HIRE_ARCHER =
            Globals.Zh("雇用了弓箭手");  // 雇用了弓箭手
        private static readonly string MSG_NO_PERMISSION =
            Globals.Zh("您没有使用权限。");   // 您沒有使用權限。
        private static readonly string MSG_OWNER_ONLY =
            Globals.Zh("只有以下公会的领袖才能使用：");
            // 只有以下公會的領袖才能使用：
        private static readonly string MSG_NOT_ENOUGH_CASTLE_GOLD =
            Globals.Zh("该城内没有这么多金币。");   // 該城內沒有這麼多金幣。
        private static readonly string MSG_CANT_CARRY_MORE =
            Globals.Zh("您无法携带更多的东西。");   // 您無法攜帶更多的東西。
        private static readonly string MSG_NOT_ENOUGH_GOLD =
            Globals.Zh("您没有那么多金币。");   // 您沒有那麼多金幣。
        private static readonly string MSG_STORAGE_LIMIT =
            Globals.Zh("您已经达到在城内存放物品的限制了。");
            // 您已經達到在城內存放物品的限制了。

        public TCastleManager()
        {
        }

        public override void CheckNpcSayCommand(TUserHuman hum, ref string source, string tag)
        {
            base.CheckNpcSayCommand(hum, ref source, tag);

            if (tag == "$CASTLEGOLD")
                source = ChangeNpcSayTag(source, "<$CASTLEGOLD>",
                                         DelphiString.IntToStr(Globals.UserCastle.TotalGold));

            if (tag == "$TODAYINCOME")
                source = ChangeNpcSayTag(source, "<$TODAYINCOME>",
                                         DelphiString.IntToStr(Globals.UserCastle.TodayIncome));

            if (tag == "$CASTLEDOORSTATE")
            {
                string str;
                if (Globals.UserCastle.MainDoor.UnitObj is TCastleDoor door)
                {
                    if (door.Death) str = MSG_DOOR_DESTROYED;
                    else if (door.BoOpenState) str = MSG_DOOR_OPEN;
                    else str = MSG_DOOR_CLOSED;
                }
                else
                    str = MSG_DOOR_CLOSED;   // 【推断】原文假定门对象存在
                source = ChangeNpcSayTag(source, "<$CASTLEDOORSTATE>", str);
            }

            if (tag == "$REPAIRDOORGOLD")
                source = ChangeNpcSayTag(source, "<$REPAIRDOORGOLD>",
                                         DelphiString.IntToStr(CASTLEMAINDOORREPAREGOLD));
            if (tag == "$REPAIRWALLGOLD")
                source = ChangeNpcSayTag(source, "<$REPAIRWALLGOLD>",
                                         DelphiString.IntToStr(CASTLECOREWALLREPAREGOLD));
            if (tag == "$GUARDFEE")
                source = ChangeNpcSayTag(source, "<$GUARDFEE>",
                                         DelphiString.IntToStr(CASTLEGUARDEMPLOYFEE));
            if (tag == "$ARCHERFEE")
                source = ChangeNpcSayTag(source, "<$ARCHERFEE>",
                                         DelphiString.IntToStr(CASTLEARCHEREMPLOYFEE));

            // $GUARDRULE：原文空分支
        }

        private void RepaireCastlesMainDoor(TUserHuman hum)
        {
            if (Globals.UserCastle.TotalGold >= CASTLEMAINDOORREPAREGOLD)
            {
                if (Globals.UserCastle.RepairCastleDoor())
                {
                    Globals.UserCastle.TotalGold -= CASTLEMAINDOORREPAREGOLD;
                    hum.SysMsg(MSG_REPAIR_OK, 1);
                }
                else
                    hum.SysMsg(MSG_CANT_REPAIR, 0);
            }
            else
                hum.SysMsg(MSG_NO_FUNDS, 0);
        }

        private void RepaireCoreCastleWall(int wall, TUserHuman hum)
        {
            if (Globals.UserCastle.TotalGold >= CASTLECOREWALLREPAREGOLD)
            {
                int n = Globals.UserCastle.RepairCoreCastleWall(wall);
                if (n == 1)
                {
                    Globals.UserCastle.TotalGold -= CASTLECOREWALLREPAREGOLD;
                    hum.SysMsg(MSG_REPAIR_OK, 1);
                }
                else
                    hum.SysMsg(MSG_CANT_REPAIR, 0);
            }
            else
                hum.SysMsg(MSG_NO_FUNDS, 0);
        }

        private void HireCastleGuard(string numstr, TUserHuman hum)
        {
            if (Globals.UserCastle.TotalGold >= CASTLEGUARDEMPLOYFEE)
            {
                int gnum = Str_ToInt(numstr, 0) - 1;
                if (gnum >= 0 && gnum < TUserCastle.MAXGUARD)
                {
                    var unit = Globals.UserCastle.Guards[gnum];
                    if (unit.UnitObj == null)
                    {
                        if (!Globals.UserCastle.BoCastleUnderAttack)
                        {
                            unit.UnitObj = Globals.UserEngine.AddCreatureSysop(
                                Globals.UserCastle.CastleMapName, unit.X, unit.Y, unit.UnitName);
                            if (unit.UnitObj != null)
                            {
                                Globals.UserCastle.TotalGold -= CASTLEGUARDEMPLOYFEE;
                                hum.SysMsg(MSG_HIRE_GUARD, 1);
                            }
                        }
                        else
                            hum.SysMsg(MSG_CANT_HIRE, 0);
                    }
                    else
                    {
                        if (!unit.UnitObj.Death)
                            hum.SysMsg(MSG_ALREADY_GUARD, 0);
                        else
                            hum.SysMsg(MSG_CANT_HIRE, 0);
                    }
                }
                else
                    hum.SysMsg(MSG_BAD_COMMAND, 0);
            }
            else
                hum.SysMsg(MSG_NO_FUNDS, 0);
        }

        private void HireCastleArcher(string numstr, TUserHuman hum)
        {
            if (Globals.UserCastle.TotalGold >= CASTLEARCHEREMPLOYFEE)
            {
                int gnum = Str_ToInt(numstr, 0) - 1;
                if (gnum >= 0 && gnum < TUserCastle.MAXARCHER)
                {
                    var unit = Globals.UserCastle.Archers[gnum];
                    if (unit.UnitObj == null)
                    {
                        if (!Globals.UserCastle.BoCastleUnderAttack)
                        {
                            unit.UnitObj = Globals.UserEngine.AddCreatureSysop(
                                Globals.UserCastle.CastleMapName, unit.X, unit.Y, unit.UnitName);
                            if (unit.UnitObj != null)
                            {
                                Globals.UserCastle.TotalGold -= CASTLEARCHEREMPLOYFEE;
                                if (unit.UnitObj is TGuardUnit guard)
                                {
                                    guard.Castle = Globals.UserCastle;
                                    guard.OriginX = unit.X;
                                    guard.OriginY = unit.Y;
                                    guard.OriginDir = 3;
                                }
                                hum.SysMsg(MSG_HIRE_ARCHER, 1);
                            }
                        }
                        else
                            hum.SysMsg(MSG_CANT_HIRE, 0);
                    }
                    else
                    {
                        if (!unit.UnitObj.Death)
                            hum.SysMsg(MSG_ALREADY_GUARD, 0);
                        else
                            hum.SysMsg(MSG_CANT_HIRE, 0);
                    }
                }
                else
                    hum.SysMsg(MSG_BAD_COMMAND, 0);
            }
            else
                hum.SysMsg(MSG_NO_FUNDS, 0);
        }

        public override void UserCall(TCreature caller)
        {
            if (Globals.UserCastle.IsOurCastle(caller.MyGuild as TGuild))
                base.UserCall(caller);
        }

        public override void UserSelect(TCreature whocret, string selstr)
        {
            try
            {
                if (selstr != "" && selstr[0] == '@')
                {
                    string body = GetValidStr3(selstr, out string sel, new[] { '\r' });
                    string rmsg = "";
                    while (true)
                    {
                        whocret.LatestNpcCmd = selstr;
                        NpcSayTitle(whocret, sel);

                        if (Globals.UserCastle.IsOurCastle(whocret.MyGuild as TGuild) &&
                            whocret.IsGuildMaster())
                        {
                            var hum = (TUserHuman)whocret;

                            if (DelphiString.CompareText(sel, "@@withdrawal") == 0)
                            {
                                switch (Globals.UserCastle.GetBackCastleGold(hum, Math.Abs(Str_ToInt(body, 0))))
                                {
                                    case -1: rmsg = Globals.UserCastle.OwnerGuildName + MSG_OWNER_ONLY; break;
                                    case -2: rmsg = MSG_NOT_ENOUGH_CASTLE_GOLD; break;
                                    case -3: rmsg = MSG_CANT_CARRY_MORE; break;
                                    case 1: UserSelect(whocret, "@main"); break;
                                }
                                whocret.SendMsg(this, RM_MENU_OK, 0, ObjectId, 0, 0, rmsg);
                                break;
                            }
                            if (DelphiString.CompareText(sel, "@@receipts") == 0)
                            {
                                switch (Globals.UserCastle.TakeInCastleGold(hum, Math.Abs(Str_ToInt(body, 0))))
                                {
                                    case -1: rmsg = Globals.UserCastle.OwnerGuildName + MSG_OWNER_ONLY; break;
                                    case -2: rmsg = MSG_NOT_ENOUGH_GOLD; break;
                                    case -3: rmsg = MSG_STORAGE_LIMIT; break;
                                    case 1: UserSelect(whocret, "@main"); break;
                                }
                                whocret.SendMsg(this, RM_MENU_OK, 0, ObjectId, 0, 0, rmsg);
                                break;
                            }
                            if (DelphiString.CompareText(sel, "@openmaindoor") == 0)
                            {
                                Globals.UserCastle.ActivateMainDoor(false);
                                break;
                            }
                            if (DelphiString.CompareText(sel, "@closemaindoor") == 0)
                            {
                                Globals.UserCastle.ActivateMainDoor(true);
                                break;
                            }
                            if (DelphiString.CompareText(sel, "@repairdoornow") == 0)
                            {
                                RepaireCastlesMainDoor(hum);
                                UserSelect(whocret, "@main");
                                break;
                            }
                            if (DelphiString.CompareText(sel, "@repairwallnow1") == 0)
                            {
                                RepaireCoreCastleWall(1, hum);
                                UserSelect(whocret, "@main");
                                break;
                            }
                            if (DelphiString.CompareText(sel, "@repairwallnow2") == 0)
                            {
                                RepaireCoreCastleWall(2, hum);
                                UserSelect(whocret, "@main");
                                break;
                            }
                            if (DelphiString.CompareText(sel, "@repairwallnow3") == 0)
                            {
                                RepaireCoreCastleWall(3, hum);
                                UserSelect(whocret, "@main");
                                break;
                            }

                            if (CompareLStr(sel, "@hireguardnow", 13))
                            {
                                HireCastleGuard(sel.Length >= 13 ? sel.Substring(13) : "", hum);
                                UserSelect(whocret, "@hireguards");
                            }

                            if (CompareLStr(sel, "@hirearchernow", 14))
                            {
                                HireCastleArcher(sel.Length >= 14 ? sel.Substring(14) : "", hum);
                                whocret.SendMsg(this, RM_MENU_OK, 0, ObjectId, 0, 0, "");
                            }

                            if (DelphiString.CompareText(sel, "@exit") == 0)
                            {
                                whocret.SendMsg(this, RM_MERCHANTDLGCLOSE, 0, ObjectId, 0, 0, "");
                                break;
                            }
                        }
                        else
                            whocret.SendMsg(this, RM_MENU_OK, 0, ObjectId, 0, 0, MSG_NO_PERMISSION);

                        break;
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TMerchant.UserSelect... ");
            }
        }
    }
}
