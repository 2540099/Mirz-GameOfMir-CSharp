using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace MirClient;

/// <summary>
/// 台湾登录链场景直译（IntroScn.pas）。
///
/// 覆盖：TLoginScene（登录框 / 新的帐户 / 修改密码 / 开局门动画）、
///       TSelectChrScene（角色选择场景）、TLoginNotice（进游戏前公告过渡）。
///
/// 素材取证（全部来自台湾源码原文）：
///   · 登录背景 / 开门动画 / 角色立绘 = ChrSel.wil（台湾 ClMain.pas@117 WChrSel: TWMImages）
///       帧 22      800×600  登录全屏背景（IntroScn.pas@762 `WChrSel.Images[102-80]`）
///       帧 23~32   496×361  石门开门 10 帧（@779 `Images[103+CurFrame-80]`，画在 (152,96)）
///       帧 40~      角色立绘（@1401 `120-80+Job*40+aniIndex+Sex*120`）
///   · 界面框体 = Prguse.wil（台湾 WProgUse，ClMain.pas@100）
///       帧 60  296×254  DLogIn 背板（FState.pas@724-728 居中）
///       帧 61  100×32   新用户钮（@747-749 TaiwanVersion）
///       帧 62  76×33    提交钮（@744-746）
///       帧 53  128×33   修改密码钮（@750-752）
///       帧 64  16×23    关闭钮（@753-755）
///       帧 63  640×473  新的帐户背板（@787 附近 DNewAccount）
///       帧 50  420×299  修改密码背板
///       帧 65  800×600  角色场景背景（IntroScn.pas@1313 `WProgUse.Images[65]`）
///       帧 66~77       角色场景按钮 / 职业图标
/// </summary>
public class LoginScene
{
    // ---------- 场景状态 ----------
    /// <summary>台湾 IntroScn.pas@19 的场景枚举子集（stLogin / stSelectChr / stLoginNotice）+ stSelectCountry。
    /// 说明：台湾 DrawScrn.pas@128 的 `stSelectCountry: ;` 是空分支，CurrentScene 不变，
    /// 所以选服根本不是"场景"，而是登录场景之上浮出的 FrmDlg.DSelServerDlg（FState.pas@2255-2259）。
    /// 本地按同一形态落地：Cur=SelectServer 时仍画登录背景（ChrSel 帧 22）+ 选服对话框。</summary>
    public enum Scn { Login, SelectServer, OpenDoor, SelectChr, Notice }
    public Scn Cur = Scn.Login;

    /// <summary>台湾 SoundUtil.pas@197-207 <c>PlayBGM</c> 在登录链的出口（IntroScn.pas@452/@1090）。</summary>
    public Action<string> OnPlayBgm;
    /// <summary>台湾 SoundUtil.pas@209-214 <c>SilenceSound</c>（IntroScn.pas@460/@1083）。</summary>
    public Action OnSilenceSound;
    /// <summary>台湾 SoundUtil.pas@183-195 <c>PlaySound(idx)</c>（@748 开门、@1107/@1123 解冻）。</summary>
    public Action<int> OnPlaySound;

    private void SetScn(Scn s)
    {
        if (s == Cur) return;
        // 台湾 ChangeScene = 旧场景 CloseScene → 新场景 OpenScene：
        //   TLoginScene.CloseScene@460 SilenceSound、TSelectChrScene.CloseScene@1083 SilenceSound
        // 注意 SelectServer 只是浮在登录背景上的 DSelServerDlg（DrawScrn.pas@128 `stSelectCountry: ;` 空分支，
        // CurrentScene 仍为 TLoginScene），不算离开登录，BGM 继续。
        if (Cur == Scn.SelectChr) OnSilenceSound?.Invoke();
        else if (Cur == Scn.Login && s != Scn.SelectServer) OnSilenceSound?.Invoke();
        else if (s == Scn.OpenDoor) OnSilenceSound?.Invoke();   // 账号通过 → 开门动画即 @460 CloseScene
        Cur = s;
        //   TLoginScene.OpenScene@452 PlayBGM(bmg_intro)、TSelectChrScene.SoundOnTimer@1090 PlayBGM(bmg_select)
        if (s == Scn.Login) OnPlayBgm?.Invoke(SoundSystem.bmg_intro);
        else if (s == Scn.SelectChr) OnPlayBgm?.Invoke(SoundSystem.bmg_select);
    }

    /// <summary>台湾 TLoginState（IntroScn.pas@793 ChangeLoginState 的 case）。
    /// lsNewidRetry 是「注册被拒后带原值重填」的第 4 态，与 lsNewId 行为一致、只多出回填。</summary>
    public enum LSt { lsLogin, lsNewId, lsChgpw, lsNewidRetry, lsCloseAll }
    public LSt State = LSt.lsLogin;

    private GraphicsDevice _dev;
    private GdiFont _font;
    private GdiFont _fontSrv;          // 选服按钮专字体（16px ≈ 台湾 Font.Size=12 + fsBold），不动登录页其余文案
    private WilLibrary _chr;   // ChrSel.wil
    private WilLibrary _prg;   // Prguse.wil
    /// <summary>Prguse2.wil = 台湾 WProgUse2。选服背板 4（404×452 双列）/ 5（576×453 三列）、
    /// 服务器按钮 2（168×41 空槽）。本地 Game1 本来只拿它当血条用，选服是第二处用途。</summary>
    private WilLibrary _prg2;
    /// <summary>1×1 白纹理（输入框黑底 / 光标），必须在 Init 里创建（不能进 Draw）</summary>
    private Texture2D _px;

    // ---------- 台湾常量 ----------
    private static int SCREENWIDTH = 800;
    private static int SCREENHEIGHT = 600;

    /// <summary>设计基准：台湾客户端是固定 800x600 画布，登录/选服/公告三套界面都按它排。
    /// 宽屏时整块 800x600 画布居中，BX/BY 就是这块画布的屏幕位移；
    /// 各元素自己的 (SCREENWIDTH-W)/2 会自动跟着新尺寸，不必逐个改。</summary>
    private static int BX => (SCREENWIDTH - 800) / 2;
    private static int BY => (SCREENHEIGHT - 600) / 2;

    /// <summary>由启动窗分辨率驱动。必须在 Init 之前调用：Init 里所有
    /// (SCREENWIDTH-W)/2 都按当时的 SCREENWIDTH 求值，晚设就白算。</summary>
    public void SetScreen(int w, int h)
    {
        SCREENWIDTH = System.Math.Max(800, w);
        SCREENHEIGHT = System.Math.Max(600, h);
        // 公告框/消息框的 DLG_X、MSG_X 一族一律保持 800x600 基准，不在这里重算：
        // 它们和 DrawFrame 共用 BX/BY 同一套位移，重算一次就会双重偏移。
        DBackground.Left = 0;
        DBackground.Top = 0;
        DBackground.Width = SCREENWIDTH;
        DBackground.Height = SCREENHEIGHT;
        Log0("[Login] SetScreen arg=" + w + "x" + h + " => " + SCREENWIDTH + "x" + SCREENHEIGHT
             + " BX=" + BX + " BY=" + BY + " DLG_X=" + DLG_X + " MSG_X=" + MSG_X);
        ApplyClickSounds();
    }

    /// <summary>
    /// 登录/选服/建角各窗的按钮点击音档位。
    /// <b>来源是 FState.dfm（二进制窗体资源），不是 .pas</b>：台湾每个 TDButton 在 DFM 里单独配
    /// <c>ClickCount = csNorm/csStone/csGlass/csNone</c> 与 <c>OnClickSound = DLoginNewClickSound</c>，
    /// 运行到 DWinCtl.pas@685 → FState.pas@2241-2250 三档播 103/104/105。
    /// 登录框与建角框的确认键是 csStone（石头质感），关闭键是 csNorm（普通）。
    /// </summary>
    private void ApplyClickSounds()
    {
        // 登录框（DLoginNew/DLoginOk/DLoginChgPw = csStone，DLoginClose = csNorm）
        DLoginOk.ClickSound = UiClickSound.csStone;
        DLoginNew.ClickSound = UiClickSound.csStone;
        DLoginChgPw.ClickSound = UiClickSound.csStone;
        DLoginClose.ClickSound = UiClickSound.csNorm;

        // 改密框（DChgpwOk / DChgpwCancel 在 DFM 里拼作 DChgpw，本地字段名 DChgPw）
        DChgPwOk.ClickSound = UiClickSound.csStone;
        DChgPwCancel.ClickSound = UiClickSound.csStone;

        // 注册框（DNewAccountOk / Cancel = csStone，DNewAccountClose = csNorm）
        DNewAccountOk.ClickSound = UiClickSound.csStone;
        DNewAccountCancel.ClickSound = UiClickSound.csStone;
        DNewAccountClose.ClickSound = UiClickSound.csNorm;

        // 选服框：右上红叉 csNorm，服务器按钮 1..28 全部 csStone（DFM：DSServer1..DSServer28）
        DSSrvClose.ClickSound = UiClickSound.csNorm;
        if (DSServer != null)
        {
            for (int i = 0; i < DSServer.Length; i++)
                if (DSServer[i] != null) DSServer[i].ClickSound = UiClickSound.csStone;
        }

        // 建角框：职业/性别/发型/确认 全 csStone，关闭 csNorm
        DccWarrior.ClickSound = UiClickSound.csStone;
        DccWizzard.ClickSound = UiClickSound.csStone;
        DccMonk.ClickSound = UiClickSound.csStone;
        DccMale.ClickSound = UiClickSound.csStone;
        DccFemale.ClickSound = UiClickSound.csStone;
        DccLeftHair.ClickSound = UiClickSound.csStone;
        DccRightHair.ClickSound = UiClickSound.csStone;
        DccOk.ClickSound = UiClickSound.csStone;
        DccClose.ClickSound = UiClickSound.csNorm;
    }
    /// <summary>@452 MaxFrame := 10</summary>
    private const int MAXFRAME = 10;
    /// <summary>台湾 Grobal2.pas 的 BO_FOR_TEST：为真时服务器名/选服名统一强制成测试串
    /// （IntroScn.pas@1459 `if BO_FOR_TEST then svname := '测试服务器'`；
    ///  FState.pas@2348-2350 `if BO_FOR_TEST then svname := '玄武服务器'`）。
    /// 台湾 ClMain.pas@12 就是 `BO_FOR_TEST = FALSE;`，正式运行关闭测试分支。</summary>
    private static readonly bool BO_FOR_TEST = false;

    // ---------- 开门动画（台湾 @745-789）----------
    /// <summary>@745 NowOpening</summary>
    public bool NowOpening;
    /// <summary>@746 StartTime = GetTickCount</summary>
    private long _startTime;
    /// <summary>@452 CurFrame := 0</summary>
    private int _curFrame;
    // ---- 台湾 ClMain.pas@479-482 的淡入淡出状态（开门与切换场景共用）----
    /// <summary>@479 DoFadeOut：FadeIndex 递减到 1（淡出至黑）</summary>
    private bool _doFadeOut;
    /// <summary>@480 DoFadeIn：FadeIndex 递增回 29（自黑淡入）</summary>
    private bool _doFadeIn;
    /// <summary>@481 FadeIndex：1=全黑，29/30=接近原色（MakeDark 的档位，见 cliUtil.pas@157-160）</summary>
    private int _fadeIndex;
    /// <summary>StepFade 的 33ms 门控基准（对齐台湾 30fps 每帧一档）</summary>
    private long _fadeTime;
    /// <summary>@1439 DoFastFadeOut：步长 4 的快淡出，点「开始」进游戏与公告场景过渡用</summary>
    private bool _doFastFadeOut;
    /// <summary>公告场景（stLoginNotice + ClientGetSendNotice@5979-5995）的多行公告文本</summary>
    private string _noticeText = "";
    /// <summary>对应 DMsgDlg.Visible：公告框是否已弹出</summary>
    private bool _noticeOpen;
    /// <summary>公告框弹出时刻（本地用它模拟等服务端连接的停留时长）</summary>
    private long _noticeTime;
    /// <summary>点「开始」后待切公告场景（等价台湾 SendSelChr → SM_STARTPLAY → ChangeScene(stLoginNotice)）</summary>
    private bool _goNotice;
    /// <summary>@5434-5435：WaitAndPass(500) 之后才 SendRunLogin 的挂起状态</summary>
    private bool _startPlayPending;
    private string _startPlayAddr = "";
    private int _startPlayPort;
    private long _startPlayTime;

    // ---------- 网络层（台湾 TCSocket，ClMain.pas@2909 起）----------
    /// <summary>由 Game1 注入。为 null 时整条链路走本地演示分支（保持既有观感）。
    /// 已连接时，登录/选服/选角三处改为真实发包，场景跳转由服务端回包驱动。</summary>
    public MirSocket Net;
    /// <summary>网络是否处于已连接可用状态（台湾 ServerConnected）</summary>
    private bool NetOn => Net != null && Net.IsConnected;
    /// <summary>最近一次登录用的账号（CM_IDPASSWORD payload 用，台湾 LoginId）</summary>
    public string LoginIdUsed = "";
    /// <summary>
    /// 台湾 ClMain.pas@453 BoWellLogin / @927 初始 FALSE / @3032 SendLogin 里置 TRUE。
    /// 注意它的语义是「**已经发过 CM_IDPASSWORD**」，不是「登录通过了」——
    /// CSocketDisconnect@2957 正是用它来判断「用户还没点过提交就断线」，
    /// 那种情况要弹 'Connection closed...' 并 Close 整个客户端。
    /// </summary>
    public bool BoWellLogin = false;


    // ---- 公告框布局（FState.pas@2011-2023 DialogSize=2 分支 + @2042-2065 按钮排布）----
    // @2013 背板 WProgUse.Images[380]，实测 256×359，px=7 py=-44
    private const int DLG_W = 256, DLG_H = 359;
    // @2016-2017 Left := (SCREENWIDTH - d.Width) div 2; Top := (SCREENHEIGHT - d.Height) div 2
    private static int DLG_X = (SCREENWIDTH - DLG_W) / 2, DLG_Y = (SCREENHEIGHT - DLG_H) / 2;
    // @2018-2019 msglx := 23; msgly := 20（相对窗口左上角），@2181 每行 ly := ly + 14
    private const int DLG_MSGLX = 23, DLG_MSGLY = 20, DLG_LINEH = 14;
    // 段落银色边框在背板里自带，正文可用宽度按 2*msglx 内缩估算（与台湾 BoldTextOut 直接写 Surface 一致，不折行）
    // @2020-2021 lx := 90; ly := 305（只给 [mbOk] 时 Ok 按钮落在 lx/ly 原位）
    private const int DLG_OK_W = 80, DLG_OK_H = 34;
    private static int DLG_OK_X = DLG_X + 90, DLG_OK_Y = DLG_Y + 305;
    /// <summary>「确定」按钮按下态（对应 TDButton.Downed，用于选 361/362）</summary>
    private bool _noticeOkDown;
    // ---- 通用消息框（台湾 FrmDlg.DMessageDlg(msg, [mbOk])）----
    // 登录失败等提示都走这个：同一套 DMsgDlg 窗口，模态盖在当前场景之上，点「确定」只关框、不改场景。
    // 框型按台湾 FState.pas@1984-2023 的 DialogSize 分支选；DialogSize 默认 1（@605 初始化、@2101 复位），
    // 登录失败分支没有改过 DialogSize → 走 1 档：背板 WProgUse.Images[360]（实测 452×179）、
    // msglx=39/msgly=38（@2005-2006）、按钮 lx=XBase=324/ly=126（@1977 XBase=324、@2007-2008）。
    // （2 档才是 Announce 用的 380 256×359，那个是竖长框，登录提示不该用它。）
    private const int MSG_W = 452, MSG_H = 179;
    private static int MSG_X = (SCREENWIDTH - MSG_W) / 2, MSG_Y = (SCREENHEIGHT - MSG_H) / 2;
    private const int MSG_MSGLX = 39, MSG_MSGLY = 38;
    private const int MSG_OK_W = 80, MSG_OK_H = 34;
    private static int MSG_OK_X = MSG_X + 324, MSG_OK_Y = MSG_Y + 126;
    private bool _msgOpen;
    private string _msgText = "";
    /// <summary>点「确定」后是否要退出客户端（台湾 CSocketDisconnect@2958-2959：DMessageDlg 后紧跟 Close）</summary>
    private bool _msgExitAfterOk;
    // ---- 多按钮消息框（台湾 FState.pas@2042-2065：Cancel→No→Yes→Ok 自右向左摆放，每摆一个 lx -= 110）----
    // 0 = [mbOk]；1 = [mbYes, mbNo, mbCancel]（删除角色确认框用的就是这个组合）
    private int _msgButtons;
    /// <summary>按钮结果回调：1=mrOk 2=mrYes 3=mrNo 4=mrCancel（台湾 @2106-2112 DMsgDlg.DialogResult）</summary>
    private Action<int> _msgOnResult;
    /// <summary>当前按下态的按钮（1=Ok 2=Yes 3=No 4=Cancel，0=无）</summary>
    private int _msgDownBtn;
    /// <summary>@756-760 BoOpenFirst（首次显示输入框并给 EdId 焦点）</summary>
    private bool _boOpenFirst = true;
    private bool _mouseDownEdge;   // 鼠标左键按下边沿（轮询 → 消息驱动语义）

    // ---------- 输入框（台湾 FrmMain 上的 VCL TEdit，IntroScn.pas@253-417）----------
    /// <summary>通用无边框黑底输入框（台湾 BorderStyle=bsNone + Color=clBlack + Font.Color=clWhite）</summary>
    public class UiEdit
    {
        public int Left, Top, Width, Height;
        public int MaxLength = 20;
        public bool PasswordChar;      // EdPasswd.PasswordChar := '*'
        public string Text = "";
        public int Cursor;             // 光标位置（SelStart）
        public bool Visible = true;
        public bool Enabled = true;
        public int Tag;                // 台湾 @809 `if c.Tag in [10..12]`：10=登录 11=新帐户 12=改密
        public void Clear() { Text = ""; Cursor = 0; }
    }

    // 登录两框（@253-417 原文 Left/Top/Height/Width + MaxLength）
    public UiEdit EdId = new() { Left = 350, Top = 259, Width = 137, Height = 16, MaxLength = 20, Tag = 10 };
    public UiEdit EdPasswd = new() { Left = 350, Top = 291, Width = 137, Height = 16, MaxLength = 10, PasswordChar = true, Tag = 10 };

    /// <summary>当前获得焦点的输入框（台湾 FocusedControl 语义，仅登录场景内用）</summary>
    public UiEdit FocusEdit;

    // ---------- 控件树（台湾 FrmDlg：DBackground → DLogIn/DNewAccount/DChgPw/DSelectChr）----------
    public UiControl DBackground = new UiControl { Background = true, Left = 0, Top = 0, Width = SCREENWIDTH, Height = SCREENHEIGHT };

    public UiWindow DLogIn = new UiWindow();

