using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MirClient
{
    /// <summary>
    /// 聊天输入框用的真 Windows 单行文本框（对应台湾 PlayScn 的 VCL <c>EdChat</c>）。
    ///
    /// 外观照台湾（@PlayScn 253-266）：Left=208 / Top=SCREENHEIGHT-19 / Width=387 / Height=12，
    /// clSilver 底、bsNone 无边框、黑字、MaxLength=70、<c>PasswordChar='*'</c>（@password 切换）。
    /// 12px 对系统文本框太矮（汉字会被裁），这里给到 16px 并把顶边上移 4px，底边仍在原来那条线上。
    ///
    /// 回车/ESC 不在这里处理成业务：只置标志位，由游戏线程每帧 <see cref="TakeEnter"/> /
    /// <see cref="TakeEsc"/> 取走，再走原来的 SendSay / 关闭逻辑，避免跨线程碰游戏状态。
    /// </summary>
    internal sealed class ChatOverlay
    {
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
                                                int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private const int EM_SETSEL = 0x00B1;
        private const int EM_SCROLLCARET = 0x00B7;

        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        private Form _form;                    // 只在 UI 线程创建/使用
        private TextBox _box;

        /// <summary>诊断输出钩子（Game1 启动时指向 Diag，便于在日志里看焦点/尺寸实况）</summary>
        public static Action<string> Log;
        private volatile string _text = "";
        private volatile bool _pw;
        private volatile bool _visible;
        private int _enter, _esc, _lost;        // Interlocked 标志位

        /// <summary>控件是否建好（false 时调用方回退自绘 EdChat）</summary>
        public bool Available => _form != null;

        /// <summary>当前是否显示中</summary>
        public bool Visible => _visible;

        /// <summary>当前文本（由 UI 线程 TextChanged 写、游戏线程读）</summary>
        public string Text => _text ?? "";

        public bool TakeEnter() => Interlocked.Exchange(ref _enter, 0) == 1;
        public bool TakeEsc() => Interlocked.Exchange(ref _esc, 0) == 1;

        /// <summary>
        /// 文本框是否已失去焦点（用户点了游戏画面等）。真控件没焦点时键盘消息又会回到 SDL，
        /// 而游戏线程的按键分支因为 <c>_chatOpen</c> 不会处理这些键 —— 会卡成「看起来开着、打不出字」。
        /// 所以一旦失焦就按取消处理，避免卡死。
        /// </summary>
        public bool TakeLostFocus() => Interlocked.Exchange(ref _lost, 0) == 1;

        /// <summary>在共享 overlay 线程上建窗体；失败返回 false（下次调用可再试）</summary>
        public bool Ensure()
        {
            if (_form != null) return true;
            if (!OverlayThread.Ensure()) return false;

            // Invoke 是同步的：返回时 lambda 已经执行完，不需要再等超时（等超时会在 Invoke 失败时白卡几秒）
            OverlayThread.Run(() =>
            {
                try
                {
                    var form = new Form
                    {
                        FormBorderStyle = FormBorderStyle.None,
                        AutoScaleMode = AutoScaleMode.None,
                        ShowInTaskbar = false,
                        StartPosition = FormStartPosition.Manual,
                        ControlBox = false,
                        MinimizeBox = false,
                        MaximizeBox = false,
                        BackColor = Color.FromArgb(0xC0, 0xC0, 0xC0),   // clSilver
                        Text = "",
                    };
                    var box = new TextBox
                    {
                        Multiline = false,
                        AcceptsReturn = false,
                        BorderStyle = BorderStyle.None,                 // bsNone
                        BackColor = Color.FromArgb(0xC0, 0xC0, 0xC0),   // clSilver
                        ForeColor = Color.Black,
                        Font = new Font("宋体", 9f, FontStyle.Regular),
                        MaxLength = 70,                                 // 台湾 EdChat.MaxLength = 70
                        TabStop = true,
                        ShortcutsEnabled = true,
                        AutoSize = false,
                        Dock = DockStyle.Fill,                          // 尺寸跟随宿主窗体，不再单独 SetWindowPos 子窗口
                    };
                    box.TextChanged += (s, e) => _text = box.Text;       // UI 线程写，游戏线程读
                    box.LostFocus += (s, e) =>
                    {
                        // 失焦前记下光标位置，抢回焦点时再摆回去（否则 EDIT 复位到 0）
                        try { _caretSave = box.SelectionStart; } catch { }
                        _hasFocus = false;
                        _blurByUser = true;      // 用户点到别处了：此后不再自动续焦（要求「点别处就失焦」）
                        if (_visible) Interlocked.Exchange(ref _lost, 1);
                    };
                    box.GotFocus += (s, e) => _hasFocus = true;
                    box.KeyDown += (s, e) =>
                    {
                        if (e.KeyCode == Keys.Enter)
                        {
                            Interlocked.Exchange(ref _enter, 1);
                            e.SuppressKeyPress = true;                  // 单行框回车默认会响一声，这里吞掉
                        }
                        else if (e.KeyCode == Keys.Escape)
                        {
                            Interlocked.Exchange(ref _esc, 1);
                            e.SuppressKeyPress = true;
                        }
                    };

                    form.Controls.Add(box);
                    // 只建句柄，不 Show：Show() 会激活窗口抢走 SDL 的前台激活（快捷键/键盘全失灵）
                    form.CreateControl();
                    box.CreateControl();
                    OverlayThread.Reparent(form);

                    _box = box;
                    _form = form;
                }
                catch
                {
                    _form = null;
                }
            });

            return _form != null;
        }

        /// <summary>摆位并显示，预填文本、光标置末尾、抢焦点</summary>
        public void Show(int x, int y, int w, int h, string text, bool password)
        {
            if (!Ensure() || _form == null) return;
            string to = text ?? "";
            _pw = password;
            Apply(x, y, w, h);
            OverlayThread.Run(() =>
            {
                if (_form == null) return;
                _box.PasswordChar = password ? '*' : '\0';              // @password 掩码
                _box.Text = to;
                OverlayThread.SetVisible(_form.Handle, true);
                // WinForms 自己的「活动控件」也要指到这个框：只做 Win32 SetFocus 时 WinForms 不知道谁是活动控件，
                // 光标的创建/闪烁跟着它走，于是出现「能打字但看不到光标」。
                try { _form.ActiveControl = _box; _box.Focus(); } catch { }
                OverlayThread.Focus(_box.Handle);
                // 光标必须「抢到焦点之后」再摆：EDIT 控件收到 WM_SETFOCUS 时会把光标复位到它记住的位置
                // （新建控件是 0），先设 SelStart 再抢焦点就会被这一下打回第一个字，表现为「光标总在最前」。
                _box.SelectionStart = _box.TextLength;                  // 台湾 SelStart := Length
                _box.SelectionLength = 0;
                SendMessage(_box.Handle, EM_SETSEL, (IntPtr)_box.TextLength, (IntPtr)_box.TextLength);
                SendMessage(_box.Handle, EM_SCROLLCARET, IntPtr.Zero, IntPtr.Zero);
                SetImeOpen(_box.Handle, true);                          // 台湾 SetImeMode(EdChat.Handle, LocalLanguage)
                _visible = true;
                _blurByUser = false;
                _text = to;
                try
                {
                    Log?.Invoke($"[Chat] 框高={_form.Height} 框内高={_box.Height} 推荐高={_box.PreferredHeight} 字高={_box.Font.Height} 焦点={GetFocus() == _box.Handle}");
                }
                catch { }
            });
            Interlocked.Exchange(ref _enter, 0);
            Interlocked.Exchange(ref _esc, 0);
            Interlocked.Exchange(ref _lost, 0);
        }

        /// <summary>窗口/分辨率变化时同步位置（坐标没变就不跨线程）</summary>
        public void SetBounds(int x, int y, int w, int h)
        {
            if (_form == null || !_visible) return;
            if (x == _lastX && y == _lastY && w == _lastW && h == _lastH) return;
            Apply(x, y, w, h);
            _lastX = x; _lastY = y; _lastW = w; _lastH = h;
        }

        private int _lastX = int.MinValue, _lastY, _lastW, _lastH;

        private void Apply(int x, int y, int w, int h)
        {
            OverlayThread.Run(() =>
            {
                if (_form == null) return;
                if (!_reparented) { OverlayThread.Reparent(_form); _reparented = true; }
                // 只动宿主窗体：子文本框 Dock=Fill 由 WinForms 自己跟着改，
                // 反复对子窗口 SetWindowPos/SetParent 会打断 EDIT 控件内部状态（光标位置跟着乱跳）
                SetWindowPos(_form.Handle, IntPtr.Zero, x, y, w, h, SWP_NOZORDER | SWP_NOACTIVATE);
            });
        }

        private bool _reparented;

        /// <summary>隐藏并把焦点还给游戏窗口</summary>
        public void Hide()
        {
            if (_form == null) return;
            OverlayThread.Run(() =>
            {
                if (_box != null) SetImeOpen(_box.Handle, false);       // 台湾 EdChatKeyPress: SetImeMode(..., imClose)
                OverlayThread.SetVisible(_form.Handle, false);
                OverlayThread.FocusHost();
                _visible = false;
            });
            Interlocked.Exchange(ref _enter, 0);
            Interlocked.Exchange(ref _esc, 0);
            Interlocked.Exchange(ref _lost, 0);
            _lastX = int.MinValue;
        }

        /// <summary>@password 当场切换掩码（台湾改的是正在显示的 EdChat.PasswordChar）</summary>
        public void SetPassword(bool password)
        {
            _pw = password;
            if (_form == null || !_visible) return;
            OverlayThread.Run(() =>
            {
                if (_box != null) _box.PasswordChar = password ? '*' : '\0';
            });
        }

        /// <summary>
        /// 把焦点抢回文本框。台湾的 EdChat 是挂在 DXDraw 同一个 Form 上的子控件，鼠标点游戏画面
        /// 不会改变焦点，所以「点画面继续打字」是原生行为；这里对应的做法是失焦后立刻抢回。
        /// </summary>
        public void Refocus()
        {
            if (_form == null || !_visible) return;
            OverlayThread.Run(() =>
            {
                if (_box == null || !_visible) return;
                _blurByUser = false;
                OverlayThread.Focus(_box.Handle);
                // 重新抢回焦点时把光标摆回失焦前的位置：EDIT 控件收到 WM_SETFOCUS 会把它记着的位置
                // 复位（新建控件是 0），不复位就出现「点了下画面，光标回到第一个字」。
                int care = _caretSave >= 0 ? Math.Min(_caretSave, _box.TextLength) : _box.TextLength;
                _box.SelectionStart = care;
                _box.SelectionLength = 0;
                SendMessage(_box.Handle, EM_SETSEL, (IntPtr)care, (IntPtr)care);
                SendMessage(_box.Handle, EM_SCROLLCARET, IntPtr.Zero, IntPtr.Zero);
            });
            Interlocked.Exchange(ref _lost, 0);
        }

        /// <summary>
        /// 点击输入框区域时把焦点交回文本框（对应的做法：鼠标点在框上 → 框拿到焦点、光标落在点击处）。
        /// </summary>
        public void FocusBack()
        {
            if (_form == null || !_visible) return;
            OverlayThread.Run(() =>
            {
                if (_box == null || !_visible) return;
                _blurByUser = false;
                OverlayThread.Focus(_box.Handle);
                if (_caretSave < 0) return;                  // 首开时 Show 已把光标摆到末尾，这里不覆盖
                int care = Math.Min(_caretSave, _box.TextLength);
                _box.SelectionStart = care;
                _box.SelectionLength = 0;
                SendMessage(_box.Handle, EM_SETSEL, (IntPtr)care, (IntPtr)care);
            });
            Interlocked.Exchange(ref _lost, 0);
        }

        /// <summary>文本框当前是否真有键盘焦点（游戏线程可读的快照）</summary>
        public bool HasFocus => _hasFocus;

        private volatile bool _hasFocus;
        private volatile bool _blurByUser;   // 用户点到别处导致的失焦：别再自动抢回

        private int _caretSave = -1;    // 只在 UI 线程读写

        [DllImport("user32.dll")]
        private static extern IntPtr GetFocus();

        /// <summary>
        /// 周期性续焦（游戏线程每 ~0.6s 调一次）。真正的焦点可能被游戏窗口在点击时抢走、
        /// 而 WinForms 的 SetFocus 又可能被系统拒绝，表现出来就是「能打字但看不见光标」
        /// 「光标偶尔回到第一个字」。这里用 GetFocus 实测，真丢了才补一次，补完把光标摆回原位；
        /// 已有焦点时什么都不做 —— 反复 SetFocus 本身就会把 EDIT 的光标复位。
        /// </summary>
        public void KeepFocus()
        {
            if (_form == null || !_visible) return;
            if (_blurByUser) return;                        // 用户主动点到别处了，别抢回来
            if (!OverlayThread.IsHostForeground()) return;   // 切到别的程序了，别抢
            OverlayThread.Run(() =>
            {
                if (_box == null || !_visible) return;
                if (GetFocus() == _box.Handle) return;       // 焦点还在，别打扰
                try { Log?.Invoke("[Chat] 焦点不在文本框，补一次"); } catch { }
                OverlayThread.Focus(_box.Handle);
                int care = _caretSave >= 0 ? Math.Min(_caretSave, _box.TextLength) : _box.TextLength;
                _box.SelectionStart = care;
                _box.SelectionLength = 0;
                SendMessage(_box.Handle, EM_SETSEL, (IntPtr)care, (IntPtr)care);
                SendMessage(_box.Handle, EM_SCROLLCARET, IntPtr.Zero, IntPtr.Zero);
            });
        }

        // 台湾 SetImeMode(handle, imClose / LocalLanguage)：关窗时关输入法，打开时打开，
        // 否则关了聊天框之后输入法还停在游戏窗口上，点一下画面就弹出候选窗。
        [DllImport("imm32.dll")] private static extern IntPtr ImmGetContext(IntPtr hWnd);
        [DllImport("imm32.dll")] private static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hIMC);
        [DllImport("imm32.dll")] private static extern bool ImmSetOpenStatus(IntPtr hIMC, bool fOpen);

        private static void SetImeOpen(IntPtr hwnd, bool open)
        {
            if (hwnd == IntPtr.Zero) return;
            IntPtr imc = ImmGetContext(hwnd);
            if (imc == IntPtr.Zero) return;
            try { ImmSetOpenStatus(imc, open); }
            finally { ImmReleaseContext(hwnd, imc); }
        }

        public void Dispose()
        {
            if (_form == null) return;
            Form f = _form;
            OverlayThread.Run(() =>
            {
                OverlayThread.SetVisible(f.Handle, false);
                f.Close();
            });
            _form = null;
            _box = null;
            _visible = false;
            _text = "";
        }
    }
}
