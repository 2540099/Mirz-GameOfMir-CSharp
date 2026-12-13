using System;
using Mir200.Common;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjAxeMon.pas：TDualAxeMonster —— 7 格内链式飞斧（ChainShotCount 发），
    /// 未发斧时向目标靠近。血量/视野节奏沿用 TMonster。
    /// </summary>
    public class TDualAxeMonster : TMonster
    {
        protected int ChainShot;
        protected int ChainShotCount;

        public TDualAxeMonster()
        {
            RunDone = false;
            ViewRange = 5;
            RunNextTick = 250;
            SearchRate = 3000;
            ChainShot = 0;
            ChainShotCount = 2;
            SearchTime = GetTickCount();
            RaceServer = RC_DUALAXESKELETON;
        }

        /// <summary>FlyAxeAttack：目标方向可飞时结算一次飞斧远程伤害。</summary>
        protected void FlyAxeAttack(TCreature targ)
        {
            if (PEnvir.CanFly(CX, CY, targ.CX, targ.CY))
            {
                Dir = Globals.GetNextDirection(CX, CY, targ.CX, targ.CY);
                int dam = LoByte(WAbil.DC) +
                          Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);
                if (dam > 0)
                    dam = targ.GetHitStruckDamage(this, dam);
                if (dam > 0)
                {
                    targ.StruckDamage(dam, this);
                    targ.SendDelayMsg((object)RM_STRUCK, RM_REFMESSAGE, (ushort)dam,
                                      targ.WAbil.HP, targ.WAbil.MaxHP, ObjectId, "",
                                      600 + _MAX(Math.Abs(CX - targ.CX), Math.Abs(CY - targ.CY)) * 50);
                }
                SendRefMsg((ushort)RM_FLYAXE, Dir, CX, CY, TCreature.ObjIdOf(targ), "");
            }
        }

        public override bool AttackTarget()
        {
            bool Result = false;
            if (TargetCret != null)
            {
                if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                {
                    HitTime = (int)Globals.GetCurrentTime();
                    if (Math.Abs(CX - TargetCret.CX) <= 7 && Math.Abs(CY - TargetCret.CY) <= 7)
                    {
                        if (ChainShot < ChainShotCount - 1)
                        {
                            ChainShot++;
                            TargetFocusTime = GetTickCount();
                            FlyAxeAttack(TargetCret);
                        }
                        else
                        {
                            if (Random(5) == 0) ChainShot = 0;
                        }
                        Result = true;
                    }
                    else
                    {
                        if (TargetCret.MapName.Value == MapName.Value)
                        {
                            if (Math.Abs(CX - TargetCret.CX) <= 11 && Math.Abs(CY - TargetCret.CY) <= 11)
                                SetTargetXY(TargetCret.CX, TargetCret.CY);
                        }
                        else
                            LoseTarget();
                    }
                }
            }
            return Result;
        }

        public override void Run()
        {
            if (!Death && !RunDone && !BoGhost && StatusArr[POISON_STONE] == 0)
            {
                if (GetTickCount() - SearchEnemyTime > 5000)
                {
                    SearchEnemyTime = GetTickCount();

                    int dis = 9999;
                    TCreature nearcret = null;
                    for (int i = 0; i < VisibleActors.Count; i++)
                    {
                        var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                        if (!cret.Death && IsProperTarget(cret) &&
                            (!cret.BoHumHideMode || BoViewFixedHide))
                        {
                            int d = Math.Abs(CX - cret.CX) + Math.Abs(CY - cret.CY);
                            if (d < dis)
                            {
                                dis = d;
                                nearcret = cret;
                            }
                        }
                    }
                    if (nearcret != null)
                        SelectTarget(nearcret);
                }

                if (Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                {
                    if (TargetCret != null &&
                        Math.Abs(CX - TargetCret.CX) <= 4 && Math.Abs(CY - TargetCret.CY) <= 4)
                    {
                        if (Math.Abs(CX - TargetCret.CX) <= 2 && Math.Abs(CY - TargetCret.CY) <= 2)
                        {
                            if (Random(5) == 0)
                            {
                                Globals.GetBackPosition(this, out int bx, out int by);
                                TargetX = bx;
                                TargetY = by;
                            }
                        }
                        else
                        {
                            Globals.GetBackPosition(this, out int bx, out int by);
                            TargetX = bx;
                            TargetY = by;
                        }
                    }
                }
            }
            base.Run();
        }
    }

    /// <summary>TThornDarkMonster：链式 3 发。</summary>
    public class TThornDarkMonster : TDualAxeMonster
    {
        public TThornDarkMonster()
        {
            ChainShotCount = 3;
            RaceServer = RC_THORNDARK;
        }
    }

    /// <summary>TArcherMonster：链式 6 发。</summary>
    public class TArcherMonster : TDualAxeMonster
    {
        public TArcherMonster()
        {
            ChainShotCount = 6;
            RaceServer = RC_ARCHERMON;
        }
    }
}