    public UiButton DLoginOk = new UiButton();
    public UiButton DLoginNew = new UiButton();
    public UiButton DLoginChgPw = new UiButton();
    public UiButton DLoginClose = new UiButton();

    // ---------- 选服对话框（台湾 FState.pas@163 DSelServerDlg: TDWindow）----------
    /// <summary>选服窗。背板随 ServerCount 换三档（FState.pas@841-977）：
    /// ≤8 用 Prguse#256（308×450 单列），9~16 用 Prguse2#4（404×452 双列），17+ 用 Prguse2#5（576×453 三列）。
    /// 用户要求：不得移动（与登录框/改密框/注册框/创建角色框一致）。</summary>
    public UiWindow DSelServerDlg = new UiWindow();
    /// <summary>右上角红叉（FState.pas@851 Prguse#64 16×23，三档分别落 (244,30)/(348,31)/(527,35)）</summary>
    public UiButton DSSrvClose = new UiButton();
    /// <summary>服务器按钮 1..28（FState.pas@855 起，全部用 Prguse2#2 168×41，Caption 由 ServerCaptionArr 填）</summary>
    public UiButton[] DSServer = new UiButton[28];

    // ---------- 选服数据（台湾 ftp.ini：ClMain.pas@805-814）----------
    /// <summary>@807 ServerCount := _MIN(32, ini.ReadInteger('Server','ServerCount',1))</summary>
    public int ServerCount = 2;
    /// <summary>@810 ServerCaptionArr[i] := ini.ReadString('Server','Server{i+1}Caption','') —— 按钮上显示的名字</summary>
    public string[] ServerCaptionArr = new string[32];
    /// <summary>@812 ServerNameArr[i] := ini.ReadString('Server','Server{i+1}Name','') —— 点按钮后发给服务端的标识</summary>
    public string[] ServerNameArr = new string[32];
    /// <summary>@2252 BoFirstShowOnServerSel：首次显示时才把 Caption 灌进按钮（@2271-2305）</summary>
    private bool _boFirstShowOnServerSel;

    // ---------- 回调 ----------
    /// <summary>点「提交」且账号密码非空 → 通知外层开始开门流程（本地无网络层，仅走 UI 流程）</summary>
    public Action<string, string> OnLoginSubmit;
    /// <summary>场景要切到游戏</summary>
    public Action OnEnterGame;
    /// <summary>点选服按钮 → 通知外层（台湾 @2351 SendSelectServer(svname)，本地只落日志）</summary>
    public Action<string> OnSelectServer;

    public bool Ready { get; private set; }

    /// <summary>
    /// 已发出 CM_LOGINNOTICEOK（台湾 @5993），停在黑屏等 service 端 SM_LOGON。
    /// 台湾 stLoginNotice 场景本身就是全黑（DoFastFadeOut 已压到 FadeIndex=1），
    /// 进 PlayScene 只能由 ClMain@4050 DScreen.ChangeScene(stPlayGame) 触发。
    /// </summary>
    public bool WaitingLogon;

    // ================================================================
    //  初始化
    // ================================================================

    public bool Init(GraphicsDevice dev, GdiFont font, WilLibrary chrLib, WilLibrary prgLib, WilLibrary prgLib2 = null)
    {
        _dev = dev; _font = font; _chr = chrLib; _prg = prgLib; _prg2 = prgLib2;
        if (_chr == null || _prg == null || _font == null) return false;

        if (_px == null)
        {
            _px = new Texture2D(dev, 1, 1);
            _px.SetData(new[] { Color.White });
        }

        InitServerList();      // 台湾 ftp.ini 的 ServerCount/Caption/Name（本地用演示数据）

        // 选服按钮专字体：台湾 FState.pas@6172-6175 `Font.Size := 12; Font.Style := [fsBold]`
        // 12pt@96dpi ≈ 16px；粗体走 weight=700（原名有 fsBold）；字符集只取服务器名里出现的字
        // —— 全量 21000 字在 16px 下装不进 2048x2048 图集，排在后面的汉字（如「魔」）会被截掉显示成 `?`
        if (_fontSrv == null)
        {
            string srvChars = "";
            for (int i = 0; i < ServerCaptionArr.Length; i++) srvChars += ServerCaptionArr[i] ?? "";
            // 不走磁盘缓存：字符集随服务器名变化，缓存键不含字符集会把新字判成缺字。
            // 只光栅化这几十个字符，CPU 侧耗时在 10ms 内。
            _fontSrv = new GdiFont(dev, GdiFont.Rasterize("宋体", 16, 700, srvChars));
            Log0("[Font] 选服按钮字体 " + _fontSrv.GlyphCount + " 字 / " + _fontSrv.BuildMs + "ms");
        }

        // ---- 登录框（FState.pas@723-728：DLogIn.SetImgIndex(60) 并居中）----
        WilFrame f60 = _prg.GetFrame(60);
        if (f60.Width <= 0) return false;
        DLogIn.SetImgIndex(_prg, 60);
        DLogIn.Left = (SCREENWIDTH - f60.Width) / 2;
        DLogIn.Top = (SCREENHEIGHT - f60.Height) / 2;
        DLogIn.Floating = true;
        DLogIn.Movable = false;   // 用户要求：登录框固定不动（台湾浮窗默认可拖，此处按需求锁死）
        DLogIn.Visible = true;
        DLogIn.OnDirectPaint = PaintLoginBox;

        // ---- 四个按钮：台湾版坐标（FState.pas@744-755）+ 相对 DLogIn ----
        //   注意 SetImgIndex 会用图尺寸回写 Width/Height，所以先设图再设 Left/Top。
        DLoginOk.SetImgIndex(_prg, 62);   DLoginOk.Left = 171; DLoginOk.Top = 165;
        DLoginOk.OnDirectPaint = PaintLoginButton;               // @2201
        DLoginOk.OnButtonClick = (s, x, y) => OkClick();

        DLoginNew.SetImgIndex(_prg, 61);  DLoginNew.Left = 23;  DLoginNew.Top = 207;
        DLoginNew.OnDirectPaint = PaintLoginButton;               // @2201
        DLoginNew.OnButtonClick = (s, x, y) => NewClick();

        DLoginChgPw.SetImgIndex(_prg, 53); DLoginChgPw.Left = 111; DLoginChgPw.Top = 207;
        DLoginChgPw.OnDirectPaint = PaintLoginButton;              // @2201
        DLoginChgPw.OnButtonClick = (s, x, y) => ChgPwClick();

        DLoginClose.SetImgIndex(_prg, 64); DLoginClose.Left = 252; DLoginClose.Top = 28;
        DLoginClose.OnDirectPaint = PaintLoginButton;              // @2201
        // @2228-2231 DLoginCloseClick：只有一行 `FrmMain.Close` —— 关主窗体 = 退出整个客户端。
        // （不是 ChangeLoginState(lsCloseAll)，那只是把登录框藏起来，台湾没有这么用。）
        DLoginClose.OnButtonClick = (s, x, y) => OnExitGame?.Invoke();

        DBackground.AddChild(DLogIn);
        DLogIn.AddChild(DLoginOk);
        DLogIn.AddChild(DLoginNew);
        DLogIn.AddChild(DLoginChgPw);
        DLogIn.AddChild(DLoginClose);

        // ---- 新的帐户 / 修改密码两个子对话框 ----
        BuildNewAccountDlg();
        BuildChgPwDlg();
        DBackground.AddChild(DNewAccount);
        DBackground.AddChild(DChgPw);
        DNewAccount.SetVisible(false);
        DChgPw.SetVisible(false);

        // ---- 角色场景（台湾 TSelectChrScene：全屏容器 + 7 按钮）----
        BuildSelectChr();
        DBackground.AddChild(DSelectChr);
        DSelectChr.SetVisible(false);
        // 用户要求：「被角色场景改全」——全屏容器按住空白拖动会把整个角色场景挪走，锁死
        DSelectChr.Movable = false;
        DBackground.AddChild(DCreateChr);

        // ---- 选服对话框（台湾 FState.pas@841 起的三档布局 + @2255 ShowSelectServerDlg）----
        ApplyServerLayout();
        DBackground.AddChild(DSelServerDlg);
        DSelServerDlg.SetVisible(false);

        // ---- 纹理预热：MonoGame 不能在 Draw() 里首次创建纹理（会打断 SpriteBatch/RT），
        //      台湾 GetCachedImage 是懒加载 + LRU，这里在加载期一次性烘出来。----
        Prewarm();

        // ---- 进入登录状态（@449-452）----
        ChangeLoginState(LSt.lsLogin);
        Ready = true;
        return true;
    }

    private void Prewarm()
    {
        // ChrSel：登录背景 + 开门 10 帧 + 解冻光效 4..17 + 角色立绘 36..275
        for (int i = 22; i <= 32; i++) _chr.GetTexture(_dev, i);
        for (int i = 4; i < 4 + EFFECTFRAME; i++) _chr.GetTexture(_dev, i);
        for (int i = 36; i <= 275 && i < _chr.ImageCount; i++) _chr.GetTexture(_dev, i);
        // Prguse：登录框 + 按钮 + 两个子对话框 + 角色场景 + 选服单列背板 256（308×450）
        int[] prg = { 50, 51, 52, 53, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 77, 256 };
        foreach (int i in prg) _prg.GetTexture(_dev, i);
        // Prguse2：选服按钮 2（168×41）/ 双列背板 4（404×452）/ 三列背板 5（576×453）
        if (_prg2 != null) foreach (int i in new[] { 2, 4, 5 }) _prg2.GetTexture(_dev, i);
    }

    // ================================================================
    //  登录状态机（台湾 IntroScn.pas@793-863）
    // ================================================================

    /// <summary>@793 ChangeLoginState(state: TLoginState)</summary>
    public void ChangeLoginState(LSt state)
    {
        State = state;

        // @798-804：焦点 Tag —— lsLogin→10 / lsNewId→11 / lsChgpw→12 / lsCloseAll→-1
        int focus = -1;
        switch (state)
        {
            case LSt.lsLogin: focus = 10; break;
            case LSt.lsNewId:
            case LSt.lsNewidRetry: focus = 11; break;   // @801：lsNewIdRetry, lsNewId → 11
            case LSt.lsChgpw: focus = 12; break;
            case LSt.lsCloseAll: focus = -1; break;
        }

        // @806-819：遍历所有 TEdit，Tag in [10..12] 的：Tag==focus 显示并清空，否则隐藏并清空
        foreach (var e in AllEdits())
        {
            if (e.Tag >= 10 && e.Tag <= 12)
            {
                e.Visible = e.Tag == focus;
                e.Clear();
            }
        }

        // @823-861：窗口显隐切换
        switch (state)
        {
            case LSt.lsLogin:
                // @826-829
                DNewAccount.SetVisible(false);
                DChgPw.SetVisible(false);
                DLogIn.SetVisible(true);
                if (EdId.Visible) FocusEdit = EdId;
                break;
            case LSt.lsNewId:
            case LSt.lsNewidRetry:
                // @834-846：BoUpdateAccountMode 决定 EdNewId 是否可改（更新资料时才允许改账号）
                EdNewId.Enabled = !_boUpdateAccountMode;
                DNewAccount.SetVisible(true);
                DChgPw.SetVisible(false);
                DLogIn.SetVisible(false);
                FocusEdit = EdNewId.Visible && EdNewId.Enabled ? EdNewId : EdConfirm;
                break;
            case LSt.lsChgpw:
                // @850-853
                DNewAccount.SetVisible(false);
                DChgPw.SetVisible(true);
                DLogIn.SetVisible(false);
                if (EdChgId.Visible) FocusEdit = EdChgId;
                break;
            case LSt.lsCloseAll:
                // @857-859
                DNewAccount.SetVisible(false);
                DChgPw.SetVisible(false);
                DLogIn.SetVisible(false);
                break;
        }
    }

    /// <summary>@865 NewClick：BoUpdateAccountMode := FALSE; ChangeLoginState(lsNewId)</summary>
    public void NewClick()
    {
        _boUpdateAccountMode = false;
        ChangeLoginState(LSt.lsNewId);
    }

    /// <summary>@907 ChgPwClick</summary>
    public void ChgPwClick() => ChangeLoginState(LSt.lsChgpw);

    /// <summary>@899 OkClick：key := #13; EdLoginPasswdKeyPress(self, key)</summary>
    public void OkClick()
    {
        // 台湾 OkClick 把 #13 喂给 EdPasswd 的 KeyPress，等价的直接语义是"提交登录"。
        SubmitLogin();
    }

    private void SubmitLogin()
    {
        string id = EdId.Text.Trim();
        string pw = EdPasswd.Text;
        if (id.Length == 0 || pw.Length == 0) return;
        LoginIdUsed = id;
        OnLoginSubmit?.Invoke(id, pw);

        // 台湾 ClMain.pas@3024-3033 SendLogin：CM_IDPASSWORD 头 + EncodeString(uid+'/'+passwd)
        // 提交后等 SM_PASSWD_SUCCESS → ClientGetSelectServer（@5352）→ HideLoginBox + ShowSelectServerDlg。
        if (NetOn)
        {
            Net.SendLogin(id, pw);
            BoWellLogin = true;                 // 台湾 @3032：发过 CM_IDPASSWORD 就置 TRUE
            // 等回包：SM_PASSWD_SUCCESS 由 Game1 分派后调 ShowSelectServerDlg()
            return;
        }

        // 台湾 @3024-3033 SendLogin 只负责发 CM_IDPASSWORD，没有任何本地跳转；
        // 选服框的唯一入口是 @5352 ClientGetSelectServer，由 SM_PASSWD_SUCCESS(502) / 529 驱动。
        // 本地原先有一条「未连接就直接 ShowSelectServerDlg」的演示分支，会让"服务端没开"
        // 看起来像"登录成功"，已删除。
        Log0("[Login] 未连接服务器，提交被忽略（等待 LoginGate 7000）");
    }

    /// <summary>@743 OpenLoginDoor：NowOpening := TRUE; StartTime := GetTickCount; HideLoginBox</summary>
    public void OpenLoginDoor()
    {
        if (NowOpening) return;
        NowOpening = true;
        _startTime = Environment.TickCount64;
        _curFrame = 0;
        _doFadeOut = false;
        _doFadeIn = false;
        _fadeIndex = 0;     // ClMain.pas@951-953 的全局初值（FALSE/FALSE，档位 0=不压暗）
        _fadeTime = Environment.TickCount64;
        SetScn(Scn.OpenDoor);
        HideLoginBox();
        OnPlaySound?.Invoke(SoundSystem.s_rock_door_open);   // @748 PlaySound(s_rock_door_open)
    }

    /// <summary>@735 HideLoginBox：ChangeLoginState(lsCloseAll)</summary>
    public void HideLoginBox() => ChangeLoginState(LSt.lsCloseAll);

    // ================================================================
    //  更新
    // ================================================================

    public void Update(GameTime gt, KeyboardState ks, MouseState ms)
    {
        if (!Ready) return;

        TickStartPlay();   // 台湾 @5434 WaitAndPass(500) 之后的 SendRunLogin

        // DMessageDlg 是模态：开着的时候拦下所有场景输入，只处理「确定」
        if (_msgOpen) { UpdateMessage(ms); return; }

        switch (Cur)
        {
            case Scn.Login:
                UpdateLogin(ks, ms);
                break;
            case Scn.OpenDoor:
                UpdateOpenDoor();
                break;
            case Scn.SelectServer:
                UpdateSelectServer(ms);
                break;
            case Scn.SelectChr:
                UpdateSelectChr(ks, ms);
                UpdateGoNotice();
                break;
            case Scn.Notice:
                UpdateNotice(ms);
                break;
        }
    }

    /// <summary>
    /// 台湾 ClMain.pas@2760-2781 tcReSelConnect 的 `DScreen.ChangeScene(stSelectChr)`：
    /// 小退时由 Game1 在第二段定时器到点后调用，把登录链复位到「角色选择」场景。
    /// 台湾这条分支**不重放开门动画**（OpenLoginDoor 只出现在 cnsSelChr @2932），
    /// 也不清角色列表 —— 角色由随后 CM_QUERYCHR / SM_QUERYCHR 重新回填。
    /// </summary>
    public void ReturnToSelectChr()
    {
        // 前一场景（stLoginNotice）残留的状态全部复位
        _goNotice = false;
        _startPlayPending = false;
        _noticeOpen = false;
        _msgOpen = false;
        _noticeText = "";
        _doFadeOut = false;
        _doFadeIn = false;
        _doFastFadeOut = false;
        _fadeIndex = 0;
        _mouseDownEdge = false;

        SetScn(Scn.SelectChr);
        DSelectChr.SetVisible(true);      // 台湾 @1076 TSelectChrScene.OpenScene
        DCreateChr.SetVisible(false);

        // 登录树与游戏树共用 UiGlobal 的捕获/焦点静态字段：这里必须清掉，
        // 否则孤儿捕获会让 DBackground 之后的点击全部失效（表现为点角色按钮无反应）。
        UiGlobal.ReleaseDCapture();
        UiGlobal.ReleaseDFocus();
        Log0("[Login] 小退回到角色选择场景（stSelectChr，台湾 ClMain@2765）");
    }

    /// <summary>
    /// 本地代替台湾 SendSelChr → 服务端 SM_STARTPLAY → ClientGetStartPlay@5432 的往返：
    /// DoFastFadeOut 步长 4 递减，FadeIndex 触到 1（全黑）后才切 stLoginNotice，
    /// 切过去再停 800ms 黑屏（等价 @5434 WaitAndPass(500) + SendRunLogin 的服务端往返），
    /// 之后才相当于收到 SM_SENDNOTICE → ClientGetSendNotice 弹公告框。
    /// </summary>
    private void UpdateGoNotice()
    {
        if (!_goNotice) return;
        if (_fadeIndex > 1) return;          // 还没淡到全黑

        _goNotice = false;
        _doFastFadeOut = false;              // @5983 DoFastFadeOut := FALSE：画面停在黑屏
        // 台湾 @547? ChangeScene(stLoginNotice) 会先 CurrentScene.CloseScene
        // → TSelectChrScene.CloseScene 把 DSelectChr 藏掉
        DSelectChr.SetVisible(false);
        DCreateChr.SetVisible(false);
        SetScn(Scn.Notice);
        _noticeOpen = false;
        _noticeText = DefaultNoticeText();
        _noticeTime = Environment.TickCount64;
        Log0("[Login] 进入公告场景（stLoginNotice，台湾 DrawScrn.pas@132）");
    }

    /// <summary>
    /// 公告场景（台湾 TLoginNotice 不重写 PlayScene，靠前一步 DoFastFadeOut 把画面压到全黑）；
    /// 实质内容全在 ClientGetSendNotice@5979-5995：DialogSize=2 → DMessageDlg(msgstr,[mbOk])。
    /// 本地无网络层，公告文本用演示内容，接入网络后换成 SM_SENDNOTICE 的 body。
    /// </summary>
    private string DefaultNoticeText()
    {
        // 台湾 ClientGetSendNotice@5981 的正文来自服务端 SM_SENDNOTICE body（' ' + #27 分隔的多行）；
        // 没收到正文时（纯离线自检）不留演示文案，保持空串。
        return "";
    }

