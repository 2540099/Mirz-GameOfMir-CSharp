using System;
using System.Collections.Generic;
using System.IO;

namespace MirClient;

/// <summary>
/// 台湾 Common\Grobal2.pas @315-357 `TStdItem`（「固福2」非 EI 分支，Name 为 string[14]）。
/// 字段名、顺序、位宽逐条照抄；AC/MAC/DC/MC/SC 是 word，低字节=下限、高字节=上限。
/// </summary>
public sealed class StdItem
{
    public string Name = "";        // string[14]
    public int StdMode;
    public int Shape;
    public int Weight;
    public int AniCount;
    public int SpecialPwr;          // shortint（1..10 强度 / -1..-50 神圣+ / -51..-100 神圣-）
    public int ItemDesc;            // $01 未鉴定 / $02 不可取下 / $04 永不取下 / $08 死亡爆出 / $10 永不掉落
    public int Looks;               // word
    public int DuraMax;             // word（StdMode=4 的技能书当"所需等级"用）
    public int AC, MAC, DC, MC, SC; // word
    public int Need, NeedLevel;
    public int Price, Stock;
    public int AtkSpd, Agility, Accurate, MgAvoid, Strong, Undead;
    public int HpAdd, MpAdd, ExpAdd;
    public int EffType1, EffRate1, EffValue1;
    public int EffType2, EffRate2, EffValue2;

    public bool Empty => string.IsNullOrEmpty(Name);

    /// <summary>台湾 `TStdItem` 是 record，整体赋值＝值语义拷贝。
    /// C# 里 StdItem 是引用类型，Move/交换时必须显式复制，否则清源格的 Name 会把手上那份也清掉。</summary>
    public StdItem Copy() => (StdItem)MemberwiseClone();
}

/// <summary>台湾 @449-455 `TClientItem`：S + MakeIndex + Dura + DuraMax（后两个是实例持久，覆盖 S.DuraMax 的"标准上限"语义）。</summary>
public sealed class ClientItem
{
    public StdItem S = new StdItem();
    public int MakeIndex;
    public int Dura;
    public int DuraMax;

    public bool Empty => S.Empty;

    public ClientItem Clone()
    {
        var c = new ClientItem();
        c.S = S.Copy();             // 台湾 `MovingItem.Item := ItemArr[idx]` 是记录整体赋值（值语义）
        c.MakeIndex = MakeIndex;
        c.Dura = Dura;
        c.DuraMax = DuraMax;
        return c;
    }

    public void SetEmpty()
    {
        S = new StdItem();
        MakeIndex = 0;
        Dura = 0;
        DuraMax = 0;
    }
}

/// <summary>台湾 `PTClientMagic` 显示子集（FState.pas @2681-2724 / @3210-3237 用到）。</summary>
public sealed class MagicInfo
{
    public string MagicName = "";
    public int MagicId;
    public int Effect;              // 图标帧 = Effect*2（WMagIcon / MagIcon.wil）
    public int Level;               // 0..3
    public int CurTrain;
    public int[] MaxTrain = new int[4];
    public char Key = '\0';         // '1'..'8'

    // ---- 台湾 TDefMagic 施法字段（ClMain.pas @2061/@2062/@2083/@2106 用到）----
    public int Spell;               // Def.Spell：施法消耗 MP（基础值）
    public int DefSpell;            // Def.DefSpell：额外消耗 MP
    public int EffectType;          // Def.EffectType：0 = 剑术路径（SendSpellMsg 只发 Dir），否则魔法路径（发瓦片坐标+Effect）
    public int DelayTime;           // Def.DelayTime：施法后延迟（MagicDelayTime = 200 + DelayTime，@2106）
}

/// <summary>
/// 台湾 ClMain.pas @395 `ItemArr`、@394 `UseItems`、`ItemMoving/MovingItem/MouseItem` 的宿主。
/// 数据来源全部是服务器回包（SM_BAGITEMS / SM_SENDUSEITEMS / SM_SENDMYMAGIC），本地不留任何占位数据。
/// </summary>
public sealed class Inventory
{
    public const int MAXBAGITEM = 52;      // ClMain.pas @38 MAXBAGITEMCL = 52
    public const int MAXBAGITEMCL = 52;

