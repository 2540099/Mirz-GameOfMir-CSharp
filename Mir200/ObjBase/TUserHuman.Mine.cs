using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjBase.pas 9073-9249：挖矿（GetRandomMineral / GetRandomGems / DigUpMine）。
    /// 鹤嘴锄（Weapon.Shape = 19）对不可走格子的 HeavyHit 进入这里。
    /// </summary>
    public partial class TUserHuman
    {
        // 原文硬编码的物品名（不是 !setup.txt 的 Names 配置项）
        private static readonly string MINE_BLACK_IRON =
            Globals.Zh("黑铁矿石");   // 黑鐵礦石
        private static readonly string MINE_COPPER =
            Globals.Zh("铜矿");                           // 銅礦

        private static int GetMinePurity()
        {
            int result = 3000 + Random(13000);
            if (Random(20) == 0)
                result += Random(10000);
            return result;
        }

        /// <summary>造一件矿石并塞进背包；失败时不留下半成品。</summary>
        private void GiveMineItem(string iname)
        {
            var pi = new TUserItemRef();
            pi.Value = default;
            if (Globals.CopyToUserItemFromName != null &&
                Globals.CopyToUserItemFromName(iname, ref pi.Value))
            {
                pi.Value.Dura = (ushort)GetMinePurity();
                ItemList.Add(pi);
                WeightChanged();
                SendAddItem(pi.Value);
            }
            // 原文失败分支 Dispose(pi)：C# 交给 GC
        }

        /// <summary>
        /// procedure TUserHuman.GetRandomMineral（9073）：
        /// Random(120)：1..2 金矿 / 3..20 银矿 / 21..45 铁矿 / 46..56 黑铁矿石 / else 铜矿。
        /// </summary>
        public void GetRandomMineral()
        {
            if (ItemList.Count >= MAXBAGITEM) return;

            switch (Random(120))
            {
                case 1:
                case 2:
                    GiveMineItem(Globals.__GoldStone);
                    break;
                case int n when n >= 3 && n <= 20:
                    GiveMineItem(Globals.__SilverStone);
                    break;
                case int n when n >= 21 && n <= 45:
                    GiveMineItem(Globals.__SteelStone);
                    break;
                case int n when n >= 46 && n <= 56:
                    GiveMineItem(MINE_BLACK_IRON);
                    break;
                default:
                    GiveMineItem(MINE_COPPER);
                    break;
            }
        }

        /// <summary>
        /// procedure TUserHuman.GetRandomGems（9149）：
        /// Random(120)：1..2 Gem1 / 3..20 Gem2 / 21..45 Gem4 / else Gem3。
        /// 【事实】Gem3 是 default 分支，不是按编号顺序。
        /// </summary>
        public void GetRandomGems()
        {
            if (ItemList.Count >= MAXBAGITEM) return;

            switch (Random(120))
            {
                case 1:
                case 2:
                    GiveMineItem(Globals.__Gem1Stone);
                    break;
                case int n when n >= 3 && n <= 20:
                    GiveMineItem(Globals.__Gem2Stone);
                    break;
                case int n when n >= 21 && n <= 45:
                    GiveMineItem(Globals.__Gem4Stone);
                    break;
                default:
                    GiveMineItem(Globals.__Gem3Stone);
                    break;
            }
        }

        /// <summary>
        /// function TUserHuman.DigUpMine（9214）：
        /// 矿点计数减一；1/4 概率在脚下生成/扩大石堆，1/12 概率额外掉矿；
        /// 成功时扣武器耐久并回 TRUE。矿点耗尽且超过 10 分钟则补充。
        /// 无论成功与否都广播 RM_HEAVYHIT（desc 为空或 "1"）。
        /// </summary>
        public bool DigUpMine(int x, int y)
        {
            bool Result = false;
            string desc = "";

            var ev = PEnvir.GetEvent(x, y) as TEvent;
            if (ev != null)
            {
                if (ev.EventType == ET_MINE || ev.EventType == ET_MINE2)
                {
                    var mine = (TStoneMineEvent)ev;
                    if (mine.MineCount > 0)
                    {
                        mine.MineCount--;

                        if (Random(4) == 0)   // 挖到
                        {
                            var ev2 = PEnvir.GetEvent(CX, CY) as TEvent;
                            if (ev2 == null)
                            {
                                ev2 = new TPileStones(PEnvir, CX, CY, ET_PILESTONES, 5 * 60 * 1000, true);
                                Globals.EventMan.AddEvent(ev2);
                            }
                            else
                            {
                                if (ev2.EventType == ET_PILESTONES)
                                    ((TPileStones)ev2).EnlargePile();
                            }

                            if (Random(12) == 0)   // 掉矿
                            {
                                if (ev.EventType == ET_MINE) GetRandomMineral();
                                else GetRandomGems();
                            }

                            desc = "1";
                            DoDamageWeapon(5 + Random(15));
                            Result = true;
                        }
                    }
                    else
                    {
                        // 矿点耗尽：超过 10 分钟补充
                        if (GetTickCount() - mine.RefillTime > 10 * 60 * 1000)
                            mine.Refill();
                    }
                }
            }

            SendRefMsg(RM_HEAVYHIT, Dir, CX, CY, 0, desc);
            return Result;
        }
    }
}