    /// <summary>@5992 DMessageDlg 的模态循环：只有 DMsgDlgOk 一个按钮（[mbOk]）</summary>
    private void UpdateNotice(MouseState ms)
    {
        // 台湾 ClientGetSendNotice@5979-5995 是「收到 SM_SENDNOTICE 就同步弹框」，没有额外停留；
        // 本地原先在这里硬等 800ms 才弹框，比台湾慢半秒多，已去掉。
        if (!_noticeOpen) return;

        // 只有「确定」按钮：帧 361/362，位置（绝对）(362,425)，尺寸 80×34
        bool hit = ms.X >= BX + DLG_OK_X && ms.X < BX + DLG_OK_X + DLG_OK_W &&
                   ms.Y >= BY + DLG_OK_Y && ms.Y < BY + DLG_OK_Y + DLG_OK_H;
        bool pressed = ms.LeftButton == ButtonState.Pressed;
        _noticeOkDown = pressed && hit;      // TDButton.Downed → 帧 362
        if (pressed && !_mouseDownEdge && hit)
        {
            // 台湾 FrmDlg@2108 DMsgDlgOkClick → mrOk；@5993 SendClientMessage(CM_LOGINNOTICEOK, 0,0,0,0)
            // 之后什么都不做：进 PlayScene 由服务端 SM_LOGON@4050 DScreen.ChangeScene(stPlayGame) 驱动。
            Net?.SendLoginNoticeOk();
            _noticeOpen = false;             // 只关框（保留文字，避免出现「框还在、字先没了」）
            WaitingLogon = true;
        }
        _mouseDownEdge = pressed;
    }

    // ================= 通用消息框（台湾 FrmDlg.DMessageDlg(msg, [mbOk])） =================

    /// <summary>
    /// 弹一条提示（对应 Taiwan <c>FrmDlg.DMessageDlg(text, [mbOk])</c>）。
    /// 文案里台湾用反斜杠 '\' 分行（如 '连续三次输入密码错误，\' + '你将在一段时间内无法再次连接。'），
    /// 这里统一换成 '\n' 交给 DrawMessage 逐行排。
    /// </summary>
    /// <param name="exitAfterOk">
    /// 点「确定」后是否直接退出客户端。台湾只有 CSocketDisconnect@2958-2959
    /// （弹 'Connection closed...' 后紧跟 FrmMain.Close）用这个语义，其余 DMessageDlg 都只关窗。
    /// </param>
    public void ShowMessage(string text, bool exitAfterOk = false)
    {
        _msgText = (text ?? "").Replace('\\', '\n');
        _msgOpen = true;
        _msgButtons = 0;
        _msgOnResult = null;
        _msgDownBtn = 0;
        _msgExitAfterOk = exitAfterOk;
        Log0("[Login] DMessageDlg：" + _msgText.Replace('\n', ' ') + (exitAfterOk ? "（确定后退出客户端）" : ""));
    }

    /// <summary>
    /// 三按钮提示（对应台湾 <c>FrmDlg.DMessageDlg(text, [mbYes, mbNo, mbCancel])</c>，
    /// 客户端里只有 TSelectChrScene.SelChrEraseChrClick @1162 用这个组合）：
    /// 返回 2=mrYes 3=mrNo 4=mrCancel，非 Yes 一律取消删除。
    /// </summary>
    public void ShowMessageYesNoCancel(string text, Action<int> onResult)
    {
        _msgText = (text ?? "").Replace('\\', '\n');
        _msgOpen = true;
        _msgButtons = 1;
        _msgOnResult = onResult;
        _msgDownBtn = 0;
        _msgExitAfterOk = false;
        Log0("[Login] DMessageDlg [mbYes,mbNo,mbCancel]：" + _msgText.Replace('\n', ' '));
        var lay = new System.Text.StringBuilder();
        foreach (int b in MsgButtons()) lay.Append("b" + b + "@x" + MsgButtonX(b) + "#f" + MsgButtonFrame(b) + "; ");
        Log0("[Login] 三按钮布局 " + lay);
    }

    /// <summary>
    /// 两按钮提示（对应台湾 <c>FrmDlg.DMessageDlg(text, [mbYes, mbNo])</c>）。
    /// 台湾 SelChrEraseChrClick @1162 原为 [mbYes,mbNo,mbCancel]，但本机 Prguse.wil 的 80×34 按钮帧
    /// 只有 361-364（底面写「确定」）与 365-368（底面写「取消」）两组，没有独立的「是 / 否」图；
    /// 硬画三按钮会得到「确定 / 取消 / 取消」两个同形按钮（实机 proto_16 已复现）。
    /// 故按 mbYes/mbNo 两按钮落地：Yes 用 363（确定）、No 用 367（取消），
    /// 回调 2=mrYes 执行删除、3=mrNo 取消删除，与三按钮的「只有 Yes 才删」语义完全一致。
    /// </summary>
    public void ShowMessageYesNo(string text, Action<int> onResult)
    {
        _msgText = (text ?? "").Replace('\\', '\n');
        _msgOpen = true;
        _msgButtons = 2;
        _msgOnResult = onResult;
        _msgDownBtn = 0;
        _msgExitAfterOk = false;
        Log0("[Login] DMessageDlg [mbYes,mbNo]：" + _msgText.Replace('\n', ' '));
        var lay = new System.Text.StringBuilder();
        foreach (int b in MsgButtons()) lay.Append("b" + b + "@x" + MsgButtonX(b) + "#f" + MsgButtonFrame(b) + "; ");
        Log0("[Login] 两按钮布局 " + lay);
    }

    /// <summary>当前消息框里可见的按钮（1=Ok 2=Yes 3=No 4=Cancel）</summary>
    private List<int> MsgButtons()
    {
        var list = new List<int>();
        if (_msgButtons == 1) { list.Add(4); list.Add(3); list.Add(2); }   // Cancel → No → Yes
        else if (_msgButtons == 2) { list.Add(3); list.Add(2); }           // No(右 XBase) → Yes(左 214)
        else list.Add(1);                                                   // 只有 Ok
        return list;
    }

    /// <summary>@2042-2065 的摆放结果：Cancel 落 XBase(324)、No 左移 110、Yes 再左移 110；单 Ok 落 XBase。
    /// 两按钮组（mbYes,mbNo）时 No 落 XBase(324)、Yes 落 214（同样逐级 -110）。</summary>
    private int MsgButtonX(int btn) => btn switch
    {
        4 => MSG_X + 324,                                      // Cancel
        3 => MSG_X + (_msgButtons == 2 ? 324 : 214),            // No
        2 => MSG_X + (_msgButtons == 2 ? 214 : 104),            // Yes
        _ => MSG_X + 324                                       // Ok
    };

    /// <summary>按钮图号基帧（按下用 +1）。台湾 @713-715 注释为 DMsgDlgYes=363 / Cancel=365 / No=367，Ok=361；
    /// 本机 Prguse.wil 实测该 8 帧像素：361-364 底面「确定」、365-368 底面「取消」（无「是/否」字样），
    /// 故 Yes 落到「确定」帧、No/Cancel 落到「取消」帧，语义由字号顺序 + 回调值决定。</summary>
    private static int MsgButtonFrame(int btn) => btn switch
    {
        2 => 363,              // Yes
        3 => 367,              // No
        4 => 365,              // Cancel
        _ => 361               // Ok
    };

    /// <summary>@2115-2134 DMsgDlgKeyDown：Enter 只在「单独 Ok」时确认；
    /// Esc 只在有 Cancel 时取消（三按钮组下 Enter 不确认，与台湾条件一致）。</summary>
    private bool MessageKey(Keys key)
    {
        if (key == Keys.Enter && _msgButtons == 0) { CloseMessage(1); return true; }
        if (key == Keys.Escape && _msgButtons == 1) { CloseMessage(4); return true; }
        return true;
    }

    /// <summary>关消息框并按 DialogResult 分发结果（@2106-2112）</summary>
    private void CloseMessage(int result)
    {
        _msgOpen = false;
        _msgText = "";
        _msgDownBtn = 0;
        _msgButtons = 0;
        bool exit = _msgExitAfterOk;
        _msgExitAfterOk = false;
        Action<int> cb = _msgOnResult;
        _msgOnResult = null;
        if (exit) { Log0("[Login] 消息框确定 → 退出客户端（台湾 FrmMain.Close）"); OnExitGame?.Invoke(); }
        else if (cb != null) cb(result);
    }

    /// <summary>台湾 <c>TLoginScene.PassWdFail</c>（IntroScn.pas@493-498）：
    /// EdId.Visible := TRUE; EdPasswd.Visible := TRUE; EdId.SetFocus;</summary>
    public void PassWdFail()
    {
        EdId.Visible = true;
        EdPasswd.Visible = true;
        FocusEdit = EdId;       // @497 EdId.SetFocus
    }

    /// <summary>消息框模态循环：按当前按钮组做命中检测与按下态（台湾 TDButton.Downed）</summary>
    private void UpdateMessage(MouseState ms)
    {
        bool pressed = ms.LeftButton == ButtonState.Pressed;
        int hitBtn = 0;
        _msgDownBtn = 0;
        foreach (int b in MsgButtons())
        {
            int bx = MsgButtonX(b);
            if (ms.X >= BX + bx && ms.X < BX + bx + MSG_OK_W
                && ms.Y >= BY + MSG_OK_Y && ms.Y < BY + MSG_OK_Y + MSG_OK_H)
            {
                hitBtn = b;
                if (pressed) _msgDownBtn = b;   // TDButton.Downed → 帧 +1
                break;
            }
        }
        if (pressed && !_mouseDownEdge && hitBtn != 0)
        {
            // @2106-2112：Sender 决定 DialogResult，然后 Visible := FALSE
            CloseMessage(hitBtn);
            _mouseDownEdge = pressed;
            return;
        }
        _mouseDownEdge = pressed;
    }

    /// <summary>画消息框（DialogSize=1）：360 背板 + 逐行描边文字 + 361/362 确定。
    /// @2027 DMsgDlg.Floating := TRUE —— 浮在场景之上，不压暗下层，所以这里不铺遮罩。</summary>
    private void DrawMessage(SpriteBatch sb)
    {
        DrawFrame(sb, _prg, 360, MSG_X, MSG_Y, false);      // @2000-2002 背板 452×179，居中

        if (_font != null && _msgText.Length > 0)
        {
            // @2174-2182：ly := msgly，逐行 BoldTextOut(clWhite, clBlack)，每行 ly += 14
            int lineH = Math.Max(DLG_LINEH, (int)_font.MeasureHeight() + 2);
            int ly = MSG_MSGLY;
            foreach (var line in _msgText.Split('\n'))
            {
                if (line.Length > 0)
                    _font.DrawOutlined(sb, line, BX + MSG_X + MSG_MSGLX, BY + MSG_Y + ly,
                                       Color.White, Color.Black);
                ly += lineH;
            }
        }

        // @2042-2065 按按钮组逐个画（按下态用 FaceIndex+1）
        foreach (int b in MsgButtons())
            DrawFrame(sb, _prg, MsgButtonFrame(b) + (_msgDownBtn == b ? 1 : 0), MsgButtonX(b), MSG_OK_Y, false);
    }

    private void UpdateLogin(KeyboardState ks, MouseState ms)
    {
        // @756-761：首次进场景 → 显示两个输入框 + EdId 拿焦点
        if (_boOpenFirst)
        {
            _boOpenFirst = false;
            EdId.Visible = true;
            EdPasswd.Visible = true;
            ChangeLoginState(LSt.lsLogin);
        }

        // 鼠标分发（台湾 DWinMan：只有 DBackground 及其子树）
        bool pressedNow = ms.LeftButton == ButtonState.Pressed;
        if (ms.X >= 0 && ms.Y >= 0 && ms.X < SCREENWIDTH && ms.Y < SCREENHEIGHT)
        {
            DBackground.MouseMove(ms.X, ms.Y);
            // 台湾 VCL 是消息驱动（按下/抬起各来一次）；轮询必须做边沿检测，
            // 否则 MouseUp 每帧都调，UiControl.MouseUp 在无捕获时只要命中就触发 OnButtonClick → 每帧重复点击
            if (pressedNow && !_mouseDownEdge)
            {
                _mouseDownEdge = true;
                DBackground.MouseDown(ms.X, ms.Y);
            }
            else if (!pressedNow && _mouseDownEdge)
            {
                _mouseDownEdge = false;
                DBackground.MouseUp(ms.X, ms.Y);
            }
        }
        else if (!pressedNow && _mouseDownEdge)
        {
            // 抬起时坐标越界/窗口失焦 → 边沿状态必须复位，否则后续按下永远触发不了
            _mouseDownEdge = false;
        }

        // 输入框焦点：点黑框切焦点（台湾 TEdit 自己处理，这里手工命中）
        if (ms.LeftButton == ButtonState.Pressed && _prevLeftUp)
        {
            _prevLeftUp = false;
            foreach (var e in AllEdits())
            {
                if (!e.Visible || !e.Enabled) continue;
                if (ms.X >= e.Left + BX && ms.X < e.Left + BX + e.Width && ms.Y >= e.Top + BY && ms.Y < e.Top + BY + e.Height)
                {
                    FocusEdit = e;
                    break;
                }
            }
        }
        else if (ms.LeftButton == ButtonState.Released && !_prevLeftUp)
        {
            _prevLeftUp = true;
        }
    }
    private bool _prevLeftUp = true;

    /// <summary>@766-790 TLoginScene.PlayScene 的开门段</summary>
    private void UpdateOpenDoor()
    {
        // @767-770：每 230ms CurFrame++
        if (Environment.TickCount64 - _startTime > 230)
        {
            _startTime = Environment.TickCount64;
            _curFrame++;
        }
        // @771-777：帧号冻结在 MaxFrame-1（=9），并第一次触发淡出。
        //   DoFadeOut 与 DoFadeIn 都置真、FadeIndex 置 29。两者不是同时生效的：
        //   ClMain.pas@1427-1443 是 if...end else if...end else if... 的互斥结构，
        //   DoFadeOut 先跑（29 递减到 1 = 淡出至黑），跑完把 DoFadeOut 置假后才轮到
        //   DoFadeIn（1 递增回 29 = 自黑淡入）。这一段就是原本缺失的开门过渡。
        if (_curFrame >= MAXFRAME - 1)
        {
            _curFrame = MAXFRAME - 1;
            if (!_doFadeOut && !_doFadeIn)
            {
                _doFadeOut = true;
                _doFadeIn = true;
                _fadeIndex = 29;
            }
        }
        // @783-789：DoFadeOut 为真且 FadeIndex <= 1 时切换场景。
        //   这里的 _fadeIndex 是上一帧 StepFade 之后的值，与台湾「DrawScreen 先于
        //   ClMain 的 Dec 执行」的时序一致。
        if (_doFadeOut && _fadeIndex <= 1)
        {
            NowOpening = false;
            SetScn(Scn.SelectChr);
            DSelectChr.SetVisible(true);   // 台湾 @1076 TSelectChrScene.OpenScene
        }
    }

    /// <summary>
    /// ClMain.pas@1427-1443：每帧推进淡入淡出档位。三个分支是互斥的（if…end else if…end else if）。
    /// 调用点必须放在 Draw 末尾、DrawFade 之后：台湾是「先用旧档位 MakeDark，再 Dec/Inc」，
    /// 放到 Update 里会因为 MonoGame 的追帧机制一帧内被调用多次，档位瞬间见底（开门淡出被吞掉）。
    /// 另加 33ms 门控：台湾 PlayLoop 是 30fps 每帧一档，本地 60fps 若不门控，时长只有原版一半。
    /// </summary>
    private void StepFade()
    {
        long now = Environment.TickCount64;
        if (now - _fadeTime < 33) return;
        _fadeTime = now;

        if (_doFadeOut)                                  // @1427-1432
        {
            if (_fadeIndex < 1) _fadeIndex = 1;
            if (_fadeIndex <= 1) _doFadeOut = false;
            else _fadeIndex -= 2;
        }
        else if (_doFadeIn)                              // @1433-1438
        {
            if (_fadeIndex > 29) _fadeIndex = 29;
            if (_fadeIndex >= 29) _doFadeIn = false;
            else _fadeIndex += 2;
        }
        else if (_doFastFadeOut)                         // @1439-1443
        {
            // 第三支没有「跑完置假」的动作：FadeIndex 停在 1（全黑）后一直保持，
            // 由 ClientGetSendNotice@5983 显式 DoFastFadeOut := FALSE 才解除。
            if (_fadeIndex < 1) _fadeIndex = 1;
            if (_fadeIndex > 1) _fadeIndex -= 4;
        }
    }

    private void UpdateSelectChr(KeyboardState ks, MouseState ms)
    {
        UpdateSelectChrAnim();

        // 角色场景：鼠标分发到 DSelectChr 子树
        if (ms.X >= 0 && ms.Y >= 0 && ms.X < SCREENWIDTH && ms.Y < SCREENHEIGHT)
        {
            // 台湾 DWinMan 把鼠标发给所有顶层窗口：DSelectChr 与 DCreateChr 都是 FrmMain 的子，
            // 所以分发必须走 DBackground 全树，否则浮在上面的 DCreateChr 看得见却点不到
            DBackground.MouseMove(ms.X, ms.Y);
            bool pressed = ms.LeftButton == ButtonState.Pressed;
            if (pressed && !_mouseDownEdge)
            {
                _mouseDownEdge = true;
                DBackground.MouseDown(ms.X, ms.Y);
            }
            else if (!pressed && _mouseDownEdge)
            {
                _mouseDownEdge = false;
                DBackground.MouseUp(ms.X, ms.Y);
            }
        }
    }

    // ================================================================
    //  文本输入（SDL_TEXTINPUT → 当前焦点框）
    // ================================================================

    public bool TextInput(char c)
    {
        if (!Ready) return false;
        UiEdit e = FocusEdit;
        if (e == null || !e.Visible || !e.Enabled) return false;
        if (c < ' ') return false;
        if (e.Text.Length >= e.MaxLength) return true;
        if (e.Cursor < 0 || e.Cursor > e.Text.Length) e.Cursor = e.Text.Length;
        e.Text = e.Text.Insert(e.Cursor, c.ToString());
        e.Cursor++;
        return true;
    }

