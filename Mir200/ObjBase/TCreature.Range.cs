using System;
using Mir200.Common;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TCreature
    {
        // M2Share.pas 173：吐痰/喷吐判定表 [方向, ny, nx]
        // 【事实】ObjMon.pas 的 TSpitSpider/TSkeletonSoldier/TDoubleCriticalMonster 直接使用该表，
        //         所以从 private 放宽到 protected。
        protected static readonly byte[,,] SpitMap = new byte[8, 5, 5]
        {
            { {0,0,1,0,0},{0,0,1,0,0},{0,0,0,0,0},{0,0,0,0,0},{0,0,0,0,0} }, // DR_UP
            { {0,0,0,0,1},{0,0,0,1,0},{0,0,0,0,0},{0,0,0,0,0},{0,0,0,0,0} }, // DR_UPRIGHT
            { {0,0,0,0,0},{0,0,0,0,0},{0,0,0,1,1},{0,0,0,0,0},{0,0,0,0,0} }, // DR_RIGHT
            { {0,0,0,0,0},{0,0,0,0,0},{0,0,0,0,0},{0,0,0,1,0},{0,0,0,0,1} }, // DR_DOWNRIGHT
            { {0,0,0,0,0},{0,0,0,0,0},{0,0,0,0,0},{0,0,1,0,0},{0,0,1,0,0} }, // DR_DOWN
            { {0,0,0,0,0},{0,0,0,0,0},{0,0,0,0,0},{0,1,0,0,0},{1,0,0,0,0} }, // DR_DOWNLEFT
            { {0,0,0,0,0},{0,0,0,0,0},{1,1,0,0,0},{0,0,0,0,0},{0,0,0,0,0} }, // DR_LEFT
            { {1,0,0,0,0},{0,1,0,0,0},{0,0,0,0,0},{0,0,0,0,0},{0,0,0,0,0} }, // DR_UPLEFT
        };

        // M2Share.pas 223：十字斩判定表 [方向, ny, nx]
        private static readonly byte[,,] CrossMap = new byte[8, 5, 5]
        {
            { {0,1,1,1,0},{0,0,1,0,0},{0,0,0,0,0},{0,0,0,0,0},{0,0,0,0,0} }, // DR_UP
            { {0,0,0,1,1},{0,0,0,1,1},{0,0,0,0,0},{0,0,0,0,0},{0,0,0,0,0} }, // DR_UPRIGHT
            { {0,0,0,0,0},{0,0,0,0,1},{0,0,0,1,1},{0,0,0,0,1},{0,0,0,0,0} }, // DR_RIGHT
            { {0,0,0,0,0},{0,0,0,0,0},{0,0,0,0,0},{0,0,0,1,1},{0,0,0,1,1} }, // DR_DOWNRIGHT
            { {0,0,0,0,0},{0,0,0,0,0},{0,0,0,0,0},{0,0,1,0,0},{0,1,1,1,0} }, // DR_DOWN
            { {0,0,0,0,0},{0,0,0,0,0},{0,0,0,0,0},{1,1,0,0,0},{1,1,0,0,0} }, // DR_DOWNLEFT
            { {0,0,0,0,0},{1,0,0,0,0},{1,1,0,0,0},{1,0,0,0,0},{0,0,0,0,0} }, // DR_LEFT
            { {1,1,0,0,0},{1,1,0,0,0},{0,0,0,0,0},{0,0,0,0,0},{0,0,0,0,0} }, // DR_UPLEFT
        };

        // ------------------------------------------------------------------
        // TargetInSpitRange（ObjBase.pas 6157）
        // ------------------------------------------------------------------
        public bool TargetInSpitRange(TCreature target, out byte targdir)
        {
            targdir = 0;
            if (target == null) return false;

            if (Math.Abs(target.CX - CX) <= 2 && Math.Abs(target.CY - CY) <= 2)
            {
                int nx = target.CX - CX;
                int ny = target.CY - CY;

                if (Math.Abs(nx) <= 1 && Math.Abs(ny) <= 1)
                {
                    TargetInAttackRange(target, out targdir);
                    return true;
                }

                nx += 2;
                ny += 2;
                if (nx >= 0 && nx <= 4 && ny >= 0 && ny <= 4)
                {
                    targdir = Globals.GetNextDirection(CX, CY, target.CX, target.CY);
                    if (SpitMap[targdir, ny, nx] == 1)
                        return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // TargetInCrossRange（ObjBase.pas 6181）
        // ------------------------------------------------------------------
        public bool TargetInCrossRange(TCreature target, out byte targdir)
        {
            targdir = 0;
            if (target == null) return false;

            if (Math.Abs(target.CX - CX) <= 2 && Math.Abs(target.CY - CY) <= 2)
            {
                int nx = target.CX - CX;
                int ny = target.CY - CY;

                if (Math.Abs(nx) <= 1 && Math.Abs(ny) <= 1)
                {
                    TargetInAttackRange(target, out targdir);
                    return true;
                }

                nx += 2;
                ny += 2;
                if (nx >= 0 && nx <= 4 && ny >= 0 && ny <= 4)
                {
                    targdir = Globals.GetNextDirection(CX, CY, target.CX, target.CY);
                    if (CrossMap[targdir, ny, nx] == 1)
                        return true;
                }
            }
            return false;
        }
    }
}
