using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace MirClient;

/// <summary>
/// 启动确认窗口 —— 1:1 复刻台湾 ConfirmDlg.dfm 的 TFrmConfirmDlg。
///
/// 台湾源码：
///   mir2.dpr @146-149  Application.Title := 'legend of mir 2'; CreateForm(TFrmConfirmDlg, FrmConfirmDlg)
///   mir2.dpr @159      if not FrmConfirmDlg.ExecuteDlg(strlist) then TerminateNow := TRUE
///   mir2.dpr @185      FrmMain.InitializeClient        ← 真正的素材加载在**弹窗之后**
///   ConfirmDlg.pas @32-41  Button1.Caption := MsgYesIagree; Button2.Caption := MsgNoImnot;
///                          Memo1.Lines.Assign(strlist); ShowModal; mrYes → TRUE
///
/// DFM 实测值（ConfirmDlg.dfm 二进制解析）：
///   Caption = 'Legend of mir 2'、BorderStyle = bsDialog、Position = poScreenCenter
///   ClientWidth = 423、ClientHeight = 286、Color = clBtnFace、PixelsPerInch = 96
///   Font: Charset = CHINESEBIG5_CHARSET、Height = -11(-0xF5)、Name = 'MS Sans Serif'
///   Panel1: Left 0 / Top 252 / Width 423 / Height 34 / Align alBottom / BevelOuter bvNone
///   Memo1 : Align alClient / ReadOnly / ScrollBars ssVertical → (0,0,423,252)
///   Button1: Left 72 / Top 6 / Width 113 / Height 25（Panel 内，绝对 y = 258）、Default、ModalResult mrYes
///   Button2: 同尺寸，Left 为对称位（DFM 尾部被截断，按对称推为 238）
///
/// 这里用原生 Win32 控件（不用 WinForms），这样 TFM/exe 路径不变，外观也和 Delphi 的 bsDialog 一致。
/// </summary>
public sealed class StartupDlg
{
    // ---- DFM 尺寸 ----
    public const int ClientW = 423;
    public const int ClientH = 286;
    private const int MemoW = 423, MemoH = 220;
    private const int BtnW = 113, BtnH = 25, BtnY = 258;
    private const int Btn1X = 72;
    private const int Btn2X = 238;

    // ---- 分辨率组合框（本地新增，台湾无此项）----
    private const int CbX = 72, CbY = 222, CbW = 160, CbH = 120;   // CbH 含下拉展开部分
    private const int LbX = 12, LbY = 224, LbW = 56, LbH = 16;

    private const int IDYES = 1001;
    private const int IDNO = 1002;
    private const int IDRES = 1003;

    // ---- 组合框 / STATIC 消息与样式 ----
    private const uint WS_OVERLAPPED = 0, CBS_DROPDOWNLIST = 0x0003, SS_LEFT = 0;
    private const int CB_ADDSTRING = 0x0143, CB_GETCURSEL = 0x0147, CB_SETCURSEL = 0x014E;
    private const int CBN_SELCHANGE = 1;
    /// <summary>组合框选项：与「跟随系统」互斥的固定档位。</summary>
    private static readonly (int W, int H)[] ResOptions =
    {
        (800, 600), (1024, 768), (1152, 864), (1280, 960), (1440, 900),
    };
    private static readonly string[] ResLabels =
    {
        "800 x 600", "1024 x 768", "1152 x 864", "1280 x 960", "1440 x 900", "跟随系统（最大）",
    };

    private const int WM_APP = 0x8000;
    private const int WM_APP_LOG = WM_APP + 1;
    private const int WM_APP_READY = WM_APP + 2;
    private const int WM_APP_DONE = WM_APP + 3;

    private const uint WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_BORDER = 0x00800000;
    private const uint WS_VSCROLL = 0x00200000, WS_CAPTION = 0x00C00000, WS_SYSMENU = 0x00080000;
    private const uint WS_POPUP = 0x80000000, WS_TABSTOP = 0x00010000;
    private const uint DS_MODALFRAME = 0x00000080;
    private const uint ES_MULTILINE = 0x0004, ES_AUTOVSCROLL = 0x0040, ES_READONLY = 0x0800;
    private const uint BS_PUSHBUTTON = 0x00000000;
    private const int WM_CREATE = 0x0001, WM_COMMAND = 0x0111, WM_SETFONT = 0x0030;
    private const int WM_CLOSE = 0x0010, WM_DESTROY = 0x0002, WM_PAINT = 0x000F;
    private const int EM_SETSEL = 0x00B1, EM_REPLACESEL = 0x00C2;
    private const int BN_CLICKED = 0;
    private const int GB2312_CHARSET = 134;
    private const int SW_SHOW = 5;
    private const int SM_CXSCREEN = 0, SM_CYSCREEN = 1;

