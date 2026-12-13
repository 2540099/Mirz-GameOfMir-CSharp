using System;
using RunGate.Common;

namespace RunGate.Sockets
{
    /// <summary>TErrorEvent（ScktComp.TErrorEvent）。</summary>
    public enum TErrorEvent
    {
        etGeneral,
        etAccept,
        etConnect,
        etClose,
        etOutOfBand,
    }

    /// <summary>与 ScktComp 一致的错误回调（ErrorCode 可由处理器改写成 0 以抑制默认关闭）。</summary>
    public delegate void SocketErrorDelegate(TCustomWinSocket sender, TErrorEvent errorEvent, ref int errorCode);

    /// <summary>
    /// ScktComp.TCustomWinSocket 的等价物。
    ///
    /// 一个对象对应一个 SOCKET 句柄；接收/发送语义与 ScktComp 相同：
    ///   ReceiveLength -> ioctlsocket(FIONREAD)
    ///   ReceiveBuf    -> recv
    ///   ReceiveText   -> 一次读走全部可用字节，按 Latin-1 还原为 AnsiString
    ///   SendBuf       -> send（非阻塞；WSAEWOULDBLOCK 时原实现直接返回 0）
    ///   SendText      -> SendBuf(Pointer(S)^, Length(S))
    /// </summary>
    public class TCustomWinSocket
    {
        internal IntPtr FHandle = WinSock.INVALID_SOCKET;
        internal IntPtr FMapKey = WinSock.INVALID_SOCKET;   // TServerSocket 的活动连接表键
        internal bool FCloseNotified;

        /// <summary>TCustomWinSocket.Connected</summary>
        public bool Connected;

        /// <summary>TCustomWinSocket.Data（Delphi 里是 Pointer；本程序用它存 uindex / -1）</summary>
        public int Data;

        /// <summary>TCustomWinSocket.RemoteAddress</summary>
        public string RemoteAddress = "";

        internal SocketErrorDelegate ErrorHandler;
        internal Action<TCustomWinSocket> ClosedHandler;

        public IntPtr SocketHandlePtr => FHandle;

        /// <summary>Socket.SocketHandle（integer）。32 位进程下与 SOCKET 原值相同。</summary>
        public int SocketHandle => unchecked((int)FHandle.ToInt64());

        public bool Active => FHandle != WinSock.INVALID_SOCKET;

        internal void Attach(IntPtr s)
        {
            FHandle = s;
            FCloseNotified = false;
        }

        private void DoError(TErrorEvent errorEvent, int errorCode)
        {
            if (ErrorHandler != null)
            {
                ErrorHandler(this, errorEvent, ref errorCode);
            }
            if (errorCode != 0)
            {
                Close();
            }
        }

        public int ReceiveLength()
        {
            if (FHandle == WinSock.INVALID_SOCKET) return 0;
            uint arg = 0;
            if (WinSock.ioctlsocket(FHandle, WinSock.FIONREAD, ref arg) == WinSock.SOCKET_ERROR)
            {
                DoError(TErrorEvent.etGeneral, WinSock.WSAGetLastError());
                return 0;
            }
            return unchecked((int)arg);
        }

        public int ReceiveBuf(byte[] buffer, int count)
        {
            if (FHandle == WinSock.INVALID_SOCKET || count <= 0) return 0;
            int r = WinSock.recv(FHandle, buffer, count, 0);
            if (r == WinSock.SOCKET_ERROR)
            {
                int err = WinSock.WSAGetLastError();
                if (err != WinSock.WSAEWOULDBLOCK)
                    DoError(TErrorEvent.etGeneral, err);
                return 0;
            }
            return r;
        }

        /// <summary>
        /// function ReceiveText: string;  —— 读出全部可用字节。
        /// 【事实】Delphi 会先把返回串长度设成 ReceiveLength，再整体 recv；这里按实际 recv 到的字节数返回。
        /// </summary>
        public string ReceiveText()
        {
            int len = ReceiveLength();
            if (len <= 0) return "";
            byte[] buf = new byte[len];
            int got = ReceiveBuf(buf, len);
            if (got <= 0) return "";
            return Ansi.Latin1.GetString(buf, 0, got);
        }

        /// <summary>
        /// function SendBuf(const Buf; Count: Longint): Longint;
        /// 【事实】原程序忽略返回值；非阻塞 send 可能只发出部分数据或返回 WSAEWOULDBLOCK，
        /// 此时这部分数据在原件里同样是丢弃的。这里保持同一行为，不额外缓冲。
        /// </summary>
        public int SendBuf(byte[] buffer, int count)
        {
            if (FHandle == WinSock.INVALID_SOCKET || count <= 0) return 0;
            int r = WinSock.send(FHandle, buffer, count, 0);
            if (r == WinSock.SOCKET_ERROR)
            {
                int err = WinSock.WSAGetLastError();
                if (err != WinSock.WSAEWOULDBLOCK)
                    DoError(TErrorEvent.etGeneral, err);
                return 0;
            }
            return r;
        }

        /// <summary>procedure SendText(const S: string); —— 发送 Length(S) 个字节，不含 #0。</summary>
        public void SendText(string s)
        {
            byte[] b = Ansi.GetBytes(s);
            SendBuf(b, b.Length);
        }

        /// <summary>关闭句柄但不通知宿主（供内部 FD_CLOSE 路径使用）。</summary>
        internal void CloseQuiet()
        {
            if (FHandle != WinSock.INVALID_SOCKET)
            {
                WinSock.closesocket(FHandle);
                FHandle = WinSock.INVALID_SOCKET;
            }
            Connected = false;
        }

        /// <summary>
        /// procedure Close; —— 应用层主动关闭。
        /// 通知宿主（TServerSocket 会把该连接从活动连接表里移除）。
        /// </summary>
        public void Close()
        {
            CloseQuiet();
            if (!FCloseNotified)
            {
                FCloseNotified = true;
                ClosedHandler?.Invoke(this);
            }
        }
    }
}