    /// <summary>特殊键：Tab / 回车在焦点链内推进，退格 / 左右编辑；
    /// 回车落在本窗最后一框时等价于点本窗「同意 / 提交」按钮。</summary>
    public bool KeyDown(Keys key)
    {
        if (!Ready) return false;
        // 消息框置顶时输入框不响应（台湾 DMessageDlg 是模态的）；Enter / Esc 交给消息框处理
        if (_msgOpen) return MessageKey(key);
        UiEdit e = FocusEdit;

        if (key == Keys.Enter)
        {
            // @463-470：EdId 上回车 → LoginId := LowerCase(EdId.Text)，非空则 EdPasswd.SetFocus
            if (e == EdId && State == LSt.lsLogin)
            {
                EdId.Text = EdId.Text.ToLowerInvariant();
                if (EdId.Text.Trim().Length > 0) { FocusEdit = EdPasswd; EdPasswd.Cursor = EdPasswd.Text.Length; }
                return true;
            }
            // 其余一律「回车 = 下一个框」；已是本窗最后一框则提交（含 EdChrName → SelChrNewOk）
            if (e != null) FocusNext(true, true);
            return true;
        }
        if (e == null || !e.Visible) return false;
        switch (key)
        {
            case Keys.Back:
                if (e.Cursor > 0 && e.Text.Length > 0)
                {
                    e.Text = e.Text.Remove(e.Cursor - 1, 1);
                    e.Cursor--;
                }
                return true;
            case Keys.Left: if (e.Cursor > 0) e.Cursor--; return true;
            case Keys.Right: if (e.Cursor < e.Text.Length) e.Cursor++; return true;
            case Keys.Tab:
                {
                    KeyboardState ks = Keyboard.GetState();
                    bool back = ks.IsKeyDown(Keys.LeftShift) || ks.IsKeyDown(Keys.RightShift);
                    FocusNext(!back, false);   // Tab 循环，Shift+Tab 反向
                }
                return true;
        }
        return false;
    }

    /// <summary>当前窗口的焦点链：同 Tag、可见且可用，顺序与 AllEdits 声明一致（即界面自上而下）。
    /// Tag 语义取自台湾 @809 `if c.Tag in [10..12]`：10=登录框 11=新的帐户 12=修改密码 13=角色名。</summary>
    private List<UiEdit> FocusChain()
    {
        var list = new List<UiEdit>();
        if (FocusEdit == null) return list;
        int tag = FocusEdit.Tag;
        foreach (var ed in AllEdits())
            if (ed.Tag == tag && ed.Visible && ed.Enabled) list.Add(ed);
        return list;
    }

    /// <summary>Tab / 回车推进焦点；已是本窗最后一框且 submitOnLast 时调本窗提交按钮</summary>
    private void FocusNext(bool forward, bool submitOnLast)
    {
        var chain = FocusChain();
        if (chain.Count == 0) return;
        int idx = chain.IndexOf(FocusEdit);
        if (idx < 0) { FocusEdit = chain[0]; FocusEdit.Cursor = FocusEdit.Text.Length; return; }
        int next = idx + (forward ? 1 : -1);
        if (next < 0 || next >= chain.Count)
        {
            if (submitOnLast && forward) { SubmitWindow(FocusEdit.Tag); return; }
            next = (next + chain.Count) % chain.Count;   // Tab 到头再绕回第一个
        }
        FocusEdit = chain[next];
        FocusEdit.Cursor = FocusEdit.Text.Length;
    }

    /// <summary>回车落在最后一框时提交本窗（等价于点「同意 / 提交」按钮）</summary>
    private void SubmitWindow(int tag)
    {
        switch (tag)
        {
            case 10: OkClick(); break;
            case 11: NewAccountOk(); break;
            case 12: ChgpwOk(); break;
            case 13: SelChrNewOk(); break;
        }
    }

    // ================================================================
    //  绘制
    // ================================================================

    public void Draw(SpriteBatch sb)
    {
        if (!Ready) return;

        switch (Cur)
        {
            case Scn.Login:
                DrawLoginScene(sb);
                break;
            case Scn.OpenDoor:
                DrawOpenDoor(sb);
                break;
            case Scn.SelectServer:
                DrawSelectServer(sb);
                break;
            case Scn.SelectChr:
                DrawSelectChr(sb);
                break;
            case Scn.Notice:
                DrawNotice(sb);
                break;
        }

        if (_msgOpen) DrawMessage(sb);   // DMessageDlg 盖在当前场景之上

        DrawFade(sb);   // ClMain.pas@1429 MakeDark：整屏按 FadeIndex 压暗
        StepFade();     // ClMain.pas@1427-1443：压暗之后才 Dec/Inc，与台湾同序
    }

    /// <summary>
    /// <summary>
    /// 公告场景（台湾 stLoginNotice）。台湾 TLoginNotice@161-166 / @1471-1479 只重写 Create/Destroy，
    /// PlayScene 走 TScene 基类的空 dynamic 实现 —— 场景本身一帧都不画。它的黑屏来自上一步
    /// SelChrStartClick@1136 的 DoFastFadeOut 把整屏压到全黑，再由 ClientGetSendNotice@5983 停掉。
    /// 本地同样：整屏黑底 + 纯叠加公告框，不做任何场景自绘。
    /// </summary>
    private void DrawNotice(SpriteBatch sb)
    {
        // 等价累积压暗后的全黑画面
        sb.Draw(_px, new Rectangle(0, 0, SCREENWIDTH, SCREENHEIGHT), null,
                Color.Black, 0f, Vector2.Zero, SpriteEffects.None, 0f);

        if (!_noticeOpen) return;

        // @2013-2017 背板 WProgUse.Images[380] 居中（实测 256×359）
        DrawFrame(sb, _prg, 380, DLG_X, DLG_Y, false);

        // @2174-2182：ly := msgly，逐行 BoldTextOut(clWhite, clBlack)，每行 ly := ly + 14
        // 台湾这里**不做任何折行/截断**：公告正文本身是按 #27 分好的行（服务端用全角空格手工居中），
        // 客户端只负责逐行左对齐输出。本地原先按像素宽度自动折行，断行位置与台湾完全不同，已去掉。
        if (_font != null && _noticeText.Length > 0)
        {
            int ly = DLG_MSGLY;
            string[] lines = _noticeText.Split('\n');
            int n = lines.Length;
            if (n > 0 && lines[n - 1].Length == 0) n--;   // 等价 @2177 `if str = '' then break`
            for (int k = 0; k < n; k++)
            {
                if (lines[k].Length > 0)
                    _font.DrawOutlined(sb, lines[k], BX + DLG_X + DLG_MSGLX, BY + DLG_Y + ly,
                                       Color.White, Color.Black);
                ly += DLG_LINEH;
            }
        }

        // @2042-2065：只给 [mbOk] 时 Ok 落在 lx=90 / ly=305；@2143-2145 按下态用 FaceIndex+1
        DrawFrame(sb, _prg, _noticeOkDown ? 362 : 361, DLG_OK_X, DLG_OK_Y, false);
    }

    /// ClMain.pas@1429 / cliUtil.pas@729 MakeDark 的等效实现。
    /// 台湾是 8bit 索引色，MakeDark 用 HeavyDarkColorLevel 逐像素查表重映射；
    /// 本表由 cliUtil.pas@157-160 构建：out = clamp(round(c * (n+1)/31) - 5, 0, 255)。
    /// 本地是 32bpp，不量化调色板，直接用黑色半透明覆盖做乘法压暗：
    ///   alpha = 1 - (n+1)/31 ≈ (c - c*(n+1)/31) / c，与台湾公式逐通道同向，
    ///   n=1 时 alpha≈0.935（画面近乎全黑），n=29 时 alpha≈0.032（几乎不压暗）。
    /// ClMain 里 darklevel 只在 [1..30] 生效（cliUtil.pas@740），故 <=0 或 >=30 直接不画。
    /// </summary>
    private void DrawFade(SpriteBatch sb)
    {
        // 台湾 MakeDark 只在 DoFadeOut / DoFadeIn / DoFastFadeOut 三支内被调用
        // （ClMain.pas@1427-1443 的互斥 if/end else if/end else if），
        // 三标志全假时一帧也不压暗 —— 公告框弹出时正处这个状态（@5983 已把 DoFastFadeOut 置假）。
        if (!_doFadeOut && !_doFadeIn && !_doFastFadeOut) return;
        if (_fadeIndex <= 0 || _fadeIndex >= 30) return;
        float a = 1f - (_fadeIndex + 1) / 31f;
        if (a <= 0f) return;
        sb.Draw(_px, new Rectangle(0, 0, SCREENWIDTH, SCREENHEIGHT),
                null, new Color(0f, 0f, 0f, a), 0f, Vector2.Zero,
                SpriteEffects.None, 0f);
    }

    /// <summary>@751 PlayScene：登录背景 + 输入框 + DLogIn 框体（开门动画另走 DrawOpenDoor）</summary>
    private void DrawLoginScene(SpriteBatch sb)
    {
        // @762-765：d := WChrSel.Images[102-80]; MSurface.Draw(0, 0, ...)
        DrawFrame(sb, _chr, 22, 0, 0, false);

        // 控件树（DLogIn / DNewAccount / DChgPw，按 Visible 各自绘制）
        DBackground.DirectPaint(sb);

        // 输入框（VCL TEdit：无边框、黑底、白字，画在宿主窗口之上）
        DrawEdits(sb);
    }

    /// <summary>@766-790：开门 = 背景不动 + 石门 10 帧叠在 (152,96)</summary>
    private void DrawOpenDoor(SpriteBatch sb)
    {
        DrawFrame(sb, _chr, 22, 0, 0, false);
        // @779-781：d := WChrSel.Images[103+CurFrame-80]; MSurface.Draw(152, 96, d.ClientRect, d, TRUE)
        DrawFrame(sb, _chr, 103 + _curFrame - 80, 152, 96, true);
        DBackground.DirectPaint(sb);
    }

    /// <summary>@1307 TSelectChrScene.PlayScene：背景帧 65 + 角色槽 + 7 个按钮</summary>
    private void DrawSelectChr(SpriteBatch sb)
    {
        // @1313-1316：d := WProgUse.Images[65]; MSurface.Draw(0, 0, d.ClientRect, d, FALSE)
        DrawFrame(sb, _prg, 65, 0, 0, false);

        for (int n = 0; n <= 1; n++)
        {
            SelChar c = ChrArr[n];
            if (!c.Valid) continue;

            int ex = 90, ey = 60 - 2;                                // @1319-1320
            int bx, by, fx, fy;
            SlotPos(c.Job, c.Sex, out bx, out by, out fx, out fy);   // @1321-1349
            if (n == 1)                                              // @1350-1357
            {
                ex = 430; ey = 60;
                bx += 340; by += 2;
                fx += 340; fy += 2;
            }

            if (c.Unfreezing)                                        // @1358-1378
            {
                int img = 140 - 80 + c.Job * 40 + c.Sex * 120;        // @1359
                DrawFrame(sb, _chr, img + c.AniIndex, bx, by, true);  // @1360-1362
                // @1361-1363：e := WChrSel.Images[4 + effIndex]，DrawBlend(MSurface, ex, ey, e, 1)
                // 画在固定点 (ex,ey)（槽0=(90,58)、槽1=(430,60)），不是角色身上。
                // blendmode=1 → Color256Anti 查表（数学上是 screen，见 BlendScreen 注释）。
                DrawFrameBlend(sb, _chr, 4 + c.EffIndex, ex, ey);
            }
            else if (c.Freezing)                                     // @1385-1398
            {
                int img = 140 - 80 + c.Job * 40 + c.Sex * 120;        // @1386
                DrawFrame(sb, _chr, img + FREEZEFRAME - c.AniIndex - 1, bx, by, true);  // @1387-1388
            }
            else if (!c.FreezeState)                                 // @1399-1415 解冻完成的站立帧
            {
                int img = 120 - 80 + c.Job * 40 + c.AniIndex + c.Sex * 120;  // @1401
                DrawFrame(sb, _chr, img, fx, fy, true);              // @1412-1413
                // @1404-1411 的 DarkLevel 变暗走 MakeDark(30-DarkLevel)；本地用乘法色近似
                if (c.DarkLevel > 0)
                {
                    Texture2D t = _chr.GetTexture(_dev, img);
                    if (t != null)
                    {
                        float k = (30 - c.DarkLevel) / 30f;
                        Color dim = new Color((int)(255 * k), (int)(255 * k), (int)(255 * k), 255);
                        sb.Draw(t, new Vector2(fx, fy), dim);
                    }
                }
            }
            else                                                     // @1416-1420 冻结完成帧
            {
                int img = 140 - 80 + c.Job * 40 + c.Sex * 120;        // @1417
                DrawFrame(sb, _chr, img, bx, by, true);              // @1419-1420
            }

            // @1436-1456 名字 / 等级 / 职业（BoldTextOut 白字黑边）
            if (c.Name != "" && _font != null)
            {
                int tx = BX + (n == 0 ? 117 : 671);
                int tyName = BY + (n == 0 ? 492 + 2 : 492 + 4);
                int tyLevel = BY + (n == 0 ? 523 : 525);
                int tyJob = BY + (n == 0 ? 553 : 555);
                _font.DrawOutlined(sb, c.Name, tx, tyName, Color.White, Color.Black);
                _font.DrawOutlined(sb, c.Level.ToString(), tx, tyLevel, Color.White, Color.Black);
                _font.DrawOutlined(sb, GetJobName(c.Job), tx, tyJob, Color.White, Color.Black);
            }
        }

        // @1457-1463 服务器名（BoldTextOut(405 - TextWidth(svname)/2, 8)）
        if (_font != null)
        {
            string svname = ServerName;
            int sw = (int)_font.MeasureWidth(svname);
            _font.DrawOutlined(sb, svname, BX + 405 - sw / 2, BY + 8, Color.White, Color.Black);
        }

        DSelectChr.DirectPaint(sb);   // 7 个按钮（在角色立绘之上）
        // DirectPaint 本身不判 Visible（台湾 TDControl.DirectPaint 也不判），可见性由调用方管
        if (DCreateChr.Visible) DCreateChr.DirectPaint(sb);   // 创建角色子窗（浮在最上）
        DrawEdits(sb);               // EdChrName 是顶层 TEdit，画在所有窗口之上
    }

    /// <summary>服务器名（台湾 ServerName，由服务端 SM_SELECTSERVER_OK 下发；本地占位）</summary>
    public string ServerName = "测试服务器";

    private void DrawFrame(SpriteBatch sb, WilLibrary lib, int idx, int x, int y, bool blend)
    {
        if (lib == null) return;
        Texture2D tex = lib.GetTexture(_dev, idx);
        if (tex == null) return;
        sb.Draw(tex, new Vector2(x + BX, y + BY), Color.White);
    }

    /// <summary>Screen 混合 out = src + (1-src)*dst，对照台湾 cliUtil.pas@945-948。
    /// DrawBlend 的 blendmode 只有两支：0 走 Color256Mix（@99-101，`(src+dst)/2` 各半），
    /// 其余（解冻光效用 1）走 Color256Anti，表由 BuildAnti@118-149 生成：
    ///   pal1 = ctable[j]，pal1.r := _MIN(255, Round(pal0.r + (255-pal0.r)/255 * pal1.r))
    /// Delphi 的 `/` 是浮点除法，所以该式就是 screen 混合，再经 @136-145 的 MatchColor
    /// 量化回最近调色板色。索引 0 在 @985 被直接跳过（jz @@EndBlend），即索引 0 像素不参与混合。
    /// 本地 32bit 渲染拿不到「目标表面已有像素」，用 BlendScreen 做连续版等价：
    /// 差别只在输出没有再量化回 256 调色板（台湾那步会产生轻微色阶颗粒）。</summary>
    private static readonly BlendState BlendScreen = new BlendState
    {
        ColorBlendFunction = BlendFunction.Add,
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.InverseSourceColor,
        AlphaBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.One,
        AlphaDestinationBlend = Blend.InverseSourceAlpha,
    };

    /// <summary>台湾 DrawBlend(dsuf, x, y, ssuf, 1) 的等价实现：单独切一批做加算，
    /// 画完立刻把主批次恢复成调用方的参数（Game1@1956 用 PointClamp + 默认 AlphaBlend）。</summary>
    private void DrawFrameBlend(SpriteBatch sb, WilLibrary lib, int idx, int x, int y)
    {
        if (lib == null) return;
        Texture2D tex = lib.GetTexture(_dev, idx);
        if (tex == null) return;
        sb.End();
        sb.Begin(blendState: BlendScreen, samplerState: SamplerState.PointClamp);
        sb.Draw(tex, new Vector2(x + BX, y + BY), Color.White);
        sb.End();
        sb.Begin(samplerState: SamplerState.PointClamp);
    }

    /// <summary>无边框黑底白字输入框（台湾 TEdit：Color=clBlack / Font.Color=clWhite / PasswordChar='*'）</summary>
    private void DrawEdit(SpriteBatch sb, UiEdit e)
    {
        if (e == null || !e.Visible) return;
        // VCL 的 TEdit.Visible 继承父容器：宿主窗口隐藏时子控件跟着不可见。
        // 旧实现只判 e.Visible，导致「新的帐户 / 修改密码」窗关掉后其 11+4 个输入框
        // 仍被画到登录框上（实机表现为框里多出成叠的黑块）。
        if (e.Tag == 10 && !DLogIn.Visible) return;
        if (e.Tag == 11 && !DNewAccount.Visible) return;
        if (e.Tag == 12 && !DChgPw.Visible) return;
        // 黑底
        sb.Draw(_px, new Rectangle(e.Left + BX, e.Top + BY, e.Width, e.Height), Color.Black);

        string shown = e.PasswordChar ? new string('*', e.Text.Length) : e.Text;
        float adv = 0;
        if (_font != null && shown.Length > 0)
        {
            int clip = e.Width - 3;
            // 超出宽度时右对齐（台湾 TEdit 随光标滚动，这里取尾部）
            int start = 0;
            while (start < shown.Length && _font.MeasureWidth(shown.Substring(start)) > clip) start++;
            string vis = shown.Substring(start);
            _font.Draw(sb, vis, e.Left + BX + 2, e.Top + BY + 1, Color.White);
            adv = _font.MeasureWidth(vis);
        }
        // 光标（仅焦点框且可见）
        if (e == FocusEdit && (Environment.TickCount64 / 500) % 2 == 0)
        {
            sb.Draw(_px, new Rectangle(e.Left + BX + 2 + (int)adv, e.Top + BY + 1, 1, e.Height - 3), Color.White);
        }
    }

    private static void GraphicsDeviceClear(SpriteBatch sb) { }

