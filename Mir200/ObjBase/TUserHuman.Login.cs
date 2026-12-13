using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 登录/进图相关的三个小方法（ObjBase.pas 11756-11778, 13133-13145）
    /// 以及它们依赖的 TCreature.CretInNearXY / GetUserName / GetHungryState。
    ///
    /// 这三个方法打通后，RM_LOGON 与 RM_CHANGEMAP 才能真正发出——客户端才进得了地图。
    /// </summary>
    public partial class TUserHuman
    {
        // ------------------------------------------------------------------
        // GetStartX / GetStartY（13095 / 13100）
        // 【事实】以 Home 坐标为中心 ±2 的 3x3 随机点。
        // ------------------------------------------------------------------
        public int GetStartX()
        {
            return HomeX - 2 + Random(3);
        }

        public int GetStartY()
        {
            return HomeY - 2 + Random(3);
        }

        // ------------------------------------------------------------------
        // SendLogon（11756）
        // ------------------------------------------------------------------
        public virtual void SendLogon()
        {
            Def = MakeDefaultMsg((ushort)SM_LOGON, ObjectId, (ushort)CX, (ushort)CY,
                                 MakeWord(Dir, (byte)Light));

            var wl = new TMessageBodyWL
            {
                lParam1 = Feature(),
                lParam2 = CharStatus,
            };
            if (AllowGroup)
                wl.lTag1 = MakeLong(MakeWord((byte)1, 0), (ushort)0);
            else
                wl.lTag1 = 0;
            wl.lTag2 = 0;

            // 台湾原版：先用 EncodeBuffer 编码成 6Bit 字符串
            byte[] wlBytes = ToRecordBytes(in wl);
            string encodedWl = EDCode.EncodeBuffer(wlBytes, wlBytes.Length);
            SendSocket(Def, encodedWl);
        }

        // ------------------------------------------------------------------
        // SendAreaState（11769）
        // ------------------------------------------------------------------
        public virtual void SendAreaState()
        {
            int n = 0;
            if (PEnvir.FightZone) n = n | AREA_FIGHT;
            if (PEnvir.LawFull) n = n | AREA_SAFE;
            if (BoInFreePKArea) n = n | AREA_FREEPK;
            SendDefMessage(SM_AREASTATE, n, 0, 0, 0, "");
        }

        // ------------------------------------------------------------------
        // GetQueryUserName（13133）
        // ------------------------------------------------------------------
        public void GetQueryUserName(TCreature target, int x, int y)
        {
            if (CretInNearXY(target, x, y))
            {
                int tagcolor = CharColorOf(target);
                Def = MakeDefaultMsg((ushort)SM_USERNAME, TCreature.ObjIdOf(target), (ushort)tagcolor, 0, 0);
                SendSocket(Def, EDCode.EncodeString(target.GetUserName()));
            }
            else
            {
                SendDefMessage(SM_GHOST, TCreature.ObjIdOf(target), x, y, 0, "");
            }
        }
    }

    public partial class TCreature
    {
        // ------------------------------------------------------------------
        // CretInNearXY（5956）
        // ------------------------------------------------------------------
        public bool CretInNearXY(TCreature tagcret, int xx, int yy)
        {
            for (int i = xx - 1; i <= xx + 1; i++)
            {
                for (int j = yy - 1; j <= yy + 1; j++)
                {
                    if (!PEnvir.GetMapXY(i, j, out int pmi)) continue;

                    var pm = PEnvir.MMap[pmi];
                    if (pm.OBJList == null) continue;

                    for (int k = 0; k < pm.OBJList.Count; k++)
                    {
                        var thing = (TAThing)pm.OBJList[k];
                        if (thing.Shape != OS_MOVINGOBJECT) continue;

                        var cret = thing.AObject as TCreature;
                        if (cret != null && !cret.BoGhost && ReferenceEquals(cret, tagcret))
                            return true;
                    }
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // GetUserName（5046）
        // ------------------------------------------------------------------
        public string GetUserName()
        {
            if (RaceServer != RC_USERHUMAN)
            {
                HUtil32.GetValidStrNoVal(UserName.Value, out string result);   // 去掉名字尾部的编号

                if (Master != null)
                {
                    if (!Master.BoSuperviserMode)
                        result = result + "(" + Master.UserName.Value + ")";
                }
                return result;
            }
            else
            {
                string result = UserName.Value;

                if (BoTaiwanEventUser)
                    result = result + "(" + TaiwanEventItemName + ")";

                if (MyGuild != null)
                {
                    if (Globals.IsOurCastle(this))
                    {
                        result = result + "\\" +
                                 Globals.GetGuildName(this) + "(" + Globals.GetCastleName(this) + ")";
                    }
                    else if (Globals.IsCastleUnderAttack(this))
                    {
                        if (BoInFreePKArea || Globals.IsCastleWarArea(this, PEnvir))
                            result = result + "\\" + Globals.GetGuildName(this);
                    }
                }
                return result;
            }
        }

        // ------------------------------------------------------------------
        // GetHungryState（5076）
        // ------------------------------------------------------------------
        public int GetHungryState()
        {
            int result = (int)(HungryState / 1000);
            if (result > 4) result = 4;
            return result;
        }
    }
}
