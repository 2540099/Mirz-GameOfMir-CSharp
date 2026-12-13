using System;
using Mir200.Common;
using Mir200.Compat;

namespace Mir200.Forms
{
    /// <summary>
    /// LocalDB.pas 87-359：装载物品 / 怪物 / 魔法三张基础表。
    ///
    /// 移植口径：台湾 BDE HeroDB 直查 Paradox .DB 的路线，在本移植中改由同名 txt
    /// 转储文本装载；掉落表对齐 BDE 分支，逐怪读 Envir\MonItems\&lt;名&gt;.txt。
    /// 不再走 SQL Server / ODBC。
    /// </summary>
    public partial class TFrmDB
    {
        /// <summary>
        /// LoadStdItems（87）：装载标准物品表。
        /// 返回 1=成功、-100=失败（与原文一致）。
        /// </summary>
        public static int LoadStdItems()
        {
            var mgr = new TItemMgr();
            bool ok = mgr.Load(Globals.UserEngine.StdItemList);
            return ok ? 1 : -100;
        }

        /// <summary>
        /// LoadMonsters（209）：装载怪物表 + 每个怪物的掉落表。
        /// 【事实】掉落表按怪物名逐个读 MonItems 文本并挂到 `ItemList` 上。
        /// 【C# 特有】`MonDefList` 存的是装箱的 `TMonsterInfo`（原文是指针），
        /// 因此挂完 `ItemList` 后要重新装箱写回列表。
        /// </summary>
        public static int LoadMonsters()
        {
            int result = 0;
            var mgr = new TMonsterMgr();
            if (mgr.Load(Globals.UserEngine.MonDefList))
            {
                for (int i = 0; i < Globals.UserEngine.MonDefList.Count; i++)
                {
                    var pm = (TMonsterInfo)Globals.UserEngine.MonDefList[i];
                    pm.ItemList = new TList();

                    LoadMonItems(pm.Name.Value, ref pm.ItemList);

                    Globals.UserEngine.MonDefList[i] = pm;   // 重新装箱
                }
                result = 1;
            }
            return result;
        }

        /// <summary>LoadMagic（300）：装载魔法表。返回 1=成功、0=失败。</summary>
        public static int LoadMagic()
        {
            var mgr = new TMagicMgr();
            return mgr.Load(Globals.UserEngine.DefMagicList) ? 1 : 0;
        }
    }
}
