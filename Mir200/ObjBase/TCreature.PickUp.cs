using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// TCreature 金币与拾取（ObjBase.pas 4038-4054, 6809-6937）。
    /// </summary>
    public partial class TCreature
    {
        /// <summary>function TCreature.IncGold (igold: integer): Boolean;</summary>
        public bool IncGold(int igold)
        {
            if ((long)Gold + igold <= AvailableGold)
            {
                Gold += igold;
                return true;
            }
            return false;
        }

        /// <summary>function TCreature.DecGold (igold: integer): Boolean;</summary>
        public bool DecGold(int igold)
        {
            if ((long)Gold - igold >= 0)
            {
                Gold -= igold;
                return true;
            }
            return false;
        }

        private bool CanPickup(object ownership)
            => ownership == null || ReferenceEquals(ownership, this);

        private bool CanGroupPickup(object ownership)
        {
            if (GroupOwner != null)
            {
                for (int i = 0; i < GroupOwner.GroupMembers.Count; i++)
                {
                    var cret = (TCreature)GroupOwner.GroupMembers.Objects[i];
                    if (ReferenceEquals(cret, ownership)) return true;
                }
            }
            return false;
        }

        /// <summary>function TCreature.PickUp: Boolean;</summary>
        public bool PickUp()
        {
            if (BoDealing) return false;   // 交易中不能捡

            TUserHuman hum = null;
            var pmi = PEnvir.GetItem(CX, CY);
            if (pmi != null)
            {
                // 超过保护时间，清除归属
                if (GetTickCount() - pmi.Value.Droptime > ANTI_MUKJA_DELAY)
                    pmi.Value.Ownership = null;

                if (CanPickup(pmi.Value.Ownership) || CanGroupPickup(pmi.Value.Ownership))
                {
                    if (DelphiString.CompareText(pmi.Value.Name.Value, Globals.GOLD_ITEM_NAME) == 0)
                    {
                        // ---- 金币 ----
                        if (PEnvir.DeleteFromMap(CX, CY, OS_ITEMOBJECT, pmi) == 1)
                        {
                            if (IncGold(pmi.Value.Count))
                            {
                                SendRefMsg(RM_ITEMHIDE, 0, pmi.Id, CX, CY, "");
                                Globals.AddUserLog("4\t" +
                                    MapName.Value + "\t" +
                                    DelphiString.IntToStr(CX) + "\t" +
                                    DelphiString.IntToStr(CY) + "\t" +
                                    UserName.Value + "\t" +
                                    Globals.GOLD_ITEM_NAME + "\t" +
                                    DelphiString.IntToStr(pmi.Value.Count) + "\t" +
                                    "1\t" + "0");
                                GoldChanged();
                            }
                            else
                            {
                                PEnvir.AddToMap(CX, CY, OS_ITEMOBJECT, pmi);
                            }
                        }
                    }
                    else if (IsEnoughBag())
                    {
                        // ---- 普通物品 ----
                        if (PEnvir.DeleteFromMap(CX, CY, OS_ITEMOBJECT, pmi) == 1)
                        {
                            var pu = new TUserItemRef(pmi.Value.useritem);
                            var ps = Globals.GetStdItem?.Invoke(pu.Value.Index);
                            if (ps.HasValue && IsAddWeightAvailable(Globals.GetStdItemWeight(pu.Value.Index)))
                            {
                                SendMsg(this, RM_ITEMHIDE, 0, pmi.Id, CX, CY, "");
                                AddItem(pu);

                                // 地图任务触发
                                if (PEnvir.HasMapQuest())
                                {
                                    string dropername = "";
                                    if (pmi.Value.Droper != null)
                                        dropername = ((TCreature)pmi.Value.Droper).UserName.Value;
                                    object questnpc = PEnvir.GetMapQuest(this, dropername, ps.Value.Name.Value, false);
                                    if (questnpc != null)
                                        Globals.QuestNpcUserCall?.Invoke(questnpc, this);
                                }

                                if (!Globals.IsCheapStuff(ps.Value.StdMode))
                                {
                                    Globals.AddUserLog("4\t" +
                                        MapName.Value + "\t" +
                                        DelphiString.IntToStr(CX) + "\t" +
                                        DelphiString.IntToStr(CY) + "\t" +
                                        UserName.Value + "\t" +
                                        Globals.GetStdItemName(pu.Value.Index) + "\t" +
                                        DelphiString.IntToStr(pu.Value.MakeIndex) + "\t" +
                                        "1\t" + "0");
                                }

                                if (RaceServer == RC_USERHUMAN)
                                {
                                    if (this is TUserHuman h)
                                    {
                                        hum = h;
                                        hum.SendAddItem(pu.Value);
                                    }
                                }

                                if (ps.Value.StdMode == TAIWANEVENTITEM)   // 台湾活动物品
                                {
                                    if (hum != null)
                                    {
                                        hum.TaiwanEventItemName = ps.Value.Name.Value;
                                        hum.BoTaiwanEventUser = true;
                                        StatusArr[STATE_BLUECHAR] = 60000;
                                        CharStatus = GetCharStatus();
                                        CharStatusChanged();
                                        Light = GetMyLight();
                                        SendRefMsg(RM_CHANGELIGHT, 0, 0, 0, 0, "");
                                        UserNameChanged();
                                    }
                                }
                                return true;
                            }
                            else
                            {
                                // 负重不足：还原到地图
                                PEnvir.AddToMap(CX, CY, OS_ITEMOBJECT, pmi);
                            }
                        }
                    }
                }
                else
                {
                    SysMsg(Globals.MSG_CANNOT_PICK, 0);
                }
            }
            return false;
        }
    }
}
