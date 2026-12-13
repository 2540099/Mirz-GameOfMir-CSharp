using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Mir200
{
    /// <summary>
    /// svMain.dfm 里 GateSocket: TServerSocket 的 C# 替代接口。
    ///
    /// 【设计说明】Delphi 侧触发 OnClientConnect / OnClientRead / OnClientDisconnect /
    /// OnClientError 四个事件；这里把「一个已连接的网关 socket」抽象出来，
    /// TRunSocket 只依赖该接口，真实实现（TSocketClient）与自测桩可以互换。
    /// 语义对应 TCustomWinSocket.RemoteAddress / Connected / ReceiveLength /
    /// ReceiveBuf / SendBuf / Close。
    /// </summary>
    public interface IGateSocket
    {
        string RemoteAddress { get; }
        bool Connected { get; }
        int ReceiveLength { get; }
        int ReceiveBuf(byte[] buffer, int count);
        bool Send(byte[] buffer, int count);
        void Close();
    }

    /// <summary>
    /// 真实 socket 适配器：System.Net.Sockets.Socket → IGateSocket。
    /// 接收线程把数据追加到 _pending，再由 TRunSocket.SocketRead 按 ReceiveLength/ReceiveBuf 取走。
    /// 【事实】原文是 stNonBlocking + OnClientRead 事件；这里用每连接一个后台线程模拟。
    /// </summary>
    public sealed class TSocketClient : IGateSocket
    {
        private readonly Socket _socket;
        private readonly object _lock = new object();
        private byte[] _pending = Array.Empty<byte>();

        public TSocketClient(Socket socket)
        {
            _socket = socket;
        }

        public string RemoteAddress
        {
            get
            {
                try { return ((IPEndPoint)_socket.RemoteEndPoint).Address.ToString(); }
                catch { return ""; }
            }
        }

        public bool Connected
        {
            get
            {
                try { return _socket.Connected; }
                catch { return false; }
            }
        }

        public int ReceiveLength
        {
            get { lock (_lock) return _pending.Length; }
        }

        /// <summary>供接收线程调用：从 socket 阻塞读一段并挂到待处理缓冲。</summary>
        internal int ReceiveFromSocket(byte[] buffer)
        {
            try { return _socket.Receive(buffer); }
            catch { return 0; }
        }

        internal void Append(byte[] buffer, int count)
        {
            if (count <= 0) return;
            lock (_lock)
            {
                var nb = new byte[_pending.Length + count];
                Array.Copy(_pending, 0, nb, 0, _pending.Length);
                Array.Copy(buffer, 0, nb, _pending.Length, count);
                _pending = nb;
            }
        }

        public int ReceiveBuf(byte[] buffer, int count)
        {
            lock (_lock)
            {
                int n = Math.Min(count, _pending.Length);
                if (n <= 0) return 0;
                Array.Copy(_pending, 0, buffer, 0, n);
                var rest = new byte[_pending.Length - n];
                Array.Copy(_pending, n, rest, 0, rest.Length);
                _pending = rest;
                return n;
            }
        }

        public bool Send(byte[] buffer, int count)
        {
            try
            {
                int sent = 0;
                while (sent < count)
                {
                    int n = _socket.Send(buffer, sent, count - sent, SocketFlags.None);
                    if (n <= 0) return false;
                    sent += n;
                }
                return true;
            }
            catch { return false; }
        }

        public void Close()
        {
            try { _socket.Shutdown(SocketShutdown.Both); } catch { }
            try { _socket.Close(); } catch { }
        }
    }

    /// <summary>
    /// svMain.dfm 的 GateSocket（TServerSocket，Port = 5000，stNonBlocking）的无界面实现。
    /// 接受连接后调用 RunSocket.Connect；每连接一个接收线程调用 RunSocket.SocketRead；
    /// 断开时调用 RunSocket.Disconnect（= CloseGate）。
    /// </summary>
    public sealed class TGateSocketServer : IDisposable
    {
        private Socket _listener;
        private volatile bool _stop;
        private Thread _acceptThread;

        public int Port { get; private set; }
        /// <summary>实际绑定的端口（Start(0) 时由系统分配）。</summary>
        public int BoundPort
        {
            get
            {
                try { return ((IPEndPoint)_listener.LocalEndPoint).Port; }
                catch { return 0; }
            }
        }
        public bool Active => _listener != null && !_stop;

        /// <summary>开始监听。返回 false 表示端口占用/绑定失败（原文会由 VCL 抛错）。</summary>
        public bool Start(int port)
        {
            try
            {
                Stop();
                _listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                _listener.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listener.Bind(new IPEndPoint(IPAddress.Any, port));
                _listener.Listen(100);
                Port = port;
                _stop = false;
                _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "GateSocketAccept" };
                _acceptThread.Start();
                return true;
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("GateSocket listen fail.. " + port);
                CloseListener();
                _stop = true;
                return false;
            }
        }

        private void AcceptLoop()
        {
            while (!_stop)
            {
                Socket s;
                try { s = _listener.Accept(); }
                catch
                {
                    if (_stop) break;
                    continue;
                }

                var client = new TSocketClient(s);
                // 原文 OnClientConnect → RunSocket.Connect；未就绪时 Connect 会关掉 socket。
                Globals.RunSocketInstance.Connect(client);
                if (!client.Connected)
                {
                    client.Close();
                    continue;
                }

                var t = new Thread(() => ClientLoop(client))
                {
                    IsBackground = true,
                    Name = "GateSocketClient",
                };
                t.Start();
            }
        }

        private void ClientLoop(TSocketClient client)
        {
            var buf = new byte[8192];
            try
            {
                while (!_stop && client.Connected)
                {
                    int n = client.ReceiveFromSocket(buf);
                    if (n <= 0) break;
                    client.Append(buf, n);
                    Globals.RunSocketInstance.SocketRead(client);
                }
            }
            catch { }

            try { Globals.RunSocketInstance.Disconnect(client); } catch { }
            client.Close();
        }

        private void CloseListener()
        {
            try { _listener?.Close(); } catch { }
            _listener = null;
        }

        public void Stop()
        {
            _stop = true;
            CloseListener();
        }

        public void Dispose() => Stop();
    }
}
