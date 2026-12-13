using System;
using System.Collections.Generic;

namespace MirClient;

/// <summary>
/// 台湾 <c>ClMain.pas @5513-5937</c> 里那一批 <c>ClientGet*</code>（TFrmMain 的方法）的直译。
///
/// 全部按「服务器真的下发了 body 才动状态」的原则实现：
/// 没有 <c>NetOn</c> 假成功分支，没有演示数据兜底 —— body 空就什么都不做并如实记日志。
/// </summary>
public sealed partial class UiPanel
{
    // ================================================================================
    // 物品记录解析（台湾 TClientItem / TClientMagic，都是「按 sizeof 原样解码」）
    // ================================================================================

    /// <summary>sizeof(TClientMagic)：Key(1)+Level(1)+pad(2)+CurTrain(4)+TDefMagic(72) = 80。</summary>
    private const int CLIENT_MAGIC_SIZE = 80;
    private const int DEF_MAGIC_OFFSET = 8;

    /// <summary>DecodeBuffer(body, @pcm, sizeof(TClientMagic)) 的等价。</summary>
    private static MagicInfo DecodeClientMagic(string body)
    {
        byte[] b = EdCode.Decode6BitBuf(body ?? "", CLIENT_MAGIC_SIZE);
        if (b.Length < CLIENT_MAGIC_SIZE) return null;

        var m = new MagicInfo
        {
            Key = (char)b[0],
            Level = b[1],
            CurTrain = RecordCodec.I32(b, 4),
        };
        int d = DEF_MAGIC_OFFSET;
        m.MagicId = RecordCodec.U16(b, d + 0);
        m.MagicName = RecordCodec.ShortString(b, d + 2, 12);
        m.EffectType = b[d + 15];
        m.Effect = b[d + 16];
        m.Spell = RecordCodec.U16(b, d + 18);
        // NeedLevel[0..3] @ d+22..d+25
        m.MaxTrain[0] = RecordCodec.I32(b, d + 28);
        m.MaxTrain[1] = RecordCodec.I32(b, d + 32);
        m.MaxTrain[2] = RecordCodec.I32(b, d + 36);
        m.MaxTrain[3] = RecordCodec.I32(b, d + 40);
        m.DelayTime = RecordCodec.I32(b, d + 48);
        m.DefSpell = b[d + 52];
        return m;
    }

    // ================================================================================
    // @5513 ClientGetAddItem / @5524 UpdateItem / @5541 DelItem / @5558 DelItems / @5582 BagItmes
    // ================================================================================

    /// <summary>台湾 @5513-5522：解码一件 → AddItemBag → 提示「xxx 被发现.」。</summary>
    public void ClientGetAddItem(string body)
    {
        if (Inv == null || string.IsNullOrEmpty(body)) return;
        byte[] raw = EdCode.Decode6BitBuf(body, RecordCodec.CLIENT_ITEM_SIZE);
        ClientItem cu = RecordCodec.DecodeClientItem(raw);
        if (cu.Empty) return;

        AddItemBag(cu);                                  // @5517
        OnAddSysMsg?.Invoke(cu.S.Name + " 被发现.");       // @5518 DScreen.AddSysMsg —— 左上角绿字黑边，不进聊天板
    }

    /// <summary>台湾 @5524-5539：既更新背包格，也把快捷栏里同名同 MakeIndex 的格换成新的。</summary>
    public void ClientGetUpdateItem(string body)
    {
        if (Inv == null || string.IsNullOrEmpty(body)) return;
        byte[] raw = EdCode.Decode6BitBuf(body, RecordCodec.CLIENT_ITEM_SIZE);
        ClientItem cu = RecordCodec.DecodeClientItem(raw);
        if (cu.Empty) return;

        UpdateItemBag(cu);                               // @5526
        if (Inv.UseItems == null) return;
        for (int i = 0; i <= 12; i++)                    // @5528-5532
        {
            ClientItem u = Inv.UseItems[i];
            if (u == null) continue;
            if (u.S.Name == cu.S.Name && u.MakeIndex == cu.MakeIndex)
                Inv.UseItems[i] = cu.Clone();
        }
    }

    /// <summary>台湾 @5541-5556：按 (Name, MakeIndex) 从背包删，并清掉快捷栏里的同件。</summary>
    public void ClientGetDelItem(string body)
    {
        if (Inv == null || string.IsNullOrEmpty(body)) return;
        byte[] raw = EdCode.Decode6BitBuf(body, RecordCodec.CLIENT_ITEM_SIZE);
        ClientItem cu = RecordCodec.DecodeClientItem(raw);
        if (cu.Empty) return;

        DelItemBag(cu.S.Name, cu.MakeIndex);             // @5543
        for (int i = 0; i <= 12; i++)                    // @5545-5549
        {
            ClientItem u = Inv.UseItems[i];
            if (u == null) continue;
            if (u.S.Name == cu.S.Name && u.MakeIndex == cu.MakeIndex)
                u.S.Name = "";
        }
    }