    // ---------- 按钮绘制：严格对齐台湾三个 OnDirectPaint 回调 ----------
    //
    //  台湾 TDButton 并没有重写 DirectPaint（DWinCtl.pas@102-117 只有 Create/MouseMove/
    //  MouseDown/MouseUp），按下态完全由每个按钮在 DFM 里挂的 OnDirectPaint 决定：
    //    · 登录框 4 钮 DLoginNew/DLoginOk/DLoginChgPw/DLoginClose
    //        → DLoginNewDirectPaint@2201：只有 Downed 才画 FaceIndex（同一张图）
    //    · 角色场景 7 钮 DscSelect1/2/Start/NewChr/EraseChr/Credits/Exit
    //        → DscSelect1DirectPaint@2438：同样只有 Downed 才画 FaceIndex
    //    · 创建角色 9 钮 + 注册窗 3 钮 DNewAccountOk/Cancel/Close
    //        → DccCloseDirectPaint@2470：Downed 画 FaceIndex；否则只给「已选中」的
    //          职业/性别画绿高亮 55~59，其余不画
    //    · 消息框一族 DMsgDlgOk/Yes/Cancel/No
    //        → DMsgDlgOkDirectPaint@2137：未按下 FaceIndex，按下 FaceIndex+1
    //  未按下时「什么都不画」是刻意的：Prguse 背板 60/50/63/65/73 上本来就印好了
    //  按钮外观（「新用户」「修改密码」「提交」「同意」「取消」、红叉、职业/性别暗色槽）。
    //  旧实现把「按下态」当成「原帧+1」，登录框会取到 62（提交钮图）、64→65（800×600
    //  角色场景背景），这正是实机看到的错图。

    /// <summary>DLoginNewDirectPaint@2201（登录框 DLoginNew/DLoginOk/DLoginChgPw/DLoginClose 共用）</summary>
    private void PaintLoginButton(UiControl sender, SpriteBatch sb)
    {
        if (!(sender is UiButton btn) || !btn.Downed) return;
        DrawButtonFace(sender, sb, sender.FaceIndex,
                       sender.SurfaceX(sender.Left), sender.SurfaceY(sender.Top));
    }

    /// <summary>DscSelect1DirectPaint@2438（角色场景 7 个按钮共用）</summary>
    private void PaintSelectChrButton(UiControl sender, SpriteBatch sb)
    {
        if (!(sender is UiButton btn) || !btn.Downed) return;
        // 台湾原样用 Left/Top，是因为 DSelectChr 全屏贴 (0,0)，SurfaceX/Y 恒等于 Left/Top；
        // 本地为分辨率适配把 DSelectChr 整体挪到 (BX,BY)，必须走 SurfaceX/Y 才能累加上位移，
        // 否则按下态会用容器内的局部坐标当屏幕坐标画，整块错位。
        DrawButtonFace(sender, sb, sender.FaceIndex, sender.SurfaceX(sender.Left), sender.SurfaceY(sender.Top));
    }

    /// <summary>DccCloseDirectPaint@2470（创建角色 9 钮 + 注册窗 3 钮共用）</summary>
    private void PaintCreateChrButton(UiControl sender, SpriteBatch sb)
    {
        int idx = -1;
        if (sender is UiButton btn && btn.Downed)
        {
            idx = sender.FaceIndex;                  // 按下：画自己的帧
        }
        else
        {
            // 未按下：只有「当前选中」的职业/性别才画绿高亮（FState.pas@2482-2500）
            int job = ChrArr[NewIndex].Job;
            int sex = ChrArr[NewIndex].Sex;
            if (sender == DccWarrior)      { if (job == 0) idx = 55; }
            else if (sender == DccWizzard) { if (job == 1) idx = 56; }
            else if (sender == DccMonk)    { if (job == 2) idx = 57; }
            else if (sender == DccMale)    { if (sex == 0) idx = 58; }
            else if (sender == DccFemale)  { if (sex == 1) idx = 59; }
        }
        if (idx < 0) return;
        DrawButtonFace(sender, sb, idx, sender.SurfaceX(sender.Left), sender.SurfaceY(sender.Top));
    }

    /// <summary>DMsgDlgOkDirectPaint@2137（消息框 DMsgDlgOk/Yes/Cancel/No 共用；本批尚无 DMsgDlg）</summary>
    private void PaintMsgDlgButton(UiControl sender, SpriteBatch sb)
    {
        if (sender.WLib == null) return;
        int idx = sender.FaceIndex;
        if (sender is UiButton b && b.Downed && idx + 1 < sender.WLib.ImageCount) idx = idx + 1;
        DrawButtonFace(sender, sb, idx, sender.SurfaceX(sender.Left), sender.SurfaceY(sender.Top));
    }

    /// <summary>改密窗 DChgpwOk/DChgpwCancel：DFM 绑的是 DPrevStateDirectPaint@2926，
    /// 该回调第一句 `if Myself = nil then exit`，登录阶段恒为 nil → 永远不绘制。
    /// 外观由背板 Prguse 50 上印的「同意」「取消」提供。</summary>
    private void PaintNothing(UiControl sender, SpriteBatch sb) { }

    // ================================================================
    //  选服对话框（台湾 FState.pas DSelServerDlg，@841-1078 布局 / @2255-2379 行为）
    // ================================================================
    //  重要背景：台湾 IntroScn.pas@18-19 的枚举里确实有 stSelectCountry，但
    //  DrawScrn.pas@128 `stSelectCountry: ;` 是**空分支**（CurrentScene 不变），
    //  IntroScn.pas@63 的 `LbServerList` 又整段被注释（@401-416），
    //  所以选服真正的实现只有一条：ClientGetSelectServer(@5352) → HideLoginBox + ShowSelectServerDlg，
    //  UI 就是 FrmDlg.DSelServerDlg 这个 TDWindow（本块按它的三档布局直译）。
    //  按钮不是 WIL 上的固定图形，而是 Prguse2#2 的 168×41 空槽 + Caption 文字。

    /// <summary>@2255-2259 ShowSelectServerDlg：Visible := TRUE; BoFirstShowOnServerSel := TRUE</summary>
    public void ShowSelectServerDlg()
    {
        HideLoginBox();                                    // @5356
        ApplyServerLayout();                               // @841-1078 按 ServerCount 定背板 / 按钮坐标
        DSelServerDlg.SetVisible(true);                     // @2257
        _boFirstShowOnServerSel = true;                     // @2258
        SetScn(Scn.SelectServer);
        Log0("[Login] 选择服务器：" + ServerCount + " 个");
    }

    /// <summary>台湾 ClMain.pas@805-814 从 .\ftp.ini 读：
    /// ServerCount := _MIN(32, ini.ReadInteger('Server','ServerCount',1))；
    /// Server{N}Caption → ServerCaptionArr / Server{N}Name → ServerNameArr。
    /// 本地没有 ftp.ini（无服务端），按演示数据填两条；结构与台湾一致，换成真 ini 只改这里。</summary>
    private void InitServerList()
    {
        // 兜底（台湾 ftp.ini 缺失时的最小可用数据）：只有一区，名字取自服务端 !Setup.txt 的 ServerName
        for (int i = 0; i < 32; i++) { ServerCaptionArr[i] = ""; ServerNameArr[i] = ""; }
        ServerCount = 1;
        ServerCaptionArr[0] = "魔界传奇";  ServerNameArr[0] = "魔界传奇";
    }

    /// <summary>
    /// 台湾 ClMain.pas@805-814 的 1:1：
    /// <code>
    /// ini := TIniFile.Create ('.\ftp.ini');
    /// if ini &lt;&gt; nil then begin
    ///    ServerCount := _MIN(32, ini.ReadInteger ('Server', 'ServerCount', 1));
    ///    for i:=0 to ServerCount-1 do begin
    ///       str := 'Server' + IntToStr(i+1) + 'Caption';
    ///       ServerCaptionArr[i] := ini.ReadString ('Server', str, '');
    ///       str := 'Server' + IntToStr(i+1) + 'Name';
    ///       ServerNameArr[i] := ini.ReadString ('Server', str, '');
    ///    end;
    /// end;
    /// </code>
    /// </summary>
    public void LoadServerList(string iniPath)
    {
        if (string.IsNullOrEmpty(iniPath) || !System.IO.File.Exists(iniPath))
        {
            Log0("[Login] ftp.ini 不存在，选服列表用兜底数据");
            return;
        }
        try
        {
            // 台湾客户端 ini 全程 ANSI(GBK)，不能用 UTF-8 读，否则中文服务器名会乱码
            var ini = ReadIniFile(iniPath);

            for (int i = 0; i < 32; i++) { ServerCaptionArr[i] = ""; ServerNameArr[i] = ""; }
            int n = IniInt(ini, "Server", "ServerCount", 1);
            if (n > 32) n = 32;                                // @807 _MIN(32, ...)
            if (n < 1) n = 1;
            ServerCount = n;
            for (int i = 0; i < n; i++)
            {
                ServerCaptionArr[i] = IniStr(ini, "Server", "Server" + (i + 1) + "Caption", "");   // @810
                ServerNameArr[i] = IniStr(ini, "Server", "Server" + (i + 1) + "Name", "");         // @812
            }
            Log0($"[Login] ftp.ini 服务器 {ServerCount} 个");
        }
        catch (System.Exception ex) { Log0("[Login] ftp.ini 读取异常：" + ex.Message); }
    }

    /// <summary>最小 ini 解析：返回 [节] → (键 → 值)，键名统一小写比较（TIniFile 不区分大小写）。</summary>
    private static System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>
        ReadIniFile(string path)
    {
        var map = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        string[] lines = System.IO.File.ReadAllLines(path, EdCodeAnsi());
        System.Collections.Generic.Dictionary<string, string> cur = null;
        foreach (string raw in lines)
        {
            string s = raw.Trim();
            if (s.Length == 0 || s[0] == ';' || s[0] == '#') continue;
            if (s[0] == '[')
            {
                int rb = s.IndexOf(']');
                if (rb > 1)
                {
                    string sec = s.Substring(1, rb - 1).Trim();
                    cur = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    map[sec] = cur;
                }
                continue;
            }
            int eq = s.IndexOf('=');
            if (eq > 0 && cur != null)
            {
                string k = s.Substring(0, eq).Trim();
                string v = s.Substring(eq + 1).Trim();
                cur[k] = v;
            }
        }
        return map;
    }

    private static string IniStr(System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>> ini,
                                 string sec, string key, string def)
    {
        System.Collections.Generic.Dictionary<string, string> s;
        string v;
        if (ini.TryGetValue(sec, out s) && s.TryGetValue(key, out v)) return v;
        return def;
    }

    private static int IniInt(System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>> ini,
                              string sec, string key, int def)
    {
        string v = IniStr(ini, sec, key, null);
        int r;
        if (v != null && int.TryParse(v, out r)) return r;
        return def;
    }

    private static System.Text.Encoding EdCodeAnsi()
    {
        try
        {
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            return System.Text.Encoding.GetEncoding(936);
        }
        catch { return System.Text.Encoding.UTF8; }
    }

    /// <summary>@841-1078：三档背板 + dsrvtop + DSServer1..28 坐标 + DSSrvClose 坐标</summary>
    private void ApplyServerLayout()
    {
        if (_prg == null || _prg2 == null) return;          // 缺 Prguse2.wil 就整块跳过（不崩）
        const int dsrvheight = 42;                          // @842/@889/@969
        int dsrvtop;
        int frame;
        WilLibrary lib;
        int closeLeft, closeTop;

        if (ServerCount <= 8)                               // @841-886
        {
            dsrvtop = 235 - (dsrvheight * ServerCount) / 2; // @843
            frame = 256; lib = _prg;                        // @845-847 Prguse#256 = 308×450 单列
            closeLeft = 244; closeTop = 30;                 // @852-853
        }
        else if (ServerCount <= 16)                         // @888-966
        {
            // @890 原文是 `235 - (dsrvheight * 16{ServerCount} div 2) div 2`
            // —— 乘的是常量 16（ServerCount 被注释掉），所以这一档 dsrvtop 恒等于 67。
            dsrvtop = 235 - (dsrvheight * 16 / 2) / 2;
            frame = 4; lib = _prg2;                         // @892-894 Prguse2#4 = 404×452 双列
            closeLeft = 348; closeTop = 31;                 // @899-900
        }
        else                                                // @968-1078
        {
            dsrvtop = 235 - (dsrvheight * 8) / 2;           // @970 → 67
            frame = 5; lib = _prg2;                         // @972-974 Prguse2#5 = 576×453 三列
            closeLeft = 527; closeTop = 35;                 // @979-980
        }

        if (lib == null) return;
        WilFrame bf = lib.GetFrame(frame);
        if (bf.Width <= 0) return;

        DSelServerDlg.SetImgIndex(lib, frame);                            // 回写 Width/Height = 帧尺寸
        DSelServerDlg.Left = (SCREENWIDTH - DSelServerDlg.Width) / 2;     // @848/@895/@975
        DSelServerDlg.Top = (SCREENHEIGHT - DSelServerDlg.Height) / 2;    // @849/@896/@976
        DSelServerDlg.Floating = true;
        DSelServerDlg.Movable = false;                                    // 用户要求：选服窗不得移动
        DSelServerDlg.OnDirectPaint = PaintSelServerDlg;

        DSSrvClose.SetImgIndex(_prg, 64);                                 // @851/@898/@978 Prguse#64 16×23
        DSSrvClose.Left = closeLeft;
        DSSrvClose.Top = closeTop;
        // @2375-2379 DSSrvCloseClick：Visible := FALSE; FrmMain.Close
        DSSrvClose.OnButtonClick = (s, x, y) =>
        {
            DSelServerDlg.SetVisible(false);
            OnExitGame?.Invoke();
        };

        // 列坐标：≤8 → 单列 63；9~16 → 25/195；17+ → 25/195/365（@856/@903/@935/@1047）
        int[] cols = ServerCount <= 8  ? new[] { 63 }
                   : ServerCount <= 16 ? new[] { 25, 195 }
                   :                     new[] { 25, 195, 365 };

        for (int i = 0; i < 28; i++)
        {
            UiButton b = DSServer[i];
            if (b == null)
            {
                b = new UiButton();
                DSServer[i] = b;
                DSelServerDlg.AddChild(b);
                // FState.dfm：DSServer1..28 全部 ClickCount = csStone、OnClickSound = DLoginNewClickSound。
                // 必须在这里绑：SetScreen 末尾的 ApplyClickSounds 早于 ApplyServerLayout 执行，
                // 那时 DSServer[i] 还是 nil，整批会被 null 判定跳过 —— 选服按钮因此静音。
                b.ClickSound = UiClickSound.csStone;
            }
            // @835-838 等：if ServerCount >= n then DSServerN.Visible := TRUE
            // 超出的按钮台湾源码根本不摆位置，本地也必须在取 cols[i/8] 之前剔除，
            // 否则单列档（cols 只有 1 项）i>=8 时 IndexOutOfRange。
            b.Visible = i < ServerCount && (i / 8) < cols.Length;
            if (!b.Visible) continue;
            b.SetImgIndex(_prg2, 2);                     // @855 等：Prguse2#2 168×41 空槽
            b.Left = cols[i / 8];                        // 第几列
            b.Top = dsrvtop + (i % 8) * dsrvheight;      // @857 `dsrvtop + n * dsrvheight`
            b.Tag = i;
            b.OnDirectPaint = PaintServerButton;
            b.OnButtonClick = (s, x, y) => SelectServerClick((int)s.Tag);   // @2310-2355 DSServerNClick
        }

        // 红叉要在按钮之后入树（DirectPaint 正序绘制，保证压在按钮上）
        DSelServerDlg.AddChild(DSSrvClose);
    }

    /// <summary>@2271-2305：首次显示时才把 ServerCaptionArr 灌进 DSServerN.Caption</summary>
    private void FillServerCaptions()
    {
        for (int i = 0; i < 28; i++)
        {
            UiButton b = DSServer[i];
            if (b == null) continue;
            b.Caption = (i < ServerCount && ServerCaptionArr[i] != null) ? ServerCaptionArr[i] : "";
        }
    }

    /// <summary>@2266-2270：d := WLib.Images[FaceIndex]; dsurface.Draw(SurfaceX(Left), SurfaceY(Top), ...)</summary>
    private void PaintSelServerDlg(UiControl sender, SpriteBatch sb) => PaintWindowBG(sender, sb);

    /// <summary>台湾 FState.pas@6154-6190 DSServer1DirectPaint 的 1:1 复刻：
    /// `if not Downed then d := WLib.Images[FaceIndex] else d := WLib.Images[FaceIndex+1]`；
    /// `Font.Size := 12; Font.Style := [fsBold]`；`BoldTextOut(.. + down, .. + down, GetRGB(150), clBlack)`。
    /// 本地：FaceIndex / FaceIndex+1 常态与按下两帧；字色取参考图实测 #F7EF8C（台湾 GetRGB(150) 的 DXDraw 调色板值）；
    /// 字号 16px（≈12pt）+ 黑描边模拟 fsBold；按下整体右下偏移 1px（原文 down 变量）。</summary>
    private void PaintServerButton(UiControl sender, SpriteBatch sb)
    {
        bool down = sender is UiButton ub && ub.Downed;
        int faceIdx = sender.FaceIndex + (down ? 1 : 0);
        int sx = sender.SurfaceX(sender.Left) + (down ? 1 : 0);
        int sy = sender.SurfaceY(sender.Top) + (down ? 1 : 0);
        DrawButtonFace(sender, sb, faceIdx, sx, sy);
        if (string.IsNullOrEmpty(sender.Caption)) return;
        GdiFont fnt = _fontSrv ?? _font;
        if (fnt == null) return;
        int tw = (int)fnt.MeasureWidth(sender.Caption);
        int th = (int)fnt.MeasureHeight();
        int tx = sx + (sender.Width - tw) / 2;
        int ty = sy + (sender.Height - th) / 2;
        fnt.DrawOutlined(sb, sender.Caption, tx, ty, new Color(0xF7, 0xEF, 0x8C), Color.Black);
    }

    /// <summary>@2310-2355：svname := ServerNameArr[Tag] → SendSelectServer → 关窗 → ServerName := svname</summary>
    private void SelectServerClick(int idx)
    {
        if (idx < 0 || idx >= 32) return;
        string svname = ServerNameArr[idx] ?? "";
        if (svname == "") return;                          // @2347 if svname <> '' then
        if (BO_FOR_TEST) svname = "玄武服务器";             // @2348-2350
        OnSelectServer?.Invoke(svname);                    // @2351 SendSelectServer(svname)
        DSelServerDlg.SetVisible(false);                    // @2352
        ServerName = svname;                                // @2353
        Log0("[Login] 选服 → " + svname);

        if (NetOn)
        {
            // 台湾 @3053-3059 SendSelectServer → 等服务端 SM_SELECTSERVER_OK（ClMain@3928）
            //   → ClientGetPasswdSuccess：断连/改连到选角服 → ConnectionStep := cnsSelChr，
            //   连上后 CSocketConnect 的 cnsSelChr 分支 LoginScene.OpenLoginDoor + 查询角色。
            Net.SendSelectServer(svname);
            return;
        }

        // 台湾 @3053-3059 SendSelectServer 只发包；开门由 @3928 SM_SELECTSERVER_OK →
        // ClientGetPasswdSuccess(@5317) → cnsSelChr → CSocketConnect(@2909-2951) 驱动。
        // 本地原先在此直接 OpenLoginDoor()，会让"服务端没开"也演出开门动画，已删除。
        Log0("[Login] 未连接服务器，选服被忽略");
    }

