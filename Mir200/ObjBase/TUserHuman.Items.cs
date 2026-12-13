using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 装备/使用指令（ObjBase.pas 13180-13429）。
    ///
    /// CM_TAKEONITEM / CM_TAKEOFFITEM / CM_EAT 的服务端处理。
    /// 穿脱的全部校验（IsTakeOnAvailable → CanTakeOn → 诅咒/不可卸/不可脱）逐条保留。
    /// </summary>
    public partial class TUserHuman
    {
        private static readonly string IT_CANTOFF =
            Globals.Zh("您的武器无法卸除"); // 您的武器無法卸除

        private static readonly string IT_LONGHIT_ON =
            Globals.Zh("使用刺杀剑术");   // 使用刺殺劍術
        private static readonly string IT_LONGHIT_OFF =
            Globals.Zh("不使用刺杀剑术"); // 不使用刺殺劍術
        // 字节取自原文 ObjBase.pas:2929/2931（使用半月劍法。）与 2938/2940（使用狂風斬。）
        private static readonly string IT_WIDEHIT_ON =
            Globals.Zh("使用半月剑法。");   // 使用半月劍法。
        private static readonly string IT_WIDEHIT_OFF =
            Globals.Zh("不使用半月剑法。"); // 不使用半月劍法。
        private static readonly string IT_CROSSHIT_ON =
            Globals.Zh("使用狂风斩。");   // 使用狂風斬。
        private static readonly string IT_CROSSHIT_OFF =
            Globals.Zh("不使用狂风斩。"); // 不使用狂風斬。

        // ------------------------------------------------------------------
        // ServerGetTakeOnItem（13180）
        // ------------------------------------------------------------------
        public void ServerGetTakeOnItem(byte where, int svindex, string itmname)
        {
            int bagindex = -1;
            TUserItemRef targpu = null;
            TStdItem? ps = null;
            int ecount = 0;

            for (int i = 0; i < ItemList.Count; i++)
            {
                var pu = (TUserItemRef)ItemList[i];
                if (pu.Value.MakeIndex == svindex)
                {
                    ps = Globals.GetStdItem?.Invoke(pu.Value.Index);
                    if (ps != null && DelphiString.CompareText(ps.Value.Name.Value, itmname) == 0)
                    {
                        bagindex = i;
                        targpu = pu;
                        break;
                    }
                }
            }

            if (ps != null && targpu != null)
            {
                if (Globals.IsTakeOnAvailable(where, ps.Value))
                {
                    TStdItem std = ps.Value;
                    Globals.ItemMan.GetUpgradeStdItem(targpu.Value, ref std);

                    if (CanTakeOn(where, std))
                    {
                        TUserItemRef pu = null;

                        if (UseItems[where].Value.Index > 0)
                        {
                            TStdItem? ps2 = Globals.GetStdItem?.Invoke(UseItems[where].Value.Index);

                            // 已穿戴物品的卸下限制
                            if (ps2 != null && IsWeaponLikeMode(ps2.Value.StdMode))
                            {
                                if (!BoNextTimeFreeCurseItem && UseItems[where].Value.Desc[7] != 0)
                                {
                                    SysMsg(IT_CANTOFF, 0);
                                    ecount = -4;
                                    goto finish;
                                }
                            }
                            if (ps2 != null)
                            {
                                if (!BoNextTimeFreeCurseItem && (ps2.Value.ItemDesc & IDC_UNABLETAKEOFF) != 0)
                                {
                                    SysMsg(IT_CANTOFF, 0);
                                    ecount = -4;
                                    goto finish;
                                }
                                if ((ps2.Value.ItemDesc & IDC_NEVERTAKEOFF) != 0)
                                {
                                    SysMsg(IT_CANTOFF, 0);
                                    ecount = -4;
                                    goto finish;
                                }
                            }

                            pu = new TUserItemRef(UseItems[where].Value);
                        }

                        // 戒指类：新装备的 Desc[8]（未鉴定标记）清除
                        if (IsWeaponLikeMode(ps.Value.StdMode))
                        {
                            if (targpu.Value.Desc[8] != 0)
                                targpu.Value.Desc[8] = 0;
                        }

                        UseItems[where].Value = targpu.Value;
                        DelItemIndex(bagindex);

                        if (pu != null)
                        {
                            if (AddItem(pu))
                                SendAddItem(pu.Value);
                        }

                        RecalcAbilitys();
                        SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
                        SendMsg(this, RM_SUBABILITY, 0, 0, 0, 0, "");
                        SendDefMessage(SM_TAKEON_OK, Feature(), 0, 0, 0, "");
                        FeatureChanged();
                        ecount = 1;
                    }
                    else
                    {
                        ecount = -1;
                    }
                }
                else
                {
                    ecount = -2;
                }
            }

        finish:
            if (ecount <= 0)
                SendDefMessage(SM_TAKEON_FAIL, ecount, 0, 0, 0, "");
        }

        // ------------------------------------------------------------------
        // ServerGetTakeOffItem（13269）
        // ------------------------------------------------------------------
        public void ServerGetTakeOffItem(byte where, int svindex, string itmname)
        {
            int ecount = 0;

            if (!BoDealing && where >= 0 && where <= 12)
            {
                if (UseItems[where].Value.Index > 0)
                {
                    if (UseItems[where].Value.MakeIndex == svindex)
                    {
                        TStdItem? ps = Globals.GetStdItem?.Invoke(UseItems[where].Value.Index);

                        if (ps != null && IsWeaponLikeMode(ps.Value.StdMode))
                        {
                            if (!BoNextTimeFreeCurseItem && UseItems[where].Value.Desc[7] != 0)
                            {
                                SysMsg(IT_CANTOFF, 0);
                                ecount = -4;
                                goto finish;
                            }
                        }
                        if (ps != null)
                        {
                            if (!BoNextTimeFreeCurseItem && (ps.Value.ItemDesc & IDC_UNABLETAKEOFF) != 0)
                            {
                                SysMsg(IT_CANTOFF, 0);
                                ecount = -4;
                                goto finish;
                            }
                            if ((ps.Value.ItemDesc & IDC_NEVERTAKEOFF) != 0)
                            {
                                SysMsg(IT_CANTOFF, 0);
                                ecount = -4;
                                goto finish;
                            }

                            if (DelphiString.CompareText(ps.Value.Name.Value, itmname) == 0)
                            {
                                var pu = new TUserItemRef(UseItems[where].Value);
                                if (AddItem(pu))
                                {
                                    UseItems[where].Value.Index = 0;
                                    SendDefMessage(SM_TAKEOFF_OK, Feature(), 0, 0, 0, "");
                                    SendAddItem(pu.Value);
                                    RecalcAbilitys();
                                    SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
                                    SendMsg(this, RM_SUBABILITY, 0, 0, 0, 0, "");
                                    FeatureChanged();
                                }
                                else
                                {
                                    ecount = -3;
                                }
                            }
                        }
                    }
                }
                else
                {
                    ecount = -2;
                }
            }
            else
            {
                ecount = -1;
            }

        finish:
            if (ecount <= 0)
                SendDefMessage(SM_TAKEOFF_FAIL, ecount, 0, 0, 0, "");
        }

        /// <summary>原代码里反复出现的 StdMode 集合 [15,19,20,21,22,23,24,26,52,53,54]。</summary>
        private static bool IsWeaponLikeMode(int stdmode)
            => stdmode == 15 || stdmode == 19 || stdmode == 20 || stdmode == 21 || stdmode == 22 ||
               stdmode == 23 || stdmode == 24 || stdmode == 26 || stdmode == 52 || stdmode == 53 ||
               stdmode == 54;

        // ------------------------------------------------------------------
        // ServerGetEatItem（13334）
        // ------------------------------------------------------------------
        public void ServerGetEatItem(int svindex, string itmname)
        {
            bool flag = false;
            TUserItem ui = default;

            if (!Death)
            {
                for (int i = 0; i < ItemList.Count; i++)
                {
                    var pu = (TUserItemRef)ItemList[i];
                    if (pu.Value.MakeIndex != svindex) continue;

                    TStdItem? ps = Globals.GetStdItem?.Invoke(pu.Value.Index);
                    ui = pu.Value;
                    if (ps == null) break;

                    switch (ps.Value.StdMode)
                    {
                        case 0:
                        case 1:
                        case 2:
                        case 3:
                            if (EatItem(ps.Value, pu))
                            {
                                ItemList.Delete(i);
                                flag = true;
                            }
                            break;

                        case 4:   // 技能书
                            if (ReadBook(ps.Value))
                            {
                                ItemList.Delete(i);
                                flag = true;

                                if (PLongHitSkill != null && !BoAllowLongHit)
                                {
                                    SetAllowLongHit(true);
                                    SendSocket(null, "+LNG");
                                }
                                if (PWideHitSkill != null && !BoAllowWideHit)
                                {
                                    SetAllowWideHit(true);
                                    SendSocket(null, "+WID");
                                }
                                if (PCrossHitSkill != null && !BoAllowCrossHit)
                                {
                                    SetAllowCrossHit(true);
                                    SendSocket(null, "+CRS");
                                }
                            }
                            break;

                        case 31:  // 解封药水（一次给 6 个）
                            if (ItemList.Count + 6 - 1 <= MAXBAGITEM)
                            {
                                ItemList.Delete(i);
                                UnbindPotionUnit(Globals.GetUnbindItemName(ps.Value.Shape), 6);
                                flag = true;
                            }
                            break;
                    }
                    break;
                }
            }

            if (flag)
            {
                WeightChanged();
                SendDefMessage(SM_EAT_OK, 0, 0, 0, 0, "");
                Globals.AddUserLog("11\t" +
                                   MapName.Value + "\t" +
                                   DelphiString.IntToStr(CX) + "\t" +
                                   DelphiString.IntToStr(CY) + "\t" +
                                   UserName.Value + "\t" +
                                   Globals.GetStdItemName(ui.Index) + "\t" +
                                   DelphiString.IntToStr(ui.MakeIndex) + "\t" +
                                   DelphiString.IntToStr(RaceServer == RC_USERHUMAN ? 1 : 0) + "\t0");
            }
            else
            {
                SendDefMessage(SM_EAT_FAIL, 0, 0, 0, 0, "");
            }
        }

        private void UnbindPotionUnit(string itmname, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var pui = new TUserItemRef();
                if (Globals.CopyToUserItemFromName != null && Globals.CopyToUserItemFromName(itmname, ref pui.Value))
                {
                    ItemList.Add(pui);
                    if (RaceServer == RC_USERHUMAN)
                        SendAddItem(pui.Value);
                }
            }
        }

        // ------------------------------------------------------------------
        // SetAllowLongHit / SetAllowWideHit / SetAllowCrossHit
        // ------------------------------------------------------------------
        public void SetAllowLongHit(bool boallow)
        {
            BoAllowLongHit = boallow;
            SysMsg(boallow ? IT_LONGHIT_ON : IT_LONGHIT_OFF, 1);
        }

        public void SetAllowWideHit(bool boallow)
        {
            BoAllowWideHit = boallow;
            SysMsg(boallow ? IT_WIDEHIT_ON : IT_WIDEHIT_OFF, 1);
        }

        public void SetAllowCrossHit(bool boallow)
        {
            BoAllowCrossHit = boallow;
            SysMsg(boallow ? IT_CROSSHIT_ON : IT_CROSSHIT_OFF, 1);
        }
    }
}
