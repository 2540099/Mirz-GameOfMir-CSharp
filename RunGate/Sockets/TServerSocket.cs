using System;
using System.Collections.Generic;
using System.Net;

namespace RunGate.Sockets
{
    /// <summary>TServerSocket.Socket（ScktComp.TServerWinSocket）的最小等价物。</summary>
    public class TServerWinSocket
    {
        private readonly Func<int> _count;

        internal TServerWinSocket(Func<int> count)
        {
            _count = count;
        }

        public int ActiveConnections => _count();
    }

    /// <summary>
    /// ScktComp.TServerSocket 的等价物（stNonBlocking）。
    ///
    /// 【事实】Delphi 的 TServerSocket 在 stNonBlocking 下：
    ///   Active := TRUE  -> socket/bind/listen + WSAAsyncSelect(FD_ACCEPT)
    ///   FD_ACCEPT       -> accept 循环直到 WSAEWOULDBLOCK，每接入一个连接触发一次 OnClientConnect
    ///   FD_READ         -> OnClientRead
    ///   FD_CLOSE        -> OnClientDisconnect（触发时句柄仍然有效，之后才 closesocket）
    /// 这些行为在本类中逐条保持。
    /// </summary>
    public class TServerSocket
    {
        private const int WM_SERVER = 0x0400 + 1;   // 监听 socket 的通知
        private const int WM_CLIENT = 0x0400 + 2;   // 已接入连接的通知

        private readonly SocketWindow _wnd = new SocketWindow();
        private readonly Dictionary<IntPtr, TCustomWinSocket> _byHandle = new Dictionary<IntPtr, TCustomWinSocket>();
        private readonly List<TCustomWinSocket> _clients = new List<TCustomWinSocket>();

        private TCustomWinSocket _listen;
        private bool _active;

        /// <summary>bind 使用的端口；Open 成功后为实际绑定端口（getsockname 回读）。</summary>
        public int Port;

        /// <summary>TServerSocket.Socket（永远非 nil，与原组件一致）。</summary>
        public readonly TServerWinSocket Socket;

        public event Action<TCustomWinSocket> OnClientConnect;
        public event Action<TCustomWinSocket> OnClientDisconnect;
        public event Action<TCustomWinSocket> OnClientRead;
        public event SocketErrorDelegate OnClientError;

        public TServerSocket()
        {
            Socket = new TServerWinSocket(() => _clients.Count);
            _wnd.Handler = WndProc;
        }

        public bool Active
        {
            get => _active;
            set
            {
                if (value != _active)
                {
                    if (value) Open();
                    else Close();
                }
            }
        }

        // ------------------------------------------------------------------
        private void Open()
        {
            if (_active) return;

            IntPtr s = WinSock.socket(WinSock.AF_INET, WinSock.SOCK_STREAM, WinSock.IPPROTO_TCP);
            if (s == WinSock.INVALID_SOCKET)
            {
                int e = WinSock.WSAGetLastError();
                ErrorProxy(new TCustomWinSocket(), TErrorEvent.etAccept, ref e);
                return;
            }

            var listen = new TCustomWinSocket();
            listen.Attach(s);
            listen.ErrorHandler = ErrorProxy;

            byte[] sa = WinSock.MakeSockAddr(IPAddress.Any, Port);

            if (WinSock.bind(s, sa, sa.Length) == WinSock.SOCKET_ERROR)
            {
                int e = WinSock.WSAGetLastError();
                listen.CloseQuiet();
                ErrorProxy(listen, TErrorEvent.etAccept, ref e);
                return;
            }

            _wnd.EnsureCreated();

            if (WinSock.WSAAsyncSelect(s, _wnd.Handle, WM_SERVER, WinSock.FD_ACCEPT | WinSock.FD_CLOSE) == WinSock.SOCKET_ERROR)
            {
                int e = WinSock.WSAGetLastError();
                listen.CloseQuiet();
                ErrorProxy(listen, TErrorEvent.etAccept, ref e);
                return;
            }

            // 【推断】ScktComp 的 TServerWinSocket.Listen 使用 backlog = 5。
            if (WinSock.listen(s, 5) == WinSock.SOCKET_ERROR)
            {
                int e = WinSock.WSAGetLastError();
                listen.CloseQuiet();
                ErrorProxy(listen, TErrorEvent.etAccept, ref e);
                return;
            }

            Port = WinSock.GetBoundPort(s, Port);
            listen.Connected = true;
            _listen = listen;
            _active = true;

            // 原程序曾把 SO_REUSEADDR 的调用注释掉（BCmain2.pas:320-321），
            // 说明本程序不设置该选项；这里保持一致。
        }