    /// <summary>台湾 @5558-5580：body 是 EncodeString("name/index/name/index/…")，逐个删。</summary>
    public void ClientGetDelItems(string body)
    {
        if (Inv == null || string.IsNullOrEmpty(body)) return;
        string str = EdCode.DecodeStringData(body);        // @5560 body := DecodeString(body)；物品名按 GBK(936)，须与 ShortString 解出的 S.Name 同码，否则删包匹配不上
        while (!string.IsNullOrEmpty(str))                // @5561 while body <> '' do
        {
            str = MirSocket.GetValidStr3(str, out string iname, '/');
            str = MirSocket.GetValidStr3(str, out string idxstr, '/');
            if (iname.Length != 0 && idxstr.Length != 0)
            {
                int idx = ParseIntOr(idxstr, 0);
                DelItemBag(iname, idx);                   // @5564
                for (int i = 0; i <= 12; i++)             // 清快捷栏同件
                {
                    ClientItem u = Inv.UseItems[i];
                    if (u == null) continue;
                    if (u.S.Name == iname && u.MakeIndex == idx) u.S.Name = "";
                }
            }
            else break;                                   // @5566-5567 else break
        }
    }

    /// <summary>
    /// 台湾 @5582-5657 <c>ClientGetBagItmes</c>：body 是「EncodeBuffer(TClientItem) + "/"」串。
    /// 先整体清空 ItemArr，再逐件 AddItemBag。
    /// 台湾随后还有 <c>Loadbags</c>（读上次存档）、<c>CompareItemArr</c>（存档与本次下发是否双向全等）
    /// 与 <c>ArrangeItembag</c>，见下方实现。
    /// </summary>
    public void ClientGetBagItmes(string body)
    {
        if (Inv == null) return;

        ClearBag();                                       // @5587 FillChar(ItemArr, 0)
        string rest = body ?? "";
        int count = 0;
        while (!string.IsNullOrEmpty(rest))                // @5589
        {
            rest = MirSocket.GetValidStr3(rest, out string data, '/');
            if (string.IsNullOrEmpty(data)) break;
            byte[] raw = EdCode.Decode6BitBuf(data, RecordCodec.CLIENT_ITEM_SIZE);
            ClientItem cu = RecordCodec.DecodeClientItem(raw);
            if (cu.Empty) break;
            AddItemBag(cu);                                // @5592
            count++;
        }
        // @5639-5643：FillChar(ItemSaveArr) → Loadbags → CompareItemArr 命中则整块 Move 覆盖。
        // 台湾的用意：服务端下发的背包顺序不保证等于玩家习惯的格位顺序，
        // 于是在「存档与本次下发双向全等且逐件持久一致」时，用上次存档把格位排列还原。
        // 任一增减或任一持久变化都会让 CompareItemArr 返回 FALSE，此时保持服务端顺序。
        ClientItem[] saveArr = new ClientItem[Inventory.MAXBAGITEMCL];
        Inv.LoadBags(saveArr);                             // @5640
        bool restored = Inv.CompareItemArr(saveArr);       // @5641
        if (restored) Inv.CopySaveArrToItemArr(saveArr);   // @5642
        ArrangeItemBag();                                  // @5644
        Inv.BoBagLoaded = true;                            // @5645
        Dbg($"[Bag] SM_BAGITEMS 载入 {count} 件，存档比对={(restored ? "一致→恢复排列" : "不一致→用服务端顺序")}");
    }

    // 【已删除自创函数 ArrangeItembag】
    // 台湾 ClFunc.pas 只有 ArrangeItemBag 一个重排函数（@209-246）。源码里出现的「ArrangeItembag」
    // 是同一标识符的另一种大小写，Delphi 不区分大小写：ClFunc.pas@177（AddItemBag 内）、
    // @206（DelItemBag 内）、ClMain.pas@4779-4780（SM_EAT_OK 内）、@5644（ClientGetBagItmes 末尾）
    // 指的都是这个 ArrangeItemBag。
    //
    // 本地曾按名字另造一个「把空格往前压缩」的 ArrangeItembag 并在 ClientGetBagItmes / EatOk 里调用，
    // 它会把 6 号以后（装备区）的物品一路顶到 0..5；而底部腰带 DBelt1..6 逐格画的正是
    // ItemArr[0..5].S.Looks（台湾 FState.pas@3507-3524），于是那 6 格被画成武器/衣服等装备，
    // 表现为「1-6 位的物品类型不对」。AddItemBag 的 `StdMode <= 3 → 只进 0..5，其余进 6..51` 这条
    // 规则必须靠 0..5 永不接收装备来维持，一旦压紧就被破坏。
    // 现统一调用 ArrangeItemBag（同名同 MakeIndex 去重 + 46..51 溢出前移到 6..45）。

    // ================================================================================
    // @5693 ClientGetSenduseItems —— 装备栏 13 格
    // ================================================================================

    /// <summary>台湾 @5693-5712：先整块清空 UseItems，再按 "index/EncodeBuffer/" 逐格填。</summary>
    public void ClientGetSenduseItems(string body)
    {
        if (Inv == null) return;

        for (int i = 0; i <= 12; i++)                     // @5700 FillChar(UseItems, 13)
            Inv.UseItems[i] = new ClientItem();

        string rest = body ?? "";
        while (true)                                       // @5701 while TRUE
        {
            if (string.IsNullOrEmpty(rest)) break;          // @5702
            rest = MirSocket.GetValidStr3(rest, out string idxStr, '/');    // @5703
            rest = MirSocket.GetValidStr3(rest, out string data, '/');      // @5704
            int index = ParseIntOr(idxStr, -1);                              // @5705
            if (index >= 0 && index <= 12)                                    // @5707
            {
                byte[] raw = EdCode.Decode6BitBuf(data, RecordCodec.CLIENT_ITEM_SIZE);
                Inv.UseItems[index] = RecordCodec.DecodeClientItem(raw);      // @5708-5709
            }
        }
    }

    // ================================================================================
    // @5714 ClientGetAddMagic / @5723 DelMagic / @5736 MyMagics / @5765 MagicLvExp / @5778 DuraChange
    // ================================================================================

