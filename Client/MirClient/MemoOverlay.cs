using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MirClient
{
    /// <summary>
    /// 行会「编辑公告 / 编辑封号」用的真 Windows 多行文本框（对应台湾 FState.pas 的 VCL TMemo）。
    ///
    /// 线程与挂载见 <see cref="OverlayThread"/>：一条独立 STA 线程跑消息泵（躲开 SDL 的 PeekMessage），
    /// 窗体 SetParent 成游戏窗口的 WS_CHILD 子窗口（移动/最小化自动跟随、按客户区裁剪），
    /// AttachThreadInput 合并输入队列（否则跨线程拿不到键盘焦点）。
    ///
    /// 外观照台湾 dfm（@641-646）：clBlack 底 / clWhite 字 / 10pt / bsSingle / WordWrap。
    /// 换来点击定位、拖选、Shift+方向键选区、Ctrl+A/C/V/X、Home/End/PageUp/Down、双击选词、
    /// 滚轮、输入法候选窗跟随光标。
    ///
    /// 建不起来时 <see cref="Available"/> 为 false，调用方回退到原自绘 Memo。
    /// </summary>
    internal sealed class MemoOverlay
    {
        private const int EM_LINESCROLL = 0x00B6;   // 多行 EDIT 按行滚动（不依赖滚动条是否显示）
        private const int SC_MOVE = 0xF010;
        private const int WM_SYSCOMMAND = 0x0112;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_MOVING = 0x0216;
        private const int HTCAPTION = 2;

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
                                                int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        /// <summary>承载 Memo 的无边框窗体：锁死「系统菜单拖动」，任何情况下都不移动</summary>
        private sealed class MemoHostForm : Form
        {
            protected override void WndProc(ref Message m)
            {
                // 拖动一共有三条入口，全部堵掉：系统菜单移动、点在标题栏（无边框窗整个客户区都算）、
                // 以及已经进入移动循环后的 WM_MOVING。少一条，按住编辑框拖一下整窗就跟着跑。
                if (m.Msg == WM_SYSCOMMAND && (m.WParam.ToInt32() & 0xFFF0) == SC_MOVE) return;
                if (m.Msg == WM_NCLBUTTONDOWN && m.WParam.ToInt32() == HTCAPTION) return;
                if (m.Msg == WM_MOVING) return;
                base.WndProc(ref m);
            }
        }

        private Form _form;                    // 只在 UI 线程创建/使用
        private TextBox _box;
        private bool _visible;
        private int _lastX = int.MinValue, _lastY, _lastW, _lastH;   // 上一次同步过的位置，避免每帧 Invoke

        /// <summary>overlay 是否可用（线程与 Form 都建好了）。false 时调用方必须回退自绘。</summary>
        public bool Available => _form != null;

        /// <summary>首次使用时在共享 overlay 线程上建窗体；失败返回 false（下次调用可再试）</summary>
        public bool Ensure()
        {
            if (_form != null) return true;
            if (!OverlayThread.Ensure()) return false;

            // Invoke 是同步的：返回时 lambda 已经执行完，不需要再等超时（等超时会在 Invoke 失败时白卡几秒）
            OverlayThread.Run(() =>
            {
                try
                {
                    var form = new MemoHostForm
                    {
                        FormBorderStyle = FormBorderStyle.None,
                        AutoScaleMode = AutoScaleMode.None,        // 否则按字体把 Location/Size 放大（125% DPI 偏 1.25 倍）
                        ShowInTaskbar = false,
                        StartPosition = FormStartPosition.Manual,
                        ControlBox = false,
                        MinimizeBox = false,
                        MaximizeBox = false,
                        BackColor = Color.Black,
                        Text = "",
                    };
                    var box = new TextBox
                    {
                        Multiline = true,
                        AcceptsReturn = true,
                        WordWrap = true,
                        ScrollBars = ScrollBars.None,            // 台湾 TMemo 不显示滚动条
                        BorderStyle = BorderStyle.None,          // 去掉 FixedSingle 的白边，与背板黑底完全融合
                        BackColor = Color.Black,                 // clBlack
                        ForeColor = Color.White,                 // clWhite
                        Font = new Font("宋体", 9.75f, FontStyle.Regular),
                        MaxLength = 0,
                        TabStop = true,
                        ShortcutsEnabled = true,
                        AutoSize = false,                        // 多行框高度按传入值，不被字体行高改写
                    };
                    // ScrollBars=None 时 .NET 不处理滚轮，自己发 EM_LINESCROLL（多行 EDIT 内部仍有滚动位置）
                    box.MouseWheel += (s, e) =>
                    {
                        int lines = -Math.Sign(e.Delta) * 3;
                        SendMessage(box.Handle, EM_LINESCROLL, IntPtr.Zero, new IntPtr(lines));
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

        /// <summary>
        /// 摆到游戏客户区 (<paramref name="x"/>, <paramref name="y"/>)，尺寸 <paramref name="w"/>×<paramref name="h"/>，
        /// 填初始文本并抢焦点。已挂成子窗口，坐标就是客户区像素，窗口移动/最小化时自动跟随。
        /// </summary>
        public void Show(int x, int y, int w, int h, string text)
        {
            if (!Ensure() || _form == null) return;

            // WinForms 的 TextBox 只认 "\r\n" 作为换行：只塞 '\r' 会被 EDIT 当成没有分隔，
            // 整段挤成一行。所以送进控件前统一展开成 CRLF，取回时再压回 '\r'（对齐 TMemo.Lines）。
            var to = (text ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
            Apply(x, y, w, h);
            OverlayThread.Run(() =>
            {
                if (_form == null) return;
                _box.Text = to;
                _box.SelectionStart = 0;                 // 台湾 Memo.Lines.Assign 后 SelStart=0
                _box.SelectionLength = 0;
                OverlayThread.SetVisible(_form.Handle, true);
                OverlayThread.Focus(_box.Handle);        // TMemo 拿焦点
                _visible = true;
            });
            _lastX = x; _lastY = y; _lastW = w; _lastH = h;
        }

        /// <summary>
        /// 只同步位置/尺寸（游戏内那个编辑窗口被拖动时每帧调一次）。
        /// 坐标没变就直接返回，不跨线程 Invoke，避免每帧一次阻塞。
        /// </summary>
        public void SetBounds(int x, int y, int w, int h)
        {
            if (_form == null || !_visible) return;
            if (x == _lastX && y == _lastY && w == _lastW && h == _lastH) return;
            Apply(x, y, w, h);
            _lastX = x; _lastY = y; _lastW = w; _lastH = h;
        }

        /// <summary>全部走 Win32 的 SetWindowPos：不走 WinForms 的 Location/Size（会经非客户区与 DPI 换算）</summary>
        private void Apply(int x, int y, int w, int h)
        {
            OverlayThread.Run(() =>
            {
                if (_form == null) return;
                if (!_reparented) { OverlayThread.Reparent(_form); _reparented = true; }   // 只挂一次：反复 SetParent 会重置 EDIT 选区
                SetWindowPos(_form.Handle, IntPtr.Zero, x, y, w, h, SWP_NOZORDER | SWP_NOACTIVATE);
                SetWindowPos(_box.Handle, IntPtr.Zero, 0, 0, Math.Max(1, w), h,
                             SWP_NOZORDER | SWP_NOACTIVATE);
            });
        }

        private bool _reparented;

        /// <summary>取当前文本（换行统一成 '\r'，与台湾 Memo.Lines 一致）</summary>
        public string GetText()
        {
            if (_form == null || _box == null) return "";
            string t = "";
            OverlayThread.Run(() => t = _box.Text);
            return t.Replace("\r\n", "\r").Replace("\n", "\r");
        }

        /// <summary>隐藏并把焦点还给游戏窗口</summary>
        public void Hide()
        {
            if (_form == null) return;
            OverlayThread.Run(() =>
            {
                OverlayThread.SetVisible(_form.Handle, false);
                OverlayThread.FocusHost();
                _visible = false;
            });
            _lastX = int.MinValue;
        }

        /// <summary>释放窗体（线程由 OverlayThread 持有，进程级存活，这里只销毁自己的窗口）</summary>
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
            _lastX = int.MinValue;
        }
    }
}
