// =============================================================================
// 源文件: E:\台湾小火炬\GameOfMir\Source\Logsrv\MonSoc.pas  (cp950)
// 直译  : TFrmMonSoc -> Logsrv.FrmMonSoc
// 说明  : Monitor Socket 窗体。TServerSocket 以最小 TcpListener 包装替代,
//         TTimer 以 System.Windows.Forms.Timer 替代。
// =============================================================================
using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;
using Logsrv.Common;
using Logsrv.Compat;

namespace Logsrv
{
    // TODO: TMsgServerInfo / FrmMasSoc.ServerList 原本定义在 MasSock.pas。
    //       MasSock 尚未移植, 这里给出最小占位结构与桥接对象。
    internal class MsgServerInfo
    {
        public string ServerName = "";
        public int ServerIndex = 0;
        public int UserCount = 0;
        public uint CheckTime = 0;
    }

    internal static class MasSockBridge
    {
        public static readonly List<MsgServerInfo> ServerList = new List<MsgServerInfo>();
    }

    /// <summary>
    /// 最小 TServerSocket 替代品。仅覆盖 MonSoc.pas 实际用到的成员:
    /// Active / Port / ActiveConnections / Connections[i].Connected / SendText。
    /// </summary>
    internal class ServerSocketCompat
    {
        public int Port = 0;
        private TcpListener _listener;
        private readonly List<TcpClient> _clients = new List<TcpClient>();
        private bool _active;

        public bool Active
        {
            get => _active;
            set
            {
                if (value && !_active)
                {
                    try
                    {
                        _listener = new TcpListener(System.Net.IPAddress.Any, Port);
                        _listener.Start();
                        _ = AcceptLoop();
                        _active = true;
                    }
                    catch { _active = false; }
                }
                else if (!value && _active)
                {
                    try { _listener?.Stop(); } catch { }
                    lock (_clients) { foreach (var c in _clients) try { c.Close(); } catch { } _clients.Clear(); }
                    _active = false;
                }
            }
        }

        private async System.Threading.Tasks.Task AcceptLoop()
        {
            try
            {
                while (_active && _listener != null)
                {
                    var cli = await _listener.AcceptTcpClientAsync();
                    lock (_clients) _clients.Add(cli);
                }
            }
            catch { }
        }

        public int ActiveConnections
        {
            get { lock (_clients) { _clients.RemoveAll(c => !c.Connected); return _clients.Count; } }
        }

        public ClientWrapper this[int index]
        {
            get { lock (_clients) { return new ClientWrapper(index >= 0 && index < _clients.Count ? _clients[index] : null); } }
        }
    }

    internal class ClientWrapper
    {
        private readonly TcpClient _c;
        public ClientWrapper(TcpClient c) { _c = c; }
        public bool Connected => _c != null && _c.Connected;
        public void SendText(string text)
        {
            if (_c == null || !_c.Connected) return;
            // 台湾原文 Socket.Connections[i].SendText(...)，AnsiString 字节原样。
            // sstate 里拼的是服务器名，存的是 GBK 字节（Latin-1 串）；走 ASCII 会把每个汉字压成 '?'，
            // 监控端看到的就是整列问号。这里按 Latin-1 取字节还原原始 GBK。
            var bytes = Ansi.Latin1.GetBytes(text);
            try { _c.GetStream().Write(bytes, 0, bytes.Length); } catch { }
        }
    }

    /// <summary>
    /// TFrmMonSoc 1:1 直译。
    /// </summary>
    public class FrmMonSoc : Form
    {
        private ServerSocketCompat monSocket;
        private System.Windows.Forms.Timer monTimer;

        public FrmMonSoc()
        {
            // 对齐 MonSoc.dfm：Width=210 Height=163 Caption='FrmMonSoc'（无可视控件）
            Text = "FrmMonSoc";
            Width = 210;
            Height = 163;

            monSocket = new ServerSocketCompat();
            monTimer = new System.Windows.Forms.Timer();
            monTimer.Interval = 5000;   // 对齐 MonSoc.dfm:25  MonTimer.Interval = 5000
            monTimer.Tick += (s, e) => MonTimerTimer(this);

            // 对齐 MonSoc.pas:29 TFrmMonSoc.FormCreate：Delphi 在窗体创建时就 Port:=3000; Active:=TRUE，
            // 不依赖 Show；原实现挂在 Load 上，窗体从不 Show 就永远不开 3000。
            // ServerSocketCompat.Active 内部有 try/catch，端口被占用只会置 _active=false，不会抛异常。
            FormCreate(this);
        }

        // ---- procedure FormCreate(Sender: TObject) ----
        public void FormCreate(object sender)
        {
            monSocket.Active = false;
            monSocket.Port = 3000;
            monSocket.Active = true;
            monTimer.Start();
        }

        // ---- procedure MonTimerTimer(Sender: TObject) ----
        public void MonTimerTimer(object sender)
        {
            try
            {
                int ccount = MasSockBridge.ServerList.Count;
                string sstate = "";
                for (int i = 0; i <= MasSockBridge.ServerList.Count - 1; i++)
                {
                    MsgServerInfo info = MasSockBridge.ServerList[i];
                    string svname = info.ServerName;
                    if (svname != "")
                    {
                        sstate = sstate + svname + '/' +
                                 info.ServerIndex.ToString() + '/' +
                                 info.UserCount.ToString() + '/';
                        if (DelphiSys.GetTickCount() - info.CheckTime < 30 * 1000)
                        {
                            sstate = sstate + "Good ;";
                        }
                        else
                        {
                            sstate = sstate + "Timeout ;";
                        }
                    }
                    else
                    {
                        sstate = sstate + "-/-/-/-;";
                    }
                }

                for (int i = 0; i <= monSocket.ActiveConnections - 1; i++)
                {
                    ClientWrapper cli = monSocket[i];
                    if (cli.Connected)
                        cli.SendText(ccount.ToString() + ';' + sstate);
                }
            }
            catch
            {
                // Delphi 原代码: except end;
            }
        }
    }
}
