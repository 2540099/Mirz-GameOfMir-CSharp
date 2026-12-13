using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MirClient
{
    /// <summary>
    /// 所有 WinForms 覆盖控件的共用宿主线程。
    ///
    /// 为什么必须单独一条线程：客户端是 MonoGame DesktopGL，主线程由 SDL 驱动，
    /// <c>SDL_PumpEvents</c> 内部是 <c>PeekMessage(NULL, 0, 0, PM_REMOVE)</c>，把**本线程**的消息队列
    /// 整个取空喂给 SDL 的窗口过程。任何和 SDL 同线程的 WinForms 控件都会点不进、打不了字、IME 不亮。
    ///
    /// 为什么两个控件要共用**同一条**线程：为了拿到键盘焦点，必须用
    /// <c>AttachThreadInput(uiThread, hostThread, TRUE)</c> 把 UI 线程和游戏线程的输入队列合并。
    /// 若 memo 和 chat 各开一条线程，就有两条线程同时挂到同一个宿主线程，焦点归属会在两者间打架。
    /// 一条线程、一个消息泵、多个子窗体，attach 只做一次，最稳。
    /// </summary>
    internal static class OverlayThread
    {
        private const int GWL_STYLE = -16;
        private const int WS_CHILD = 0x40000000;
        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int SW_HIDE = 0;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        [DllImport("user32.dll")]
        private static extern IntPtr SetFocus(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        private static extern IntPtr GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
        private static extern IntPtr SetWindowLong32(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr SetActiveWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        private static Thread _thread;
        private static Form _pump;                     // 消息泵用的隐形窗体，只在 UI 线程访问
        private static readonly ManualResetEventSlim _ready = new ManualResetEventSlim(false);
        private static bool _failed;
        private static bool _attached;
        private static IntPtr _host;
        private static uint _hostThreadId;

        /// <summary>游戏主窗口（SDL 窗口）句柄。Window.Handle 在 DesktopGL 下是 SDL_Window*，不能用。</summary>
        public static IntPtr Host => _host;

        /// <summary>确保宿主线程已起来；拿不到窗口句柄或建失败返回 false（下次可再试）</summary>
        public static bool Ensure()
        {
            if (_pump != null) return true;
            if (_failed) return false;

            try
            {
                IntPtr host = Process.GetCurrentProcess().MainWindowHandle;
                if (host == IntPtr.Zero) return false;
                _host = host;

                _thread = new Thread(Pump, 1 << 20);
                _thread.SetApartmentState(ApartmentState.STA);
                _thread.IsBackground = true;
                _thread.Name = "MirOverlayThread";
                _thread.Start();

                if (!_ready.Wait(3000) || _pump == null)
                {
                    _failed = true;
                    return false;
                }
                return true;
            }
            catch
            {
                _failed = true;
                return false;
            }
        }

        private static void Pump()
        {
            try
            {
                // 只建句柄、绝不 Show：Show() 即使坐标在屏幕外也会激活窗口，
                // 把 SDL 窗口的前台激活抢走 → SDL 收不到 WM_KEYDOWN，Keyboard.GetState() 里
                // 按键全是抬起态（表现为快捷键 Z 失灵、要按的键都不响应）。
                var pump = new Form
                {
                    FormBorderStyle = FormBorderStyle.None,
                    ShowInTaskbar = false,
                };
                pump.CreateControl();                  // 创建 HWND，不显示、不激活
                IntPtr ph = pump.Handle;               // 强制建句柄：Invoke 必须有 HWND，否则会抛异常被下面吞掉
                _pump = pump;

                _hostThreadId = GetWindowThreadProcessId(_host, out _);
                uint ui = GetCurrentThreadId();
                if (_hostThreadId != 0 && ui != _hostThreadId)
                {
                    AttachThreadInput(ui, _hostThreadId, true);
                    _attached = true;
                }

                _ready.Set();
                Application.Run(new ApplicationContext());   // 只有消息循环，没有可见窗体
            }
            catch
            {
                _ready.Set();
            }
        }

        /// <summary>
        /// 把窗体挂成游戏窗口的 WS_CHILD 子窗口（在 UI 线程调用）。
        /// SetParent 不改变消息路由线程，子窗口消息仍进本线程的泵。
        /// </summary>
        public static void Reparent(Form f)
        {
            if (f == null || _host == IntPtr.Zero) return;
            SetParent(f.Handle, _host);

            long s = GetLong(f.Handle, GWL_STYLE).ToInt64();
            s &= ~(long)WS_POPUP;
            s |= WS_CHILD;
            SetLong(f.Handle, GWL_STYLE, new IntPtr(s));
        }

        /// <summary>把动作丢到 UI 线程执行（线程未起来时静默忽略，不让异常冒到游戏循环）</summary>
        public static void Run(Action a)
        {
            Form p = _pump;
            if (p == null || a == null) return;
            try
            {
                if (!p.IsHandleCreated) return;
                if (!p.InvokeRequired) { a(); return; }   // 已在 UI 线程，直接跑
                p.Invoke(a);
            }
            catch { }
        }

        /// <summary>把键盘焦点交给某个覆盖控件（输入队列已合并，这里才生效）</summary>
        public static void Focus(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero) SetFocus(hwnd);
        }

        /// <summary>游戏窗口当前是否是前台窗口（SDL 只有前台时才收键盘）</summary>
        public static bool IsHostForeground()
        {
            if (_host == IntPtr.Zero) return false;
            return GetForegroundWindow() == _host;
        }

        /// <summary>
        /// 把键盘焦点交还游戏窗口。三条一起做才会让 SDL 真正恢复：SDL 用
        /// WM_SETFOCUS/WM_ACTIVATE 维护「窗口是否在前台」的内部标志，缺任何一条它都当自己失焦，
        /// 之后 Keyboard.GetState() 恒为空（表现就是 Z、快捷键全不响应）。
        /// </summary>
        public static void FocusHost()
        {
            if (_host == IntPtr.Zero) return;
            SetActiveWindow(_host);
            SetFocus(_host);
            SetForegroundWindow(_host);
        }

        /// <summary>显示/隐藏：绕开 Form 对 TopLevel 的假设，直接走 ShowWindow</summary>
        public static void SetVisible(IntPtr handle, bool visible)
            => ShowWindow(handle, visible ? 5 : SW_HIDE);

        private static IntPtr GetLong(IntPtr h, int idx)
            => IntPtr.Size == 8 ? GetWindowLongPtr64(h, idx) : GetWindowLong32(h, idx);

        private static IntPtr SetLong(IntPtr h, int idx, IntPtr v)
            => IntPtr.Size == 8 ? SetWindowLongPtr64(h, idx, v) : SetWindowLong32(h, idx, v);
    }
}
