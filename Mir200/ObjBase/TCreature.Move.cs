using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 移动与换图（ObjBase.pas 2105-2309, 5082-5116, 6206-6368）。
    ///
    /// 【事实】这些方法只依赖 Envir 与 TCreature 自身状态，不依赖 Magic/Event/Monster，
    /// 因此可以独立验证。
    ///
    /// 跨单元依赖经 Globals 钩子转发到已移植实现：
    ///   Globals.FindEvent              -> Envir/Event.cs 的 TEventManager.FindEvent
    ///   Globals.CanEnteranceCoreCastle -> ObjGuild/Castle.cs
    /// </summary>
    public partial class TCreature
    {
        // ------------------------------------------------------------------
        // Walk（2105）：真正提交移动并发给周围客户端
        // ------------------------------------------------------------------
        public bool Walk(int msg)
        {
            bool Result = true;
            try
            {
                bool inrange = PEnvir.GetMapXY(CX, CY, out int pmi);
                TGateInfo pgate = null;
                TEvent ev = null;

                if (inrange)
                {
                    var pm = PEnvir.MMap[pmi];
                    if (pm.OBJList != null)
                    {
                        for (int i = 0; i < pm.OBJList.Count; i++)
                        {
                            var pat = (TAThing)pm.OBJList[i];

                            if (pat.Shape == OS_GATEOBJECT)
                                pgate = (TGateInfo)pat.AObject;

                            if (pat.Shape == OS_EVENTOBJECT)
                            {
                                var e = (TEvent)pat.AObject;
                                if (e.OwnCret != null)
                                    ev = e;
                                continue;
                            }
                            // OS_MAPEVENT / OS_DOOR / OS_ROON：原代码为空分支，保留
                        }
                    }
                }

                if (ev != null)
                {
                    if (ev.OwnCret.IsProperTarget(this))
                        SendMsg(ev.OwnCret, RM_MAGSTRUCK_MINE, 0, ev.Damage, 0, 0, "");
                }

                if (Result && pgate != null)
                {
                    if (RaceServer == RC_USERHUMAN)      // NPC 不能穿门
                    {
                        if (PEnvir.ArroundDoorOpened(CX, CY))
                        {
                            var eenv = (TEnvirnoment)pgate.EnterEnvir;
                            bool doEnter = true;

                            // 需要挖洞的地图：没有挖洞事件就停在原地（跳转 needholefinish）
                            if (eenv.NeedHole && Globals.FindEvent(PEnvir, CX, CY, ET_DIGOUTZOMBI) == null)
                                doEnter = false;

                            if (doEnter)
                            {
                                if (Globals.ServerIndex == eenv.Server)
                                {
                                    if (!EnterAnotherMap(eenv, pgate.EnterX, pgate.EnterY))
                                        Result = false;
                                }
                                else
                                {
                                    // 跨服换图
                                    Disappear();
                                    SpaceMoved = true;
                                    var hum = (TUserHuman)this;
                                    hum.ChangeMapName = eenv.MapName;
                                    hum.ChangeCX = pgate.EnterX;
                                    hum.ChangeCY = pgate.EnterY;
                                    hum.BoChangeServer = true;
                                    hum.ChangeToServerNumber = eenv.Server;
                                    hum.EmergencyClose = true;
                                    hum.SoftClosed = true;
                                }
                            }
                        }
                    }
                    else
                    {
                        Result = false;
                    }
                }
                else
                {
                    if (Result)
                        SendRefMsg((ushort)msg, Dir, CX, CY, 0, "");
                }
            }
            catch
            {
                Globals.MainOutMessage("[TCreature] Walk exception " + MapName.Value + " " +
                                       DelphiString.IntToStr(CX) + ":" + DelphiString.IntToStr(CY));
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // EnterAnotherMap（2193）
        // ------------------------------------------------------------------
        public bool EnterAnotherMap(TEnvirnoment enterenvir, int enterx, int entery)
        {
            try
            {
                // 1) 等级/条件检查
                if (Abil.Level < enterenvir.NeedLevel) return false;

                if (enterenvir.MapQuest != null)
                    Globals.QuestNpcUserCall?.Invoke(enterenvir.MapQuest, this);

                if (enterenvir.NeedSetNumber >= 0)
                {
                    if (GetQuestMark(enterenvir.NeedSetNumber) != enterenvir.NeedSetValue)
                        return false;
                }

                if (!enterenvir.GetMapXY(enterx, entery, out _)) return false;

                // 城堡核心地图的进入许可（Castle.pas）
                if (Globals.IsCastleCoreEnvir(this, enterenvir))
                {
                    if (RaceServer == RC_USERHUMAN)
                        if (!Globals.CanEnteranceCoreCastle(CX, CY, (TUserHuman)this))
                            return false;
                }

                TEnvirnoment oldpenvir = PEnvir;
                int oldx = CX, oldy = CY;

                // 2) 从旧地图消失，清理可见对象
                Disappear();

                MsgTargetList.Clear();
                VisibleItems.Clear();
                VisibleEvents.Clear();

                // 2003/03/18：原代码没有 Inc(i)
                while (true)
                {
                    if (VisibleActors.Count <= 0) break;
                    VisibleActors.Delete(0);
                }
                VisibleActors.Clear();

                SendMsg(this, RM_CLEAROBJECTS, 0, 0, 0, 0, "");

                // 3) 切换到新地图
                PEnvir = enterenvir;
                MapName.Value = enterenvir.MapName;
                CX = enterx;
                CY = entery;
                SendMsg(this, RM_CHANGEMAP, 0, 0, 0, 0, enterenvir.MapName);

                if (Appear())
                {
                    MapMoveTime = GetTickCount();
                    SpaceMoved = true;
                    // 注意：原代码此处仍有 Fight3Zone 判断，位于 if 之外
                }
                else
                {
                    MapName.Value = oldpenvir.MapName;
                    PEnvir = oldpenvir;
                    CX = oldx;
                    CY = oldy;
                    PEnvir.AddToMap(CX, CY, OS_MOVINGOBJECT, this);
                    return false;
                }

                // 换到/换出三方战场时刷新名字颜色
                if (PEnvir.Fight3Zone && PEnvir.Fight3Zone != oldpenvir.Fight3Zone)
                    UserNameChanged();

                return true;
            }
            catch
            {
                Globals.MainOutMessage("[TCreature] EnterAnotherMap exception");
                return false;
            }
        }

        // ------------------------------------------------------------------
        // Turn（2305）
        // ------------------------------------------------------------------
        public void Turn(byte dir)
        {
            Dir = dir;
            SendRefMsg(RM_TURN, Dir, CX, CY, 0, "");
        }

        // ------------------------------------------------------------------
        // WalkTo（6206）
        // ------------------------------------------------------------------
        public bool WalkTo(int dir, bool allowdup)
        {
            if (BoHolySeize) return false;      // 被定身

            bool Result = false;
            try
            {
                int prx = CX;
                int pry = CY;
                TEnvirnoment oldpenvir = PEnvir;
                Dir = (byte)dir;

                int nwx = 0, nwy = 0;
                switch (dir)
                {
                    case DR_UP: nwx = CX; nwy = CY - 1; break;
                    case DR_DOWN: nwx = CX; nwy = CY + 1; break;
                    case DR_LEFT: nwx = CX - 1; nwy = CY; break;
                    case DR_RIGHT: nwx = CX + 1; nwy = CY; break;
                    case DR_UPLEFT: nwx = CX - 1; nwy = CY - 1; break;
                    case DR_UPRIGHT: nwx = CX + 1; nwy = CY - 1; break;
                    case DR_DOWNLEFT: nwx = CX - 1; nwy = CY + 1; break;
                    case DR_DOWNRIGHT: nwx = CX + 1; nwy = CY + 1; break;
                }

                if (nwx >= 0 && nwx <= PEnvir.MapWidth - 1 && nwy >= 0 && nwy <= PEnvir.MapHeight - 1)
                {
                    bool flag = true;

                    if (BoFearFire)
                        if (!PEnvir.CanSafeWalk(nwx, nwy))
                            flag = false;

                    if (Master != null)
                    {
                        // 不能踩到主人的下一格
                        Globals.GetNextPosition(Master.PEnvir, Master.CX, Master.CY, Master.Dir, 1,
                                                out int masx, out int masy);
                        if (nwx == masx && nwy == masy)
                            flag = false;
                    }

                    if (flag)
                    {
                        if (PEnvir.MoveToMovingObject(CX, CY, this, nwx, nwy, allowdup) > 0)
                        {
                            CX = nwx;
                            CY = nwy;
                        }
                    }
                }

                if (prx != CX || pry != CY)
                {
                    if (Walk(RM_WALK))
                    {
                        // 固定隐身模式
                        if (BoFixedHideMode)
                        {
                            if (BoHumHideMode)
                                StatusArr[STATE_TRANSPARENT] = 1;
                        }
                        Result = true;
                    }
                    else
                    {
                        PEnvir.DeleteFromMap(CX, CY, OS_MOVINGOBJECT, this);
                        PEnvir = oldpenvir;
                        CX = prx;
                        CY = pry;
                        PEnvir.AddToMap(CX, CY, OS_MOVINGOBJECT, this);
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreatre.WalkTo");
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // RunTo（6274）：一次走两格
        // ------------------------------------------------------------------
        public bool RunTo(int dir, bool allowdup)
        {
            bool Result = false;
            try
            {
                int prx = CX;
                int pry = CY;
                Dir = (byte)dir;

                switch (dir)
                {
                    case DR_UP:
                        if (CY > 1)
                            if (PEnvir.CanWalk(CX, CY - 1, allowdup) && PEnvir.CanWalk(CX, CY - 2, allowdup))
                                if (PEnvir.MoveToMovingObject(CX, CY, this, CX, CY - 2, true) > 0)
                                    CY = CY - 2;
                        break;

                    case DR_DOWN:
                        if (CY < PEnvir.MapHeight - 2)
                            if (PEnvir.CanWalk(CX, CY + 1, allowdup) && PEnvir.CanWalk(CX, CY + 2, allowdup))
                                if (PEnvir.MoveToMovingObject(CX, CY, this, CX, CY + 2, true) > 0)
                                    CY = CY + 2;
                        break;

                    case DR_LEFT:
                        if (CX > 1)
                            if (PEnvir.CanWalk(CX - 1, CY, allowdup) && PEnvir.CanWalk(CX - 2, CY, allowdup))
                                if (PEnvir.MoveToMovingObject(CX, CY, this, CX - 2, CY, true) > 0)
                                    CX = CX - 2;
                        break;

                    case DR_RIGHT:
                        if (CX < PEnvir.MapWidth - 2)
                            if (PEnvir.CanWalk(CX + 1, CY, allowdup) && PEnvir.CanWalk(CX + 2, CY, allowdup))
                                if (PEnvir.MoveToMovingObject(CX, CY, this, CX + 2, CY, true) > 0)
                                    CX = CX + 2;
                        break;

                    case DR_UPLEFT:
                        if (CX > 1 && CY > 1)
                            if (PEnvir.CanWalk(CX - 1, CY - 1, allowdup) && PEnvir.CanWalk(CX - 2, CY - 2, allowdup))
                                if (PEnvir.MoveToMovingObject(CX, CY, this, CX - 2, CY - 2, true) > 0)
                                {
                                    CX = CX - 2;
                                    CY = CY - 2;
                                }
                        break;

                    case DR_UPRIGHT:
                        if (CX < PEnvir.MapWidth - 2 && CY > 1)
                            if (PEnvir.CanWalk(CX + 1, CY - 1, allowdup) && PEnvir.CanWalk(CX + 2, CY - 2, allowdup))
                                if (PEnvir.MoveToMovingObject(CX, CY, this, CX + 2, CY - 2, true) > 0)
                                {
                                    CX = CX + 2;
                                    CY = CY - 2;
                                }
                        break;

                    case DR_DOWNLEFT:
                        if (CX > 1 && CY < PEnvir.MapHeight - 2)
                            if (PEnvir.CanWalk(CX - 1, CY + 1, allowdup) && PEnvir.CanWalk(CX - 2, CY + 2, allowdup))
                                if (PEnvir.MoveToMovingObject(CX, CY, this, CX - 2, CY + 2, true) > 0)
                                {
                                    CX = CX - 2;
                                    CY = CY + 2;
                                }
                        break;

                    case DR_DOWNRIGHT:
                        if (CX < PEnvir.MapWidth - 2 && CY < PEnvir.MapHeight - 2)
                            if (PEnvir.CanWalk(CX + 1, CY + 1, allowdup) && PEnvir.CanWalk(CX + 2, CY + 2, allowdup))
                                if (PEnvir.MoveToMovingObject(CX, CY, this, CX + 2, CY + 2, true) > 0)
                                {
                                    CX = CX + 2;
                                    CY = CY + 2;
                                }
                        break;
                }

                if (prx != CX || pry != CY)
                {
                    if (Walk(RM_RUN))
                        Result = true;
                    else
                    {
                        PEnvir.DeleteFromMap(CX, CY, OS_MOVINGOBJECT, this);
                        CX = prx;
                        CY = pry;
                        PEnvir.AddToMap(CX, CY, OS_MOVINGOBJECT, this);
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreatre.RunTo");
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // 任务标记（5082 / 5099）
        // ------------------------------------------------------------------
        public int GetQuestMark(int idx)
        {
            int dcount, mcount;
            idx = idx - 1;
            if (idx >= 0)
            {
                dcount = idx / 8;
                mcount = idx % 8;
                if (dcount >= 0 && dcount <= MAXQUESTBYTE - 1)
                {
                    if ((QuestStates[dcount] & (0x80 >> mcount)) != 0)
                        return 1;
                    return 0;
                }
            }
            return 0;
        }

        public void SetQuestMark(int idx, int value)
        {
            int dcount, mcount;
            idx = idx - 1;
            if (idx >= 0)
            {
                dcount = idx / 8;
                mcount = idx % 8;
                if (dcount >= 0 && dcount <= MAXQUESTBYTE - 1)
                {
                    byte val = QuestStates[dcount];
                    if (value == 0)
                        QuestStates[dcount] = unchecked((byte)(val & ~(0x80 >> mcount)));
                    else
                        QuestStates[dcount] = unchecked((byte)(val | (0x80 >> mcount)));
                }
            }
        }

        // ------------------------------------------------------------------
        // 任务索引标记（ObjBase.pas 5118-5188）
        // 【事实】与 GetQuestMark/SetQuestMark 同一套位图规则，但用
        // QuestIndexOpenStates / QuestIndexFinStates（各 24 字节）。
        // ------------------------------------------------------------------
        public int GetQuestOpenIndexMark(int idx)
        {
            idx = idx - 1;
            if (idx >= 0)
            {
                int dcount = idx / 8;
                int mcount = idx % 8;
                if (dcount >= 0 && dcount <= MAXQUESTINDEXBYTE - 1)
                {
                    if ((QuestIndexOpenStates[dcount] & (0x80 >> mcount)) != 0)
                        return 1;
                    return 0;
                }
            }
            return 0;
        }

        public void SetQuestOpenIndexMark(int idx, int value)
        {
            idx = idx - 1;
            if (idx >= 0)
            {
                int dcount = idx / 8;
                int mcount = idx % 8;
                if (dcount >= 0 && dcount <= MAXQUESTINDEXBYTE - 1)
                {
                    byte val = QuestIndexOpenStates[dcount];
                    if (value == 0)
                        QuestIndexOpenStates[dcount] = unchecked((byte)(val & ~(0x80 >> mcount)));
                    else
                        QuestIndexOpenStates[dcount] = unchecked((byte)(val | (0x80 >> mcount)));
                }
            }
        }

        public int GetQuestFinIndexMark(int idx)
        {
            idx = idx - 1;
            if (idx >= 0)
            {
                int dcount = idx / 8;
                int mcount = idx % 8;
                if (dcount >= 0 && dcount <= MAXQUESTINDEXBYTE - 1)
                {
                    if ((QuestIndexFinStates[dcount] & (0x80 >> mcount)) != 0)
                        return 1;
                    return 0;
                }
            }
            return 0;
        }

        public void SetQuestFinIndexMark(int idx, int value)
        {
            idx = idx - 1;
            if (idx >= 0)
            {
                int dcount = idx / 8;
                int mcount = idx % 8;
                if (dcount >= 0 && dcount <= MAXQUESTINDEXBYTE - 1)
                {
                    byte val = QuestIndexFinStates[dcount];
                    if (value == 0)
                        QuestIndexFinStates[dcount] = unchecked((byte)(val & ~(0x80 >> mcount)));
                    else
                        QuestIndexFinStates[dcount] = unchecked((byte)(val | (0x80 >> mcount)));
                }
            }
        }
    }
}
