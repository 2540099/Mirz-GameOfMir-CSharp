using System;
using Mir200.Common;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TCreature
    {
        // ------------------------------------------------------------------
        // SiegeCount（ObjBase.pas 5865）：身边 3x3 内的存活生物数。
        // 【事实】只统计 VisibleActors 里 !Death 且 |dx|<=1 && |dy|<=1 的。
        // ------------------------------------------------------------------
        public int SiegeCount()
        {
            int result = 0;
            for (int i = 0; i < VisibleActors.Count; i++)
            {
                var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                if (!cret.Death)
                {
                    if (Math.Abs(CX - cret.CX) <= 1 && Math.Abs(CY - cret.CY) <= 1)
                        result++;
                }
            }
            return result;
        }

        // ------------------------------------------------------------------
        // SiegeLockCount（ObjBase.pas 5880）：3x3 内不可走的格子数（不含中心）。
        // ------------------------------------------------------------------
        public int SiegeLockCount()
        {
            int n = 0;
            for (int i = -1; i <= 1; i++)
            {
                for (int j = -1; j <= 1; j++)
                {
                    if (!PEnvir.CanWalk(CX + i, CY + j, false) && !(i == 0 && j == 0))
                        n++;
                }
            }
            return n;
        }
    }
}
