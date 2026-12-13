using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjNpc.pas 124：商人。
    /// 本轮只移植「字段 + Create」；买卖/修理/升级逻辑留给后续批次。
    /// </summary>
    public class TMerchant : TNormNpc
    {
        public string MarketName = "";
        public byte MarketType;
        public int PriceRate = 100;      // 100 = 原价；>100 越买越贵
        public bool NoSeal;
        public bool BoCastleManage;      // 城堡管理员

        public uint checkrefilltime;
        public uint checkverifytime;

        public TList DealGoods;          // 收购物品的 StdMode
        public TList ProductList;        // list of TMarketProduct
        public TList GoodsList;          // 当前在售商品
        public TList PriceList;          // 价格浮动记录
        public TList UpgradingList;      // 升级中的物品

        // ------------------------------------------------------------------
        // Create（ObjNpc.pas 1693）
        // ------------------------------------------------------------------
        public TMerchant()
        {
            RaceImage = RCC_MERCHANT;
            Appearance = 0;
            PriceRate = 100;
            NoSeal = false;
            BoCastleManage = false;

            DealGoods = new TList();
            ProductList = new TList();
            GoodsList = new TList();
            PriceList = new TList();
            UpgradingList = new TList();

            checkrefilltime = GetTickCount();
            checkverifytime = GetTickCount();
        }

        // ==================================================================
        // 库存与配置装载（ObjNpc.pas 1741-2052）
        // ==================================================================

        /// <summary>LocalDB.pas 16：市场脚本目录。</summary>
        public const string MARKETDEFDIR = "Market_Def\\";

        /// <summary>
        /// ClearMerchantInfos（1741）：释放商品定义表与收购类别表，再清 NPC 脚本树。
        /// 【事实】只清 ProductList / DealGoods，**不清** GoodsList / PriceList / UpgradingList。
        /// </summary>
        public void ClearMerchantInfos()
        {
            ProductList.Clear();      // Delphi 逐条 Dispose(PTMarketProduct)；C# 交给 GC
            DealGoods.Clear();
            ClearNpcInfos();          // inherited
        }

        /// <summary>
        /// LoadMerchantInfos（1753）：装载 Market_Def 脚本。
        /// 【事实】函数体里 `ArrangeSayStrings` 与 `@makedrug → NoSeal := TRUE`
        /// 两段在原文中已被注释掉，这里同样不实现。
        /// 【待确认】实际解析在 FrmDB.LoadMarketDef（LocalDB.pas）→ 钩子。
        /// </summary>
        public void LoadMerchantInfos()
        {
            NpcBaseDir = MARKETDEFDIR;
            Globals.LoadMarketDef(this, MARKETDEFDIR, MarketName + "-" + MapName.Value, true);
        }

        /// <summary>LoadMarketSavedGoods（1769）：读库存 + 物价 + 升级清单。</summary>
        public void LoadMarketSavedGoods()
        {
            string name = MarketName + "-" + MapName.Value;
            Globals.LoadMarketSavedGoods(this, name);
            Globals.LoadMarketPrices(this, name);
            LoadUpgradeItemList();
        }

        // ------------------------------------------------------------------
        // 升级清单（ObjNpc.pas 2079-2138）
        // ------------------------------------------------------------------

        /// <summary>SaveUpgradeItemList（2079）：写升级清单；失败只打日志，不抛。</summary>
        public void SaveUpgradeItemList()
        {
            try
            {
                Globals.WriteMarketUpgradeInfos(UserName.Value, UpgradingList);
            }
            catch
            {
                Globals.MainOutMessage("Failure in saving upgradinglist - " + UserName.Value);
            }
        }

        /// <summary>LoadUpgradeItemList（2088）：先清空再读；失败只打日志。</summary>
        public void LoadUpgradeItemList()
        {
            UpgradingList.Clear();     // Delphi 逐条 Dispose(PTUpgradeInfo)；C# 交给 GC
            try
            {
                Globals.LoadMarketUpgradeInfos(UserName.Value, UpgradingList);
            }
            catch
            {
                Globals.MainOutMessage("Failure in loading upgradinglist - " + UserName.Value);
            }
        }

        /// <summary>
        /// VerifyUpgradeList（2104）：清理超过 7 天的升级记录。
        /// 【事实】`realdate := real(Date) - real(pup.readydate)`，`old >= 8` 才删；
        /// `Round` 抛 EInvalidOp（NaN/Inf）时 old 记 0；
        /// 空指针项只打 `pup Is Nil... `（注意结尾有空格）。
        /// </summary>
        public void VerifyUpgradeList()
        {
            double today = Math.Floor(DateTime.Now.ToOADate());   // Delphi 的 Date（当天 0 点）
            for (int i = UpgradingList.Count - 1; i >= 0; i--)
            {
                var pup = UpgradingList[i] as TUpgradeInfo;
                if (pup != null)
                {
                    double realdate = today - pup.readydate;
                    int old;
                    try
                    {
                        // Delphi：Round 遇到 NaN/Inf 抛 EInvalidOp
                        if (double.IsNaN(realdate) || double.IsInfinity(realdate))
                            throw new OverflowException();
                        old = Round(realdate);
                    }
                    catch
                    {
                        old = 0;
                    }
                    if (old >= 8)
                        UpgradingList.Delete(i);
                }
                else
                {
                    Globals.MainOutMessage("pup Is Nil... ");
                }
            }
        }

        /// <summary>
        /// GetGoodsList（1776）：按 StdMode 之外的 Index 找该商品的库存子表。
        /// 【事实】原文 `gindex > 0`；整段包在 `try..except` 里，任何异常都被吞掉并返回 nil。
        /// 返回的是 GoodsList 里的**同一个** TList（元素为 TUserItemRef）。
        /// </summary>
        public TList GetGoodsList(int gindex)
        {
            TList result = null;
            if (gindex > 0)
            {
                try
                {
                    for (int i = 0; i < GoodsList.Count; i++)
                    {
                        var l = (TList)GoodsList[i];
                        if (l.Count > 0)
                        {
                            if (((TUserItemRef)l[0]).Value.Index == gindex)
                            {
                                result = l;
                                break;
                            }
                        }
                    }
                }
                catch
                {
                    // 原文 except 空处理
                }
            }
            return result;
        }

        /// <summary>
        /// RefillGoods（1964）：按 ProductList 的定义补货/清货。
        /// 【事实】
        ///   - 只有 `GetTickCount - pp.ZenTime > ZenHour*60*1000` 的商品才会被处理；
        ///   - 库存不足 → PriceUp + 补到 Count；库存过多 → **PriceDown 被注释掉**，只丢弃多余的；
        ///   - 末尾再扫一遍：任何库存超过 1000 的子表，属于 ProductList 的削到 5000，否则削到 1000；
        ///   - 整个函数体在 `try..except` 里，出错只打一行 'Merchant RefillGoods Exception..'。
        /// </summary>
        public void RefillGoods()
        {
            // 局部过程 RefillNow（var list: TList）——按名造物品插到表头
            void RefillNow(ref TList list, string itemname, int fcount)
            {
                if (list == null)
                {
                    list = new TList();
                    GoodsList.Add(list);
                }
                for (int j = 0; j < fcount; j++)
                {
                    var pu = new TUserItemRef();
                    if (Globals.CopyToUserItemFromName != null &&
                        Globals.CopyToUserItemFromName(itemname, ref pu.Value))
                    {
                        list.Insert(0, pu);   // 【原文】货越多越靠前
                    }
                    // 失败则丢弃（C# 无 Dispose）
                }
            }

            // 局部过程 WasteNow（var list: TList）——从表尾往前丢
            void WasteNow(TList list, int wcount)
            {
                for (int j = list.Count - 1; j >= 0; j--)
                {
                    if (wcount <= 0) break;
                    list.Delete(j);
                    wcount--;
                }
            }

            try
            {
                for (int i = 0; i < ProductList.Count; i++)
                {
                    var pp = (TMarketProduct)ProductList[i];
                    uint now = GetTickCount();
                    // Delphi: GetTickCount - pp.ZenTime > longword(pp.ZenHour) * 60 * 1000
                    // 两边都被提升到 Int64 比较
                    long elapsed = (long)(uint)(now - pp.ZenTime);
                    long interval = (long)(uint)pp.ZenHour * 60L * 1000L;
                    if (elapsed > interval)
                    {
                        pp.ZenTime = now;
                        int gindex = Globals.GetStdItemIndex(pp.GoodsName.Value);
                        if (gindex >= 0)
                        {
                            TList list = null;
                            list = GetGoodsList(gindex);
                            int stock = 0;
                            if (list != null) stock = list.Count;
                            if (stock < pp.Count)
                            {
                                PriceUp(gindex);
                                RefillNow(ref list, pp.GoodsName.Value, pp.Count - stock);
                                string name = MarketName + "-" + MapName.Value;
                                Globals.WriteMarketSavedGoods(this, name);
                                Globals.WriteMarketPrices(this, name);
                            }
                            if (stock > pp.Count)
                            {
                                // 【原文】PriceDown(gindex) 被注释掉
                                WasteNow(list, stock - pp.Count);
                                string name = MarketName + "-" + MapName.Value;
                                Globals.WriteMarketSavedGoods(this, name);
                                Globals.WriteMarketPrices(this, name);
                            }
                        }
                    }
                }

                // 防爆仓：超过 1000 的子表做一次上限截断
                for (int i = 0; i < GoodsList.Count; i++)
                {
                    var l = (TList)GoodsList[i];
                    if (l.Count > 1000)
                    {
                        bool flag = false;
                        for (int k = 0; k < ProductList.Count; k++)
                        {
                            var pp = (TMarketProduct)ProductList[k];
                            int gindex = Globals.GetStdItemIndex(pp.GoodsName.Value);
                            if (((TUserItemRef)l[0]).Value.Index == gindex)
                            {
                                flag = true;
                                break;
                            }
                        }
                        if (!flag)
                            WasteNow(l, l.Count - 1000);
                        else
                            WasteNow(l, l.Count - 5000);
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("Merchant RefillGoods Exception..");
            }
        }

        // ==================================================================
        // Run（ObjNpc.pas 3071）
        // ==================================================================

        /// <summary>
        /// Run（3071）：商人自己的定时器 + 待机动作，最后才走基类。
        /// 【事实】原文顺序是「补货 → 校验升级清单 → 随机转身/攻击动作 → 攻城期隐藏 → inherited Run」，
        /// 整个前半段包在 try..except 里（出错只打 '[Exception] Merchant.Run..'）。
        /// 这一段之前在本工程里整段缺失 —— 于是 <see cref="RefillGoods"/> 永远没人调用，
        /// 商店的 GoodsList 一直是空的，客户端打开购买窗就只有表头、没有任何商品行。
        /// </summary>
        public override void Run()
        {
            try
            {
                // 5 分钟补一次货（ZENtime 到期的商品才会真正补/清）
                if (GetTickCount() - checkrefilltime > 5u * 60u * 1000u)
                {
                    checkrefilltime = GetTickCount();
                    RefillGoods();
                }

                // 10 分钟清理一次超过 7 天的升级记录
                if (GetTickCount() - checkverifytime > 10u * 60u * 1000u)
                {
                    checkverifytime = GetTickCount();
                    VerifyUpgradeList();
                }

                // 原文此处还有 specialrepairtime，已注释掉（"10秒内30次"），同样不实现

                if (Random(50) == 0) Turn((byte)Random(8));
                else if (Random(80) == 0)
                    SendRefMsg(RM_HIT, (ushort)Dir, CX, CY, 0, "");

                // 攻城期间城堡管理员隐藏，平时恢复现身
                if (BoCastleManage && Globals.UserCastle.BoCastleUnderAttack)
                {
                    if (!HideMode)
                    {
                        SendRefMsg(RM_DISAPPEAR, 0, 0, 0, 0, "");
                        HideMode = true;
                    }
                }
                else if (HideMode)
                {
                    HideMode = false;
                    SendRefMsg(RM_HIT, (ushort)Dir, CX, CY, 0, "");
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] Merchant.Run..");
            }

            base.Run();   // inherited Run
        }

        // ==================================================================
        // 价格浮动（ObjNpc.pas 1797-1944）
        // ==================================================================

        /// <summary>
        /// PriceUp（1797）：命中已存在条目时**算完 price 就 exit，从不写回 PriceList**。
        /// 【事实】原文如此（明显是漏写）；这里逐字保留，不"修正"。
        /// 只有条目不存在时才走 NewPrice，真正产生副作用。
        /// </summary>
        public void PriceUp(int index)
        {
            for (int i = 0; i < PriceList.Count; i++)
            {
                var pi = (TPricesInfo)PriceList[i];
                if (pi.Index == index)
                {
                    int price = pi.SellPrice;
                    if (price < Round(price * 1.1)) price = Round(price * 1.1);
                    else price = price + 1;
                    return;          // 【原文缺写回】price 被丢弃
                }
            }
            var pstd = Globals.GetStdItem?.Invoke((ushort)index);
            if (pstd != null)
                NewPrice(index, Round(pstd.Value.Price * 1.1));
        }

        /// <summary>
        /// PriceDown（1815）：同样存在"算完不写回"的原样缺陷。
        /// 另注意 `price := _MIN(2, price)` —— 取的是**最小值**，price 只会 ≤ 2
        /// （原文疑似想写 _MAX），由于不写回，实际无影响；逐字保留。
        /// </summary>
        public void PriceDown(int index)
        {
            for (int i = 0; i < PriceList.Count; i++)
            {
                var pi = (TPricesInfo)PriceList[i];
                if (pi.Index == index)
                {
                    int price = pi.SellPrice;
                    if (price > Round(price / 1.1)) price = Round(price / 1.1);
                    else price = price - 1;
                    price = _MIN(2, price);
                    return;          // 【原文缺写回】price 被丢弃
                }
            }
            var pstd = Globals.GetStdItem?.Invoke((ushort)index);
            if (pstd != null)
                NewPrice(index, Round(pstd.Value.Price * 1.1));
        }

        /// <summary>NewPrice（1834）：新增一条物价记录并落盘。</summary>
        public void NewPrice(int index, int price)
        {
            var pi = new TPricesInfo
            {
                Index = (ushort)index,
                SellPrice = price
            };
            PriceList.Add(pi);
            Globals.WriteMarketPrices(this, MarketName + "-" + MapName.Value);
        }

        /// <summary>
        /// GetPrice（1846）：收购价查询。
        /// 【事实】初值 -2；查不到且不是本商收购的 StdMode 时**返回 -2**，
        /// 而不是注释里写的 -1。
        /// </summary>
        public int GetPrice(int index)
        {
            int price = -2;
            for (int i = 0; i < PriceList.Count; i++)
            {
                var pi = (TPricesInfo)PriceList[i];
                if (pi.Index == index)
                {
                    price = pi.SellPrice;
                    break;
                }
            }
            if (price < 0)
            {
                var pstd = Globals.GetStdItem?.Invoke((ushort)index);
                if (pstd != null && IsDealingItem(pstd.Value.StdMode))
                    price = pstd.Value.Price;
            }
            return price;
        }

        /// <summary>GetSellPrice（1931）：按 PriceRate 缩放；城堡管理员对城主行会打八折。</summary>
        public int GetSellPrice(TUserHuman whocret, int price)
        {
            if (BoCastleManage)
            {
                if (Globals.IsOurCastle(whocret))
                {
                    int prate = _MAX(60, Round(PriceRate * 0.8));
                    return Round(price / 100.0 * prate);
                }
                return Round(price / 100.0 * PriceRate);
            }
            return Round(price / 100.0 * PriceRate);
        }

        /// <summary>GetBuyPrice（1946）：卖出价 = 半价。</summary>
        public int GetBuyPrice(int price)
        {
            return Round(price / 2.0);
        }

        /// <summary>IsDealingItem（1951）：该 StdMode 是否属于本商收购类别。</summary>
        public bool IsDealingItem(int stdmode)
        {
            for (int i = 0; i < DealGoods.Count; i++)
            {
                if ((int)DealGoods[i] == stdmode)
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // GetGoodsPrice（1868）：按持久/升级情况折价的物品估价。
        // 【事实】uitem 是按值传参（Delphi record 值参），StdMode=43 分支里
        //        对 uitem.DuraMax 的改写**不会**回传到调用方；C# struct 形参行为一致。
        // ------------------------------------------------------------------
        public int GetGoodsPrice(TUserItem uitem)
        {
            int price = GetPrice(uitem.Index);
            if (price > 0)
            {
                var pstd = Globals.GetStdItem?.Invoke(uitem.Index);
                if (pstd != null)
                {
                    TStdItem std = pstd.Value;
                    if (std.StdMode > 4 && std.DuraMax > 0 && uitem.DuraMax > 0)
                    {
                        double dam;
                        // 持久度折扣
                        if (std.StdMode == 40)
                        {
                            if (uitem.Dura <= uitem.DuraMax)     // 有损耗
                            {
                                dam = ((double)price / 2.0 / uitem.DuraMax) * (uitem.DuraMax - uitem.Dura);
                                price = _MAX(2, Round(price - dam));
                            }
                            else                                  // 超持久（极品）
                            {
                                price = price + Round((uitem.Dura - uitem.DuraMax) * (price / (double)uitem.DuraMax * 2.0));
                            }
                        }
                        // 品质折扣（StdMode = 43）
                        if (std.StdMode == 43)
                        {
                            if (uitem.DuraMax < 10000) uitem.DuraMax = 10000;
                            if (uitem.Dura <= uitem.DuraMax)      // 有损耗
                            {
                                dam = ((double)price / 2.0 / uitem.DuraMax) * (uitem.DuraMax - uitem.Dura);
                                price = _MAX(2, Round(price - dam));
                            }
                            else                                  // 超持久
                            {
                                price = price + Round((uitem.Dura - uitem.DuraMax) * (price / (double)uitem.DuraMax * 1.3));
                            }
                        }
                        if (std.StdMode > 4)     // 武器/衣服/头盔类
                        {
                            // 升级点数累加
                            int upg = 0;
                            for (int i = 0; i <= 7; i++)     // 升级次数下标 0..7
                            {
                                if (std.StdMode == 5 || std.StdMode == 6)   // 武器
                                {
                                    if (i == 4 || i == 9) continue;         // 【原文】i=9 永不到达
                                    if (i == 6)
                                    {
                                        if (uitem.Desc[i] > 10)             // 诅咒（+）
                                            upg += (uitem.Desc[i] - 10) * 2;
                                        continue;                            // 诅咒（-）不计入
                                    }
                                    upg += uitem.Desc[i];
                                }
                                else
                                {
                                    upg += uitem.Desc[i];
                                }
                            }
                            if (upg > 0)                 // 有升级点数才加价
                                price = price + (price / 5) * upg;

                            // 按持久上限比例缩放
                            price = Round((price / (double)std.DuraMax) * uitem.DuraMax);
                            // 按当前持久打折
                            dam = ((double)price / 2.0 / uitem.DuraMax) * (uitem.DuraMax - uitem.Dura);
                            price = _MAX(2, Round(price - dam));
                        }
                    }
                }
            }
            return price;
        }

        // ==================================================================
        // NPC 对话入口（ObjNpc.pas 2054-2077、2746）
        // ==================================================================

        /// <summary>UPGRADEWEAPONFEE（ObjNpc.pas 17）。</summary>
        public const int UPGRADEWEAPONFEE = 10000;

        // UserRepairItem 的 Big5 提示串（cp950 原字节）
        private static readonly string MSG_NO_SREPAIR_MAT = Globals.Zh("对不起，我们刚用完了特殊修补的材料……\\ ") +
            Globals.Zh(" \\ \\<返回/@main> ");
        private static readonly string MSG_SREPAIR_OK = Globals.Zh("它看上去已经修好了……\\ ") +
            Globals.Zh("请好好使用它。\\ \\<返回/@main> ");

        /// <summary>
        /// CheckNpcSayCommand（2054）：先跑基类的 6 个宏，再处理商人的 3 个宏。
        /// </summary>
        public override void CheckNpcSayCommand(TUserHuman hum, ref string source, string tag)
        {
            base.CheckNpcSayCommand(hum, ref source, tag);
            if (tag == "$PRICERATE")
                source = ChangeNpcSayTag(source, "<$PRICERATE>", DelphiString.IntToStr(PriceRate));
            if (tag == "$UPGRADEWEAPONFEE")
                source = ChangeNpcSayTag(source, "<$UPGRADEWEAPONFEE>", DelphiString.IntToStr(UPGRADEWEAPONFEE));
            if (tag == "$USERWEAPON")
            {
                if (hum.UseItems[U_WEAPON].Value.Index != 0)
                    source = ChangeNpcSayTag(source, "<$USERWEAPON>", Globals.GetStdItemName(hum.UseItems[U_WEAPON].Value.Index));
                else
                    source = ChangeNpcSayTag(source, "<$USERWEAPON>", "Weapon");
            }
        }

        /// <summary>UserCall（2071）：整个函数只有一句 `NpcSayTitle(caller, '@main')`。</summary>
        public override void UserCall(TCreature caller)
        {
            NpcSayTitle(caller, "@main");
        }

        /// <summary>
        /// UserRepairItem（2746）：修理/特修。
        /// 【事实】
        ///   - `LatestNpcCmd = '@fail_s_repair'` 时直接拒绝并提示"材料用完"；
        ///   - 特修（`@s_repair`）价格 ×3，且**只允许武器（StdMode 5/6）**，否则打日志并退出；
        ///   - `StdMode = 43` 的物品不修理；
        ///   - 普通修理会把 `DuraMax` 按损耗比例**永久降低**（`DuraMax - (DuraMax-Dura) div 30`），
        ///     特修则直接回满且不降上限。
        /// </summary>
        public bool UserRepairItem(TCreature whocret, TUserItemRef puitem)
        {
            bool Result = false;
            if (whocret.LatestNpcCmd == "@fail_s_repair")
            {
                string str = MSG_NO_SREPAIR_MAT;
                str = ReplaceChar(str, '\\', (char)0x0A);
                NpcSay(whocret, str);
                whocret.SendMsg(this, RM_USERREPAIRITEM_FAIL, 0, 0, 0, 0, "");
                return false;
            }

            var pstd = Globals.GetStdItem?.Invoke(puitem.Value.Index);
            if (pstd == null) return false;
            TStdItem std = pstd.Value;

            int price = GetSellPrice((TUserHuman)whocret, GetGoodsPrice(puitem.Value));
            if (whocret.LatestNpcCmd == "@s_repair")
            {
                price = price * 3;
                if (std.StdMode != 5 && std.StdMode != 6)
                {
                    Globals.MainOutMessage("SRepair Bug Try:" + whocret.UserName.Value + " - " + std.Name.Value);
                    return false;
                }
            }

            if (price > 0 && std.StdMode != 43)
            {
                int cost;
                if (puitem.Value.DuraMax > 0)
                    cost = Round(((double)(price / 3) / puitem.Value.DuraMax) * (puitem.Value.DuraMax - puitem.Value.Dura));
                else
                    cost = price;

                if (whocret.DecGold(cost))
                {
                    if (BoCastleManage)
                        Globals.PayTax(cost);

                    if (whocret.LatestNpcCmd == "@s_repair")
                    {
                        // 特修：直接回满，不降上限
                        puitem.Value.Dura = puitem.Value.DuraMax;
                        whocret.SendMsg(this, RM_USERREPAIRITEM_OK, 0, whocret.Gold, puitem.Value.Dura, puitem.Value.DuraMax, "");
                        // to pds
                        string str = MSG_SREPAIR_OK;
                        str = ReplaceChar(str, '\\', (char)0x0A);
                        NpcSay(whocret, str);
                    }
                    else
                    {
                        // 普通修理：上限按损耗的 1/30 永久降低
                        puitem.Value.DuraMax = (ushort)(puitem.Value.DuraMax - (puitem.Value.DuraMax - puitem.Value.Dura) / 30);
                        puitem.Value.Dura = puitem.Value.DuraMax;
                        whocret.SendMsg(this, RM_USERREPAIRITEM_OK, 0, whocret.Gold, puitem.Value.Dura, puitem.Value.DuraMax, "");
                        NpcSayTitle(whocret, "~@repair");
                    }
                    Result = true;
                }
                else
                    whocret.SendMsg(this, RM_USERREPAIRITEM_FAIL, 0, 0, 0, 0, "");
            }
            else
                whocret.SendMsg(this, RM_USERREPAIRITEM_FAIL, 0, 0, 0, 0, "");

            return Result;
        }

        // ==================================================================
        // 武器升级（ObjNpc.pas 2140-2437）
        // ==================================================================

        /// <summary>
        /// PrepareWeaponUpgrade（2141）：消耗背包里的黑铁矿与升级材料，算出附加属性。
        /// 【事实】
        ///   - 黑铁矿按 `Dura/1000` 累加，**从后往前**最多取 5 块；
        ///   - 升级材料（StdMode 19/20/21/22/23/24/26）按 DC/SC/MC 取最高与次高，
        ///     最终 `top + top div 5 + sec div 3`；StdMode 24/26 额外 +1；
        ///   - 返回 `durapoint = Round(_MIN(5,count) + (sum/count)/5*_MIN(5,count))`；
        ///   - 最后把消耗清单通过 `RM_DELITEMS` 发给客户端（id 由 RegisterDelItemsList 登记）。
        /// </summary>
        private void PrepareWeaponUpgrade(TUserHuman hum, TList ilist, out byte adc, out byte asc, out byte amc, out byte dura)
        {
            int dctop = 0, dcsec = 0;
            int sctop = 0, scsec = 0;
            int mctop = 0, mcsec = 0;
            int durasum = 0;
            int duracount = 0;
            TStringList dellist = null;
            var sumlist = new TList();

            for (int i = ilist.Count - 1; i >= 0; i--)
            {
                var item = (TUserItemRef)ilist[i];
                if (Globals.GetStdItemName(item.Value.Index) == Globals.__BlackStone)
                {
                    sumlist.Add(Round(item.Value.Dura / 1000.0));

                    if (dellist == null) dellist = new TStringList();
                    dellist.AddObject(Globals.__BlackStone, item.Value.MakeIndex);

                    ilist.Delete(i);
                }
                else
                {
                    if (Globals.IsUpgradeWeaponStuff(item.Value.Index))
                    {
                        var ps = Globals.GetStdItem?.Invoke(item.Value.Index);
                        if (ps != null)
                        {
                            TStdItem std = ps.Value;
                            Globals.ItemMan.GetUpgradeStdItem(item.Value, ref std);

                            int d = 0, s = 0, m = 0;
                            switch (std.StdMode)
                            {
                                case 19:
                                case 20:
                                case 21:   // 项链
                                    d = LoByte(std.DC) + HiByte(std.DC);
                                    s = LoByte(std.SC) + HiByte(std.SC);
                                    m = LoByte(std.MC) + HiByte(std.MC);
                                    break;
                                case 22:
                                case 23:   // 手镯
                                    d = LoByte(std.DC) + HiByte(std.DC);
                                    s = LoByte(std.SC) + HiByte(std.SC);
                                    m = LoByte(std.MC) + HiByte(std.MC);
                                    break;
                                case 24:
                                case 26:   // 戒指
                                    d = LoByte(std.DC) + HiByte(std.DC) + 1;
                                    s = LoByte(std.SC) + HiByte(std.SC) + 1;
                                    m = LoByte(std.MC) + HiByte(std.MC) + 1;
                                    break;
                            }

                            if (dctop < d) { dcsec = dctop; dctop = d; }
                            else if (dcsec < d) dcsec = d;

                            if (sctop < s) { scsec = sctop; sctop = s; }
                            else if (scsec < s) scsec = s;

                            if (mctop < m) { mcsec = mctop; mctop = m; }
                            else if (mcsec < m) mcsec = m;

                            if (dellist == null) dellist = new TStringList();
                            dellist.AddObject(std.Name.Value, item.Value.MakeIndex);

                            Globals.AddUserLog("26\t" +
                                hum.MapName.Value + "\t" +
                                hum.CX + "\t" +
                                hum.CY + "\t" +
                                hum.UserName.Value + "\t" +
                                Globals.GetStdItemName(item.Value.Index) + "\t" +
                                item.Value.MakeIndex.ToString() + "\t" +
                                "1\t" +
                                "0");
                            ilist.Delete(i);
                        }
                    }
                }
            }
            // 【原文】冒泡排序：把耐久值从大到小排
            for (int i = 0; i < sumlist.Count; i++)
            {
                for (int k = sumlist.Count - 1; k >= i + 1; k--)
                {
                    if ((int)sumlist[k] > (int)sumlist[k - 1])
                        sumlist.Exchange(k, k - 1);
                }
            }
            for (int i = 0; i < sumlist.Count; i++)
            {
                durasum += (int)sumlist[i];
                duracount++;
                if (duracount >= 5) break;
            }

            // 耐久点数：0 块黑铁时原文会除零异常（调用方已保证至少 1 块）
            if (duracount == 0)
                throw new DivideByZeroException("PrepareWeaponUpgrade");
            dura = (byte)Round(_MIN(5, duracount) + ((double)durasum / duracount) / 5 * _MIN(5, duracount));

            adc = (byte)(dctop + dctop / 5 + dcsec / 3);
            asc = (byte)(sctop + sctop / 5 + scsec / 3);
            amc = (byte)(mctop + mctop / 5 + mcsec / 3);

            if (dellist != null)
            {
                hum.SendMsg(hum, RM_DELITEMS, 0,
                    TUserHuman.RegisterDelItemsList(dellist), 0, 0, "");
                // dellist 由 RM_DELITEMS 队列负责释放
            }
        }

        /// <summary>
        /// UserSelectUpgradeWeapon（2140）：提交武器升级。
        /// 【事实】前置条件依次是：升级队列里没有同名条目 → 手上有武器 → 金币够 →
        /// 背包里有黑铁矿；满足后扣 10000、清空武器槽、消耗材料、写入 UpgradingList 并落盘。
        /// </summary>
        public void UserSelectUpgradeWeapon(TUserHuman hum)
        {
            bool flag = false;

            // 同一玩家已在升级队列里
            for (int i = 0; i < UpgradingList.Count; i++)
            {
                if (hum.UserName.Value == ((TUpgradeInfo)UpgradingList[i]).UserName.Value)
                {
                    NpcSayTitle(hum, "~@upgradenow_ing");
                    return;
                }
            }

            if (hum.UseItems[U_WEAPON].Value.Index != 0)
            {
                if (hum.Gold >= UPGRADEWEAPONFEE)
                {
                    if (hum.FindItemName(Globals.__BlackStone) != null)
                    {
                        hum.DecGold(UPGRADEWEAPONFEE);
                        if (BoCastleManage)
                            Globals.PayTax(UPGRADEWEAPONFEE);
                        hum.GoldChanged();

                        var pup = new TUpgradeInfo();
                        pup.UserName.Value = hum.UserName.Value;
                        pup.uitem = hum.UseItems[U_WEAPON].Value;

                        Globals.AddUserLog("25\t" +
                            hum.MapName.Value + "\t" +
                            hum.CX + "\t" +
                            hum.CY + "\t" +
                            hum.UserName.Value + "\t" +
                            Globals.GetStdItemName(hum.UseItems[U_WEAPON].Value.Index) + "\t" +
                            hum.UseItems[U_WEAPON].Value.MakeIndex.ToString() + "\t" +
                            "1\t" +
                            "0");

                        hum.SendDelItem(hum.UseItems[U_WEAPON].Value);
                        hum.UseItems[U_WEAPON].Value.Index = 0;
                        hum.RecalcAbilitys();
                        hum.FeatureChanged();
                        hum.SendMsg(hum, RM_ABILITY, 0, 0, 0, 0, "");

                        PrepareWeaponUpgrade(hum, hum.ItemList, out pup.updc, out pup.upsc, out pup.upmc, out pup.durapoint);

                        pup.readydate = DateTime.Now.ToOADate();
                        pup.readycount = GetTickCount();

                        UpgradingList.Add(pup);
                        SaveUpgradeItemList();

                        flag = true;
                    }
                }
            }
            if (flag)
                NpcSayTitle(hum, "~@upgradenow_ok");
            else
                NpcSayTitle(hum, "~@upgradenow_fail");
        }

        /// <summary>
        /// UserSelectGetBackUpgrade（2314）：领取升级完成的武器。
        /// 【事实】
        ///   - 背包满 → 提示"无法再携带"并从 `@exit` 退出；
        ///   - 必须等 `GetTickCount - readycount &gt; 1 小时`（或管理员）才能取；
        ///   - 按 `durapoint` 分段调整 `DuraMax`（0..8 扣、9..15 概率扣、18..255 概率加；
        ///     **16..17 什么都不做**）；
        ///   - 再按 updc/upmc/upsc 决定升级成功率（`10 + min(11,x)*7 + Desc[3] - Desc[4] + 幸运`，
        ///     上限 85），成功后写 `Desc[10]` 标记，失败写 1。
        /// </summary>
        public void UserSelectGetBackUpgrade(TUserHuman hum)
        {
            int state = 0;
            TUpgradeInfo pup = null;
            if (hum.CanAddItem())
            {
                for (int i = 0; i < UpgradingList.Count; i++)
                {
                    var ui = (TUpgradeInfo)UpgradingList[i];
                    if (hum.UserName.Value == ui.UserName.Value)
                    {
                        state = 1;   // 申请成功
                        if (GetTickCount() - ui.readycount > 60 * 60 * 1000 ||
                            hum.UserDegree >= UD_ADMIN)
                        {
                            pup = ui;
                            UpgradingList.Delete(i);
                            SaveUpgradeItemList();
                            state = 2;
                            break;
                        }
                    }
                }
                if (pup != null)
                {
                    // 耐久点数
                    if (pup.durapoint <= 8)
                    {
                        int n = _MAX(3000, pup.uitem.DuraMax / 2);   // 【原文】n 未被使用
                        if (pup.uitem.DuraMax > 3000) pup.uitem.DuraMax -= 3000;
                        else pup.uitem.DuraMax = (ushort)(pup.uitem.DuraMax / 2);
                        if (pup.uitem.Dura > pup.uitem.DuraMax)
                            pup.uitem.Dura = pup.uitem.DuraMax;
                    }
                    else if (pup.durapoint >= 9 && pup.durapoint <= 15)
                    {
                        if (Random(pup.durapoint) < 6)
                            pup.uitem.DuraMax -= 1000;
                    }
                    else if (pup.durapoint >= 18)
                    {
                        int r = Random(pup.durapoint - 18);
                        if (r >= 1 && r <= 4) pup.uitem.DuraMax += 1000;
                        else if (r >= 5 && r <= 7) pup.uitem.DuraMax += 2000;
                        else if (r >= 8 && r <= 255) pup.uitem.DuraMax += 4000;
                    }

                    int rand;
                    if (pup.updc == pup.upmc && pup.upmc == pup.upsc)
                        rand = Random(3);
                    else rand = -1;

                    // DC
                    if ((pup.updc >= pup.upmc && pup.updc >= pup.upsc) || rand == 0)
                    {
                        int per = _MIN(85, 10 + _MIN(11, pup.updc) * 7 +
                                          pup.uitem.Desc[3] - pup.uitem.Desc[4] +
                                          hum.BodyLuckLevel);
                        if (Random(100) < per)
                        {
                            pup.uitem.Desc[10] = 10;
                            if (per > 63 && Random(30) == 0) pup.uitem.Desc[10] = 11;
                            if (per > 79 && Random(200) == 0) pup.uitem.Desc[10] = 12;
                        }
                        else
                            pup.uitem.Desc[10] = 1;
                    }
                    // MC
                    if ((pup.upmc >= pup.updc && pup.upmc >= pup.upsc) || rand == 1)
                    {
                        int per = _MIN(85, 10 + _MIN(11, pup.upmc) * 7 +
                                          pup.uitem.Desc[3] - pup.uitem.Desc[4] +
                                          hum.BodyLuckLevel);
                        if (Random(100) < per)
                        {
                            pup.uitem.Desc[10] = 20;
                            if (per > 63 && Random(30) == 0) pup.uitem.Desc[10] = 21;
                            if (per > 79 && Random(200) == 0) pup.uitem.Desc[10] = 22;
                        }
                        else
                            pup.uitem.Desc[10] = 1;
                    }
                    // SC
                    if ((pup.upsc >= pup.upmc && pup.upsc >= pup.updc) || rand == 2)
                    {
                        int per = _MIN(85, 10 + _MIN(11, pup.upsc) * 7 +
                                          pup.uitem.Desc[3] - pup.uitem.Desc[4] +
                                          hum.BodyLuckLevel);
                        if (Random(100) < per)
                        {
                            pup.uitem.Desc[10] = 30;
                            if (per > 63 && Random(30) == 0) pup.uitem.Desc[10] = 31;
                            if (per > 79 && Random(200) == 0) pup.uitem.Desc[10] = 32;
                        }
                        else
                            pup.uitem.Desc[10] = 1;
                    }

                    var pu = new TUserItemRef();
                    pu.Value = pup.uitem;

                    Globals.AddUserLog("24\t" +
                        hum.MapName.Value + "\t" +
                        hum.CX + "\t" +
                        hum.CY + "\t" +
                        hum.UserName.Value + "\t" +
                        Globals.GetStdItemName(pu.Value.Index) + "\t" +
                        pu.Value.MakeIndex.ToString() + "\t" +
                        "1\t" +
                        "0");

                    hum.AddItem(pu);
                    hum.SendAddItem(pu.Value);
                }

                if (state == 2) NpcSayTitle(hum, "~@getbackupgnow_ok");
                else if (state == 1) NpcSayTitle(hum, "~@getbackupgnow_ing");
                else NpcSayTitle(hum, "~@getbackupgnow_fail");
            }
            else
            {
                hum.SysMsg(MSG_CANT_CARRY, 0);
                NpcSayTitle(hum, "@exit");
            }
        }

        // ==================================================================
        // 商店菜单与购买（ObjNpc.pas 2439-2922）
        // ==================================================================

        // SendSpecialRepairGoods 的 Big5 提示串（cp950 原字节）
        private static readonly string MSG_SREPAIR_INTRO =
            Globals.Zh("你这家伙！你太幸运了…我正好有所需材料可做特殊修补。\\") +
            Globals.Zh("但价格嘛……是通常的三倍。\\ \\ ") +
            Globals.Zh(" <返回/@main> ");

        // UserSelectGetBackUpgrade 的 Big5 提示串
        private static readonly string MSG_CANT_CARRY = Globals.Zh("对不起，您无法再携带了。");

        /// <summary>
        /// SendGoodsEntry（2440）：发商品列表 `Name/SubMenu/Price/Stock/`。
        /// 【事实】`SubMenu = 1` 的条件是 `StdMode &gt; 4 且不是 42/31`（需要走二级菜单）。
        /// </summary>
        public void SendGoodsEntry(TCreature who, int ltop)
        {
            string data = "";
            int count = 0;
            for (int i = ltop; i < GoodsList.Count; i++)
            {
                var l = (TList)GoodsList[i];
                var pu = (TUserItemRef)l[0];
                var pstd = Globals.GetStdItem?.Invoke(pu.Value.Index);
                if (pstd != null)
                {
                    TStdItem std = pstd.Value;
                    var cg = new TClientGoods
                    {
                        Price = GetSellPrice((TUserHuman)who, GetPrice(pu.Value.Index)),
                        Stock = l.Count,
                        SubMenu = (byte)((std.StdMode <= 4 || std.StdMode == 42 || std.StdMode == 31) ? 0 : 1)
                    };
                    cg.Name.Value = std.Name.Value;

                    data = data + cg.Name.Value + "/" + cg.SubMenu + "/" + cg.Price + "/" + cg.Stock + "/";
                    count++;
                }
            }
            who.SendMsg(this, RM_SENDGOODSLIST, 0, ObjectId, count, 0, data);
        }

        /// <summary>SendMakeDrugItemList（2502）：炼药列表，价格固定 100、库存固定 1。</summary>
        public void SendMakeDrugItemList(TCreature who)
        {
            string data = "";
            for (int i = 0; i < GoodsList.Count; i++)
            {
                var L = (TList)GoodsList[i];
                var pu = (TUserItemRef)L[0];
                var pstd = Globals.GetStdItem?.Invoke(pu.Value.Index);
                if (pstd != null)
                {
                    data = data + pstd.Value.Name.Value + "/0/100/1/";
                }
            }
            if (data != "")
                who.SendMsg(this, RM_SENDUSERMAKEDRUGITEMLIST, 0, ObjectId, 0, 0, data);
        }

        /// <summary>SendSpecialRepairGoods（2476）：特殊修理入口。</summary>
        public void SendSpecialRepairGoods(TCreature who)
        {
            string str = MSG_SREPAIR_INTRO;
            str = ReplaceChar(str, '\\', (char)0x0A);
            NpcSay(who, str);
            who.SendMsg(this, RM_SENDUSERSPECIALREPAIR, 0, ObjectId, 0, 0, "");
        }

        /// <summary>
        /// UserSelect（2439）：NPC 选择命令分发。
        /// 【事实】
        ///   - 城堡管理员在攻城期间、或玩家已死亡 → 整个函数直接跳过；
        ///   - `sel` 取 `selstr` 以 `#13` 分隔的第一段；
        ///   - 只处理以 `@` 开头的命令；`@s_repair` 在 NpcSayTitle **之前**拦截；
        ///   - 其余命令先跑 `NpcSayTitle(sel)`，再按 `CanXxx` 开关分发；
        ///   - 整个函数体在 `try..except` 里，出错只打 `[Exception] TMerchant.UserSelect... `。
        /// </summary>
        public override void UserSelect(TCreature whocret, string selstr)
        {
            try
            {
                if ((BoCastleManage && Globals.BoCastleUnderAttack()) || whocret.Death)
                {
                    // 【原文】空分支
                }
                else
                {
                    GetValidStr3(selstr, out string sel, new[] { '\r' });
                    if (sel != "")
                    {
                        if (sel[0] == '@')
                        {
                            while (true)
                            {
                                whocret.LatestNpcCmd = sel;

                                // 特殊修理在脚本之前拦截
                                if (DelphiString.CompareText(sel, "@s_repair") == 0)
                                {
                                    SendSpecialRepairGoods(whocret);
                                    break;
                                }

                                // 先走脚本
                                NpcSayTitle(whocret, sel);

                                if (CanBuy && DelphiString.CompareText(sel, "@buy") == 0)
                                {
                                    SendGoodsEntry(whocret, 0);
                                    break;
                                }
                                if (CanSell && DelphiString.CompareText(sel, "@sell") == 0)
                                {
                                    whocret.SendMsg(this, RM_SENDUSERSELL, 0, ObjectId, 0, 0, "");
                                    break;
                                }
                                if (CanRepair && DelphiString.CompareText(sel, "@repair") == 0)
                                {
                                    whocret.SendMsg(this, RM_SENDUSERREPAIR, 0, ObjectId, 0, 0, "");
                                    break;
                                }
                                if (CanMakeDrug && DelphiString.CompareText(sel, "@makedrug") == 0)
                                {
                                    SendMakeDrugItemList(whocret);
                                    break;
                                }
                                if (DelphiString.CompareText(sel, "@prices") == 0)
                                {
                                    break;
                                }
                                if (CanStorage && DelphiString.CompareText(sel, "@storage") == 0)
                                {
                                    whocret.SendMsg(this, RM_SENDUSERSTORAGEITEM, 0, ObjectId, 0, 0, "");
                                    break;
                                }
                                if (CanGetBack && DelphiString.CompareText(sel, "@getback") == 0)
                                {
                                    whocret.SendMsg(this, RM_SENDUSERSTORAGEITEMLIST, 0, ObjectId, 0, 0, "");
                                    break;
                                }

                                if (CanUpgrade)
                                {
                                    if (DelphiString.CompareText(sel, "@upgradenow") == 0)
                                    {
                                        UserSelectUpgradeWeapon((TUserHuman)whocret);
                                        break;
                                    }
                                    if (DelphiString.CompareText(sel, "@getbackupgnow") == 0)
                                    {
                                        UserSelectGetBackUpgrade((TUserHuman)whocret);
                                        break;
                                    }
                                }

                                if (DelphiString.CompareText(sel, "@exit") == 0)
                                {
                                    whocret.SendMsg(this, RM_MERCHANTDLGCLOSE, 0, ObjectId, 0, 0, "");
                                    break;
                                }
                                break;
                            }
                        }
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TMerchant.UserSelect... ");
            }
        }

        /// <summary>
        /// UserBuyItem（2814）：购买物品。
        /// 【事实】
        ///   - `NoSeal` 为真直接不卖；
        ///   - 只有 `StdMode &lt;= 4` / `42` / `31` 或 `MakeIndex = serverindex` 的条目才会被卖出；
        ///   - `rcode`：0 成功、1 未找到、2 背包满/超重、3 钱不够或价格非法；
        ///   - 2003/03/04 的"按名重建物品"分支在原文里**整段被注释掉**，不实现。
        /// </summary>
        public void UserBuyItem(TUserHuman whocret, string itmname, int serverindex)
        {
            bool done = false;
            int rcode = 1;
            for (int i = 0; i < GoodsList.Count; i++)
            {
                if (done) break;
                if (NoSeal) break;
                var list = (TList)GoodsList[i];
                var pu0 = (TUserItemRef)list[0];
                var pstd = Globals.GetStdItem?.Invoke(pu0.Value.Index);
                if (pstd != null)
                {
                    TStdItem std = pstd.Value;
                    if (whocret.IsAddWeightAvailable(std.Weight))
                    {
                        if (std.Name.Value == itmname)
                        {
                            for (int k = 0; k < list.Count; k++)
                            {
                                var pu = (TUserItemRef)list[k];
                                if (std.StdMode <= 4 || std.StdMode == 42 || std.StdMode == 31 ||
                                    pu.Value.MakeIndex == serverindex)
                                {
                                    int sellprice = GetSellPrice(whocret, GetGoodsPrice(pu.Value));
                                    if (whocret.Gold >= sellprice && sellprice > 0)
                                    {
                                        if (whocret.AddItem(pu))
                                        {
                                            whocret.Gold = whocret.Gold - sellprice;
                                            if (BoCastleManage)
                                                Globals.PayTax(sellprice);
                                            whocret.SendAddItem(pu.Value);
                                            Globals.AddUserLog("9\t" +
                                                whocret.MapName.Value + "\t" +
                                                whocret.CX + "\t" +
                                                whocret.CY + "\t" +
                                                whocret.UserName.Value + "\t" +
                                                Globals.GetStdItemName(pu.Value.Index) + "\t" +
                                                pu.Value.MakeIndex.ToString() + "\t" +
                                                "1\t" +
                                                UserName.Value);

                                            list.Delete(k);
                                            if (list.Count == 0)
                                            {
                                                GoodsList.Delete(i);
                                            }
                                            rcode = 0;
                                        }
                                        else
                                            rcode = 2;
                                    }
                                    else
                                        rcode = 3;
                                    done = true;
                                    break;
                                }
                            }
                        }
                    }
                    else
                    {
                        rcode = 2;   // 超重
                    }
                }
            }
            if (rcode == 0)
                whocret.SendMsg(this, RM_BUYITEM_SUCCESS, 0, whocret.Gold, serverindex, 0, "");
            else
                whocret.SendMsg(this, RM_BUYITEM_FAIL, 0, rcode, 0, 0, "");
        }

        // ==================================================================
        // 买卖/修理的查询与入库（ObjNpc.pas 2640-2744）
        // ==================================================================

        /// <summary>
        /// QueryPrice（2640）：报价 = 半价收进价。
        /// 【事实】`buyprice >= 0` 才报实际价格，否则报 0。
        /// </summary>
        public void QueryPrice(TCreature whocret, TUserItem uitem)
        {
            int buyprice = GetBuyPrice(GetGoodsPrice(uitem));
            if (buyprice >= 0)
                whocret.SendMsg(this, RM_SENDBUYPRICE, 0, buyprice, 0, 0, "");
            else
                whocret.SendMsg(this, RM_SENDBUYPRICE, 0, 0, 0, 0, "");
        }

        /// <summary>
        /// AddGoods（2651）：把玩家卖掉的物品塞进商店库存（插到表头）。
        /// 【事实】
        ///   - `uitem.Dura = 0` 的物品**不入库**，但函数仍返回 TRUE；
        ///   - 部分类别（StdMode 0/25；StdMode 3 且 Shape ∈ {1,2,3,5,9}；30/31）
        ///     入库时把持久拉满（`uitem.Dura := uitem.DuraMax`）——这是 2003/06/12 的补丁；
        ///   - 修改只作用于按值传入的副本，不影响调用方的原物品。
        /// </summary>
        public bool AddGoods(TUserItem uitem)
        {
            if (uitem.Dura > 0)
            {
                TList list = GetGoodsList(uitem.Index);
                if (list == null)
                {
                    list = new TList();
                    GoodsList.Add(list);
                }
                var pu = new TUserItemRef();
                var pstd = Globals.GetStdItem?.Invoke(uitem.Index);
                if (pstd != null)
                {
                    TStdItem std = pstd.Value;
                    if (std.StdMode == 0 || std.StdMode == 25 ||
                        (std.StdMode == 3 && (std.Shape == 1 || std.Shape == 2 || std.Shape == 3 || std.Shape == 5 || std.Shape == 9)) ||
                        std.StdMode == 30 || std.StdMode == 31)
                    {
                        uitem.Dura = uitem.DuraMax;
                    }
                }
                pu.Value = uitem;
                list.Insert(0, pu);
            }
            return true;
        }

        /// <summary>
        /// UserSellItem（2680）：玩家把物品卖给 NPC。
        /// 【事实】前置条件：`buyprice >= 0` 且 `not NoSeal` 且 `CanSell`；
        /// `CanSell` 只拦 StdMode 25/30 且持久 &lt; 4000 的物品。
        /// 成功后 `IncGold` → （城堡管理时）`PayTax` → RM_USERSELLITEM_OK → AddGoods → AddUserLog。
        /// </summary>
        public bool UserSellItem(TCreature whocret, TUserItem uitem)
        {
            bool CanSell(TUserItem pu)
            {
                bool result = true;
                var pstd = Globals.GetStdItem?.Invoke(pu.Index);
                if (pstd != null)
                {
                    TStdItem std = pstd.Value;
                    if (std.StdMode == 25 || std.StdMode == 30)
                    {
                        if (pu.Dura < 4000)
                            result = false;
                    }
                }
                return result;
            }

            bool Result = false;
            int buyprice = GetBuyPrice(GetGoodsPrice(uitem));   // 商店收进价
            if (buyprice >= 0 && !NoSeal && CanSell(uitem))
            {
                if (whocret.IncGold(buyprice))
                {
                    // 城堡管理员的税
                    if (BoCastleManage)
                        Globals.PayTax(buyprice);

                    whocret.SendMsg(this, RM_USERSELLITEM_OK, 0, whocret.Gold, 0, 0, "");
                    // 入库
                    AddGoods(uitem);
                    // 物品流水
                    Globals.AddUserLog("10\t" +
                        whocret.MapName.Value + "\t" +
                        whocret.CX + "\t" +
                        whocret.CY + "\t" +
                        whocret.UserName.Value + "\t" +
                        Globals.GetStdItemName(uitem.Index) + "\t" +
                        uitem.MakeIndex.ToString() + "\t" +
                        "1\t" +
                        UserName.Value);
                    Result = true;
                }
                else // 背包满 / 无法加钱
                    whocret.SendMsg(this, RM_USERSELLITEM_FAIL, 0, 0, 0, 0, "");
            }
            else // 不能卖
                whocret.SendMsg(this, RM_USERSELLITEM_FAIL, 0, 0, 0, 0, "");

            return Result;
        }

        /// <summary>
        /// QueryRepairCost（2726）：报价修理费用。
        /// 【事实】`LatestNpcCmd = '@s_repair'`（特修）时费用 ×3；
        /// 报不出来时发 -1。
        /// </summary>
        public void QueryRepairCost(TCreature whocret, TUserItem uitem)
        {
            int price = GetSellPrice((TUserHuman)whocret, GetGoodsPrice(uitem));
            if (price > 0)
            {
                int cost;
                if (uitem.DuraMax > 0)
                    cost = Round(((double)(price / 3) / uitem.DuraMax) * (uitem.DuraMax - uitem.Dura));
                else
                    cost = price;
                if (whocret.LatestNpcCmd == "@s_repair")   // 特修
                    cost = cost * 3;
                whocret.SendMsg(this, RM_SENDREPAIRCOST, 0, cost, 0, 0, "");
            }
            else
                whocret.SendMsg(this, RM_SENDREPAIRCOST, 0, -1, 0, 0, "");
        }

        // ------------------------------------------------------------------
        // UserWantDetailItems（ObjNpc.pas 2924）：按名字把最多 10 件同名的
        // 商品（含价格）编码成 TClientItem 列表发给客户端。
        // 【事实】menuindex 超过范围时回退到 `list.Count-10`（不小于 0）。
        // ------------------------------------------------------------------
        public void UserWantDetailItems(TCreature whocret, string itmname, int menuindex)
        {
            int count = 0;
            string data = "";
            for (int i = 0; i < GoodsList.Count; i++)
            {
                var list = (TList)GoodsList[i];
                var pu = (TUserItemRef)list[0];
                var pstd = Globals.GetStdItem?.Invoke(pu.Value.Index);
                if (pstd != null)
                {
                    if (pstd.Value.Name.Value == itmname)
                    {
                        if (menuindex > list.Count - 1)
                            menuindex = _MAX(0, list.Count - 10);

                        for (int k = menuindex; k < list.Count; k++)
                        {
                            pu = (TUserItemRef)list[k];
                            var citem = new TClientItem
                            {
                                S = pstd.Value,
                                MakeIndex = pu.Value.MakeIndex,
                                Dura = pu.Value.Dura,
                                DuraMax = (ushort)GetSellPrice((TUserHuman)whocret, GetGoodsPrice(pu.Value)),
                            };
                            data = data + EDCode.EncodeBuffer(
                                TUserHuman.ToRecordBytes(in citem),
                                System.Runtime.CompilerServices.Unsafe.SizeOf<TClientItem>()) + "/";

                            count++;
                            if (count >= 10) break;
                        }
                        break;
                    }
                }
            }
            whocret.SendMsg(this, RM_SENDDETAILGOODSLIST, 0, ObjectId, count, menuindex, data);
        }

        // ------------------------------------------------------------------
        // UserMakeNewItem（ObjNpc.pas 2961）：炼药/打造，固定 100 金币。
        // rcode：0 成功 / 1 未找到 / 2 背包满 / 3 钱不够 / 4 材料不足。
        // 【事实】材料清单来自 M2Share.GetMakeItemCondition（MakeItem.txt）；
        //         先按名字统计背包数量，再从后往前扣除，并通过 RM_DELITEMS 通知客户端。
        // ------------------------------------------------------------------
        public void UserMakeNewItem(TUserHuman whocret, string itmname)
        {
            const int MAKEPRICE = 100;

            bool CheckMakeItemCondition(TUserHuman hum, string itemname)
            {
                bool condition = false;
                var list = Globals.GetMakeItemCondition(itemname);
                if (list != null)
                {
                    condition = true;
                    for (int k = 0; k < list.Count; k++)
                    {
                        string sourcename = list[k];
                        int sourcecount = list.Objects[k] is int v ? v : 0;
                        for (int i = 0; i < hum.ItemList.Count; i++)
                        {
                            if (sourcename == Globals.GetStdItemName(((TUserItemRef)hum.ItemList[i]).Value.Index))
                                sourcecount--;
                        }
                        if (sourcecount > 0)
                        {
                            condition = false;
                            break;
                        }
                    }

                    if (condition)
                    {
                        TStringList dellist = null;
                        for (int k = 0; k < list.Count; k++)
                        {
                            string sourcename = list[k];
                            int sourcecount = list.Objects[k] is int v2 ? v2 : 0;
                            for (int i = hum.ItemList.Count - 1; i >= 0; i--)
                            {
                                if (sourcecount <= 0) break;
                                if (sourcename == Globals.GetStdItemName(((TUserItemRef)hum.ItemList[i]).Value.Index))
                                {
                                    if (dellist == null) dellist = new TStringList();
                                    dellist.AddObject(sourcename,
                                        ((TUserItemRef)hum.ItemList[i]).Value.MakeIndex);
                                    hum.ItemList.Delete(i);
                                    sourcecount--;
                                }
                            }
                        }
                        if (dellist != null)
                            hum.SendMsg(this, RM_DELITEMS, 0,
                                        TUserHuman.RegisterDelItemsList(dellist), 0, 0, "");
                    }
                }
                return condition;
            }

            bool done = false;
            int rcode = 1;
            for (int i = 0; i < GoodsList.Count; i++)
            {
                if (done) break;
                var list = (TList)GoodsList[i];
                var pu = (TUserItemRef)list[0];
                var pstd = Globals.GetStdItem?.Invoke(pu.Value.Index);
                if (pstd != null)
                {
                    if (pstd.Value.Name.Value == itmname)
                    {
                        if (whocret.Gold > MAKEPRICE)
                        {
                            if (CheckMakeItemCondition(whocret, itmname))
                            {
                                var newpu = new TUserItemRef();
                                Globals.CopyToUserItemFromName(itmname, ref newpu.Value);
                                if (whocret.AddItem(newpu))
                                {
                                    whocret.Gold -= MAKEPRICE;
                                    whocret.SendAddItem(newpu.Value);
                                    Globals.AddUserLog("2\t" +
                                        whocret.MapName.Value + "\t" +
                                        DelphiString.IntToStr(whocret.CX) + "\t" +
                                        DelphiString.IntToStr(whocret.CY) + "\t" +
                                        whocret.UserName.Value + "\t" +
                                        Globals.GetStdItemName(newpu.Value.Index) + "\t" +
                                        DelphiString.IntToStr(newpu.Value.MakeIndex) + "\t" +
                                        "1\t" +
                                        UserName.Value);
                                    rcode = 0;
                                    done = true;
                                }
                                else
                                    rcode = 2;
                            }
                            else
                                rcode = 4;
                        }
                        else
                            rcode = 3;
                    }
                }
            }

            if (rcode == 0)
                whocret.SendMsg(this, RM_MAKEDRUG_SUCCESS, 0, whocret.Gold, 0, 0, "");
            else
                whocret.SendMsg(this, RM_MAKEDRUG_FAIL, 0, rcode, 0, 0, "");
        }
    }
}
