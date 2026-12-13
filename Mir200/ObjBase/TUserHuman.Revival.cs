using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;

namespace Mir200
{
    public partial class TUserHuman
    {
        // ------------------------------------------------------------------
        // ResetCharForRevival（ObjBase.pas 8470）：复活时清空全部状态位
        // ------------------------------------------------------------------
        public void ResetCharForRevival()
        {
            for (int i = 0; i < 12; i++)
                StatusArr[i] = 0;
        }

        // ------------------------------------------------------------------
        // Clear_5_9_bugitems（ObjBase.pas 8475）
        // 【事实】5/9 版遗留问题物品：Index >= 164 的一律删除（背包 + 存仓）
        // ------------------------------------------------------------------
        public void Clear_5_9_bugitems()
        {
            for (int i = ItemList.Count - 1; i >= 0; i--)
            {
                var pu = (TUserItemRef)ItemList[i];
                if (pu.Value.Index >= 164)
                    ItemList.Delete(i);
            }

            for (int i = SaveItems.Count - 1; i >= 0; i--)
            {
                var pu = (TUserItemRef)SaveItems[i];
                if (pu.Value.Index >= 164)
                    SaveItems.Delete(i);
            }
        }
    }
}
