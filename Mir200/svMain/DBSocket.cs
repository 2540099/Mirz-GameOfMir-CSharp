using System;
using System.Net.Sockets;
using System.Threading;
using Mir200.Compat;

namespace Mir200
{
    /// <summary>
    /// svMain.pas 的 FrmMain.DBSocket（TClientSocket）在 C# 侧的替代：
    /// 一条到数据库服务器的文本通道，收包直接拼到 RunDB.RDBSocData。
    ///
    /// 【事实】原文的事件语义：
    ///   - OnConnect / OnDisconnect 都是空实现；
    ///   - OnError：`ErrorCode := 0; Socket.Close;`（不重连，等 ConnectTimer 每 30 秒重开）；
    ///   - OnRead：加锁把 ReceiveText 追加到 RDBSocData；若 ReadyDBReceive 为 FALSE 则整体丢弃。
    /// </summary>
    public class TDBSocketClient
    {
        private Socket _socket;
        private Thread _thread;
        private volatile bool _active;

        public string Address = "";
        public int Port = 6000;

        /// <summary>DBConnected：Active 且底层 socket 已连接。</summary>
        public virtual bool Connected => _active && _socket != null && _socket.Connected;

        /// <summary>TClientSocket.Active。置 TRUE 后异步建立连接。</summary>
        public bool Active
        {
            get => _active;
            set
            {
                if (value)
                {
                    _active = true;
                    StartConnect();
                }
                else
                {
                    _active = false;
                    CloseSocket();
                }
            }
        }

        private void StartConnect()
        {
            if (_thread != null && _thread.IsAlive) return;
            _thread = new Thread(Run) { IsBackground = true, Name = "M2DBClient" };
            _thread.Start();
        }

        private void CloseSocket()
        {
            var s = _socket;
            _socket = null;
            try { s?.Close(); } catch { }
        }

        private void Run()
        {
            if (!_active) return;
            if (Address == "")
            {
                // 原文没有地址检查；这里避免空地址空转
                _active = false;
                return;
            }

            Socket s = null;
            try
            {
                s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                s.Connect(Address, Port);
                _socket = s;
                ReadLoop(s);
            }
            catch
            {
                // DBSocketError：ErrorCode := 0; Socket.Close
            }
            finally
            {
                CloseSocket();
                _active = false;   // 由 ConnectTimer（30 秒）重新置 Active
            }
        }

        private void ReadLoop(Socket s)
        {
            var buf = new byte[8192];
            while (_active)
            {
                int n;
                try { n = s.Receive(buf); }
                catch { break; }
                if (n <= 0) break;

                string text = Ansi.GetString(buf, 0, n);
                OnReceive(text);
            }
        }

        /// <summary>DBSocketRead（1304）：追加到 RDBSocData，未处于等待状态则丢弃。</summary>
        protected virtual void OnReceive(string text)
        {
            try
            {
                RunDB.csSocLock.Enter();
                RunDB.RDBSocData += text;
                if (!RunDB.ReadyDBReceive)
                    RunDB.RDBSocData = "";
            }
            finally
            {
                RunDB.csSocLock.Leave();
            }
        }

        /// <summary>DBSocket.Socket.SendText（RunDB.pas 276）。</summary>
        public virtual void SendText(string text)
        {
            var s = _socket;
            if (s == null || !s.Connected) return;
            try
            {
                s.Send(Ansi.GetBytes(text));
            }
            catch
            {
                // 发送失败按 OnError 处理：关掉，等 ConnectTimer 重连
                CloseSocket();
                _active = false;
            }
        }

        public void Close() => Active = false;
    }
}