    /// <summary>选服态的鼠标分发（与登录态同一套边沿检测；顶层窗口是 DSelServerDlg）</summary>
    private void UpdateSelectServer(MouseState ms)
    {
        if (ms.X < 0 || ms.Y < 0 || ms.X >= SCREENWIDTH || ms.Y >= SCREENHEIGHT) return;
        DBackground.MouseMove(ms.X, ms.Y);
        bool pressed = ms.LeftButton == ButtonState.Pressed;
        if (pressed && !_mouseDownEdge)
        {
            _mouseDownEdge = true;
            DBackground.MouseDown(ms.X, ms.Y);
        }
        else if (!pressed && _mouseDownEdge)
        {
            _mouseDownEdge = false;
            DBackground.MouseUp(ms.X, ms.Y);
        }
    }

    /// <summary>选服场景绘制：台湾这一档 CurrentScene 不变，仍是 LoginScene → 背景还是 ChrSel#22</summary>
    private void DrawSelectServer(SpriteBatch sb)
    {
        DrawFrame(sb, _chr, 22, 0, 0, false);
        if (_boFirstShowOnServerSel)                       // @2271-2272
        {
            _boFirstShowOnServerSel = false;
            FillServerCaptions();                           // @2274-2305
        }
        DSelServerDlg.DirectPaint(sb);
    }

    private void DrawButtonFace(UiControl sender, SpriteBatch sb, int idx, int x, int y)
    {
        if (sender.WLib == null) return;
        Texture2D tex = sender.WLib.GetTexture(_dev, idx);
        if (tex == null) return;
        sb.Draw(tex, new Vector2(x, y), Color.White);
    }

    private void PaintLoginBox(UiControl sender, SpriteBatch sb)
    {
        PaintWindowBG(sender, sb);
    }

    /// <summary>窗口背板绘制（DLogIn / DNewAccount / DChgPw 共用：FaceIndex 帧贴到 SurfaceX/Y）</summary>
    private void PaintWindowBG(UiControl sender, SpriteBatch sb)
    {
        if (sender.WLib == null) return;
        Texture2D tex = sender.WLib.GetTexture(_dev, sender.FaceIndex);
        if (tex == null) return;
        sb.Draw(tex, new Vector2(sender.SurfaceX(sender.Left), sender.SurfaceY(sender.Top)), Color.White);

        // FState.pas@2414：BoldTextOut(dsurface, 79+283, 64+57, clWhite, clBlack, NewAccountTitle)
        // 只画在注册窗上，默认空串；SM_NEEDUPDATE_ACCOUNT 时才有提示语。
        if (sender == DNewAccount && _font != null && NewAccountTitle.Length > 0)
            // FState.pas@2414：BoldTextOut(dsurface, 79+283, 64+57) —— 362/121 是 800x600 的绝对坐标，
            // 背板居中在 (80,63)，故相对偏移为 362-80=282、121-63=58。
            // （原实现直接用了绝对值 362/121 当相对偏移，实际画到 442,184，偏右下 80x63，本次修正。）
            _font.DrawOutlined(sb, NewAccountTitle,
                               sender.SurfaceX(sender.Left) + 282,
                               sender.SurfaceY(sender.Top) + 58,
                               Color.White, Color.Black);

        // FState.pas@2409-2413：SetBkMode(TRANSPARENT) + Font.Color := clSilver，
        // for i := 0 to NAHelps.Count-1 do TextOut(79+386+10, 64+119+5+i*14, NAHelps[i])。
        // 源码那组常量是按 800x600 写死的绝对坐标（79/64 恰为 DNewAccount 居中后的 Left/Top），
        // 这里换算成相对窗口的偏移（475-80=395、188-63=125），分辨率变化时跟随窗口。
        // 触发时机：台湾挂 TEdit.OnEnter；本地无该事件，改为检测 FocusEdit 变化（注册窗字段 Tag=11）。
        if (sender == DNewAccount && _font != null)
        {
            if (FocusEdit != _naLastFocus)
            {
                _naLastFocus = FocusEdit;
                if (FocusEdit != null && FocusEdit.Visible && FocusEdit.Tag == 11)
                    EdNewOnEnter(FocusEdit);
            }
            for (int i = 0; i < NAHelps.Count; i++)
                _font.Draw(sb, NAHelps[i],
                           sender.SurfaceX(sender.Left) + 395,
                           sender.SurfaceY(sender.Top) + 125 + i * 14,
                           new Color(192, 192, 192));   // clSilver
        }
    }

    /// <summary>所有可见输入框（VCL TEdit 画在宿主窗口之上，故必须在窗口 DirectPaint 之后）</summary>
    private void DrawEdits(SpriteBatch sb)
    {
        foreach (var e in AllEdits())
            if (e.Visible && e.Enabled) DrawEdit(sb, e);
    }

    // ================================================================
    //  待补：新的帐户 / 修改密码 / 角色场景按钮（下一步）
    // ================================================================

    private bool _boUpdateAccountMode;
    /// <summary>IntroScn.pas@93 BoUpdateAccountMode：true 表示「更新账号资料」模式（注册窗承担改资料）。
    /// ClMain.pas@3917 用它决定 SM_PASSOK_SELECTSERVER 后是否直接进选服。</summary>
    public bool BoUpdateAccountMode => _boUpdateAccountMode;
    /// <summary>FState.pas@530/2414 NewAccountTitle：注册窗背板上的标题文字，默认空（IntroScn@868），
    /// 只有 SM_NEEDUPDATE_ACCOUNT 进入更新模式时才写成提示语（IntroScn@896）。</summary>
    public string NewAccountTitle = string.Empty;
    /// <summary>FState.pas@529 NAHelps / @2411-2413：注册窗右侧的在线帮助行。
    /// 由 IntroScn.pas@641-733 EdNewOnEnter 按「当前焦点字段」重建，逐行 TextOut（clSilver、行距 14）。</summary>
    public readonly List<string> NAHelps = new();
    /// <summary>上一次的焦点输入框，用于模拟台湾 TEdit.OnEnter（本地无 OnEnter 事件，靠焦点变化检测）</summary>
    private UiEdit _naLastFocus;
    /// <summary>台湾 IntroScn.pas@92-93 NewIdRetryUE / NewIdRetryAdd：注册被拒后重填用的原值副本
    /// （提交时 LoginId / Password 被刻意清空，账号被占用时要求重填）。</summary>
    private UserEntry _newIdRetryUE = new UserEntry();
    private UserEntryAdd _newIdRetryAdd = new UserEntryAdd();
    public UiWindow DNewAccount = new UiWindow();
    public UiWindow DChgPw = new UiWindow();
    public UiWindow DSelectChr = new UiWindow();

    public UiButton DNewAccountOk = new UiButton();
    public UiButton DNewAccountCancel = new UiButton();
    public UiButton DNewAccountClose = new UiButton();
    public UiButton DChgPwOk = new UiButton();
    public UiButton DChgPwCancel = new UiButton();

    public UiEdit EdNewId = new() { Left = 240, Top = 180, Width = 116, Height = 16, MaxLength = 10, Tag = 11 };
    public UiEdit EdNewPasswd = new() { Left = 240, Top = 201, Width = 116, Height = 16, MaxLength = 10, PasswordChar = true, Tag = 11 };
    public UiEdit EdConfirm = new() { Left = 240, Top = 222, Width = 116, Height = 16, MaxLength = 10, PasswordChar = true, Tag = 11 };
    public UiEdit EdYourName = new() { Left = 240, Top = 251, Width = 116, Height = 16, MaxLength = 20, Tag = 11 };
    public UiEdit EdSSNo = new() { Left = 240, Top = 271, Width = 116, Height = 16, MaxLength = 14, Tag = 11 };
    public UiEdit EdBirthDay = new() { Left = 240, Top = 291, Width = 116, Height = 16, MaxLength = 10, Tag = 11 };
    public UiEdit EdQuiz1 = new() { Left = 240, Top = 320, Width = 163, Height = 16, MaxLength = 20, Tag = 11 };
    public UiEdit EdAnswer1 = new() { Left = 240, Top = 340, Width = 163, Height = 16, MaxLength = 12, Tag = 11 };
    public UiEdit EdQuiz2 = new() { Left = 240, Top = 361, Width = 163, Height = 16, MaxLength = 20, Tag = 11 };
    public UiEdit EdAnswer2 = new() { Left = 240, Top = 381, Width = 163, Height = 16, MaxLength = 12, Tag = 11 };
    public UiEdit EdPhone = new() { Left = 240, Top = 411, Width = 116, Height = 16, MaxLength = 14, Tag = 11 };
    public UiEdit EdMobPhone = new() { Left = 240, Top = 432, Width = 116, Height = 16, MaxLength = 13, Tag = 11 };
    public UiEdit EdEMail = new() { Left = 240, Top = 452, Width = 116, Height = 16, MaxLength = 40, Tag = 11 };

    public UiEdit EdChgId = new() { Left = 192 + 239, Top = 150 + 117, Width = 137, Height = 16, MaxLength = 20, Tag = 12 };
    public UiEdit EdChgCurrentPw = new() { Left = 192 + 239, Top = 150 + 149, Width = 137, Height = 16, MaxLength = 10, PasswordChar = true, Tag = 12 };
    public UiEdit EdChgNewPw = new() { Left = 192 + 239, Top = 150 + 176, Width = 137, Height = 16, MaxLength = 10, PasswordChar = true, Tag = 12 };
    public UiEdit EdChgRepeat = new() { Left = 192 + 239, Top = 150 + 208, Width = 137, Height = 16, MaxLength = 10, PasswordChar = true, Tag = 12 };

    /// <summary>IntroScn.pas@641-733 EdNewOnEnter：注册窗某个输入框获得焦点时，重建右侧帮助行。
    /// <para>台湾原文挂的是 TEdit.OnEnter，先 NAHelps.Clear，再按 Sender 逐条 Add；
    /// 这里由 PaintWindowBG 检测 FocusEdit 变化来等价触发（注册窗字段 Tag=11）。</para>
    /// <para>文案逐行照抄源码，不做改写：源码写的是「你的登陆名」，保留原字。</para>
    /// </summary>
    private void EdNewOnEnter(UiEdit sender)
    {
        NAHelps.Clear();
        if (sender == EdNewId)
        {
            NAHelps.Add("你的ID可以是以下内容的组合：");
            NAHelps.Add("字符、数字");
            NAHelps.Add("ID必须至少有4位。");
            NAHelps.Add("你输入的名字是你游戏中角色的名字");
            NAHelps.Add("请仔细选择你的ID,");
            NAHelps.Add("你的登陆名可以");
            NAHelps.Add(" 用于我们所有服务器。");
            NAHelps.Add("");
            NAHelps.Add("我们建议你用一个不同的");
            NAHelps.Add("名字，和你想给游戏角色用");
            NAHelps.Add("的那个区别开来。");
        }
        if (sender == EdNewPasswd)
        {
            NAHelps.Add("你的密码可以是一个");
            NAHelps.Add("组合，包括：字符");
            NAHelps.Add("和数字。而且");
            NAHelps.Add("它至少要有4位。");
            NAHelps.Add("把你的密码记住是");
            NAHelps.Add("玩我们的游戏最基本的要素,");
            NAHelps.Add("所以请确认你已经记好了它。");
            NAHelps.Add("我们建议你最好不要用");
            NAHelps.Add("一个简单的密码");
            NAHelps.Add("以消除一些");
            NAHelps.Add("不安全因素");
        }
        if (sender == EdConfirm)
        {
            NAHelps.Add("再次输入密码");
            NAHelps.Add("以确认");
        }
        if (sender == EdYourName)
            NAHelps.Add("键入你的全名.");
        if (sender == EdSSNo)
        {
            NAHelps.Add("不用");
            NAHelps.Add("在这次.");
        }
        if (sender == EdBirthDay)
        {
            NAHelps.Add("请键入你的出生日期和月份,");
            NAHelps.Add("年/月/日/:1975/08/21");
        }
        if (sender == EdQuiz1)
        {
            NAHelps.Add("请输入一个密码提示问题");
            NAHelps.Add("请明确,只有你本人才知道这个问题.");
            NAHelps.Add("");
        }
        if (sender == EdAnswer1)
        {
            NAHelps.Add("请输入上面问题的");
            NAHelps.Add("答案。");
        }
        if (sender == EdQuiz2)
        {
            NAHelps.Add("请输入一个密码提示问题");
            NAHelps.Add("请明确,只有你本人才知道这个问题.");
            NAHelps.Add("");
        }
        if (sender == EdAnswer2)
        {
            NAHelps.Add("请输入上面问题的");
            NAHelps.Add("答案。");
        }
        // @708-718：六个字段共用同一段「务必填写正确」的警告
        if (sender == EdYourName || sender == EdSSNo || sender == EdQuiz1 ||
            sender == EdQuiz2 || sender == EdAnswer1 || sender == EdAnswer2)
        {
            NAHelps.Add("你必须输入正确");
            NAHelps.Add("的信息。");
            NAHelps.Add("如果使用了错误信息,");
            NAHelps.Add("");
            NAHelps.Add("你将不能接受");
            NAHelps.Add("我们所有的服务。");
            NAHelps.Add("如果你提供了");
            NAHelps.Add("错误信息,你的帐户将被 ");
            NAHelps.Add("取消 。");
        }
        if (sender == EdPhone)
        {
            NAHelps.Add("请键入你的电话");
            NAHelps.Add("号码.");
        }
        if (sender == EdMobPhone)
            NAHelps.Add("请键入你的手机号码.");
        if (sender == EdEMail)
        {
            NAHelps.Add("请键入你的邮件地址。你的邮件将被");
            NAHelps.Add("用于访问我们的一些服务器，");
            NAHelps.Add("你能收到最近更新的一些");
            NAHelps.Add("信息。");
        }
    }

    /// <summary>新的帐户（台湾 FState.pas DNewAccount：背板 WProgUse.Images[63] 640×473 居中）
    /// 按钮 Ok=62@(160,417) / Cancel=52@(449,419) / Close=64@(587,33)，均相对背板。</summary>
    private void BuildNewAccountDlg()
    {
        WilFrame f = _prg.GetFrame(63);
        if (f.Width <= 0) return;
        DNewAccount.SetImgIndex(_prg, 63);
        DNewAccount.Left = (SCREENWIDTH - f.Width) / 2;
        DNewAccount.Top = (SCREENHEIGHT - f.Height) / 2;
        DNewAccount.Floating = true;
        DNewAccount.Movable = false;   // 用户要求：注册账号框固定不动
        DNewAccount.OnDirectPaint = PaintWindowBG;

        DNewAccountOk.SetImgIndex(_prg, 62);     DNewAccountOk.Left = 160; DNewAccountOk.Top = 417;
        DNewAccountOk.OnDirectPaint = PaintCreateChrButton;   // DFM: DccCloseDirectPaint@2470 @2470
        DNewAccountOk.OnButtonClick = (s, x, y) => NewAccountOk();

        DNewAccountCancel.SetImgIndex(_prg, 52);  DNewAccountCancel.Left = 449; DNewAccountCancel.Top = 419;
        DNewAccountCancel.OnDirectPaint = PaintCreateChrButton;   // DFM: DccCloseDirectPaint@2470
        DNewAccountCancel.OnButtonClick = (s, x, y) => NewAccountClose();

        DNewAccountClose.SetImgIndex(_prg, 64);   DNewAccountClose.Left = 587; DNewAccountClose.Top = 33;
        DNewAccountClose.OnDirectPaint = PaintCreateChrButton;    // DFM: DccCloseDirectPaint@2470
        DNewAccountClose.OnButtonClick = (s, x, y) => NewAccountClose();

        DNewAccount.AddChild(DNewAccountOk);
        DNewAccount.AddChild(DNewAccountCancel);
        DNewAccount.AddChild(DNewAccountClose);
        Log0($"[dlg] DNewAccount {DNewAccount.Left},{DNewAccount.Top} {DNewAccount.Width}x{DNewAccount.Height}" +
             $" Ok {DNewAccountOk.Left},{DNewAccountOk.Top} {DNewAccountOk.Width}x{DNewAccountOk.Height}" +
             $" parent={DNewAccountOk.DParent?.GetType().Name}");
    }

    /// <summary>修改密码（台湾 FState.pas DChgPw：背板 WProgUse.Images[50] 420×299 居中）
    /// 按钮 Ok=62@(182,253) / Cancel=52@(277,252)，相对背板。</summary>
    private void BuildChgPwDlg()
    {
        WilFrame f = _prg.GetFrame(50);
        if (f.Width <= 0) return;
        DChgPw.SetImgIndex(_prg, 50);
        DChgPw.Left = (SCREENWIDTH - f.Width) / 2;
        DChgPw.Top = (SCREENHEIGHT - f.Height) / 2;
        DChgPw.Floating = true;
        DChgPw.Movable = false;   // 用户要求：修改密码框固定不动
        DChgPw.OnDirectPaint = PaintWindowBG;

        DChgPwOk.SetImgIndex(_prg, 62);      DChgPwOk.Left = 182; DChgPwOk.Top = 253;
        DChgPwOk.OnDirectPaint = PaintNothing;      // DFM 绑 DPrevStateDirectPaint@2926：Myself=nil 恒 return
        DChgPwOk.OnButtonClick = (s, x, y) => ChgpwOk();

        DChgPwCancel.SetImgIndex(_prg, 52);  DChgPwCancel.Left = 277; DChgPwCancel.Top = 252;
        DChgPwCancel.OnDirectPaint = PaintNothing;  // 同上（台湾 DFM 绑 DPrevStateDirectPaint）
        DChgPwCancel.OnButtonClick = (s, x, y) => ChgpwCancel();

        DChgPw.AddChild(DChgPwOk);
        DChgPw.AddChild(DChgPwCancel);

        Log0($"[dlg] DChgPw {DChgPw.Left},{DChgPw.Top} {DChgPw.Width}x{DChgPw.Height}"
           + $" | EdId {EdChgId.Left},{EdChgId.Top} {EdChgId.Width}x{EdChgId.Height} en={EdChgId.Enabled} vis={EdChgId.Visible}"
           + $" | EdCur {EdChgCurrentPw.Left},{EdChgCurrentPw.Top}"
           + $" | EdNew {EdChgNewPw.Left},{EdChgNewPw.Top}"
           + $" | EdRep {EdChgRepeat.Left},{EdChgRepeat.Top}"
           + $" | Ok {DChgPwOk.SurfaceX(DChgPwOk.Left)},{DChgPwOk.SurfaceY(DChgPwOk.Top)} {DChgPwOk.Width}x{DChgPwOk.Height}"
           + $" | Cancel {DChgPwCancel.SurfaceX(DChgPwCancel.Left)},{DChgPwCancel.SurfaceY(DChgPwCancel.Top)}");
    }