    // Grobal2.pas @1544-1557（线上的真实槽号，服务端 CM_TAKEONITEM 的 where
    // 与 SM_SENDUSEITEMS 的 index 都用这套序号，必须逐值一致）
    public const int U_DRESS = 0;
    public const int U_WEAPON = 1;
    public const int U_RIGHTHAND = 2;
    public const int U_NECKLACE = 3;
    public const int U_HELMET = 4;
    public const int U_ARMRINGL = 5;
    public const int U_ARMRINGR = 6;
    public const int U_RINGL = 7;
    public const int U_RINGR = 8;
    public const int U_BUJUK = 9;
    public const int U_BELT = 10;
    public const int U_BOOTS = 11;
    public const int U_CHARM = 12;

    // FState.pas @17-19
    public const int RING_OF_UNKNOWN = 130;
    public const int BRACELET_OF_UNKNOWN = 131;
    public const int HELMET_OF_UNKNOWN = 132;

    /// <summary>FState.pas @525 全局，@617 初始化 FALSE；@4472-4474 修理界面期间置 TRUE</summary>
    public bool BoNoDisplayMaxDura;

    public readonly ClientItem[] ItemArr = new ClientItem[MAXBAGITEM];
    public readonly ClientItem[] UseItems = new ClientItem[13];

    /// <summary>台湾 <c>ClMain.pas@407 BoBagLoaded: Boolean;</c>：
    /// 只在 <c>ClientGetBagItmes</c>（@5645）置 TRUE，表示「这一轮进过游戏、背包已到位」，
    /// 是 <c>Savebags</c> 的前置条件（@1523/@1532/@5447/@5464 都是 <c>if BoBagLoaded then</c>）。</summary>
    public bool BoBagLoaded;

    /// <summary>
    /// 台湾四处 Savebags 的完整文件名：<c>'.\Data\' + ServerName + '.' + CharName + '.itm'</c>。
    /// 由 <c>UiPanel.SetBagFile</c> 在拿到角色名后写入；空串表示「还没登录到具体角色」，不写盘。
    /// </summary>
    public string BagFilePath = "";

    // 台湾 ClMain.pas：ItemMoving / MovingItem(Item+Index) / MouseItem / MouseStateItem
    public bool ItemMoving;
    public ClientItem MovingItem = new ClientItem();
    public int MovingIndex;         // 台湾 MovingItem.Index
    public int MouseIndex = -1;     // 记录来源槽（-1 = 无；-97/-98 见 DGoldClick）

    /// <summary>当前鼠标所指物品（台湾 MouseStateItem / MouseItem）。null = 无</summary>
    public ClientItem MouseStateItem;

    /// <summary>背包/快捷栏窗的悬停物品（台湾 MouseItem，DItemBagDirectPaint 三行读它）</summary>
    public ClientItem MouseItem;

    public readonly List<MagicInfo> MagicList = new List<MagicInfo>();

    public Inventory()
    {
        for (int i = 0; i < MAXBAGITEM; i++) ItemArr[i] = new ClientItem();
        for (int i = 0; i < 13; i++) UseItems[i] = new ClientItem();
        // 物品/装备/魔法只来自服务器回包：SM_BAGITEMS@201 / SM_SENDUSEITEMS@621 / SM_SENDMYMAGIC@211 / SM_ADDITEM@200
    }

    // ===================== 台湾 ClFunc.pas@115-139 背包存档（.itm） =====================