    /// <summary>台湾 @5714-5721：解码一条 TClientMagic 追加到 MagicList。</summary>
    public void ClientGetAddMagic(string body)
    {
        if (Inv == null || string.IsNullOrEmpty(body)) return;
        MagicInfo m = DecodeClientMagic(body);
        if (m == null) return;
        Inv.MagicList.Add(m);
        Dbg($"[Magic] 学会 {m.MagicName}(id={m.MagicId}) Lv={m.Level}");
    }

    /// <summary>台湾 @5723-5733：按 Def.MagicId 删除，只删第一件。</summary>
    public void ClientGetDelMagic(int magid)
    {
        if (Inv == null) return;
        for (int i = Inv.MagicList.Count - 1; i >= 0; i--)
        {
            if (Inv.MagicList[i].MagicId == magid)
            {
                Inv.MagicList.RemoveAt(i);
                return;
            }
        }
    }

    /// <summary>
    /// 台湾 @5736-5763 <c>ClientGetMyMagics(checksum, body)</c>：
    /// 清空后按 "/" 逐条解码；末尾用 <c>(checksum xor $4BBC2255) xor $773F1A34</c> 与
    /// DelayTime 总和比对，不符就把每条 DelayTime 强制 1000（防客户端改包加速施法）。
    /// </summary>
    public void ClientGetMyMagics(int checksum, string body)
    {
        if (Inv == null) return;

        Inv.MagicList.Clear();                             // @5742-5744
        int mdelay = 0;                                    // @5745
        string rest = body ?? "";
        while (true)                                        // @5746
        {
            if (string.IsNullOrEmpty(rest)) break;           // @5747
            rest = MirSocket.GetValidStr3(rest, out string data, '/');     // @5748
            if (!string.IsNullOrEmpty(data))                                // @5749
            {
                MagicInfo m = DecodeClientMagic(data);
                if (m == null) break;
                Inv.MagicList.Add(m);                        // @5752
                mdelay += m.DelayTime;                       // @5753
            }
            else break;                                      // @5754-5755
        }

        int expect = ((checksum ^ unchecked((int)0x4BBC2255)) ^ 0x773F1A34);   // @5758
        if (expect != mdelay)
        {
            for (int i = 0; i < Inv.MagicList.Count; i++)     // @5759-5760
                Inv.MagicList[i].DelayTime = 1000;
            Dbg($"[Magic] 校验和不符 checksum={checksum} expect={expect} sum={mdelay} → DelayTime 全部 1000");
        }
    }

    /// <summary>台湾 @5765-5776：按 MagicId 改等级与当前修炼值。</summary>
    public void ClientGetMagicLvExp(int magid, int maglv, int magtrain)
    {
        if (Inv == null) return;
        for (int i = Inv.MagicList.Count - 1; i >= 0; i--)
        {
            MagicInfo m = Inv.MagicList[i];
            if (m.MagicId == magid)
            {
                m.Level = maglv;                             // @5771
                m.CurTrain = magtrain;                       // @5772
                return;
            }
        }
    }

    /// <summary>台湾 @5778-5787：只对装备栏里已有物品的格子改持久。</summary>
    public void ClientGetDuraChange(int uidx, int newdura, int newduramax)
    {
        if (Inv == null) return;
        if (uidx < 0 || uidx > 12) return;                   // @5781
        ClientItem it = Inv.UseItems[uidx];
        if (it == null || it.S.Empty) return;                // @5782
        it.Dura = newdura;                                   // @5783
        it.DuraMax = newduramax;                             // @5784
    }

    // ================================================================================

    // ================================================================================
    // 装备栏 / 吃 / 重量（@4701-4786 的回包落点）
    // ================================================================================

    /// <summary>台湾 WaitingUseItem（ClMain @3212-3216 记录「正在等服务器答复」的那一格）。</summary>
    public ClientItem WaitingUseItem = new ClientItem();
    /// <summary>台湾 WaitingUseItem.Index（-1 = 不是从装备栏发起）。</summary>
    public int WaitingUseItemIndex = -1;

    /// <summary>台湾 @4701-4708 SM_TAKEON_OK。</summary>
    public void TakeOnOk(int feature)
    {
        _me.Feature = feature;                                  // @4703 Myself.Feature := msg.Recog
        OnEquipmentChanged?.Invoke();                            // @4704 FeatureChanged
        if (WaitingUseItemIndex >= 0 && WaitingUseItemIndex <= 12 && !WaitingUseItem.S.Empty)
            Inv.UseItems[WaitingUseItemIndex] = WaitingUseItem.Clone();   // @4705-4706
        WaitingUseItem.SetEmpty();                               // @4707
        WaitingUseItemIndex = -1;
    }

    /// <summary>台湾 @4710-4713 SM_TAKEON_FAIL：物品回背包。</summary>
    public void TakeOnFail()
    {
        if (!WaitingUseItem.S.Empty) AddItemBag(WaitingUseItem);  // @4712
        WaitingUseItem.SetEmpty();                                // @4713
        WaitingUseItemIndex = -1;
    }

    /// <summary>台湾 @4715-4719 SM_TAKEOFF_OK。</summary>
    public void TakeOffOk(int feature)
    {
        _me.Feature = feature;                                   // @4717
        OnEquipmentChanged?.Invoke();
        WaitingUseItem.SetEmpty();                               // @4718
        WaitingUseItemIndex = -1;
    }

