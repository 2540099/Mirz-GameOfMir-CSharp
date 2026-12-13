using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// TCreature 说话/系统消息与穿脱校验（ObjBase.pas 2311-2346, 6436-6449, 6498-6526, 6528-6579）。
    /// </summary>
    public partial class TCreature
    {
        public virtual void Say(string saystr)
        {
            SendRefMsg(RM_HEAR, 0, clBlack, clWhite, 0, UserName.Value + ": " + saystr);
        }

        public void SysMsg(string str, int mode)
        {
            switch (mode)
            {
                case 1: SendMsg(this, RM_SYSMESSAGE2, 0, 0, 0, 0, str); break;
                case 2: SendMsg(this, RM_SYSMSG_BLUE, 0, 0, 0, 0, str); break;
                default: SendMsg(this, RM_SYSMESSAGE, 0, 0, 0, 0, str); break;
            }
        }

        public void GroupMsg(string str)
        {
            if (GroupOwner != null)
            {
                for (int i = 0; i < GroupOwner.GroupMembers.Count; i++)
                {
                    var cret = (TCreature)GroupOwner.GroupMembers.Objects[i];
                    cret.SendMsg(this, RM_GROUPMESSAGE, 0, 0, 0, 0, "-" + str);
                }
            }
        }

        public void NilMsg(string str)
        {
            SendMsg(null, RM_HEAR, 0, 0, 0, 0, str);
        }

        /// <summary>procedure TCreature.MakeGhost; —— 变为幽灵并离场。</summary>
        public void MakeGhost()
        {
            BoGhost = true;
            GhostTime = GetTickCount();
            Disappear();
        }

        /// <summary>
        /// function TCreature.FindItemWear (iname: string; var count: integer): PTUserItem;
        /// 返回 UseItems[0..8] 中第一个匹配的物品引用。
        /// </summary>
        public TUserItemRef FindItemWear(string iname, ref int count)
        {
            TUserItemRef result = null;
            count = 0;
            for (int i = 0; i <= 8; i++)
            {
                if (DelphiString.CompareText(Globals.GetStdItemName(UseItems[i].Value.Index), iname) == 0)
                {
                    result = UseItems[i];
                    count++;
                }
            }
            return result;
        }

        /// <summary>
        /// function TCreature.DeletePItemAndSend (pcheckitem: PTUserItem): Boolean;
        /// 原文用「元素地址相等」做身份比较，这里用 ReferenceEquals（方案 A 已保证引用语义）。
        /// 【事实】第二段循环里 Result := TRUE 后并不 exit，继续扫完 UseItems —— 原样保留。
        /// </summary>
        public bool DeletePItemAndSend(TUserItemRef pcheckitem)
        {
            for (int i = 0; i < ItemList.Count; i++)
            {
                if (ReferenceEquals(ItemList[i], pcheckitem))
                {
                    if (RaceServer == RC_USERHUMAN)
                        ((TUserHuman)this).SendDelItem(((TUserItemRef)ItemList[i]).Value);
                    ItemList.Delete(i);
                    return true;
                }
            }

            bool result = false;
            for (int i = 0; i <= 8; i++)
            {
                if (ReferenceEquals(UseItems[i], pcheckitem))
                {
                    if (RaceServer == RC_USERHUMAN)
                        ((TUserHuman)this).SendDelItem(UseItems[i].Value);
                    UseItems[i].Value.Index = 0;
                    result = true;
                }
            }
            return result;
        }

        /// <summary>function TCreature.CanTakeOn (index: integer; ps: PTStdItem): Boolean;</summary>
        public bool CanTakeOn(int index, in TStdItem ps)
        {
            if (ps.StdMode == 10)          // 男性衣服
                if (Sex != 0)
                {
                    SysMsg(Globals.MSG_MALE_DRESS, 0);
                    return false;
                }
            if (ps.StdMode == 11)          // 女性衣服
                if (Sex != 1)
                {
                    SysMsg(Globals.MSG_FEMALE_DRESS, 0);
                    return false;
                }

            if (index == U_WEAPON || index == U_RIGHTHAND)
            {
                if (ps.Weight > WAbil.MaxHandWeight)
                {
                    SysMsg(Globals.MSG_OVERWEIGHT, 0);
                    return false;
                }
            }
            else
            {
                if (ps.Weight + CalcWearWeightEx(index) > WAbil.MaxWearWeight)
                {
                    SysMsg(Globals.MSG_OVERWEIGHT, 0);
                    return false;
                }
            }

            bool result = false;
            switch (ps.Need)
            {
                case 0:                    // 等级
                    if (Abil.Level >= ps.NeedLevel) result = true;
                    break;
                case 1:                    // DC
                    if (HiByte(WAbil.DC) >= ps.NeedLevel) result = true;
                    break;
                case 2:                    // MC
                    if (HiByte(WAbil.MC) >= ps.NeedLevel) result = true;
                    break;
                case 3:                    // SC
                    if (HiByte(WAbil.SC) >= ps.NeedLevel) result = true;
                    break;
            }

            if (!result)
                SysMsg(Globals.MSG_NOT_SUITABLE, 0);
            return result;
        }
    }
}
