using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// TCreature 背包与负重（ObjBase.pas 4056-4086, 6369-6496）。
    /// </summary>
    public partial class TCreature
    {
        /// <summary>function TCreature.CalcBagWeight: integer;</summary>
        public int CalcBagWeight()
        {
            int w = 0;
            for (int i = 0; i < ItemList.Count; i++)
            {
                var ps = Globals.GetStdItem?.Invoke(((TUserItemRef)ItemList[i]).Value.Index);
                if (ps.HasValue) w += ps.Value.Weight;
            }
            return w;
        }

        /// <summary>function TCreature.CalcWearWeightEx (windex: integer): integer;</summary>
        public int CalcWearWeightEx(int windex)
        {
            int w = 0;
            for (int i = 0; i <= 12; i++)     // 8 -> 12
            {
                if (windex == -1 || (i != windex && i != U_WEAPON && i != U_RIGHTHAND))
                {
                    var ps = Globals.GetStdItem?.Invoke(UseItems[i].Value.Index);
                    if (ps.HasValue) w += ps.Value.Weight;
                }
            }
            return w;
        }

        public bool IsEnoughBag() => ItemList.Count < MAXBAGITEM;

        public void WeightChanged()
        {
            WAbil.Weight = (ushort)CalcBagWeight();
            UpdateMsg(this, RM_WEIGHTCHANGED, 0, 0, 0, 0, "");
        }

        public void GoldChanged()
        {
            if (RaceServer == RC_USERHUMAN)
                UpdateMsg(this, RM_GOLDCHANGED, 0, 0, 0, 0, "");
        }

        public void HealthSpellChanged()
        {
            if (RaceServer == RC_USERHUMAN)
                UpdateMsg(this, RM_HEALTHSPELLCHANGED, 0, 0, 0, 0, "");
            if (BoOpenHealth)
                SendRefMsg(RM_HEALTHSPELLCHANGED, 0, 0, 0, 0, "");
        }

        public bool IsAddWeightAvailable(int addweight)
            => WAbil.Weight + addweight <= WAbil.MaxWeight;

        public TUserItemRef FindItemName(string iname)
        {
            for (int i = 0; i < ItemList.Count; i++)
            {
                var pu = (TUserItemRef)ItemList[i];
                if (DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), iname) == 0)
                    return pu;
            }
            return null;
        }

        public TUserItemRef FindItemNameEx(string iname, out int count, out int durasum, out int duratop)
        {
            TUserItemRef result = null;
            durasum = 0;
            duratop = 0;
            count = 0;

            for (int i = 0; i < ItemList.Count; i++)
            {
                var pu = (TUserItemRef)ItemList[i];
                if (DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), iname) == 0)
                {
                    if (pu.Value.Dura > duratop)
                    {
                        duratop = pu.Value.Dura;
                        result = pu;
                    }
                    durasum += pu.Value.Dura;
                    if (result == null) result = pu;
                    count++;
                }
            }
            return result;
        }

        public bool CanAddItem() => ItemList.Count < MAXBAGITEM;

        /// <summary>AddItem —— pu 由调用方 new 好（引用语义，与原文一致）。</summary>
        public bool AddItem(TUserItemRef pu)
        {
            if (ItemList.Count < MAXBAGITEM)
            {
                ItemList.Add(pu);
                WeightChanged();
                return true;
            }
            return false;
        }

        public bool DelItem(int svindex, string iname)
        {
            bool result = false;
            for (int i = 0; i < ItemList.Count; i++)
            {
                var pu = (TUserItemRef)ItemList[i];
                if (pu.Value.MakeIndex == svindex)
                {
                    if (DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), iname) == 0)
                    {
                        ItemList.Delete(i);
                        result = true;
                        break;
                    }
                }
            }
            if (result) WeightChanged();
            return result;
        }

        /// <summary>
        /// DelItemIndex。
        /// 【事实】原文从不把 Result 置 TRUE（只删不加），这里照原样保留。
        /// </summary>
        public bool DelItemIndex(int bagindex)
        {
            if (bagindex >= 0 && bagindex < ItemList.Count)
            {
                ItemList.Delete(bagindex);
            }
            return false;
        }
    }
}