    /// <summary>台湾 @4721-4727 SM_TAKEOFF_FAIL：Index&lt;0 时按 -(Index+1) 塞回原槽。</summary>
    public void TakeOffFail()
    {
        if (WaitingUseItemIndex < 0)                              // @4723
        {
            int n = -(WaitingUseItemIndex + 1);                    // @4724
            if (n >= 0 && n <= 12 && !WaitingUseItem.S.Empty)
                Inv.UseItems[n] = WaitingUseItem.Clone();         // @4725
        }
        WaitingUseItem.SetEmpty();                                // @4726
        WaitingUseItemIndex = -1;
    }

    /// <summary>台湾 @4777-4780 SM_EAT_OK（@4780 原文写 ArrangeItembag，即 ArrangeItemBag）。</summary>
    public void EatOk()
    {
        EatingItem.S.Name = "";                                   // @4779
        ArrangeItemBag();                                         // @4780
    }

    /// <summary>台湾 @4782-4785 SM_EAT_FAIL。</summary>
    public void EatFail()
    {
        if (!EatingItem.S.Empty) AddItemBag(EatingItem);           // @4784
        EatingItem.SetEmpty();                                    // @4785
    }

    /// <summary>台湾 EatingItem（@4197 / @4779-4785）。</summary>
    public ClientItem EatingItem = new ClientItem();

    /// <summary>
    /// 台湾 @4736-4753 SM_WEIGHTCHANGED：
    /// 先做 <c>(Recog+Param+Tag) = ((Series xor $aa21) xor $1F35) xor $3A5F</c> 校验，
    /// 通过才写三档重量；不通过一律 127（服务端判定客户端在改重量）。
    /// </summary>
    public bool WeightChanged(int recog, int param, int tag, int series)
    {
        int check = ((series ^ 0xAA21) ^ 0x1F35) ^ 0x3A5F;         // @4738
        bool ok = (recog + param + tag) == check;
        if (ok)
        {
            _me.Weight = recog;                                    // @4740
            _me.WearWeight = param;                                // @4741
            _me.HandWeight = tag;                                  // @4742
        }
        else
        {
            _me.Weight = 127; _me.WearWeight = 127; _me.HandWeight = 127;   // @4743
            Dbg($"[Weight] 校验和不符（{recog}+{param}+{tag} != {check}）→ 三档置 127");
        }
        return ok;
    }

    // ================================================================================
    // 卖 / 修 / 寄存 三模式（@4827-4896）
    // ================================================================================

    /// <summary>台湾 @5874-5880 ClientGetSendUserSell。</summary>
    public void ClientGetSendUserSell(int merchant) => ShowShopSellDlg(SpotDlgMode.dmSell, merchant);

    /// <summary>台湾 @5882-5888 ClientGetSendUserRepair。</summary>
    public void ClientGetSendUserRepair(int merchant) => ShowShopSellDlg(SpotDlgMode.dmRepair, merchant);

    /// <summary>台湾 @5890-5896 ClientGetSendUserStorage。</summary>
    public void ClientGetSendUserStorage(int merchant) => ShowShopSellDlg(SpotDlgMode.dmStorage, merchant);

    /// <summary>台湾 @5838-5871 ClientGetSendMakeDrugList（炼药菜单，结构与货单完全一致）。</summary>
    public void ClientGetSendMakeDrugList(int merchant, string body)
    {
        ResetMenuDlg();                                           // @5844
        CurMerchant = merchant;                                   // @5846
        FillMenuFromBody(body);                                   // @5850-5866
        ShowShopMenuDlg();                                        // @5867
        CurDetailItem = "";                                       // @5868
        BoMakeDrugMenu = true;                                    // @5869
    }

    /// <summary>台湾 @4835-4841 SM_SENDBUYPRICE。</summary>
    public void ClientGetSellPrice(int price)
    {
        if (!SellDlgItem.S.Empty)                                  // @4837
            SellPriceStr = price > 0 ? price + "金币" : "????金币"; // @4838-4839
    }

    /// <summary>台湾 @4843-4848 SM_USERSELLITEM_OK。</summary>
    public void ClientGetUserSellOk(int gold)
    {
        _lastestClickTime = Environment.TickCount;                 // @4845
        _me.Gold = gold;                                           // @4846
        _sellDlgWait.SetEmpty();                                   // @4847
    }

    /// <summary>台湾 @4850-4856 SM_USERSELLITEM_FAIL。</summary>
    public void ClientGetUserSellFail()
    {
        if (!_sellDlgWait.S.Empty) AddItemBag(_sellDlgWait);        // @4852
        _sellDlgWait.SetEmpty();                                    // @4853
        MessageDlg("你不能卖这个物品", MB.Ok);                       // @4854
    }

    /// <summary>台湾 @4858-4864 SM_SENDREPAIRCOST。</summary>
    public void ClientGetRepairCost(int cost)
    {
        if (!SellDlgItem.S.Empty)                                   // @4860
            SellPriceStr = cost >= 0 ? cost + "金币" : "????金币";   // @4861-4862
    }

    /// <summary>台湾 @4866-4876 SM_USERREPAIRITEM_OK。</summary>
    public void ClientGetUserRepairOk(int gold, int dura, int duramax)
    {
        if (!_sellDlgWait.S.Empty) _lastestClickTime = Environment.TickCount;   // @4868
        _me.Gold = gold;                                            // @4869
        _sellDlgWait.Dura = dura;                                    // @4870
        _sellDlgWait.DuraMax = duramax;                              // @4871
        AddItemBag(_sellDlgWait);                                    // @4872
        _sellDlgWait.SetEmpty();                                     // @4873
    }

