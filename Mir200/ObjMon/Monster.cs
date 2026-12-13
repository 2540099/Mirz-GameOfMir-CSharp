using System;
using Mir200.Common;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    // ======================================================================
    // ObjMon.pas —— 怪物基类（本批：TMonster / TATMonster）
    // ======================================================================

    public partial class TMonster : TAnimal
    {
        private uint thinktime;
        protected bool RunDone;
        protected bool DupMode;

        // ------------------------------------------------------------------
        // Create（268）
        // ------------------------------------------------------------------
        public TMonster()
        {
            DupMode = false;
            RunDone = false;
            thinktime = GetTickCount();
            ViewRange = 5;
            RunNextTick = 250;
            SearchRate = 3000 + unchecked((uint)Random(2000));
            SearchTime = GetTickCount();
            RaceServer = RC_MONSTER;
        }

        // ------------------------------------------------------------------
        // MakeClone（286）：用源怪的名字再刷一只，并抄状态
        // ------------------------------------------------------------------
        public TCreature MakeClone(string mname, TCreature src)
        {
            TCreature Result = null;
            var mon = Globals.UserEngine.AddCreatureSysop(src.PEnvir.MapName, src.CX, src.CY, mname);
            if (mon != null)
            {
                mon.Master = src.Master;
                mon.MasterRoyaltyTime = src.MasterRoyaltyTime;
                mon.SlaveMakeLevel = src.SlaveMakeLevel;
                mon.SlaveExpLevel = src.SlaveExpLevel;
                mon.RecalcAbilitys();
                mon.ChangeNameColor();
                if (src.Master != null)
                    src.Master.SlaveList.Add(mon);

                mon.WAbil = src.WAbil;
                for (int i = 0; i < 12; i++) mon.StatusArr[i] = src.StatusArr[i];
                mon.TargetCret = src.TargetCret;
                mon.TargetFocusTime = src.TargetFocusTime;
                mon.LastHiter = src.LastHiter;
                mon.LastHitTime = src.LastHitTime;
                mon.Dir = src.Dir;

                Result = mon;
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // RunMsg（316）：原代码的 RM_DELAYATTACK 分支已注释掉，只转基类
        // ------------------------------------------------------------------
        public override void RunMsg(TMessageInfo msg)
        {
            base.RunMsg(msg);
        }

        // ------------------------------------------------------------------
        // Think（328）：卡位（dup）检测 + 目标有效性
        // ------------------------------------------------------------------
        public bool Think()
        {
            bool Result = false;

            if (GetTickCount() - ThinkTime > 3000)
            {
                ThinkTime = GetTickCount();
                if (PEnvir.GetDupCount(CX, CY) >= 2)
                    DupMode = true;
                if (!IsProperTarget(TargetCret))
                    TargetCret = null;
            }

            if (DupMode)
            {
                int oldx = CX;
                int oldy = CY;
                WalkTo(Random(8), false);
                if (oldx != CX || oldy != CY)
                {
                    DupMode = false;
                    Result = true;
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // AttackTarget（353）
        // ------------------------------------------------------------------
        public virtual bool AttackTarget()
        {
            bool Result = false;
            if (TargetCret != null)
            {
                if (TargetInAttackRange(TargetCret, out byte targdir))
                {
                    if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                    {
                        HitTime = (int)Globals.GetCurrentTime();
                        TargetFocusTime = GetTickCount();
                        Attack(TargetCret, targdir);
                        BreakHolySeize();
                    }
                    Result = true;
                }
                else
                {
                    if (TargetCret.MapName.Value == MapName.Value)
                        SetTargetXY(TargetCret.CX, TargetCret.CY);
                    else
                        LoseTarget();
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // Run（376）
        // ------------------------------------------------------------------
        public override void Run()
        {
            if (!BoGhost && !Death && !HideMode && !BoStoneMode && StatusArr[POISON_STONE] == 0)
            {
                if (Think())
                {
                    base.Run();
                    return;
                }

                if (BoWalkWaitMode)
                {
                    if (GetTickCount() - WalkWaitCurTime > WalkWaitTime)
                        BoWalkWaitMode = false;
                }

                if (!BoWalkWaitMode && Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                {
                    WalkTime = (int)Globals.GetCurrentTime();
                    WalkCurStep++;
                    if (WalkCurStep > WalkStep)
                    {
                        WalkCurStep = 0;
                        BoWalkWaitMode = true;
                        WalkWaitCurTime = GetTickCount();
                    }

                    if (!BoRunAwayMode)
                    {
                        if (!NoAttackMode)
                        {
                            if (TargetCret != null)
                            {
                                if (AttackTarget())
                                {
                                    base.Run();
                                    return;
                                }
                            }
                            else
                            {
                                TargetX = -1;
                                if (BoHasMission)
                                {
                                    TargetX = Mission_X;
                                    TargetY = Mission_Y;
                                }
                            }
                        }

                        if (Master != null)
                        {
                            if (TargetCret == null)
                            {
                                Globals.GetBackPosition(Master, out int bx, out int by);
                                // 【事实】原代码第二个条件写的是 abs(TargetY-bx)，不是 by
                                if (Math.Abs(TargetX - bx) > 1 || Math.Abs(TargetY - bx) > 1)
                                {
                                    TargetX = bx;
                                    TargetY = by;
                                    if (Math.Abs(CX - bx) <= 2 && Math.Abs(CY - by) <= 2)
                                    {
                                        if (PEnvir.GetCreature(bx, by, true) != null)
                                        {
                                            TargetX = CX;
                                            TargetY = CY;
                                        }
                                    }
                                }
                            }

                            if (!Master.BoSlaveRelax &&
                                (!ReferenceEquals(PEnvir, Master.PEnvir) ||
                                 Math.Abs(CX - Master.CX) > 20 ||
                                 Math.Abs(CY - Master.CY) > 20))
                            {
                                SpaceMove(Master.PEnvir.MapName, TargetX, TargetY, 1);
                            }
                        }
                    }
                    else
                    {
                        if (RunAwayTime > 0)
                        {
                            if (GetTickCount() - RunAwayStart > unchecked((uint)RunAwayTime))
                            {
                                BoRunAwayMode = false;
                                RunAwayTime = 0;
                            }
                        }
                    }

                    if (Master != null && Master.BoSlaveRelax)
                    {
                        base.Run();
                        return;
                    }

                    if (TargetX != -1)
                        GotoTargetXY();
                    else
                        Wondering();
                }
            }

            base.Run();
        }
    }

    // ======================================================================
    // TATMonster（524）：带主动搜索的怪物
    // ======================================================================
    public class TATMonster : TMonster
    {
        public TATMonster()
        {
            SearchRate = 1500 + unchecked((uint)Random(1500));
        }

        public override void Run()
        {
            if (!Death && !RunDone && !BoGhost && StatusArr[POISON_STONE] == 0)
            {
                if (GetTickCount() - SearchEnemyTime > 8000 ||
                    (GetTickCount() - SearchEnemyTime > 1000 && TargetCret == null))
                {
                    SearchEnemyTime = GetTickCount();
                    MonsterNormalAttack();
                }
            }
            base.Run();
        }
    }
}