        /// <summary>
        /// TServerSocket.Close：关闭监听 socket，并关闭所有已接入连接。
        /// 【推断】此处静默关闭已接入连接，不触发 OnClientDisconnect——
        /// 原程序在 FormCloseQuery 里本来就逐个手动 Close 了 UserInfos[i].Socket。
        /// </summary>
        public void Close()
        {
            _active = false;

            if (_listen != null)
            {
                _listen.CloseQuiet();
                _listen = null;
            }

            TCustomWinSocket[] copy = _clients.ToArray();
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i].FCloseNotified = true;
                copy[i].CloseQuiet();
            }

            _clients.Clear();
            _byHandle.Clear();
        }

        // ------------------------------------------------------------------
        private void WndProc(int msg, int wParam, int lParam)
        {
            int ev = lParam & 0xFFFF;
            int err = (lParam >> 16) & 0xFFFF;

            if (msg == WM_SERVER)
            {
                HandleListenEvent(ev, err);
            }
            else if (msg == WM_CLIENT)
            {
                IntPtr h = new IntPtr(wParam);
                if (_byHandle.TryGetValue(h, out TCustomWinSocket c))
                {
                    HandleClientEvent(c, ev, err);
                }
            }
        }

        private void HandleListenEvent(int ev, int err)
        {
            if (_listen == null) return;

            if (err != 0)
            {
                ErrorProxy(_listen, TErrorEvent.etAccept, ref err);
                return;
            }

            if (ev == WinSock.FD_ACCEPT)
            {
                while (true)
                {
                    IntPtr s = WinSock.accept(_listen.FHandle, IntPtr.Zero, IntPtr.Zero);
                    if (s == WinSock.INVALID_SOCKET) break;

                    var c = new TCustomWinSocket();
                    c.Attach(s);
                    c.FMapKey = s;
                    c.Connected = true;
                    c.RemoteAddress = WinSock.GetPeerName(s);
                    c.ErrorHandler = ErrorProxy;
                    c.ClosedHandler = RemoveClient;

                    WinSock.WSAAsyncSelect(s, _wnd.Handle, WM_CLIENT,
                        WinSock.FD_READ | WinSock.FD_WRITE | WinSock.FD_CLOSE);

                    _clients.Add(c);
                    _byHandle[s] = c;

                    OnClientConnect?.Invoke(c);
                }
            }
            else if (ev == WinSock.FD_CLOSE)
            {
                // 监听 socket 自身关闭，无需处理。
            }
        }

        private void HandleClientEvent(TCustomWinSocket c, int ev, int err)
        {
            // 对齐 VCL ScktComp：FD_CLOSE 无论 lParam 高位是否带错误码
            // （正常 FIN / RST / 10053 abort），都先派发 OnClientDisconnect 做业务槽位回收；
            // 错误码不再前置拦截断开流程，否则强杀/中止连接会被误并入 OnError，跳过 Disconnect 清理导致残留。
            if (ev == WinSock.FD_CLOSE)
            {
                if (c.FCloseNotified) return;
                c.FCloseNotified = true;
                // 与 VCL 相同：先派发 OnClientDisconnect（此时 SocketHandle 仍有效），再关闭。
                OnClientDisconnect?.Invoke(c);
                RemoveClient(c);
                c.CloseQuiet();
                return;
            }

            if (err != 0)
            {
                ErrorProxy(c, TErrorEvent.etGeneral, ref err);
                return;
            }

            switch (ev)
            {
                case WinSock.FD_READ:
                    OnClientRead?.Invoke(c);
                    break;

                case WinSock.FD_WRITE:
                    // 本程序不使用 OnClientWrite
                    break;
            }
        }

        private void RemoveClient(TCustomWinSocket c)
        {
            _clients.Remove(c);
            if (c.FMapKey != WinSock.INVALID_SOCKET)
            {
                _byHandle.Remove(c.FMapKey);
            }
        }

        private void ErrorProxy(TCustomWinSocket sender, TErrorEvent ev, ref int code)
        {
            if (OnClientError != null)
            {
                OnClientError(sender, ev, ref code);
            }
            if (code != 0)
            {
                sender.CloseQuiet();
                RemoveClient(sender);
            }
        }
    }
}