    /// <summary>台湾 @4877-4882 SM_USERREPAIRITEM_FAIL。</summary>
    public void ClientGetUserRepairFail()
    {
        if (!_sellDlgWait.S.Empty) AddItemBag(_sellDlgWait);         // @4879
        _sellDlgWait.SetEmpty();                                      // @4880
        MessageDlg("你不能修理这个物品.", MB.Ok);                     // @4881
    }

    /// <summary>台湾 @4884-4897 SM_STORAGE_OK / FULL / FAIL。</summary>
    public void ClientGetStorageResult(ushort ident)
    {
        _lastestClickTime = Environment.TickCount;                    // @4886
        if (ident != MsgId.SM_STORAGE_OK)                              // @4887
        {
            string msg = ident == MsgId.SM_STORAGE_FULL
                ? "你的个人包袱已经满了，你不能再寄存任何东西了。"        // @4889
                : "你不能寄存。";                                       // @4891
            MessageDlg(msg, MB.Ok);                                    // @4893
            if (!_sellDlgWait.S.Empty) AddItemBag(_sellDlgWait);        // @4894
        }
        _sellDlgWait.SetEmpty();                                       // @4896
    }

    /// <summary>台湾 @4902-4913 SM_TAKEBACKSTORAGEITEM_OK / FAIL / FULLBAG。</summary>
    public void ClientGetTakeBackResult(ushort ident, int serverIndex)
    {
        _lastestClickTime = Environment.TickCount;                     // @4904
        if (ident != MsgId.SM_TAKEBACKSTORAGEITEM_OK)                   // @4905
        {
            string msg = ident == MsgId.SM_TAKEBACKSTORAGEITEM_FULLBAG
                ? "你不能再携带更多东西了。"                             // @4907
                : "你不能取回。";                                        // @4909
            MessageDlg(msg, MB.Ok);                                     // @4911
        }
        else DelStorageItem(serverIndex);                                // @4913
    }

    /// <summary>台湾 FState.pas@4563-4578 DelStorageItem：Price = serverIndex 的那行删掉。</summary>
    public void DelStorageItem(int itemServerIndex)
    {
        for (int i = 0; i < MenuList.Count; i++)
        {
            ClientGoods pg = MenuList[i];
            if (pg.Price == itemServerIndex)                             // @4570
            {
                MenuList.RemoveAt(i);                                    // @4572
                if (i < SaveItemList.Count) SaveItemList.RemoveAt(i);     // @4573
                if (MenuIndex > MenuList.Count - 1) MenuIndex = MenuList.Count - 1;   // @4574
                break;
            }
        }
    }

    // ================================================================================
    // 购买 / 详情（@4916-4951）
    // ================================================================================

    /// <summary>台湾 @4916-4920 SM_BUYITEM_SUCCESS。</summary>
    public void ClientGetBuyItemOk(int gold, int param, int tag)
    {
        _me.Gold = gold;                                             // @4918
        SoldOutGoods(MakeLong(param, tag));                          // @4920
    }

    /// <summary>台湾 FState.pas@4546-4561 SoldOutGoods：Grade&gt;=0 且 Stock=serverIndex 的那行删掉。</summary>
    public void SoldOutGoods(int itemServerIndex)
    {
        for (int i = 0; i < MenuList.Count; i++)
        {
            ClientGoods pg = MenuList[i];
            if (pg.Grade >= 0 && pg.Stock == itemServerIndex)          // @4553
            {
                MenuList.RemoveAt(i);                                   // @4555
                if (i < MenuItemList.Count) MenuItemList.RemoveAt(i);    // @4556
                if (MenuIndex > MenuList.Count - 1) MenuIndex = MenuList.Count - 1;   // @4557
                break;
            }
        }
    }

    /// <summary>台湾 @4939-4977 ClientGetSendDetailGoodsList（详情货单）。</summary>
    public void ClientGetSendDetailGoodsList(int merchant, int count, int topline, string bodystr)
    {
        ResetMenuDlg();                                                // @5946
        CurMerchant = merchant;                                        // @5948
        string body = EdCode.DecodeString(bodystr);                     // @5950
        while (true)
        {
            if (string.IsNullOrEmpty(body)) break;
            body = MirSocket.GetValidStr3(body, out string data, '/');
            if (!string.IsNullOrEmpty(data))
            {
                byte[] raw = EdCode.Decode6BitBuf(data, RecordCodec.CLIENT_ITEM_SIZE);
                MenuItemList.Add(RecordCodec.DecodeClientItem(raw));     // @5957
            }
            else break;
        }
        for (int i = 0; i < MenuItemList.Count; i++)                     // @5964-5972
        {
            ClientItem it = MenuItemList[i];
            MenuList.Add(new ClientGoods
            {
                Name = it.S.Name,
                SubMenu = 0,
                Price = it.DuraMax,
                Stock = it.MakeIndex,
                Grade = (int)Math.Round(it.Dura / 1000.0, MidpointRounding.ToEven),
            });
        }
        ShowShopMenuDlg();                                               // @5973
        BoDetailMenu = true;                                             // @5974
        MenuTopLine = topline;                                           // @5975
    }

    // ================================================================================
    // 编组 / 行会（@5030-5053 / @6000-6124）
    // ================================================================================

    /// <summary>台湾 @5997-6010 ClientGetGroupMembers。</summary>
    public void ClientGetGroupMembers(string bodystr)
    {
        GroupMembers.Clear();                                            // @6001
        string rest = bodystr ?? "";
        while (true)
        {
            if (string.IsNullOrEmpty(rest)) break;
            rest = MirSocket.GetValidStr3(rest, out string memb, '/');
            if (!string.IsNullOrEmpty(memb)) GroupMembers.Add(memb);      // @6006
            else break;
        }
        Dbg($"[Group] 成员 {GroupMembers.Count} 人");
    }