    /// <summary>
    /// 台湾 <c>ClFunc.pas@115-126 SaveBags(flname, pbuf)</c>：
    /// <code>
    /// if FileExists (flname) then fhandle := FileOpen (flname, fmOpenWrite or fmShareDenyNone)
    /// else fhandle := FileCreate (flname);
    /// if fhandle &gt; 0 then begin
    ///   FileWrite (fhandle, pbuf^, sizeof(TClientItem) * MAXBAGITEMCL);
    ///   FileClose (fhandle);
    /// end;
    /// </code>
    /// 等价：52 件 × 84 字节一次性覆盖写。返回值只用于日志（失败时原文同样静默）。
    /// </summary>
    public bool SaveBags()
    {
        if (string.IsNullOrEmpty(BagFilePath)) return false;
        byte[] buf = new byte[RecordCodec.CLIENT_ITEM_SIZE * MAXBAGITEMCL];
        for (int i = 0; i < MAXBAGITEMCL; i++)
        {
            byte[] one = RecordCodec.EncodeClientItem(i < ItemArr.Length ? ItemArr[i] : null);
            Array.Copy(one, 0, buf, i * RecordCodec.CLIENT_ITEM_SIZE, RecordCodec.CLIENT_ITEM_SIZE);
        }
        try
        {
            string dir = Path.GetDirectoryName(BagFilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(BagFilePath, buf);
            return true;
        }
        catch { return false; }
    }

    /// <summary>
    /// 台湾 <c>ClFunc.pas@128-139 Loadbags(flname, pbuf)</c>：
    /// <code>
    /// if FileExists (flname) then begin
    ///   fhandle := FileOpen (flname, fmOpenRead or fmShareDenyNone);
    ///   if fhandle &gt; 0 then begin
    ///     FileRead (fhandle, pbuf^, sizeof(TClientItem) * MAXBAGITEMCL);
    ///     FileClose (fhandle);
    ///   end;
    /// end;
    /// </code>
    /// 目标数组由调用方先 <c>FillChar</c> 清零（原文 @5639），这里照做；
    /// 文件不存在或短于 52 件时**只填到有的那部分**，其余保持空 —— 原文 <c>FileRead</c> 读到多少算多少。
    /// </summary>
    public void LoadBags(ClientItem[] saveArr)
    {
        if (saveArr == null) return;
        for (int i = 0; i < MAXBAGITEMCL; i++) saveArr[i] = new ClientItem();   // @5639 FillChar
        if (string.IsNullOrEmpty(BagFilePath) || !File.Exists(BagFilePath)) return;
        try
        {
            byte[] buf = File.ReadAllBytes(BagFilePath);
            for (int i = 0; i < MAXBAGITEMCL; i++)
            {
                int o = i * RecordCodec.CLIENT_ITEM_SIZE;
                if (o + RecordCodec.CLIENT_ITEM_SIZE > buf.Length) break;
                byte[] one = new byte[RecordCodec.CLIENT_ITEM_SIZE];
                Array.Copy(buf, o, one, 0, RecordCodec.CLIENT_ITEM_SIZE);
                ClientItem cu = RecordCodec.DecodeClientItem(one);
                if (!cu.Empty) saveArr[i] = cu;                                 // 空格保持空对象
            }
        }
        catch { }
    }

    /// <summary>
    /// 台湾 <c>ClMain.pas@5588-5629 CompareItemArr</c>（<c>ClientGetBagItmes</c> 的内嵌函数），逐行照抄：
    /// <code>
    /// flag := TRUE;
    /// for i:=0 to MAXBAGITEMCL-1 do begin
    ///    if ItemSaveArr[i].S.Name &lt;&gt; '' then begin
    ///       flag := FALSE;
    ///       for j:=0 to MAXBAGITEMCL-1 do begin
    ///          if (ItemArr[j].S.Name = ItemSaveArr[i].S.Name) and
    ///             (ItemArr[j].MakeIndex = ItemSaveArr[i].MakeIndex) then begin
    ///             if (ItemArr[j].Dura = ItemSaveArr[i].Dura) and
    ///                (ItemArr[j].DuraMax = ItemSaveArr[i].DuraMax) then flag := TRUE;
    ///             break;
    ///          end;
    ///       end;
    ///       if not flag then break;
    ///    end;
    /// end;
    /// if flag then begin  ...反向再来一遍...  end;
    /// </code>
    /// 语义：存档与「服务器刚下发的背包」必须**双向全等且逐件持久一致**才返回 TRUE。
    /// 任何增减、任何持久变化都返回 FALSE；首次登录存档为空时第一轮不进入、
    /// 第二轮（服务器有货）必然失败 → 同样 FALSE，所以不会把新背包清空。
    /// </summary>
    public bool CompareItemArr(ClientItem[] saveArr)
    {
        if (saveArr == null) return false;
        bool flag = true;

        for (int i = 0; i < MAXBAGITEMCL; i++)                    // @5594 第一轮：存档 → 当前
        {
            if (saveArr[i].S.Name == "") continue;
            flag = false;
            for (int j = 0; j < MAXBAGITEMCL; j++)
            {
                if (ItemArr[j].S.Name == saveArr[i].S.Name && ItemArr[j].MakeIndex == saveArr[i].MakeIndex)
                {
                    if (ItemArr[j].Dura == saveArr[i].Dura && ItemArr[j].DuraMax == saveArr[i].DuraMax)
                        flag = true;
                    break;
                }
            }
            if (!flag) break;
        }

        if (flag)
        {
            for (int i = 0; i < MAXBAGITEMCL; i++)                // @5611 第二轮：当前 → 存档
            {
                if (ItemArr[i].S.Name == "") continue;
                flag = false;
                for (int j = 0; j < MAXBAGITEMCL; j++)
                {
                    if (ItemArr[i].S.Name == saveArr[j].S.Name && ItemArr[i].MakeIndex == saveArr[j].MakeIndex)
                    {
                        if (ItemArr[i].Dura == saveArr[j].Dura && ItemArr[i].DuraMax == saveArr[j].DuraMax)
                            flag = true;
                        break;
                    }
                }
                if (!flag) break;
            }
        }
        return flag;
    }

    /// <summary>台湾 <c>ClMain.pas@5642 Move(ItemSaveArr, ItemArr, sizeof(TClientItem)*MAXBAGITEMCL)</code>：
    /// 整块值语义覆盖。本地 <c>ClientItem</c> 是引用类型，必须深拷贝，否则
    /// <c>ItemArr</c> 与 <c>ItemSaveArr</c> 会指向同一批对象（后续 ArrangeltemBag 的 FillChar 会两边一起改）。</summary>
    public void CopySaveArrToItemArr(ClientItem[] saveArr)
    {
        if (saveArr == null) return;
        for (int i = 0; i < MAXBAGITEMCL; i++)
            ItemArr[i] = i < saveArr.Length ? saveArr[i].Clone() : new ClientItem();
    }



    /// <summary>ClMain.pas @2039-2052 GetMagicByKey：线性查 MagicList 里 Key 匹配的首条（无则 null）</summary>
    public MagicInfo GetMagicByKey(char key)
    {
        for (int i = 0; i < MagicList.Count; i++)
        {
            if (MagicList[i].Key == key) return MagicList[i];
        }
        return null;
    }

    // ================= 台湾 FState.pas @3606-3915 GetMouseItemInfo 直译 =================

    private static int Lobyte(int v) => v & 0xFF;
    private static int Hibyte(int v) => (v >> 8) & 0xFF;

    /// <summary>@3607-3613 GetDuraStr：Round(dura/1000) / Round(maxdura/1000)（BoNoDisplayMaxDura 为真时只显示前者）</summary>
    private string GetDuraStr(int dura, int maxdura)
    {
        if (!BoNoDisplayMaxDura)
            return RoundDiv(dura, 1000) + "/" + RoundDiv(maxdura, 1000);
        return RoundDiv(dura, 1000).ToString();
    }

    /// <summary>@3614-3620 GetDura100Str：同上，除数 100</summary>
    private string GetDura100Str(int dura, int maxdura)
    {
        if (!BoNoDisplayMaxDura)
            return RoundDiv(dura, 100) + "/" + RoundDiv(maxdura, 100);
        return RoundDiv(dura, 100).ToString();
    }

    /// <summary>Delphi Round 是银行家舍入（最近偶数），C# Math.Round 默认同语义</summary>
    private static int RoundDiv(int v, int d) => (int)Math.Round(v / (double)d);

    /// <summary>
    /// 台湾 FState.pas @3606-3915。item = MouseItem，bowear = 是否"已穿戴"（TRUE 时未鉴定装备也显示属性）。
    /// 输出 iname（物品名 + 尾随空格）、line1/2/3、useable（当前角色能否使用）。
    /// </summary>
    public void GetMouseItemInfo(ClientItem item, PlayerStats me, bool bowear,
                                 out string iname, out string line1, out string line2,
                                 out string line3, out bool useable)
    {
        iname = "";
        line1 = "";
        line2 = "";
        line3 = "";
        useable = true;                                     // @3623-3624
        if (me == null || item == null) return;              // @3622
        StdItem s = item.S;
        if (s.Empty) return;                                 // @3626

        iname = s.Name + " ";                                // @3627（尾随一个空格）

        switch (s.StdMode)
        {
            case 0:                                          // @3629 药
                if (s.AC > 0) line1 = "+" + s.AC + "HP ";
                if (s.MAC > 0) line1 = line1 + "+" + s.MAC + "MP";
                line1 = line1 + " 重量" + s.Weight;
                break;

            case 1:
            case 2:
            case 3:                                          // @3636
                line1 = line1 + "重量 " + s.Weight;
                break;

            case 4:                                          // @3640 技能书
                line1 = line1 + "重量 " + s.Weight;
                useable = false;
                switch (s.Shape)
                {
                    case 0:
                        line2 = "武士秘技";
                        line3 = "所需等级 " + s.DuraMax;
                        if (me.Job == 0 && me.Level >= s.DuraMax) useable = true;
                        break;
                    case 1:
                        line2 = "魔法书";
                        line3 = "所需等级 " + s.DuraMax;
                        if (me.Job == 1 && me.Level >= s.DuraMax) useable = true;
                        break;
                    case 2:
                        line2 = "道士秘技";
                        line3 = "所需等级 " + s.DuraMax;
                        if (me.Job == 2 && me.Level >= s.DuraMax) useable = true;
                        break;
                }
                break;

            case 5:
            case 6:                                          // @3665 武器
                useable = false;
                if ((s.ItemDesc & 0x01) != 0) iname = "(*)" + iname;   // @3668 未鉴定

                line1 = line1 + " 重量" + s.Weight +
                        " 持久力" + GetDuraStr(item.Dura, item.DuraMax);
                if (s.DC > 0)
                    line2 = "攻击 " + Lobyte(s.DC) + "-" + Hibyte(s.DC) + " ";
                if (s.MC > 0)
                    line2 = line2 + "魔法 " + Lobyte(s.MC) + "-" + Hibyte(s.MC) + " ";
                if (s.SC > 0)
                    line2 = line2 + "道术 " + Lobyte(s.SC) + "-" + Hibyte(s.SC) + " ";
                if (s.SpecialPwr >= 1 && s.SpecialPwr <= 10)
                    line2 = line2 + "强度+" + s.SpecialPwr + " ";
                if (s.SpecialPwr <= -1 && s.SpecialPwr >= -50)
                    line2 = line2 + "神圣+" + (-s.SpecialPwr) + " ";
                if (s.SpecialPwr <= -51 && s.SpecialPwr >= -100)
                    line2 = line2 + "神圣-" + ((-s.SpecialPwr) - 50) + " ";
                if (Hibyte(s.AC) > 0)
                    line3 = line3 + "准确+" + Hibyte(s.AC) + " ";
                if (Hibyte(s.MAC) > 0)
                {
                    if (Hibyte(s.MAC) > 10)
                        line3 = line3 + "攻击速度+" + (Hibyte(s.MAC) - 10) + " ";
                    else
                        line3 = line3 + "攻击速度-" + Hibyte(s.MAC) + " ";
                }
                if ((s.AC & 0x80) != 0) line3 = line3 + "祝 ";
                if (Lobyte(s.AC & 0x7F) > 0)
                    line3 = line3 + "幸运+" + Lobyte(s.AC & 0x7F) + " ";
                if (Lobyte(s.MAC) > 0)
                    line3 = line3 + "诅咒+" + Lobyte(s.MAC) + " ";
                switch (s.Need)                              // @3700
                {
                    case 0:
                        if (me.Level >= s.NeedLevel) useable = true;
                        line3 = line3 + "所需等级" + s.NeedLevel;
                        break;
                    case 1:
                        if (me.DcHigh >= s.NeedLevel) useable = true;
                        line3 = line3 + "所需攻击力" + s.NeedLevel;
                        break;
                    case 2:
                        if (me.McHigh >= s.NeedLevel) useable = true;
                        line3 = line3 + "所需魔法力" + s.NeedLevel;
                        break;
                    case 3:
                        if (me.ScHigh >= s.NeedLevel) useable = true;
                        line3 = line3 + "所需精神力" + s.NeedLevel;
                        break;
                }
                break;

            case 10:
            case 11:                                         // @3723 衣服
                useable = false;
                line1 = line1 + "重量" + s.Weight +
                        " 持久力" + GetDuraStr(item.Dura, item.DuraMax);
                if (s.AC > 0)
                    line2 = "防御" + Lobyte(s.AC) + "-" + Hibyte(s.AC) + " ";
                if (s.MAC > 0)
                    line2 = line2 + "魔防" + Lobyte(s.MAC) + "-" + Hibyte(s.MAC) + " ";
                if (s.DC > 0)
                    line2 = line2 + "攻击" + Lobyte(s.DC) + "-" + Hibyte(s.DC) + " ";
                if (s.MC > 0)
                    line2 = line2 + "魔法" + Lobyte(s.MC) + "-" + Hibyte(s.MC) + " ";
                if (s.SC > 0)
                    line2 = line2 + "道术" + Lobyte(s.SC) + "-" + Hibyte(s.SC);   // 末项无尾随空格（原文）
                switch (s.Need)                              // @3740
                {
                    case 0:
                        if (me.Level >= s.NeedLevel) useable = true;
                        line3 = "所需等级" + s.NeedLevel;
                        break;
                    case 1:
                        if (me.DcHigh >= s.NeedLevel) useable = true;
                        line3 = "所需攻击力" + s.NeedLevel;
                        break;
                    case 2:
                        if (me.McHigh >= s.NeedLevel) useable = true;
                        line3 = "所需魔法力" + s.NeedLevel;
                        break;
                    case 3:
                        if (me.ScHigh >= s.NeedLevel) useable = true;
                        line3 = "所需精神力" + s.NeedLevel;
                        break;
                }
                break;

            case 15:
            case 19:
            case 20:
            case 21:
            case 22:
            case 23:
            case 52:
            case 53:
            case 54:
            case 24:
            case 26:                                         // @3763-3768 首饰
                useable = false;
                line1 = line1 + "重量" + s.Weight;
                if (s.StdMode != 53)
                    line1 = line1 + " 持久力" + GetDuraStr(item.Dura, item.DuraMax);

                if ((s.Shape == RING_OF_UNKNOWN ||
                     s.Shape == BRACELET_OF_UNKNOWN ||
                     s.Shape == HELMET_OF_UNKNOWN) && !bowear)
                {
                    line2 = "????????";                     // @3780 鉴定前遮蔽 8 个问号
                }
                else
                {
                    switch (s.StdMode)
                    {
                        case 19:                             // @3783
                            if (s.AC > 0)
                                line2 = line2 + "魔法躲避+" + Hibyte(s.AC) + "0% ";
                            if (Lobyte(s.MAC) > 0)
                                line2 = line2 + "诅咒+" + Lobyte(s.MAC) + " ";
                            if (Hibyte(s.MAC) > 0)
                                line2 = line2 + "幸运+" + Hibyte(s.MAC) + " ";
                            break;
                        case 20:
                        case 24:                             // @3791
                            if (s.AC > 0)
                                line2 = line2 + "准确+" + Hibyte(s.AC) + " ";
                            if (s.MAC > 0)
                                line2 = line2 + "敏捷+" + Hibyte(s.MAC) + " ";
                            break;
                        case 21:                             // @3798
                            if (Hibyte(s.AC) > 0)
                                line2 = line2 + "体力恢复+" + Hibyte(s.AC) + "0% ";
                            if (Hibyte(s.MAC) > 0)
                                line2 = line2 + "魔法恢复+" + Hibyte(s.MAC) + "0% ";
                            if (Lobyte(s.AC) > 0)
                                line2 = line2 + "攻击速度+" + Lobyte(s.AC) + " ";
                            if (Lobyte(s.MAC) > 0)
                                line2 = line2 + "攻击速度-" + Lobyte(s.MAC) + " ";
                            break;
                        case 23:                             // @3809
                            if (Hibyte(s.AC) > 0)
                                line2 = line2 + "毒物躲避+" + Hibyte(s.AC) + "0% ";
                            if (Hibyte(s.MAC) > 0)
                                line2 = line2 + "中毒恢复+" + Hibyte(s.MAC) + "0% ";
                            if (Lobyte(s.AC) > 0)
                                line2 = line2 + "攻击速度+" + Lobyte(s.AC) + " ";
                            if (Lobyte(s.MAC) > 0)
                                line2 = line2 + "攻击速度-" + Lobyte(s.MAC) + " ";
                            break;
                        case 100:                            // @3820 血魔/虹魔
                            if (s.HpAdd > 0) line2 = line2 + "HP+" + s.HpAdd + " ";
                            if (s.MpAdd > 0) line2 = line2 + "MP+" + s.MpAdd + " ";
                            if (s.ExpAdd > 0) line2 = line2 + "经验值+" + s.ExpAdd + " ";
                            break;
                        default:                             // @3831
                            if (s.AC > 0)
                                line2 = line2 + "防御" + Lobyte(s.AC) + "-" + Hibyte(s.AC) + " ";
                            if (s.MAC > 0)
                                line2 = line2 + "魔防" + Lobyte(s.MAC) + "-" + Hibyte(s.MAC) + " ";
                            break;
                    }
                    if (s.DC > 0)
                        line2 = line2 + "攻击" + Lobyte(s.DC) + "-" + Hibyte(s.DC) + " ";
                    if (s.MC > 0)
                        line2 = line2 + "魔法" + Lobyte(s.MC) + "-" + Hibyte(s.MC) + " ";
                    if (s.SC > 0)
                        line2 = line2 + "道术" + Lobyte(s.SC) + "-" + Hibyte(s.SC);   // 末项无尾随空格
                    switch (s.EffType1)                      // @3845
                    {
                        case 1: line2 = line2 + "腕力+" + s.EffValue1 + " "; break;
                        case 2: line2 = line2 + "负重量+" + s.EffValue1 + " "; break;
                    }
                    switch (s.EffType2)                      // @3855
                    {
                        case 1: line2 = line2 + "腕力+" + s.EffValue2 + " "; break;
                        case 2: line2 = line2 + "负重量+" + s.EffValue2 + " "; break;
                    }
                    switch (s.Need)                          // @3866
                    {
                        case 0:
                            if (me.Level >= s.NeedLevel) useable = true;
                            line3 = line3 + "所需等级" + s.NeedLevel;
                            break;
                        case 1:
                            if (me.DcHigh >= s.NeedLevel) useable = true;
                            line3 = line3 + "所需攻击力" + s.NeedLevel;
                            break;
                        case 2:
                            if (me.McHigh >= s.NeedLevel) useable = true;
                            line3 = line3 + "所需魔法力" + s.NeedLevel;
                            break;
                        case 3:
                            if (me.ScHigh >= s.NeedLevel) useable = true;
                            line3 = line3 + "所需精神力" + s.NeedLevel;
                            break;
                    }
                }
                break;

            case 25:                                         // @3889 蜡烛
                line1 = line1 + "重量" + s.Weight;
                line2 = "使用" + GetDura100Str(item.Dura, item.DuraMax);
                break;

            case 30:                                         // @3894
                line1 = line1 + "重量" + s.Weight +
                        " 持久力" + GetDuraStr(item.Dura, item.DuraMax);
                break;

            case 40:                                         // @3898
                line1 = line1 + "重量" + s.Weight +
                        " 品质" + GetDuraStr(item.Dura, item.DuraMax);
                break;

            case 42:                                         // @3902
                line1 = line1 + "重量" + s.Weight + " 药品";
                break;

            case 43:                                         // @3906
                line1 = line1 + "重量" + s.Weight + " 纯度" + RoundDiv(item.Dura, 1000);
                break;

            default:                                         // @3910
                line1 = line1 + "重量" + s.Weight;
                break;
        }
    }
}
