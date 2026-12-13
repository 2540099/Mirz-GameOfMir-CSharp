using System;
using System.Buffers.Binary;
using System.Net;
using System.Runtime.InteropServices;

namespace RunGate.Sockets
{
    /// <summary>
    /// winsock 的 P/Invoke 封装。
    ///
    /// 【事实】Delphi 的 ScktComp（TServerSocket / TClientSocket 非阻塞模式）就是
    /// socket + bind/listen/accept/connect + WSAAsyncSelect 的组合，所有事件都在
    /// 创建窗口的线程（本程序即 UI 线程）上派发。这里直接调用同样的 API，
    /// 因此线程模型、事件顺序与原件一致，不需要任何锁。
    /// </summary>
    internal static class WinSock
    {
        public const int AF_INET = 2;
        public const int SOCK_STREAM = 1;
        public const int IPPROTO_TCP = 6;

        public const int SOL_SOCKET = 0xFFFF;
        public const int SO_ERROR = 0x1007;
        public const int FIONREAD = 0x4004667F;   // _IOR('f', 127, u_long)

        public const int SOCKET_ERROR = -1;
        public static readonly IntPtr INVALID_SOCKET = new IntPtr(-1);

        public const int FD_READ = 0x01;
        public const int FD_WRITE = 0x02;
        public const int FD_OOB = 0x04;
        public const int FD_ACCEPT = 0x08;
        public const int FD_CONNECT = 0x10;
        public const int FD_CLOSE = 0x20;

        public const int WSAEWOULDBLOCK = 10035;
        public const int WSAEINPROGRESS = 10036;
        public const int WSAEALREADY = 10037;
        public const int WSAENOBUFS = 10055;
        public const int WSAECONNABORTED = 10053;
        public const int WSAECONNRESET = 10054;
        public const int WSAENOTCONN = 10057;
        public const int WSAHOST_NOT_FOUND = 11001;

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int WSAStartup(ushort wVersionRequested, IntPtr lpWSAData);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int WSACleanup();

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern IntPtr socket(int af, int type, int protocol);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int bind(IntPtr s, byte[] name, int namelen);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int listen(IntPtr s, int backlog);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern IntPtr accept(IntPtr s, IntPtr addr, IntPtr addrlen);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int connect(IntPtr s, byte[] name, int namelen);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int send(IntPtr s, byte[] buf, int len, int flags);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int recv(IntPtr s, byte[] buf, int len, int flags);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int ioctlsocket(IntPtr s, int cmd, ref uint argp);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int closesocket(IntPtr s);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int WSAGetLastError();

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int WSAAsyncSelect(IntPtr s, IntPtr hWnd, uint wMsg, int lEvent);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int getsockname(IntPtr s, byte[] name, ref int namelen);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int getpeername(IntPtr s, byte[] name, ref int namelen);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int getsockopt(IntPtr s, int level, int optname, ref int optval, ref int optlen);

        [DllImport("ws2_32.dll", SetLastError = false)]
        public static extern int setsockopt(IntPtr s, int level, int optname, ref int optval, int optlen);

        public static void Startup()
        {
            IntPtr data = Marshal.AllocHGlobal(512);
            try
            {
                WSAStartup(0x0202, data);
            }
            finally
            {
                Marshal.FreeHGlobal(data);
            }
        }

        public static void Cleanup()
        {
            WSACleanup();
        }

        /// <summary>构造 16 字节的 sockaddr_in。</summary>
        public static byte[] MakeSockAddr(IPAddress ip, int port)
        {
            byte[] sa = new byte[16];
            BinaryPrimitives.WriteUInt16LittleEndian(sa.AsSpan(0), AF_INET);
            BinaryPrimitives.WriteUInt16BigEndian(sa.AsSpan(2), unchecked((ushort)port));
            ip.TryWriteBytes(sa.AsSpan(4), out _);
            return sa;
        }

        public static int GetBoundPort(IntPtr s, int fallback)
        {
            byte[] sa = new byte[16];
            int len = 16;
            if (getsockname(s, sa, ref len) == 0 && len >= 8)
                return BinaryPrimitives.ReadUInt16BigEndian(sa.AsSpan(2));
            return fallback;
        }

        public static string GetPeerName(IntPtr s)
        {
            byte[] sa = new byte[16];
            int len = 16;
            if (getpeername(s, sa, ref len) == 0 && len >= 8)
                return new IPAddress(sa.AsSpan(4, 4)).ToString();
            return "";
        }

        /// <summary>
        /// TClientSocket.Address 的解析。
        ///
        /// 【事实】原程序把 CbAddrs 的显示文本直接赋给 Address：
        ///     Address := cbAddrs.Items[ServerIndex];
        /// 而 CbAddrs 的项目文本是 "地址 (序号)"（FormCreate 中 Add(s1 + ' (' + n + ')')）。
        ///
        /// 【推断】Delphi ScktComp 把整个字符串交给 winsock 解析，带 " (0)" 后缀时理论上会解析失败；
        /// 为了让移植版能实际连上服务器，这里做兼容：先按整串解析，失败再取首个空格前的地址部分，
        /// 最后才按主机名走 DNS。除此之外的语义（空串 => "localhost"）与原件一致。
        /// </summary>
        public static bool TryResolve(string address, out IPAddress ip)
        {
            ip = null;
            string a = (address ?? "").Trim();
            if (a == "") a = "localhost";

            if (IPAddress.TryParse(a, out ip)) return true;

            int sp = a.IndexOf(' ');
            if (sp > 0)
            {
                string head = a.Substring(0, sp).Trim();
                if (head != "")
                {
                    if (IPAddress.TryParse(head, out ip)) return true;
                    try
                    {
                        IPAddress[] addrs = Dns.GetHostAddresses(head);
                        if (addrs.Length > 0) { ip = addrs[0]; return true; }
                    }
                    catch
                    {
                    }
                }
            }

            try
            {
                IPAddress[] addrs = Dns.GetHostAddresses(a);
                if (addrs.Length > 0) { ip = addrs[0]; return true; }
            }
            catch
            {
            }
            return false;
        }
    }

    /// <summary>
    /// ScktComp 用 AllocateHWnd 创建的隐藏消息窗口，WSAAsyncSelect 的通知就投递到这里。
    /// </summary>
    internal sealed class SocketWindow : System.Windows.Forms.NativeWindow
    {
        private bool _created;

        /// <summary>参数：msg, wParam, lParam。</summary>
        public Action<int, int, int> Handler;

        public void EnsureCreated()
        {
            if (_created) return;
            var cp = new System.Windows.Forms.CreateParams
            {
                Caption = "RunGateSocket",
                X = 0,
                Y = 0,
                Width = 0,
                Height = 0,
                Style = 0,
                ExStyle = 0,
            };
            CreateHandle(cp);
            _created = true;
        }

        protected override void WndProc(ref System.Windows.Forms.Message m)
        {
            if (m.Msg >= 0x0400 && m.Msg <= 0x0400 + 16)
            {
                Handler?.Invoke(m.Msg, unchecked((int)m.WParam.ToInt64()), unchecked((int)m.LParam.ToInt64()));
                return;
            }
            base.WndProc(ref m);
        }
    }
}