    /// <summary>台湾 GroupMembers.Clear（@5027 SM_GROUPCANCEL）。</summary>
    public void ClearGroupMembers() => GroupMembers.Clear();

    /// <summary>台湾 @6012-6083 ClientGetOpenGuildDlg（行会主页正文）。</summary>
    public void ClientGetOpenGuildDlg(string bodystr)
    {
        // 台湾 ClMain.pas@5040：ClientGetOpenGuildDlg(DecodeString(body)) —— 解码在调用方做，
        // 本函数直接用已解码串。此前这里又 DecodeStringData 了一次（双重解码），
        // '\r' 分隔符被破坏，GetValidStr3 切不出行会名/公告分段，GuildStrs 全空 → 行会窗正文一片空白。
        string str = bodystr ?? "";                                       // @6017 已由调用方解码
        str = MirSocket.GetValidStr3(str, out Guild, '\r');              // @6018
        str = MirSocket.GetValidStr3(str, out GuildFlag, '\r');          // @6019
        str = MirSocket.GetValidStr3(str, out string data, '\r');        // @6020
        GuildCommanderMode = data == "1";                                 // @6021-6022

        GuildStrs.Clear();                                                // @6024
        GuildNotice.Clear();                                              // @6025
        int pstep = 0;                                                    // @6026
        string linestr = "";
        while (true)
        {
            if (string.IsNullOrEmpty(str)) break;                          // @6028
            str = MirSocket.GetValidStr3(str, out data, '\r');              // @6029
            if (data == "<Notice>")                                        // @6030
            {
                GuildStrs.Add((((char)7) + "公告", 0xFFFFFF));
                GuildStrs.Add((" ", 0xFFFFFF));
                pstep = 1;
                continue;
            }
            if (data == "<KillGuilds>")                                    // @6036
            {
                GuildStrs.Add((" ", 0xFFFFFF));
                GuildStrs.Add((((char)7) + "敌对行会", 0xFFFFFF));
                GuildStrs.Add((" ", 0xFFFFFF));
                pstep = 2;
                linestr = "";
                continue;
            }
            if (data == "<AllyGuilds>")                                    // @6044
            {
                if (linestr.Length != 0) GuildStrs.Add((linestr, 0xFFFFFF));
                linestr = "";
                GuildStrs.Add((" ", 0xFFFFFF));
                GuildStrs.Add((((char)7) + "联盟行会", 0xFFFFFF));
                GuildStrs.Add((" ", 0xFFFFFF));
                pstep = 3;
                continue;
            }
            if (pstep == 1) GuildNotice.Add(data);                          // @6054-6055
            if (data.Length != 0 && data[0] == '<')                        // @6057-6066
            {
                if (ArrestString(data, out string s1)) { GuildStrs.Add((" ", 0xFFFFFF)); GuildStrs.Add((((char)7) + s1, 0xFFFFFF)); GuildStrs.Add((" ", 0xFFFFFF)); continue; }
            }
            if (pstep == 2 || pstep == 3)                                   // @6068-6075
            {
                if (linestr.Length > 80) { GuildStrs.Add((linestr, 0xFFFFFF)); linestr = ""; }
                else linestr += FmStr(data, 18);
                continue;
            }
            GuildStrs.Add((data, 0xFFFFFF));                                // @6077
        }
        if (linestr.Length != 0) GuildStrs.Add((linestr, 0xFFFFFF));        // @6080
        ShowGuildDlg();                                                     // @6082
    }

    /// <summary>台湾 <c>GuildFlag</c>（@6019 / @5812 顶部标题行）。</summary>
    public string GuildFlag = "";

    /// <summary>台湾 @6085-6124 ClientGetSendGuildMemberList。</summary>
    public void ClientGetSendGuildMemberList(string body)
    {
        // 台湾 @5046 同样是调用方先 DecodeString(body)，本函数不再二次解码。
        string str = body ?? "";                                           // @6090 已由调用方解码
        GuildStrs.Clear();                                                 // @6091
        GuildMembers.Clear();                                              // @6092
        int rank = 0;                                                      // @6093
        string members = "";
        string rankname = "";
        while (true)
        {
            if (string.IsNullOrEmpty(str)) break;                           // @6095
            str = MirSocket.GetValidStr3(str, out string data, '/');         // @6096
            if (string.IsNullOrEmpty(data)) break;
            if (data[0] == '#')                                             // @6098
            {
                rank = ParseIntOr(data.Substring(1), 0);
                continue;
            }
            if (data[0] == '*')                                             // @6102
            {
                if (members.Length != 0) GuildStrs.Add((members, 0xFFFFFF));
                rankname = data.Substring(1);
                members = "";
                GuildStrs.Add((" ", 0xFFFFFF));
                if (GuildCommanderMode)
                    GuildStrs.Add((FmStr("(" + rank + ")", 3) + "<" + rankname + ">", 0xFFFFFF));
                else
                    GuildStrs.Add(("<" + rankname + ">", 0xFFFFFF));
                GuildMembers.Add("#" + rank + " <" + rankname + ">");
                continue;
            }
            if (members.Length > 80) { GuildStrs.Add((members, 0xFFFFFF)); members = ""; }
            members += FmStr(data, 18);                                      // @6118
            GuildMembers.Add(data);                                          // @6119
        }
        if (members.Length != 0) GuildStrs.Add((members, 0xFFFFFF));         // @6122-6123
    }

