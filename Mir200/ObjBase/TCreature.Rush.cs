using System;
using Mir200.Common;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TCreature
    {
        // ------------------------------------------------------------------
        // SetAllowFireHit（ObjBase.pas 2943）：烈火剑法蓄气
        // ------------------------------------------------------------------
        public bool SetAllowFireHit()
        {
            if (GetTickCount() - LatestFireHitTime > 10 * 1000)
            {
                LatestFireHitTime = GetTickCount();
                BoAllowFireHit = true;
                SysMsg(Globals.MSG_FIREHIT_READY, 1);
                return true;
            }
            SysMsg(Globals.MSG_FIREHIT_ALREADY, 0);
            return false;
        }

        // ------------------------------------------------------------------
        // CharRushRush（ObjBase.pas 5758）：野蛮冲撞
        //
        // 两段逻辑：
        //   A. 正前方有可推目标 → 连环推、自己跟进；每推进一格 damagelevel 递减
        //   B. 正前方无目标 → 沿方向冲刺最多 Max(2, rushlevel+1) 格
        // 结束时统一结算：对 attackcret 造成一次伤害；若撞墙则再对自己造成一次。
        // ------------------------------------------------------------------
        public bool CharRushRush(int ndir, int rushlevel)
        {
            bool CanPush(TCreature c)
            {
                if (Abil.Level > c.Abil.Level && !c.StickMode)
                {
                    int levelgap = Abil.Level - c.Abil.Level;
                    if (Random(20) < 6 + rushlevel * 3 + levelgap)
                        return IsProperTarget(c);
                }
                return false;
            }

            bool Result = false;
            bool crash = true;
            int nx = 0, ny = 0;                       // 【待确认】原代码未初始化，撞墙分支可能取到随机值
            TCreature attackcret = null;

            Dir = unchecked((byte)ndir);

            int damagelevel = rushlevel + 1;
            int mydamagelevel = damagelevel;

            var cret = GetFrontCret();

            if (cret != null)
            {
                for (int i = 0; i <= Math.Max(2, rushlevel + 1); i++)
                {
                    cret = GetFrontCret();
                    if (cret == null) break;

                    mydamagelevel = 0;

                    if (!CanPush(cret)) break;

                    if (rushlevel >= 3)
                    {
                        if (Globals.GetNextPosition(PEnvir, CX, CY, Dir, 2, out int n2x, out int n2y))
                        {
                            var cret2 = PEnvir.GetCreature(n2x, n2y, true) as TCreature;
                            if (cret2 != null && CanPush(cret2))
                                cret2.CharPushed(Dir, 1);
                        }
                    }

                    attackcret = cret;
                    if (cret.CharPushed(Dir, 1) == 1)
                    {
                        Globals.GetFrontPosition(this, out nx, out ny);
                        if (PEnvir.MoveToMovingObject(CX, CY, this, nx, ny, false) > 0)
                        {
                            CX = nx;
                            CY = ny;
                            SendRefMsg(RM_RUSH, (ushort)ndir, CX, CY, 0, "");
                            crash = false;
                            Result = true;
                            damagelevel--;
                        }
                        else break;
                    }
                    else break;
                }
            }
            else
            {
                crash = false;
                for (int i = 0; i <= Math.Max(2, rushlevel + 1); i++)
                {
                    Globals.GetFrontPosition(this, out nx, out ny);
                    if (PEnvir.MoveToMovingObject(CX, CY, this, nx, ny, false) > 0)
                    {
                        CX = nx;
                        CY = ny;
                        SendRefMsg(RM_RUSH, (ushort)ndir, CX, CY, 0, "");
                        mydamagelevel--;
                    }
                    else
                    {
                        if (PEnvir.CanWalk(nx, ny, true))
                            mydamagelevel = 0;            // 前方可走但没有移动对象
                        else
                            crash = true;
                        break;
                    }
                }
            }

            if (attackcret != null)
            {
                if (damagelevel < 0) damagelevel = 0;
                int damage = (1 + damagelevel) * 4 + Random((1 + damagelevel) * 5);

                damage = attackcret.GetHitStruckDamage(this, damage);
                attackcret.StruckDamage(damage);
                attackcret.SendRefMsg(RM_STRUCK, unchecked((ushort)damage),
                                      attackcret.WAbil.HP, attackcret.WAbil.MaxHP, ObjectId, "");

                if (attackcret.RaceServer != RC_USERHUMAN)
                    attackcret.SendMsg(attackcret, RM_STRUCK, unchecked((ushort)damage),
                                       attackcret.WAbil.HP, attackcret.WAbil.MaxHP, ObjectId, "");
            }

            if (crash)
            {
                Globals.GetFrontPosition(this, out nx, out ny);
                SendRefMsg(RM_RUSHKUNG, Dir, nx, ny, 0, "");
                SysMsg(Globals.MSG_RUSH_KUNG, 0);
            }

            if (mydamagelevel > 0)
            {
                if (damagelevel < 0) damagelevel = 0;
                int damage = (1 + damagelevel) * 5 + Random((1 + damagelevel) * 5);
                damage = GetHitStruckDamage(this, damage);
                StruckDamage(damage);
                if (crash && LastHiter != null) LastHiter = null;
                SendRefMsg(RM_STRUCK, unchecked((ushort)damage), WAbil.HP, WAbil.MaxHP, 0, "");
            }

            return Result;
        }
    }
}
