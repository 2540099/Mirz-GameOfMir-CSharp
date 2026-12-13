using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 玩家每 tick 的指令层（ObjBase.pas 11789-13038）与移动校验（8955-9071, 13105）。
    ///
    /// 【事实】Operate 由 UsrEngn.ProcessHumans 每个 tick 调用一次，顺序是
    ///   hum.Run（父类主循环） → hum.Operate（本方法）。
    /// Operate 的结构：
    ///   ① 前言：交易校验、帐号到期、烈火时限、回城时限、每 3 秒/1 秒/500ms 定时任务
    ///   ② while GetMsg 取本 tick 的消息，按 CM_*（客户端指令）和 RM_*（需要组包给客户端）分派
    ///
    /// 本轮只移植到 **CM_ 组 1**（移动/攻击/说话/丢弃/拾取）。
    /// 其余 CM_* 与全部 RM_* 分支显式抛 NotPorted，不会静默丢弃指令。
    /// </summary>
    public partial class TUserHuman
    {
        // ---- Big5 字面量 ----
        private static readonly string OP_EXPIRED =
            Globals.Zh("您的帐号已到期。"); // 您的帳號已到期。
        private static readonly string OP_DISCONNECT =
            Globals.Zh("中断连线");                                                 // 中斷連線
        private static readonly string OP_FIREGONE =
            Globals.Zh("精神火焰消失。");             // 精神火焰消失。
        private static readonly string OP_IS =
            Globals.Zh("是");                                                                                     // 是
        private static readonly string OP_HEREPOS =
            Globals.Zh("：此人目前位于该地点。");                                                             // ：此人目前位於該地點。

        // ------------------------------------------------------------------
        // CheckHomePos（13105）
        // ------------------------------------------------------------------
        public void CheckHomePos()
        {
            for (int i = 0; i < Globals.StartPoints.Count; i++)
            {
                if (PEnvir.MapName == Globals.StartPoints[i])
                {
                    int packed = Globals.StartPoints.Objects[i] is int v ? v : 0;
                    int sx = LoWord(packed);
                    int sy = HiWord(packed);
                    if (Math.Abs(CX - sx) < 50 && Math.Abs(CY - sy) < 50)
                    {
                        HomeMap.Value = Globals.StartPoints[i];
                        HomeX = sx;
                        HomeY = sy;
                    }
                }
            }

            if (PKLevel() >= 2)      // 红名回 BADMANHOME
            {
                HomeMap.Value = BADMANHOMEMAP;
                HomeX = BADMANSTARTX;
                HomeY = BADMANSTARTY;
            }
        }

        // ------------------------------------------------------------------
        // TurnXY（8955）
        // ------------------------------------------------------------------
        public bool TurnXY(int x, int y, int dir)
        {
            if (x == CX && y == CY)
            {
                Dir = (byte)dir;
                if (Walk(RM_TURN))
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // WalkXY（8966）
        // ------------------------------------------------------------------
        public bool WalkXY(int x, int y)
        {
            bool Result = false;

            // 走路加速检测
            if (GetTickCount() - LatestWalkTime < 600)
            {
                WalkTimeOverCount++;
                WalkTimeOverSum++;
            }
            else
            {
                WalkTimeOverCount = 0;
                if (WalkTimeOverSum > 0) WalkTimeOverSum--;
            }
            LatestWalkTime = GetTickCount();

            if (WalkTimeOverCount < 4 && WalkTimeOverSum < 6)
            {
                SpaceMoved = false;
                int oldx = CX;
                int oldy = CY;
                int ndir = Globals.GetNextDirection(CX, CY, x, y);

                bool allowdup = true;

                if (WalkTo(ndir, allowdup))
                {
                    if (SpaceMoved || (CX == x && CY == y))
                        Result = true;
                    HealthTick = HealthTick - 10;
                }
                else
                {
                    WalkTimeOverCount = 0;
                    WalkTimeOverSum = 0;
                }
            }
            else
            {
                SpeedHackTimerOverCount++;
                if (SpeedHackTimerOverCount > 8)
                    EmergencyClose = true;
                Globals.OnSpeedHackDetected?.Invoke(this, "11002-Walk");
            }

            return Result;
        }

        // ------------------------------------------------------------------
        // RunXY（9017）
        // ------------------------------------------------------------------
        public bool RunXY(int x, int y)
        {
            bool Result = false;

            if (GetTickCount() - LatestWalkTime < 600)
            {
                WalkTimeOverCount++;
                WalkTimeOverSum++;
            }
            else
            {
                WalkTimeOverCount = 0;
                if (WalkTimeOverSum > 0) WalkTimeOverSum--;
            }
            LatestWalkTime = GetTickCount();

            if (WalkTimeOverCount < 4 && WalkTimeOverSum < 6)
            {
                SpaceMoved = false;
                int ndir = Globals.GetNextDirection(CX, CY, x, y);

                bool allowdup = true;
                if (Globals.IsCastleUnderAttack(this))
                {
                    if (BoInFreePKArea)
                        allowdup = false;
                }

                if (RunTo(ndir, allowdup))
                {
                    if (BoFixedHideMode)
                    {
                        if (BoHumHideMode)
                            StatusArr[STATE_TRANSPARENT] = 1;
                    }
                    if (SpaceMoved || (CX == x && CY == y))
                        Result = true;

                    HealthTick = HealthTick - 60;
                    SpellTick = SpellTick - 10;
                    SpellTick = Math.Max(0, SpellTick);
                    PerHealth--;
                    PerSpell--;
                }
                else
                {
                    WalkTimeOverCount = 0;
                    WalkTimeOverSum = 0;
                }
            }
            else
            {
                SpeedHackTimerOverCount++;
                if (SpeedHackTimerOverCount > 8)
                    EmergencyClose = true;
                Globals.OnSpeedHackDetected?.Invoke(this, "11002-Run");
            }

            return Result;
        }

        // ------------------------------------------------------------------
        // Operate（11789）
        // ------------------------------------------------------------------
        public void Operate()
        {
            try
            {
                if (BoDealing)
                {
                    if (!ReferenceEquals(GetFrontCret(), DealCret) ||
                        ReferenceEquals(DealCret, this) || DealCret == null)
                        BrokeDeal();
                }

                if (BoAccountExpired)
                {
                    SysMsg(OP_EXPIRED, 0);
                    SysMsg(OP_DISCONNECT, 0);
                    EmergencyClose = true;
                    BoAccountExpired = false;
                }

                if (BoAllowFireHit)
                {
                    if (GetTickCount() - LatestFireHitTime > 20 * 1000)
                    {
                        BoAllowFireHit = false;
                        SysMsg(OP_FIREGONE, 0);
                        SendSocket(null, "+UFIR");

                        if (Globals.BoGetGetNeedNotice)
                            if (GetTickCount() - Globals.GetGetNoticeTime > 2u * 60 * 60 * 1000)
                                GetGetNotices();
                    }
                }

                if (BoTimeRecall)
                {
                    if (GetTickCount() > TimeRecallEnd)
                    {
                        BoTimeRecall = false;
                        SpaceMove(TimeRecallMap, TimeRecallX, TimeRecallY, 0);
                    }
                }

                if (GetTickCount() - operatetime_30sec > 20 * 1000)
                {
                    operatetime_30sec = GetTickCount();

                    if (BoTaiwanEventUser)
                    {
                        Globals.CryCry?.Invoke(RM_CRY, PEnvir, CX, CY, 1000,
                            UserName.Value + OP_IS + DelphiString.IntToStr(CX) + ":" +
                            DelphiString.IntToStr(CY) + OP_HEREPOS + " (" + TaiwanEventItemName + ")");
                    }
                }

                if (GetTickCount() - operatetime > 3000)
                {
                    operatetime = GetTickCount();

                    CheckHomePos();

                    // 同格重叠检测
                    int n = PEnvir.GetDupCount(CX, CY);
                    if (n >= 2)
                    {
                        if (!BoDuplication)
                        {
                            BoDuplication = true;
                            DupStartTime = GetTickCount();
                        }
                    }
                    else
                    {
                        BoDuplication = false;
                    }

                    if ((n >= 3 && GetTickCount() - DupStartTime > 3000) ||
                        (n == 2 && GetTickCount() - DupStartTime > 10000))
                    {
                        if (GetTickCount() - DupStartTime < 20000)
                            CharPushed(Random(8), 1);
                    }
                }

                // 攻城区域标记（Castle.pas）
                if (Globals.IsCastleUnderAttack(this))
                    BoInFreePKArea = Globals.IsCastleWarArea(this, PEnvir);

                if (GetTickCount() - operatetime_sec > 1000)
                {
                    operatetime_sec = GetTickCount();

                    // 夜间半价时段写连接日志
                    DateTime now = Globals.GetNow();
                    if (Globals.DiscountForNightTime)
                    {
                        if ((now.Hour == Globals.HalfFeeStart || now.Hour == Globals.HalfFeeEnd) &&
                            now.Minute == 0 && now.Second <= 30)
                        {
                            if (GetTickCount() - LoginTime > 60 * 1000)
                            {
                                Globals.WriteConLog?.Invoke(this);
                                LoginTime = GetTickCount();
                                LoginDateTime = now.ToOADate();     // Delphi TDateTime
                            }
                        }
                    }

                    // 行会战安全区颜色
                    Globals.GuildWarSafeZoneTick?.Invoke(this);

                    // 城堡归属判定（Castle.pas 全权处理）
                    if (Globals.IsCastleUnderAttack(this))
                        Globals.CastleOperateTick?.Invoke(this);
                    else
                        BoInFreePKArea = false;

                    if (AreaStateOrNameChanged)
                    {
                        AreaStateOrNameChanged = false;
                        SendAreaState();
                        UserNameChanged();
                    }

                    // 队伍/奴隶坐标同步
                    if (GroupOwner != null)
                    {
                        for (int i = 0; i < GroupOwner.GroupMembers.Count; i++)
                        {
                            var cret = (TCreature)GroupOwner.GroupMembers.Objects[i];
                            if (cret == null) continue;
                            if (cret.MapName.Value == MapName.Value)
                            {
                                cret.SendMsg(this, RM_GROUPPOS, Dir, CX, CY, RaceServer, "");
                                cret.SendMsg(this, RM_HEALTHSPELLCHANGED, 0, 0, 0, 0, "");
                            }
                        }
                    }
                    if (SlaveList.Count >= 1)
                    {
                        for (int i = 0; i < SlaveList.Count; i++)
                        {
                            var cret = (TCreature)SlaveList[i];
                            if (cret != null && cret.MapName.Value == MapName.Value)
                            {
                                SendMsg(cret, RM_GROUPPOS, cret.Dir, cret.CX, cret.CY, cret.RaceServer, "");
                                SendMsg(cret, RM_HEALTHSPELLCHANGED, 0, 0, 0, 0, "");
                            }
                        }
                    }
                }

                if (GetTickCount() - operatetime_500m >= 500)
                {
                    operatetime_500m = GetTickCount();

                    // 台湾活动物品丢失后清除标记
                    if (BoTaiwanEventUser)
                    {
                        bool flag = false;
                        for (int i = 0; i < ItemList.Count; i++)
                        {
                            TStdItem? ps = Globals.GetStdItem?.Invoke(((TUserItemRef)ItemList[i]).Value.Index);
                            if (ps != null && ps.Value.StdMode == TAIWANEVENTITEM)
                                flag = true;
                        }
                        if (!flag)
                        {
                            TaiwanEventItemName = "";
                            BoTaiwanEventUser = false;
                            StatusArr[STATE_BLUECHAR] = 1;
                            Light = GetMyLight();
                            SendRefMsg(RM_CHANGELIGHT, 0, 0, 0, 0, "");
                            CharStatus = GetCharStatus();
                            CharStatusChanged();
                            UserNameChanged();
                        }
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TUserHuman.Operate 1");
            }

            // ---- 客户端指令 ----
            try
            {
                while (GetMsg(out TMessageInfo msg))
                {
                    Globals.MainOutMessage?.Invoke("[DBG] Operate got ident=" + msg.Ident + " w=" + msg.wParam + " p1=" + msg.lParam1 + " p2=" + msg.lParam2);
                    DispatchClientMessage(msg);
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TUserHuman.Operate 2");
            }

            // ---- 关闭检查（ObjBase.pas:12994-13018）----
            // 原版在 while GetMsg 之后判断：收到 CloseUser 会置 UserSocketClosed=true，
            // 这里才真正变鬼 → 下一 tick 被移出 RunUserList → ClosePlayer → ReadySave →
            // SavePlayer（UserEngine.cs:1398-1416）。缺了这段，客户端退出后人物永不存盘。
            if (EmergencyClose || UserRequestClose || UserSocketClosed)
            {
                if (!BoChangeServer)
                    DropEventItems();

                if (BoChangeServer)
                {
                    MapName.Value = ChangeMapName;
                    CX = ChangeCX;
                    CY = ChangeCY;
                }

                MakeGhost();

                if (UserRequestClose)
                    SendDefMessage(SM_OUTOFCONNECTION, 0, 0, 0, 0, "");

                if (!SoftClosed && UserSocketClosed)
                    Globals.SendUserClose(UserId.Value, Certification);

                return;
            }

            // 原版 Operate 末尾的 inherited Run（ObjBase.pas:13030）
            base.Run();
        }

        /// <summary>
        /// Operate 的 switch 部分。本轮实现 CM_ 组 1；
        /// 其余分支显式抛 NotPorted（含具体的分支名），避免客户端指令被静默吞掉。
        /// </summary>
        private void DispatchClientMessage(TMessageInfo msg)
        {
            switch (msg.Ident)
            {
                case CM_CLIENT_CHECKTIME:
                    break;

                case CM_TURN:
                    if (Death || !TurnXY(msg.lParam1, msg.lParam2, msg.wParam))
                        SendSocket(null, "+FAIL/" + DelphiString.IntToStr((int)GetTickCount()));
                    else
                        SendSocket(null, "+GOOD/" + DelphiString.IntToStr((int)GetTickCount()));
                    break;

                case CM_WALK:
                    if (Death || !WalkXY(msg.lParam1, msg.lParam2))
                    {
                        Globals.MainOutMessage?.Invoke("[DBG] CM_WALK fail death=" + Death + " x=" + msg.lParam1 + " y=" + msg.lParam2 + " cx=" + CX + " cy=" + CY);
                        SendSocket(null, "+FAIL/" + DelphiString.IntToStr((int)GetTickCount()));
                    }
                    else
                    {
                        Globals.MainOutMessage?.Invoke("[DBG] CM_WALK ok x=" + msg.lParam1 + " y=" + msg.lParam2 + " cx=" + CX + " cy=" + CY);
                        SendSocket(null, "+GOOD/" + DelphiString.IntToStr((int)GetTickCount()));
                        ClientMsgCount++;
                    }
                    break;

                case CM_RUN:
                    if (Death || !RunXY(msg.lParam1, msg.lParam2))
                    {
                        SendSocket(null, "+FAIL/" + DelphiString.IntToStr((int)GetTickCount()));
                    }
                    else
                    {
                        SendSocket(null, "+GOOD/" + DelphiString.IntToStr((int)GetTickCount()));
                        ClientMsgCount++;
                    }
                    break;

                case CM_HIT:
                case CM_HEAVYHIT:
                case CM_BIGHIT:
                case CM_POWERHIT:
                case CM_LONGHIT:
                case CM_WIDEHIT:
                case CM_CROSSHIT:
                case CM_FIREHIT:
                    if (!Death)
                    {
                        if (HitXY(msg.Ident, msg.lParam1, msg.lParam2, msg.wParam))
                        {
                            SendSocket(null, "+GOOD/" + DelphiString.IntToStr((int)GetTickCount()));
                            ClientMsgCount++;
                        }
                        else
                        {
                            SendSocket(null, "+FAIL/" + DelphiString.IntToStr((int)GetTickCount()));
                        }
                    }
                    else
                    {
                        SendSocket(null, "+FAIL/" + DelphiString.IntToStr((int)GetTickCount()));
                    }
                    break;

                case CM_THROW:
                    if (!Death)
                        SendSocket(null, "+GOOD/" + DelphiString.IntToStr((int)GetTickCount()));
                    break;

                case CM_SPELL:
                    if (!Death)
                    {
                        if (SpellXY(msg.wParam, msg.lParam1, msg.lParam2, msg.lParam3))
                        {
                            SendSocket(null, "+GOOD/" + DelphiString.IntToStr((int)GetTickCount()));
                            ClientMsgCount++;
                        }
                        else
                        {
                            SendSocket(null, "+FAIL/" + DelphiString.IntToStr((int)GetTickCount()));
                        }
                    }
                    else
                    {
                        SendSocket(null, "+FAIL/" + DelphiString.IntToStr((int)GetTickCount()));
                    }
                    break;

                case CM_SITDOWN:
                    if (!Death)
                    {
                        SitdownXY(msg.lParam1, msg.lParam2, msg.wParam);
                        SendSocket(null, "+GOOD/" + DelphiString.IntToStr((int)GetTickCount()));
                    }
                    else
                    {
                        SendSocket(null, "+FAIL/" + DelphiString.IntToStr((int)GetTickCount()));
                    }
                    break;

                case CM_SAY:
                    if (msg.description != "")
                        Say(msg.description);
                    break;

                case CM_DROPITEM:
                    bool dr = UserDropItem(msg.description, msg.lParam1);
                    if (dr)
                        SendDefMessage(SM_DROPITEM_SUCCESS, msg.lParam1, 0, 0, 0, msg.description);
                    else
                        SendDefMessage(SM_DROPITEM_FAIL, msg.lParam1, 0, 0, 0, msg.description);
                    break;

                case CM_PICKUP:
                    if (CX == msg.lParam2 && CY == msg.lParam3)
                        PickUp();
                    break;

                case CM_QUERYUSERNAME:
                    GetQueryUserName(TCreature.FromId(msg.lParam1), msg.lParam2, msg.lParam3);
                    break;

                case CM_QUERYBAGITEMS:
                    SendBagItems();
                    break;

                case CM_OPENDOOR:
                    ServerGetOpenDoor(msg.lParam2, msg.lParam3);
                    break;
                case CM_TAKEONITEM:
                    ServerGetTakeOnItem((byte)msg.lParam2, msg.lParam1, msg.description);
                    break;

                case CM_TAKEOFFITEM:
                    ServerGetTakeOffItem((byte)msg.lParam2, msg.lParam1, msg.description);
                    break;

                case CM_EXCHGTAKEONITEM:
                    // 原代码此分支为空
                    break;

                case CM_EAT:
                    ServerGetEatItem(msg.lParam1, msg.description);
                    break;
                case CM_BUTCH:
                    ServerGetButch(TCreature.FromId(msg.lParam1), msg.lParam2, msg.lParam3, msg.wParam);
                    break;

                case CM_MAGICKEYCHANGE:
                    ServerGetMagicKeyChange(msg.lParam1, msg.lParam2);
                    break;

                case CM_SOFTCLOSE:
                    // 客户端软关闭：标记后由主循环/网关收尾
                    SoftClosed = true;
                    UserSocketClosed = true;
                    break;

                case CM_CLICKNPC:
                    ServerGetClickNpc(msg.lParam1);
                    break;

                case CM_MERCHANTDLGSELECT:
                    ServerGetMerchantDlgSelect(msg.lParam1, msg.description);
                    break;

                case CM_MERCHANTQUERYSELLPRICE:
                    ServerGetMerchantQuerySellPrice(msg.lParam1, MakeLong(msg.lParam2, msg.lParam3), msg.description);
                    break;

                case CM_MERCHANTQUERYREPAIRCOST:
                    ServerGetMerchantQueryRepairPrice(msg.lParam1, MakeLong(msg.lParam2, msg.lParam3), msg.description);
                    break;

                case CM_USERSELLITEM:
                    ServerGetUserSellItem(msg.lParam1, MakeLong(msg.lParam2, msg.lParam3), msg.description);
                    break;

                case CM_USERREPAIRITEM:
                    ServerGetUserRepairItem(msg.lParam1, MakeLong(msg.lParam2, msg.lParam3), msg.description);
                    break;

                case CM_USERSTORAGEITEM:
                    ServerGetUserStorageItem(msg.lParam1, MakeLong(msg.lParam2, msg.lParam3), msg.description);
                    break;

                case CM_USERGETDETAILITEM:
                    ServerGetUserMenuBuy(msg.Ident, msg.lParam1, 0, msg.lParam2, msg.description);
                    break;

                case CM_USERBUYITEM:
                    ServerGetUserMenuBuy(msg.Ident, msg.lParam1, MakeLong(msg.lParam2, msg.lParam3), 0, msg.description);
                    break;

                case CM_DROPGOLD:
                    if (msg.lParam1 > 0) UserDropGold(msg.lParam1);
                    break;

                case CM_TEST:
                    SendDefMessage(SM_TEST, 0, 0, 0, 0, "");
                    break;

                case CM_GROUPMODE:
                    if (msg.lParam2 == 0) DenyGroup();
                    else AllowGroup = true;
                    SendDefMessage(SM_GROUPMODECHANGED, 0, (ushort)(AllowGroup ? 1 : 0), 0, 0, "");
                    break;

                case CM_CREATEGROUP:
                    ServerGetCreateGroup(DelphiString.Trim(msg.description));
                    break;

                case CM_ADDGROUPMEMBER:
                    ServerGetAddGroupMember(msg.description);
                    break;

                case CM_DELGROUPMEMBER:
                    ServerGetDelGroupMember(msg.description);
                    break;

                case CM_DEALADDITEM:
                    ServerGetDealAddItem(msg.lParam1, msg.description);
                    break;

                case CM_DEALDELITEM:
                    ServerGetDealDelItem(msg.lParam1, msg.description);
                    break;

                case CM_DEALTRY:
                    ServerGetDealTry(msg.description);
                    break;

                case CM_DEALCANCEL:
                    ServerGetDealCancel();
                    break;

                case CM_DEALCHGGOLD:
                    ServerGetDealChangeGold(msg.lParam1);
                    break;

                case CM_DEALEND:
                    ServerGetDealEnd();
                    break;

                case CM_USERTAKEBACKSTORAGEITEM:
                    ServerGetTakeBackStorageItem(msg.lParam1, MakeLong(msg.lParam2, msg.lParam3), msg.description);
                    break;

                case CM_WANTMINIMAP:
                    ServerGetWantMiniMap();
                    break;

                case CM_USERMAKEDRUGITEM:
                    ServerGetMakeDrug(msg.lParam1, msg.description);
                    break;

                case CM_QUERYUSERSTATE:
                    ServerGetQueryUserState(TCreature.FromId(msg.lParam1), msg.lParam2, msg.lParam3);
                    break;

                case CM_SPEEDHACKUSER:
                    // 原代码只记一条日志，不做任何处理
                    Globals.MainOutMessage?.Invoke("[使用加速] " + UserName.Value);
                    break;

                case CM_ADJUST_BONUS:
                    ServerGetAdjustBonus(msg.lParam1, msg.description);
                    break;

                case CM_OPENGUILDDLG:
                    ServerGetOpenGuildDlg();
                    break;

                case CM_GUILDHOME:
                    ServerGetGuildHome();
                    break;

                case CM_GUILDMEMBERLIST:
                    ServerGetGuildMemberList();
                    break;

                case CM_GUILDADDMEMBER:
                    ServerGetGuildAddMember(msg.description);
                    break;

                case CM_GUILDDELMEMBER:
                    ServerGetGuildDelMember(msg.description);
                    break;

                case CM_GUILDUPDATENOTICE:
                    ServerGetGuildUpdateNotice(msg.description);
                    break;

                case CM_GUILDUPDATERANKINFO:
                    ServerGetGuildUpdateRanks(msg.description);
                    break;

                case CM_GUILDMAKEALLY:
                    ServerGetGuildMakeAlly();
                    break;

                case CM_GUILDBREAKALLY:
                    ServerGetGuildBreakAlly(msg.description);
                    break;

                default:
                    DispatchServerMessage(msg);
                    break;
            }
        }
    }
}
