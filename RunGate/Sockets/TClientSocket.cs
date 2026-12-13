using System;
using System.Net;

namespace RunGate.Sockets
{
    /// <summary>
    /// ScktComp.TClientSocket 的等价物（ctNonBlocking）。
    ///
    /// 【事实】Delphi 的 TClientSocket 在 ctNonBlocking 下：
    ///   Active := TRUE  -> socket + WSAAsyncSelect(FD_CONNECT|FD_READ|FD_WRITE|FD_CLOSE) + connect
    ///   FD_CONNECT      -> 检查 SO_ERROR，成功则 OnConnect，失败则 OnError(etConnect)
    ///   FD_READ         -> OnRead
    ///   FD_CLOSE        -> OnDisconnect
    /// </summary>
    public class TClientSocket
    {
        private const int WM_CLIENT = 0x0400 + 1;

        private readonly SocketWindow _wnd = new SocketWindow();
        private bool _active;
        private bool _disconnectNotified;

        /// <summary>连接端口。</summary>
        public int Port;

        /// <summary>连接地址（原程序直接赋 CbAddrs 的显示文本）。</summary>
        public string Address = "";

        /// <summary>TClientSocket.Socket（永远非 nil，与原组件一致）。</summary>
        public readonly TCustomWinSocket Socket = new TCustomWinSocket();

        public event Action<TCustomWinSocket> OnConnect;
        public event Action<TCustomWinSocket> OnDisconnect;
        public event Action<TCustomWinSocket> OnRead;
        public SocketErrorDelegate OnError;

        public TClientSocket()
        {
            _wnd.Handler = WndProc;
            Socket.ErrorHandler = DoError;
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

        /// <summary>
        /// 打开连接。
        /// 【推断】ScktComp 在 connect 之前先 WSAAsyncSelect，connect 返回
        /// WSAEWOULDBLOCK / WSAEINPROGRESS / WSAEALREADY 都属正常，等待 FD_CONNECT。
        /// </summary>
        private void Open()
        {
            if (_active) return;

            Socket.CloseQuiet();
            Socket.Connected = false;
            _disconnectNotified = false;

            IntPtr s = WinSock.socket(WinSock.AF_INET, WinSock.SOCK_STREAM, WinSock.IPPROTO_TCP);
            if (s == WinSock.INVALID_SOCKET)
            {
                DoErrorWithCode(WinSock.WSAGetLastError(), TErrorEvent.etConnect);
                return;
            }
            Socket.Attach(s);

            _wnd.EnsureCreated();
            WinSock.WSAAsyncSelect(s, _wnd.Handle, WM_CLIENT,
                WinSock.FD_CONNECT | WinSock.FD_READ | WinSock.FD_WRITE | WinSock.FD_CLOSE);

            if (!WinSock.TryResolve(Address, out IPAddress ip))
            {
                // 【待确认】Delphi 在 GetHostByName 失败时走 DoError(etConnect, WSAHOST_NOT_FOUND)
                DoErrorWithCode(WinSock.WSAHOST_NOT_FOUND, TErrorEvent.etConnect);
                return;
            }

            byte[] sa = WinSock.MakeSockAddr(ip, Port);
            int r = WinSock.connect(s, sa, sa.Length);
            if (r == WinSock.SOCKET_ERROR)
            {
                int e = WinSock.WSAGetLastError();
                if (e != WinSock.WSAEWOULDBLOCK && e != WinSock.WSAEINPROGRESS && e != WinSock.WSAEALREADY)
                {
                    DoErrorWithCode(e, TErrorEvent.etConnect);
                    return;
                }
            }

            _active = true;
        }

        /// <summary>
        /// TClientSocket.Close。
        /// 【推断】ScktComp 的 Close 在连接存在时先置 Connected := FALSE 并触发 OnDisconnect，
        /// 再 closesocket；本程序依赖这一点做服务器断开后的清理。
        /// </summary>
        public void Close()
        {
            bool was = Socket.Connected;
            _active = false;
            Socket.CloseQuiet();
            if (was)
            {
                Socket.Connected = false;
                NotifyDisconnect();
            }
        }

        private void NotifyDisconnect()
        {
            if (_disconnectNotified) return;
            _disconnectNotified = true;
            OnDisconnect?.Invoke(Socket);
        }

        private void DoError(TCustomWinSocket sender, TErrorEvent errorEvent, ref int errorCode)
        {
            if (OnError != null)
            {
                OnError(sender, errorEvent, ref errorCode);
            }
            if (errorCode != 0)
            {
                _active = false;
                sender.CloseQuiet();
            }
        }

        private void DoErrorWithCode(int code, TErrorEvent errorEvent)
        {
            if (OnError != null)
            {
                OnError(Socket, errorEvent, ref code);
            }
            if (code != 0)
            {
                _active = false;
                Socket.CloseQuiet();
            }
        }

        // ------------------------------------------------------------------
        private void WndProc(int msg, int wParam, int lParam)
        {
            if (msg != WM_CLIENT) return;

            int ev = lParam & 0xFFFF;
            int err = (lParam >> 16) & 0xFFFF;

            switch (ev)
            {
                case WinSock.FD_CONNECT:
                    if (err == 0)
                    {
                        int soErr = 0;
                        int soLen = 4;
                        WinSock.getsockopt(Socket.FHandle, WinSock.SOL_SOCKET, WinSock.SO_ERROR, ref soErr, ref soLen);
                        if (soErr == 0)
                        {
                            Socket.Connected = true;
                            OnConnect?.Invoke(Socket);
                        }
                        else
                        {
                            Socket.Connected = false;
                            DoErrorWithCode(soErr, TErrorEvent.etConnect);
                        }
                    }
                    else
                    {
                        Socket.Connected = false;
                        DoErrorWithCode(err, TErrorEvent.etConnect);
                    }
                    break;

                case WinSock.FD_READ:
                    if (Socket.Connected)
                    {
                        OnRead?.Invoke(Socket);
                    }
                    break;

                case WinSock.FD_WRITE:
                    break;

                case WinSock.FD_CLOSE:
                    _active = false;
                    Socket.Connected = false;
                    NotifyDisconnect();
                    Socket.CloseQuiet();
                    break;
            }
        }
    }
}
