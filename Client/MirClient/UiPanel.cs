using System;
using System.Collections.Generic;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace MirClient;

/// <summary>
/// 游戏内操作界面（1:1 台湾 FState.pas / DWinCtl.pas）。
///
/// 结构：完全按台湾的控件树装配
///   DBackground (TDWindow, Background=TRUE, 800×600)
///     ├ DStateWin (TDWindow, Floating=TRUE) ─ DPrevState / DCloseState / DNextState / DSW 13 槽
///     ├ DItemBag  (TDWindow, Floating=TRUE) ─ DGold / DRepairItem / DCloseBag / DItemGrid
///     └ DBottom   (TDWindow) ─ DMyState/MyBag/MyMagic/Option + DBelt1..6 + DBot 7 个
///
/// 坐标一律来自 FState.pas `TFrmDlg.Initialize` @689-1518 的运行时赋值，且**相对各自 DParent**
/// （DFM 里的 Left/Top 是旧设计稿，不可用；但 DFM 的 DParent 与事件绑定可用，
///   本文件各控件的父关系、绘制回调、点击回调均取自 FState.dfm）。
/// </summary>
public sealed partial class UiPanel
{
    private readonly GraphicsDevice _device;
    /// <summary>1×1 白纹理：消息框输入框的黑底/白框填充（台湾由 TEdit 自绘）</summary>
    private readonly Texture2D _px;
    private readonly WilLibrary _prog;   // Prguse.wil  = 台湾 WProgUse
    private readonly WilLibrary _prog2;  // Prguse2.wil = 台湾 WProgUse2
    private PlayerStats _me;    // 台湾 Myself.Abil（非 readonly：Game1 的 _me 会因 Myself := nil / SM_LOGON 重建而换对象，见 SetMe）

    // ---- 物品/装备/魔法图集（台湾 WBagItem / WStateItem / WMagIcon）----
    // 素材名按台湾变量名对应：WBagItem ← Items.wil、WStateItem ← stateitem.wil、WMagIcon ← MagIcon.wil
    // Items.wil（背包 / 快捷栏 / 格子里的物品图标）。实测 ImageCount@44 = 764、WIX IndexCount@44 = 764，
    // 764 帧**全部有图、0 空帧**（逐帧读 8 字节帧头验证）。此前这里写「291 帧」是错的：
    // 按 291 会误判 Looks ≥ 291 的合法物品为「越界 / 缺帧」，l155 已按实测数据更正。
    private WilLibrary _bagItem;
    private WilLibrary _stateItem;   // stateitem.wil（状态窗立绘上的装备图，286 帧）
    private WilLibrary _magIcon;     // MagIcon.wil（魔法图标，每魔法 2 帧：默认/按下）

    /// <summary>台湾 ItemArr / UseItems / MagicList / ItemMoving 的宿主，由 Game1 注入</summary>
    public Inventory Inv;

    // ---- 图帧号（台湾 SetImgIndex 常量）----
    private const int IMG_BOTTOM = 1;        // BOTTOMBOARD
    private const int IMG_STATEWIN = 370;
    private const int IMG_ITEMBAG = 3;
    private const int IMG_CLOSE = 371;       // DCloseState / DCloseBag 共用
    private const int IMG_PREVSTATE = 373;
    private const int IMG_NEXTSTATE = 372;
    private const int IMG_GOLD = 29;
    private const int IMG_MYSTATE = 8;
    private const int IMG_MYBAG = 9;
    private const int IMG_MYMAGIC = 10;
    private const int IMG_OPTION = 11;
    private const int IMG_PORTRAIT_M = 376;
    private const int IMG_PORTRAIT_F = 377;
    private const int IMG_ABILPAGE = 382;
    private const int IMG_MAGICPAGE = 383;
    private const int IMG_HAIR_BASE_M = 440;
    private const int IMG_HAIR_BASE_F = 480;
    private const int IMG_REPAIR = 26;

    // ---- 消息框（台湾 FState.pas @1984-2022 DialogSize 分支 + @712-715 按钮帧号）----
    // 帧尺寸实测（Prguse.wil 510 帧）：
    //   360 = 452×179（DialogSize=1 默认）381 = 188×105（小）380 = 256×359（大）
    //   361/363/365/367 = 80×34，按下态取 +1（362/364/366/368）
    private const int IMG_MSGDLG_SMALL = 381;    // DialogSize = 0
    private const int IMG_MSGDLG_MID = 360;      // DialogSize = 1
    private const int IMG_MSGDLG_BIG = 380;      // DialogSize = 2
    private const int IMG_MSGDLG_OK = 361;       // 361/362
    private const int IMG_MSGDLG_YES = 363;      // 363/364
    private const int IMG_MSGDLG_CANCEL = 365;   // 365/366
    private const int IMG_MSGDLG_NO = 367;       // 367/368
    // 数字位图（台湾 ClMain.pas @651-670 PomiTextOut：帧 30..39 = '0'..'9'，帧 40 = '-'）
    private const int IMG_DIGIT_0 = 30;
    private const int IMG_MINUS = 40;

    // ---- 设置魔法快捷键对话框（台湾 FState.pas @1577-1615 SetImgIndex / @4746-4851 逻辑）----
    private const int IMG_KEYDLG = 229;    // DKeySelDlg 对话框底图
    private const int IMG_KEYNONE = 230;   // DKsNone（无键），+1 高亮
    private const int IMG_KEYF1 = 232;     // DKsF1 普通，F1..F8 = 232..246 步 2，+1 高亮
    private const int IMG_KEYOK = 62;      // DKsOk（DccCloseDirectPaint 关闭按钮样式）

    // ---- 组队窗口（帧号全部来自 FState.pas @1623-1637；尺寸见 Prguse.wil）----
    private const int IMG_GROUPDLG = 120;      // 背板 276×242，居中 @1621-1622
    private const int IMG_GRP_ALLOW = 122;     // 允许组队 20×19，Downed 画 121 @4956
    private const int IMG_GRP_CREATE = 123;    // 创建组 72×19 @1631
    private const int IMG_GRP_ADDMEM = 124;    // 添加成员 72×19 @1634
    private const int IMG_GRP_DELMEM = 125;    // 删除成员 72×19 @1637
    private const int IMG_GRP_CLOSE = 64;      // 关闭 16×23 @1625（注意不是 371）

    // ---- 行会窗口 DGuildDlg（台湾 FState.pas @1681-1727 布局，帧号均来自 FrmMain.WProgUse）----
    private const int IMG_GUILDDLG = 180;      // 背板 628×453 @1683
    private const int IMG_GD_CLOSE = 64;       // 关闭 16×23 @1687
    private const int IMG_GD_HOME = 198;       // 行会主页 64×16 @1690
    private const int IMG_GD_LIST = 200;       // 成员名单 @1693
    private const int IMG_GD_CHAT = 190;       // 行会聊天 @1696
    private const int IMG_GD_ADDMEM = 182;     // @1699
    private const int IMG_GD_DELMEM = 192;     // @1702
    private const int IMG_GD_EDITNOTICE = 196;// @1705
    private const int IMG_GD_EDITGRADE = 194;  // @1708
    private const int IMG_GD_ALLY = 184;       // @1711
    private const int IMG_GD_BREAKALLY = 186;  // @1714
    private const int IMG_GD_WAR = 202;        // @1717
    private const int IMG_GD_CANCELWAR = 188;  // @1720
    private const int IMG_GD_UP = 373;         // 24×23 @1724
    private const int IMG_GD_DOWN = 372;       // 24×23 @1727
    private const int IMG_GEDIT_NOTICE = 204;  // 608×327 @1730（DGuildEditNotice 背板）

    // ---- 交易窗（台湾 FState.pas @1643-1675 布局；帧号全部来自 FrmMain.WProgUse）----
    private const int IMG_DEAL_SELF = 389;     // 236×175 @1643 「郴 背券芒」（自己侧）
    private const int IMG_DEAL_REMOTE = 390;   // 220×175 @1663 「惑措规 背券芒」（对方侧）
    private const int IMG_DEAL_OK = 391;       // @1653  确定
    private const int IMG_DEAL_GOLDICON = 28;  // @1659/@1673 金币图标（与背包 DGold 的帧 29 不同）
    private const int IMG_SELL = 392;          // @1558/@1562 DSellDlg 背板（实测 140×181）
    private const int IMG_SELL_OK = 393;       // @1566 DSellDlgOk「确定」钮（24×13）

    // ---- 四十：商人对话窗 + 商品菜单窗（FState.pas @1522-1551 / @4166-4640）----
    private const int IMG_MERCHANT = 384;      // @1527 DMerchantDlg 背板
    private const int IMG_MENU = 385;          // @1540 DMenuDlg 商品列表底板
    private const int IMG_MENU_BUY = 386;      // @1550 DMenuBuy
    private const int IMG_MENU_NEXT = 387;     // @1547 DMenuNext
    private const int IMG_MENU_PREV = 388;     // @1544 DMenuPrev
    private const int LISTLINEHEIGHT = 13;     // FState.pas @14
    private const int MAXMENU = 10;            // FState.pas @15

    // 画布尺寸：台湾固定 800x600（PlayScn.pas 的 SCREENWIDTH / MAPSURFACEHEIGHT 都是常量），
    // 多分辨率是本地新增功能。改成静态可变后，所有以 SCREEN_W/SCREEN_H 推导的定位——
    // DBackground 铺满、DBottom 贴底、DStateWin 贴右、各居中对话框——会跟着画布重排。
    private static int SCREEN_W = 800;
    private static int SCREEN_H = 600;

    /// <summary>
    /// 画布尺寸变化时由 Game1 调用。改完立即重跑一遍「贴边 / 居中」的面板定位，
    /// 覆盖构造期用 800x600 算出来的旧值。
    /// </summary>
    public void SetScreen(int w, int h)
    {
        SCREEN_W = Math.Max(800, w);
        SCREEN_H = Math.Max(600, h);
        RelayoutScreenAnchored();
        Dbg($"[UI] SetScreen {SCREEN_W}x{SCREEN_H} " +
            $"DBottom=({DBottom.Left},{DBottom.Top},{DBottom.Width}) " +
            $"DStateWin=({DStateWin.Left},{DStateWin.Top},{DStateWin.Width})");
    }

    /// <summary>
    /// 只重排「相对整块画布」的面板；面板内部控件的坐标是相对父窗口的，不在此列。
    /// 底部控制条 DPnel/DBottom 是固定尺寸贴图组合（球 + 聊天板 + 功能钮），
    /// 拉伸会让 Prguse.wil 的帧糊掉，所以只做水平居中，不做缩放。
    /// </summary>
    private void RelayoutScreenAnchored()
    {
        DBackground.Left = 0; DBackground.Top = 0;                    // @1350
        DBackground.Width = SCREEN_W; DBackground.Height = SCREEN_H;   // @1351-1352
        // 台湾 FState.pas@1437-1440：`DBottom.Left := 0; Top := SCREENHEIGHT - d.Height;
        // Width/Height := d.Width/d.Height` —— Left 恒为 0，宽度就是图原宽（800），
        // 不随分辨率居中也不拉伸。之前本地按 (SCREEN_W-800)/2 水平居中，是自己的发明，
        // 按原文改回左对齐；高分辨率下右边留白是原版本来就有的，不是缺陷。
        DBottom.Left = 0;
        DBottom.Top = SCREEN_H - DBottom.Height;                      // @1344 SCREENHEIGHT - Height
        DStateWin.Left = SCREEN_W - DStateWin.Width;                  // @1362 贴右

        DGroupDlg.Left = (SCREEN_W - DGroupDlg.Width) / 2;            // @1621
        DGroupDlg.Top = (SCREEN_H - DGroupDlg.Height) / 2;            // @1622
        DKeySelDlg.Left = (SCREEN_W - DKeySelDlg.Width) / 2;          // @1580
        DKeySelDlg.Top = (SCREEN_H - DKeySelDlg.Height) / 2;          // @1581
        DMsgDlg.Left = (SCREEN_W - DMsgDlg.Width) / 2;                // @2032-2034
        DMsgDlg.Top = (SCREEN_H - DMsgDlg.Height) / 2;
        DDealDlg.Left = SCREEN_W - DDealDlg.Width;                    // @1645
        DDealRemoteDlg.Left = DDealDlg.Left - DDealRemoteDlg.Width;   // @1665
        DGuildEditNotice.Left = (SCREEN_W - DGuildEditNotice.Width) / 2;   // @5647
        DGuildEditNotice.Top = (SCREEN_H - DGuildEditNotice.Height) / 2;   // @5648
    }


    // ---- 控件（对应台湾同名控件）----
    public readonly UiWindow DBackground = new UiWindow();
    public readonly UiWindow DStateWin = new UiWindow();
    public readonly UiWindow DItemBag = new UiWindow();
    public readonly UiWindow DBottom = new UiWindow();

    public readonly UiButton DPrevState = new UiButton();
    public readonly UiButton DCloseState = new UiButton();
    public readonly UiButton DNextState = new UiButton();

    public readonly UiButton DGold = new UiButton();
    public readonly UiButton DRepairItem = new UiButton();
    public readonly UiButton DCloseBag = new UiButton();
    public readonly UiGrid DItemGrid = new UiGrid();

    // ---- 消息框（台湾 FState.pas @483-486 声明；DParent 全部为 DMsgDlg，DMsgDlg 的父是 DBackground）----
    public readonly UiWindow DMsgDlg = new UiWindow();
    public readonly UiButton DMsgDlgOk = new UiButton();
    public readonly UiButton DMsgDlgYes = new UiButton();
    public readonly UiButton DMsgDlgCancel = new UiButton();
    public readonly UiButton DMsgDlgNo = new UiButton();

    // ---- 设置魔法快捷键对话框（台湾 FState.pas @133 声明；DParent 链 DBackground→DKeySelDlg→各钮）----
    public readonly UiWindow DKeySelDlg = new UiWindow();
    public readonly UiButton DKsIcon = new UiButton();
    public readonly UiButton DKsF1 = new UiButton();
    public readonly UiButton DKsF2 = new UiButton();
    public readonly UiButton DKsF3 = new UiButton();
    public readonly UiButton DKsF4 = new UiButton();
    public readonly UiButton DKsF5 = new UiButton();
    public readonly UiButton DKsF6 = new UiButton();
    public readonly UiButton DKsF7 = new UiButton();
    public readonly UiButton DKsF8 = new UiButton();
    public readonly UiButton DKsNone = new UiButton();
    public readonly UiButton DKsOk = new UiButton();

    // ---- 组队窗口（台湾 FState.pas @1619-1639 布局；@4911-5021 全部逻辑）----
    public readonly UiWindow DGroupDlg = new UiWindow();
    public readonly UiButton DGrpDlgClose = new UiButton();
    public readonly UiButton DGrpAllowGroup = new UiButton();
    public readonly UiButton DGrpCreate = new UiButton();
    public readonly UiButton DGrpAddMem = new UiButton();
    public readonly UiButton DGrpDelMem = new UiButton();
    /// <summary>台湾 GroupMembers: TStringList（FState.pas 声明；@4926 判 Count、@4932 取 [0]）</summary>
    public readonly List<string> GroupMembers = new();
    /// <summary>台湾 AllowGroup（@4960 决定复选框是否画出、@4972 取反）</summary>
    public bool AllowGroup;
    /// <summary>台湾 changegroupmodetime（@4971 起 5 秒节流）</summary>
    private int _changeGroupModeTime;

    // ---- 行会窗口（台湾 FState.pas @180-194 声明；@1681-1727 布局；@5608-5907 全部逻辑）----
    public readonly UiWindow DGuildDlg = new UiWindow();
    public readonly UiButton DGDClose = new UiButton();
    public readonly UiButton DGDHome = new UiButton();
    public readonly UiButton DGDList = new UiButton();
    public readonly UiButton DGDChat = new UiButton();
    public readonly UiButton DGDAddMem = new UiButton();
    public readonly UiButton DGDDelMem = new UiButton();
    public readonly UiButton DGDEditNotice = new UiButton();
    public readonly UiButton DGDEditGrade = new UiButton();
    public readonly UiButton DGDAlly = new UiButton();
    public readonly UiButton DGDBreakAlly = new UiButton();
    public readonly UiButton DGDWar = new UiButton();
    public readonly UiButton DGDCancelWar = new UiButton();
    public readonly UiButton DGDUp = new UiButton();
    public readonly UiButton DGDDown = new UiButton();

    /// <summary>台湾 Guild（@5754 画在 Left+320,Top+13；@5812 拼进提示语）</summary>
    public string Guild = "";
    /// <summary>台湾 GuildStrs: TStringList（@5758 遍历；元素 Objects[] 存颜色，本地用 tuple）</summary>
    public readonly List<(string Text, int Color)> GuildStrs = new();
    /// <summary>台湾 GuildStrs2（@5903 切到聊天时暂存主页内容）</summary>
    private readonly List<(string Text, int Color)> _guildStrs2 = new();
    /// <summary>台湾 GuildChats: TStringList（@5891 累积，上限 500 后删前 101 行）</summary>
    private readonly List<string> _guildChats = new();
    /// <summary>台湾 GuildMembers: TStringList（@5711 Memo.Lines.Assign(GuildMembers)、@5693 判 Count）。
    /// 由 SendGuildMemberList 的服务器回包填充，本地注入演示成员。</summary>
    public readonly List<string> GuildMembers = new();
    /// <summary>台湾 GuildTopLine（@5777/@5783 每次 ±3）</summary>
    private int _guildTopLine;
    /// <summary>台湾 BoGuildChat（@5901 取反；@5763 决定聊天色）</summary>
    private bool _boGuildChat;
    /// <summary>台湾 BoGuildChat 只读镜像：ClMain.pas@2004 用它决定回车打开的输入框预填 "!~"</summary>
    public bool GuildChatMode => _boGuildChat;
    /// <summary>台湾 GuildCommanderMode（@5614 决定 8 个管理按钮是否显示）</summary>
    public bool GuildCommanderMode;
    /// <summary>台湾 GuildEditHint（@5826/@5832）</summary>
    private string _guildEditHint = "";
    /// <summary>台湾全局 querymsgtime（FState.pas @4866/@4883/@4894/@5795/@5804 共用一个）。
    /// 语义是「下次允许请求的时间点」= GetTickCount + 3000，判定 `GetTickCount > querymsgtime`；
    /// 收到 SM_READMINIMAP_OK/FAIL 时 ClMain.pas @5157/@5163 把它改回 GetTickCount 立即解锁。</summary>
    private int _queryMsgTime;

    // ---- DGuildEditNotice（台湾 FState.pas @1730-1736 布局 + @5854-5885 绘制与两回调）----
    /// <summary>台湾 DGuildEditNotice: TDWindow（帧 204，608×327；@5647-5648 按 d.Width/Height 居中）</summary>
    private readonly UiWindow DGuildEditNotice = new UiWindow();
    /// <summary>台湾 DGEClose: TDButton（帧 64 @584,6，@1734-1736）</summary>
    private readonly UiButton DGEClose = new UiButton();
    /// <summary>台湾 DGEOk: TDButton（帧 361 = Prguse 的「确定」@514,287，@1731-1733）</summary>
    private readonly UiButton DGEOk = new UiButton();
    /// <summary>台湾 Memo: TMemo（@641-646 创建：clBlack 底、clWhite 字、10pt、bsSingle；
    /// @5707-5710 运行时摆到 SurfaceX(Left+16)/SurfaceY(Top+36)、571×246）</summary>
    private bool _memoVisible;
    private string _memoText = "";               // 内含 '\r' 换行，等价 Memo.Lines
    private int _memoCaret;                      // 光标字符索引
    private int _memoScroll;                     // 首行序号（超过 17 行时滚动）
    private int _guildEditLimit = 4000;          // @5678 notice=4000 / @5731 grade=5000
    private Action<string> _guildEditDone;       // 本地替代台湾 @5660-5665 阻塞式 while 的完成回调
    /// <summary>台湾 @5675 空行补一个空格（notice 版）、@5729 不补（grade 版）—— 两版差异</summary>
    private bool _guildEditBlankPad;
    /// <summary>
    /// 台湾 GuildNotice: TStringList（@5657 Memo.Lines.Assign(GuildNotice)，@657 释放）
    /// </summary>
    public readonly List<string> GuildNotice = new();
    /// <summary>
    /// 行会「主页/成员列表」按钮的独立节流时间戳。
    /// 台湾 querymsgtime 是全局一个变量（@4894 开窗 / @5794 主页 / @5803 名单 / @5039 回包都在动它），
    /// 于是开窗后 3 秒内点这两个按钮会被直接吞掉——表现为「有时候点了不变化」。
    /// 这里给它单独计时，只做 300ms 防连点，不再和开窗共用一个 3 秒窗口。
    /// </summary>
    private int _guildQueryTime;
    /// <summary>台湾 Memo（VCL TMemo）的真 Windows 控件版；不可用时回退自绘</summary>
    private readonly MemoOverlay _memo = new MemoOverlay();
    /// <summary>本次编辑是否用上了真控件（决定 _memoVisible 的取值与提交时取文本的位置）</summary>
    private bool _memoOverlayOn;

    // ---- 交易窗（台湾 FState.pas @155-162 声明；@1643-1675 布局；@5058-5310 全部逻辑）----
    /// <summary>台湾 DDealDlg: TDWindow（帧 389，236×175；@1645-1646 Left:=SCREENWIDTH-Width/Top:=0）</summary>
    public readonly UiWindow DDealDlg = new UiWindow();
    /// <summary>台湾 DDealRemoteDlg: TDWindow（帧 390，220×175；@1665 Left:=DDealDlg.Left-Width）</summary>
    public readonly UiWindow DDealRemoteDlg = new UiWindow();
    /// <summary>台湾 DDGrid: TDGrid（@1649-1652：21,56，36*5 × 33*2 = 5 列 2 行 10 格）</summary>
    public readonly UiGrid DDGrid = new UiGrid();
    /// <summary>台湾 DDRGrid: TDGrid（@1669-1672：同为 21,56 / 36*5 × 33*2；容量按 @5241 的 [0..19] = 20）</summary>
    public readonly UiGrid DDRGrid = new UiGrid();
    public readonly UiButton DDealOk = new UiButton();
    public readonly UiButton DDealClose = new UiButton();
    public readonly UiButton DDGold = new UiButton();
    /// <summary>台湾 DDRGold（@1673-1675 同帧 28 同坐标；dfm 未绑 OnClick → 只画不点）</summary>
    public readonly UiButton DDRGold = new UiButton();
    /// <summary>台湾 DealItems: array[0..9]（ClFunc.pas @291 `for i:=0 to 10-1`；@5211 判 S.Name）</summary>
    public readonly ClientItem[] DealItems = new ClientItem[10];
    /// <summary>台湾 DealRemoteItems: array[0..19]（@5073 FillChar *20；@5241 `idx in [0..19]`）</summary>
    public readonly ClientItem[] DealRemoteItems = new ClientItem[20];
    /// <summary>台湾 DealGold（@5074 归零；@5151 画在自己侧左下）</summary>
    public int DealGold;
    /// <summary>台湾 DealRemoteGold（@5075 归零；@5132 画在对方侧左下）</summary>
    public int DealRemoteGold;
    /// <summary>台湾 DealWho（@5133 对方名字居中；(106-TextWidth) div 2）</summary>
    public string DealWho = "";
    /// <summary>台湾 BoDealEnd（@5076 开窗清零；@5060/@5160/@5173/@5267 各分支的锁）</summary>
    private bool _boDealEnd;
    /// <summary>台湾 dealactiontime（@5095/@5098/@5114/@5163/@5192/@5268 4 秒节流）</summary>
    private int _dealActionTime;
    /// <summary>台湾 DDealDlg.Visible（= 交易进行中；本地据此判 DrawMovingItem 与 bot1 开关）</summary>
    public bool DealActive => DDealDlg.Visible;

    // ---- DSellDlg 三模式卖出窗（台湾 FState.pas @124-127 声明；@1558-1573 布局；
    //      @4232-4733 全部逻辑；模式枚举见 @34 TSpotDlgMode = (dmSell, dmRepair, dmStorage)）----
    /// <summary>台湾 <c>TSpotDlgMode = (dmSell, dmRepair, dmStorage)</c>（FState.pas @34）</summary>
    public enum SpotDlgMode { dmSell, dmRepair, dmStorage }

    /// <summary>台湾 DSellDlg: TDWindow（帧 392；@1560-1561 初值 328,163，@4234-4235 打开时覆盖成 260,176）</summary>
    public readonly UiWindow DSellDlg = new UiWindow();
    /// <summary>台湾 DSellDlgOk: TDButton（帧 393 @1564-1566，85,150）</summary>
    public readonly UiButton DSellDlgOk = new UiButton();
    /// <summary>台湾 DSellDlgClose: TDButton（帧 64 @1567-1569，115,0）</summary>
    public readonly UiButton DSellDlgClose = new UiButton();
    /// <summary>台湾 DSellDlgSpot: TDButton（无图，@1570-1573 27,67 61×52；@4698-4712 自绘物品居中）</summary>
    public readonly UiButton DSellDlgSpot = new UiButton();
    /// <summary>台湾 SpotDlgMode（@516；@4648 决定 actionname、@4724 决定发包、@3651 决定询价命令）。
    /// 台湾由服务器回包先设模式再开窗；本地演示键取「先 +1 再开窗」，故初值取枚举末位，
    /// 让第一次按键正好落在 dmSell。</summary>
    public SpotDlgMode SellMode = SpotDlgMode.dmStorage;
    /// <summary>台湾 SellDlgItem（ClMain.pas @441；@4267 关窗回背包、@4729 转交 SellWait）</summary>
    public readonly ClientItem SellDlgItem = new ClientItem();
    /// <summary>台湾 SellDlgItemSellWait（ClMain.pas @442；@4722 判空、@4847-4896 服务器回包后清）</summary>
    private readonly ClientItem _sellDlgWait = new ClientItem();
    /// <summary>台湾 SellPriceStr（@4645 画在标题后；@4839/@4862 服务器给价）</summary>
    public string SellPriceStr = "";
    /// <summary>台湾 LastestClickTime（@4244/@4723<now 就 exit/@4731 now+5000）</summary>
    private int _lastestClickTime;
    /// <summary>台湾 CurMerchant（@5877/@5885/@5893 记录发起交易的商人 ID；本地无网络层，仅存值）</summary>
    public int CurMerchant = -1;
    /// <summary>台湾 BoQueryPrice / QueryPriceTime（@4691-4692 置位、@3648-3656 满 500ms 才发一次询价）</summary>
    private bool _boQueryPrice;
    private int _queryPriceTime;

    // ================= 四十：商人对话窗 DMerchantDlg + 商品菜单窗 DMenuDlg =================
    // 台湾 FState.pas @117-123 声明、@1522-1551 布局、@4166-4640 八个回调；
    // 数据入口在 ClMain.pas @5789-5803（说话）/ @5805-5836（货单）/ @5838-5871（炼药）/
    // @5898-5937（托管）/ @5939-5977（详情）。

    /// <summary>台湾 <c>PTClientGoods</c>（TList 里逐条 new 出来的商品行）。
    /// 字段完全来自用法：<c>Name</c>（@4397）、<c>SubMenu</c>（@4398 有子菜单画 #31）、
    /// <c>Price</c>（@4400 售价 / 托管时存 MakeIndex）、<c>Stock</c>（@4429 托管显示持久 /
    /// 买入时当 server index）、<c>Grade</c>（@4402 持久，-1 显示 '-'）。</summary>
    public sealed class ClientGoods
    {
        public string Name = "";
        public int SubMenu;
        public int Price;
        public int Stock;
        public int Grade = -1;

        public ClientGoods Clone() => new ClientGoods
        {
            Name = Name, SubMenu = SubMenu, Price = Price, Stock = Stock, Grade = Grade,
        };
    }

    /// <summary>台湾 <c>PTClickPoint</c>（@4327-4330 new 出来）：命中矩形 + 该链接要回传的参数字符串。</summary>
    public sealed class MenuPoint
    {
        public Rectangle Rc;
        public string RStr = "";
    }

    public readonly UiWindow DMerchantDlg = new UiWindow();
    public readonly UiButton DMerchantDlgClose = new UiButton();
    public readonly UiWindow DMenuDlg = new UiWindow();
    public readonly UiButton DMenuPrev = new UiButton();
    public readonly UiButton DMenuNext = new UiButton();
    public readonly UiButton DMenuBuy = new UiButton();
    public readonly UiButton DMenuClose = new UiButton();

    /// <summary>@511 MDlgStr：商人说的话，`\` 分行、`&lt;命令/参数&gt;` 是可点链接</summary>
    public string MDlgStr = "";
    public int MerchantFace;                                    // @510
    public string MerchantName = "";                            // @511
    public bool RequireAddPoints;                               // @513 本次绘制要不要重记点击区
    public string SelectMenuStr = "";                            // @514 按住时高亮成红字的那条
    private readonly List<MenuPoint> _mdlgPoints = new();        // @512 MDlgPoints

    public readonly List<ClientGoods> MenuList = new();          // @518 商品行
    public readonly List<ClientItem> MenuItemList = new();       // ClMain @399 详情模式的物品本体
    public readonly List<ClientItem> SaveItemList = new();       // ClMain @398 托管模式的物品本体
    public int MenuTop;                                         // @488 列表首行
    public int MenuIndex = -1;                                  // @519 选中行
    public int MenuTopLine;                                     // @521 详情模式的行偏移
    public string CurDetailItem = "";                            // @520 详情模式当前商品名
    public bool BoDetailMenu;                                    // @523
    public bool BoStorageMenu;                                   // @524
    public bool BoMakeDrugMenu;                                  // @526

    // ================= 四十一、他人状态窗 DUserState1（看别人的装备与立绘） =================
    // 台湾 FState.pas @167-180 TDWindow + 13 个 TDButton，帧 370（与本人状态窗同一张 232×325 底板）
    public readonly UiWindow DUserState1 = new UiWindow();
    public readonly UiButton DCloseUS1 = new UiButton();
    private readonly UiButton[] _us1Spots = new UiButton[13];
    /// <summary>@533 UserState1: TUserStateInfo —— 服务器 SM_SENDUSERSTATE 解出来的他人状态</summary>
    public UserStateInfo UserState1;
    /// <summary>ClMain @404 MouseUserStateItem：悬停在哪一格就记录哪一格的装备（供提示三行）</summary>
    public readonly ClientItem MouseUserStateItem = new ClientItem();

    // 台湾 @490-491 MagKeyIcon / MagKeyMagName / MagKeyCurKey（SetMagicKeyDlg 暂存）
    private int MagKeyIcon;
    private string MagKeyMagName = "";
    private int MagKeyCurKey;
    private Action<int> _magKeyDone;      // 本地替代台湾 @4758-4764 阻塞式 while 循环的完成回调
    private int magcur, magtop;           // @482（magtop = MagicPage*5，@2679 绘制时同步）

    /// <summary>
    /// 台湾 <c>TMsgDlgButtons</c>（Dialogs.pas）：mbOk / mbYes / mbNo / mbCancel / mbAbort 的位掩码。
    /// 本地无 Delphi 集合类型，用 int 位标志代替。
    /// </summary>
    public static class MB
    {
        public const int Ok = 1 << 0;
        public const int Yes = 1 << 1;
        public const int No = 1 << 2;
        public const int Cancel = 1 << 3;
        public const int Abort = 1 << 4;
    }

    /// <summary>台湾 <c>TModalResult</c> 取值（mrNone=0 / mrOk=1 / mrCancel=2 / mrAbort=3 / mrRetry=4 / mrIgnore=5 / mrYes=6 / mrNo=7）</summary>
    public static class MR
    {
        public const int None = 0;
        public const int Ok = 1;
        public const int Cancel = 2;
        public const int Abort = 3;
        public const int Retry = 4;
        public const int Ignore = 5;
        public const int Yes = 6;
        public const int No = 7;
    }

    /// <summary>台湾 DialogSize（@1984 `case DialogSize of`）：0 小 / 1 中（默认）/ 2 大</summary>
    public int DialogSize = 1;
    /// <summary>台湾 MsgText（@2025）——按 '\' 分行的待显示文本</summary>
    private string MsgText = "";
    /// <summary>台湾 msglx / msgly（@1992-2020 按 DialogSize 取）</summary>
    private int msglx, msgly;
    /// <summary>台湾 ViewDlgEdit（@2026）：mbAbort 存在时弹输入框</summary>
    private bool ViewDlgEdit;
    /// <summary>台湾 DlgEditText（@2097 <c>DlgEditText := EdDlgEdit.Text</c>）：模态结束后可读</summary>
    public string DlgEditText = "";
    /// <summary>台湾 EdDlgEdit.Visible（@2186 首次绘制时置 TRUE）</summary>
    public bool DlgEditVisible;
    /// <summary>模态结果回调（本地替代台湾的阻塞式 while 循环，见 MessageDlg 注释）</summary>
    private Action<int> _msgDlgDone;

    /// <summary>消息框是否正在显示（模态期）</summary>
    public bool DlgActive => DMsgDlg != null && DMsgDlg.Visible;

    /// <summary>聊天行绘制回调（台湾 DBottomDirectPaint @3374-3384 在底面板回调里画 ChatStrs）</summary>
    public Action<SpriteBatch> OnPaintChat;

    /// <summary>悬停提示出口（台湾 DScreen.ShowHint）。参数：屏幕 x、屏幕 y、文本（'\' = 换行分隔符）</summary>
    public Action<int, int, string> OnShowHint;

    /// <summary>系统消息（聊天板）：台湾 AddChatBoardString，本地由 Game1 接到聊天板</summary>
    public Action<string> OnSysMsg;
    /// <summary>聊天板带色出口（台湾 AddChatBoardString(str, fcolor, bcolor)）。
    /// UiPanel 内部要按台湾语义写聊天板时用它；<see cref="OnSysMsg"/> 不带色。</summary>
    public Action<string, int, int> OnChatBoard;
    /// <summary>左上角系统消息出口（台湾 DScreen.AddSysMsg：绿字黑描边、3 秒过期）。
    /// 与 <see cref="OnSysMsg"/> 区分：后者是聊天板（台湾 AddChatBoardString）。</summary>
    public Action<string> OnAddSysMsg;
    /// <summary>请求退出游戏（true=退出程序，false=返回选人/登录）。台湾 AppLogOut / AppExit</summary>
    public Action<bool> OnExitGame;
    /// <summary>DScreen.ClearHint（PageChanged 末尾恒定调用）</summary>
    public Action OnClearHint;
    /// <summary>本地对应台湾 <c>PlayScene.EdChat.Text := xxx</c>（把预填串塞进聊天输入框并聚焦）</summary>
    public Action<string> OnOpenChatWithText;

    /// <summary>调试日志出口（接到 Game1.Log 写 mirclient.log）。不写聊天板、不写左上角绿字，
    /// 专供小地图这类「点一次才走一次」的链路取证。</summary>
    public Action<string> OnLog;
    private void LogLine(string s) => OnLog?.Invoke(s);

    /// <summary>音效出口（接到 Game1 的 SoundSystem.Play）。台湾 FState.pas 的
    /// <c>ItemClickSound</c> / <c>s_norm_button_click</c> / <c>s_money</c> 等都在 UI 层发起。</summary>
    public Action<int> OnPlaySound;
    private void PlaySnd(int idx) => OnPlaySound?.Invoke(idx);

    /// <summary>台湾 SoundUtil.pas@216-233 <c>ItemClickSound</c>（点一格物品）。</summary>
    private void ItemClickSound(int stdMode, string name)
    {
        switch (stdMode)
        {
            case 0: PlaySnd(SoundSystem.s_click_drug); break;
            case 5: case 6: PlaySnd(SoundSystem.s_click_weapon); break;
            case 10: case 11: PlaySnd(SoundSystem.s_click_armor); break;
            case 22: case 23: PlaySnd(SoundSystem.s_click_ring); break;
            case 24: case 26:
                // 原文 @224-225 两个 pos 里是**空串**（raw bytes 实证），该分支恒假 →
                // 24/26（臂环/衣服）永远落到 s_click_armring，s_click_grobes 在函数内是死分支。照抄。
                PlaySnd(SoundSystem.s_click_armring);
                break;
            case 19: case 20: case 21: PlaySnd(SoundSystem.s_click_necklace); break;
            case 15: PlaySnd(SoundSystem.s_click_helmet); break;
            default: PlaySnd(SoundSystem.s_itmclick); break;
        }
    }

    /// <summary>台湾 SoundUtil.pas@235-242 <c>ItemUseSound</c>（吃/用）。else 分支空。</summary>
    private void ItemUseSound(int stdMode)
    {
        if (stdMode == 0) PlaySnd(SoundSystem.s_click_drug);
        else if (stdMode == 1 || stdMode == 2) PlaySnd(SoundSystem.s_eat_drug);
    }

    /// <summary>
    /// 发包口（对应台湾 <c>ClMain.pas</c> 里直接调 <c>SendXXX</c> / <c>g_Connection.SendSocket</c>）。
    /// 形态 = SendClientMessage(Ident, Recog, Param, Tag, Series)。
    /// UiPanel 不再本地模拟任何「服务器才会给的」结果，一律发出去等回包。
    /// </summary>
    public Action<ushort, int, int, int, int> OnSendClientMessage;
    /// <summary>带 body 的发包（SendClientMessageEx：头 + EncodeString(body)）。</summary>
    public Action<ushort, string> OnSendClientMessageEx;
    /// <summary>头(带 Recog/Param/Tag/Series) + EncodeString(body)：台湾那一批 SendXXX 的通用形状。</summary>
    public Action<ushort, int, int, int, int, string> OnSendClientMessageBody;
    /// <summary>头 + EncodeBuffer(raw)：台湾 MakeDefaultMsg + EncodeBuffer 的形状（SendAdjustBonus 等）。</summary>
    public Action<ushort, int, int, int, int, byte[]> OnSendClientMessageBuf;
    /// <summary>台湾 FState.pas@1847 <c>AddDropItem(MovingItem.Item)</c>：丢出时把物品放进「拖出暂存表」DropItems，
    /// 供 <c>SM_DROPITEM_SUCCESS</c>（DelDropItem）与 <c>SM_DROPITEM_FAIL</c>（GetDropItem→退回背包）按 Name+MakeIndex 配对。</summary>
    public Action<ClientItem> OnAddDropItem;

    private static readonly Color Silver = new Color(192, 192, 192);
    private static readonly Color Yellow = new Color(255, 255, 0);
    private static readonly Color Red = new Color(255, 0, 0);

    private int _statePage;
    /// <summary>台湾 StatePage 0..3。每次赋值都走 PageChanged @2940（含显隐与 ClearHint）</summary>
    public int StatePage
    {
        get => _statePage;
        set
        {
            _statePage = value;
            if (Ready) PageChanged();
        }
    }

    /// <summary>台湾 g_Config 声音开关（DOptionClick → TogglePlaySoundEffect @3488）</summary>
    public bool SoundOn = true;
    /// <summary>声音开关出口（接到 SoundSystem.Enabled，即台湾全局 BoPlaySoundEffect）</summary>
    public Action<bool> OnSoundSwitch;
    /// <summary>台湾 ViewMiniMapStyle（0 关闭 / 1 半透明 / 2 不透明），DBotMiniMapClick @4862</summary>
    private int _viewMiniMapStyle;
    /// <summary>台湾 ClMain.pas @491-494/516 + @939：BoWantMiniMap / PrevVMMStyle / MiniMapIndex / MiniMapSurface 的本地对应
    /// （MiniMapSurface 540×360 是 MapUnit.pas DrawMiniMap 的离屏缓冲，该函数无调用方、属死代码，未引入）</summary>
    private bool _boWantMiniMap;          // 台湾 @491 BoWantMiniMap：曾请求过小地图数据
    private int _prevVmmStyle = 1;        // 台湾 @939 PrevVMMStyle := 1
    public int MiniMapIndex;              // 台湾 @494 MiniMapIndex（帧号 = 服务端 mapindex - 1）
    public int MapIdx;                    // 本地地图序号（0.map→0），替代台湾 PEnvir.MiniMap 的服务端下发
    private WilLibrary _mmap;             // 台湾 ClMain.pas WMMap（DFM FileName=Data\mmap.wil，190 帧，ltUseCache）
    private string _miniMapDiag = "";     // DrawMiniMap 不画时的最后一次原因（只在变化时记一次日志，防每帧刷屏）
    // 台湾 ClMain.pas@470 LatestStruckTime / @474 LatestHitTime / @475 LatestMagicTime：
    // 退出前的战斗门控（FState.pas@5025-5028、ClMain.pas@1872-1875 与 @1886-1889）读这三个。
    // 本地时基分散（受击走 TickCount，施法/攻击走 _totalMs），统一由 Game1 每帧换算成
    // 「距最后一次的毫秒」推过来，CanQuit 只做纯比较。
    /// <summary>距最后一次受击的毫秒（台湾 LatestStruckTime）</summary>
    public long StruckAgoMs = int.MaxValue;
    /// <summary>距最后一次施法的毫秒（台湾 LatestMagicTime）</summary>
    public long MagicAgoMs = int.MaxValue;
    /// <summary>距最后一次攻击的毫秒（台湾 LatestHitTime）</summary>
    public long HitAgoMs = int.MaxValue;
    /// <summary>台湾 Myself.Death：死亡时战斗锁全部放行</summary>
    public bool IsDead;
    // 台湾只有一个全局 querymsgtime：FState.pas @4866（小地图）/ @4883（交易）/ @4894（行会）/
    // @5795 @5804（退出前门控）都是 `querymsgtime := GetTickCount + 3000`，判定一律 `GetTickCount > querymsgtime`；
    // ClMain.pas @5157/@5163 收到 SM_READMINIMAP_OK/FAIL 时 `querymsgtime := GetTickCount` 立即解锁。
    // 原先把小地图与交易另存在 _lastQueryMsgTick 里，还写成 `now - x > 3000` 配 `x = now + 3000`
    // （等效 6 秒），且与回包解锁的字段不是同一个 → 连点十几次只偶尔生效。已统一到 _queryMsgTime。

    public readonly UiButton DMyState = new UiButton();
    public readonly UiButton DMyBag = new UiButton();
    public readonly UiButton DMyMagic = new UiButton();
    public readonly UiButton DOption = new UiButton();

    public readonly UiButton[] DBelt = new UiButton[6];
    private readonly UiButton[] _dBot = new UiButton[7];
    private static readonly string[] BotNames = { "小地图", "交易", "行会", "组队", "加点", "退出", "结束" };

    // ---- 状态窗魔法页（FState.pas @128/@153 声明，@1325-1341 运行时坐标）----
    public readonly UiButton[] DStMag = new UiButton[5];   // DStMag1..5，31×33 @ (46, 59/96/134/171/208)
    public readonly UiButton DStPageUp = new UiButton();   // 帧 398 @ (213,113)
    public readonly UiButton DStPageDown = new UiButton(); // 帧 396 @ (213,143)
    public int MagicPage;                                  // 台湾 MagicPage（每页 5 条）

    /// <summary>13 个装备槽（顺序同 BuildEquipSlots 的 slots 表）</summary>
    private readonly UiButton[] _equip = new UiButton[13];
    /// <summary>装备槽 → 台湾 UseItems 下标（U_WEAPON / U_HELMET / U_DRESS / …）</summary>
    private static readonly int[] EquipU =
    {
        Inventory.U_WEAPON, Inventory.U_HELMET, Inventory.U_DRESS, Inventory.U_NECKLACE,
        Inventory.U_RIGHTHAND, Inventory.U_ARMRINGR, Inventory.U_ARMRINGL,
        Inventory.U_RINGR, Inventory.U_RINGL, Inventory.U_BUJUK, Inventory.U_BELT,
        Inventory.U_BOOTS, Inventory.U_CHARM,
    };
    /// <summary>
    /// 他人状态窗（DUserState1）的 13 格顺序，**与本人窗的 EquipU 不同**。
    /// 依据 FState.pas @1362-1415：0 衣服 DDressUS1 / 1 武器 DWeaponUS1 / 2 灯 DLightUS1(U_RIGHTHAND) /
    /// 3 项链 / 4 头盔 / 5 臂环L / 6 臂环R / 7 戒指L / 8 戒指R / 9 护符 / 10 腰带 / 11 靴 / 12 符。
    /// </summary>
    private static readonly int[] EquipU1 =
    {
        Inventory.U_DRESS, Inventory.U_WEAPON, Inventory.U_RIGHTHAND, Inventory.U_NECKLACE,
        Inventory.U_HELMET, Inventory.U_ARMRINGL, Inventory.U_ARMRINGR,
        Inventory.U_RINGL, Inventory.U_RINGR, Inventory.U_BUJUK, Inventory.U_BELT,
        Inventory.U_BOOTS, Inventory.U_CHARM,
    };

    // 台湾 StatePage 0..3 见上方属性声明

    public UiPanel(WilLibrary prog, WilLibrary prog2, PlayerStats me, GraphicsDevice device)
    {
        _prog = prog;
        _prog2 = prog2;
        _me = me;
        _device = device;
        UiGlobal.Device = device;
        // 纯色填充用（消息框输入框的黑底/白框；台湾是 TEdit 控件自绘，本地用 1×1 白纹理拉伸）
        _px = new Texture2D(device, 1, 1);
        _px.SetData(new[] { Color.White });
        if (Ready) Build();
        ApplyClickSounds();
    }

    /// <summary>
    /// 按钮点击音档位。<b>来源是 FState.dfm（二进制窗体资源），不是 .pas</b>：
    /// 台湾每个 TDButton 在 DFM 里单独配 <c>ClickCount = csNorm/csStone/csGlass/csNone</c>
    /// 与 <c>OnClickSound = DLoginNewClickSound</c>，运行到 DWinCtl.pas@685
    /// <c>if Assigned(FOnClickSound) then FOnClickSound(self, FClickSound)</c>
    /// → FState.pas@2241-2250 三档分别播 103/104/105。
    /// 本地对应 Table：game 面板内所有按钮逐控件照抄，csNone 的保持默认不赋值。
    /// </summary>
    private void ApplyClickSounds()
    {
        // csGlass（9 个里的主体：状态/背包/魔法/选项 + 翻页 + 菜单左右）
        DPrevState.ClickSound = UiClickSound.csGlass;
        DNextState.ClickSound = UiClickSound.csGlass;
        DMyState.ClickSound = UiClickSound.csGlass;
        DMyBag.ClickSound = UiClickSound.csGlass;
        DMyMagic.ClickSound = UiClickSound.csGlass;
        DOption.ClickSound = UiClickSound.csGlass;
        DMenuPrev.ClickSound = UiClickSound.csGlass;
        DMenuNext.ClickSound = UiClickSound.csGlass;
        DAdjustAbilClose.ClickSound = UiClickSound.csGlass;

        // csNorm
        DCloseState.ClickSound = UiClickSound.csNorm;
        DCloseBag.ClickSound = UiClickSound.csNorm;
        DRepairItem.ClickSound = UiClickSound.csNorm;
        DCloseUS1.ClickSound = UiClickSound.csNorm;
        DMsgDlgOk.ClickSound = UiClickSound.csStone;
        DMsgDlgYes.ClickSound = UiClickSound.csStone;
        DMsgDlgCancel.ClickSound = UiClickSound.csStone;
        DMsgDlgNo.ClickSound = UiClickSound.csStone;
        DGrpDlgClose.ClickSound = UiClickSound.csNorm;
        DGrpAllowGroup.ClickSound = UiClickSound.csNorm;
        DGrpCreate.ClickSound = UiClickSound.csStone;
        DGrpAddMem.ClickSound = UiClickSound.csStone;
        DGrpDelMem.ClickSound = UiClickSound.csStone;
        DGDClose.ClickSound = UiClickSound.csNorm;
        DGDHome.ClickSound = UiClickSound.csNorm;
        DGDList.ClickSound = UiClickSound.csNorm;
        DGDChat.ClickSound = UiClickSound.csNorm;
        DGDAddMem.ClickSound = UiClickSound.csNorm;
        DGDDelMem.ClickSound = UiClickSound.csNorm;
        DGDEditNotice.ClickSound = UiClickSound.csNorm;
        DGDEditGrade.ClickSound = UiClickSound.csNorm;
        DGDAlly.ClickSound = UiClickSound.csNorm;
        DGDBreakAlly.ClickSound = UiClickSound.csNorm;
        DGDWar.ClickSound = UiClickSound.csNorm;
        DGDCancelWar.ClickSound = UiClickSound.csNorm;
        DGDUp.ClickSound = UiClickSound.csNorm;
        DGDDown.ClickSound = UiClickSound.csNorm;
        DGEClose.ClickSound = UiClickSound.csNorm;
        DGEOk.ClickSound = UiClickSound.csStone;
        DMenuBuy.ClickSound = UiClickSound.csNorm;
        DMenuClose.ClickSound = UiClickSound.csNorm;
        DMerchantDlgClose.ClickSound = UiClickSound.csNorm;
        DSellDlgClose.ClickSound = UiClickSound.csNorm;
        DDealOk.ClickSound = UiClickSound.csNorm;
        DDealClose.ClickSound = UiClickSound.csNorm;
        DSSrvClose.ClickSound = UiClickSound.csNorm;
        DAdjustAbilOk.ClickSound = UiClickSound.csStone;

        // csStone（技能热键五排）
        DKsF1.ClickSound = UiClickSound.csStone;
        DKsF2.ClickSound = UiClickSound.csStone;
        DKsF3.ClickSound = UiClickSound.csStone;
        DKsF4.ClickSound = UiClickSound.csStone;
        DKsF5.ClickSound = UiClickSound.csStone;
        DKsF6.ClickSound = UiClickSound.csStone;
        DKsF7.ClickSound = UiClickSound.csStone;
        DKsF8.ClickSound = UiClickSound.csStone;
        DKsNone.ClickSound = UiClickSound.csStone;
        DKsOk.ClickSound = UiClickSound.csStone;

        // 技能栏 DStMag1..5（数组形式，DFM 里 5 个全是 csStone）
        if (DStMag != null)
        {
            for (int i = 0; i < DStMag.Length; i++)
                if (DStMag[i] != null) DStMag[i].ClickSound = UiClickSound.csStone;
        }

        // 底部 7 个功能性按钮 [0]MiniMap [1]Trade [2]Guild [3]Group [4]PlusAbil [5]Logout [6]Exit
        // DFM 里 DBotMiniMap/DBotTrade/DBotGuild/DBotGroup/DBotPlusAbil/DBotLogout/DBotExit 全部 csNorm
        if (_dBot != null)
        {
            for (int i = 0; i < _dBot.Length; i++)
                if (_dBot[i] != null) _dBot[i].ClickSound = UiClickSound.csNorm;
        }

        // csNone 保持默认（台湾 DFM 就是 csNone，点下去不出声）：
        // DGold / DDGold / DDRGold / DKsIcon / DSellDlgOk / DSellDlgSpot / DStPageUp / DStPageDown
    }

    /// <summary>Game1 的 _me 会因 Myself := nil(@2871) / SM_LOGON(@4042) 重建而换成新对象；
    /// 本面板构造时只存了一份拷贝(@584)，必须跟着换，否则状态窗永远画启动时那个默认对象（换角串号）。</summary>
    public void SetMe(PlayerStats me) { _me = me; }

    public bool Ready => _prog != null && _prog.ImageCount > IMG_STATEWIN;

    // ============================ 装配（对照 FState.pas Initialize）============================

    private void Build()
    {
        // ---------- DBackground（@696-700）：全屏底，唯一 Background=TRUE 的控件 ----------
        DBackground.Left = 0;
        DBackground.Top = 0;
        DBackground.Width = SCREEN_W;
        DBackground.Height = SCREEN_H;
        DBackground.Background = true;   // @700 DBackground.Background := TRUE
        DBackground.Visible = true;
        // @1885-1891 DBackgroundMouseDown：拖动物品时点背景 → WantReturn（Click 据此吞掉）
        DBackground.OnMouseDown = DBackgroundMouseDown;
        // @1862-1883 DBackgroundBackgroundClick：点背景 → 放/丢手上物品
        DBackground.OnBackgroundClick = DBackgroundClick;

        // ---------- DStateWin（@1266-1268）：Left := SCREENWIDTH - 图宽；Top := 0 ----------
        DStateWin.SetImgIndex(_prog, IMG_STATEWIN);
        DStateWin.Left = SCREEN_W - DStateWin.Width;
        DStateWin.Top = 0;
        DStateWin.Floating = true;       // DFM Floating=1
        DStateWin.Visible = false;
        DStateWin.OnDirectPaint = PaintStateWin;
        // 台湾 @3173-3178 `DStateWinMouseMove`：鼠标在状态窗上移动（且未被任何槽吞掉）
        // 就把 MouseStateItem 清空 → 提示三行随之消失。
        // 没有这一条时，鼠标在装备页掠过戒指槽后把指针移开，提示会一直挂着不消失。
        DStateWin.OnMouseMove = (s, x, y) => { if (Inv != null) Inv.MouseStateItem = null; };
        // @2908-2919 DStateWinClick：魔法页点列表区 → magcur（台湾 @2913 命中区 33..199 × 55..240，
        // 本地无消费方——台湾也只有 @608 初始化与 @2914-2916 写入，照原文存字段）
        DStateWin.OnClick = (s, x, y) =>
        {
            if (StatePage != 3) return;
            if (x >= 33 && x <= 33 + 166 && y >= 55 && y <= 55 + 37 * 5)
            {
                magcur = (y - 55) / 37;
                if (Inv != null && magcur + magtop >= Inv.MagicList.Count)
                    magcur = (Inv.MagicList.Count - 1) - magtop;
            }
        };
        DBackground.AddChild(DStateWin);

        // ---------- DItemBag（@1424-1426）：Left/Top := 0 ----------
        DItemBag.SetImgIndex(_prog, IMG_ITEMBAG);
        DItemBag.Left = 0;
        DItemBag.Top = 0;
        DItemBag.Floating = true;        // DFM Floating=1
        DItemBag.Visible = false;
        DItemBag.OnDirectPaint = PaintItemBag;
        DBackground.AddChild(DItemBag);

        // ---------- DBottom（@1435-1441）：Top := SCREENHEIGHT - 图高 ----------
        DBottom.SetImgIndex(_prog, IMG_BOTTOM);
        DBottom.Left = 0;
        DBottom.Top = SCREEN_H - DBottom.Height;
        DBottom.Visible = true;
        DBottom.OnDirectPaint = PaintBottom;
        DBottom.OnInRealArea = (s, x, y, isReal) =>
        {
            // 台湾 DBottomInRealArea @3398-3408：按 BOTTOMBOARD 像素判命中（索引 > 0）
            WilFrame f = _prog.GetFrame(IMG_BOTTOM);
            if (x >= 0 && y >= 0 && x < f.Width && y < f.Height)
                return _prog.IsOpaque(IMG_BOTTOM, x, y);
            return isReal;
        };
        DBackground.AddChild(DBottom);

        // ---------- 状态窗子控件（DFM 顺序：DPrevState, DCloseState, DNextState, 然后 13 个装备槽）----------
        // @1343-1351：DCloseState(8,39) / DPrevState(7,128) / DNextState(7,187)
        // 三者共用 DPrevStateDirectPaint（**只在 Downed 时画**，平时图案由底图 370 自带）
        DPrevState.SetImgIndex(_prog, IMG_PREVSTATE);
        DPrevState.Left = 7;
        DPrevState.Top = 128;
        DPrevState.OnDirectPaint = PaintOnlyWhenDowned; // @2926-2938 仅 Downed 画 FaceIndex，常态靠背板 370 自带图案
        DPrevState.OnButtonClick = (s, x, y) => { StatePage = (StatePage + 3) % 4; };
        DStateWin.AddChild(DPrevState);

        DCloseState.SetImgIndex(_prog, IMG_CLOSE);
        DCloseState.Left = 8;
        DCloseState.Top = 39;
        DCloseState.OnDirectPaint = PaintOnlyWhenDowned; // @2926 三钮共用，仅 Downed 画
        DCloseState.OnButtonClick = (s, x, y) => { DStateWin.SetVisible(false); };
        DStateWin.AddChild(DCloseState);

        DNextState.SetImgIndex(_prog, IMG_NEXTSTATE);
        DNextState.Left = 7;
        DNextState.Top = 187;
        DNextState.OnDirectPaint = PaintOnlyWhenDowned; // @2926 三钮共用，仅 Downed 画
        DNextState.OnButtonClick = (s, x, y) => { StatePage = (StatePage + 1) % 4; };
        DStateWin.AddChild(DNextState);

        BuildEquipSlots();

        // ---------- 背包子控件（DFM 顺序：DGold, DRepairItem, DCloseBag, DItemGrid）----------
        // @1506-1518：DGold(10,190) / DRepairItem(254,183) / DCloseBag(309,203)
        DGold.SetImgIndex(_prog, IMG_GOLD);
        DGold.Left = 10;
        DGold.Top = 190;
        DGold.OnDirectPaint = PaintGold;   // @5909：无条件画
        DGold.OnButtonClick = (s, x, y) => GoldClick();   // @4132 DGoldClick
        DItemBag.AddChild(DGold);

        DRepairItem.SetImgIndex(_prog, IMG_REPAIR);
        DRepairItem.Left = 254;
        DRepairItem.Top = 183;
        DRepairItem.OnDirectPaint = PaintRepairItem; // @3962：只在 Downed 时画（坐标写死 254,183）
        DRepairItem.OnInRealArea = (s, x, y, isReal) =>
            x >= 0 && y >= 0 && x <= DRepairItem.Width && y <= DRepairItem.Height; // @3953-3960
        DItemBag.AddChild(DRepairItem);

        DCloseBag.SetImgIndex(_prog, IMG_CLOSE);
        DCloseBag.Left = 309;
        DCloseBag.Top = 203;
        DCloseBag.OnDirectPaint = PaintOnlyWhenDowned;  // @3974-3986 仅 Downed 画 FaceIndex，常态靠背板 3 自带图案
        DCloseBag.OnButtonClick = (s, x, y) => { DItemBag.SetVisible(false); };
        DItemBag.AddChild(DCloseBag);

        DItemGrid.Left = 20;              // @1427-1430
        DItemGrid.Top = 13;
        DItemGrid.Width = 286;
        DItemGrid.Height = 162;
        // TDGrid.Create @703-706：8×5 格、36×32 —— 286/36≈8 列、162/32≈5 行，正好装下
        DItemGrid.ColCount = 8;
        DItemGrid.RowCount = 5;
        DItemGrid.ColWidth = 36;
        DItemGrid.RowHeight = 32;
        // @4112 DItemGridGridPaint / @3993 GridMouseMove / @4023 GridSelect / @4071 GridDblClick
        DItemGrid.OnGridPaint = PaintItemGrid;
        DItemGrid.OnGridMouseMove = (s, c, r) => GridMouseMove(c, r);
        DItemGrid.OnGridSelect = (s, c, r) => GridSelect(c, r);
        DItemGrid.OnDblClick = c => GridDblClick();
        DItemBag.AddChild(DItemGrid);

        // ---------- 底面板子控件（DFM 顺序：4 功能按钮 → DBelt1..6 → DBot 7 个）----------
        // @1446-1457：4 个功能按钮 Left/Top 是**相对 DBottom**（Top=61 → 屏幕 349+61=410）
        // 平时不画（DMyStateDirectPaint @3410 只在 Downed 时画），图案由底图 1 自带
        UiButton[] mains = { DMyState, DMyBag, DMyMagic, DOption };
        int[] mainLeft = { 643, 682, 722, 764 };
        int[] mainTop = { 61, 41, 21, 11 };
        int[] mainImg = { IMG_MYSTATE, IMG_MYBAG, IMG_MYMAGIC, IMG_OPTION };
        for (int i = 0; i < 4; i++)
        {
            mains[i].SetImgIndex(_prog, mainImg[i]);
            mains[i].Left = mainLeft[i];
            mains[i].Top = mainTop[i];
            mains[i].OnDirectPaint = PaintOnlyWhenDowned; // @3410-3424 DMyStateDirectPaint：仅 Downed 画，常态靠背板 1
            // 命中区修正（台湾此处无 OnInRealArea，但台湾 TDButton 常态就画 FaceIndex 帧，
            // 「看得见的图案」与「判命中的像素」是同一张图；本地常态不画帧、图案改由底图 1 自带，
            // 若仍按 @400-419 拿那一帧的透明像素判命中，鼠标悬停在看得见的底图图案上也会判 miss，
            // 表现为「经过无提示、只有按住时（MouseCaptureControl==this 绕过 InRange）才出提示」。
            // 故本组按钮退回矩形命中：按钮矩形即它在底图上的图案区。
            mains[i].OnInRealArea = (s, lx, ly, r) => true;
        }
        // @3476-3490 DMyStateClick：4 个功能按钮
        DMyState.OnButtonClick = (s, x, y) => { StatePage = 0; OpenMyStatus(); };
        DMyBag.OnButtonClick = (s, x, y) => OpenItemBag();
        DMyMagic.OnButtonClick = (s, x, y) => { StatePage = 3; OpenMyStatus(); };
        DOption.OnButtonClick = (s, x, y) => TogglePlaySoundEffect();   // @3488：声音开关，不是窗口
        foreach (var b in mains) DBottom.AddChild(b);

        // @1489-1500：DBelt1..6 = Left 285/328/371/415/459/503 @ Top 59，32×29，无底图
        int[] beltLeft = { 285, 328, 371, 415, 459, 503 };
        for (int i = 0; i < 6; i++)
        {
            var b = new UiButton();
            b.Left = beltLeft[i];
            b.Top = 59;
            b.Width = 32;
            b.Height = 29;
            b.Tag = i;                       // 台湾用 Tag 取槽位
            b.OnDirectPaint = PaintBelt;
            b.OnButtonClick = (s, x, y) => BeltClick(s.Tag as int? ?? 0);   // @3539 DBelt1Click
            b.OnDblClick = s => BeltDblClick(s.Tag as int? ?? 0);           // @3573 DBelt1DblClick
            b.OnMouseMove = (s, x, y) =>
            {
                // @3526-3537 DBelt1MouseMove：
                //   idx := TDButton(Sender).Tag;
                //   if idx in [0..5] then
                //      if ItemArr[idx].S.Name <> '' then MouseItem := ItemArr[idx];
                // ① 台湾「名字非空」才赋值，空格子不覆盖 MouseItem；
                // ② 台湾 MouseItem := ItemArr[idx] 是 record **值拷贝**，本地 ClientItem 是引用类型，
                //    必须 Clone()，否则 MouseItem 与槽内物体是同一个对象（后续任何 MouseItem.S.Name := ''
                //    都会清掉背包里的物品）。
                int k = s.Tag as int? ?? 0;
                if (Inv == null || k < 0 || k >= 6) return;
                if (!Inv.ItemArr[k].S.Empty) Inv.MouseItem = Inv.ItemArr[k].Clone();   // @3533
            };
            DBelt[i] = b;
            DBottom.AddChild(b);
        }

        // @1462-1482：DBot 7 个 → Left 219/249/279/309/339/530/560 @ Top 104
        int[] botLeft = { 219, 249, 279, 309, 339, 530, 560 };
        int[] botImg = { 130, 132, 134, 128, 140, 136, 138 };
        for (int i = 0; i < 7; i++)
        {
            var b = new UiButton();
            b.SetImgIndex(_prog, botImg[i]);
            b.Left = botLeft[i];
            b.Top = 104;
            b.Tag = i;
            b.OnDirectPaint = (i == 4) ? PaintBotPlusAbil : PaintBotGroup;  // @3447-3472 专属闪烁 / @3427 通用
            b.OnButtonClick = (s, x, y) => BotClick(s.Tag as int? ?? 0);   // @4862-5048 七个 DBotXxxClick
            b.OnInRealArea = (s, lx, ly, r) => true;                       // 同上：矩形命中，理由见 4 功能按钮处
            if (i == 4) b.Visible = false;    // DFM：DBotPlusAbil Visible=0
            _dBot[i] = b;
            DBottom.AddChild(b);
        }

        // ---------- 悬停提示（1:1 台湾 FState.pas @6192-6443 各 XxxMouseMove → DScreen.ShowHint）----------
        // 台湾每个按钮的 MouseMove 回调自己算屏幕坐标：
        //   lx := LocalX(X - Left);
        //   sx := SurfaceX(Left) + DBottom.SurfaceX(DBottom.Left) + lx;
        //   sy := SurfaceY(Top)  + DBottom.SurfaceX(DBottom.Top)  + ly;   ← 原文如此（第二个坐标用 SurfaceX）
        // 我方 SurfaceX/SurfaceY 的语义与它等价（自身位置逐级累加祖先 Left/Top），
        // 且 DBackground/DBottom 的 Left 都是 0，故直接 s.SurfaceX(x) / s.SurfaceY(y) 即得屏幕坐标。
        // 文案逐条照抄台湾原文，一律 clYellow + drawup=FALSE（向下展开）。

        // 4 功能按钮：DMyState @6327 / DMyBag @6347 / DMyMagic @6367 / DOption @6387
        string[] mainHint = { "人物(F10,C)", "背包(F9,I)", "技能(F11,S)", "声音 开/关" };
        for (int i = 0; i < 4; i++)
        {
            int k = i;   // 闭包捕获：C# 的 for 变量只有一个实例，必须另存
            mains[i].OnMouseMove = (s, x, y) => OnShowHint?.Invoke(s.SurfaceX(x), s.SurfaceY(y), mainHint[k]);
        }

        // DBot 7 个（@1462-1483 的装配顺序）：
        //   [0]DBotMiniMap(219) [1]DBotTrade(249) [2]DBotGuild(279) [3]DBotGroup(309)
        //   [4]DBotPlusAbil(339, 台湾无提示) [5]DBotLogout(530) [6]DBotExit(560)
        string[] botHint =
        {
            "小地图(V)",   // @6267
            "交易(T)",     // @6287
            "行会(G)",     // @6307
            "编组(P)",     // @6227
            null,          // DBotPlusAbil：台湾 FState.pas 无对应 MouseMove
            "小退\\Alt-X", // @6247（'\' 是 ShowHint 的换行分隔符）
            "退出\\Alt-Q", // @6207
        };
        for (int i = 0; i < 7; i++)
        {
            string hint = botHint[i];
            if (hint == null) continue;
            _dBot[i].OnMouseMove = (s, x, y) => OnShowHint?.Invoke(s.SurfaceX(x), s.SurfaceY(y), hint);
        }

        // DBottom 自身区域提示（台湾 @6392-6443 DBottomMouseMove，lx/ly 相对 DBottom）
        DBottom.OnMouseMove = (s, x, y) =>
        {
            int lx = x - s.Left;
            int ly = y - s.Top;

            // @6409-6418：血球区 lx∈(39,129) ly∈(90,180) → 'HP(当前/上限)'，Job<>0 或 Level>=26 再追加 '\MP(...)'
            if (lx > 39 && lx < 129 && ly > 90 && ly < 180)
            {
                string hp = $"HP({_me.Hp}/{_me.MaxHp})";
                if (_me.Level >= 26) hp += $"\\MP({_me.Mp}/{_me.MaxMp})";   // 台湾无 Job 字段，暂按等级条件
                OnShowHint?.Invoke(s.SurfaceX(x), s.SurfaceY(y), hp);
            }
            // @6419-6424：等级行。台湾写的 666 / 496 / 526 / 560 是 DBottom 贴在 (0,349) 时的
            // **屏幕坐标**；本地 DBottom 随分辨率移动，必须换回相对坐标（147 / 178 / 211），
            // 再由 SurfaceX/SurfaceY 累加容器位置 —— 否则提示框会钉在屏幕中部的固定点。
            if (lx > 666 && lx < 706 && ly > 145 && ly < 155)
                OnShowHint?.Invoke(DBottom.Left + 666, DBottom.Top + 147, "现在等级");
            // @6425-6431：经验条 → Format('%2.2f', [Exp/MaxExp*100])
            if (lx > 666 && lx < 706 && ly > 180 && ly < 190)
                OnShowHint?.Invoke(DBottom.Left + 666, DBottom.Top + 178, _me.MaxExp > 0 ? (_me.Exp / _me.MaxExp * 100).ToString("F2") : "0.00");
            // @6432-6438：负重条 → '当前/上限'
            if (lx > 666 && lx < 706 && ly > 210 && ly < 220)
                OnShowHint?.Invoke(DBottom.Left + 666, DBottom.Top + 211, $"{_me.Weight}/{_me.MaxWeight}");
        };

        // ---------- 消息框 DMsgDlg（台湾 FState.pas @712-715 帧号 + DFM DParent 链）----------
        // 父链：DBackground → DMsgDlg → {DMsgDlgOk, DMsgDlgYes, DMsgDlgCancel, DMsgDlgNo}
        // 帧号在 Initialize @708/712-715 一次性设好；宽度/高度由 SetImgIndex 用图片尺寸回写
        DMsgDlg.SetImgIndex(_prog, IMG_MSGDLG_MID);      // @708
        DMsgDlg.DParent = DBackground;
        DMsgDlg.Floating = true;                         // DFM Floating=TRUE，@2027 再置一次
        DMsgDlg.EnableFocus = true;
        DMsgDlg.Visible = false;
        DMsgDlg.OnDirectPaint = PaintMsgDlg;             // DFM OnDirectPaint=DMsgDlgDirectPaint
        DMsgDlgOnKeySetup();
        DBackground.AddChild(DMsgDlg);

        DMsgDlgOk.SetImgIndex(_prog, IMG_MSGDLG_OK);     // @712
        DMsgDlgYes.SetImgIndex(_prog, IMG_MSGDLG_YES);   // @713
        DMsgDlgCancel.SetImgIndex(_prog, IMG_MSGDLG_CANCEL); // @714
        DMsgDlgNo.SetImgIndex(_prog, IMG_MSGDLG_NO);     // @715
        UiButton[] dlgBtns = { DMsgDlgOk, DMsgDlgYes, DMsgDlgCancel, DMsgDlgNo };
        int[] dlgResults = { MR.Ok, MR.Yes, MR.Cancel, MR.No };
        for (int i = 0; i < dlgBtns.Length; i++)
        {
            UiButton b = dlgBtns[i];
            b.DParent = DMsgDlg;
            b.EnableFocus = false;                       // DFM EnableFocus=FALSE
            b.ClickSound = UiClickSound.csStone;         // DFM ClickCount=csStone
            b.Visible = false;                           // @2028-2031 弹出时才逐个置 TRUE
            b.OnDirectPaint = PaintMsgDlgButton;         // DFM OnDirectPaint=DMsgDlgOkDirectPaint
            int mr = dlgResults[i];
            b.OnButtonClick = (s, x, y) => DMsgDlgOkClick(mr); // DFM OnClick=DMsgDlgOkClick
            DMsgDlg.AddChild(b);
        }

        // ---------- 组队窗口 DGroupDlg（台湾 FState.pas @1619-1639）----------
        // 顺序严格照台湾：先 SetImgIndex（帧号同时回写宽高）再算居中坐标，与 @1623→@1621-1622 一致
        DGroupDlg.SetImgIndex(_prog, IMG_GROUPDLG);                        // @1623
        DGroupDlg.Left = (SCREEN_W - DGroupDlg.Width) / 2;                      // @1621 (SCREENWIDTH - d.Width) div 2
        DGroupDlg.Top = (SCREEN_H - DGroupDlg.Height) / 2;                      // @1622 (SCREENHEIGHT - d.Height) div 2
        DGroupDlg.DParent = DBackground;
        DGroupDlg.Floating = true;
        DGroupDlg.Visible = false;                                         // @4913 默认关（ToggleShowGroupDlg 里取反）
        DGroupDlg.OnDirectPaint = PaintGroupDlg;                           // DFM OnDirectPaint=DGroupDlgDirectPaint
        DBackground.AddChild(DGroupDlg);

        DGrpDlgClose.SetImgIndex(_prog, IMG_GRP_CLOSE);                    // @1625
        DGrpDlgClose.Left = 260; DGrpDlgClose.Top = 0;                     // @1626-1627
        DGrpDlgClose.OnDirectPaint = PaintOnlyWhenDowned;                  // DFM: DccCloseDirectPaint @2475-2479：仅 Downed 画，常态靠背板 120
        DGrpDlgClose.OnButtonClick = (s, x, y) => GrpDlgCloseClick(); // @4944-4947
        DGroupDlg.AddChild(DGrpDlgClose);

        DGrpAllowGroup.SetImgIndex(_prog, IMG_GRP_ALLOW);                  // @1628
        DGrpAllowGroup.Left = 20; DGrpAllowGroup.Top = 18;                 // @1629-1630
        DGrpAllowGroup.OnDirectPaint = PaintGrpAllowGroup;                 // @4949-4967
        DGrpAllowGroup.OnButtonClick = (s, x, y) => GrpAllowGroupClick();  // @4969-4976
        DGroupDlg.AddChild(DGrpAllowGroup);

        DGrpCreate.SetImgIndex(_prog, IMG_GRP_CREATE);                     // @1631
        DGrpCreate.Left = 22; DGrpCreate.Top = 203;                        // @1632-1633（21+1、202+1）
        DGrpCreate.OnDirectPaint = PaintOnlyWhenDowned;                    // DFM: DccCloseDirectPaint，仅 Downed 画
        DGrpCreate.OnButtonClick = (s, x, y) => GrpCreateClick();          // @4978-4991
        DGroupDlg.AddChild(DGrpCreate);

        DGrpAddMem.SetImgIndex(_prog, IMG_GRP_ADDMEM);                     // @1634
        DGrpAddMem.Left = 97; DGrpAddMem.Top = 203;                        // @1635-1636（96+1）
        DGrpAddMem.OnDirectPaint = PaintOnlyWhenDowned;                    // DFM: DccCloseDirectPaint，仅 Downed 画
        DGrpAddMem.OnButtonClick = (s, x, y) => GrpAddMemClick();          // @4993-5006
        DGroupDlg.AddChild(DGrpAddMem);

        DGrpDelMem.SetImgIndex(_prog, IMG_GRP_DELMEM);                     // @1637
        DGrpDelMem.Left = 172; DGrpDelMem.Top = 203;                       // @1638-1639（171+1）
        DGrpDelMem.OnDirectPaint = PaintOnlyWhenDowned;                    // DFM: DccCloseDirectPaint，仅 Downed 画
        DGrpDelMem.OnButtonClick = (s, x, y) => GrpDelMemClick();          // @5008-5021
        DGroupDlg.AddChild(DGrpDelMem);

        // ---------- 行会窗口 DGuildDlg（台湾 FState.pas @1681-1727）----------
        DGuildDlg.SetImgIndex(_prog, IMG_GUILDDLG);                        // @1683
        DGuildDlg.Left = 0;                                                // @1682
        DGuildDlg.Top = 0;                                                 // @1681（ShowGuildDlg @5611 再改成 -3）
        DGuildDlg.DParent = DBackground;
        DGuildDlg.Floating = true;
        DGuildDlg.Visible = false;
        DGuildDlg.OnDirectPaint = PaintGuildDlg;                           // @5740-5773
        DBackground.AddChild(DGuildDlg);

        DGDClose.SetImgIndex(_prog, IMG_GD_CLOSE);                         // @1687
        DGDClose.Left = 584; DGDClose.Top = 6;                             // @1685-1686
        DGDClose.OnDirectPaint = PaintOnlyWhenDowned;                      // DFM: DccCloseDirectPaint，仅 Downed 画
        DGDClose.OnButtonClick = (s, x, y) => GuildCloseClick();           // @5786-5790
        DGuildDlg.AddChild(DGDClose);

        DGDHome.SetImgIndex(_prog, IMG_GD_HOME);                           // @1690
        DGDHome.Left = 13; DGDHome.Top = 411;                              // @1688-1689
        DGDHome.OnDirectPaint = PaintMsgDlgButton;                         // DFM: DMsgDlgOkDirectPaint @2143-2145（常态 FaceIndex / 按下 +1）
        DGDHome.OnButtonClick = (s, x, y) => GuildQueryClick("home");      // @5792-5799
        DGuildDlg.AddChild(DGDHome);

        DGDList.SetImgIndex(_prog, IMG_GD_LIST);                           // @1693
        DGDList.Left = 13; DGDList.Top = 429;                              // @1691-1692
        DGDList.OnDirectPaint = PaintMsgDlgButton;                         // DFM: DMsgDlgOkDirectPaint（常态/按下换帧）
        DGDList.OnButtonClick = (s, x, y) => GuildQueryClick("list");      // @5801-5808
        DGuildDlg.AddChild(DGDList);

        DGDChat.SetImgIndex(_prog, IMG_GD_CHAT);                           // @1696
        DGDChat.Left = 94; DGDChat.Top = 429;                              // @1694-1695
        DGDChat.OnDirectPaint = PaintMsgDlgButton;                         // DFM: DMsgDlgOkDirectPaint（常态/按下换帧）
        DGDChat.OnButtonClick = (s, x, y) => GuildChatClick();             // @5899-5907
        DGuildDlg.AddChild(DGDChat);

        DGDAddMem.SetImgIndex(_prog, IMG_GD_ADDMEM);                       // @1699
        DGDAddMem.Left = 243; DGDAddMem.Top = 411;                         // @1697-1698
        DGDAddMem.OnDirectPaint = PaintMsgDlgButton;                       // DFM: DMsgDlgOkDirectPaint（常态/按下换帧）
        DGDAddMem.OnButtonClick = (s, x, y) => GuildAddMemClick();         // @5810-5815
        DGuildDlg.AddChild(DGDAddMem);

        DGDDelMem.SetImgIndex(_prog, IMG_GD_DELMEM);                       // @1702
        DGDDelMem.Left = 243; DGDDelMem.Top = 429;                         // @1700-1701
        DGDDelMem.OnDirectPaint = PaintMsgDlgButton;                       // DFM: DMsgDlgOkDirectPaint（常态/按下换帧）
        DGDDelMem.OnButtonClick = (s, x, y) => GuildDelMemClick();         // @5817-5822
        DGuildDlg.AddChild(DGDDelMem);

        DGDEditNotice.SetImgIndex(_prog, IMG_GD_EDITNOTICE);               // @1705
        DGDEditNotice.Left = 325; DGDEditNotice.Top = 411;                 // @1703-1704
        DGDEditNotice.OnDirectPaint = PaintMsgDlgButton;                   // DFM: DMsgDlgOkDirectPaint（常态/按下换帧）
        DGDEditNotice.OnButtonClick = (s, x, y) => GuildEditNoticeClick(); // @5824-5828
        DGuildDlg.AddChild(DGDEditNotice);

        DGDEditGrade.SetImgIndex(_prog, IMG_GD_EDITGRADE);                 // @1708
        DGDEditGrade.Left = 325; DGDEditGrade.Top = 429;                   // @1706-1707
        DGDEditGrade.OnDirectPaint = PaintMsgDlgButton;                    // DFM: DMsgDlgOkDirectPaint（常态/按下换帧）
        DGDEditGrade.OnButtonClick = (s, x, y) => GuildEditGradeClick();   // @5830-5834
        DGuildDlg.AddChild(DGDEditGrade);

        DGDAlly.SetImgIndex(_prog, IMG_GD_ALLY);                           // @1711
        DGDAlly.Left = 407; DGDAlly.Top = 411;                             // @1709-1710
        DGDAlly.OnDirectPaint = PaintMsgDlgButton;                         // DFM: DMsgDlgOkDirectPaint（常态/按下换帧）
        DGDAlly.OnButtonClick = (s, x, y) => GuildAllyClick();             // @5836-5843
        DGuildDlg.AddChild(DGDAlly);

        DGDBreakAlly.SetImgIndex(_prog, IMG_GD_BREAKALLY);                 // @1714
        DGDBreakAlly.Left = 407; DGDBreakAlly.Top = 429;                   // @1712-1713
        DGDBreakAlly.OnDirectPaint = PaintMsgDlgButton;                    // DFM: DMsgDlgOkDirectPaint（常态/按下换帧）
        DGDBreakAlly.OnButtonClick = (s, x, y) => GuildBreakAllyClick();   // @5845-5850
        DGuildDlg.AddChild(DGDBreakAlly);

        // @1717：台湾 DGDWar 只有 SetImgIndex/Visible，**没有 OnClick 处理**（FState.pas 全文无 DGDWarClick），
        // 因此这里也不挂回调，不伪造「本地模拟」提示。
        DGDWar.SetImgIndex(_prog, IMG_GD_WAR);
        DGDWar.Left = 529; DGDWar.Top = 411;                               // @1715-1716
        DGDWar.OnDirectPaint = PaintMsgDlgButton;                          // DFM: DMsgDlgOkDirectPaint（常态/按下换帧）
        DGuildDlg.AddChild(DGDWar);

        // @1720：DGDCancelWar 同样只有 SetImgIndex/Visible，无 Click 处理。
        DGDCancelWar.SetImgIndex(_prog, IMG_GD_CANCELWAR);
        DGDCancelWar.Left = 529; DGDCancelWar.Top = 429;                   // @1718-1719
        DGDCancelWar.OnDirectPaint = PaintMsgDlgButton;                    // DFM: DMsgDlgOkDirectPaint（常态/按下换帧）
        DGuildDlg.AddChild(DGDCancelWar);

        DGDUp.SetImgIndex(_prog, IMG_GD_UP);                               // @1724
        DGDUp.Left = 595; DGDUp.Top = 239;                                 // @1722-1723
        DGDUp.OnDirectPaint = PaintOnlyWhenDowned;                         // DFM: DPrevStateDirectPaint @2932-2936，仅 Downed 画
        DGDUp.OnButtonClick = (s, x, y) => GuildUpClick();                 // @5775-5779
        DGuildDlg.AddChild(DGDUp);

        DGDDown.SetImgIndex(_prog, IMG_GD_DOWN);                           // @1727
        DGDDown.Left = 595; DGDDown.Top = 291;                             // @1725-1726
        DGDDown.OnDirectPaint = PaintOnlyWhenDowned;                       // DFM: DPrevStateDirectPaint，仅 Downed 画
        DGDDown.OnButtonClick = (s, x, y) => GuildDownClick();             // @5781-5784
        DGuildDlg.AddChild(DGDDown);

        // ---------- 行会公告/职位编辑弹窗 DGuildEditNotice（台湾 FState.pas @1730-1736）---------
        DGuildEditNotice.SetImgIndex(_prog, IMG_GEDIT_NOTICE);             // @1730 帧 204（608×327）
        DGuildEditNotice.DParent = DBackground;
        DGuildEditNotice.Floating = true;
        // 固定居中、不跟鼠标走。台湾这个窗是可拖的（Floating），但里面的 Memo 现在是真 Win32 子窗口：
        // 输入队列合并后，SDL 的 PeekMessage 会把子窗口的鼠标消息也捞去，游戏侧便以为点了这个窗，
        // 按住拖动就把它（以及跟着 SetBounds 的编辑框）整体拖走。这里关掉拖动，位置只由 @5647-5648 居中决定。
        DGuildEditNotice.Movable = false;
        DGuildEditNotice.Visible = false;
        DGuildEditNotice.OnDirectPaint = PaintGuildEditNotice;             // @5854-5872
        DBackground.AddChild(DGuildEditNotice);

        DGEOk.SetImgIndex(_prog, IMG_MSGDLG_OK);                           // @1731 帧 361
        DGEOk.Left = 514; DGEOk.Top = 287;                                 // @1732-1733
        DGEOk.OnDirectPaint = PaintOnlyWhenDowned;                         // DFM: DccCloseDirectPaint，仅 Downed 画
        DGEOk.OnButtonClick = (s, x, y) => GuildEditOkClick();             // @5881-5885
        DGuildEditNotice.AddChild(DGEOk);

        DGEClose.SetImgIndex(_prog, IMG_GD_CLOSE);                         // @1734 帧 64
        DGEClose.Left = 584; DGEClose.Top = 6;                             // @1735-1736
        DGEClose.OnDirectPaint = PaintOnlyWhenDowned;                      // DFM: DccCloseDirectPaint，仅 Downed 画
        DGEClose.OnButtonClick = (s, x, y) => GuildEditCloseClick();       // @5874-5879
        DGuildEditNotice.AddChild(DGEClose);

        // ---------- 交易窗 DDealDlg / DDealRemoteDlg（台湾 FState.pas @1643-1675）---------
        // 顺序必须是「自己侧 SetImgIndex → 算 Left → 对方侧 SetImgIndex → 算 Left」：
        // @1645 `Left := SCREENWIDTH - d.Width` 用的 d 是刚取的帧，@1665 `Left := DDealDlg.Left - d.Width`
        // 又依赖自己侧已落位的 Left，而 SetImgIndex 会回写 Width/Height。
        for (int i = 0; i < DealItems.Length; i++) DealItems[i] = new ClientItem();
        for (int i = 0; i < DealRemoteItems.Length; i++) DealRemoteItems[i] = new ClientItem();

        DDealDlg.SetImgIndex(_prog, IMG_DEAL_SELF);                        // @1647 帧 389（236×175）
        DDealDlg.Left = SCREEN_W - DDealDlg.Width;                          // @1645 = 564
        DDealDlg.Top = 0;                                                   // @1646
        DDealDlg.DParent = DBackground;
        DDealDlg.Floating = true;                                           // DFM Floating=1（可拖动）
        DDealDlg.Visible = false;
        DDealDlg.OnDirectPaint = PaintDealDlg;                              // @5139-5156
        DBackground.AddChild(DDealDlg);

        DDealRemoteDlg.SetImgIndex(_prog, IMG_DEAL_REMOTE);                // @1667 帧 390（220×175）
        DDealRemoteDlg.Left = DDealDlg.Left - DDealRemoteDlg.Width;         // @1665 = 344
        DDealRemoteDlg.Top = 0;                                             // @1666
        DDealRemoteDlg.DParent = DBackground;
        DDealRemoteDlg.Floating = true;
        DDealRemoteDlg.Visible = false;
        DDealRemoteDlg.OnDirectPaint = PaintDealRemoteDlg;                  // @5120-5137
        DBackground.AddChild(DDealRemoteDlg);

        // @1649-1652：DDGrid 21,56 / 36*5 × 33*2 → 5 列 2 行 = 10 格（@5176 `idx in [0..9]`）
        DDGrid.Left = 21; DDGrid.Top = 56;
        DDGrid.Width = 36 * 5; DDGrid.Height = 33 * 2;
        DDGrid.ColCount = 5; DDGrid.RowCount = 2;
        DDGrid.ColWidth = 36; DDGrid.RowHeight = 33;
        DDGrid.OnGridPaint = PaintDealGrid;                                 // @5203-5221
        DDGrid.OnGridMouseMove = (s, c, r) => DealGridMouseMove(c, r, false); // @5223-5232
        DDGrid.OnGridSelect = (s, c, r) => DealGridSelect(c, r);            // @5167-5201
        DDealDlg.AddChild(DDGrid);

        DDealOk.SetImgIndex(_prog, IMG_DEAL_OK);                            // @1653 帧 391
        DDealOk.Left = 155; DDealOk.Top = 193 - 65;                        // @1654-1655 = 128
        DDealOk.OnDirectPaint = PaintOnlyWhenDowned;                       // DFM: DccCloseDirectPaint，仅 Downed 画
        DDealOk.OnButtonClick = (s, x, y) => DealOkClick();                 // @5091-5110
        DDealDlg.AddChild(DDealOk);

        DDealClose.SetImgIndex(_prog, IMG_GD_CLOSE);                        // @1656 帧 64
        DDealClose.Left = 220; DDealClose.Top = 42;                        // @1657-1658
        DDealClose.OnDirectPaint = PaintOnlyWhenDowned;                    // DFM: DccCloseDirectPaint，仅 Downed 画
        DDealClose.OnButtonClick = (s, x, y) => DealCloseClick();           // @5112-5118
        DDealDlg.AddChild(DDealClose);

        DDGold.SetImgIndex(_prog, IMG_DEAL_GOLDICON);                       // @1659 帧 28
        DDGold.Left = 11; DDGold.Top = 202 - 65;                           // @1660-1661 = 137
        DDGold.OnButtonClick = (s, x, y) => DealGoldClickInner();            // @5273-5310
        DDealDlg.AddChild(DDGold);

        // @1669-1672：DDRGrid 与自己侧同坐标同尺寸；内部 20 格（@5241 [0..19]），可视仍是 2 行
        DDRGrid.Left = 21; DDRGrid.Top = 56;
        DDRGrid.Width = 36 * 5; DDRGrid.Height = 33 * 2;
        DDRGrid.ColCount = 5; DDRGrid.RowCount = 2;
        DDRGrid.ColWidth = 36; DDRGrid.RowHeight = 33;
        DDRGrid.OnGridPaint = PaintDealRemoteGrid;                          // @5234-5252
        DDRGrid.OnGridMouseMove = (s, c, r) => DealGridMouseMove(c, r, true); // @5254-5263
        DDealRemoteDlg.AddChild(DDRGrid);

        DDRGold.SetImgIndex(_prog, IMG_DEAL_GOLDICON);                      // @1673 帧 28
        DDRGold.Left = 11; DDRGold.Top = 202 - 65;                         // @1674-1675 = 137
        DDealRemoteDlg.AddChild(DDRGold);                                   // 台湾未绑 OnClick → 只画
        BuildSellDlg();
    }

    /// <summary>
    /// 台湾 FState.pas @1558-1573 的 DSellDlg 装配块 + @4633-4733 的六个回调。
    /// 布局铁律同交易窗：<c>SetImgIndex</c> 会回写 Width/Height，所以背板必须先把帧立好再算子控件。
    /// 注意 <c>DSellDlg.Left/Top</c> 初值 (328,163) 只在 @1560-1561 设，真正打开时由
    /// <c>ShowShopSellDlg @4234-4235</c> 覆盖成 (260,176)，所以这里不必预先居中。
    /// </summary>
    private void BuildSellDlg()
    {
        DSellDlg.Floating = true;                                          // 挂在 DBackground 之上
        DSellDlg.Movable = false;                                          // 用户要求：卖/修理/仓库窗固定不动
        DSellDlg.SetImgIndex(_prog, IMG_SELL);                             // @1562 帧 392
        DSellDlg.Left = 328;                                               // @1560
        DSellDlg.Top = 163;                                                // @1561

        DSellDlgOk.SetImgIndex(_prog, IMG_SELL_OK);                        // @1566 帧 393
        DSellDlgOk.Left = 85;                                              // @1564
        DSellDlgOk.Top = 150;                                              // @1565
        DSellDlgOk.OnDirectPaint = PaintOnlyWhenDowned;                    // DFM: DccCloseDirectPaint，仅 Downed 画
        DSellDlgOk.OnButtonClick = (s, x, y) => SellOkClick();             // @4720-4733
        DSellDlg.AddChild(DSellDlgOk);

        DSellDlgClose.SetImgIndex(_prog, IMG_GRP_CLOSE);                   // @1569 帧 64
        DSellDlgClose.Left = 115;                                          // @1567
        DSellDlgClose.Top = 0;                                             // @1568
        DSellDlgClose.OnDirectPaint = PaintOnlyWhenDowned;                 // DFM: DccCloseDirectPaint，仅 Downed 画
        DSellDlgClose.OnButtonClick = (s, x, y) => CloseSellDlg();         // @4659-4662
        DSellDlg.AddChild(DSellDlgClose);

        // @1570-1573 无图按钮，尺寸手写 61×52（不是 SetImgIndex 回写的）
        DSellDlgSpot.Left = 27;
        DSellDlgSpot.Top = 67;
        DSellDlgSpot.Width = 61;
        DSellDlgSpot.Height = 52;
        DSellDlgSpot.OnButtonClick = (s, x, y) => SellSpotClick();          // @4664-4696
        DSellDlgSpot.OnDirectPaint = PaintSellSpot;                        // @4698-4712
        DSellDlgSpot.OnMouseMove = (s, x, y) => SellSpotMouseMove();        // @4714-4718
        DSellDlg.AddChild(DSellDlgSpot);

        DSellDlg.OnDirectPaint = PaintSellDlg;                              // @4633-4657
        DSellDlg.Visible = false;                                          // DFM 初值 FALSE
        DBackground.AddChild(DSellDlg);

        BuildMerchantDlg();                                                // @1522-1551
        BuildUserStateDlg();                                               // @1355-1419 他人状态窗
        BuildAdjustAbilityDlg();                                           // @1739-1767 调整属性窗
        BuildSelServerDlg();                                               // @163-249 / @841-1085 选服窗
    }

    /// <summary>
    /// 台湾 FState.pas @1522-1531（DMerchantDlg / DMerchantDlgClose）+ @1535-1551（DMenuDlg 与四按钮）。
    /// 与卖出窗同样的铁律：背板先 SetImgIndex 立帧、再摆子控件。
    /// DMerchantDlg 帧 384 宽 415，所以关闭钮 <c>Left=399</c> 落在背板右缘内。
    /// </summary>
    private void BuildMerchantDlg()
    {
        // ---- DMerchantDlg（商人说的话，帧 384）----
        DMerchantDlg.Floating = true;
        DMerchantDlg.Movable = false;                                      // 用户要求：NPC 对话/买卖修理窗固定不动
        DMerchantDlg.SetImgIndex(_prog, IMG_MERCHANT);                     // @1527 帧 384
        DMerchantDlg.Left = 0;                                             // @1525
        DMerchantDlg.Top = 0;                                              // @1526

        DMerchantDlgClose.SetImgIndex(_prog, IMG_GRP_CLOSE);               // @1531 帧 64
        DMerchantDlgClose.Left = 399;                                      // @1529
        DMerchantDlgClose.Top = 1;                                         // @1530
        DMerchantDlgClose.OnDirectPaint = PaintOnlyWhenDowned;             // DFM: DccCloseDirectPaint，仅 Downed 画
        DMerchantDlgClose.OnButtonClick = (s, x, y) => CloseMDlg();        // @4351-4354
        DMerchantDlg.AddChild(DMerchantDlgClose);

        DMerchantDlg.OnDirectPaint = PaintMerchantDlg;                     // @4275-4349
        DMerchantDlg.OnClick = (s, x, y) => MerchantDlgClick(x, y);        // @4585-4604
        DMerchantDlg.OnMouseDown = (s, x, y) => MerchantDlgMouseDown(x, y); // @4606-4624
        DMerchantDlg.OnMouseUp = (s, x, y) => { SelectMenuStr = ""; };     // @4627-4631
        DMerchantDlg.Visible = false;
        DBackground.AddChild(DMerchantDlg);

        // ---- DMenuDlg（商品列表，帧 385）----
        DMenuDlg.Floating = true;
        DMenuDlg.Movable = false;                                          // 用户要求：商店列表窗固定不动
        DMenuDlg.SetImgIndex(_prog, IMG_MENU);                             // @1540 帧 385
        DMenuDlg.Left = 138;                                               // @1538
        DMenuDlg.Top = 163;                                                // @1539

        DMenuPrev.SetImgIndex(_prog, IMG_MENU_PREV);                       // @1544 帧 388
        DMenuPrev.Left = 43;                                               // @1542
        DMenuPrev.Top = 175;                                               // @1543
        DMenuPrev.OnDirectPaint = PaintOnlyWhenDowned;                     // DFM: DccCloseDirectPaint，仅 Downed 画（常态靠背板 385 的箭头）
        DMenuPrev.OnButtonClick = (s, x, y) => MenuPrevClick();            // @4523-4534
        DMenuDlg.AddChild(DMenuPrev);

        DMenuNext.SetImgIndex(_prog, IMG_MENU_NEXT);                       // @1547 帧 387
        DMenuNext.Left = 90;                                               // @1545
        DMenuNext.Top = 175;                                               // @1546
        DMenuNext.OnDirectPaint = PaintOnlyWhenDowned;                     // DFM: DccCloseDirectPaint，仅 Downed 画（常态靠背板 385 的箭头）
        DMenuNext.OnButtonClick = (s, x, y) => MenuNextClick();            // @4536-4544
        DMenuDlg.AddChild(DMenuNext);

        DMenuBuy.SetImgIndex(_prog, IMG_MENU_BUY);                         // @1550 帧 386
        DMenuBuy.Left = 215;                                               // @1548
        DMenuBuy.Top = 171;                                                // @1549
        DMenuBuy.OnDirectPaint = PaintOnlyWhenDowned;                      // DFM: DccCloseDirectPaint，仅 Downed 画
        DMenuBuy.OnButtonClick = (s, x, y) => MenuBuyClick();              // @4497-4521
        DMenuDlg.AddChild(DMenuBuy);

        // @1551-1553 DMenuClose.Left=291 Top=0 SetImgIndex(WProgUse, 64)
        // 台湾这三行都显式给了：位置 291/0，帧 64（与 DMerchantDlgClose 同一张关闭钮图）。
        // 之前本地漏了 SetImgIndex，还拿 Width-20 算出 288 —— 结果菜单窗右上角变成一个
        // 没有图案的隐形热区，位置也偏 3px，与台湾代码不一致。
        DMenuClose.SetImgIndex(_prog, IMG_GRP_CLOSE);                       // @1553 帧 64
        DMenuClose.Left = 291;                                             // @1551
        DMenuClose.Top = 0;                                                // @1552
        DMenuClose.OnDirectPaint = PaintOnlyWhenDowned;                    // DFM: DccCloseDirectPaint，仅 Downed 画
        DMenuClose.OnButtonClick = (s, x, y) => { DMenuDlg.Visible = false; };  // @4580-4583
        DMenuDlg.AddChild(DMenuClose);

        DMenuDlg.OnDirectPaint = PaintMenuDlg;                             // @4356-4436
        DMenuDlg.OnClick = (s, x, y) => MenuDlgClick(x, y);                // @4438-4486
        DMenuDlg.OnMouseMove = (s, x, y) => MenuMouseMove(x, y);           // @4488-4495
        DMenuDlg.Visible = false;
        DBackground.AddChild(DMenuDlg);
    }

    /// <summary>DMsgDlgKeyDown 的绑定占位（真逻辑在 <see cref="DlgKeyDown"/>，由 Game1 转发 VK）</summary>
    private void DMsgDlgOnKeySetup() { }

    /// <summary>13 个装备槽（@1270-1322，基址 (38,52)），无图控件 → 命中为矩形</summary>
    private void BuildEquipSlots()
    {
        (int X, int Y, int W, int H)[] slots =
        {
            (38 + 9,   52 + 28,  47,  87), // 武器
            (38 + 77,  52 + 41,  18,  18), // 头盔
            (38 + 58,  52 + 70,  53, 112), // 衣服
            (38 + 130, 52 + 35,  34,  31), // 项链
            (38 + 130, 52 + 73,  34,  31), // 灯
            (38 + 4,   52 + 124, 34,  31), // 臂环 R
            (38 + 130, 52 + 124, 34,  31), // 臂环 L
            (38 + 4,   52 + 163, 34,  31), // 戒指 R
            (38 + 130, 52 + 163, 34,  31), // 戒指 L
            (38 + 4,   52 + 202, 34,  31), // 护符
            (38 + 46,  52 + 202, 34,  31), // 腰带
            (38 + 88,  52 + 202, 34,  31), // 靴
            (38 + 130, 52 + 202, 34,  31), // 符
        };
        for (int i = 0; i < slots.Length; i++)
        {
            var s = slots[i];
            var b = new UiButton();
            b.Left = s.X;
            b.Top = s.Y;
            b.Width = s.W;
            b.Height = s.H;
            b.Tag = i;
            // 台湾 DSWWeapon/Dress/Helmet 无 OnDirectPaint（由 DStateWinDirectPaint @2570-2593 统一画），
            // 其余 10 个绑 DSWLightDirectPaint @2776（居中绘制，个别槽 +1）
            if (i > 2) b.OnDirectPaint = PaintStateLight;
            b.OnMouseMove = (s2, x, y) =>
            {
                // 台湾 @3128-3136 `DSWWeaponMouseMove` 第一句 `if StatePage <> 0 then exit;`
                // ——属性页 / 经验页 / 魔法页鼠标移到槽位上**不**给 MouseStateItem 赋值，
                // 所以提示三行根本不出现（此时槽本身也只是「隐形热区」）。
                if (StatePage != 0) return;
                // DSWxxxMouseMove @3155：MouseStateItem := UseItems[U_xxx]（状态窗三行据此显示）
                int k = s2.Tag as int? ?? 0;
                if (Inv != null && k >= 0 && k < 13) Inv.MouseStateItem = Inv.UseItems[EquipU[k]];
            };
            b.OnButtonClick = (s2, x, y) => EquipClick(s2.Tag as int? ?? 0);
            _equip[i] = b;
            DStateWin.AddChild(b);
        }

        BuildMagicPageControls();
        BuildKeySelDlg();
    }

    /// <summary>
    /// 魔法页控件（@128/@153 声明、@1325-1341 运行时坐标）：
    ///   DStMag1..5 = (46, 59/96/134/171/208) 31×33，无底图（自绘 WMagIcon）
    ///   DStPageUp  = 帧 398 @ (213,113)、DStPageDown = 帧 396 @ (213,143)
    /// 显隐由 PageChanged @2940 控制，初始全隐藏。
    /// </summary>
    private void BuildMagicPageControls()
    {
        int[] tops = { 52 + 7, 52 + 44, 52 + 82, 52 + 119, 52 + 156 };
        for (int i = 0; i < 5; i++)
        {
            var b = new UiButton();
            b.Left = 38 + 8;
            b.Top = tops[i];
            b.Width = 31;
            b.Height = 33;
            b.Tag = i;
            b.Visible = false;
            b.OnDirectPaint = PaintStMag;                                    // @3183
            b.OnButtonClick = (s, x, y) => StMagClick(s.Tag as int? ?? 0);    // @3210
            DStMag[i] = b;
            DStateWin.AddChild(b);
        }

        DStPageUp.SetImgIndex(_prog, 398);
        DStPageUp.Left = 213;
        DStPageUp.Top = 113;
        DStPageUp.Visible = false;
        DStPageUp.OnDirectPaint = PaintMsgDlgButton;                          // DFM: DMsgDlgOkDirectPaint（常态/按下换帧）
        DStPageUp.OnButtonClick = (s, x, y) => StPageClick(true);             // @3242
        DStateWin.AddChild(DStPageUp);

        DStPageDown.SetImgIndex(_prog, 396);
        DStPageDown.Left = 213;
        DStPageDown.Top = 143;
        DStPageDown.Visible = false;
        DStPageDown.OnDirectPaint = PaintMsgDlgButton;                        // DFM: DMsgDlgOkDirectPaint（常态/按下换帧）
        DStPageDown.OnButtonClick = (s, x, y) => StPageClick(false);
        DStateWin.AddChild(DStPageDown);
    }

    /// <summary>
    /// 设置魔法快捷键对话框（台湾 FState.pas @1577-1615 Initialize 运行时定位，DFM 初始布局被整体覆盖）。
    /// 台湾原文：@1578-1582 底图 WProgUse[229] 按图尺寸居中；@1584-1585 DKsIcon(52,29)；
    /// @1586-1609 DKsF1..F8 = 帧 232..246 步 2 @ 34/66/98/130/171/203/235/267，Top=83；
    /// @1610-1612 DKsNone = 帧 230 @ 299,83；@1613-1615 DKsOk = 帧 62 @ 222,131。
    /// 坐标均为 DKeySelDlg 内本地坐标（SurfaceX/Y 累加祖先 Left/Top，见 UiControl @326-350）。
    /// </summary>
    private void BuildKeySelDlg()
    {
        DKeySelDlg.SetImgIndex(_prog, IMG_KEYDLG);                     // @1582
        DKeySelDlg.Left = (SCREEN_W - DKeySelDlg.Width) / 2;           // @1580
        DKeySelDlg.Top = (SCREEN_H - DKeySelDlg.Height) / 2;           // @1581
        DKeySelDlg.Floating = true;                                    // DFM Floating=TRUE
        DKeySelDlg.Visible = false;                                    // DFM Visible=FALSE（SetMagicKeyDlg 时才 TRUE）
        DKeySelDlg.OnDirectPaint = PaintKeySelDlg;                     // DFM OnDirectPaint=DKeySelDlgDirectPaint
        DBackground.AddChild(DKeySelDlg);

        DKsIcon.Left = 52;                                             // @1584（DFM 737,17 被覆盖）
        DKsIcon.Top = 29;                                              // @1585
        DKsIcon.OnDirectPaint = PaintDKsIcon;                          // DKsIconDirectPaint @4789
        DKeySelDlg.AddChild(DKsIcon);

        UiButton[] fs = { DKsF1, DKsF2, DKsF3, DKsF4, DKsF5, DKsF6, DKsF7, DKsF8 };
        int[] fLeft = { 34, 66, 98, 130, 171, 203, 235, 267 };
        for (int i = 0; i < 8; i++)
        {
            UiButton b = fs[i];
            b.SetImgIndex(_prog, IMG_KEYF1 + i * 2);                   // @1586..1607 232/234/236/238/240/242/244/246
            b.Left = fLeft[i];                                         // @1587..1608
            b.Top = 83;                                                // @1588..1609
            b.ClickSound = UiClickSound.csStone;                       // DFM ClickCount=csStone
            b.OnDirectPaint = PaintDKsF;                               // DFM OnDirectPaint=DKsF1DirectPaint
            b.OnButtonClick = DKsF1Click;                              // DFM OnClick=DKsF1Click
            DKeySelDlg.AddChild(b);
        }

        DKsNone.SetImgIndex(_prog, IMG_KEYNONE);                       // @1610
        DKsNone.Left = 299;                                            // @1611
        DKsNone.Top = 83;                                              // @1612
        DKsNone.ClickSound = UiClickSound.csStone;
        DKsNone.OnDirectPaint = PaintDKsF;
        DKsNone.OnButtonClick = DKsF1Click;
        DKeySelDlg.AddChild(DKsNone);

        DKsOk.SetImgIndex(_prog, IMG_KEYOK);                           // @1613
        DKsOk.Left = 222;                                              // @1614
        DKsOk.Top = 131;                                               // @1615
        DKsOk.ClickSound = UiClickSound.csStone;
        DKsOk.OnDirectPaint = PaintOnlyWhenDowned;                      // DFM: DccCloseDirectPaint @2475-2479 仅 Downed 画 FaceIndex
        DKsOk.OnButtonClick = DKsOkClick;                              // DFM OnClick=DKsOkClick
        DKeySelDlg.AddChild(DKsOk);
    }

    // ============================ 对外接口 ============================

    public void Draw(SpriteBatch sb, int screenW, int screenH, GdiFont font)
    {
        if (!Ready) return;

        // 画布尺寸自愈：Game1 每帧传入真实客户区尺寸。无论显式 SetScreen 因为时序问题
        // （构造期 800x600 覆盖、控件初始化晚于调用）有没有生效，都在这里对齐一次，
        // 避免「分辨率切对了、UI 仍按 800 排布」。
        // 以设备后缓冲为准：比 Game1 传参更硬，避免参数被别处覆盖成 800x600 后 UI 永远按旧尺寸排。
        int realW = _device.PresentationParameters.BackBufferWidth;
        int realH = _device.PresentationParameters.BackBufferHeight;
        if (realW >= 800 && realH >= 600 && (SCREEN_W != realW || SCREEN_H != realH))
            SetScreen(realW, realH);

        // 强制同步底部条位置：PaintBottom 里的底图用 (SCREEN_W-800)/2 作横向偏移，
        // 而它的子控件（4 功能钮 / 6 腰带格 / 7 底钮）跟的是 DBottom.Left，两者必须同一个值，
        // 否则底图和按钮会错开。别处在构造期或 Show 时把它写回 0，这里每帧覆盖一次。
        // 台湾 FState.pas@1437-1440：DBottom.Left := 0（贴左、宽度恒 800、不居中不缩放），
        // 而 PaintBottom 与它的子控件（4 功能钮 / 6 腰带格 / 7 底钮）都跟这个 Left 走，必须同一个值。
        // 上一版这里写的是 (SCREEN_W-800)/2（居中），把上一版的 Left=0 每帧又覆盖回去了 ——
        // 结果 1440 宽下底图与按钮整体右移 320px。
        DBottom.Left = 0;
        DBottom.Top = SCREEN_H - DBottom.Height;

        if (!_uiDumpDone)
        {
            _uiDumpDone = true;
            Dbg($"[Dump] DBottom L={DBottom.Left} T={DBottom.Top} W={DBottom.Width} H={DBottom.Height} vis={DBottom.Visible} bg={DBottom.Background} children={DBottom.DControls.Count} onPaint={(DBottom.OnDirectPaint != null)}");
            // 一次性诊断落盘：Dbg 的日志通道在此时机可能还没开，直接写文件才能拿到真值。
            try
            {
                System.IO.File.AppendAllText(@"E:\台湾小火炬\ui_diag.log",
                    $"[Dump] screenW_arg={screenW} screenH_arg={screenH} SCREEN_W={SCREEN_W} SCREEN_H={SCREEN_H} " +
                    $"DBottom L={DBottom.Left} T={DBottom.Top} W={DBottom.Width} H={DBottom.Height} " +
                    $"DBottom.sx0={DBottom.SurfaceX(0)} DBottom.sy0={DBottom.SurfaceY(0)}\r\n");
            }
            catch { }
            for (int i = 0; i < 7; i++)
                Dbg($"[Dump] bot{i} L={_dBot[i].Left} T={_dBot[i].Top} W={_dBot[i].Width} H={_dBot[i].Height} vis={_dBot[i].Visible} face={_dBot[i].FaceIndex} lib={(_dBot[i].WLib != null)} sx={_dBot[i].SurfaceX(_dBot[i].Left)} sy={_dBot[i].SurfaceY(_dBot[i].Top)} parentOk={(_dBot[i].DParent == DBottom)}");
            Dbg($"[Dump] Grp L={DGroupDlg.Left} T={DGroupDlg.Top} W={DGroupDlg.Width} H={DGroupDlg.Height} sx={DGroupDlg.SurfaceX(DGroupDlg.Left)} sy={DGroupDlg.SurfaceY(DGroupDlg.Top)} parent={DGroupDlg.DParent?.GetType().Name ?? "null"}");
            foreach (var c in DGroupDlg.DControls)
                Dbg($"[Dump]   grpchild L={c.Left} T={c.Top} W={c.Width} H={c.Height} face={c.FaceIndex} vis={c.Visible} sx={c.SurfaceX(c.Left)} sy={c.SurfaceY(c.Top)}");
            Dbg($"[Dump] Deal L={DDealDlg.Left} T={DDealDlg.Top} W={DDealDlg.Width} H={DDealDlg.Height} vis={DDealDlg.Visible} float={DDealDlg.Floating} sx={DDealDlg.SurfaceX(DDealDlg.Left)} sy={DDealDlg.SurfaceY(DDealDlg.Top)}");
            Dbg($"[Dump] DealR L={DDealRemoteDlg.Left} T={DDealRemoteDlg.Top} W={DDealRemoteDlg.Width} H={DDealRemoteDlg.Height} vis={DDealRemoteDlg.Visible} sx={DDealRemoteDlg.SurfaceX(DDealRemoteDlg.Left)} sy={DDealRemoteDlg.SurfaceY(DDealRemoteDlg.Top)}");
            Dbg($"[Dump] DDGrid L={DDGrid.Left} T={DDGrid.Top} W={DDGrid.Width} H={DDGrid.Height} cols={DDGrid.ColCount} rows={DDGrid.RowCount} cw={DDGrid.ColWidth} rh={DDGrid.RowHeight} sx={DDGrid.SurfaceX(DDGrid.Left)} sy={DDGrid.SurfaceY(DDGrid.Top)}");
            Dbg($"[Dump] DDealOk L={DDealOk.Left} T={DDealOk.Top} W={DDealOk.Width} H={DDealOk.Height} face={DDealOk.FaceIndex} | DDealClose L={DDealClose.Left} T={DDealClose.Top} W={DDealClose.Width} H={DDealClose.Height} | DDGold L={DDGold.Left} T={DDGold.Top} W={DDGold.Width} H={DDGold.Height}");
            Dbg($"[Dump] DDRGrid L={DDRGrid.Left} T={DDRGrid.Top} W={DDRGrid.Width} H={DDRGrid.Height} cols={DDRGrid.ColCount} rows={DDRGrid.RowCount} | DDRGold L={DDRGold.Left} T={DDRGold.Top} W={DDRGold.Width} H={DDRGold.Height}");
        }
        UiGlobal.Font = font;
        DBackground.DirectPaint(sb);
        // 台湾 DWinCtl @1117-1119：模态窗在所有孩子之后**再画一遍**，保证它压在最上层。
        // 行会编辑窗口开着的期间点后面的窗口不会改子序（输入已被 ModalWin 截走），
        // 但真 TextBox 是 Win32 子窗口，永远盖在游戏画面之上，这里补这一遍才与它一致。
        UiControl modal = ModalWin;
        if (modal != null) modal.DirectPaint(sb);
        PaintStateHintTopmost(sb);   // 提示三行必须在 13 槽之后，见方法注释
    }

    /// <summary>
    /// 状态窗物品提示三行（台湾 FState.pas @2730-2758）。
    /// 台湾这段写在 DStateWinDirectPaint 里、且画完 @2533-2625 的立绘与槽之后，
    /// 因此压在 DSWBujuk/Belt/Boots/Charm 这一排（Top=254, H=31 → 254..285）之上；
    /// 本地各槽是子控件、由 UiControl.DirectPaint 递归在父窗之后绘制，所以这里
    /// 只能在 DBackground.DirectPaint 全部结束后补一层，否则第一行会被那排图标盖住
    /// （表现为「重量」后面的数字看不见，其实是遮住而非丢字）。
    /// Font.Size := 8（全客户端唯一 8pt 处）；clYellow 名 + hcolor 属性（Dura=0 → clRed）；
    /// 行距 TextHeight('A')+2；d1 接在 TextWidth(iname) 之后。
    /// </summary>
    private void PaintStateHintTopmost(SpriteBatch sb)
    {
        if (Inv == null || DStateWin == null || !DStateWin.Visible) return;
        if (Inv.MouseStateItem == null || Inv.MouseStateItem.S.Empty) return;

        Inv.GetMouseItemInfo(Inv.MouseStateItem, _me, true,
                             out string iname, out string d1, out string d2, out string d3, out _);
        Color hcolor = Inv.MouseStateItem.Dura == 0 ? Red : Color.White;
        UiWindow w = DStateWin;
        int bx = w.SurfaceX(w.Left + 37);
        int by = w.SurfaceY(w.Top + 272);
        int lh = 13;   // 台湾 TextHeight('A')+2；与 DItemBag 三行 / DrawHint 行距统一成 13（用户要求两处间距一致）
        DrawTextAt8(sb, iname, bx, by, Yellow);
        DrawTextAt8(sb, d1, bx + (int)MeasureWidth8(iname), by, hcolor);
        DrawTextAt8(sb, d2, bx, by + lh, hcolor);
        DrawTextAt8(sb, d3, bx, by + lh * 2, hcolor);
    }

    /// <summary>注入 8pt（11px）字形（台湾 `Font.Size := 8` 段专用）</summary>
    public void AttachFont8(GdiFont font) { UiGlobal.Font8 = font; }

    /// <summary>
    /// 捕获控件是否还挂在当前控件树上。登录场景与游戏场景是**两棵独立的树**，
    /// 但 <see cref="UiGlobal.MouseCaptureControl"/> 是全局静态：进游戏后若仍指向
    /// 登录树的按钮，游戏树的 MouseUp 永远递归不到它，捕获永不释放 ——
    /// 而 TDControl.MouseDown 里 `capture = Self` 会无条件返回 TRUE，
    /// 结果就是**全屏任意点击都被那个孤儿控件吞掉**（人物不能走动）。
    /// 台湾 ClearAll/场景切换时控件一起销毁，捕获随之作废，这里补等价语义。
    /// </summary>
    private static bool InTree(UiControl c, UiControl root)
    {
        for (int guard = 0; c != null && guard < 64; guard++)
        {
            if (c == root) return true;
            c = c.DParent;
        }
        return false;
    }

    /// <summary>捕获控件已脱离本树则立即释放，返回是否释放过</summary>
    public bool DropOrphanCapture()
    {
        UiControl cap = UiGlobal.MouseCaptureControl;
        if (cap == null) return false;
        if (InTree(cap, DBackground)) return false;
        UiGlobal.ReleaseDCapture();
        return true;
    }

    /// <summary>
    /// 台湾 DWinCtl 的模态语义（@921-1119）：只要 <c>ModalDWindow</c> 可见，全部鼠标/键盘消息
    /// 都只派给它（坐标用 <c>LocalX/LocalY</c> 换算），其余控件收不到；绘制时它在最后再画一遍。
    /// 少了这段，点行会窗口会把 <c>DGuildEditNotice</c> 挤到后面（ChangeChildOrder），
    /// 而真 TextBox 是 Win32 子窗口永远在最上面 → 编辑框浮在别人上面。
    /// </summary>
    private UiControl ModalWin
    {
        get
        {
            UiControl m = UiGlobal.ModalDWindow;
            return (m != null && m.Visible) ? m : null;
        }
    }

    /// <summary>是否有模态窗占着输入（供 Game1 在弹框期间收起聊天输入框）</summary>
    public bool HasModalWindow => Ready && ModalWin != null;

    /// <summary>台湾 ClMain `_DXDrawMouseDown` @2469：返回 true 表示控件已吞掉，不再走地图</summary>
    public bool MouseDown(int x, int y)
    {
        if (!Ready) return false;
        UiControl modal = ModalWin;
        if (modal != null) { modal.MouseDown(modal.LocalX(x), modal.LocalY(y)); return true; }   // @1008-1014 Result := TRUE
        // Memo 是 TMemo：点哪里光标就跳到哪（此前只有键盘路径，光标永远停在第一位）
        if (MemoActive && MemoClickToCaret(x, y)) return true;
        DropOrphanCapture();      // @2469 之前：孤儿捕获会无条件吞掉一切点击
        bool hit = DBackground.MouseDown(x, y);
        // 拖动物品时点背景：@1888-1890 置 WantReturn，Click 才吞；这里同步吞掉，
        // 否则 Game1 会把重心算到地图上，人物一边拖着物品一边走
        return hit || (Inv != null && Inv.ItemMoving);
    }

    /// <summary>台湾 ClMain DXDraw1MouseUp @2639</summary>
    public bool MouseUp(int x, int y)
    {
        if (!Ready) return false;
        UiControl modal = ModalWin;
        if (modal != null) { modal.MouseUp(modal.LocalX(x), modal.LocalY(y)); return true; }      // @1035-1037
        bool hit = DBackground.MouseUp(x, y);
        DropOrphanCapture();      // 抬起后兜底：不留孤儿捕获
        return hit;
    }

    /// <summary>鼠标移动（每帧调用；Up/Down 之间靠 MouseCaptureControl 维持拖动态）</summary>
    public bool MouseMove(int x, int y)
    {
        if (!Ready) return false;
        UiControl modal = ModalWin;
        if (modal != null) { modal.MouseMove(modal.LocalX(x), modal.LocalY(y)); return true; }    // @981-983
        return DBackground.MouseMove(x, y);
    }

    /// <summary>台湾 ClMain DXDraw1Click @2648（VCL OnClick：按下与抬起落在同一控件内）</summary>
    public bool Click(int x, int y)
    {
        if (!Ready) return false;
        UiControl modal = ModalWin;
        if (modal != null) { modal.Click(modal.LocalX(x), modal.LocalY(y)); return true; }        // @1087-1089
        return DBackground.Click(x, y);
    }

    /// <summary>台湾 VCL 双击（DXDraw1DblClick）：两次点击同位置且间隔 &lt; GetDoubleClickTime</summary>
    public bool DblClick(int x, int y)
    {
        if (!Ready) return false;
        UiControl modal = ModalWin;
        if (modal != null) { modal.DblClick(modal.LocalX(x), modal.LocalY(y)); return true; }     // @1061-1063
        return DBackground.DblClick(x, y);
    }

    public void ToggleStateWin() => DStateWin.SetVisible(!DStateWin.Visible);
    public void ToggleBag() => DItemBag.SetVisible(!DItemBag.Visible);

    // ============================ 绘制回调（各 *_DirectPaint 的直译）============================

    /// <summary>
    /// DPrevStateDirectPaint @2926-2938（DCloseState / DNextState 共用）：
    /// **只在 Downed 时绘制自身帧**，平时图案由底图（370/3/1）自带。
    /// </summary>
    private void PaintOnlyWhenDowned(UiControl sender, SpriteBatch sb)
    {
        if (sender is not UiButton btn || !btn.Downed) return;
        var f = sender as UiButton;
        if (f.WLib == null || f.FaceIndex < 0 || f.FaceIndex >= f.WLib.ImageCount) return;
        Texture2D t = f.WLib.GetTexture(_device, f.FaceIndex);
        if (t != null) sb.Draw(t, new Vector2(f.SurfaceX(f.Left), f.SurfaceY(f.Top)), Color.White);
    }

    /// <summary>
    /// 【已废弃，保留定义以记录来龙去脉】上一轮为解决「按钮不显示」而加的「常态也画 FaceIndex」。
    /// 本轮按台湾原文回退：这类按钮（DMyState/DPrevState/DCloseBag/DRepairItem/DccClose 家族）
    /// 的 <c>FaceIndex</c> 帧本身就是**按下态**图，平时必须靠背板自带图案顶着。
    /// 常显 FaceIndex 会让按钮一进游戏就是按下态、按下反而无变化 —— 正是本轮要修的病。
    /// 正确的常态/按下实现见 <see cref="PaintOnlyWhenDowned"/> 与 <see cref="PaintMsgDlgButton"/>。
    /// 背板确实自带这些图案（已实测 Prguse 帧 1/370/384/385 对应位置均有按钮花纹）。
    /// </summary>
    private void PaintButtonAlways(UiControl sender, SpriteBatch sb)
    {
        if (sender is not UiButton b || b.WLib == null) return;
        if (b.FaceIndex < 0 || b.FaceIndex >= b.WLib.ImageCount) return;
        Texture2D t = b.WLib.GetTexture(_device, b.FaceIndex);
        if (t != null) sb.Draw(t, new Vector2(b.SurfaceX(b.Left), b.SurfaceY(b.Top)), Color.White);
    }

    /// <summary>
    /// DBotGroupDirectPaint @3427-3442：未按下画 FaceIndex，按下画 **FaceIndex+1**。
    /// （这是台湾唯一"基类不换帧、由控件自己换帧"的按下态实现）
    /// </summary>
    private static bool _uiDumpDone;

    /// <summary>调试输出：写 %TEMP%\mir_dbg.log（绝对路径，避开 BaseDirectory 的不确定性）</summary>
    private static readonly string DbgPath =
        @"E:\台湾小火炬\GameOfMir_C#\Client\MirClient\mir_dbg.log";

    private static void Dbg(string msg)
    {
        try { System.IO.File.AppendAllText(DbgPath, $"[{DateTime.Now:HH:mm:ss}] {msg}\r\n"); }
        catch (Exception ex)
        {
            try { System.IO.File.AppendAllText(DbgPath + ".err", $"[{DateTime.Now:HH:mm:ss}] {ex.GetType().Name}: {ex.Message}\r\n"); } catch { }
        }
    }

    private void PaintBotGroup(UiControl sender, SpriteBatch sb)
    {
        if (sender is not UiButton b || b.WLib == null) return;
        int idx = b.FaceIndex + (b.Downed ? 1 : 0);
        if (idx < 0 || idx >= b.WLib.ImageCount) idx = b.FaceIndex;
        Texture2D t = b.WLib.GetTexture(_device, idx);
        if (t != null) sb.Draw(t, new Vector2(b.SurfaceX(b.Left), b.SurfaceY(b.Top)), Color.White);
    }

    // ---------- DBotPlusAbil 闪烁（台湾 FState.pas @3447-3472 逐字）----------
    //   if not d.Downed then begin
    //      if (BlinkCount mod 2 = 0) and (not DAdjustAbility.Visible) then dd := Images[FaceIndex]
    //      else dd := Images[FaceIndex + 2];
    //   end else dd := Images[FaceIndex+1];
    //   if GetTickCount - BlinkTime >= 500 then begin BlinkTime := GetTickCount;
    //      Inc(BlinkCount); if BlinkCount >= 10 then BlinkCount := 0; end;
    // 语义：窗关着时 500ms 在常态(140)/高亮(142) 之间交替；窗开着时恒画 142；按下恒 141。
    private int _blinkCount;        // FState @495 BlinkCount: integer; //0..9
    private int _blinkTime;         // FState @494 BlinkTime（GetTickCount 口径）

    private void PaintBotPlusAbil(UiControl sender, SpriteBatch sb)
    {
        if (sender is not UiButton b || b.WLib == null) return;

        int idx;
        if (!b.Downed)
        {
            bool baseFrame = (_blinkCount % 2 == 0) && !DAdjustAbility.Visible;
            idx = baseFrame ? b.FaceIndex : b.FaceIndex + 2;
        }
        else
        {
            idx = b.FaceIndex + 1;
        }
        if (idx < 0 || idx >= b.WLib.ImageCount) idx = b.FaceIndex;

        Texture2D t = b.WLib.GetTexture(_device, idx);
        if (t != null) sb.Draw(t, new Vector2(b.SurfaceX(b.Left), b.SurfaceY(b.Top)), Color.White);

        // @3466-3470 计时推进（写在 DirectPaint 里，台湾原样）
        int now = Environment.TickCount;
        if (now - _blinkTime >= 500)
        {
            _blinkTime = now;
            _blinkCount++;
            if (_blinkCount >= 10) _blinkCount = 0;
        }
    }

    /// <summary>DGoldDirectPaint @5909-5920：无条件画金币图标</summary>
    private void PaintGold(UiControl sender, SpriteBatch sb)
    {
        if (_me == null) return;
        DrawImg(sb, IMG_GOLD, sender.SurfaceX(sender.Left), sender.SurfaceY(sender.Top));
    }

    /// <summary>DRepairItemDirectPaint @3962-3972：只在 Downed 时画，且坐标被写死为 (254,183)</summary>
    private void PaintRepairItem(UiControl sender, SpriteBatch sb)
    {
        if (sender is not UiButton b || !b.Downed) return;   // @3969 if DRepairItem.Downed and ...
        DrawImg(sb, IMG_REPAIR, b.SurfaceX(254), b.SurfaceY(183));
    }

    /// <summary>
    /// DBelt1DirectPaint @3507-3524：槽无底图；有物品画 WBagItem.Images[Looks] 居中；
    /// PomiTextOut(Left+13, Top+19, idx+1) **无条件**画序号。
    /// </summary>
    private void PaintBelt(UiControl sender, SpriteBatch sb)
    {
        int idx = sender.Tag as int? ?? 0;
        if (idx < 0 || idx > 5) return;
        // @3509-3521：有物品 → WBagItem.Images[Looks] 居中（无 ±1），否则空
        if (Inv != null && _bagItem != null)
        {
            ClientItem it = Inv.ItemArr[idx];
            if (!it.S.Empty) DrawLibCentered(sb, _bagItem, it.S.Looks, sender, 0);
        }
        // @3523：无条件画序号
        DrawPomiText(sb, sender.SurfaceX(sender.Left + 13), sender.SurfaceY(sender.Top + 19), (idx + 1).ToString());
    }

    /// <summary>
    /// DBottomDirectPaint @3264-3389：
    /// ① 整图 @(Left,Top)（被后两句完全覆盖，属遗留，照原文保留一次绘制不会产生可见差异）
    /// ② rc(0,0,右,120) 画在 btop，混色 TRUE
    /// ③ rc(0,120,右,251) 画在 btop+120，**非混色 FALSE**
    /// ④ HP/MP 血条、等级、经验/负重条
    /// （昼夜图标/饥饿图标/聊天行文字依赖 DayBright/MyHungryState/ChatStrs，本地未接，留空）
    /// </summary>
    private void PaintBottom(UiControl sender, SpriteBatch sb)
    {
        // 底图和它自己的子控件必须同源：子控件（技能钮/腰带/底钮/球）跟的是 DBottom.Top，
        // 这里若另用 SCREEN_H - FrameH(IMG_BOTTOM) 求值，一旦 FrameH 与 DBottom.Height 不等，
        // 底图内容就整体相对按钮错位（表现为 Lv/Exp/Wt 三行与右侧圆钮不对齐）。
        int btop = sender.SurfaceY(sender.Top);
        // UiControl.DirectPaint 是直接调 OnDirectPaint(this, sb)，没有 SpriteBatch transform，
        // 所以本方法里的 Rectangle(0, ...) 是屏幕绝对坐标：底图必须自己加这个偏移；
        // 而子控件走 SurfaceX(Left) 累加，跟的是 DBottom.Left —— 两者取值必须一致。
        int xo = 0;   // 台湾 FState.pas@1437-1440 `DBottom.Left := 0`；@3338-3363 的等级/经验/负重
                      // 都是 DScreen 绝对坐标（660/666），底图本身也不缩放不居中 —— 横向偏移恒 0。
        WilFrame f = _prog.GetFrame(IMG_BOTTOM);
        Texture2D t = _prog.GetTexture(_device, IMG_BOTTOM);
        if (t != null)
        {
            int split = System.Math.Min(120, f.Height);
            sb.Draw(t, new Rectangle(xo, btop, f.Width, split), new Rectangle(0, 0, f.Width, split), Color.White);
            if (f.Height > split)
                sb.Draw(t, new Rectangle(xo, btop + split, f.Width, f.Height - split),
                        new Rectangle(0, split, f.Width, f.Height - split), Color.White);
        }

        // ④ 昼夜图标（台湾 FState.pas @3292-3301）
        //    //矫埃(货寒,撤,历翅,广)
        //    case DayBright of
        //       0: d := FrmMain.WProgUse.Images[15];  //货寒 SUNRAISE
        //       1: d := FrmMain.WProgUse.Images[12];  //撤   DAY
        //       2: d := FrmMain.WProgUse.Images[13];  //历翅 SUNSET
        //       3: d := FrmMain.WProgUse.Images[14];  //广   NIGHT
        //    end;
        //    if d <> nil then dsurface.Draw (748, 79+DBottom.Top, d.ClientRect, d, FALSE);
        // 末参 FALSE = 不透明拷贝：四帧 32×54 自带黑底（原版截图该处是圆形凹槽内的纯黑）。
        // 本地 WilLibrary.CreateTexture 把调色板索引 0 当透明（见 ## 四十五 的历史教训），
        // 所以要先铺一块 32×54 纯黑再把图标叠上去，才等价台湾的不透明绘制。
        int dayImg = -1;
        switch (UiGlobal.DayBright)
        {
            case 0: dayImg = 15; break;   // 货寒 SUNRAISE
            case 1: dayImg = 12; break;   // 撤   DAY
            case 2: dayImg = 13; break;   // 历翅 SUNSET
            case 3: dayImg = 14; break;   // 广   NIGHT
        }
        if (dayImg >= 0)
        {
            WilFrame df = _prog.GetFrame(dayImg);
            int dx = 748 + xo, dy = 79 + btop;
            sb.Draw(_px, new Rectangle(dx, dy, df.Width, df.Height), Color.Black);
            DrawImg(sb, dayImg, dx, dy);
        }

        if (_me == null) return;

        // HP/MP 血球（台湾 FState.pas@3303-3336 DBottomDirectPaint，必须按实际 HP/MP 裁顶部）
        //   武士(Job=0)且 Level<26 → 帧 5 底槽 + 帧 6 血条，落点 (38, btop+90)
        //   其余职业/26级以上   → 帧 4 左右两条合一图，落点 (40, btop+91)
        // 原文都是 Draw(dstX, btopY+rc.Top, rc, d, FALSE)：rc.Top 按 (Bottom/Max - 缺额) 算出，
        // 相当于「从液面处开始画剩下的部分」，所以这里是裁剪源矩形 y=top/height=H-top。
        if (_me.MaxHp > 0 && _me.MaxMp > 0)
        {
            if (_me.Job == 0 && _me.Level < 26)
            {
                Texture2D t5 = _prog.GetTexture(_device, 5);
                WilFrame f5 = _prog.GetFrame(5);
                if (t5 != null)
                {
                    int w5 = f5.Width - 2;
                    sb.Draw(t5, new Rectangle(38 + xo, btop + 90, w5, f5.Height),
                                new Rectangle(0, 0, w5, f5.Height), Color.White);
                }
                Texture2D t6 = _prog.GetTexture(_device, 6);
                WilFrame f6 = _prog.GetFrame(6);
                if (t6 != null)
                {
                    int w6 = f6.Width - 2;
                    int top6 = (int)System.Math.Round(f6.Height / (double)_me.MaxHp * (_me.MaxHp - _me.Hp));
                    int h6 = f6.Height - top6;
                    if (h6 > 0)
                        sb.Draw(t6, new Rectangle(38 + xo, btop + 90 + top6, w6, h6),
                                    new Rectangle(0, top6, w6, h6), Color.White);
                }
            }
            else
            {
                Texture2D t4 = _prog.GetTexture(_device, 4);
                WilFrame f4 = _prog.GetFrame(4);
                if (t4 != null)
                {
                    int w4 = f4.Width, h4 = f4.Height;
                    // 左半 = HP：rc.Right := Right div 2 - 1
                    int hpHalfW = (w4 >> 1) - 1;
                    int topHp = (int)System.Math.Round(h4 / (double)_me.MaxHp * (_me.MaxHp - _me.Hp));
                    int hHp = h4 - topHp;
                    if (hHp > 0 && hpHalfW > 0)
                        sb.Draw(t4, new Rectangle(40 + xo, btop + 91 + topHp, hpHalfW, hHp),
                                    new Rectangle(0, topHp, hpHalfW, hHp), Color.White);
                    // 右半 = MP：rc.Left := Right div 2 + 1; rc.Right := Right - 1
                    int mpLeft = (w4 >> 1) + 1;
                    int mpW = w4 - 1 - mpLeft;
                    int topMp = (int)System.Math.Round(h4 / (double)_me.MaxMp * (_me.MaxMp - _me.Mp));
                    int hMp = h4 - topMp;
                    if (hMp > 0 && mpW > 0)
                        sb.Draw(t4, new Rectangle(40 + xo + mpLeft, btop + 91 + topMp, mpW, hMp),
                                    new Rectangle(mpLeft, topMp, mpW, hMp), Color.White);
                }
            }
        }
        // 等级（@3340 PomiTextOut(dsurface, 660, 496, IntToStr(Level)) —— 数字位图）
        DrawPomiText(sb, 660 + xo, btop + 147, _me.Level.ToString());

        // 经验条 / 负重条（帧 7 @ 666,527 与 666,560，按比例裁剪右边界）
        Texture2D bar = _prog.GetTexture(_device, 7);
        if (bar != null)
        {
            int barW = bar.Width, barH = bar.Height;
            float rExp = _me.Exp > 0 && _me.MaxExp > 0 ? (float)(_me.MaxExp / _me.Exp) : 0f;
            int wExp = rExp > 0 ? (int)System.Math.Round(barW / rExp) : 0;
            if (wExp > 0) sb.Draw(bar, new Rectangle(666 + xo, btop + 178, wExp, barH), new Rectangle(0, 0, wExp, barH), Color.White);

            float rW = _me.Weight > 0 && _me.MaxWeight > 0 ? (float)_me.MaxWeight / _me.Weight : 0;
            int wW = rW > 0 ? (int)System.Math.Round(barW / rW) : 0;
            if (wW > 0) sb.Draw(bar, new Rectangle(666 + xo, btop + 211, wW, barH), new Rectangle(0, 0, wW, barH), Color.White);
        }

        // 聊天行文字（台湾 @3374-3384：sx=208, sy=SCREENHEIGHT-130，行距 12，ChatBoardTop 起 VIEWCHATLINE=9 行）
        OnPaintChat?.Invoke(sb);
    }

    /// <summary>
    /// DStateWinDirectPaint @2533-2774：底图 370 → 按 StatePage 分支 → 装备名/人物名。
    /// </summary>
    private void PaintStateWin(UiControl sender, SpriteBatch sb)
    {
        if (_me == null) return;
        UiWindow w = DStateWin;
        DrawImg(sb, IMG_STATEWIN, w.SurfaceX(w.Left), w.SurfaceY(w.Top));

        switch (StatePage)
        {
            case 0: PaintStatePage0(sb); break;
            case 1: PaintStatePage1(sb); break;
            case 2: PaintStatePage2(sb); break;
            case 3: PaintStatePage3(sb); break;
        }

        // ---- 物品提示三行已挪到 PaintStateHintTopmost（必须在 13 个槽控件之后画，
        //      否则被 DSWBujuk/Belt/Boots/Charm 这一排图标压住，台湾 @2730-2758 是最上层） ----

        // 人物名（@2761-2765）：Font.Color := Myself.NameColor，
        // TextOut(Left+122-TextWidth(CharName) div 2, Top+23, Myself.UserName)
        string uname = string.IsNullOrEmpty(_me.UserName) ? _me.Name : _me.UserName;
        if (!string.IsNullOrEmpty(uname))
        {
            // 台 FState.pas@2764：TextOut(SurfaceX(Left+122 - TextWidth(FrmMain.CharName) div 2),
            //                        SurfaceY(Top+23), FrmMain.CharName)
            // 量宽度和输出的**必须是同一个字符串**。原先量 _me.Name、输出 uname（优先 UserName），
            // 两个字符串不等长 → 名字偏左，不居中。
            int tx = w.SurfaceX(w.Left + 122) - (int)(MeasureWidth(uname) / 2);
            DrawTextAt(sb, uname, tx, w.SurfaceY(w.Top + 23), ColorOf(_me.NameColor));
        }
        // 行会名（@2766-2770，仅 StatePage=0）：台湾画的是 TFrmMain.GuildName/GuildRankName（ClMain.pas@388-389），
        // 由 SM_CHANGEGUILDNAME（@5169 → @6300-6301）赋值；不是角色描述里的字段。
        if (StatePage == 0 && !string.IsNullOrEmpty(GuildName))
        {
            string guild = GuildName + " " + GuildRankName;
            DrawTextAt(sb, guild, w.SurfaceX(w.Left + 45), w.SurfaceY(w.Top + 55), Silver);
        }
    }

    /// <summary>人物页 @2551-2593：立绘 + 头发（GetCachedImage 带锚点）；穿/戴/武器图需 UseItems</summary>
    private void PaintStatePage0(SpriteBatch sb)
    {
        UiWindow w = DStateWin;
        int pgidx = _me.Sex == 1 ? IMG_PORTRAIT_F : IMG_PORTRAIT_M;
        int bbx = w.Left + 38;
        int bby = w.Top + 52;
        DrawImg(sb, pgidx, w.SurfaceX(bbx), w.SurfaceY(bby));

        bbx -= 7;
        bby += 44;
        int hair = (_me.Sex == 1 ? IMG_HAIR_BASE_F : IMG_HAIR_BASE_M) + _me.Hair / 2;
        if (hair > 0) DrawAnchored(sb, hair, w.SurfaceX(bbx), w.SurfaceY(bby));

        // 衣服 / 武器 / 头盔（@2570-2593）：三处都在 bbx/bby 已 `-7 / +44` **之后**，
        // 统一 WStateItem.GetCachedImage(Looks, ax, ay) → 画在 (bbx+ax, bby+ay)
        if (Inv != null && _stateItem != null)
        {
            DrawStateItem(sb, Inventory.U_DRESS, w.SurfaceX(bbx), w.SurfaceY(bby));
            DrawStateItem(sb, Inventory.U_WEAPON, w.SurfaceX(bbx), w.SurfaceY(bby));
            DrawStateItem(sb, Inventory.U_HELMET, w.SurfaceX(bbx), w.SurfaceY(bby));
        }
    }

    /// <summary>属性页 @2595-2610：(Left+112, Top+99)，7 行 × 20px</summary>
    private void PaintStatePage1(SpriteBatch sb)
    {
        UiWindow w = DStateWin;
        int l = w.SurfaceX(w.Left + 112);
        int m = w.SurfaceY(w.Top + 99);
        DrawTextAt(sb, $"{_me.AcLow}-{_me.AcHigh}", l, m + 0, Color.White);
        DrawTextAt(sb, $"{_me.MacLow}-{_me.MacHigh}", l, m + 20, Color.White);
        DrawTextAt(sb, $"{_me.DcLow}-{_me.DcHigh}", l, m + 40, Color.White);
        DrawTextAt(sb, $"{_me.McLow}-{_me.McHigh}", l, m + 60, Color.White);
        DrawTextAt(sb, $"{_me.ScLow}-{_me.ScHigh}", l, m + 80, Color.White);
        DrawTextAt(sb, $"{_me.Hp}/{_me.MaxHp}", l, m + 100, Color.White);
        DrawTextAt(sb, $"{_me.Mp}/{_me.MaxMp}", l, m + 120, Color.White);
    }

    /// <summary>详细属性页 @2611-2670：底图 382 @(Left+38,Top+52)，文字 (Left+58, Top+62)，行距 14</summary>
    private void PaintStatePage2(SpriteBatch sb)
    {
        UiWindow w = DStateWin;
        DrawImg(sb, IMG_ABILPAGE, w.SurfaceX(w.Left + 38), w.SurfaceY(w.Top + 52));

        int bbx = w.SurfaceX(w.Left + 58);
        int bby = w.SurfaceY(w.Top + 62);
        int mmx = bbx + 85;
        Color silver = new Color(192, 192, 192);
        Color red = new Color(255, 0, 0);

        DrawTextAt(sb, "经验值", bbx, bby, silver);
        double pct = _me.MaxExp > 0 ? _me.Exp / _me.MaxExp * 100.0 : 0;
        DrawTextAt(sb, $"{pct:F2}%", mmx, bby, silver);

        DrawTextAt(sb, "背包负重", bbx, bby + 14, silver);
        DrawTextAt(sb, $"{_me.Weight}/{_me.MaxWeight}", mmx, bby + 14, _me.Weight > _me.MaxWeight ? red : silver);

        DrawTextAt(sb, "负重量", bbx, bby + 28, silver);
        DrawTextAt(sb, $"{_me.WearWeight}/{_me.MaxWearWeight}", mmx, bby + 28,
                   _me.WearWeight > _me.MaxWearWeight ? red : silver);

        DrawTextAt(sb, "腕力", bbx, bby + 42, silver);
        DrawTextAt(sb, $"{_me.HandWeight}/{_me.MaxHandWeight}", mmx, bby + 42,
                   _me.HandWeight > _me.MaxHandWeight ? red : silver);

        DrawTextAt(sb, "准确度", bbx, bby + 56, silver);
        DrawTextAt(sb, $"{_me.HitPoint}", mmx, bby + 56, silver);

        DrawTextAt(sb, "敏捷度", bbx, bby + 70, silver);
        DrawTextAt(sb, $"{_me.SpeedPoint}", mmx, bby + 70, silver);

        DrawTextAt(sb, "魔法防御", bbx, bby + 84, silver);
        DrawTextAt(sb, $"+{_me.AntiMagic * 10}%", mmx, bby + 84, silver);

        DrawTextAt(sb, "中毒防御", bbx, bby + 98, silver);
        DrawTextAt(sb, $"+{_me.AntiPoison * 10}%", mmx, bby + 98, silver);

        DrawTextAt(sb, "中毒恢复", bbx, bby + 112, silver);
        DrawTextAt(sb, $"+{_me.PoisonRecover * 10}%", mmx, bby + 112, silver);

        DrawTextAt(sb, "体力恢复", bbx, bby + 126, silver);
        DrawTextAt(sb, $"+{_me.HealthRecover * 10}%", mmx, bby + 126, silver);

        DrawTextAt(sb, "魔法恢复", bbx, bby + 140, silver);
        DrawTextAt(sb, $"+{_me.SpellRecover * 10}%", mmx, bby + 140, silver);
    }

    /// <summary>
    /// 魔法页 @2671-2728：底图 383 @(Left+38,Top+52)；magtop=MagicPage*5；
    /// 每行 m=(i-magtop)：键位图标 Prguse[248+key-'1'] @(bbx+145, bby+8+m*37)、
    /// 槽装饰 Prguse[112] @(bbx+48, bby+8+15+m*37) 与 Prguse[111] @(bbx+48+26, 同 y)、
    /// clSilver 三行：名 @(bbx+48)、等级 @(+16, +15)、CurTrain/MaxTrain @(+46, +15)（trainlv=3 画 '-'）。
    /// 图标本体由 DStMag 控件（@3183）画。
    /// </summary>
    private void PaintStatePage3(SpriteBatch sb)
    {
        UiWindow w = DStateWin;
        DrawImg(sb, IMG_MAGICPAGE, w.SurfaceX(w.Left + 38), w.SurfaceY(w.Top + 52));
        if (Inv == null) return;

        magtop = MagicPage * 5;                     // @2679（全局字段，DStMag1Click/DStateWinClick 用）
        int magline = System.Math.Min(MagicPage * 5 + 5, Inv.MagicList.Count);
        for (int i = magtop; i < magline; i++)
        {
            int m = i - magtop;
            MagicInfo pm = Inv.MagicList[i];
            int lv = pm.Level;
            if (lv < 0 || lv > 3) { lv = 0; pm.Level = 0; }   // @2718-2722 越界按 0 并回写

            int bbx = w.Left + 38;
            int bby = w.Top + 52;

            int k = (int)pm.Key;                              // byte(pm.Key) ∈ '1'..'8'
            if (k >= (int)'1' && k <= (int)'8')
                DrawImg(sb, 248 + (k - (int)'1'), w.SurfaceX(bbx + 145), w.SurfaceY(bby + 8 + m * 37));

            DrawImg(sb, 112, w.SurfaceX(bbx + 48), w.SurfaceY(bby + 8 + 15 + m * 37));
            DrawImg(sb, 111, w.SurfaceX(bbx + 48 + 26), w.SurfaceY(bby + 8 + 15 + m * 37));

            int y0 = w.SurfaceY(bby + 8 + m * 37);
            DrawTextAt(sb, pm.MagicName, w.SurfaceX(bbx + 48), y0, Silver);
            DrawTextAt(sb, lv.ToString(), w.SurfaceX(bbx + 48 + 16), y0 + 15, Silver);
            // @2720-2724：MaxTrain[trainlv] > 0 才画这一格；trainlv=3（练满）画 '-'，
            // 否则 CurTrain/MaxTrain。MaxTrain 为 0 表示该等级不该有训练进度，整段跳过。
            if (lv >= 0 && lv < pm.MaxTrain.Length && pm.MaxTrain[lv] > 0)
            {
                string train = lv == 3 ? "-" : pm.CurTrain + "/" + pm.MaxTrain[lv];
                DrawTextAt(sb, train, w.SurfaceX(bbx + 48 + 46), y0 + 15, Silver);
            }
        }
    }

    /// <summary>DItemBagDirectPaint @3918-3951：底图 + 金币数字(@Left+64,Top+185) + 物品名三行(@Left+70,Top+215)</summary>
    private void PaintItemBag(UiControl sender, SpriteBatch sb)
    {
        if (_me == null) return;
        UiWindow w = DItemBag;
        DrawImg(sb, IMG_ITEMBAG, w.SurfaceX(w.Left), w.SurfaceY(w.Top));
        DrawTextAt(sb, GetGoldStr(_me.Gold), w.SurfaceX(w.Left + 64), w.SurfaceY(w.Top + 185), Color.White);
        // @3927-3948：三行物品提示（d0 clYellow / d1 clWhite / d2 clWhite 第二行 / d3 clRed 第三行）
        if (Inv != null && Inv.MouseItem != null && !Inv.MouseItem.S.Empty)
        {
            // @3932 GetMouseItemInfo(d0,d1,d2,d3,...) 输出四段：
            //   d0=iname 物品名、d1=line1、d2=line2、d3=line3。
            // @3937-3946 的排版是：clYellow 画 d0，再在 TextWidth(d0) 之后接 d1（同一行）；
            // 换行画 d2；再换行画 d3（not useable 时整段 clRed）。
            // 早前误把第一段 out 丢掉、用 line1 顶到物品名的位置，导致
            // 物品名消失、属性被挤成「黄色=重量持久力，白色=攻击附魔」同一行、第三行缺失。
            Inv.GetMouseItemInfo(Inv.MouseItem, _me, false,
                                 out string iname, out string l1, out string l2, out string l3, out bool useable);
            if (!string.IsNullOrEmpty(iname))
            {
                int n = (int)MeasureWidth(iname);
                int bx = w.SurfaceX(w.Left + 70);
                int by = w.SurfaceY(w.Top + 215);
                // 台湾 DItemBagDirectPaint@3943/@3946 原文是**硬编码**的数字，与字号无关：
                //   TextOut (..., SurfaceY(Top+215+14), d2);
                //   TextOut (..., SurfaceY(Top+215+14*2), d3);
                // 即行距 14、第三行 28。此前为了和状态窗「看起来一致」压成 13，
                // 但台湾那两处本来就不是一个值（状态窗 8pt / 13，背包 9pt / 14），照原文各归各位。
                const int lh = 14;
                DrawTextAt(sb, iname, bx, by, Yellow);                             // @3939-3940 d0 clYellow
                DrawTextAt(sb, l1, bx + n, by, Color.White);                       // @3941-3942 d1 接排
                DrawTextAt(sb, l2, bx, by + lh, Color.White);                      // @3943 d2
                DrawTextAt(sb, l3, bx, by + lh * 2, useable ? Color.White : Red);  // @3944-3946 d3
            }
        }
    }

    // ============================ 工具 ============================

    /// <summary>台湾 ClFunc.pas @96-113 GetGoldStr：从右往左每 3 位插逗号</summary>
    public static string GetGoldStr(int gold)
    {
        string str = gold.ToString();
        int n = 0;
        string result = "";
        for (int i = str.Length - 1; i >= 0; i--)
        {
            if (n == 3) { result = str[i] + "," + result; n = 1; }
            else { result = str[i] + result; n++; }
        }
        return result;
    }

    private void DrawImg(SpriteBatch sb, int idx, int x, int y)
    {
        if (_prog == null || idx < 0 || idx >= _prog.ImageCount) return;
        Texture2D t = _prog.GetTexture(_device, idx);
        if (t != null) sb.Draw(t, new Vector2(x, y), Color.White);
    }

    /// <summary>台湾 GetCachedImage 返回 ax/ay，绘制在 (x+ax, y+ay)</summary>
    private void DrawAnchored(SpriteBatch sb, int idx, int x, int y)
    {
        if (_prog == null || idx < 0 || idx >= _prog.ImageCount) return;
        WilFrame f = _prog.GetFrame(idx);
        Texture2D t = _prog.GetTexture(_device, idx);
        if (t != null) sb.Draw(t, new Vector2(x + f.Px, y + f.Py), Color.White);
    }

    private void DrawTextAt(SpriteBatch sb, string text, int x, int y, Color color)
    {
        if (UiGlobal.Font == null || string.IsNullOrEmpty(text)) return;
        // 台湾文本里用 #7(0x07) 一类 C0 控制字符当项目符号标记，台湾位图字体把它当不可见标记，
        // GDI+ 却会渲染成 '?' 豆腐块（行会窗「?公告 / ?敌对行会 / ?联盟行会」即此）。
        // 与台湾的可见效果对齐：剥离所有 < 0x20 的控制字符。
        if (HasCtrl(text)) text = StripCtrl(text);
        UiGlobal.Font.Draw(sb, text, x, y, color);
    }

    private static bool HasCtrl(string s)
    {
        for (int i = 0; i < s.Length; i++) if (s[i] < ' ') return true;
        return false;
    }

    private static string StripCtrl(string s)
    {
        var b = new System.Text.StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++) if (s[i] >= ' ') b.Append(s[i]);
        return b.ToString();
    }

    /// <summary>
    /// PomiTextOut（ClMain.pas @651-670）：**数字位图**而非字体。
    ///   n := byte(str[i]) - byte('0')；0..9 → WProgUse.Images[30+n]；'-' → Images[40]
    ///   Draw(x + i*8, y)  —— i 从 1 起，**首字符右移 8px**（台湾 1-based 遗留，原样保留）
    ///   帧宽 12 而步进 8 → 相邻数字**重叠 4px**（也是台湾原样）
    /// </summary>
    private void DrawPomiText(SpriteBatch sb, int x, int y, string str)
    {
        if (string.IsNullOrEmpty(str)) return;
        for (int i = 1; i <= str.Length; i++)
        {
            char c = str[i - 1];
            int img = -1;
            int n = (int)c - (int)'0';
            if (n >= 0 && n <= 9) img = IMG_DIGIT_0 + n;
            else if (c == '-') img = IMG_MINUS;
            if (img >= 0) DrawImg(sb, img, x + i * 8, y);
        }
    }

    private float MeasureWidth(string text)
    {
        if (UiGlobal.Font == null || string.IsNullOrEmpty(text)) return 0;
        return UiGlobal.Font.MeasureWidth(text);
    }

    /// <summary>8pt 版绘制（台湾 `Font.Size := 8` 段）：Font8 未就绪时回落 Font</summary>
    private void DrawTextAt8(SpriteBatch sb, string text, int x, int y, Color color)
    {
        GdiFont f = UiGlobal.Font8 ?? UiGlobal.Font;
        if (f == null || string.IsNullOrEmpty(text)) return;
        f.Draw(sb, text, x, y, color);
    }

    private float MeasureWidth8(string text)
    {
        GdiFont f = UiGlobal.Font8 ?? UiGlobal.Font;
        if (f == null || string.IsNullOrEmpty(text)) return 0;
        return f.MeasureWidth(text);
    }

    private int FrameH(int idx) => idx >= 0 && idx < _prog.ImageCount ? _prog.GetFrame(idx).Height : 0;

    // ============================ 物品 / 装备 / 魔法（补齐 UI）============================

    /// <summary>注入背包数据与三个物品图集（Game1 加载 Items / stateitem / MagIcon 后调用）</summary>
    public void AttachItems(Inventory inv, WilLibrary bagItem, WilLibrary stateItem, WilLibrary magIcon)
    {
        Inv = inv;
        _bagItem = bagItem;
        _stateItem = stateItem;
        _magIcon = magIcon;
        PageChanged();
    }

    /// <summary>
    /// @2940-2960 PageChanged：StatePage=3 才显示 DStMag1..5 + DStPageUp/Down 并复位 MagicPage=0，
    /// 其余页全隐；末尾**恒**调 DScreen.ClearHint。
    /// </summary>
    public void PageChanged()
    {
        if (DStMag[0] == null) return;                  // 控件尚未建好
        bool magic = StatePage == 3;
        for (int i = 0; i < 5; i++) DStMag[i].Visible = magic;
        DStPageUp.Visible = magic;
        DStPageDown.Visible = magic;
        // 13 个装备槽与 DStMag 同区域（(46,59..208) 与 (47,80)/(42,176) 重叠），魔法页必须隐藏，
        // 否则会盖在魔法图标上并抢走鼠标命中
        for (int i = 0; i < 13; i++) if (_equip[i] != null) _equip[i].Visible = !magic;
        if (magic) MagicPage = 0;
        OnClearHint?.Invoke();
    }

    /// <summary>台湾 @1779-1783 OpenMyStatus：`DStateWin.Visible := not DStateWin.Visible` + PageChanged
    /// —— 是**开关**，不是「显示」。按一次打开、再按一次关闭。</summary>
    public void OpenMyStatus()
    {
        DStateWin.SetVisible(!DStateWin.Visible);
        PageChanged();
    }

    /// <summary>台湾 @1792-1797 OpenItemBag：`DItemBag.Visible := not DItemBag.Visible`，
    /// 变为可见时顺带 ArrangeItemBag —— 同样是**开关**。</summary>
    public void OpenItemBag()
    {
        DItemBag.SetVisible(!DItemBag.Visible);
        if (DItemBag.Visible) ArrangeItemBag();
    }

    /// <summary>@3488 DOptionClick → TogglePlaySoundEffect（台湾 ClMain.pas@724-731）</summary>
    private void TogglePlaySoundEffect()
    {
        SoundOn = !SoundOn;
        OnSoundSwitch?.Invoke(SoundOn);                    // 联动 SoundSystem.Enabled（BoPlaySoundEffect）
        // 台湾 @727-730：只往聊天板打一行 `[开]` / `[关]`，不改按钮外观、不动已在播的声音
        OnSysMsg?.Invoke(SoundOn ? "[开]" : "[关]");
        // 诊断入口：点一次就落一行，用来区分「点击没到」与「到了但没生效」
        OnLog?.Invoke($"[Snd] 音效开关 = {(SoundOn ? "开" : "关")}");
    }

    /// <summary>@4112 DItemGridGridPaint：idx=ACol+ARow*ColCount+6，画在 Rect.Left+(ColWidth-w)div 2-1 / Top+(RowHeight-h)div 2+1</summary>
    private void PaintItemGrid(UiGrid sender, int col, int row, Rectangle rc, bool selected, SpriteBatch sb)
    {
        if (Inv == null || _bagItem == null) return;
        int idx = col + row * sender.ColCount + 6;
        if (idx < 6 || idx >= Inventory.MAXBAGITEM) return;
        ClientItem it = Inv.ItemArr[idx];
        if (it.S.Empty) return;
        int looks = it.S.Looks;
        if (looks < 0 || looks >= _bagItem.ImageCount) return;
        WilFrame f = _bagItem.GetFrame(looks);
        Texture2D t = _bagItem.GetTexture(_device, looks);
        if (t == null) return;
        int x = sender.SurfaceX(rc.Left + (sender.ColWidth - f.Width) / 2 - 1);
        int y = sender.SurfaceY(rc.Top + (sender.RowHeight - f.Height) / 2 + 1);
        sb.Draw(t, new Vector2(x, y), Color.White);
    }

    /// <summary>
    /// 台湾 ClMain.pas @1418-1426（`DrawSurface` 最末）：`if ItemMoving then` 在
    /// `DScreen.DrawScreen / DWinMan.DirectPaint / DrawScreenTop / DrawHint` **全部画完之后**，
    /// 用 `GetCursorPos(p)` 取光标，把背包图集帧按 `p.x-(w div 2), p.y-(h div 2)` 贴到最顶层。
    /// 金币不走 Looks，固定用 `WBagItem.Images[115]`（原文注释「捣 葛剧」）。
    /// </summary>
    public void DrawMovingItem(SpriteBatch sb, int mx, int my)
    {
        if (!Ready || Inv == null || _bagItem == null) return;
        if (!Inv.ItemMoving) return;
        int looks = Inv.MovingItem.S.Name == "金币" ? 115 : Inv.MovingItem.S.Looks;
        if (looks < 0 || looks >= _bagItem.ImageCount) return;
        WilFrame f = _bagItem.GetFrame(looks);
        Texture2D t = _bagItem.GetTexture(_device, looks);
        if (t == null) return;
        sb.Draw(t, new Vector2(mx - f.Width / 2, my - f.Height / 2), Color.White);
    }

    /// <summary>@3993 DItemGridGridMouseMove：右键且移动态 → 转调 GridSelect；否则 MouseItem := ItemArr[idx]</summary>
    private void GridMouseMove(int col, int row)
    {
        if (Inv == null) return;
        int idx = col + row * 8 + 6;
        if (idx < 6 || idx >= Inventory.MAXBAGITEM) return;
        bool right = Microsoft.Xna.Framework.Input.Mouse.GetState().RightButton ==
                     Microsoft.Xna.Framework.Input.ButtonState.Pressed;
        if (right && Inv.ItemMoving) { GridSelect(col, row); return; }
        Inv.MouseItem = Inv.ItemArr[idx].Clone();   // 台湾 record 值拷贝；本地引用赋值会让 DItemBag 长期挂着这格
    }

    /// <summary>
    /// @4023 DItemGridGridSelect：拿起 / 放回 / 交换，末尾**恒** ArrangeItemBag（服务器负责，本地仅重排本地表）。
    /// 装备槽下标用负数表示（-1..-13 穿戴、-20..-29 回包、-97/-98 金币）。
    /// </summary>
    private void GridSelect(int col, int row)
    {
        if (Inv == null) return;
        int idx = col + row * 8 + 6;
        if (idx < 6 || idx >= Inventory.MAXBAGITEM) return;
        ClientItem[] arr = Inv.ItemArr;

        if (!Inv.ItemMoving)
        {
            if (arr[idx].S.Empty) return;
            ItemClickSound(arr[idx].S.StdMode, arr[idx].S.Name);   // @4037 DItemGridClick 点格音
            Inv.ItemMoving = true;
            Inv.MovingIndex = idx;
            Inv.MovingItem = arr[idx].Clone();
            arr[idx].S.Name = "";                       // 台湾只清 Name
            return;
        }

        int mi = Inv.MovingIndex;
        if (mi == -97 || mi == -98) return;             // 金币不动
        if (mi >= -13 && mi <= -1)
        {
            // 台湾 @4047-4050：WaitingUseItem := MovingItem（Index 保持负值）→
            // SendTakeOffItem(-(Index+1), MakeIndex, Name) → 清手上；UseItems 由服务器回包写。
            int sel = -(mi + 1);
            WaitingUseItem = Inv.MovingItem.Clone();
            WaitingUseItemIndex = mi;                       // 台湾 Index 就是 MovingItem.Index
            OnSendClientMessageBody?.Invoke(MsgId.CM_TAKEOFFITEM, Inv.MovingItem.MakeIndex,
                                            (ushort)sel, 0, 0, Inv.MovingItem.S.Name);
            Dbg($"[Equip] → CM_TAKEOFFITEM sel={sel} item={Inv.MovingItem.S.Name} idx={Inv.MovingItem.MakeIndex}");
            Inv.MovingItem.S.Name = "";
            Inv.ItemMoving = false;
            return;
        }
        if (mi >= -29 && mi <= -20)
        {
            DealItemReturnBag(Inv.MovingItem);               // @4052-4054 交易格物品回退（只发不删）
            return;
        }

        if (!arr[idx].S.Empty)                          // 目标有物 → 交换三项
        {
            ClientItem temp = arr[idx];
            arr[idx] = Inv.MovingItem.Clone();
            Inv.MovingIndex = idx;
            Inv.MovingItem = temp;
        }
        else
        {
            arr[idx] = Inv.MovingItem.Clone();
            Inv.MovingItem.S.Name = "";
            Inv.ItemMoving = false;
        }
        // ArrangeItemBag 由服务器下发整理结果
    }

    /// <summary>
    /// 台湾 <c>FState.pas @4071-4110 DItemGridDblClick</c>，逐句：
    /// <code>
    /// 4077 idx := DItemGrid.Col + DItemGrid.Row * DItemGrid.ColCount + 6;
    /// 4078 if idx in [6..MAXBAGITEM-1] then begin
    /// 4079    if ItemArr[idx].S.Name &lt;&gt; '' then begin
    /// 4080-4090   { FillChar(keyvalue..); GetKeyboardState(keyvalue);
    ///              if keyvalue[VK_CONTROL] = $80 then begin cu := ItemArr[idx]; ... AddItemBag(cu); end
    ///              else if (StdMode &lt;= 4) or (StdMode = 31) then FrmMain.EatItem(idx); }   ← **整段被 {} 注释**
    /// 4091    end else begin
    /// 4092       if ItemMoving and (MovingItem.Item.S.Name &lt;&gt; '') then begin
    /// 4095          if keyvalue[VK_CONTROL] = $80 then begin            Ctrl + 双击空格 → 塞回背包
    /// 4098             MovingItem.Item.S.Name := '';  ItemMoving := FALSE;
    /// 4100             AddItemBag (cu);
    /// 4101          end else
    /// 4102             if (MovingItem.Index = idx) and (MovingItem.Item.S.StdMode &lt;= 4) or (ItemArr[idx].S.StdMode = 31)
    /// 4105                then FrmMain.EatItem (-1);
    /// 4107       end;
    /// 4108    end;
    /// 4109 end;
    /// </code>
    /// `@4080-4090` 在台湾源码里被 `{}` 整段注释掉，该版本双击背包里的物品**什么都不做**。
    /// 但服务端 `CM_EAT`（ObjBase.pas@12157 → ServerGetEatItem@13334）本身是通的，
    /// 所以这里按被注释掉那一段的语义恢复：有物时 Ctrl+双击=塞回背包，否则
    /// `(StdMode &lt;= 4) or (StdMode = 31)` → `EatItem(idx)`（双击即用）。
    /// `@4102` 的 `and` 先于 `or`：`(Index=idx and StdMode&lt;=4) or StdMode=31`。
    /// </summary>
    private void GridDblClick()
    {
        if (Inv == null) return;
        int idx = DItemGrid.Col + DItemGrid.Row * DItemGrid.ColCount + 6;   // @4077
        if (idx < 6 || idx >= Inventory.MAXBAGITEM) return;                 // @4078
        KeyboardState ks = Keyboard.GetState();
        bool ctrl = ks.IsKeyDown(Keys.LeftControl) || ks.IsKeyDown(Keys.RightControl);

        if (!Inv.ItemArr[idx].S.Empty)                                      // @4079 有物
        {
            if (ctrl)                                                       // @4082 keyvalue[VK_CONTROL] = $80
            {
                ClientItem cu = Inv.ItemArr[idx].Clone();                   // @4084 cu := ItemArr[idx]
                Inv.ItemArr[idx].S.Name = "";                               // @4085
                AddItemBag(cu);                                             // @4086
            }
            else if (Inv.ItemArr[idx].S.StdMode <= 4                         // @4088-4089
                     || Inv.ItemArr[idx].S.StdMode == 31)
                EatItem(idx);
            return;                                                         // @4091 end else
        }
        // @4093-4095 GetKeyboardState + keyvalue[VK_CONTROL] = $80（本地取左右 Ctrl）
        if (!(Inv.ItemMoving && !Inv.MovingItem.S.Empty)) return;            // @4092
        if (ctrl)
        {
            ClientItem cu = Inv.MovingItem.Clone();     // @4097 cu := MovingItem.Item（record 值拷贝）
            Inv.MovingItem.SetEmpty();                  // @4098 MovingItem.Item.S.Name := ''
            Inv.ItemMoving = false;                     // @4099
            AddItemBag(cu);                             // @4100
            return;
        }
        if ((Inv.MovingIndex == idx && Inv.MovingItem.S.StdMode <= 4)   // @4102-4103
            || Inv.ItemArr[idx].S.StdMode == 31)
            EatItem(-1);                                                // @4105
    }

    /// <summary>@4132 DGoldClick：拿起金币（Index=-98）／放下（-97 额外 DealZeroGold）</summary>
    private void GoldClick()
    {
        if (Inv == null || _me == null) return;
        if (!Inv.ItemMoving)
        {
            if (_me.Gold <= 0) return;
            PlaySnd(SoundSystem.s_money);                    // @4137 DGoldClick
            Inv.ItemMoving = true;
            Inv.MovingIndex = -98;
            Inv.MovingItem.SetEmpty();
            Inv.MovingItem.S.Name = "金币";
        }
        else if (Inv.MovingIndex == -97 || Inv.MovingIndex == -98)
        {
            Inv.ItemMoving = false;
            Inv.MovingItem.S.Name = "";
            // 台湾 FState.pas@1862-1883 DBackgroundBackgroundClick 才是丢金币；金币钮再点一次无动作。
        }
    }

    /// <summary>
    /// 台湾 FState.pas @1807-1835 `CancelItemMoving`：右键按下时把手上物品**放回原位**（不丢弃）。
    /// <code>
    /// if ItemMoving then begin
    ///    ItemMoving := FALSE;  idx := MovingItem.Index;
    ///    if idx &lt; 0 then begin
    ///       if (idx &lt;= -20) and (idx &gt; -30) then AddDealItem (MovingItem.Item)        // @1815-1816 交易窗回包
    ///       else begin n := -(idx+1); if n in [0..12] then UseItems[n] := MovingItem.Item; end;   // @1818-1822 装备槽
    ///    end else
    ///       if idx in [0..MAXBAGITEM-1] then begin
    ///          if ItemArr[idx].S.Name = '' then ItemArr[idx] := MovingItem.Item             // @1826-1827 原位放回
    ///          else AddItemBag (MovingItem.Item);                                           // @1829    原位已占 → 找空格
    ///       end;
    ///    MovingItem.Item.S.Name := '';                                                   // @1832
    /// end;
    /// ArrangeItemBag;                                                                    // @1834 **在 if 之外**，恒调用
    /// </code>
    /// 触发点：ClMain.pas @2465-2468 `if (Button = mbRight) and ItemMoving then CancelItemMoving; exit;`
    /// —— 位于 `DWinMan.MouseDown` **之前**，所以控件层收不到这次右键按下。
    /// </summary>
    public void CancelItemMoving()
    {
        if (Inv == null || !Inv.ItemMoving) return;
        Inv.ItemMoving = false;
        int idx = Inv.MovingIndex;
        if (idx < 0)
        {
            if (idx <= -20 && idx > -30)
                AddDealItem(Inv.MovingItem);                         // @1816 AddDealItem(MovingItem.Item)
            else
            {
                int n = -(idx + 1);                                  // @1818
                if (n >= 0 && n <= 12) Inv.UseItems[n] = Inv.MovingItem.Clone();   // @1820-1821（值语义）
            }
        }
        else if (idx < Inventory.MAXBAGITEM)
        {
            if (Inv.ItemArr[idx].S.Empty) Inv.ItemArr[idx] = Inv.MovingItem.Clone();   // @1826-1827
            else AddItemBag(Inv.MovingItem);                                            // @1829
        }
        Inv.MovingItem.SetEmpty();     // @1832 MovingItem.Item.S.Name := ''
        ArrangeItemBag();              // @1834
    }

    /// <summary>
    /// 台湾 ClFunc.pas @149-178 `AddItemBag(cu)`：先查重，`StdMode &lt;= 3`（药/卷轴/杂物）先进快捷栏 0..5，
    /// 其余找 6..MAXBAGITEMCL-1 的第一个空格，末尾恒 `ArrangeItemBag`。
    /// </summary>
    public bool AddItemBag(ClientItem cu)
    {
        if (Inv == null || cu == null) return false;
        // @155-159 同 MakeIndex+Name 已在背包 → 不重复加
        for (int i = 0; i < Inventory.MAXBAGITEMCL; i++)
            if (Inv.ItemArr[i].MakeIndex == cu.MakeIndex && Inv.ItemArr[i].S.Name == cu.S.Name)
                return false;
        if (cu.S.Name == "") return false;                       // @161
        if (cu.S.StdMode <= 3)                                   // @162-169
        {
            for (int i = 0; i <= 5; i++)
                if (Inv.ItemArr[i].S.Empty)
                {
                    Inv.ItemArr[i] = cu.Clone();
                    return true;
                }
        }
        for (int i = 6; i < Inventory.MAXBAGITEMCL; i++)          // @170-176
            if (Inv.ItemArr[i].S.Empty)
            {
                Inv.ItemArr[i] = cu.Clone();
                ArrangeItemBag();                                // @177
                return true;
            }
        ArrangeItemBag();
        return false;
    }

    /// <summary>台湾 <c>ClFunc.pas @141-147 ClearBag</c>：52 格只清 `S.Name`（不清 MakeIndex 等其它字段）
    /// <code>145 for i:=0 to MAXBAGITEMCL-1 do ItemArr[i].S.Name := '';</code></summary>
    public void ClearBag()
    {
        if (Inv == null) return;
        for (int i = 0; i < Inventory.MAXBAGITEMCL; i++) Inv.ItemArr[i].S.Name = "";
    }

    /// <summary>
    /// 台湾四处 Savebags 的文件名：<c>'.\Data' + ServerName + '.' + CharName + '.itm'</c>
    /// （ClMain.pas@1524 / @1533 / @5448 / @5465）。台湾 CharName 也只有在登录到具体角色后才有值，
    /// 所以由 Game1 在收到 <c>SM_USERNAME</c> 拿到真实角色名后调用。
    /// </summary>
    public void SetBagFile(string serverName, string charName)
    {
        if (Inv == null || string.IsNullOrEmpty(charName)) return;
        Inv.BagFilePath = "Data\\" + (serverName ?? "") + "." + charName + ".itm";
    }

    /// <summary>
    /// 台湾四处 <c>if BoBagLoaded then Savebags(...); BoBagLoaded := FALSE;</c> 的等价实现。
    /// 只有进过游戏（ClientGetBagItmes 把 BoBagLoaded 置 TRUE）才写盘；写完一律清标志（@1525/@1534/@5449/@5466）。
    /// </summary>
    public void SaveBagsIfLoaded()
    {
        if (Inv == null || !Inv.BoBagLoaded) return;
        bool ok = Inv.SaveBags();
        Inv.BoBagLoaded = false;
        LogLine($"[Bag] SaveBags → {(ok ? "已写入" : "写入失败")} {Inv.BagFilePath}");
    }

    /// <summary>台湾 <c>ClMain.pas@2858 FillChar (UseItems, sizeof(TClientItem)*13, #0)</c>：
    /// 13 个装备格整格清零。台湾共三处同名清零 —— <c>FormCreate@875</c>（启动）、
    /// <c>ResetGameVariables@2858</c>（退回选角）、<c>ClientGetSenduseItems@5700</c>（收到包先清再填）。</summary>
    public void ClearUseItems()
    {
        if (Inv == null) return;
        for (int i = 0; i < 13; i++) Inv.UseItems[i] = new ClientItem();
    }

    /// <summary>台湾 <c>ClMain.pas@2858-2859</c> 连续两句 FillChar：
    /// <code>2858 FillChar (UseItems, sizeof(TClientItem)*13, #0);
    /// 2859 FillChar (ItemArr,  sizeof(TClientItem)*MAXBAGITEMCL, #0);</code>
    /// 两句都是整格清零（不是只清 S.Name），用于 <c>ResetGameVariables</c>（@2823）里
    /// 彻底断开上一角色；唯一调用点是 <c>tcReSelConnect</c>（@2763，退回选角时）。
    /// 与 <c>ClFunc.pas@141 ClearBag</c>（只清 S.Name）不是同一个动作，不可互相替代。</summary>
    public void ResetItemsFull()
    {
        if (Inv == null) return;
        ClearUseItems();
        for (int i = 0; i < Inventory.MAXBAGITEMCL; i++) Inv.ItemArr[i] = new ClientItem();
    }

    /// <summary>台湾 <c>ClFunc.pas @180-192 UpdateItemBag(cu)</c>：按 Name+MakeIndex **从后往前**找，
    /// 命中就整条替换（服务器下发的耐久/数量变化），不重排。
    /// <code>185 for i:=MAXBAGITEMCL-1 downto 0 do
    /// 186    if (ItemArr[i].S.Name = cu.S.Name) and (ItemArr[i].MakeIndex = cu.MakeIndex) then
    /// 187       ItemArr[i] := cu;  188 Result := TRUE;  189 break;</code></summary>
    public bool UpdateItemBag(ClientItem cu)
    {
        if (Inv == null || cu == null) return false;
        for (int i = Inventory.MAXBAGITEMCL - 1; i >= 0; i--)        // @185 downto
            if (Inv.ItemArr[i].S.Name == cu.S.Name && Inv.ItemArr[i].MakeIndex == cu.MakeIndex)
            {
                Inv.ItemArr[i] = cu.Clone();                         // @187 整条替换（record 值语义）
                return true;
            }
        return false;
    }

    /// <summary>台湾 <c>ClFunc.pas @194-207 DelItemBag(iname, iindex)</c>：按 Name+MakeIndex **从后往前**找，
    /// 命中就 `FillChar` 整条清零，**末尾恒调用 ArrangeItemBag**（@206 在 for 之外）。
    /// <code>199 for i:=MAXBAGITEMCL-1 downto 0 do
    /// 200    if (ItemArr[i].S.Name = iname) and (ItemArr[i].MakeIndex = iindex) then
    /// 201       FillChar (ItemArr[i], sizeof(TClientItem), #0);  202 Result := TRUE;  203 break;
    /// 206 ArrangeItembag;</code></summary>
    public bool DelItemBag(string iname, int iindex)
    {
        if (Inv == null) return false;
        bool ok = false;
        for (int i = Inventory.MAXBAGITEMCL - 1; i >= 0; i--)
            if (Inv.ItemArr[i].S.Name == iname && Inv.ItemArr[i].MakeIndex == iindex)
            {
                Inv.ItemArr[i].SetEmpty();                            // @201 FillChar 整条清零
                ok = true;
                break;
            }
        ArrangeItemBag();                                             // @206 恒调用
        return ok;
    }

    /// <summary>
    /// 台湾 ClFunc.pas @209-246 `ArrangeItemBag`：纯本地重排，不依赖服务器。
    /// <list type="number">
    ///   <item>@214-220 同 Name+MakeIndex 的重复项清空（只留最靠前的一个）</item>
    ///   <item>@227-230 若某格正是手上拿的那件 → 手上作废（MovingIndex := 0 / Name := ''）</item>
    ///   <item>@235-245 46..51 溢出槽的物品前移到 6..45 的第一个空格</item>
    /// </list>
    /// </summary>
    public void ArrangeItemBag()
    {
        if (Inv == null) return;
        ClientItem[] arr = Inv.ItemArr;
        for (int i = 0; i < Inventory.MAXBAGITEMCL; i++)
        {
            if (arr[i].S.Empty) continue;
            for (int k = i + 1; k < Inventory.MAXBAGITEMCL; k++)                       // @216-220
                if (arr[i].S.Name == arr[k].S.Name && arr[i].MakeIndex == arr[k].MakeIndex)
                    arr[k].SetEmpty();
            if (Inv.MovingItem != null && arr[i].S.Name == Inv.MovingItem.S.Name        // @227-229
                && arr[i].MakeIndex == Inv.MovingItem.MakeIndex)
            {
                Inv.MovingIndex = 0;                                                    // @228
                Inv.MovingItem.S.Name = "";                                             // @229 原文只清 Name，其余字段留残值
            }
        }
        for (int i = 46; i < Inventory.MAXBAGITEMCL; i++)                              // @235-245
        {
            if (arr[i].S.Empty) continue;
            for (int k = 6; k <= 45; k++)
                if (arr[k].S.Empty)
                {
                    arr[k] = arr[i].Clone();                                            // @239 ItemArr[k] := ItemArr[i]
                    arr[i].S.Name = "";                                                 // @240 原文只清 Name
                    break;
                }
        }
    }

    /// <summary>@1885-1891 DBackgroundMouseDown：拖动物品时置 WantReturn（Click 据此吞掉，不再传给地图）</summary>
    private void DBackgroundMouseDown(UiControl s, int x, int y)
    {
        if (Inv != null && Inv.ItemMoving) DBackground.WantReturn = true;
    }

    /// <summary>@1862-1883 DBackgroundBackgroundClick：点背景 → 金币走「扔多少」消息框，其余物品 → DropMovingItem</summary>
    private void DBackgroundClick(UiControl s)
    {
        if (Inv == null || !Inv.ItemMoving) return;
        DBackground.WantReturn = true;                       // @1868

        // 金币（@1869-1879）：原文第 1869 行是 cp950 乱码 '踢啟'，逐行解码确认为「金币」
        if (Inv.MovingItem.S.Name == "金币")
        {
            Inv.ItemMoving = false;                          // @1870
            Inv.MovingItem.S.Name = "";                      // @1871
            Inv.MovingIndex = -1;
            DialogSize = 1;                                  // @1873
            MessageDlg("你想扔掉多少金币？", MB.Ok | MB.Abort, r =>      // @1874
            {
                if (r != MR.Ok) return;
                string valstr = GetValidStrVal(DlgEditText, ' ');        // @1875
                int dropgold;                                             // @1876 Str_ToInt(valstr, 0)
                if (!int.TryParse(valstr, out dropgold)) dropgold = 0;
                if (dropgold <= 0) return;
                OnSendClientMessage?.Invoke(MsgId.CM_DROPGOLD, dropgold, 0, 0, 0);   // @1878 SendDropGold
            });
            // 金币的 MovingItem.Index = -98（DGoldClick @4150），不会进下面 @1880 的分支
            return;
        }

        // @1880-1881：Index >= 0（从背包格 / 快捷栏拿起的物品）→ 丢到地上
        if (Inv.MovingIndex >= 0) DropMovingItem();
    }

    /// <summary>@1839-1851 DropMovingItem：SendDropItem(Name, MakeIndex) **之后** AddDropItem(MovingItem.Item)。
    /// 注意：地面上那件物品是服务端 SendRefMsg(RM_ITEMSHOW) → 客户端 SM_ITEMSHOW 建的（ObjBase.pas@6694），
    /// 本方法只补暂存表，不建地面物件（原注释写「地上物件层由 SM_DROPITEM_SUCCESS 建」是错的）。</summary>
    private void DropMovingItem()
    {
        if (Inv == null || !Inv.ItemMoving) return;
        Inv.ItemMoving = false;
        if (Inv.MovingItem.S.Empty) return;
        OnSendClientMessageBody?.Invoke(MsgId.CM_DROPITEM, Inv.MovingItem.MakeIndex, 0, 0, 0, Inv.MovingItem.S.Name);  // @3188-3194
        OnAddDropItem?.Invoke(Inv.MovingItem);   // @1847 AddDropItem(MovingItem.Item)
        Inv.MovingItem.S.Name = "";
    }

    // ============================ 消息框 DMsgDlg（FState.pas @1935-2190）============================

    /// <summary>
    /// 台湾 <c>TFrmDlg.DMessageDlg</c>（@1935-2104）。
    ///
    /// 台湾是**阻塞式**实现（@2080-2094 `while DMsgDlg.Visible do begin ProcOnIdle;
    /// Application.ProcessMessages; end`），单线程 MonoGame 没有独立消息泵，阻塞会把整个帧循环停住，
    /// 故改为「显示 + 结束回调」：按钮 / Enter / Esc 关闭时把 TModalResult 交给 <paramref name="onDone"/>。
    /// 除阻塞方式外全部照原文：DialogSize 三套底图与坐标、按钮从右往左间距 110、mbOk 兜底、mbAbort 输入框。
    ///
    /// <paramref name="buttons"/> 用 <see cref="MB"/> 位标志组合，等价于台湾的 [mbOk, mbNo] 集合字面量。
    /// </summary>
    public void MessageDlg(string msg, int buttons, Action<int> onDone = null)
    {
        const int XBase = 324;                    // @1976-1977 XBase = 324
        int lx = XBase;
        int ly = 126;
        int face = IMG_MSGDLG_MID;

        switch (DialogSize)                       // @1984 case DialogSize of
        {
            case 0:
                face = IMG_MSGDLG_SMALL;
                msglx = 39; msgly = 38; lx = 90; ly = 36;
                break;
            case 1:
                face = IMG_MSGDLG_MID;
                msglx = 39; msgly = 38; lx = XBase; ly = 126;
                break;
            case 2:
                face = IMG_MSGDLG_BIG;
                msglx = 23; msgly = 20; lx = 90; ly = 305;
                break;
        }

        DMsgDlg.SetImgIndex(_prog, face);          // @1989/2002/2015 底图 + 宽高
        MsgText = msg;                             // @2025
        ViewDlgEdit = false;                       // @2026
        DlgEditVisible = false;
        DlgEditText = "";
        _msgDlgDone = onDone;

        DMsgDlg.Floating = true;                   // @2027
        DMsgDlgOk.Visible = false;                 // @2028-2031 四个按钮先全隐
        DMsgDlgYes.Visible = false;
        DMsgDlgCancel.Visible = false;
        DMsgDlgNo.Visible = false;
        DMsgDlg.Left = (SCREEN_W - DMsgDlg.Width) / 2;   // @2032-2034
        DMsgDlg.Top = (SCREEN_H - DMsgDlg.Height) / 2;
        DMsgDlg.DialogResult = MR.None;

        // @2042-2065 从右往左摆，每摆一个 lx -= 110
        if ((buttons & MB.Cancel) != 0)
        {
            DMsgDlgCancel.Left = lx; DMsgDlgCancel.Top = ly; DMsgDlgCancel.Visible = true;
            lx -= 110;
        }
        if ((buttons & MB.No) != 0)
        {
            DMsgDlgNo.Left = lx; DMsgDlgNo.Top = ly; DMsgDlgNo.Visible = true;
            lx -= 110;
        }
        if ((buttons & MB.Yes) != 0)
        {
            DMsgDlgYes.Left = lx; DMsgDlgYes.Top = ly; DMsgDlgYes.Visible = true;
            lx -= 110;
        }
        // 原文 @2065：`if (mbOk in DlgButtons) or (lx = XBase) then`
        // —— 没给任何按钮时也会落到 Ok（lx 仍是 XBase 时的兜底）
        if (((buttons & MB.Ok) != 0) || lx == XBase)
        {
            DMsgDlgOk.Left = lx; DMsgDlgOk.Top = ly; DMsgDlgOk.Visible = true;
            lx -= 110;
        }

        // @2066-2067 HideAllControls + ShowModal
        // HideAllControls(@662-677) 只隐 FrmMain 上的 TEdit 聊天框；本地弹框时由 Game1 保证 _chatOpen=false。
        DMsgDlg.ShowModal();
        // ShowModal(@870-875) 不像 Show 那样把 Floating 窗提到子序末尾 → 补一次，
        // 否则 DMsgDlg 会被后建的 DItemBag / DBottom 压在下面，命中与绘制都轮不到它。
        DBackground.ChangeChildOrder(DMsgDlg);

        if ((buttons & MB.Abort) != 0)             // @2069-2078
        {
            ViewDlgEdit = true;                    // @2070
            DMsgDlg.Floating = false;              // @2071
            DlgEditText = "";                      // @2073 EdDlgEdit.Text := ''
            // @2074-2077 宽度/水平居中/Top-10 在绘制时按 DMsgDlg 的运行时尺寸算（见 PaintMsgDlg）
        }
    }

    /// <summary>
    /// 台湾 <c>DMsgDlgOkClick</c>（@2106-2113）：按 Sender 记结果后**只**隐藏窗口。
    /// 收尾（清输入框 / 复位 DialogSize / 回调）在 <see cref="FinishMsgDlg"/> 里，对应原文 @2095-2104
    /// （在模态循环之后执行）。
    /// </summary>
    private void DMsgDlgOkClick(int result)
    {
        DMsgDlg.DialogResult = result;             // @2108-2111
        DMsgDlg.Visible = false;                   // @2112
        UiGlobal.ModalDWindow = null;
        FinishMsgDlg();
    }

    /// <summary>台湾 @2095-2104：EdDlgEdit 复位 → DlgEditText 取值 → DialogSize 复位 → 返回结果</summary>
    private void FinishMsgDlg()
    {
        DlgEditVisible = false;                   // @2095 EdDlgEdit.Visible := FALSE
        ViewDlgEdit = false;                       // @2099
        DialogSize = 1;                            // @2101
        // @2102-2103 RunDice := 0 / BoDrawDice := FALSE —— 掷骰未接入，本地无这两个状态
        int r = DMsgDlg.DialogResult;              // @2100
        Action<int> cb = _msgDlgDone;
        _msgDlgDone = null;
        cb?.Invoke(r);
    }

    /// <summary>
    /// 台湾 <c>DMsgDlgKeyDown</c>（@2115-2135）：Enter 只在「Ok 独占可见」或「Yes 独占可见」时生效，
    /// Esc 只在 Cancel 可见时生效（→ mrCancel）。返回 true 表示按键已被弹框消费。
    /// 输入框模式下 Enter/Esc 都按 mrOk 收口 —— 台湾由 VCL 的默认按钮接管（TEdit 回车 = 默认按钮）。
    /// </summary>
    public bool DlgKeyDown(int vk)
    {
        if (!DlgActive) return false;
        if (vk == 13)
        {
            // @2120 原文把 `or DMsgDlgCancel.Visible` 注释掉了，照抄
            if (DMsgDlgOk.Visible && !(DMsgDlgYes.Visible || DMsgDlgNo.Visible))
            {
                DMsgDlgOkClick(MR.Ok);
                return true;
            }
            // @2124 独立 if（不是 else-if）
            if (DMsgDlgYes.Visible && !(DMsgDlgOk.Visible || DMsgDlgCancel.Visible || DMsgDlgNo.Visible))
            {
                DMsgDlgOkClick(MR.Yes);
                return true;
            }
            if (ViewDlgEdit)
            {
                DMsgDlgOkClick(MR.Ok);
                return true;
            }
        }
        if (vk == 27 && DMsgDlgCancel.Visible)     // @2129-2134
        {
            DMsgDlgOkClick(MR.Cancel);
            return true;
        }
        return true;                               // 模态期间其余按键一律吞掉
    }

    /// <summary>输入框字符（台湾 TEdit `MaxLength := 30` @636）</summary>
    public bool DlgTextInput(char c)
    {
        if (!DlgActive || !ViewDlgEdit) return false;
        if (c >= ' ' && DlgEditText.Length < 30) DlgEditText += c;
        return true;
    }

    /// <summary>输入框退格</summary>
    public bool DlgBackspace()
    {
        if (!DlgActive || !ViewDlgEdit) return false;
        if (DlgEditText.Length > 0)
            DlgEditText = DlgEditText.Substring(0, DlgEditText.Length - 1);
        return true;
    }

    /// <summary>
    /// 台湾 <c>DMsgDlgDirectPaint</c>（@2151-2190）：底图 →（掷骰动画，本地未接）→
    /// MsgText 按 '\' 逐行、非空行 BoldTextOut（白字 + 黑描边）、**行距恒 14（空行也占）**。
    /// 输入框是独立 TEdit（Parent=FrmMain），台湾由 VCL 自绘；本地在这里补画。
    /// </summary>
    private void PaintMsgDlg(UiControl sender, SpriteBatch sb)
    {
        if (sender == null) return;
        int sx = sender.SurfaceX(sender.Left);
        int sy = sender.SurfaceY(sender.Top);

        if (sender.WLib != null)
        {
            Texture2D t = sender.WLib.GetTexture(_device, sender.FaceIndex);   // @2159-2161
            if (t != null) sb.Draw(t, new Vector2(sx, sy), Color.White);
        }

        // @2174-2182：ly 从 msgly 起，每行 +14；str 为空即止
        GdiFont f = UiGlobal.Font;
        int ly = msgly;
        string str = MsgText;
        while (true)
        {
            if (str.Length == 0) break;
            string data;
            str = GetValidStr3(str, out data, '\\');
            if (data.Length > 0 && f != null)
            {
                // BoldTextOut(dsurface, SurfaceX(Left+msglx), SurfaceY(Top+ly), clWhite, clBlack, data)
                f.DrawOutlined(sb, data, sender.SurfaceX(sender.Left + msglx),
                               sender.SurfaceY(sender.Top + ly), Color.White, Color.Black);
            }
            ly += 14;
        }

        // @2185-2190：ViewDlgEdit → EdDlgEdit 可见 + 取焦点；本地在同一帧把它画出来
        if (ViewDlgEdit)
        {
            DlgEditVisible = true;
            PaintDlgEdit(sb, sender);
        }
    }

    /// <summary>
    /// 台湾 <c>EdDlgEdit</c>（FState.pas @634-639 + @2072-2077 的运行时布局）：
    /// Parent=FrmMain（坐标是屏幕坐标）、clBlack 底、白字、10pt、MaxLength 30、高 16、bsSingle 单线边框。
    /// </summary>
    private void PaintDlgEdit(SpriteBatch sb, UiControl dlg)
    {
        if (_px == null) return;
        int ew = dlg.Width - 70;                    // @2074 Width := DMsgDlg.Width - 70
        if (ew < 40) ew = 40;
        int eh = 16;                                // @637 Height := 16
        int ex = dlg.SurfaceX(dlg.Left) + (dlg.Width - ew) / 2;          // @2075 水平居中
        int ey = dlg.SurfaceY(dlg.Top) + dlg.Height / 2 - eh / 2 - 10;   // @2076 居中后 Top -10

        sb.Draw(_px, new Rectangle(ex, ey, ew, eh), new Color(0, 0, 0, 255));                 // @635 Color := clBlack
        Color border = new Color(0xC0, 0xC0, 0xC0);                                           // bsSingle 单线
        sb.Draw(_px, new Rectangle(ex, ey, ew, 1), border);
        sb.Draw(_px, new Rectangle(ex, ey + eh - 1, ew, 1), border);
        sb.Draw(_px, new Rectangle(ex, ey, 1, eh), border);
        sb.Draw(_px, new Rectangle(ex + ew - 1, ey, 1, eh), border);

        GdiFont f = UiGlobal.Font8 ?? UiGlobal.Font;   // 台湾 Font.Size := 10（约 13px），本地用 11px 近似
        if (f == null) return;
        int tx = ex + 3;
        int ty = ey + (eh - 12) / 2;
        f.Draw(sb, DlgEditText, tx, ty, Color.White);   // @636 Font.Color := clWhite
        // TEdit 自带闪烁光标（约 500ms 周期）
        if ((Environment.TickCount / 500) % 2 == 0)
        {
            int cw = (int)f.MeasureWidth(DlgEditText);
            sb.Draw(_px, new Rectangle(tx + cw, ty, 1, 12), Color.White);
        }
    }

    /// <summary>台湾 <c>DMsgDlgOkDirectPaint</c>（@2137-2149）：未按下 FaceIndex，按下 FaceIndex+1</summary>
    private void PaintMsgDlgButton(UiControl sender, SpriteBatch sb)
    {
        if (sender is not UiButton b || b.WLib == null) return;
        int idx = b.FaceIndex + (b.Downed ? 1 : 0);   // @2143-2145
        if (idx < 0 || idx >= b.WLib.ImageCount) idx = b.FaceIndex;
        Texture2D t = b.WLib.GetTexture(_device, idx);
        if (t != null)
            sb.Draw(t, new Vector2(b.SurfaceX(b.Left), b.SurfaceY(b.Top)), Color.White);   // @2147
    }

    // ================= 组队窗口（台湾 FState.pas @4911-5021）=================

    /// <summary>
    /// 台湾 <c>FState.pas @4916-4942 DGroupDlgDirectPaint</c>：背板 + 成员名（clSilver、BkMode=TRANSPARENT）。
    /// 排版照原文：第 0 位（队长）单独画在 (28,80)；
    /// 第 n(1..Count-1) 位双列 —— <c>x = 28 + ((n-1) mod 2)*100</c>、<c>y = 96 + ((n-1) div 2)*16</c>。
    /// 注意 <c>SurfaceY(80+16)+Top == sy+96</c>：SurfaceY 只累加**祖先** Top，不含自身，
    /// 所以原式里的 <c>+Top</c> 才是把自身 Top 补回来，本地直接用 sy(sender.SurfaceY(sender.Top)) 等价。
    /// </summary>
    private void PaintGroupDlg(UiControl sender, SpriteBatch sb)
    {
        if (sender == null) return;
        int sx = sender.SurfaceX(sender.Left);
        int sy = sender.SurfaceY(sender.Top);

        if (sender.WLib != null)
        {
            Texture2D t = sender.WLib.GetTexture(_device, sender.FaceIndex);   // @4923
            if (t != null) sb.Draw(t, new Vector2(sx, sy), Color.White);      // @4925
        }

        if (GroupMembers.Count == 0) return;                                   // @4926
        GdiFont f = UiGlobal.Font;
        if (f == null) return;
        Color silver = new Color(192, 192, 192);                               // @4929 clSilver
        f.Draw(sb, GroupMembers[0], sx + 28, sy + 80, silver);                 // @4930-4932
        for (int n = 1; n < GroupMembers.Count; n++)
        {
            int lx = sx + 28 + ((n - 1) % 2) * 100;                            // @4934
            int ly = sy + 96 + ((n - 1) / 2) * 16;                             // @4935
            f.Draw(sb, GroupMembers[n], lx, ly, silver);                       // @4936
        }
    }

    /// <summary>
    /// 台湾 <c>@4949-4967 DGrpAllowGroupDirectPaint</c>：<c>Downed</c> 画 <c>FaceIndex-1</c>；
    /// 否则**只有 AllowGroup 为真才画 FaceIndex**，未勾选时整块留空（不是画未选中图）。
    /// </summary>
    private void PaintGrpAllowGroup(UiControl sender, SpriteBatch sb)
    {
        if (sender is not UiButton b || b.WLib == null) return;
        int idx = b.Downed ? b.FaceIndex - 1                                // @4955-4956
                           : (AllowGroup ? b.FaceIndex : -1);               // @4960-4961
        if (idx < 0 || idx >= b.WLib.ImageCount) return;
        Texture2D t = b.WLib.GetTexture(_device, idx);
        if (t != null)
            sb.Draw(t, new Vector2(b.SurfaceX(b.Left), b.SurfaceY(b.Top)), Color.White);  // @4958/4963
    }

    /// <summary>台湾 <c>@4969-4976 DGrpAllowGroupClick</c>：5 秒节流 → AllowGroup 取反 → SendGroupMode。</summary>
    private void GrpAllowGroupClick()
    {
        Dbg($"[Grp] AllowGroupClick tick={Environment.TickCount} next={_changeGroupModeTime}");
        int now = Environment.TickCount;
        if (now <= _changeGroupModeTime) return;                                // @4971
        AllowGroup = !AllowGroup;                                               // @4972
        _changeGroupModeTime = now + 5000;                                      // @4973
        Dbg($"[Grp] AllowGroup -> {AllowGroup}");
        // @4974 FrmMain.SendGroupMode：CM_GROUPMODE(param=onoff)；AllowGroup 最终由 SM_GROUPMODECHANGED@659 确认
        OnSendClientMessage?.Invoke(MsgId.CM_GROUPMODE, 0, AllowGroup ? (ushort)1 : (ushort)0, 0, 0);
    }

    /// <summary>台湾 <c>@4978-4991 DGrpCreateClick</c>：节流 + 成员为空时弹输入框 → SendCreateGroup。</summary>
    private void GrpCreateClick()
    {
        if (Environment.TickCount <= _changeGroupModeTime) return;              // @4982
        if (GroupMembers.Count != 0) return;                                    // @4982 GroupMembers.Count = 0
        DialogSize = 1;                                                          // @4983
        MessageDlg("输入你想加入编组的人的名字。", MB.Ok | MB.Abort, res =>     // @4984
        {
            if (res != MR.Ok) return;
            string who = DlgEditText.Trim();                                     // @4985
            if (who.Length == 0) return;                                         // @4986
            _changeGroupModeTime = Environment.TickCount + 5000;                 // @4987
            // @4988 FrmMain.SendCreateGroup(Trim(who))；成员表由 SM_GROUPMEMBERS@667 下发
            OnSendClientMessageBody?.Invoke(MsgId.CM_CREATEGROUP, 0, 0, 0, 0, who);
        });
    }

    /// <summary>台湾 <c>@4993-5006 DGrpAddMemClick</c>：节流 + 已有成员时弹输入框 → SendAddGroupMember。</summary>
    private void GrpAddMemClick()
    {
        if (Environment.TickCount <= _changeGroupModeTime) return;              // @4997
        if (GroupMembers.Count == 0) return;                                    // @4997 GroupMembers.Count > 0
        DialogSize = 1;                                                          // @4998
        MessageDlg("输入你想加入编组的人的名字。", MB.Ok | MB.Abort, res =>     // @4999
        {
            if (res != MR.Ok) return;
            string who = DlgEditText.Trim();                                     // @5000
            if (who.Length == 0) return;                                         // @5001
            _changeGroupModeTime = Environment.TickCount + 5000;                 // @5002
            // @5003 FrmMain.SendAddGroupMember → CM_ADDGROUPMEMBER + EncodeString(who)
            OnSendClientMessageBody?.Invoke(MsgId.CM_ADDGROUPMEMBER, 0, 0, 0, 0, who);
        });
    }

    /// <summary>台湾 <c>@5008-5021 DGrpDelMemClick</c>：节流 + 已有成员时弹输入框 → SendDelGroupMember。</summary>
    private void GrpDelMemClick()
    {
        if (Environment.TickCount <= _changeGroupModeTime) return;              // @5012
        if (GroupMembers.Count == 0) return;                                    // @5012 GroupMembers.Count > 0
        DialogSize = 1;                                                          // @5013
        MessageDlg("输入你想从编组中删除的人的名字。", MB.Ok | MB.Abort, res =>  // @5014
        {
            if (res != MR.Ok) return;
            string who = DlgEditText.Trim();                                     // @5015
            if (who.Length == 0) return;                                         // @5016
            _changeGroupModeTime = Environment.TickCount + 5000;                 // @5017
            // @5018 FrmMain.SendDelGroupMember → CM_DELGROUPMEMBER + EncodeString(who)
            OnSendClientMessageBody?.Invoke(MsgId.CM_DELGROUPMEMBER, 0, 0, 0, 0, who);
        });
    }

    // ===================== 行会窗口 DGuildDlg（台湾 FState.pas @5608-5907）=====================

    /// <summary>@5608-5636 ShowGuildDlg：强制显示 + Top=-3 + 按 GuildCommanderMode 决定 8 个管理按钮</summary>
    public void ShowGuildDlg()
    {
        DGuildDlg.Visible = true;                                              // @5610
        DGuildDlg.Top = -3;                                                    // @5611（不是 0，顶部超出 3px）
        DGuildDlg.Left = 0;                                                    // @5612
        // @5614-5631：只有行会掌门才显示这 8 个管理按钮
        DGDAddMem.Visible = GuildCommanderMode;
        DGDDelMem.Visible = GuildCommanderMode;
        DGDEditNotice.Visible = GuildCommanderMode;
        DGDEditGrade.Visible = GuildCommanderMode;
        DGDAlly.Visible = GuildCommanderMode;
        DGDBreakAlly.Visible = GuildCommanderMode;
        DGDWar.Visible = GuildCommanderMode;
        DGDCancelWar.Visible = GuildCommanderMode;
        _guildTopLine = 0;                                                     // @5635
    }

    /// <summary>@5740-5773 DGuildDlgDirectPaint：背板 + 行会名(Left+320,Top+13) + 聊天 26 行(Left+24,Top+41,行距14)</summary>
    private void PaintGuildDlg(UiControl sender, SpriteBatch sb)
    {
        UiWindow w = GuildDlgWindowRef();
        if (w == null || _prog == null) return;
        DrawImg(sb, IMG_GUILDDLG, w.SurfaceX(w.Left), w.SurfaceY(w.Top));       // @5747-5749

        // @5751-5754：Font.Color := clWhite；TextOut(Left+320, Top+13, Guild)
        DrawTextAt(sb, Guild, w.SurfaceX(w.Left + 320), w.SurfaceY(w.Top + 13), Color.White);

        // @5756-5767：bx := Left+24, by := Top+41，最多 n*14 > 356（=26 行），行距 14
        int bx = w.SurfaceX(w.Left + 24);
        int by = w.SurfaceY(w.Top + 41);
        for (int i = _guildTopLine; i < GuildStrs.Count; i++)
        {
            int n = i - _guildTopLine;
            if (n * 14 > 356) break;                                           // @5760
            Color c = GuildStrs[i].Color != 0
                ? ColorOf(GuildStrs[i].Color)                                  // @5761 Objects[] 非 0 用它
                : (_boGuildChat ? new Color(0, 255, 0, 255)                    // @5763 GetRGB(2)
                                : new Color(192, 192, 192, 255));              // @5764 clSilver
            DrawTextAt(sb, GuildStrs[i].Text, bx, by + n * 14, c);              // @5766
        }
    }

    /// <summary>取 DGuildDlg 的只读引用（OnDirectPaint 传的是 sender，这里统一走字段以照台湾 with DGuildDlg do）</summary>
    private UiWindow GuildDlgWindowRef() => DGuildDlg;

    /// <summary>@5775-5779：上翻 3 行，下限 0</summary>
    private void GuildUpClick()
    {
        if (_guildTopLine > 0) _guildTopLine -= 3;                             // @5777
        if (_guildTopLine < 0) _guildTopLine = 0;                              // @5778
    }

    /// <summary>@5781-5784：下翻 3 行，条件 GuildTopLine+12 &lt; Count</summary>
    private void GuildDownClick()
    {
        if (_guildTopLine + 12 < GuildStrs.Count) _guildTopLine += 3;           // @5783
    }

    /// <summary>@5786-5790：关窗并清 BoGuildChat</summary>
    private void GuildCloseClick()
    {
        DGuildDlg.Visible = false;                                              // @5788
        _boGuildChat = false;                                                   // @5789
    }

    /// <summary>@5792-5808：主页/名单共用的查询（用独立节流，避免被开窗的 3 秒窗口吞掉）</summary>
    private void GuildQueryClick(string kind)
    {
        // 台湾 @5794/@5803 判 `GetTickCount - querymsgtime > 3000`，而 querymsgtime 又被
        // 开窗(@4894)和回包(@5039/@5045)改写 → 刚开窗那 3 秒点主页/名单必然无效。
        // 本地改为独立时间戳 + 300ms 防连点：每次点击都能真的发出去。
        if (Environment.TickCount - _guildQueryTime < 300) return;
        _guildQueryTime = Environment.TickCount;
        _boGuildChat = false;                                                   // @5797/@5806
        // @5796 SendGuildHome / @5805 SendGuildMemberList；正文全部由 SM_OPENGUILDDLG@753 /
        // SM_SENDGUILDMEMBERLIST@756 回包填，本地不注入任何演示内容。
        ushort ident = kind == "home" ? MsgId.CM_GUILDHOME : MsgId.CM_GUILDMEMBERLIST;
        OnSendClientMessage?.Invoke(ident, 0, 0, 0, 0);
        _guildTopLine = 0;
    }

    /// <summary>@5899-5907：切换 主页/聊天 视图（两个列表互换）</summary>
    private void GuildChatClick()
    {
        _boGuildChat = !_boGuildChat;                                          // @5901
        if (_boGuildChat)
        {
            _guildStrs2.Clear();                                                // @5903 GuildStrs2 := GuildStrs
            _guildStrs2.AddRange(GuildStrs);
            GuildStrs.Clear();                                                  // @5904 GuildStrs := GuildChats
            foreach (string s in _guildChats) GuildStrs.Add((s, 0));
        }
        else
        {
            GuildStrs.Clear();                                                  // @5906 GuildStrs := GuildStrs2
            GuildStrs.AddRange(_guildStrs2);
        }
    }

    /// <summary>@5810-5815：弹 Guild + '输入你想加为行会成员的角色名。'</summary>
    private void GuildAddMemClick()
    {
        DialogSize = 1;
        MessageDlg(Guild + "输入你想加为行会成员的角色名。", MB.Ok | MB.Abort, res =>  // @5812
        {
            if (res != MR.Ok) return;
            if (DlgEditText.Length == 0) return;                                // @5813
            // @5814 SendGuildAddMem → CM_GUILDADDMEMBER + EncodeString(who)
            OnSendClientMessageBody?.Invoke(MsgId.CM_GUILDADDMEMBER, 0, 0, 0, 0, DlgEditText);
        });
    }

    /// <summary>@5817-5822：弹 Guild + '输入你想从行会中删除的角色名。'</summary>
    private void GuildDelMemClick()
    {
        DialogSize = 1;
        MessageDlg(Guild + "输入你想从行会中删除的角色名。", MB.Ok | MB.Abort, res =>  // @5819
        {
            if (res != MR.Ok) return;
            if (DlgEditText.Length == 0) return;                                // @5820
            // @5821 SendGuildDelMem → CM_GUILDDELMEMBER + EncodeString(who)
            OnSendClientMessageBody?.Invoke(MsgId.CM_GUILDDELMEMBER, 0, 0, 0, 0, DlgEditText);
        });
    }

    /// <summary>@5824-5828 + @5638-5685：修改行会公告（DGuildEditNotice 帧 204 + Memo 571×246，上限 4000）</summary>
    private void GuildEditNoticeClick()
    {
        _guildEditHint = "[修改行会公告内容]";                                  // @5826
        // @5657 Memo.Lines.Assign(GuildNotice)；@5673-5677 空行补 ' ' 再写 #13；@5678 上限 4000
        ShowGuildEditNotice(_guildEditHint, GuildNotice, 4000, true, data =>
            OnSendClientMessageBody?.Invoke(MsgId.CM_GUILDUPDATENOTICE, 0, 0, 0, 0, data));   // @5827 SendGuildUpdateNotice
    }

    /// <summary>@5830-5834 + @5687-5738：修改成员等级职位（同一弹窗，内容 GuildMembers，上限 5000）</summary>
    private void GuildEditGradeClick()
    {
        _guildEditHint = "[修改行会成员的等级和职位。 # 警告 : 不能增加行会成员/删除行会成员。]"; // @5832
        if (GuildMembers.Count <= 0)                                           // @5693
        {
            MessageDlg("请点击 [成员名单]按钮以调出行会成员信息。", MB.Ok);      // @5694
            return;
        }
        // @5711 Memo.Lines.Assign(GuildMembers)；@5729 不补空格；@5731 上限 5000
        ShowGuildEditNotice(_guildEditHint, GuildMembers, 5000, false, data =>
            OnSendClientMessageBody?.Invoke(MsgId.CM_GUILDUPDATERANKINFO, 0, 0, 0, 0, data));   // @5833 SendGuildUpdateRankInfo
    }

    /// <summary>
    /// 台湾 <c>ShowGuildEditNotice</c>(@5638-5685) 与 <c>ShowGuildEditGrade</c>(@5687-5738) 的公共部分：
    /// 按 <c>d.Width/Height</c> 居中 → 摆 Memo(SurfaceX(Left+16)/SurfaceY(Top+36), 571×246) → 模态 →
    /// 取 <c>DMsgDlg.DialogResult</c>，<c>mrOk</c> 时拼行发给 <c>SendGuildUpdateNotice/Grade</c>。
    /// 台湾用阻塞 while + ProcessMessages；本地改完成回调（同 MessageDlg 的做法）。
    /// </summary>
    private void ShowGuildEditNotice(string hint, List<string> lines, int limit, bool blankPad, Action<string> onDone)
    {
        _guildEditHint = hint;                                                // @5868 画在 Top+291
        DGuildEditNotice.Left = (SCREEN_W - DGuildEditNotice.Width) / 2;           // @5647
        DGuildEditNotice.Top = (SCREEN_H - DGuildEditNotice.Height) / 2;            // @5648
        _memoText = string.Join("\r", lines);                                  // @5657/@5711
        _memoCaret = 0;                                                        // TMemo Lines.Assign 后 SelStart=0（从头显示）
        _memoScroll = 0;
        _guildEditLimit = limit;                                              // @5678 / @5731
        _guildEditBlankPad = blankPad;                                        // @5675 / @5729
        _guildEditDone = onDone;
        DMsgDlg.DialogResult = MR.None;                                       // 与 @5670 判据同源
        DGuildEditNotice.Visible = true;                                     // @5651 ShowModal（本地非阻塞）
        UiGlobal.ModalDWindow = DGuildEditNotice;                            // @870-875 ModalDWindow := self
        // 台湾 ShowModal 把窗口提到 Z 序最上；本地 DBackground 的子列表是按 AddChild 顺序画的，
        // 而 DGuildDlg 是 Floating（点击会 ChangeChildOrder 提到最上）→ 必须显式把弹窗压回最上。
        DBackground.ChangeChildOrder(DGuildEditNotice);

        // 对齐台湾 VCL TMemo：能用真 Windows 多行文本框就用它（点击定位/选区/Ctrl+C,V/滚轮/IME 候选窗全免费），
        // 拿不到窗口句柄时 _memoOverlayOn=false，回退到原来的自绘 Memo。
        int mx = DGuildEditNotice.SurfaceX(DGuildEditNotice.Left) + 16;       // @5707 SurfaceX(Left+16)
        int my = DGuildEditNotice.SurfaceY(DGuildEditNotice.Top) + 36;        // @5708 SurfaceY(Top+36)
        _memoOverlayOn = _memo.Ensure();
        if (_memoOverlayOn)
        {
            _memoVisible = false;                                            // 自绘框不再画，避免与真控件叠影
            _memo.Show(mx, my, 571, 246, _memoText);
        }
        else
        {
            _memoVisible = true;                                             // 回退：自绘 Memo
        }
    }

    /// <summary>把 overlay 里的文本收回 _memoText（关闭/提交时都走这里）</summary>
    private void SyncMemoFromOverlay()
    {
        if (!_memoOverlayOn || !_memo.Available) return;
        _memoText = _memo.GetText();
    }

    /// <summary>游戏退出时释放真控件（否则 WinForms 窗口句柄会残留到进程结束）</summary>
    public void DisposeMemoOverlay() => _memo.Dispose();

    /// <summary>关闭编辑弹窗时释放模态（台湾该窗口 Visible=false 后 ModalDWindow 由输入层自动置 nil）</summary>
    private void ClearGuildEditModal()
    {
        if (UiGlobal.ModalDWindow == DGuildEditNotice) UiGlobal.ModalDWindow = null;
    }

    /// <summary>台湾 <c>DGECloseClick</c>(@5874-5879)：关弹窗 + Memo 隐藏 + 结果 mrCancel</summary>
    private void GuildEditCloseClick()
    {
        SyncMemoFromOverlay();
        DGuildEditNotice.Visible = false;                                    // @5876
        _memoVisible = false;                                                // @5877
        if (_memoOverlayOn) _memo.Hide();
        _memoOverlayOn = false;
        DMsgDlg.DialogResult = MR.Cancel;                                    // @5878
        ClearGuildEditModal();
        _guildEditDone = null;
    }

    /// <summary>台湾 <c>DGEOkClick</c>(@5881-5885)：先走 CloseClick 再置 mrOk；
    /// 结果处理在本地的回调里（台湾在 ShowGuildEdit 的 while 之后）</summary>
    private void GuildEditOkClick()
    {
        SyncMemoFromOverlay();                                               // 先收回真控件里的文本
        string data = BuildGuildEditData();                                   // @5672-5677 / @5727-5730
        Action<string> cb = _guildEditDone;
        DGuildEditNotice.Visible = false;                                    // @5883 → @5876
        _memoVisible = false;                                                // @5877
        if (_memoOverlayOn) _memo.Hide();
        _memoOverlayOn = false;
        _guildEditDone = null;
        DMsgDlg.DialogResult = MR.Ok;                                        // @5884
        ClearGuildEditModal();
        if (data.Length > _guildEditLimit)                                    // @5678 / @5731
        {
            data = data.Substring(0, _guildEditLimit);
            DialogSize = 1;
            MessageDlg("由于句子太长，最后的部分被移除了。", MB.Ok);            // @5680 / @5733
        }
        cb?.Invoke(data);
    }

    /// <summary>@5673-5677（空行补空格）与 @5728-5730（不补）的拼行逻辑</summary>
    private string BuildGuildEditData()
    {
        string data = "";
        foreach (string line in _memoText.Split('\r'))
        {
            if (line.Length == 0 && _guildEditBlankPad)
                data += line + " \r";                                        // @5675 data + Lines[i] + ' ' + #13
            else
                data += line + "\r";                                         // @5676 / @5729 data + Lines[i] + #13
        }
        return data;
    }

    /// <summary>台湾 <c>DGuildEditNoticeDirectPaint</c>(@5854-5872)：背板 + TextOut(Left+18, Top+291, GuildEditHint) clSilver</summary>
    private void PaintGuildEditNotice(UiControl sender, SpriteBatch sb)
    {
        if (sender == null) return;
        int sx = sender.SurfaceX(sender.Left);
        int sy = sender.SurfaceY(sender.Top);

        if (sender.WLib != null)                                              // @5860-5862
        {
            Texture2D t = sender.WLib.GetTexture(_device, sender.FaceIndex);
            if (t != null) sb.Draw(t, new Vector2(sx, sy), Color.White);
        }

        if (_guildEditHint.Length > 0)                                        // @5864-5868
            DrawTextAt(sb, _guildEditHint, sx + 18, sy + 291, Silver);

        // 游戏内的编辑窗口可以被拖动（它是画出来的 Floating 控件，不是 Windows 窗口），
        // 所以每帧把它的当前位置同步给真控件；坐标没变时 MemoOverlay 直接返回，不跨线程。
        if (_memoOverlayOn) _memo.SetBounds(sx + 16, sy + 36, 571, 246);

        if (_memoVisible) PaintGuildMemo(sb, sx, sy);
    }

    /// <summary>
    /// 台湾 <c>Memo</c>：@641-646 创建（clBlack 底 / clWhite 字 / 10pt / bsSingle / Visible=FALSE），
    /// @5707-5710 运行时摆到 <c>SurfaceX(Left+16)</c> / <c>SurfaceY(Top+36)</c>，571×246。
    /// 本地用 1×1 白纹理画黑底 + 灰框，白字逐行（行距 14，与消息框一致），带闪烁光标与自动滚动。
    /// </summary>
    private void PaintGuildMemo(SpriteBatch sb, int sx, int sy)
    {
        if (_px == null) return;
        const int MW = 571, MH = 246, LINE = 14, PADX = 3, PADY = 2;
        int mx = sx + 16, my = sy + 36;                                       // @5707-5708

        sb.Draw(_px, new Rectangle(mx, my, MW, MH), new Color(0, 0, 0, 255)); // @643 Color := clBlack
        Color border = new Color(0xC0, 0xC0, 0xC0);                           // @645 bsSingle
        sb.Draw(_px, new Rectangle(mx, my, MW, 1), border);
        sb.Draw(_px, new Rectangle(mx, my + MH - 1, MW, 1), border);
        sb.Draw(_px, new Rectangle(mx, my, 1, MH), border);
        sb.Draw(_px, new Rectangle(mx + MW - 1, my, 1, MH), border);

        GdiFont f = UiGlobal.Font;                                            // @643 Font.Size := 10 → 本地 12px
        if (f == null) return;

        int visRows = (MH - PADY * 2) / LINE;
        string[] rows = _memoText.Split('\r');

        // 光标所在行（决定滚动位置）
        int caretRow = 0, acc = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            if (_memoCaret <= acc + rows[i].Length) { caretRow = i; break; }
            acc += rows[i].Length + 1;
            caretRow = i;
        }
        if (caretRow < _memoScroll) _memoScroll = caretRow;
        else if (caretRow >= _memoScroll + visRows) _memoScroll = caretRow - visRows + 1;
        if (_memoScroll < 0) _memoScroll = 0;

        for (int r = 0; r < visRows && _memoScroll + r < rows.Length; r++)
        {
            string line = rows[_memoScroll + r];
            if (line.Length == 0) continue;
            f.Draw(sb, line, mx + PADX, my + PADY + r * LINE, Color.White);    // @643 Font.Color := clWhite
        }

        // TMemo 自带闪烁光标（约 500ms 周期，与 TEdit 同规则）
        if ((Environment.TickCount / 500) % 2 == 0)
        {
            int cr = caretRow - _memoScroll;
            if (cr < 0 || cr >= visRows) return;
            string head = rows[caretRow];
            int col = _memoCaret - acc;
            if (col < 0) col = 0;
            if (col > head.Length) col = head.Length;
            int cx = mx + PADX + (int)f.MeasureWidth(head.Substring(0, col));
            sb.Draw(_px, new Rectangle(cx, my + PADY + cr * LINE, 1, 13), Color.White);
        }
    }

    /// <summary>Memo 是否处于编辑态（Game1 用它接管键盘；台湾 Memo 有焦点即编辑）</summary>
    public bool MemoActive => DGuildEditNotice != null && DGuildEditNotice.Visible
                              && (_memoVisible || _memoOverlayOn);

    /// <summary>
    /// TMemo 点击定位：把屏幕点击坐标换算成字符索引（台湾 TMemo 由 VCL 自带头定位逻辑，
    /// 本地自绘框必须自己算——此前只有方向键/退格在动 _memoCaret，鼠标点正文永远停在第一位）。
    /// 命中 Memo 矩形返回 true 并吞掉该点击。
    /// </summary>
    private bool MemoClickToCaret(int x, int y)
    {
        const int MW = 571, MH = 246, LINE = 14, PADX = 3, PADY = 2;
        int mx = DGuildEditNotice.SurfaceX(DGuildEditNotice.Left) + 16;      // @5707 SurfaceX(Left+16)
        int my = DGuildEditNotice.SurfaceY(DGuildEditNotice.Top) + 36;       // @5708 SurfaceY(Top+36)
        if (x < mx || x >= mx + MW || y < my || y >= my + MH) return false;

        int visRows = (MH - PADY * 2) / LINE;
        int r = (y - my - PADY) / LINE;
        if (r < 0) r = 0;
        if (r > visRows - 1) r = visRows - 1;

        string[] rows = _memoText.Split('\r');
        int row = _memoScroll + r;
        if (row < 0) row = 0;
        if (row > rows.Length - 1) row = rows.Length - 1;

        int acc = 0;
        for (int i = 0; i < row; i++) acc += rows[i].Length + 1;              // '\r' 也算一个字符

        int col = 0;
        string line = rows[row];
        GdiFont f = UiGlobal.Font;
        if (f != null)
        {
            float px = x - (mx + PADX);                                       // 相对行首的像素
            float w = 0;
            for (int k = 0; k < line.Length; k++)
            {
                float cw = f.MeasureWidth(line.Substring(k, 1));
                if (w + cw / 2f > px) break;                                  // 过了字符中点就停在它前面
                w += cw;
                col = k + 1;
            }
        }
        _memoCaret = acc + col;
        return true;
    }

    /// <summary>Memo 字符输入（TMemo 无 MaxLength；台湾 @643 只设了字体与颜色）</summary>
    public bool MemoInput(char c)
    {
        if (!MemoActive) return false;
        // 真控件模式下字符由 TextBox 自己收（焦点在它身上，SDL 收不到按键）；
        // 这里只负责把输入吞掉，防止焦点竞态的瞬间字符又流进聊天框。
        if (_memoOverlayOn) return true;
        if (c < ' ') return false;
        if (_memoCaret < 0) _memoCaret = 0;
        if (_memoCaret > _memoText.Length) _memoCaret = _memoText.Length;
        _memoText = _memoText.Insert(_memoCaret, c.ToString());
        _memoCaret++;
        return true;
    }

    /// <summary>Memo 退格</summary>
    public bool MemoBackspace()
    {
        if (!MemoActive) return false;
        if (_memoOverlayOn) return true;                                       // 真控件自己处理
        if (_memoCaret > 0 && _memoText.Length > 0)
        {
            _memoText = _memoText.Remove(_memoCaret - 1, 1);
            _memoCaret--;
        }
        return true;
    }

    /// <summary>
    /// Memo 回车/删除键（Taiwan TMemo 内 Enter 是**换行**，不提交；提交只由 DGEOk 按钮触发，
    /// 因为 dfm 里没有为 DGuildEditNotice 绑 KeyDown）。左移光标供编辑用。
    /// </summary>
    public bool MemoKeyDown(int vk)
    {
        if (!MemoActive) return false;
        if (_memoOverlayOn) return true;                                       // 真控件自己处理方向键/回车等
        switch (vk)
        {
            case 13:                                                          // Enter → 插入换行
                if (_memoCaret >= 0 && _memoCaret <= _memoText.Length)
                {
                    _memoText = _memoText.Insert(_memoCaret, "\r");
                    _memoCaret++;
                }
                return true;
            case 8:  return MemoBackspace();
            case 37: if (_memoCaret > 0) _memoCaret--; return true;            // ←
            case 39: if (_memoCaret < _memoText.Length) _memoCaret++; return true;  // →
            case 38:                                                            // ↑ 上一行同列
            case 40:                                                            // ↓ 下一行同列
                MoveMemoCaretLine(vk == 38 ? -1 : 1);
                return true;
            default: return true;                                               // Memo 有焦点时吞掉其余键
        }
    }

    private void MoveMemoCaretLine(int dir)
    {
        string[] rows = _memoText.Split('\r');
        int caretRow = 0, acc = 0, col = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            if (_memoCaret <= acc + rows[i].Length) { caretRow = i; col = _memoCaret - acc; break; }
            acc += rows[i].Length + 1;
            caretRow = i; col = _memoCaret - acc;
        }
        int nr = caretRow + dir;
        if (nr < 0 || nr >= rows.Length) return;
        int nacc = 0;
        for (int i = 0; i < nr; i++) nacc += rows[i].Length + 1;
        int ncol = col > rows[nr].Length ? rows[nr].Length : col;
        _memoCaret = nacc + ncol;
    }

    // ============================ 交易窗 DDealDlg / DDealRemoteDlg ============================
    // 台湾证据：FState.pas @5058-5080 OpenDealDlg / @5082-5089 CloseDealDlg / @5091-5110 DDealOkClick /
    // @5112-5118 DDealCloseClick / @5120-5137 两窗口 DirectPaint / @5167-5201 DDGridGridSelect /
    // @5203-5221 + @5234-5252 两栅格 Paint / @5223-5232 + @5254-5263 MouseMove /
    // @5265-5271 DealZeroGold / @5273-5310 DDGoldClick / @5158-5165 DealItemReturnBag；
    // ClFunc.pas @287-297 AddDealItem / @299-309 DelDealItem / @311-320 MoveDealItemToBag。

    /// <summary>
    /// @5058-5080 OpenDealDlg。**注意 @5062-5065 会覆盖 @1665-1666 的初始坐标**：
    /// 对方侧 (464,0)、自己侧 (464, 175-15=160)，两窗上下叠在屏幕右侧中部。
    /// @5066-5068 同时把 DItemBag 摆到 (0,0) 并置可见 —— 交易期间必须能看见背包才能往里拖。
    /// </summary>
    public void OpenDealDlg()
    {
        DDealRemoteDlg.Left = SCREEN_W - 236 - 100;                 // @5062 = 464
        DDealRemoteDlg.Top = 0;                                     // @5063
        DDealDlg.Left = SCREEN_W - 236 - 100;                       // @5064 = 464
        DDealDlg.Top = DDealRemoteDlg.Height - 15;                  // @5065 = 175-15 = 160
        DItemBag.Left = 0;                                          // @5066
        DItemBag.Top = 0;                                           // @5067
        DItemBag.SetVisible(true);                                  // @5068
        DDealDlg.Visible = true;                                    // @5069
        DDealRemoteDlg.Visible = true;                              // @5070

        for (int i = 0; i < DealItems.Length; i++) DealItems[i].SetEmpty();            // @5072 FillChar(DealItems, *10, #0)
        for (int i = 0; i < DealRemoteItems.Length; i++) DealRemoteItems[i].SetEmpty(); // @5073 FillChar(DealRemoteItems, *20, #0)
        DealGold = 0;                                               // @5074
        DealRemoteGold = 0;                                         // @5075
        _boDealEnd = false;                                         // @5076
        ArrangeItemBag();                                           // @5079
        // 本地补：两窗都是 Floating，点过行会/背包等其他 Floating 窗后会被压在下面，
        // 开窗时显式提到最上（等价 @5069-5070 的可见性变化在 VCL 里带来的 Z 序）
        DBackground.ChangeChildOrder(DDealRemoteDlg);
        DBackground.ChangeChildOrder(DDealDlg);
        Dbg($"[Deal] open self=({DDealDlg.SurfaceX(DDealDlg.Left)},{DDealDlg.SurfaceY(DDealDlg.Top)}) {DDealDlg.Width}x{DDealDlg.Height} " +
            $"remote=({DDealRemoteDlg.SurfaceX(DDealRemoteDlg.Left)},{DDealRemoteDlg.SurfaceY(DDealRemoteDlg.Top)}) {DDealRemoteDlg.Width}x{DDealRemoteDlg.Height} " +
            $"ok=({DDealOk.SurfaceX(DDealOk.Left)},{DDealOk.SurfaceY(DDealOk.Top)}) close=({DDealClose.SurfaceX(DDealClose.Left)},{DDealClose.SurfaceY(DDealClose.Top)}) " +
            $"gold=({DDGold.SurfaceX(DDGold.Left)},{DDGold.SurfaceY(DDGold.Top)}) rgold=({DDRGold.SurfaceX(DDRGold.Left)},{DDRGold.SurfaceY(DDRGold.Top)}) " +
            $"grid0=({DDGrid.SurfaceX(DDGrid.Left)},{DDGrid.SurfaceY(DDGrid.Top)}) rgrid0=({DDRGrid.SurfaceX(DDRGrid.Left)},{DDRGrid.SurfaceY(DDRGrid.Top)}) who={DealWho}");
    }

    /// <summary>@5082-5089 CloseDealDlg：两窗一起关，末尾恒 ArrangeItemBag（@5088）。</summary>
    public void CloseDealDlg()
    {
        DDealDlg.Visible = false;                                   // @5084
        DDealRemoteDlg.Visible = false;                             // @5085
        ArrangeItemBag();                                           // @5088
    }

    /// <summary>
    /// @5091-5110 DDealOkClick：4 秒节流（@5095）→ SendDealEnd（@5097）+ dealactiontime=+4000（@5098）
    /// + BoDealEnd:=TRUE（@5099）。@5101-5107：若手上还拿着交易格里的物品（mi ∈ [-29..-20]），
    /// 先 AddDealItem 放回交易格再清手 —— 否则确认后物品会凭空消失。
    /// </summary>
    private void DealOkClick()
    {
        if (Environment.TickCount <= _dealActionTime) return;        // @5095
        OnSendClientMessage?.Invoke(MsgId.CM_DEALEND, 0, 0, 0, 0);   // @5097 SendDealEnd
        _dealActionTime = Environment.TickCount + 4000;             // @5098
        _boDealEnd = true;                                          // @5099
        if (Inv != null && Inv.ItemMoving)                          // @5101
        {
            int mi = Inv.MovingIndex;                               // @5102
            if (mi <= -20 && mi > -30)                              // @5103
            {
                AddDealItem(Inv.MovingItem);                        // @5104
                Inv.ItemMoving = false;                             // @5105
                Inv.MovingItem.S.Name = "";                         // @5106
            }
        }
    }

    /// <summary>@5112-5118 DDealCloseClick：4 秒节流（@5114）→ CloseDealDlg（@5115）+ SendCancelDeal（@5116）。</summary>
    private void DealCloseClick()
    {
        if (Environment.TickCount <= _dealActionTime) return;        // @5114
        CloseDealDlg();                                             // @5115
        OnSendClientMessage?.Invoke(MsgId.CM_DEALCANCEL, 0, 0, 0, 0);   // @5116 SendCancelDeal
    }

    /// <summary>@5265-5271 DealZeroGold：仅在交易未结束且 DealGold&gt;0 时发 SendChangeDealGold(0)，
    /// DealGold 本身等服务器 684/685 回包才改。</summary>
    private void DealZeroGold()
    {
        if (_boDealEnd || DealGold <= 0) return;                    // @5267
        _dealActionTime = Environment.TickCount + 4000;             // @5268
        OnSendClientMessage?.Invoke(MsgId.CM_DEALCHGGOLD, 0, 0, 0, 0);   // @5269 SendChangeDealGold(0)
    }

    /// <summary>@5158-5165 DealItemReturnBag：交易未结束时只发 SendDelDealItem（@5162）+ 4 秒节流（@5163），
    /// 本地不移除 —— 等服务器回包才真正从 DealItems 里删（DelDealItem @ClFunc 299-309）。</summary>
    private void DealItemReturnBag(ClientItem mitem)
    {
        if (_boDealEnd) return;                                     // @5160
        _dealActionTime = Environment.TickCount + 4000;             // @5163
        OnSendClientMessageBody?.Invoke(MsgId.CM_DEALDELITEM, mitem.MakeIndex, 0, 0, 0, mitem.S.Name);  // @5162
    }

    /// <summary>ClFunc.pas @287-297 AddDealItem：找 DealItems 第一个空格填入（for i:=0 to 10-1）。</summary>
    private void AddDealItem(ClientItem ci)
    {
        for (int i = 0; i < 10; i++)                                // @291
        {
            if (DealItems[i].S.Empty)                              // @292
            {
                DealItems[i] = ci.Clone();                         // @293 记录值赋值
                // 台湾 @5084 AddDealItem 本身不发音；只有对方放进交易格（@5120 SM_DEALREMOTEADDITEM）才播 s_deal_additem
                break;
            }
        }
    }

    /// <summary>
    /// @5167-5201 DDGridGridSelect。手上物品的 Index 约定（@592-598 注释）：
    /// 0..n 背包格、-1..-8 装备槽、-97 交易金币（自己拿在手上）、-98 背包金币钮拿起的金币、
    /// **-20..-29 交易格**（@5179 写 -idx-20，@5103/@5186 判 [-29..-20]）。
    /// @5186 的 Delphi 运算符优先级是 `(mi>=0) or ((mi<=-20) and (mi>-30))` —— and 先于 or。
    /// </summary>
    private void DealGridSelect(int col, int row)
    {
        if (Inv == null) return;
        if (_boDealEnd || Environment.TickCount <= _dealActionTime) return;  // @5173
        int idx = col + row * DDGrid.ColCount;                       // @5175
        if (idx < 0 || idx >= 10) return;                           // @5176 idx in [0..9]

        if (!Inv.ItemMoving)                                        // @5174
        {
            if (DealItems[idx].S.Empty) return;                     // @5177
            Inv.ItemMoving = true;                                  // @5178
            Inv.MovingIndex = -idx - 20;                            // @5179
            Inv.MovingItem = DealItems[idx].Clone();                // @5180
            DealItems[idx].SetEmpty();                              // @5181 DealItems[idx].S.Name := ''
            // @5182 ItemClickSound(MovingItem.Item.S) —— 拿起的是这一格的原物品，播它的点击音
            ItemClickSound(Inv.MovingItem.S.StdMode, Inv.MovingItem.S.Name);
        }
        else
        {
            int mi = Inv.MovingIndex;                               // @5185
            if (mi >= 0 || (mi <= -20 && mi > -30))                 // @5186
            {
                Inv.ItemMoving = false;                             // @5188
                ItemClickSound(Inv.MovingItem.S.StdMode, Inv.MovingItem.S.Name); // @5187
                if (mi >= 0)                                        // @5189
                {
                    // @5190 `DealDlgItem := MovingItem.Item;` —— 服务端只回一个空的 SM_DEALADDITEM_OK，
                    // 物品本体必须由客户端自己扣在 DealDlgItem 上，OK 到达时 DealAddItemOk 才有东西可落地。
                    // 本地原先漏了这一句，DealDlgItem 恒空 → 服务端确实回了 OK（日志 16:27:10/50/51 三包 675），
                    // 但交易格一个都不显示。
                    DealDlgItem = Inv.MovingItem.Clone();
                    _dealActionTime = Environment.TickCount + 4000; // @5192
                    OnSendClientMessageBody?.Invoke(MsgId.CM_DEALADDITEM, Inv.MovingItem.MakeIndex, 0, 0, 0, Inv.MovingItem.S.Name);  // @5191
                    // 服务器回 SM_DEALADDITEM_OK@675 才 AddDealItem（DealAddItemOk）
                }
                else
                    AddDealItem(Inv.MovingItem);                    // @5194（mi ∈ [-29..-20] 放回交易格）
                Inv.MovingItem.S.Name = "";                         // @5195
            }
            if (mi == -98) DealGoldClickInner();                    // @5197 走 DDGoldClick(self,0,0)
        }
        ArrangeItemBag();                                           // @5199
    }

    /// <summary>@5203-5221 DDGridGridPaint：idx=ACol+ARow*ColCount，
    /// 画在 `Rect.Left+(36-w)/2-1` / `Rect.Top+(33-h)/2+1`（注意 -1 / +1 的错位）。</summary>
    private void PaintDealGrid(UiGrid sender, int col, int row, Rectangle rc, bool selected, SpriteBatch sb)
    {
        if (_bagItem == null) return;
        int idx = col + row * sender.ColCount;                       // @5209
        if (idx < 0 || idx >= 10) return;                           // @5210 idx in [0..9]
        ClientItem it = DealItems[idx];
        if (it.S.Empty) return;                                     // @5211
        DrawGridItem(sender, rc, it, sb);                           // @5212-5218
    }

    /// <summary>@5234-5252 DDRGridGridPaint：容量 20（@5241 idx in [0..19]），
    /// 但可视只有 @1671 / @5246 的 33*2 = 2 行 → 本地只画得到前 10 格（台湾靠 TGrid 自带滚动条翻到后 10 格）。</summary>
    private void PaintDealRemoteGrid(UiGrid sender, int col, int row, Rectangle rc, bool selected, SpriteBatch sb)
    {
        if (_bagItem == null) return;
        int idx = col + row * sender.ColCount;                       // @5240
        if (idx < 0 || idx >= 20) return;                           // @5241 idx in [0..19]
        ClientItem it = DealRemoteItems[idx];
        if (it.S.Empty) return;                                     // @5242
        DrawGridItem(sender, rc, it, sb);                           // @5243-5249
    }

    /// <summary>@5215-5218 / @5246-5249 共用的贴图公式（两栅格一字不差）。</summary>
    private void DrawGridItem(UiGrid g, Rectangle rc, ClientItem it, SpriteBatch sb)
    {
        int looks = it.S.Looks;
        if (looks < 0 || looks >= _bagItem.ImageCount) return;
        WilFrame f = _bagItem.GetFrame(looks);
        Texture2D t = _bagItem.GetTexture(_device, looks);
        if (t == null) return;
        int x = g.SurfaceX(rc.Left + (g.ColWidth - f.Width) / 2 - 1);    // @5215
        int y = g.SurfaceY(rc.Top + (g.RowHeight - f.Height) / 2 + 1);   // @5216
        sb.Draw(t, new Vector2(x, y), Color.White);
    }

    /// <summary>@5223-5232 / @5254-5263 GridMouseMove：把该格物品塞进 MouseItem（供悬停提示）。</summary>
    private void DealGridMouseMove(int col, int row, bool remote)
    {
        if (Inv == null) return;
        if (remote)
        {
            int idx = col + row * DDRGrid.ColCount;                  // @5259
            if (idx >= 0 && idx < 20) Inv.MouseItem = DealRemoteItems[idx].Clone();  // @5260-5261
        }
        else
        {
            int idx = col + row * DDGrid.ColCount;                   // @5228
            if (idx >= 0 && idx < 10) Inv.MouseItem = DealItems[idx].Clone();        // @5229-5230
        }
    }

    /// <summary>
    /// @5273-5310 DDGoldClick。两条路：
    /// ① 手上空 → DealGold&gt;0 时把金币「拿起」（Index=-97）；
    /// ② 手上有金币（-97 或 -98）→ 若是 -98（背包金币钮拿起的）则弹「你想支付多少金币？」，
    ///    校验 `dgold &lt;= DealGold+Myself.Gold and dgold &gt; 0` 后发 SendChangeDealGold；
    ///    -97（从交易格拿起）则只清手 = 撤销拿取，金币数不变。末行 @5305-5306 恒清手。
    /// </summary>
    private void DealGoldClickInner()
    {
        if (_me == null) return;                                    // @5278
        if (_boDealEnd || Environment.TickCount <= _dealActionTime) return;  // @5279

        if (!Inv.ItemMoving)                                        // @5280
        {
            if (DealGold > 0)                                       // @5281
            {
                PlaySnd(SoundSystem.s_money);                       // @5282
                Inv.ItemMoving = true;                              // @5283
                Inv.MovingIndex = -97;                              // @5284 交易金币
                Inv.MovingItem.SetEmpty();
                Inv.MovingItem.S.Name = "金币";                      // @5285
            }
            return;                                                 // 原式 else 外无语句
        }

        if (Inv.MovingIndex == -97 || Inv.MovingIndex == -98)        // @5288
        {
            if (Inv.MovingIndex == -98)                             // @5289
            {
                if (Inv.MovingItem.S.Name == "金币")                // @5290
                {
                    DialogSize = 1;                                 // @5292
                    Inv.ItemMoving = false;                         // @5293
                    Inv.MovingItem.S.Name = "";                     // @5294
                    MessageDlg("你想支付多少金币？", MB.Ok | MB.Abort, r =>   // @5295
                    {
                        if (r != MR.Ok) return;
                        string valstr = GetValidStrVal(DlgEditText, ' ');     // @5296
                        int dgold;                                            // @5297 Str_ToInt(valstr, 0)
                        if (!int.TryParse(valstr, out dgold)) dgold = 0;
                        if (dgold <= DealGold + _me.Gold && dgold > 0)         // @5298
                        {
                            _dealActionTime = Environment.TickCount + 4000;  // @5300
                            OnSendClientMessage?.Invoke(MsgId.CM_DEALCHGGOLD, dgold, 0, 0, 0);   // @5299 SendChangeDealGold
                        }
                    });
                    return;
                }
            }
            Inv.ItemMoving = false;                                 // @5305
            Inv.MovingItem.S.Name = "";                             // @5306
        }
    }

    /// <summary>@5139-5156 DDealDlgDirectPaint：背板 + 金币(@Left+64,Top+196-65) + 自己名字
    /// （@Left+59+(106-TextWidth) div 2, @Top+3+3）。</summary>
    private void PaintDealDlg(UiControl sender, SpriteBatch sb)
    {
        UiWindow w = DDealDlg;
        DrawImg(sb, IMG_DEAL_SELF, w.SurfaceX(w.Left), w.SurfaceY(w.Top));            // @5144-5147
        DrawTextAt(sb, GetGoldStr(DealGold),
                   w.SurfaceX(w.Left + 64), w.SurfaceY(w.Top + 196 - 65), Color.White); // @5151
        string nm = _me == null ? "" : (_me.UserName != "" ? _me.UserName : _me.Name);  // @5152 FrmMain.CharName
        int nw = (int)MeasureWidth(nm);
        DrawTextAt(sb, nm,
                   w.SurfaceX(w.Left + 59 + (106 - nw) / 2), w.SurfaceY(w.Top + 3) + 3, Color.White);
    }

    /// <summary>@5120-5137 DDealRemoteDlgDirectPaint：同上，金币用 DealRemoteGold、名字用 DealWho。</summary>
    private void PaintDealRemoteDlg(UiControl sender, SpriteBatch sb)
    {
        UiWindow w = DDealRemoteDlg;
        DrawImg(sb, IMG_DEAL_REMOTE, w.SurfaceX(w.Left), w.SurfaceY(w.Top));          // @5125-5128
        DrawTextAt(sb, GetGoldStr(DealRemoteGold),
                   w.SurfaceX(w.Left + 64), w.SurfaceY(w.Top + 196 - 65), Color.White); // @5132
        int nw = (int)MeasureWidth(DealWho);
        DrawTextAt(sb, DealWho,
                   w.SurfaceX(w.Left + 59 + (106 - nw) / 2), w.SurfaceY(w.Top + 3) + 3, Color.White); // @5133
    }

    // ================= DSellDlg 三模式（dmSell / dmRepair / dmStorage）=================
    // 台湾 FState.pas @4232-4246 打开、@4264-4270 关闭、@4633-4733 六个回调；
    // 三入口在 ClMain.pas @5874-5880 / @5882-5888 / @5890-5896。

    /// <summary>
    /// 台湾 <c>ClMain.pas @5874-5896</c> 三个 <c>ClientGetSendUser*</c> 入口的共同落点：
    /// 都是「<c>CloseDSellDlg</c> → 记 <c>CurMerchant</c> → 设 <c>SpotDlgMode</c> → <c>ShowShopSellDlg</c>」。
    /// </summary>
    /// <param name="mode">dmSell 卖出 / dmRepair 修理 / dmStorage 寄存</param>
    /// <param name="merchant">台湾 <c>CurMerchant</c>（商人 NPC 索引）；本地无网络层，仅存值</param>
    public void ShowShopSellDlg(SpotDlgMode mode, int merchant)
    {
        CloseSellDlg();                                   // @5876 / @5884 / @5892
        CurMerchant = merchant;                            // @5877 / @5885 / @5893
        SellMode = mode;                                   // @5878 / @5886 / @5894

        DSellDlg.Left = 260;                               // @4234（覆盖 @1560 的 328）
        DSellDlg.Top = 176;                                // @4235（覆盖 @1561 的 163）
        DSellDlg.SetVisible(true);                         // @4236
        DMenuDlg.SetVisible(false);                        // @4238 DMenuDlg.Visible := FALSE（买卖窗互斥，此前漏了这句）

        DItemBag.Left = 475;                               // @4240
        DItemBag.Top = 0;                                  // @4241
        DItemBag.SetVisible(true);                         // @4242

        _lastestClickTime = Environment.TickCount;         // @4244 LastestClickTime := GetTickCount
        SellPriceStr = "";                                 // @4245
        Dbg($"[Sell] open mode={mode} merchant={merchant} left={DSellDlg.Left} top={DSellDlg.Top} " +
            $"ok=({DSellDlg.Left + DSellDlgOk.Left},{DSellDlg.Top + DSellDlgOk.Top}) " +
            $"close=({DSellDlg.Left + DSellDlgClose.Left},{DSellDlg.Top + DSellDlgClose.Top}) " +
            $"spot=({DSellDlg.Left + DSellDlgSpot.Left},{DSellDlg.Top + DSellDlgSpot.Top})");
    }

    /// <summary>
    /// 台湾 <c>FState.pas @4264-4270 CloseDSellDlg</code>：关窗 + **格里的物品回背包** + 清格。
    /// 这一点和交易窗相反（<c>CloseDealDlg @5084-5085</c> 不动背包、也不退物品）。
    /// </summary>
    public void CloseSellDlg()
    {
        DSellDlg.SetVisible(false);                        // @4266
        if (!SellDlgItem.S.Empty) AddItemBag(SellDlgItem);  // @4267-4268 有货就 AddItemBag 回去
        SellDlgItem.SetEmpty();                            // @4269 SellDlgItem.S.Name := ''
    }

    /// <summary>@4633-4657 DSellDlgDirectPaint：帧 392 背板 + 标题行「actionname + SellPriceStr」@(Left+8, Top+6)。</summary>
    private void PaintSellDlg(UiControl sender, SpriteBatch sb)
    {
        UiWindow w = DSellDlg;
        if (TryQueryPrice()) { }                                           // @3648-3656 主循环询价（本地挂在绘制帧上）
        DrawImg(sb, IMG_SELL, w.SurfaceX(w.Left), w.SurfaceY(w.Top));          // @4640-4642
        string actionname = SellMode switch                              // @4647-4652
        {
            SpotDlgMode.dmSell => "卖： ",
            SpotDlgMode.dmRepair => "修理： ",
            _ => " 托管物品",                                              // dmStorage
        };
        DrawTextAt(sb, actionname + SellPriceStr,
                   w.SurfaceX(w.Left + 8), w.SurfaceY(w.Top + 6), Color.White); // @4653
    }

    /// <summary>@4698-4712 DSellDlgSpotDirectPaint：物品在 61×52 按钮里居中（(W-w)div2 / (H-h)div2）。</summary>
    private void PaintSellSpot(UiControl sender, SpriteBatch sb)
    {
        if (SellDlgItem.S.Empty) return;                                   // @4703
        int looks = SellDlgItem.S.Looks;
        if (looks < 0 || looks >= _bagItem.ImageCount) return;
        WilFrame f = _bagItem.GetFrame(looks);                             // @4704 WBagItem.Images[Looks]
        Texture2D t = _bagItem.GetTexture(_device, looks);
        if (t == null) return;
        UiButton w = DSellDlgSpot;
        int x = w.SurfaceX(w.Left + (w.Width - f.Width) / 2);              // @4707
        int y = w.SurfaceY(w.Top + (w.Height - f.Height) / 2);             // @4708
        sb.Draw(t, new Vector2(x, y), Color.White);                        // @4709
    }

    /// <summary>@4714-4718 DSellDlgSpotMouseMove：悬停把格里的物品交给 MouseItem（背包窗三行提示用）。</summary>
    private void SellSpotMouseMove()
    {
        if (Inv != null) Inv.MouseItem = SellDlgItem.Clone();              // @4717 MouseItem := SellDlgItem
    }

    /// <summary>
    /// @4664-4696 DSellDlgSpotClick：点卖出格。
    /// 未持物 → 把格里那件拿起（<c>MovingItem.Index := -99</c>，sell 专用索引，与交易格 -20..-29 不重叠）；
    /// 持物 → <c>-97/-98</code>（装备槽/金币）直接 exit，其余（背包格或 -99）落到格里，
    /// 格里有货就交换并保持 -99（继续持有），否则放下并 <c>ItemMoving := FALSE</c>；
    /// 两条路径末尾都置 <c>BoQueryPrice</c> 让主循环 500ms 后询价（@4691-4692）。
    /// </summary>
    private void SellSpotClick()
    {
        SellPriceStr = "";                                                 // @4668
        if (Inv == null) return;

        if (!Inv.ItemMoving)                                               // @4669
        {
            if (!SellDlgItem.S.Empty)                                      // @4670
            {
                ItemClickSound(SellDlgItem.S.StdMode, SellDlgItem.S.Name); // @4671
                Inv.ItemMoving = true;                                     // @4672
                Inv.MovingIndex = -99;                                     // @4673 sell 专用索引
                Inv.MovingItem = SellDlgItem.Clone();                      // @4674
                SellDlgItem.SetEmpty();                                    // @4675
            }
            return;
        }

        // @4678 装备槽(-97) / 金币(-98) 不允许放进卖出格
        if (Inv.MovingIndex == -97 || Inv.MovingIndex == -98) return;

        if (Inv.MovingIndex >= 0 || Inv.MovingIndex == -99)                // @4679
        {
            ItemClickSound(Inv.MovingItem.S.StdMode, Inv.MovingItem.S.Name); // @4680
            if (!SellDlgItem.S.Empty)                                      // @4681 格里有货 → 交换
            {
                ClientItem temp = SellDlgItem.Clone();                     // @4682 temp := SellDlgItem
                CopyItemInto(SellDlgItem, Inv.MovingItem);                 // @4683 SellDlgItem := MovingItem.Item
                Inv.MovingIndex = -99;                                     // @4684 手上仍是 -99
                Inv.MovingItem = temp;                                     // @4685 MovingItem.Item := temp
            }
            else                                                           // @4686-4690 放下
            {
                CopyItemInto(SellDlgItem, Inv.MovingItem);                 // @4687
                Inv.MovingItem.SetEmpty();                                 // @4688
                Inv.ItemMoving = false;                                    // @4689
            }
            _boQueryPrice = true;                                          // @4691 BoQueryPrice := TRUE
            _queryPriceTime = Environment.TickCount;                       // @4692
        }
    }

    /// <summary>
    /// @4720-4733 DSellDlgOkClick：空格 exit → 5 秒节流（<c>GetTickCount &lt; LastestClickTime</c>）
    /// → 按 <c>SpotDlgMode</c> 发 <c>SendSellItem/SendRepairItem/SendStorageItem</c>
    /// → 把物品转交 <c>SellDlgItemSellWait</c> 等回包（本地直接模拟回包，见 <see cref="SimulateSellResponse"/>）。
    /// </summary>
    private void SellOkClick()
    {
        if (SellDlgItem.S.Empty && _sellDlgWait.S.Empty) return;            // @4722
        if (Environment.TickCount < _lastestClickTime) return;              // @4723

        // @4724-4728 三选一分包：CurMerchant + Loword/Hiword(MakeIndex) + 物品名
        int mi = SellDlgItem.MakeIndex;
        ushort lo = (ushort)(mi & 0xFFFF), hi = (ushort)((mi >> 16) & 0xFFFF);
        ushort ident = SellMode == SpotDlgMode.dmSell ? MsgId.CM_USERSELLITEM
                     : SellMode == SpotDlgMode.dmRepair ? MsgId.CM_USERREPAIRITEM
                     : MsgId.CM_USERSTORAGEITEM;
        OnSendClientMessageBody?.Invoke(ident, CurMerchant, lo, hi, 0, SellDlgItem.S.Name);
        Dbg($"[Sell] → ident={ident} merchant={CurMerchant} item={SellDlgItem.S.Name} idx={mi}");

        CopyItemInto(_sellDlgWait, SellDlgItem);                            // @4729 SellWait := SellDlgItem
        SellDlgItem.SetEmpty();                                            // @4730
        _lastestClickTime = Environment.TickCount + 5000;                  // @4731
        SellPriceStr = "";                                                 // @4732
        // 结果一律等服务端 648/649、669/670、701/702/703 回包
    }

    /// <summary>把 <paramref name="src"/> 的值拷进已有的 <paramref name="dst"/>（本地字段是 readonly 引用，不能整体赋值）。</summary>
    private static void CopyItemInto(ClientItem dst, ClientItem src)
    {
        dst.S = src.S.Copy();
        dst.MakeIndex = src.MakeIndex;
        dst.Dura = src.Dura;
        dst.DuraMax = src.DuraMax;
    }

    // ================= 四十：商人对话窗 DMerchantDlg（富文本链接）=================

    /// <summary>
    /// 台湾 <c>ClMain.pas @5789-5803 ClientGetMerchantSay</c>：换商人先 <c>ResetMenuDlg + CloseMDlg</c>，
    /// 再从 <c>saying</c> 里按 '/' 切出 NPC 名，最后 <c>ShowMDlg(face, npcname, 剩余)</c>。
    /// </summary>
    public void ClientGetMerchantSay(int merchant, int face, string saying)
    {
        if (CurMerchant != merchant)                                   // @5795
        {
            CurMerchant = merchant;                                    // @5796
            ResetMenuDlg();                                            // @5797
            CloseMDlg();                                               // @5798
        }
        string npcname;
        saying = GetValidStr3(saying, out npcname, '/');                // @5801
        ShowMDlg(face, npcname, saying);                               // @5802
    }

    /// <summary>@4166-4183 ShowMDlg：记脸/名/正文 → 开窗 → 背包挪 (475,0) → 清点击区 → 重记开关置位。</summary>
    public void ShowMDlg(int face, string mname, string msgstr)
    {
        DMerchantDlg.Left = 0;                                         // @4170
        DMerchantDlg.Top = 0;                                          // @4171
        MerchantFace = face;                                           // @4172
        MerchantName = mname;                                          // @4173
        MDlgStr = msgstr;                                              // @4174
        DMerchantDlg.Visible = true;                                   // @4175
        DItemBag.Left = 475;                                           // @4176
        DItemBag.Top = 0;                                              // @4177
        _mdlgPoints.Clear();                                           // @4178-4180
        RequireAddPoints = true;                                       // @4181
        _lastestClickTime = Environment.TickCount;                     // @4182
    }

    /// <summary>@4186-4208 ResetMenuDlg：先关卖出窗，清空两张表与四个状态位，再关菜单窗。</summary>
    public void ResetMenuDlg()
    {
        CloseSellDlg();                                                // @4190
        MenuList.Clear();                                              // @4191-4193 MenuList
        MenuItemList.Clear();                                          // @4195-4197 MenuItemList

        //CurDetailItem := '';                                         // @4199 台湾注释掉了，本地同样不重置
        MenuIndex = -1;                                                // @4200
        MenuTopLine = 0;                                               // @4201
        BoDetailMenu = false;                                          // @4202
        BoStorageMenu = false;                                         // @4203
        BoMakeDrugMenu = false;                                        // @4204

        DSellDlg.Visible = false;                                      // @4206
        DMenuDlg.Visible = false;                                      // @4207
    }

    /// <summary>@4210-4230 ShowShopMenuDlg：商人窗 + 菜单窗一起开，背包仍摆 (475,0)，列表从第 0 行起。</summary>
    public void ShowShopMenuDlg()
    {
        MenuIndex = -1;                                                // @4212
        DMerchantDlg.Left = 0;                                         // @4214
        DMerchantDlg.Top = 0;                                          // @4215
        DMerchantDlg.Visible = true;                                   // @4216
        DSellDlg.Visible = false;                                      // @4218
        DMenuDlg.Left = 0;                                             // @4220
        DMenuDlg.Top = 176;                                            // @4221
        DMenuDlg.Visible = true;                                       // @4222
        MenuTop = 0;                                                   // @4223
        DItemBag.Left = 475;                                           // @4225
        DItemBag.Top = 0;                                              // @4226
        DItemBag.Visible = true;                                       // @4227
        _lastestClickTime = Environment.TickCount;                     // @4229
    }

    /// <summary>@4248-4262 CloseMDlg：清正文 → 关商人窗 → 清点击区 → **背包挪回 (0,0)**（不关背包）→ 关菜单窗 → 关卖出窗。</summary>
    public void CloseMDlg()
    {
        MDlgStr = "";                                                  // @4252
        DMerchantDlg.Visible = false;                                  // @4253
        _mdlgPoints.Clear();                                           // @4254-4256
        DItemBag.Left = 0;                                             // @4258
        DItemBag.Top = 0;                                              // @4259
        DMenuDlg.Visible = false;                                      // @4260
        CloseSellDlg();                                                // @4261
    }

    /// <summary>
    /// 台湾 <c>@4275-4349 DMerchantDlgDirectPaint</c>。
    /// <c>MDlgStr</c> 按 <c>\</c> 分行、行距 16、起点 <c>(30,20)</c>；行内 <c>&lt;cmd/param&gt;</c>
    /// 是**可点链接**（黄字、按住时红字），<c>&lt;&gt;</c> 空命令则**顺手关掉菜单窗与卖出窗**（@4317-4318）。
    /// <c>drawcenter</c> 在台湾只被赋值、从不参与绘制（遗留死变量），本地同样保留。
    /// </summary>
    private void PaintMerchantDlg(UiControl sender, SpriteBatch sb)
    {
        UiWindow w = DMerchantDlg;
        Texture2D mt = _prog != null ? _prog.GetTexture(_device, IMG_MERCHANT) : null;
        if (mt != null && _px != null)
        {
            int bx = w.SurfaceX(w.Left), by = w.SurfaceY(w.Top);
            // @4285-4287 dsurface.Draw(SurfaceX(Left), SurfaceY(Top), d.ClientRect, d, TRUE)
            // 末参 TRUE 在 DelphiX 里是 **Transparent**（用 ColorKey 透明拷贝），等价本地
            // 直接把索引 0 当透明画。之前这里误判成「不透明」而先铺一块同尺寸黑底，
            // 结果把素材帧 384 右缘 400..415 这 16 列「留给关闭按钮的空位」（全为索引 0）
            // 画成了贯穿到底的黑色竖条 —— 就是用户报的「NPC 对话框右边有黑条」。
            // 实测帧 384 内部（x<400）索引 0 只有 3 个像素，透明绘制不会漏出地图。
            sb.Draw(mt, new Vector2(bx, by), Color.White);                   // @4285-4287
        }

        GdiFont f = UiGlobal.Font;
        if (f == null) return;

        int lx = 30, ly = 20;                                              // @4289-4290
        bool drawcenter = false;                                           // @4292
        string str = MDlgStr;
        while (true)
        {
            if (str.Length == 0) break;                                    // @4294
            string data;
            str = GetValidStr3(str, out data, '\\');                       // @4295
            if (data.Length != 0)
            {
                int sx = 0;                                                // @4297
                string fdata = "";
                while (data.IndexOf('<') >= 0 && data.IndexOf('>') >= 0 && data.Length > 0)
                {
                    // @4300-4301：把尖括号前的前缀摘出来，data 剩下从 '<' 开始的部分
                    if (data[0] != '<')
                    {
                        int lp = data.IndexOf('<');
                        fdata = data.Substring(0, lp);
                        data = data.Substring(lp);
                    }
                    // @4303 ArrestStringEx(data,'<','>',cmdstr)：取出 <...> 内部，data 去掉该段
                    int gt = data.IndexOf('>');
                    string cmdstr = data.Substring(1, gt - 1);
                    data = data.Substring(gt + 1);

                    string cmdparam = "";
                    if (cmdstr.Length != 0)                                // @4306
                    {
                        if (cmdstr.ToUpperInvariant() == "C") { drawcenter = true; continue; }   // @4307-4310
                        if (cmdstr.ToUpperInvariant() == "/C") { drawcenter = false; continue; } // @4311-4314
                        cmdparam = GetValidStr3(cmdstr, out cmdstr, '/');  // @4315 param/命令
                    }
                    else                                                   // @4316-4319
                    {
                        DMenuDlg.Visible = false;
                        DSellDlg.Visible = false;
                    }

                    if (fdata.Length != 0)                                 // @4321-4324
                    {
                        f.DrawOutlined(sb, fdata, w.SurfaceX(w.Left + lx + sx),
                                       w.SurfaceY(w.Top + ly), Color.White, Color.Black);
                        sx += (int)MeasureWidth(fdata);
                    }
                    if (cmdstr.Length != 0)                                // @4325-4338
                    {
                        if (RequireAddPoints)                              // @4326-4331
                        {
                            _mdlgPoints.Add(new MenuPoint
                            {
                                Rc = new Rectangle(lx + sx, ly, (int)MeasureWidth(cmdstr), 14),
                                RStr = cmdparam,
                            });
                        }
                        Color c = SelectMenuStr == cmdparam
                            ? new Color(255, 80, 80)     // clRed
                            : new Color(255, 255, 120);  // clYellow
                        f.DrawOutlined(sb, cmdstr, w.SurfaceX(w.Left + lx + sx),
                                       w.SurfaceY(w.Top + ly), c, Color.Black);
                        sx += (int)MeasureWidth(cmdstr);
                    }
                }
                if (data.Length != 0)                                      // @4340-4341
                    f.DrawOutlined(sb, data, w.SurfaceX(w.Left + lx + sx),
                                   w.SurfaceY(w.Top + ly), Color.White, Color.Black);
            }
            ly += 16;                                                      // @4343
        }
        RequireAddPoints = false;                                          // @4346
        _ = drawcenter;                                                    // 台湾死变量，保留但不参与绘制
    }

    /// <summary>@4585-4604 DMerchantDlgClick：命中点击区就发 <c>SendMerchantDlgSelect(CurMerchant, RStr)</c>，5 秒节流。</summary>
    private void MerchantDlgClick(int x, int y)
    {
        if (Environment.TickCount < _lastestClickTime) { Dbg($"[Merchant] throttled click=({x},{y})"); return; }  // @4590
        int L = DMerchantDlg.Left, T = DMerchantDlg.Top;
        bool hit = false;
        foreach (MenuPoint p in _mdlgPoints)
        {
            int sx0 = DMerchantDlg.SurfaceX(L + p.Rc.Left);
            int sx1 = DMerchantDlg.SurfaceX(L + p.Rc.Right);
            int sy0 = DMerchantDlg.SurfaceY(T + p.Rc.Top);
            int sy1 = DMerchantDlg.SurfaceY(T + p.Rc.Bottom);
            if (x >= sx0 && x <= sx1 && y >= sy0 && y <= sy1)
            {
                hit = true;
                PlaySnd(SoundSystem.s_glass_button_click);                  // @4598
                Dbg($"[Merchant] select merchant={CurMerchant} rstr={p.RStr} SendMerchantDlgSelect");
                _lastestClickTime = Environment.TickCount + 5000;           // @4600
                SendMerchantDlgSelect(CurMerchant, p.RStr);                 // @4601 FrmMain.SendMerchantDlgSelect
                break;
            }
        }
        if (!hit)
        {
            string s = "";
            foreach (MenuPoint p in _mdlgPoints) s += $"{p.RStr}[{p.Rc.Left},{p.Rc.Top},{p.Rc.Right},{p.Rc.Bottom}] ";
            Dbg($"[Merchant] miss click=({x},{y}) pts={s}");
        }
    }

    /// <summary>
    /// 台湾 <c>ClMain.pas@3244-3260 SendMerchantDlgSelect</c>：
    /// 以 <c>@@" 开头的串要额外弹输入框并把输入拼在 #13 后（建行会等），
    /// 其余直接 <c>head(CM_MERCHANTDLGSELECT, merchant) + EncodeString(rstr)</c>。
    /// </summary>
    public void SendMerchantDlgSelect(int merchant, string rstr)
    {
        string s = rstr ?? "";
        if (s.Length >= 2 && s[0] == '@' && s[1] == '@')                       // @3249-3257
        {
            // 台湾 @3251-3255 是阻塞式 DMessageDlg，返回后才 Trim(DlgEditText) 拼 #13；
            // 本地 MessageDlg 是「显示 + 结束回调」，若照原顺序直接往下读，DlgEditText 还是空串，
            // 服务端 UserBuildGuildNow 收到 gname='' 会返回 -4（建立行会失败）。
            // 故整个「拼 #13 + 发包」搬进关闭回调，语义与台湾一致（无论 Ok/Abort 都发）。
            string prompt = (s == "@@buildguildnow")
                ? "请键入你想建立的行会的名字。"                               // @3252
                : "请输入。";                                                  // @3253
            MessageDlg(prompt, MB.Ok | MB.Abort, _ =>
            {
                string body = s + "\r" + (DlgEditText ?? "").Trim();           // @3254-3255
                OnSendClientMessageBody?.Invoke(MsgId.CM_MERCHANTDLGSELECT, merchant, 0, 0, 0, body); // @3258-3259
            });
            return;
        }
        OnSendClientMessageBody?.Invoke(MsgId.CM_MERCHANTDLGSELECT, merchant, 0, 0, 0, s);   // @3258-3259
    }

    /// <summary>@4606-4624 DMerchantDlgMouseDown：按下时把命中的 RStr 记进 <c>SelectMenuStr</c>（该链接转红）。</summary>
    private void MerchantDlgMouseDown(int x, int y)
    {
        if (Environment.TickCount < _lastestClickTime) return;              // @4612
        SelectMenuStr = "";                                                // @4613
        int L = DMerchantDlg.Left, T = DMerchantDlg.Top;
        foreach (MenuPoint p in _mdlgPoints)
        {
            int sx0 = DMerchantDlg.SurfaceX(L + p.Rc.Left);
            int sx1 = DMerchantDlg.SurfaceX(L + p.Rc.Right);
            int sy0 = DMerchantDlg.SurfaceY(T + p.Rc.Top);
            int sy1 = DMerchantDlg.SurfaceY(T + p.Rc.Bottom);
            if (x >= sx0 && x <= sx1 && y >= sy0 && y <= sy1)
            {
                SelectMenuStr = p.RStr;                                    // @4621
                break;
            }
        }
    }

    // ================= 四十：商品菜单窗 DMenuDlg =================

    /// <summary>
    /// 台湾 <c>@4356-4436 DMenuDlgDirectPaint</c>。三列固定 x：名称 19 / 价格(或持久) 156 / 持久 245；
    /// 行起点 y=32、行距 <c>LISTLINEHEIGHT=13</c>、最多 <c>MAXMENU=10</c> 行；
    /// 选中行在 x=12 画 <c>char(7)</c> 红箭头；有子菜单的行在 x=137 画 <c>#31</c>。
    /// <c>BoStorageMenu</c> 时列头变成「托管物品列表 / 持久」，第三列空。
    /// </summary>
    private void PaintMenuDlg(UiControl sender, SpriteBatch sb)
    {
        UiWindow w = DMenuDlg;
        // 帧 385 同样是宽 308 的面板图，右缘 292..306 那 15 列只有顶部 23 行有像素
        // （关闭按钮空位），其余是索引 0。台湾 @4374-4376 用 Draw(..., TRUE)=透明拷贝，
        // 故这里也只做透明绘制，不再铺黑底（否则右侧会出现同样的黑色竖条）。
        if (IMG_MENU >= 0 && _prog != null && _px != null)
        {
            Texture2D mt = _prog.GetTexture(_device, IMG_MENU);
            if (mt != null)
            {
                int bx = w.SurfaceX(w.Left), by = w.SurfaceY(w.Top);
                sb.Draw(mt, new Vector2(bx, by), Color.White);                // @4374-4376
            }
        }

        GdiFont f = UiGlobal.Font;
        if (f == null) return;

        if (!BoStorageMenu)
        {
            DrawTextAt(sb, "物品列表", w.SurfaceX(w.Left + 19), w.SurfaceY(w.Top + 11), Color.White);  // @4384
            DrawTextAt(sb, "价格", w.SurfaceX(w.Left + 156), w.SurfaceY(w.Top + 11), Color.White);      // @4385
            DrawTextAt(sb, "持久", w.SurfaceX(w.Left + 245), w.SurfaceY(w.Top + 11), Color.White);      // @4386

            int menuline = Math.Min(MAXMENU, MenuList.Count - MenuTop);       // @4388
            for (int i = MenuTop; i < MenuTop + menuline; i++)                // @4390
            {
                int m = i - MenuTop;
                int y = 32 + m * LISTLINEHEIGHT;
                // 台湾 @4392-4394：选中行在 x=12 画 char(7) 图案当「当前选中」标记。
                // GDI 字库里没有这个图案字形，会走 Lookup 的缺字回退渲染成 '?'；
                // 故改用中点 '·' 画在同一位置 x=12。
                // 台湾 FState.pas@4393/4422：选中行只设一次 `Font.Color := clRed`，后面名字/图标/价格/持久
                // 全部继承这一个颜色 —— 整行红色（不是橙色，也不是只染名字列）。
                Color rowColor = (i == MenuIndex) ? Color.Red : Color.White;
                if (i == MenuIndex)
                    DrawTextAt(sb, "·", w.SurfaceX(w.Left + 12), w.SurfaceY(w.Top + y), rowColor);  // @4393
                ClientGoods pg = MenuList[i];                                 // @4396
                DrawTextAt(sb, pg.Name, w.SurfaceX(w.Left + 19), w.SurfaceY(w.Top + y), rowColor);  // @4397
                if (pg.SubMenu >= 1)                                          // @4398-4399
                    DrawImg(sb, 31, w.SurfaceX(w.Left + 137), w.SurfaceY(w.Top + y));
                DrawTextAt(sb, pg.Price + "金币", w.SurfaceX(w.Left + 156),
                           w.SurfaceY(w.Top + y), rowColor);                  // @4400
                DrawTextAt(sb, pg.Grade == -1 ? "-" : pg.Grade.ToString(),     // @4401-4403
                           w.SurfaceX(w.Left + 245), w.SurfaceY(w.Top + y), rowColor);
            }
        }
        else
        {
            DrawTextAt(sb, "托管物品列表", w.SurfaceX(w.Left + 19), w.SurfaceY(w.Top + 11), Color.White); // @4413
            DrawTextAt(sb, "持久", w.SurfaceX(w.Left + 156), w.SurfaceY(w.Top + 11), Color.White);        // @4414
            // @4415 第三列标题是空串，不画

            int menuline = Math.Min(MAXMENU, MenuList.Count - MenuTop);       // @4417
            for (int i = MenuTop; i < MenuTop + menuline; i++)                // @4419
            {
                int m = i - MenuTop;
                int y = 32 + m * LISTLINEHEIGHT;
                // 同上一分支：台湾 @4421-4423 的 #$07 选中标记改用中点 '·' 画在同一位置。
                // 台湾 FState.pas@4393/4422：选中行只设一次 `Font.Color := clRed`，后面名字/图标/价格/持久
                // 全部继承这一个颜色 —— 整行红色（不是橙色，也不是只染名字列）。
                Color rowColor = (i == MenuIndex) ? Color.Red : Color.White;
                if (i == MenuIndex)
                    DrawTextAt(sb, "·", w.SurfaceX(w.Left + 12), w.SurfaceY(w.Top + y), rowColor);
                ClientGoods pg = MenuList[i];                                 // @4425
                DrawTextAt(sb, pg.Name, w.SurfaceX(w.Left + 19), w.SurfaceY(w.Top + y), rowColor);  // @4426
                if (pg.SubMenu >= 1)                                          // @4427-4428
                    DrawImg(sb, 31, w.SurfaceX(w.Left + 137), w.SurfaceY(w.Top + y));
                DrawTextAt(sb, pg.Stock + "/" + pg.Grade, w.SurfaceX(w.Left + 156),
                           w.SurfaceY(w.Top + y), rowColor);                   // @4429
            }
        }
    }

    /// <summary>@4438-4486 DMenuDlgClick：把坐标换成行号选行，并把该行物品塞进 MouseItem 供悬停提示。</summary>
    private void MenuDlgClick(int x, int y)
    {
        int lx = x - DMenuDlg.SurfaceX(DMenuDlg.Left);                     // @4445
        int ly = y - DMenuDlg.SurfaceY(DMenuDlg.Top);                      // @4446
        if (lx >= 14 && lx <= 279 && ly >= 32)                             // @4447
        {
            int idx = (ly - 32) / LISTLINEHEIGHT + MenuTop;                 // @4448
            if (idx < MenuList.Count)                                      // @4449
            {
                PlaySnd(SoundSystem.s_glass_button_click);                 // @4450
                MenuIndex = idx;                                           // @4451
                Dbg($"[Menu] select idx={idx} name={(idx >= 0 && idx < MenuList.Count ? MenuList[idx].Name : "")}");
            }
        }

        if (Inv == null) return;
        if (BoStorageMenu)                                                 // @4455
        {
            if (MenuIndex >= 0 && MenuIndex < SaveItemList.Count)           // @4456
                Inv.MouseItem = SaveItemList[MenuIndex].Clone();            // @4457
        }
        else                                                               // @4469
        {
            if (MenuIndex >= 0 && MenuIndex < MenuItemList.Count &&
                (MenuIndex >= MenuList.Count || MenuList[MenuIndex].SubMenu == 0))  // @4470
                Inv.MouseItem = MenuItemList[MenuIndex].Clone();            // @4471
        }
    }

    /// <summary>@4488-4495 DMenuDlgMouseMove：移出列表区（10..Width-20 / 30..Height-50）就清提示。</summary>
    private void MenuMouseMove(int x, int y)
    {
        int sx0 = DMenuDlg.SurfaceX(DMenuDlg.Left + 10);
        int sx1 = DMenuDlg.SurfaceX(DMenuDlg.Left + DMenuDlg.Width - 20);
        int sy0 = DMenuDlg.SurfaceY(DMenuDlg.Top + 30);
        int sy1 = DMenuDlg.SurfaceY(DMenuDlg.Top + DMenuDlg.Height - 50);
        if ((x < sx0 || x > sx1 || y < sy0 || y > sy1) && Inv != null)
            Inv.MouseItem = null;                                          // @4493 DScreen.ClearHint
    }

    /// <summary>@4497-4521 DMenuBuyClick：5 秒节流 → 有子菜单发详情请求；托管发取回；炼药发炼药；否则买。</summary>
    private void MenuBuyClick()
    {
        if (Environment.TickCount < _lastestClickTime) return;              // @4501
        if (MenuIndex < 0 || MenuIndex >= MenuList.Count) return;           // @4502
        ClientGoods pg = MenuList[MenuIndex];                              // @4503
        _lastestClickTime = Environment.TickCount + 5000;                   // @4504
        if (pg.SubMenu > 0)                                                // @4505
        {
            // @4506 FrmMain.SendGetDetailItem(CurMerchant, 0, pg.Name)
            //       ClMain.pas@3302：MakeDefaultMsg(CM_USERGETDETAILITEM, merchant, menuindex=0, 0, 0) + EncodeString(name)
            OnSendClientMessageBody?.Invoke(MsgId.CM_USERGETDETAILITEM, CurMerchant, 0, 0, 0, pg.Name);
            Dbg($"[Menu] → CM_USERGETDETAILITEM merchant={CurMerchant} name={pg.Name}");
            MenuTopLine = 0;                                               // @4507
            CurDetailItem = pg.Name;                                       // @4508
        }
        else if (BoStorageMenu)                                            // @4510
        {
            // @4511 SendTakeBackStorageItem(CurMerchant, pg.Price{MakeIndex}, pg.Name)
            //       ClMain.pas@3318：param = Loword(itemserverindex), tag = Hiword(itemserverindex)
            int si = pg.Price;
            ushort slo = (ushort)(si & 0xFFFF), shi = (ushort)((si >> 16) & 0xFFFF);
            OnSendClientMessageBody?.Invoke(MsgId.CM_USERTAKEBACKSTORAGEITEM, CurMerchant, slo, shi, 0, pg.Name);
            Dbg($"[Menu] → CM_USERTAKEBACKSTORAGEITEM merchant={CurMerchant} makeindex={si} name={pg.Name}");
        }
        else if (BoMakeDrugMenu)                                           // @4514
        {
            // @4515 SendMakeDrugItem(CurMerchant, pg.Name)
            //       ClMain.pas@3326：MakeDefaultMsg(CM_USERMAKEDRUGITEM, merchant, 0, 0, 0) + EncodeString(name)
            OnSendClientMessageBody?.Invoke(MsgId.CM_USERMAKEDRUGITEM, CurMerchant, 0, 0, 0, pg.Name);
            Dbg($"[Menu] → CM_USERMAKEDRUGITEM merchant={CurMerchant} name={pg.Name}");
        }
        else
        {
            // @4518 SendBuyItem(CurMerchant, pg.Stock, pg.Name)
            //       ClMain.pas@3310：param = Loword(itemserverindex), tag = Hiword(itemserverindex)
            int si = pg.Stock;
            ushort blo = (ushort)(si & 0xFFFF), bhi = (ushort)((si >> 16) & 0xFFFF);
            OnSendClientMessageBody?.Invoke(MsgId.CM_USERBUYITEM, CurMerchant, blo, bhi, 0, pg.Name);
            Dbg($"[Menu] → CM_USERBUYITEM merchant={CurMerchant} stock={si} name={pg.Name}");
        }
    }

    /// <summary>@4523-4534 DMenuPrevClick：普通列表往回翻 <c>MAXMENU-1</c> 行；详情模式退 10 行再请求。</summary>
    private void MenuPrevClick()
    {
        if (!BoDetailMenu)
        {
            if (MenuTop > 0) MenuTop -= MAXMENU - 1;                        // @4526
            if (MenuTop < 0) MenuTop = 0;                                   // @4527
        }
        else if (MenuTopLine > 0)
        {
            MenuTopLine = Math.Max(0, MenuTopLine - 10);                    // @4530
            // @4531 FrmMain.SendGetDetailItem(CurMerchant, MenuTopLine, CurDetailItem)
            OnSendClientMessageBody?.Invoke(MsgId.CM_USERGETDETAILITEM, CurMerchant,
                                            (ushort)MenuTopLine, 0, 0, CurDetailItem);
            Dbg($"[Menu] → CM_USERGETDETAILITEM line={MenuTopLine} name={CurDetailItem}");
        }
        Dbg($"[Menu] prev MenuTop={MenuTop}");
    }

    /// <summary>@4536-4544 DMenuNextClick：普通列表往后翻 <c>MAXMENU-1</c> 行；详情模式进 10 行再请求。</summary>
    private void MenuNextClick()
    {
        if (!BoDetailMenu)
        {
            if (MenuTop + MAXMENU < MenuList.Count) MenuTop += MAXMENU - 1;  // @4539
        }
        else
        {
            MenuTopLine += 10;                                              // @4541
            // @4542 FrmMain.SendGetDetailItem(CurMerchant, MenuTopLine, CurDetailItem)
            OnSendClientMessageBody?.Invoke(MsgId.CM_USERGETDETAILITEM, CurMerchant,
                                            (ushort)MenuTopLine, 0, 0, CurDetailItem);
            Dbg($"[Menu] → CM_USERGETDETAILITEM line={MenuTopLine} name={CurDetailItem}");
        }
        Dbg($"[Menu] next MenuTop={MenuTop}");
    }

    /// <summary>
    /// 台湾 <c>ClMain.pas @5805-5836 ClientGetSendGoodsList</c>：服务器下发 <c>SM_SENDGOODSLIST</c> 的
    /// 「名称/子菜单/价格/库存」四段，<c>/</c> 分隔，<c>DecodeString</c> 先解编码串（@5816）。
    /// 不再保留任何演示货单：body 为空就是空货单。
    /// </summary>
    public void ClientGetSendGoodsList(int merchant, string body)
    {
        ResetMenuDlg();                                                    // @5811
        CurMerchant = merchant;                                            // @5813
        FillMenuFromBody(body);                                            // @5816-5832
        ShowShopMenuDlg();                                                 // @5833
        CurDetailItem = "";                                                // @5834
        Dbg($"[Menu] goodslist merchant={merchant} count={MenuList.Count}");
    }

    /// <summary>
    /// 台湾 <c>ClMain.pas @5898-5937 ClientGetSaveItemList</c>：托管列表。台湾把每个
    /// <c>TClientItem</c> 也塞进 <c>MenuList</c> 的 goods 行（Name / Price=MakeIndex / Stock=Dura/1000 /
    /// Grade=DuraMax/1000），所以托管模式复用同一套绘制，只是列头不同。
    /// body 是 "/" 分隔的 6bit 编码 TClientItem 串；本地不再用背包内容凑数。
    /// </summary>
    public void ClientGetSaveItemList(int merchant, string body)
    {
        ResetMenuDlg();                                                    // @5905
        SaveItemList.Clear();                                              // @5907-5909

        string rest = body ?? "";
        while (true)                                                       // @5911-5920
        {
            if (rest.Length == 0) break;
            rest = MirSocket.GetValidStr3(rest, out string data, '/');
            if (data.Length != 0)
                SaveItemList.Add(RecordCodec.DecodeClientItem(EdCode.Decode6BitBuf(data, RecordCodec.CLIENT_ITEM_SIZE)));
            else break;
        }

        CurMerchant = merchant;                                            // @5922
        foreach (ClientItem it in SaveItemList)                            // @5925-5932
        {
            MenuList.Add(new ClientGoods
            {
                Name = it.S.Name,
                SubMenu = 0,
                Price = it.MakeIndex,                                      // @5929
                Stock = (int)Math.Round(it.Dura / 1000.0, MidpointRounding.ToEven),   // @5930
                Grade = (int)Math.Round(it.DuraMax / 1000.0, MidpointRounding.ToEven),// @5931
            });
        }

        ShowShopMenuDlg();                                                 // @5934
        BoStorageMenu = true;                                              // @5935
        Dbg($"[Menu] savelist merchant={merchant} count={MenuList.Count}");
    }

    /// <summary>
    /// 台湾 <c>ClMain.pas @3648-3656</c>：主循环里 <c>if BoQueryPrice and (GetTickCount-QueryPriceTime &gt; 500) then</c>
    /// 按模式发 <c>SendQueryPrice</c> / <c>SendQueryRepairCost</c>（dmStorage 不询价），价格由
    /// <c>SM_SENDBUYPRICE@647</c> / <c>SM_SENDREPAIRCOST@671</c> 回包填 <c>SellPriceStr</c>。
    /// </summary>
    private bool TryQueryPrice()
    {
        if (!_boQueryPrice) return false;
        if (Environment.TickCount - _queryPriceTime <= 500) return false;   // @3649 未满 500ms
        _boQueryPrice = false;                                             // @3650
        if (SellDlgItem.S.Empty) return false;
        if (SellMode == SpotDlgMode.dmStorage) return false;               // @3651-3654 只有 sell/repair 询价
        int mi = SellDlgItem.MakeIndex;
        ushort lo = (ushort)(mi & 0xFFFF), hi = (ushort)((mi >> 16) & 0xFFFF);
        ushort ident = SellMode == SpotDlgMode.dmRepair
            ? MsgId.CM_MERCHANTQUERYREPAIRCOST : MsgId.CM_MERCHANTQUERYSELLPRICE;
        OnSendClientMessageBody?.Invoke(ident, CurMerchant, lo, hi, 0, SellDlgItem.S.Name);
        _queryPriceTime = Environment.TickCount;
        return true;
    }

    /// <summary>台湾 FState.pas @4944-4947 DGrpDlgCloseClick：直接关组队窗（无节流）。
    /// 抽成具名方法是因为 <c>ClMain.pas @1997</c> 的 ESC 分支要直调它。</summary>
    private void GrpDlgCloseClick()
    {
        DGroupDlg.Visible = false;                                   // @4946
    }

    /// <summary>
    /// 台湾 <c>ClMain.pas @1979-1998</c> 的 ESC 分支，顺序逐条照抄：
    /// DStateWin → DUserState1 → DItemBag → DMerchantDlg(CloseMDlg) → DSellDlg(CloseDSellDlg) →
    /// DGuildDlg(DGDCloseClick) → DDealDlg(DDealCloseClick) → DGroupDlg(DGrpDlgCloseClick)。
    /// **注意不含** DMsgDlg / DKeySelDlg / DGuildEditNotice —— 这三者的 ESC 由各自弹框处理
    /// （DMsgDlg 见 <c>DlgKeyDown</c> 的 @2129-2134 mrCancel 路径）。
    /// </summary>
    public void CloseAllWindowsByEsc()
    {
        if (DStateWin.Visible) DStateWin.SetVisible(false);           // @1982-1983
        if (DUserState1.Visible) DUserState1.SetVisible(false);       // @1984-1985
        if (DItemBag.Visible) DItemBag.SetVisible(false);             // @1986-1987
        if (DMerchantDlg.Visible) CloseMDlg();                        // @1988-1989 DMerchantDlg → CloseMDlg
        if (DSellDlg.Visible) CloseSellDlg();                         // @1990-1991 CloseDSellDlg
        if (DGuildDlg.Visible) GuildCloseClick();                     // @1992-1993 DGDCloseClick
        if (DDealDlg.Visible) DealCloseClick();                       // @1994-1995 DDealCloseClick（4 秒节流照原式）
        if (DGroupDlg.Visible) GrpDlgCloseClick();                    // @1996-1997 DGrpDlgCloseClick
    }

    /// <summary>
    /// 台湾 <c>ClMain.pas @2789-2812</c> <c>CloseAllWindows</c>：14 个窗口一次性全关，
    /// 再 <c>if MDlgX &lt;&gt; -1 then CloseMDlg; MDlgX := -1</c>（本地无 MDlgX），
    /// 末行 <c>ItemMoving := FALSE</c>。本地未实现的 6 个窗（DMerchantDlg / DSellDlg / DMenuDlg /
    /// DUserState1 / DAdjustAbility）留注释标行号。
    /// </summary>
    public void CloseAllWindows()
    {
        DItemBag.SetVisible(false);              // @2792
        DMsgDlg.SetVisible(false);               // @2793
        DStateWin.SetVisible(false);             // @2794
        // @2795 DMerchantDlg.Visible := FALSE —— 注意这里是**直接设可见性**，不走 CloseMDlg
        //（@2808 末尾还有一句 if MDlgX<>-1 then CloseMDlg，才是真正的收尾）
        DMerchantDlg.SetVisible(false);          // @2795
        // @2796 DSellDlg.Visible := FALSE —— 只设可见性、**不退货**（物品留在格子里，
        //        由 @2811 的 ItemMoving 清理连带处理），所以这里不调 CloseSellDlg。
        DSellDlg.SetVisible(false);              // @2796
        DMenuDlg.SetVisible(false);              // @2797
        DKeySelDlg.SetVisible(false);            // @2798
        DGroupDlg.SetVisible(false);             // @2799
        DDealDlg.SetVisible(false);              // @2800
        DDealRemoteDlg.SetVisible(false);        // @2801
        DGuildDlg.SetVisible(false);             // @2802
        DGuildEditNotice.SetVisible(false);      // @2803
        if (_memoOverlayOn) { _memo.Hide(); _memoOverlayOn = false; _memoVisible = false; }
        ClearGuildEditModal();
        DUserState1.SetVisible(false);           // @2804
        DAdjustAbility.SetVisible(false);        // @2805（注意：ESC 链 ClMain @1965-2012 里**没有**它，台湾只能点关闭钮）
        // @2807-2810 if MDlgX <> -1 then begin CloseMDlg; MDlgX := -1; end  本地无 MDlgX
        // @2811 ItemMoving := FALSE —— 台湾只清标志，手上那件就丢了；本地先回位（等价右键
        //        CancelItemMoving @1811-1835）再清，避免白丢物品。
        if (Inv != null && Inv.ItemMoving) CancelItemMoving();
    }

    /// <summary>@5836-5843：三行结盟提示 + SendSay('@結盟')</summary>
    private void GuildAllyClick()
    {
        DialogSize = 2;
        MessageDlg("和对方行会结盟应该在同意结盟状态下。\\" +
                   "而且你应该面对对方行会首领。\\" +
                   "你想结盟吗？", MB.Ok | MB.Cancel, res =>                  // @5838-5840
        {
            if (res != MR.Ok) return;
            OnSendClientMessageBody?.Invoke(MsgId.CM_SAY, 0, 0, 0, 0, "@结盟");       // @5842 SendSay('@結盟')
        });
    }

    /// <summary>@5845-5850：取消结盟</summary>
    private void GuildBreakAllyClick()
    {
        DialogSize = 1;
        MessageDlg("请键入你想取消结盟的行会的名字。", MB.Ok | MB.Abort, res =>  // @5847
        {
            if (res != MR.Ok) return;
            if (DlgEditText.Length == 0) return;                                // @5848
            OnSendClientMessageBody?.Invoke(MsgId.CM_SAY, 0, 0, 0, 0, "@取消结盟 " + DlgEditText); // @5849
        });
    }

    /// <summary>@5887-5897 AddGuildChat：累积聊天，超 500 删前 101 行，聊天模式下同步显示
    /// （协议层 SM_GUILDMESSAGE 在 ClMain.pas@4577 直接调用，故为 public）</summary>
    public void AddGuildChat(string str)
    {
        _guildChats.Add(str);                                                   // @5891
        if (_guildChats.Count > 500)                                           // @5892
        {
            for (int i = 0; i <= 100; i++) _guildChats.RemoveAt(0);             // @5893 删 101 行
        }
        if (_boGuildChat)                                                      // @5895
        {
            GuildStrs.Clear();                                                 // @5896 GuildStrs := GuildChats
            foreach (string s in _guildChats) GuildStrs.Add((s, 0));
        }
    }

    /// <summary>台湾 <c>GetValidStr3</c>（HUtil32，单分隔符版）：取出第一段，返回剩余串</summary>
    private static string GetValidStr3(string src, out string data, char delim)
    {
        data = "";
        if (string.IsNullOrEmpty(src)) return "";
        int p = src.IndexOf(delim);
        if (p < 0) { data = src; return ""; }
        data = src.Substring(0, p);
        return src.Substring(p + 1);
    }

    /// <summary>台湾 <c>GetValidStrVal</c>（HUtil32）：跳过分隔符，取到下一个分隔符之前的第一段</summary>
    private static string GetValidStrVal(string src, char delim)
    {
        if (string.IsNullOrEmpty(src)) return "";
        int i = 0;
        while (i < src.Length && src[i] == delim) i++;
        int j = i;
        while (j < src.Length && src[j] != delim) j++;
        return src.Substring(i, j - i);
    }

    // ============================ 物品使用（ClMain.pas @2200-2255）============================
    // 台湾只有一个 TFrmMain.EatingItem，定义见 UiPanel.Protocol.cs（SM_EAT_OK/SM_EAT_FAIL 也用它）；
    // 这里不再另建字段，否则吃成功/失败时两边清的不是同一个对象，物品会永久丢格。

    /// <summary>台湾 `EatTime: DWORD`（`@2225 / @2250`）；用 TickCount64 免回绕</summary>
    private long _eatTime;

    /// <summary>
    /// 台湾 <c>TFrmMain.EatItem</c>（ClMain.pas @2200-2255）—— **全分支**。
    ///
    /// 两条线：
    /// - `idx ∈ 0..MAXBAGITEMCL-1`（@2202-2228）：格子里有物，直接吃这一格。调用点 `DBelt1DblClick @3581`。
    ///   `@2206` 的门是 `StdMode &lt;= 3`，而 `@2210` 又判 `StdMode = 4` —— **互斥，确认框是死代码**，照抄保留。
    /// - `idx = -1`（@2229-2254）：用掉**手上**的物品。调用点 `@3587 / @4105`（空格 + 手上正是这件）。
    ///
    /// 原文要点：`@2207-2208` 先把格子拷进 EatingItem 再清格名；`@2232-2233` 先拷手上再清手上名；
    /// `@2226` 的 `SendEat(ItemArr[idx].MakeIndex, ItemArr[idx].S.Name)` —— 名字刚被清空，**发的是空串**（台湾原样，服务器认 MakeIndex）；
    /// `@2251` 的 `SendEat(EatingItem.MakeIndex, EatingItem.S.Name)` 才是带名字的。
    /// `@2227 / @2252` `ItemUseSound(StdMode)` 本地无音效系统。
    /// </summary>
    public void EatItem(int idx)
    {
        if (Inv == null) return;
        ClientItem[] arr = Inv.ItemArr;

        if (idx >= 0 && idx < Inventory.MAXBAGITEMCL)          // @2202 idx in [0..MAXBAGITEMCL-1]
        {
            // @2203-2205：上一样取下来后超过 5 秒没用 → 清掉残留名
            if (!EatingItem.S.Empty && Environment.TickCount64 - _eatTime > 5 * 1000)
                EatingItem.S.Name = "";

            // @2206：EatingItem 空 + 目标格有物 + StdMode<=3
            // 本机把门放宽成 `<=4 || =31`：@2210 的 StdMode=4 分支在 `<=3` 门下是死代码，
            // 而服务端 4→ReadBook、31→拆成 6 个（ObjBase.pas@13375/13400）都是通的；
            // 不放行的话双击技能书 / 药水包仍然毫无反应。
            if (EatingItem.S.Empty && !arr[idx].S.Empty
                && (arr[idx].S.StdMode <= 4 || arr[idx].S.StdMode == 31))
            {
                EatingItem = arr[idx].Clone();                // @2207 EatingItem := ItemArr[idx]
                arr[idx].S.Name = "";                          // @2208

                // @2210-2224：StdMode=4 且 Shape<100 先弹确认框（原文用已清空名的 ItemArr[idx]，
                // 这里改用 EatingItem 才能显示出物品名）
                if (EatingItem.S.StdMode == 4 && EatingItem.S.Shape < 100)
                {
                    string prompt = EatingItem.S.Shape < 50
                        ? EatingItem.S.Name + " : 您要開始學習嗎？"    // @2213
                        : EatingItem.S.Name + "您要使用嗎？";          // @2219
                    MessageDlg(prompt, MB.Yes | MB.No, r =>
                    {
                        if (r != MR.Yes)                           // @2214 / @2220
                        {
                            arr[idx] = EatingItem.Clone();
                            EatingItem.SetEmpty();
                            return;
                        }
                        _eatTime = Environment.TickCount64;         // @2225
                        SendEat(EatingItem.MakeIndex, EatingItem.S.Name);
                        ItemUseSound(EatingItem.S.StdMode);         // @2227
                    });
                    return;
                }

                _eatTime = Environment.TickCount64;            // @2225
                SendEat(arr[idx].MakeIndex, arr[idx].S.Name);  // @2226 名字已被 @2208 清空（台湾原样，服务端认 MakeIndex）
                ItemUseSound(arr[idx].S.StdMode);               // @2227
            }
            return;
        }

        if (idx != -1 || !Inv.ItemMoving) return;              // @2230

        Inv.ItemMoving = false;                                // @2231
        EatingItem = Inv.MovingItem.Clone();                  // @2232 EatingItem := MovingItem.Item
        Inv.MovingItem.S.Name = "";                            // @2233
        Inv.MovingIndex = -1;

        if (EatingItem.S.StdMode == 4 && EatingItem.S.Shape < 100)   // @2235
        {
            string prompt = EatingItem.S.Shape < 50
                ? "\"" + EatingItem.S.Name + "\" : 您要開始訓練嗎？"   // @2238
                : "\"" + EatingItem.S.Name + "\"您確定要使用嗎？";     // @2244
            MessageDlg(prompt, MB.Yes | MB.No, r =>
            {
                if (r != MR.Yes)                               // @2239 / @2245
                {
                    AddItemBag(EatingItem);                   // 原文 ItemArr[idx] := EatingItem（本地无原格 → 回背包）
                    return;
                }
                _eatTime = Environment.TickCount64;            // @2250
                SendEat(EatingItem.MakeIndex, EatingItem.S.Name);  // @2251-2252
                ItemUseSound(EatingItem.S.StdMode);            // @2252
            });
            return;
        }

        _eatTime = Environment.TickCount64;                    // @2250
        SendEat(EatingItem.MakeIndex, EatingItem.S.Name);    // @2251-2252
        ItemUseSound(EatingItem.S.StdMode);                   // @2252
    }

    /// <summary>@2226 / @2251：<c>ClMain.pas@3220-3226 SendEat(itmindex, itmname)</c> =
    /// <c>MakeDefaultMsg(CM_EAT, itmindex) + EncodeString(itmname)</c>（含空名也照发）。</summary>
    private void SendEat(int makeIndex, string name)
    {
        OnSendClientMessageBody?.Invoke(MsgId.CM_EAT, makeIndex, 0, 0, 0, name);
    }

    /// <summary>@3539 DBelt1Click：只用 StdMode&lt;=3 的物品能放进快捷栏</summary>
    private void BeltClick(int idx)
    {
        if (Inv == null || idx < 0 || idx > 5) return;
        ClientItem[] arr = Inv.ItemArr;
        if (!Inv.ItemMoving)
        {
            if (arr[idx].S.Empty) return;
            ItemClickSound(arr[idx].S.StdMode, arr[idx].S.Name);   // @3548 DBelt1Click 点格音
            Inv.ItemMoving = true;
            Inv.MovingIndex = idx;
            Inv.MovingItem = arr[idx].Clone();
            arr[idx].S.Name = "";
        }
        else
        {
            if (Inv.MovingIndex == -97 || Inv.MovingIndex == -98) return;
            if (Inv.MovingItem.S.StdMode <= 3)
            {
                if (!arr[idx].S.Empty)
                {
                    ClientItem temp = arr[idx];
                    arr[idx] = Inv.MovingItem.Clone();
                    Inv.MovingIndex = idx;
                    Inv.MovingItem = temp;
                }
                else
                {
                    arr[idx] = Inv.MovingItem.Clone();
                    Inv.MovingItem.S.Name = "";
                    Inv.ItemMoving = false;
                }
            }
        }
    }

    /// <summary>@3573 DBelt1DblClick（原文 `@3584-3585` 的 `and` 先于 `or` 优先级 bug 照抄）</summary>
    private void BeltDblClick(int idx)
    {
        if (Inv == null || idx < 0 || idx > 5) return;
        ClientItem[] arr = Inv.ItemArr;
        if (!arr[idx].S.Empty)
        {
            // @3579-3582：有物 + (StdMode<=4 或 =31) → EatItem(idx)（吃这一格）
            if (arr[idx].S.StdMode <= 4 || arr[idx].S.StdMode == 31)
                EatItem(idx);
        }
        else
        {
            // @3584-3588：`ItemMoving and (Index=idx) and (StdMode<=4) or (StdMode=31)`
            // → 优先级 (A and B) or C：最后那半句**单独成立**也会吃掉手上的物品（台湾原样）
            if ((Inv.ItemMoving && Inv.MovingIndex == idx && Inv.MovingItem.S.StdMode <= 4)
                || Inv.MovingItem.S.StdMode == 31)
                EatItem(-1);
        }
    }

    /// <summary>装备槽点击：穿脱依赖 SendTakeOffItem / SendUseItems（未接协议）</summary>
    /// <summary>本地穿脱装备后由 Game1 刷新角色外观（台湾由服务器 SM_OBJECT 独立下发 Feature，
    /// 本地无服务器，用 UseItems 演示换算——见 Game1 的 OnEquipmentChanged 实现）</summary>
    public Action OnEquipmentChanged;

    /// <summary>
    /// 台湾 ClFunc.pas @601-633 GetTakeOnPosition(smode)：按 StdMode 决定该物品应放哪个槽，无匹配返回 -1。
    /// （22/23 只回 U_RINGL、24/26 只回 U_ARMRINGR——另一只手/另一只镯在 DSWWeaponClick 的 case 里再放宽）
    /// </summary>
    private static int GetTakeOnPosition(int smode)
    {
        switch (smode)
        {
            case 5:  case 6:  return Inventory.U_WEAPON;    // 武器
            case 10: case 11: return Inventory.U_DRESS;     // 衣服（10 男 / 11 女）
            case 15: case 16: return Inventory.U_HELMET;    // 头盔
            case 19: case 20: case 21: return Inventory.U_NECKLACE;  // 项链
            case 22: case 23: return Inventory.U_RINGL;     // 戒指
            case 24: case 26: return Inventory.U_ARMRINGR;  // 手镯
            case 30: return Inventory.U_RIGHTHAND;          // 蜡烛/火把
            case 25: return Inventory.U_BUJUK;              // 护身符（2003/03/15 改）
            case 54: return Inventory.U_BELT;
            case 52: return Inventory.U_BOOTS;
            case 53: return Inventory.U_CHARM;
            default: return -1;
        }
    }

    /// <summary>
    /// 台湾 FState.pas @2978-3126 DSWWeaponClick（13 槽共用，Sender 即本槽）：
    ///   手上有物品（ItemMoving）→ 按 GetTakeOnPosition 匹配本槽穿上去；从槽拿起（Index&lt;0）→ 塞回原位
    ///   手上无物品 → 点槽把装备拿起（MovingIndex := -(sel+1)，@3119）
    /// 台湾穿/脱的「写 UseItems」都发生在服务器回 SM_SENDUSEITEMS（ClMain.pas @5693-5712）之后；
    /// 本地无服务器，把服务器动作就地完成（直接写 UseItems + OnEquipmentChanged 刷外观），
    /// 路径与槽位判定 1:1 照抄。
    /// </summary>
    private void EquipClick(int k)
    {
        if (Inv == null || k < 0 || k >= 13) return;
        if (StatePage != 0) return;                                   // @2984
        int sel = EquipU[k];                                          // 台湾 @3101-3114 Sender → U_ 槽
        if (Inv.ItemMoving)
        {
            // @2988 金币/元宝拿在手上
            if (Inv.MovingIndex == -97 || Inv.MovingIndex == -98) return;
            // @2989 MovingItem.Item.S.Name = '' → 手上是空
            if (Inv.MovingItem.S.Name == "") return;
            int where = GetTakeOnPosition(Inv.MovingItem.S.StdMode);  // @2990
            if (Inv.MovingIndex >= 0)
            {
                // @2992-3077：按 where 匹配当前 Sender（本地 sel）
                bool flag = false;
                switch (where)
                {
                    case Inventory.U_DRESS:                           // @2993-3003
                        if (sel == Inventory.U_DRESS)
                        {
                            if (_me == null) return;                                     // 台湾 Myself = nil 时不画/不判装
                            if (_me.Sex == 0 && Inv.MovingItem.S.StdMode != 10) return;  // @2995-2997 男装
                            if (_me.Sex == 1 && Inv.MovingItem.S.StdMode != 11) return;  // @2998-3000 女装
                            flag = true;
                        }
                        break;
                    case Inventory.U_WEAPON:                          // @3004-3008
                        if (sel == Inventory.U_WEAPON) flag = true;
                        break;
                    case Inventory.U_NECKLACE:                        // @3009-3012
                        if (sel == Inventory.U_NECKLACE) flag = true;
                        break;
                    case Inventory.U_RIGHTHAND:                       // @3013-3016
                        if (sel == Inventory.U_RIGHTHAND) flag = true;
                        break;
                    case Inventory.U_HELMET:                          // @3017-3020
                        if (sel == Inventory.U_HELMET) flag = true;
                        break;
                    case Inventory.U_RINGR:                           // @3021-3030 戒指：点哪一格进哪一格
                    case Inventory.U_RINGL:
                        if (sel == Inventory.U_RINGL) { where = Inventory.U_RINGL; flag = true; }
                        if (sel == Inventory.U_RINGR) { where = Inventory.U_RINGR; flag = true; }
                        break;
                    case Inventory.U_ARMRINGR:                        // @3031-3046 手镯：LSender→L、RSender→R
                        if (sel == Inventory.U_ARMRINGL) { where = Inventory.U_ARMRINGL; flag = true; }
                        if (sel == Inventory.U_ARMRINGR) { where = Inventory.U_ARMRINGR; flag = true; }
                        break;
                    case Inventory.U_ARMRINGL:                        // @3041-3046 左手镯格独立分支
                        if (sel == Inventory.U_ARMRINGL) { where = Inventory.U_ARMRINGL; flag = true; }
                        break;
                    case Inventory.U_BUJUK:                           // @3048-3057 护身符（2003/03/15 另接左手镯格）
                        if (sel == Inventory.U_BUJUK) { where = Inventory.U_BUJUK; flag = true; }
                        if (sel == Inventory.U_ARMRINGL) { where = Inventory.U_ARMRINGL; flag = true; }
                        break;
                    case Inventory.U_BELT:                            // @3058-3063
                        if (sel == Inventory.U_BELT) flag = true;
                        break;
                    case Inventory.U_BOOTS:                           // @3064-3069
                        if (sel == Inventory.U_BOOTS) flag = true;
                        break;
                    case Inventory.U_CHARM:                           // @3070-3075
                        if (sel == Inventory.U_CHARM) flag = true;
                        break;
                }
                if (flag)
                {
                    // @3088-3096：WaitingUseItem := MovingItem（Index:=where）→ SendTakeOnItem(where,…)
                    // → 清手上；UseItems[where] 只由服务器 SM_SENDUSEITEMS / SM_TAKEON_OK 回包写。
                    WaitingUseItem = Inv.MovingItem.Clone();
                    WaitingUseItemIndex = where;
                    OnSendClientMessageBody?.Invoke(MsgId.CM_TAKEONITEM, Inv.MovingItem.MakeIndex,
                                                    (ushort)where, 0, 0, Inv.MovingItem.S.Name);
                    Dbg($"[Equip] → CM_TAKEONITEM where={where} item={Inv.MovingItem.S.Name} idx={Inv.MovingItem.MakeIndex}");
                    Inv.MovingItem.SetEmpty();
                    Inv.ItemMoving = false;
                }
            }
            else
            {
                // @3078-3087：Index<0（从槽拿起）→ 塞回原位（本地模拟服务器回包）
                int n = -(Inv.MovingIndex + 1);
                if (n >= 0 && n <= 12)
                {
                    Inv.UseItems[n] = Inv.MovingItem.Clone();
                    Inv.MovingItem.SetEmpty();
                    Inv.ItemMoving = false;
                    OnEquipmentChanged?.Invoke();
                }
            }
        }
        else
        {
            // @3097-3125：手上无物品 → 点槽拿起
            if (Inv.UseItems[sel].S.Name != "")
            {
                ItemClickSound(Inv.UseItems[sel].S.StdMode, Inv.UseItems[sel].S.Name);  // @3118
                Inv.MovingIndex = -(sel + 1);                // @3119 MovingItem.Index := -(sel+1)
                Inv.MovingItem = Inv.UseItems[sel].Clone(); // @3120 MovingItem.Item := UseItems[sel]
                Inv.UseItems[sel].SetEmpty();               // @3121 UseItems[sel].S.Name := ''
                Inv.ItemMoving = true;                      // @3122
                OnEquipmentChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// @2776 DSWLightDirectPaint：10 个非立绘槽居中画 WStateItem.Images[Looks]。
    /// 台湾差异：DSWBujuk/DSWBelt 在 SurfaceX **之外** +1，DSWBoots/DSWCharm 在括号**内** +1（数值等价）。
    /// </summary>
    private void PaintStateLight(UiControl sender, SpriteBatch sb)
    {
        if (Inv == null || _stateItem == null) return;
        // 台湾 @2782 `DSWLightDirectPaint` 整段包在 `if StatePage = 0 then begin … end` 里
        // （`@2782-2870`，10 个槽共用这一个 OnDirectPaint）——属性页 / 经验页 / 魔法页
        // 一律不画槽内物品。缺这条守卫时切到属性页，右侧仍会竖着排出一列装备图标。
        if (StatePage != 0) return;
        int k = sender.Tag as int? ?? 0;
        if (k < 0 || k >= 13) return;
        int u = EquipU[k];
        ClientItem it = Inv.UseItems[u];
        if (it.S.Empty) return;
        int xAdj = (u == Inventory.U_BUJUK || u == Inventory.U_BELT ||
                    u == Inventory.U_BOOTS || u == Inventory.U_CHARM) ? 1 : 0;
        DrawLibCentered(sb, _stateItem, it.S.Looks, sender, xAdj);
    }

    /// <summary>@3183 DStMag1DirectPaint：图标帧 = Effect*2（Downed 时 +1），在 31×33 内居中</summary>
    private void PaintStMag(UiControl sender, SpriteBatch sb)
    {
        if (Inv == null || _magIcon == null) return;
        int k = sender.Tag as int? ?? 0;
        int mi = MagicPage * 5 + k;
        if (mi < 0 || mi >= Inv.MagicList.Count) return;
        MagicInfo pm = Inv.MagicList[mi];
        bool downed = sender is UiButton b && b.Downed;
        int frame = pm.Effect * 2 + (downed ? 1 : 0);
        if (frame < 0 || frame >= _magIcon.ImageCount) return;
        WilFrame f = _magIcon.GetFrame(frame);
        Texture2D t = _magIcon.GetTexture(_device, frame);
        if (t == null) return;
        int x = sender.SurfaceX(sender.Left + (sender.Width - f.Width) / 2);
        int y = sender.SurfaceY(sender.Top + (sender.Height - f.Height) / 2);
        sb.Draw(t, new Vector2(x, y), Color.White);
    }

    /// <summary>@3210-3240 DStMag1Click：弹设置快捷键对话框（模态）→ 清占用冲突键 → 写本魔法键 → SendMagicKeyChange</summary>
    private void StMagClick(int k)
    {
        if (Inv == null) return;
        if (StatePage != 3) return;                            // @3217
        int idx = k + magtop;                                  // @3218（magtop = MagicPage*5）
        if (idx < 0 || idx >= Inv.MagicList.Count) return;

        MagicInfo pm = Inv.MagicList[idx];
        int selkey = pm.Key;                                   // @3222 selkey := word(pm.Key)
        // @3223 模态对话框；台湾 @4758-4764 阻塞 while 循环，本地回调（DKsOkClick 时触发）
        SetMagicKeyDlg(pm.Effect * 2, pm.MagicName, selkey, keych =>
        {
            // @3226-3232：清掉已占用该键的旧魔法
            for (int i = 0; i < Inv.MagicList.Count; i++)
                if (Inv.MagicList[i].Key == (char)keych)
                {
                    Inv.MagicList[i].Key = '\0';                // @3229 pm.Key := #0
                    LogKeyChange(Inv.MagicList[i].MagicId, 0);  // @3230 SendMagicKeyChange(MagicId, #0)
                }
            // @3233-3236：写本魔法
            pm.Key = (char)keych;                               // @3235
            LogKeyChange(pm.MagicId, keych);                    // @3236
        });
    }

    /// <summary>台湾 <c>ClMain.pas@3236-3240 SendMagicKeyChange(magid, keych)</c> =
    /// <c>MakeDefaultMsg(CM_MAGICKEYCHANGE, magid, byte(keych))</c>（无 body）。</summary>
    private void LogKeyChange(int magicId, int key)
    {
        OnSendClientMessage?.Invoke(MsgId.CM_MAGICKEYCHANGE, magicId, (ushort)(key & 0xFF), 0, 0);
    }

    /// <summary>@3242-3251 DStPageUpClick / DStPageDownClick：DStPageUp → Dec（上一页），DStPageDown → Inc（下一页）</summary>
    private void StPageClick(bool up)
    {
        if (Inv == null) return;
        int pages = (Inv.MagicList.Count + 4) / 5;
        if (pages <= 0) return;
        if (up) { if (MagicPage > 0) MagicPage--; }             // @3244-3246 Dec
        else { if (MagicPage < pages - 1) MagicPage++; }        // @3247-3249 Inc
    }

    // ==================== 设置魔法快捷键对话框（台湾 @4746-4851）====================

    /// <summary>@4746-4768 SetMagicKeyDlg：存三字段 → 居中 → HideAllControls → ShowModal → while 循环 → Restore → curkey</summary>
    /// <remarks>
    /// 台湾 @4758-4764 是阻塞式消息泵（while Visible do ProcOnIdle + ProcessMessages），本地无阻塞线程，
    /// 改用与 MessageDlg 的 _msgDlgDone 相同的回调模式：DKsOkClick 关对话框时回调 onDone(MagKeyCurKey)（= @4767 curkey := MagKeyCurKey）。
    /// HideAllControls / RestoreHideControls（@662-687）只处理 VCL TEdit 编辑框，本地无编辑框体系 → 空操作。
    /// </remarks>
    private void SetMagicKeyDlg(int icon, string magname, int curkey, Action<int> onDone)
    {
        MagKeyIcon = icon;                                       // @4748
        MagKeyMagName = magname;                                 // @4749
        MagKeyCurKey = curkey;                                   // @4750
        _magKeyDone = onDone;
        DKeySelDlg.Left = (SCREEN_W - DKeySelDlg.Width) / 2;     // @4753
        DKeySelDlg.Top = (SCREEN_H - DKeySelDlg.Height) / 2;     // @4754
        DKeySelDlg.SetVisible(true);                             // @4756 ShowModal
    }

    /// <summary>@4835-4838 DKsOkClick：关对话框 → 回调返回选键（台湾 @4767 curkey := MagKeyCurKey）</summary>
    private void DKsOkClick(UiControl s, int x, int y)
    {
        DKeySelDlg.SetVisible(false);                            // @4837
        var done = _magKeyDone;
        _magKeyDone = null;
        done?.Invoke(MagKeyCurKey);
    }

    /// <summary>@4840-4851 DKsF1Click：点 F1..F8 → MagKeyCurKey := integer('1'..'8')；DKsNone → 0</summary>
    private void DKsF1Click(UiControl s, int x, int y)
    {
        if (s == DKsF1) MagKeyCurKey = '1';
        else if (s == DKsF2) MagKeyCurKey = '2';
        else if (s == DKsF3) MagKeyCurKey = '3';
        else if (s == DKsF4) MagKeyCurKey = '4';
        else if (s == DKsF5) MagKeyCurKey = '5';
        else if (s == DKsF6) MagKeyCurKey = '6';
        else if (s == DKsF7) MagKeyCurKey = '7';
        else if (s == DKsF8) MagKeyCurKey = '8';
        else if (s == DKsNone) MagKeyCurKey = 0;
    }

    /// <summary>@4770-4787 DKeySelDlgDirectPaint：底图（自画，OnDirectPaint 全权接管）→ 文字 '魔法名選擇快捷鍵' @(Left+95, Top+38) 银色</summary>
    private void PaintKeySelDlg(UiControl sender, SpriteBatch sb)
    {
        // @4770-4779：WLib.Images[FaceIndex] 底图（基类 DirectPaint 见 UiControl @379-390，
        // 有 OnDirectPaint 时不再画底图，故此处须自画）
        if (sender.WLib != null && sender.FaceIndex >= 0 && sender.FaceIndex < sender.WLib.ImageCount)
        {
            Texture2D t = sender.WLib.GetTexture(_device, sender.FaceIndex);
            if (t != null)
                sb.Draw(t, new Vector2(sender.SurfaceX(sender.Left), sender.SurfaceY(sender.Top)), Color.White);
        }
        // @4780-4785：SetBkMode(TRANSPARENT) + clSilver + TextOut(Left+95, Top+38, MagKeyMagName+'選擇快捷鍵')
        // GBK 乱码原文 '辦豎瑩掩扢离峈' 即 BIG5 版 '選擇快捷鍵'，本地沿用简体 UI 用「選擇快捷鍵」
        int tx = sender.SurfaceX(sender.Left + 95);
        int ty = sender.SurfaceY(sender.Top + 38);
        DrawTextAt(sb, MagKeyMagName + "選擇快捷鍵", tx, ty, Silver);
    }

    /// <summary>@4789-4799 DKsIconDirectPaint：FrmMain.WMagIcon.Images[MagKeyIcon] @(Left,Top)</summary>
    private void PaintDKsIcon(UiControl sender, SpriteBatch sb)
    {
        if (_magIcon == null || MagKeyIcon < 0 || MagKeyIcon >= _magIcon.ImageCount) return;
        Texture2D t = _magIcon.GetTexture(_device, MagKeyIcon);
        if (t != null) sb.Draw(t, new Vector2(sender.SurfaceX(sender.Left), sender.SurfaceY(sender.Top)), Color.White);
    }

    /// <summary>@4801-4833 DKsF1DirectPaint：当前选中键对应钮 → FaceIndex+1 高亮；Downed → FaceIndex 按下态</summary>
    private void PaintDKsF(UiControl sender, SpriteBatch sb)
    {
        if (sender is not UiButton b || b.WLib == null) return;
        // @4807-4818：case MagKeyCurKey of '1'..'8' → 对应钮；else DKsNone
        bool isSel = (MagKeyCurKey >= '1' && MagKeyCurKey <= '8' && DKsFForKey((char)MagKeyCurKey) == b) ||
                     (MagKeyCurKey == 0 && b == DKsNone);
        // @4819-4825：b = Sender → 画 FaceIndex+1（高亮，覆盖底图）
        // @4826-4832：Downed → 画 FaceIndex（按下态，台湾语义保留；与底图同帧故视觉无差）
        int idx = isSel ? b.FaceIndex + 1 : (b.Downed ? b.FaceIndex : -1);
        if (idx < 0 || idx >= b.WLib.ImageCount) return;
        Texture2D t = b.WLib.GetTexture(_device, idx);
        if (t != null) sb.Draw(t, new Vector2(b.SurfaceX(b.Left), b.SurfaceY(b.Top)), Color.White);
    }

    private UiButton DKsFForKey(char c) => c switch
    {
        '1' => DKsF1, '2' => DKsF2, '3' => DKsF3, '4' => DKsF4,
        '5' => DKsF5, '6' => DKsF6, '7' => DKsF7, '8' => DKsF8,
        _ => null
    };

    /// <summary>
    /// 台湾 FState.pas@5025-5028（DBotLogoutClick）/ @5034-5043（DBotExitClick）、
    /// ClMain.pas@1872-1875（Alt+X）/ @1886-1889（Alt+Q）：
    /// <code>
    /// if (GetTickCount - LatestStruckTime &gt; 10000) and
    ///    (GetTickCount - LatestMagicTime &gt; 10000) and
    ///    (GetTickCount - LatestHitTime  &gt; 10000) or
    ///    (Myself.Death) then 允许退出
    /// </code>
    /// Delphi 的 and 优先于 or，等价于 <c>(A and B and C) or Death</c>。
    /// 三个时间由 Game1 每帧同步（统一为「距最后一次的毫秒」）。
    /// </summary>
    private bool CanQuit() =>
        (StruckAgoMs > 10000 && MagicAgoMs > 10000 && HitAgoMs > 10000) || IsDead;

    /// <summary>@4862-5048：DBotMiniMap / Trade / Guild / Group / PlusAbil / Logout / Exit</summary>
    private void BotClick(int i)
    {
        switch (i)
        {
            case 0:   // DBotMiniMapClick @4862-4878：三态循环 0→1→2→0
                //   @4864 ViewMiniMapStyle=0（当前关闭）→ 3 秒节流后请求数据并置 BoWantMiniMap
                //   @4871 非 0 → Inc(ViewMiniMapStyle)，>2 则回 0 并清 BoWantMiniMap
                if (_viewMiniMapStyle == 0)
                {
                    // @4865 `if GetTickCount > querymsgtime` —— querymsgtime 是「下次允许请求的时间点」，
                    // 判据必须是 now > 该时间点。原先写成 `now - x > 3000` 而 x 又被赋成 `now + 3000`，
                    // 等效要等 6 秒，连点十几次只有少数几次真的发出请求。
                    if (Environment.TickCount > _queryMsgTime)
                    {
                        _queryMsgTime = Environment.TickCount + 3000;   // @4866 querymsgtime := GetTickCount + 3000
                        SendWantMiniMap();                              // @4867 FrmMain.SendWantMiniMap
                        _boWantMiniMap = true;                          // @4868 BoWantMiniMap := TRUE
                    }
                    else
                        LogLine($"[MiniMap] 3 秒节流内（还差 {_queryMsgTime - Environment.TickCount}ms），本次点击丢弃");
                }
                else
                {
                    _viewMiniMapStyle++;                          // @4871 Inc(ViewMiniMapStyle)
                    if (_viewMiniMapStyle > 2)                    // @4872
                    {
                        _viewMiniMapStyle = 0;                    // @4873 ViewMiniMapStyle := 0
                        _prevVmmStyle = 1;                        // @4874 PrevVMMStyle := 1（复原）
                        _boWantMiniMap = false;                   // @4875 BoWantMiniMap := FALSE
                    }
                    LogLine($"[MiniMap] 切换样式 → {_viewMiniMapStyle}（0 关 / 1 半透明 / 2 不透明）");
                }
                break;

            case 1:   // DBotTradeClick（FState.pas @4880-4886）：3 秒节流 + FrmMain.SendDealTry
                {
                    // @4882-4883 与 @4865-4866 同一判据、同一变量、同样 +3000
                    if (Environment.TickCount > _queryMsgTime)
                    {
                        _queryMsgTime = Environment.TickCount + 3000;
                        // @4884 SendDealTry：who 在台湾原码里是未初始化局部 → 实际发空串，
                        // 交易窗等服务器 SM_DEALMENU@673 / SM_DEALTRY_FAIL@674。
                        OnSendClientMessageBody?.Invoke(MsgId.CM_DEALTRY, 0, 0, 0, 0, "");
                    }
                }
                break;

            case 2:   // DBotGuildClick（FState.pas @4888-4897）：可见则关；否则 3 秒节流 + SendGuildDlg
                if (DGuildDlg.Visible)
                {
                    DGuildDlg.Visible = false;                                  // @4891
                }
                else if (Environment.TickCount > _queryMsgTime)                 // @4893
                {
                    _queryMsgTime = Environment.TickCount + 3000;               // @4894
                    OnSendClientMessage?.Invoke(MsgId.CM_OPENGUILDDLG, 0, 0, 0, 0);  // @4895
                    // 窗口由 SM_OPENGUILDDLG@753 的回包（ClientGetOpenGuildDlg）打开
                }
                break;

            case 3:   // DBotGroupClick（FState.pas @4899-4902）→ ToggleShowGroupDlg（@4911-4914）
                DGroupDlg.Visible = !DGroupDlg.Visible;
                // 成员表只来自 SM_GROUPMEMBERS@667，本地不注入
                break;

            case 4:   // DBotPlusAbilClick @5045-5048：FrmDlg.OpenAdjustAbility
                OpenAdjustAbility();
                break;

            case 5:   // DBotLogoutClick @5023-5032：AppLogOut（内部再弹「你想退出吗？」）
                if (CanQuit())                                          // @5025-5028
                {
                    MessageDlg("你想退出吗？", MB.Ok | MB.Cancel, res =>  // @1513
                    {
                        if (res != MR.Ok) return;
                        SaveBagsIfLoaded();                              // @1523-1525：AppLogout 里先存背包再退出
                        OnExitGame?.Invoke(false);                       // Game1：CM_SOFTCLOSE + ClearActors + CloseAllWindows + 回选角
                    });
                }
                else OnChatBoard?.Invoke("在战斗的时候你不可以退出游戏。", 0xFFFF00, 0x0000FF); // FState.pas@5031 clYellow/clRed
                break;

            case 6:   // DBotExitClick @5034-5043 → TFrmMain.AppExit@1529-1537
                if (CanQuit())                                          // @5036-5043 战斗门控
                {
                    // ★ AppExit@1531 自己还要再弹一次「你想退出传奇吗？」，
                    //   判定是 `if mrOk = DMessageDlg(...)` —— 点 OK 才 FrmMain.Close，Cancel 什么都不做。
                    //   本地此前直接 OnExitGame(true)，点一下按钮客户端就没了，与原文不符。
                    MessageDlg("你想退出传奇吗？", MB.Ok | MB.Cancel, res =>   // @1531
                    {
                        if (res != MR.Ok) return;
                        SaveBagsIfLoaded();                              // @1532-1534：AppExit 里先存背包再关窗
                        OnExitGame?.Invoke(true);                        // @1535 FrmMain.Close
                    });
                }
                else OnChatBoard?.Invoke("在战斗的时候你不可以退出游戏。", 0xFFFF00, 0x0000FF); // FState.pas@5042 clYellow/clRed
                break;
        }
    }

    // ================= 小地图（台湾 ClMain.pas WMMap + PlayScn.pas DrawMiniMap，1:1） =================

    /// <summary>注入 Data\mmap.wil（台湾 ClMain.dfm：WMMap.FileName = Data\mmap.wil，190 帧，LibType=ltUseCache）
    /// 台湾在 TFrmMain.Create @1221/1266 赋 DDraw + Initialize；本地懒加载单库注入。</summary>
    public void SetMiniMapLib(WilLibrary lib) => _mmap = lib;

    /// <summary>当前小地图样式（0 关 / 1 半透明 / 2 不透明），日志用</summary>
    public int ViewMiniMapStyle => _viewMiniMapStyle;

    /// <summary>台湾 ClMain.pas @1959 `byte('V'),byte('v') → FrmDlg.DBotMiniMapClick(nil, 0, 0)`</summary>
    public void ClickBotMiniMap() => BotClick(0);

    /// <summary>
    /// 台湾 ClMain.pas@1882-1895 的 Alt-Q：与 FState.pas@5034-5043 DBotExitClick 是同一支
    /// （战斗门控 → AppExit），所以热键和按钮共用 BotClick(6)。
    /// 原文两处的拦阻文案略有差别（热键 @1893「你不能退出游戏。」、按钮 @5042「你不可以退出游戏。」），
    /// 本地合并走按钮那一支。
    /// </summary>
    public void ClickBotExit() => BotClick(6);

    /// <summary>台湾 ClMain.pas @3362-3366 SendWantMiniMap：`msg := MakeDefaultMsg(CM_WANTMINIMAP, 0, 0, 0, 0)`
    /// 发 CM_WANTMINIMAP=1033（Grobal2.pas @1136）。本地无服务器，
    /// 直接模拟服务端 ObjBase.pas @14270-14279 的回包 SM_READMINIMAP_OK=710，用当前地图序号当 mapindex。</summary>
    private void SendWantMiniMap()
    {
        OnSendClientMessage?.Invoke(MsgId.CM_WANTMINIMAP, 0, 0, 0, 0);   // ClMain.pas@3362-3366
        // 样式与帧号由服务器 SM_READMINIMAP_OK@710 → ClientGetReadMiniMap 回包决定
        LogLine($"[MiniMap] → CM_WANTMINIMAP 已发出（本图 MapIdx={MapIdx}，等服务端 SM_READMINIMAP_OK/FAIL）");
    }

    /// <summary>台湾 ClMain.pas @5157/@5163：收到小地图回包时 `querymsgtime := GetTickCount`，
    /// 立刻解除 3 秒节流（下一次点击马上可以再请求）。本地原先回包只写 Game1 自己的字段，
    /// UiPanel 的节流锁没被清，导致「刚收到回包，下一次点击仍被节流挡掉」。</summary>
    public void NotifyQueryMsgReply() => _queryMsgTime = Environment.TickCount;

    /// <summary>台湾 ClMain.pas @6287-6293 ClientGetReadMiniMap(mapindex)：
    /// `if mapindex >= 1 then begin if PrevVMMStyle < 1 then PrevVMMStyle := 1;
    /// ViewMiniMapStyle := PrevVMMStyle; MiniMapIndex := mapindex - 1; end;`</summary>
    public void ClientGetReadMiniMap(int mapindex)
    {
        if (mapindex < 1)
        {
            // 台湾 @6288 `if mapindex >= 1 then ...` —— 回 0 时原文什么都不做（等于不显示）
            LogLine($"[MiniMap] SM_READMINIMAP_OK 但 mapindex={mapindex} < 1，按台湾原文不设样式，保持关闭");
            return;
        }
        if (_prevVmmStyle < 1) _prevVmmStyle = 1;
        _viewMiniMapStyle = _prevVmmStyle;
        MiniMapIndex = mapindex - 1;
        LogLine($"[MiniMap] SM_READMINIMAP_OK mapindex={mapindex} → 帧 {MiniMapIndex}" +
                $"（mmap.wil {(_mmap == null ? "未加载" : _mmap.ImageCount + " 帧")}）样式={_viewMiniMapStyle}");
    }

    /// <summary>台湾 PlayScn.pas @1965-1971（SM_NEWMAP 分支）：切图时若曾请求小地图
    /// （BoWantMiniMap），把当前样式存进 PrevVMMStyle、归零并重发请求。
    /// 本地由 Game1.LoadMap 调用。</summary>
    public void NotifyNewMap()
    {
        if (_boWantMiniMap)
        {
            if (_viewMiniMapStyle > 0) _prevVmmStyle = _viewMiniMapStyle;   // @1967-1968
            _viewMiniMapStyle = 0;                                          // @1969
            SendWantMiniMap();                                              // @1970
        }
    }

    /// <summary>
    /// 台湾 PlayScn.pas @1255-1259（DrawViewPort 末尾）+ @631-688 DrawMiniMap。
    /// 1:1 要点：
    ///   @645   d := FrmMain.WMMap.Images[MiniMapIndex]          —— mmap.wil 帧
    ///   @647-8 mx := (Myself.XX*48) div 32; my := (Myself.YY*32) div 32 —— 台湾的 x 1.5 倍拉伸映射，照抄
    ///   @649-52 rc 为 120×120 视口，夹在帧边界内
    ///   @654-7  ViewMiniMapStyle=1 → DrawBlendEx(...,0)（50% 混合，经验库）；=2 → Draw 不透明
    ///   @660-86 玩家点：ix := (SCREENWIDTH-120)-rc.Left，3×3 像素（本地单机只画 Myself cl=255；
    ///            其他角色 cl=249、NPC/商人 251、ViewList 252 需多人/列表，留注释不画）
    /// </summary>
    /// <summary>DrawMiniMap 不画的原因只在变化时记一条日志（该函数每帧被调，直接记会刷屏）。
    /// 空串表示本帧画成功了。用户点一次小地图按钮后，mirclient.log 里就能看到「为什么没显示」。</summary>
    private void DiagOk(string why)
    {
        if (_miniMapDiag == why) return;
        _miniMapDiag = why;
        if (why.Length > 0) LogLine($"[MiniMap] 不绘制：{why}");
        else LogLine("[MiniMap] 已恢复绘制");
    }

    // @662-689 标记色（调色板索引 → RGB，Prguse/mmap/Tiles 三库的 [56:56+768] 完全一致）：
    //   249 → RGB(0,41,90) 怪物/其他人物；251 → RGB(66,66,0) NPC/守卫/商人；255 → RGB(53,202,0) 自己
    // 用户 2026-11-08 指定：小地图标记改色 —— 自己白色、NPC 黄色、别的玩家红色（怪物保持台湾原色）。
    // 台湾原版是索引色：自己 cl 255(#35CA00)、NPC cl 251、怪 cl 249、其他玩家 cl 0（等于不画）。
    private static readonly Color MM_SELF = new Color(255, 255, 255);  // 自己：白
    private static readonly Color MM_NPC = new Color(255, 255, 0);     // NPC/守卫/商人：黄
    private static readonly Color MM_HUM = new Color(255, 0, 0);       // 别的玩家：红
    private static readonly Color MM_MON = new Color(0, 41, 90);       // cl 249（未改）

    public void DrawMiniMap(SpriteBatch sb, int screenW, float playerX, float playerY,
                            System.Collections.Generic.Dictionary<int, RemoteActor> actors = null,
                            int myRecog = 0)
    {
        if (_viewMiniMapStyle <= 0) { DiagOk("style=0 按 @1255 不画"); return; }   // @1255 ViewMiniMapStyle > 0
        if (_mmap == null) { DiagOk("mmap.wil 未加载"); return; }
        if (MiniMapIndex < 0 || MiniMapIndex >= _mmap.ImageCount)
        { DiagOk($"MiniMapIndex={MiniMapIndex} 超出 mmap.wil {_mmap.ImageCount} 帧"); return; }
        Texture2D tex = _mmap.GetTexture(_device, MiniMapIndex);
        if (tex == null) { DiagOk($"MiniMapIndex={MiniMapIndex} 取纹理失败"); return; }
        DiagOk("");
        int mx = (int)(playerX * 48f) / 32;                    // @647 (XX*48) div 32
        int my = (int)(playerY * 32f) / 32;                    // @648 (YY*32) div 32
        int rcL = Math.Max(0, mx - 60);                        // @649 _MAX(0, mx-60)
        int rcT = Math.Max(0, my - 60);                        // @650
        int rcR = Math.Min(tex.Width, rcL + 120);              // @651 _MIN(d.ClientRect.Right, rc.Left+120)
        int rcB = Math.Min(tex.Height, rcT + 120);             // @652
        if (rcR <= rcL || rcB <= rcT) return;
        Rectangle src = new Rectangle(rcL, rcT, rcR - rcL, rcB - rcT);
        Rectangle dst = new Rectangle(screenW - 120, 0, 120, 120);   // @655/657 (SCREENWIDTH-120), 0
        // @654-657：1 半透明（DrawBlendEx blendmode=0 = 50% 混合）/ 2 不透明（Draw）
        sb.Draw(tex, dst, src, _viewMiniMapStyle == 1 ? Color.White * 0.5f : Color.White);
        // @660：ix := (SCREENWIDTH-120) - rc.Left
        int ix = (screenW - 120) - rcL;

        // ---- @662-689 ActorList 循环：按 race 选色，命中范围内打 3×3 方块 ----
        // 台湾分支：RC_USERHUMAN(race 0) → 自己 255 / 他人 0(不画)；
        //           RCC_GUARD(12)/RCC_GUARD2(24)/RCC_MERCHANT(50) → 251；
        //           54,55 → 0；98,99 → 0；其余 → Visible and not Death and pos('(',UserName)=0 才 249
        if (actors != null)
        {
            foreach (var kv in actors)
            {
                RemoteActor a = kv.Value;
                if (a == null || a.Recog == myRecog) continue;
                int race = FeatureBits.Race(a.Feature);
                Color cl;
                if (race == 0)
                {
                    // 台湾 @678-679 这里 cl := 0（不画）；用户要求把其他玩家画成红点
                    if (a.Dead) continue;
                    cl = MM_HUM;
                }
                else if (race == 12 || race == 24 || race == 50) cl = MM_NPC;   // @670-673
                else if (race == 54 || race == 55) continue;   // @674-675 cl := 0
                else if (race == 98 || race == 99) continue;   // @676-677 cl := 0
                else
                {
                    if (a.Dead || (a.UserName ?? "").IndexOf('(') >= 0) continue;   // @679-680
                    cl = MM_MON;                               // @681 + @679-680 多条件 and
                }
                // @679 台湾还要求 a.Visible；本地 RemoteActor 无 Visible 字段（收到就在画），不额外过滤
                int amx = ix + (a.X * 48) / 32;                 // @664 mx := ix + (XX*48) div 32
                int amy = (a.Y * 32) / 32 - rcT;                // @665 (YY*32) div 32 - rc.Top
                if (amx - 1 < screenW - 120 || amx + 1 >= screenW) continue;
                if (amy - 1 < 0 || amy + 1 >= 120) continue;
                sb.Draw(_px, new Rectangle(amx - 1, amy - 1, 3, 3), cl);   // @678-686 3×3
            }
        }

        // ---- 自己：同公式，cl 255（#35CA00） ----
        int pmx = ix + mx;                                     // @664 mx := ix + (XX*48) div 32
        int pmy = my - rcT;                                    // @665 my := (YY*32) div 32 - rc.Top
        if (pmx >= 0 && pmx < screenW && pmy >= 0 && pmy < 120)
            sb.Draw(_px, new Rectangle(pmx - 1, pmy - 1, 3, 3), MM_SELF);   // @678-686 3×3 cl=255
    }

    /// <summary>把 lib 的 idx 帧在 ctl 内居中绘制（台湾 (Width-w) div 2 / (Height-h) div 2）</summary>
    private void DrawLibCentered(SpriteBatch sb, WilLibrary lib, int idx, UiControl ctl, int xAdj)
    {
        if (lib == null || idx < 0 || idx >= lib.ImageCount) return;
        WilFrame f = lib.GetFrame(idx);
        Texture2D t = lib.GetTexture(_device, idx);
        if (t == null) return;
        int x = ctl.SurfaceX(ctl.Left + (ctl.Width - f.Width) / 2) + xAdj;
        int y = ctl.SurfaceY(ctl.Top + (ctl.Height - f.Height) / 2);
        sb.Draw(t, new Vector2(x, y), Color.White);
    }

    /// <summary>立绘上的装备（WStateItem.GetCachedImage：画在 (x+ax, y+ay)）</summary>
    private void DrawStateItem(SpriteBatch sb, int u, int x, int y)
    {
        if (Inv == null || _stateItem == null) return;
        ClientItem it = Inv.UseItems[u];
        if (it.S.Empty) return;
        int looks = it.S.Looks;
        if (looks < 0 || looks >= _stateItem.ImageCount) return;
        WilFrame f = _stateItem.GetFrame(looks);
        Texture2D t = _stateItem.GetTexture(_device, looks);
        if (t != null) sb.Draw(t, new Vector2(x + f.Px, y + f.Py), Color.White);
    }

    /// <summary>TColor（$00BBGGRR）→ Color；本工程 NameColor 用 0xRRGGBB 常量</summary>
    private static Color ColorOf(int rgb) => new Color((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    // ================= 四十一、他人状态窗 DUserState1 =================

    /// <summary>
    /// sizeof(TUserStateInfo)（非 EI 版，Grobal2.pas@457-465）：
    /// Feature(4) + UserName string[14](15，对齐补 1 → 20) + NameColor(4) + GuildName(15，补 1 → 40)
    /// + GuildRankName(15，补 1 → 56) + UseItems[0..12] of TClientItem(84×13=1092) = **1148**。
    /// 与 RecordCodec.CLIENT_ITEM_SIZE(84)/STD_ITEM_SIZE(76) 同一套 Pack=4 布局。
    /// </summary>
    private const int USER_STATE_SIZE = 1148;

    /// <summary>台湾 Grobal2.pas @457-465 TUserStateInfo（`UseItems` 由 8 扩到 12 后共 13 格）</summary>
    public class UserStateInfo
    {
        public int Feature;                                     // @458
        public string UserName = "";                            // @459
        public int NameColor = 0xFFFFFF;                        // @460
        public string GuildName = "";                           // @461
        public string GuildRankName = "";                       // @462
        public readonly ClientItem[] UseItems = new ClientItem[13];   // @464 array[0..12]

        public UserStateInfo()
        {
            for (int i = 0; i < UseItems.Length; i++) UseItems[i] = new ClientItem();
        }
    }

    /// <summary>
    /// 台湾 FState.pas @1355-1361 + @1362-1419 布局：底板帧 370（232×325），
    /// `Left := SCREENWIDTH - d.Width - d.Width` = 800-232-232 = **336**、`Top := 0`。
    /// 13 个惰性悬停区（无贴图，只在悬停时记 MouseUserStateItem）+ 关闭钮帧 371 @(8,39)。
    /// </summary>
    private void BuildUserStateDlg()
    {
        UiWindow w = DUserState1;
        w.SetImgIndex(_prog, IMG_STATEWIN);                        // @1358 帧 370
        w.Left = SCREEN_W - w.Width - w.Width;                          // @1359 SCREENWIDTH - d.Width - d.Width → 336
        w.Top = 0;                                                 // @1360
        w.OnDirectPaint = PaintUserState1;                         // @5317-5416
        w.OnMouseDown = UserState1MouseDown;                       // @5418-5434
        w.OnMouseMove = UserState1MouseMove;                       // @5436-5440
        w.Visible = false;

        DCloseUS1.SetImgIndex(_prog, IMG_CLOSE);                   // @1417 帧 371
        DCloseUS1.Left = 8;                                        // @1418
        DCloseUS1.Top = 39;                                        // @1419
        DCloseUS1.OnDirectPaint = PaintOnlyWhenDowned;             // DFM: DPrevStateDirectPaint @2932，仅 Downed 画
        DCloseUS1.OnButtonClick = (s, x, y) => DUserState1.SetVisible(false);  // @5472-5475
        w.AddChild(DCloseUS1);

        // @1362-1415：13 个槽的坐标，顺序与 EquipU1[] 对齐（0=衣服 1=武器 2=灯/右手 3=项链 4=头盔 …）
        (int X, int Y, int W, int H)[] slots =
        {
            (38 + 58,  52 + 70,  53, 112), // 0 衣服 DDressUS1   @1394-1397
            (38 + 9,   52 + 28,  47,  87), // 1 武器 DWeaponUS1  @1390-1393
            (38 + 130, 52 + 73,  34,  31), // 2 灯   DLightUS1   @1370-1373（U_RIGHTHAND）
            (38 + 130, 52 + 35,  34,  31), // 3 项链 DNecklaceUS1 @1362-1365
            (38 + 77,  52 + 41,  18,  18), // 4 头盔 DHelmetUS1  @1366-1369
            (38 + 130, 52 + 124, 34,  31), // 5 臂环 L @1378-1381（U_ARMRINGL）
            (38 + 4,   52 + 124, 34,  31), // 6 臂环 R @1374-1377（U_ARMRINGR）
            (38 + 130, 52 + 163, 34,  31), // 7 戒指 L @1386-1389
            (38 + 4,   52 + 163, 34,  31), // 8 戒指 R @1382-1385
            (38 + 4,   52 + 202, 34,  31), // 9 护符 @1400-1403
            (38 + 46,  52 + 202, 34,  31), // 10 腰带 @1404-1407
            (38 + 88,  52 + 202, 34,  31), // 11 靴 @1408-1411
            (38 + 130, 52 + 202, 34,  31), // 12 符 @1412-1415
        };
        for (int i = 0; i < slots.Length; i++)
        {
            var s = slots[i];
            var b = new UiButton();
            b.Left = s.X; b.Top = s.Y; b.Width = s.W; b.Height = s.H;
            b.Tag = i;
            // 衣服/武器/头盔三格不绑 paint（由主绘制 @5351-5374 统一画），其余 10 格绑居中绘制
            if (i != 0 && i != 1 && i != 4) b.OnDirectPaint = PaintUserEquipSpot;
            // @5442-5470 DWeaponUS1MouseMove：Sender 决定 sel，命中就 MouseUserStateItem := UseItems[sel]
            b.OnMouseMove = (s2, x, y) =>
            {
                int k = s2.Tag as int? ?? 0;
                if (UserState1 != null && k >= 0 && k < 13)
                    CopyItemInto(MouseUserStateItem, UserState1.UseItems[EquipU1[k]]);
            };
            _us1Spots[i] = b;
            w.AddChild(b);
        }

        DBackground.AddChild(w);
    }

    /// <summary>@1785-1789 OpenUserState(ustate)：整份状态替换 + 开窗</summary>
    public void OpenUserState(UserStateInfo ustate)
    {
        UserState1 = ustate;
        DUserState1.SetVisible(true);
    }

    /// <summary>
    /// 台湾 ClMain.pas @6304-6311 ClientGetSendUserState：
    /// <c>DecodeBuffer(body, @ustate, sizeof(TUserStateInfo)); ustate.NameColor := GetRGB(...); OpenUserState(ustate)</c>。
    /// body 与 SM_BAGITEMS 同一套 DecodeBuffer/6bit 编码串，**定长 1148 字节的结构体**，
    /// 不是 '/' 分隔的文本（按文本切会把名字截在二进制中间，表现为「名字错、装备整片不显」）。
    /// </summary>
    public void ClientGetSendUserState(string body = null)
    {
        UserStateInfo us = new UserStateInfo();
        bool got = false;
        if (!string.IsNullOrEmpty(body))
        {
            byte[] raw = EdCode.Decode6BitBuf(body, USER_STATE_SIZE);
            if (raw != null && raw.Length >= USER_STATE_SIZE)
            {
                us.Feature = RecordCodec.I32(raw, 0);                       // @458 Feature
                us.UserName = RecordCodec.ShortString(raw, 4, 14);          // @459 string[14] → 4..18（19 补位）
                us.NameColor = RecordCodec.I32(raw, 20);                    // @460
                us.GuildName = RecordCodec.ShortString(raw, 24, 14);        // @461 → 24..38（39 补位）
                us.GuildRankName = RecordCodec.ShortString(raw, 40, 14);    // @462 → 40..54（55 补位）
                byte[] one = new byte[RecordCodec.CLIENT_ITEM_SIZE];
                for (int i = 0; i < 13; i++)                                // @464 UseItems[0..12]，起点 56
                {
                    Array.Copy(raw, 56 + i * RecordCodec.CLIENT_ITEM_SIZE,
                               one, 0, RecordCodec.CLIENT_ITEM_SIZE);
                    us.UseItems[i] = RecordCodec.DecodeClientItem(one);
                }
                got = true;
            }
            else Dbg($"[UserState] body 解码长度不足 {raw?.Length ?? 0} < {USER_STATE_SIZE}");
        }
        if (!got)
        {
            // 无有效 body（单机走查）：一个带行会的男战士，仅用于核对 13 格布局
            us.Feature = FeatureBits.Make(0, 0, 0, 1);
            us.UserName = "路人甲";
            us.GuildName = "测试行会";
            us.GuildRankName = "成员";
            us.NameColor = 0xFFFF00;
            FillDemoEquip(us);
        }
        us.NameColor = GetRGBColor(us.NameColor);                       // @6309 GetRGB
        Dbg($"[UserState] open user={us.UserName} guild={us.GuildName} feat={us.Feature}");
        OpenUserState(us);
    }

    /// <summary>演示装备：从背包里挑几件塞进 13 格（找不到就留空，绘制会自然跳过）</summary>
    private void FillDemoEquip(UserStateInfo us)
    {
        if (Inv == null) return;
        int dress = -1, weapon = -1, helmet = -1, neck = -1;
        for (int i = 0; i < Inventory.MAXBAGITEM; i++)
        {
            ClientItem it = Inv.ItemArr[i];
            if (it == null || it.S.Empty) continue;
            switch (it.S.StdMode)
            {
                case 10: if (dress < 0) dress = i; break;           // 衣服
                case 5: case 6: if (weapon < 0) weapon = i; break;  // 武器
                case 15: if (helmet < 0) helmet = i; break;         // 头盔
                case 19: case 20: case 21: case 22: case 23:
                    if (neck < 0) neck = i; break;                  // 项链类
            }
        }
        if (dress >= 0) CopyItemInto(us.UseItems[Inventory.U_DRESS], Inv.ItemArr[dress]);
        if (weapon >= 0) CopyItemInto(us.UseItems[Inventory.U_WEAPON], Inv.ItemArr[weapon]);
        if (helmet >= 0) CopyItemInto(us.UseItems[Inventory.U_HELMET], Inv.ItemArr[helmet]);
        if (neck >= 0) CopyItemInto(us.UseItems[Inventory.U_NECKLACE], Inv.ItemArr[neck]);
        // 一对戒指直接借用背包前两个非空格（演示用，只为让左右两格都有图）
        int r = 0;
        for (int i = 0; i < Inventory.MAXBAGITEM && r < 2; i++)
        {
            ClientItem it = Inv.ItemArr[i];
            if (it == null || it.S.Empty) continue;
            if (it.S.StdMode == 22) continue;
            CopyItemInto(us.UseItems[r == 0 ? Inventory.U_RINGL : Inventory.U_RINGR], it);
            r++;
        }
    }

    /// <summary>@6309 GetRGB：TColor($00BBGGRR) → 0xRRGGBB（本地 NameColor 统一按 RRGGBB 存）</summary>
    private static int GetRGBColor(int c)
    {
        int b = (c >> 16) & 0xFF, g = (c >> 8) & 0xFF, r = c & 0xFF;
        return (r << 16) | (g << 8) | b;
    }

    /// <summary>
    /// 台湾 FState.pas @5317-5416 DUserState1DirectPaint：底板 → 立绘(376/377) → 头发(440/480+hair div 2)
    /// → 衣服/武器/头盔(WStateItem 带锚点) → 悬停三行 @(Left+37, Top+272) → 名字 @Top+23 居中
    /// → 行会 @(Left+45, Top+58)。注意行会是 **Top+58**（本人状态窗是 +55）。
    /// </summary>
    private void PaintUserState1(UiControl sender, SpriteBatch sb)
    {
        UiWindow w = DUserState1;
        DrawImg(sb, IMG_STATEWIN, w.SurfaceX(w.Left), w.SurfaceY(w.Top));      // @5327-5329

        UserStateInfo us = UserState1;
        if (us != null)
        {
            // @5332-5335：sex/hair 都从他人 Feature 取，跟自己没关系
            int sex = FeatureBits.Dress(us.Feature) % 2;
            int hair = FeatureBits.Hair(us.Feature);
            int pgidx = sex == 1 ? IMG_PORTRAIT_F : IMG_PORTRAIT_M;            // 377 女 / 376 男
            int bbx = w.Left + 38, bby = w.Top + 52;                           // @5336-5337
            DrawImg(sb, pgidx, w.SurfaceX(bbx), w.SurfaceY(bby));              // @5338-5340

            bbx -= 7;                                                          // @5341
            bby += 44;                                                          // @5342
            int hr = (sex == 1 ? IMG_HAIR_BASE_F : IMG_HAIR_BASE_M) + hair / 2; // @5344-5345
            if (hr > 0) DrawAnchored(sb, hr, w.SurfaceX(bbx), w.SurfaceY(bby));  // @5346-5350

            DrawUserStateItem(sb, us.UseItems[Inventory.U_DRESS], w.SurfaceX(bbx), w.SurfaceY(bby));   // @5351-5358
            DrawUserStateItem(sb, us.UseItems[Inventory.U_WEAPON], w.SurfaceX(bbx), w.SurfaceY(bby));  // @5359-5366
            DrawUserStateItem(sb, us.UseItems[Inventory.U_HELMET], w.SurfaceX(bbx), w.SurfaceY(bby));  // @5367-5374

            if (UiGlobal.Font != null)
            {
                // @5377-5401 悬停三行：名字黄、数值红（Dura=0 时）/白
                if (!MouseUserStateItem.S.Empty)
                {
                    int l = w.SurfaceX(w.Left + 37);
                    int t = w.SurfaceY(w.Top + 272);
                    // 台湾 DUserState1DirectPaint@5384-5391 这一段**没有改 Font.Size**，走的是全局默认 9pt；
                    // 行距是 TextHeight('A')+2。实测宋体 9pt 的 TextHeight('A') = 12，故行距 14、第三行 28。
                    // 本地此前把 TextHeight('A') 误估成 16，算出 18，又为了「和状态窗一致」换成 8pt 小字 + 13，
                    // 字号和行距两处都偏离了原文。这里回 9pt（DrawTextAt）+ 14。
                    // 另外 @5388 把 Font.Color 设成 hcolor 之后 d1/d2/d3 三行都用它（Dura=0 → 红），
                    // 本地原先把 d2/d3 写死白色，也一并改回 hc。
                    const int lh = 14;
                    string iname, d1, d2, d3;
                    Inv.GetMouseItemInfo(MouseUserStateItem, _me, true, out iname, out d1, out d2, out d3, out bool _useable);
                    if (!string.IsNullOrEmpty(iname))
                    {
                        Color hc = MouseUserStateItem.Dura == 0 ? Color.Red : Color.White;
                        DrawTextAt(sb, iname, l, t, Color.Yellow);                        // @5387 clYellow
                        DrawTextAt(sb, d1, l + (int)MeasureWidth(iname), t, hc);          // @5389 hcolor
                        DrawTextAt(sb, d2, l, t + lh, hc);                                // @5390 hcolor
                        DrawTextAt(sb, d3, l, t + lh * 2, hc);                            // @5391 hcolor
                    }
                }

                // @5404-5411 名字居中 + 行会银灰
                if (!string.IsNullOrEmpty(us.UserName))
                {
                    int tx = w.SurfaceX(w.Left + 122) - (int)(MeasureWidth(us.UserName) / 2);
                    DrawTextAt(sb, us.UserName, tx, w.SurfaceY(w.Top + 23), ColorOf(us.NameColor));  // @5406-5408
                }
                string guild = (us.GuildName + " " + us.GuildRankName).Trim();
                if (guild.Length != 0)
                    DrawTextAt(sb, guild, w.SurfaceX(w.Left + 45), w.SurfaceY(w.Top + 58), Silver);    // @5409-5411
            }
        }
    }

    /// <summary>立绘上的他人装备（WStateItem.GetCachedImage：画在 (x+ax, y+ay)）</summary>
    private void DrawUserStateItem(SpriteBatch sb, ClientItem it, int x, int y)
    {
        if (it == null || it.S.Empty || _stateItem == null) return;
        int looks = it.S.Looks;
        if (looks < 0 || looks >= _stateItem.ImageCount) return;
        WilFrame fr = _stateItem.GetFrame(looks);
        Texture2D t = _stateItem.GetTexture(_device, looks);
        if (t != null) sb.Draw(t, new Vector2(x + fr.Px, y + fr.Py), Color.White);
    }

    /// <summary>
    /// 台湾 @5484-5600 十个 xxxUS1DirectPaint：把装备图**居中**画在槽里
    /// `(Width-w) div 2` / `(Height-h) div 2`（衣服/武器/头盔三格不画，交给主绘制）
    /// </summary>
    private void PaintUserEquipSpot(UiControl sender, SpriteBatch sb)
    {
        var b = sender as UiButton;
        if (b == null || UserState1 == null || _stateItem == null) return;
        int k = b.Tag as int? ?? 0;
        if (k < 0 || k >= 13) return;
        ClientItem it = UserState1.UseItems[EquipU1[k]];
        if (it.S.Empty) return;
        int looks = it.S.Looks;
        if (looks < 0 || looks >= _stateItem.ImageCount) return;
        WilFrame fr = _stateItem.GetFrame(looks);
        Texture2D t = _stateItem.GetTexture(_device, looks);
        if (t == null) return;
        int dx = b.SurfaceX(b.Left + (b.Width - fr.Width) / 2);
        int dy = b.SurfaceY(b.Top + (b.Height - fr.Height) / 2);
        sb.Draw(t, new Vector2(dx, dy), Color.White);
    }

    /// <summary>
    /// @5418-5434 DUserState1MouseDown：点在 **(42,201)×(54,71)** 这段（行会名那一行）时，
    /// 把行会名填进聊天输入框并聚焦。台湾用的是 `LocalX - Left`，本地的回调已在窗口坐标系里，直接比。
    /// </summary>
    private void UserState1MouseDown(UiControl sender, int x, int y)
    {
        if (UserState1 == null) return;
        int lx = x - DUserState1.SurfaceX(DUserState1.Left);
        int ly = y - DUserState1.SurfaceY(DUserState1.Top);
        if (lx > 42 && lx < 201 && ly > 54 && ly < 71)                        // @5423
        {
            if (!string.IsNullOrEmpty(UserState1.GuildName))                   // @5425
            {
                // @5426-5431 开 EdChat、聚焦、填行会名、光标到末尾
                OnOpenChatWithText?.Invoke(UserState1.GuildName);
                Dbg($"[UserState] fill chat guild={UserState1.GuildName}");
            }
        }
    }

    /// <summary>
    /// @5436-5440 DUserState1MouseMove：鼠标**不在任何装备格上**时清空悬停记录。
    /// 台湾靠 VCL 的事件模型天然满足（父窗口只在鼠标不落在子控件上时才收到 MouseMove）；
    /// 本地的 UiControl 是子→父冒泡，父若直接清会把子刚赋的值抹掉，
    /// 所以这里先判「落点是否在 13 格之内」，落内直接 return，效果与台湾一致。
    /// </summary>
    private void UserState1MouseMove(UiControl sender, int x, int y)
    {
        int lx = x - DUserState1.SurfaceX(DUserState1.Left);
        int ly = y - DUserState1.SurfaceY(DUserState1.Top);
        for (int i = 0; i < 13; i++)
        {
            var b = _us1Spots[i];
            if (b == null) continue;
            if (lx >= b.Left && lx < b.Left + b.Width &&
                ly >= b.Top && ly < b.Top + b.Height) return;
        }
        MouseUserStateItem.SetEmpty();                                        // @5439
    }

    // ================= 四十二、调整属性窗 DAdjustAbility =================

    /// <summary>
    /// 台湾 Grobal2.pas @109-120 TNakedAbility：DC/MC/SC/AC/MAC/HP/MP/Hit/Speed + Reserved 共 10 个 word。
    /// 语义（关键，勿按普通属性理解）：
    /// <list type="bullet">
    ///   <item><c>BonusTick.X</c> = 「几点换 1 点」的除数（服务器下发）</item>
    ///   <item><c>BonusAbil.X</c> = 已经加点得到的累计量（也是除数口径，不是最终属性）</item>
    ///   <item><c>NakedAbil.X</c> = 裸体属性，本身是 lo/hi 打包的 word，会被 <c>AdjustAb</c> 拆成字节</item>
    ///   <item><c>BonusAbilChg.X</c> = 本次窗口内待提交的加点（关窗回滚、确定提交）</item>
    /// </list>
    /// </summary>
    public class NakedAbility
    {
        public int Dc, Mc, Sc, Ac, Mac, Hp, Mp, Hit, Speed, Reserved;

        public void Clear()
        {
            Dc = Mc = Sc = Ac = Mac = Hp = Mp = Hit = Speed = Reserved = 0;
        }

        public NakedAbility Clone()
        {
            var n = new NakedAbility();
            n.Dc = Dc; n.Mc = Mc; n.Sc = Sc; n.Ac = Ac; n.Mac = Mac;
            n.Hp = Hp; n.Mp = Mp; n.Hit = Hit; n.Speed = Speed; n.Reserved = Reserved;
            return n;
        }
    }

    public const int CmAdjustBonus = 1043;   // Grobal2.pas @1146  CM_ADJUST_BONUS
    public const int SmAdjustBonus = 811;    // Grobal2.pas @1033  SM_ADJUST_BONUS
    public const int RmAdjustBonus = 10400;  // Grobal2.pas @1294  RM_ADJUST_BONUS

    /// <summary>台湾 FState.pas @21-31 AdjustAbilHints[0..8]（行尾空格照抄原文）</summary>
    private static readonly string[] AdjustAbilHints =
    {
        "物理攻击力 ",        // @22
        "魔法力 (魔法师)",    // @23
        "精神力 (道士)",      // @24
        "防御力 ",            // @25
        "魔法防御力",         // @26
        "体力 ",              // @27
        "魔法力",             // @28
        "准确度 ",            // @29
        "躲避率 ",            // @30
    };

    /// <summary>@1741 DAdjustAbility（帧 226 = 332×347）</summary>
    public UiWindow DAdjustAbility = new UiWindow();
    /// <summary>@1742-1744 帧 64 = 16×23 @ (316,1)</summary>
    public UiButton DAdjustAbilClose = new UiButton();
    /// <summary>@1745-1747 帧 62 = 76×33 @ (220,298)</summary>
    public UiButton DAdjustAbilOk = new UiButton();

    /// <summary>@1749-1757 九个 DPlusXxx，帧 227（12×11），Left 一律 217</summary>
    private readonly UiButton[] _adjPlus = new UiButton[9];
    /// <summary>@1759-1767 九个 DMinusXxx，帧 228（12×11），Left 一律 227（只比 Plus 右移 10px，台湾两排重叠 2px）</summary>
    private readonly UiButton[] _adjMinus = new UiButton[9];

    // ---- ClMain.pas @435-439 的五个私有字段 ----
    public int BonusPoint;                          // @435  剩余可分配点数
    public int SaveBonusPoint;                      // @435  开窗快照，关窗回滚
    public NakedAbility BonusTick = new NakedAbility();  // @436  除数
    public NakedAbility BonusAbil = new NakedAbility();  // @437  已加点累计
    public NakedAbility NakedAbil = new NakedAbility();  // @438  裸体 lo/hi 打包
    public NakedAbility BonusAbilChg = new NakedAbility(); // @439 本次待提交

    /// <summary>演示开关：-1 = 不注入；>=0 = BuildXxx 时按该点数造一组演示数据</summary>
    public int AdjustAbilityDemo = -1;

    /// <summary>Game1 每帧写入（台湾 IsKeyPressed(VK_CONTROL) 的等价物，@6053 / @6072）</summary>
    public bool CtrlDown;

    /// <summary>九项的 Top 序列（@1749-1767 逐行照抄，Plus 与 Minus 一一对应）</summary>
    private static readonly int[] AdjTop = { 101, 121, 140, 160, 181, 201, 220, 240, 261 };

    /// <summary>台湾 FState.pas @1739-1767：背板先立帧、再摆子控件（与四十/四十一条铁律一致）</summary>
    private void BuildAdjustAbilityDlg()
    {
        UiWindow w = DAdjustAbility;
        w.SetImgIndex(_prog, 226);                          // @1741
        w.Left = 0;                                         // @1855
        w.Top = 0;                                          // @1856
        w.OnDirectPaint = PaintAdjustAbility;               // @5932-6046
        w.OnMouseMove = AdjustAbilityMouseMove;             // @6127-6150
        w.Visible = false;
        w.Floating = true;

        DAdjustAbilClose.SetImgIndex(_prog, 64);            // @1742
        DAdjustAbilClose.Left = 316;                        // @1743
        DAdjustAbilClose.Top = 1;                           // @1744
        DAdjustAbilClose.OnDirectPaint = PaintOnlyWhenDowned;   // DFM: DccCloseDirectPaint，仅 Downed 画
        DAdjustAbilClose.OnButtonClick = (s, x, y) => CloseAdjustAbilClick();  // @5926-5930
        w.AddChild(DAdjustAbilClose);

        DAdjustAbilOk.SetImgIndex(_prog, 62);               // @1745
        DAdjustAbilOk.Left = 220;                           // @1746
        DAdjustAbilOk.Top = 298;                            // @1747
        DAdjustAbilOk.OnDirectPaint = PaintOnlyWhenDowned;  // DFM: DccCloseDirectPaint，仅 Downed 画
        DAdjustAbilOk.OnButtonClick = (s, x, y) => AdjustAbilOkClick();        // @6121-6125
        w.AddChild(DAdjustAbilOk);

        for (int i = 0; i < 9; i++)
        {
            UiButton pb = new UiButton();
            pb.SetImgIndex(_prog, 227);                     // @1749-1757
            pb.Left = 217;                                  // @1749-1757
            pb.Top = AdjTop[i];
            pb.Tag = i;                                     // 台湾用 Sender 判别，本地用序号
            pb.OnButtonClick = (s, x, y) => PlusAbilClick(s.Tag as int? ?? 0);   // @6048-6066
            _adjPlus[i] = pb;
            w.AddChild(pb);

            UiButton mb = new UiButton();
            mb.SetImgIndex(_prog, 228);                     // @1759-1767
            mb.Left = 227;                                  // @1759-1767
            mb.Top = AdjTop[i];
            mb.Tag = i;
            mb.OnButtonClick = (s, x, y) => MinusAbilClick(s.Tag as int? ?? 0);  // @6068-6119
            _adjMinus[i] = mb;
            w.AddChild(mb);
        }

        DBackground.AddChild(w);

        if (AdjustAbilityDemo >= 0) BuildAdjustAbilityDemo(AdjustAbilityDemo);
    }

    /// <summary>
    /// 演示数据（无网络层，台湾这两个 record 全靠服务器 SM_ADJUST_BONUS 下发，见 ClMain.pas @5500-5511）：
    ///   BonusTick 取「点数/点」的常见量级，BonusAbil 从 0 起，NakedAbil 用 lo/hi 打包值（lo + hi&lt;&lt;8）。
    /// 只造数据，不改任何逻辑分支。
    /// </summary>
    private void BuildAdjustAbilityDemo(int points)
    {
        BonusPoint = points;
        SaveBonusPoint = points;
        BonusAbilChg.Clear();

        // 每点换算比（除数）：攻击/魔法/道术 4 点换 1、AC/MAC 3 点换 1、HP/MP 5 点换 1、Hit/Speed 6 点换 1
        BonusTick.Dc = 4; BonusTick.Mc = 4; BonusTick.Sc = 4;
        BonusTick.Ac = 3; BonusTick.Mac = 3;
        BonusTick.Hp = 5; BonusTick.Mp = 5;
        BonusTick.Hit = 6; BonusTick.Speed = 6;

        // NakedAbil：Lobyte(abil)=lo、Hibyte(abil)=hi，AdjustAb 会按「先抬 lo 到 lo+1&lt;hi 不成立再抬 hi」分配
        NakedAbil.Dc = 0x0201;    // lo=1 hi=2
        NakedAbil.Mc = 0x0200;    // lo=0 hi=2
        NakedAbil.Sc = 0x0200;
        NakedAbil.Ac = 0x0300;    // AC 不走 AdjustAb，整个 aac 全给 hi（@5987）
        NakedAbil.Mac = 0x0100;
        NakedAbil.Hp = 0;
        NakedAbil.Mp = 0;
        NakedAbil.Hit = 0;
        NakedAbil.Speed = 0;

        SyncPlusAbilVisible();
    }

    /// <summary>ClMain.pas @3658-3662：BonusPoint &gt; 0 才让 DBotPlusAbil 可见</summary>
    public void SyncPlusAbilVisible()
    {
        if (_dBot[4] != null) _dBot[4].Visible = BonusPoint > 0;
    }

    /// <summary>台湾 FState.pas @1853-1860 OpenAdjustAbility（触发点 @5045-5048 DBotPlusAbilClick）</summary>
    public void OpenAdjustAbility()
    {
        DAdjustAbility.Left = 0;                            // @1855
        DAdjustAbility.Top = 0;                             // @1856
        SaveBonusPoint = BonusPoint;                        // @1857
        BonusAbilChg.Clear();                               // @1858
        DAdjustAbility.SetVisible(true);                    // @1859
    }

    /// <summary>
    /// 台湾 FState.pas @5934-5946 内嵌过程 AdjustAb（原样算法）：
    /// 把 <paramref name="val"/> 点分配到 lo/hi 增量，优先抬 lo 直到 lo+1 &lt; hi 不再成立，之后全抬 hi。
    /// 注意形参 <c>abil: byte</c> —— 传进来的 word 会被截断，所以这里先按 byte 取低位、再按 Lobyte/Hibyte 拆。
    /// </summary>
    private static void AdjustAb(int abil, int val, out int lov, out int hiv)
    {
        int lo = abil & 0xFF;                               // Lobyte(abil)  @5939
        int hi = (abil >> 8) & 0xFF;                        // Hibyte(abil)  @5940
        lov = 0; hiv = 0;                                   // @5941
        for (int i = 1; i <= val; i++)                      // @5942-5945
        {
            if (lo + 1 < hi) { lo++; lov++; }
            else { hi++; hiv++; }
        }
    }

    /// <summary>Delphi `a div b` 在 b=0 时会崩；服务器保证 BonusTick 非 0，本地演示数据可能为 0，这里退化返回 0</summary>
    private static int Div0(int a, int b) => b == 0 ? 0 : a / b;

    /// <summary>台湾 FState.pas @5932-6046 DAdjustAbilityDirectPaint（逐字照抄，含台湾把 AC/MAC 的 AdjustAb 注释掉这一处）</summary>
    private void PaintAdjustAbility(UiControl sender, SpriteBatch sb)
    {
        if (_me == null) return;

        UiWindow w = DAdjustAbility;
        // 背板：台湾原文写 `d := DMenuDlg.WLib.Images[FaceIndex]`（@5955 笔误，同一 WProgUse，行为等价）
        DrawImg(sb, 226, w.SurfaceX(w.Left), w.SurfaceY(w.Top));

        // 银灰四行提示 @ (Left+36, Top+22)，行距 14
        int l = w.SurfaceX(w.Left + 36);                    // @5963
        int m = w.SurfaceY(w.Top + 22);                     // @5964
        DrawTextAt(sb, "恭喜: 你已经到了下一个等级了!", l, m, Silver);        // @5966
        DrawTextAt(sb, "选择你想提高的能力。", l, m + 14, Silver);            // @5967
        DrawTextAt(sb, "这样的选择你只可以做一次。", l, m + 14 * 2, Silver);  // @5968
        DrawTextAt(sb, "最好能很小心的选择。", l, m + 14 * 3, Silver);        // @5969

        // 换算量 @5976-5980
        int adc = Div0(BonusAbil.Dc + BonusAbilChg.Dc, BonusTick.Dc);
        int amc = Div0(BonusAbil.Mc + BonusAbilChg.Mc, BonusTick.Mc);
        int asc = Div0(BonusAbil.Sc + BonusAbilChg.Sc, BonusTick.Sc);
        int aac = Div0(BonusAbil.Ac + BonusAbilChg.Ac, BonusTick.Ac);
        int amac = Div0(BonusAbil.Mac + BonusAbilChg.Mac, BonusTick.Mac);

        AdjustAb(NakedAbil.Dc, adc, out int ldc, out int hdc);   // @5982
        AdjustAb(NakedAbil.Mc, amc, out int lmc, out int hmc);   // @5983
        AdjustAb(NakedAbil.Sc, asc, out int lsc, out int hsc);   // @5984
        // @5985-5986 台湾把这两行注释掉了
        int lac = 0, hac = aac;                              // @5987
        int lmac = 0, hmac = amac;                            // @5988

        // 白字左列 @ (Left+100, Top+101)，行距 20，共 9 行 + 1 行 BonusPoint
        l = w.SurfaceX(w.Left + 100);                        // @5973
        m = w.SurfaceY(w.Top + 101);                         // @5974

        DrawTextAt(sb, (_me.DcLow + ldc) + "-" + (_me.DcHigh + hdc), l, m + 0, Color.White);      // @5990
        DrawTextAt(sb, (_me.McLow + lmc) + "-" + (_me.McHigh + hmc), l, m + 20, Color.White);     // @5991
        DrawTextAt(sb, (_me.ScLow + lsc) + "-" + (_me.ScHigh + hsc), l, m + 40, Color.White);     // @5992
        DrawTextAt(sb, (_me.AcLow + lac) + "-" + (_me.AcHigh + hac), l, m + 60, Color.White);     // @5993
        DrawTextAt(sb, (_me.MacLow + lmac) + "-" + (_me.MacHigh + hmac), l, m + 80, Color.White); // @5994
        DrawTextAt(sb, (_me.MaxHp + Div0(BonusAbil.Hp + BonusAbilChg.Hp, BonusTick.Hp)).ToString(), l, m + 100, Color.White);      // @5995
        DrawTextAt(sb, (_me.MaxMp + Div0(BonusAbil.Mp + BonusAbilChg.Mp, BonusTick.Mp)).ToString(), l, m + 120, Color.White);      // @5996
        DrawTextAt(sb, (_me.HitPoint + Div0(BonusAbil.Hit + BonusAbilChg.Hit, BonusTick.Hit)).ToString(), l, m + 140, Color.White); // @5997
        DrawTextAt(sb, (_me.SpeedPoint + Div0(BonusAbil.Speed + BonusAbilChg.Speed, BonusTick.Speed)).ToString(), l, m + 160, Color.White); // @5998

        DrawTextAt(sb, BonusPoint.ToString(), l, m + 180, Color.Yellow);   // @6000-6001

        // 白字/银灰右列 @ (Left+155, Top+101)，行距 20，9 行 `chg+base/tick`；chg>0 白、否则银灰（@6007-6041）
        l = w.SurfaceX(w.Left + 155);                        // @6004
        m = w.SurfaceY(w.Top + 101);                         // @6005

        DrawChgLine(sb, BonusAbilChg.Dc + BonusAbil.Dc, BonusTick.Dc, BonusAbilChg.Dc > 0, l, m + 0);       // @6007-6009
        DrawChgLine(sb, BonusAbilChg.Mc + BonusAbil.Mc, BonusTick.Mc, BonusAbilChg.Mc > 0, l, m + 20);      // @6011-6013
        DrawChgLine(sb, BonusAbilChg.Sc + BonusAbil.Sc, BonusTick.Sc, BonusAbilChg.Sc > 0, l, m + 40);      // @6015-6017
        DrawChgLine(sb, BonusAbilChg.Ac + BonusAbil.Ac, BonusTick.Ac, BonusAbilChg.Ac > 0, l, m + 60);      // @6019-6021
        DrawChgLine(sb, BonusAbilChg.Mac + BonusAbil.Mac, BonusTick.Mac, BonusAbilChg.Mac > 0, l, m + 80);  // @6023-6025
        DrawChgLine(sb, BonusAbilChg.Hp + BonusAbil.Hp, BonusTick.Hp, BonusAbilChg.Hp > 0, l, m + 100);      // @6027-6029
        DrawChgLine(sb, BonusAbilChg.Mp + BonusAbil.Mp, BonusTick.Mp, BonusAbilChg.Mp > 0, l, m + 120);     // @6031-6033
        DrawChgLine(sb, BonusAbilChg.Hit + BonusAbil.Hit, BonusTick.Hit, BonusAbilChg.Hit > 0, l, m + 140);  // @6035-6037
        DrawChgLine(sb, BonusAbilChg.Speed + BonusAbil.Speed, BonusTick.Speed, BonusAbilChg.Speed > 0, l, m + 160); // @6039-6041
    }

    private void DrawChgLine(SpriteBatch sb, int cur, int tick, bool changed, int x, int y)
    {
        DrawTextAt(sb, cur + "/" + tick, x, y, changed ? Color.White : Silver);
    }

    /// <summary>台湾 FState.pas @6048-6066 DPlusDCClick（九个 Plus 共用）：Ctrl 一次 10 点、否则 1 点</summary>
    private void PlusAbilClick(int k)
    {
        if (BonusPoint <= 0) return;                        // @6052
        // @6053：Ctrl 且 BonusPoint>10 才一次 10（严格照抄 `> 10`，不是 `>= 10`）
        int incp = (CtrlDown && BonusPoint > 10) ? 10 : 1;  // @6053-6054
        BonusPoint -= incp;                                 // @6055
        AddChg(k, incp);                                    // @6056-6064
    }

    /// <summary>
    /// 台湾 FState.pas @6068-6119 DMinusDCClick（九个 Minus 共用）。
    /// 注意 Ctrl 判断用的是 <c>BonusPoint-10 &gt; 0</c>（剩余点数够不够一次减 10），不是 chg 够不够 —— 原文如此，照抄。
    /// 每支分支都是 <c>if Chg.X &gt;= decp then Dec(Chg.X); Inc(BonusPoint)</c>。
    /// </summary>
    private void MinusAbilClick(int k)
    {
        int decp = (CtrlDown && BonusPoint - 10 > 0) ? 10 : 1;   // @6072-6073
        if (GetChg(k) >= decp)                                    // @6075 / @6080 / ...
        {
            AddChg(k, -decp);                                     // @6076
            BonusPoint += decp;                                   // @6077
        }
    }

    /// <summary>九项序号 → BonusAbilChg 字段（序号与 UI 行、AdjustAbilHints 完全一致：DC..Speed）</summary>
    private int GetChg(int k)
    {
        switch (k)
        {
            case 0: return BonusAbilChg.Dc;
            case 1: return BonusAbilChg.Mc;
            case 2: return BonusAbilChg.Sc;
            case 3: return BonusAbilChg.Ac;
            case 4: return BonusAbilChg.Mac;
            case 5: return BonusAbilChg.Hp;
            case 6: return BonusAbilChg.Mp;
            case 7: return BonusAbilChg.Hit;
            case 8: return BonusAbilChg.Speed;
            default: return 0;
        }
    }

    private void AddChg(int k, int delta)
    {
        switch (k)
        {
            case 0: BonusAbilChg.Dc += delta; break;
            case 1: BonusAbilChg.Mc += delta; break;
            case 2: BonusAbilChg.Sc += delta; break;
            case 3: BonusAbilChg.Ac += delta; break;
            case 4: BonusAbilChg.Mac += delta; break;
            case 5: BonusAbilChg.Hp += delta; break;
            case 6: BonusAbilChg.Mp += delta; break;
            case 7: BonusAbilChg.Hit += delta; break;
            case 8: BonusAbilChg.Speed += delta; break;
        }
    }

    /// <summary>台湾 FState.pas @5926-5930 DAdjustAbilCloseClick：关窗即回滚（BonusPoint := SaveBonusPoint）</summary>
    private void CloseAdjustAbilClick()
    {
        DAdjustAbility.SetVisible(false);                        // @5928
        BonusPoint = SaveBonusPoint;                             // @5929
    }

    /// <summary>台湾 FState.pas @6121-6125 DAdjustAbilOkClick：先发 CM_ADJUST_BONUS，再关窗（不回滚）</summary>
    private void AdjustAbilOkClick()
    {
        SendAdjustBonus(BonusPoint, BonusAbilChg);               // @6123
        DAdjustAbility.SetVisible(false);                        // @6124
    }

    /// <summary>
    /// 台湾 ClMain.pas @3524-3530 SendAdjustBonus：<c>MakeDefaultMsg(CM_ADJUST_BONUS, remain)</c> + 20 字节 TNakedAbility
    /// （<c>EncodeBuffer(@babil, sizeof(TNakedAbility))</c>）。
    /// 本地无网络层，改为「直接生效」—— 等价于服务器 SM_ADJUST_BONUS（@4097-4100 → ClientGetAdjustBonus @5500）回包后的状态：
    /// chg 并进 BonusAbil、清空 chg、快照前移（已提交的点数不再可被关闭钮回滚）。
    /// </summary>
    public void SendAdjustBonus(int remain, NakedAbility babil)
    {
        // 台湾 TNakedAbility = 10 × word（20 字节小端）：DC/MC/SC/AC/MAC/HP/MP/Hit/Speed/Reserved
        byte[] raw = new byte[20];
        int[] v = {
            babil?.Dc ?? 0, babil?.Mc ?? 0, babil?.Sc ?? 0, babil?.Ac ?? 0, babil?.Mac ?? 0,
            babil?.Hp ?? 0, babil?.Mp ?? 0, babil?.Hit ?? 0, babil?.Speed ?? 0, babil?.Reserved ?? 0,
        };
        for (int i = 0; i < 10; i++)
        {
            raw[i * 2] = (byte)(v[i] & 0xFF);
            raw[i * 2 + 1] = (byte)((v[i] >> 8) & 0xFF);
        }
        OnSendClientMessageBuf?.Invoke(MsgId.CM_ADJUST_BONUS, remain, 0, 0, 0, raw);   // @3524-3530
        // 服务端回 SM_ADJUST_BONUS@811 → ClientGetAdjustBonus 才更新 BonusAbil
        Dbg($"[Adjust] → CM_ADJUST_BONUS remain={remain} chg={v[0]}/{v[1]}/{v[2]}/{v[3]}/{v[4]}/{v[5]}/{v[6]}/{v[7]}/{v[8]}");
    }

    /// <summary>
    /// 台湾 FState.pas @6127-6150 DAdjustAbilityMouseMove：
    /// 只有左列 <c>lx∈[50,150)</c> 且命中九行之一 <c>ly∈[98+i*20, 98+(i+1)*20)</c> 才出提示，否则清空。
    /// 提示坐标 = 窗原点 + 局部位 + (10, 5)，颜色 clWhite（本地 OnShowHint 只收 3 参数，色值统一走调用方）。
    /// </summary>
    private void AdjustAbilityMouseMove(UiControl sender, int x, int y)
    {
        int lx = x - DAdjustAbility.SurfaceX(DAdjustAbility.Left);   // @6134
        int ly = y - DAdjustAbility.SurfaceY(DAdjustAbility.Top);    // @6135
        bool flag = false;                                            // @6136
        if (lx >= 50 && lx < 150)                                     // @6137
        {
            for (int i = 0; i < 9; i++)                               // @6138 DC,MC,SC.. 九行
            {
                if (ly >= 98 + i * 20 && ly < 98 + (i + 1) * 20)      // @6139
                {
                    OnShowHint?.Invoke(                               // @6140-6144
                        DAdjustAbility.SurfaceX(DAdjustAbility.Left) + lx + 10,
                        DAdjustAbility.SurfaceY(DAdjustAbility.Top) + ly + 5,
                        AdjustAbilHints[i]);
                    flag = true;
                    break;
                }
            }
        }
        if (!flag) OnClearHint?.Invoke();                             // @6149-6150
    }

    /// <summary>
    /// 台湾 ClMain.pas @5500-5511 ClientGetAdjustBonus：bonus 走 msg.Recog，body 按 '/' 切三段 →
    /// BonusTick / BonusAbil / NakedAbil，随后清空 chg。
    /// 本地无 6bit 解码（DecodeBuffer 未接入），body 约定为「三段逗号分隔数字」，每段 9 个数（Dc,Mc,Sc,Ac,Mac,Hp,Mp,Hit,Speed）。
    /// </summary>
    public void ClientGetAdjustBonus(int bonus, string body = null)
    {
        BonusPoint = bonus;                                     // @5504
        if (!string.IsNullOrEmpty(body))
        {
            string rest = body;
            rest = GetValidStr3(rest, out string s1, '/');       // @5505 str1
            string s3 = GetValidStr3(rest, out string s2, '/');  // @5506 str2 + 返回剩余 = str3
            FillNaked(s1, BonusTick);                            // @5507
            FillNaked(s2, BonusAbil);                            // @5508
            FillNaked(s3, NakedAbil);                            // @5509
        }
        BonusAbilChg.Clear();                                    // @5510
        SyncPlusAbilVisible();
        Dbg($"[Adjust] ClientGetAdjustBonus bonus={bonus} tick={BonusTick.Dc}/{BonusTick.Mc}/{BonusTick.Sc}/{BonusTick.Ac}/{BonusTick.Mac}/{BonusTick.Hp}/{BonusTick.Mp}/{BonusTick.Hit}/{BonusTick.Speed}");
    }

    private static void FillNaked(string csv, NakedAbility dst)
    {
        if (string.IsNullOrEmpty(csv) || dst == null) return;
        string[] p = csv.Split(',');
        if (p.Length < 9) return;
        int[] v = new int[9];
        for (int i = 0; i < 9; i++) int.TryParse(p[i].Trim(), out v[i]);
        dst.Dc = v[0]; dst.Mc = v[1]; dst.Sc = v[2]; dst.Ac = v[3]; dst.Mac = v[4];
        dst.Hp = v[5]; dst.Mp = v[6]; dst.Hit = v[7]; dst.Speed = v[8];
    }

    // ============================================================
    // 四十三、选服窗 DSelServerDlg
    //
    // 台湾出处：
    //   声明        FState.pas @163 DSelServerDlg / @165-249 DSServer1..28 + DSSrvClose
    //   三档布局    @841-886（1~8 档）/ @888-965（9~16 档）/ @966-1085（17~28 档）
    //   开窗        @2255-2259 ShowSelectServerDlg
    //   窗口绘制    @2261-2308 DSelServerDlgDirectPaint
    //   按钮点击    @2310-2355 DSServer1Click
    //   关闭        @2375-2379 DSSrvCloseClick
    //   按钮绘制    @6154-6190 DSServer1DirectPaint
    //   Grobal2     @109 帧尺寸来自 Prguse/Prguse2
    //
    // 已 probe 帧：Prguse[256]=308x450 / Prguse2[4]=404x452 / Prguse2[5]=576x453
    //              Prguse2[2]=168x41（常态）/ Prguse2[3]=168x41（按下）
    // ============================================================

    public const int MaxServerCount = 28;                 // @165-249 共 28 个 DSServer*

    /// <summary>@1702-1730 服务器显示名（按钮 Caption）</summary>
    public string[] ServerCaptionArr = new string[MaxServerCount];
    /// <summary>@2310-2355 服务器内部名（发 SendSelectServer 用）</summary>
    public string[] ServerNameArr = new string[MaxServerCount];

    public UiWindow DSelServerDlg = new UiWindow();
    public UiButton DSSrvClose = new UiButton();
    /// <summary>DSServer1..28，索引 0 = DSServer1</summary>
    public UiButton[] DSServerN = new UiButton[MaxServerCount];

    /// <summary>@774-838 服务器总数（决定档位与可见数）</summary>
    public int ServerCount = 0;
    /// <summary>@2258 首次显示标记：为真时才把 Caption 灌进 28 个按钮</summary>
    public bool BoFirstShowOnServerSel = false;
    /// <summary>@2353 选中后的服务器名</summary>
    public string ServerName = "";

    // @842/889/970 三档 dsrvheight 全是 42
    private const int SrvHeight = 42;
    // @843  dsrvtop = 235 - (42*ServerCount) div 2        ServerCount=8  → 67
    // @890  dsrvtop = 235 - (42*16 div 2) div 2            恒 16        → 67
    // @970  dsrvtop = 235 - (42*8) div 2                   恒 8         → 67
    // 三档化简后同值，但台湾分三种写法，这里保留常量语义
    private const int SrvTop = 67;
    // 三档列 Left：@856 = 63；@903/935 = 25 / 195；@983/1015/1047 = 25 / 195 / 365
    private static readonly int[][] SrvCols = new int[][]
    {
        new int[] { 63 },
        new int[] { 25, 195 },
        new int[] { 25, 195, 365 },
    };

    private const int SrvBtnW = 168;                     // Prguse2[2] 宽
    private const int SrvBtnH = 41;                      // Prguse2[2] 高
    private static readonly Color SrvTxtColor = new Color(0xF7, 0xEF, 0x8C);   // 参考图 Images01.bmp 实测 GetRGB(150) 的显示色 #F7EF8C
    private static readonly Color SrvTxtShadow = Color.Black;               // @6181 clBlack

    private bool _selSrvBuilt = false;

    /// <summary>
    /// @841-1085 三档布局。档位由 ServerCount 决定，列数与背板/关闭钮位置分成三套。
    /// </summary>
    public void LayoutServerList()
    {
        int cols;
        int backLib;   // 0 = _prog, 1 = _prog2
        int backIdx;
        int closeL, closeT;

        if (ServerCount <= 8)                       // @841
        {
            cols = 1;
            backLib = 0; backIdx = 256;             // @845-847 FrmMain.WProgUse[256]
            closeL = 244; closeT = 30;              // @852-853
        }
        else if (ServerCount <= 16)                 // @888
        {
            cols = 2;
            backLib = 1; backIdx = 4;               // @892-894 FrmMain.WProgUse2[4]
            closeL = 348; closeT = 31;              // @899-900
        }
        else                                        // @966
        {
            cols = 3;
            backLib = 1; backIdx = 5;               // @972-974 FrmMain.WProgUse2[5]
            closeL = 527; closeT = 35;              // @979-980
        }

        WilLibrary lib = (backLib == 0) ? _prog : _prog2;
        DSelServerDlg.WLib = lib;
        DSelServerDlg.FaceIndex = backIdx;
        // @848-849 / @895-896 / @975-976 居中
        int bw = 308, bh = 450;
        if (lib != null && backIdx < lib.ImageCount)
        {
            bw = lib.GetFrame(backIdx).Width;
            bh = lib.GetFrame(backIdx).Height;
        }
        DSelServerDlg.Left = (SCREEN_W - bw) / 2;
        DSelServerDlg.Top = (SCREEN_H - bh) / 2;
        DSelServerDlg.Width = bw;
        DSelServerDlg.Height = bh;

        DSSrvClose.WLib = _prog;                     // @851/898/978 关闭钮恒用 WProgUse[64]
        DSSrvClose.FaceIndex = 64;
        DSSrvClose.Left = closeL;
        DSSrvClose.Top = closeT;

        int[] colX = SrvCols[cols - 1];
        // 台湾 3 档只布局 DSServer1..DSServer24（@985-1076），第 25-28 号没有 Left/Top —— 不显示
        int layMax = cols * 8;
        for (int k = 0; k < MaxServerCount; k++)
        {
            UiButton b = DSServerN[k];
            if (b == null) continue;
            b.WLib = _prog2;                          // @855/902 FrmMain.WProgUse2[2]
            b.FaceIndex = 2;
            b.Width = SrvBtnW;
            b.Height = SrvBtnH;
            b.Tag = k;
            b.Visible = k < ServerCount && k < layMax;  // @808-838 / 无布局者不显示
            // 台湾只对 k < ServerCount 的按钮写 Left/Top（@855-885 等），不可见的保留原值
            if (!b.Visible) continue;
            b.Left = colX[k / 8];                     // 每列 8 行
            b.Top = SrvTop + (k % 8) * SrvHeight;     // @857 dsrvtop + row*dsrvheight
        }
        DSSrvClose.Visible = true;
    }

    /// <summary>@2255-2259 ShowSelectServerDlg</summary>
    public void ShowSelectServerDlg()
    {
        LayoutServerList();
        BoFirstShowOnServerSel = true;
        DSelServerDlg.SetVisible(true);
    }

    public void CloseSelServerDlg()
    {
        DSelServerDlg.SetVisible(false);
    }

    /// <summary>@2261-2308 窗口绘制：背板 + 首次灌 Caption</summary>
    private void PaintSelServerDlg(UiControl sender, SpriteBatch sb)
    {
        int l = sender.SurfaceX(sender.Left);
        int t = sender.SurfaceY(sender.Top);
        int w = sender.Width, h = sender.Height;

        // @2266-2270 dsurface.Draw(..., TRUE) 不透明
        sb.Draw(_px, new Rectangle(l, t, w, h), Color.White);
        if (sender.WLib != null && sender.FaceIndex < sender.WLib.ImageCount)
        {
            Texture2D bt = sender.WLib.GetTexture(_device, sender.FaceIndex);
            if (bt != null) sb.Draw(bt, new Rectangle(l, t, bt.Width, bt.Height), Color.White);
        }

        // @2271-2306 BoFirstShowOnServerSel 首帧把 Caption 灌进 28 个按钮
        if (BoFirstShowOnServerSel)
        {
            BoFirstShowOnServerSel = false;
            for (int k = 0; k < MaxServerCount; k++)
            {
                if (k >= ServerCount) break;
                if (DSServerN[k] != null && k < ServerCaptionArr.Length)
                    DSServerN[k].Caption = ServerCaptionArr[k] ?? "";
            }
        }
    }

    /// <summary>@6154-6190 服务器按钮绘制：帧 2 / 按下帧 3 + 12pt 粗体居中文字</summary>
    private void PaintServerBtn(UiControl sender, SpriteBatch sb)
    {
        if (sender is not UiButton b) return;
        bool downed = b.Downed;
        int idx = downed ? b.FaceIndex + 1 : b.FaceIndex;    // @6161-6167
        int down = downed ? 1 : 0;

        int l = b.SurfaceX(b.Left);
        int t = b.SurfaceY(b.Top);
        if (b.WLib != null && idx < b.WLib.ImageCount)
        {
            Texture2D bt = b.WLib.GetTexture(_device, idx);
            if (bt != null) sb.Draw(bt, new Rectangle(l, t, bt.Width, bt.Height), Color.White);
        }

        string cap = b.Caption ?? "";
        if (cap.Length == 0) return;

        // @6178-6179 (Width - TextWidth) div 2 + down / (Height - TextHeight) div 2 + down
        int tw = (int)MeasureWidth8(cap);
        int th = GdiFont.CharHeight;
        int tx = l + (b.Width - tw) / 2 + down;
        int ty = t + (b.Height - th) / 2 + down;

        // @6177-6182 BoldTextOut：先黑阴影再主色（等价于两次 TextOut 偏移）
        DrawTextAt8(sb, cap, tx + 1, ty + 1, SrvTxtShadow);
        DrawTextAt8(sb, cap, tx, ty, SrvTxtColor);
    }

    /// <summary>@2310-2355 DSServer1Click：按 Tag 取 ServerNameArr[Tag]，非空则发 + 关窗</summary>
    private void SelServerClick(int k)
    {
        string svname = "";
        if (k >= 0 && k < MaxServerCount && k < ServerNameArr.Length)
            svname = ServerNameArr[k] ?? "";

        if (!string.IsNullOrEmpty(svname))
        {
            SendSelectServer(svname);          // @2351
            CloseSelServerDlg();               // @2352
            ServerName = svname;               // @2353
            if (OnSysMsg != null) OnSysMsg($"[选服] {svname}");
        }
    }

    /// <summary>
    /// @2351 SendSelectServer —— 本地无网络层，只打日志。
    /// 台湾签名：ClMain.pas SendSelectServer(svname: string)。
    /// </summary>
    public void SendSelectServer(string svname)
    {
        Dbg($"[SelServer] SendSelectServer(\"{svname}\") 未接协议");
    }

    /// <summary>@2375-2379 DSSrvCloseClick：关窗 + 关整个客户端</summary>
    private void SelServerCloseClick()
    {
        CloseSelServerDlg();
        if (OnExitGame != null) OnExitGame(true);
    }

    /// <summary>构建（只做一次）。绑定到 BuildAll 链末尾。</summary>
    public void BuildSelServerDlg()
    {
        if (_selSrvBuilt) return;
        _selSrvBuilt = true;

        DSelServerDlg.Left = (SCREEN_W - 308) / 2;      // 初值，LayoutServerList 会覆盖
        DSelServerDlg.Top = (SCREEN_H - 450) / 2;
        DSelServerDlg.Width = 308;
        DSelServerDlg.Height = 450;
        DSelServerDlg.Visible = false;
        DSelServerDlg.Floating = true;
        DSelServerDlg.OnDirectPaint = PaintSelServerDlg;
        DBackground.AddChild(DSelServerDlg);

        DSSrvClose.WLib = _prog;
        DSSrvClose.FaceIndex = 64;
        DSSrvClose.Width = 16;
        DSSrvClose.Height = 23;
        DSSrvClose.Caption = "";
        DSSrvClose.OnClick = (_c, _x, _y) => SelServerCloseClick();
        DSelServerDlg.AddChild(DSSrvClose);

        for (int n = 0; n < MaxServerCount; n++)
        {
            UiButton b = new UiButton();
            b.WLib = _prog2;
            b.FaceIndex = 2;
            b.Width = SrvBtnW;
            b.Height = SrvBtnH;
            b.Visible = false;
            b.Tag = n;
            b.Caption = "";
            int captured = n;                       // 闭包捕获（勿直接用 n）
            b.OnClick = (_c, _x, _y) => SelServerClick(captured);
            b.OnDirectPaint = PaintServerBtn;
            DSServerN[n] = b;
            DSelServerDlg.AddChild(b);
        }
    }

    /// <summary>
    /// 演示入口：灌 count 个服务器名后开窗。台湾 @1702-1730 ServerCaptionArr / ServerNameArr
    /// 来自服务器列表包，本地无网络层，用演示数据。
    /// </summary>
    public void SelServerDemo(int count)
    {
        if (count < 1) count = 1;
        if (count > MaxServerCount) count = MaxServerCount;
        ServerCount = count;

        string[] names = { "玄武服务器", "朱雀服务器", "青龙服务器", "白虎服务器",
                           "太极服务器", "天枢服务器", "天璇服务器", "天玑服务器",
                           "天权服务器", "玉衡服务器", "开阳服务器", "摇光服务器",
                           "昆仑服务器", "蜀山服务器", "蓬莱服务器", "方丈服务器",
                           "瀛洲服务器", "赤霄服务器", "承影服务器", "纯钧服务器",
                           "鱼肠服务器", "巨阙服务器", "湛卢服务器", "龙渊服务器",
                           "泰阿服务器", "工布服务器", "轩辕服务器", "干将服务器" };

        for (int k = 0; k < MaxServerCount; k++)
        {
            string baseName = names[k % names.Length];
            ServerNameArr[k] = baseName;
            ServerCaptionArr[k] = $"{baseName} ({k + 1})";
        }

        ShowSelectServerDlg();
    }

}
