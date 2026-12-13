using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;

namespace Mir200
{
    /// <summary>
    /// ObjBase.pas 13491-13786：TUserHuman 的商店/仓库/打造入口。
    /// 客户端 CM_ 包 → 这里找 NPC、校验 15 格距离，再转给 TMerchant。
    /// </summary>
    public partial class TUserHuman
    {
        private static readonly string MSG_TRY_MODE_STORAGE = Globals.Zh("体验模式中您不能使用仓库服务。");   // 體驗模式中您不能使用倉庫服務。

        private static readonly string MSG_CANT_CARRY_MORE = Globals.Zh("无法携带更多东西。");   // 無法攜帶更多東西。

        /// <summary>ServerGetMerchantDlgSelect（13491）：NPC 对话选择。</summary>
        public void ServerGetMerchantDlgSelect(int npcid, string clickstr)
        {
            var npc = Globals.UserEngine.GetMerchant(npcid) as TNormNpc;
            if (npc == null) npc = Globals.UserEngine.GetNpc(npcid) as TNormNpc;
            if (npc != null)
            {
                // 【原文】不可见 NPC 无视距离
                if ((ReferenceEquals(npc.PEnvir, PEnvir) &&
                     Math.Abs(npc.CX - CX) <= 15 && Math.Abs(npc.CY - CY) <= 15) ||
                    npc.BoInvisible)
                {
                    npc.UserSelect(this, clickstr);
                }
            }
        }

