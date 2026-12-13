using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjNpc.pas 196-204 / 3268-3315：TTrainer —— 练功稻草人。
    /// 每次被打（RM_STRUCK/RM_MAGSTRUCK 且由自己发出）累加伤害并报数；
    /// 3 秒无新伤害后报总计并清零。
    /// 【事实】RunMsg 原文**没有**调用 inherited，因此其它消息被吞掉。
    /// </summary>
    public class TTrainer : TNormNpc
    {
        private uint strucktime;
        private int damagesum;
        private int struckcount;

        private static readonly string MSG_DAMAGE_IS =
            Globals.Zh("破坏力为");   // 破壞力為
        private static readonly string MSG_AVERAGE_IS =
            Globals.Zh("平均值为");   // 平均值為
        private static readonly string MSG_TOTAL_DAMAGE_IS =
            Globals.Zh("总破坏力为");  // 總破壞力為
        private static readonly string MSG_AVERAGE_DAMAGE_IS =
            Globals.Zh("平均破坏力为");
            // 平均破壞力為

        public TTrainer()
        {
            strucktime = GetTickCount();
            damagesum = 0;
            struckcount = 0;
        }

        public override void RunMsg(TMessageInfo msg)
        {
            switch (msg.Ident)
            {
                case RM_STRUCK:
                case RM_MAGSTRUCK:
                    if (ReferenceEquals(msg.sender, this) && msg.lParam3 != 0)
                    {
                        damagesum += msg.wParam;
                        strucktime = GetTickCount();
                        struckcount++;
                        Say(MSG_DAMAGE_IS + DelphiString.IntToStr(msg.wParam) + ", " +
                            MSG_AVERAGE_IS + DelphiString.IntToStr(damagesum / struckcount));
                    }
                    break;
            }
            // 【原文】没有 inherited RunMsg：其余消息不处理
        }

        public override void Run()
        {
            if (struckcount > 0)
            {
                if (GetTickCount() - strucktime > 3u * 1000)
                {
                    Say(MSG_TOTAL_DAMAGE_IS + DelphiString.IntToStr(damagesum) + " " +
                        MSG_AVERAGE_DAMAGE_IS + DelphiString.IntToStr(damagesum / struckcount));
                    struckcount = 0;
                    damagesum = 0;
                }
            }
            base.Run();
        }
    }
}