    /// <summary>台湾 @6296-6302 ClientGetChangeGuildName。</summary>
    public void ClientGetChangeGuildName(string body)
    {
        // 台湾 ClMain.pas@6300：str := GetValidStr3(body, GuildName, ['/']) —— 写入 TFrmMain.GuildName（@388），
        // FState.pas@2769 装备栏画的正是这个字段。本地原先写进 Guild（那是行会窗标题 @5754，来源应是
        // ClientGetOpenGuildDlg），而 equip 栏读的 _me.GuildName 从无赋值点，所以建会后一直不显示。
        GuildName = MirSocket.GetValidStr3(body ?? "", out string rankName, '/');   // @6300
        Guild = GuildName;                                                          // 行会窗标题同步（本地无 @6018 时也有值）
        GuildRankName = rankName.Trim();                                            // @6301
    }

    /// <summary>台湾 TFrmMain.GuildName（@388）。装备栏 @2769 与聊天框 @5429 都用它。</summary>
    public string GuildName = "";

    /// <summary>台湾 FrmMain.GuildRankName（@389）。</summary>
    public string GuildRankName = "";

    // ================================================================================
    // 交易（@5055-5148）
    // ================================================================================

    /// <summary>台湾 @5066-5078 SM_DEALCANCEL。</summary>
    public void DealCancel()
    {
        MoveDealItemToBag();                                              // @5068
        if (!DealDlgItem.S.Empty)                                          // @5069-5072
        {
            AddItemBag(DealDlgItem);
            DealDlgItem.SetEmpty();
        }
        if (DealGold > 0)                                                  // @5073-5076
        {
            _me.Gold += DealGold;
            DealGold = 0;
        }
        CloseDealDlg();                                                    // @5077
    }

    /// <summary>台湾 @5080-5086 SM_DEALADDITEM_OK。</summary>
    public void DealAddItemOk()
    {
        _dealActionTime = Environment.TickCount;                           // @5082
        if (!DealDlgItem.S.Empty)                                          // @5083
        {
            AddDealItem(DealDlgItem);                                      // @5084
            DealDlgItem.SetEmpty();                                        // @5085
        }
    }

    /// <summary>台湾 @5088-5094 SM_DEALADDITEM_FAIL。</summary>
    public void DealAddItemFail()
    {
        _dealActionTime = Environment.TickCount;                           // @5090
        if (!DealDlgItem.S.Empty)                                          // @5091
        {
            AddItemBag(DealDlgItem);
            DealDlgItem.SetEmpty();
        }
    }

    /// <summary>台湾 @5096-5102 SM_DEALDELITEM_OK（只清格，物品由服务器端处理）。</summary>
    public void DealDelItemOk()
    {
        _dealActionTime = Environment.TickCount;                           // @5098
        DealDlgItem.SetEmpty();                                            // @5100
    }

    /// <summary>台湾 @5104-5115 SM_DEALDELITEM_FAIL。</summary>
    public void DealDelItemFail()
    {
        _dealActionTime = Environment.TickCount;                           // @5106
        if (!DealDlgItem.S.Empty)                                          // @5107
        {
            DelItemBag(DealDlgItem.S.Name, DealDlgItem.MakeIndex);           // @5108
            AddDealItem(DealDlgItem);                                       // @5109
            if (Inv.MovingItem.MakeIndex == DealDlgItem.MakeIndex &&
                Inv.MovingItem.S.Name == DealDlgItem.S.Name)                 // @5110
            {
                Inv.ItemMoving = false;                                     // @5111
                Inv.MovingItem.S.Name = "";                                 // @5112
            }
            DealDlgItem.SetEmpty();                                        // @5114
        }
    }

    /// <summary>台湾 @6267-6275 ClientGetDealRemoteAddItem。</summary>
    public void ClientGetDealRemoteAddItem(string body)
    {
        if (string.IsNullOrEmpty(body)) return;
        AddDealRemoteItem(RecordCodec.DecodeClientItem(EdCode.Decode6BitBuf(body, RecordCodec.CLIENT_ITEM_SIZE)));
    }

    /// <summary>台湾 @6277-6285 ClientGetDealRemoteDelItem。</summary>
    public void ClientGetDealRemoteDelItem(string body)
    {
        if (string.IsNullOrEmpty(body)) return;
        DelDealRemoteItem(RecordCodec.DecodeClientItem(EdCode.Decode6BitBuf(body, RecordCodec.CLIENT_ITEM_SIZE)));
    }

    /// <summary>台湾 ClFunc AddDealRemoteItem：填 DealRemoteItems 第一个空格。</summary>
    public void AddDealRemoteItem(ClientItem ci)
    {
        for (int i = 0; i < DealRemoteItems.Length; i++)
        {
            if (DealRemoteItems[i].S.Empty)
            {
                DealRemoteItems[i] = ci.Clone();
                return;
            }
        }
    }

    /// <summary>台湾 ClFunc DelDealRemoteItem：同名同 MakeIndex 清空。</summary>
    public void DelDealRemoteItem(ClientItem ci)
    {
        for (int i = 0; i < DealRemoteItems.Length; i++)
        {
            if (DealRemoteItems[i].S.Name == ci.S.Name && DealRemoteItems[i].MakeIndex == ci.MakeIndex)
            {
                DealRemoteItems[i].SetEmpty();
                return;
            }
        }
    }