        /// <summary>在背包里按 MakeIndex + 名字找物品。</summary>
        private TUserItemRef FindBagItemForNpc(int itemindex, string itemname)
        {
            for (int i = 0; i < ItemList.Count; i++)
            {
                var pu = (TUserItemRef)ItemList[i];
                if (pu.Value.MakeIndex == itemindex &&
                    DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), itemname) == 0)
                    return pu;
            }
            return null;
        }

        /// <summary>ServerGetMerchantQuerySellPrice（13508）：报价卖出价。</summary>
        public void ServerGetMerchantQuerySellPrice(int npcid, int itemindex, string itemname)
        {
            var pu = FindBagItemForNpc(itemindex, itemname);
            if (pu == null) return;

            var npc = Globals.UserEngine.GetMerchant(npcid);
            if (npc == null) return;
            if (ReferenceEquals(npc.PEnvir, PEnvir) &&
                Math.Abs(npc.CX - CX) <= 15 && Math.Abs(npc.CY - CY) <= 15)
            {
                ((TMerchant)npc).QueryPrice(this, pu.Value);
            }
        }

        /// <summary>ServerGetMerchantQueryRepairPrice（13535）：报价修理费。</summary>
        public void ServerGetMerchantQueryRepairPrice(int npcid, int itemindex, string itemname)
        {
            var pu = FindBagItemForNpc(itemindex, itemname);
            if (pu == null) return;

            var npc = Globals.UserEngine.GetMerchant(npcid);
            if (npc == null) return;
            if (ReferenceEquals(npc.PEnvir, PEnvir) &&
                Math.Abs(npc.CX - CX) <= 15 && Math.Abs(npc.CY - CY) <= 15)
            {
                ((TMerchant)npc).QueryRepairCost(this, pu.Value);
            }
        }

        /// <summary>
        /// ServerGetUserSellItem（13562）：卖物品给 NPC。
        /// 【事实】TAIWANEVENTITEM 类物品不能卖；成功后从背包删除。
        /// </summary>
        public void ServerGetUserSellItem(int npcid, int itemindex, string itemname)
        {
            for (int i = 0; i < ItemList.Count; i++)
            {
                var pu = (TUserItemRef)ItemList[i];
                if (pu.Value.MakeIndex != itemindex) continue;
                if (DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), itemname) != 0) continue;

                var npc = Globals.UserEngine.GetMerchant(npcid);
                var pstd = Globals.GetStdItem?.Invoke(pu.Value.Index);
                if (npc != null && pstd != null)
                {
                    if (ReferenceEquals(npc.PEnvir, PEnvir) &&
                        Math.Abs(npc.CX - CX) <= 15 && Math.Abs(npc.CY - CY) <= 15)
                    {
                        if (pstd.Value.StdMode != TAIWANEVENTITEM)
                        {
                            if (((TMerchant)npc).UserSellItem(this, pu.Value))
                            {
                                ItemList.Delete(i);
                                WeightChanged();
                            }
                            else
                                SendMsg(this, RM_USERSELLITEM_FAIL, 0, 0, 0, 0, "");
                        }
                    }
                }
                break;
            }
        }

        /// <summary>ServerGetUserRepairItem（13598）：修理物品。</summary>
        public void ServerGetUserRepairItem(int npcid, int itemindex, string itemname)
        {
            for (int i = 0; i < ItemList.Count; i++)
            {
                var pu = (TUserItemRef)ItemList[i];
                if (pu.Value.MakeIndex != itemindex) continue;
                if (DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), itemname) != 0) continue;

                var npc = Globals.UserEngine.GetMerchant(npcid);
                if (npc != null)
                {
                    if (ReferenceEquals(npc.PEnvir, PEnvir) &&
                        Math.Abs(npc.CX - CX) <= 15 && Math.Abs(npc.CY - CY) <= 15)
                    {
                        ((TMerchant)npc).UserRepairItem(this, pu);
                    }
                }
                break;
            }
        }

        /// <summary>ServerSendStorageItemList（13636）：发仓库物品列表。</summary>
        public void ServerSendStorageItemList(int npcid)
        {
            string data = "";
            for (int i = 0; i < SaveItems.Count; i++)
            {
                var pu = (TUserItemRef)SaveItems[i];
                var ps = Globals.GetStdItem?.Invoke(pu.Value.Index);
                if (ps != null)
                {
                    TStdItem std = ps.Value;
                    Globals.ItemMan.GetUpgradeStdItem(pu.Value, ref std);
                    var citem = new TClientItem
                    {
                        S = std,
                        MakeIndex = pu.Value.MakeIndex,
                        Dura = pu.Value.Dura,
                        DuraMax = pu.Value.DuraMax,
                    };
                    data = data + EDCode.EncodeBuffer(
                        ToRecordBytes(in citem),
                        System.Runtime.CompilerServices.Unsafe.SizeOf<TClientItem>()) + "/";
                }
            }
            Def = MakeDefaultMsg((ushort)SM_SAVEITEMLIST, npcid, 0, 0, (ushort)SaveItems.Count);
            SendSocket(Def, data);
        }

        /// <summary>ServerGetUserStorageItem（13652）：存入仓库。</summary>
        public void ServerGetUserStorageItem(int npcid, int itemindex, string itemname)
        {
            bool flag = false;
            if (DelphiString.Pos(" ", itemname) > 0)
                GetValidStr3(itemname, out itemname, new[] { ' ' });

            if (ApprovalMode != 1)
            {
                for (int i = 0; i < ItemList.Count; i++)
                {
                    var pu = (TUserItemRef)ItemList[i];
                    if (pu.Value.MakeIndex != itemindex) continue;
                    if (DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), itemname) != 0) continue;

                    var npc = Globals.UserEngine.GetMerchant(npcid);
                    var pstd = Globals.GetStdItem?.Invoke(pu.Value.Index);
                    if (npc != null && pstd != null)
                    {
                        if (ReferenceEquals(npc.PEnvir, PEnvir) &&
                            Math.Abs(npc.CX - CX) <= 15 && Math.Abs(npc.CY - CY) <= 15)
                        {
                            if (pstd.Value.StdMode != TAIWANEVENTITEM)
                            {
                                if (SaveItems.Count < MAXSAVELIMIT - 1)
                                {
                                    SaveItems.Add(pu);
                                    ItemList.Delete(i);
                                    WeightChanged();
                                    SendDefMessage(SM_STORAGE_OK, 0, 0, 0, 0, "");
                                    Globals.AddUserLog("1\t" +
                                        MapName.Value + "\t" +
                                        DelphiString.IntToStr(CX) + "\t" +
                                        DelphiString.IntToStr(CY) + "\t" +
                                        UserName.Value + "\t" +
                                        Globals.GetStdItemName(pu.Value.Index) + "\t" +
                                        DelphiString.IntToStr(pu.Value.MakeIndex) + "\t" +
                                        "1\t0");
                                }
                                else
                                    SendDefMessage(SM_STORAGE_FULL, 0, 0, 0, 0, "");
                                flag = true;
                            }
                        }
                    }
                    break;
                }
            }
            else
                SysMsg(MSG_TRY_MODE_STORAGE, 0);

            if (!flag)
                SendDefMessage(SM_STORAGE_FAIL, 0, 0, 0, 0, "");
        }

        /// <summary>ServerGetTakeBackStorageItem（13715）：从仓库取回。</summary>
        public void ServerGetTakeBackStorageItem(int npcid, int itemserverindex, string iname)
        {
            bool flag = false;
            if (ApprovalMode != 1)
            {
                for (int i = 0; i < SaveItems.Count; i++)
                {
                    var pu = (TUserItemRef)SaveItems[i];
                    if (pu.Value.MakeIndex != itemserverindex) continue;
                    if (DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), iname) != 0) continue;

                    var npc = Globals.UserEngine.GetMerchant(npcid);
                    if (npc != null)
                    {
                        if (IsAddWeightAvailable(Globals.GetStdItemWeight(pu.Value.Index)))
                        {
                            if (ReferenceEquals(npc.PEnvir, PEnvir) &&
                                Math.Abs(npc.CX - CX) <= 15 && Math.Abs(npc.CY - CY) <= 15)
                            {
                                if (AddItem(pu))
                                {
                                    SendAddItem(pu.Value);
                                    SaveItems.Delete(i);
                                    SendDefMessage(SM_TAKEBACKSTORAGEITEM_OK, itemserverindex, 0, 0, 0, "");
                                    Globals.AddUserLog("0\t" +
                                        MapName.Value + "\t" +
                                        DelphiString.IntToStr(CX) + "\t" +
                                        DelphiString.IntToStr(CY) + "\t" +
                                        UserName.Value + "\t" +
                                        Globals.GetStdItemName(pu.Value.Index) + "\t" +
                                        DelphiString.IntToStr(pu.Value.MakeIndex) + "\t" +
                                        "1\t0");
                                }
                                else
                                    SendDefMessage(SM_TAKEBACKSTORAGEITEM_FULLBAG, 0, 0, 0, 0, "");
                                flag = true;
                            }
                        }
                        else
                            SysMsg(MSG_CANT_CARRY_MORE, 0);
                    }
                    break;
                }
            }
            else
                SysMsg(MSG_TRY_MODE_STORAGE, 0);

            if (!flag)
                SendDefMessage(SM_TAKEBACKSTORAGEITEM_FAIL, 0, 0, 0, 0, "");
        }

        /// <summary>
        /// ServerGetUserMenuBuy（13758）：购买 / 查询商品明细。
        /// 【事实】交易中直接返回；`CM_USERBUYITEM` 与 `CM_USERGETDETAILITEM` 共用入口。
        /// </summary>
        public void ServerGetUserMenuBuy(int msg, int npcid, int makeIndex, int menuindex, string itemname)
        {
            if (BoDealing) return;
            var npc = Globals.UserEngine.GetMerchant(npcid);
            if (npc == null) return;
            if (!ReferenceEquals(npc.PEnvir, PEnvir) ||
                Math.Abs(npc.CX - CX) > 15 || Math.Abs(npc.CY - CY) > 15) return;

            if (msg == CM_USERBUYITEM)
                ((TMerchant)npc).UserBuyItem(this, itemname, makeIndex);
            if (msg == CM_USERGETDETAILITEM)
                ((TMerchant)npc).UserWantDetailItems(this, itemname, menuindex);
        }

        /// <summary>ServerGetMakeDrug（13777）：炼药/打造。</summary>
        public void ServerGetMakeDrug(int npcid, string itemname)
        {
            var npc = Globals.UserEngine.GetMerchant(npcid);
            if (npc == null) return;
            if (ReferenceEquals(npc.PEnvir, PEnvir) &&
                Math.Abs(npc.CX - CX) <= 15 && Math.Abs(npc.CY - CY) <= 15)
            {
                ((TMerchant)npc).UserMakeNewItem(this, itemname);
            }
        }
    }
}
