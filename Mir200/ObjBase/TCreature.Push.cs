using System;
using Mir200.Common;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TCreature
    {
        /// <summary>
        /// CharPushed（5725）：被其他单位挤开。沿 ndir 最多推 pushcount 格。
        /// 【事实】推成功过（flag）后朝向改为 GetBack(ndir)；一次都没推动则保持 ndir。
        /// </summary>
        public int CharPushed(int ndir, int pushcount)
        {
            int Result = 0;
            Dir = (byte)ndir;
            bool flag = false;

            for (int i = 0; i < pushcount; i++)
            {
                Globals.GetFrontPosition(this, out int nx, out int ny);
                if (PEnvir.CanWalk(nx, ny, false))
                {
                    if (PEnvir.MoveToMovingObject(CX, CY, this, nx, ny, false) > 0)
                    {
                        CX = nx;
                        CY = ny;
                        SendRefMsg(RM_PUSH, (ushort)Globals.GetBack(ndir), CX, CY, 0, "");
                        Result++;
                        if (RaceServer >= RC_ANIMAL)
                            WalkTime = WalkTime + 800;
                        flag = true;
                    }
                    else break;
                }
                else break;
            }

            if (flag)
                Dir = (byte)Globals.GetBack(ndir);

            return Result;
        }
    }
}
