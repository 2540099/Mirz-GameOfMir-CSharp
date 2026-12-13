using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace MirClient;

public partial class Game1 : Game
{
    // 素材基准目录 = exe 所在目录��?
    //   台湾 ClMain.dfm ��?45 ��?wil 全是相对路径 `Data\Tiles.wil` / `Data\Prguse.wil` ...��?
    //   Wil.pas@164 `if FileExists(FFileName)` 直接打开，不拼任��?base 目录��?
    //   @205 `idxfile := ExtractFilePath(FFileName) + ExtractFileNameOnly(FFileName) + '.WIX'`
    //   —��?.WIX ��?wil 同目录同名推导，同样不拼 base��?
    //   即台湾依赖的只有「程序当前目��?= 客户端根」这一件事，源码里没有任何盘符��?
    // 本地取同一语义：BaseDir ��?AppContext.BaseDirectory（始��?= exe 所在目录，
    // ��?Environment.CurrentDirectory 更稳，后者会随启动方式变化）��?
    // 因此��?MirClient.exe 及其依赖放进客户端根（F:\BaiduNetdiskDownload\传奇私服1.76客户）即可运行��?
    private static readonly string BaseDir = AppContext.BaseDirectory;
    private static readonly string AssetDir = Path.Combine(BaseDir, "Data");
    private static readonly string MapDir = Path.Combine(BaseDir, "Map");
    // 窗口尺寸：由启动窗的分辨率选择决定，默认 800x600（台湾基准）。
    // 必须是「静态可变」：Program 在 new Game1() 之前写入，而 PreferredBackBufferWidth/Height
    // 在构造函数里读，之后 _sceneRT/_fog/_fogTex 等按尺寸分配。
    // 台湾 PlayScn.pas 的 SCREENWIDTH / MAPSURFACEHEIGHT 都是常量、固定 800x600，
    // 支持多分辨率属于本地新增功能，不是对齐项。
    private static int ScreenW = 800;
    private static int ScreenH = 600;

    /// <summary>启动窗选定分辨率后、构造 Game1 之前调用。下限 800x600。</summary>
    public static void SetResolution(int w, int h)
    {
        ScreenW = Math.Max(800, w);
        ScreenH = Math.Max(600, h);
    }

    public static int GetScreenW() => ScreenW;
    public static int GetScreenH() => ScreenH;

    // 中文窗口标题：MonoGame ��?SDL_SetWindowTitle ��?ANSI 转换导致中文乱码��?
    // 直接 P/Invoke SDL2 并传 UTF-8 字节，SDL ��?UTF-8 解析即正常显��?
    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_SetWindowTitle(IntPtr window, byte[] title);

    private GraphicsDeviceManager _graphics;
    private SpriteBatch _spriteBatch;

    /// <summary>Screen 混合（src + (1-src)*dst），对照台湾 cliUtil.pas Color256Anti 查表混合��?
    /// 用于 blend 光效：黑色像��?背景（无黑边）、亮像素发光</summary>
    internal static readonly BlendState BlendScreen = new BlendState
    {
        ColorBlendFunction = BlendFunction.Add,
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.InverseSourceColor,
        AlphaBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.One,
        AlphaDestinationBlend = Blend.InverseSourceAlpha,
    };

    // WIL 素材��?
    private WilLibrary _tiles;    // 地面瓦片��?6×64，每格独立）
    private WilLibrary _smTiles;  // 小块地砖��?8×32��?
    private WilLibrary[] _objects; // 前景：Objects.wil + Objects2~7.wil（Area 0-6 选库��?
    private MapFile _map;
    private WilLibrary _hum;    // 人物素材 Hum.wil��?0800 ��?= 18 套衣��?× 600��?
    private WilLibrary _weapon; // 武器素材 Weapon.wil��?0856 ��?��?68 ��?× 600��?
    private WilLibrary _hair;   // 头发素材 Hair.wil��?600 ��?= 6 ��?× 600，台��?WHairImg��?
    private WilLibrary _npc;    // NPC 素材 npc.wil（台��?ClMain.pas@115 WNpcImg，TNpcActor.LoadSurface@2483��?
    private WilLibrary[] _mons; // 怪物素材 Mon1..Mon21.wil（台��?ClMain.dfm WMonImg..WMon21Img，GetMonImg@731 ��?appr div 10 选库��?
    private WilLibrary _dnItems; // 地面物品图库 DnItems.wil（台��?ClMain.dfm WDnItem ��?Data\DnItems.wil，PlayScn.pas@1074��?
    // ---------- 魔法特效（台湾 magiceff.pas：TMagicEff + WMagic / WMagic2）----------
    // SM_SPELL / SM_MAGICFIRE 的 effectnum 只是「魔法编号」，真正帧基址要查 GetEffectBase 的
    // EffectBase 表（magiceff.pas@30-67），少数编号（8/27/33/34/35）走 Magic2.wil。
    private WilLibrary _magic;   // Magic.wil  = 台湾 FrmMain.WMagic
    private WilLibrary _magic2;  // Magic2.wil = 台湾 FrmMain.WMagic2
    private WilLibrary _effect;     // Effect.wil = 台湾 FrmMain.WEffectImg（挖掘碎石 TMapEffect 用）
    private readonly List<MagicEff> _magicEffs = new();
    /// <summary>台湾 `TMapEffect`（magiceff.pas@172）单独活在 `EffectList` 里，用 `Effect.wil`。
    /// 当前唯一来源是挖矿 / 割肉的碎石动画（`Actor.pas@2806`），与魔法特效是两套图。</summary>
    private readonly List<MapEff> _mapEffs = new();
    /// <summary>特效延迟触发（台湾 Actor.pas@2938：消息只是填 CurMagic，真建特效要等施法动作播到 SpellFrame-1）</summary>
    private const int MAGIC_FIRE_DELAY_MS = 600;
    private WilLibrary _progUse;  // 界面图集 Prguse.wil  = 台湾 WProgUse��?10 帧）
    private WilLibrary _progUse2; // 界面图集 Prguse2.wil = 台湾 WProgUse2��?4 帧：血��?进度��?
    private UiPanel _ui;          // 操作界面（台��?FState.dfm 布局 + FState.pas DirectPaint��?
    private PlayerStats _me = new PlayerStats(); // 角色属性（台湾 Myself.Abil，协议层未接入前用演示值）
    private int _weaponIdx;     // 武器外观编号（台��?WEAPONfeature��?=2 才绘制）
    private int _hairIdx;       // 发型号（台湾 HAIRfeature��? = 光头；Hair.wil 3600/600/2 = 3 ��?0..2��?
    private int _dressIdx;      // 衣服套号（台��?DRESSfeature，Hum.wil 10800/600 = 18 ��?0..17��?
    private HumPlayer _player;  // 玩家角色（台��?THumActor 站立/行走，WASD 控制，相机跟随）

    // ---------- 登录链（台湾 IntroScn.pas：TLoginScene / TSelectChrScene / TLoginNotice��?---------
    private WilLibrary _chrSel;    // 角色选择素材 ChrSel.wil = 台湾 ClMain.pas@117 WChrSel
    private LoginScene _login;     // 登录 ��?开��?��?角色 ��?公告 场景��?
    private bool _inGame;          // false = 停在登录链上，不进游戏更��?绘制

    // 小退（台��?ClMain.pas@1511-1522 AppLogout ��?CmdTimer ��?tcSoftClose / tcReSelConnect��?
    // 原文��?*两段 1 ��?*的定时器链，不是同步做完��?
    //   @1514 ��?CM_SOFTCLOSE ��?@1519 tcSoftClose��? 秒后 CSocket.Socket.Close
    //   ��?CSocketDisconnect @2961-2963：SoftClosed ��?再挂 tcReSelConnect
    //   ��?@2760-2780 tcReSelConnect��? 秒后 ChangeScene(stSelectChr) + 重连 SelChrAddr/Port
    // 服务端要时间把角色下线存档，本地原先同步立刻重连查角色，服务端不��?SM_QUERYCHR ��?卡住��?
    private int _softCloseStage;   // 0 ��?/ 1 ��?tcSoftClose / 2 ��?tcReSelConnect
    private long _softCloseAt;
    private long _softCloseT0;     // 点下小退那一刻（相对毫秒日志用，定位「哪一段慢」）


    // 中文渲染（FontStashSharp��?
    private FontSystem _fontSystem;
    private SpriteFontBase _font;      // FontStashSharp（保留作对照/兜底��?
    private GdiFont _gdi;              // GDI 12px 宋体点阵��?:1 台湾，主用）
    private GdiFont _gdi8;             // GDI 11px（Font.Size=8）点阵，状态窗物品提示三行专用
    private System.Threading.Tasks.Task<GdiFontData> _font8Task;  // 8pt 后台光栅化（就绪后上传）
    private double _dayTickMs = -1;   // 昼夜小时表的节流点（台湾 ProcessEtc 每小时重算一次）
    private bool _dayManual = false;          // 验收专用：Ctrl+D 手动锁定四态，Ctrl+Shift+D 解除（台湾无此机制）
    // 字形图集磁盘缓存目录（与 exe 同级，可直接写）��?1px 光栅��?3.7~5.8s��?
    // 12px 0.75s，缓存命中的读回��?100ms 量级（GdiFont.RasterizeCached��?
    private static readonly string _cacheDir = System.IO.Path.Combine(AppContext.BaseDirectory, "cache");

    // VCL 双击判定（台��?DXDraw1Click / DblClick ��?VCL 内部计时，MonoGame 没有��?
    private int _lastClickTick, _lastClickX, _lastClickY;

    // 相机（屏幕左上角对应的地图像素坐标），初始在地图中央（比奇城��?
    // 台湾 PlayScn.pas 推出的格左上基准��?(366,160)、格中心 (390,176)��?
    //   @931 defx := -UNITX*2 - ShiftX + AAX + 14 = -66；@932 defy := -UNITY*2 - ShiftY = -64
    //   @1584 ��?9 ��?9*48-66 = 366；@1585 ��?7 ��?7*32-64 = 160
    // 但台湾地图区��?MAPSURFACEHEIGHT=445，人物落��?176/445 ��?40%；本地画��?600、可见区更高��?
    // 沿用 176 会明显偏上，故纵向改用上下居��?ScreenH/2 = 300（观感项，与台湾等比位置不同）��?
    // 横向保持 390（ClMain.pas @2087 GetFlyDirection(390,...) 也印证此基准）��?
    // 角色锚点：台湾 800x600 下实测 (390,176)。
    // 横向：390 = ScreenW / 2 - 10（角色略偏左，右侧留视野）。
    // 纵向：按「底栏以上可视区」的百分比，而不是整屏百分比。
    //   台湾底栏顶 btop=349（=600-251），人物 176 → 176/349 = 50.4%，
    //   也就是人物恒落在「可视区」的半高位置。整屏百分比的基准含了 251 高的底栏，
    //   底栏高度固定、屏幕越高底栏占比越小，所以整屏百分比会让高分辨率下人物越来越贴顶。
    //   用可视区百分比则任何分辨率下构图都一致：800x600 得 176（与台湾逐像素相同）。
    // 必须是「静态属性」而不是常量：属性在字段初始化器里可直接被 _camX/_camY 读到。
    private static int AnchorX => ScreenW / 2 - 10;
    private static int AnchorY => (ScreenH - 251) * 176 / 349;   // 可视区 50.4% 处
    /// <summary>台湾 PlayScn.pas@15 LONGHEIGHT_IMAGE=35：大物件层向下多扫的行数。</summary>
    private const int LongHeightImage = 35;   // ��?300 上移一格（UNITY=32��?
    private float _camX = 330 * MapFile.UnitX - AnchorX;
    private float _camY = 330 * MapFile.UnitY - AnchorY;
    private int _frameNo;
    private int _aniCount; // 全局动画计数（台��?MainAniCount），用于 blend 物件动画帧推��?
    private int _darkLevel = -1; // 光照等级手动覆盖（G ��?0..4��?*-1 = 未覆��?��?由昼��?UiGlobal.DarkLevel 驱动**��?
                                 // 台湾 cliUtil.pas DarkLevel 由服务端 SM_DAYCHANGING ��?msg.Tag 下发��?/1/2），
                                 // 本地��?UpdateDayTime 复刻同一编码写入 UiGlobal.DarkLevel，见 EffectiveDarkLevel��?
    private byte[][] _ligData; // 光源光晕图亮度数据（台湾 LoadFog：lig0a~f.dat��?B ��?+ w*h ��?0-30��?
    private int[] _ligW, _ligH; // 光晕图尺��?
    private RenderTarget2D _sceneRT; // 场景缓冲（光照后处理用）
    private WilLibrary _prguse2;     // 血条素材（台湾 ClMain.pas @146 WProgUse2 ��?Prguse2.wil��?
                                     // DrawScrn.pas @17-18 HEALTHBAR_BLACK=0 / HEALTHBAR_RED=1��?
    private bool _boSelectMyself;    // 台湾 BoSelectMyself（DrawScrn.pas @319 选中自己才画名字��?
    private bool _hbLogged;          // 血条参数只打一次日��?
    /// <summary>诊断开关：远端说语气泡链路打点（[Say] 日志）。定位完成后置 false 或删除。</summary>
    private bool _sayDbgOn = true;
    private bool _lightTest = false;         // L 键光源测试（人物周围 ±3 格人��?light=5，调试用��?
    /// <summary>雨效总开关（本地增补，非台湾 1:1）。本次改为使用实拍雨丝素材图��?/summary>
    private const bool RAIN_ENABLED = true;
    /// <summary>雨点素材图（1920×1080 黑底��?灰雨点，96.6% 像素 ��?0，最��?130��?/summary>
    private const string RAIN_PHOTO_PATH = @"E:\台湾小火炬\GameOfMir_C#\Client\临时素材\d13ea91b3fee4bfcbec3301b94bfc12b-00002.jpg";
    private bool _rainOn = false;            // N 键雨效（本地增补，台湾客户端��?Rain/Weather/Snow��?
    private Texture2D[] _rainTexs;   // 三层雨纹理（��?��?近，��?BuildRainTextures）—��?程序化旧版，保留
    private Texture2D _rainPhoto;    // 实拍雨丝素材转换后的纹理
    private Texture2D _hbBlack, _hbRed; // 血条两帧（��?Prguse2 ��?0/1 像素自建��?
    private byte[] _fog; // FogScreen 亮度图（800x600，��?0-20��?
    private Texture2D _fogTex; // 雾屏遮罩纹理（GPU 乘法混合用，避免 CPU 回读��?
    private Color[] _fogPx; // 遮罩像素缓冲
    // ---- 台湾 PlayScn.pas@1246-1247 `if Myself.Death then DrawEffect (0,0,W,H,ObjSurface,ceGrayScale)`：
    //   cliUtil.pas@1113-1183 的 DrawEffect 对 8bit 调色板逐字节查 GrayScaleLevel 表；
    //   @266-286 建表的算法是 `n := (pal.rgbRed + pal.rgbGreen + pal.rgbBlue) div 3`，
    //   三个通道都置成 n，再映射到调色板里最接近的那个索引。
    //   32bit RGBA 没有调色板可映射，直接 (R+G+B)/3 就是这个算法的精确形式。
    private Texture2D _grayTex; // 死亡时的灰度场景纹理
    private Color[] _grayBuf;   // 从 _sceneRT 读回的缓冲
    private BlendState _multiplyBlend; // dst = dst * src（台��?DrawFog 查表变暗的硬件等价）
    private Texture2D _pixel;

    // 地图切换（对应台��?SM_CHANGEMAP ��?Map.LoadMap）：PageUp/PageDown 循环主城地图
    // （原 F1/F2：台��?@1801-1809 ��?F1..F8 是施法键，本地已把切图改��?PageUp/PageDown，避免占用施法键��?
    private static readonly string[] _mapList = { "0", "1", "2", "3", "4", "5", "11", "12" };
    private int _mapIdx;
    private KeyboardState _prevKs;
    private MouseState _prevMouse;
    private bool _uiHeld;   // 台湾 MouseCaptureControl != nil 的等价状态：按下被控件吞掉后保持到松开
    private int _lastMouseX, _lastMouseY;
    private double _mouseDownAt = -100000;          // 台湾 mousedowntime（DXDraw1MouseDown@2400��?
    // ---- 施法全局（台��?ClMain.pas @190 ActionKey / @471-475 / @506-507 节流字段��?---
    private int _actionKey;              // @190 ActionKey: word —��?F1..F8 按下时暂存（ProcessKeyMessages @1608-1620 消费��?
    private double _latestSpellTime;     // @471 LatestSpellTime
    private double _latestFireHitTime = 0;   // @472（@3800 烈火剑法命中时赋值；本地无命中链路，只读用于 26 号冷却）
    private double _latestRushRushTime = 0;  // @473（@4218 野蛮冲撞命中时赋值；本地无命中链路，只读用于 27 号冷却）
    private double _latestMagicTime;     // @475 LatestMagicTime
    private int _magicDelayTime;         // @506 MagicDelayTime（@1805 节流��?/ @2106 = 200 + DelayTime��?
    // 悬停提示��?:1 台湾 DrawScrn.pas @195-220 ShowHint / @222-225 ClearHint / @417-444 DrawHint��?
    //   HintList:   ��?'\' 拆分的多行提示文��?
    //   HintX/HintY: 提示锚点（按钮提��?鼠标在控件内的屏幕位置；DrawHint 里超右边界会回夹��?
    //   HintColor:  台湾各按钮一��?clYellow；物品名提示 clWhite
    private readonly List<string> _hintLines = new();
    private int _hintX, _hintY;
    private Color _hintColor = new Color(255, 255, 0);
    private double _hintLogAt = -1000;   // 诊断（问题①提示不显示）：ShowHint 日志节流时间��?
    // 地图切换面板（本地调��?UI：对应台��?SM_CHANGEMAP→LoadMap 的可视化选图；Tab 开关）
    private bool _mapPanelOpen;
    private string[] _mapInfoLines; // 面板行文��?"0.map  700x700  Legend of mir"（打开时刷新）
    private const int MapPanelX = 200, MapPanelY = 150, MapPanelW = 420, MapPanelRowH = 22, MapPanelHeader = 34;

    // 控制��?UI��?:1 台湾：EdChat 输入��?+ ChatStrs 聊天��?+ SysMsg 系统消息��?
    private bool _chatOpen;                         // 输入框打开（台湾 EdChat.Visible）
    private string _chatBuf = "";                   // 输入文本（台湾 EdChat.Text）
    private bool _chatPw;                           // @password 密码掩码（台湾 EdChat.PasswordChar='*'）
    private int _chatFocusTick;                     // 聊天框焦点自愈的节拍（ms）
    private readonly ChatOverlay _chat = new ChatOverlay();   // 真 Windows 单行文本框（框建不起来时回退自绘）
    private string _whisperName = "";               // 私聊对象（台��?WhisperName，双击玩家名设置；本地暂无其他角色）
    private bool _textInputSeen;                    // 是否已收��?SDL 文本输入事件（可用则停用 KeyToChar 兜底��?
    /// <summary>台湾 TActor.RushDir（Actor.pas@2564）：自己每次收到 SM_RUSH 时在 ActRushLeft / ActRushRight 之间翻转��?/summary>
    private bool _selfRushLeft = false;
    private readonly List<string> _chatStrs = new(); // 聊天板（台湾 ChatStrs，最��?200 条）
    private readonly List<int> _chatFg = new();      // 聊天板前景色（fcolor��?
    private readonly List<int> _chatBg = new();      // 聊天板背景色（bcolor��?
    private int _chatBoardTop;                      // 聊天板滚动（台湾 ChatBoardTop��?
    private readonly List<string> _sysMsg = new();   // 系统消息（台��?SysMsg，最��?10 条）
    private readonly List<double> _sysMsgT = new();  // 系统消息时间��?ms
    private double _totalMs;                        // 累计毫秒（台��?GetTickCount��?
    private bool _checkBadMap;                      // /check debug screen 开��?
    private bool _checkSpeedHack;                   // /check speedhack 开��?
    // --burst 调试：启动自动走��?10 ��?+ ��?3.map 测缓存填充（复现"走动后树��?房屋阴影闪烁"/内存峰值）
    private readonly bool _burst;
    private float _burstSeconds; // burst 运行秒（超时自动退出）
    private bool _autoWalked;
    private bool _autoWalked2; // burst 阶段 2：切 3.map 测缓存填充内存峰��?
    // --ime 自测：注��?WM_CHAR 验证 SDL 文本输入链路（IME 提交同路径）是否可用
    private readonly bool _imeTest;
    private bool _imeDone1, _imeDone2;
    [DllImport("user32.dll")] private static extern IntPtr PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    private static IntPtr _gameHwnd;

    // 剪贴板（Ctrl+V 粘贴中文，台��?TEdit 标准行为；MonoGame ��?Clipboard API��?
    [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr hWndNewOwner);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern IntPtr GetClipboardData(uint uFormat);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr hMem);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr hMem);

    // IME 组字状态（防止拼音输入时按空格/回车选字被误判成"发��?打开聊天"��?
    [DllImport("imm32.dll")] private static extern IntPtr ImmGetContext(IntPtr hWnd);
    [DllImport("imm32.dll")] private static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hIMC);
    [DllImport("imm32.dll")] private static extern int ImmGetCompositionStringW(IntPtr hIMC, int dwIndex, IntPtr lpBuf, int dwBufLen);

    /// <summary>IME 是否正在组字（GCS_COMPSTR 非空）。组字中的空��?回车属于输入法选字，不触发 UI 动作��?/summary>
    private bool IsImeComposing()
    {
        if (_gameHwnd == IntPtr.Zero) _gameHwnd = FindGameWindow();
        if (_gameHwnd == IntPtr.Zero) return false;
        IntPtr hImc = ImmGetContext(_gameHwnd);
        if (hImc == IntPtr.Zero) return false;
        try { return ImmGetCompositionStringW(hImc, 0x0008 /*GCS_COMPSTR*/, IntPtr.Zero, 0) > 0; }
        finally { ImmReleaseContext(_gameHwnd, hImc); }
    }

    /// <summary>��?Windows 剪贴��?CF_UNICODETEXT��?3��?/summary>
    private static string ReadClipboardText()
    {
        if (!OpenClipboard(IntPtr.Zero)) return "";
        try
        {
            IntPtr h = GetClipboardData(13); // CF_UNICODETEXT
            if (h == IntPtr.Zero) return "";
            IntPtr p = GlobalLock(h);
            if (p == IntPtr.Zero) return "";
            try { return Marshal.PtrToStringUni(p) ?? ""; }
            finally { GlobalUnlock(h); }
        }
        finally { CloseClipboard(); }
    }

    private static IntPtr FindGameWindow()
    {
        uint me = (uint)Environment.ProcessId;
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == me) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    // --chat 自测：验��?输入框打开(预填) ��?SendSay 回显进聊天板 ��?点击行提取私聊名
    private readonly bool _chatTest;
    private float _chatSec;
    private bool _chatDone1, _chatDone2;

    // --attack 自测：每 1 秒触发一次攻击，记录动作帧号（验��?HA.ActHit start=200/frame=6/85ms 1:1��?
    private readonly bool _attackTest;
    private float _attackSec;
    private float _attackNext = 1.0f;
    private int _attackPhase;
    private int _attackLastFrame = -1;

    // --ani 实测：加载指定地图统计普通动画格（ani_noblend）并输出帧推进样本（纯日志，无截图）
    private readonly bool _aniProbe;
    private readonly string _aniMap;
    private readonly int _aniX, _aniY;   // 探测视野中心��?1 = 地图中央��?
    private float _aniSeconds;
    private bool _aniLoaded;

    /// <summary>启动窗口（StartupDlg 后台线程）预先光栅化好的字形数据��?
    /// ��?null 时（如调试直启）��?LoadContent 里现场生成��?/summary>
    private readonly GdiFontData _prebuiltFontData;
    private readonly GdiFontData _prebuiltFontData8;

    public Game1(GdiFontData fontData = null, GdiFontData fontData8 = null)
    {
        _prebuiltFontData = fontData;
        _prebuiltFontData8 = fontData8;
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = ScreenW,
            PreferredBackBufferHeight = ScreenH,
        };
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.Title = "Mir2 MonoGame Client";
        // 文本输入（中文）：DesktopGL 底层 SDL2，IME 提交的汉字走 SDL_TEXTINPUT ��?Window.TextInput��?
        // 台湾 EdChat ��?VCL TEdit 走系��?IME；这里用同一套系��?IME，候选窗��?Windows 绘制��?
        Window.TextInput += OnTextInput;
        ChatOverlay.Log = Diag;          // 真文本框的焦点/尺寸实况记进日志，方便定位光标问题
        _burst = Array.IndexOf(Environment.GetCommandLineArgs(), "--burst") >= 0;
        _attackTest = Array.IndexOf(Environment.GetCommandLineArgs(), "--attack") >= 0;
        _chatTest = Array.IndexOf(Environment.GetCommandLineArgs(), "--chat") >= 0;
        _imeTest = Array.IndexOf(Environment.GetCommandLineArgs(), "--ime") >= 0;
        _aniProbe = Array.IndexOf(Environment.GetCommandLineArgs(), "--ani") >= 0;
        // A12：--diag 打开全部诊断打点（默认关闭，避免热路径刷屏拖帧）
        DiagEnabled = Array.IndexOf(Environment.GetCommandLineArgs(), "--diag") >= 0;
        _aniMap = "d712"; _aniX = -1; _aniY = -1; // 默认 d712（普通动画格最��?1027��?
        foreach (string a in Environment.GetCommandLineArgs())
        {
            if (a.StartsWith("--map=")) _aniMap = a.Substring(6);
            else if (a.StartsWith("--at="))
            {
                string[] xy = a.Substring(5).Split(',');
                if (xy.Length == 2) { _aniX = int.Parse(xy[0]); _aniY = int.Parse(xy[1]); }
            }
            else if (a.StartsWith("--weapon=")) _weaponIdx = int.Parse(a.Substring(9));
            else if (a.StartsWith("--hair=")) _hairIdx = int.Parse(a.Substring(7));
            else if (a.StartsWith("--dress=")) _dressIdx = int.Parse(a.Substring(8));
        }
    }

    /// <summary>
    /// A12：诊断日志总开关。默认关闭 —— Update/Draw 热路径与网络收发不再逐帧/逐包落盘，
    /// 既不拖帧也不会把 mirclient.log 撑大；启动加 <c>--diag</c> 可打开全部诊断打点（排查时用）。
    /// 注意：错误、异常、断线、关键状态信息仍走 <see cref="Log"/>，不受本开关影响。
    /// </summary>
    public static bool DiagEnabled;

    /// <summary>[DBG-HEALTH] 每个 recog 只记一次「血条点亮但 MaxHp=0」，避免热路径刷屏。</summary>
    private static readonly HashSet<int> _dbgZeroHp = new HashSet<int>();

    /// <summary>A12：诊断打点。仅 --diag 时落盘，正常游玩完全静默。</summary>
    private static void Diag(string msg)
    {
        if (DiagEnabled) Log(msg);
    }

    private static void Log(string msg)
    {
        Console.WriteLine(msg);
        try { File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "mirclient.log"), $"[{DateTime.Now:HH:mm:ss}] {msg}\r\n"); } catch { }
    }

    /// <summary>6bit 报文 body 的原始字节预览（诊断编码用）��?/summary>
    private static string HexHead(string body, int n)
    {
        if (string.IsNullOrEmpty(body)) return "";
        try
        {
            byte[] raw = EdCode.Decode6BitBuf(body, n);
            int len = Math.Min(raw.Length, n);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < len; i++) sb.Append(raw[i].ToString("X2"));
            return sb.ToString();
        }
        catch { return "?"; }
    }

    /// <summary>内存构成统计（burst 调试用）：进程专用内��?+ 托管��?+ 各库缓存帧数/像素��?/summary>
    private void DebugMem()
    {
        var pr = Process.GetCurrentProcess();
        long ws = pr.WorkingSet64 / 1024 / 1024;
        long priv = pr.PrivateMemorySize64 / 1024 / 1024; // 任务管理��?内存(专用工作��?""口径
        long gc = GC.GetTotalMemory(true) / 1024 / 1024;
        long px = 0; int n = 0;
        var libs = new List<(string, WilLibrary)> { ("Tiles", _tiles), ("SmTiles", _smTiles) };
        for (int i = 0; i < _objects.Length; i++) libs.Add(($"Obj{i + 1}", _objects[i]));
        libs.Add(("Hum", _hum));
        if (_weapon != null) libs.Add(("Weapon", _weapon));
        string detail = "";
        foreach (var (name, lib) in libs)
        {
            if (lib == null) continue;
            detail += $"{name}:{lib.TexCacheCount}{lib.TexCachePixels() * 4 / 1024 / 1024}MB) ";
            n += lib.TexCacheCount; px += lib.TexCachePixels();
        }
        Log($"[Mem] 专用{priv}MB 工作集{ws}MB 托管堆{gc}MB 缓存帧{n} 像素{px * 4 / 1024 / 1024}MB | {detail}");
    }

    /// <summary>--ani 诊断：统计视野内动画格（普��?ani_noblend / blend / 门偏移），输出帧推进样本��?
    /// 公式与渲染同源：fridx += (MainAniCount mod (ani+ani*tick)) div (1+tick)（日��?PlayScn 952-954��?/summary>
    private void ProbeAni()
    {
        // 台湾 PlayScn.pas@15 LONGHEIGHT_IMAGE=35；@942/@1002 两层 FrImg 的扫描范围是
        //   i: (ClientRect.Left - BlockLeft - 2) .. (ClientRect.Right - BlockLeft + 2)   ← 左右各多 2 格
        //   j: (ClientRect.Top - BlockTop)      .. (ClientRect.Bottom - BlockTop + 35)   ← 多向下 35 行
        // 多向下 35 行是因为建筑/树这类大物件按「格底对齐」绘制、高度可达上千像素，
        // 底部在屏幕下方的物件其顶部仍会露进画面；本地原来只扫到屏幕底行，
        // 这些大物件整块丢失，房子屋顶就断成几段。
        int x0 = Math.Max(0, (int)(_camX / MapFile.UnitX) - 2);
        int y0 = Math.Max(0, (int)(_camY / MapFile.UnitY) - 1);
        int x1 = Math.Min(_map.Width - 1, (int)((_camX + ScreenW) / MapFile.UnitX) + 2);
        int y1 = Math.Min(_map.Height - 1, (int)((_camY + ScreenH) / MapFile.UnitY) + LongHeightImage);
        // 按需分块：这一帧要画的格子先按 32×32 块从磁盘补入（对齐台湾 loadmapinfo 懒加载）
        _map.Ensure(x0, y0, x1, y1);

        int plain = 0, blend = 0, door = 0, sample = 0;
        var sb = new System.Text.StringBuilder();
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                var cell = _map.Cells[x, y];
                int ani = cell.AniFrame & 0x7F;
                if ((cell.AniFrame & 0x80) != 0) { blend++; continue; }
                if (ani <= 0) continue;
                plain++;
                bool doorOn = (cell.DoorOffset & 0x80) != 0 && (cell.DoorIndex & 0x7F) > 0;
                if (doorOn) door++;
                if (sample < 6)
                {
                    int tick = cell.AniTick;
                    int off = (int)((_aniCount % (ani + ani * tick)) / (1 + tick));
                    int baseFr = cell.FrImg & 0x7FFF;
                    sb.Append($" [{x},{y}]ani={ani}/tick={tick}/base={baseFr}→{baseFr + off}");
                    sample++;
                }
            }
        }
        Log($"[Ani] 帧{_frameNo} 视野动画普通{plain} blend{blend} 门偏移{door}{sb}");
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _gameHwnd = FindGameWindow(); // 窗口句柄（IME 组字状态查��?/ 剪贴板宿主）

        // 1×1 白像素（障碍标记用）
        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });

        // 窗口标题：MonoGame 内部 SDL 标题转换会乱码，直接��?UTF-8 字节��?SDL2
        byte[] titleUtf8 = System.Text.Encoding.UTF8.GetBytes("传奇2 MonoGame 客户端 - 地图渲染\0");
        SDL_SetWindowTitle(Window.Handle, titleUtf8);

        // ---------- 素材��?----------
        _tiles = WilLibrary.Load(Path.Combine(AssetDir, "Tiles.wil"));
        _smTiles = WilLibrary.Load(Path.Combine(AssetDir, "SmTiles.wil"));
        // 前景库：Area 0-6 ��?Objects.wil(无数��? / Objects2~7.wil��?.76 实测��?
        string[] objNames = { "Objects.wil", "Objects2.wil", "Objects3.wil", "Objects4.wil",
                              "Objects5.wil", "Objects6.wil", "Objects7.wil" };
        _objects = new WilLibrary[objNames.Length];
        for (int i = 0; i < objNames.Length; i++)
            _objects[i] = WilLibrary.Load(Path.Combine(AssetDir, objNames[i]));
        Log($"[WIL] Tiles {_tiles.ImageCount} / SmTiles {_smTiles.ImageCount} / Objects " +
            string.Join(",", Array.ConvertAll(_objects, o => o.ImageCount.ToString())) + " 。");

        // ---------- 音效（台湾 ClMain.pas@848-850：SoundList := TStringList.Create; flname := '.\wav\sound.lst'; LoadSoundList(flname)）----------
        _snd = new SoundSystem(BaseDir, AssetDir);
        _snd.LoadSoundList("wav\\sound.lst");
        // 台湾 IntroScn.pas@452 `PlayBGM (bmg_intro)`：登录/开场画面循环播 log-in-long2.wav
        _snd.PlayBgm(SoundSystem.bmg_intro);

        // ---------- 血条素材（台湾 ClMain.pas @1219 ��?DDraw / @1264 WProgUse2.Initialize��?---------
        // DrawScrn.pas @293/@296：FrmMain.WProgUse2.Images[HEALTHBAR_BLACK] / [HEALTHBAR_RED]
        string pp = Path.Combine(AssetDir, "Prguse2.wil");
        if (File.Exists(pp))
        {
            _prguse2 = WilLibrary.Load(pp);
            WilFrame hb0 = _prguse2.GetFrame(0), hb1 = _prguse2.GetFrame(1);
            Log($"[WIL] Prguse2 {_prguse2.ImageCount} 帧（血条：0=黑底 {hb0.Width}x{hb0.Height} / 1=红条 {hb1.Width}x{hb1.Height}）");
        }
        else Log("[WIL] 缺失 Prguse2.wil 头顶血条不。");

        // ---------- 地图 ----------（对应台��?LoadMap：先 PeekInfo 显示尺寸，再全量加载��?
        LoadMap(_mapList[0]);

        // ---------- 光照素材（台��?LoadFog：lig0a~f.dat = 8B ��?w,h) + w*h 亮度值，值域 0-30��?---------
        string[] ligFiles = { "lig0a.dat", "lig0b.dat", "lig0c.dat", "lig0d.dat", "lig0e.dat", "lig0f.dat" };
        _ligData = new byte[6][]; _ligW = new int[6]; _ligH = new int[6];
        for (int i = 0; i < ligFiles.Length; i++)
        {
            string lp = Path.Combine(AssetDir, ligFiles[i]);
            if (!File.Exists(lp)) { Log($"[Light] 缺失 {ligFiles[i]}"); continue; }
            byte[] ld = File.ReadAllBytes(lp);
            int lw = BitConverter.ToInt32(ld, 0);
            int lh = BitConverter.ToInt32(ld, 4);
            byte[] buf = new byte[lw * lh];
            Array.Copy(ld, 8, buf, 0, lw * lh);
            _ligData[i] = buf; _ligW[i] = lw; _ligH[i] = lh;
            Log($"[Light] {ligFiles[i]} {lw}x{lh}");
        }
        _sceneRT = new RenderTarget2D(GraphicsDevice, ScreenW, ScreenH);
        _fog = new byte[ScreenW * ScreenH];
        _fogTex = new Texture2D(GraphicsDevice, ScreenW, ScreenH);
        _fogPx = new Color[ScreenW * ScreenH];
        for (int i = 0; i < _fogPx.Length; i++) _fogPx[i] = new Color(0, 0, 0, 255);
        // 台湾 cliUtil.pas @576-655 DrawFog 的变��?= 逐通道乘一��?<1 的系数（BuildColorLevels 查表）��?
        // 这里改成等价的一次乘法混合：dst = dst * src，src 即该表在当前 n 下的亮度��?
        _multiplyBlend = new BlendState
        {
            ColorSourceBlend = Blend.Zero,
            ColorDestinationBlend = Blend.SourceColor,
            ColorBlendFunction = BlendFunction.Add,
            AlphaSourceBlend = Blend.Zero,
            AlphaDestinationBlend = Blend.SourceAlpha,
            AlphaBlendFunction = BlendFunction.Add,
        };

        // ---------- 中文渲染 ----------
        _fontSystem = new FontSystem(new FontSystemSettings
        {
            FontResolutionFactor = 2f, // 双倍分辨率光栅��?��?缩放绘制��?f 实测笔画发虚，已回退��?
        });
        _fontSystem.AddFont(LoadChineseFont());
        _font = _fontSystem.GetFont(12); // 字号 12（用户要求）
        // GDI 12px 宋体点阵：台��?Canvas.TextOut ��?GDI 单色（无抗锯齿）渲染��?
        // FontStashSharp 无论 FontResolutionFactor=1/2 都带灰阶，做不出台湾的纯色硬��?
        // 先查磁盘缓存��?2px 光栅��?0.75s，缓存命��?~0.1s）；没有或不匹配才重算并写盘
        var fontData = _prebuiltFontData ?? GdiFont.RasterizeCached(_cacheDir, "宋体", GdiFont.CharHeight);
        _gdi = new GdiFont(GraphicsDevice, fontData);
        Log($"[Font] GDI 点阵就绪：{_gdi.Diagnostics}");
        // 8pt 第二套：台湾 FState.pas @2741 `Font.Size := 8`，只用于状态窗物品提示三行��?
        // 台湾全局��?ClMain.pas @1198-1203 `Font.Size := 9`，本��?PixelsPerInch=96 ��?9pt = 12px（即 Font.Height=-12，与 FState.dfm 一致）��?
        // 8pt 理论��?-MulDiv(8,96,72) = -10.67 ��?11px，但 Windows 宋体内嵌点阵**没有 11px 这一��?*��?2/13/14/16��?才有），
        // GDI 只能��?12px 点阵凑成 11px，字形发虚、结构走��?—��?实机对比背包��?2px）能明显看出「字体字号都不对」��?
        // 因此按「最近的有配套点阵尺寸」取 12px：与 9pt 的物理高度一致，字形才和客户端其它文字同源��?
        if (_prebuiltFontData8 != null)
        {
            _gdi8 = new GdiFont(GraphicsDevice, _prebuiltFontData8);
            Log($"[Font] GDI 点阵（状态窗三行）就绪：{_gdi8.Diagnostics}");
        }
        else
        {
            _font8Task = System.Threading.Tasks.Task.Run(() => GdiFont.RasterizeCached(_cacheDir, "宋体", 12));
            Log("[Font] 状态窗点阵转入后台生成（就绪前状态窗三行回落主字体）");
        }
        Log("[Font] 中文渲染就绪");

        // ---------- 人物（台��?THumActor：Hum.wil 站立/行走，WASD 控制��?----------
        _hum = WilLibrary.Load(Path.Combine(AssetDir, "Hum.wil"));
        Log($"[Hum] 人物素材加载完成 {_hum.ImageCount} 帧（18 套衣× 600）");
        // 武器层（台湾 Actor.pas @3006：WWeapon.GetCachedImage(WeaponOffset + currentframe)��?
        string wepPath = Path.Combine(AssetDir, "Weapon.wil");
        if (File.Exists(wepPath))
        {
            _weapon = WilLibrary.Load(wepPath);
            Log($"[Wep] 武器素材加载完成 {_weapon.ImageCount} 帧（{_weapon.ImageCount / 600} × 600）");
        }
        else Log($"[Wep] 未找{wepPath}（武器叠加关闭）");

        // 头发层（台湾 Actor.pas @3004：WHairImg.GetCachedImage(HairOffset + currentframe)��?
        string hairPath = Path.Combine(AssetDir, "Hair.wil");
        if (File.Exists(hairPath))
        {
            _hair = WilLibrary.Load(hairPath);
            Log($"[Hair] 头发素材加载完成 {_hair.ImageCount} 帧（haircount = {_hair.ImageCount / 600 / 2}）");
        }
        else Log($"[Hair] 未找{hairPath}（头发层关闭）");

        // NPC 素材（台��?ClMain.pas@115 `WNpcImg: TWMImages`，@1297 Initialize；文��?npc.wil��?
        string npcPath = Path.Combine(AssetDir, "npc.wil");
        if (File.Exists(npcPath))
        {
            _npc = WilLibrary.Load(npcPath);
            Log($"[Npc] NPC 素材加载完成 {_npc.ImageCount} 帧（MERCHANTFRAME=60）");
        }
        else Log($"[Npc] 未找{npcPath}（NPC 层关闭）");

        // 怪物素材（台��?ClMain.dfm：WMonImg←Data\Mon1.wil、WMon2Img←Mon2.wil ��?WMon21Img←Mon21.wil��?
        // GetMonImg@731 ��?appr div 10 选库。素材库只有 Mon1..Mon18，缺的槽��?null = 该图库怪物不画��?
        _mons = new WilLibrary[21];
        for (int i = 0; i < 21; i++)
        {
            string mp = Path.Combine(AssetDir, "Mon" + (i + 1) + ".wil");
            if (File.Exists(mp)) _mons[i] = WilLibrary.Load(mp);
        }
        Log("[Mon] 怪物素材加载完成 " + Array.FindAll(_mons, m => m != null).Length + "/21 图库（Mon1..Mon21）");

        // 地面物品素材（台��?ClMain.dfm `TWMImages WDnItem FileName Data\DnItems.wil`��?
        // PlayScn.pas@1074 `d := FrmMain.WDnItem.Images[pd.Looks]` —��?帧号直接就是 Looks��?
        string dnPath = Path.Combine(AssetDir, "DnItems.wil");
        if (File.Exists(dnPath))
        {
            _dnItems = WilLibrary.Load(dnPath);
            Log($"[Item] 地面物品素材加载完成 {_dnItems.ImageCount} 帧（DnItems.wil，台WDnItem）");
        }
        else Log($"[Item] 未找{dnPath}（地面物品不画）");

        // ---------- 魔法特效素材（台湾 ClMain.dfm `WMagic ← Data\Magic.wil` / `WMagic2 ← Data\Magic2.wil`）----------
        // 没有它们 magiceff.pas 的 TMagicEff 画不出任何东西 —— 之前 SM_SPELL / SM_MAGICFIRE 收进来的
        // EffectNumber 就是这么白白丢掉的。
        string magPath = Path.Combine(AssetDir, "Magic.wil");
        if (File.Exists(magPath))
        {
            _magic = WilLibrary.Load(magPath);
            Log($"[Magic] Magic.wil 加载 {_magic.ImageCount} 帧（台湾 WMagic）");
        }
        else Log($"[Magic] 未找{magPath}（魔法特效不画）");
        string mag2Path = Path.Combine(AssetDir, "Magic2.wil");
        if (File.Exists(mag2Path))
        {
            _magic2 = WilLibrary.Load(mag2Path);
            Log($"[Magic] Magic2.wil 加载 {_magic2.ImageCount} 帧（台湾 WMagic2）");
        }
        else Log($"[Magic] 未找{mag2Path}");

        // Effect.wil = 台湾 FrmMain.WEffectImg（PlayScene 里 TMapEffect(8*Dir, 3, XX, YY) 挖矿碎石用）
        string effPath = Path.Combine(AssetDir, "Effect.wil");
        if (File.Exists(effPath))
        {
            _effect = WilLibrary.Load(effPath);
            Log($"[Magic] Effect.wil 加载 {_effect.ImageCount} 帧（台湾 WEffectImg）");
        }
        else Log($"[Magic] 未找{effPath}");

        // ---------- 雨效素材��?----------
        // 必须在加载阶段创建纹理：��?Draw() 中途调 Texture2D.FromStream 会重��?GraphicsDevice 状态��?
        // 解绑刚才画好的场��?RenderTarget，导致地图整屏变白（曾踩过，见清��?34.15）��?
        if (RAIN_ENABLED) LoadRainPhoto();

        // ---------- 界面图集（台��?ClMain.pas @100/@146：WProgUse / WProgUse2��?---------
        string prgPath = Path.Combine(AssetDir, "Prguse.wil");
        string prg2Path = Path.Combine(AssetDir, "Prguse2.wil");
        if (File.Exists(prgPath))
        {
            _progUse = WilLibrary.Load(prgPath);
            Log($"[UI] Prguse.wil 加载 {_progUse.ImageCount} 帧（台湾 WProgUse）");
        }
        else Log($"[UI] 缺失 {prgPath}");
        if (File.Exists(prg2Path))
        {
            _progUse2 = WilLibrary.Load(prg2Path);
            Log($"[UI] Prguse2.wil 加载 {_progUse2.ImageCount} 帧（台湾 WProgUse2）");
        }
        else Log($"[UI] 缺失 {prg2Path}");

        // ---------- 物品 / 装备 / 魔法图集（台��?WBagItem / WStateItem / WMagIcon��?---------
        // 素材名按台湾变量命名对应：WBagItem ��?Items.wil、WStateItem ��?stateitem.wil、WMagIcon ��?MagIcon.wil
        WilLibrary bagItem = null, stateItemLib = null, magIconLib = null;
        string bagPath = Path.Combine(AssetDir, "Items.wil");
        string siPath = Path.Combine(AssetDir, "stateitem.wil");
        string miPath = Path.Combine(AssetDir, "MagIcon.wil");
        if (File.Exists(bagPath))
        {
            bagItem = WilLibrary.Load(bagPath);
            Log($"[UI] Items.wil 加载 {bagItem.ImageCount} 帧（WBagItem 背包物品）");
        }
        else Log($"[UI] 缺失 {bagPath}");
        if (File.Exists(siPath))
        {
            stateItemLib = WilLibrary.Load(siPath);
            Log($"[UI] stateitem.wil 加载 {stateItemLib.ImageCount} 帧（WStateItem 状态窗装备）");
        }
        else Log($"[UI] 缺失 {siPath}");
        if (File.Exists(miPath))
        {
            magIconLib = WilLibrary.Load(miPath);
            Log($"[UI] MagIcon.wil 加载 {magIconLib.ImageCount} 帧（WMagIcon 魔法图标）");
        }
        else Log($"[UI] 缺失 {miPath}");

        _ui = new UiPanel(_progUse, _progUse2, _me, GraphicsDevice);
        // 把实际画布尺寸注入 UI 层：UiPanel 内部所有「贴边 / 居中」的面板
        // （背景铺满、底部控制条贴底、状态窗贴右、各对话框居中）按 SCREEN_W/SCREEN_H 重排。
        // 它默认 800x600（台湾基准），分辨率切换后必须重跑一次。
        _ui.SetScreen(ScreenW, ScreenH);
        // 小地图图集（台湾 ClMain.dfm：WMMap.FileName = Data\mmap.wil��?90 帧，LibType=ltUseCache��?
        string mmapPath = Path.Combine(AssetDir, "mmap.wil");
        if (File.Exists(mmapPath))
        {
            var mmap = WilLibrary.Load(mmapPath);
            Log($"[UI] mmap.wil 加载 {mmap.ImageCount} 帧（台湾 WMMap 小地图）");
            _ui.SetMiniMapLib(mmap);
        }
        else Log($"[UI] 缺失 {mmapPath}");
        // 背包 / 已穿��?/ 魔法列表（台��?ItemArr / UseItems / MagicList），服务器接入前用演示数��?
        _ui.AttachItems(new Inventory(), bagItem, stateItemLib, magIconLib);
        _ui.AttachFont8(_gdi8);
        // 系统消息 ��?聊天板（台湾 ClMain.pas @4575 `SM_SYSMESSAGE` 分支同样��?AddChatBoardString 进聊天板��?
        // 颜色��?M2 ObjBase.pas @12803 `RM_SYSMESSAGE: MakeWord(255, 56)`
        //   ��?fcolor=GetRGB(低字��?255)=clWhite、bcolor=GetRGB(高字��?56)=0x383838（GetRGB 为灰阶展开��?
        //   与本��?@2892 ��?GetRGB(180)��?xB4B4B4 同一换算）��?
        // 此前写成 (0xFFFF00, 0x000000) 黄字黑底，纯黑底��?12px 无抗锯齿点阵下同样会糊成块（同四十六章）��?
        _ui.OnSysMsg = s => AddChatBoardString(s, 0xFFFFFF, 0x383838);
        // 聊天板带色出口（台湾 AddChatBoardString(str, fcolor, bcolor)）：
        //   FState.pas@5031/5042 战斗时不可退��?= clYellow ��?/ clRed ��?
        _ui.OnChatBoard = (s, f, b) => AddChatBoardString(s, f, b);
        // 左上角系统消息（台湾 DrawScrn.pas @393 DrawScreenTop ��?TDrawScreen.AddSysMsg）：
        //   @5520 `DScreen.AddSysMsg(cu.S.Name + ' 被发��?')`、@2128 `Dscreen.AddSysMsg('没有足够的魔法点数��?)`
        //   都是走这条通道��?*不是**聊天板。绘��?@402-411：sx=30, sy=40, 每行 +16,
        //   BoldTextOut(MSurface, sx, sy, clGreen, clBlack, ��? = 绿字黑描边，最老一条满 3000ms 删除��?
        _ui.OnAddSysMsg = AddSysMsg;
        // 音效出口：UI 层的 ItemClickSound / 按钮音 / s_money 都经 Game1.SoundSystem 播
        _ui.OnPlaySound = idx => _snd?.Play(idx);
        // 按钮点击音（台湾 DWinCtl.pas@685 FOnClickSound → FState.pas@2241 DLoginNewClickSound）：
        // 控件框架全局，游戏内 UiPanel 与 LoginScene 共用同一个出口
        UiControl.OnPlayClickSound = idx => _snd?.Play(idx);
        _ui.OnSoundSwitch = on => { if (_snd != null) _snd.Enabled = on; };
        // 小地图等链路的取证日志（��?mirclient.log，不进聊天板��?
        _ui.OnLog = Log;
        // UI 的一切操作都走真��?Socket（台��?TFrmMain 里直接调 SendXXX / SendClientMessage��?
        _ui.OnSendClientMessage = (ident, rc, pa, tg, se) =>
            _net?.SendClientMessage(ident, rc, (ushort)(pa & 0xFFFF), (ushort)(tg & 0xFFFF), (ushort)(se & 0xFFFF));
        _ui.OnSendClientMessageEx = (ident, body) => _net?.SendClientMessageEx(ident, body);
        _ui.OnSendClientMessageBody = (ident, rc, pa, tg, se, body) =>
            _net?.SendClientMessageBody(ident, rc, (ushort)(pa & 0xFFFF), (ushort)(tg & 0xFFFF), (ushort)(se & 0xFFFF), body);
        _ui.OnSendClientMessageBuf = (ident, rc, pa, tg, se, buf) =>
            _net?.SendClientMessageBuf(ident, rc, (ushort)(pa & 0xFFFF), (ushort)(tg & 0xFFFF), (ushort)(se & 0xFFFF), buf);
        // 台湾 FState.pas@1847：丢出物品时 AddDropItem(MovingItem.Item) 进「拖出暂存表」DropItems
        _ui.OnAddDropItem = AddDropItem;
        // DBotLogout / DBotExit：受击超��?10 秒才允许，否则已��?UiPanel 内提��?
        _ui.OnExitGame = toExit =>
        {
            if (toExit) Exit();
            else
            {
                // 台湾 AppLogOut @1514-1522��?
                //   SendClientMessage(CM_SOFTCLOSE,0,0,0,0); PlayScene.ClearActors;
                //   CloseAllWindows; SoftClosed := TRUE; ActiveCmdTimer(tcSoftClose);
                // 定时器链��? 秒断开 ��?1 秒回选角）在 Update 里的 _softCloseStage 推进，见下��?
                if (_softCloseStage != 0) return;      // 已在退出的计时链上，防重复��?
                _softCloseT0 = Environment.TickCount64;
                _net?.SendClientMessage(MsgId.CM_SOFTCLOSE, 0, 0, 0, 0);
                ClearActorsLocal();
                _ui.CloseAllWindows();
                _softCloseStage = 1;
                _softCloseAt = Environment.TickCount64 + 1000;   // CmdTimer.Interval = 1000
                Log("[AppLogout] t=0 已发 CM_SOFTCLOSE（台ClMain@1514（AppLogout @2755-2759 tcSoftClose），" +
                    "按原文接下来1 + 1 秒两段定时器");
            }
        };
        _ui.OnClearHint = () => ClearHint();    // PageChanged 末尾恒调 DScreen.ClearHint
        _ui.OnOpenChatWithText = s => OpenChat(s);   // FState @5426-5431 点行会名 ��?EdChat.Text := GuildName
        // 外观（Feature）只由服务器下发：SM_TAKEON_OK / SM_TAKEOFF_OK / SM_FEATURECHANGED ��?msg.Recog��?
        // 台湾 ClMain.pas @4702-4704：Myself.Feature := msg.Recog; Myself.FeatureChanged;
        // —��?UiPanel ��?Feature 存进 _me.Feature，这里必须同步到 _player，否则穿/脱装备后画面不变��?
        _ui.OnEquipmentChanged = () =>
        {
            ApplySelfFeature(_me.Feature);
        };
        // 聊天行文字由 DBottomDirectPaint @3374-3384 画在底面板之上（与台湾同一绘制回调内）
        _ui.OnPaintChat = PaintChatBoard;
        // 悬停提示出口（台��?ClMain.pas @2360 DWinMan.MouseMove ��?各控��?MouseMove ��?
        //   DScreen.ShowHint(x, y, '文本', clYellow, FALSE)：按钮提示一律黄字、向下展开��?
        _ui.OnShowHint = (x, y, text) => ShowHint(x, y, text, new Color(255, 255, 0), false);
        if (_ui.Ready)
        {
            WilFrame bf = _progUse.GetFrame(1);
            Log($"[UI] 底部面板  {bf.Width}x{bf.Height} btop={ScreenH - bf.Height}");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--ui") >= 0)
            {
                _ui.DStateWin.SetVisible(true);   // 台湾 DStateWin.Show
                _ui.DItemBag.SetVisible(true);
                _me.Gold = 1234567;   // 诊断演示值，用于验证 GetGoldStr 千分位（ClFunc.pas @96-113��?
                foreach (string a in Environment.GetCommandLineArgs())
                    if (a.StartsWith("--page="))
                        _ui.StatePage = int.Parse(a.Substring(7)) % 4;
                Log($"[UI] --ui 诊断：状态窗 + 背包已打开，状态页 = {_ui.StatePage}");
            }
        }
        if (_weapon != null && _weaponIdx >= 2)
        {
            int wi = 600 * _weaponIdx;
            if (wi < _weapon.ImageCount)
            {
                WilFrame wf = _weapon.GetFrame(wi);
                Log($"[Wep] 武器 #{_weaponIdx} 首帧 idx={wi} {wf.Width}x{wf.Height} 锚点=({wf.Px},{wf.Py})");
            }
            else Log($"[Wep] 武器 #{_weaponIdx} 越界（最{_weapon.ImageCount / 600 - 1}）");
        }
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "--wepscan") >= 0 && _weapon != null)
        {
            int sets = _weapon.ImageCount / 600;
            for (int w = 2; w < sets; w++)
            {
                if (w % 6 != 2 && w != sets - 1) continue;
                WilFrame wf0 = _weapon.GetFrame(600 * w);           // 站立��?0
                WilFrame wf8 = _weapon.GetFrame(600 * w + 8);       // 站立��?8（第二姿态）
                Log($"[Wep] #{w}  {wf0.Width}x{wf0.Height}@({wf0.Px},{wf0.Py})   {wf8.Width}x{wf8.Height}@({wf8.Px},{wf8.Py})");
            }
        }
        _player = new HumPlayer(_hum, _weapon, _hair, GraphicsDevice, _map.Width / 2f, _map.Height / 2f);
        // 台湾 Actor.pas@1082：血条总开关只由服务端 State ��?STATE_OPENHEATH 位点亮（初��?FALSE，等 SM_LOGON��?
        _player.BoOpenHealth = false;
        // 台湾 ClMain.pas@4703/@4717：Myself.Feature / DescUserName / UserName 全部来自
        // SM_USERNAME(42)/SM_LOGON(50) 回包，本地初始化不放任何演示值；
        // Sex 也由 Feature ��?dress 最低位推（FState.pas@5332），此处只在协议到达前保��?0��?
        _player.Sex = 0;
        _player.BindMap(_map);
        // G 组门控注入（两处建号都走这里）：动作结束要等服务器放行（G4）、
        // 走/跑要判其他角色占格（G5）、武器破损光效帧取自 Magics.wil（G7）
        _player.ServerAccept = ServerAcceptNextAction;
        _player.CellBlocked = CrashMan;
        _player.Magic = _magic;
        _player.Magic2 = _magic2;   // 施法本体魔法帧的 GetEffectBase 例外表（mag 33/34/35/8/27 → Magic2）

        // ---------- 登录链场景（台湾 IntroScn.pas：TLoginScene / TSelectChrScene / TLoginNotice��?---------
        // 台湾 ClMain.pas@117 `WChrSel: TWMImages` ��?ChrSel.wil（帧 22 = 800×600 登录背景��?3~32 = 开��?10 帧）
        string chrSelPath = Path.Combine(AssetDir, "ChrSel.wil");
        if (File.Exists(chrSelPath))
        {
            _chrSel = WilLibrary.Load(chrSelPath);
            Log($"[Login] ChrSel.wil 加载 {_chrSel.ImageCount} 帧（台湾 WChrSel）");
        }
        else Log($"[Login] 缺失 {chrSelPath}（登录背开门动画不可用）");

        _login = new LoginScene();
        // 必须在 TryInitLogin()/Init 之前：Init 里所有 (SCREENWIDTH - W) / 2 都按当时的画布宽度求值，
        // 晚设就会把登录框、选服窗、公告框全按 800x600 排好，宽屏下挤在左上角。
        _login.SetScreen(ScreenW, ScreenH);
        LoginScene.SetLogSink(Log);
        _login.OnExitGame = () => Exit();   // 台湾 @1173 SelChrExitClick ��?FrmMain.Close
        // 登录链 BGM（台湾 IntroScn.pas@452/@460/@1090/@1083，由 LoginScene.SetScn 在切场景时触发）
        _login.OnPlayBgm = name => _snd?.PlayBgm(name);
        _login.OnSilenceSound = () => _snd?.SilenceSound();
        _login.OnPlaySound = idx => _snd?.Play(idx);
        if (TryInitLogin())
        {
            _inGame = false;
            // 台湾 ClMain.pas@805-814：选服列表读客户端目录��?ftp.ini（ServerCount / ServerN Caption / ServerN Name��?
            // 台湾 ClMain.pas@805-814：ini := TIniFile.Create('.\ftp.ini') —��?客户端根，不��?Data ��?
            _login.LoadServerList(Path.Combine(BaseDir, "ftp.ini"));

            Log("[Login] 登录场景就绪（背景帧22 / 开门帧23-32 / 登录框帧60 296x254 居中）");
            InitNet();
        }
        else
        {
            // 台湾缺素材直接抛异常退出（WChrSel 打不开 = 客户端无法启动）；这里只记录，不伪造进游戏分支��?
            Log("[Login] 登录场景初始化失败（ChrSel/Prguse 素材缺失）→ 保持登录场景不可。");
        }
    }

    // ================================================================
    //  通讯层（台湾 ClMain.pas@2909 起的 TCSocket 直译��?
    // ================================================================
    /// <summary>网络层实例（台湾 TCSocket）。协议链路唯一数据源，不保留离线兜底分支��?/summary>
    private MirSocket _net;
    /// <summary>登录网关地址。台湾由 ftp.ini ��?LoginSrv 段给出；本地用同一台机器的登录网关默认口��?/summary>
    /// <summary>登录网关地址。台��?ClMain.pas@795：SERVERADDR := mirsetup.ini ��?[Setup]ServerAddr��?/summary>
    private string _netAddr = "127.0.0.1";
    /// <summary>登录端口。台湾固��?7000（LoginGate）��?/summary>
    private int _netPort = 7000;
    /// <summary>SM_SELECTSERVER_OK(530) 下发的选角服地址/端口，供 AppLogOut ��?tcReSelConnect 复用��?/summary>
    private string _selAddr = "";
    private int _selPort = 0;

    /// <summary>台湾 PlayScene.ClearActors：视野对象全清（AppLogOut @1515）��?/summary>
    private void ClearActorsLocal() => _actors.Clear();

    /// <summary>台湾 DScreen.ClearChatBoard：聊天板文字/颜色全清、滚动位置归零（cnsPlay @5432）��?/summary>
    private void ClearChatBoardLocal()
    {
        _chatStrs.Clear();
        _chatFg.Clear();
        _chatBg.Clear();
        _chatBoardTop = 0;
        Log("[Chat] 进入游戏服（cnsPlay）→ 聊天板已清空（台ClMain@5432 ClearChatBoard）");
    }

    /// <summary>台湾 ClMain.pas@2860-2907 ResetGameVariables（tcReSelConnect@2766 调用）��?/summary>
    /// <summary>
    /// 台湾 PlayScn.pas@1979：SM_LOGON 到达时 PlayScene.SendMsg 里新建 Myself
    /// （ClMain.pas@2871 ResetGameVariables 已先把 Myself 置 nil）。死亡标志、当前动作、
    /// 动画帧因此全部从零 —— 这正是「死亡后退回选角、重新进游戏画面还是死的、人也走不动」的根因：
    /// 本地 _player 原先只在启动时建一次，跨登录一直被复用，_dead 永远留着。
    /// </summary>
    private void EnsurePlayer()
    {
        if (_player != null || _map == null) return;
        _player = new HumPlayer(_hum, _weapon, _hair, GraphicsDevice, _map.Width / 2f, _map.Height / 2f);
        _player.BoOpenHealth = false;
        _player.Sex = 0;
        _player.BindMap(_map);
        // G 组门控注入（两处建号都走这里）：动作结束要等服务器放行（G4）、
        // 走/跑要判其他角色占格（G5）、武器破损光效帧取自 Magics.wil（G7）
        _player.ServerAccept = ServerAcceptNextAction;
        _player.CellBlocked = CrashMan;
        _player.Magic = _magic;
        _player.Magic2 = _magic2;   // 施法本体魔法帧的 GetEffectBase 例外表（mag 33/34/35/8/27 → Magic2）
    }

    private void ResetGameVariablesLocal()
    {
        _targetCret = null;
        _pTargetX = -1;
        _pTargetY = -1;
        _actionLock = false;
        _boNextTimePowerHit = false;
        _boCanLongHit = false;
        _boCanWideHit = false;
        _boCanCrossHit = false;
        _dupSelection = 0;
        _ui?.CancelItemMoving();     // 手上拖着的物品丢弃（ClearDropItems 等价��?
        _actors.Clear();             // ClearDropItems + EventMan.ClearEvents + PlayScene.CleanObjects
        _groundItems.Clear();

        // 台湾 PlayScn.pas@384-405 `CleanObjects`：GroundEffectList.Clear + EffectList.Clear + ActorList.Clear，
        // @2709 切图与 @2869 重置时都会调。本地 _actors 上面已清，但特效两张表一直留着 ——
        // 换角色或切图后，上一张图没播完的魔法特效与挖矿碎石会漂到新场景里。
        _magicEffs.Clear();
        _mapEffs.Clear();        // 台湾 ClMain.pas@2818-2820：DropedItemList 逐个 Dispose ��?Clear
        _focusItem = null;
        _movingBuffer.Clear();       // 切图缓冲（小退/重登时一定有残留��?
        _mapMoving = false;
        _mapMovingWait = false;
        // 台湾 ClMain.pas@2858-2859（在 ResetGameVariables 里，早于 @2871 Myself := nil）：
        //   2858 FillChar (UseItems, sizeof(TClientItem)*13, #0);
        //   2859 FillChar (ItemArr,  sizeof(TClientItem)*MAXBAGITEMCL, #0);
        // 唯一的调用点是 tcReSelConnect(@2763)，只在「退回选角」这条路上跑；
        // 直达登录第二个角色不经过它，所以不像放进 SM_LOGON 那样会抹掉服务端刚下发的等级/属性。
        _ui?.ResetItemsFull();
        // 台湾 ClMain.pas@925 `AreaStateValue := 0`：与 @873 `Myself := nil`、@875 `FillChar(UseItems...)`
        // 在同一个重置方法体内，所以退回选角或断线重连时必须一并清掉，
        // 否则会带着上一张地图的区域状态图标（Prguse.wil[150]）进新场景。
        _areaStateValue = 0;
        // 台湾 ClMain.pas@2871 `Myself := nil`：TMyself 实例本身被丢掉，下次 SM_LOGON 由
        // PlayScn.pas@1979 重建，死亡标志/当前动作/动画帧全部从零。本地 _player 原先不置空，
        // 跨登录复用同一个实例，_dead 永远留着 —— 死亡后小退重进是「画面还灰着、人也走不动」的根因。
        _player = null;
        _myRecog = -1;
        _focusRecog = 0;        // ClMain.pas@887 FocusCret := nil
        _magicTargetRecog = 0;  // ClMain.pas@889 MagicTarget := nil
        _me = null;                  // 台湾 @2871 Myself := nil：置空，不是「新建一个空对象」
        _ui?.SetMe(null);            // 面板存的是拷贝，必须一起置空，否则它继续画上一个角色     // Myself := nil ��?回登录链后不残留上一角色的属��?
    }

    /// <summary>
    /// 台湾 ClMain.pas@2750-2790 CmdTimerTimer（Interval=1000）拆成的两段��?
    /// 配合 @2953-2965 CSocketDisconnect ��?`if SoftClosed then ActiveCmdTimer(tcReSelConnect)`��?
    ///   tcSoftClose    @2754-2759：CmdTimer.Enabled:=FALSE; CSocket.Socket.Close;
    ///   tcReSelConnect @2760-2781：ResetGameVariables; ChangeScene(stSelectChr);
    ///                              ConnectionStep:=cnsReSelChr; 重连 SelChrAddr/Port
    /// 连上��?CSocketConnect @2935-2938：Interval:=1 ��?tcFastQueryChr ��?SendQueryChr��?
    /// 本地原先同步做完这两段，服务端还没把角色下线存档就收��?CM_QUERYCHR，于是不��?SM_QUERYCHR��?
    /// </summary>
    private void StepSoftClose()
    {
        if (_softCloseStage == 0 || Environment.TickCount64 < _softCloseAt) return;

        if (_softCloseStage == 1)                       // tcSoftClose
        {
            _softCloseStage = 2;
            _softCloseAt = Environment.TickCount64 + 1000;
            _net?.Close();
            Log($"[AppLogout] t={Environment.TickCount64 - _softCloseT0}ms tcSoftClose 关闭游戏服连。" +
                "（台ClMain@2755-2759）");
            return;
        }

        _softCloseStage = 0;                            // tcReSelConnect
        _inGame = false;
        ResetGameVariablesLocal();
        _login?.ReturnToSelectChr();                    // DScreen.ChangeScene(stSelectChr)
        if (!string.IsNullOrEmpty(_selAddr) && _selPort > 0)
        {
            _net?.SwitchToSelChr(_selAddr, _selPort);   // 重连选角��?+ ConnectionStep := cnsReSelChr
            Log($"[AppLogout] t={Environment.TickCount64 - _softCloseT0}ms tcReSelConnect 已回角色场景。" +
                $"重连 {_selAddr}:{_selPort}（台ClMain@2760-2781）");
        }
        else
            Log($"[AppLogout] t={Environment.TickCount64 - _softCloseT0}ms tcReSelConnect：SelChrAddr 缺失" +
                "（mirsetup.ini 未读），仅回场景不重。");
    }

    // ---- 台湾 ClMain.pas@1622-1754 ProcessActionMessages 的输入状��?----
    /// <summary>鼠标点出来的目标格（台湾 TargetX/TargetY）；-1 = 没有目标</summary>
    private int _pTargetX = -1;
    private int _pTargetY = -1;
    /// <summary>ChrAction：true=caRun（奔跑），false=caWalk</summary>
    private bool _pRunStep;
    /// <summary>台湾 RunReadyCount（@1695-1723：起跑要先等一帧再走）</summary>
    private int _runReadyCount;
    /// <summary>台湾 LastMoveTime（@1679/@1702，毫秒）</summary>
    private double _lastMoveTime;
    /// <summary>台湾 LatestHitTime / LastAttackTime（@2437/@2439，毫秒）</summary>
    private double _latestHitTime;
    private double _lastAttackTime;
    /// <summary>台湾 BoNextTimeFireHit / BoNextTimePowerHit（@2416/@2420；由 SM_ALLOWPOWERHIT@715 等置位）</summary>
    private bool _boNextTimeFireHit;
    private bool _boNextTimePowerHit;
    /// <summary>台湾 BoCanWideHit / BoCanCrossHit / BoCanLongHit（剑术技能开关，��?GetMagicByKey/等级更新��?/summary>
    private bool _boCanWideHit;
    private bool _boCanCrossHit;
    private bool _boCanLongHit;
    /// <summary>台湾 DupSelection（@2473：右键每按一��?+1，用于叠人轮选）</summary>
    private int _dupSelection;
    /// <summary>台湾 TargetCret：当前锁定的攻击目标</summary>
    private RemoteActor _targetCret;
    /// <summary>
    /// 台湾 BoAutoDig（@2519/@2463）：镐挖掘后的自动挖掘标��?/summary>
    private bool _boAutoDig;
    /// <summary>
    /// 台湾全局 <c>SoundUtil.Sound</c> 引擎 + <c>SoundList</c> 索引表（SoundUtil.pas@155-207）。
    /// 素材 Data\wav\*，由 LoadContent 里 LoadSoundList 建立索引。
    /// </summary>
    private SoundSystem _snd;
    /// <summary>音效用到的随机源（台湾 RunActSound@2012 <c>Random(8) = 1</c>）。</summary>
    private static readonly Random Rnd = new Random();
    /// <summary>台湾点商人（@2549-2553 CM_CLICKNPC）的节流时间戳：按住拖动鼠标时台��?MouseMove 会重复触��?
    /// MouseDown，若不加节流同一商人会被连续发包（服务端 ClientMsgCount 连点会判加速断开）��?/summary>
    private double _lastNpcClickTime;

    // ---- 台湾 ActionLock / LastHitTime（ClMain.pas@3158-3168、@3536-3594��?---
    private bool _actionLock;
    private double _actionLockTime;
    private double _lastHitTime;

    /// <summary>台湾 SendActMsg@3158：MakeDefaultMsg(ident, MakeLong(x,y), 0, dir, 0) + ActionLock + SendCount��?/summary>
    private void SendActMsg(ushort ident, int x, int y, int dir)
    {
        _net?.SendClientMessage(ident, (x & 0xFFFF) | ((y & 0xFFFF) << 16), 0, (ushort)(dir & 0xFFFF), 0);
        Diag($"[net] ActMsg id={ident} ({x},{y}) dir={dir}");
        _actionLock = true;                          // @3160
        _actionLockTime = _totalMs;                  // @3161 GetTickCount
    }

    // ---- 台湾 Actor.pas@904-1204 ��?actor 消息队列（Myself 专用��?---
    /// <summary>台湾 TChrMsg：一��?actor 动作消息（协议号 + 目标��?+ 方向 + 魔法参数）��?/summary>
    private struct SelfMsg
    {
        public ushort Ident;
        public int X, Y, Dir;
        /// <summary>CM_SPELL ��?MagicId（台��?msg.feature 指向 UseMagicInfo，本地改��?MagicId）��?/summary>
        public int MagicId;
        /// <summary>CM_SPELL 的目��?actor Recog（台��?msg.state）��?/summary>
        public int TargId;
    }

    /// <summary>台湾 Myself.MsgList（Actor.pas@917）��?/summary>
    private readonly List<SelfMsg> _selfMsgs = new List<SelfMsg>();
    /// <summary>台湾 Myself.RealActionMsg（Actor.pas@1118）：ReadyAction 记下的待发动作��?/summary>
    private SelfMsg? _realActionMsg;

    /// <summary>台湾 TActor.SendMsg@904-918：只挂到队列尾��?/summary>
    private void SelfSendMsg(ushort ident, int x, int y, int dir, int magicId = 0, int targId = 0)
        => _selfMsgs.Add(new SelfMsg { Ident = ident, X = x, Y = y, Dir = dir, MagicId = magicId, TargId = targId });

    /// <summary>台湾 TActor.UpdateMsg@925-938：Myself 先清掉队列里未发��?3000..3099 与同 ident，再挂尾��?/summary>
    private void SelfUpdateMsg(ushort ident, int x, int y, int dir, int magicId = 0, int targId = 0)
    {
        _selfMsgs.RemoveAll(m => (m.Ident >= 3000 && m.Ident <= 3099) || m.Ident == ident);
        SelfSendMsg(ident, x, y, dir, magicId, targId);
    }

    /// <summary>台湾 TActor.ProcMsg@1209-1215：CurrentAction != 0 时停住，不取新消息��?/summary>
    private void SelfProcMsg()
    {
        while (_selfMsgs.Count > 0 && _player != null && _player.CanNextAction)
        {
            SelfMsg msg = _selfMsgs[0];
            _selfMsgs.RemoveAt(0);
            ReadySelfAction(msg);
        }
    }

    /// <summary>
    /// 台湾 TActor.ReadyAction@1095-1187（Myself 分支）：CM_* 先记��?RealActionMsg��?
    /// 再把 Ident-3000 转成对应 SM_* 落到本地角色（位��?/ 方向 / 动作帧）��?
    /// </summary>
    private void ReadySelfAction(SelfMsg msg)
    {
        if (msg.Ident == MsgId.CM_WALK && !CanWalkCell(msg.X, msg.Y)) return;   // @1096-1098
        if (msg.Ident == MsgId.CM_RUN && !CanWalkCell(msg.X, msg.Y)) return;    // @1099-1101

        switch (msg.Ident)
        {
            case MsgId.CM_TURN:
            case MsgId.CM_WALK:
            case MsgId.CM_SITDOWN:
            case MsgId.CM_RUN:
            case MsgId.CM_HIT:
            case MsgId.CM_POWERHIT:
            case MsgId.CM_LONGHIT:
            case MsgId.CM_WIDEHIT:
            case MsgId.CM_CROSSHIT:
            case MsgId.CM_HEAVYHIT:
            case MsgId.CM_BIGHIT:
                _realActionMsg = msg;                                            // @1118
                msg.Ident = (ushort)(msg.Ident - 3000);                           // @1119
                break;
            case MsgId.CM_FIREHIT:
                _realActionMsg = msg;                                            // @1133
                msg.Ident = MsgId.SM_FIREHIT;                                     // @1134
                break;
            case MsgId.CM_SPELL:
                _realActionMsg = msg;                                            // @1138
                msg.Ident = (ushort)(msg.Ident - 3000);                            // @1141
                break;
        }

        ApplySelfAction(msg);                                                    // @1149-1187
    }

    /// <summary>台湾 ReadyAction@1150-1187：把 SM 动作落到本地角色（XX/YY/Dir + CurrentAction + 帧）��?/summary>
    private void ApplySelfAction(SelfMsg msg)
    {
        switch (msg.Ident)
        {
            case MsgId.SM_TURN:
                if (!_player.IsMoving) _player.Dir = msg.Dir & 7;                 // @1179-1181
                break;

            case MsgId.SM_WALK:
            case MsgId.SM_RUSH:
            case MsgId.SM_RUSHKUNG:
            case MsgId.SM_RUN:
            case MsgId.SM_BACKSTEP:
                PlaceSelf(msg.X, msg.Y, msg.Dir & 0xFF);                          // @1179-1181（内部按距离播步进动��?+ 跟相机）
                break;

            case MsgId.SM_SITDOWN:
                _player.Sitdown();
                break;

            case MsgId.SM_HIT:
            case MsgId.SM_POWERHIT:
            case MsgId.SM_LONGHIT:
            case MsgId.SM_WIDEHIT:
            case MsgId.SM_CROSSHIT:
            case MsgId.SM_FIREHIT:
            {
                // 台湾 Actor.pas@1178-1182 `else begin XX:=msg.x; YY:=msg.y; Dir:=msg.dir end`
                // 这类动作也会改写朝向；@2520 CalcActorFrame 开头每次都 BoHitEffect := FALSE
                _player.BoHitEffect = false;
                _player.HitEffectNumber = 0;
                _player.Dir = msg.Dir & 7;
                _player.PlayOnce(HumPlayer.ActionKind.Attack);
                // 台湾 Actor.pas@2650-2675：SM_POWERHIT=1 / SM_LONGHIT=2 / SM_WIDEHIT=3
                //                       SM_FIREHIT=4 / SM_CROSSHIT=6，均附带 MagLight := 2
                int hitNo = 0;
                switch (msg.Ident)
                {
                    case MsgId.SM_POWERHIT: hitNo = 1; break;   // @2650-2654
                    case MsgId.SM_LONGHIT:  hitNo = 2; break;   // @2655-2659
                    case MsgId.SM_WIDEHIT:  hitNo = 3; break;   // @2660-2664
                    case MsgId.SM_FIREHIT:  hitNo = 4; break;   // @2665-2669
                    case MsgId.SM_CROSSHIT: hitNo = 6; break;   // @2671-2675
                }
                if (hitNo > 0)
                {
                    _player.BoHitEffect = true;
                    _player.MagLight = 2;
                    _player.HitEffectNumber = hitNo;
                    _player.HitEffectTick = Environment.TickCount;
                    Diag("[HitEff] self " + msg.Ident + " n=" + hitNo + " dir=" + _player.Dir);
                }
                break;
            }

            case MsgId.SM_HEAVYHIT:
                // 台湾 @2678-2687 HA.ActHeavyHit(start 264 / frame 6 / skip 2 / ftime 90) —��?与普通攻击不同帧��?
                _player.Dir = msg.Dir & 7;
                _player.PlayOnce(HumPlayer.ActionKind.HeavyHit);
                break;

            case MsgId.SM_BIGHIT:
                // 台湾 @2688-2697 HA.ActBigHit(start 328 / frame 8 / skip 0 / ftime 70)
                _player.Dir = msg.Dir & 7;
                _player.PlayOnce(HumPlayer.ActionKind.BigHit);
                break;

            case MsgId.SM_SPELL:
                // 台湾 @1162-1177 `SM_SPELL: begin Dir := msg.dir; ... end` —��?施法必须转向施法方向��?
                // 之前��?PlayOnce 不设 Dir，会朝上一个方向做施法动作（看起来「动作不对」）��?
                _player.Dir = msg.Dir & 7;
                // 台湾 UseMagicSpell@2145 `pmag.MagicSerial := magic_id`（SM_SPELL 的 body 整数）；
                // 本人这条消息里就是 SelfMsg.MagicId。SetSound@1877-1881 用它算三段音。
                _player.MagicSerial = msg.MagicId;
                _player.PlayOnce(HumPlayer.ActionKind.Spell);
                break;

            case MsgId.SM_STRUCK:
                _player.PlayOnce(HumPlayer.ActionKind.Struck);
                break;
        }
    }

    /// <summary>台湾 ClMain.pas@1730-1745：把 RealActionMsg 真正发出去（每帧 ProcessActionMessages 末尾）��?/summary>
    private void FlushRealActionMsg()
    {
        if (_realActionMsg == null) return;
        SelfMsg ra = _realActionMsg.Value;
        _realActionMsg = null;
        if (ra.Ident == 0) return;

        if (ra.Ident == MsgId.CM_SPELL)                                        // @1734-1739 SendSpellMsg
        {
            int recog = (ra.X & 0xFFFF) | ((ra.Y & 0xFFFF) << 16);
            _net?.SendClientMessage(MsgId.CM_SPELL, recog,
                                    (ushort)(ra.TargId & 0xFFFF),
                                    (ushort)(ra.MagicId & 0xFFFF),
                                    (ushort)((ra.TargId >> 16) & 0xFFFF));
            Diag($"[net] SpellMsg magic={ra.MagicId} ({ra.X},{ra.Y}) targid={ra.TargId}");
        }
        else
            SendActMsg(ra.Ident, ra.X, ra.Y, ra.Dir);                          // @1741-1744
    }

    /// <summary>台湾 ServerAcceptNextAction@3536-3547 原文 1:1：ActionLock 期间不放行��?
    /// 锁着超过 <c>10 * 1000</c> ms 才清锁（@3541-3544）；且清锁当��?*仍返��?FALSE**��?
    /// 因为 @3545 ��?<c>Result := FALSE</c> 落在 <c>if ActionLock then</c> 块内、在超时判断之后��?
    /// 本地曾收窄到 350ms 并在清锁当次放行，属偏离原文；回执链路已确认打��?
    /// （MirSocket@674-680 ��?'+' ��?��?OnCheckCode ��?HandleCheckCode@1088-1091 清锁），故恢复原值��?/summary>
    private bool ServerAcceptNextAction()
    {
        if (_actionLock)
        {
            if (_totalMs - _actionLockTime > 10 * 1000)                            // @3541
            {
                _actionLock = false;                                              // @3542
                Log("[act] ActionLock 超时 10s 兜底解锁（未收到 +GOOD/+FAIL）");
            }
            return false;                                                         // @3545 Result := FALSE（在 if ActionLock 内）
        }
        return true;
    }

    /// <summary>台湾 CanNextAction and ServerAcceptNextAction 的合体判定（@1633/@2414/@2528/@2574）��?/summary>
    private bool CanActNow() => _player != null && _player.CanNextAction && ServerAcceptNextAction();

    /// <summary>台湾 CanNextHit@3560-3574：攻速节流（1400 - min(370, Level×14) - min(800, ��?HitSpeed×60) ms）��?/summary>
    private bool CanNextHit()
    {
        int levelfast = Math.Min(370, _me.Level * 14);                    // @3564
        levelfast = Math.Min(800, levelfast + _me.HitSpeed * 60);         // @3565 Myself.HitSpeed（TActor 攻速偏移，不是敏捷 SpeedPoint��?
        // @3566-3568：手上负重超上限 ��?攻速砍 1500ms（台��?BoAttackSlow ��?Move@2205-2207 置位��?
        // 判据就是 Abil.HandWeight > Abil.MaxHandWeight，这里按同一判据现算，语义等价）
        int nexthit = (_me.HandWeight > _me.MaxHandWeight) ? 1400 - levelfast + 1500 : 1400 - levelfast;
        if (nexthit < 0) nexthit = 0;
        if (_totalMs - _lastHitTime > nexthit)                            // @3570
        {
            _lastHitTime = _totalMs;                                      // @3571
            return true;
        }
        return false;
    }

    // ---- 台湾 CheckSpeedHack@3726-3767 状态（FirstServerTime / FirstClientTime 声明��?Game1.GameMsg.cs��?----
    private int _timeFakeDetectCount;

    /// <summary>台湾 CheckSpeedHack@3726-3767：客户端本地计时比服务器��?&gt;3 秒累��?5 ��?��?关客户端��?/summary>
    private void CheckSpeedHack(int rtime)
    {
        int now = Environment.TickCount;
        if (_firstServerTime > 0)
        {
            if (now - _firstClientTime > 60 * 60 * 1000)                   // @3732
            {
                _firstServerTime = rtime;
                _firstClientTime = now;
            }
            int cltime = now - _firstClientTime;                          // @3737
            int svtime = rtime - _firstServerTime;                        // @3738
            if (cltime > svtime + 3000)                                   // @3740
            {
                _timeFakeDetectCount++;                                   // @3741
                if (_timeFakeDetectCount > 5)                             // @3742
                {
                    Log("[SpeedHack] CODE=10000 连接情况很差或系统不稳定 关闭客户。");   // @3746-3750
                    Exit();
                }
            }
            else _timeFakeDetectCount = 0;                                // @3754
        }
        else
        {
            _firstServerTime = rtime;                                     // 首帧对齐基准
            _firstClientTime = now;
        }
    }

    /// <summary>台湾 ClMain.pas@3788-3817��?+' 前缀 checkcode 帧（剑术开��?/ ActionLock 解除 / 速度校验）��?/summary>
    private void HandleCheckCode(string tagstr, string data)
    {
        switch (tagstr)
        {
            case "PWR": _boNextTimePowerHit = true; break;                // @3791
            case "LNG": _boCanLongHit = true; break;                      // @3792
            case "ULNG": _boCanLongHit = false; break;                    // @3793
            case "WID": _boCanWideHit = true; break;                      // @3794
            case "UWID": _boCanWideHit = false; break;                    // @3795
            case "CRS": _boCanCrossHit = true; break;                     // @3796
            case "UCRS": _boCanCrossHit = false; break;                   // @3797
            case "FIR":                                                   // @3798-3801
                _boNextTimeFireHit = true;
                _latestFireHitTime = _totalMs;
                break;
            case "UFIR": _boNextTimeFireHit = false; break;               // @3803
            case "GOOD":                                                  // @3804-3807
                _actionLock = false;
                Log("[act] +GOOD ActionLock 解除");
                break;
            case "FAIL":                                                  // @3808-3812 ActionFailed
                _actionLock = false;
                _pTargetX = -1;
                _pTargetY = -1;
                Log("[act] +FAIL ActionFailed，ActionLock 解除并清目标");
                break;
        }
        if (!string.IsNullOrEmpty(data))                                  // @3814-3816
            CheckSpeedHack(ParseIntOrZero(data));
    }

    private static int ParseIntOrZero(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int v;
        return int.TryParse(s.Trim(), out v) ? v : 0;
    }

    private void InitNet()
    {
        try
        {
            // 台湾 ClMain.pas@793-802：ini := TIniFile.Create('.\mirsetup.ini'); SERVERADDR := ini.ReadString('Setup','ServerAddr',SERVERADDR)
            string setupIni = Path.Combine(BaseDir, "mirsetup.ini");
            if (File.Exists(setupIni))
            {
                string addr = ReadSetupAddr(setupIni);
                if (!string.IsNullOrEmpty(addr)) _netAddr = addr;
            }

            _net = new MirSocket();
            _net.Step = ConnStep.Login;               // 台湾 @926 ConnectionStep := cnsLogin
            _net.OnMessage += OnNetMessage;
            _net.OnCheckCode += HandleCheckCode;      // 台湾 @3788-3817 '+' checkcode ��?
            _net.OnConnected += () => Log("[Net] 已连接登录网。");
            _net.OnDisconnected += () =>
            {
                Log("[Net] 连接已断开");
                // 台湾 ClMain.pas@2953-2965 CSocketDisconnect��?
                //    ServerConnected := FALSE;
                //    if (ConnectionStep = cnsLogin) and not BoWellLogin then begin
                //       FrmDlg.DMessageDlg ('Connection closed...', [mbOk]);   // @2958
                //       Close;                                                  // @2959
                //    end;
                // BoWellLogin 是「已发过 CM_IDPASSWORD」（@3032），所以这条等价于��?
                // 「客户端刚起来、用户还没点过提交就连不上」→ 提示后直接退客户端��?
                // 点过提交之后再断线不会弹这个框（台湾那边同样不弹）��?
                if (_net.Step == ConnStep.Login && !_login.BoWellLogin)
                    _login.ShowMessage("Connection closed...", exitAfterOk: true);
            };
            _login.Net = _net;
            Log("[Net] 协议自检 " + MirSocket.SelfTest());
            // 登录场景 Init 时网络层还没建，会造一条演示角色兜底；网络就绪后清掉，改成等真实的 SM_QUERYCHR(520)
            if (_net != null) _login.ClearChrs();
            _net.Connect(_netAddr, _netPort);
            Log($"[Net] 尝试连接 {_netAddr}:{_netPort}");
        }
        catch (Exception ex)
        {
            Log("[Net] 初始化异常：" + ex.Message);
            _net = null;
            if (_login != null) _login.Net = null;
        }
    }

    /// <summary>��?mirsetup.ini ��?[Setup]ServerAddr（Delphi TIniFile.ReadString，键名不区分大小写，文件��?ANSI/GBK）��?/summary>
    private static string ReadSetupAddr(string path)
    {
        try
        {
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            string[] lines = File.ReadAllLines(path, System.Text.Encoding.GetEncoding(936));
            bool inSetup = false;
            foreach (string raw in lines)
            {
                string s = raw.Trim();
                if (s.Length == 0 || s[0] == ';' || s[0] == '#') continue;
                if (s[0] == '[')
                {
                    inSetup = s.Substring(1, Math.Max(0, s.IndexOf(']') - 1)).Trim()
                                 .Equals("Setup", StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (!inSetup) continue;
                int eq = s.IndexOf('=');
                if (eq <= 0) continue;
                if (s.Substring(0, eq).Trim().Equals("ServerAddr", StringComparison.OrdinalIgnoreCase))
                    return s.Substring(eq + 1).Trim();
            }
        }
        catch { }
        return null;
    }

    /// <summary>
    /// 下行消息分派（对应台��?ClMain.pas 的两张消息表：登录段 @3885-3928��?
    /// 游戏��?@3978/@4958）��?
    /// </summary>
    private void OnNetMessage(MirMsg m)
    {
        // 台湾 ClMain.pas@4008-4021：MapMoving 期间只收 SM_CHANGEMAP（其余全��?exit），
        // SM_DAYCHANGING 也在 case 之外先行处理。这两条必须��?switch 之前��?
        if (HandleGamePrelude(m)) return;

        switch (m.Ident)
        {
            case MsgId.SM_VERSION_FAIL:            // 501 ��?ClMain.pas@3985-3992
                Log("[Net] SM_VERSION_FAIL 版本错误，点确定后退出客户端");
                _login?.HideLoginBox();
                _login?.ShowMessage("版本错误。请下载最新版本(http://www.2003m.com)", true);
                break;

            case MsgId.SM_PASSWD_SUCCESS:          // 502：台��?ClMain.pas@3841-4005 ��?Myself=nil 分支里根本没有它
                // （成功登录只��?SM_PASSOK_SELECTSERVER@529 驱动��?02 落到 else exit，客户端静默丢弃��?
                Log("[Net] SM_PASSWD_SUCCESS 台湾此处不处理，静默丢弃");
                break;

            case MsgId.SM_PASSOK_SELECTSERVER:     // 529 @3892 ��?ClientGetSelectServer@5352
                {
                    // @3894-3897：Recog 低字 = 账号剩余天数，高��?= 账号剩余小时；Param/Tag ��?IP 剩余天数/小时
                    int idDay = (int)(m.Head.Recog & 0xFFFF);
                    int idHour = (int)((m.Head.Recog >> 16) & 0xFFFF);
                    int ipDay = m.Head.Param;
                    int ipHour = m.Head.Tag;
                    Log($"[Net] SM_PASSOK_SELECTSERVER 账号通过 idDay={idDay} idHour={idHour} ipDay={ipDay} ipHour={ipHour}");
                    // @3908-3916：四条「剩余天��?小时」提示（台湾原文此处编码损坏成乱码，按语义复原；
                    // 只有计费服才会给出非 0 值，单机服恒��?0 不弹��?
                    if (idDay > 0) _login?.ShowMessage($"你的帐号剩余 {idDay} 天。");
                    else if (ipDay > 0) _login?.ShowMessage($"你的 IP 地址剩余 {ipDay} 天。");
                    else if (ipHour > 0) _login?.ShowMessage($"你的 IP 地址剩余 {ipHour} 小时。");
                    else if (idHour > 0) _login?.ShowMessage($"你的帐号剩余 {idHour} 小时。");
                    // @3917-3918：if not LoginScene.BoUpdateAccountMode then ClientGetSelectServer;
                    //   @5356 LoginScene.HideLoginBox;  @5358 FrmDlg.ShowSelectServerDlg;
                    //   更新资料模式下不进选服，等 SM_UPDATEID_SUCCESS/FAIL 再进��?
                    if (_login == null || !_login.BoUpdateAccountMode) _login?.ShowSelectServerDlg();
                    break;
                }

            case MsgId.SM_PASSWD_FAIL:             // 503 ��?@3863-3874
                {
                    // 台湾 @3865-3872：Recog 携带失败码，文案逐条对应��?\' 是台湾的分行符）
                    string why;
                    switch (m.Head.Recog)
                    {
                        case -1: why = "输入密码错误。"; break;
                        case -2: why = "连续三次输入密码错误，\n你将在一段时间内无法再次连接。"; break;
                        case -3: why = "这个帐号正在使用，或者是被异常的终止锁定\n请稍后再试。"; break;
                        case -4: why = "这个帐户不能正确访问。\n请改变帐\n或者申请付费注册。"; break;
                        case -5: why = "这个帐户被禁止使用了"; break;
                        default: why = "ID不存在或未知错误。"; break;
                    }
                    Log($"[Net] SM_PASSWD_FAIL Recog={m.Head.Recog} {why}");
                    // @3866-3871 FrmDlg.DMessageDlg(why, [mbOk]) ��?本地通用消息��?
                    _login?.ShowMessage(why);
                    // @3873 LoginScene.PassWdFail：输入框重新可见 + 焦点��?EdId
                    _login?.PassWdFail();
                }
                break;

            case MsgId.SM_NEWID_SUCCESS:           // 504 ��?ClMain.pas@3843-3849
                // @3844 FrmDlg.DMessageDlg('你的帐号已经建立��?\ 请妥善保��?..', [mbOk])
                Log("[Net] SM_NEWID_SUCCESS 账号建立成功");
                _login?.ShowMessage(
                    "你的帐号已经建立\n 请妥善保管你的帐户和密码，\n"
                  + "并且不要因任何原因把它们告诉任何其他人。\n 如果忘记了密码，\n"
                  + "你可以通过我们的主页重新找回它。\n(http://www.2003m.com)");
                break;

            case MsgId.SM_NEWID_FAIL:              // 505 ��?ClMain.pas@3850-3862
                {
                    // @3853-3861：Recog 0=账号已被占用（回填重填）��?2=名字被禁；其��?格式/写入失败
                    string why;
                    switch (m.Head.Recog)
                    {
                        case 0:
                            why = "\"" + (_net != null ? _net.MakeNewId : string.Empty)
                                + "\"这个帐号正在被其他的玩家使用了。\n请使用一个不同的名字。";
                            break;
                        case -2:
                            why = "在本服务器下, 这个新名字禁止使用。\n请联系我们。";
                            break;
                        default:
                            why = "建立ID失败，请确认它没有包含空\n特殊字符，或难以辨认的字符。";
                            break;
                    }
                    Log($"[Net] SM_NEWID_FAIL Recog={m.Head.Recog} {why}");
                    _login?.ShowMessage(why);
                    // @3860 LoginScene.NewIdRetry(FALSE)：账号已被占用，把其余字段回填补��?
                    if (m.Head.Recog == 0) _login?.NewIdRetry(false);
                }
                break;

            case MsgId.SM_CHGPASSWD_SUCCESS:       // 506 ��?ClMain.pas@3958-3961
                Log("[Net] SM_CHGPASSWD_SUCCESS 密码变更成功");
                _login?.ShowMessage("密码变更成功。");
                break;

            case MsgId.SM_CHGPASSWD_FAIL:          // 507 ��?ClMain.pas@3962-3969
                {
                    string why;
                    switch (m.Head.Recog)
                    {
                        case -1: why = "密码错误。不能进行密码变更。"; break;
                        case -2: why = "帐户被锁定。请稍后再试。"; break;
                        default: why = "密码少于4你不能改变它。"; break;
                    }
                    Log($"[Net] SM_CHGPASSWD_FAIL Recog={m.Head.Recog} {why}");
                    _login?.ShowMessage(why);
                }
                break;

            case MsgId.SM_SELECTSERVER_OK:         // 530 ��?@3928 ClientGetPasswdSuccess
                {
                    string addr, sp;
                    string str = EdCode.DecodeString(m.Body);
                    // 台湾 @5317-5350：DecodeString(body) 后按 '/' 切成 runaddr / runport / certifystr
                    // 服务��?LMain.pas@1211 就是 EncodeString(runaddr + '/' + port + '/' + certification)
                    sp = MirSocket.GetValidStr3(str, out addr, '/');          // addr=runaddr，sp 剩下 "runport/cert"
                    string portStr;
                    string certStr = MirSocket.GetValidStr3(sp, out portStr, '/');   // portStr=runport，certStr=cert
                    int port = 0;
                    int.TryParse(portStr, out port);
                    int cert = 0;
                    int.TryParse(certStr, out cert);
                    // 服务��?LMain.pas@1209 同时��?Certification 放进 msg.Recog，body 第三段也有一份，任取其一
                    if (cert == 0) cert = (int)(m.Head.Recog & 0xFFFF);
                    if (_net != null && cert != 0) _net.Certification = cert;
                    Log($"[Net] SM_SELECTSERVER_OK 选角{addr}:{port} cert={cert}");
                    // 台湾 ClientGetPasswdSuccess：端点改��?+ ConnectionStep := cnsSelChr
                    //   （cnsSelChr 的连上回调里 LoginScene.OpenLoginDoor + 查询角色��?
                    _net?.SwitchToSelChr(addr, port);
                    _selAddr = addr;
                    _selPort = port;
                    _login?.OpenLoginDoor();
                    break;
                }

            case MsgId.SM_NEEDUPDATE_ACCOUNT:      // 531 ��?ClMain.pas@3877-3880 / ClientGetNeedUpdateAccount@5361
                {
                    // DecodeBuffer (body, @ue, sizeof(TUserEntryInfo)) ��?LoginScene.UpdateAccountInfos (ue)
                    byte[] raw = EdCode.Decode6BitBuf(m.Body, UserEntryPack.INFO_SIZE);
                    UserEntry ue = UserEntryPack.UnpackInfo(raw);
                    Log($"[Net] SM_NEEDUPDATE_ACCOUNT 要求补填资料 id={ue.LoginId} name={ue.UserName}");
                    _login?.UpdateAccountInfos(ue);
                    break;
                }

            case MsgId.SM_UPDATEID_SUCCESS:        // 532 ��?ClMain.pas@3881-3901
                // 台湾原文此处把后半段文案重复拼接了一次（历史瑕疵），本地保留完整语义、去掉重��?
                Log("[Net] SM_UPDATEID_SUCCESS 帐户资料已更。");
                _login?.ShowMessage(
                    "你的帐户现在已经更新.\n请妥善保管你的帐户和密码。\n"
                  + "并且不要因任何原因把它们告诉任何其他人。\n如果忘记了密码，\n"
                  + "你可以通过我们的主页重新找回它。\n(http://www.2003m.com)");
                _login?.ShowSelectServerDlg();          // @3902 ClientGetSelectServer
                break;

            case MsgId.SM_UPDATEID_FAIL:           // 533 ��?ClMain.pas@3903-3907
                Log("[Net] SM_UPDATEID_FAIL 更新帐户失败");
                _login?.ShowMessage("更新帐户失败。");
                _login?.ShowSelectServerDlg();          // ClientGetSelectServer
                break;

            case MsgId.SM_PASSOK_WRONGSSN:         // 534 ��?ClMain.pas@3919-3922
                Log("[Net] SM_PASSOK_WRONGSSN 身份证号码无。");
                _login?.ShowMessage("你的居民身份证号码无效。");
                break;

            case MsgId.SM_NOT_IN_SERVICE:          // 535 ��?ClMain.pas@3923-3926
                // 台湾原文逐字如此��?我们正在服务"，疑��?停止服务"的表述错误）��?:1 保留
                Log("[Net] SM_NOT_IN_SERVICE 服务状态提。");
                _login?.ShowMessage("我们正在服务欲了解更多信息，请参阅网站公告。");
                break;

            case MsgId.SM_QUERYCHR:                // 520 ��?ClientGetReceiveChrs@5369
                Log("[Net] SM_QUERYCHR 填充角色。");
                _login?.ReceiveChrs(m.Body);
                break;

            case MsgId.SM_QUERYCHR_FAIL:           // 527 ��?ClMain.pas@3913-3921
                // DoFastFadeOut / DoFadeIn / DoFadeOut := FALSE; DMessageDlg; Close
                Log("[Net] SM_QUERYCHR_FAIL 服务器认证失败，点确定后退出客户端");
                _login?.ShowMessage("这个帐号不可服务器认正失败。", true);
                break;

            case MsgId.SM_NEWCHR_SUCCESS:          // 521 ��?ClMain.pas@3923-3926
                Log("[Net] SM_NEWCHR_SUCCESS 重新查询角色");
                _net?.SendQueryChr();
                break;

            case MsgId.SM_NEWCHR_FAIL:             // 522 ��?ClMain.pas@3927-3939
                {
                    string why;
                    switch (m.Head.Recog)
                    {
                        case 2: why = "[failure] 这个名字已经存在。"; break;
                        case 3: why = "[Failure] 你只能为一个帐户设两个角色。\n请和游戏管理员联系。"; break;
                        case 4: why = "[failure] 角色建立失败Error=4"; break;
                        default: why = "[Failure] 未知的错误请写信给: support@2003m.net"; break;
                    }
                    Log($"[Net] SM_NEWCHR_FAIL Recog={m.Head.Recog} {why}");
                    _login?.ShowMessage(why);
                }
                break;

            case MsgId.SM_DELCHR_SUCCESS:          // 523 ��?ClMain.pas@3945-3948
                Log("[Net] SM_DELCHR_SUCCESS 重新查询角色");
                _net?.SendQueryChr();
                break;

            case MsgId.SM_DELCHR_FAIL:             // 524 ��?ClMain.pas@3949-3952
                Log("[Net] SM_DELCHR_FAIL 删除角色失败");
                _login?.ShowMessage("[Failure] 删除角色失败，Email: 2003m@2003m.com");
                break;

            case MsgId.SM_STARTFAIL:               // 526 ��?ClMain.pas@3977-3984
                Log("[Net] SM_STARTFAIL 服务器满员，点确定后退出客户端");
                _login?.HideLoginBox();
                _login?.ShowMessage("您选择的服务器用户满员。", true);
                break;

            case MsgId.SM_STARTPLAY:               // 525 ��?@3978 ClientGetStartPlay@5406
                {
                    string addr, sp;
                    string str = EdCode.DecodeString(m.Body);
                    sp = MirSocket.GetValidStr3(str, out addr, '/');
                    int port = 0;
                    int.TryParse(sp, out port);
                    Log($"[Net] SM_STARTPLAY 游戏{addr}:{port}（cnsPlay + SendRunLogin）");
                    // 台湾 ClMain.pas@5430-5433：ConnectionStep := cnsPlay;
                    //   ClearBag; DScreen.ClearChatBoard; DScreen.ChangeScene(stLoginNotice);
                    // 这两句必须在切场景之前。不清的话「小退 ��?重新进游戏」时��?
                    // 服务端每次登录都会重发那三条系统消息，聊天板里就出现两份甚至多份��?
                    _ui?.ClearBag();                 // ClFunc.pas@141-147��?2 格只��?S.Name
                    ClearChatBoardLocal();           // DrawScrn：ChatStrs/Top 全清
                    // 台湾 @5429-5435：先 ChangeScene(stLoginNotice)，WaitAndPass(500) 后才 SendRunLogin��?
                    // 连接与发包都交给 OnServerStartPlay 里的 500ms 计时去触��?
                    _login?.EnterNoticeScene(addr, port);
                    break;
                }

            case MsgId.SM_SENDNOTICE:              // 658 ��?@4958 ClientGetSendNotice
                {
                    // 公告正文来自服务端数据文件（Notice 一类），是本机 GBK，不��?big5 程序文案那条��?
                    string notice = EdCode.DecodeStringData(m.Body);
                    string head = notice.Length > 40 ? notice.Substring(0, 40) : notice;
                    head = head.Replace("\u001B", "<#27>").Replace("\r", "\\r").Replace("\n", "\\n");
                    Log($"[Net] SM_SENDNOTICE 公告正文（游戏内={_inGame}）len={notice.Length} 0{head} hex={HexHead(m.Body, 24)}");
                    if (_inGame)
                    {
                        // 台湾 @5988-5991：DialogSize := 2 ��?DMessageDlg(msgstr, [mbOk])
                        _ui.DialogSize = 2;
                        _ui.MessageDlg(notice, UiPanel.MB.Ok);
                    }
                    else _login?.SetNoticeText(notice);
                    break;
                }

            default:
                // 台湾 @5307-5309：未命中分支 ��?DScreen.AddSysMsg(Ident + ' : ' + body)��?
                // 本地先交给游戏段路由（ClMain.pas@4023-5311 ��?150 个分支），仍不命中才按台湾原样上屏��?
                if (HandleGameMessage(m)) break;
                AddSysMsg($"{m.Ident} : {m.Body}");
                Log($"[Net] 未处理消Ident={m.Ident} Param={m.Head.Param} Tag={m.Head.Tag}");
                break;
        }
    }

    /// <summary>��?LoginScene.Init 包一层：初始化异常不能把整个 Game.Run 带崩（否则进程直接退出，
    /// 日志停在素材加载最后一行，看起来像"无声退��?）。异常写进日志后按失败处理��?"/summary>
    private bool TryInitLogin()
    {
        try
        {
            return _login.Init(GraphicsDevice, _gdi, _chrSel, _progUse, _progUse2);
        }
        catch (Exception ex)
        {
            Log("[Login] Init 抛出异常。" + ex);
            return false;
        }
    }

    /// <summary>加载/切换地图（对应台��?TMap.LoadMap + 清理释放）：
    /// 释放旧地��?��?PeekInfo 显示尺寸 ��?全量加载 ��?相机回地图中��?��?动画/截图计数归零��?
    /// **缺图不许��?*：台��?TMap.LoadMap(@235-243) 本身不读文件，格子由 loadmapinfo(@118-135)
    /// 按可见区逐块取，且先 <c>if FileExists</c>，文件不在就 <c>Result := FALSE</c>��?
    /// 该块留空白格，地图整体照常可用。故这里缺图/坏图一律回落空白地图占位，
    /// 保证 <c>_map</c> 永不��?null（此��?_map=null 会让 Update ��?_map.Width 直接空引用崩进程）��?/summary>
    private void LoadMap(string mapName)
    {
        long _t0 = Environment.TickCount64;   // 计时探针：定位传送/切图卡顿
        _map = null;                          // 释放旧地图（cells 数组��?GC 回收，对应台��?Map.Free��?
        string path = Path.Combine(MapDir, mapName + ".map");
        int w = 0, h = 0;
        string title = "";
        MapFile loaded = null;
        try
        {
            if (!File.Exists(path))
            {
                // 台湾：FileExists 为假 ��?loadmapinfo 直接返回 FALSE，不抛异��?
                Log($"[Map] 地图文件缺失，按台湾语义用空白地图占位：{path}");
                if (mapName.Length != 0)
                {
                    var bytes = System.Text.Encoding.UTF8.GetBytes(mapName);
                    Log($"[Map] mapName 长度={mapName.Length} UTF8={BitConverter.ToString(bytes)}");
                }
            }
            else
            {
                var info = MapFile.PeekInfo(path);    // 先读头拿尺寸（对应台��?loadmapinfo��?
                w = info.Width; h = info.Height; title = info.Title;
                loaded = MapFile.Load(path);
            }
        }
        catch (Exception ex)
        {
            Log($"[Map] LoadMap 异常（按台湾语义降级为空白地图，不中断）：{ex.GetType().Name}: {ex.Message}");
            loaded = null;
        }

        if (loaded != null)
        {
            _map = loaded;
        }
        else
        {
            // 占位：宽高优先用文件头拿到的值，拿不到就��?700×700（与 0.map 同尺度，够跑��?
            _map = MapFile.Empty(w > 0 ? w : 700, h > 0 ? h : 700, title.Length != 0 ? title : "无地。");
            if (w <= 0 || h <= 0)
                Log($"[Map] 无法取得 {mapName}.map 尺寸，占700x700");
        }

        Log($"[Map] 加载 {mapName}.map {_map.Width}x{_map.Height}（{_map.Title}） 耗时={Environment.TickCount64 - _t0}ms");

        if (_player != null) // 切图后人物回地图中央，相机跟��?
        {
            _player.GridX = _map.Width / 2f;
            _player.GridY = _map.Height / 2f;
            _player.CancelMove(); // 清移动目��?
        }
        _player?.BindMap(_map); // 障碍/边界判定用当前地��?
        _camX = _map.Width * MapFile.UnitX / 2f - AnchorX;   // 相机回到地图中央（人物格中心落在 AnchorX/AnchorY��?
        _camY = _map.Height * MapFile.UnitY / 2f - AnchorY;
        _aniCount = 0;                        // 全局动画计数归零（台��?LoadMap 重置 CurUnit��?
        _frameNo = 0;
        SetTitle();                           // 窗口标题显示地图��?尺寸
        // 小地图（台湾 PlayScn.pas @1965-1971 SM_NEWMAP 分支）：记录地图序号��?
        // SendWantMiniMap 模拟服务端回包；若曾请求过小地图则保存样式、归零并重发
        if (_ui != null)
        {
            _ui.MapIdx = Array.IndexOf(_mapList, mapName);
            if (_ui.MapIdx < 0) _ui.MapIdx = 0;
            _ui.NotifyNewMap();
        }
    }

    /// <summary>窗口标题显示地图名与尺寸（对应台��?显示地图尺寸"��?"/summary>
    private void SetTitle()
    {
        string t = $"{_map.Title} {_map.Width}x{_map.Height}。";
        byte[] titleUtf8 = System.Text.Encoding.UTF8.GetBytes($"传奇2 客户端 - {t}\0");
        try { SDL_SetWindowTitle(Window.Handle, titleUtf8); } catch { }
    }

    // ================= 施法（台��?ClMain.pas @2054-2130 / ClFunc.pas @486-525��?================

    /// <summary>
    /// ClMain.pas @2054-2130 UseMagic：EffectType=0 走剑术路径（@2084 SendSpellMsg 只发 Dir 字节）；
    /// 否则走魔法路径（@2087-2122 算目标方��?瓦片坐标 + TUseMagicInfo(EffectNumber/MagicSerial) ��?CM_SPELL）��?
    /// 本地未接协议：发包处改为系统消息 + 控制台日志（与三十一-��?SendMagicKeyChange 的模拟方式一致）��?
    /// </summary>
    private void UseMagic(int tx, int ty, MagicInfo pcm)
    {
        if (pcm == null) return;   // @2059

        // 台湾 Actor.pas @2652-2739：施法时 MagLight := 2..4（多��?2，烈火类 4）；
        // THumActor.Light @2988-2997 ��?BoUseMagic 时取 max(ChrLight, MagLight)
        _player.MagLight = 2;

        // @2061：`(Def.Spell + Def.DefSpell <= Abil.MP) or (Def.EffectType = 0)` —��?剑术不吃 MP 也不检��?
        if (pcm.Spell + pcm.DefSpell <= _me.Mp || pcm.EffectType == 0)
        {
            if (pcm.EffectType == 0)   // @2062 剑术路径
            {
                // @2068-2072 MagicId=26（烈火剑法）10 秒内禁止再放
                if (pcm.MagicId == 26 && _totalMs - _latestFireHitTime < 10 * 1000) return;
                // @2074-2078 MagicId=27（野蛮冲撞）3 秒内禁止再放
                if (pcm.MagicId == 27 && _totalMs - _latestRushRushTime < 3 * 1000) return;

                // @2081-2085 500ms 施法节流 ��?SendSpellMsg(CM_SPELL, Myself.Dir{x}, 0, MagicId, 0)
                if (_totalMs - _latestSpellTime > 500)
                {
                    _latestSpellTime = _totalMs;   // @2082
                    _magicDelayTime = 0;           // @2083（原文注释掉 pcm.Def.DelayTime��?
                    // @2084 SendSpellMsg(CM_SPELL, Myself.Dir, 0, pcm.Def.MagicId, 0)
                    // ��?MakeDefaultMsg(CM_SPELL, MakeLong(Dir,0)=Dir, Loword(0)=0, Tag=MagicId, Series=0)
                    _net?.SendClientMessage(MsgId.CM_SPELL, _player.Dir, 0, (ushort)(pcm.MagicId & 0xFFFF), 0);
                    // 台湾 @2062-2085 剑术路径只做 MagicId 26/27 时间��?+ 500ms 节流 + SendSpellMsg��?*没有本地播动��?*��?
                    // 野蛮冲撞(MagicId 27) / 攻杀剑术(MagicId 26) 的身体动作完全由服务端回包驱��?
                    // （SM_RUSH ��?ActRushLeft/ActRushRight、SM_HEAVYHIT ��?ActHeavyHit）��?
                    // 本地原先在这里抢先播了一��?ActSpell(392)，被撞时先做施法起手动作再被服务端改成冲撞帧��?
                    // 看起来就是「野蛮冲撞动作不对」��?
                    Log($"[Magic] 剑术施法 {pcm.MagicName} magicId={pcm.MagicId} dir={_player.Dir} " +
                        $"（@2084 SendSpellMsg，TDefMagic.EffectType=0，动作由服务端回包驱动）");

                    // 服务端 ObjBase.pas@9415-9600 SpellXY 的 SWD_* 分支（SWD_LONGHIT=12 / SWD_WIDEHIT=25 /
                    // SWD_FIREHIT=26 / SWD_RUSHRUSH=27 / SWD_CROSSHIT=34）只做 SendSocket('+LNG'/'+WID'/'+FIR'/'+RR')
                    // 并置 BoAllow*Hit，**整条分支不发 RM_MAGICFIRE**；Magic.pas@532 的 DoSpell 开头
                    // 还有一句 `if IsSwordSkill(pum.MagicId) then exit;`，两道都短路。
                    // 台湾客户端剑术的 TDefMagic.EffectType = 0 = mtReady，NewMagic 走空 case 不绘制，
                    // 所以原版这一路只有举手动作 + MagLight 光晕。之前本地偷偷自播 mtype=0 是错的
                    // （会把 TDefMagic.Effect 当 GetEffectBase 索引画出无关帧，烈火「特效不对」就是它），已回退。
                    // 这里只打全字段日志，用来拿到服务端真实下发的 EffectType/Effect/Spell/DefSpell。
                    Log($"[MagicField] magicId={pcm.MagicId} name={pcm.MagicName} " +
                        $"effectType={pcm.EffectType} effect={pcm.Effect} spell={pcm.Spell} defSpell={pcm.DefSpell}");
                }
                else
                {
                    Log($"[Magic] 剑术 500ms 节流内（{_totalMs - _latestSpellTime:F0}ms），丢弃");
                }
            }
            else  // @2086 魔法路径
            {
                int tdir = GetFlyDirection(AnchorX, AnchorY - 1, tx, ty);   // @2087��?90/175 = 本地锚点，台湾屏幕角色位置）

                // @2088-2098 MagicTarget := FocusCret；本地无怪物/焦点，一律走 @2091-2093 鼠标格分��?
                int targx = (int)MathF.Floor((tx + _camX) / MapFile.UnitX);
                int targy = (int)MathF.Floor((ty + _camY) / MapFile.UnitY);
                int targid = 0;                                  // @2093
                // 台湾 @2088-2098：MagicTarget := FocusCret（IsValidActor 才留），非空时
                // targx/targy 取目标格、targid 取目标 RecogId；空时 targid := 0、坐标取鼠标格。
                // 本地原来恒 targid=0，于是服务端下发的 SM_MAGICFIRE body(Target) 永远是 0，
                // 客户端 TargetActor=nil，TMagicEff.Shift@549 `if crash and (TargetActor <> nil)`
                // 不成立 → 灵魂火符飞到目标只循环飞行帧、不切爆炸段，看起来「一直在空中飘」。
                RemoteActor magicTarget = _targetCret;
                if (magicTarget == null || magicTarget.Dead) magicTarget = FindActorAtPixel(tx, ty);
                if (magicTarget != null && magicTarget.Dead) magicTarget = null;
                if (magicTarget != null && magicTarget.Recog == _myRecog) magicTarget = null;
                if (magicTarget != null)
                {
                    targx = magicTarget.X;
                    targy = magicTarget.Y;
                    targid = magicTarget.Recog;
                }
                // 台湾 ClMain.pas@2088-2090：MagicTarget := FocusCret; if not IsValidActor then nil;
                // 这条全局指针只有本人施法才写（别人的施法目标不写），@1608 用它把目标角色提亮。
                _magicTargetRecog = (magicTarget != null) ? magicTarget.Recog : 0;

                // @2099 CanNextAction and ServerAcceptNextAction（本地无动作锁，恒真��?
                _latestSpellTime = _totalMs;              // @2100
                _magicDelayTime = 200 + pcm.DelayTime;    // @2106
                // @2109-2114：这��?MagicId��?/12/14..19/21/25/26/28..31）不更新 LatestMagicTime��?
                // 本地演示 MagicId=1..8 均不在名��?��?��?else 分支更新
                _latestMagicTime = _totalMs;              // @2113
                // @2117-2120 MagicPKDelayTime：无 MagicTarget ��?0（有目标��?Race=0 ��?300+Random(1100)��?
                // @2122 Myself.SendMsg(CM_SPELL, targx, targy, tdir, Integer(pmag), targid, '', 0)
                // Actor.pas@1138-1141 ReadyAction：RealActionMsg.Dir := pmag.MagicSerial（MagicId 覆盖 dir），
                // 随后 ClMain.pas@1734-1739 SendSpellMsg(CM_SPELL, X=targx, Y=targy, Dir=MagicSerial, State=targid)
                // ��?MakeDefaultMsg(CM_SPELL, MakeLong(targx,targy), Loword(targid), Tag=MagicSerial, Hiword(targid))
                SelfSendMsg(MsgId.CM_SPELL, targx, targy, tdir, pcm.MagicId, targid);  // @2122 Myself.SendMsg
                Log($"[Magic] 魔法施法 {pcm.MagicName} {targx},{targy}) tdir={tdir} " +
                    $"MagicDelayTime={_magicDelayTime}（@2122 CM_SPELL）");
            }
        }
        else
        {
            AddSysMsg("没有足够的魔法点数。");   // @2128 Dscreen.AddSysMsg —— 左上角绿字黑边
            Log($"[Magic] MP 不足：Spell={pcm.Spell}+DefSpell={pcm.DefSpell} > Mp={_me.Mp}");
        }
    }

    // ================= 台湾 PlayScene.GetAttackFocusCharacter / ClMain.pas@2405-2571 攻击链路 =================

    /// <summary>台湾 PlayScene.FindActorXY：取该格上的 actor（本地按 RemoteActor.X/Y 线性找）��?/summary>
    private RemoteActor FindActorAtCell(int x, int y)
    {
        // 台湾 PlayScn.pas@1680-1692 FindActorXY：同格有多个时优先返回「未死亡且可见且 BoHoldPlace」的，
        //   命中就 break；若全都不是则循环结束后仍返回最后命中的那个（可能是尸体）。
        // 本地 RemoteActor 的 Visible / BoHoldPlace 恒 TRUE（见下方 CrashMan 注释），故只剩 Death 一道门。
        RemoteActor last = null;
        foreach (var a in _actors.Values)
        {
            if (a == null || a.Recog == _myRecog) continue;
            if (a.X != x || a.Y != y) continue;
            last = a;
            if (!a.Dead) return a;
        }
        return last;
    }

    /// <summary>台湾 PlayScene.FindActorXY 取存��?actor（TargetInSword*AttackRange 用）��?/summary>
    private RemoteActor FindAliveActorAtCell(int x, int y)
    {
        RemoteActor a = FindActorAtCell(x, y);
        return a != null && !a.Dead ? a : null;
    }

    /// <summary>
    /// 台湾 PlayScn.pas@1910-1925 <c>TPlayScene.ButchAnimal(x, y)</c>：
    /// <code>
    /// if a.Death and (a.Race &lt;&gt; 0) then
    ///    if (abs(a.XX - x) &lt;= 1) and (abs(a.YY - y) &lt;= 1) then 返回该 actor
    /// </code>
    /// Race 取 Common\Grobal2.pas@1458 <c>RC_USERHUMAN = 0</c>，所以 <c>Race &lt;&gt; 0</c> 就是「非玩家」：
    /// 只允许对 NPC / 怪物尸体割肉，玩家尸体不行。格判定是 ±1 格（不是精确格）。
    /// </summary>
    private RemoteActor FindButchTarget(int x, int y)
    {
        foreach (var a in _actors.Values)
        {
            if (a == null || a.Recog == _myRecog) continue;
            if (!a.Dead) continue;                                        // @1918 a.Death
            if (FeatureBits.Race(a.Feature) == 0) continue;               // @1918 a.Race <> 0（RC_USERHUMAN=0）
            if (Math.Abs(a.X - x) <= 1 && Math.Abs(a.Y - y) <= 1) return a; // @1919-1920 ±1 格
        }
        return null;
    }

    /// <summary>
    /// 台湾 PlayScene.GetAttackFocusCharacter(X, Y, DupSelection, sel, ...)：鼠标像素点在角色身上时返回该角色��?
    /// <para>
    /// 台湾��?*像素��?*命中（ViewList 里按角色图矩形判）。本地先按像素矩形（<see cref="FindActorAtPixel"/>）判��?
    /// 命中即返回；未命中才退回「鼠标格 ±1」近似��?
    /// </para>
    /// <para>
    /// 必须像素优先：角色图是向上生长的精灵（脚在格底、图向上延伸 80+ 像素），鼠标��?NPC 身上时换算出的格坐标
    /// 落在上方格子，格坐标 ±1 够不着，会导致��?NPC 完全��?target ��?<c>CM_CLICKNPC</c> 从不发出��?
    /// </para>
    /// </summary>
    private RemoteActor GetAttackFocusCharacter(int cx, int cy, int dup, out int sel, bool onlyAlive)
    {
        sel = -1;
        if (_map == null || _actors == null) return null;

        // ★形参 cx/cy 在本地调用点传的是**格坐标**（DxDrawMouseDownLeft 的 mcx/mcy，来自
        //   ClMain.pas@2507 的 CXYfromMouseXY），不是台湾原文里的鼠标像素。
        //   台湾 @2364/@2506 传的 X,Y 就是 DXDraw1MouseMove 的鼠标像素，所以这里统一取当前鼠标像素 ——
        //   与原文等价，也保证「点/移动」两条路判的是同一个点。
        //   历史教训：上一版拿 cx/cy 当像素用，判的是 (格,格) 这种个位数坐标，
        //   dx/dy 全成负数，CheckSelect 与 40×70 包围盒都判不出，NPC 一律点不中。
        var ms = Microsoft.Xna.Framework.Input.Mouse.GetState();
        int px = ms.X, py = ms.Y;

        // ★不照抄台湾的「格过滤」（`a.YY = k`）。
        //
        // 台湾 @1502-1507 的格坐标是**以自己为基准**算的：
        //   ccx := UpInt((mx - 364 + Myself.ShiftX - UNITX) / UNITX) + Myself.Rx;
        //   ccy := UpInt((my - 192 + Myself.ShiftY - UNITY) / UNITY) + Myself.Ry;
        // 其中 364 / 192 是「自己画在屏幕上的固定基准」，不是相机偏移。
        // 本地 _camX/_camY 用的是 `(格-1)*UNIT - DefXY` 那套基（见 FindActorAtPixel 的 sx/sy），
        // 由它反解出来的格与 a.Y 差几百格，`a.Y != k` 于是永远成立 → 扫不到任何 actor。
        // 实测后果：NPC 完全点不中（焦点名字、提亮、重绘、CM_CLICKNPC 全废）。
        // 该过滤在台湾只起「限定扫描范围」的作用，真正的命中判定仍是 CheckSelect 的逐像素四邻；
        // 本地 FindActorAtPixel 从建立起就没有这层过滤，NPC 一直可点，故此处与它保持一致。
        var hits = new System.Collections.Generic.List<RemoteActor>();

        // ---- 第一段：台湾 @1510-1537 TPlayScene.GetCharacter（逐像素 CheckSelect）----
        //   for k := ccy+8 downto ccy-1 do
        //     for i := ActorList.Count-1 downto 0 do
        //       if TActor(ActorList[i]) <> Myself then
        //         if (not liveonly or not a.Death) and a.BoHoldPlace and a.Visible then
        //           if a.YY = k then
        //             dx := (a.Rx-Left)*UNITX+DefXX + a.px + a.ShiftX;  dy := ...
        //             if a.CheckSelect (x-dx, y-dy) then
        //               Result := a; Inc(nowsel); if nowsel >= wantsel then exit;
        // 外层的 k 循环（格过滤）本地不照抄，原因见下方。内层「命中者全收下来再按 dup 取第几个」
        // 与 Inc(nowsel)/exit 语义等价，并且能把 sel 回填成「实际能达到的最大序号」
        // —— 这正是 ClMain@2365/@2475 判断是否归零的依据。
        bool BoxPass()
        {
            foreach (RemoteActor a in _actors.Values)
            {
                if (a == null || a.Recog == _myRecog) continue;            // @1520 <> Myself
                if (onlyAlive && a.Dead) continue;                         // @1522 not liveonly or not a.Death
                if (!BodyFrameOf(a, out WilLibrary lib, out int idx, out _)) continue;
                WilFrame f = lib.GetFrame(idx);
                int sx = (int)((a.RX >= 0 ? a.RX : a.X) * MapFile.UnitX - _camX) + a.ShiftX + f.Px;
                int sy = (int)((a.RY >= 0 ? a.RY : a.Y) * MapFile.UnitY - _camY) + a.ShiftY + f.Py;
                int dx = px - sx, dy = py - sy;
                // 台湾 TActor.CheckSelect@1532-1546：本点不透明，且上下左右四邻都不透明
                if (lib.IsOpaque(idx, dx, dy) &&
                    lib.IsOpaque(idx, dx - 1, dy) && lib.IsOpaque(idx, dx + 1, dy) &&
                    lib.IsOpaque(idx, dx, dy - 1) && lib.IsOpaque(idx, dx, dy + 1))
                    hits.Add(a);
            }
            return hits.Count > 0;
        }

        if (!BoxPass())
        {
            // ---- 第二段：台湾 @1546-1572 —— 第一段 Result = nil 才走，改判**核心 40×70 包围盒**：
            //   if a.CharWidth > 40 then centx := (a.CharWidth-40) div 2 else centx := 0;
            //   if a.CharHeight > 70 then centy := (a.CharHeight-70) div 2 else centy := 0;
            //   if (x-dx >= centx) and (x-dx <= a.CharWidth-centx)
            //   and (y-dy >= centy) and (y-dy <= a.CharHeight-centy) then Result := a ...
            // 注意这不是「整张图的包围盒」：左右各裁掉 (W-40)/2、上下各裁掉 (H-70)/2，
            // 只剩中间 40×70 的核心区。所以点在角色图边缘的空白/透光处仍然选不中。
            // 本地早先那层「鼠标格 ±1 的 3×3 格兜底」跟这条毫无关系（3×3 格 = 144×96 像素），
            // 那才是「点红框空地弹 NPC 对话」的原因；这里按原文补的是 40×70 核心区。
            foreach (RemoteActor a in _actors.Values)
            {
                if (a == null || a.Recog == _myRecog) continue;
                if (onlyAlive && a.Dead) continue;
                if (!BodyFrameOf(a, out WilLibrary lib, out int idx, out _)) continue;
                WilFrame f = lib.GetFrame(idx);
                int sx = (int)((a.RX >= 0 ? a.RX : a.X) * MapFile.UnitX - _camX) + a.ShiftX + f.Px;
                int sy = (int)((a.RY >= 0 ? a.RY : a.Y) * MapFile.UnitY - _camY) + a.ShiftY + f.Py;
                int dx = px - sx, dy = py - sy;
                int w = f.Width, h = f.Height;
                int centx = w > 40 ? (w - 40) / 2 : 0;
                int centy = h > 70 ? (h - 70) / 2 : 0;
                if (dx >= centx && dx <= w - centx && dy >= centy && dy <= h - centy)
                    hits.Add(a);
            }
        }

        if (hits.Count == 0) return null;
        int want = dup < 0 ? 0 : dup;
        // 台湾 nowsel 初值 -1、每命中一个 Inc；够不上 wantsel 就停在最后命中的序号。
        sel = Math.Min(want, hits.Count - 1);
        if (onlyAlive && hits.Count > 1)
            Log($"[Click] dup={dup} hits={hits.Count} sel={sel}");
        return hits[sel];
    }

    /// <summary>台湾 GetBackPosition@422：从 (sx,sy) ��?dir 的反方向退一格��?/summary>
    private void GetBackPosition(int sx, int sy, int dir, out int newx, out int newy)
    {
        newx = sx; newy = sy;
        switch (dir)
        {
            case 0: newy += 1; break;             // DR_UP ��?下退
            case 1: newx -= 1; newy += 1; break;  // DR_UPRIGHT
            case 2: newx -= 1; break;             // DR_RIGHT
            case 3: newx -= 1; newy -= 1; break;  // DR_DOWNRIGHT
            case 4: newy -= 1; break;             // DR_DOWN
            case 5: newx += 1; newy -= 1; break;  // DR_DOWNLEFT
            case 6: newx += 1; break;             // DR_LEFT
            case 7: newx += 1; newy += 1; break;  // DR_UPLEFT
        }
    }

    /// <summary>台湾 GetFrontPosition：朝 dir 前进一格��?/summary>
    private void GetFrontPosition(int sx, int sy, int dir, out int newx, out int newy)
    {
        newx = sx; newy = sy;
        HumPlayer.GetNextPosXY(dir, ref newx, ref newy);
    }

    /// <summary>台湾 ClMain.pas@2257-2271 TargetInSwordLongAttackRange：正��?2 格有活物��?/summary>
    private bool TargetInSwordLongAttackRange(int ndir)
    {
        int gx = (int)MathF.Round(_player.GridX);
        int gy = (int)MathF.Round(_player.GridY);
        GetFrontPosition(gx, gy, ndir, out int nx, out int ny);
        GetFrontPosition(nx, ny, ndir, out nx, out ny);
        if (Math.Abs(gx - nx) == 2 || Math.Abs(gy - ny) == 2)
            return FindAliveActorAtCell(nx, ny) != null;
        return false;
    }

    /// <summary>台湾 ClMain.pas@2273-2300 TargetInSwordWideAttackRange：正��?1 格，或侧��?1/2 格有活物��?/summary>
    private bool TargetInSwordWideAttackRange(int ndir)
    {
        int gx = (int)MathF.Round(_player.GridX);
        int gy = (int)MathF.Round(_player.GridY);
        GetFrontPosition(gx, gy, ndir, out int nx, out int ny);
        if (FindAliveActorAtCell(nx, ny) != null) return true;

        int mdir = (ndir + 1) % 8;
        GetFrontPosition(gx, gy, mdir, out int rx, out int ry);
        if (FindAliveActorAtCell(rx, ry) == null)
        {
            mdir = (ndir + 2) % 8;
            GetFrontPosition(gx, gy, mdir, out rx, out ry);
        }
        return FindAliveActorAtCell(rx, ry) != null;
    }

    /// <summary>台湾 ClMain.pas@2302-2320 TargetInSwordCrossAttackRange：与 Wide 同构，只换侧向格��?/summary>
    private bool TargetInSwordCrossAttackRange(int ndir)
    {
        int gx = (int)MathF.Round(_player.GridX);
        int gy = (int)MathF.Round(_player.GridY);
        GetFrontPosition(gx, gy, ndir, out int nx, out int ny);
        if (FindAliveActorAtCell(nx, ny) != null) return true;

        int mdir = (ndir + 1) % 8;
        GetFrontPosition(gx, gy, mdir, out int rx, out int ry);
        if (FindAliveActorAtCell(rx, ry) == null)
        {
            mdir = (ndir + 2) % 8;
            GetFrontPosition(gx, gy, mdir, out rx, out ry);
        }
        return FindAliveActorAtCell(rx, ry) != null;
    }

    /// <summary>
    /// 台湾 ClMain.pas@2405-2452 AttackTarget：按武器 StdMode 与剑术��?hitmsg��?
    /// 贴脸（|dx|&lt;=1 ��?|dy|&lt;=1 且目标未死）直接 SendMsg 发包，否则走到目标旁一格��?
    /// </summary>
    private void AttackTarget(RemoteActor target)
    {
        if (target == null) return;

        int hitmsg = MsgId.CM_HIT;                                                    // @2409
        var w = _ui?.Inv?.UseItems[Inventory.U_WEAPON];
        if (w != null && !w.Empty && w.S.StdMode == 6) hitmsg = MsgId.CM_HEAVYHIT;    // @2410

        int gx = (int)MathF.Round(_player.GridX);
        int gy = (int)MathF.Round(_player.GridY);
        int tdir = HumPlayer.GetNextDirection(gx, gy, target.X, target.Y);            // @2412

        if (Math.Abs(gx - target.X) <= 1 && Math.Abs(gy - target.Y) <= 1 && !target.Dead)   // @2413
        {
            if (CanActNow() && CanNextHit())                                          // @2414 CanNextAction and ServerAcceptNextAction and CanNextHit
            {
                if (_boNextTimeFireHit && _me.Mp >= 7)                                // @2416
                {
                    _boNextTimeFireHit = false;                                       // @2417
                    hitmsg = MsgId.CM_FIREHIT;                                        // @2418
                }
                else if (_boNextTimePowerHit)                                         // @2420
                {
                    _boNextTimePowerHit = false;                                      // @2421
                    hitmsg = MsgId.CM_POWERHIT;                                       // @2422
                }
                else if (_boCanWideHit && _me.Mp >= 3) hitmsg = MsgId.CM_WIDEHIT;     // @2424-2425
                else if (_boCanCrossHit && _me.Mp >= 6) hitmsg = MsgId.CM_CROSSHIT;   // @2428-2429
                else if (_boCanLongHit && TargetInSwordLongAttackRange(tdir)) hitmsg = MsgId.CM_LONGHIT;  // @2431-2432

                // 台湾 @2410 的重击判据只看武��?StdMode=6；拿 StdMode=5 的武器（木剑/铁剑/修罗/屠龙…）
                // 永远��?CM_HIT ��?ActHit(200 ��?��?*原版就没有重击动��?*，不是缺帧��?
                string hitName = hitmsg == MsgId.CM_HEAVYHIT ? "CM_HEAVYHIT(重击/ActHeavyHit 264。"
                               : hitmsg == MsgId.CM_HIT ? "CM_HIT(ActHit 200。"
                               : hitmsg.ToString();
                Log($"[Hit] {hitName}  武器={(w == null || w.Empty ? "空手" : w.S.Name)}" +
                    $" StdMode={(w == null || w.Empty ? -1 : w.S.StdMode)}");
                SelfSendMsg((ushort)hitmsg, gx, gy, tdir);                            // @2436/@2585 Myself.SendMsg
                _latestHitTime = _totalMs;                                            // @2437
            }
            _lastAttackTime = _totalMs;                                               // @2439
        }
        else
        {
            // @2446-2449：目标不贴脸 ��?caWalk 走到目标旁一格（GetBackPosition��?
            GetBackPosition(target.X, target.Y, tdir, out int bx, out int by);
            _pTargetX = bx;
            _pTargetY = by;
            _pRunStep = false;
        }
    }

    /// <summary>
    /// 台湾 ClMain.pas@2504-2606 左键按下：镐挖掘 ��?Alt 挖肉 ��?有目��?Shift 攻击或点商人 ��?否则��?��?捡物��?
    /// </summary>
    private void DxDrawMouseDownLeft(int mcx, int mcy, bool ctrl, bool shift, bool alt)
    {
        if (_player == null) return;
        int gx = (int)MathF.Round(_player.GridX);
        int gy = (int)MathF.Round(_player.GridY);

        RemoteActor target = GetAttackFocusCharacter(mcx, mcy, _dupSelection, out int sel, true);   // @2506
        Log($"[Click] target={(target == null ? "null" : target.Recog.ToString())} race={(target == null ? -1 : FeatureBits.Race(target.Feature))} feature={(target == null ? "0" : "0x" + target.Feature.ToString("X8"))} name='{(target == null ? "" : target.UserName)}' sel={sel} dMove={_totalMs - _lastMoveTime:F0} dNpc={_totalMs - _lastNpcClickTime:F0}");
        _targetCret = null;                                                                          // @2508

        // @2510-2523 镐（Shape=19）挖矿：前方不可走或��?Shift ��?CM_HIT+1(=3015 CM_HEAVYHIT)
        var w = _ui?.Inv?.UseItems[Inventory.U_WEAPON];
        if (w != null && !w.Empty && !string.IsNullOrEmpty(w.S.Name) && target == null && w.S.Shape == 19)
        {
            int hdir = HumPlayer.GetNextDirection(gx, gy, mcx, mcy);                                 // @2513
            GetFrontPosition(gx, gy, hdir, out int hx, out int hy);                                  // @2514
            if (!CanWalkCell(hx, hy) || shift)                                                       // @2515
            {
                if (CanActNow() && CanNextHit()) SelfSendMsg(MsgId.CM_HEAVYHIT, gx, gy, hdir);   // @2516-2517 CM_HIT+1
                _boAutoDig = true;                                                                   // @2519
                return;                                                                              // @2520
            }
        }

        if (alt)                                                                                     // @2525
        {
            int tdir = HumPlayer.GetNextDirection(gx, gy, mcx, mcy);                                 // @2527
            if (CanActNow())                                                                          // @2528
            {
                RemoteActor animal = FindButchTarget(mcx, mcy);                                      // @2532 ButchAnimal
                if (animal != null)
                {
                    // @2534 SendButchAnimal = MakeDefaultMsg(CM_BUTCH, actorid, x, y, dir)
                    _net?.SendClientMessage(MsgId.CM_BUTCH, animal.Recog,
                                            (ushort)(mcx & 0xFFFF), (ushort)(mcy & 0xFFFF), (ushort)(tdir & 0xFFFF));
                    SelfSendMsg(MsgId.CM_SITDOWN, gx, gy, tdir);                                     // @2535
                    return;                                                                          // @2536
                }
                SelfSendMsg(MsgId.CM_SITDOWN, gx, gy, tdir);                                          // @2538
            }
            _pTargetX = -1;                                                                          // @2540
            _pTargetY = -1;
            return;
        }

        if (target != null || shift)                                                                  // @2542
        {
            _pTargetX = -1;                                                                           // @2544
            _pTargetY = -1;

            if (target != null)
            {
                // @2549-2555 商人：距上次移动 >1.5 ��?��?CM_CLICKNPC
                //   if GetTickCount - LastMoveTime > 1500 then
                //      if target.Race = RCC_MERCHANT then SendClientMessage(CM_CLICKNPC,...)
                //   台湾只判「距上次移动」，没有「距上次��?NPC」的冷却��?
                //   本地曾多��?_lastNpcClickTime > 1500，导致连点时第二次被吞（日志实证 dMove=49717 够大仍不发包），已删��?
                if (_totalMs - _lastMoveTime > 1500
                    && FeatureBits.Race(target.Feature) == 50)
                {
                    _lastNpcClickTime = _totalMs;                                                 // 仅日志统计用
                    _net?.SendClientMessage(MsgId.CM_CLICKNPC, target.Recog, 0, 0, 0);               // @2552
                    Diag($"[net] CM_CLICKNPC recog={target.Recog} name='{target.UserName}'");      // 台湾无日志，本地补诊��?
                    return;                                                                           // @2553
                }

                if (!target.Dead)                                                                     // @2557
                {
                    _targetCret = target;                                                             // @2558
                    int race = FeatureBits.Race(target.Feature);
                    string un = target.UserName ?? "";
                    bool noParen = un.IndexOf('(') < 0;                                               // @2563 pos('(', UserName)=0
                    if ((race != 0 && race != 12 && race != 24 && race != 50 && noParen)              // @2559-2564
                        || shift                                                                      // @2565
                        || target.NameColor == 69)                                                    // @2566 ENEMYCOLOR=69
                    {
                        AttackTarget(target);                                                         // @2568
                        _latestHitTime = _totalMs;                                                    // @2569
                    }
                }
            }
            else
            {
                // @2573-2587 空手打空气：CM_HIT+Random(3)；剑术命中则替换成对��?hitmsg
                int tdir = HumPlayer.GetNextDirection(gx, gy, mcx, mcy);                              // @2573
                if (CanActNow() && CanNextHit())                                                       // @2574
                {
                    int hitmsg = MsgId.CM_HIT + Random.Shared.Next(3);                                // @2575
                    if (_boCanLongHit && TargetInSwordLongAttackRange(tdir)) hitmsg = MsgId.CM_LONGHIT;            // @2576-2578
                    if (_boCanWideHit && _me.Mp >= 3 && TargetInSwordWideAttackRange(tdir)) hitmsg = MsgId.CM_WIDEHIT;    // @2579-2581
                    if (_boCanCrossHit && _me.Mp >= 6 && TargetInSwordCrossAttackRange(tdir)) hitmsg = MsgId.CM_CROSSHIT; // @2582-2584
                    SelfSendMsg((ushort)hitmsg, gx, gy, tdir);                                    // @2585 Myself.SendMsg
                }
                _lastAttackTime = _totalMs;                                                           // @2587
            }
            return;
        }

        // @2590-2603 无目标无 Shift：点自己��?= 捡物；否则攻击冷��?1 秒后��?/ ��?
        if (mcx == gx && mcy == gy)
        {
            if (CanActNow())                                                                       // @2592
                _net?.SendClientMessage(MsgId.CM_PICKUP, 0, (ushort)(gx & 0xFFFF), (ushort)(gy & 0xFFFF), 0);  // @2593 SendPickup
        }
        else if (_totalMs - _lastAttackTime > 1000)                                               // @2596
        {
            _pTargetX = mcx;                                                                      // @2602
            _pTargetY = mcy;                                                                      // @2603
            _pRunStep = ctrl;                                                                     // @2597-2601 ssCtrl ��?caRun
        }
    }

    /// <summary>
    /// 台湾 ClMain.pas@1622-1754 ProcessActionMessages��?
    /// 鼠标只写 TargetX/TargetY + ChrAction，走/跑在这里逐格算、逐格��?CM_WALK / CM_RUN��?
    /// 位置只由服务��?SM_WALK / SM_RUN 回包（PlaceSelf）推进，本地不自行移动��?
    /// </summary>
    private void ProcessActionMessages()
    {
        if (_player == null || _me == null || _map == null) return;              // @1630

        // 台湾 ClMain.pas@2651-2690 `TFrmMain.MouseTimerTimer`：只��?TargetCret 还挂着，每��?tick
        // 就重跑一��?`AttackTarget (TargetCret)`（贴��?��?��?CM_HIT；不贴脸 ��?GetBackPosition 走到旁边）��?
        // 上一版只在点击瞬间调了一��?AttackTarget，之后没有任何地方再驱动 ��?表现「点一下只打一次，不会追随」��?
        if (_targetCret != null)
        {
            RemoteActor ta = null;
            _actors.TryGetValue(_targetCret.Recog, out ta);
            if (_targetCret.Dead || ta != _targetCret)                            // @2664 IsValidActor
            {
                _targetCret = null;                                               // @2683 TargetCret := nil
            }
            else
            {
                // @2669-2676：种族可用（��?0/守卫2��?商人 且名字不��?'('）或敌对色才继续��?
                int tr = FeatureBits.Race(_targetCret.Feature);
                string tun = _targetCret.UserName ?? "";
                bool canAtk = (tr != 0 && tr != 12 && tr != 24 && tr != 50 && tun.IndexOf('(') < 0)
                              || _targetCret.NameColor == 69;                         // @2675 ENEMYCOLOR
                if (canAtk) AttackTarget(_targetCret);                            // @2677
            }
        }

        int tx = _pTargetX, ty = _pTargetY;
        if (tx >= 0 && CanActNow())                                              // @1633 CanNextAction+ServerAcceptNextAction
        {
            int mx = (int)MathF.Round(_player.GridX);
            int my = (int)MathF.Round(_player.GridY);
            if (tx != mx || ty != my)
            {
                int ndir = HumPlayer.GetNextDirection(mx, my, tx, ty);           // @1639
                if (_pRunStep)                                                   // @1694 caRun
                {
                    if (_runReadyCount >= 1)                                     // @1695
                    {
                        int rx = mx, ry = my;
                        HumPlayer.GetNextRunXY(ndir, ref rx, ref ry);             // @1699
                        if (Math.Max(Math.Abs(mx - tx), Math.Abs(my - ty)) >= 2   // @1697 距离>=2
                            && CanRunStep(mx, my, rx, ry))                       // @1700 PlayScene.CanRun
                        {
                            SelfUpdateMsg(MsgId.CM_RUN, rx, ry, ndir);           // @1701 Myself.UpdateMsg
                            _lastMoveTime = _totalMs;                        }
                        else WalkBranch(mx, my, ndir, tx, ty);                   // @1706 / @1715 goto LB_WALK
                    }
                    else
                    {
                        _runReadyCount++;                                        // @1722
                        WalkBranch(mx, my, ndir, tx, ty);                        // @1723
                    }
                }
                else WalkBranch(mx, my, ndir, tx, ty);
            }
        }
        _pTargetX = -1;                                                          // @1729
        _pTargetY = -1;
        FlushRealActionMsg();                                                    // @1730-1745 ��?RealActionMsg
    }

    /// <summary>@1642 LB_WALK：下一格可走就��?CM_WALK；被挡则��?PrivDir / NextDir 绕行，都不行就转向定格��?/summary>
    private void WalkBranch(int mx, int my, int ndir, int dx, int dy)
    {
        int wmx = mx, wmy = my;
        HumPlayer.GetNextPosXY(ndir, ref wmx, ref wmy);                          // @1649
        int adir = ndir;
        bool bowalk = true, bostop = false;

        if (!CanWalkCell(wmx, wmy))                                              // @1652 not PlayScene.CanWalk
        {
            bowalk = false;
            bostop = CheckDoorAction(wmx, wmy);                                  // @1659-1660 CheckDoorAction
            if (!bostop)                                                         // @1662
            {
                adir = HumPlayer.PrivDir(ndir);                                  // @1665
                int ax = mx, ay = my;
                HumPlayer.GetNextPosXY(adir, ref ax, ref ay);
                if (!_map.CanMove(ax, ay))                                       // @1667
                {
                    adir = HumPlayer.NextDir(ndir);                              // @1670
                    ax = mx; ay = my;
                    HumPlayer.GetNextPosXY(adir, ref ax, ref ay);
                    if (_map.CanMove(ax, ay)) { bowalk = true; wmx = ax; wmy = ay; }   // @1672-1673
                }
                else { bowalk = true; wmx = ax; wmy = ay; }                      // @1674-1675
            }
        }

        if (bowalk)
        {
            SelfUpdateMsg(MsgId.CM_WALK, wmx, wmy, adir);                          // @1678/@1687 Myself.UpdateMsg
            _lastMoveTime = _totalMs;
        }
        else
        {
            int mdir = HumPlayer.GetNextDirection(mx, my, dx, dy);               // @1681
            if (mdir != (_player.Dir & 7)) SelfSendMsg(MsgId.CM_TURN, mx, my, mdir);   // @1682-1683 Myself.SendMsg
        }
    }

    /// <summary>
    /// 台湾 PlayScene.pas@1637-1642 `TPlayScene.CanWalk`��?
    /// `Result := FALSE; if Map.CanMove(mx,my) then Result := not CrashMan (mx, my);`
    /// 上一版只判地图格（注释写「物件阻挡由服务器裁决」）��?客户端预测移动直接踩��?NPC/怪物/其他玩家��?
    /// 服务端虽然会拉回，但本地已经先走出去，表现为「角色能穿越」��?
    /// 注意 ClMain.pas@1667 / @1672 的备用方向仍然用��?`Map.CanMove`（原文就是这样），不走这里��?
    /// </summary>
    private bool CanWalkCell(int x, int y)
        => _map != null && x >= 0 && y >= 0 && x < _map.Width && y < _map.Height
           && _map.CanMove(x, y)
           && !CrashMan(x, y);

    /// <summary>
    /// 台湾 PlayScene.pas@1644-1657 `TPlayScene.CrashMan`��?
    /// 遍历 ActorList，`a.Visible and a.BoHoldPlace and not a.Death and a.XX = mx and a.YY = my` ��?TRUE��?
    /// 本地 RemoteActor ��?Visible、BoHoldPlace ��?TRUE（Actor.pas@848 `TActor.Create` 里就��?`BoHoldPlace := TRUE`），
    /// 所以等价判据只剩「同��?+ 未死」。自己（Myself）不��?_actors 里，天然不会挡自己��?
    /// </summary>
    private bool CrashMan(int x, int y)
    {
        foreach (var a in _actors.Values)
        {
            if (a == null || a.Recog == _myRecog) continue;
            if (!a.Dead && a.X == x && a.Y == y) return true;
        }
        return false;
    }

    /// <summary>台湾 PlayScene.CanRun：跑要途经格也可站��?/summary>
    private bool CanRunStep(int mx, int my, int rx, int ry)
        => CanWalkCell(rx, ry)
           && CanWalkCell((mx + rx) / 2, (my + ry) / 2);

    /// <summary>台湾 CheckDoorAction 的静态部分：目标格带门（门能否开由服务器 SM_OPENDOOR_OK 决定）��?/summary>
    private bool CheckDoorAction(int x, int y)
    {
        if (_map == null) return false;
        int door = _map.GetDoor(x, y);                                       // @2625
        if (door > 0)                                                        // @2626
        {
            if (!_map.IsDoorOpen(x, y))                                      // @2627
            {
                // @2628 SendClientMessage (CM_OPENDOOR, door, dx, dy, 0)
                _net?.SendClientMessage(MsgId.CM_OPENDOOR, door,
                                        (ushort)(x & 0xFFFF), (ushort)(y & 0xFFFF), 0);
                Log($"[Door] CM_OPENDOOR id={door} ({x},{y})");
                return true;                                                 // @2629
            }
        }
        return false;
    }

    /// <summary>
    /// ClFunc.pas @486-525 GetFlyDirection��? 向判定（DR_UP=0/UR=1/R=2/DR=3/D=4/DL=5/L=6/UL=7）��?
    /// 判定阈值照原文：对��?��?轴向量比 2.5 ��?1/3��?
    /// </summary>
    private static int GetFlyDirection(int sx, int sy, int ttx, int tty)
    {
        int fx = ttx - sx;
        int fy = tty - sy;
        if (fx == 0)                              // @495-499
            return fy < 0 ? 0 : 4;                // DR_UP : DR_DOWN
        if (fy == 0)                              // @500-504
            return fx < 0 ? 6 : 2;                // DR_LEFT : DR_RIGHT
        if (fx > 0 && fy < 0)                     // @505-509
        {
            if (-fy > fx * 2.5) return 0;         // DR_UP
            if (-fy < fx / 3.0) return 2;         // DR_RIGHT
            return 1;                             // DR_UPRIGHT
        }
        if (fx > 0 && fy > 0)                     // @510-514
        {
            if (fy < fx / 3.0) return 2;          // DR_RIGHT
            if (fy > fx * 2.5) return 4;          // DR_DOWN
            return 3;                             // DR_DOWNRIGHT
        }
        if (fx < 0 && fy > 0)                     // @515-519
        {
            if (fy < -fx / 3.0) return 6;         // DR_LEFT
            if (fy > -fx * 2.5) return 4;         // DR_DOWN
            return 5;                             // DR_DOWNLEFT
        }
        if (fx < 0 && fy < 0)                     // @520-524
        {
            if (-fy > -fx * 2.5) return 0;        // DR_UP
            if (-fy < -fx / 3.0) return 6;        // DR_LEFT
            return 7;                             // DR_UPLEFT
        }
        return 4;
    }

    private static byte[] LoadChineseFont()
    {
        string[] candidates =
        {
            // 宋体子集（GB2312 一��?3755 ��?+ ASCII/标点��?8.3MB ��?1.0MB；HUD 全量覆盖��?
            Path.Combine(AppContext.BaseDirectory, "Content", "Fonts", "simsun-subset.ttf"),
            Path.Combine(AppContext.BaseDirectory, "Content", "Fonts", "simsun.ttf"), // 全量宋体兜底
            Path.Combine(AppContext.BaseDirectory, "Content", "Fonts", "simhei.ttf"),
            Path.Combine(AppContext.BaseDirectory, "Content", "Fonts", "msyh.ttc"),
            @"C:\Windows\Fonts\simhei.ttf",
            @"C:\Windows\Fonts\msyh.ttc",
        };
        foreach (string c in candidates)
        {
            if (File.Exists(c))
                return File.ReadAllBytes(c);
        }
        throw new FileNotFoundException("未找到中文字体（simhei.ttf / msyh.ttc）");
    }

    /// <summary>
    /// 实际用于查表变暗��?DarkLevel（台��?cliUtil.pas @588-592 DrawFog ��?case 值）��?
    /// 台湾链路：服务端 RM_DAYCHANGING ��?Tag ��?ClMain.pas @4463 DarkLevel ��?PlayScn.pas @1243
    /// DrawFog(ObjSurface, PFogScreen, FogWidth)��?*全库仅此一处调用；DrawFog2 @656 无调用点**）��?
    /// DrawFog ��?case��? ��?HeavyDarkColorLevel��? ��?LightDarkColorLevel��? ��?DengunColorLevel��?
    /// else exit；本��?_lutDl1/_lutDl2/_lutDl3 即这三档，编号一一致��?
    /// 服务��?Tag 只产��?0/1/2（ObjBase.pas @12351-12353：Bright=1��?、Bright=3��?、else��?），
    /// 0 ��?ViewFog=FALSE 根本不进雾绘制，故实际可达只��?1(夜晚=Heavy) ��?2(晨昏=Light)��?
    /// G 键是本地调试覆盖（台湾无此键），一旦按过就��?_darkLevel，否则跟昼夜走��?
    /// </summary>
    private int EffectiveDarkLevel => _darkLevel >= 0 ? _darkLevel : UiGlobal.DarkLevel;

    /// <summary>
    /// 昼夜四态推��?—��?1:1 复刻台湾服务��?Mir200\FrnEngn.pas @306-318 TFrontEngine.ProcessEtc
    /// ��?Mir200\ObjBase.pas @12346-12358 RM_DAYCHANGING 的下发编码��?
    ///
    /// 本地无网络层（全工程��?Socket/TcpClient），拿不到服务端 MirDayTime��?
    /// 故按本机时钟复刻同一张小时表算出 MirDayTime，再照原样把 Bright/Tag 送进
    /// 客户端接收端 ClMain.pas @4460-4466 的三行逻辑，结果写��?UiGlobal��?
    ///
    /// 【服务端小时表】Mir200\FrnEngn.pas @312-317
    ///   case ahour of
    ///      23, 11: MirDayTime := 2;       //历翅 SUNSET   ��?1 点��?3 点各一小时��?
    ///      4, 15:  MirDayTime := 0;       //货寒 SUNRAISE ��? 点��?5 点各一小时��?
    ///      0..3, 12..14: MirDayTime := 3; //��?  NIGHT    ��?-3��?2-14��?
    ///      else MirDayTime := 1;          //��?  DAY      ��?-10��?6-22��?
    ///   end;
    /// 语义反解��?Common\Grobal2.pas @1591 `QI_DAYTIME = 4; //SUNRAISE DAY SUNSET NIGHT`
    /// ��?Mir200\ObjNpc.pas @714-724 的串比较��?SUNRAISE'��? / 'DAY'��? / 'SUNSET'��? / 'NIGHT'��?）��?
    ///
    /// 【下发编码】Mir200\ObjBase.pas @12346-12358
    ///   if PEnvir.Darkness then n := 1
    ///   else case Bright of 1: n := 0; 3: n := 1; else n := 2 end;
    ///   if PEnvir.DayLight then n := 0;
    ///   Def := MakeDefaultMsg (SM_DAYCHANGING, 0, Bright, n, 0)   // Param=Bright, Tag=n
    /// 本地��?PEnvir ��?Darkness/DayLight 标记，按普通地图取两者皆 FALSE��?
    ///
    /// 【客户端接收】ClMain.pas @4460-4466
    ///   DayBright := msg.Param; DarkLevel := msg.Tag;
    ///   if DarkLevel = 0 then ViewFog := FALSE else ViewFog := TRUE;
    /// </summary>
    private void UpdateDayTime()
    {
        if (_dayManual) return;   // 验收锁定期间不按时钟写回（台湾无此机制，��?Ctrl+D 期间生效��?
        double now = _totalMs;
        if (_dayTickMs >= 0 && now - _dayTickMs < 1000.0) return;   // 台湾 ProcessEtc 每秒轮询、按分钟表变��?
        _dayTickMs = now;

        int ahour = DateTime.Now.Hour;   // DecodeTime (Time, ahour, amin, asec, amsec) 的小时位

        int bright;
        if (ahour == 23 || ahour == 11) bright = 2;              // 历翅 SUNSET
        else if (ahour == 4 || ahour == 15) bright = 0;          // 货寒 SUNRAISE
        else if ((ahour >= 0 && ahour <= 3) || (ahour >= 12 && ahour <= 14)) bright = 3; // ��?NIGHT
        else bright = 1;                                          // ��?DAY

        // RM_DAYCHANGING ��?Tag（雾等级）：本地��?PEnvir.Darkness / DayLight，按普通地图取 FALSE
        int n;
        switch (bright)
        {
            case 1: n = 0; break;    // ��? DAY     ��?无雾
            case 3: n = 1; break;    // ��? NIGHT   ��?轻雾
            default: n = 2; break;   // 货寒/历翅   ��?重雾
        }

        bool changed = bright != UiGlobal.DayBright || n != UiGlobal.DarkLevel;
        UiGlobal.DayBright = bright;
        UiGlobal.DarkLevel = n;
        UiGlobal.ViewFog = n != 0;   // @4464-4465

        if (changed)
        {
            string[] names = { "SUNRAISE 货寒(日出)", "DAY 白天)", "SUNSET 历翅(日落)", "NIGHT 夜晚)" };
            Log($"[Day] hour={ahour} DayBright={bright} {names[bright]} DarkLevel={n} ViewFog={UiGlobal.ViewFog}");
        }
    }

    protected override void Update(GameTime gameTime)
    {
        if (GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed)
            Exit();

        StepSoftClose();   // 小退定时器链（台��?CmdTimer：tcSoftClose ��?tcReSelConnect，各 1 秒）
        PumpWaitingMap();  // 台湾 WaitMsgTimer：MapMoving 期间暂存��?SM_CHANGEMAP 在此真正执行切图

        // 8pt 字形就绪 ��?上传 Texture2D（必须在主线程；一次约 30ms，只发生一次）
        if (_gdi8 == null && _font8Task != null && _font8Task.IsCompleted)
        {
            try
            {
                _gdi8 = new GdiFont(GraphicsDevice, _font8Task.Result);
                _ui?.AttachFont8(_gdi8);
                Log($"[Font] GDI 8pt 点阵就绪：{_gdi8.Diagnostics}");
            }
            catch (Exception ex)
            {
                Log("[Font] 8pt 上传失败。" + ex.Message);
            }
            _font8Task = null;
        }

        var k = Keyboard.GetState();
        var ms = Mouse.GetState();

        // 地面物品显隐：开关启用时按住 Z 才显示，松开隐藏；开关关闭时常显。
        // SDL 的键盘状态靠窗口 WM_KEYDOWN 维护，窗口一旦失焦（比如真文本框抢过焦点）它就清空，
        // 而 Z 是「按住」型键，最容易暴露这种状态不同步。这里补一条 Win32 兜底：
        // 聊天框开着时不读，避免玩家在聊天里打 z 顺手把地面物品全亮出来。
        _groundItemsVisible = !ClientConfig.GroundItemKeyToggle
                              || k.IsKeyDown(Keys.Z)
                              || (!_chatOpen && (GetAsyncKeyState(0x5A) & 0x8000) != 0);

        UpdateDayTime();

        // 台湾 FState.pas@5025-5028 / ClMain.pas@1872-1875、@1886-1889 的退出战斗门控：
        //   (受击 >10s) and (施法 >10s) and (攻击 >10s) or (Myself.Death)
        // 本地三个时间时基不同（受击 TickCount64、施法/攻击 _totalMs），这里统一换算成
        // 「距最后一次的毫秒」推给 UiPanel，CanQuit 只做纯比较。
        if (_ui != null)
        {
            _ui.StruckAgoMs = _latestStruckTimeMs == 0
                ? int.MaxValue
                : Environment.TickCount64 - _latestStruckTimeMs;
            _ui.MagicAgoMs = _latestMagicTime > 0
                ? (long)(_totalMs - _latestMagicTime) : int.MaxValue;
            _ui.HitAgoMs = _latestHitTime > 0
                ? (long)(_totalMs - _latestHitTime) : int.MaxValue;
            _ui.IsDead = _player != null && _player.IsDead;
        }

        // ---------- 通讯：读 socket + 分帧 + 解码 + 状态机 ----------
        // 台湾 ClMain.pas@3625-3642 这条消费循环挂在全局定时器（CmdTimer/Timer）上��?
        // 登录场景、角色场景、游戏场��?*都在��?*，与当前画面无关��?
        // 本地此前误把它放进下面的 `!_inGame` 分支，后果非常严重：
        //   SM_LOGON(50) 处理时置 _inGame=true（Game1.GameMsg.cs@321），此后本方法里��?
        //   Pump 再也不执行，_soc 里堆着的下行包没人解码。实测证据（00:19 那轮日志）：
        //   00:19:26.175 收到 Ident=50 ��?_inGame ��?true，��?42/708/54/1106/657/100/52/752/46/
        //   211/10×5 这些包是同一��?Pump ��?while 循环里一口气解完的；之后再无任何 [recv]��?
        //   三个症状同源��?
        //     ��?��?NPC，服务端回的 SM_MERCHANTSAY(643) ��?_soc 没人��?��?对话框永远不弹；
        //     ��?读线程置��?_peerClosed ��?Pump 处理，Pump 不跑 ��?关掉 RunGate/M2 也不掉线��?
        //     ��?SM_WALK(11)/说话回显/SM_SYSMESSAGE(100) 等一律收不到��?
        _net?.Pump();

        // ---------- 登录链分流（台湾 DScreen.ChangeScene(stLogin/stSelectChr/stLoginNotice)��?---------
        // 未进游戏时只跑登录场景：登录��?/ 新的帐户 / 修改密码 / 开局门动��?/ 角色场景��?
        // 地图、人物、聊天、UI 面板整段不进 Update（台湾此��?Myself 尚未建立）��?
        if (!_inGame && _login != null && _login.Ready)
        {

            // 特殊键（台湾 VCL TEdit ��?OnKeyPress / OnKeyDown；MonoGame 需自己做边沿检测）
            if (k.IsKeyDown(Keys.Enter) && !_prevKs.IsKeyDown(Keys.Enter)) _login.KeyDown(Keys.Enter);
            if (BackRepeat(k)) _login.KeyDown(Keys.Back);   // 按住可连续删（VCL TEdit 自带自动重复��?
            if (k.IsKeyDown(Keys.Left) && !_prevKs.IsKeyDown(Keys.Left)) _login.KeyDown(Keys.Left);
            if (k.IsKeyDown(Keys.Right) && !_prevKs.IsKeyDown(Keys.Right)) _login.KeyDown(Keys.Right);
            if (k.IsKeyDown(Keys.Tab) && !_prevKs.IsKeyDown(Keys.Tab)) _login.KeyDown(Keys.Tab);

            _login.Update(gameTime, k, ms);
            // 台湾 @5993 之后客户端不做任何本地跳转：stLoginNotice 停在全黑��?
            // 直到收到 SM_LOGON 才由 @4050 DScreen.ChangeScene(stPlayGame) 切进 PlayScene��?
            _prevKs = k;
            _prevMouse = ms;
            return;
        }

        // 消息框（DMsgDlg）正在显��?��?键盘整段归弹框（台湾 HideAllControls ��?EdChat 隐掉��?
        // 弹框期间所有快捷键都不生效，只��?Enter / Esc / 输入字符��?
        // DGuildEditNotice ��?Memo 同理：台湾是 TMemo 拿焦点，也算模态（所有快捷键失效）��?
        bool memoActive = _ui != null && _ui.Ready && _ui.MemoActive;
        bool dlgActive = (_ui != null && _ui.Ready && _ui.DlgActive) || memoActive;

        // 【鼠标失焦修复】只在「指针在客户区内 + 窗口是活动窗口」时接收鼠标操作��?
        //   台湾��?DXDraw1MouseMove / DXDraw1MouseDown ��?TDxDraw 控件事件——指针不在控件内就不会触发；
        //   MonoGame DesktopGL ��?Mouse.GetState() 只要窗口有键盘焦点，指针移出客户区后仍继续上��?
        //   （坐标越界、按键照��?Pressed）。照搬原逻辑时会被下��?Math.Clamp 夹成地图边缘格，
        //   表现为「鼠标离开游戏窗口后点一下，人物就往地图边缘走」。故先做窗口内过滤��?
        bool mouseInside = IsActive
            && ms.X >= 0 && ms.Y >= 0 && ms.X < ScreenW && ms.Y < ScreenH;

        // 退��?= Alt+Q（台��?ClMain.pas FormKeyDown @1882-1895：ssAlt + word('Q') ��?AppExit��?
        // 战斗��?10 秒内有受��?魔法/攻击则拒绝；本地无战斗计时，先只做按键语义）
        // 注意：ESC 在台湾只关闭 UI 窗口（ESC→关输入��?面板），**不退出程��?*
        bool altKey = k.IsKeyDown(Keys.LeftAlt) || k.IsKeyDown(Keys.RightAlt);
        // 此时走 UiPanel.ClickBotExit（= BotClick(6)），与台湾「战斗门控 → AppExit → 弹框 → Close」
        // 整条链一致。此前这里直接 Exit()，既不过门控也没有确认框，按一下客户端就消失。
        if (altKey && k.IsKeyDown(Keys.Q) && !_prevKs.IsKeyDown(Keys.Q))
            _ui?.ClickBotExit();

        // 鼠标控制移动（对齐台��?ClMain.pas 拖动式：MouseDown 按下设目标、MouseMove 按住��?
        // 鼠标移动时重复触��?_DXDrawMouseDown、MouseUp TargetX:=-1 停��?
        // 注意：不能每��?SetTarget——TryNextStep 每次会重置步进度，动画卡起始帧）
        // 地图兜底：进游戏��?/ 地图尚未就绪��?_map 可能还是 null��?
        // 台湾��?TMap 对象不持��?null 状态（loadmapinfo 失败只是留空白格），
        // 这里补一层，保证任何情况下都不会 _map.Width 空引用把进程带走��?
        if (_map == null) _map = MapFile.Empty();
        int mcx = (int)MathF.Floor((ms.X + _camX) / MapFile.UnitX);
        int mcy = (int)MathF.Floor((ms.Y + _camY) / MapFile.UnitY);
        mcx = Math.Clamp(mcx, 0, _map.Width - 1);
        mcy = Math.Clamp(mcy, 0, _map.Height - 1);

        bool leftDown = mouseInside && ms.LeftButton == ButtonState.Pressed;
        bool rightDown = mouseInside && ms.RightButton == ButtonState.Pressed;
        bool ctrl = k.IsKeyDown(Keys.LeftControl) || k.IsKeyDown(Keys.RightControl);

        // 台湾 DrawScrn.pas@319-326：`if BoSelectMyself then` 只画 Myself 自己的名字；
        // 同段上方 @300-305 是血条，超时关闭由 PlayScn.pas@707-711 的 5 秒 LastTick 判。
        // 本地把「鼠标压住自己 → 名字 + 血条点亮」合在这个块里，超时关闭照 @711 原样。
        if (_player != null)
        {
            // 台湾 ClMain.pas@2362：BoSelectMyself := PlayScene.IsSelectMyself(X, Y);
            // PlayScn.pas@1575-1592 只判自己这一具：CXYfromMouseXY 定位格 → 自己那格 →
            // CheckSelect（本点不透明 + 上下左右四邻都不透明），不是矩形范围。
            bool onSelf = mouseInside && _player.SelectAtScreen(ms.X, ms.Y, _camX, _camY);
            // 台湾 @2362 每次鼠标移动都重算，没有「恒真」这回事：
            // 名字只在该角色被鼠标压住（CheckSelect 命中）时才由 DrawScrn.pas@319-326 画出。
            // 本地原先写成 `onSelf || true`，于是自己名字永远挂在自己头上。
            _boSelectMyself = onSelf;
            if (onSelf)
            {
                _player.BoOpenHealth = true;
                _player.BoInstanceOpenHealth = true;
                _player.OpenHealthStart = (uint)Environment.TickCount;
                _player.OpenHealthTime = 5000;              // @707 超时 5 秒
            }
            else if (_player.BoInstanceOpenHealth &&
                     Environment.TickCount - (int)_player.OpenHealthStart > (int)_player.OpenHealthTime)
                _player.BoInstanceOpenHealth = false;        // @711 超时关闭
        }

        // 头顶��?聊天全部走协议：台湾 SendSay(CM_SAY + EncodeString) 发包，显示由服务��?SM_HEAR@4589 广播回来��?
        // 本地不再保留任何「直接让自己头上说话」的演示键��?
        // 地图切换面板：Tab 开关（聊天框打开时不响应）；打开时点击选图、屏蔽人物移��?
        if (_mapPanelOpen)
        {
            // ESC 关闭面板（台��?ClMain @1979-1998：ESC 关闭各种 UI 窗口��?
            if (k.IsKeyDown(Keys.Escape) && !_prevKs.IsKeyDown(Keys.Escape))
                _mapPanelOpen = false;
            bool click = leftDown && _prevMouse.LeftButton == ButtonState.Released;
            if (click)
            {
                int row = (ms.Y - (MapPanelY + MapPanelHeader)) / MapPanelRowH;
                if (ms.X >= MapPanelX && ms.X <= MapPanelX + MapPanelW && row >= 0 && row < _mapList.Length)
                {
                    _mapIdx = row;
                    _mapPanelOpen = false;
                    LoadMap(_mapList[row]); // 台湾 SM_CHANGEMAP ��?Map.LoadMap
                }
            }
            _player?.CancelMove(); // 面板打开时冻结移��?
        }

        // ESC 关窗链（台湾 ClMain.pas @1979-1998）。弹框（DMsgDlg / Memo）与聊天输入��?Esc
        // 由它们自己先消费，所以这里必须排除；地图面板在上面已单独处理过��?
        if (!_mapPanelOpen && !dlgActive && !memoActive && !_chatOpen
            && k.IsKeyDown(Keys.Escape) && !_prevKs.IsKeyDown(Keys.Escape)
            && _ui != null && _ui.Ready)
        {
            _ui.CloseAllWindowsByEsc();
        }

        // 输入框银条区域（台湾 EdChat 的 Left=208/Top=SCREENH-19/Width=387 那条线）。
        // 真文本框是 Win32 子窗口，点在它上面的鼠标消息会经合并的输入队列漏到 SDL，
        // 游戏侧便以为点了场景 → 人物走动。所以这块在整个按住期间都要从场景里摘出去；
        // 同时按用户要求：没显示时点这里 = 打开输入框，显示着点这里 = 把焦点交回文本框。
        int chatInX = 208 + (ScreenW - 800) / 2;
        int chatInY = ScreenH - 23;
        bool chatInputArea = ms.X >= chatInX && ms.X < chatInX + 387
                          && ms.Y >= chatInY && ms.Y < chatInY + 16;
        bool chatInputHit = chatInputArea && (leftDown || rightDown);
        if (!_mapPanelOpen && !_attackTest && leftDown && _prevMouse.LeftButton == ButtonState.Released
            && chatInputArea)
        {
            // 已有焦点时什么都不做：框自己的点击定位（点哪算哪）不能被我们覆盖掉
            if (_chatOpen && _chat.Visible) { if (!_chat.HasFocus) _chat.FocusBack(); }
            else if (!_chatOpen) OpenChat("");                   // 没显示：点一下就开输入框
        }

        // 点击聊天板某��?��?打开输入框预��?"/名字 "（台��?FState.pas DBottomMouseDown @1911-1923��?
        bool chatBoardHit = false;
        if (!_mapPanelOpen && !_attackTest && !chatInputHit
            && leftDown && _prevMouse.LeftButton == ButtonState.Released
            && ms.X >= 208 && ms.X <= 208 + 374
            && ms.Y >= ScreenH - 130 && ms.Y <= ScreenH - 130 + 12 * 9)
        {
            int n = _chatBoardTop + (ms.Y - (ScreenH - 130)) / 12;
            OpenChat(n < _chatStrs.Count ? "/" + ExtractUserName(_chatStrs[n]) + " " : ""); // 台湾：点击视图行 ��?私聊预填
            chatBoardHit = true; // 本次点击不再��?MainActor.DoMouseDown（防误走动）
        }

        // 输入框开着时点画面别处 → 输入框直接收起（用户要求：不要只在原地失焦、框还亮着）。
        // 未发送的输入按 ESC 取消处理；点输入框本身（chatInputArea）与点聊天板预填行（chatBoardHit）不算「别处」。
        if (!_mapPanelOpen && !_attackTest && _chatOpen
            && leftDown && _prevMouse.LeftButton == ButtonState.Released
            && !chatInputArea && !chatBoardHit)
        {
            CloseChat();                       // 台湾 EdChat.Visible := FALSE + Text := ''
            Diag("[Chat] 点到画面别处，输入框收起");
        }

        // 操作界面鼠标路由��?:1 台湾��?
        //   按下 ��?ClMain.pas @2469 `if DWinMan.MouseDown(Button,Shift,X,Y) then exit;`
        //   松开 ��?ClMain.pas @2639 `if DWinMan.MouseUp(...) then exit;`
        //   移动 ��?DWinMan.MouseMove（窗口拖��?按钮 Downed 变化靠它��?
        // 控件吞掉按下后（MouseCaptureControl 非空）整段按住期间都不再走地图��?
        bool uiHit = false;
        ClearHint();   // 台湾 ShowHint @200 每次��?ClearHint：提示由「指针当前经过的控件」逐帧重建
        // 台湾 MouseItem ��?TClientItem ��?*值拷��?*，每��?MouseMove 由当前命中的控件重新赋值；
        // 本地 MouseItem 是引用类型、且全工程只��?MenuMouseMove 一处清，鼠标离开腰带 1..6 格后
        // 它仍然指着那格物品 ��?背包窗（DItemBag）继续画该物品的三行信息（问题④）��?
        // 每帧先清��?null，再由本次鼠标命中的控件重设，等价于台湾「指针当前所指物品」语义��?
        if (_ui != null && _ui.Inv != null) _ui.Inv.MouseItem = null;
        if (!_mapPanelOpen && !_attackTest && !_chatOpen && _ui != null && _ui.Ready)
        {
            bool pressAll = (_prevMouse.LeftButton == ButtonState.Released && leftDown) ||
                            (_prevMouse.RightButton == ButtonState.Released && rightDown);
            bool rightPress = _prevMouse.RightButton == ButtonState.Released && rightDown;
            bool releaseAll = (ms.LeftButton == ButtonState.Released && _prevMouse.LeftButton == ButtonState.Pressed) ||
                              (ms.RightButton == ButtonState.Released && _prevMouse.RightButton == ButtonState.Pressed);

            // 台湾 ClMain.pas@2360 `if DWinMan.MouseMove(Shift,X,Y) then exit;`：
            // 返回值必须并入 uiHit —— 否则后面的场景地面物品检测会照跑，它没命中就 ClearHint，
            // 把刚由按钮 OnMouseMove 设好的提示清掉，表现为「鼠标经过不显示提示、按住才显示」
            // （按住时走 capture 分支，且 @2486 起的分支被 _uiHeld 挡住）。
            if (mouseInside && _ui != null && _ui.MouseMove(ms.X, ms.Y)) uiHit = true;
            if (pressAll)
            {
                // 台湾 ClMain.pas @2465-2468��?
                //   if (Button = mbRight) and ItemMoving then begin FrmDlg.CancelItemMoving; exit; end;
                //   if DWinMan.MouseDown (Button, Shift, X, Y) then exit;
                // 取消拖动**在控件层之前**且直��?exit —��?否则右键会落��?DItemGrid 上，
                // GridSelect 又把手上的物品塞回去/交换，表现成「右键自己也放回去了」��?
                if (rightPress && _ui.Inv != null && _ui.Inv.ItemMoving)
                {
                    _ui.CancelItemMoving();
                    _uiHeld = true;                 // 等价于原��?exit：本帧不再走地图
                    Diag($"[UI] 右键取消拖动物品 ({ms.X},{ms.Y})");
                }
                else
                {
                    _uiHeld = _ui.MouseDown(ms.X, ms.Y);
                    if (_uiHeld)
                    {
                        UiControl cap = UiGlobal.MouseCaptureControl;
                        string capDesc = cap == null ? "none"
                            : $"{cap.GetType().Name}@{cap.Left},{cap.Top} {cap.Width}x{cap.Height}";
                        Diag($"[UI] 鼠标按下被控件吞({ms.X},{ms.Y}) 捕获={capDesc} 左键={ms.LeftButton} 右键={ms.RightButton} 状态窗={_ui.DStateWin.Visible} 背包={_ui.DItemBag.Visible} {_ui.StatePage}");
                    }
                }
            }
            if (releaseAll)
            {
                _ui.MouseUp(ms.X, ms.Y);
                _uiHeld = false;

                // 台湾 VCL ��?OnClick / OnDblClick 只由**左键**触发（Button=mbLeft），右键释放不算
                bool leftRelease = ms.LeftButton == ButtonState.Released &&
                                   _prevMouse.LeftButton == ButtonState.Pressed;
                if (leftRelease && mouseInside)
                {
                    // 台湾 ClMain DXDraw1Click @2648 / DblClick：VCL 自己判双��?
                    // （两次按��?抬起落在同一控件、间��?< GetDoubleClickTime）。MonoGame 没有 ��?
                    // 用同位置 ±2px + 500ms 近似；命中双击只��?DblClick，不再发 Click（同 VCL��?
                    int nowTick = Environment.TickCount;
                    bool isDbl = _lastClickTick != 0
                              && nowTick - _lastClickTick <= 500
                              && Math.Abs(ms.X - _lastClickX) <= 2
                              && Math.Abs(ms.Y - _lastClickY) <= 2;
                    if (isDbl)
                    {
                        Diag($"[UI] 双击 ({ms.X},{ms.Y}) 间隔离上{nowTick - _lastClickTick}ms");
                        _ui.DblClick(ms.X, ms.Y);
                        _lastClickTick = 0;
                    }
                    else
                    {
                        _ui.Click(ms.X, ms.Y);
                        _lastClickTick = nowTick;
                        _lastClickX = ms.X;
                        _lastClickY = ms.Y;
                    }
                }
            }
            uiHit = uiHit || _uiHeld;
        }

        // 台湾 ClMain.pas@2375-2384 DXDraw1MouseMove��?
        //   @2360 `if DWinMan.MouseMove(Shift,X,Y) then exit;` ��?UI 命中就不做场景悬停；
        //   @2375 `FocusItem := PlayScene.GetDropItems(X,Y,itemnames);`
        //   @2376-2384 命中 ��?ShowHint(格中心x-20, 格中心y-10, itemnames, clWhite, TRUE)，否��?ClearHint��?
        if (!uiHit && !dlgActive) UpdateFocusItem(mcx, mcy, ms.X, ms.Y, mouseInside);

        if (!_mapPanelOpen && !_attackTest && !chatBoardHit && !chatInputHit && !uiHit && !dlgActive && (leftDown || rightDown))
        {
            // 台湾 ClMain.pas@2397-2403 DXDraw1MouseDown：mousedowntime := GetTickCount; RunReadyCount := 0��?
            // @2392-2393：按住超��?300ms 后，每次 MouseMove 才重走一次按下逻辑（连续走/跑靠这个持续刷新目标）��?
            bool justPressed = (_prevMouse.LeftButton == ButtonState.Released && leftDown) ||
                               (_prevMouse.RightButton == ButtonState.Released && rightDown);
            if (justPressed) _mouseDownAt = _totalMs;
            // 台湾 ClMain.pas@2392-2393：`if ((ssLeft in Shift) or (ssRight in Shift)) and (GetTickCount - mousedowntime > 300)`
            //   then _DXDrawMouseDown(...) —��?判据只有「按住超��?300ms」，不含「鼠标必须移动」��?
            //   台湾 DXDraw 在独占全屏下由组件每帧轮询派��?OnMouseMove，鼠标不动也进该回调��?
            //   于是按住鼠标时每帧重��?TargetX，ProcessActionMessages 每帧发一��?��?连续��?跑��?
            //   本地此前额外要求 ms.X/ms.Y 变化，鼠标一停目标就��?@1729 清成 -1，表现「点一次只走一格」��?
            bool holdRepeat = (_totalMs - _mouseDownAt) > 300;   // 按住 >300ms 才允许移动重触发（台湾原门限��?
            if (justPressed || holdRepeat)
            {
                if (rightDown && !leftDown)
                {
                    bool rshift = k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift);
                    bool ralt = k.IsKeyDown(Keys.LeftAlt) || k.IsKeyDown(Keys.RightAlt);
                    // @2472-2473：Shift = [ssRight]（只按右键、无 Ctrl/Shift/Alt）时 DupSelection++
                    if (justPressed && !ctrl && !rshift && !ralt) _dupSelection++;

                    int gx = (int)MathF.Round(_player.GridX);
                    int gy = (int)MathF.Round(_player.GridY);

                    // @2474-2475：GetAttackFocusCharacter(..., FALSE)（含死体��? 命中数变化则归零
                    RemoteActor rt = GetAttackFocusCharacter(mcx, mcy, _dupSelection, out int sel, false);
                    if (_dupSelection != sel) _dupSelection = 0;

                    bool queried = false;
                    if (rt != null)
                    {
                        // @2477-2486：Ctrl+右键 ��?对方是玩家且活着且距上次移动 >1 ��?��?CM_QUERYUSERSTATE ��?return
                        if (ctrl && _totalMs - _lastMoveTime > 1000
                            && FeatureBits.Race(rt.Feature) == 0 && !rt.Dead)
                        {
                            _net?.SendClientMessage(MsgId.CM_QUERYUSERSTATE, rt.Recog,
                                                    (ushort)(rt.X & 0xFFFF), (ushort)(rt.Y & 0xFFFF), 0);   // @2482
                            queried = true;
                        }
                    }
                    else _dupSelection = 0;                                                          // @2488

                    int dist = Math.Max(Math.Abs(mcx - gx), Math.Abs(mcy - gy));
                    if (!queried)
                    {
                        if (dist <= 2)
                        {
                            // @2491-2495：贴脸右��?��?CM_TURN(XX, YY, tdir)，转向也由服务器��?SM_TURN 决定
                            if (CanActNow())
                                SelfSendMsg(MsgId.CM_TURN, gx, gy, HumPlayer.GetNextDirection(gx, gy, mcx, mcy));   // @2494
                        }
                        else
                        {
                            // @2496-2500：远距右��?��?ChrAction := caRun; TargetX/Y := MCX/MCY
                            _pTargetX = mcx;
                            _pTargetY = mcy;
                            _pRunStep = true;
                        }
                    }
                }
                else if (leftDown)
                {
                    // 台湾 ClMain.pas@2504-2606 左键全链路（挖矿/挖肉/��?NPC/攻击/走跑/捡物��?
                    bool shift = k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift);
                    bool alt = k.IsKeyDown(Keys.LeftAlt) || k.IsKeyDown(Keys.RightAlt);
                    DxDrawMouseDownLeft(mcx, mcy, ctrl, shift, alt);
                }
            }
        }
        else if (!_mapPanelOpen && ms.LeftButton == ButtonState.Released && ms.RightButton == ButtonState.Released)
        {
            // 台湾 DXDraw1MouseUp：TargetX := -1（只清目标，已发包的那一步照服务器回包走完）
            _pTargetX = -1;
            _pTargetY = -1;
        }
        _lastMouseX = ms.X;
        _lastMouseY = ms.Y;
        _prevMouse = ms;

        // --burst：直接进 1.map（野外草��?树，无动画格），向右��?8 格复��?切图后走动闪��?
        if (_burst && !_autoWalked)
        {
            _autoWalked = true;
            if (_mapIdx != 1) { _mapIdx = 1; LoadMap("1"); }
            int gx = (int)MathF.Round(_player.GridX);
            int gy = (int)MathF.Round(_player.GridY);
            _player.SetTarget(gx + 8, gy, run: false);
            Diag($"[Burst] 1.map 自动走位 {gx},{gy} {gx + 8},{gy}");
        }
        // burst 日志：每 40 帧记录人物位置（确认是否真的在走��?
        if (_burst && _frameNo % 40 == 0)
            Diag($"[Burst] 帧{_frameNo} 人物({(int)MathF.Round(_player.GridX)},{(int)MathF.Round(_player.GridY)}) 移动{_player.IsMoving}");

        // burst 阶段 2��?.map 走动完成后切 3.map（引用帧最��?7999）并实际走动 10 格，
        // 测走动路径缓存填充的内存膨胀峰��?
        if (_burst && !_autoWalked2 && _autoWalked && !_player.IsMoving)
        {
            _autoWalked2 = true;
            _mapIdx = 3;
            LoadMap("3");
            int gx = (int)MathF.Round(_player.GridX);
            int gy = (int)MathF.Round(_player.GridY);
            _player.SetTarget(gx + 12, gy, run: false); // 中心右侧 +2 起可走，��?10 ��?
            Diag($"[Burst] 3.map 自动走位 {gx},{gy} {gx + 12},{gy}");
        }
        if (_burst && _autoWalked2 && _frameNo % 5 == 0)
        {
            DebugMem();
            Diag($"[Burst] 帧{_frameNo} 人物({(int)MathF.Round(_player.GridX)},{(int)MathF.Round(_player.GridY)}) 移动{_player.IsMoving}");
        }
        // burst 超时自动退出（无连拍截图，60 秒跑完阶��?1+2��?
        if (_burst)
        {
            _burstSeconds += (float)gameTime.ElapsedGameTime.TotalSeconds;
            if (_burstSeconds > 60) Exit();
        }

        // --ani 实测：加载目标地图，��?20 帧输出视野内动画格统计与帧推进样本，15 秒退��?
        if (_aniProbe)
        {
            if (!_aniLoaded)
            {
                _aniLoaded = true;
                LoadMap(_aniMap);
                if (_aniX >= 0 && _player != null) // 定位到动画格密集区（默认 d712 视野最��?= 167,10��?
                {
                    _player.GridX = _aniX;
                    _player.GridY = _aniY;
                    _player.CancelMove();
                }
            }
            _aniSeconds += (float)gameTime.ElapsedGameTime.TotalSeconds;
            if (_frameNo % 20 == 0) ProbeAni();
            if (_aniSeconds > 15) Exit();
        }

        _totalMs = gameTime.TotalGameTime.TotalMilliseconds;

        // 魔法特效帧推进（台湾 PlayScene.pas @839-844 每帧遍历 EffectList 调 Run）
        UpdateMagicEffs((long)_totalMs);

        // --ime 自测：注��?WM_CHAR（汉��?U+4E2D）检��?SDL 文本输入链路
        if (_imeTest)
        {
            _chatSec += (float)gameTime.ElapsedGameTime.TotalSeconds;
            if (!_imeDone1 && _chatSec > 1)
            {
                _imeDone1 = true;
                OpenChat("");
                _gameHwnd = FindGameWindow();
                Diag($"[Chat] 注入前：hwnd=0x{_gameHwnd.ToInt64():X} textInputSeen={_textInputSeen}");
            }
            if (!_imeDone2 && _chatSec > 2)
            {
                _imeDone2 = true;
                PostMessage(_gameHwnd, 0x0102 /*WM_CHAR*/, (IntPtr)0x4E2D, (IntPtr)1); // '��?
                PostMessage(_gameHwnd, 0x0101 /*WM_KEYUP*/, (IntPtr)0x0D, (IntPtr)0x00010001);
                string clip = ReadClipboardText();
                if (clip.Length > 0) _chatBuf = clip.Length > 70 ? clip.Substring(0, 70) : clip; // 模拟 Ctrl+V
                Diag($"[Chat] 注入 WM_CHAR '；剪贴板 = \"{clip}\" buf=\"{_chatBuf}\"");
            }
            if (_chatSec > 4)
            {
                Diag($"[Chat] 注入结果：textInputSeen={_textInputSeen} buf=\"{_chatBuf}\"（buf 含「中 SDL 文本链路可用）");
                Exit();
            }
        }

        // --chat 自测：打开输入��?��?发送回��?��?点行提取私聊名（纯日志）
        if (_chatTest)
        {
            _chatSec += (float)gameTime.ElapsedGameTime.TotalSeconds;
            if (!_chatDone1 && _chatSec > 1)
            {
                _chatDone1 = true;
                OpenChat("");
                _chatBuf = "你好 台湾";
                SendSay(_chatBuf); // 台湾 EdChatKeyPress: SendSay(EdChat.Text)
                CloseChat();
                Diag($"[Chat] 回车发送完成，聊天{_chatStrs.Count} 行，首行=\"{_chatStrs[0]}\"");
            }
            if (!_chatDone2 && _chatSec > 2)
            {
                _chatDone2 = true;
                OpenChat("/");
                Diag($"[Chat] 点击首行提取私聊\"{ExtractUserName(_chatStrs[0])}\"（应生成 \"/名字 \" 预填）");
            }
            if (_chatSec > 4) Exit();
        }

        // --attack 自测：按秒序列触��?攻击→攻击→受伤→死亡→复活，逐帧记录帧号与动作名
        if (_attackTest)
        {
            _attackSec += (float)gameTime.ElapsedGameTime.TotalSeconds;
            if (!_player.IsActingOnce && _attackSec >= _attackNext)
            {
                _attackNext += 1.0f;
                _attackLastFrame = -1;
                switch (_attackPhase++)
                {
                    case 0:
                    case 1:
                        if (_player.StartAttack())
                            Diag($"[Act] 攻击idx={_player.CurrentFrame} dir={_player.Dir}（应= 200+dir*8+0）");
                        break;
                    case 2:
                        if (_player.PlayOnce(HumPlayer.ActionKind.Struck))
                            Diag($"[Act] 受伤idx={_player.CurrentFrame}（应= 472+dir*8+0）");
                        break;
                    case 3:
                        if (_player.PlayOnce(HumPlayer.ActionKind.Die))
                            Diag($"[Act] 死亡idx={_player.CurrentFrame}（应= 536+dir*8+0，播完保持末帧）");
                        break;
                    case 4:
                        if (_player.IsDead) { _player.Revive(); Diag("[Act] 复活 站立"); }
                        break;
                }
            }
            if (_player.IsActingOnce && _player.CurrentFrame != _attackLastFrame)
            {
                _attackLastFrame = _player.CurrentFrame;
                Diag($"[Act] 动作idx={_attackLastFrame} 动作={_player.Action} {_player.AnimFrame}");
            }
            if (_attackSec > 8) Exit();
        }

        // 台湾 ClMain.pas@1405 主循环每轮调 ProcessActionMessages：这里在人物更新前逐格发包
        ProcessActionMessages();

        // 台湾 PlayScene.ActList 每轮��?Actor.Update ��?ProcMsg（Actor.pas@1204）：
        // 当前动作播完才取下一条，ReadyAction 在这里落本地位置/方向/动作帧��?
        SelfProcMsg();

        _player.Update(gameTime, _map, ms, ScreenW, ScreenH);

        // 台湾 PlayScn 主循环对 Myself 调 Run → RunSound/RunActSound；本地在本人动作/帧变化时补
        UpdateSelfSound();

        // 台湾 THumActor.Run@2803-2815（本人同样适用）：SM_HEAVYHIT 播到 frame = 5 且 BoDigFragment 时，
        // 在脚下建 TMapEffect(8*Dir, 3, XX, YY)：Effect.wil 里按方向取 3 帧碎石、80ms/帧、加法混合。
        if (_player.Action == HumPlayer.ActionKind.HeavyHit
            && _player.AnimFrame == 5
            && _player.BoDigFragment)
        {
            _player.BoDigFragment = false;                                        // @2805
            MapEff de = MapEff.Create(8 * (_player.Dir & 7), 3,
                                      (int)MathF.Round(_player.GridX), (int)MathF.Round(_player.GridY),
                                      (long)_totalMs);                          // @2806
            de.NextFrameTime = 80;                                                // @2808
            Snd(SoundSystem.s_strike_stone);                                      // @2809 挖矿/割肉碎石音
            _mapEffs.Add(de);                                                     // @2811
        }
        // 台湾地图是「像素级平滑滚动」，不是按格跳：
        //   PlayScn @919-925  ObjSurface.Draw(0,0, Rect(UNITX*3 + Myself.ShiftX, UNITY*2 + Myself.ShiftY, ...), MapSurface)
        //   —��?取景起点��?ShiftX 连续变化；ShiftX 来自 Actor.pas @1389 Round(unx/max*cur)，每帧都在变��?
        //   人物��?DefXX = -66 - ShiftX ��?ShiftX 抵消（PlayScn @1584 ��?+ ShiftX 又加回来），
        //   所以人��?px 在格内平滑走、地图靠 ShiftX 平滑滚，二者合成连续的镜头跟随��?
        // 等价到本地：相机吃浮��?GridX（不要取整），人物在屏幕恒落 AnchorX/AnchorY = 390/175��?
        _camX = _player.GridX * MapFile.UnitX + MapFile.UnitX / 2f - AnchorX;
        _camY = _player.GridY * MapFile.UnitY + MapFile.UnitY / 2f - AnchorY;
        // 台湾 TMap/DrawScrn 不把取景起点夹进地图范围：人在地图边缘时视口照样按
        // 「人物恒落 AnchorX/AnchorY」平移，地图外区域自然露出黑底（MapSurface 之外不画）。
        // 本地原来用 Math.Clamp 把 _camX/_camY 夹到 [0, 地图尺寸-屏幕]，人一到地图左上角
        // 视口就被顶住不动，人物掉到屏幕偏下位置 —— 这就是「武器店 5:16 站位和台湾差一截」
        // 的原因。绘制侧 @367-370 / @3636-3639 已用 Math.Max(0,…) 保证不越界读格，去掉夹紧安全。

        // `-` / `=` 切换地图（释放旧��?+ 重载 + 相机回中央，LoadMap 内部完成清理��?
        // 原绑 F1/F2，因台湾 ClMain.pas @1801-1809 ��?F1..F8 是施法键（本轮已 1:1 落地），切图让键

        // 状态窗 / 背包开关（台湾 DStateWin / DItemBag 初始 Visible=FALSE，由按钮点击切换；本地先��?B / N��?
        if (_ui != null && _ui.Ready && !_chatOpen && !_mapPanelOpen && !dlgActive)
        {
            // DSellDlg 三模式演示入口（台湾��?SM_SENDUSERSELL/SENDUSERREPAIR/SENDUSERSTORAGE 回包触发
            // ClMain.pas @5874-5896 三个 ClientGetSendUser*；本地无网络层，��?Y 键循环三种模式打开��?
            // 商人��?/ 货单 / 托管表的入口全部由服务器回包驱动��?
            // SM_MERCHANTSAY@643 ��?@5789、SM_SENDGOODSLIST@645 ��?@5805、SM_SAVEITEMLIST@704 ��?@5898��?
            // 本地不再保留任何按键演示入口��?
            // DAdjustAbility 调整属性窗演示入口（台湾由服务��?SM_ADJUST_BONUS 811 回包
            // ClMain @4097-4100 ��?ClientGetAdjustBonus @5500 触发；BonusPoint>0 才让 DBotPlusAbil 可见 @3658-3662��?
            // 本地无网络层，用 A 键灌一组演示数据再开窗��?
            // 台湾 IsKeyPressed(VK_CONTROL) 的等价物（FState.pas @6053 / @6072��?
            _ui.CtrlDown = k.IsKeyDown(Keys.LeftControl) || k.IsKeyDown(Keys.RightControl);
            // 台湾 ClMain.pas FormKeyPress @1935-1948��?
            //   byte('I'),byte('i') ��?FrmDlg.OpenItemBag          （背包开关）
            //   byte('C'),byte('c') ��?StatePage := 0; OpenMyStatus （人物页开关）
            //   byte('S'),byte('s') ��?StatePage := 3; OpenMyStatus （魔法页开关）
            // 注意：那四个功能按钮的悬停提示里写的是��?F9,I) / (F10,C) / (F11,S)」，
            // 括号里的字母才是真正的匹配键，F9-F11 是旧版残留（FormKeyPress 里没��?VK_F9..F11 分支）��?
            if (k.IsKeyDown(Keys.I) && !_prevKs.IsKeyDown(Keys.I))
            {
                _ui.OpenItemBag();
                Diag($"[UI] 背包 {(_ui.DItemBag.Visible ? "打开" : "关闭")}");
            }
            if (k.IsKeyDown(Keys.C) && !_prevKs.IsKeyDown(Keys.C))
            {
                _ui.StatePage = 0;
                _ui.OpenMyStatus();
                Diag($"[UI] 人物{(_ui.DStateWin.Visible ? "打开" : "关闭")}");
            }
            if (k.IsKeyDown(Keys.S) && !_prevKs.IsKeyDown(Keys.S))
            {
                _ui.StatePage = 3;
                _ui.OpenMyStatus();
                Diag($"[UI] 魔法{(_ui.DStateWin.Visible ? "打开" : "关闭")}");
            }

            // 台湾 ClMain.pas FormKeyPress@1949-1956：裸键 H -> SendSay('@AttackMode')、A -> SendSay('@Rest')。
            // 这两条是服务端聊天命令（@Rest 让宠物原地休息、@AttackMode 切换攻击模式），
            // 本地原先被「调整属性窗演示」「攻击动作测试」两个自加调试键占用，现已清掉并归还。
            if (k.IsKeyDown(Keys.H) && !_prevKs.IsKeyDown(Keys.H))
            {
                SendSay("@AttackMode");
                Diag("[Key] @AttackMode（攻击模式）");
            }
            if (k.IsKeyDown(Keys.A) && !_prevKs.IsKeyDown(Keys.A))
            {
                SendSay("@Rest");
                Diag("[Key] @Rest（宠物休息）");
            }
            // 台湾 ClMain.pas FormKeyDown@1810-1823 明确有 VK_F9 / VK_F10 / VK_F11 三条：
            //   VK_F9 -> FrmDlg.OpenItemBag；VK_F10 -> StatePage := 0; OpenMyStatus；VK_F11 -> StatePage := 3; OpenMyStatus，
            // 与裸键 I / C / S 同效，属台湾原版（此前注释误记为「台湾没有、属本地增补」，已更正）。
            if (k.IsKeyDown(Keys.F9) && !_prevKs.IsKeyDown(Keys.F9))
            {
                _ui.OpenItemBag();
                Diag($"[UI] 背包 {(_ui.DItemBag.Visible ? "打开" : "关闭")}");
            }
            if (k.IsKeyDown(Keys.F10) && !_prevKs.IsKeyDown(Keys.F10))
            {
                _ui.StatePage = 0;
                _ui.OpenMyStatus();
                Diag($"[UI] 人物{(_ui.DStateWin.Visible ? "打开" : "关闭")}");
            }
            if (k.IsKeyDown(Keys.F11) && !_prevKs.IsKeyDown(Keys.F11))
            {
                _ui.StatePage = 3;
                _ui.OpenMyStatus();
                Diag($"[UI] 魔法{(_ui.DStateWin.Visible ? "打开" : "关闭")}");
            }
            // 台湾 ClMain.pas @1959：byte('V'),byte('v') ��?FrmDlg.DBotMiniMapClick（小地图三��?0��?��?��?��?
            if (k.IsKeyDown(Keys.V) && !_prevKs.IsKeyDown(Keys.V))
            {
                _ui.ClickBotMiniMap();
                Diag($"[UI] 小地style={_ui.ViewMiniMapStyle}");
            }
            // 数字��?1..6 用快捷栏（台��?FormKeyPress @1975-1978：`EatItem(byte(key)-byte('1'))`）��?
            // 只认不带 Shift ��?'1'..'6'（原��?`case byte(key) of byte('1')..byte('6')`，Shift+1='!' 不匹配）
            if (!(k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift)))
            {
                for (int n = 0; n < 6; n++)
                {
                    Keys dk = (Keys)((int)Keys.D1 + n);
                    if (k.IsKeyDown(dk) && !_prevKs.IsKeyDown(dk))
                    {
                        Diag($"[使用] 数字{n + 1} EatItem({n})");
                        _ui.EatItem(n);
                    }
                }
            }
        }

        // ---- 施法键：台湾 ClMain.pas @1801-1809 FormKeyDown ��?@1608-1620 ProcessKeyMessages ----
        // F1..F8 按下 ��?节流��?500+MagicDelayTime）记 ActionKey(@1806) ��?当帧消费 ��?UseMagic(MouseX, MouseY, GetMagicByKey(@2039-2052))
        if (_ui != null && _ui.Ready && _player != null && !_chatOpen && !_mapPanelOpen && !dlgActive)
        {
            for (int n = 0; n < 8; n++)
            {
                Keys fk = (Keys)((int)Keys.F1 + n);
                if (k.IsKeyDown(fk) && !_prevKs.IsKeyDown(fk))
                {
                    if (_totalMs - _latestSpellTime > 500 + _magicDelayTime)
                        _actionKey = (int)'1' + n;   // @1806 ActionKey := Key
                    else
                        Diag($"[Magic] F{n + 1} 施法节流（{_totalMs - _latestSpellTime:F0}ms <= {500 + _magicDelayTime}ms，丢弃）");
                }
            }
            if (_actionKey != 0)   // @1608-1620 ProcessKeyMessages
            {
                char keyCh = (char)_actionKey;
                _actionKey = 0;                                        // @1615
                MagicInfo pcm = _ui.Inv.GetMagicByKey(keyCh);           // @1613
                // @1616 TargetX := -1（本地无步进目标，略��?
                if (pcm == null)
                    _ui.OnSysMsg?.Invoke($"未绑定魔法快捷键 {(char)keyCh}（F{(char)keyCh}）。");
                else
                    UseMagic(ms.X, ms.Y, pcm);                          // @1613
            }
        }

        // G 键手动覆盖光照等级（**台湾无此��?*，仅用于光照调试）��?
        // 0��?��?��?��?，其��?4 = 取消覆盖交还昼夜；不动昼夜的 UiGlobal.DarkLevel��?

        // L 键切换「光源测试」（调试用，非台湾语义）��?
        // 缘由：台��?@1122-1138 只登记取景范围内的地图光格，��?_mapList 各图出生��?±13 格内
        // 确实没有非零光格��?4.9 全图扫描已证实），导致格光晕路径一直没有实机样例��?
        // 开启后在人物周��?±3 格人��?light=5，仍��?AddLight ��?CheckOverLight ��?UpdateBright
        // ��?ApplyLightMap 同一条链路（nocheck=false，叠加限制照常生效）��?

        // N 键切换雨效（本地增补：台湾客户端源码全文��?Rain/Weather/Snow，非 1:1��?
        // 【已屏蔽】RAIN_ENABLED=false 时按键不响应；代码与纹理生成方法全部保留，改 false→true 即可恢复��?

        // K 键受伤（台湾 ActStruck 3 ��?70ms）、M 键死��?复活（ActDie 4 ��?120ms，播完保持尸体帧��?
        // 外观切换（[ ] 武器 / F5 F6 发型 / F7 F8 衣服，调试用）��?
        // 台湾��?WEAPONfeature/HAIRfeature/DRESSfeature ��?Myself.Feature 解码（ClMain.pas @4703），
        // 协议未接，本地改为「改一个字��?��?FeatureBits.Make 重新打包 ��?ApplyFeature 重算三条 Offset」，
        // 走的就是台湾 FeatureChanged 那条路径��?
        // 消息框键盘（台湾 DMsgDlgKeyDown @2115-2135：Enter=13 / Esc=27��?
        // 输入框模式（mbAbort）另收字符与退格，台湾 EdDlgEdit ��?TEdit、MaxLength=30 @636��?
        if (memoActive)
        {
            // 台湾 TMemo 有焦点：Enter 插入换行（不提交，提交只��?DGEOk 按钮）、Backspace 删字��?
            // 方向键移光标；Esc 台湾没绑，Local 也不绑��?
            if (k.IsKeyDown(Keys.Enter) && !_prevKs.IsKeyDown(Keys.Enter) && !IsImeComposing())
                _ui.MemoKeyDown(13);
            else if (BackRepeat(k))                                     // 按住可连续删（对��?TEdit 自动重复��?
                _ui.MemoKeyDown(8);
            else if (k.IsKeyDown(Keys.Left) && !_prevKs.IsKeyDown(Keys.Left))
                _ui.MemoKeyDown(37);
            else if (k.IsKeyDown(Keys.Right) && !_prevKs.IsKeyDown(Keys.Right))
                _ui.MemoKeyDown(39);
            else if (k.IsKeyDown(Keys.Up) && !_prevKs.IsKeyDown(Keys.Up))
                _ui.MemoKeyDown(38);
            else if (k.IsKeyDown(Keys.Down) && !_prevKs.IsKeyDown(Keys.Down))
                _ui.MemoKeyDown(40);
            else if (!_textInputSeen)
            {
                bool shiftD = k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift);
                foreach (var key in k.GetPressedKeys())
                {
                    if (_prevKs.IsKeyDown(key)) continue;
                    if (key == Keys.LeftShift || key == Keys.RightShift || key == Keys.LeftAlt ||
                        key == Keys.RightAlt || key == Keys.LeftControl || key == Keys.RightControl) continue;
                    char c = KeyToChar(key, shiftD);
                    if (c != '\0') _ui.MemoInput(c);
                }
            }
        }
        else if (dlgActive)
        {
            if (k.IsKeyDown(Keys.Enter) && !_prevKs.IsKeyDown(Keys.Enter) && !IsImeComposing())
                _ui.DlgKeyDown(13);
            else if (k.IsKeyDown(Keys.Escape) && !_prevKs.IsKeyDown(Keys.Escape) && !IsImeComposing())
                _ui.DlgKeyDown(27);
            else if (BackRepeat(k))                                     // 按住可连续删（EdDlgEdit 同为 TEdit��?
                _ui.DlgBackspace();
            else if (!_textInputSeen)   // TextInput 链路可用时由它负责（含中文），此处仅 ASCII 兜底
            {
                bool shiftD = k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift);
                foreach (var key in k.GetPressedKeys())
                {
                    if (_prevKs.IsKeyDown(key)) continue;
                    if (key == Keys.LeftShift || key == Keys.RightShift || key == Keys.LeftAlt ||
                        key == Keys.RightAlt || key == Keys.LeftControl || key == Keys.RightControl) continue;
                    char c = KeyToChar(key, shiftD);
                    if (c != '\0') _ui.DlgTextInput(c);
                }
            }
        }
        // 控制台输入（1:1 台湾 EdChatKeyPress：回车发��?ESC 关闭；PageUp/PageDown 翻聊天板��?
        else if (_chatOpen && _chat.Visible)
        {
            // 弹框（模态窗）打开时 EdChat 被 HideAllControls 隐掉，真控件也要同步收起来，
            // 否则焦点还在文本框上，弹框点不动
            if (_ui != null && _ui.HasModalWindow)
            {
                CloseChat();
            }
            else
            {
                // 真 TEdit 模式下键盘全进文本框（焦点在它上面），游戏线程只读文本与两个标志位
                _chatBuf = _chat.Text;
                _chat.SetBounds(208 + (ScreenW - 800) / 2, ScreenH - 23, 387, 16);
                // 焦点自愈：WinForms 的 SetFocus 偶发被系统拒，焦点丢了就看不出光标；
                // 每 0.6s 用 GetFocus 实测一次，真丢了才补（避免反复 SetFocus 把光标打回开头）
                if ((int)(_totalMs - _chatFocusTick) > 600)
                {
                    _chatFocusTick = (int)_totalMs;
                    _chat.KeepFocus();
                }
                if (_chat.TakeLostFocus())
                {
                    // 用户要求：输入框显示时鼠标点其他地方 → 输入框就失去焦点。
                    // 这里不再抢回焦点（焦点回游戏，人物照常走/打），只在整个游戏窗口退到后台时才按取消关闭，
                    // 免得输入法留在别的程序上。
                    if (!OverlayThread.IsHostForeground()) CloseChat();
                    Diag("[Chat] 点到别处，输入框失焦");
                }
                else if (_chat.HasFocus)
                {
                    if (_chat.TakeEnter())
                    {
                        SendSay(_chatBuf);          // 台湾 EdChatKeyPress: FrmMain.SendSay(EdChat.Text)
                        CloseChat();
                    }
                    else if (_chat.TakeEsc())
                    {
                        CloseChat();
                    }
                }
                else
                {
                    // 失焦状态下按键都在游戏这边（文本框收不到）：回车仍按框里现有文本发送，
                    // ESC 取消 —— 对齐台湾 EdChatKeyPress 的「回车发送 / ESC 关闭」语义。
                    if (k.IsKeyDown(Keys.Enter) && !_prevKs.IsKeyDown(Keys.Enter) && !IsImeComposing())
                    {
                        SendSay(_chatBuf);
                        CloseChat();
                    }
                    else if (k.IsKeyDown(Keys.Escape) && !_prevKs.IsKeyDown(Keys.Escape) && !IsImeComposing())
                    {
                        CloseChat();
                    }
                }
            }
        }
        else if (_chatOpen)
        {
            bool enterRaw = k.IsKeyDown(Keys.Enter) && !_prevKs.IsKeyDown(Keys.Enter);
            if (enterRaw) Diag($"[Chat] Enter down  ime={IsImeComposing()} buf=\"{_chatBuf}\"");
            bool enter = enterRaw && !IsImeComposing();
            bool esc = k.IsKeyDown(Keys.Escape) && !_prevKs.IsKeyDown(Keys.Escape) && !IsImeComposing();
            bool back = BackRepeat(k);   // 按住可连续删（台��?EdChat ��?TEdit，系统自带自动重复）
            if (enter)
            {
                SendSay(_chatBuf); // 台湾 EdChatKeyPress: FrmMain.SendSay(EdChat.Text)
                CloseChat();
            }
            else if (esc)
            {
                CloseChat();
            }
            else if (k.IsKeyDown(Keys.V) && !_prevKs.IsKeyDown(Keys.V) &&
                     (k.IsKeyDown(Keys.LeftControl) || k.IsKeyDown(Keys.RightControl)))
            {
                // Ctrl+V 粘贴（台��?TEdit 标准行为；MonoGame 无剪贴板 API，直��?CF_UNICODETEXT 支持中文��?
                string clip = ReadClipboardText().Replace("\r", "").Replace("\n", " ");
                if (clip.Length > 0)
                {
                    int room = 70 - _chatBuf.Length;
                    if (clip.Length > room) clip = clip.Substring(0, Math.Max(0, room));
                    _chatBuf += clip;
                    Diag($"[Chat] 粘贴 \"{clip}\" \"{_chatBuf}\"");
                }
            }
            else if (back)
            {
                if (_chatBuf.Length > 0) _chatBuf = _chatBuf.Substring(0, _chatBuf.Length - 1);
            }
            else if (!_textInputSeen) // TextInput 链路可用时由它负责（含中文），此处仅��?ASCII 兜底
            {
                bool shift = k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift);
                foreach (var key in k.GetPressedKeys())
                {
                    if (_prevKs.IsKeyDown(key)) continue; // 仅按键瞬间输入（台湾 TEdit KeyPress 单次，防按住连发��?
                    if (key == Keys.LeftShift || key == Keys.RightShift || key == Keys.LeftAlt ||
                        key == Keys.RightAlt || key == Keys.LeftControl || key == Keys.RightControl) continue;
                    char c = KeyToChar(key, shift);
                    if (c != '\0' && _chatBuf.Length < 70) _chatBuf += c; // MaxLength=70
                }
            }
        }
        else if (k.IsKeyDown(Keys.Enter) && !_prevKs.IsKeyDown(Keys.Enter) && !IsImeComposing())
        {
            // 台湾 FormKeyPress @1999：byte(' '), 13 → EdChat.Visible:=TRUE / SetFocus / Text := '!~'(行会聊天) 或 ''
            OpenChat(_ui != null && _ui.GuildChatMode ? "!~" : "");
        }
        // 空格键打开输入框（台湾 FormKeyPress @1999：byte(' '), 13 同一分支）
        else if (k.IsKeyDown(Keys.Space) && !_prevKs.IsKeyDown(Keys.Space) && !_mapPanelOpen && !_attackTest && !IsImeComposing())
        {
            OpenChat(_ui != null && _ui.GuildChatMode ? "!~" : "");
        }
        else
        {
            // @ / ! / "/" 直接弹出输入框并预填（台��?FormKeyPress @2012-2033��?
            bool shiftPre = k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift);
            bool at = shiftPre && k.IsKeyDown(Keys.D2) && !_prevKs.IsKeyDown(Keys.D2);
            bool bang = shiftPre && k.IsKeyDown(Keys.D1) && !_prevKs.IsKeyDown(Keys.D1);
            bool slash = !shiftPre && k.IsKeyDown(Keys.OemQuestion) && !_prevKs.IsKeyDown(Keys.OemQuestion);
            if ((at || bang || slash) && !_mapPanelOpen && !_attackTest)
            {
                if (slash && _whisperName.Length > 2)
                    OpenChat("/" + _whisperName + " "); // 台湾：WhisperName 非空 ��?"/名字 "
                else
                    OpenChat(at ? "@" : bang ? "!" : "/");
            }
        }
        // 聊天板翻页（台湾 ClMain FormKeyDown @1898-1920：Up/Down 单行、PgUp/PgDn 步长 VIEWCHATLINE=9��?
        if (!_chatOpen)
        {
            if (k.IsKeyDown(Keys.Up) && !_prevKs.IsKeyDown(Keys.Up))
            {
                if (_chatBoardTop > 0) _chatBoardTop--;
            }
            if (k.IsKeyDown(Keys.Down) && !_prevKs.IsKeyDown(Keys.Down))
            {
                if (_chatBoardTop < _chatStrs.Count - 1) _chatBoardTop++;
            }
        }
        if (k.IsKeyDown(Keys.PageUp) && !_prevKs.IsKeyDown(Keys.PageUp))
        {
            _chatBoardTop -= 9;
            if (_chatBoardTop < 0) _chatBoardTop = 0;
        }
        if (k.IsKeyDown(Keys.PageDown) && !_prevKs.IsKeyDown(Keys.PageDown))
        {
            _chatBoardTop += 9;
            if (_chatBoardTop + 9 > _chatStrs.Count) _chatBoardTop = Math.Max(0, _chatStrs.Count - 9);
        }
        // 昼夜四态验收键：Ctrl+D 循环 0��?��?��?��?*台湾客户端无此键**，仅为实机验收四态用��?
        // 正常运行时由 UpdateDayTime 按本机时钟推进，此键只临时改��?UiGlobal.DayBright 并锁定，
        // Ctrl+Shift+D 解除锁定交还给时钟）

        _prevKs = k;

        base.Update(gameTime);
    }

    /// <summary>
    /// 台湾 DrawScrn.pas @285-353 —��?人物头顶三样（血��?��?名字 ��?说话），1:1 顺序与语义��?
    /// 三者都画在 MSurface（屏幕层）上；光照只作用 ObjSurface（PlayScn @1241-1243），故不受黑暗影响��?
    /// 锚点 SayX/SayY ��?PlayScn.pas @1098-1101 每帧计算��?
    ///   SayX := (Rx - Map.ClientRect.Left) * UNITX + defx + ShiftX + 24
    ///           defx = -UNITX*2 - ShiftX + AAX + 14（@931）→ ShiftX 抵消
    ///           ��?SayX = 格左 + 24 = 格中心（本地��?= AnchorX 390��?
    ///   SayY(��? := m + UNITY + ShiftY + 16 - 95 + DownDrawLevel*UNITY
    ///   SayY(��? := m + UNITY + ShiftY + 16 - 60 + DownDrawLevel*UNITY
    ///   其中 `m` 是「该格顶边的屏幕 y」：@931-934 `defy := -UNITY*2 - Myself.ShiftY`��?
    ///   @937 `m := defy - UNITY`，循环体每行 `Inc(m, UNITY)`（@1114），
    ///   ��?@1102-1104 `actor.DrawChr(ObjSurface, x, m + DownDrawLevel*UNITY)` 把这��?m 当格顶用��?
    ///   ��?��?SayY = 格顶屏幕_y + 32 + 16 - 95 = 格顶屏幕_y - 47；死 = 格顶屏幕_y - 12（差 35）��?
    ///   ShiftY 已被本地浮点相机 _camY 吸收（等��?defy ��?-Myself.ShiftY 项），不再单独加��?
    /// </summary>
    private void DrawActorOverlay()
    {
        if (_player == null || _map == null || _gdi == null || _spriteBatch == null) return;
        HumPlayer me = _player;

        // ---- @1098-1101 头顶锚点（每帧算，等��?PlayScn 角色绘制循环��?---
        // SayX := (Rx - ClientRect.Left)*UNITX + defx + ShiftX + 24；defx = -UNITX*2 - ShiftX + AAX + 14（@931��?
        //   ��?ShiftX 抵消，恒 = 格左 + 24 = 格中��?
        me.SayX = (int)(me.GridX * MapFile.UnitX - _camX) + 24;
        // SayY := m + UNITY + ShiftY + 16 - 95(+ DownDrawLevel*UNITY)
        int cellTopY = (int)(me.GridY * MapFile.UnitY - _camY);          // 该格顶边屏幕 y
        // PlayScn.pas@937 `m := defy - UNITY`（defy = -UNITY*2 - ShiftY）只给出「扫描起点」那一行的 m，
        //   循环里每行 `Inc(m, UNITY)`（@979），所以轮到 j 行时 m 就是**该行格顶**的屏幕 y，
        //   不是「上一行底边」。@1101 `SayY := m + UNITY + ShiftY + 16 - 95` 代入后：
        //   m 里的 -ShiftY 与 +ShiftY 抵消 → SayY = 格顶 + 32 + 16 - 95 = 格顶 - 47。
        //   2026-11-08 实测日志 SayY=173 / cellTop=252 得出旧写法（-79）比原文多减一格（32px），
        //   于是血条被顶到头顶上方 41px、名字却贴在 sprite 顶 —— 两者一个太远一个太近，正是用户报的区。
        int syBase = cellTopY + 32 + 16 - 95;                            // @1101 = 格顶 - 47
        me.SayY = me.IsDead ? syBase + 35 : syBase;                      // @1100 死用 -60，差 35

        if (!_hbLogged)
        {
            _hbLogged = true;
            Diag($"[血条] SayX={me.SayX} SayY={me.SayY} cellTop={cellTopY} GridY={me.GridY} camY={_camY:F1} " +
                $"OpenHealth={me.BoOpenHealth}/{me.BoInstanceOpenHealth} Dead={me.IsDead} " +
                $"HP={_me.Hp}/{_me.MaxHp} ={_prguse2?.GetFrame(0).Width}x{_prguse2?.GetFrame(0).Height} " +
                $"={_prguse2?.GetFrame(1).Width}x{_prguse2?.GetFrame(1).Height}");
        }

        // ---- @289-303 血条：条件 (BoOpenHealth or BoInstanceOpenHealth) and not Death ----
        // 本人的血条本地按未死亡即画（台湾 @289 的 BoOpenHealth 对 Myself 由组队/自身状态点亮）。
        // 故只剩「未死亡」一道门；BoInstanceOpenHealth 的独��?5 秒超时仍��?@290-292 生效��?
        if (!me.IsDead)
        {
            if (me.BoInstanceOpenHealth &&
                Environment.TickCount - (int)me.OpenHealthStart > (int)me.OpenHealthTime)
                me.BoInstanceOpenHealth = false;                    // @290-292 到期自动��?
            // 台湾这两��?Draw 直接落在 MSurface 上；本地 SpriteBatch ��?DrawMiniMap 之后可能已处��?
            // Closed 状态（Draw 会被静默丢弃），故此处自成一��?Begin/End，画完再重开交给 DrawHud��?
            try { _spriteBatch.End(); } catch { }
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            DrawHealthBar(0, me.SayX, me.SayY - 10, -1);                             // @293-295 黑底整条（原文不含帧热点）
            if (_me.MaxHp > 0)
                DrawHealthBar(1, me.SayX, me.SayY - 10,                              // @296-302 红条按血量裁右边
                    (int)MathF.Round((float)_me.Hp / _me.MaxHp * 100f));
            DrawHpText(me.SayX, me.SayY - 26, _me.Hp, _me.MaxHp, _me.Level, true);       // 本人常驻文字血量
            // ---- @287-304 其余 actor 的头顶血条（台湾是 `for k := 0 to ActorList.Count-1` 全量循环）----
            // 条件 `(actor.BoOpenHealth or actor.BoInstanceOpenHealth) and not actor.Death`；
            // 本地原先只给自己画，别人与 NPC 一根都没有，正是「别人头顶没血条」的缺口。
            foreach (RemoteActor ra in _actors.Values)
            {
                if (ra == null || ra.Recog == _myRecog) continue;                  // 自己上面已画
                // 台湾 PlayScn.pas@707-712：`(GetTickCount - ViewList[i].LastTick) > 5000 and ViewList[i].Index > 0`
                //   → actor.BoOpenHealth := FALSE（5 秒没被 ViewList 刷新就自动熄灭，血条不是常显）。
                // 本地没有 ViewList 数组，用 `LastTick != 0` 表示「该 actor 进过 ViewList」：
                // 台湾 ViewList 项一建立就写 LastTick（ClMain.pas@4375），从此恒有值；怪物从不进 ViewList，
                // 所以怪物不受这条影响（它们只由 SM_OPENHEALTH 点亮、由服务端 SM_CLOSEHEALTH 熄灭）。
                if (ra.LastTick != 0 && Environment.TickCount - ra.LastTick > 5000)
                    ra.BoOpenHealth = false;
                bool healthOn = ClientConfig.AlwaysShowMonsterHealthBar
                    || ra.BoOpenHealth || ra.BoInstanceOpenHealth;
                if (!healthOn) continue;                                        // 开关没开的 actor 不画（台湾一致）
                if (ra.Dead) continue;
                if (ra.SayY == 0 && ra.SayX == 0) continue;                         // DrawRemoteActor 还没给锚点
                if (ra.SayX < -64 || ra.SayX > ScreenW + 64) continue;              // 横向离屏
                if (ra.SayY < -32 || ra.SayY > ScreenH + 32) continue;              // 纵向离屏
                DrawHealthBar(0, ra.SayX, ra.SayY - 10, -1);
                if (ra.MaxHp > 0)
                    DrawHealthBar(1, ra.SayX, ra.SayY - 10,
                        (int)MathF.Round((float)ra.Hp / ra.MaxHp * 100f));
                if (ra.BoShowHpText)
                {
                    bool human = FeatureBits.Race(ra.Feature) == 0;   // 人形玩家带等级，怪物不带
                    DrawHpText(ra.SayX, ra.SayY - 26, ra.Hp, ra.MaxHp, 0, human);
                }
                else if (_dbgZeroHp.Add(ra.Recog))
                    Log($"[DBG-HEALTH] bar-on recog={ra.Recog} name={ra.UserName} Hp={ra.Hp} MaxHp={ra.MaxHp} BoOpen={ra.BoOpenHealth} BoInst={ra.BoInstanceOpenHealth}");
            }
            _spriteBatch.End();
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        }

        // ---- @307-326 名字：台湾只在「点选目��?FocusCret」或「选中自己 BoSelectMyself」时��?----
        if (_boSelectMyself)
            NameTextOut(me.SayX, me.SayY + 30, _me.NameColor);                       // @319-326（原文不含帧热点）

        // ---- @330-353 说话��? 秒存活、死亡灰 clGray 平时��?clWhite、黑��?BoldTextOut ----
        if (_sayDbgOn && me.SayText.Length > 0)
            Diag("[Say] self sx=" + me.SayX + " sy=" + me.SayY + " lc=" + me.SayLineCount + " age=" + (Environment.TickCount - (int)me.SayTime) + " text=" + me.SayText);
        if (me.SayText.Length > 0)
        {
            if (Environment.TickCount - (int)me.SayTime < 4 * 1000) // @335
            {
                Color fc = me.IsDead ? new Color(128, 128, 128) : Color.White;
                for (int i = 0; i < me.SayLineCount; i++)
                {
                    int w = (int)MathF.Ceiling(_gdi.MeasureWidth(me.SayLines[i]));
                    me.SayWidths[i] = w;
                    _gdi.DrawOutlined(_spriteBatch, me.SayLines[i],
                        me.SayX - w / 2,                            // @339 每行水平居中
                        me.SayY - me.SayLineCount * 16 + i * 14 - 10, // @340 行距 14，整块上��?LineCount*16（本地再上移 10px，见清单标注��?
                        fc, Color.Black);                           // @341-347
                }
            }
            else me.SayText = "";                                   // @349-350 超时清空
        }

        // ---- 台湾 Actor.pas@307-326：其他角色的名字只在 FocusCret（鼠标所��?/ 点选目标）时画 ----
        // 命中用台��?TActor.CheckSelect（@610）：判像素点是否落在角色图矩形内��?
        // 之前按「格坐标」判，而角色图是向上生长的精灵（脚在格底），鼠标指身体时算到的是上方格子，
        // 只有指脚底那一线才命中 —��?所以必须按像素矩形��?
        if (_map == null || MapFile.UnitX <= 0 || MapFile.UnitY <= 0) return;
        // 台湾 DrawScrn.pas@309-318 画的就是 FocusCret 本身；它与 @1608 的提亮、@1163 的重绘
        // 是**同一个指针**。这里直接复用 DrawActorRows 算好的 _focusRecog，不再自己重算，
        // 保证「名字 / 提亮 / 重绘」永远指向同一个目标（含右键 DupSelection 切换后的那个）。
        RemoteActor focus = null;
        if (_focusRecog != 0 && _actors != null) _actors.TryGetValue(_focusRecog, out focus);
        if (focus != null && focus.UserName.Length > 0)
        {
            string txt = focus.DescUserName.Length > 0
                ? focus.DescUserName + "\\" + focus.UserName
                : focus.UserName;                                    // @312/@320
            int fx = (int)((focus.RX >= 0 ? focus.RX : focus.X) * MapFile.UnitX - _camX) + 24 + (int)focus.ShiftX;
            // @1098 SayX 里的 defx 含 -UNITX*2 + AAX + 14，+24 → 净 -62，与本地 +24（格左+24=格中心）等价
            // @1101 SayY = m + UNITY + ShiftY + 16 - 95 = 格顶 - 47（见 DrawActorOverlay 的推导）；
            // 名字再 +30 → 格顶 - 17。旧写法漏了 UNITY，整块被抬高 32px。
            int fy = (int)((focus.RY >= 0 ? focus.RY : focus.Y) * MapFile.UnitY - _camY) + (int)focus.ShiftY + 32 + 16 - 95 + 30;
            int fw = (int)MathF.Ceiling(_gdi.MeasureWidth(txt));
            Color fcol = new Color((focus.NameColor >> 16) & 0xFF,
                                   (focus.NameColor >> 8) & 0xFF, focus.NameColor & 0xFF);
            _gdi.DrawOutlined(_spriteBatch, txt, fx - fw / 2, fy, fcol, Color.Black);  // @319-326 居中
        }

        // ---- @330-353 远端说语气泡 ----
        // 台湾 @332 是 `for k:=0 to ActorList.Count-1` 对**所有** actor 画气泡，本地原先只有本人
        // 那一段（上面），远端说一句都看不到。SayLines/SayWidths 由 SayActor 按 150px 折行填充。
        foreach (RemoteActor ra in _actors.Values)
        {
            if (ra == null || ra.Recog == _myRecog) continue;                 // 自己上面已画
            if (_sayDbgOn && ra.SayText != null && ra.SayText.Length > 0)
                Diag("[Say] recog=" + ra.Recog + " my=" + _myRecog + " sx=" + ra.SayX + " sy=" + ra.SayY + " lc=" + ra.SayLineCount + " age=" + (Environment.TickCount - (int)ra.SayTime) + " text=" + ra.SayText);
            if (ra.SayText == null || ra.SayText.Length == 0) continue;       // @334 Saying[0] <> ''
            if (ra.SayX == 0 && ra.SayY == 0) continue;                       // 头顶锚点还没算出来
            if (Environment.TickCount - (int)ra.SayTime >= 4 * 1000)
            { ra.SayText = ""; continue; }                                    // @335 4 秒超时
            if (ra.SayX < -64 || ra.SayX > ScreenW + 64) continue;            // 横向离屏
            if (ra.SayY < -32 || ra.SayY > ScreenH + 40) continue;            // 纵向离屏
            DrawSayBubble(ra.SayText, ra.SayLines, ra.SayLineCount, ra.SayWidths,
                          ra.SayX, ra.SayY, ra.Dead, false);
        }

        // ---- DrawScrn.pas@368-387 区域状态（SM_AREASTATE → AreaStateValue）----
        // 时序与台湾一致：@1249 贴完 ObjSurface、@1255 画完小地图之后才轮到 DrawScreen，
        // 所以这层不受光照变暗与死亡灰度影响（本地 DrawActorOverlay 的调用时机同在灰度之后）。
        //
        // @370-372 `if (AreaStateValue and $04) <> 0 then BoldTextOut(MSurface, 0, 0, clWhite, clBlack, ...)`
        //   $04 = AREA_FREEPK（Grobal2.pas@794）。服务端 ObjBase.pas@11777 `if BoInFreePKArea then n := n or AREA_FREEPK`，
        //   而 @11882 `BoInFreePKArea := UserCastle.IsCastleWarArea (PEnvir, CX, CY)` → 实际是攻城战区域。
        //   原文那串字符用 cp950 解出来是「攻城區域」（cp936 解会成乱码），按简体输出「攻城区域」。
        if ((_areaStateValue & 0x04) != 0)
            _gdi.DrawOutlined(_spriteBatch, "攻城区域", 0, 0, Color.White, Color.Black);

        // @377-387 其余标志位：k 累加前一张的宽度，x = SCREENWIDTH - k → 从右上角往左依次排。
        // 原文条件是 `AreaStateValue and ($01 shr i)` —— 是 shr 不是 shl，i>=1 时右移结果恒为 0，
        // 所以实际只有 i=0（AREA_FIGHT = $01）会命中，AREA_SAFE = $02 在本客户端没有任何图标，
        // AREA_FREEPK = $04 只走上面那行文字。这是台湾原版的写法，按「照抄不猜」保持一致，不自行补画。
        if (_progUse != null)
        {
            int k = 0;
            for (int i = 0; i <= 15; i++)
            {
                if ((_areaStateValue & (0x01 >> i)) == 0) continue;
                Texture2D d = _progUse.GetTexture(GraphicsDevice, 150 + i);   // AREASTATEICONBASE=150（DrawScrn.pas@16）
                if (d == null) continue;
                WilFrame df = _progUse.GetFrame(150 + i);
                k += df.Width;
                _spriteBatch.Draw(d, new Vector2(ScreenW - k, 0), Color.White);  // @384 MSurface.Draw(SCREENWIDTH-k, 0, ...)
            }
        }
    }

    /// <summary>
    /// 台湾 TActor.CheckSelect(dx, dy)（Actor.pas@610）：像素点是否落在该角色当前帧的绘制矩形内��?
    /// 判的是图矩形（x+Px .. x+Px+Width / y+Py .. y+Py+Height），不是格坐标��?
    /// </summary>
    private RemoteActor FindActorAtPixel(int mx, int my)
    {
        if (_map == null) return null;
        foreach (RemoteActor a in _actors.Values)
        {
            if (a == null || a.Recog == _myRecog) continue;
            if (!BodyFrameOf(a, out WilLibrary lib, out int idx, out _)) continue;
            WilFrame f = lib.GetFrame(idx);
            int sx = (int)((a.RX >= 0 ? a.RX : a.X) * MapFile.UnitX - _camX) + a.ShiftX + f.Px;
            int sy = (int)((a.RY >= 0 ? a.RY : a.Y) * MapFile.UnitY - _camY) + a.ShiftY + f.Py;
            int dx = mx - sx, dy = my - sy;
            // 台湾 TActor.CheckSelect（Actor.pas@1532-1546）：
            //   c := BodySurface.Pixels[dx, dy];
            //   if (c <> 0) and (Pixels[dx-1,dy] <> 0) and (Pixels[dx+1,dy] <> 0)
            //              and (Pixels[dx,dy-1] <> 0) and (Pixels[dx,dy+1] <> 0) then Result := TRUE;
            // 即逐像素判透明度（还要上下左右 4 邻都不透明，避免选中细边缘）��?
            // 之前本地用整帧外接矩形判断，矩形里大片透明像素也算命中，点角色旁边的空地照样选中��?
            if (lib.IsOpaque(idx, dx, dy) &&
                lib.IsOpaque(idx, dx - 1, dy) && lib.IsOpaque(idx, dx + 1, dy) &&
                lib.IsOpaque(idx, dx, dy - 1) && lib.IsOpaque(idx, dx, dy + 1))
                return a;
        }
        return null;
    }

    /// <summary>
    /// 血条单帧（台湾 @295 / @301：`MSurface.Draw(actor.SayX - d.Width div 2, actor.SayY - 10, rc, d, TRUE)`）��?
    /// ratio = -1 画整条（黑底）；否则��?@300 `rc.Right := Round((rc.Right-rc.Left) / MaxHP * HP)`
    /// 把右边界按血量比例截断（100 = 满血）��?
    /// </summary>
    private void DrawHealthBar(int frameIdx, int cx, int y, int ratio)
    {
        if (_prguse2 == null || frameIdx >= _prguse2.ImageCount) return;
        // 台湾 WIL 调色板第 4 字节恒为 0（BGR 之后那个保留字节），若直接当 alpha 用会整条透明��?
        // 故这里按 Prguse2.wil ��?0/1 的实测像素索引自建纹理（素材仍是那两帧，像素 1:1）：
        //   ��?0：上下各 1px 边框 + 左右��?1px 边框 = idx18 RGB(16,8,8)；框��?idx0 = 透明
        //   ��?1：同样边��?= idx18；框��?idx249 = RGB(255,0,0) 纯红
        if (_hbBlack == null || _hbRed == null)
        {
            _hbBlack = new Texture2D(GraphicsDevice, 32, 4);
            _hbRed = new Texture2D(GraphicsDevice, 32, 4);
            Color[] a = new Color[128], b = new Color[128];
            Color border = new Color(16, 8, 8);                     // idx18
            Color red = new Color(255, 0, 0);                       // idx249
            for (int yy = 0; yy < 4; yy++)
                for (int xx = 0; xx < 32; xx++)
                {
                    bool edge = (yy == 0 || yy == 3 || xx == 0 || xx == 31);
                    a[yy * 32 + xx] = edge ? border : Color.Transparent;   // ��?0 idx0 透明
                    b[yy * 32 + xx] = edge ? border : red;                 // ��?1 纯红
                }
            _hbBlack.SetData(a);
            _hbRed.SetData(b);
        }
        Texture2D tex = frameIdx == 0 ? _hbBlack : _hbRed;
        int w = 32;
        if (ratio >= 0)
        {
            if (ratio <= 0) return;                                 // 空血不画红条
            w = (int)MathF.Round(32 * (ratio / 100f));
        }
        _spriteBatch.Draw(tex,
            new Rectangle(cx - 32 / 2, y, w, 4),                    // @295 x - d.Width div 2
            new Rectangle(0, 0, w, 4),
            Color.White);
    }

    /// <summary>血条上方居中绘制文字血量 `Hp/MaxHp[/Level]`，白字黑描边。
    /// showLevel=false 时不拼等级段（怪物不显示等级）。</summary>
    private void DrawHpText(int cx, int y, int hp, int maxHp, int level, bool showLevel)
    {
        if (_gdi == null || !ClientConfig.ShowHpText) return;
        string s = showLevel ? $"{hp}/{maxHp}/{level}" : $"{hp}/{maxHp}";
        int w = (int)MathF.Ceiling(_gdi.MeasureWidth(s));
        _gdi.DrawOutlined(_spriteBatch, s, cx - w / 2, y, Color.White, Color.Black);
    }

    /// <summary>
    /// 名字绘制（台��?DrawScrn.pas @237-252 NameTextOut）：��?'\' 逐段切分（GetValidStr3），
    /// 最��?11 行，每行水平居中（x - TextWidth(nstr) div 2）、行��?12，前��?fcolor、描��?clBlack��?
    /// </summary>
    private void NameTextOut(int x, int y, int colorRgb)
    {
        string uname = _me.DescUserName + "\\" + _me.UserName;      // @312 / @320
        Color fc = new Color((colorRgb >> 16) & 0xFF, (colorRgb >> 8) & 0xFF, colorRgb & 0xFF);
        string[] parts = uname.Split('\\');
        int rows = Math.Min(parts.Length, 11);                      // @243 i:=0 to 10
        int row = 0;                                                // 已画出的行数（空段不占行）
        for (int i = 0; i < rows; i++)
        {
            // 台湾 @244 `if namestr='' then break` 判的是「剩余串」，'\GM002' 首段为空仍会占一行，
            // 于是无称号/无行会的玩家名字被下推 12px 压到头顶上。此处让空段不占行，
            // 让 SayY+30 严格落在精灵帧顶上方 1px（Hum Py=-48、格顶-79+30 = 帧顶-1）。
            if (parts[i].Length == 0) continue;
            int w = (int)MathF.Ceiling(_gdi.MeasureWidth(parts[i]));
            _gdi.DrawOutlined(_spriteBatch, parts[i],
                x - w / 2, y + row * 12,                            // @247-248
                fc, Color.Black);
            row++;
        }
    }

    /// <summary>台湾 TActor.Say（Actor.pas@2365-2422 全文）的本地实现：
    /// <code>
    /// const MAXWIDTH = 150;
    /// SayTime := GetTickCount;  SayLineCount := 0;
    /// n := 0; loop := TRUE;
    /// while loop do begin
    ///    temp := ''; i := 1; len := Length(str);
    ///    while TRUE do begin
    ///       if i > len then begin loop := FALSE; break; end;
    ///       if byte(str[i]) >= 128 then begin
    ///          temp := temp + str[i]; Inc(i);
    ///          if i &lt;= len then temp := temp + str[i] else begin loop := FALSE; break; end;
    ///       end else temp := temp + str[i];
    ///       aline := Canvas.TextWidth(temp);
    ///       if aline > MAXWIDTH then begin
    ///          Saying[n] := temp;  SayWidths[n] := aline;  Inc(SayLineCount);  Inc(n);
    ///          if n >= MAXSAY then begin loop := FALSE; break; end;
    ///          str := Copy(str, i+1, Len-i);  temp := '';  break;
    ///       end;
    ///       Inc(i);
    ///    end;
    ///    if temp &lt;&gt; '' then if n &lt; MAXWIDTH then begin   // 原文笔误：n &lt; MAXWIDTH（应为 MAXSAY），照抄
    ///       Saying[n] := temp;  SayWidths[n] := Canvas.TextWidth(temp);  Inc(SayLineCount);
    ///    end;
    /// end;
    /// </code>
    /// 关键点：折行是按**像素宽 150** 逐字符累加（不是按 '\' 切），上限 **MAXSAY=5** 行。
    /// </summary>
    private void SayLinesFill(string str, string[] lines, int[] widths, ref int lineCount)
    {
        const int MAXWIDTH = 150;
        lineCount = 0;
        str = str ?? "";
        int n = 0;
        bool loop = true;
        string rest = str;
        while (loop)
        {
            string temp = "";
            int i = 0;
            while (true)
            {
                if (i >= rest.Length) { loop = false; break; }
                temp += rest[i];
                int aline = (int)MathF.Ceiling(_gdi.MeasureWidth(temp));
                if (aline > MAXWIDTH)
                {
                    if (n < lines.Length) { lines[n] = temp; widths[n] = aline; lineCount++; }
                    n++;
                    if (n >= RemoteActor.MAXSAY) { loop = false; break; }
                    rest = rest.Substring(i + 1);
                    temp = "";
                    break;
                }
                i++;
            }
            // 内层因 i >= rest.Length 退出时，temp 是最后一段剩余文本（对应原文 @2414-2419）
            if (temp.Length > 0 && n < MAXWIDTH)                  // @2415 原文笔误，照抄（恒真）
            {
                if (n < lines.Length) { lines[n] = temp; widths[n] = (int)MathF.Ceiling(_gdi.MeasureWidth(temp)); lineCount++; }
            }
        }
    }

    /// <summary>远端 actor 说话（对应台湾 `actor.Say(str)`，@4585-4586）。</summary>
    private void SayActor(RemoteActor a, string str)
    {
        if (a == null) return;
        a.SayText = str ?? "";
        a.SayTime = (uint)Environment.TickCount;          // @2373
        SayLinesFill(a.SayText, a.SayLines, a.SayWidths, ref a.SayLineCount);
        if (_sayDbgOn) Diag("[Say] set recog=" + a.Recog + " lc=" + a.SayLineCount + " text=" + a.SayText);
    }

    /// <summary>自己说话（对应台湾 `Myself.Say(str)`，本人走同一 TActor.Say）。</summary>
    private void SaySelf(string str)
    {
        if (_player == null) return;
        _player.SayText = str ?? "";
        _player.SayTime = (uint)Environment.TickCount;
        SayLinesFill(_player.SayText, _player.SayLines, _player.SayWidths, ref _player.SayLineCount);
    }

    /// <summary>台湾 DrawScrn.pas@330-353 的说话气泡绘制（单个 actor）：
    /// 存活 4 秒、死亡灰 clGray 平时 clWhite、黑描边、每行水平居中（SayX - SayWidths[i]/2）、
    /// 整块上移 SayLineCount*16、行距 14。本地再上移 10px（历史标注，未改）。
    /// </summary>
    private void DrawSayBubble(string text, string[] lines, int lineCount, int[] widths,
                               int sayX, int sayY, bool dead, bool measure)
    {
        if (text == null || text.Length == 0) return;
        Color fc = dead ? new Color(128, 128, 128) : Color.White;   // @337-341 clGray / @343-347 clWhite
        for (int i = 0; i < lineCount; i++)
        {
            if (lines[i] == null || lines[i].Length == 0) continue;
            int w = widths[i];
            if (measure) { w = (int)MathF.Ceiling(_gdi.MeasureWidth(lines[i])); widths[i] = w; }
            _gdi.DrawOutlined(_spriteBatch, lines[i],
                sayX - w / 2,                                          // @339 每行水平居中
                sayY - lineCount * 16 + i * 14 - 10,                   // @340 行距 14，整块上移 LineCount*16
                fc, Color.Black);                                      // @341-347
        }
    }

    protected override void Draw(GameTime gameTime)
    {
        _aniCount++; // 台湾 MainAniCount 每帧递增��?.map blend ��?AniFrame=10 ��?10 帧光效动画）

        _frameNo++; // 帧计数（burst 日志用）

        // ---------- 登录链绘制（未进游戏时只画登��?/ 开��?/ 角色 / 公告��?---------
        if (!_inGame && _login != null && _login.Ready)
        {
            GraphicsDevice.Clear(new Color(0, 0, 0));
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            _login.Draw(_spriteBatch);
            _spriteBatch.End();
            base.Draw(gameTime);
            return;
        }

        // 进游戏后地图兜底（台��?TMap 不存��?null 状态；缺图只是空白格）
        if (_map == null) _map = MapFile.Empty();

        if (EffectiveDarkLevel > 0 && !(_player != null && _player.IsDead))   // 台湾 PlayScn.pas @911 `if ViewFog then` 才进雾路��?
        {
            GraphicsDevice.SetRenderTarget(_sceneRT);
            GraphicsDevice.Clear(new Color(10, 12, 16));
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            DrawMapLayerBeforeActor();
            DrawActorRows(); // 角色层按行与前景大物件交错（台湾 997-1112：下方行大物件遮人物��?
            DrawMapLayerAfterActor();
            // 台湾 PlayScn.pas@1210-1235 物品闪烁是 `DrawBlend(..., blendmode=1)` -> cliUtil.pas@945-947 走
            // Color256Anti（cliUtil.pas@118-149 BuildAnti：`dest = src + (1-src)*dest`），即 **Screen（滤色）**，不是加法。
            // 魔法特效与打击光效同样是 DrawBlend(...,1)，一并走 Screen。
            // Prguse.wil 410..419 自带的深色底在 Screen 下 src=0 时结果仍是 dest，不会糊成黑方块（原先误按加法理解）。
            // @3719 开的地图+角色批必须在这里先 End：无雾分支（@3772）本来就有这一步，有雾分支漏了，
            //   导致 @3727 的 Begin 在上一批尚未 End 时调用，SpriteBatch 抛
            //   "Begin cannot be called again until End has been successfully called"，
            //   只要走进「EffectiveDarkLevel > 0」的雾图第一帧就崩（无雾图不受影响，所以此前没暴露）。
            _spriteBatch.End();
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendScreen);
            DrawGroundItemFlash();
            DrawMagicEffs(_spriteBatch, true, (long)_totalMs);   // 魔法特效（台湾 PlayScene.pas@1191-… EffectList 绘制，blendmode 1 = Screen）
            // FocusItem 高亮走的是 ceBright（cliUtil.pas@240-265 BuildColorLevels：调色板 RGB ×1.3），
            // **不是** DrawBlend(...,1) 的 Color256Anti，所以不能跟着 Screen 批；仍用加法叠加 0.3 份自身颜色。
            _spriteBatch.End();
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.Additive);
            DrawFocusItemBrighten();
            // 普通混合段：原文 surface.Draw（飞行斧头/箭、Bujauk 飞行段、TNormalDrawEffect）
            _spriteBatch.End();
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            DrawMagicEffs(_spriteBatch, false, (long)_totalMs);
            _spriteBatch.End();
            // 台湾 PlayScn.pas @1241-1243：只画 ObjSurface（对象层）过光照；MSurface 上的小地图、
            // HUD 文字、VCL 界面都在光照之外 —— 下面 SetRenderTarget(null) 正对应「移出 RT」这一步。
            // l112 拆批时这里曾留下一对**没有任何绘制**的 Begin/End（空转），l152 删除。
            GraphicsDevice.SetRenderTarget(null);
            ApplyLighting(_sceneRT); // 清雾��?登记光源+贴光��?��?DarkLevel 查表变暗
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            _spriteBatch.Draw(_sceneRT, new Rectangle(0, 0, ScreenW, ScreenH), Color.White);
            _spriteBatch.End();
            // @1243 DrawFog：dst = dst * 雾屏亮度（GPU 乘法混合，等价台��?BuildColorLevels 查表��?
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: _multiplyBlend);
            _spriteBatch.Draw(_fogTex, new Rectangle(0, 0, ScreenW, ScreenH), Color.White);
            _spriteBatch.End();
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            // 台湾 DrawMiniMap(surface=MSurface) 画在地图表面、光照只作用 ObjSurface ��?小地图不变暗
            if (_ui != null) _ui.DrawMiniMap(_spriteBatch, ScreenW, _player.GridX, _player.GridY, _actors, _myRecog);
            DrawActorOverlay(); // 台湾 DrawScrn.pas @285-353：血��?名字/说话（MSurface 层，光照之外��?
            DrawGroundItemNames(); // 物品名称提到最上层，避免被下一行图标/角色遮住
            DrawHud(); // 左上调试文字（台��?DScreen 文字不在光照范围��?
            _spriteBatch.End();
        }
        else
        {
            // 台湾 PlayScn.pas@1246-1247 的灰度只对 ObjSurface 生效，所以场景层先画进 _sceneRT，
            //   贴到 MSurface 之前判 Myself.Death 再转灰；小地图 / 头顶文字随后画在灰度之上。
            GraphicsDevice.SetRenderTarget(_sceneRT);
            GraphicsDevice.Clear(new Color(10, 12, 16));
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            DrawMapLayerBeforeActor();
            DrawActorRows(); // 角色层按行与前景大物件交错（台湾 997-1112：下方行大物件遮人物��?
            DrawMapLayerAfterActor();
            // 同上有雾分支：闪烁帧 / 魔法特效 / 打击光效都是 Color256Anti = Screen 混合（不是加法）；
            // FocusItem 高亮是 ceBright（调色板 ×1.3），单独留在加法批。
            _spriteBatch.End();
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendScreen);
            DrawGroundItemFlash();
            DrawMagicEffs(_spriteBatch, true, (long)_totalMs);   // 魔法特效（台湾 PlayScene.pas@1191-… EffectList 绘制，blendmode 1 = Screen）
            // FocusItem 高亮走的是 ceBright（cliUtil.pas@240-265 BuildColorLevels：调色板 RGB ×1.3），
            // **不是** DrawBlend(...,1) 的 Color256Anti，所以不能跟着 Screen 批；仍用加法叠加 0.3 份自身颜色。
            _spriteBatch.End();
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.Additive);
            DrawFocusItemBrighten();
            // 普通混合段：原文 surface.Draw（飞行斧头/箭、Bujauk 飞行段、TNormalDrawEffect）
            _spriteBatch.End();
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            DrawMagicEffs(_spriteBatch, false, (long)_totalMs);
            _spriteBatch.End();
            GraphicsDevice.SetRenderTarget(null);
            // 台湾 PlayScn.pas@1246-1247 `if Myself.Death then DrawEffect (0,0,W,H,ObjSurface,ceGrayScale)`；
            //   @1249 才把 ObjSurface 贴到 MSurface，所以这里的灰度不含随后画的小地图与头顶文字。
            if (_player != null && _player.IsDead) ApplyGrayScale(_sceneRT);
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            _spriteBatch.Draw(_player != null && _player.IsDead ? (Texture2D)_grayTex : _sceneRT,
                              new Rectangle(0, 0, ScreenW, ScreenH), Color.White);
            // 台湾 PlayScn.pas @1255-1259：小地图画在 MSurface（场景缓冲）上、光照之��?
            if (_ui != null) _ui.DrawMiniMap(_spriteBatch, ScreenW, _player.GridX, _player.GridY, _actors, _myRecog);
            DrawActorOverlay(); // 台湾 DrawScrn.pas @285-353：血��?名字/说话（MSurface 层，光照之外��?
            DrawGroundItemNames(); // 物品名称提到最上层，避免被下一行图标/角色遮住
            DrawHud();
            _spriteBatch.End();
        }

        // ---------- 雨特效（本地增补，台湾客户端无此系统��?---------
        // 画在场景层之上、操作界面之下：与光照层同样独立��?UI，UI 随后绘制会盖住底面板区域��?
        // 【素材版】纹理已��?LoadContent 里载好，这里只做绘制��?
        // 必须��?NonPremultiplied：BlendState.AlphaBlend 是预乘语义（ColorSourceBlend = One），
        // 而素材转出的 Color 是非预乘（RGB ��?212）⇒ 每层都会��?212 直接加进去，
        // 四层叠加饱和成整屏纯白（这是「发白」的真根因，��?alpha 大小无关）��?
        if (RAIN_ENABLED && _rainOn)
        {
            _spriteBatch.Begin(samplerState: SamplerState.LinearClamp, blendState: BlendState.NonPremultiplied);
            DrawRain();
            _spriteBatch.End();
        }

        // ---------- 操作界面层（最上层，不受光照变暗影响）----------
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        DrawUi();        // 底面��?/ 状态窗 / 背包（聊天行��?PaintBottom 回调在其中画��?
        DrawConsole();   // 输入��?+ 系统消息（台��?EdChat ��?VCL 控件，在画布之上��?
        DrawMapPanel(); // 地图切换面板（Tab 开关，本地调试 UI��?
        DrawCoordLine(); // 台湾 DrawScrn.pas @459：屏幕左下角 MapTitle XX:YY（恒常显示）
        DrawHint();      // 台湾 ClMain.pas @1409 DScreen.DrawHint：悬停提示（在界面之上）
        // 台湾 ClMain.pas @1418-1426：拖动物品时把背包帧居中贴到光标处（��?DrawHint 之后，最顶层��?
        {
            var msDraw = Mouse.GetState();
            _ui.DrawMovingItem(_spriteBatch, msDraw.X, msDraw.Y);
        }
        _spriteBatch.End();

        base.Draw(gameTime);
    }

    /// <summary>
    /// 绘制地图基础层（台湾 PlayScn.PlayScene 894-979）：
    ///   地面 DrawTileMap ��?Blit ��?48×32 平铺小物件（第一��?FrImg，画在角色之前，人物盖小物件��?
    /// 角色层与前景大物件由 DrawActorRows 按行交错绘制（台��?997-1112）��?
    /// </summary>
    private void DrawMapLayerBeforeActor()
    {
        // 台湾 PlayScn.pas@15 LONGHEIGHT_IMAGE=35；@942/@1002 两层 FrImg 的扫描范围是
        //   i: (ClientRect.Left - BlockLeft - 2) .. (ClientRect.Right - BlockLeft + 2)   ← 左右各多 2 格
        //   j: (ClientRect.Top - BlockTop)      .. (ClientRect.Bottom - BlockTop + 35)   ← 多向下 35 行
        // 多向下 35 行是因为建筑/树这类大物件按「格底对齐」绘制、高度可达上千像素，
        // 底部在屏幕下方的物件其顶部仍会露进画面；本地原来只扫到屏幕底行，
        // 这些大物件整块丢失，房子屋顶就断成几段。
        int x0 = Math.Max(0, (int)(_camX / MapFile.UnitX) - 2);
        int y0 = Math.Max(0, (int)(_camY / MapFile.UnitY) - 1);
        int x1 = Math.Min(_map.Width - 1, (int)((_camX + ScreenW) / MapFile.UnitX) + 2);
        int y1 = Math.Min(_map.Height - 1, (int)((_camY + ScreenH) / MapFile.UnitY) + LongHeightImage);
        // 按需分块：这一帧要画的格子先按 32×32 块从磁盘补入（对齐台湾 loadmapinfo 懒加载）
        _map.Ensure(x0, y0, x1, y1);


        // 1) 地面：Tiles.wil（台��?PlayScn.pas @419-439 DrawTileMap 第一段）
        //    Tiles.wil 7910 帧实测全��?96×64 ��?100% 不透明（调色板索引 0 也是实体色）��?
        //    一张盖 2×2 逻辑格，所以每格各画一张必��?100% 重叠、后画的整块盖掉先画��?
        //    ��?树冠被相邻格草地整片覆盖，表现为「树带中间被挖出一个洞」��?
        //    台湾 @427 `(i mod 2 = 0) and (j mod 2 = 0)` 就是只让块左上角画一次��?
        //    本作照此执行；对 3.map 这类「块内只有部分格记录帧号」的地图，在 2×2 块内
        //    取第一个有值的帧（0/1/11.map 其余三格��?32768 = 纯障碍位、BkFrame<0��?
        //    取到的仍是左上角那一张，行为与台湾逐字一致）��?
        //    贴图偏移：台��?@422 n := AAX + 14 - UNITX = 16+14-48 = -18；@420 m := -UNITY*2 = -64��?
        //    那是「以 ClientRect 左上为原点、块循环再外��?-2/+1」坐标系下的补偿量��?
        //    本作块左上角的格原点本身即贴图原点（96×64 = 2×2 格），再叠加 -18/-64 会让整块
        //    相对自己��?2×2 格错��?18px/64px，实机表现为「整片树带被横向切开」��?
        //    故偏移取 0/0（相对台湾数值的唯一差异，已实机对照确认）��?
        int bx0 = Math.Max(0, (int)(_camX / MapFile.UnitX) - 2);
        int by0 = Math.Max(0, (int)(_camY / MapFile.UnitY) - 2);
        int bx1 = Math.Min(_map.Width - 1, (int)((_camX + ScreenW) / MapFile.UnitX) + 2);
        int by1 = Math.Min(_map.Height - 1, (int)((_camY + ScreenH) / MapFile.UnitY) + 2);
        for (int y = by0; y <= by1; y++)
        {
            for (int x = bx0; x <= bx1; x++)
            {
                if ((x % 2 != 0) || (y % 2 != 0)) continue;      // @427 块左上角
                int frame = -1;
                for (int j = 0; j < 2 && frame < 0; j++)
                {
                    for (int i = 0; i < 2 && frame < 0; i++)
                    {
                        int xx = x + i, yy = y + j;
                        if (xx >= _map.Width || yy >= _map.Height) continue;
                        if (_map.Cells[xx, yy].BkFrame >= 0) frame = _map.Cells[xx, yy].BkFrame;
                    }
                }
                if (frame < 0)
                {
                    // 块内 4 格都没有帧号（只��?3.map 这类「数据有空洞」的地图会出现；
                    // 0/1/11.map 偶偶��?Bk 覆盖 100%，永不进入此分支）��?
                    // 向上找最近的有值块复用其帧，把空洞补上，避免整块露下层��?
                    for (int k = 1; k <= 8 && frame < 0; k++)
                    {
                        int yy = y - k * 2;
                        if (yy < 0) break;
                        for (int i = 0; i < 2 && frame < 0; i++)
                        {
                            int xx = x + i;
                            if (xx >= _map.Width) continue;
                            if (_map.Cells[xx, yy].BkFrame >= 0) frame = _map.Cells[xx, yy].BkFrame;
                        }
                    }
                }
                if (frame < 0) continue;                         // @426 imgnum > 0
                var tex = _tiles.GetTexture(GraphicsDevice, frame);
                if (tex == null) continue;
                _spriteBatch.Draw(tex,
                    new Vector2(x * MapFile.UnitX - _camX,
                                y * MapFile.UnitY - _camY), Color.White);
            }
        }

        // 2) 中间层：SmTiles.wil（小地砖 48×32��?
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                var cell = _map.Cells[x, y];
                if (cell.MidFrame >= 0)
                {
                    var tex = _smTiles.GetTexture(GraphicsDevice, cell.MidFrame);
                    _spriteBatch.Draw(tex,
                        new Vector2(x * MapFile.UnitX - _camX, y * MapFile.UnitY - _camY), Color.White);
                }
            }
        }

        // 3) 前景��?8×32 平铺小物件：台湾 PlayScn 936-979 第一��?FrImg，画在角色之前）
        DrawObjects(x0, y0, x1, y1, bigOnly: false);
    }

    /// <summary>
    /// 按行交错绘制角色层（台湾 PlayScn.PlayScene 997-1112）：
    ///   每一行先画该行前景大物件（非 48×32：建��?树，底部对齐），再画该行角色
    ///   —��?角色所在行及其下方行的大物件后画，能遮挡人物（树叶/建筑遮人 1:1）��?
    /// </summary>
    // ================= 魔法特效（台湾 magiceff.pas 全类 + PlayScn.pas NewMagic@1268-1425）================

    /// <summary>
    /// 台湾 PlayScn.pas NewMagic@1268-1425 的等价实现：
    ///   @1281-1284 magid&lt;&gt;111 才按 ServerMagicId 去重（111 = 无业务魔法号，允许同帧多个）
    ///   @1287-1288 GetEffectBase(magnumb-1,0,wimg,effnum)，magnumb&lt;=0 时 effnum := -magnumb
    ///   @1292-1414 按 mtype 建对象并做 magnumb 特调
    /// 本地用 MagicEff 的 Type 分派代替原文 13 个子类；帧基址/帧数/帧时/落点/图库选择全照原文。
    /// </summary>
    private void SpawnMagicEff(int magId, int magNum, int effType, int casterRecog, int tx, int ty, int targetRecog)
    {
        if (_magic == null && _magic2 == null) return;

        // @1281-1284：111 是「无魔法号」哨兵值，不去重
        if (magId != 111)
        {
            for (int i = 0; i < _magicEffs.Count; i++)
                if (_magicEffs[i].ServerMagicId == magId) return;
        }

        // 施法者格（原文 cx,cy 经 ScreenXYfromMCXY 换屏幕）
        int sx, sy;
        // 台湾 Actor.pas@2938 NewMagic(self, ..., self.XX, self.YY, ...) 的 cx/cy 永远是
        // 施法者本人的逻辑格。本地本人由 _player 代表，但 SM_TURN/SM_WALK 等分支会无条件
        // NewActor(本人)，把本人也塞进 _actors；那份 X/Y 只是服务端回执（比本地预测滞后一格）。
        // 若照 FindActor 取，治愈术/灵魂火符就会从「上一格」发出 —— 所以本人必须优先 _player。
        RemoteActor ca = casterRecog == _myRecog ? null : FindActor(casterRecog);
        if (ca != null) { sx = ca.X; sy = ca.Y; }
        else if (_player != null)
        {
            sx = (int)MathF.Round(_player.GridX);
            sy = (int)MathF.Round(_player.GridY);
        }
        else return;

        // ---- @1287 GetEffectBase@262-307：mtype 0 的例外表 8/27/33/34/35 → Magic2，其余 Magic ----
        WilLibrary lib = _magic;
        int effnum = 0;
        if (magNum > 0)
        {
            int mi = magNum - 1;
            if (mi >= 0 && mi < MagicEff.EffectBaseTab.Length)
                effnum = MagicEff.EffectBaseTab[mi];
            // magiceff.pas@270-295 判的是 mag 也就是 magnumb-1，不是 magnumb：
            //   mag in [33,34,35,8,27] → WMagic2 ；mag = 31 → WMon21Img ；else → WMagic
            // 之前本地拿 magnumb 直接和这几个常量比，整整错开一格（34/35/36 段全落到 Magic.wil）。
            if (mi == 33 || mi == 34 || mi == 35 || mi == 8 || mi == 27)
                lib = _magic2;
            else if (mi == 31)
                Log("[MagicEff] mag=31 对应 WMon21Img，本机 Data 下无 Mon21.wil，按 Magic.wil 兜底");
        }
        else effnum = -magNum;      // magnumb<=0：帧基址直接取负值（原文同）
        if (lib == null) lib = _magic2;
        if (lib == null) return;

        MagicType mtype = (effType >= 0 && effType <= (int)MagicType.mtFireThunder)
                        ? (MagicType)effType : MagicType.mtFly;
        RemoteActor target = FindActor(targetRecog);

        MagicEff e = new MagicEff
        {
            ServerMagicId = magId,
            ImgLib = lib,
            EffectBase = effnum,
            MagExplosionBase = effnum + MagicEff.EXPLOSIONBASE,
            FireGx = sx, FireGy = sy,
            TargetGx = target != null ? target.X : tx,
            TargetGy = target != null ? target.Y : ty,
            OwnerRecog = casterRecog,
            TargetRecog = targetRecog,
            // 台湾：消息只填 CurMagic，特效要等施法动作播到 SpellFrame-1（Actor.pas@2938）才建
            BornMs = (long)_totalMs + MAGIC_FIRE_DELAY_MS,
            StepMs = (long)_totalMs + MAGIC_FIRE_DELAY_MS,
            FlyMs = (long)_totalMs + MAGIC_FIRE_DELAY_MS,
            FlyDurMs = 900f,          // 原文 firedis 缓动约 900ms 到目标（有意线性近似）
            FlyX = sx * MapFile.UnitX - _camX,
            FlyY = sy * MapFile.UnitY - _camY,
        };

        // 台湾 Actor.pas@2149-2152 / @2954-2957：NewMagic 建完特效立刻按 CurMagic.bofly 播
        //   `magicfiresound`（bofly）或 `magicexplosionsound`（非 bofly）。
        // bofly := TRUE 只有这三组（PlayScn.pas@1293-1298 / @1386 / @1408）：
        //   mtReady / mtFly / mtFlyAxe、mtExploBujauk、mtBujaukGroundEffect。
        bool magBofly = (mtype == MagicType.mtReady || mtype == MagicType.mtFly || mtype == MagicType.mtFlyAxe
                         || mtype == MagicType.mtExploBujauk || mtype == MagicType.mtBujaukGroundEffect);
        if (_snd != null)
        {
            if (casterRecog == _myRecog)
            {
                Snd(magBofly ? _selfMagicFireSound : _selfMagicExploSound);
            }
            else
            {
                RemoteActor cst = FindActor(casterRecog);
                if (cst != null) Snd(magBofly ? cst.MagicFireSound : cst.MagicExplosionSound);
            }
        }

        switch (mtype)
        {
            case MagicType.mtReady:
            case MagicType.mtFly:
            case MagicType.mtFlyAxe:              // @1293-1298
                e.ApplyCreateTable(mtype);
                e.FlyImageBase = MagicEff.FLYOMAAXEBASE;
                e.ReadyFrame = 65;                // TFlyingAxe.Create@645
                e.HasTargetActor = target != null;
                break;

            case MagicType.mtExplosion:           // @1299-1352，按 magnumb 特调
                e.ApplyCreateTable(mtype);
                switch (magNum)
                {
                    case 18:                      // 汾去拜
                        e.MagExplosionBase = 1570;
                        e.HasTargetActor = target != null;
                        e.NextFrameTime = 80;
                        break;
                    case 21:                      // 气凯颇
                        e.MagExplosionBase = 1660;
                        e.HasTargetActor = false;
                        e.NextFrameTime = 80;
                        e.ExplosionFrame = 20;
                        e.Light = 3;
                        break;
                    case 26:                      // 沤扁颇楷
                        e.MagExplosionBase = 3990;
                        e.HasTargetActor = target != null;
                        e.NextFrameTime = 80;
                        e.ExplosionFrame = 10;
                        e.Light = 2;
                        break;
                    case 27:                      // 措雀汗贱
                        e.MagExplosionBase = 1800;
                        e.HasTargetActor = false;
                        e.NextFrameTime = 80;
                        e.ExplosionFrame = 10;
                        e.Light = 3;
                        break;
                    case 30:                      // 荤磊辣雀
                        e.MagExplosionBase = 3930;
                        e.HasTargetActor = target != null;
                        e.NextFrameTime = 80;
                        e.ExplosionFrame = 16;
                        e.Light = 3;
                        break;
                    case 31:                      // 葫汲浅
                        e.MagExplosionBase = 3850;
                        e.HasTargetActor = false;
                        e.NextFrameTime = 80;
                        e.ExplosionFrame = 20;
                        e.Light = 3;
                        break;
                    default:                      // 雀汗殿
                        e.HasTargetActor = target != null;
                        e.NextFrameTime = 80;
                        break;
                }
                e.Frame = e.ExplosionFrame;       // 原文 frame=-1，首次 Shift 补成 ExplosionFrame
                break;

            case MagicType.mtFireWind:            // @1353-1354 meff := nil（不放特效）
                return;

            case MagicType.mtFireGun:             // @1355-1356 TFireGunEffect.Create(930, scx,scy,sctx,scty)
                e.Type = mtype;
                e.EffectBase = 930;
                e.Frame = 0;
                e.Start = 0;
                e.CurFrame = 0;
                e.Fixed = false;
                e.Repeat = false;
                e.NextFrameTime = 50;
                e.ImgLib = _magic;
                e.FireTimeMs = (long)_totalMs;
                e.OutOfOil = false;
                e.HasTargetActor = target != null;
                break;

            case MagicType.mtThunder:             // @1357-1363 TThuderEffect.Create(10, sctx,scty,nil)+EF=6+Magic2
                e.Type = mtype;
                e.EffectBase = 10;
                e.ExplosionFrame = 6;
                e.Frame = 6;
                e.Start = 0;
                e.CurFrame = 0;
                e.Fixed = true;
                e.Repeat = false;
                e.ImgLib = _magic2;
                e.FireGx = tx; e.FireGy = ty;     // 原文位置全用目标格 (sctx,scty)，不是施法者
                e.HasTargetActor = false;
                break;

            case MagicType.mtFireThunder:         // @1365-1370 TThuderEffect.Create(140,...)+EF=10+Magic2
                e.Type = mtype;
                e.EffectBase = 140;
                e.ExplosionFrame = 10;
                e.Frame = 10;
                e.Start = 0;
                e.CurFrame = 0;
                e.Fixed = true;
                e.Repeat = false;
                e.ImgLib = _magic2;
                e.FireGx = tx; e.FireGy = ty;
                e.HasTargetActor = false;
                break;

            case MagicType.mtLightingThunder:     // @1372-1373 TLightingThunder.Create(970, scx,scy,sctx,scty,target)
                e.Type = mtype;
                e.EffectBase = 970;
                e.Frame = 10;
                e.ExplosionFrame = 10;
                e.Fixed = true;
                e.Repeat = false;
                e.ImgLib = _magic;
                e.HasTargetActor = target != null;
                break;

            case MagicType.mtExploBujauk:         // @1374-1387
                // 原文 `case magnumb of 10: ... 17: ... end;` 没有 else —— 其余编号 meff 保持 nil，
                // @1415 `if meff = nil then exit`，一个特效都不建。本地原先无条件创建，是偏差。
                if (magNum != 10 && magNum != 17) return;
                e.Type = mtype;
                e.EffectBase = 1160;
                e.Frame = 3;                      // TExploBujaukEffect.Create@1037
                e.ExplosionFrame = 10;
                e.Fixed = false;
                e.Repeat = true;
                e.NextFrameTime = 50;
                e.ImgLib = _magic;
                e.HasTargetActor = target != null;
                if (magNum == 10) e.MagExplosionBase = 1360;
                else if (magNum == 17) e.MagExplosionBase = 1540;
                break;

            case MagicType.mtGroundEffect:        // @1389-1400：ImgLib=WMon21Img + MagExplosionBase=3580
                e.ApplyCreateTable(mtype);
                e.ImgLib = (_mons != null && _mons.Length > 20) ? _mons[20] : null;
                e.MagExplosionBase = 3580;
                e.ExplosionFrame = 20;
                e.Frame = 20;
                e.HasTargetActor = target != null;
                e.Light = 3;
                if (e.ImgLib == null)
                {
                    Log("[MagicEff] mtGroundEffect 需要 Mon21.wil（台湾 WMon21Img），本地缺失，跳过");
                    return;
                }
                break;

            case MagicType.mtBujaukGroundEffect:  // @1401-1409 TBujaukGroundEffect.Create(1160, magnumb, ...)
                e.Type = mtype;
                e.EffectBase = 1160;
                e.Frame = 3;                      // TBujaukGroundEffect.Create@1088
                e.ExplosionFrame = (magNum == 11 || magNum == 12) ? 16 : 10;
                e.Fixed = false;
                e.Repeat = true;
                e.NextFrameTime = 50;
                e.ImgLib = _magic;
                e.MagicNumber = magNum;
                e.HasTargetActor = true;
                break;

            case MagicType.mtKyulKai:             // @1410-1413 meff := nil
                return;

            case MagicType.mtFlyArrow:            // @1374-1413 的 case mtype of 里没有这两支，
            case MagicType.mtFireBall:            // 它们属于 NewFlyObject（飞行道具），这里 meff 保持 nil
                return;

            default:
                e.ApplyCreateTable(MagicType.mtFly);
                e.HasTargetActor = target != null;
                break;
        }

        if (e.ImgLib == null) return;

        // @425-426：Create 里 `Dir16 := GetFlyDirection16(sx,sy,tx,ty); OldDir16 := Dir16;`
        // 之前本地只做 8 向 × 2（只有 0/2/4/6/8/10/12/14），斜向的奇数方向全丢，飞行帧会缺一半。
        e.Dir16 = MagicEff.GetFlyDirection16(sx, sy, e.TargetGx, e.TargetGy);
        e.OldDir16 = e.Dir16;
        _magicEffs.Add(e);
        Diag($"[MagicEff] type={(int)mtype} mag={magNum} base={e.EffectBase} exp={e.MagExplosionBase} " +
            $"lib=({(e.ImgLib == _magic2 ? "Magic2" : (e.ImgLib == _effect ? "Effect" : "Magic"))}) " +
            $"({sx},{sy})→({e.TargetGx},{e.TargetGy}) fixed={e.Fixed} frame={e.Frame} " +
            $"pl=({(_player != null ? MathF.Round(_player.GridX) : -1)},{(_player != null ? MathF.Round(_player.GridY) : -1)})");
    }

    /// <summary>NE_HEARTPALP → TNormalDrawEffect.Create(effx,effy,WMon14Img,410,6,120,FALSE)（ClMain.pas@2179-2198）</summary>
    private void SpawnNormalEffect(int effNum, int effx, int effy)
    {
        // NE_HEARTPALP 的常量值在 Grobal2.pas；台湾只有这一个分支，这里等同「收到 NE_HEARTPALP」
        WilLibrary lib = (_mons != null && _mons.Length > 13) ? _mons[13] : null;   // WMon14Img
        if (lib == null) { Log("[MagicEff] NE 特效需要 Mon14.wil，本地缺失"); return; }

        MagicEff e = new MagicEff
        {
            ServerMagicId = 111,
            NormalDraw = true,
            Type = MagicType.mtReady,
            ImgLib = lib,
            EffectBase = 410,
            FireGx = effx, FireGy = effy,
            TargetGx = effx, TargetGy = effy,
            OwnerRecog = _myRecog,
            Start = 0,
            CurFrame = 0,
            Frame = 6,
            ExplosionFrame = 6,
            Fixed = true,
            Repeat = false,
            NextFrameTime = 120,          // 台湾 120
            BornMs = (long)_totalMs,
            StepMs = (long)_totalMs,
            FlyMs = (long)_totalMs,
        };
        _magicEffs.Add(e);
        Diag($"[MagicEff] NE 特效 effNum={effNum} base=410 lib=Mon14 frame=6 time=120 ({effx},{effy})");
    }

    /// <summary>每帧推进所有特效（相机移动时重算屏幕坐标，特效才跟着场景走）。</summary>
    private void UpdateMagicEffs(long nowMs)
    {
        for (int i = _magicEffs.Count - 1; i >= 0; i--)
        {
            MagicEff e = _magicEffs[i];
            // 台湾 magiceff.pas@569-575：FixedEffect 且 TargetActor <> nil 时，爆炸帧位置**跟目标 actor**
            // （Rx := TargetActor.Rx; Ry := ...; ScreenXYfromMCXY; + ShiftX/ShiftY），目标走动爆炸跟过去。
            if (e.Fixed && e.HasTargetActor)
            {
                // 目标同样是本人时不能用 FindActor：_actors 里那份是服务端回执的滞后坐标。
                RemoteActor tgt = e.TargetRecog == _myRecog ? null : FindActor(e.TargetRecog);
                if (tgt != null) { e.TargetGx = tgt.X; e.TargetGy = tgt.Y; }
                else if (e.TargetRecog == _myRecog && _player != null)
                {
                    e.TargetGx = (int)MathF.Round(_player.GridX);
                    e.TargetGy = (int)MathF.Round(_player.GridY);
                }
            }
            e.Fx = e.FireGx * MapFile.UnitX - _camX;
            e.Fy = e.FireGy * MapFile.UnitY - _camY;
            e.Tx = e.TargetGx * MapFile.UnitX - _camX;
            e.Ty = e.TargetGy * MapFile.UnitY - _camY;

            if (e.Type == MagicType.mtFireGun) UpdateFireGunNodes(e, nowMs);
            if (e.Type == MagicType.mtFireBall)
                e.FireBallDir8 = GetFlyDirection((int)e.FlyX, (int)e.FlyY, (int)e.Tx, (int)e.Ty);

            if (!e.Update(nowMs)) _magicEffs.RemoveAt(i);
        }

        // 台湾 magiceff.pas@794-809 `TMapEffect.Run`：独立子类，播完（curframe 到末帧且 RepeatCount=0）
        // 返回 FALSE，由 PlayScene 的 EffectList 循环里移掉。
        for (int i = _mapEffs.Count - 1; i >= 0; i--)
        {
            if (!_mapEffs[i].Run(nowMs)) _mapEffs.RemoveAt(i);
        }
    }

    /// <summary>TFireGunEffect.Run@875-907：每 NextFrameTime(50ms) 推进一次，6 个节点做拖尾编号递增</summary>
    private void UpdateFireGunNodes(MagicEff e, long nowMs)
    {
        if (nowMs < e.BornMs) return;
        if (nowMs - e.StepMs <= e.NextFrameTime) return;
        e.StepMs = nowMs;

        if (!e.OutOfOil)
        {
            RemoteActor own = FindActor(e.OwnerRecog);
            // `if (abs(RX-MagOwner.RX) >= 5) or (abs(RY-MagOwner.RY) >= 5) or (tick-firetime > 800) then OutofOil`
            if (own != null &&
                (Math.Abs(own.X - e.TargetGx) >= 5 || Math.Abs(own.Y - e.TargetGy) >= 5))
                e.OutOfOil = true;
            if (nowMs - e.FireTimeMs > 800) e.OutOfOil = true;

            for (int i = MagicEff.FIREGUNFRAME - 2; i >= 0; i--)
            {
                e.NodeNum[i] = e.NodeNum[i] + 1;
                e.NodeNum[i + 1] = e.NodeNum[i];
                e.NodeX[i + 1] = e.NodeX[i];
                e.NodeY[i + 1] = e.NodeY[i];
            }
            e.NodeNum[0] = 1;
            e.NodeX[0] = (int)e.FlyX;
            e.NodeY[0] = (int)e.FlyY;
        }
        else
        {
            bool allgone = true;
            for (int i = MagicEff.FIREGUNFRAME - 2; i >= 0; i--)
            {
                if (e.NodeNum[i] <= MagicEff.FIREGUNFRAME)
                {
                    e.NodeNum[i] = e.NodeNum[i] + 1;
                    e.NodeNum[i + 1] = e.NodeNum[i];
                    e.NodeX[i + 1] = e.NodeX[i];
                    e.NodeY[i + 1] = e.NodeY[i];
                    allgone = false;
                }
            }
            if (allgone) e.Active = false;
        }
    }

    /// <summary>
    /// 画特效。additive=true 走 BlendScreen（原文 DrawBlend(...,1) = Color256Anti = Screen），
    /// additive=false 走普通混合（原文 surface.Draw：飞行斧头/箭、Bujauk 飞行段、TNormalDrawEffect）。
    /// </summary>
    private void DrawMagicEffs(SpriteBatch sb, bool additive, long nowMs)
    {
        // 台湾 Actor.pas@3079-3089：打击光效在角色本体画完之后、同样走 DrawBlend(...,1) = Color256Anti = Screen
        if (additive) DrawActorHitEffects(sb);

        for (int i = 0; i < _magicEffs.Count; i++)
        {
            MagicEff e = _magicEffs[i];
            if (e.ImgLib == null) continue;
            if (nowMs < e.BornMs) continue;
            if (e.FrameNeedsAdditive() != additive) continue;

            if (e.Type == MagicType.mtFireGun)          // TFireGunEffect.DrawEff@909-934
            {
                if (additive) DrawFireGunEff(sb, e);
                continue;
            }

            int idx = e.ResolveFrameIndex();
            if (idx < 0 || idx >= e.ImgLib.ImageCount) continue;

            WilFrame fr = e.ImgLib.GetFrame(idx);
            Texture2D tex = e.ImgLib.GetTexture(GraphicsDevice, idx);
            if (tex == null || fr.Width <= 0 || fr.Height <= 0) continue;

            // 默认画在 FlyX/FlyY；TLightingThunder 前 6 帧要画在施法者身上（@1001 ScreenXYfromMCXY(MagOwner.RX,RY)）
            float baseX = e.FlyX, baseY = e.FlyY;
            if (e.Type == MagicType.mtLightingThunder)
            {
                RemoteActor own = FindActor(e.OwnerRecog);
                int gx = own != null ? own.X : e.FireGx;
                int gy = own != null ? own.Y : e.FireGy;
                baseX = gx * MapFile.UnitX - _camX;
                baseY = gy * MapFile.UnitY - _camY;
            }

            float x = baseX + fr.Px - MapFile.UnitX / 2f;
            float y = baseY + fr.Py - MapFile.UnitY / 2f;
            if (e.Type == MagicType.mtFlyArrow) y -= 46f;   // TFlyingArrow.DrawEff@712 额外 -46
            sb.Draw(tex, new Vector2(x, y), Color.White);
        }

        // 台湾 magiceff.pas@811-825 `TMapEffect.DrawEff`（挖矿碎石）：
        //   Rx := TargetX; Ry := TargetY; ScreenXYfromMCXY(Rx,Ry,FlyX,FlyY);
        //   d := ImgLib.GetCachedImage(EffectBase + curframe, px, py);
        //   DrawBlend(surface, FlyX + px - UNITX div 2, FlyY + py - UNITY div 2, d, 1);
        // DrawBlend 的 1 = 加法提亮，所以只在 additive 批次里画。本地格像素 + 帧热点即等价。
        if (additive && _effect != null && _mapEffs.Count > 0)
        {
            for (int i = 0; i < _mapEffs.Count; i++)
            {
                MapEff me = _mapEffs[i];
                int idx = me.EffectBase + me.CurFrame;
                if (idx < 0 || idx >= _effect.ImageCount) continue;
                Texture2D mtex = _effect.GetTexture(GraphicsDevice, idx);
                WilFrame mfr = _effect.GetFrame(idx);
                if (mtex == null || mfr.Width <= 0 || mfr.Height <= 0) continue;
                float mx = me.Rx * MapFile.UnitX - _camX + mfr.Px - MapFile.UnitX / 2f;
                float my = me.Ry * MapFile.UnitY - _camY + mfr.Py - MapFile.UnitY / 2f;
                sb.Draw(mtex, new Vector2(mx, my), Color.White);
            }
        }
    }

    /// <summary>
    /// 台湾 Actor.pas@3079-3089（角色本体画完之后）：
    /// `if BoHitEffect and (HitEffectNumber > 0) then begin GetEffectBase(HitEffectNumber-1, 1, wimg, idx);
    ///   idx := idx + Dir*10 + (currentframe-startframe); if d&lt;&gt;nil then DrawBlend(dsurface, dx+ax+ShiftX, dy+ay+ShiftY, d, 1); end;`
    /// GetEffectBase 的 mtype=1 分支：固定 WMagic，mag=5 时换 WMagic2；idx := HitEffectBase[mag]。
    /// DrawBlend blendmode 1 走 Color256Anti，其构造（cliUtil.pas@131-133）是
    /// `dest = src + (1-src)*dest`，即 **Screen（滤色）**，不是纯加法。本方法由 DrawMagicEffs(additive:true)
    /// 调用，外层批次自 B7（l112）起已是 BlendScreen，与原版一致。
    /// </summary>
    private void DrawActorHitEffects(SpriteBatch sb)
    {
        int now = Environment.TickCount;
        foreach (RemoteActor a in _actors.Values)
        {
            // 本人也会被 NewActor 塞进 _actors（那是服务端回执的滞后一份），而本人的打击光效由本方法末尾
            // 的 `_player` 分支单独画；不跳过就会同一份光效叠两次 —— 这就是「本人重影」的唯一实际可见面。
            if (a == null || a.Recog == _myRecog) continue;
            if (!a.BoHitEffect || a.HitEffectNumber <= 0) continue;
            if (now - a.HitEffectTick > 700) continue;      // 近似原文 Run@2935「动作播完 BoHitEffect := FALSE」
            int race = a.Feature & 0xFF;
            if (race != 0) continue;                        // 只有 THumActor 有打击光效（NPC/怪物没有）
            if (_hum == null) continue;
            if (!BodyFrameOf(a, out WilLibrary lib, out int bodyIdx, out int rel)) continue;
            DrawOneHitEffect(sb, a.HitEffectNumber, a.Dir, rel,
                (a.RX >= 0 ? a.RX : a.X) * MapFile.UnitX - _camX + a.ShiftX,
                (a.RY >= 0 ? a.RY : a.Y) * MapFile.UnitY - _camY + a.ShiftY);
        }
        if (_player != null && _player.BoHitEffect && _player.HitEffectNumber > 0
            && now - _player.HitEffectTick <= 700)
        {
            DrawOneHitEffect(sb, _player.HitEffectNumber, _player.Dir, _player.AnimFrame,
                _player.GridX * MapFile.UnitX - _camX,
                _player.GridY * MapFile.UnitY - _camY);     // 本地自己的位置已是插值后的小数格，无需再加 Shift
        }
    }

    /// <summary>单条打击光效：idx = HitEffectBase[mag] + Dir*10 + 动作内帧偏移</summary>
    private void DrawOneHitEffect(SpriteBatch sb, int hitNumber, int dir, int rel, float baseX, float baseY)
    {
        int hi = hitNumber - 1;
        if (hi < 0 || hi >= MagicEff.HitEffectBaseTab.Length) return;
        WilLibrary hlib = (hi == 5) ? _magic2 : _magic;     // GetEffectBase mtype=1：mag=5 → WMagic2
        if (hlib == null) return;
        int hidx = MagicEff.HitEffectBaseTab[hi] + (dir & 7) * 10 + (rel < 0 ? 0 : rel);
        if (hidx < 0 || hidx >= hlib.ImageCount) return;
        WilFrame hf = hlib.GetFrame(hidx);
        Texture2D htex = hlib.GetTexture(GraphicsDevice, hidx);
        if (htex == null || hf.Width <= 0 || hf.Height <= 0) return;
        sb.Draw(htex, new Vector2(baseX + hf.Px, baseY + hf.Py), Color.White);
    }

    /// <summary>TFireGunEffect.DrawEff：同位置不重复画（prx/pry 去重）</summary>
    private void DrawFireGunEff(SpriteBatch sb, MagicEff e)
    {
        int prx = -1, pry = -1;
        for (int i = 0; i < MagicEff.FIREGUNFRAME; i++)
        {
            if (e.NodeNum[i] <= 0 || e.NodeNum[i] > MagicEff.FIREGUNFRAME) continue;
            int idx = e.EffectBase + (e.NodeNum[i] - 1);
            if (idx < 0 || idx >= e.ImgLib.ImageCount) continue;
            WilFrame fr = e.ImgLib.GetFrame(idx);
            Texture2D tex = e.ImgLib.GetTexture(GraphicsDevice, idx);
            if (tex == null || fr.Width <= 0 || fr.Height <= 0) continue;

            int fx = e.NodeX[i] + fr.Px - MapFile.UnitX / 2;
            int fy = e.NodeY[i] + fr.Py - MapFile.UnitY / 2;
            if (fx == prx && fy == pry) continue;    // 与上一张完全相同的位置不重复绘制
            prx = fx; pry = fy;
            sb.Draw(tex, new Vector2(fx, fy), Color.White);
        }
    }

    private void DrawActorRows()
    {
        // 台湾 PlayScn.pas@15 LONGHEIGHT_IMAGE=35；@942/@1002 两层 FrImg 的扫描范围是
        //   i: (ClientRect.Left - BlockLeft - 2) .. (ClientRect.Right - BlockLeft + 2)   ← 左右各多 2 格
        //   j: (ClientRect.Top - BlockTop)      .. (ClientRect.Bottom - BlockTop + 35)   ← 多向下 35 行
        // 多向下 35 行是因为建筑/树这类大物件按「格底对齐」绘制、高度可达上千像素，
        // 底部在屏幕下方的物件其顶部仍会露进画面；本地原来只扫到屏幕底行，
        // 这些大物件整块丢失，房子屋顶就断成几段。
        int x0 = Math.Max(0, (int)(_camX / MapFile.UnitX) - 2);
        int y0 = Math.Max(0, (int)(_camY / MapFile.UnitY) - 1);
        int x1 = Math.Min(_map.Width - 1, (int)((_camX + ScreenW) / MapFile.UnitX) + 2);
        int y1 = Math.Min(_map.Height - 1, (int)((_camY + ScreenH) / MapFile.UnitY) + LongHeightImage);

        // 台湾 ClMain.pas@2360-2373：鼠标消息先于绘制处理，所以同一帧画角色时 FocusCret 已是本帧值。
        // 本地在角色循环前算一次、存进 _focusRecog，供 @1608 提亮与 @1163 重绘共用；
        // 下面 DrawActorOverlay 画名字时还会再算一次（同一个函数，结果相同）。
        {
            // 台湾 ClMain.pas@2364-2365：
            //   target := PlayScene.GetAttackFocusCharacter (X, Y, DupSelection, sel, FALSE);
            //   if DupSelection <> sel then DupSelection := 0;
            // 两个细节必须照抄：liveonly = FALSE（焦点可以是尸体，名字照样显示、照样提亮）；
            // 焦点带 DupSelection —— 右键在重叠角色上循环（@2473 Inc(DupSelection)），
            // 台湾的名字与提亮都跟着这个序号走，所以右键切到下一个目标时高亮会一起换过去。
            var mstate = Microsoft.Xna.Framework.Input.Mouse.GetState();
            RemoteActor fr = GetAttackFocusCharacter(mstate.X, mstate.Y, _dupSelection, out int fsel, false);
            if (_dupSelection != fsel) _dupSelection = 0;                       // @2365
            _focusRecog = (fr != null) ? fr.Recog : 0;
        }

        for (int y = y0; y <= y1; y++)
        {
            // 该行前景大物件（台湾 PlayScn 1000-1036：非 48×32 FrImg，底部对齐）
            DrawObjects(x0, y0, x1, y1, bigOnly: true, onlyRow: y);
            // 该行地面物品（台��?PlayScn.pas@1070-1093：DropedItemList，画在角色之��?��?角色盖住脚下物品��?
            DrawGroundItemsRow(y);
            // 该行其他角色（台��?PlayScn @1096 角色循环遍历 Map.ActorList，按 actor.Ry 分行插入��?
            // 本地 _actors 即视野内 actor 表，逐个��?Y 行插入，与玩家同层交错）
            // 台湾 PlayScn.pas@1824-1842 TPlayScene.ActorDied：死亡时把该 actor 从 ActorList 删掉，
            //   再插到第一个「非 Death」actor 之前（全是尸体就追加到末尾）→ 尸体恒排在活人之前绘制，
            //   也就是被后画的活人盖住，这就是「尸体不挡住活人」的机制。
            // 本地 _actors 是无序字典，这里按「死者一轮、活者一轮」复现同一绘制次序；
            // 自己同样是这张表的成员（台湾 ButchAnimal 不排除 Myself 即可见），所以也参与下沉。
            // 台湾 PlayScn.pas@1160：if Myself.State and $00800000 = 0 then Myself.DrawChr(...)
            // 原版本人隐身后「不画自己」；按用户要求改为半透明（自己仍可见，淡影），
            // 半透明由 HumPlayer.Draw 内部按 Status 计算。
            if (_player != null && _player.IsDead
                && (int)MathF.Round(_player.GridY) == y)
            {
                _player.Draw(_spriteBatch, _camX, _camY);
                DrawSelfBubble();          // 台湾 @3048-3059 在 DrawChr 内，尸体也走同一函数
            }
            foreach (RemoteActor a in _actors.Values)
            {
                if (a.Dead && a.Y == y && a.X >= x0 - 2 && a.X <= x1 + 2) DrawRemoteActor(a);
            }
            foreach (RemoteActor a in _actors.Values)
            {
                if (!a.Dead && a.Y == y && a.X >= x0 - 2 && a.X <= x1 + 2) DrawRemoteActor(a);
            }
            // 该行角色（台��?PlayScn 1096：j == actor.Ry-Map.BlockTop-actor.DownDrawLevel；玩��?DownDrawLevel=0��?
            if (_player != null && !_player.IsDead
                && (int)MathF.Round(_player.GridY) == y)
            {
                _player.Draw(_spriteBatch, _camX, _camY);
                DrawSelfBubble();          // 台湾 @3048-3059 在 DrawChr 内，本人同样画魔法盾
            }
        }

        // 台湾 PlayScn.pas@1163-1177：整个按行循环结束之后，焦点角色与施法目标各再 DrawChr 一次 ——
        //   if (FocusCret <> nil) then
        //      if IsValidActor(FocusCret) and (FocusCret <> Myself) then
        //         if FocusCret.State and $00800000 = 0 then FocusCret.DrawChr(...)
        //   MagicTarget 同一套（@1171-1177）。
        // 作用是让被指到的角色压在所有其他角色之上（人堆里指谁谁浮上来），不是重复染色。
        // 位置与 1161 的本人重绘同级：都在按行循环之外。
        DrawFocusRedraw(_focusRecog);        // @1167
        DrawFocusRedraw(_magicTargetRecog);  // @1174
    }

    /// <summary>
    /// 台湾 PlayScn.pas@1164-1177 的那次额外 <c>DrawChr</c>。
    /// 三道门全部照抄：<c>IsValidActor</c>（本地=表里还查得到）、<c>&lt;&gt; Myself</c>、
    /// <c>State and $00800000 = 0</c>（隐身的不画，否则等于把隐身的人硬提上来）。
    /// 本方法只重画，不参与状态推进，重复调用无副作用。
    /// </summary>
    private void DrawFocusRedraw(int recog)
    {
        if (recog == 0 || recog == _myRecog || _actors == null) return;
        if (!_actors.TryGetValue(recog, out RemoteActor a) || a == null) return;
        if ((a.Status & 0x00800000) != 0) return;   // @1166/@1173 捧疙捞 酒聪搁
        DrawRemoteActor(a);
    }

    // ===== 地面物品（台��?PlayScn.pas ��?DropedItemList / ClMain.pas DropedItemList��?====
    // 格尺��?48×32 的一半：Grobal2.pas@739-740 `HALFX = 24; HALFY = 16;`
    private const int HalfX = 24, HalfY = 16;
    // 台湾 ClMain.pas@505 `FocusItem: PTDropItem` —��?鼠标悬停的那件（@1078 用它决定是否调亮��?
    private GroundItem _focusItem;
    /// <summary>本帧地面物品名称是否可见：受 ClientConfig.GroundItemKeyToggle 与 Z 键按住状态控制。</summary>
    private bool _groundItemsVisible;

    // 台湾 ClMain.pas@505 之后还有两个全局指针：
    //   FocusCret: PT Actor  —— @2364/@2371 鼠标移动时 = GetAttackFocusCharacter(X,Y)，无命中则 nil
    //   MagicTarget: PT Actor —— @2088 本人施法那一刻 = FocusCret（IsValidActor 校验，失败置 nil）
    // 二者都是「一个全局指针」，不是每个 actor 自己的属性，所以本地用 Recog 存。
    // 用途只有两处：Actor.pas@1608 的整体提亮（ceBright），PlayScn.pas@1163-1177 的额外重绘。
    private int _focusRecog;         // FocusCret：每帧由鼠标重算，遇 actor 被删则随 DelActor 断
    private int _magicTargetRecog;   // MagicTarget：本人施法时写，SM_MAGICFIRE / _FAIL 到达即断（@2165/@2176）

    /// <summary>
    /// 台湾 PlayScn.pas@1070-1093：按行的地面物品层（DropedItemList）��?
    ///   `d := FrmMain.WDnItem.Images[pd.Looks];`（WDnItem = Data\DnItems.wil，帧��?= Looks��?
    ///   `ix := (pd.x-Map.ClientRect.Left)*UNITX + defx + SOFFX;  iy := m;`
    ///   `ObjSurface.Draw(ix + HALFX-(d.Width div 2), iy + HALFY-(d.Height div 2), ...)`
    /// 层级：这段在角色循环（@1095）之前，所以角色站在物品上时会把它遮住 —��?与台湾一致��?
    /// </summary>
    private void DrawGroundItemsRow(int row)
    {
        if (_dnItems == null || _groundItems.Count == 0) return;
        for (int i = 0; i < _groundItems.Count; i++)
        {
            GroundItem gi = _groundItems[i];
            if (gi.Y != row) continue;
            // 越界��?GetTexture 返回 null（不会抛），作用同台��?`if d <> nil then` 的跳��?
            Texture2D tex = _dnItems.GetTexture(GraphicsDevice, gi.Looks);
            if (tex == null) continue;
            WilFrame fr = _dnItems.GetFrame(gi.Looks);
            float dx = gi.X * MapFile.UnitX - _camX + HalfX - fr.Width / 2f;
            float dy = gi.Y * MapFile.UnitY - _camY + HalfY - fr.Height / 2f;
            _spriteBatch.Draw(tex, new Vector2(dx, dy), Color.White);
            // FocusItem 的「变亮」不在本段做：ceBright 要按加法混合叠（��?DrawFocusItemBrighten）��?
        }
    }

    /// <summary>
    /// 地面物品名称：整场景物件 / 角色 / 物品图标都画完之后最后统一绘制。
    /// 名称落在格子下方、会跨进下一行区域，若随物品行先画会被下一行图标或角色盖住，
    /// 故单独提到最上层画。仅在 _groundItemsVisible（开关启用且按住 Z）时显示。
    /// </summary>
    private void DrawGroundItemNames()
    {
        if (!_groundItemsVisible || _gdi == null || _groundItems.Count == 0) return;
        foreach (GroundItem gi in _groundItems)
        {
            if (string.IsNullOrEmpty(gi.Name)) continue;
            int nx = (int)(gi.X * MapFile.UnitX - _camX + HalfX);
            int ny = (int)(gi.Y * MapFile.UnitY - _camY + HalfY) + HalfY + 2;
            int nw = (int)MathF.Ceiling(_gdi.MeasureWidth(gi.Name));
            _gdi.DrawOutlined(_spriteBatch, gi.Name, nx - nw / 2, ny, Color.White, Color.Black);
        }
    }

    /// <summary>
    /// 台湾 PlayScn.pas@1210-1235：地面物品闪烁（在全部角��?特效之后、光照之前）��?
    ///   `if GetTickCount - pd.FlashTime > 5*1000 then` 重置 FlashTime / BoFlash=TRUE / FlashStep=0
    ///   `if GetTickCount - pd.FlashStepTime >= 20 then Inc(pd.FlashStep)`
    ///   `DSurface := WProgUse.GetCachedImage(FLASHBASE+pd.FlashStep, ax, ay)`（FLASHBASE=410，PlayScn@16��?
    ///   `ix := (pd.x-Left)*UNITX + defx + SOFFX`；`iy := (pd.y-Top-1)*UNITY + defy + SOFFY`
    /// 与物品本体同一格顶边基准（本体 m=defy-UNITY+(pd.y-Top)*UNITY，与闪烁 iy 数学相等）；锚点用帧热点 ax/ay��?
    /// </summary>
    private void DrawGroundItemFlash()
    {
        if (_progUse == null || _groundItems.Count == 0) return;
        int now = Environment.TickCount;
        for (int i = 0; i < _groundItems.Count; i++)
        {
            GroundItem gi = _groundItems[i];
            if (now - gi.FlashTime > 5 * 1000)
            {
                gi.FlashTime = now;
                gi.BoFlash = true;
                gi.FlashStepTime = now;
                gi.FlashStep = 0;
            }
            if (!gi.BoFlash) continue;
            if (now - gi.FlashStepTime >= 20)
            {
                gi.FlashStepTime = now;
                gi.FlashStep++;
            }
            if (gi.FlashStep < 0 || gi.FlashStep >= 10)
            {
                gi.BoFlash = false;
                continue;
            }
            int fi = 410 + gi.FlashStep;   // FLASHBASE = 410
            Texture2D ft = _progUse.GetTexture(GraphicsDevice, fi);
            if (ft == null) continue;
            WilFrame ff = _progUse.GetFrame(fi);
            // 与物品本体同一格基准：台湾本体 iy=m=defy-UNITY+(pd.y-Top)*UNITY，
            // 闪烁 iy=(pd.y-Top-1)*UNITY+defy，两者数学相等（都在物品格顶边），不要再减一行。
            float ix = gi.X * MapFile.UnitX - _camX;
            float iy = gi.Y * MapFile.UnitY - _camY;
            _spriteBatch.Draw(ft, new Vector2(ix + ff.Px, iy + ff.Py), Color.White);
        }
    }

    /// <summary>
    /// 台湾 PlayScn.pas@1079-1084 FocusItem 高亮：把图元先画��?ImgMixSurface，再
    /// `DrawEffect (0, 0, d.Width, d.Height, ImgMixSurface, ceBright)` 后贴��?ObjSurface��?
    /// ceBright 的定义在 cliUtil.pas@240-265 BuildColorLevels：非 0 调色板索引的 RGB **×1.3**（截 255），
    /// 索引 0（透明）保��?0 —��?是「整帧提亮」，不是铺白底��?
    /// 本机等价实现：本体先按正��?alpha 画过一遍（��?DrawGroundItemsRow），这里再在**加法混合**��?
    /// ��?0.3 份自��?��?显示亮度 = 1.3 × 原像素，��?ceBright 一致；透明像素��?0 不受影响��?
    /// 之前��?`Color(255,255,255,70)` 矩形遮罩近似，会把整帧铺成一个白方块（实机已复现），故废弃��?
    /// </summary>
    private void DrawFocusItemBrighten()
    {
        if (_focusItem == null || _dnItems == null) return;
        Texture2D tex = _dnItems.GetTexture(GraphicsDevice, _focusItem.Looks);
        if (tex == null) return;
        WilFrame fr = _dnItems.GetFrame(_focusItem.Looks);
        if (fr.Width <= 0 || fr.Height <= 0) return;
        float dx = _focusItem.X * MapFile.UnitX - _camX + HalfX - fr.Width / 2f;
        float dy = _focusItem.Y * MapFile.UnitY - _camY + HalfY - fr.Height / 2f;
        _spriteBatch.Draw(tex, new Vector2(dx, dy), new Color(77, 77, 77, 255));
    }

    /// <summary>
    /// 台湾 ClMain.pas@2375-2384 DXDraw1MouseMove��?
    ///   `FocusItem := PlayScene.GetDropItems(X, Y, itemnames);`
    ///   `if FocusItem &lt;&gt; nil then DScreen.ShowHint(mx-20, my-10, itemnames, clWhite, TRUE) else ClearHint;`
    /// 其中 mx/my ��?`ScreenXYfromMCXY(FocusItem.X, FocusItem.Y, mx, my)` 给的**格中��?*屏幕坐标
    /// （PlayScn.pas@1494-1499：`sx := (cx-Rx)*UNITX + 364 + UNITX div 2 - ShiftX`）��?
    /// GetDropItems（@1594-1622）在格内做像素级命中��?
    ///   `dx := (x - ssx) + (s.Width div 2) - 3;  dy := (y - ssy) + (s.Height div 2);`
    ///   `if s.Pixels[dx, dy] <> 0 then` 命中（Result 只取第一件，inames 累加所有命中的名字）��?
    /// </summary>
    private void UpdateFocusItem(int cellX, int cellY, int mouseX, int mouseY, bool inside)
    {
        _focusItem = null;
        if (!inside || _dnItems == null || _groundItems.Count == 0) { ClearHint(); return; }
        // 台湾 ScreenXYfromMCXY@1497：sx := (cx-Rx)*UNITX + 364 + UNITX div 2 - ShiftX（格中心屏幕坐标��?
        int cx = (int)(cellX * MapFile.UnitX - _camX + HalfX);
        int cy = (int)(cellY * MapFile.UnitY - _camY + HalfY);
        string names = "";
        for (int i = 0; i < _groundItems.Count; i++)
        {
            GroundItem gi = _groundItems[i];
            if (gi.X != cellX || gi.Y != cellY) continue;
            if (gi.Looks < 0 || gi.Looks >= _dnItems.ImageCount) continue;
            WilFrame fw = _dnItems.GetFrame(gi.Looks);
            int dx = mouseX - cx + fw.Width / 2 - 3;
            int dy = mouseY - cy + fw.Height / 2;
            if (dx < 0 || dy < 0 || dx >= fw.Width || dy >= fw.Height) continue;
            if (!_dnItems.IsOpaque(gi.Looks, dx, dy)) continue;
            if (_focusItem == null) _focusItem = gi;
            names += gi.Name + "\\";   // @1617：inames := inames + d.Name + '\'
        }
        if (_focusItem != null) ShowHint(cx - 20, cy - 10, names, Color.White, true);
        else ClearHint();
    }

    // 台湾 THumanAction 表（Actor.pas@74-86 HA 全文）：start / frame / skip / ftime(ms)��?
    // 方向步长 = frame+skip。RemoteActor.Action 0..9 直接对应本表下标��?
    private static readonly int[][] ActorActs =
    {
        new[] { 0, 4, 4, 200 },   // 0 站立  ActStand
        new[] { 64, 6, 2, 90 },   // 1 行走  ActWalk
        new[] { 128, 6, 2, 120 }, // 2 奔跑  ActRun
        new[] { 200, 6, 2, 85 },  // 3 攻击    ActHit（SM_HIT/POWERHIT/LONGHIT/WIDEHIT/FIREHIT/CROSSHIT 共用��?
        new[] { 392, 6, 2, 60 },  // 4 施法    ActSpell
        new[] { 472, 3, 5, 200 },  // 5 受伤    ActStruck（台湾用 struckframetime = max(80, Round(200-Lv*5))，见 Actor.pas@1157-1159��?
        new[] { 536, 4, 4, 120 }, // 6 死亡    ActDie
        new[] { 456, 2, 0, 300 }, // 7 坐下    ActSitdown
        new[] { 264, 6, 2, 90 },  // 8 重击    ActHeavyHit（SM_HEAVYHIT 专用，帧区间与攻击不同）
        new[] { 328, 8, 0, 70 },  // 9 大力��? ActBigHit（SM_BIGHIT 专用��? ��?skip 0��?
        new[] { 128, 3, 5, 120 }, // 10 冲撞��?ActRushLeft（SM_RUSH，RushDir 奇数次）
        new[] { 131, 3, 5, 120 }, // 11 冲撞��?ActRushRight（SM_RUSH，RushDir 偶数次，起点=128+3��?
        new[] { 192, 1, 0, 200 }, // 12 战斗姿��?ActWarMode（TActor.Update@1697-1701 ��?WarMode，保��?4 秒）
        new[] { 0, 4, 4, 200 },   // 13 TURN: SM_TURN reuses HA.ActStand frame range (CalcActorFrame@2537-2545),
                                  //    but it sets CurrentAction and finishes after 4 frames
    };

    // ===== 台湾 TMonsterAction 全表（Actor.pas@62-71 记录定义、@92-345 逐值照抄）=====
    // 每张��?7 行，行序 = 记录字段顺序��?
    //   0 ActStand / 1 ActWalk / 2 ActAttack / 3 ActCritical / 4 ActStruck / 5 ActDie / 6 ActDeath
    // 每行 = { start, frame, skip, ftime }；方向步��?= frame + skip（与 HA 人形表同规则��?
    private const int MStand = 0, MWalk = 1, MAttack = 2, MCritical = 3,
                      MStruck = 4, MDie = 5, MDeath = 6;

    private static readonly int[][] MA9 = {   // @92  绵备��?
        new[] {   0,  1, 7, 200 },
        new[] {  64,  6, 2, 120 },
        new[] {  64,  6, 2, 150 },
        new[] {   0,  0, 0,   0 },
        new[] {  64,  6, 2, 100 },
        new[] {   0,  1, 7, 140 },
        new[] {   0,  1, 7,   0 },
    };
    private static readonly int[][] MA10 = {  // @101 催（8 帧楼府）
        new[] {   0,  4, 4, 200 },
        new[] {  64,  6, 2, 120 },
        new[] { 128,  4, 4, 150 },
        new[] {   0,  0, 0,   0 },
        new[] { 192,  2, 0, 100 },
        new[] { 208,  4, 4, 140 },
        new[] { 272,  1, 0,   0 },
    };
    private static readonly int[][] MA11 = {  // @110 荤娇��?0 帧楼府）
        new[] {   0,  4, 6, 200 },
        new[] {  80,  6, 4, 120 },
        new[] { 160,  6, 4, 100 },
        new[] {   0,  0, 0,   0 },
        new[] { 240,  2, 0, 100 },
        new[] { 260, 10, 0, 140 },
        new[] { 340,  1, 0,   0 },
    };
    private static readonly int[][] MA12 = {  // @119 版厚��?
        new[] {   0,  4, 4, 200 },
        new[] {  64,  6, 2, 120 },
        new[] { 128,  6, 2, 150 },
        new[] {   0,  0, 0,   0 },
        new[] { 192,  2, 0, 150 },
        new[] { 208,  4, 4, 160 },
        new[] { 272,  1, 0,   0 },
    };
    private static readonly int[][] MA13 = {  // @128 侥牢��?
        new[] {   0,  4, 6, 200 },
        new[] {  10,  8, 2, 160 },
        new[] {  30,  6, 4, 120 },
        new[] {   0,  0, 0,   0 },
        new[] { 110,  2, 0, 100 },
        new[] { 130, 10, 0, 120 },
        new[] {  20,  9, 0, 150 },
    };
    private static readonly int[][] MA14 = {  // @137 秦榜 坷付
        new[] {   0,  4, 6, 200 },
        new[] {  80,  6, 4, 160 },
        new[] { 160,  6, 4, 100 },
        new[] {   0,  0, 0,   0 },
        new[] { 240,  2, 0, 100 },
        new[] { 260, 10, 0, 120 },
        new[] { 340, 10, 0, 100 },
    };
    private static readonly int[][] MA15 = {  // @146 档尝带瘤��?坷付
        new[] {   0,  4, 6, 200 },
        new[] {  80,  6, 4, 160 },
        new[] { 160,  6, 4, 100 },
        new[] {   0,  0, 0,   0 },
        new[] { 240,  2, 0, 100 },
        new[] { 260, 10, 0, 120 },
        new[] {   1,  1, 0, 100 },
    };
    private static readonly int[][] MA16 = {  // @155 啊胶筋绰 备单��?
        new[] {   0,  4, 6, 200 },
        new[] {  80,  6, 4, 160 },
        new[] { 160,  6, 4, 160 },
        new[] {   0,  0, 0,   0 },
        new[] { 240,  2, 0, 100 },
        new[] { 260,  4, 6, 160 },
        new[] {   0,  1, 0, 160 },
    };
    private static readonly int[][] MA17 = {  // @164 官迭波府��?��?
        new[] {   0,  4, 6,  60 },
        new[] {  80,  6, 4, 160 },
        new[] { 160,  6, 4, 100 },
        new[] {   0,  0, 0,   0 },
        new[] { 240,  2, 0, 100 },
        new[] { 260, 10, 0, 100 },
        new[] { 340,  1, 0, 140 },
    };
    private static readonly int[][] MA19 = {  // @173 快搁��?
        new[] {   0,  4, 6, 200 },
        new[] {  80,  6, 4, 160 },
        new[] { 160,  6, 4, 100 },
        new[] {   0,  0, 0,   0 },
        new[] { 240,  2, 0, 100 },
        new[] { 260, 10, 0, 140 },
        new[] { 340,  1, 0, 140 },
    };
    private static readonly int[][] MA20 = {  // @182 磷菌��?混酒唱绰 粱厚
        new[] {   0,  4, 6, 200 },
        new[] {  80,  6, 4, 160 },
        new[] { 160,  6, 4, 120 },
        new[] {   0,  0, 0,   0 },
        new[] { 240,  2, 0, 100 },
        new[] { 260, 10, 0, 100 },
        new[] { 340, 10, 0, 170 },
    };
    private static readonly int[][] MA21 = {  // @191 国笼
        new[] {   0,  4, 6, 200 },
        new[] {   0,  0, 0,   0 },
        new[] {  10,  6, 4, 120 },
        new[] {   0,  0, 0,   0 },
        new[] {  20,  2, 0, 100 },
        new[] {  30, 10, 0, 160 },
        new[] {   0,  0, 0,   0 },
    };
    private static readonly int[][] MA22 = {  // @200 籍惑阁胶��?
        new[] {  80,  4, 6, 200 },
        new[] { 160,  6, 4, 160 },
        new[] { 240,  6, 4, 100 },
        new[] {   0,  0, 0,   0 },
        new[] { 320,  2, 0, 100 },
        new[] { 340, 10, 0, 160 },
        new[] {   0,  6, 4, 170 },
    };
    private static readonly int[][] MA23 = {  // @209 林付��?
        new[] {  20,  4, 6, 200 },
        new[] { 100,  6, 4, 160 },
        new[] { 180,  6, 4, 100 },
        new[] {   0,  0, 0,   0 },
        new[] { 260,  2, 0, 100 },
        new[] { 280, 10, 0, 160 },
        new[] {   0, 20, 0, 100 },
    };
    private static readonly int[][] MA24 = {  // @218 傈哎��? 套）
        new[] {   0,  4, 6, 200 },
        new[] {  80,  6, 4, 160 },
        new[] { 160,  6, 4, 100 },
        new[] { 240,  6, 4, 100 },
        new[] { 320,  2, 0, 100 },
        new[] { 340, 10, 0, 140 },
        new[] { 420,  1, 0, 140 },
    };
    private static readonly int[][] MA25 = {  // @227 瘤匙��?
        new[] {   0,  4, 6, 200 },
        new[] {  70, 10, 0, 200 },
        new[] {  20,  6, 4, 120 },
        new[] {  10,  6, 4, 120 },
        new[] {  50,  2, 0, 100 },
        new[] {  60, 10, 0, 200 },
        new[] {  80, 10, 0, 200 },
    };
    private static readonly int[][] MA26 = {  // @236 己巩
        new[] {   0,  1, 7, 200 },
        new[] {   0,  0, 0, 160 },
        new[] {  56,  6, 2, 500 },
        new[] {  64,  6, 2, 500 },
        new[] {   0,  4, 4, 100 },
        new[] {  24, 10, 0, 120 },
        new[] {   0,  0, 0, 150 },
    };
    private static readonly int[][] MA27 = {  // @245 己寒
        new[] {   0,  1, 7, 200 },
        new[] {   0,  0, 0, 160 },
        new[] {   0,  0, 0, 250 },
        new[] {   0,  0, 0, 250 },
        new[] {   0,  0, 0, 100 },
        new[] {   0, 10, 0, 120 },
        new[] {   0,  0, 0, 150 },
    };
    private static readonly int[][] MA28 = {  // @254 脚荐（函��?傈）
        new[] {  80,  4, 6, 200 },
        new[] { 160,  6, 4, 160 },
        new[] {   0,  6, 4, 100 },
        new[] {   0,  0, 0,   0 },
        new[] { 240,  2, 0, 100 },
        new[] { 260, 10, 0, 120 },
        new[] {   0, 10, 0, 100 },
    };
    private static readonly int[][] MA29 = {  // @263 脚荐（函��?饶）
        new[] {  80,  4, 6, 200 },
        new[] { 160,  6, 4, 160 },
        new[] { 240,  6, 4, 100 },
        new[] {   0, 10, 0, 100 },
        new[] { 320,  2, 0, 100 },
        new[] { 340, 10, 0, 120 },
        new[] {   0, 10, 0, 100 },
    };
    private static readonly int[][] MA30 = {  // @273 趋芭牢空
        new[] {   0,  4, 6, 200 },
        new[] {   0, 10, 0, 200 },
        new[] {  10,  6, 4, 120 },
        new[] {  10,  6, 4, 120 },
        new[] {  20,  2, 0, 100 },
        new[] {  30, 20, 0, 150 },
        new[] {   0, 10, 0, 200 },
    };
    private static readonly int[][] MA31 = {  // @282 气救芭固
        new[] {   0,  4, 6, 200 },
        new[] {   0, 10, 0, 200 },
        new[] {  10,  6, 4, 120 },
        new[] {   0,  6, 4, 120 },
        new[] {   0,  2, 8, 100 },
        new[] {  20, 10, 0, 200 },
        new[] {   0, 10, 0, 200 },
    };
    private static readonly int[][] MA32 = {  // @291 气林
        new[] {   0,  1, 9, 200 },
        new[] {   0,  6, 4, 200 },
        new[] {   0,  6, 4, 120 },
        new[] {   0,  6, 4, 120 },
        new[] {   0,  2, 8, 100 },
        new[] {  80, 10, 0,  80 },
        new[] {  80, 10, 0, 200 },
    };
    private static readonly int[][] MA33 = {  // @300 汾趋��?
        new[] {   0,  4, 6, 200 },
        new[] {  80,  6, 4, 200 },
        new[] { 160,  6, 4, 120 },
        new[] { 340,  6, 4, 120 },
        new[] { 240,  2, 0, 100 },
        new[] { 260, 10, 0, 200 },
        new[] { 260, 10, 0, 200 },
    };
    private static readonly int[][] MA34 = {  // @310 秦榜馆空
        new[] {   0,  4, 6, 200 },
        new[] {  80,  6, 4, 200 },
        new[] { 160,  6, 4, 120 },
        new[] { 320,  6, 4, 120 },
        new[] { 400,  2, 0, 100 },
        new[] { 420, 20, 0, 200 },
        new[] { 420, 20, 0, 200 },
    };
    private static readonly int[][] MA50 = {  // @319 商人（NPC��?
        new[] {   0,  4, 6, 200 },
        new[] {   0,  0, 0,   0 },
        new[] {  30, 10, 0, 150 },
        new[] {   0,  0, 0,   0 },
        new[] {   0,  1, 9,   0 },
        new[] {   0,  0, 0,   0 },
        new[] {   0,  0, 0,   0 },
    };
    private static readonly int[][] MA51 = {  // @328 商人 appr=23
        new[] {   0,  4, 6, 200 },
        new[] {   0,  0, 0,   0 },
        new[] {  30, 20, 0, 150 },
        new[] {   0,  0, 0,   0 },
        new[] {   0,  1, 9,   0 },
        new[] {   0,  0, 0,   0 },
        new[] {   0,  0, 0,   0 },
    };
    private static readonly int[][] MA52 = {  // @337 商人 appr=24/25
        new[] {  30,  4, 6, 200 },
        new[] {   0,  0, 0,   0 },
        new[] {  30,  4, 6, 150 },
        new[] {   0,  0, 0,   0 },
        new[] {   0,  1, 9,   0 },
        new[] {   0,  0, 0,   0 },
        new[] {   0,  0, 0,   0 },
    };

    /// <summary>
    /// 视野内其他角色的绘制总入口。台湾 PlayScn.pas@1095-1105 的 ActorList 循环对每个 actor 调
    /// THumActor.DrawChr / TActor.DrawChr，分流点在 Actor.pas@1725 的 `case RACEfeature(cfeature) of`；
    /// 本地按 Feature 低字节分三支（见下方 race 判断）：
    ///   race = 50 → DrawNpcActor（npc.wil）
    ///   race ≠ 0  → DrawMonsterActor（Mon*.wil）
    ///   race = 0  → 本函数的 THumActor 人形段（Actor.pas@2995-3045）
    /// 人形段的绘制顺序（武器前后由 WORDER 决定，不是固定）：
    ///   wpord := WORDER[Sex, currentframe]（@3041-3045）
    ///   1) wpord = 0 → 武器（画在身体之前，被身体遮，@3029-3033）
    ///   2) 身体 Hum.wil
    ///   3) 头发 Hair.wil（@3037-3038 + @2529-2533 的 haircount 夹取与 hair*2 取套）
    ///   4) wpord = 1 → 武器（画在身体/头发之后）
    ///   5) 护体气泡 + 施法本体魔法帧（@3048-3059 / @3064-3076，两者都是 DrawBlend(...,1) = Screen）
    ///   6) 武器破损光效（@3110-3119；本人侧在 HumPlayer，远端侧 l146 才补上）
    /// 帧号 = HUMANFRAME*Dress + start + Dir*(frame+skip) + 动作内帧。
    /// 形态由 Feature(race/dress/weapon/hair) 决定，race = 0 即人形。
    /// （早前此处写「本地只画 Hum 层与 Hair 层」「先武器后身体后头发」，与实现不符：
    ///   武器层 l122 已补，且前后顺序由 WORDER 决定而非固定；l153 按实际代码更正。）
    /// </summary>
    /// </summary>
    private void DrawRemoteActor(RemoteActor a)
    {
        if (a == null || a.Recog == _myRecog) return;
        // 台湾 Actor.pas@1550-1552 DrawEffSurface：if State and $00800000 <> 0 then blend := TRUE;
        // 隐身者用半透明混合绘制（台湾 cliUtil.pas@945 blendmode=0 → Color256Mix 即 50% 混色；
        // 名字/血条在 DrawChr 之外，不变淡）。
        Color bodyCol = ((a.Status & 0x00800000) != 0) ? Color.White * 0.5f : Color.White;
        // 台湾 Actor.pas@1601-1633 GetDrawEffectValue + @3036/@3038：远端人形同样按状态位染色，
        // 武器两层固定 ceNone。与本人侧 HumPlayer.GetDrawEffectValue 是同一套（G1）
        ColorEffect ceff = CeffOf(a.Status, a.Recog == _focusRecog || a.Recog == _magicTargetRecog);  // @1608
        // 台湾 PlayScn.pas@1098-1101：每个 actor 在角色绘制循环里都算头顶锚点，
        //   SayX := (Rx - ClientRect.Left)*UNITX + defx + ShiftX + 24   → 格左 + 24（格中）
        //   SayY := m + UNITY + ShiftY + 16 - 95 + DownDrawLevel*UNITY   → 格顶 + 16 - 95
        // 本地原先只给「自己」算，别人的 SayX/SayY 恒为 0 → 被点选的 NPC/玩家名字画到屏幕左上角，
        // 血条也贴在左上角。此处按原文补算（与自己的 syBase 同式）。
        // 台湾 SayX/SayY 用的是 **Rx/Ry（渲染基准格）** + 自己的 ShiftX/ShiftY：
        //   @1098 SayX := (Rx-Left)*UNITX + defx + ShiftX + 24，defx 里含 -ShiftX（@931）→ 相互抵消，
        //   但本地 sprite 的 baseX 是 RX*UNITX - camX + ShiftX，所以这里也必须带上 ShiftX 才能与身体对齐。
        // 原先用 a.X（逻辑格）且不带 Shift：走动/跑步的两个渲染格之间名字会跟身体差最多一整格。
        a.SayX = (int)((a.RX >= 0 ? a.RX : a.X) * MapFile.UnitX - _camX) + a.ShiftX + 24;
        // @1099-1101 SayY 有两个分支，差 35：
        //   if actor.Death then SayY := m + UNITY + ShiftY + 16 - 60 + DownDrawLevel*UNITY
        //   else                 SayY := m + UNITY + ShiftY + 16 - 95 + DownDrawLevel*UNITY
        // 这里 m + UNITY 等价于「格顶 + 32」，故存活 -95、死亡 -60。
        // 本人侧 DrawActorOverlay 早已按 me.IsDead 分档（syBase + 35），远端此前恒用存活式，
        // 导致远端尸体的血条（SayY-10）、名字（SayY+30）、说话气泡三处一起比台湾高 35。
        a.SayY = (int)((a.RY >= 0 ? a.RY : a.Y) * MapFile.UnitY - _camY) + a.ShiftY + 32 + 16
               - (a.Dead ? 60 : 95);                                            // @1100 / @1101
        // 台湾 PlayScn.pas@1725 `case RACEfeature(cfeature) of` —��?��?Feature 低字节分 actor 类：
        //   0  = THumActor（人形，Hum.wil��?
        //   50 = TNpcActor（NPC，npc.wil；Actor.pas@632/@2483��?
        //   else = TActor/各类怪物（Mon*.wil，本地暂按人形兜底）
        int race = a.Feature & 0xFF;
        if (race == 50) { DrawNpcActor(a); return; }
        // 第三支：race ��?0 ��?50 = 怪物，走 TActor（CalcActorFrame@971-1059 + LoadSurface@1503-1516），
        // 图库��?appr div 10 ��?Mon1..Mon21，帧��?= GetOffset(appr) + currentframe
        if (race != 0) { DrawMonsterActor(a); return; }
        if (_hum == null) return;
        if (!BodyFrameOf(a, out WilLibrary lib, out int idx, out int rel)) return;

        // 台湾 Actor.pas@2995-3045 Draw：位置取 RX/RY（Shift 算出的渲染基准格��? ShiftX/ShiftY（像素插值）��?
        // 不是直接拿已经置成终点格��?XX/YY，否则走/��?冲撞全是瞬移��?
        float baseX = (a.RX >= 0 ? a.RX : a.X) * MapFile.UnitX - _camX + a.ShiftX;
        float baseY = (a.RY >= 0 ? a.RY : a.Y) * MapFile.UnitY - _camY + a.ShiftY;

        // 台湾 Actor.pas@3041-3045：wpord := WORDER[Sex, currentframe]；1 = 武器画在身体/头发之后
        // （0 = 先画，被身体遮）。武器号 < 2 时台湾不画武器（@3029），这里同样跳过。
        int wpord = 0;
        if (a.WeaponIdx >= 2 && rel >= 0 && rel <= 599) wpord = WordOrder.Table[a.Sex & 1, rel];

        // @3029-3033：武器在身体之前画（被身体遮）
        if (wpord == 0) DrawRemoteWeapon(a, baseX, baseY, rel, bodyCol);

        WilFrame f = lib.GetFrame(idx);
        _spriteBatch.Draw(lib.GetTextureTinted(GraphicsDevice, idx, ceff),
            new Vector2(baseX + f.Px, baseY + f.Py), bodyCol);

        // 台湾 Actor.pas@3037-3038 头发层 + @2529-2533 的取套规范：
        //   haircount := WHairImg.ImageCount div HUMANFRAME div 2;
        //   if hair > haircount-1 then hair := haircount-1;
        //   hair := hair * 2;
        //   if hair > 1 then HairOffset := HUMANFRAME * (hair + Sex) else HairOffset := -1;
        // 本地远端此前漏了 hair * 2 这一步（本人在 HumPlayer.ApplyFeature 里是对的），
        // 同一角色在别人视角与本人视角取到的是两套不同发型 —— 外观不一致的可视来源就在这一行。
        if (_hair != null)
        {
            int haircount = _hair.ImageCount / 600 / 2;
            int hair = a.Hair & 0xFF;
            if (haircount > 0 && hair > haircount - 1) hair = haircount - 1;   // @2529
            hair *= 2;                                                        // @2530
            if (hair > 1)                                                     // @2531-2533
            {
                int hairOff = 600 * (hair + (a.Sex & 1)) + rel;
                if (hairOff >= 0 && hairOff < _hair.ImageCount)
                {
                    WilFrame hf = _hair.GetFrame(hairOff);
                    _spriteBatch.Draw(_hair.GetTextureTinted(GraphicsDevice, hairOff, ceff),
                        new Vector2(baseX + hf.Px, baseY + hf.Py), bodyCol);
                }
            }
        }

        // @3041-3045：wpord = 1 时武器画在身体/头发之后（视觉在前）
        if (wpord == 1) DrawRemoteWeapon(a, baseX, baseY, rel, bodyCol);

        // ---- 护体气泡 + 施法本体魔法帧（台湾两处都是 DrawBlend(..., 1) = Color256Anti = Screen）----
        // 气泡：Actor.pas@3048-3059；施法帧：Actor.pas@3064-3076。
        // Color256Anti 的构造 cliUtil.pas@131-133 为 dest = src + (1-src)*dest，是 Screen 而非纯加法；
        // 这两块在原文里紧邻、中间没有别的绘制，所以合并成一次 End/Begin 切换（每 actor 最多切一次）。
        bool bubbleOn = _magic != null && (a.Status & 0x00100000) != 0;
        bool spellOn = a.BoUseMagic && a.SpellEffectNumber > 0
                       && a.CurEffFrame >= 0 && a.CurEffFrame <= a.SpellFrame - 1;
        if (bubbleOn || spellOn)
        {
            _spriteBatch.End();
            _spriteBatch.Begin(blendState: BlendScreen, samplerState: SamplerState.PointClamp);

            if (bubbleOn)
            {
                const int MAGBUBBLEBASE = 3890, MAGBUBBLESTRUCKBASE = 3900;   // Actor.pas@27-28
                int bidx = (a.Action == 5 && a.CurBubbleStruck < 3)
                    ? MAGBUBBLESTRUCKBASE + a.CurBubbleStruck
                    : MAGBUBBLEBASE + (a.GenAniCount % 3);
                if (bidx >= 0 && bidx < _magic.ImageCount)
                {
                    WilFrame bf = _magic.GetFrame(bidx);
                    _spriteBatch.Draw(_magic.GetTexture(GraphicsDevice, bidx),
                        new Vector2(baseX + bf.Px, baseY + bf.Py), Color.White);
                }
            }

            if (spellOn)
            {
                int mi = a.SpellEffectNumber - 1;
                int effBase = (mi >= 0 && mi < MagicEff.EffectBaseTab.Length)
                    ? MagicEff.EffectBaseTab[mi] : 0;
                WilLibrary mlib = _magic;
                // magiceff.pas@270-295 GetEffectBase：mag in [33,34,35,8,27] -> Magic2；31 -> WMon21（本机缺库，按 Magic 兜底）
                if (mi == 33 || mi == 34 || mi == 35 || mi == 8 || mi == 27) mlib = _magic2;
                if (mlib == null) mlib = _magic2;
                int midx = effBase + a.CurEffFrame;
                if (mlib != null && midx >= 0 && midx < mlib.ImageCount)
                {
                    WilFrame mf = mlib.GetFrame(midx);
                    _spriteBatch.Draw(mlib.GetTexture(GraphicsDevice, midx),
                        new Vector2(baseX + mf.Px, baseY + mf.Py), Color.White);
                }
            }

            _spriteBatch.End();
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        }

        // ---- 台湾 Actor.pas@3110-3119：DrawChr 的最后一块（在护体气泡与施法魔法帧之后）----
        //   if BoWeaponEffect then begin
        //      idx := WPEFFECTBASE + Dir*10 + CurWpEffect;
        //      d := FrmMain.WMagic.GetCachedImage (idx, ax, ay);
        //      if d <> nil then DrawBlend (dsurface, dx+ax+ShiftX, dy+ay+ShiftY, d, 1);
        //   end;
        // 这正是 G7 一直缺的「远端侧」：本人侧 HumPlayer.DrawWeaponBreakEffect 早就有，
        // 远端此前只有 BrokenWeapon 标记、根本不播光效，所以别人武器打坏时你看不到爆光。
        if (a.BoWeaponEffect) DrawRemoteWeaponBreakEffect(a, baseX, baseY);
    }

    /// <summary>
    /// 台湾 THumActor.DrawChr@3110-3119 的武器破损光效（远端侧）。
    /// 帧号 <c>WPEFFECTBASE(3750) + Dir*10 + CurWpEffect</c>，取 <c>WMagic</c>（Magic.wil），
    /// <c>DrawBlend(..., 1)</c> = Color256Anti = Screen 混合。位置基准与武器层相同（角色图左上角 + 帧偏移）。
    /// </summary>
    private void DrawRemoteWeaponBreakEffect(RemoteActor a, float baseX, float baseY)
    {
        if (_magic == null) return;
        int widx = WPEFFECTBASE + a.Dir * 10 + a.CurWpEffect;
        if (widx < 0 || widx >= _magic.ImageCount) return;          // @3115 d = nil 时不画
        WilFrame wf = _magic.GetFrame(widx);
        _spriteBatch.End();
        _spriteBatch.Begin(blendState: BlendScreen, samplerState: SamplerState.PointClamp);
        _spriteBatch.Draw(_magic.GetTexture(GraphicsDevice, widx),
            new Vector2(baseX + wf.Px, baseY + wf.Py), Color.White);
        _spriteBatch.End();
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
    }

    /// <summary>
    /// 本人护体气泡（魔法盾）。台湾 <c>Actor.pas@3048-3059</c> 这段在 <c>THumActor.DrawChr</c> 里，
    /// 本人与其他人形角色走的是**同一个**绘制函数，条件只有 `State and $00100000 &lt;&gt; 0`，
    /// 没有任何「跳过 Myself」的排除 —— 所以台湾原版本人视角能看到自己的魔法盾。
    /// <para>
    /// 本地 <c>DrawRemoteActor@4947</c> 遇到本人直接 return，本人只走 <c>HumPlayer.Draw</c>
    /// （只画武器/身体/头发），于是本人的护体整套丢失。这里按原文补齐：
    /// 帧号 <c>MAGBUBBLEBASE + (GenAniCount mod 3)</c>（=3890+0..2），
    /// 当前动作是 SM_STRUCK 且 <c>CurBubbleStruck &lt; 3</c> 时改 <c>MAGBUBBLESTRUCKBASE + CurBubbleStruck</c>（=3900+0..2）。
    /// blend 与远端一致：原文 <c>DrawBlend(..., 1)</c> = Color256Anti = Screen。
    /// </para>
    /// </summary>
    private void DrawSelfBubble()
    {
        if (_player == null || _magic == null) return;
        if ((_player.Status & 0x00100000) == 0) return;                 // @3048 STATE_BUBBLEDEFENCEUP

        const int MAGBUBBLEBASE = 3890, MAGBUBBLESTRUCKBASE = 3900;     // Actor.pas@27-28
        int bidx = (_player.Action == HumPlayer.ActionKind.Struck && _player.CurBubbleStruck < 3)  // @3049
            ? MAGBUBBLESTRUCKBASE + _player.CurBubbleStruck
            : MAGBUBBLEBASE + (_player.GenAniCount % 3);                // @3052
        if (bidx < 0 || bidx >= _magic.ImageCount) return;              // @3053-3054 d = nil 时不画

        // 位置用气泡帧自己的 Px/Py（@3055-3058 dx + ax + ShiftX / dy + ay + ShiftY），
        // 基准与 HumPlayer.Draw 同式：格左上角 = GridX*UNITX - camX。
        float baseX = _player.GridX * MapFile.UnitX - _camX;
        float baseY = _player.GridY * MapFile.UnitY - _camY;
        WilFrame bf = _magic.GetFrame(bidx);

        _spriteBatch.End();
        _spriteBatch.Begin(blendState: BlendScreen, samplerState: SamplerState.PointClamp);
        _spriteBatch.Draw(_magic.GetTexture(GraphicsDevice, bidx),
            new Vector2(baseX + bf.Px, baseY + bf.Py), Color.White);
        _spriteBatch.End();
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
    }

    /// <summary>远端人形武器层（台湾 Actor.pas@3006 取帧 + @3030/@3042 绘制）：
    /// WeaponOffset := HUMANFRAME * WEAPONfeature，Weapon >= 2 才画（@3029）；
    /// 位置用武器帧自己的 Px/Py（@3036/3042 的 dx + wpx, dy + wpy）。</summary>
    /// <summary>台湾 Actor.pas@30 <c>WPEFFECTBASE = 3750</c>（武器破损光效在 Magic.wil 里的帧起点）。</summary>
    private const int WPEFFECTBASE = 3750;
    /// <summary>台湾 Actor.pas@29 <c>MAXWPEFFECTFRAME = 5</c>（实播 0..4 五帧，共 600ms）。</summary>
    private const int MAXWPEFFECTFRAME = 5;

    private void DrawRemoteWeapon(RemoteActor a, float baseX, float baseY, int rel, Color tint)
    {
        if (_weapon == null || a.WeaponIdx < 2) return;
        int widx = 600 * a.WeaponIdx + rel;
        if (widx < 0 || widx >= _weapon.ImageCount) return;
        WilFrame wf = _weapon.GetFrame(widx);
        _spriteBatch.Draw(_weapon.GetTexture(GraphicsDevice, widx),
            new Vector2(baseX + wf.Px, baseY + wf.Py), tint);
    }

    /// <summary>
    /// 台湾 Actor.pas@677-729 `function RaceByPM (race, appr): PTMonsterAction` —��?怪物 race ��?动作表��?
    /// 台湾表里没有��?race 返回 nil（`CalcActorFrame@981` 直接 exit，即��?actor 不参与绘制）��?
    /// 本地回退 MA9��? ��?向的最小通用表，@92 注释即「基本型」），避免整类怪物凭空消失��?
    /// </summary>
    private static int[][] MonRaceTable(int race, int appr)
    {
        switch (race)
        {
            case 9: return MA9;
            case 10: return MA10;
            case 11: return MA11;
            case 12: case 24: return MA12;
            case 13: return MA13;
            case 14: case 17: case 18: case 23: return MA14;
            case 15: case 22: return MA15;
            case 16: return MA16;
            case 30: case 31: return MA17;
            case 19: case 20: case 21: case 37: case 40: case 45: case 52: case 53: return MA19;
            case 41: case 42: return MA20;
            case 43: return MA21;
            case 47: return MA22;
            case 48: case 49: return MA23;
            case 32: return MA24;
            case 33: return MA25;
            case 34: return MA30;
            case 35: return MA31;
            case 36: return MA32;
            case 54: return MA28;
            case 55: return MA29;
            case 60: case 61: case 62: return MA33;
            case 63: return MA34;
            case 64: case 65: case 66: case 67: case 68: case 69: return MA19;
            case 70: case 71: case 72: return MA33;
            case 98: return MA27;
            case 99: return MA26;
            case 50:
                if (appr == 23) return MA51;
                if (appr == 24 || appr == 25) return MA52;
                return MA50;
        }
        return MA9;
    }

    /// <summary>
    /// 台湾 Actor.pas@731-760 `function GetMonImg (appr): TWMImages` —��?��?appr div 10 选图库：
    ///   0→Mon1.wil ��?20→Mon21.wil��?0→WEffectImg（Effect.wil，本地未加载则返��?null 不画）��?
    /// </summary>
    private WilLibrary GetMonImg(int appr)
    {
        if (_mons == null) return null;
        int i = appr / 10;
        if (i >= 0 && i <= 20 && i < _mons.Length) return _mons[i];
        return null;
    }

    /// <summary>
    /// 台湾 Actor.pas@762-822 `function GetOffset (appr)` —��?��?appr 在其图库内的帧起点��?
    /// nrace = appr div 10（图库序号），npos = appr mod 10（图库内第几套）��?
    /// </summary>
    private static int MonOffset(int appr)
    {
        int nrace = appr / 10, npos = appr % 10;
        switch (nrace)
        {
            case 0: return npos * 280;                            // 8 帧型
            case 1: return npos * 230;
            case 2: case 3: case 7: case 8: case 9: case 10:
            case 11: case 12: case 14: case 15: case 16:
                return npos * 360;                                // 10 帧型
            case 13:
                if (npos == 1) return 360;                        // 利岿��?
                if (npos == 2) return 440;                        // 气救芭固
                if (npos == 3) return 550;                        // 气林
                return npos * 360;
            case 4:
                if (npos == 1) return 600;                        // 厚阜盔面
                return npos * 360;
            case 5: return npos * 430;
            case 6: return npos * 440;
            case 17: return npos * 350;
            case 18:
                if (npos == 0) return 0;
                if (npos == 1) return 520;
                if (npos == 2) return 950;
                return 0;
            case 19:
                switch (npos)
                {
                    case 0: return 0;
                    case 1: return 370;
                    case 2: return 810;
                    case 3: return 1250;
                    case 4: return 1630;
                    case 5: return 2010;
                    case 6: return 2390;
                    default: return 0;
                }
            case 20:
                switch (npos)
                {
                    case 0: return 0;
                    case 1: return 360;
                    case 2: return 720;
                    case 3: return 1080;
                    case 4: return 1440;
                    case 5: return 1800;
                    case 6: return 2350;
                    case 7: return 3060;
                    default: return 0;
                }
            case 90:
                switch (npos)
                {
                    case 0: return 80;
                    case 1: return 168;
                    case 2: return 184;
                    case 3: return 200;
                    default: return 80;
                }
        }
        return 0;
    }

    /// <summary>
    /// 怪物绘制（台��?TActor.CalcActorFrame@971-1059 + LoadSurface@1503-1516）：
    ///   图库 = GetMonImg(appr)，appr = APPRfeature(Feature) = HiWord(Feature)
    ///   帧号 = GetOffset(appr) + currentframe
    ///   currentframe = 动作表项 start + Dir*(frame+skip) + 动作内帧
    /// 怪物只有 Stand/Walk/Attack/Struck/Die/Death 六态（ActCritical 台湾��?CalcActorFrame 里未使用）��?
    /// </summary>
    private void DrawMonsterActor(RemoteActor a)
    {
        // 帧算法与像素命中判定共用 BodyFrameOf（怪物分支），保证「看到的位置��? 「能点到的位置��?
        if (!BodyFrameOf(a, out WilLibrary lib, out int idx, out _)) return;
        // 台湾 Actor.pas@1550-1552：隐身（$00800000）走半透明
        Color bodyCol = ((a.Status & 0x00800000) != 0) ? Color.White * 0.5f : Color.White;
        // 台湾 Actor.pas@1635-1651 TActor.DrawChr：ceff := GetDrawEffectValue;
        //   DrawEffSurface(dsurface, BodySurface, ..., blend, ceff)
        // 怪物不是只有人形染色 —— 施毒术的绿毒($80000000)/红毒($40000000)、灰化等都走这一支
        ColorEffect ceff = CeffOf(a.Status, a.Recog == _focusRecog || a.Recog == _magicTargetRecog);  // @1608
        WilFrame f = lib.GetFrame(idx);
        float baseX = (a.RX >= 0 ? a.RX : a.X) * MapFile.UnitX - _camX + a.ShiftX;
        float baseY = (a.RY >= 0 ? a.RY : a.Y) * MapFile.UnitY - _camY + a.ShiftY;
        _spriteBatch.Draw(lib.GetTextureTinted(GraphicsDevice, idx, ceff),
            new Vector2(baseX + f.Px, baseY + f.Py), bodyCol);
    }

    /// <summary>
    /// 台湾 Actor.pas@1601-1633 `TActor.GetDrawEffectValue`：按状态位逐条覆盖赋值，
    /// 后者覆盖前者（原文顺序即此）。人形、怪物、NPC 三支绘制共用同一套。
    /// <para>
    /// @1608 第一档：<c>if (FocusCret = self) or (MagicTarget = self) then ceff := ceBright</c> ——
    /// 优先级**最低**，后面六档状态染色都会把它覆盖掉（原文就是先赋 bright 再逐条覆盖）。
    /// ceBright 是调色板 RGB ×1.3（BuildColorLevels），不是混合模式。
    /// </para>
    /// </summary>
    private static ColorEffect CeffOf(int status, bool bright)
    {
        ColorEffect ceff = bright ? ColorEffect.Bright : ColorEffect.None;   // @1608
        if ((status & unchecked((int)0x80000000)) != 0) ceff = ColorEffect.Green;   // @1613
        if ((status & 0x40000000) != 0) ceff = ColorEffect.Red;                     // @1615
        if ((status & 0x20000000) != 0) ceff = ColorEffect.Blue;                    // @1617
        if ((status & 0x10000000) != 0) ceff = ColorEffect.Yellow;                  // @1619
        if ((status & 0x08000000) != 0) ceff = ColorEffect.Fuchsia;                 // @1621
        if ((status & 0x04000000) != 0) ceff = ColorEffect.GrayScale;               // @1623
        return ceff;
    }

    /// <summary>
    /// 台湾 Actor.pas@824-835 `function GetNpcOffset (appr: integer): integer` —��?
    /// MERCHANTFRAME=60（Actor.pas@19），appr 0..22 为常规商人，23 独占 1380��?4 起从 1470 递增��?
    /// </summary>
    private static int NpcOffset(int appr)
    {
        if (appr <= 22) return 60 * appr;
        if (appr == 23) return 1380;
        return 1470 + 60 * (appr - 24);
    }

    /// <summary>
    /// NPC 绘制（台��?Actor.pas@2430-2461 TNpcActor.CalcActorFrame + @2478-2486 LoadSurface）：
    ///   BodyOffset := GetNpcOffset(Appearance)          // Appearance = APPRfeature(Feature) = HIWORD
    ///   Dir := Dir mod 3                               // NPC 只有 3 个方向（0/1/2），不是 8 ��?
    ///   startframe := pm.ActStand.start + Dir*(frame+skip)  // MA50 = (start:0, frame:4, skip:6)，步��?10
    ///   BodySurface := WNpcImg.GetCachedImage(BodyOffset + currentframe)
    /// </summary>
    private void DrawNpcActor(RemoteActor a)
    {
        if (_npc == null) return;
        if (!BodyFrameOf(a, out WilLibrary lib, out int idx, out _)) return;
        WilFrame f = lib.GetFrame(idx);
        // 台湾 Actor.pas@1550-1552：blend 判定在 TActor 通用绘制里，NPC 与人形共用同一支，
        // 因此隐身状态位 $00800000 对 NPC 同样生效（NPC 实际不会被隐身，保持与原文一致）。
        Color col = ((a.Status & 0x00800000) != 0) ? Color.White * 0.5f : Color.White;
        ColorEffect ceff = CeffOf(a.Status, a.Recog == _focusRecog || a.Recog == _magicTargetRecog);  // @1608
        float baseX = (a.RX >= 0 ? a.RX : a.X) * MapFile.UnitX - _camX + a.ShiftX;
        float baseY = (a.RY >= 0 ? a.RY : a.Y) * MapFile.UnitY - _camY + a.ShiftY;
        _spriteBatch.Draw(lib.GetTextureTinted(GraphicsDevice, idx, ceff),
            new Vector2(baseX + f.Px, baseY + f.Py), col);
    }

    /// <summary>
    /// 角色「身体帧」统一计算（台��?TActor.CalcActorFrame ��?BodySurface）：
    ///   NPC（race=50）：GetNpcOffset(Appearance) + (Dir mod 3)*10 + 站立动画帧（Actor.pas@2430-2461/@2478-2486��?
    ///   人形/兜底��?00*Dress + [start + dir*(frame+skip) + af]（Actor 动作表）
    /// ★绘制与像素命中判定**必须**共用本函数：之前绘制用实时动画帧、判定用 dir*10 的第 0 帧，
    ///   两套帧的 Px/Py/尺寸不同，于是「看到的人在这里、能点到的地方在那里」��?
    /// </summary>
    // ======================== 音效：台湾 Actor.pas@1706-2038 + @2214-2225 ========================
    // 唯一依据：
    //   @1706-1933 SetSound（人形 Race=0 分支 / 非人形分支 / 收尾 struckweaponsound）
    //   @1935-1963 RunSound（动作起始播一次）
    //   @1965-2038 RunActSound（按动作内帧播）
    //   @2214-2225 Move（本人脚步：frame=1 左脚步、frame=4 右脚步）
    // 本地动作号映射：0站 1走 2跑 3攻击(HIT系) 4施法 5受伤 6死亡(NOWDEATH) 7坐 8重击 9大击 10/11冲撞 12出土(DIGUP)

    // ---- 本人（Race=0，THumActor）音效状态，等价台湾 TActor 的 *sound 字段 ----
    private int _selfSndAct = -1;
    private int _selfSndFrame = -1;
    private int _selfFootSound = SoundSystem.s_walk_ground_l;
    private int _selfWeaponSound = -1;
    private int _selfStruckSound = SoundSystem.s_struck_body_longstick;
    private int _selfStruckWeaponSound = -1;
    private int _selfScreamSound = -1;
    private int _selfDieSound = -1;
    private int _selfAttackSound = -1;
    private int _selfMagicStartSound = -1;
    private int _selfMagicFireSound = -1;
    private int _selfMagicExploSound = -1;
    private bool _selfBoRunSound = true;

    /// <summary>台湾 <c>PlaySound(idx)</c>：索引 &lt; 0 在台湾也会走 <c>SoundList[idx]</c> 越界检查；这里直接跳过。</summary>
    private bool Snd(int idx) => idx >= 0 && _snd != null && _snd.Play(idx);

    /// <summary>台湾 SetSound@1832-1841：<c>case (weapon div 2)</c> → 挥武器命中音。</summary>
    private static int HitSoundOfWeapon(int weapon)
    {
        switch (weapon / 2)
        {
            case 6: case 20: return SoundSystem.s_hit_short;
            case 1: case 27: case 28: return SoundSystem.s_hit_wooden;
            case 2: case 13: case 9: case 5: case 14: case 22: case 25: return SoundSystem.s_hit_sword;
            case 4: case 17: case 10: case 15: case 16: case 23: case 26: case 29: return SoundSystem.s_hit_do;
            case 3: case 7: case 11: return SoundSystem.s_hit_axe;
            case 24: return SoundSystem.s_hit_club;
            case 8: case 12: case 18: case 21: return SoundSystem.s_hit_long;
            default: return SoundSystem.s_hit_fist;
        }
    }

    /// <summary>
    /// 台湾 SetSound@1853-1869（人形挨打，攻击者也是人）/ @1884-1899（非人形挨打）：
    /// <c>attackweapon</c> 已是 <c>hiter.weapon div 2</c>。
    /// </summary>
    private static int StruckBodySound(int attackWeapon, bool armor)
    {
        switch (attackWeapon)
        {
            case 6:
            case 1: case 2: case 4: case 5: case 9: case 10:
            case 13: case 14: case 15: case 16: case 17:
                return armor ? SoundSystem.s_struck_armor_sword : SoundSystem.s_struck_body_sword;
            case 3: case 7: case 11:
                return armor ? SoundSystem.s_struck_armor_axe : SoundSystem.s_struck_body_axe;
            case 8: case 12: case 18:
                return armor ? SoundSystem.s_struck_armor_longstick : SoundSystem.s_struck_body_longstick;
            default:
                return armor ? SoundSystem.s_struck_armor_fist : SoundSystem.s_struck_body_fist;
        }
    }

    /// <summary>台湾 SetSound@1921-1930：挨打时「对方武器」相撞音；注意这里又 <c>div 2</c> 一次。</summary>
    private static int StruckWeaponSoundOf(int attackWeapon)
    {
        switch (attackWeapon / 2)
        {
            case 6: case 20: return SoundSystem.s_struck_short;
            case 1: return SoundSystem.s_struck_wooden;
            case 2: case 13: case 9: case 5: case 14: case 22: return SoundSystem.s_struck_sword;
            case 4: case 17: case 10: case 15: case 16: case 23: return SoundSystem.s_struck_do;
            case 3: case 7: case 11: return SoundSystem.s_struck_axe;
            case 24: return SoundSystem.s_struck_club;
            case 8: case 12: case 18: case 21: return SoundSystem.s_struck_wooden;
            default: return -1;                                  // 原文 else 被注释掉
        }
    }

    /// <summary>台湾 SetSound@1902-1911：非人形（Race&lt;&gt;50）按 Appearance 取整组 200+Appr*10。</summary>
    private void SetupMonsterSound(RemoteActor a)
    {
        int appr = a.Appearance;
        int baseIdx = 200 + appr * 10;
        a.AppearSound = baseIdx;             // @1904
        a.NormalSound = baseIdx + 1;         // @1905
        a.AttackSound = baseIdx + 2;         // @1906
        a.WeaponSound = baseIdx + 3;         // @1907
        a.ScreamSound = baseIdx + 4;         // @1908
        a.DieSound = baseIdx + 5;            // @1909
        a.Die2Sound = baseIdx + 6;           // @1910
    }

    /// <summary>
    /// 台湾 TActor.SetSound@1706-1933 的可移植部分（远端 actor 只有 Attack/STRUCK 两种会改变量）。
    /// 本地远端 actor 的 <c>FeatureBits.Race</c>=0 才是人形；其余走怪物块。
    /// </summary>
    private void SetupActorSound(RemoteActor a, int act)
    {
        int race = FeatureBits.Race(a.Feature);
        int weapon = a.WeaponIdx;
        int attackWeapon = 0;
        RemoteActor hiter = (a.HiterCode != 0) ? FindActor(a.HiterCode) : null;

        if (race == 0)
        {
            int sex = a.Sex;
            a.ScreamSound = sex == 0 ? SoundSystem.s_man_struck : SoundSystem.s_wom_struck;  // @1820-1826
            a.DieSound = sex == 0 ? SoundSystem.s_man_die : SoundSystem.s_wom_die;
        }
        else if (race != 50)
        {
            SetupMonsterSound(a);                                                             // @1902-1911
        }

        if (hiter != null && act == 5)
        {
            attackWeapon = hiter.WeaponIdx / 2;                                               // @1851 / @1890 / @1919
            int hiterRace = FeatureBits.Race(hiter.Feature);
            if (race == 0 && hiterRace == 0)
                a.StruckSound = StruckBodySound(attackWeapon, (a.Dress / 2) == 3);            // @1853-1869
            else if (race != 0)
                a.StruckSound = StruckBodySound(attackWeapon, false);                          // @1891-1897
            if (hiterRace == 0)
            {
                int sw = StruckWeaponSoundOf(attackWeapon);                                    // @1921-1930
                if (sw >= 0) a.StruckWeaponSound = sw;
            }
        }

        if (act == 3) a.WeaponSound = HitSoundOfWeapon(weapon);                                // @1830-1842

        // @1877-1881：BoUseMagic 且 MagicSerial > 0 → 三段音。本地 MagicNum 即 SM_SPELL body 里的 magic_id
        // （台湾 UseMagicSpell@2145 `pmag.MagicSerial := magic_id`）。
        if (act == 4 && a.MagicNum > 0)
        {
            int b = 10000 + a.MagicNum * 10;
            a.MagicStartSound = b;
            a.MagicFireSound = b + 1;
            a.MagicExplosionSound = b + 2;
        }
    }

    /// <summary>台湾 RunSound@1935-1963：动作真正落地（ReadyAction 末尾 @1200）时播一次。</summary>
    private void RunActorSound(RemoteActor a, int act)
    {
        SetupActorSound(a, act);
        a.BoRunSound = true;                                                                   // @1937
        switch (act)
        {
            case 5:                                                                            // SM_STRUCK
                Snd(a.StruckWeaponSound);
                Snd(a.StruckSound);
                Snd(a.ScreamSound);
                break;
            case 6:                                                                            // SM_NOWDEATH
                Snd(a.DieSound);
                break;
            case 3:                                                                            // SM_HIT / THROW / FLYAXE / LIGHTING / DIGDOWN
                Snd(a.AttackSound);
                break;
            case 12:                                                                           // SM_DIGUP（@1954 与 SM_ALIVE 同组）
                Snd(a.AppearSound);
                break;
            case 4:                                                                            // SM_SPELL
                Snd(a.MagicStartSound);
                break;
        }
    }

    /// <summary>台湾 RunActSound@1965-2038（远端/怪物分支）。</summary>
    private void RunActorFrameSound(RemoteActor a, int act, int frame)
    {
        if (!a.BoRunSound) return;                                                             // @1967
        int race = FeatureBits.Race(a.Feature);
        if (race == 0)
        {
            switch (act)
            {
                case 3:                                                                        // SM_HIT 系（本地 3 承载 HIT/POWERHIT/LONGHIT/WIDEHIT/FIREHIT/CROSSHIT）
                    if (frame == 2)
                    {
                        Snd(a.WeaponSound);
                        switch (a.HitEffectNumber)
                        {
                            case 1: Snd(a.Sex == 0 ? SoundSystem.s_yedo_man : SoundSystem.s_yedo_woman); break;
                            case 2: Snd(SoundSystem.s_longhit); break;
                            case 3: Snd(SoundSystem.s_widehit); break;
                            case 4: Snd(SoundSystem.s_firehit); break;
                            case 6: Snd(SoundSystem.s_crosshit); break;
                        }
                        a.BoRunSound = false;
                    }
                    break;
            }
        }
        else if (race != 50)
        {
            if ((act == 1 || act == 0) && frame == 1 && Rnd.Next(8) == 1)                       // @2011-2016 WALK/TURN
            {
                Snd(a.NormalSound);
                a.BoRunSound = false;
            }
            if (act == 3 && frame == 3 && a.AttackSound >= 0)                                  // @2017-2022 SM_HIT
            {
                Snd(a.WeaponSound);
                a.BoRunSound = false;
            }
            if (a.Appearance == 80 && act == 6 && frame == 2)                                   // @2023-2033
            {
                Snd(a.Die2Sound);
                a.BoRunSound = false;
            }
        }
    }

    /// <summary>
    /// 台湾 SetSound@1711-1818：本人脚下地表 → footstepsound。原文本人用 <c>Myself.XX - Map.BlockLeft</c>
    /// 取视口数组 <c>MArr</c>；本地 <c>MapFile.Cells</c> 是世界数组，直接按世界格取，语义等价。
    /// </summary>
    private int ComputeSelfFootStepSound(bool running)
    {
        if (_player == null || _map == null) return SoundSystem.s_walk_ground_l;
        int cx = (int)_player.GridX, cy = (int)_player.GridY;
        if (cx < 0 || cy < 0 || cx >= _map.Width || cy >= _map.Height) return SoundSystem.s_walk_ground_l;
        cx = cx / 2 * 2; cy = cy / 2 * 2;                                                      // @1722-1723
        if (cx >= _map.Width || cy >= _map.Height) return SoundSystem.s_walk_ground_l;

        MapCell c = _map.Cells[cx, cy];
        int wunit = c.Area;                                                                    // @1725
        int bidx = (c.BkImg & 0x7FFF);                                                         // @1724
        bidx = wunit * 10000 + bidx - 1;                                                       // @1726

        int fs = SoundSystem.s_walk_ground_l;
        if ((bidx >= 330 && bidx <= 349) || (bidx >= 450 && bidx <= 454) || (bidx >= 550 && bidx <= 554) ||
            (bidx >= 750 && bidx <= 754) || (bidx >= 950 && bidx <= 954) || (bidx >= 1250 && bidx <= 1254) ||
            (bidx >= 1400 && bidx <= 1424) || (bidx >= 1455 && bidx <= 1474) ||
            (bidx >= 1500 && bidx <= 1524) || (bidx >= 1550 && bidx <= 1574))
            fs = SoundSystem.s_walk_lawn_l;                                                     // @1729-1732
        else if ((bidx >= 250 && bidx <= 254) || (bidx >= 1005 && bidx <= 1009) || (bidx >= 1050 && bidx <= 1054) ||
                 (bidx >= 1060 && bidx <= 1064) || (bidx >= 1450 && bidx <= 1454) || (bidx >= 1650 && bidx <= 1654))
            fs = SoundSystem.s_walk_rough_l;                                                   // @1737-1739
        else if ((bidx >= 605 && bidx <= 609) || (bidx >= 650 && bidx <= 654) || (bidx >= 660 && bidx <= 664) ||
                 (bidx >= 2000 && bidx <= 2049) || (bidx >= 3025 && bidx <= 3049) ||
                 (bidx >= 2400 && bidx <= 2424) || (bidx >= 4625 && bidx <= 4649) ||
                 (bidx >= 4675 && bidx <= 4678))
            fs = SoundSystem.s_walk_stone_l;                                                   // @1743-1745
        else if ((bidx >= 1825 && bidx <= 1924) || (bidx >= 2150 && bidx <= 2174) ||
                 (bidx >= 3075 && bidx <= 3099) || (bidx >= 3325 && bidx <= 3349) ||
                 (bidx >= 3375 && bidx <= 3399))
            fs = SoundSystem.s_walk_cave_l;                                                    // @1748-1750
        else if (bidx == 3230 || bidx == 3231 || bidx == 3246 || bidx == 3277)
            fs = SoundSystem.s_walk_wood_l;                                                    // @1753-1754
        else if (bidx >= 3780 && bidx <= 3799)
            fs = SoundSystem.s_walk_wood_l;                                                    // @1757-1758
        else if (bidx >= 3825 && bidx <= 4434)
            fs = ((bidx - 3825) % 25 == 0) ? SoundSystem.s_walk_wood_l : SoundSystem.s_walk_ground_l;  // @1760-1762
        else if ((bidx >= 2075 && bidx <= 2099) || (bidx >= 2125 && bidx <= 2149))
            fs = SoundSystem.s_walk_room_l;                                                    // @1766-1767
        else if (bidx >= 1800 && bidx <= 1824)
            fs = SoundSystem.s_walk_water_l;                                                   // @1770-1771

        if (bidx >= 825 && bidx <= 1349 && ((bidx - 825) / 25) % 2 == 0)
            fs = SoundSystem.s_walk_stone_l;                                                   // @1777-1780
        if (bidx >= 1375 && bidx <= 1799 && ((bidx - 1375) / 25) % 2 == 0)
            fs = SoundSystem.s_walk_cave_l;                                                    // @1782-1785
        if (bidx == 1385 || bidx == 1386 || bidx == 1391 || bidx == 1392)
            fs = SoundSystem.s_walk_wood_l;                                                    // @1787-1788

        bidx = (c.MidImg & 0x7FFF) - 1;                                                        // @1791-1792
        if (bidx >= 0 && bidx <= 115) fs = SoundSystem.s_walk_ground_l;                        // @1794-1795
        else if (bidx >= 120 && bidx <= 124) fs = SoundSystem.s_walk_lawn_l;                   // @1796-1797

        bidx = (c.FrImg & 0x7FFF) - 1;                                                         // @1800-1801
        if ((bidx >= 221 && bidx <= 289) || (bidx >= 583 && bidx <= 658) ||
            (bidx >= 1183 && bidx <= 1206) || (bidx >= 7163 && bidx <= 7295) ||
            (bidx >= 7404 && bidx <= 7414))
            fs = SoundSystem.s_walk_stone_l;                                                   // @1804-1806
        else if ((bidx >= 3125 && bidx <= 3267) || (bidx >= 3757 && bidx <= 3948) ||
                 (bidx >= 6030 && bidx <= 6999))
            fs = SoundSystem.s_walk_wood_l;                                                    // @1808-1810
        else if (bidx >= 3316 && bidx <= 3589)
            fs = SoundSystem.s_walk_room_l;                                                    // @1812-1813

        if (running) fs += 2;                                                                  // @1815-1816
        return fs;
    }

    /// <summary>台湾本人 RunSound@1935-1963（含 SetSound 人形分支 @1706-1881）。</summary>
    private void SelfRunSound(int act)
    {
        int sex = _player.Sex;
        _selfScreamSound = sex == 0 ? SoundSystem.s_man_struck : SoundSystem.s_wom_struck;     // @1820-1826
        _selfDieSound = sex == 0 ? SoundSystem.s_man_die : SoundSystem.s_wom_die;

        if (act == 1 || act == 2 || act == 10 || act == 11)                                     // @1711-1726 走/跑/冲撞
            _selfFootSound = ComputeSelfFootStepSound(act == 2);                                // @1815-1816 跑 +2

        if (act == 3)                                                                          // @1830-1842
            _selfWeaponSound = HitSoundOfWeapon(_player.WeaponIdx);

        if (act == 5)                                                                          // @1843-1873 + @1915-1932
        {
            if (_player.MagicStruckSound >= 1)
            {
                // 原文此段整体被注释掉（strucksound := s_struck_magic），保持不响
            }
            else
            {
                RemoteActor hiter = _player.HiterCode != 0 ? FindActor(_player.HiterCode) : null;
                if (hiter != null)
                {
                    int aw = hiter.WeaponIdx / 2;
                    if (FeatureBits.Race(hiter.Feature) == 0)
                    {
                        _selfStruckSound = StruckBodySound(aw, (_player.Dress / 2) == 3);
                        int sw = StruckWeaponSoundOf(aw);
                        if (sw >= 0) _selfStruckWeaponSound = sw;
                    }
                }
            }
        }

        if (act == 4 && _player.MagicSerial > 0)                                                // @1877-1881
        {
            int b = 10000 + _player.MagicSerial * 10;
            _selfMagicStartSound = b;
            _selfMagicFireSound = b + 1;
            _selfMagicExploSound = b + 2;
        }

        _selfBoRunSound = true;                                                                 // @1937
        switch (act)
        {
            case 5:
                Snd(_selfStruckWeaponSound);
                Snd(_selfStruckSound);
                Snd(_selfScreamSound);
                break;
            case 6:
                Snd(_selfDieSound);
                break;
            case 3:
                Snd(_selfAttackSound);
                break;
            case 4:
                Snd(_selfMagicStartSound);
                break;
        }
    }

    /// <summary>台湾本人 RunActSound@1965-2006 + Move@2214-2225。</summary>
    private void SelfRunActSound(int act, int frame)
    {
        if (act == 3 && frame == 2 && _selfBoRunSound)                                          // @1970-1974
        {
            Snd(_selfWeaponSound);
            _selfBoRunSound = false;
        }
        // 台湾 Move@2222-2223：走/跑/退/冲撞时 frame=1 播左脚步、frame=4 播右脚步
        if (act == 1 || act == 2 || act == 10 || act == 11)
        {
            if (frame == 1) Snd(_selfFootSound);
            else if (frame == 4) Snd(_selfFootSound + 1);
        }
    }

    /// <summary>本人音效每帧推进（等价台湾 PlayScn 主循环对 Myself 调 Run/RunActSound）。</summary>
    private void UpdateSelfSound()
    {
        if (_snd == null || _player == null) return;
        int act = (int)_player.Action;
        int frame = _player.AnimFrame;
        if (act != _selfSndAct)
        {
            _selfSndAct = act;
            _selfSndFrame = -1;
            SelfRunSound(act);
        }
        if (frame != _selfSndFrame)
        {
            _selfSndFrame = frame;
            SelfRunActSound(act, frame);
        }
    }

    /// <summary>台湾 RunActSound 远端侧入口（由 BodyFrameOf 的帧推进处调用）。</summary>
    private void UpdateRemoteActorSound(RemoteActor a, int act, int frame)
    {
        if (_snd == null) return;
        RunActorFrameSound(a, act, frame);
    }

    private bool BodyFrameOf(RemoteActor a, out WilLibrary lib, out int idx, out int rel)
    {
        lib = null; idx = -1; rel = 0;
        if (a == null) return false;
        int now = Environment.TickCount;
        if ((a.Feature & 0xFF) == 50)
        {
            if (_npc == null) return false;
            int bodyOff = NpcOffset((a.Feature >> 16) & 0xFFFF);    // APPRfeature
            int dir = a.Dir % 3;                                   // @2442 Dir := Dir mod 3
            int af0 = (now - a.ActTick) / 200 % 4;                  // MA50.ActStand ftime=200 frame=4
            idx = bodyOff + dir * 10 + af0;                         // start=0, frame(4)+skip(6)=10
            if (idx < 0 || idx >= _npc.ImageCount) idx = bodyOff;
            if (idx < 0 || idx >= _npc.ImageCount) return false;
            lib = _npc;
            a.RX = a.X; a.RY = a.Y; a.ShiftX = 0; a.ShiftY = 0;     // NPC 不动，渲染基准就是自己那��?
            return true;
        }
        // 怪物（race ��?0 ��?50）：台湾 TActor.CalcActorFrame@971-1059 + LoadSurface@1503-1516
        //   图库 = GetMonImg(appr)，appr = APPRfeature(Feature) = HiWord(Feature)
        //   帧号 = GetOffset(appr) + currentframe
        //   currentframe = 表项 start + Dir*(frame+skip) + 动作内帧
        //   怪物只有 Stand/Walk/Attack/Struck/Die/Death 六态（ActCritical 台湾��?CalcActorFrame 未使用）
        int mrace = a.Feature & 0xFF;
        if (mrace != 0)
        {
            int appr = (a.Feature >> 16) & 0xFFFF;
            WilLibrary ml = GetMonImg(appr);
            if (ml == null) return false;
            int[][] pm = MonRaceTable(mrace, appr);
            int bodyOff = MonOffset(appr);
            int dir = a.Dir & 7;

            // 台湾 PlayScn.pas@788-790：没锁且 CurrentAction 为空时每帧 ProcMsg（怪物同样适用）
if (a.LockEndFrame && now >= a.LockEndFrameUntil) { a.LockEndFrame = false; a.HoldFrame = -1; }   // 台湾 PlayScn.pas@788：movetick 解锁，之后才 ProcMsg 取下一条
            if (!a.LockEndFrame && a.Action == 0 && a.MsgList.Count > 0) a.ProcMsg();
            a.RX = a.X; a.RY = a.Y; a.ShiftX = 0; a.ShiftY = 0;   // 默认基准 = 自己那格

            if (a.Skeleton)
            {
                // @1051-1057 SM_SKELETON：startframe := pm.ActDeath.mstart + Dir（是 +Dir，不��?Dir*(mframe+mskip)��?
                idx = bodyOff + pm[MDeath][0] + dir;
            }
            else if (a.Dead)
            {
                // @1036-1043 SM_DEATH：startframe := endframe，定格末��?
                int[] dd = pm[MDie];
                int dfr = dd[1]; if (dfr < 1) dfr = 1;
                idx = bodyOff + dd[0] + dir * (dfr + dd[2]) + (dfr - 1);
            }
            else
            {
                // Taiwan AxeMon.pas@2015-2032 TBanyaGuardMon.CalcActorFrame:
                // Race 70/71/72 cast (local Action==4 == SM_LIGHTING) uses pm.ActCritical,
                // not ActAttack. Base TActor.CalcActorFrame has no Critical branch.
                bool banya = (mrace == 70 || mrace == 71 || mrace == 72);
                int mact;
                switch (a.Action)
                {
                    case 1: case 2: case 10: case 11: mact = MWalk; break;   // ��?/ ��?/ 冲撞
                    case 4: mact = (banya) ? MCritical : MAttack; break;
                    case 3: case 8: case 9: mact = MAttack; break;   // 攻击 / 施法 / 重击 / 大击
                    case 5: mact = MStruck; break;                           // 受伤
                    case 6: mact = MDie; break;                              // 死亡动作
                    case 12: mact = MDeath; break;                           // 出土（SM_DIGUP：台湾 AxeMon.pas@295-308 用 pm.ActDeath 帧序列）
                    case 13: mact = MStand; break;                           // 转头：本地 Action 13 = SM_TURN，台湾 CalcActorFrame@984-992 复用 pm.ActStand 帧段
                    default: mact = MStand; break;                           // ��?/ ��?/ 战姿
                }
                int[] mtab = pm[mact];
                int mstart = mtab[0], mframe = mtab[1], mskip = mtab[2], mftime = mtab[3];
                if (mframe < 1) mframe = 1;
                if (mftime < 1) mftime = 1;
                // 台湾 TActor.Run@2875-2880 对 SM_WALK / SM_BACKSTEP / SM_RUN / SM_RUSH / SM_RUSHKUNG
                // 直接 exit —— 移动动作根本不走 Run 的 ftime，帧推进只由 PlayScn.pas@771 movetick
                // （固定 100ms）调 Move 完成。所以移动类的帧间隔恒为 100，与怪物表里的 ftime 无关。
                // 人形分支起播（@5995-5996）与重算（@6064）都已经有这一句，怪物分支此前漏了：
                // 神兽 Race 54/55 的 MA28[1]/MA29[1] MWalk = {160,6,4,160}，一帧 160ms、一步 960ms，
                // 而服务端是 600ms 下发下一格，于是每条消息都在 MsgList 里积压；积压后靠 msgmuch 把
                // 帧间隔减半（80ms）追赶，追上又回到 160ms —— 忽快忽慢，且动作按 mframe*mftime 提前收尾时
                // mact 切回 MStand、RX=X 直接落到终点格，表现出来就是「神兽跟随有瞬移」。
                if (mact == MWalk) mftime = 100;
                // 台湾 Move@2229-2231 + @2245-2247：怪物恒为他人，队列 >=2 条即 msgmuch；
                // 移动类不参与 normmove 时一 tick 两帧，非移动按 Run@2087 的 2/3。
                // 台湾 TActor.Run@2896-2901：怪物/非人形施法时（self <> Myself）frametimetime = Round(frametime / 1.8)，
                // 其余仍是 msgmuch 的三分之二。
                // banya (Race 70/71/72) overrides TActor.Run entirely in AxeMon.pas@2039-2132:
                // no 1.8x frametime, no SpellFrame/CurEffFrame gate, no NewMagic at SpellFrame-1.
                bool monSpellAct = (a.Action == 4) && a.BoUseMagic && !banya;
                if (monSpellAct) mftime = Math.Max(1, (int)Math.Round(mftime / 1.8f));
                else if (a.MsgList.Count >= 2)
                {
                    if (mact == MWalk) { if (!a.NormMove) mftime = Math.Max(1, mftime / 2); }
                    else mftime = Math.Max(1, mftime * 2 / 3);
                }
                int melapsed = now - a.ActTick;
                if (melapsed < 0) melapsed = 0;

                // 收尾必须分两类，原文里它们根本不是一段代码：
                //  · 移动类：台湾 Actor.pas@2254-2266（Move 里 currentframe >= endframe）
                //       CurrentAction := 0; LockEndFrame := TRUE; smoothmovetime := GetTickCount;
                //    锁期 PlayScn.pas@789 `if not LockEndFrame` 不成立，整个 actor 不跑 Run，
                //    **CalcActorFrame 也不会重算**，所以画面一直冻在走路/跑步的末帧，位置就是终点格。
                //  · 非移动类：台湾 Run@2112-2129 播到 endframe 直接 CurrentAction := 0，
                //    由下一条消息的 ReadyAction 重算帧段。
                // 本地原来把两类揉在一处：先 `a.Action = 0`，紧接着 `switch (a.Action)` ——
                // 此时 a.Action 已经是 0，switch 必然落 default，mact 恒等于 MStand，
                // 于是每走完一步都会闪一帧站立，同时也把「锁末帧」整个丢掉了。
                if (a.Action != 0 && !a.LockEndFrame && melapsed >= mframe * mftime)
                {
                    int mprevAct = a.Action;   // 清零前先留一份，switch 必须用这个
                    bool mMoveAct = (mprevAct == 1 || mprevAct == 2 || mprevAct == 10 || mprevAct == 11);
                    a.Action = 0; a.ActFrame = 0;
                    if (mMoveAct)
                    {
                        // 移动类：同帧上锁 + 冻末帧。注意**不重置 ActTick** —— 重置会让 melapsed 归 0，
                        // 帧号回到第一帧、Shift 把位置拉回起点，看起来就是每格回跳一次（瞬移）。
                        // 表（mact / mstart / mframe / mskip / mftime）保持本步的值不动，
                        // 位置由下面按 maf 算到 cur = mframe（即终点），与台湾「不重算 = 冻末帧」等价。
                        a.LockEndFrame = true;
                        a.LockEndFrameUntil = (now / 100 + 1) * 100;
                        a.HoldFrame = mframe - 1;
                    }
                    else
                    {
                        a.ActTick = now;
                        switch (mprevAct)
                        {
                            case 4: mact = (banya) ? MCritical : MAttack; break;
                            case 3: case 8: case 9: mact = MAttack; break;
                            case 5: mact = MStruck; break;
                            case 6: mact = MDie; break;
                            default: mact = MStand; break;
                        }
                        mtab = pm[mact];
                        mstart = mtab[0]; mframe = mtab[1]; mskip = mtab[2]; mftime = mtab[3];
                        if (mframe < 1) mframe = 1;
                        if (mftime < 1) mftime = 1;
                        melapsed = 0;
                    }
                }

                // 台湾 TActor.Move@2181-2326：怪物与人形共用同一套「终点格 + 像素偏移」位移
                // （Shift 按 movestep 反推起格，逐帧插值）。本地这里原本直接 RX = X，怪物每收到
                // 一条 SM_WALK / SM_RUN 就整格跳过去，只剩原地踏步的帧动画 —— 召唤神兽看起来就是瞬移。
                // 位移只在下面按 maf（对应台湾 curstep）算一次。原处这里还有一段按 melapsed 算 monCur
                // 的 Shift，结果立刻被下面的第二次 Shift 覆盖，纯属重复；而且它的 `+1` 写在 Min 外面，
                // 动作一播完 monCur 就变成 mframe + 1，cur > max 让 Shift 反推出一个超出终点的位置。
                // 这里只保留「非移动」的落格值，移动类交给下面的 Shift 覆盖。
                a.RX = a.X; a.RY = a.Y; a.ShiftX = 0; a.ShiftY = 0;

                int maf;
                // 台湾 PlayScn.pas@789：LockEndFrame 期间整段 `if not LockEndFrame` 不成立，Run 根本不跑，
                // 所以末帧会一直定住。HoldFrame 就是这段冻结窗口里面显示的帧号。
                if (a.HoldFrame >= 0) maf = Math.Min(a.HoldFrame, mframe - 1);
                else if (mact == MStand) maf = (a.Action != 0) ? Math.Min(mframe - 1, melapsed / mftime) : (mframe > 0 ? (melapsed / 500) % mframe : 0);  // 站立 500ms/帧（Run@2163-2168）
                else if (mact == MDie) maf = mframe - 1;                            // 定格末帧
                else if (monSpellAct)
                {
                    // TActor.Run@2909-2918：CurEffFrame 每 tick +1；动作帧在它追上 SpellFrame-2 之前
                    // 最多到 endframe-1（即 af 上限 frame-2），之后才放行到末帧。
                    int cfe = Math.Max(0, melapsed / mftime);
                    a.CurEffFrame = cfe;
                    int cap = (cfe >= a.SpellFrame - 2) ? mframe - 1 : mframe - 2;
                    maf = Math.Max(0, Math.Min(cap, cfe));
                }
                else maf = Math.Min(mframe - 1, melapsed / mftime);

                // ��?跑插值：台湾 Move()@2240-2252 每帧交给 Shift ��?curstep/maxstep
                if (mact == MWalk && mframe > 0)
                {
                    int movestep = (a.Action == 2) ? 2 : 1;
                    int sd = a.BackStep ? ((a.Dir + 4) & 7) : dir;
                    ActorShift.Compute(sd, movestep, maf + 1, mframe, a.X, a.Y,
                                       out a.RX, out a.RY, out a.ShiftX, out a.ShiftY);
                }

                idx = bodyOff + mstart + dir * (mframe + mskip) + maf;

                // 台湾 ReadyAction@1200 `RunSound`（动作真正落地时播一次）+ Run@2076 `RunActSound(currentframe-startframe)`
                if (a.LastSndAct != a.Action || a.LastSndTick != a.ActTick)
                {
                    a.LastSndAct = a.Action; a.LastSndTick = a.ActTick; a.LastSndFrame = -1;
                    a.LastMagicFrame = -1;
                    RunActorSound(a, a.Action);
                }
                if (a.LastSndFrame != maf)
                {
                    a.LastSndFrame = maf;
                    UpdateRemoteActorSound(a, a.Action, maf);
                }


                // TActor.Run@2937-2963：CurEffFrame = SpellFrame-1 时 NewMagic（怪物版与人形版同一语义）；
                // PlayScn@796 对所有 actor 都调 ProcHurryMsg，不只人形。
                // Taiwan AxeMon.pas@2086-2132 TBanyaGuardMon.Run: while CurrentAction=SM_LIGHTING
                // and currentframe-startframe=4, fire the per-race magic and play its own literal
                // sound index. Local maf is recomputed from melapsed every tick, so the 4th frame
                // holds for several ticks -> latch it, otherwise it fires a dozen times per cast.
                if (banya && a.Action == 4 && maf == 4 && a.LastMagicFrame != 4)
                {
                    a.LastMagicFrame = 4;
                    if (mrace == 70)          // @2087-2101  mtThunder + sound 10112
                    {
                        SpawnMagicEff(a.MagicNum, 8, (int)MagicType.mtThunder, a.Recog,
                                      a.TargetX, a.TargetY, a.TargetRecog);
                        Snd(10112);
                    }
                    else if (mrace == 71)     // @2102-2116  mtFly + sound 10012
                    {
                        SpawnMagicEff(1, 0, (int)MagicType.mtFly, a.Recog,
                                      a.TargetX, a.TargetY, a.TargetRecog);
                        Snd(10012);
                    }
                    else if (mrace == 72)     // @2117-2131  mtGroundEffect + sound 2276
                    {
                        SpawnMagicEff(11, 32, (int)MagicType.mtGroundEffect, a.Recog,
                                      a.TargetX, a.TargetY, a.TargetRecog);
                        Snd(2276);
                    }
                }

                if (monSpellAct && a.CurEffFrame == a.SpellFrame - 1 && a.MagicServerCode > 0)
                {
                    SpawnMagicEff(a.MagicServerCode, a.SpellEffectNumber, a.MagicEffectType,
                                  a.Recog, a.TargetX, a.TargetY, a.MagicTarget);
                    a.MagicServerCode = 0;
                }
                a.ProcHurryMsg();
            }

            if (idx < 0 || idx >= ml.ImageCount) return false;
            rel = idx - bodyOff;
            lib = ml;
            return true;
        }
        if (_hum == null) return false;

        // 台湾 PlayScn.pas@788-790：`if movetick then LockEndFrame := FALSE; if not LockEndFrame then actor.ProcMsg`
        // —— 只要没锁、当前动作为空，队列每帧都可能被取（SM_ALIVE 就靠这条从死亡状态里出来）。
if (a.LockEndFrame && now >= a.LockEndFrameUntil) { a.LockEndFrame = false; a.HoldFrame = -1; }   // 台湾 PlayScn.pas@788：movetick 解锁，之后才 ProcMsg 取下一条
        // 台湾 THumActor.Run@2860-2865：每 120ms 递增护体动画计数（移动类动作也照样推进，
        // 原文这段在 @2875 的「移动类直接 exit」之前）。
        if (now - a.GenAniCountTime > 120)
        {
            a.GenAniCountTime = now;
            a.GenAniCount++;
            if (a.GenAniCount > 100000) a.GenAniCount = 0;
            a.CurBubbleStruck++;
        }
        // 台湾 THumActor.Run@2866-2873：武器破损光效同样每 120ms 推一帧（这段也在 @2875
        // 「移动类直接 exit」之前，所以走动/跑步时照样推进）：
        //   if BoWeaponEffect then if GetTickCount - wpeffecttime > 120 then begin
        //      wpeffecttime := GetTickCount; Inc(CurWpEffect);
        //      if CurWpEffect >= MAXWPEFFECTFRAME then BoWeaponEffect := FALSE; end;
        if (a.BoWeaponEffect && now - a.WpEffectTime > 120)
        {
            a.WpEffectTime = now;
            a.CurWpEffect++;
            if (a.CurWpEffect >= MAXWPEFFECTFRAME) a.BoWeaponEffect = false;
        }
        int act = a.Action;
        if (act < 0 || act >= ActorActs.Length) act = 0;
        if (!a.LockEndFrame && act == 0 && a.MsgList.Count > 0)
        {
            a.ProcMsg();
            act = a.Action;
            if (act < 0 || act >= ActorActs.Length) act = 0;
        }
        // 台湾 LoadSurface@1503-1516 / CalcActorFrame：Death = TRUE 时一律取 ActDie，不看 CurrentAction
        if (a.Dead) act = 6;

        // 台湾 TActor.Update@1697-1701：WarMode（战斗姿态）保持 4 秒，超时才清��?
        // 期间静止帧走 ActWarMode(192 + Dir) 单帧，而不��?ActStand ��?4 帧呼吸动画��?
        // 本地原来完全没这个状��?—��?打完/撞完立刻回站姿呼吸，观感就是「动作收得太快、不对」��?
        if (a.WarMode && now - a.WarModeTime > 4000) a.WarMode = false;
        bool wmode = (act == 0) && a.WarMode;

        // 台湾 TActor.Run@2112-2129：远��?actor 走到 endframe 立刻 `CurrentAction := 0`��?*不循��?*）；
        // 移动类（��?��?冲撞）由 Move()@2254-2266 推进，帧数同样固定为 frame、到顶也��?0��?
        // 本地原来��?`(now-ActTick)/ftime % frame` 取模，动作永远循环播不停 —��?这是「动作不对」的第一个来源��?
        int[] tab = ActorActs[act];
        int frame = tab[1]; if (frame < 1) frame = 1;
        int skip = tab[2], ftime = tab[3]; if (ftime < 1) ftime = 1;
        int start = tab[0];
        // 台湾 PlayScn.pas@771 movetick 每 100ms 一次，TActor.Move@2243-2252 每次推进 1 帧；
        // Run@2063-2068 对 WALK/RUN/RUSH 直接 exit，所以 HA.ActWalk(90)/ActRun(120)/ActRush*(120)
        // 的 ftime 对移动根本无效（usetick/maxtick/curtick 全份源码只有赋值、无读取，是死字段）。
        bool moveAct = (act == 1 || act == 2 || act == 10 || act == 11);
        if (moveAct) ftime = 100;
        // 台湾 Move@2229-2232：他人 && MsgList.Count >= 2 → msgmuch；@2245-2247 在 msgmuch 且 not normmove
        // 时一个 movetick 推进两帧；Run@2084-2089 对非移动动作按 frametime * 2 / 3。
        bool msgmuch = a.MsgList.Count >= 2;
        if (msgmuch)
        {
            if (moveAct) { if (!a.NormMove) ftime = Math.Max(1, ftime / 2); }
            else ftime = Math.Max(1, ftime * 2 / 3);
        }
        int elapsed = now - a.ActTick;
        // 台湾 Run@2095-2110：每 tick 恒 Inc(CurEffFrame)，必须先于动作帧与结束判定更新；
        // @2131-2157：走到 SpellFrame-1 且 ServerMagicCode > 0 时才 PlayScene.NewMagic 建特效，建完清零。
        if (a.BoUseMagic && act == 4)
        {
            a.CurEffFrame = Math.Max(0, elapsed / ftime);
            if (a.CurEffFrame == a.SpellFrame - 1 && a.MagicServerCode > 0)
            {
                SpawnMagicEff(a.MagicServerCode, a.SpellEffectNumber, a.MagicEffectType,
                              a.Recog, a.TargetX, a.TargetY, a.MagicTarget);
                a.MagicServerCode = 0;
            }
        }
        // 台湾 PlayScn.pas@797：Run 之后才 ProcHurryMsg（先建特效、再用新到的开火数据），
        // 所以这里放在 NewMagic 触发之后，等价原文「本帧用旧 CurMagic、下一帧 Run 才用新值」。
        a.ProcHurryMsg();

        bool finished = false;
        if (moveAct && elapsed >= frame * ftime)
        {
            // 台湾 Actor.pas@2254-2266（Move）：currentframe >= endframe 时**同帧**执行
            //   CurrentAction := 0; LockEndFrame := TRUE; smoothmovetime := GetTickCount;
            // 台湾 PlayScn.pas@788-790：movetick（100ms）把 LockEndFrame 置 FALSE，之后才 ProcMsg。
            // 关键：清动作必须与上锁同帧，否则下一帧 !LockEndFrame 又会重新上锁，永远进不了收尾。
            if (!a.LockEndFrame)
            {
                a.LockEndFrame = true;
                a.LockEndFrameUntil = (now / 100 + 1) * 100;
                a.HoldFrame = frame - 1;   // 等价台湾「LockEndFrame 期整帧不跑 Run」，画面停末帧
                finished = true;
            }
            else
            {
                // 已在 100ms 冻结窗口内：末帧定住（不推进帧号）
                if (a.HoldFrame < 0) a.HoldFrame = frame - 1;
                elapsed = frame * ftime - 1;
            }
        }
        else if (act != 0 && act != 6 && act != 7 && elapsed >= frame * ftime)
        {
            // 台湾 Run@2092-2118：BoUseMagic 时 currentframe 到达 endframe 之后还要等
            // CurEffFrame 走到 SpellFrame-1（也就是 @2133-2135 建特效那一瞬）才进结束分支。
            if (!(a.BoUseMagic && act == 4) || a.CurEffFrame >= a.SpellFrame - 1) finished = true;
        }

        if (finished)
        {
            // 台湾 PlayScn.pas@789-796：解锁 / 动作播到 endframe 时 CurrentAction := 0（@2262-2264），
            // 紧接着 ProcMsg（@790）取 MsgList 队首交给 ReadyAction（@1204-1211 / @1221-1231）。
            // 台湾 Run@2123 / @2128：结束分支一并清 BoUseMagic（CurEffFrame 由下一条 SM_SPELL 归 0）
            a.BoUseMagic = false;
            a.Action = 0; a.ActTick = now; a.ActFrame = 0;
            act = a.Action;
            if (act < 0 || act >= ActorActs.Length) act = 0;
            tab = ActorActs[act];
            frame = tab[1]; if (frame < 1) frame = 1;
            skip = tab[2]; ftime = tab[3]; if (ftime < 1) ftime = 1;
            start = tab[0];
            moveAct = (act == 1 || act == 2 || act == 10 || act == 11);
            if (moveAct) ftime = 100;
            msgmuch = a.MsgList.Count >= 2;
            if (msgmuch)
            {
                if (moveAct) { if (!a.NormMove) ftime = Math.Max(1, ftime / 2); }
                else ftime = Math.Max(1, ftime * 2 / 3);
            }
            elapsed = now - a.ActTick;
            if (elapsed < 0) elapsed = 0;
            wmode = (act == 0) && a.WarMode;
        }

        int af;   // 动作内帧序号，对应台湾的 currentframe - startframe
        if (a.HoldFrame >= 0) af = Math.Min(a.HoldFrame, frame - 1);   // 冻结末帧（台湾 LockEndFrame 期不跑 Run）
        else if (act == 0) af = (elapsed / 500) % frame;   // 站立 500ms/帧（Run@2163-2168 defframetime=500）
        else if (act == 6) af = frame - 1;                 // 死亡停末帧（GetDefaultFrame@2782）
        else if (act == 7) af = frame - 1;                 // 坐下（本地保持定格）
        else
        {
            int cf = elapsed / ftime;
            if (a.BoUseMagic && act == 4)
            {
                // CurEffFrame 已在上面按 Run@2095 更新过；动作帧在它走到 SpellFrame-2 之前
                // 最多只到 endframe-1（即 af 上限 frame-2），之后才放开末两帧。
                int cap = (cf >= a.SpellFrame - 2) ? frame - 1 : frame - 2;
                af = Math.Min(cap, cf);
            }
            else
            {
                af = Math.Min(frame - 1, cf);
            }
            if (af < 0) af = 0;
        }

        // 台湾 THumActor.Run@2803-2815：
        //   if CurrentAction = SM_HEAVYHIT then
        //      if (frame = 5) and (BoDigFragment) then begin
        //         BoDigFragment := FALSE;
        //         meff := TMapEffect.Create (8 * Dir, 3, XX, YY);  meff.ImgLib := FrmMain.WEffectImg;
        //         meff.NextFrameTime := 80;  PlaySound (s_strike_stone);
        //         PlayScene.EffectList.Add (meff);
        //         event := EventMan.GetEvent (XX, YY, ET_PILESTONES); ...
        //      end;
        // 即挖矿 / 割肉第 6 帧（af = 5）在脚下播 3 帧碎石（Effect.wil，加法）。
        if (act == 8 && af == 5 && a.BoDigFragment)
        {
            a.BoDigFragment = false;                                              // @2805
            MapEff de = MapEff.Create(8 * (a.Dir & 7), 3, a.X, a.Y, (long)_totalMs);  // @2806
            de.NextFrameTime = 80;                                                // @2808
            Snd(SoundSystem.s_strike_stone);                                      // @2809 挖矿/割肉碎石音
            _mapEffs.Add(de);                                                     // @2811
        }

        // 台湾 Move@2274-2283：SM_RUSHKUNG 在 currentframe >= endframe - 3（即 af >= frame - 4）时
        // 直接把 XX/YY 拉回 actbeforex / actbeforey，Rx/Ry 同步，然后 CurrentAction := 0。
        // 野蛮冲撞的位移因此是「冲出去、最后 3 帧退回原位」，不是停在目标格。
        if (a.RushKung && act == 2 && af >= frame - 4 && a.ActBeforeX >= 0)
        {
            a.X = a.ActBeforeX;
            a.Y = a.ActBeforeY;
            a.ActBeforeX = -1;
        }

        // 移动类：台湾 Move()@2240-2252 每帧算一��?curstep/maxstep 交给 Shift，做「终点格 + 像素偏移」插值��?
        // 本地原来直接 a.X 落格，所以走/��?冲撞都是瞬移 —��?这是「动作不对」的第二个来源��?
        if (act == 1 || act == 2 || act == 10 || act == 11)
        {
            int movestep = (act == 2) ? 2 : 1;                    // @2624 SM_RUN ��?movestep = 2
            int sd = a.BackStep ? ((a.Dir + 4) & 7) : (a.Dir & 7); // @2300 SM_BACKSTEP ��?GetBack(Dir)
            ActorShift.Compute(sd, movestep, af + 1, frame, a.X, a.Y,
                               out a.RX, out a.RY, out a.ShiftX, out a.ShiftY);
        }
        else
        {
            a.RX = a.X; a.RY = a.Y; a.ShiftX = 0; a.ShiftY = 0;
        }

        // 台湾 ReadyAction@1200 `RunSound` + Run@2888 `RunActSound(currentframe - startframe)`
        if (a.LastSndAct != act || a.LastSndTick != a.ActTick)
        {
            a.LastSndAct = act; a.LastSndTick = a.ActTick; a.LastSndFrame = -1;
            RunActorSound(a, act);
        }
        if (a.LastSndFrame != af)
        {
            a.LastSndFrame = af;
            UpdateRemoteActorSound(a, act, af);
        }

        rel = wmode
            ? 192 + (a.Dir & 7)                                // ActWarMode：start 192 / frame 1 / skip 0
            : start + (a.Dir & 7) * (frame + skip) + af;
        int dress = a.Dress & 0xFF;
        // 台湾 Actor.pas@2526 `BodyOffset := HUMANFRAME * (dress)` 无上限钳位（对照 @2529 的 hair 钳位是
        // WHairImg 帧数有限才做）；本地原先自加 `dress > 17 -> 17` 属自作主张，已去掉。                                // Hum.wil 18 套（10800/600��?
        int bodyOff2 = 600 * dress;
        idx = bodyOff2 + rel;
        if (idx < 0 || idx >= _hum.ImageCount) idx = bodyOff2;
        if (idx < 0 || idx >= _hum.ImageCount) return false;
        lib = _hum;
        return true;
    }

    /// <summary>blend 光效（AniFrame bit7，台��?DrawBlend ��?Color256Anti = Screen 混合
    /// src + (1-src)*dst：黑色像��?背景透明、亮像素发光，黑边自然消失；画在角色之后��?/summary>
    private void DrawMapLayerAfterActor()
    {
        // 台湾 PlayScn.pas@15 LONGHEIGHT_IMAGE=35；@942/@1002 两层 FrImg 的扫描范围是
        //   i: (ClientRect.Left - BlockLeft - 2) .. (ClientRect.Right - BlockLeft + 2)   ← 左右各多 2 格
        //   j: (ClientRect.Top - BlockTop)      .. (ClientRect.Bottom - BlockTop + 35)   ← 多向下 35 行
        // 多向下 35 行是因为建筑/树这类大物件按「格底对齐」绘制、高度可达上千像素，
        // 底部在屏幕下方的物件其顶部仍会露进画面；本地原来只扫到屏幕底行，
        // 这些大物件整块丢失，房子屋顶就断成几段。
        int x0 = Math.Max(0, (int)(_camX / MapFile.UnitX) - 2);
        int y0 = Math.Max(0, (int)(_camY / MapFile.UnitY) - 1);
        int x1 = Math.Min(_map.Width - 1, (int)((_camX + ScreenW) / MapFile.UnitX) + 2);
        int y1 = Math.Min(_map.Height - 1, (int)((_camY + ScreenH) / MapFile.UnitY) + LongHeightImage);

        _spriteBatch.End();
        _spriteBatch.Begin(blendState: BlendScreen, samplerState: SamplerState.PointClamp);
        DrawBlendObjects(x0, y0, x1, y1);
        _spriteBatch.End();
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
    }

    // ================== 光照（台��?PlayScn.pas 1:1 直译��?==================
    // 常量：PlayScn.pas @20-21 LMX=30/LMY=26（LightMap 网格 31×27，以人物为中��?±15/±13 格）
    //       @27-34 LightFiles lig0a..f.dat、@35-42 LightSizes、@44-136 LightMask0..5
    //       @13-19 MAPSURFACEWIDTH=800 / MAPSURFACEHEIGHT=445 / AAX=16 / SOFFX=SOFFY=0
    private const int LMX = 30, LMY = 26;

    /// <summary>各光源等级的掩码边长 r（PlayScn.pas @514-519 ��?@537-542 同值）</summary>
    private static readonly int[] MaskR = { 2, 4, 8, 10, 14, 16 };

    /// <summary>过亮判定阈��?check（PlayScn.pas @537-542��? 号恒放行，因 count 不可��?>= 0…实��?
    /// 台湾原��?0 ��?CheckOverLight 恒返��?FALSE，即 light=0 永远被拒，与 @571 ��?OR 逻辑一致）</summary>
    private static readonly int[] MaskCheck = { 0, 4, 8, 18, 30, 40 };

    /// <summary>六张短整型掩码矩阵（PlayScn.pas @44-136 逐值照抄，行优��?i*(r+1)+j��?/summary>
    private static readonly int[][] LightMasks =
    {
        // LightMask0 @44-48  3×3
        new[] { 0,1,0,  1,3,1,  0,1,0 },
        // LightMask1 @49-55  5×5
        new[] { 0,1,1,1,0,  1,1,3,1,1,  1,3,4,3,1,  1,1,3,1,1,  0,1,2,1,0 },
        // LightMask2 @56-66  9×9
        new[]
        {
            0,0,0,1,1,1,0,0,0,
            0,0,1,2,3,2,1,0,0,
            0,1,2,3,4,3,2,1,0,
            1,2,3,4,4,4,3,2,1,
            1,3,4,4,4,4,4,3,1,
            1,2,3,4,4,4,3,2,1,
            0,1,2,3,4,3,2,1,0,
            0,0,1,2,3,2,1,0,0,
            0,0,0,1,1,1,0,0,0,
        },
        // LightMask3 @67-79  11×11
        new[]
        {
            0,0,0,0,1,1,1,0,0,0,0,
            0,0,0,1,2,2,2,1,0,0,0,
            0,0,1,2,3,3,3,2,1,0,0,
            0,1,2,3,4,4,4,3,2,1,0,
            1,2,3,4,4,4,4,4,3,2,1,
            2,3,4,4,4,4,4,4,4,3,2,
            1,2,3,4,4,4,4,4,3,2,1,
            0,1,2,3,4,4,4,3,2,1,0,
            0,0,1,2,3,3,3,2,1,0,0,
            0,0,0,1,2,2,2,1,0,0,0,
            0,0,0,0,1,1,1,0,0,0,0,
        },
        // LightMask4 @81-97  15×15
        new[]
        {
            0,0,0,0,0,0,1,1,1,0,0,0,0,0,0,
            0,0,0,0,0,1,1,1,1,1,0,0,0,0,0,
            0,0,0,0,1,1,2,2,2,1,1,0,0,0,0,
            0,0,0,1,1,2,3,3,3,2,1,1,0,0,0,
            0,0,1,1,2,3,4,4,4,3,2,1,1,0,0,
            0,1,1,2,3,4,4,4,4,4,3,2,1,1,0,
            1,1,2,3,4,4,4,4,4,4,4,3,2,1,1,
            1,2,3,4,4,4,4,4,4,4,4,4,3,2,1,
            1,1,2,3,4,4,4,4,4,4,4,3,2,1,1,
            0,1,1,2,3,4,4,4,4,4,3,2,1,1,0,
            0,0,1,1,2,3,4,4,4,3,2,1,1,0,0,
            0,0,0,1,1,2,3,3,3,2,1,1,0,0,0,
            0,0,0,0,1,1,2,2,2,1,1,0,0,0,0,
            0,0,0,0,0,1,1,1,1,1,0,0,0,0,0,
            0,0,0,0,0,0,1,1,1,0,0,0,0,0,0,
        },
        // LightMask5 @99-116  17×17（@117-135 ��?19×19 版本在台湾源码里是注释块，不生效��?
        new[]
        {
            0,0,0,0,0,0,0,1,1,1,0,0,0,0,0,0,0,
            0,0,0,0,0,0,1,2,2,2,1,0,0,0,0,0,0,
            0,0,0,0,0,1,2,4,4,4,2,1,0,0,0,0,0,
            0,0,0,0,1,2,4,4,4,4,4,2,1,0,0,0,0,
            0,0,0,1,2,4,4,4,4,4,4,4,2,1,0,0,0,
            0,0,1,2,4,4,4,4,4,4,4,4,4,2,1,0,0,
            0,1,2,4,4,4,4,4,4,4,4,4,4,4,2,1,0,
            1,2,4,4,4,4,4,4,4,4,4,4,4,4,4,2,1,
            1,2,4,4,4,4,4,4,4,4,4,4,4,4,4,2,1,
            1,2,4,4,4,4,4,4,4,4,4,4,4,4,4,2,1,
            0,1,2,4,4,4,4,4,4,4,4,4,4,4,2,1,0,
            0,0,1,2,4,4,4,4,4,4,4,4,4,2,1,0,0,
            0,0,0,1,2,4,4,4,4,4,4,4,2,1,0,0,0,
            0,0,0,0,1,2,4,4,4,4,4,2,1,0,0,0,0,
            0,0,0,0,0,1,2,4,4,4,2,1,0,0,0,0,0,
            0,0,0,0,0,0,1,2,2,2,1,0,0,0,0,0,0,
            0,0,0,0,0,0,0,1,1,1,0,0,0,0,0,0,0,
        },
    };

    /// <summary>LightMap 单元（PlayScn.pas @145-150 TLightMapInfo��?/summary>
    private struct LightCellInfo
    {
        public int ShiftX, ShiftY, Light, Bright;
    }

    private readonly LightCellInfo[,] _lightMap = new LightCellInfo[LMX + 1, LMY + 1];

    /// <summary>PlayScn.pas @497-505：整表清零，Light := -1��?1 = 该格无光源）</summary>
    private void ClearLightMap()
    {
        Array.Clear(_lightMap, 0, _lightMap.Length);
        for (int i = 0; i <= LMX; i++)
            for (int j = 0; j <= LMY; j++)
                _lightMap[i, j].Light = -1;
    }

    /// <summary>PlayScn.pas @507-528：按等级掩码��?bright 累加到覆盖范围（用于过亮判定��?/summary>
    private void UpdateBright(int x, int y, int light)
    {
        if (light < 0 || light > 5) return;
        int r = MaskR[light];
        int[] mask = LightMasks[light];
        for (int i = 0; i <= r; i++)
        {
            for (int j = 0; j <= r; j++)
            {
                int lx = x - (r / 2) + i;
                int ly = y - (r / 2) + j;
                if (lx >= 0 && lx <= LMX && ly >= 0 && ly <= LMY)
                    _lightMap[lx, ly].Bright += mask[i * (r + 1) + j];
            }
        }
    }

    /// <summary>PlayScn.pas @530-561：过亮判定（覆盖区累计亮度差 >= check ��?返回 FALSE 拒绝放光��?/summary>
    private bool CheckOverLight(int x, int y, int light)
    {
        if (light < 0 || light > 5) return false;
        int r = MaskR[light];
        int check = MaskCheck[light];
        int[] mask = LightMasks[light];
        int count = 0;
        for (int i = 0; i <= r; i++)
        {
            for (int j = 0; j <= r; j++)
            {
                int lx = x - (r / 2) + i;
                int ly = y - (r / 2) + j;
                if (lx >= 0 && lx <= LMX && ly >= 0 && ly <= LMY)
                {
                    int mlight = mask[i * (r + 1) + j];
                    if (_lightMap[lx, ly].Bright < mlight)
                    {
                        count += mlight - _lightMap[lx, ly].Bright;
                        if (count >= check) return false;
                    }
                }
            }
        }
        return true;
    }

    /// <summary>PlayScn.pas @563-579：以人物为原点把绝对��?(x,y) 换算��?LightMap 再登记光��?/summary>
    /// <summary>生成 3 ��?512×512 雨层纹理（本地增补。台湾客户端无雨系统）��?
    /// 单层匀速平行线是「假」的根源，按以下公开做法改成三层视差��?
    ///   ��?浙大《一个卡通动画雨模型》—��?大雨��?3 层表示近/��?远，前层长度 1.1*ScrH/6��?
    ///      ��?0.55*前、远 0.35*前；速度 ��?2*��?4*远；
    ///   ��?@zakkster/lite-rain —��?远层 alpha 0.18/线宽 0.6px、中��?0.33/1.1px、近��?0.54/1.8px��?
    ///   ��?Unity/Arcodus 教程 —��?速度必须随机（匀速会「机械」），并让雨滴随生命衰减亮度��?
    /// 本实现把这三条落成：三层各自的条��?长度/倾角/亮度不同，且同层内每条长度随机��?/summary>
    private void BuildRainTextures()
    {
        const int S = 512;
        // ��?0 = 远��? = 中��? = ��?
        int[] counts = { 230, 130, 58 };          // 条数：远层密而细，近层疏而粗
        int[] minLen = { 7, 16, 30 };
        int[] maxLen = { 15, 30, 54 };
        float[] slant = { 0.13f, 0.17f, 0.21f };  // 每下��?1px 的横移量（近层更斜）
        _rainTexs = new Texture2D[3];
        var rnd = new Random(20261106);           // 固定种子：雨型每次启动一致，便于对比截图
        for (int L = 0; L < 3; L++)
        {
            Texture2D tex = new Texture2D(GraphicsDevice, S, S);
            Color[] px = new Color[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = Color.Transparent;
            for (int n = 0; n < counts[L]; n++)
            {
                int x0 = rnd.Next(S), y0 = rnd.Next(S);
                int len = minLen[L] + rnd.Next(maxLen[L] - minLen[L] + 1);  // 同层内长度也随机
                for (int k = 0; k < len; k++)
                {
                    int yy = (y0 + k) % S;
                    int xx = (int)(x0 - k * slant[L]);
                    while (xx < 0) xx += S;
                    while (xx >= S) xx -= S;
                    float u = k / (float)len;                 // 0 = 尾（上） 1 = 头（下）
                    float a = 0.18f + 0.82f * u * u;          // 拖尾：尾部极淡、头部最��?
                    int idx = yy * S + xx;
                    var c = px[idx];
                    int na = Math.Min(255, c.A + (int)(a * 200));
                    px[idx] = new Color(212, 228, 242, na);   // 传奇2 像素风的浅青白，不取纯白以免过曝
                }
            }
            tex.SetData(px);
            _rainTexs[L] = tex;
        }
        Log("[Rain] 三层雨纹512x512 生成完毕（远/近，条数 230/130/58）");
    }

    /// <summary>三层视差绘制：远层慢、淡、细，近层快、亮、粗（速度 520:780:1150 px/s、alpha 62/108/172）��?
    /// <para>关键：source 矩形传的是「目标尺寸」而不是纹理尺寸，MonoGame ��?source/tex 计算 UV��?
    /// UV 超过 1 后由 PointWrap 重复采样 —��?于是**1 个纹理像��?== 1 个屏幕像��?*，雨丝保��?1px 硬边��?/para>
    /// <para>此前��?`Draw(tex, destRect, color)`（source 隐含为纹理全幅）会把 512×512 拉伸��?1312×1112��?
    /// 放大 2.56 ��?+ LinearWrap 插值，雨丝被糊成灰雾，是「太假」的第二根因��?/para></summary>
    /// <summary>载入实拍雨丝素材图（1920×1080 黑底白雨丝），做色键转换��?
    /// 黑底 ��?全透明，雨丝亮��?��?alpha，颜色统一成传��? 画风的浅青白 (212,228,242)��?
    /// 只做一次（首次开雨时懒加载），不进帧循环��?/summary>
    private void LoadRainPhoto()
    {
        try
        {
            using (var fs = System.IO.File.OpenRead(RAIN_PHOTO_PATH))
                _rainPhoto = Texture2D.FromStream(GraphicsDevice, fs);
            int w = _rainPhoto.Width, h = _rainPhoto.Height;
            Color[] px = new Color[w * h];
            _rainPhoto.GetData(px);
            // 这张素材实测极暗：最亮只��?59��?9% 像素 ��?0（JPG 底噪）��?
            // 直接��?luma ��?alpha 会得到均��?6.5（几乎全透明，雨看不见）��?
            // 故做「去底噪 + 线性拉伸」：��?0 直接清零��?0~60 拉到全不透明��?
            const int NOISE = 10;      // 底噪阈��?
            const int GAIN = 51;       // 增益 5.1 = 51/10
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                int luma = Math.Max(c.R, Math.Max(c.G, c.B));   // 黑底=0，雨��?40~59
                int a = luma <= NOISE ? 0 : Math.Min(255, (luma - NOISE) * GAIN / 10);
                px[i] = new Color((byte)212, (byte)228, (byte)242, (byte)a);
            }
            _rainPhoto.SetData(px);
            // 诊断：统计转换后��?alpha（定位「整屏发白」是阈值没卡住还是叠加过量��?
            long sumA = 0; int maxA = 0, nGt50 = 0, nGt100 = 0;
            for (int i = 0; i < px.Length; i++)
            {
                int a = px[i].A;
                sumA += a;
                if (a > maxA) maxA = a;
                if (a > 50) nGt50++;
                if (a > 100) nGt100++;
            }
            Log($"[Rain] 素材图载{w}x{h}，黑底已alpha；alpha 均{(sumA / (double)px.Length):F1} 最{maxA} " +
                $">50 占比={(nGt50 * 100.0 / px.Length):F2}% >100 占比={(nGt100 * 100.0 / px.Length):F2}%");
        }
        catch (Exception ex)
        {
            Log("[Rain] 素材图载入失 " + ex.Message);
            _rainPhoto = null;
        }
    }

    /// <summary>两层视差绘制雨点素材：这张素材是「雨点」不是「雨丝」，颗粒只有 3~8px��?
    /// 缩到 800 宽会变成 1~3px 的小点几乎看不见，所以反而要放大绘制（scale > 1920/800 = 2.4）��?
    /// 远层放大 1.21×、慢、淡；近层放��?1.5×、快、亮��?
    /// 每层用「两块纵向拼接」实现无限下落，因此素材图本身不需要是无缝平铺纹理��?/summary>
    private void DrawRain()
    {
        if (_rainPhoto == null) return;
        float t = (float)(_totalMs / 1000.0);           // 秒（_totalMs ��?double��?
        float[] scale = { 2.4f, 3.1f };   // 2.4 = 纹理 1:1 映射��?800��?920/2.4），点最锐；3.1 = 近层放大做景��?
        float[] speed = { 480f, 1050f };
        byte[] alpha = { 55, 120 };
        for (int L = 0; L < 2; L++)
        {
            int sw = (int)(ScreenW * scale[L]);
            int sh = (int)(ScreenH * scale[L]);
            int oy = (int)((t * speed[L]) % sh);
            var c = new Color(1f, 1f, 1f, alpha[L] / 255f);
            _spriteBatch.Draw(_rainPhoto, new Rectangle(0, oy - sh, sw, sh), c);
            _spriteBatch.Draw(_rainPhoto, new Rectangle(0, oy, sw, sh), c);
        }
    }

    private void AddLight(int x, int y, int shiftx, int shifty, int light, bool nocheck)
    {
        int px = (int)MathF.Floor(_player.GridX);
        int py = (int)MathF.Floor(_player.GridY);
        int lx = x - px + LMX / 2;
        int ly = y - py + LMY / 2;
        if (lx >= 1 && lx < LMX && ly >= 1 && ly < LMY)
        {
            if (_lightMap[lx, ly].Light < light)
            {
                if (!CheckOverLight(lx, ly, light) || nocheck)
                {
                    UpdateBright(lx, ly, light);
                    _lightMap[lx, ly].Light = light;
                    _lightMap[lx, ly].ShiftX = shiftx;
                    _lightMap[lx, ly].ShiftY = shifty;
                }
            }
        }
    }

    /// <summary>
    /// PlayScn.pas @491-574 FogCopy：把光晕图按「加法」并��?FogScreen（台湾用 paddd 加，不是��?max）��?
    /// 参数顺序照台湾：源指针、源宽高、目标坐标、目标宽高、maxfog（台湾汇编里实际未使用）��?
    /// 注意：每行只处理长度 >= 8 的部分，余数跳过（@545-546 `cmp ebx,8; jb @@FinOne`）��?
    /// </summary>
    private void FogCopy(byte[] src, int sWidth, int sHeight, int ddx, int ddy, int dWidth, int dHeight)
    {
        if (src == null) return;
        int spitch = sWidth;                 // @498 先取原始行距，之后才裁剪
        int ssx = 0, ssy = 0;
        int sw = sWidth, sh = sHeight;
        if (ddx < 0) { ssx -= ddx; sw += ddx; ddx = 0; }
        if (ddy < 0) { ssy -= ddy; sh += ddy; ddy = 0; }
        int srclen = Math.Min(sw, dWidth - ddx);
        int srcheight = Math.Min(sh, dHeight - ddy);
        if (srclen <= 0 || srcheight <= 0) return;
        int bulk = srclen - (srclen % 8);    // 不足 8 字节的尾巴不处理
        for (int row = 0; row < srcheight; row++)
        {
            int si = (ssy + row) * spitch + ssx;
            int di = (ddy + row) * dWidth + ddx;
            Span<byte> dp = _fog.AsSpan(di, bulk);
            ReadOnlySpan<byte> sp = src.AsSpan(si, bulk);
            for (int k = 0; k < bulk; k++)
                dp[k] = (byte)(dp[k] + sp[k]);
        }
    }

    /// <summary>
    /// PlayScn.pas @581-611 ApplyLightMap：把每个已登记光源的光晕贴到 FogScreen��?
    /// 台湾坐标：lxx = (lx - ClientRect.Left)*UNITX + defx + ShiftX，defx = -UNITX*2 + AAX + 14 - Myself.ShiftX��?
    /// 贴图位置 = (lxx - (W-UNITX)/2, lyy - (H-UNITY)/2 - 5)，即光晕中心对齐格中心并上移 5��?
    /// 本地相机是连续像素坐标（不是台湾的整数格 + Shift 增量），故等价写成「格中心 + 人物格内小数偏移」��?
    /// </summary>
    private void ApplyLightMap()
    {
        int px = (int)MathF.Floor(_player.GridX);
        int py = (int)MathF.Floor(_player.GridY);
        int used = 0;
        for (int i = 1; i <= LMX - 1; i++)
        {
            for (int j = 1; j <= LMY - 1; j++)
            {
                int light = _lightMap[i, j].Light;
                if (light < 0) continue;
                int lx = i + px - LMX / 2;      // 绝对格坐��?
                int ly = j + py - LMY / 2;
                if (lx < 0 || ly < 0 || lx >= _map.Width || ly >= _map.Height) continue;
                int lw = _ligW[light], lh = _ligH[light];
                byte[] lig = _ligData[light];
                if (lw <= 0 || lh <= 0 || lig == null) continue;
                // 格中心屏幕坐标（+ 人物在格内的像素偏移，台��?ShiftX/ShiftY��?
                int lxx = (int)(lx * MapFile.UnitX - _camX) + MapFile.UnitX / 2 + _lightMap[i, j].ShiftX;
                int lyy = (int)(ly * MapFile.UnitY - _camY) + MapFile.UnitY / 2 + _lightMap[i, j].ShiftY;
                // @594-595 / @603-604：台��?lxx/lyy 是「格左上角」，��?(W-UNITX) div 2 后光晕中��?= 格左��?+ UNITX/2 = 格中心��?
                // 本地 lxx/lyy 已直接含 +UNITX/2（即格中心），故改为��?lw/2、lh/2，等价且少一次换算��?
                int dstX = lxx - lw / 2;
                int dstY = lyy - lh / 2 - 5;   // @604 ��?- 5：光晕中心再上移 5 像素
                FogCopy(lig, lw, lh, dstX, dstY, ScreenW, ScreenH);
                used++;
            }
        }
        _lightUsed = used;
        // 注意：_lightCells ��?ApplyLighting 的扫描计数赋值，这里不得重置
        _fogPeak = 0;
        for (int i = 0; i < _fog.Length; i++)
            if (_fog[i] > _fogPeak) _fogPeak = _fog[i];
    }

    private int _lightUsed;   // 本帧生效光源个数（日志用��?
    private int _lightCells;  // 本帧登记的地图格光源数（日志用）
    private int _fogPeak;     // 本帧 fog 最大亮度（日志用）

    /// <summary>
    /// 逐像素变暗（台湾 cliUtil.pas @576-655 DrawFog + @150-233 BuildColorLevels）��?
    /// 查表 n = FogScreen 亮度（台湾表 0..30��?1..255 复制 30 行，故本��?clamp 30）��?
    /// DL1 HeavyDark @157-159：max(0, Round(R*(n+1)/31) - 5)
    /// DL2 LightDark @181-183：min(255, Round(R*(n*3+47)/140))
    /// DL3 Dengun    @202-204：min(255, Round(R*(n*3+120)/214))
    /// </summary>
    private void DarkenScene(RenderTarget2D rt)
    {
        // 改为生成雾屏遮罩纹理，由 Draw 用乘法混合落到屏上（等价 DrawFog 查表，不��?CPU 回读��?
        BuildFogTexture();
    }

    private static byte[] _lutDl1, _lutDl2, _lutDl3;

    /// <summary>台湾 cliUtil.pas @150-233 BuildColorLevels：n=0..30 三档系数��?1..255 取第 30 行��?/summary>
    private static void BuildLuts()
    {
        _lutDl1 = new byte[31];
        _lutDl2 = new byte[31];
        _lutDl3 = new byte[31];
        for (int n = 0; n <= 30; n++)
        {
            // DL1 HeavyDark @163-165：max(0, Round(R*(n+1)/31) - 5)
            // 纯乘法混合无法表达常数项 -5，此处按 R=255 基准��?Round(255*(n+1)/31)，误��?��?/255
            _lutDl1[n] = (byte)Math.Clamp((int)Math.Round(255.0 * (n + 1) / 31.0), 0, 255);
            // DL2 LightDark @181-183：min(255, Round(R*(n*3+47)/140))
            _lutDl2[n] = (byte)Math.Clamp((int)Math.Round(255.0 * (n * 3 + 47) / 140.0), 0, 255);
            // DL3 Dengun @202-204：min(255, Round(R*(n*3+120)/214))
            _lutDl3[n] = (byte)Math.Clamp((int)Math.Round(255.0 * (n * 3 + 120) / 214.0), 0, 255);
        }
    }

    private void BuildFogTexture()
    {
        if (_lutDl1 == null) BuildLuts();
        int dl = EffectiveDarkLevel;
        byte[] lut = dl == 1 ? _lutDl1 : (dl == 2 ? _lutDl2 : _lutDl3);   // 台湾 DrawFog @588-592 ��?case
        Span<byte> dst = MemoryMarshal.AsBytes(_fogPx.AsSpan());
        for (int i = 0, p = 0; i < _fog.Length; i++, p += 4)
        {
            int n = _fog[i];
            if (n > 30) n = 30;   // @152-153��?1..255 复制��?30 ��?
            byte v = lut[n];
            dst[p] = v;
            dst[p + 1] = v;
            dst[p + 2] = v;
            // dst[p+3]（alpha）保��?255 不变
        }
        _fogTex.SetData(_fogPx);
    }

    /// <summary>
    /// 一帧光照总流程，对应 PlayScn.pas @911-914（清��?清表）→ @1122-1150（登记光源）
    /// ��?@1241（ApplyLightMap）→ @1243（DrawFog）��?
    /// </summary>
    /// <summary>
    /// 台湾 PlayScn.pas@1246-1247：<c>if Myself.Death then DrawEffect (0,0,W,H,ObjSurface,ceGrayScale)</c>。
    /// <para>
    /// 只作用于 ObjSurface（场景/对象层）；@1249 把它贴到 MSurface 之后才画小地图（@1255）与头顶文字，
    /// 所以 overlay（血条/名字/说话）不参与灰度 —— 本地对应关系是：只转 <see cref="_sceneRT"/>，
    /// <see cref="DrawActorOverlay"/> 与 <see cref="DrawMiniMap"/> 在灰度之后画。
    /// </para>
    /// <para>
    /// 算法取自 cliUtil.pas@266-286 的 GrayScaleLevel 建表：<c>n := (R+G+B) div 3</c>，三通道置 n。
    /// </para>
    /// </summary>
    private void ApplyGrayScale(RenderTarget2D rt)
    {
        if (_grayTex == null)
        {
            _grayTex = new Texture2D(GraphicsDevice, ScreenW, ScreenH);
            _grayBuf = new Color[ScreenW * ScreenH];
        }
        rt.GetData(_grayBuf);
        int n = _grayBuf.Length;
        for (int i = 0; i < n; i++)
        {
            Color c = _grayBuf[i];
            int g = (c.R + c.G + c.B) / 3;      // cliUtil.pas@269 (r+g+b) div 3
            _grayBuf[i] = new Color(g, g, g, c.A);
        }
        _grayTex.SetData(_grayBuf);
    }

    private void ApplyLighting(RenderTarget2D rt)
    {
        long t0 = Stopwatch.GetTimestamp();

        Array.Clear(_fog, 0, _fog.Length);           // @912 ZeroMemory(PFogScreen)
        ClearLightMap();                              // @913
        int px = (int)MathF.Floor(_player.GridX);
        int py = (int)MathF.Floor(_player.GridY);

        // ��?地图格光源（@1122-1138：只扫可见区 + 边距��? 先放，等级高的后放会覆盖低的
        // 台湾 PlayScn.pas@15 LONGHEIGHT_IMAGE=35；@942/@1002 两层 FrImg 的扫描范围是
        //   i: (ClientRect.Left - BlockLeft - 2) .. (ClientRect.Right - BlockLeft + 2)   ← 左右各多 2 格
        //   j: (ClientRect.Top - BlockTop)      .. (ClientRect.Bottom - BlockTop + 35)   ← 多向下 35 行
        // 多向下 35 行是因为建筑/树这类大物件按「格底对齐」绘制、高度可达上千像素，
        // 底部在屏幕下方的物件其顶部仍会露进画面；本地原来只扫到屏幕底行，
        // 这些大物件整块丢失，房子屋顶就断成几段。
        int x0 = Math.Max(0, (int)(_camX / MapFile.UnitX) - 2);
        int y0 = Math.Max(0, (int)(_camY / MapFile.UnitY) - 1);
        int x1 = Math.Min(_map.Width - 1, (int)((_camX + ScreenW) / MapFile.UnitX) + 2);
        int y1 = Math.Min(_map.Height - 1, (int)((_camY + ScreenH) / MapFile.UnitY) + LongHeightImage);
        _map.Ensure(x0, y0, x1, y1);   // 光照扫描与绘制同范围，同样要先补块

        int cellCount = 0;
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                int light = _map.Cells[x, y].Light;
                if (light <= 0 || light > 5) continue;
                AddLight(x, y, 0, 0, light, false);
                cellCount++;
            }
        }
        _lightCells = cellCount;

        // L 键「光源测试」：人物周围 ±3 格人��?light=5（调试用，非台湾语义，见 Update 内注释）
        if (_lightTest && _player != null)
        {
            int pxi = (int)MathF.Floor(_player.GridX);
            int pyi = (int)MathF.Floor(_player.GridY);
            for (int dy = -3; dy <= 3; dy++)
                for (int dx = -3; dx <= 3; dx++)
                {
                    if (dx == 0 && dy == 0) continue;   // 脚下留给人物自身光（@1141-1149��?
                    AddLight(pxi + dx, pyi + dy, 0, 0, 5, false);
                    cellCount++;
                }
            _lightCells = cellCount;
        }

        // ��?人物光源（@1141-1149：Myself ��?nocheck=TRUE 强制覆盖��?
        // 台湾 THumActor.Light @2988-2997：ChrLight ��?MagLight 取大（BoUseMagic/BoHitEffect ��?MagLight 生效��?
        int actorLight = _player.ChrLight;
        // 台湾 THumActor.Light@2988-2998 原文：
        //    l := ChrLight;  if l < MagLight then begin  if BoUseMagic or BoHitEffect then l := MagLight;  end;
        // 判据是「正在施法」或「正在放打击光效」这两个布尔，不是动作种类。
        // 原来用 Action == Spell/Struck 有两个偏差：
        //   ① SM_STRUCK@2748 分支既不设 BoHitEffect 也不设 MagLight —— 受击方本来不该亮，
        //      但上一条攻击留下的 MagLight 还在，Action == Struck 就会把它点亮；
        //   ② 施法被撤销（@2123/@2128 清 BoUseMagic）后 CurrentAction 可能仍停在 Spell，也会多亮一截。
        if (_player.MagLight > actorLight && (_player.BoUseMagic || _player.BoHitEffect))
            actorLight = _player.MagLight;
        int shiftX = (int)((_player.GridX - px) * MapFile.UnitX);
        int shiftY = (int)((_player.GridY - py) * MapFile.UnitY);
        AddLight(px, py, shiftX, shiftY, actorLight, true);

        // 台湾 THumActor.Light@2988-2997 对**所有** THumActor 生效，不只是本人：
        // 施法者（BoUseMagic）/ 命中帧（BoHitEffect）/ 火把（ChrLight）都要照亮周围。
        foreach (RemoteActor ra in _actors.Values)
        {
            // 本人的光源已在上面 AddLight(..., true) 单独登记过；_actors 里那份本人若再算一次，
            // 同一格会被照两次，本人脚下明显比周围亮一档。
            if (ra == null || ra.Dead || ra.Recog == _myRecog) continue;
            int rl = ra.ChrLight;
            // BoHitEffect 在本地用 HitEffectTick + 700ms 近似原文 Run@2935「动作播完清 FALSE」
            bool hitOn = ra.BoHitEffect && (Environment.TickCount - ra.HitEffectTick) <= 700;
            if (rl < ra.MagLight && (ra.BoUseMagic || hitOn)) rl = ra.MagLight;
            if (rl > 0) AddLight(ra.X, ra.Y, 0, 0, rl, false);
        }

        // ��?光晕并入雾屏（@1242��?
        ApplyLightMap();

        // ��?��?DarkLevel 变暗（@1243 DrawFog��?
        DarkenScene(rt);

        if (_lightLogged != EffectiveDarkLevel || (_frameNo % 180) == 0)
        {
            long dt = (Stopwatch.GetTimestamp() - t0) * 1000 / Stopwatch.Frequency;
            Log($"[Light] DL={EffectiveDarkLevel} 地图格光{_lightCells} 生效光源={_lightUsed} fogPeak={_fogPeak} 玩家Light={actorLight} 耗时={dt}ms");
            _lightLogged = EffectiveDarkLevel;
        }
    }

    private int _lightLogged = -1;

    private static byte ClampByte(int v) => (byte)Math.Clamp(v, 0, 255);

    /// <summary>blend 光效绘制（台��?GetObjsEx 热点锚定 + DrawBlend 混合��?/summary>
    private void DrawBlendObjects(int x0, int y0, int x1, int y1)
    {
        _map.Ensure(x0, y0, x1, y1);   // 幂等兜底：调用方通常已补过，漏调时也不会读到全零格
        int drawn = 0, skipped = 0;
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                var cell = _map.Cells[x, y];
                if ((cell.AniFrame & 0x80) == 0)
                    continue;
                int fridx = cell.FrImg & 0x7FFF;
                if (fridx <= 0)
                {
                    skipped++;
                    continue;
                }
                int area = cell.Area;
                if (area < 0 || area >= _objects.Length)
                    area = 0;
                // 动画帧推进：fridx += (MainAniCount mod (ani+ani*anitick)) div (1+anitick)
                int ani = cell.AniFrame & 0x7F;
                if (ani > 0)
                {
                    int tick = cell.AniTick;
                    fridx += (int)((_aniCount % (ani + ani * tick)) / (1 + tick));
                }
                // 门帧偏移（台��?PlayScn 1018-1021��?
                if ((cell.DoorOffset & 0x80) != 0 && (cell.DoorIndex & 0x7F) > 0)
                    fridx += cell.DoorOffset & 0x7F;
                var tex = _objects[area].GetTexture(GraphicsDevice, fridx - 1);
                if (tex == null)
                {
                    skipped++;
                    continue;
                }
                // 锚点必须用帧自带热点（台��?PlayScn.pas@1039-1043 ��?blend 分支）：
                //   DSurface := FrmMain.GetObjsEx (wunit, fridx, ax, ay);   // ax/ay = WIL 帧头 px/py
                //   mmm := m + ay - 68;
                //   DrawBlend (ObjSurface, n + ax - 2, mmm, DSurface, 1);
                // 注意这与上面��?blend 分支（@1028 `mmm := m + UNITY - DSurface.Height`）是**两条独立公式**��?
                // 普通物件按格底对齐、blend 光效按帧热点定位。之前本地把 blend 也按格底对齐��?
                // 火盆/灯笼/地面光球这类 AniFrame bit7 的光效就整体偏位（球飘到柱顶左上）��?
                WilFrame fr = _objects[area].GetFrame(fridx - 1);
                float dx = x * MapFile.UnitX - _camX + fr.Px - 2;
                float dy = y * MapFile.UnitY - _camY + fr.Py - 68;
                _spriteBatch.Draw(tex, new Vector2(dx, dy), Color.White);
                drawn++;
            }
        }
    }

    /// <summary>
    /// 前景绘制（对照台��?PlayScn.pas）：
    ///   fridx = FrImg & 0x7FFF��? 基，-1 ��?0 基）；库选择 wunit = Area��?-6 ��?Objects1~7��?
    ///   bigOnly=true  只画��?48×32 的大物件（角色后方）
    ///   bigOnly=false 只画 48×32 平铺前景（角色前方）
    /// </summary>
    private void DrawObjects(int x0, int y0, int x1, int y1, bool bigOnly, int onlyRow = -1)
    {
        _map.Ensure(x0, y0, x1, y1);   // 幂等兜底：漏调时也不会读到全零格
        for (int y = y0; y <= y1; y++)
        {
            if (onlyRow >= 0 && y != onlyRow) continue;
            for (int x = x0; x <= x1; x++)
            {
                var cell = _map.Cells[x, y];
                int fridx = cell.FrImg & 0x7FFF;
                if (fridx <= 0)
                    continue;
                int area = cell.Area;
                if (area < 0 || area >= _objects.Length)
                    area = 0;

                // blend 光效（AniFrame bit7）由 DrawBlendObjects 单独绘制（Screen 混合��?
                if ((cell.AniFrame & 0x80) != 0)
                    continue;

                // 动画帧推进（台湾 PlayScn 952-954：fridx += (MainAniCount mod (ani+ani*tick)) div (1+tick)��?
                int ani = cell.AniFrame & 0x7F;
                if (ani > 0)
                {
                    int tick = cell.AniTick;
                    fridx += (int)((_aniCount % (ani + ani * tick)) / (1 + tick));
                }

                // 门帧偏移（台��?PlayScn 956-958：开门时门贴��?= 基础��?+ DoorOffset&$7F��?
                if ((cell.DoorOffset & 0x80) != 0 && (cell.DoorIndex & 0x7F) > 0)
                    fridx += cell.DoorOffset & 0x7F;

                var tex = _objects[area].GetTexture(GraphicsDevice, fridx - 1);
                if (tex == null)
                    continue;
                if (bigOnly == (tex.Width == MapFile.UnitX && tex.Height == MapFile.UnitY))
                    continue; // 只画指定��?
                // 大物件底部对齐（格底 y*32+32），48×32 平铺即格��?
                float dy = y * MapFile.UnitY - _camY;
                if (tex.Height != MapFile.UnitY)
                    dy += MapFile.UnitY - tex.Height;
                _spriteBatch.Draw(tex,
                    new Vector2(x * MapFile.UnitX - _camX, dy), Color.White);
            }
        }
    }

    /// <summary>带描边文本：8 ��?1px 描边 + 本体（FontStashSharp 无原生描边，手动偏移实现��?/summary>
    private void DrawTextOutlined(SpriteBatch sb, GdiFont font, string text, Vector2 pos, Color color)
    {
        // 台湾 BoldTextOut（ClFunc.pas @588-599）：��?��?��?下各 ±1px 画不透明黑，最后画 fcolor
        font.DrawOutlined(sb, text, (int)pos.X, (int)pos.Y, color, Color.Black);
    }

    /// <summary>
    /// 台湾 DrawScrn.pas @459（在 DrawHint 里恒常绘制，��?@446-455 那条 CheckBadMapMode
    /// 调试串不同）��?
    ///   BoldTextOut(MSurface, 8, SCREENHEIGHT-20, clWhite, clBlack,
    ///               MapTitle + ' ' + IntToStr(Myself.XX) + ':' + IntToStr(Myself.YY));
    /// 即屏幕左下角 (8, 580)，白字黑描边，内��?= 地图��?+ 空格 + 人物��?X:Y��?
    /// 我方画在界面层（不受 DarkLevel 光照变暗影响），与台��?DirectDraw 表面后期文字一致��?
    /// </summary>
    private void DrawCoordLine()
    {
        if (_player == null || _map == null || _gdi == null) return;
        int gx = (int)MathF.Round(_player.GridX);
        int gy = (int)MathF.Round(_player.GridY);
        // MapTitle ��?SM_MAPDESCRIPTION 第一段赋值（台湾 ClMain.pas@5497），SM_NEWMAP 时清��?
        // x=8 是 800 宽画布上相对底栏左缘的位置（台湾把这段画在 (8, SCREENHEIGHT-20)）；
        // 宽屏时随底栏一起居中右移，否则会孤立地贴在屏幕最左边、和底栏脱节。
        _gdi.DrawOutlined(_spriteBatch, $"{_mapTitle} {gx}:{gy}", 8 + (ScreenW - 800) / 2, ScreenH - 20, Color.White, Color.Black);
    }

    // ==================== 悬停提示（台��?DrawScrn.pas @195-225 / @417-444��?===================

    /// <summary>
    /// 台湾 TDrawScreen.ShowHint @195-220��?
    ///   1) ��?ClearHint��?) ��?HintX/HintY/HintColor/HintUp��?
    ///   3) ��?'\' 逐段 GetValidStr3 拆成 HintList（空段丢弃），HintWidth 取各��?TextWidth+4*2 的最大值；
    ///   4) HintHeight := (TextHeight('A')+1)*Count + 3*2��?) HintUp ��?HintY -= HintHeight（向上展开）��?
    /// 台湾按钮提示一��?drawup=FALSE（向下展开）；掉落物名提示 drawup=TRUE（向上展开）��?
    /// </summary>
    public void ShowHint(int x, int y, string str, Color color, bool drawup = false)
    {
        // 诊断（问题①「背��?装备等按钮的文字提示不显示」）：确��?OnShowHint 是否真的被触发��?
        // 有日志而屏幕没提示 ��?问题在绘��?坐标；无日志 ��?问题��?UiControl.MouseMove 派发（mouseInside / _chatOpen / Ready）��?
        if (_totalMs - _hintLogAt >= 200)
        {
            _hintLogAt = _totalMs;
            Diag($"[Hint] ({x},{y}) '{str.Replace("\\", "|")}'");
        }
        _hintLines.Clear();
        _hintX = x;
        _hintY = y;
        _hintColor = color;
        foreach (string seg in str.Split('\\'))
        {
            if (seg.Length > 0) _hintLines.Add(seg);
        }
        if (drawup)
            _hintY -= (GdiFont.CharHeight + 1) * _hintLines.Count + 3 * 2;
    }

    /// <summary>台湾 TDrawScreen.ClearHint @222-225：HintList.Clear（HintX/Y/W/H 保留��?/summary>
    public void ClearHint()
    {
        _hintLines.Clear();
    }

    /// <summary>
    /// 台湾 TDrawScreen.DrawHint @417-444��?
    ///   底图 FrmMain.WProgUse.Images[394]（DrawBlendEx），HintWidth/HintHeight 夹到图尺寸；
    ///   HintX+W 越右边界 ��?hx := SCREENWIDTH-HintWidth；HintY<0 ��?0；hx<0 ��?0��?
    ///   文字 Canvas.TextOut(hx+4, hy+3+(TextHeight('A')+1)*i, HintList[i])，颜��?HintColor，透明底��?
    /// </summary>
    private void DrawHint()
    {
        if (_hintLines.Count == 0 || _gdi == null) return;

        int lineH = GdiFont.CharHeight + 1;
        int hintW = 0;
        foreach (string s in _hintLines)
            hintW = Math.Max(hintW, (int)MathF.Ceiling(_gdi.MeasureWidth(s)) + 4 * 2);
        int hintH = lineH * _hintLines.Count + 3 * 2;

        Texture2D bg = null;
        WilFrame bf = default;
        if (_progUse != null && _progUse.ImageCount > 394)
        {
            bg = _progUse.GetTexture(GraphicsDevice, 394);   // 台湾 WProgUse.Images[394]
            bf = _progUse.GetFrame(394);
        }
        if (bg != null)
        {
            if (hintW > bf.Width) hintW = bf.Width;          // @426-427
            if (hintH > bf.Height) hintH = bf.Height;
        }

        int hx = _hintX;                                    // @428-432
        if (hx + hintW > ScreenW) hx = ScreenW - hintW;
        if (hx < 0) hx = 0;
        int hy = _hintY < 0 ? 0 : _hintY;
        if (hy + hintH > ScreenH) hy = ScreenH - hintH;     // 台湾只夹��?��?右，下边界补一条防出屏

        if (bg != null)
            // 台湾 @434 DrawBlendEx(..., blendmode=0) ��?cliUtil.pas @898-1021��?
            //   blendmode 0 ��?Color256Mix，@99-101 生成式为 `pal0 div 2 + pal1 div 2` = ��?目标��?50%��?
            //   @985 源索��?0 视为透明直接跳过（本地纹��?alpha=0 ��?AlphaBlend 同样不覆盖）��?
            //   所以这里用 A=128 而不��?Color.White（原来是实心贴，背景不透）��?
            _spriteBatch.Draw(bg, new Rectangle(hx, hy, hintW, hintH), new Color(255, 255, 255, 128));
        else
            _spriteBatch.Draw(_pixel, new Rectangle(hx, hy, hintW, hintH), new Color(0, 0, 0, 128));

        for (int i = 0; i < _hintLines.Count; i++)          // @441-443
            _gdi.Draw(_spriteBatch, _hintLines[i], hx + 4, hy + 3 + lineH * i, _hintColor);
    }

    private bool _hudKeysLogged;

    private void DrawHud()
    {
        int gx = (int)MathF.Round(_player.GridX);
        int gy = (int)MathF.Round(_player.GridY);
        string move = _player.MovingRun ? "奔跑" 
                   : _player.IsMoving ? "走动"
                   : "站立";
        // 只占一行（y=8）：台湾 DrawScrn.pas @402-411 ��?SysMsg 画在 (30,40) 起、每��?+16��?
        // 本地原先��?4 行调试文字（y=8/34/60/86）正好压��?SysMsg 带里，会与绿字黑边系统消息重叠��?
        string line = $"地图 {_map.Title} {_map.Width}x{_map.Height} | 人物({gx},{gy}) 方向 {_player.Dir} | {move} | Dark={EffectiveDarkLevel}";
        DrawTextOutlined(_spriteBatch, _gdi, line, new Vector2(12, 8), Color.White);

        if (!_hudKeysLogged)
        {
            _hudKeysLogged = true;
            Log("[HUD] 左键 走动 · 右键 转向/奔跑 · Ctrl+左键 奔跑 · 松开停止 · 回车/空格 聊天 · 点聊天行 私聊 · " +
                "A 攻击 · K 受伤 · M 死亡/复活 · [ ] 武器 · Tab 选图 · -/= 切图 · F1-F8 施法 · G 光照 · Alt+Q 退。");
        }
    }

    /// <summary>刷新地图面板行文本（PeekInfo 只读地图头，对应台湾 loadmapinfo��?/summary>
    private void RefreshMapInfo()
    {
        _mapInfoLines = new string[_mapList.Length];
        for (int i = 0; i < _mapList.Length; i++)
        {
            try
            {
                var info = MapFile.PeekInfo(Path.Combine(MapDir, _mapList[i] + ".map"));
                _mapInfoLines[i] = $"{_mapList[i]}.map    {info.Width}x{info.Height}    {info.Title}";
            }
            catch { _mapInfoLines[i] = _mapList[i] + ".map"; }
        }
    }

    /// <summary>地图切换面板（本地调��?UI：对应台��?SM_CHANGEMAP→LoadMap 的可视化选图；Tab 开��?· 左键选择��?/summary>
    /// <summary>操作界面（台��?FState：底部面��?+ 功能按钮 + 快捷��?+ 金币 + 状态窗/背包��?/summary>
    private void DrawUi()
    {
        if (_ui == null || !_ui.Ready) return;
        _ui.Draw(_spriteBatch, ScreenW, ScreenH, _gdi);
    }

    private void DrawMapPanel()
    {
        if (!_mapPanelOpen) return;
        int ph = MapPanelHeader + _mapList.Length * MapPanelRowH + 8;
        var bg = new Color(8, 10, 14, 235);
        var border = new Color(200, 160, 60);
        var rowHi = new Color(90, 70, 20, 220);
        // 背板 + 四边 2px 边框
        _spriteBatch.Draw(_pixel, new Rectangle(MapPanelX, MapPanelY, MapPanelW, ph), bg);
        _spriteBatch.Draw(_pixel, new Rectangle(MapPanelX, MapPanelY, MapPanelW, 2), border);
        _spriteBatch.Draw(_pixel, new Rectangle(MapPanelX, MapPanelY + ph - 2, MapPanelW, 2), border);
        _spriteBatch.Draw(_pixel, new Rectangle(MapPanelX, MapPanelY, 2, ph), border);
        _spriteBatch.Draw(_pixel, new Rectangle(MapPanelX + MapPanelW - 2, MapPanelY, 2, ph), border);
        // 标题 + 分隔��?
        DrawTextOutlined(_spriteBatch, _gdi, "选择地图（Tab 关闭 · 左键选择）",
            new Vector2(MapPanelX + 10, MapPanelY + 8), new Color(235, 200, 120));
        _spriteBatch.Draw(_pixel, new Rectangle(MapPanelX + 8, MapPanelY + MapPanelHeader - 6, MapPanelW - 16, 1),
            new Color(120, 100, 50));
        // 地图行（当前地图金色高亮��?
        for (int i = 0; i < _mapList.Length; i++)
        {
            int ry = MapPanelY + MapPanelHeader + i * MapPanelRowH;
            if (i == _mapIdx)
                _spriteBatch.Draw(_pixel, new Rectangle(MapPanelX + 4, ry, MapPanelW - 8, MapPanelRowH - 2), rowHi);
            string line = _mapInfoLines != null && i < _mapInfoLines.Length && _mapInfoLines[i] != null
                ? _mapInfoLines[i] : _mapList[i] + ".map";
            DrawTextOutlined(_spriteBatch, _gdi, line, new Vector2(MapPanelX + 12, ry + 4),
                i == _mapIdx ? new Color(255, 220, 110) : Color.White);
        }
    }

    /// <summary>聊天板行绘制（台��?DBottomDirectPaint @3374-3384：sx=208, sy=SCREENHEIGHT-130=470��?
    ///   行距 12，从 ChatBoardTop ��?VIEWCHATLINE=9 行；SetBkMode=OPAQUE ��?背景只覆盖文本宽度）��?
    ///   必须画在底面��?*之后**，由 UiPanel.PaintBottom 回调触发��?/summary>
    private void PaintChatBoard(SpriteBatch sb)
    {
        // sx=208 是 800x600 时代的绝对值（台湾 FState.pas @3374-3384）；
        // 宽屏时聊天板整体右移，与 PaintBottom 里底图的居中偏移保持一致。
        int sx = 208 + (ScreenW - 800) / 2, sy = ScreenH - 130;
        for (int i = _chatBoardTop; i < _chatBoardTop + 9 && i < _chatStrs.Count; i++)
        {
            int bc = _chatBg[i], fc = _chatFg[i];
            var bg = new Color((bc >> 16) & 0xFF, (bc >> 8) & 0xFF, bc & 0xFF);
            var fgc = new Color((fc >> 16) & 0xFF, (fc >> 8) & 0xFF, fc & 0xFF);
            float w = _gdi.MeasureWidth(_chatStrs[i]); // 台湾 OPAQUE：背景宽��?= 文本宽度
            sb.Draw(_pixel, new Rectangle(sx, sy + (i - _chatBoardTop) * 12, (int)MathF.Ceiling(w), 12), bg);
            _gdi.Draw(sb, _chatStrs[i], sx, sy + (i - _chatBoardTop) * 12, fgc);
        }
    }

    /// <summary>控制台顶层（台湾 EdChat ��?VCL TEdit，绘制在 DirectDraw 画布**之上**，永远可见）+ 系统消息</summary>
    private void DrawConsole()
    {
        // 输入框（台湾 EdChat @PlayScn 253-266：Left=208, Top=SCREENHEIGHT-19=581, Width=387, Height=12,
        //   clSilver 底、bsNone 无边框、黑字；EdChat.Visible=FALSE 时完全不显示 → 仅打开时绘制）
        // 真控件可见时由它自己画（银底黑字），这里必须跳过，否则自绘银块会和它叠成两层。
        if (_chatOpen && !_chat.Visible)
        {
            // 输入框 Left=208 同样是 800 时代的绝对值，宽屏时随聊天板一起右移
            int ex = 208 + (ScreenW - 800) / 2, ey = ScreenH - 19;
            _spriteBatch.Draw(_pixel, new Rectangle(ex, ey, 387, 12), new Color(0xC0, 0xC0, 0xC0)); // clSilver
            string shown = _chatPw ? new string('*', _chatBuf.Length) : _chatBuf;
            bool caret = (int)(_totalMs % 1000) < 500; // TEdit 光标闪烁
            _gdi.Draw(_spriteBatch, shown + (caret ? "|" : " "), ex + 2, ey - 1, Color.Black);
        }
        // 系统消息（台��?DrawScreenTop @402-411：sx=30, sy=40, clGreen, 行距 16, 3 秒过期）
        if (_sysMsg.Count > 0)
        {
            int ssx = 30, ssy = 40;
            for (int i = 0; i < _sysMsg.Count; i++)
                DrawTextOutlined(_spriteBatch, _gdi, _sysMsg[i], new Vector2(ssx, ssy + i * 16), Color.Green);
            if (_totalMs - _sysMsgT[0] >= 3000) { _sysMsg.RemoveAt(0); _sysMsgT.RemoveAt(0); }
        }
    }

    /// <summary>打开聊天输入框（台湾 EdChat.Visible:=TRUE + EdChat.Text := 预填）</summary>
    private void OpenChat(string prefill)
    {
        _chatOpen = true;
        _chatBuf = prefill;

        // 优先用真 Windows 单行文本框（IME 候选窗跟随光标、选区、Ctrl+A/C/V/X 全原生）；
        // 建不起来（拿不到游戏窗口句柄等）就回退到原来的自绘 EdChat。
        int ex = 208 + (ScreenW - 800) / 2;
        int ey = ScreenH - 23;      // 台湾 Top=SCREENH-19 / Height=12；汉字要 16px，上移 4px 保持底边不动
        if (_chat.Ensure()) _chat.Show(ex, ey, 387, 16, prefill, _chatPw);
        Diag($"[Chat] 输入框打开 预填=\"{prefill}\" 真控件={_chat.Visible}");
    }

    /// <summary>关闭聊天输入框（台湾 EdChat.Visible:=FALSE + Text := ''）</summary>
    private void CloseChat()
    {
        _chatBuf = "";
        _chatOpen = false;
        _chat.Hide();
    }

    /// <summary>
    /// ��?UiPanel 调用：台��?FState.pas @5426-5431 `DUserState1MouseDown` 点行会名那一行时��?
    /// `PlayScene.EdChat.Visible := TRUE` / `SetFocus` / `Text := GuildName` / `SelStart := Length`��?
    /// 本地对应 <see cref="OpenChat(string)"/>，光标位置天然在文本末尾（下次输入追加在后面）��?
    /// </summary>
    public void OpenChatWithText(string prefill) => OpenChat(prefill ?? "");

    /// <summary>聊天行提取玩家名（台��?FState.pas DBottomMouseDown.ExtractUserName @1895-1905��?
    /// 先截��?( ! * / ) 任一字符，再截到空格/等号/冒号；首字符��?/ ( 空格 [ 则视为无名字��?/summary>
    private static string ExtractUserName(string line)
    {
        string s = line;
        int cut = s.IndexOfAny(new[] { '(', '!', '*', '/', ')' });
        if (cut >= 0) s = s.Substring(0, cut);
        int sp = s.IndexOfAny(new[] { ' ', '=', ':' });
        if (sp >= 0) s = s.Substring(0, sp);
        if (s.Length == 0) return "";
        char c0 = s[0];
        if (c0 == '/' || c0 == '(' || c0 == ' ' || c0 == '[') return "";
        return s;
    }

    /// <summary>SDL 文本输入（中文）：台��?EdChat ��?VCL TEdit 走系��?IME，这里同样走系统 IME��?
    /// 组字候选窗��?Windows 绘制，提交的字符（含汉字）由 SDL_TEXTINPUT 转成 GameWindow.TextInput��?/summary>
    private void OnTextInput(object sender, TextInputEventArgs e)
    {
        // 登录链优先（台湾 EdId / EdNewId / EdChgId ��?都是 VCL TEdit，有焦点时字符进该框��?
        if (!_inGame && _login != null && _login.Ready)
        {
            _textInputSeen = true;
            if (_login.TextInput(e.Character))
                Log($"[Login] 输入 \"{e.Character}\"");
            return;
        }
        // DGuildEditNotice ��?Memo 优先（台��?TMemo 有焦点时字符全进 Memo��?
        if (_ui != null && _ui.Ready && _ui.MemoActive)
        {
            _textInputSeen = true;
            if (e.Character >= ' ' && !e.Character.Equals('\r'))
                _ui.MemoInput(e.Character);
            return;
        }
        // 消息框输入框优先（台��?EdDlgEdit，MaxLength=30；EdChat 在弹框期间被 HideAllControls 隐掉��?
        if (_ui != null && _ui.Ready && _ui.DlgActive)
        {
            _textInputSeen = true;
            if (_ui.DlgTextInput(e.Character) && e.Character >= ' ')
                Log($"[Dlg] 输入 \"{e.Character}\" \"{_ui.DlgEditText}\"");
            return;
        }
        if (!_chatOpen) return;
        if (_chat.Visible) return;   // 真 TEdit 有焦点时字符全进文本框，这里不再二次插入
        char c = e.Character;
        _textInputSeen = true; // 标记 TextInput 链路可用（此后不再走 KeyToChar 兜底，避免双输入��?
        if (c == '\r' || c == '\n' || c == '\b' || c == '\t') return; // 控制字符由键盘分支处��?
        if (_chatBuf.Length < 70) _chatBuf += c; // 台湾 EdChat.MaxLength = 70
        Diag($"[Chat] 输入 \"{c}\"（U+{(int)c:X4}）→ \"{_chatBuf}\"");
    }

    /// <summary>
    /// 按住退格连发：按下沿立刻返��?true，之后按住满 500ms 起每 30ms 返回一次��?
    /// 节奏对齐 Windows 键盘自动重复（初始延��?500ms、速率 30 ��?秒）��?
    /// 也就是台��?Delphi TEdit/TMemo 里按��?Backspace 的实际手感��?
    /// 松开即归零；聊天框、消息框、行会公告三处输入共用一份状��?
    /// （同一时刻只有一个输入目标获得焦点，不会互相干扰）��?
    /// </summary>
    private long _backHoldAt;       // 按住起点
    private long _backRepeatAt;     // 上次连发时刻
    private bool BackRepeat(KeyboardState k)
    {
        if (!k.IsKeyDown(Keys.Back))
        {
            _backHoldAt = 0;
            _backRepeatAt = 0;
            return false;
        }
        long now = Environment.TickCount64;
        if (_prevKs.IsKeyDown(Keys.Back))                    // 已在按住
        {
            if (now - _backHoldAt < 500) return false;       // 初始延迟未到
            if (now - _backRepeatAt < 30) return false;      // 重复间隔未到
            _backRepeatAt = now;
            return true;
        }
        _backHoldAt = now;                                   // 按下沿：先删一��?
        _backRepeatAt = now;
        return true;
    }

    /// <summary>按键 ��?字符（台��?Delphi Edit 由系统输入法处理，本地用键盘映射��?/summary>
    private static char KeyToChar(Keys key, bool shift)    {
        if (key >= Keys.A && key <= Keys.Z)
            return shift ? (char)('A' + (key - Keys.A)) : (char)('a' + (key - Keys.A));
        if (key >= Keys.D0 && key <= Keys.D9)
        {
            string sh = ")!@#$%^&*(";
            return shift ? sh[key - Keys.D0] : (char)('0' + (key - Keys.D0));
        }
        if (key == Keys.Space) return ' ';
        if (key == Keys.OemPeriod) return shift ? '>' : '.';
        if (key == Keys.OemComma) return shift ? '<' : ',';
        if (key == Keys.OemQuestion) return shift ? '?' : '/';
        if (key == Keys.OemSemicolon) return shift ? ':' : ';';
        if (key == Keys.OemQuotes) return shift ? '"' : '\'';
        if (key == Keys.OemOpenBrackets) return shift ? '{' : '[';
        if (key == Keys.OemCloseBrackets) return shift ? '}' : ']';
        if (key == Keys.OemMinus) return shift ? '_' : '-';
        if (key == Keys.OemPlus) return shift ? '+' : '=';
        if (key == Keys.OemTilde) return shift ? '~' : '`';
        if (key == Keys.OemPipe) return shift ? '|' : '\\';
        return '\0';
    }

    /// <summary>发送聊��?命令��?:1 台湾 TFrmMain.SendSay @3123：特殊命令本地处理，其余 CM_SAY 回显��?/summary>
    private void SendSay(string str)
    {
        if (string.IsNullOrEmpty(str)) return;
        if (str == "/check debug screen")
        {
            _checkBadMap = !_checkBadMap;
            AddSysMsg(_checkBadMap ? "On" : "Off"); // 台湾 DScreen.AddSysMsg
            return;
        }
        if (str == "/check speedhack")
        {
            _checkSpeedHack = !_checkSpeedHack;
            AddSysMsg(_checkSpeedHack ? "speedhack On" : "speedhack Off");
            return;
        }
        if (str == "@password")
        {
            _chatPw = !_chatPw;             // 台湾 ClMain.pas@3139-3141 / @5278-5279：当场切 EdChat.PasswordChar
            _chat.SetPassword(_chatPw);     // 输入框开着也立刻生效（台湾改的是正在显示的那个控件）
            return;
        }
        // 台湾 @3144-3145：CM_SAY 发包（正��?EncodeString），显示格式由服务端广播决定��?
        //   TCreature.Say   ��?UserName + ': ' + saystr            （ObjBase.pas@2311-2314，普通发言）
        //   '!'  玩家吼叫   ��?'(!)' + UserName + ':' + saystr[2..] （ObjBase.pas@11701-11732 CryCry(RM_CRY)）
        //   '!!' 组队       ��?UserName + ': ' + saystr[3..]        （GroupMsg）
        //   '!~' 行会       ��?UserName + ':' + saystr[3..]         （TGuild.GuildMsg）
        // **本地不回显**：上屏与头顶气泡全部由服务端广播驱动（名字 + ': ' + 正文），
        // 服务端 SendRefMsg 会把这条广播也发回给说话者自己。
        // 【编码】玩家正文按 GBK(936) 上行，不再简转繁 + cp950：服务端是 C# Mir200，
        // 字符串按 Latin-1 保字节、DB 与数据文件是 GBK，名字(GBK) 与正文必须同编码拼在一条消息里；
        // 按 Big5 发时「哒」这类简体字在 cp950 里没有码位，直接被编成 '?'，回显就是问号串。
        if (str[0] == '@')
        {
            // 【@ 命令是两套编码拼出来的】服务端 TUserHuman.Say 的 @ 分支把整串按空格切成
            // cmd / param1..5，cmd 去比 DoCommand 里的命令常量、参数再去匹配运行期数据，
            // 两边**字节来源不同**：
            //   · 命令名 = M2Server.exe 编译期字面量 → cp950(Big5)
            //     实例：exe 内 "拒絕密語" Big5 命中 3 处 / GBK 0 处；"允許密語" 2/0；
            //           "結盟" 10/0；"製造武器" 1/0 → 常量确为 Big5 字节
            //   · 参数   = Envir\*.txt 运行期读入 → GBK(936)
            //     实例：StdItems.txt 是 GBK（"命运之书" = c3fcd4cb…），exe 里查不到 "回城卷"
            // 所以整串统一按一种编码发，必有一半失效：
            //   全 cp950 → @拒絕密語 能匹配，@make 回城捲 匹配不到 GBK 物品名
            //   全 GBK   → @make 回城卷 能匹配，@拒绝密语 匹配不到 cp950 常量
            // 正解：按第一个空格切开，命令名与参数各自编码再拼回。空格 0x20 不在 GBK/Big5
            // 双字节的尾字节范围内，所以服务端按空格切分不会被劈坏。
            string s0 = str.Substring(1);
            int sp = s0.IndexOf(' ');
            string cmd0 = sp < 0 ? s0 : s0.Substring(0, sp);
            string rest0 = sp < 0 ? "" : s0.Substring(sp);   // 含前导空格
            bool cmdAscii = true;
            for (int ci = 0; ci < cmd0.Length; ci++)
                if (cmd0[ci] > 0x7F) { cmdAscii = false; break; }
            byte[] cmdB = cmdAscii
                ? System.Text.Encoding.ASCII.GetBytes(cmd0)
                : Ansi.TwRaw.GetBytes(Ansi.ToTraditional(cmd0));
            byte[] restB = Ansi.GetBytes(rest0);
            byte[] atBody = new byte[1 + cmdB.Length + restB.Length];
            atBody[0] = (byte)'@';
            Array.Copy(cmdB, 0, atBody, 1, cmdB.Length);
            Array.Copy(restB, 0, atBody, 1 + cmdB.Length, restB.Length);
            _net?.SendClientMessageBodyRaw(MsgId.CM_SAY, 0, 0, 0, 0, atBody);
        }
        else if (str[0] == '/')
        {
            // 私聊：名字要按 DB 的 GBK 发（服务端拿名字查人），正文同样走 GBK 通道，
            // 见下面普通发言的说明。原先把正文转繁体再按 cp950 编，简化字在 Big5 里没有码位
            // （「哒」这类直接变 '?'），回显就是问号串。
            _net?.SendClientMessageBody(MsgId.CM_SAY, 0, 0, 0, 0, str);
        }
        else
        {
            // 【玩家正文按 GBK 发，不转繁体】服务端是 C# Mir200：字符串按 Latin-1 保质保字节，
            // CM_SAY 正文原样回传广播（UsrEngn\UserEngine.Message.cs + EDCode.DecodeString/EncodeString），
            // 数据/DB 里是 GBK(936)。所以「名字(GBK) + ': ' + 正文」要保持同一种编码，整条才能解对。
            // 若按台湾原版 cp950 发，简体字（「哒」「这」等 Big5 无码位）会被编成 '?'；即便能编，
            // 一条消息里名字 GBK、正文 Big5 混着，客户端按段解码也没法两全。
            // 只有回到「台湾 Delphi 服务端 + Big5 数据」时才需要 SendClientMessageBodyTw + ToTraditional。
            _net?.SendClientMessageBody(MsgId.CM_SAY, 0, 0, 0, 0, str);
        }
        if (str[0] == '@')
        {
            // 台湾 @3144-3145 对所有非 / 命令都只��?CM_SAY，@ 命令的反馈同样由服务��?SysMsg 承担��?
            // TCreature.SysMsg@2316-2323 三档 ��?mode=1 RM_SYSMESSAGE2 = MakeWord(219,255)：字��?219 = RGB(0,90,0) 深绿 + 白底��?
            // mode=0 RM_SYSMESSAGE = MakeWord(255,56)：白��?+ 56 号底 RGB(220,0,0) 红；mode=2 RM_SYSMSG_BLUE = MakeWord(255,252)：白��?+ 252 号纯蓝底��?
            // 本地原先在这里补一��?"[GM] ��?已发��? 提示，服务端 SysMsg 一到就变成两条，按台湾原版去掉��?            Log($"[Chat] GM 命令已发��?\"{str}\"（台��?@3144-3145 仅发 CM_SAY，反馈由服务��?SM_SYSMESSAGE 上屏��?);
        }
        else if (str[0] != '/')
        {
            // 台湾 ClMain.pas@3144-3145 SendSay ��?`SendClientMessage(CM_SAY, ...)`��?
            // **本地不回显自己这��?*：上屏、头顶气泡全部由服务端广播驱��?—��?
            //   服务��?ObjBase.pas@11723-11724 `UserEngine.CryCry(RM_CRY, PEnvir, CX, CY, 50, '(!)'+UserName+':'+str)`
            //   ��? 吼叫）与 @11733 `inherited Say(saystr)`（普通发言）各自只发一次，
            //   SendRefMsg 把这条广播也发回给说话者自己��?
            // 本地此前为了兜「服务端不回包」多做了一次回显，而服务端确实会回��?
            // 于是同一��?`!` 在聊天板上被画成两份。这里按台湾原版删掉本地回显��?
            Diag($"[Chat] 发出自己发言 \"{str}\"（台@3144-3145 仅发 CM_SAY，等服务端广播上屏）");
        }
        if (str[0] == '/')
        {
            AddChatBoardString(str, 0xB4B4B4, 0xFFFFFF); // 台湾 @3146-3147：GetRGB(180) + clWhite
            // 台湾 @3148：GetValidStr3(Copy(str,2,...), WhisperName, [' ']) —��?记住私聊对象��?
            // 之后单独��?'/' 会自动预��?"/名字 "
            string body = str.Substring(1);
            int sp = body.IndexOf(' ');
            string name = sp > 0 ? body.Substring(0, sp) : body;
            if (name.Length > 0 && name != _whisperName)
            {
                _whisperName = name;
                Diag($"[Chat] WhisperName = \"{_whisperName}\"（下次按 / 预填）");
            }
        }
        // 台湾 @3151-3154：一次性密码标记消费后恢复明文显示
        if (_boOneTimePassword)
        {
            _boOneTimePassword = false;
            _chatPw = false;
        }
    }

    /// <summary>系统消息（台��?TDrawScreen.AddSysMsg @139-143��?0 条上限）</summary>
    private void AddSysMsg(string msg)
    {
        if (_sysMsg.Count >= 10) { _sysMsg.RemoveAt(0); _sysMsgT.RemoveAt(0); }
        _sysMsg.Add(msg);
        _sysMsgT.Add(_totalMs);
    }

    /// <summary>聊天板加行（台湾 TDrawScreen.AddChatBoardString @145-193：BOXWIDTH=374 按像素换行��?00 条、自动滚动）</summary>
    private void AddChatBoardString(string str, int fcolor, int bcolor)
    {
        // 台湾 DrawScrn.pas @150 `BOXWIDTH = 374`，@155-174 逐字累加 temp��?
        //   每加一个字就用 `Canvas.TextWidth(temp)` 判宽（@165），一��?aline > BOXWIDTH 就把
        //   「含当前字」的整行 temp 入列（@167-168），剩余从下一个字起（@169 Copy(str, i+1, Len-i)），
        //   并以一个前导空格续行（@191 `AddChatBoardString(' ' + str, ...)`）��?
        // UTF-16 下一个汉字就是一��?char，等价于台湾 @157-161 的双字节整字吞入��?
        const float BoxWidth = 374f;
        string rest = str;
        while (rest.Length > 0)
        {
            var sb = new System.Text.StringBuilder();
            int i = 0;
            while (i < rest.Length)
            {
                sb.Append(rest[i]);
                i++;
                // 断行条件是「严格大于」（台湾 @166 `if aline > BOXWIDTH`）；
                // _gdi 未就绪时按中��?12px 保守估算，宁可早断也不溢出框宽��?
                float w = _gdi != null ? _gdi.MeasureWidth(sb.ToString()) : sb.Length * 12f;
                if (w > BoxWidth) break;
            }
            _chatStrs.Add(sb.ToString());
            _chatFg.Add(fcolor);
            _chatBg.Add(bcolor);
            // 台湾 DrawScrn.pas @182-188 的滚动判��?*每加一行就执行一��?*��?
            //   @182-185 `if ChatStrs.Count > 200 then begin Delete(0); if Count-ChatBoardTop < VIEWCHATLINE then Dec(ChatBoardTop) end`
            //   @186-187 `else if (Count-ChatBoardTop) > VIEWCHATLINE then Inc(ChatBoardTop)`
            // 台湾折行后是 @191 `AddChatBoardString(' ' + str, ...)` **递归**加下一行，递归层各自再走一遍，
            // 因此一次调用产��?N ��?��?ChatBoardTop 前进 N 行。此前本地把判断放在折行循环**��?*��?
            // 一次调用只前进 1 行，多行长文本（蓝底白字公告、系统消息）就永远差着一截，
            // 表现为聊天框内容停在上面、到不了最底��?
            if (_chatStrs.Count > 200)
            {
                _chatStrs.RemoveAt(0); _chatFg.RemoveAt(0); _chatBg.RemoveAt(0);
                if (_chatStrs.Count - _chatBoardTop < 9) { if (_chatBoardTop > 0) _chatBoardTop--; }
            }
            else if (_chatStrs.Count - _chatBoardTop > 9) _chatBoardTop++;
            if (i >= rest.Length) break;
            rest = " " + rest.Substring(i);
        }
        Diag($"[Chat] count={_chatStrs.Count} top={_chatBoardTop} last=\"{(_chatStrs.Count > 0 ? _chatStrs[_chatStrs.Count - 1] : "")}\"");
    }

    protected override void UnloadContent()
    {
        _ui?.DisposeMemoOverlay();          // 行会公告/封号用的真 TextBox（WinForms 子窗口）
        _chat.Dispose();                    // 聊天输入框用的真 TEdit
        _tiles?.Dispose();
        _smTiles?.Dispose();
        _snd?.Dispose();
        base.UnloadContent();
    }
}