    private static StartupDlg _instance;    // WndProc 是静态的，需要实例引用

    private IntPtr _hWnd, _hMemo, _hBtn1, _hBtn2, _hFont;
    private IntPtr _hCombo, _hLblRes;
    private WndProcDelegate _wndProc;
    private bool _runLoop;
    private bool _ready;

    private readonly Queue<string> _logQueue = new();
    private readonly object _lock = new();

    public bool Agreed { get; private set; }
    public bool Closed { get; private set; }

    /// <summary>组合框选中索引（0 基；最后一项 = 跟随系统）。默认 0 = 800x600。</summary>
    public int ChosenIndex { get; private set; }
    /// <summary>最终采用的客户区尺寸（选「跟随系统」时已换算成显示器工作区）。</summary>
    public int ChosenW { get; private set; } = 800;
    public int ChosenH { get; private set; } = 600;
    public GdiFontData ReadyData { get; private set; }
    public string Caption { get; set; } = "Legend of mir 2";
    public string BtnYesText { get; set; } = "我同意";
    public string BtnNoText { get; set; } = "我不同意";

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct WNDCLASS
    {
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance, hIcon, hCursor, hbrBackground;
        public IntPtr lpszMenuName, lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int left, top, right, bottom; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowExW(uint exStyle, string cls, string name, uint style,
        int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr GetDlgItem(IntPtr h, int id);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageW(IntPtr h, int msg, IntPtr w, string l);
    [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int idx);
    [DllImport("user32.dll")] private static extern bool GetMessageW(out MSG m, IntPtr h, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll")] private static extern IntPtr DispatchMessageW(ref MSG m);
    [DllImport("user32.dll")] private static extern bool AdjustWindowRectEx(ref RECT r, uint style, bool menu, uint ex);
    [DllImport("user32.dll")] private static extern uint GetSysColor(int idx);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("kernel32.dll")] private static extern IntPtr GetModuleHandleW(string name);
    [DllImport("kernel32.dll")] private static extern int GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(int a, int b, bool attach);
    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFontW(int h, int w, int esc, int ori, uint weight, uint italic,
        uint underline, uint strike, uint charset, uint outp, uint clip, uint quality, uint pitch, string face);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr h);

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd; public uint message; public IntPtr wParam, lParam;
        public uint time; public int ptX, ptY;
    }

