using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// TAnimal —— 怪物/动物的行为基类（ObjBase.pas 8194-8369）。
    ///
    /// 【事实】TAnimal 不覆写 Run 的逻辑，只做 `inherited Run`，
    /// 真正的 AI 在 ObjMon/TMonster 里；这里提供目标选择、追击、挨打反应等通用动作。
    /// </summary>
    public partial class TAnimal : TCreature
    {
        // ------------------------------------------------------------------
        // 构造（8179）
        // ------------------------------------------------------------------
        public TAnimal()
        {
            TargetX = -1;
            FindPathRate = 1000 + Random(4) * 500;
            FindpathTime = GetTickCount();
            RaceServer = RC_ANIMAL;
            HitTime = (int)(Globals.GetCurrentTime() - (uint)Random(3000));
            WalkTime = (int)(Globals.GetCurrentTime() - (uint)Random(3000));
            SearchEnemyTime = GetTickCount();
            BoRunAwayMode = false;
            RunAwayStart = GetTickCount();
            RunAwayTime = 0;
        }
        // ------------------------------------------------------------------
        // RunMsg（8194）
        // ------------------------------------------------------------------
        public override void RunMsg(TMessageInfo msg)
        {
            switch (msg.Ident)
            {
                case RM_STRUCK:
                    {
                        if (ReferenceEquals(msg.sender, this) && msg.lParam3 != 0)
                        {
                            var hiter = FromId(msg.lParam3);
                            SetLastHiter(hiter);
                            Struck(hiter);
                            BreakHolySeize();

                            if (Master != null && !ReferenceEquals(hiter, Master))
                            {
                                if (hiter != null && hiter.RaceServer == RC_USERHUMAN)
                                    Master.AddPkHiter(hiter);
                            }
                        }
                    }
                    break;

                default:
                    base.RunMsg(msg);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // Run（8218）
        // ------------------------------------------------------------------
        public override void Run()
        {
            base.Run();
        }

        // ------------------------------------------------------------------
        // Attack（8223）
        // ------------------------------------------------------------------
        public virtual void Attack(TCreature target, byte dir)
        {
            HitHit(target, HM_HIT, dir);
        }

        // ------------------------------------------------------------------
        // Struck（8229）：挨打后的反应
        // ------------------------------------------------------------------
        public virtual void Struck(TCreature hiter)
        {
            StruckTime = GetTickCount();
            if (hiter != null)
            {
                if (TargetCret == null || !TargetInAttackRange(TargetCret, out _) || Random(6) == 0)
                {
                    if (IsProperTarget(hiter))
                        SelectTarget(hiter);
                }
            }

            if (BoAnimal)
            {
                MeatQuality = MeatQuality - Random(300);
                if (MeatQuality < 0) MeatQuality = 0;
            }

            if (Abil.Level < MAXLEVEL - 1)
                HitTime = HitTime + (150 - Math.Min(130, Abil.Level * 4));
        }

        // ------------------------------------------------------------------
        // LoseTarget（8248）
        // ------------------------------------------------------------------
        public override void LoseTarget()
        {
            base.LoseTarget();
            TargetX = -1;
            TargetY = -1;
        }

        // ------------------------------------------------------------------
        // MonsterNormalAttack（8255）：挑最近的合法目标
        // ------------------------------------------------------------------
        public virtual void MonsterNormalAttack()
        {
            TCreature nearcret = null;
            int dis = 999;

            for (int i = 0; i < VisibleActors.Count; i++)
            {
                var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                if (cret == null) continue;

                if (!cret.Death && IsProperTarget(cret) && (!cret.BoHumHideMode || BoViewFixedHide))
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

        // ------------------------------------------------------------------
        // MonsterDetecterAttack（8276）：不检查隐身
        // ------------------------------------------------------------------
        public virtual void MonsterDetecterAttack()
        {
            TCreature nearcret = null;
            int dis = 999;

            for (int i = 0; i < VisibleActors.Count; i++)
            {
                var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                if (cret == null) continue;

                if (!cret.Death && IsProperTarget(cret))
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

        // ------------------------------------------------------------------
        // SetTargetXY（8297）
        // ------------------------------------------------------------------
        public virtual void SetTargetXY(int x, int y)
        {
            TargetX = x;
            TargetY = y;
        }

        // ------------------------------------------------------------------
        // GotoTargetXY（8303）：朝目标格走过去，走不动就换方向
        // ------------------------------------------------------------------
        public virtual void GotoTargetXY()
        {
            if (CX == TargetX && CY == TargetY) return;

            int targx = TargetX;
            int targy = TargetY;

            FindpathTime = Globals.GetCurrentTime();

            int wantdir = DR_DOWN;
            while (true)
            {
                if (targx > CX)
                {
                    wantdir = DR_RIGHT;
                    if (targy > CY) wantdir = DR_DOWNRIGHT;
                    if (targy < CY) wantdir = DR_UPRIGHT;
                    break;
                }
                if (targx < CX)
                {
                    wantdir = DR_LEFT;
                    if (targy > CY) wantdir = DR_DOWNLEFT;
                    if (targy < CY) wantdir = DR_UPLEFT;
                    break;
                }
                if (targy > CY) { wantdir = DR_DOWN; break; }
                if (targy < CY) { wantdir = DR_UP; break; }
                break;
            }

            int oldx = CX;
            int oldy = CY;
            WalkTo(wantdir, false);

            int rand = Random(3);
            for (int i = 1; i <= 7; i++)
            {
                if (oldx == CX && oldy == CY)
                {
                    // 走不动：随机向左或向右换方向
                    if (rand != 0) wantdir++;
                    else if (wantdir > 0) wantdir--;
                    else wantdir = 7;

                    if (wantdir > 7) wantdir = 0;
                    WalkTo(wantdir, false);
                }
                else
                {
                    break;
                }
            }
        }

        // ------------------------------------------------------------------
        // Wondering（8361）：原地闲逛
        // ------------------------------------------------------------------
        public virtual void Wondering()
        {
            if (Random(20) == 0)
            {
                if (Random(4) == 1)
                    Turn((byte)Random(8));
                else
                    WalkTo(Dir, false);
            }
        }
    }
}