    /// <summary>@5128/@5134 的分支落点：交易金币与我方金币都由服务器回包给。</summary>
    public void SetDealGold(int dealGold, int myGold)
    {
        DealGold = dealGold;
        _me.Gold = myGold;
        _dealActionTime = Environment.TickCount;
    }

    /// <summary>@5140 SM_DEALREMOTECHGGOLD。</summary>
    public void SetDealRemoteGold(int remoteGold) => DealRemoteGold = remoteGold;

    /// <summary>台湾 DealDlgItem（交易窗里「已点确认、还没等到回包」的那一格）。</summary>
    public ClientItem DealDlgItem = new ClientItem();

    /// <summary>台湾 <c>ClFunc.pas@311-320 MoveDealItemToBag</cite>：DealItems 全部回背包后清空。</summary>
    private void MoveDealItemToBag()
    {
        for (int i = 0; i < DealItems.Length; i++)
            if (!DealItems[i].S.Empty) AddItemBag(DealItems[i]);
        for (int i = 0; i < DealItems.Length; i++) DealItems[i].SetEmpty();
    }

    // ================================================================================
    // @5276 SM_NEXTTIME_PASSWORD / @5283 SM_PLAYDICE
    // ================================================================================

    /// <summary>台湾 @5277：聊天输入框密码字符（EdChat.PasswordChar）。</summary>
    public char ChatPasswordChar = '\0';
    public void SetPasswordChar()
    {
        if (ChatPasswordChar == '\0') ChatPasswordChar = '*';               // @5277
    }

    /// <summary>
    /// 台湾 @5283-5306 SM_PLAYDICE：10 个骰子从 lParam1(4B)/lParam2(4B)/lTag1(2B) 各自解出一点，
    /// 结果串由 body 尾部 EncodeString 给出，随后把玩家选择回发 CM_MERCHANTDLGSELECT。
    /// 本地没有 DiceArr 骰子动画窗，用真实结果串弹框代替动画（不伪造点数）。
    /// </summary>
    public void RunDice(int count, int l1, int l2, int t1, int t2, string resultStr, int recog)
    {
        int[] dice = new int[10];
        dice[0] = l1 & 0xFF; dice[1] = (l1 >> 8) & 0xFF; dice[2] = (l1 >> 16) & 0xFF; dice[3] = (l1 >> 24) & 0xFF;
        dice[4] = l2 & 0xFF; dice[5] = (l2 >> 8) & 0xFF; dice[6] = (l2 >> 16) & 0xFF; dice[7] = (l2 >> 24) & 0xFF;
        dice[8] = t1 & 0xFF; dice[9] = (t1 >> 8) & 0xFF;

        string text = resultStr ?? "";
        for (int i = 0; i < count && i < 10; i++) text += (i == 0 ? "" : " ") + dice[i];
        DialogSize = 0;                                                     // @5298
        MessageDlg(text, MB.Ok);                                            // @5299（本地无骰子窗）
        OnSendClientMessageBody?.Invoke(MsgId.CM_MERCHANTDLGSELECT, recog, 0, 0, 0, resultStr ?? "");   // @5306
        Dbg($"[Dice] count={count} result={resultStr}");
    }

    /// <summary>台湾 @5255/@5268/@5273/@5106 的 LastestClickTime := GetTickCount。</summary>
    public void TouchLastestClickTime() => _lastestClickTime = Environment.TickCount;

    // ================================================================================

    /// <summary>台湾 <c>fmstr(s, n)</summary>：按显示宽度补/截到 n 个半角宽（中文 2）。</summary>
    private static string FmStr(string s, int width)
    {
        s ??= "";
        int w = 0;
        var sb = new System.Text.StringBuilder();
        foreach (char c in s)
        {
            int cw = c > 0x7F ? 2 : 1;
            if (w + cw > width) break;
            sb.Append(c);
            w += cw;
        }
        while (w < width) { sb.Append(' '); w++; }
        return sb.ToString();
    }

    /// <summary>台湾 <c>ArrestStringEx(s,'&lt;','&gt;',out)</summary>：取第一对尖括号内的内容。</summary>
    private static bool ArrestString(string s, out string inner)
    {
        inner = "";
        int a = s.IndexOf('<');
        if (a < 0) return false;
        int b = s.IndexOf('>', a + 1);
        if (b < 0) return false;
        inner = s.Substring(a + 1, b - a - 1);
        return inner.Length != 0;
    }

    private static int MakeLong(int low, int high) => (low & 0xFFFF) | ((high & 0xFFFF) << 16);

    /// <summary>台湾 ClientGetSendGoodsList / ClientGetSendMakeDrugList 共用的货单解析。</summary>
    private void FillMenuFromBody(string body)
    {
        string b = EdCode.DecodeStringData(body ?? "");          // @5816 / @5850 商品名来自 StdItems(GBK)
        while (!string.IsNullOrEmpty(b))
        {
            b = MirSocket.GetValidStr3(b, out string gname, '/');
            b = MirSocket.GetValidStr3(b, out string gsub, '/');
            b = MirSocket.GetValidStr3(b, out string gprice, '/');
            b = MirSocket.GetValidStr3(b, out string gstock, '/');
            if (gname.Length != 0 && gprice.Length != 0 && gstock.Length != 0)
            {
                MenuList.Add(new ClientGoods
                {
                    Name = gname,
                    SubMenu = ParseIntOr(gsub, 0),
                    Price = ParseIntOr(gprice, 0),
                    Stock = ParseIntOr(gstock, 0),
                    Grade = -1,
                });
            }
            else break;
        }
    }

    private static int ParseIntOr(string s, int def)
        => int.TryParse(s, System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out int v) ? v : def;
}