    /// <summary>创建窗口（尚未显示）</summary>
    public void Create()
    {
        _instance = this;
        _wndProc = StaticWndProc;

        // 不自建窗口类（RegisterClass* 在 .NET 进程里返回 ERROR_INVALID_PARAMETER），
        // 直接用系统已注册的对话框类 #32770，创建后再用 SetWindowLongPtr 挂上自己的 WndProc。
        uint style = WS_POPUP | WS_CAPTION | WS_SYSMENU | DS_MODALFRAME;
        RECT rc = new() { left = 0, top = 0, right = ClientW, bottom = ClientH };
        AdjustWindowRectEx(ref rc, style, false, 0);
        int ww = rc.right - rc.left, wh = rc.bottom - rc.top;
        int px = (GetSystemMetrics(SM_CXSCREEN) - ww) / 2;    // Position = poScreenCenter
        int py = (GetSystemMetrics(SM_CYSCREEN) - wh) / 2;

        _hWnd = CreateWindowExW(0, "#32770", Caption, style, px, py, ww, wh,
            IntPtr.Zero, IntPtr.Zero, GetModuleHandleW(null), IntPtr.Zero);
        if (_hWnd == IntPtr.Zero)
            throw new InvalidOperationException($"CreateWindowExW 失败 err={Marshal.GetLastWin32Error()}");

        // 挂 WndProc（GWLP_WNDPROC = -4）
        SetWindowLongPtrW(_hWnd, -4, Marshal.GetFunctionPointerForDelegate(_wndProc));

        // Font.Height = -11、Charset = CHINESEBIG5_CHARSET、Name = 'MS Sans Serif'
        _hFont = CreateFontW(-11, 0, 0, 0, 400, 0, 0, 0, GB2312_CHARSET,
            0, 0, 0, 0, "MS Sans Serif");
        SendMessageW(_hWnd, WM_SETFONT, _hFont, (IntPtr)1);

        // Memo1: Align alClient、ReadOnly、ssVertical
        uint ms = WS_CHILD | WS_VISIBLE | WS_BORDER | WS_VSCROLL | ES_MULTILINE | ES_AUTOVSCROLL | ES_READONLY;
        _hMemo = CreateWindowExW(0, "EDIT", "", ms, 0, 0, MemoW, MemoH,
            _hWnd, (IntPtr)1000, GetModuleHandleW(null), IntPtr.Zero);
        SendMessageW(_hMemo, WM_SETFONT, _hFont, (IntPtr)1);

        // Panel1（bvNone，与窗体同色）→ 不需要真实控件
        // Button1 / Button2
        uint bs = WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON;
        _hBtn1 = CreateWindowExW(0, "BUTTON", BtnYesText, bs, Btn1X, BtnY, BtnW, BtnH,
            _hWnd, (IntPtr)IDYES, GetModuleHandleW(null), IntPtr.Zero);
        _hBtn2 = CreateWindowExW(0, "BUTTON", BtnNoText, bs, Btn2X, BtnY, BtnW, BtnH,
            _hWnd, (IntPtr)IDNO, GetModuleHandleW(null), IntPtr.Zero);
        SendMessageW(_hBtn1, WM_SETFONT, _hFont, (IntPtr)1);
        SendMessageW(_hBtn2, WM_SETFONT, _hFont, (IntPtr)1);

        // ---- 分辨率选择（本地新增）----
        // 台湾客户端固定 800x600：PlayScn.pas 的 SCREENWIDTH / MAPSURFACEHEIGHT 都是常量，
        // 角色锚点 390/176 也由它推出，所以「多分辨率」属于新增功能，不是对齐项。
        _hLblRes = CreateWindowExW(0, "STATIC", "分辨率", WS_CHILD | WS_VISIBLE | SS_LEFT,
            LbX, LbY, LbW, LbH, _hWnd, IntPtr.Zero, GetModuleHandleW(null), IntPtr.Zero);
        SendMessageW(_hLblRes, WM_SETFONT, _hFont, (IntPtr)1);

        _hCombo = CreateWindowExW(0, "COMBOBOX", "",
            WS_CHILD | WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | CBS_DROPDOWNLIST,
            CbX, CbY, CbW, CbH, _hWnd, (IntPtr)IDRES, GetModuleHandleW(null), IntPtr.Zero);
        foreach (string s in ResLabels)
            SendMessageTextW(_hCombo, CB_ADDSTRING, IntPtr.Zero, s);
        SendMessageW(_hCombo, CB_SETCURSEL, IntPtr.Zero, IntPtr.Zero);
        SendMessageW(_hCombo, WM_SETFONT, _hFont, (IntPtr)1);
        ApplyResolution(0);   // 默认 800x600

        EnableWindow(_hBtn1, false);   // 字形图集就绪前不允许"同意"
    }

    /// <summary>
    /// 把组合框索引换算成客户区尺寸。
    /// 前 N 项是固定档位；最后一项「跟随系统」取显示器**工作区**（SPI_GETWORKAREA），
    /// 不能用 SM_CXSCREEN/SM_CYSCREEN——那是整个屏幕、含任务栏，窗口会被任务栏压住。
    /// </summary>
    private void ApplyResolution(int idx)
    {
        if (idx < 0) idx = 0;
        ChosenIndex = idx;
        if (idx < ResOptions.Length)
        {
            ChosenW = ResOptions[idx].W;
            ChosenH = ResOptions[idx].H;
            return;
        }
        // 跟随系统：工作区减去标题栏(Delphi bsSizeable 约 30)与边框，留 60 余量
        RECT wa = default;
        if (SystemParametersInfoW(0x0030 /*SPI_GETWORKAREA*/, 0, ref wa, 0))
        {
            ChosenW = Math.Max(800, wa.right - wa.left);
            ChosenH = Math.Max(600, wa.bottom - wa.top - 60);
        }
        else
        {
            ChosenW = Math.Max(800, GetSystemMetrics(SM_CXSCREEN));
            ChosenH = Math.Max(600, GetSystemMetrics(SM_CYSCREEN) - 60);
        }
    }

    // user32 的导出名就是 SendMessageW，本地方法起别名必须用 EntryPoint 指回去，
    // 否则 DllImport 会把方法名当成导出名去找，运行时抛 EntryPointNotFoundException。
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessageTextW(IntPtr h, uint msg, IntPtr w, string l);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfoW(uint act, uint p1, ref RECT p2, uint p3);