    /// <summary>@967 NewAccountOk：校验字段 → 打包 TUserEntryInfo / TUserEntryAddInfo →
    /// CM_ADDNEWUSER → NewAccountClose（回登录框等 SM_NEWID_SUCCESS / SM_NEWID_FAIL）。</summary>
    private void NewAccountOk()
    {
        if (!CheckUserEntrys()) return;

        UserEntry ue = new UserEntry();
        UserEntryAdd ua = new UserEntryAdd();

        // @976-993：逐字段取值，账号统一转小写
        ue.LoginId = EdNewId.Text.ToLowerInvariant();
        ue.Password = EdNewPasswd.Text;
        ue.UserName = EdYourName.Text;
        ue.SSNo = "650101-1455111";      // @984：非韩文版的固定占位身份证
        ue.Quiz = EdQuiz1.Text;
        ue.Answer = EdAnswer1.Text.Trim();
        ue.Phone = EdPhone.Text;
        ue.EMail = EdEMail.Text.Trim();

        ua.Quiz2 = EdQuiz2.Text;
        ua.Answer2 = EdAnswer2.Text.Trim();
        ua.Birthday = EdBirthDay.Text;
        ua.MobilePhone = EdMobPhone.Text;

        // @996-999：留一份重填用的原值（账号与密码清空）
        _newIdRetryUE = ue.Clone();
        _newIdRetryUE.LoginId = string.Empty;
        _newIdRetryUE.Password = string.Empty;
        _newIdRetryAdd = ua.Clone();

        // @1000-1004：新建 → CM_ADDNEWUSER；更新资料模式 → CM_UPDATEUSER；然后模式复位并关窗
        if (!_boUpdateAccountMode)
        {
            Log0($"[Login] 提交新帐户 id={ue.LoginId} name={ue.UserName}（CM_ADDNEWUSER）");
            if (NetOn)
                Net.SendNewAccount(UserEntryPack.PackInfo(ue), UserEntryPack.PackAdd(ua), ue.LoginId);
            else
                Log0("[Login] 未连接服务器，注册请求未发出（等待 LoginGate 7000）");
        }
        else
        {
            Log0($"[Login] 提交资料更新 id={ue.LoginId} name={ue.UserName}（CM_UPDATEUSER）");
            if (NetOn)
                Net.SendUpdateAccount(UserEntryPack.PackInfo(ue), UserEntryPack.PackAdd(ua), ue.LoginId);
            else
                Log0("[Login] 未连接服务器，资料更新请求未发出");
        }
        _boUpdateAccountMode = false;      // @1005

        NewAccountClose();
    }

    /// <summary>@912-965 CheckUserEntrys：字段校验。失败时按台湾只做 Beep + 聚焦，不弹框。</summary>
    private bool CheckUserEntrys()
    {
        EdNewId.Text = EdNewId.Text.Trim();
        EdQuiz1.Text = EdQuiz1.Text.Trim();
        EdYourName.Text = EdYourName.Text.Trim();

        if (!NewIdCheckNewId()) return false;               // @918：账号长度 ≥3
        // @920-923：韩文版才查身份证，本版跳过
        if (!NewIdCheckBirthDay()) return false;            // @925：生日格式
        if (EdNewId.Text.Length < 3) { FocusEdit = EdNewId; return false; }        // @926-929
        if (EdNewPasswd.Text.Length < 3) { FocusEdit = EdNewPasswd; return false; } // @930-933
        if (EdNewPasswd.Text != EdConfirm.Text) { FocusEdit = EdConfirm; return false; } // @934-937
        if (EdQuiz1.Text.Length < 1) { FocusEdit = EdQuiz1; return false; }        // @938-941
        if (EdAnswer1.Text.Length < 1) { FocusEdit = EdAnswer1; return false; }    // @942-945
        if (EdQuiz2.Text.Length < 1) { FocusEdit = EdQuiz2; return false; }        // @946-949
        if (EdAnswer2.Text.Length < 1) { FocusEdit = EdAnswer2; return false; }    // @950-953
        if (EdYourName.Text.Length < 1) { FocusEdit = EdYourName; return false; }  // @954-957
        return true;
    }

    /// <summary>@501-511 NewIdCheckNewId：账号不足 3 位 → Beep + 聚焦。</summary>
    private bool NewIdCheckNewId()
    {
        EdNewId.Text = EdNewId.Text.Trim();
        if (EdNewId.Text.Length < 3)
        {
            Beep();
            FocusEdit = EdNewId;
            return false;
        }
        return true;
    }

    /// <summary>@541-564 NewIdCheckBirthDay：生日必须是 yyyy/mm/dd 且年份 1891-2101、月 1-12、日 1-31。</summary>
    private bool NewIdCheckBirthDay()
    {
        string[] p = EdBirthDay.Text.Split('/');
        int ayear = p.Length > 0 ? ToInt(p[0]) : 0;
        int amon = p.Length > 1 ? ToInt(p[1]) : 0;
        int aday = p.Length > 2 ? ToInt(p[2]) : 0;

        bool ok = true;
        if (ayear <= 1890 || ayear > 2101) ok = false;
        if (amon <= 0 || amon > 12) ok = false;
        if (aday <= 0 || aday > 31) ok = false;

        if (!ok)
        {
            Beep();
            FocusEdit = EdBirthDay;
            return false;
        }
        return true;
    }

    private static int ToInt(string s)
    {
        int v = 0;
        int.TryParse((s ?? string.Empty).Trim(), out v);
        return v;
    }

    /// <summary>台湾 Str_ToInt / Beep 的本地等价。Beep 无控制台时静默失败，不影响流程。</summary>
    private static void Beep()
    {
        try { Console.Beep(); } catch { }
    }

    /// <summary>@872-888 NewIdRetry(boupdate)：切到 lsNewidRetry 并把上次填的资料回填。
    /// 注意台湾是先 ChangeLoginState（会清空所有输入框）再逐字段赋值。</summary>
    public void NewIdRetry(bool boupdate)
    {
        _boUpdateAccountMode = boupdate;
        ChangeLoginState(LSt.lsNewidRetry);

        EdNewId.Text = _newIdRetryUE.LoginId;
        EdNewPasswd.Text = _newIdRetryUE.Password;
        EdYourName.Text = _newIdRetryUE.UserName;
        EdSSNo.Text = _newIdRetryUE.SSNo;
        EdQuiz1.Text = _newIdRetryUE.Quiz;
        EdAnswer1.Text = _newIdRetryUE.Answer;
        EdPhone.Text = _newIdRetryUE.Phone;
        EdEMail.Text = _newIdRetryUE.EMail;

        EdQuiz2.Text = _newIdRetryAdd.Quiz2;
        EdAnswer2.Text = _newIdRetryAdd.Answer2;
        EdMobPhone.Text = _newIdRetryAdd.MobilePhone;
        EdBirthDay.Text = _newIdRetryAdd.Birthday;
    }

    /// <summary>@1010-1014 NewAccountClose：非「更新资料」模式才回登录框。</summary>
    private void NewAccountClose()
    {
        if (!_boUpdateAccountMode) ChangeLoginState(LSt.lsLogin);
    }

    /// <summary>@1016-1030 ChgpwOk：两次新密码一致 → CM_CHANGEPASSWORD → ChgpwCancel 回登录框；
    /// 不一致 → DMessageDlg('密码确认不正确。') + EdChgNewPw.SetFocus。</summary>
    private void ChgpwOk()
    {
        if (EdChgNewPw.Text != EdChgRepeat.Text)          // @1025
        {
            ShowMessage("密码确认不正确。");               // @1027
            FocusEdit = EdChgNewPw;                        // @1028 EdChgNewPw.SetFocus
            return;
        }
        Log0($"[Login] 修改密码提交 id={EdChgId.Text}（CM_CHANGEPASSWORD）");
        if (NetOn)
            Net.SendChgPw(EdChgId.Text, EdChgCurrentPw.Text, EdChgNewPw.Text);   // @1023 SendChgPw
        else
            Log0("[Login] 未连接服务器，改密请求未发出");
        ChgpwCancel();                                     // @1024
    }

    /// <summary>@890-895 UpdateAccountInfos(ue)：收到 SM_NEEDUPDATE_ACCOUNT 时服务端回的账号资料，
    /// 存副本 → 清空补充资料 → 进「更新资料」模式并回填，标题改成提示语。</summary>
    public void UpdateAccountInfos(UserEntry ue)
    {
        _newIdRetryUE = ue.Clone();                        // @891
        _newIdRetryAdd = new UserEntryAdd();               // @892 FillChar(...#0)
        _boUpdateAccountMode = true;                       // @893
        NewIdRetry(true);                                  // @894
        NewAccountTitle = "请填写好帐户信息中所有必填的内容。";   // @895
        Log0($"[Login] SM_NEEDUPDATE_ACCOUNT → 进入资料更新模式 id={ue.LoginId}");
    }

    /// <summary>@1032 ChgpwCancel</summary>
    private void ChgpwCancel() => ChangeLoginState(LSt.lsLogin);

    // ================================================================
    //  角色场景（台湾 TSelectChrScene：IntroScn.pas@1040-1466）
    // ================================================================

    private const int SELECTEDFRAME = 16;   // @12
    private const int FREEZEFRAME = 13;     // @13
    private const int EFFECTFRAME = 14;     // @14

    /// <summary>@1043 `ChrArr: TSelChar`（两槽，每槽一个角色）</summary>
    public class SelChar
    {
        public bool Valid;
        public string Name = "";
        public int Job, Hair, Level, Sex;
        public bool Selected;      // 当前选中
        public bool Freezing;      // 正在冻结（@1385 倔绊 乐绰 吝）
        public bool Unfreezing;    // 正在解冻（@1358 踌绊 乐绰 吝）
        public bool FreezeState;   // 已冻结（停在冻结完成帧）
        public int AniIndex;
        public int EffIndex;
        public int DarkLevel;      // 解冻后由 30 渐降到 0（@1429-1433）
        public long StartTime, MoreTime, StartEffTime;
    }

    public SelChar[] ChrArr = new SelChar[2]
    {
        new SelChar { FreezeState = true },   // @1044
        new SelChar { FreezeState = true }    // @1045
    };
    private int NewIndex;                 // @1046
    public bool CreateChrMode;            // @1042

    public UiButton DSelChrSelect1 = new UiButton();    public UiButton DSelChrSelect2 = new UiButton();
    public UiButton DSelChrStart = new UiButton();
    public UiButton DSelChrNewChr = new UiButton();
    public UiButton DSelChrErase = new UiButton();
    public UiButton DSelChrCredits = new UiButton();
    public UiButton DSelChrExit = new UiButton();

    // ---- 创建角色子窗（台湾 @1213-1229：DCreateChr 帧 73 + 图标 74/75/76/77/78/79/80 + 62/64）----
    public UiWindow DCreateChr = new UiWindow();
    public UiButton DccWarrior = new UiButton();
    public UiButton DccWizzard = new UiButton();
    public UiButton DccMonk = new UiButton();
    public UiButton DccMale = new UiButton();
    public UiButton DccFemale = new UiButton();
    public UiButton DccLeftHair = new UiButton();
    public UiButton DccRightHair = new UiButton();
    public UiButton DccOk = new UiButton();
    public UiButton DccClose = new UiButton();
    public UiEdit EdChrName = new() { Left = 0, Top = 0, Width = 137, Height = 16, MaxLength = 14, Tag = 13, Visible = false };

    /// <summary>台湾 FState.pas DSelectChr：全屏 (0,0,800,600)，按钮帧 66/67/68/69/70/71/72，台湾坐标</summary>
    private void BuildSelectChr()
    {
        DSelectChr.Left = BX; DSelectChr.Top = BY;
        DSelectChr.Width = SCREENWIDTH; DSelectChr.Height = SCREENHEIGHT;
        DSelectChr.Floating = true;

        DSelChrSelect1.SetImgIndex(_prg, 66); DSelChrSelect1.Left = 134; DSelChrSelect1.Top = 454;
        DSelChrSelect1.OnDirectPaint = PaintSelectChrButton;
        DSelChrSelect1.OnButtonClick = (s, x, y) => SelChrSelectClick(0);

        DSelChrSelect2.SetImgIndex(_prg, 66); DSelChrSelect2.Left = 685; DSelChrSelect2.Top = 454;
        DSelChrSelect2.OnDirectPaint = PaintSelectChrButton;
        DSelChrSelect2.OnButtonClick = (s, x, y) => SelChrSelectClick(1);

        DSelChrStart.SetImgIndex(_prg, 68);   DSelChrStart.Left = 376; DSelChrStart.Top = 458;
        DSelChrStart.OnDirectPaint = PaintSelectChrButton;
        DSelChrStart.OnButtonClick = (s, x, y) => SelChrStartClick();

        DSelChrNewChr.SetImgIndex(_prg, 70);  DSelChrNewChr.Left = 340; DSelChrNewChr.Top = 486;
        DSelChrNewChr.OnDirectPaint = PaintSelectChrButton;
        DSelChrNewChr.OnButtonClick = (s, x, y) => SelChrNewChrClick();

        DSelChrErase.SetImgIndex(_prg, 69);   DSelChrErase.Left = 340; DSelChrErase.Top = 507;
        DSelChrErase.OnDirectPaint = PaintSelectChrButton;
        DSelChrErase.OnButtonClick = (s, x, y) => SelChrEraseClick();

        DSelChrCredits.SetImgIndex(_prg, 71); DSelChrCredits.Left = 340; DSelChrCredits.Top = 528;
        DSelChrCredits.OnDirectPaint = PaintSelectChrButton;
        DSelChrCredits.OnButtonClick = (s, x, y) => Log0("[Login] 制作群（台湾 @1167 空实现）");

        DSelChrExit.SetImgIndex(_prg, 72);    DSelChrExit.Left = 377; DSelChrExit.Top = 552;
        DSelChrExit.OnDirectPaint = PaintSelectChrButton;
        DSelChrExit.OnButtonClick = (s, x, y) => OnExitGame?.Invoke();

        DSelectChr.AddChild(DSelChrSelect1);
        DSelectChr.AddChild(DSelChrSelect2);
        DSelectChr.AddChild(DSelChrStart);
        DSelectChr.AddChild(DSelChrNewChr);
        DSelectChr.AddChild(DSelChrErase);
        DSelectChr.AddChild(DSelChrCredits);
        DSelectChr.AddChild(DSelChrExit);

        // ---- 创建角色子窗（台湾 @1213-1229）----
        DCreateChr.SetImgIndex(_prg, 73);                                  // @1216 300x417
        DCreateChr.Left = (SCREENWIDTH - DCreateChr.Width) / 2;            // @1217
        DCreateChr.Top = (SCREENHEIGHT - DCreateChr.Height) / 2;           // @1218
        DCreateChr.Floating = true;

        DccWarrior.SetImgIndex(_prg, 74);   DccWarrior.Left = 48;  DccWarrior.Top = 157;  // @1220/1230
        DccWizzard.SetImgIndex(_prg, 75);   DccWizzard.Left = 93;  DccWizzard.Top = 157;  // @1221/1232
        DccMonk.SetImgIndex(_prg, 76);      DccMonk.Left = 138;    DccMonk.Top = 157;      // @1222/1234
        DccMale.SetImgIndex(_prg, 77);      DccMale.Left = 93;     DccMale.Top = 231;      // @1224/1238
        DccFemale.SetImgIndex(_prg, 78);    DccFemale.Left = 138;  DccFemale.Top = 231;    // @1225/1240
        DccLeftHair.SetImgIndex(_prg, 79);  DccLeftHair.Left = 76; DccLeftHair.Top = 308;  // @1226/1242
        DccRightHair.SetImgIndex(_prg, 80); DccRightHair.Left = 170; DccRightHair.Top = 308;// @1227/1244
        DccOk.SetImgIndex(_prg, 62);        DccOk.Left = 103;       DccOk.Top = 360;       // @1228/1253 台湾版
        DccClose.SetImgIndex(_prg, 64);     DccClose.Left = 248;    DccClose.Top = 31;     // @1229/1246

        foreach (var b in new[] { DccWarrior, DccWizzard, DccMonk, DccMale, DccFemale, DccLeftHair, DccRightHair, DccOk, DccClose })
        {
            b.OnDirectPaint = PaintCreateChrButton;
            DCreateChr.AddChild(b);
        }
        DccWarrior.OnButtonClick = (s, x, y) => SelChrNewJob(0);   // @1283
        DccWizzard.OnButtonClick = (s, x, y) => SelChrNewJob(1);
        DccMonk.OnButtonClick    = (s, x, y) => SelChrNewJob(2);
        DccMale.OnButtonClick    = (s, x, y) => SelChrNewSex(0);   // @1291
        DccFemale.OnButtonClick  = (s, x, y) => SelChrNewSex(1);
        DccLeftHair.OnButtonClick  = (s, x, y) => Log0("[Login] 上一个发型（台湾 @1299 空实现）");
        DccRightHair.OnButtonClick = (s, x, y) => Log0("[Login] 下一个发型（台湾 @1303 空实现）");
        DccOk.OnButtonClick     = (s, x, y) => SelChrNewOk();      // @1261
        DccClose.OnButtonClick  = (s, x, y) => SelChrNewClose();   // @1249
        DCreateChr.SetVisible(false);
        // 用户要求：「新加入」子窗固定不动（台湾浮窗默认可拖，此处按需求锁死）
        DCreateChr.Movable = false;

        // 无网络层时造一条演示角色（台湾由 SM_QUERYCHR 回包逐条 AddChr@1187 填充）
        if (Net == null) AddChr("传奇GM", 0, 1, 35, 0);
        // @1043-1046：FillChar(ChrArr,0) 后只置 FreezeState，**不设 Selected**（首个角色需玩家点「选择」）
        ChrArr[0].FreezeState = true;
        ChrArr[1].FreezeState = true;
    }

    /// <summary>@1187 AddChr(uname, job, hair, level, sex)</summary>
    public void AddChr(string uname, int job, int hair, int level, int sex)
    {
        int n;
        if (!ChrArr[0].Valid) n = 0;
        else if (!ChrArr[1].Valid) n = 1;
        else return;
        ChrArr[n].Name = uname;
        ChrArr[n].Job = job;
        ChrArr[n].Hair = hair;
        ChrArr[n].Level = level;
        ChrArr[n].Sex = sex;
        ChrArr[n].Valid = true;
    }

    /// <summary>@5374 SelectChrScene.ClearChrs 的本地实现（两槽归零）</summary>
    public void ClearChrs()
    {
        for (int i = 0; i < 2; i++)
        {
            var c = ChrArr[i];
            c.Name = "";
            c.Job = 0;
            c.Hair = 0;
            c.Level = 0;
            c.Sex = 0;
            c.Valid = false;
            c.Selected = false;
            c.FreezeState = true;
            c.DarkLevel = 0;
            c.EffIndex = 0;
        }
    }

    private static int StrToInt(string s, int def)
    {
        if (string.IsNullOrEmpty(s)) return def;
        if (int.TryParse(s.Trim(), out int v)) return v;
        return def;
    }

