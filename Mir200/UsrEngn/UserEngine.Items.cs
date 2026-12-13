using System;
using Mir200.Common;
using Mir200.Compat;

namespace Mir200
{
    /// <summary>
    /// UsrEngn.pas 的基础表查询（StdItemList / DefMagicList）。
    /// 【事实】物品 Index 是 1 基：查表时一律 `index - 1`；Index=0 表示空。
    /// </summary>
    public partial class TUserEngine
    {
        /// <summary>StdItemList（TList of TStdItem，按物品编号顺序）。</summary>
        public TList StdItemList = new TList();

        /// <summary>DefMagicList（TList of TDefMagic）。</summary>
        public TList DefMagicList = new TList();

        /// <summary>UsrEngn.pas 276：GetStdItem（找不到或名字为空返回 null）。</summary>
        public TStdItem? GetStdItem(int index)
        {
            index = index - 1;
            if (index >= 0 && index < StdItemList.Count)
            {
                var it = (TStdItem)StdItemList[index];
                if (it.Name.Value == "") return null;
                return it;
            }
            return null;
        }

        /// <summary>UsrEngn.pas 243：GetStdItemName。</summary>
        public string GetStdItemName(int itemindex)
        {
            itemindex = itemindex - 1;
            if (itemindex >= 0 && itemindex <= StdItemList.Count - 1)
                return ((TStdItem)StdItemList[itemindex]).Name.Value;
            return "";
        }

        /// <summary>UsrEngn.pas 252：GetStdItemIndex（按名字取 1 基编号，找不到 -1）。</summary>
        public int GetStdItemIndex(string itmname)
        {
            if (itmname == "") return -1;
            for (int i = 0; i < StdItemList.Count; i++)
            {
                if (DelphiString.CompareText(((TStdItem)StdItemList[i]).Name.Value, itmname) == 0)
                    return i + 1;
            }
            return -1;
        }

        /// <summary>UsrEngn.pas 267：GetStdItemWeight。</summary>
        public int GetStdItemWeight(int itemindex)
        {
            itemindex = itemindex - 1;
            if (itemindex >= 0 && itemindex <= StdItemList.Count - 1)
                return ((TStdItem)StdItemList[itemindex]).Weight;
            return 0;
        }

        /// <summary>UsrEngn.pas 286：GetStdItemFromName。</summary>
        public TStdItem? GetStdItemFromName(string itmname)
        {
            if (itmname == "") return null;
            for (int i = 0; i < StdItemList.Count; i++)
            {
                if (DelphiString.CompareText(((TStdItem)StdItemList[i]).Name.Value, itmname) == 0)
                    return (TStdItem)StdItemList[i];
            }
            return null;
        }

        // ------------------------------------------------------------------
        // CopyToUserItem（UsrEngn.pas 301）：按 1 基编号造一件满持久物品。
        // 【事实】Index 是 1 基；MakeIndex 来自 TServerMain.GetItemServerIndex。
        // ------------------------------------------------------------------
        public bool CopyToUserItem(int itmindex, ref TUserItem uitem)
        {
            bool Result = false;
            itmindex = itmindex - 1;
            if (itmindex >= 0 && itmindex < StdItemList.Count)
            {
                var pstd = (TStdItem)StdItemList[itmindex];
                uitem.Index = (ushort)(itmindex + 1);
                uitem.MakeIndex = TServerMain.GetItemServerIndex();
                uitem.Dura = pstd.DuraMax;
                uitem.DuraMax = pstd.DuraMax;
                Result = true;
            }
            return Result;
        }

        /// <summary>
        /// CopyToUserItemFromName（UsrEngn.pas 315）：按名字造一件满持久物品。
        /// 【事实】先 FillChar 清空整条记录，再写 Index/MakeIndex/Dura。
        /// </summary>
        public bool CopyToUserItemFromName(string itmname, ref TUserItem uitem)
        {
            bool Result = false;
            if (itmname == "") return false;
            for (int i = 0; i < StdItemList.Count; i++)
            {
                var pstd = (TStdItem)StdItemList[i];
                if (DelphiString.CompareText(pstd.Name.Value, itmname) == 0)
                {
                    uitem = default;
                    uitem.Index = (ushort)(i + 1);
                    uitem.MakeIndex = TServerMain.GetItemServerIndex();
                    uitem.Dura = pstd.DuraMax;
                    uitem.DuraMax = pstd.DuraMax;
                    Result = true;
                    break;
                }
            }
            return Result;
        }

        /// <summary>UsrEngn.pas 1194：GetDefMagic（按名字）。</summary>
        public TDefMagic? GetDefMagic(string magname)
        {
            for (int i = 0; i < DefMagicList.Count; i++)
            {
                var m = (TDefMagic)DefMagicList[i];
                if (DelphiString.CompareText(m.MagicName.Value, magname) == 0)
                    return m;
            }
            return null;
        }

        /// <summary>UsrEngn.pas 1207：GetDefMagicFromId（按 MagicId）。</summary>
        public TDefMagic? GetDefMagicFromId(int id)
        {
            for (int i = 0; i < DefMagicList.Count; i++)
            {
                var m = (TDefMagic)DefMagicList[i];
                if (m.MagicId == id)
                    return m;
            }
            return null;
        }
    }
}
