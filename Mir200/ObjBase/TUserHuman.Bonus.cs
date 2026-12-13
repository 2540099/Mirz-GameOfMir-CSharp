using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TUserHuman
    {
        // ------------------------------------------------------------------
        // ServerGetAdjustBonus（ObjBase.pas 14578）
        //
        // 【事实】整个函数体包在 {$IFDEF FOR_ABIL_POINT} … {$ENDIF} 里（14596-14654），
        // 而本项目只直译非 EI 版（FOR_ABIL_POINT 未定义），
        // 所以编译出来的过程体是**空的**——这里保持空实现，不做任何事。
        // ------------------------------------------------------------------
        public void ServerGetAdjustBonus(int remainbonus, string bodystr)
        {
        }

        // ------------------------------------------------------------------
        // RmMakeSlaveProc（ObjBase.pas 14658）：从存档的 TSlaveInfo 恢复宝宝
        // 【事实】道士（Job=2）只能 1 只，其余职业 5 只
        // ------------------------------------------------------------------
        public void RmMakeSlaveProc(TSlaveInfo pslave)
        {
            int maxcount = Job == 2 ? 1 : 5;

            var cret = MakeSlave(pslave.SlaveName.Value, pslave.SlaveMakeLevel, maxcount, pslave.RemainRoyalty);
            if (cret != null)
            {
                cret.SlaveExp = pslave.SlaveExp;
                cret.SlaveExpLevel = pslave.SlaveExpLevel;
                cret.WAbil.HP = unchecked((ushort)pslave.HP);
                cret.WAbil.MP = unchecked((ushort)pslave.MP);

                if (cret.NextWalkTime > 1500 - pslave.SlaveMakeLevel * 200)
                    cret.NextWalkTime = 1500 - pslave.SlaveMakeLevel * 200;
                if (cret.NextHitTime > 2000 - pslave.SlaveMakeLevel * 200)
                    cret.NextHitTime = 2000 - pslave.SlaveMakeLevel * 200;

                cret.RecalcAbilitys();
            }
        }
    }
}
