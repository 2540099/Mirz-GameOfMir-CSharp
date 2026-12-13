using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TUserHuman
    {
        /// <summary>
        /// procedure TUserHuman.ServerGetOpenDoor（ObjBase.pas 13164-13177）：
        /// 玩家点击 CM_OPENDOOR 时，先在沙巴克场景做城主核心门限制，再交给 UserEngine.OpenDoor。
        /// </summary>
        public void ServerGetOpenDoor(int dx, int dy)
        {
            if (ReferenceEquals(PEnvir, Globals.UserCastle.CastlePEnvir))
            {
                // 【事实】原文 pd 未判空直接取 pd.pCore；Delphi 下会 AV。
                // 【推断】这里按防御式处理：找不到门时跳过核心门检查。
                var pd = PEnvir.FindDoor(dx, dy);
                if (pd != null && ReferenceEquals(Globals.UserCastle.CoreCastlePDoorCore, pd.PCore))
                {
                    if (RaceServer == RC_USERHUMAN)
                    {
                        if (!Globals.UserCastle.CanEnteranceCoreCastle(CX, CY, this))
                            return;   // 不能进入皇宫
                    }
                }
            }

            Globals.UserEngine.OpenDoor(PEnvir, dx, dy);
        }
    }
}
