using System;
using Mir200.Common;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjGuard.pas：TSuperGuard —— 守卫（GuardList.txt 里 race = RC_DOORGUARD 的 NPC）。
    /// 【事实】原文每次攻击都临时把守卫坐标挪到目标身后再打（不移动真身），
    ///         打完恢复坐标与朝向；目标红名（PKLevel>=2）或怪物（RaceServer>=RC_MONSTER
    ///         且无任务）会被自动选为目标。
    /// </summary>
    public class TSuperGuard : TNormNpc
    {
        public TSuperGuard()
        {
            RaceServer = RC_DOORGUARD;
            ViewRange = 7;
            Light = 2;
        }

        public override void RunMsg(TMessageInfo msg)
        {
            base.RunMsg(msg);
        }

        public bool AttackTarget()
        {
            bool Result = false;
            if (TargetCret == null) return false;

            if (ReferenceEquals(TargetCret.PEnvir, PEnvir))
            {
                if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                {
                    HitTime = (int)Globals.GetCurrentTime();
                    TargetFocusTime = GetTickCount();

                    int ox = CX;
                    int oy = CY;
                    byte olddir = Dir;

                    Globals.GetBackPosition(TargetCret, out int bx, out int by);
                    CX = bx;
                    CY = by;
                    Dir = Globals.GetNextDirection(CX, CY, TargetCret.CX, TargetCret.CY);

                    SendRefMsg((ushort)RM_HIT, Dir, CX, CY, 0, "");
                    _Attack(HM_HIT, TargetCret);
                    TargetCret.SetLastHiter(this);
                    TargetCret.ExpHiter = null;

                    CX = ox;
                    CY = oy;
                    Dir = olddir;
                    Turn(Dir);
                    BreakHolySeize();
                }
                Result = true;
            }
            else
                LoseTarget();

            return Result;
        }

        public override void Run()
        {
            if (Globals.GetCurrentTime() - HitTime > NextHitTime)
            {
                for (int i = 0; i < VisibleActors.Count; i++)
                {
                    var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                    if (!cret.Death &&
                        (cret.PKLevel() >= 2 ||
                         (cret.RaceServer >= RC_MONSTER && !cret.BoHasMission)))
                    {
                        SelectTarget(cret);
                        break;
                    }
                }
            }

            if (TargetCret != null)
                AttackTarget();

            base.Run();
        }
    }
}