    [DllImport("user32.dll")] private static extern bool EnableWindow(IntPtr h, bool enable);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr RegisterClassW(ref WNDCLASS wc);
    [DllImport("user32.dll")] private static extern IntPtr LoadCursorW(IntPtr hInst, IntPtr name);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtrW(IntPtr h, int idx, IntPtr val);
    [DllImport("user32.dll")] private static extern bool PeekMessageW(out MSG m, IntPtr h, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool InvalidateRect(IntPtr h, IntPtr rect, bool erase);

    public void Show()
    {
        ShowWindow(_hWnd, SW_SHOW);
        UpdateWindow(_hWnd);
        // 抢前台，否则居中弹出可能被主窗口挡住
        int pid;
        int tid = GetWindowThreadProcessId(_hWnd, out pid);
        AttachThreadInput(GetCurrentThreadId(), tid, true);
        SetForegroundWindow(_hWnd);
        AttachThreadInput(GetCurrentThreadId(), tid, false);
    }

    /// <summary>线程安全地追加一行日志到 Memo</summary>
    public void PostLog(string line)
    {
        lock (_lock) { _logQueue.Enqueue(line); }
        PostMessageW(_hWnd, WM_APP_LOG, IntPtr.Zero, IntPtr.Zero);
    }

    /// <summary>线程安全地通知「图集已就绪」</summary>
    public void PostReady(GdiFontData data)
    {
        ReadyData = data;
        PostMessageW(_hWnd, WM_APP_READY, IntPtr.Zero, IntPtr.Zero);
    }

    /// <summary>阻塞跑消息循环，直到窗口关闭</summary>
    public void RunMessageLoop()
    {
        _runLoop = true;
        MSG m;
        while (_runLoop && GetMessageW(out m, IntPtr.Zero, 0, 0))
        {
            TranslateMessage(ref m);
            DispatchMessageW(ref m);
        }
    }

    public void Close()
    {
        if (_hWnd != IntPtr.Zero && !Closed) DestroyWindow(_hWnd);
    }

    private void AppendToMemo(string text)
    {
        SendMessageW(_hMemo, EM_SETSEL, (IntPtr)(-1), (IntPtr)(-1));
        SendMessageW(_hMemo, EM_REPLACESEL, IntPtr.Zero, text);
    }

    private static IntPtr StaticWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        => _instance == null ? IntPtr.Zero : _instance.WndProc(hWnd, msg, wParam, lParam);

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WM_COMMAND:
                {
                    int id = (int)wParam & 0xFFFF;
                    int notify = ((int)(long)wParam >> 16) & 0xFFFF;
                    if (id == IDRES)
                    {
                        if (notify == CBN_SELCHANGE)
                        {
                            int sel = (int)SendMessageW(_hCombo, CB_GETCURSEL, IntPtr.Zero, IntPtr.Zero);
                            ApplyResolution(sel);
                        }
                        break;
                    }
                    if (id == IDYES)
                    {
                        Agreed = true;
                        Closed = true;
                        _runLoop = false;
                        DestroyWindow(hWnd);
                        return IntPtr.Zero;
                    }
                    if (id == IDNO)
                    {
                        Agreed = false;
                        Closed = true;
                        _runLoop = false;
                        DestroyWindow(hWnd);
                        return IntPtr.Zero;
                    }
                    break;
                }
            case WM_CLOSE:
                Agreed = false;
                Closed = true;
                _runLoop = false;
                DestroyWindow(hWnd);
                return IntPtr.Zero;

            case WM_APP_LOG:
                {
                    string[] lines;
                    lock (_lock)
                    {
                        lines = new string[_logQueue.Count];
                        _logQueue.CopyTo(lines, 0);
                        _logQueue.Clear();
                    }
                    foreach (string l in lines) AppendToMemo(l + "\r\n");
                    return IntPtr.Zero;
                }
            case WM_APP_READY:
                {
                    if (_ready) return IntPtr.Zero;
                    _ready = true;
                    if (ReadyData != null)
                        AppendToMemo("\r\n" + ReadyData.Diagnostics + "\r\n");
                    EnableWindow(_hBtn1, true);
                    EnableWindow(_hBtn2, true);
                    InvalidateRect(_hWnd, IntPtr.Zero, false);
                    return IntPtr.Zero;
                }
            case WM_DESTROY:
                _runLoop = false;
                Closed = true;
                if (_hFont != IntPtr.Zero) { DeleteObject(_hFont); _hFont = IntPtr.Zero; }
                return IntPtr.Zero;
        }
        return DefWindowProcW(hWnd, msg, wParam, lParam);
    }
}