    /// <summary>
    /// 台湾 ClMain.pas@5369-5404 ClientGetReceiveChrs(body) 的 1:1 直译。
    /// body 是 SM_QUERYCHR 下发的 6bit 编码串，解出后为
    /// <c>名字/职业/形象/等级/性别/...</c> 按 '/' 切，固定读 2 个槽。
    /// 名字首字符 '*' 表示"上一次选中的槽"。
    /// </summary>
    public void ReceiveChrs(string bodyEncoded)
    {
        ClearChrs();                                        // @5374
        string str = EdCode.DecodeStringData(bodyEncoded);      // @5375 角色名来自 DB（GBK），必须 936（原先 950 解出「荎倯厍厘」）
        for (int i = 0; i <= 1; i++)                        // @5376
        {
            string uname, sjob, shair, slevel, ssex;
            str = MirSocket.GetValidStr3(str, out uname, '/');   // @5377
            str = MirSocket.GetValidStr3(str, out sjob, '/');    // @5378
            str = MirSocket.GetValidStr3(str, out shair, '/');   // @5379
            str = MirSocket.GetValidStr3(str, out slevel, '/');  // @5380
            str = MirSocket.GetValidStr3(str, out ssex, '/');    // @5381

            int select = 0;                                       // @5382
            if (uname != "" && slevel != "" && ssex != "")        // @5383
            {
                if (uname[0] == '*')                              // @5384
                {
                    select = i;                                   // @5385
                    uname = uname.Substring(1);                   // @5386
                }
                AddChr(uname,
                       StrToInt(sjob, 0),
                       StrToInt(shair, 0),
                       StrToInt(slevel, 0),
                       StrToInt(ssex, 0));                        // @5388
            }

            // @5390-5402：select=0 → 槽0 解冻选中、槽1 冻结；否则相反
            if (select == 0)
            {
                ChrArr[0].FreezeState = false;
                ChrArr[0].Selected = true;
                ChrArr[1].FreezeState = true;
                ChrArr[1].Selected = false;
            }
            else
            {
                ChrArr[0].FreezeState = true;
                ChrArr[0].Selected = false;
                ChrArr[1].FreezeState = false;
                ChrArr[1].Selected = true;
            }
        }
        Log0($"[Login] 收到角色列表：{ChrArr[0].Name}/{ChrArr[1].Name}");
    }

    /// <summary>服务端 SM_SENDNOTICE 下发公告正文（台湾 ClientGetSendNotice@5979 按 #27 分段）。</summary>
    public void SetNoticeText(string text)
    {
        // @5985-5990：body := DecodeString(body);
        //   while TRUE do begin if body='' then break;
        //      body := GetValidStr3(body, data, [#27]); msgstr := msgstr + data + '\'; end;
        // 即“按 #27 切段、段间换行”。本地原先直接把整段 body 丢给绘制层自动折行，
        // 断行位置与台湾完全不同（服务端是用全角空格手工居中的，必须原样逐行输出）。
        string s = (text ?? "").Replace("\r", "");
        string[] seg = s.Split('\u001B');
        if (seg.Length > 1 && seg[seg.Length - 1].Length == 0)
            s = s.Substring(0, s.Length - 1).Replace('\u001B', '\n');
        else
            s = s.Replace('\u001B', '\n');
        _noticeText = s;
        _noticeTime = Environment.TickCount64;
        // 台湾 @5991-5992：DialogSize := 2 → DMessageDlg 立刻弹出，收到即显示，不等计时
        _noticeOpen = true;
        Log0("[Login] 公告框弹出（台湾 ClientGetSendNotice@5991 DialogSize=2）行数=" +
             (s.Length == 0 ? 0 : s.Split('\n').Length));
    }

    /// <summary>@1095 / @1111 SelChrSelect1Click / SelChrSelect2Click</summary>
    private void SelChrSelectClick(int n)
    {
        var c = ChrArr[n];
        if (c.Valid && !c.Selected)
        {
            c.Selected = true;
            ChrArr[1 - n].Selected = false;
            c.Unfreezing = true;
            c.AniIndex = 0;
            c.DarkLevel = 0;
            c.EffIndex = 0;
            c.StartTime = Environment.TickCount64;
            c.MoreTime = c.StartTime;
            c.StartEffTime = c.StartTime;
            OnPlaySound?.Invoke(SoundSystem.s_meltstone);         // @1107 / @1123 PlaySound(s_meltstone)
            Log0($"[Login] 选中角色槽 {n}：{c.Name}");
        }
    }

    private System.Action _exitGame;
    /// <summary>「退出」按钮回调（台湾 @1173 FrmMain.Close）</summary>
    public System.Action OnExitGame { get => _exitGame; set => _exitGame = value; }

    /// <summary>@1127 SelChrStartClick：选中角色 → 进游戏；否则提示</summary>
    private void SelChrStartClick()
    {
        string chrname = "";
        if (ChrArr[0].Valid && ChrArr[0].Selected) chrname = ChrArr[0].Name;
        if (ChrArr[1].Valid && ChrArr[1].Selected) chrname = ChrArr[1].Name;
        if (chrname != "")
        {
            Log0($"[Login] 开始游戏，角色={chrname}（台湾 @1139 SendSelChr）");
            // @1135-1138：两个慢淡出都没在跑时，发起大步长快淡出
            if (!_doFadeOut && !_doFadeIn)
            {
                _doFastFadeOut = true;
                _fadeIndex = 29;
            }

            if (NetOn)
            {
                // 台湾 @3093-3100 SendSelChr(chrname)：CM_SELCHR 头 + EncodeString(LoginId+'/'+chrname)
                // 之后等服务端 SM_STARTPLAY（@3978）→ ClientGetStartPlay（@5406）→ cnsPlay + SendRunLogin
                //   → ChangeScene(stLoginNotice)。
                Net.SendSelChr(chrname);
                return;
            }

            // 台湾 @3093-3100 SendSelChr 只发包；进游戏由 @3978 SM_STARTPLAY →
            // ClientGetStartPlay(@5406) → cnsPlay + SendRunLogin → ChangeScene(stLoginNotice) 驱动。
            // 本地原先在此直接 _goNotice = true，会让"服务端没开"也演出进游戏流程，已删除。
            Log0("[Login] 未连接服务器，「开始」被忽略");
        }
        else
            // @1141 FrmDlg.DMessageDlg('一开始你应该创建一个新角色。\如果你选择 < 创建角色>你就能建立一个新角色了。', [mbOk])
            ShowMessage("一开始你应该创建一个新角色。\n如果你选择 < 创建角色>你就能建立一个新角色了。");
    }

    /// <summary>
    /// 台湾 ClientGetStartPlay@5429-5435 的原顺序：
    ///   ConnectionStep := cnsPlay;  ClearBag;  ClearChatBoard;
    ///   DScreen.ChangeScene (stLoginNotice);   ← 立刻切场景（不等淡出跑完）
    ///   WaitAndPass (500);
    ///   SendRunLogin;                          ← 0.5 秒后才连游戏服并发包
    /// 本地原先反过来（先连服发 RunLogin、再等淡出跑完才切场景），且多了一个 800ms 停留，
    /// 所以「点开始到公告场景」比台湾慢。这里按原文重排。
    /// </summary>
    public void EnterNoticeScene(string addr, int port)
    {
        Log0("[Login] 服务端 SM_STARTPLAY → 进公告场景（cnsPlay）");
        _goNotice = false;                   // 不再走 UpdateGoNotice 的淡出等待
        _doFastFadeOut = false;              // 画面直接停在黑屏（stLoginNotice 本身就是全黑）
        DSelectChr.SetVisible(false);
        DCreateChr.SetVisible(false);
        SetScn(Scn.Notice);
        _noticeOpen = false;                 // 等 SM_SENDNOTICE（@5991 收到即弹）
        _noticeText = DefaultNoticeText();
        _noticeTime = Environment.TickCount64;
        Log0("[Login] 进入公告场景（stLoginNotice，台湾 DrawScrn.pas@132）");

        // @5434 WaitAndPass(500) → @5435 SendRunLogin
        _startPlayPending = true;
        _startPlayAddr = addr;
        _startPlayPort = port;
        _startPlayTime = Environment.TickCount64;
    }

    /// <summary>@5434-5435：切场景满 500ms 后才连游戏服发 RunLogin。</summary>
    private void TickStartPlay()
    {
        if (!_startPlayPending) return;
        if (Environment.TickCount64 - _startPlayTime < 500) return;
        _startPlayPending = false;
        Net?.SwitchToPlay(_startPlayAddr, _startPlayPort);   // @5435 SendRunLogin
        Log0($"[Login] WaitAndPass(500) 结束 → SendRunLogin {_startPlayAddr}:{_startPlayPort}");
    }

    /// <summary>@1144 SelChrNewChrClick</summary>
    private void SelChrNewChrClick()
    {
        if (!ChrArr[0].Valid || !ChrArr[1].Valid)
        {
            if (!ChrArr[0].Valid) MakeNewChar(0);   // @1147
            else MakeNewChar(1);                    // @1148
        }
        else
            // @1150 FrmDlg.DMessageDlg('你可以为每个单独的帐户创建两个角色。', [mbOk])
            ShowMessage("你可以为每个单独的帐户创建两个角色。");
    }

    /// <summary>@1153 SelChrEraseChrClick：先弹确认框，mrYes 才 SendDelChr。
    /// 台湾原文为 [mbYes,mbNo,mbCancel]；本机 Prguse 缺「是/否」按钮帧（361-364=确定、365-368=取消），
    /// 三按钮会画成两个同形「取消」，故按 mbYes/mbNo 两按钮（见 ShowMessageYesNo 注释），语义不变。</summary>
    private void SelChrEraseClick()
    {
        // @1157-1159：n 由「槽有效且处于选中态」决定，两个都不满足时停在 0
        int n = 0;
        if (ChrArr[0].Valid && ChrArr[0].Selected) n = 0;
        if (ChrArr[1].Valid && ChrArr[1].Selected) n = 1;
        var c = ChrArr[n];
        if (c.Valid && !c.FreezeState && c.Name != "")
        {
            string name = c.Name;
            // @1162-1163：删除确认框（原文三行），只有 mrYes 才真正发包
            ShowMessageYesNo(
                "\"" + name + "\" 删除的角色是不能被恢复的。\n"
              + "一段时间内，你将不能使用相同的角色名。\n"
              + "你真的想要删除角色吗？",
                r =>
                {
                    if (r != 2) { Log0("[Login] 删除角色已取消（mrNo）"); return; }
                    if (NetOn) { Net.SendDelChr(name); Log0($"[Login] 删除角色 {name}（CM_DELCHR）"); }
                    else Log0("[Login] 未连接服务器，删除请求未发出");
                });
        }
        else
            Log0("[Login] 当前没有可删除的角色（台湾 @1160 条件不满足即无动作）");
    }

    /// <summary>@1229 GetJobName</summary>
    public static string GetJobName(int job) => job switch
    {
        0 => "武士",
        1 => "魔法师",
        2 => "道士",
        _ => ""
    };

    /// <summary>@1307 TSelectChrScene.PlayScene（角色槽状态推进部分）</summary>
    private void UpdateSelectChrAnim()
    {
        long now = Environment.TickCount64;
        for (int n = 0; n <= 1; n++)
        {
            var c = ChrArr[n];
            if (!c.Valid) continue;

            if (c.Unfreezing)                       // @1358-1378
            {
                if (now - c.StartTime > 120) { c.StartTime = now; c.AniIndex++; }
                if (now - c.StartEffTime > 110) { c.StartEffTime = now; c.EffIndex++; }
                if (c.AniIndex > FREEZEFRAME - 1)
                {
                    c.Unfreezing = false;
                    c.FreezeState = false;
                    c.AniIndex = 0;
                }
            }
            else if (!c.Selected && !c.FreezeState && !c.Freezing)   // @1380-1384
            {
                c.Freezing = true;
                c.AniIndex = 0;
                c.StartTime = now;
            }

            if (c.Freezing)                          // @1385-1398
            {
                if (now - c.StartTime > 50) { c.StartTime = now; c.AniIndex++; }
                if (c.AniIndex > FREEZEFRAME - 1)
                {
                    c.Freezing = false;
                    c.FreezeState = true;
                    c.AniIndex = 0;
                }
            }

            if (!c.Unfreezing && !c.Freezing && !c.FreezeState && c.Selected)  // @1422-1434
            {
                if (now - c.StartTime > 300)
                {
                    c.StartTime = now;
                    c.AniIndex++;
                    if (c.AniIndex > SELECTEDFRAME - 1) c.AniIndex = 0;
                }
                if (now - c.MoreTime > 25)
                {
                    c.MoreTime = now;
                    if (c.DarkLevel > 0) c.DarkLevel--;
                }
            }
        }
    }

    /// <summary>角色槽位置常量（@1321-1357：六个 Job×Sex 组合）</summary>
    private static void SlotPos(int job, int sex, out int bx, out int by, out int fx, out int fy)
    {
        switch (job)
        {
            case 0:
                if (sex == 0) { bx = 71; by = 75 - 23; fx = bx; fy = by; }                 // @1324-1325
                else { bx = 65; by = 75 - 2 - 18; fx = bx - 28 + 28; fy = by - 16 + 16; } // @1327-1328
                break;
            case 1:
                if (sex == 0) { bx = 77; by = 75 - 29; fx = bx; fy = by; }                 // @1333-1334
                else { bx = 141 + 30; by = 85 + 14 - 2; fx = bx - 30; fy = by - 14; }     // @1336-1337
                break;
            default:
                if (sex == 0) { bx = 85; by = 75 - 12; fx = bx; fy = by; }                 // @1342-1343
                else { bx = 141 + 23; by = 85 + 20 - 2; fx = bx - 23; fy = by - 20; }     // @1345-1346
                break;
        }
    }
    private static Action<string> _logSink;
    /// <summary>@1202 MakeNewChar(index)：DCreateChr 背板帧 73 + 职业/性别/头发图标 + EdChrName</summary>
    private void MakeNewChar(int index)
    {
        CreateChrMode = true;
        NewIndex = index;
        if (index == 0) { DCreateChr.Left = 415; DCreateChr.Top = 15; }   // @1207-1208
        else            { DCreateChr.Left = 75;  DCreateChr.Top = 15; }   // @1210-1211
        DCreateChr.SetVisible(true);                                      // @1213
        ChrArr[NewIndex].Valid = true;                                    // @1214
        ChrArr[NewIndex].FreezeState = false;                             // @1215
        EdChrName.Left = DCreateChr.Left + 71;                            // @1216
        EdChrName.Top  = DCreateChr.Top + 107;                            // @1217
        EdChrName.Text = "";
        EdChrName.Tag = 13;
        EdChrName.Visible = true;                                         // @1218
        FocusEdit = EdChrName;                                            // @1219 SetFocus
        SelectChrSlot(NewIndex);                                          // @1220
        ChrArr[NewIndex].Name = "";                                       // @1221 FillChar(UserChr)
        ChrArr[NewIndex].Job = 0;
        ChrArr[NewIndex].Sex = 0;
        ChrArr[NewIndex].Level = 1;
        Log0($"[Login] 创建角色：槽 {NewIndex}");
    }

    /// <summary>@1239 SelectChr(index)：选中 + DarkLevel=30 后每 25ms 渐亮</summary>
    private void SelectChrSlot(int index)
    {
        ChrArr[index].Selected = true;
        ChrArr[index].DarkLevel = 30;
        ChrArr[index].StartTime = Environment.TickCount64;
        ChrArr[index].MoreTime = ChrArr[index].StartTime;
        ChrArr[index == 0 ? 1 : 0].Selected = false;
    }

    /// <summary>@1249 SelChrNewClose</summary>
    private void SelChrNewClose()
    {
        ChrArr[NewIndex].Valid = false;
        CreateChrMode = false;
        DCreateChr.SetVisible(false);
        EdChrName.Visible = false;
        if (NewIndex == 1) { ChrArr[0].Selected = true; ChrArr[0].FreezeState = false; }
        Log0("[Login] 关闭创建角色");
    }

    /// <summary>@1261 SelChrNewOk：名字非空 → SendNewChr(LoginId, chrname, shair, job, sex)</summary>
    private void SelChrNewOk()
    {
        string chrname = EdChrName.Text.Trim();
        if (chrname.Length == 0) return;
        ChrArr[NewIndex].Valid = false;
        CreateChrMode = false;
        DCreateChr.SetVisible(false);
        EdChrName.Visible = false;
        if (NewIndex == 1) { ChrArr[0].Selected = true; ChrArr[0].FreezeState = false; }
        int shair = 1 + _rnd.Next(5);                                     // @1276 忽略 ChrArr.Hair
        // @1279 FrmMain.SendNewChr(FrmMain.LoginId, chrname, shair, sjob, ssex)
        if (NetOn)
        {
            Net.SendNewChr(Net.LoginId, chrname, shair, ChrArr[NewIndex].Job, ChrArr[NewIndex].Sex);
            Log0($"[Login] 创建角色提交 name={chrname} hair={shair} job={ChrArr[NewIndex].Job} sex={ChrArr[NewIndex].Sex}（CM_NEWCHR）");
        }
        else
            Log0("[Login] 未连接服务器，创建角色请求未发出");
    }

    private readonly Random _rnd = new Random();

    /// <summary>@1283 SelChrNewJob</summary>
    private void SelChrNewJob(int job)
    {
        Log0($"[Login] 点击职业 {job}（当前 {ChrArr[NewIndex].Job}）");
        if (job >= 0 && job <= 2 && ChrArr[NewIndex].Job != job)
        {
            ChrArr[NewIndex].Job = job;
            SelectChrSlot(NewIndex);
        }
    }

    /// <summary>@1291 SelChrNewSex</summary>
    private void SelChrNewSex(int sex)
    {
        Log0($"[Login] 点击性别 {sex}（当前 {ChrArr[NewIndex].Sex}）");
        if (ChrArr[NewIndex].Sex != sex)
        {
            ChrArr[NewIndex].Sex = sex;
            SelectChrSlot(NewIndex);
        }
    }

    /// <summary>接入外层日志（Game1.Log）</summary>
    public static void SetLogSink(Action<string> sink) => _logSink = sink;
    private static void Log0(string s) { _logSink?.Invoke(s); }

    private IEnumerable<UiEdit> AllEdits()
    {
        yield return EdId;
        yield return EdPasswd;
        yield return EdNewId;
        yield return EdNewPasswd;
        yield return EdConfirm;
        yield return EdYourName;
        yield return EdSSNo;
        yield return EdBirthDay;
        yield return EdQuiz1;
        yield return EdAnswer1;
        yield return EdQuiz2;
        yield return EdAnswer2;
        yield return EdPhone;
        yield return EdMobPhone;
        yield return EdEMail;
        yield return EdChgId;
        yield return EdChgCurrentPw;
        yield return EdChgNewPw;
        yield return EdChgRepeat;
        yield return EdChrName;
    }
}
