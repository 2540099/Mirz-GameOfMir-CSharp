using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.EDCode;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 属性加点（ObjBase.pas 12376 / 13148 / 14578）。
    ///
    /// 【事实】非 EI 分支未定义 FOR_ABIL_POINT，因此：
    ///   · ServerGetAdjustBonus（14578，加点校验）整段被 {$IFDEF} 排除；
    ///   · 但 Operate 里的 RM_ADJUST_BONUS（12376）→ ServerSendAdjustBonus（13148）
    ///     不在宏内，客户端请求加点界面时仍会收到 SM_ADJUST_BONUS。
    /// </summary>
    public partial class TUserHuman
    {
        private static string EncodeNakedAbility(in TNakedAbility a)
            => EncodeBuffer(ToRecordBytes(in a), System.Runtime.CompilerServices.Unsafe.SizeOf<TNakedAbility>());

        /// <summary>
        /// procedure TUserHuman.ServerSendAdjustBonus（13148）：
        /// `SM_ADJUST_BONUS(BonusPoint)` + EncodeBuffer(职业上限) + '/' +
        /// EncodeBuffer(CurBonusAbil) + '/' + EncodeBuffer(BonusAbil)。
        /// 【事实】Job 不在 0..2 时原文 str 保持空串，仍然发包。
        /// </summary>
        public void ServerSendAdjustBonus()
        {
            Def = MakeDefaultMsg((ushort)SM_ADJUST_BONUS, BonusPoint, 0, 0, 0);

            string str = "";
            TNakedAbility na = BonusAbil;      // 原文：na := BonusAbil（按值拷贝）
            switch (Job)
            {
                case 0:
                    str = EncodeNakedAbility(in Globals.WarriorBonus) + "/" +
                          EncodeNakedAbility(in CurBonusAbil) + "/" +
                          EncodeNakedAbility(in na);
                    break;
                case 1:
                    str = EncodeNakedAbility(in Globals.WizzardBonus) + "/" +
                          EncodeNakedAbility(in CurBonusAbil) + "/" +
                          EncodeNakedAbility(in na);
                    break;
                case 2:
                    str = EncodeNakedAbility(in Globals.PriestBonus) + "/" +
                          EncodeNakedAbility(in CurBonusAbil) + "/" +
                          EncodeNakedAbility(in na);
                    break;
            }
            SendSocket(Def, str);
        }
    }
}
