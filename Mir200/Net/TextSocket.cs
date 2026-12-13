using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Mir200.Compat;

namespace Mir200
{
    /// <summary>
    /// 一条已建立的文本连接。协议层（IDS / 区服总线 / 子服客户端 / MasSock）只认这个对象，
    /// 用它代替 Delphi 的 TCustomWinSocket。
    /// </summary>
    public sealed class TTextPeer
    {
        private readonly Socket _socket;
        private readonly object _sendLock = new object();

        public TTextPeer(Socket socket) { _socket = socket; }

        internal Socket Sock => _socket;

        public bool Connected
        {
            get
            {
                try { return _socket != null && _socket.Connected; }
                catch { return false; }
            }
        }

        public string RemoteAddress
        {
            get
            {
                try { return (_socket.RemoteEndPoint as IPEndPoint)?.ToString() ?? ""; }
                catch { return ""; }
            }
        }

        /// <summary>按 Latin-1 原样发送（Delphi AnsiString 语义）。</summary>
        public void SendText(string text)
        {
            if (_socket == null) return;
            var bytes = Ansi.GetBytes(text ?? "");
            lock (_sendLock)
            {
                try { _socket.Send(bytes); }
                catch { /* 与 TClientSocket 一样，失败交给断开流程 */ }
            }
        }

        public void Close()
        {
            try { _socket?.Shutdown(SocketShutdown.Both); } catch { }
            try { _socket?.Close(); } catch { }
        }
    }

    /// <summary>
    /// TClientSocket 等价物：Active=true 后异步连接，收到文本交给 OnText，
    /// 断开/出错后回到未连接状态（由调用方决定何时重连）。
    /// </summary>
    public class TTextSocketClient
    {
        public string Address = "";
        public int Port;

        private TTextPeer _peer;
        private Thread _thread;
        private volatile bool _active;

        public Action<TTextPeer> OnConnect;
        public Action OnDisconnect;
        public Action<string> OnText;

        public bool Active => _active;
        public bool Connected => _peer != null && _peer.Connected;

        /// <summary>当前连接端点（未连接时为 null）。</summary>
        public TTextPeer Peer => _peer;

        public void Connect()
        {
            if (_active) return;
            if (string.IsNullOrEmpty(Address) || Port <= 0 || Port > 65535) return;
            _active = true;
            _thread = new Thread(Run) { IsBackground = true, Name = "M2TextSockClient" };
            _thread.Start();
        }

        public void Disconnect()
        {
            _active = false;
            _peer?.Close();
        }

        private void Run()
        {
            Socket s = null;
            TTextPeer peer = null;
            try
            {
                s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                s.Connect(Address, Port);
                peer = new TTextPeer(s);
                _peer = peer;
                OnConnect?.Invoke(peer);

                var buf = new byte[8192];
                while (_active)
                {
                    int n;
                    try { n = s.Receive(buf); }
                    catch { break; }
                    if (n <= 0) break;
                    OnText?.Invoke(Ansi.GetString(buf, 0, n));
                }
            }
            catch (Exception ex)
            {
                TServerMain.MainOutMessage("[TextSocket] connect " + Address + ":" + Port + " failed: " + ex.Message);
            }
            finally
            {
                _peer = null;
                try { s?.Close(); } catch { }
                _active = false;
                OnDisconnect?.Invoke();
            }
        }
    }

    /// <summary>
    /// TServerSocket 等价物：监听端口，每个连接一个接收线程。
    /// </summary>
    public class TTextSocketServer
    {
        public int Port;

        private Socket _listener;
        private Thread _acceptThread;
        private volatile bool _running;

        public Action<TTextPeer> OnAccept;
        public Action<TTextPeer> OnDisconnect;
        public Action<TTextPeer, string> OnText;

        public bool Running => _running;

        public bool Start()
        {
            if (_running) return true;
            if (Port <= 0 || Port > 65535) return false;
            try
            {
                _listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                _listener.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listener.Bind(new IPEndPoint(IPAddress.Any, Port));
                _listener.Listen(16);
                _running = true;
                _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "M2TextSockAccept" };
                _acceptThread.Start();
                return true;
            }
            catch
            {
                Stop();
                return false;
            }
        }

        public void Stop()
        {
            _running = false;
            try { _listener?.Close(); } catch { }
            _listener = null;
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                Socket s;
                try { s = _listener.Accept(); }
                catch { break; }

                var peer = new TTextPeer(s);
                OnAccept?.Invoke(peer);
                var t = new Thread(() => ClientLoop(peer)) { IsBackground = true, Name = "M2TextSockConn" };
                t.Start();
            }
        }

        private void ClientLoop(TTextPeer peer)
        {
            var buf = new byte[8192];
            try
            {
                while (_running)
                {
                    int n;
                    try { n = peer.Sock.Receive(buf); }
                    catch { break; }
                    if (n <= 0) break;
                    OnText?.Invoke(peer, Ansi.GetString(buf, 0, n));
                }
            }
            finally
            {
                peer.Close();
                OnDisconnect?.Invoke(peer);
            }
        }
    }
}
