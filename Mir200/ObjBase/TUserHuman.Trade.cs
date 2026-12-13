using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TUserHuman
    {
        // ------------------------------------------------------------------
        // ResetDeal（ObjBase.pas 13948）：把交易栏里的东西退回背包
        // ------------------------------------------------------------------
        public void ResetDeal()
        {
            if (DealList.Count > 0)
            {
                for (int i = DealList.Count - 1; i >= 0; i--)
                    ItemList.Add(DealList[i]);      // 顺序保持原样（从尾到头逐个加）
                DealList.Clear();
            }
            Gold = Gold + DealGold;
            DealGold = 0;
            BoDealSelect = false;
        }

        // ------------------------------------------------------------------
        // AddDealItem（ObjBase.pas 13994）：通知双方「交易栏新增了一件」
        // ------------------------------------------------------------------
        public void AddDealItem(in TUserItem uitem)
        {
            SendDefMessage(SM_DEALADDITEM_OK, 0, 0, 0, 0, "");
            if (DealCret == null) return;

            var citem = new TClientItem();
            var ps = Globals.GetStdItem?.Invoke(uitem.Index);
            if (ps != null)
            {
                var std = ps.Value;
                Globals.ItemMan.GetUpgradeStdItem(uitem, ref std);
                citem.S = std;
                citem.MakeIndex = uitem.MakeIndex;
                citem.Dura = uitem.Dura;
                citem.DuraMax = uitem.DuraMax;
            }

            var other = (TUserHuman)DealCret;
            var def = MakeDefaultMsg(SM_DEALREMOTEADDITEM, ObjectId, 0, 0, 1);
            other.SendSocket(def, EDCode.EncodeBuffer(ToRecordBytes(in citem), System.Runtime.CompilerServices.Unsafe.SizeOf<TClientItem>()));
            other.DealItemChangeTime = GetTickCount();
            DealItemChangeTime = GetTickCount();
        }

        // ------------------------------------------------------------------
        // DelDealItem（ObjBase.pas 14018）
        // 【事实】与 AddDealItem 只差消息号，且这里**没有** ItemMan.GetUpgradeStdItem 调用
        // ------------------------------------------------------------------
        public void DelDealItem(in TUserItem uitem)
        {
            SendDefMessage(SM_DEALDELITEM_OK, 0, 0, 0, 0, "");
            if (DealCret == null) return;

            var citem = new TClientItem();
            var ps = Globals.GetStdItem?.Invoke(uitem.Index);
            if (ps != null)
            {
                var std = ps.Value;
                citem.S = std;
                citem.MakeIndex = uitem.MakeIndex;
                citem.Dura = uitem.Dura;
                citem.DuraMax = uitem.DuraMax;
            }

            var other = (TUserHuman)DealCret;
            var def = MakeDefaultMsg(SM_DEALREMOTEDELITEM, ObjectId, 0, 0, 1);
            other.SendSocket(def, EDCode.EncodeBuffer(ToRecordBytes(in citem), System.Runtime.CompilerServices.Unsafe.SizeOf<TClientItem>()));
            other.DealItemChangeTime = GetTickCount();
            DealItemChangeTime = GetTickCount();
        }

        // ------------------------------------------------------------------
        // ServerGetDealAddItem（ObjBase.pas 14064）：背包 → 交易栏
        // ------------------------------------------------------------------
        public void ServerGetDealAddItem(int iidx, string iname)
        {
            if (DealCret == null) return;

            // 【事实】原代码是 `if pos(' ', iname) >= 0 then GetValidStr3(iname, iname, [' '])`——
            // pos 找不到时返回 0，0 >= 0 恒真，所以这里**无条件**调用；取的是 dest（第一个词），不是返回值。
            GetValidStr3(iname, out iname, new[] { ' ' });
            bool flag = false;

            if (!((TUserHuman)DealCret).BoDealSelect)
            {
                for (int i = 0; i < ItemList.Count; i++)
                {
                    var pu = (TUserItemRef)ItemList[i];
                    var pstd = Globals.GetStdItem?.Invoke(pu.Value.Index);
                    if (pstd == null) continue;
                    if (pstd.Value.StdMode == TAIWANEVENTITEM) continue;

                    if (pu.Value.MakeIndex != iidx) continue;
                    if (DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), iname) != 0) continue;
                    if (DealList.Count >= MAXDEALITEM) continue;

                    DealList.Add(pu);
                    AddDealItem(pu.Value);
                    ItemList.Delete(i);
                    flag = true;
                    break;
                }
            }

            if (!flag)
                SendDefMessage(SM_DEALADDITEM_FAIL, 0, 0, 0, 0, "");
        }

        // ------------------------------------------------------------------
        // ServerGetDealDelItem（ObjBase.pas 14098）：交易栏 → 背包
        // ------------------------------------------------------------------
        public void ServerGetDealDelItem(int iidx, string iname)
        {
            if (DealCret == null) return;

            // 【事实】原代码是 `if pos(' ', iname) >= 0 then GetValidStr3(iname, iname, [' '])`——
            // pos 找不到时返回 0，0 >= 0 恒真，所以这里**无条件**调用；取的是 dest（第一个词），不是返回值。
            GetValidStr3(iname, out iname, new[] { ' ' });
            bool flag = false;

            if (!((TUserHuman)DealCret).BoDealSelect)
            {
                for (int i = 0; i < DealList.Count; i++)
                {
                    var pu = (TUserItemRef)DealList[i];
                    if (pu.Value.MakeIndex != iidx) continue;
                    if (DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), iname) != 0) continue;

                    ItemList.Add(pu);
                    DelDealItem(pu.Value);
                    DealList.Delete(i);
                    flag = true;
                    break;
                }
            }

            if (!flag)
                SendDefMessage(SM_DEALDELITEM_FAIL, 0, 0, 0, 0, "");
        }

        // ------------------------------------------------------------------
        // ServerGetQueryUserState（ObjBase.pas 14290）：查看他人装备
        // Guild.pas 已移植（ObjGuild/），MyGuild 分支经 Globals.GetGuildName 钩子统一转发。
        // ------------------------------------------------------------------
        public void ServerGetQueryUserState(TCreature who, int xx, int yy)
        {
            if (who == null) return;
            if (!CretInNearXY(who, xx, yy)) return;

            var ustate = new TUserStateInfo();
            ustate.Feature = who.GetRelFeature(this);
            ustate.UserName = who.UserName;
            // GetThisCharColor 见 TCreature.CharColor.cs；此处经 Globals 钩子转发，钩子为空时回退默认名色
            ustate.NameColor = Globals.GetThisCharColor != null
                ? Globals.GetThisCharColor(this, who)
                : who.DefNameColor;

            if (who.MyGuild != null)
                ustate.GuildName = new Mir200.Compat.ShortString14 { Value = Globals.GetGuildName?.Invoke(who) ?? "" };
            ustate.GuildRankName = new Mir200.Compat.ShortString14 { Value = who.GuildRankName };

            // 2003/03/15 装备栏从 8 格扩到 13 格
            for (int i = 0; i <= 12; i++)
            {
                if (who.UseItems[i].Value.Index <= 0) continue;
                var ps = Globals.GetStdItem?.Invoke(who.UseItems[i].Value.Index);
                if (ps == null) continue;

                var std = ps.Value;
                Globals.ItemMan.GetUpgradeStdItem(who.UseItems[i].Value, ref std);

                var citem = new TClientItem
                {
                    S = std,
                    MakeIndex = who.UseItems[i].Value.MakeIndex,
                    Dura = who.UseItems[i].Value.Dura,
                    DuraMax = who.UseItems[i].Value.DuraMax,
                };
                ustate.SetUseItem(i, citem);
            }

            var def = MakeDefaultMsg(SM_SENDUSERSTATE, 0, 0, 0, 1);
            SendSocket(def, EDCode.EncodeBuffer(ToRecordBytes(in ustate),
                       System.Runtime.CompilerServices.Unsafe.SizeOf<TUserStateInfo>()));
        }

        // ------------------------------------------------------------------
        // ServerGetWantMiniMap（ObjBase.pas 14270）
        // ------------------------------------------------------------------
        public void ServerGetWantMiniMap()
        {
            int mini = PEnvir.MiniMap;
            if (mini > 0)
                SendDefMessage(SM_READMINIMAP_OK, 0, mini, 0, 0, "");
            else
                SendDefMessage(SM_READMINIMAP_FAIL, 0, 0, 0, 0, "");
        }

        // ------------------------------------------------------------------
        // ServerGetDealChangeGold（ObjBase.pas 14124）
        // ------------------------------------------------------------------
        public void ServerGetDealChangeGold(int dgold)
        {
            if (dgold < 0)
            {
                SendDefMessage(SM_DEALCHGGOLD_FAIL, DealGold, LoWord(Gold), HiWord(Gold), 0, "");
                return;
            }

            bool flag = false;
            if (ReferenceEquals(GetFrontCret(), DealCret) && DealCret != null)
            {
                var other = (TUserHuman)DealCret;
                if (!other.BoDealSelect)
                {
                    if (Gold + DealGold >= dgold)
                    {
                        Gold = (Gold + DealGold) - dgold;
                        DealGold = dgold;
                        SendDefMessage(SM_DEALCHGGOLD_OK, DealGold, LoWord(Gold), HiWord(Gold), 0, "");

                        other.SendDefMessage(SM_DEALREMOTECHGGOLD, DealGold, 0, 0, 0, "");
                        other.DealItemChangeTime = GetTickCount();

                        flag = true;
                        DealItemChangeTime = GetTickCount();
                    }
                }
            }

            if (!flag)
                SendDefMessage(SM_DEALCHGGOLD_FAIL, DealGold, LoWord(Gold), HiWord(Gold), 0, "");
        }

        // ------------------------------------------------------------------
        // ServerGetDealEnd（ObjBase.pas 14151）：双方确认后交换
        // ------------------------------------------------------------------
        public void ServerGetDealEnd()
        {
            BoDealSelect = true;

            if (DealCret == null) return;
            var other = (TUserHuman)DealCret;

            // 1 秒内改过物品就作废（防"最后一刻换物品"）
            if (GetTickCount() - DealItemChangeTime < 1000 ||
                GetTickCount() - other.DealItemChangeTime < 1000)
            {
                SysMsg(Globals.MSG_DEAL_CHANGED, 0);
                BrokeDeal();
                return;
            }

            if (!other.BoDealSelect)
            {
                SysMsg(Globals.MSG_DEAL_CONFIRM, 1);   // 請要求對方按下交易按鍵。
                other.SysMsg("", 1);
                return;
            }

            // ---- 容量/金币校验 ----
            bool flag = true;
            if (MAXBAGITEM - ItemList.Count < other.DealList.Count) flag = false;
            if (AvailableGold - Gold < other.DealGold) flag = false;
            if (MAXBAGITEM - other.ItemList.Count < DealList.Count) flag = false;
            if (other.AvailableGold - other.Gold < DealGold) flag = false;

            if (!flag)
            {
                BrokeDeal();
                return;
            }

            // ---- 我的物品 → 对方 ----
            for (int i = 0; i < DealList.Count; i++)
            {
                var pu = (TUserItemRef)DealList[i];
                other.AddItem(pu);
                other.SendAddItem(pu.Value);

                var ps = Globals.GetStdItem?.Invoke(pu.Value.Index);
                if (ps != null && !Globals.IsCheapStuff(ps.Value.StdMode))
                    Globals.AddUserLog("8\t" + MapName.Value + "\t" + CX + "\t" + CY + "\t" +
                                       UserName.Value + "\t" + Globals.GetStdItemName(pu.Value.Index) + "\t" +
                                       pu.Value.MakeIndex + "\t1\t" + other.UserName.Value);
            }

            if (DealGold > 0)
            {
                other.Gold += DealGold;
                other.GoldChanged();
                Globals.AddUserLog("8\t" + MapName.Value + "\t" + CX + "\t" + CY + "\t" +
                                   UserName.Value + "\t金\t" + DealGold + "\t1\t" + other.UserName.Value);
            }

            // ---- 对方物品 → 我 ----
            for (int i = 0; i < other.DealList.Count; i++)
            {
                var pu = (TUserItemRef)other.DealList[i];
                AddItem(pu);
                SendAddItem(pu.Value);

                var ps = Globals.GetStdItem?.Invoke(pu.Value.Index);
                if (ps != null && !Globals.IsCheapStuff(ps.Value.StdMode))
                    Globals.AddUserLog("8\t" + other.MapName.Value + "\t" + other.CX + "\t" + other.CY + "\t" +
                                       other.UserName.Value + "\t" + Globals.GetStdItemName(pu.Value.Index) + "\t" +
                                       pu.Value.MakeIndex + "\t1\t" + UserName.Value);
            }

            if (other.DealGold > 0)
            {
                Gold += other.DealGold;
                GoldChanged();
                Globals.AddUserLog("8\t" + other.MapName.Value + "\t" + other.CX + "\t" + other.CY + "\t" +
                                   other.UserName.Value + "\t金\t" + other.DealGold + "\t1\t" + UserName.Value);
            }

            // ---- 双方收尾 ----
            other.SendDefMessage(SM_DEALSUCCESS, 0, 0, 0, 0, "");
            other.SysMsg(Globals.MSG_DEAL_OK, 1);
            other.DealCret = null;
            other.BoDealing = false;
            other.DealList.Clear();
            other.DealGold = 0;

            SendDefMessage(SM_DEALSUCCESS, 0, 0, 0, 0, "");
            SysMsg(Globals.MSG_DEAL_OK, 1);
            DealCret = null;
            BoDealing = false;
            DealList.Clear();
            DealGold = 0;
        }

        // ------------------------------------------------------------------
        // StartDeal（ObjBase.pas 13963）
        // ------------------------------------------------------------------
        public void StartDeal(TUserHuman who)
        {
            BoDealing = true;
            DealCret = who;
            ResetDeal();
            SendDefMessage(SM_DEALMENU, 0, 0, 0, 0, who.UserName.Value);
            DealItemChangeTime = GetTickCount();
        }

        // ------------------------------------------------------------------
        // ServerGetDealTry（ObjBase.pas 13924）：发起交易
        // 必须「面对面」：我前方是他，他前方也是我
        // ------------------------------------------------------------------
        public void ServerGetDealTry(string withwho)
        {
            if (BoDealing) return;

            var cret = GetFrontCret();
            if (cret != null && !ReferenceEquals(cret, this))
            {
                if (ReferenceEquals(cret.GetFrontCret(), this) && !cret.BoDealing)
                {
                    if (cret.RaceServer == RC_USERHUMAN)
                    {
                        var other = (TUserHuman)cret;
                        if (other.BoExchangeAvailable)
                        {
                            other.SysMsg(UserName.Value + "  " + Globals.MSG_DEAL_WANT, 1);
                            SysMsg(other.UserName.Value + "  " + Globals.MSG_DEAL_WANT, 1);
                            StartDeal(other);
                            other.StartDeal(this);
                        }
                        else
                            SysMsg(Globals.MSG_DEAL_UNABLE, 1);
                    }
                }
                else
                    SendDefMessage(SM_DEALTRY_FAIL, 0, 0, 0, 0, "");
            }
            else
                SendDefMessage(SM_DEALTRY_FAIL, 0, 0, 0, 0, "");
        }

        // ------------------------------------------------------------------
        // ServerGetDealCancel（ObjBase.pas 13989）：客户端点「取消交易」
        // ------------------------------------------------------------------
        public void ServerGetDealCancel()
        {
            BrokeDeal();
        }

        // ------------------------------------------------------------------
        // BrokeDeal（ObjBase.pas 13972）：中断交易（双向）
        // ------------------------------------------------------------------
        public void BrokeDeal()
        {
            if (!BoDealing) return;

            BoDealing = false;
            SendDefMessage(SM_DEALCANCEL, 0, 0, 0, 0, "");

            if (DealCret != null)
            {
                var other = (TUserHuman)DealCret;
                other.DealCret = null;
                if (other.DealCret != null)     // 【事实】原代码先置 nil 再判空，这个分支永远不成立
                    other.BrokeDeal();
            }
            DealCret = null;

            ResetDeal();
            SysMsg(Globals.MSG_DEALCANCEL, 1);
            DealItemChangeTime = GetTickCount();
        }
    }
}
