using System;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using LoginGate.Common;
using LoginGate.Compat;

namespace LoginGate
{
    // Delphi TUserInfo record -> C# class
    // TCustomWinSocket 拆为 TcpClient Client + NetworkStream Stream
    // shandle 用自增整数（Delphi 用 Socket.SocketHandle，对 M2 而言只是不透明 ID）
    public class TUserInfo
    {
        public TcpClient Client;
        public NetworkStream Stream;
        public string Addr = "";
        public int SendLength;
        public bool SendLock;
        public uint SendLatestTime;
        public int CheckSendLength;
        public bool SendAvailable;
        public bool SendCheck;
        public uint TimeOutTime;
        public int ReceiveLength;
        public uint ReceiveTime;
        public int shandle = -1;
        public string RemoteAddr = "";
        public TStringList sendlist = new TStringList();
    }

    /// <summary>
    /// BCmain2.pas — TFrmMain 1:1 直译
    /// 监听 GateBasePort+ServerIndex（玩家连入），主动连 ServerPort+ServerIndex（M2 游戏服务）
    /// 协议：M2 -> 本服务 用 %...$ 包裹；本服务 -> M2 用 %O/%X/%A/%--$
    /// </summary>
    public class FrmMain : Form
    {
        private const int MAX_USER = 1000;
        private const int MAX_CLIENTRECEIVELENGTH = 300; // 100 BYTE PER SEC
        private const int MAX_CHECKSENDLENGTH = 512;

        // ---- 与 Delphi interface 段对齐的全局变量 ----
        public static int ServerPort = 5100;
        public static int GateBasePort = 7100;

        private TStringList ServerSocList;
        private TStringList ServerAddrList;
        private int ServerIndex;
        private bool ServerConnection;
        private uint ServerCheckTime;
        private bool ServerBusy;
        private int SendHoldCount;
        private int ServerSendHolds;
        private int ActiveConnectionCount;
        private TUserInfo[] UserInfos;
        private bool UserHold;
        private uint UserHoldTime;

        // ---- private 字段（与 Delphi 对齐）----
        private int UserCount;
        private string lastsendstr = "";
        private TStringList DisplayMsg;
        private uint chktime;
        private bool connected;
        private TStringList LackAddrs;
        private uint loopstarttime;
        private uint looptime;
        private uint tryconntime;

        // ---- 套接字运行时 ----
        private TcpListener _serverListener;
        private volatile bool _serverRunning;
        private Thread _listenThread;
        private TcpClient _m2Client;
        private NetworkStream _m2Stream;
        private Thread _m2RecvThread;
        private volatile bool _m2Connecting;
        private int _nextShandle = 1;
        private int _activeConns;
        private readonly object _socLock = new object();
        private bool _decodeBusy;

        // ---- 控件（按 DFM 1:1）----
        private TextBox Memo;
        private Panel Panel1;
        private Label Label1;
        private Label LbConStatue;
        private Label LbHold;
        private Label LbLack;
        private Label Label2;
        private TextBox EdUserCount;
        private Button BtnRun;
        private ComboBox CbAddrs;
        private CheckBox CbShowMessages;

        private System.Windows.Forms.Timer SendTimer;
        private System.Windows.Forms.Timer Timer1;
        private System.Windows.Forms.Timer DecodeTimer;

        private FrmShowIp _frmShowIp;

        public FrmMain()
        {
            // ===== 窗体本身（BCmain2.dfm）=====
            Text = "Sel Chr Gate";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("MS Sans Serif", 8.25f);
            BackColor = SystemColors.Control;
            ClientSize = new Size(237, 67);
            StartPosition = FormStartPosition.Manual;
            Location = new Point(338, 116);

            // ---- Memo (alClient, Height=0 initially) ----
            Memo = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                WordWrap = false,
                BackColor = SystemColors.Window
            };
            Memo.TextChanged += MemoChange;
            Memo.DoubleClick += MemoDblClick;

            // ---- Panel1 (alBottom, Height=78, BevelNone) ----
            Panel1 = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 78,
                BorderStyle = BorderStyle.None,
                Text = " ",
                BackColor = SystemColors.Control
            };

            Label1 = new Label
            {
                Left = 5, Top = 9, Width = 59, Height = 13,
                Text = "Connections",
                TextAlign = ContentAlignment.MiddleLeft
            };
            LbConStatue = new Label
            {
                Left = 130, Top = 8, Width = 30, Height = 13,
                Text = " ",
                TextAlign = ContentAlignment.MiddleLeft
            };
            LbHold = new Label
            {
                Left = 98, Top = 9, Width = 30, Height = 13,
                Text = " ",
                TextAlign = ContentAlignment.MiddleLeft
            };
            LbLack = new Label
            {
                Left = 180, Top = 30, Width = 40, Height = 13,
                Text = "0/0",
                TextAlign = ContentAlignment.MiddleLeft
            };
            Label2 = new Label
            {
                Left = 184, Top = 10, Width = 40, Height = 13,
                Text = "Label2",
                TextAlign = ContentAlignment.MiddleLeft
            };
            EdUserCount = new TextBox
            {
                Left = 69, Top = 5, Width = 36, Height = 21,
                ReadOnly = true,
                Text = " "
            };
            BtnRun = new Button
            {
                Left = 136, Top = 28, Width = 35, Height = 21,
                Text = "Run",
                FlatStyle = FlatStyle.Standard
            };
            BtnRun.Click += BtnRunClick;
            CbAddrs = new ComboBox
            {
                Left = 8, Top = 28, Width = 121, Height = 21,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            CbAddrs.SelectedIndexChanged += CbAddrsChange;
            CbShowMessages = new CheckBox
            {
                Left = 8, Top = 54, Width = 97, Height = 17,
                Text = "Show Messages",
                Checked = false
            };

            Panel1.Controls.Add(Label1);
            Panel1.Controls.Add(LbConStatue);
            Panel1.Controls.Add(LbHold);
            Panel1.Controls.Add(LbLack);
            Panel1.Controls.Add(Label2);
            Panel1.Controls.Add(EdUserCount);
            Panel1.Controls.Add(BtnRun);
            Panel1.Controls.Add(CbAddrs);
            Panel1.Controls.Add(CbShowMessages);

            // Dock 顺序：Fill 先加
            Controls.Add(Memo);
            Controls.Add(Panel1);

            // ---- Timers ----
            SendTimer = new System.Windows.Forms.Timer();
            SendTimer.Interval = 3000;
            SendTimer.Enabled = false;
            SendTimer.Tick += SendTimerTimer;

            Timer1 = new System.Windows.Forms.Timer();
            Timer1.Interval = 1000; // Delphi TTimer 默认 1000
            Timer1.Enabled = true;
            Timer1.Tick += Timer1Timer;

            DecodeTimer = new System.Windows.Forms.Timer();
            DecodeTimer.Interval = 1;
            DecodeTimer.Enabled = true;
            DecodeTimer.Tick += DecodeTimerTimer;

            FormClosing += FrmMain_FormClosing;
            FormClosed += (s, e) => StopAll();

            // ===== FormCreate =====
            loopstarttime = DelphiSys.GetTickCount();
            ServerAddrList = new TStringList();

            var ini = new TIniFile(".\\mirgate.ini");
            Panel1.BackColor = ColorTranslator.FromWin32(
                HUtil32.GetDefColorByName(ini.ReadString("server", "Color", "LTGRAY")));
            // TIniFile 按 AnsiString 字节语义（Latin-1 ↔ 1 字节）读，ReadString 返回的是 Latin1 映射串，
            // 直接赋给 Text 会把 GBK 的双字节摊成 1 字节 1 字符，窗口标题就成乱码（实测 cp950 解 = 換も腎翹奪燴ん）。
            // 显示前必须还原成原始字节再按 UI ANSI(936) 解码：Ansi.BytesToUi 正是这个入口
            // （DelphiRtl.cs@53 注释即为「窗口标题/日志框显示用」）。网络/文件字节层不受影响。
            Text = "v031223:" + Ansi.BytesToUi(ini.ReadString("server", "Title", ""));
            ServerPort = ini.ReadInteger("server", "ServerPort", ServerPort);
            GateBasePort = ini.ReadInteger("server", "GatePort", GateBasePort);
            int sidx = Math.Abs(ini.ReadInteger("server", "index", 0));
            string s1 = ini.ReadString("server", "Server1", "");
            string s2 = ini.ReadString("server", "Server2", "");
            string s3 = ini.ReadString("server", "Server3", "");
            string s4 = ini.ReadString("server", "Server4", "");
            string s5 = ini.ReadString("server", "Server5", "");

            int n = 0;
            if (s1 != "") { CbAddrs.Items.Add(s1 + " (" + n + ")"); n++; }
            if (s2 != "") { CbAddrs.Items.Add(s2 + " (" + n + ")"); n++; }
            if (s3 != "") { CbAddrs.Items.Add(s3 + " (" + n + ")"); n++; }
            if (s4 != "") { CbAddrs.Items.Add(s4 + " (" + n + ")"); n++; }
            if (s5 != "") { CbAddrs.Items.Add(s5 + " (" + n + ")"); n++; }
            if (sidx < CbAddrs.Items.Count)
            {
                CbAddrs.SelectedIndex = sidx;
                ServerIndex = sidx;
            }

            UserCount = 0;
            ServerSocList = new TStringList();
            DisplayMsg = new TStringList();
            LackAddrs = new TStringList();

            ServerBusy = false;
            SendHoldCount = 0;
            ServerSendHolds = 0;
            chktime = DelphiSys.GetTickCount();

            UserHold = false;
            UserHoldTime = DelphiSys.GetTickCount();

            UserInfos = new TUserInfo[MAX_USER];
            for (int i = 0; i < MAX_USER; i++)
            {
                UserInfos[i] = new TUserInfo();
                UserInfos[i].SendLatestTime = DelphiSys.GetTickCount();
                UserInfos[i].SendAvailable = true;
                UserInfos[i].ReceiveTime = DelphiSys.GetTickCount();
                UserInfos[i].shandle = -1;
            }

            tryconntime = DelphiSys.GetTickCount() - 25u * 1000u;
            connected = false;

            // ServerSocket.Active := FALSE; Port := GateBasePort + ServerIndex; Active := TRUE;
            StartServerListener();

            ServerConnection = false;
            SendTimer.Enabled = true;
        }

        // =====================================================================
        // ServerSocket 生命周期（TServerSocket -> TcpListener + 后台线程）
        // =====================================================================
        private void StartServerListener()
        {
            try
            {
                StopServerListener();
                _serverListener = new TcpListener(IPAddress.Any, GateBasePort + ServerIndex);
                _serverListener.Start();
                _serverRunning = true;
                _listenThread = new Thread(ListenLoop) { IsBackground = true };
                _listenThread.Start();
            }
            catch { }
        }

        private void StopServerListener()
        {
            _serverRunning = false;
            try { _serverListener?.Stop(); } catch { }
            _serverListener = null;
        }

        private void ListenLoop()
        {
            while (_serverRunning)
            {
                try
                {
                    var client = _serverListener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(OnServerClientAccepted, client);
                }
                catch { break; }
            }
        }

        // 对应 ServerSocketClientConnect
        private void OnServerClientAccepted(object state)
        {
            var client = (TcpClient)state;
            try
            {
                if (ServerConnection)
                {
                    int slot = -1;
                    for (int i = 0; i < MAX_USER; i++)
                    {
                        if (UserInfos[i].Client == null) { slot = i; break; }
                    }
                    if (slot < 0) { try { client.Close(); } catch { } return; }

                    var u = UserInfos[slot];
                    string remote = ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();
                    u.Client = client;
                    u.Stream = client.GetStream();
                    u.Addr = remote;
                    u.SendLength = 0;
                    u.SendLock = false;
                    u.SendLatestTime = DelphiSys.GetTickCount();
                    u.SendAvailable = true;
                    u.SendCheck = false;
                    u.CheckSendLength = 0;
                    u.ReceiveLength = 0;
                    u.ReceiveTime = DelphiSys.GetTickCount();
                    u.shandle = _nextShandle++;
                    u.RemoteAddr = remote;
                    u.sendlist.Clear();
                    Interlocked.Increment(ref UserCount);
                    Interlocked.Increment(ref _activeConns);

                    int sh = u.shandle;
                    SendToServer("%O" + sh + "/" + remote + "$");

                    // UI 刷新
                    if (IsHandleCreated)
                    {
                        try
                        {
                            BeginInvoke(new Action(() =>
                            {
                                EdUserCount.Text = DelphiString.IntToStr(UserCount);
                                DisplayMsg.Add("Connect " + remote);
                            }));
                        }
                        catch { }
                    }

                    var t = new Thread(() => ServerClientRecvLoop(slot)) { IsBackground = true };
                    t.Start();
                }
                else
                {
                    try { client.Close(); } catch { }
                    DisplayMsgAdd("Kick off " + ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString());
                }
            }
            catch { }
        }

        // 每个玩家连接一个独立接收线程
        private void ServerClientRecvLoop(int slot)
        {
            var u = UserInfos[slot];
            try
            {
                byte[] buf = new byte[4096];
                while (u.Client != null && u.Client.Connected)
                {
                    int n = u.Stream.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    string data = Encoding.Latin1.GetString(buf, 0, n);
                    ServerSocketClientRead(u, data);
                }
            }
            catch { }
            finally
            {
                OnServerClientDisconnected(slot);
            }
        }

        // 对应 ServerSocketClientRead
        private void ServerSocketClientRead(TUserInfo u, string data)
        {
            if (data == "" || !connected) return;
            int n = DelphiString.Pos("*", data);
            if (n > 0)
            {
                SetSendAvailable(u.shandle);
                string temp = DelphiString.Copy(data, 1, n - 1);
                data = temp + DelphiString.Copy(data, n + 1, data.Length);
            }
            if (data != "")
            {
                if (ServerConnection && !ServerBusy)
                {
                    if (DataReceiveOK(u.shandle, data.Length))
                    {
                        SendToServer("%A" + u.shandle + "/" + data + "$");
                    }
                }
            }
        }

        // 对应 ServerSocketClientDisconnect
        private void OnServerClientDisconnected(int slot)
        {
            var u = UserInfos[slot];
            if (u.Client == null) return;

            string remote = u.RemoteAddr;
            int oldShandle = u.shandle;
            bool flag = false;
            try
            {
                try { u.Client.Close(); } catch { }
                u.Client = null;
                u.Stream = null;
                u.Addr = "";
                u.shandle = -1;
                u.sendlist.Clear();
                flag = true;
                Interlocked.Decrement(ref UserCount);
                Interlocked.Decrement(ref _activeConns);
            }
            catch { }

            if (flag && ServerConnection)
            {
                SendToServer("%X" + oldShandle + "$");
                DisplayMsgAdd("Disconnect " + remote);
                if (IsHandleCreated)
                {
                    try { BeginInvoke(new Action(() => EdUserCount.Text = DelphiString.IntToStr(UserCount))); } catch { }
                }
            }
        }

        // =====================================================================
        // ClientSocket 生命周期（TClientSocket -> TcpClient + 后台线程）
        // =====================================================================
        private void TryConnectM2()
        {
            if (_m2Connecting) return;
            if (CbAddrs.SelectedIndex < 0) return;
            _m2Connecting = true;
            // 界面条目是 "ip (n)" 形式（FormCreate 里 CbAddrs.Items.Add(s + " (n)")，与台湾原版
            // BCmain2.pas@310 完全一致），但 TCP 连接必须用纯 IP：.NET 的 DNS 解析严格，带 " (n)"
            // 后缀会直接抛 "No such host is known"，ConnectM2Thread 被 catch 后静默返回，
            // ServerConnection 永远 false，客户端一连上就被 OnServerClientAccepted 的 Kick off 分支关掉。
            // 台湾原版把整串赋给 TClientSocket.Address 也不应成立，此处按实际可解析形式取地址。
            string addr = CbAddrs.Items[ServerIndex].ToString(); // 显示保持 "ip (n)" 形式
            int addrSuffix = addr.LastIndexOf(" (");
            if (addrSuffix > 0 && addr.EndsWith(")")) addr = addr.Substring(0, addrSuffix).Trim();
            int port = ServerPort + ServerIndex;
            var t = new Thread(() => ConnectM2Thread(addr, port)) { IsBackground = true };
            t.IsBackground = true;
            t.Start();
        }

        private void ConnectM2Thread(string addr, int port)
        {
            try
            {
                var client = new TcpClient();
                IAsyncResult ar;
                try
                {
                    ar = client.BeginConnect(addr, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(5000))
                    {
                        try { client.Close(); } catch { }
                        return;
                    }
                    client.EndConnect(ar);
                }
                catch
                {
                    try { client.Close(); } catch { }
                    return;
                }

                _m2Client = client;
                _m2Stream = client.GetStream();
                ClientSocketConnect();
                _m2RecvThread = new Thread(M2RecvLoop) { IsBackground = true };
                _m2RecvThread.Start();
            }
            catch { }
            finally { _m2Connecting = false; }
        }

        // 对应 ClientSocketConnect
        private void ClientSocketConnect()
        {
            ServerConnection = true;
            UserCount = 0;
            ServerCheckTime = DelphiSys.GetTickCount();
            for (int i = 0; i < MAX_USER; i++)
            {
                try { UserInfos[i].Client?.Close(); } catch { }
                UserInfos[i].Client = null;
                UserInfos[i].Stream = null;
                UserInfos[i].shandle = -1;
                UserInfos[i].Addr = "";
            }
            ClearSendDataInfo();
            connected = true;
        }

        private void M2RecvLoop()
        {
            try
            {
                byte[] buf = new byte[8192];
                while (_m2Client != null && _m2Client.Connected)
                {
                    int n = _m2Stream.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    string str = Encoding.Latin1.GetString(buf, 0, n);
                    lock (_socLock) ServerSocList.Add(str);
                }
            }
            catch { }
            finally
            {
                ClientSocketDisconnect();
            }
        }

        // 对应 ClientSocketDisconnect
        private void ClientSocketDisconnect()
        {
            for (int i = 0; i < MAX_USER; i++)
            {
                if (UserInfos[i].Client != null)
                {
                    try { UserInfos[i].Client.Close(); } catch { }
                    UserInfos[i].Client = null;
                    UserInfos[i].Stream = null;
                    UserInfos[i].shandle = -1;
                    UserInfos[i].Addr = "";
                }
            }
            ClearSendDataInfo();
            lock (_socLock) ServerSocList.Clear();
            ServerConnection = false;
            UserCount = 0;
            if (IsHandleCreated)
            {
                try { BeginInvoke(new Action(() => EdUserCount.Text = "0")); } catch { }
            }
            connected = false;
            try { _m2Client?.Close(); } catch { }
            _m2Client = null;
            _m2Stream = null;
        }

        // 对应 ClientSocket.Close（主动断开）
        private void CloseM2Client()
        {
            try { _m2Client?.Close(); } catch { }
        }

        // =====================================================================
        // 发送辅助
        // =====================================================================
        private void SendToServer(string str)
        {
            try
            {
                var s = _m2Stream;
                if (s != null && _m2Client != null && _m2Client.Connected)
                {
                    byte[] b = Encoding.Latin1.GetBytes(str);
                    s.Write(b, 0, b.Length);
                }
            }
            catch { }
        }

        // =====================================================================
        // 对应 SetSendAvailable
        // =====================================================================
        private void SetSendAvailable(int sh)
        {
            for (int i = 0; i < MAX_USER; i++)
            {
                if (UserInfos[i].Client != null && UserInfos[i].shandle == sh)
                {
                    UserInfos[i].SendAvailable = true;
                    UserInfos[i].SendCheck = false;
                    UserInfos[i].CheckSendLength = 0;
                    break;
                }
            }
        }

        // 对应 DataReceiveOK
        private bool DataReceiveOK(int sh, int alen)
        {
            for (int i = 0; i < MAX_USER; i++)
            {
                if (UserInfos[i].Client != null && UserInfos[i].shandle == sh)
                {
                    if (DelphiSys.GetTickCount() - UserInfos[i].ReceiveTime < 1000)
                    {
                        UserInfos[i].ReceiveLength += alen;
                        if (UserInfos[i].ReceiveLength <= MAX_CLIENTRECEIVELENGTH) return true;
                    }
                    else
                    {
                        UserInfos[i].ReceiveLength = alen;
                        UserInfos[i].ReceiveTime = DelphiSys.GetTickCount();
                        return true;
                    }
                    return false;
                }
            }
            return false;
        }

        // 对应 ClearSendDataInfo
        private void ClearSendDataInfo()
        {
            for (int i = 0; i < MAX_USER; i++)
            {
                UserInfos[i].shandle = -1;
                UserInfos[i].Client = null;
                UserInfos[i].Stream = null;
                UserInfos[i].sendlist.Clear();
            }
        }

        // 对应 KickUser
        private void KickUser(int usrhandle)
        {
            if (usrhandle == 0) return;
            for (int i = 0; i < MAX_USER; i++)
            {
                if (UserInfos[i].Client != null && UserInfos[i].shandle == usrhandle)
                {
                    try { UserInfos[i].Client.Close(); } catch { }
                    break;
                }
            }
        }

        // =====================================================================
        // 对应 SendServerToClient
        // 1: success, 0: wait send, -1: invalid socket
        // =====================================================================
        private int SendServerToClient(TUserInfo u, string str)
        {
            int result = -1;
            if (u.Client != null)
            {
                if (!u.SendLock)
                {
                    if (!u.SendAvailable)
                    {
                        if (u.TimeOutTime < DelphiSys.GetTickCount())
                        {
                            u.SendAvailable = true;
                            u.CheckSendLength = 0;
                            UserHold = true;
                            UserHoldTime = DelphiSys.GetTickCount();
                        }
                    }
                    if (u.SendAvailable)
                    {
                        if (u.CheckSendLength >= 250)
                        {
                            if (!u.SendCheck)
                            {
                                u.SendCheck = true;
                                str = "*" + str; // send verify code..
                            }
                            if (u.CheckSendLength >= MAX_CHECKSENDLENGTH)
                            {
                                u.SendAvailable = false;
                                u.TimeOutTime = DelphiSys.GetTickCount() + 5000;
                            }
                        }
                        try
                        {
                            byte[] b = Encoding.Latin1.GetBytes(str);
                            u.Stream.Write(b, 0, b.Length);
                            u.SendLength += str.Length;
                            u.CheckSendLength += str.Length;
                            result = 1;
                        }
                        catch
                        {
                            result = -1;
                        }
                    }
                    else result = 0;
                }
                else result = 0;
            }
            return result;
        }

        // =====================================================================
        // 对应 DecodeTimerTimer（Interval=1ms，核心调度）
        // =====================================================================
        private void DecodeTimerTimer(object sender, EventArgs e)
        {
            if (_decodeBusy) return;
            try
            {
                _decodeBusy = true;
                string socstr = "";
                while (true)
                {
                    lock (_socLock)
                    {
                        if (ServerSocList.Count > 0)
                        {
                            socstr += ServerSocList[0];
                            ServerSocList.Delete(0);
                        }
                    }
                    while (true)
                    {
                        if (HUtil32.CharCount(socstr, '$') >= 1)
                        {
                            string data;
                            socstr = HUtil32.ArrestStringEx(socstr, "%", "$", out data);
                            if (data != "")
                            {
                                if (data[0] == '+') // check code
                                {
                                    if (data[1] == '-') // kick user
                                    {
                                        KickUser(HUtil32.Str_ToInt(
                                            DelphiString.Copy(data, 3, data.Length - 2), 0));
                                    }
                                    else
                                    {
                                        ServerCheckTime = DelphiSys.GetTickCount();
                                        ServerBusy = false;
                                    }
                                }
                                else
                                {
                                    string shandle;
                                    data = HUtil32.GetValidStr3(data, out shandle, new char[] { '/' });
                                    int sh = HUtil32.Str_ToInt(shandle, -1);
                                    if (sh > -1)
                                    {
                                        for (int i = 0; i < MAX_USER; i++)
                                        {
                                            if (UserInfos[i].shandle == sh)
                                            {
                                                UserInfos[i].sendlist.Add(data);
                                                break;
                                            }
                                        }
                                    }
                                }
                            }
                            else break;
                        }
                        else break;
                    }
                    lock (_socLock)
                    {
                        if (ServerSocList.Count == 0)
                        {
                            if (socstr != "") ServerSocList.Add(socstr);
                            break;
                        }
                    }
                }

                SendHoldCount = 0;
                ServerSendHolds = 0;
                LackAddrs.Clear();
                for (int i = 0; i < MAX_USER; i++)
                {
                    if (UserInfos[i].shandle > -1)
                    {
                        while (true)
                        {
                            if (UserInfos[i].sendlist.Count <= 0) break;
                            int ident = SendServerToClient(UserInfos[i], UserInfos[i].sendlist[0]);
                            if (ident >= 0)
                            {
                                if (ident == 1)
                                {
                                    UserInfos[i].sendlist.Delete(0);
                                }
                                else
                                {
                                    if (UserInfos[i].sendlist.Count > 100)
                                    {
                                        for (int j = 0; j < 50; j++)
                                            UserInfos[i].sendlist.Delete(0);
                                    }
                                    ServerSendHolds += UserInfos[i].sendlist.Count;
                                    LackAddrs.Add(UserInfos[i].RemoteAddr + " : " + UserInfos[i].sendlist.Count);
                                    SendHoldCount++;
                                    break;
                                }
                            }
                            else
                            {
                                UserInfos[i].shandle = -1;
                                try { UserInfos[i].Client?.Close(); } catch { }
                                UserInfos[i].Client = null;
                                UserInfos[i].Stream = null;
                                UserInfos[i].sendlist.Clear();
                                break;
                            }
                        }
                    }
                }

                if (DelphiSys.GetTickCount() - chktime > 2000)
                {
                    chktime = DelphiSys.GetTickCount();
                    if (ServerConnection)
                    {
                        SendToServer("%--$");
                    }
                    if (DelphiSys.GetTickCount() - ServerCheckTime > 10000)
                    {
                        ServerBusy = true;
                        CloseM2Client();
                    }
                }
            }
            catch { }
            finally { _decodeBusy = false; }

            uint ll = DelphiSys.GetTickCount() - loopstarttime;
            loopstarttime = DelphiSys.GetTickCount();
            if (ll > looptime) looptime = ll;
            Label2.Text = looptime.ToString();
            if (looptime > 50) looptime -= 50;
        }

        // =====================================================================
        // 对应 SendTimerTimer（Interval=3000）
        // =====================================================================
        private void SendTimerTimer(object sender, EventArgs e)
        {
            ActiveConnectionCount = _activeConns;
            if (UserHold)
            {
                LbHold.Text = ActiveConnectionCount + "#";
                if (DelphiSys.GetTickCount() - UserHoldTime > 3000) UserHold = false;
            }
            else
            {
                LbHold.Text = ActiveConnectionCount.ToString();
            }

            // 超时清理（60 分钟无接收）
            if (ServerConnection && !ServerBusy)
            {
                for (int i = 0; i < MAX_USER; i++)
                {
                    if (UserInfos[i].Client != null)
                    {
                        if (DelphiSys.GetTickCount() - UserInfos[i].ReceiveTime > 60u * 60u * 1000u)
                        {
                            try { UserInfos[i].Client.Close(); } catch { }
                            UserInfos[i].Client = null;
                            UserInfos[i].Stream = null;
                            UserInfos[i].shandle = -1;
                            UserInfos[i].sendlist.Clear();
                            UserInfos[i].Addr = "";
                        }
                    }
                }
            }

            if (!ServerConnection)
            {
                LbConStatue.Text = "---]   [---";
                if (DelphiSys.GetTickCount() - tryconntime > 30u * 1000u)
                {
                    tryconntime = DelphiSys.GetTickCount();
                    TryConnectM2();
                }
            }
            else
            {
                if (ServerBusy)
                {
                    LbConStatue.Text = "---]$$[---";
                }
                else
                {
                    LbConStatue.Text = "-----][-----";
                    LbLack.Text = ServerSendHolds + "/" + SendHoldCount;
                }
            }
        }

        // =====================================================================
        // 对应 Timer1Timer
        // =====================================================================
        private void Timer1Timer(object sender, EventArgs e)
        {
            if (CbShowMessages.Checked)
            {
                for (int i = 0; i < DisplayMsg.Count; i++)
                {
                    Memo.AppendText(DisplayMsg[i] + "\r\n");
                }
            }
            DisplayMsg.Clear();
        }

        // =====================================================================
        // 对应 MemoChange
        // =====================================================================
        private void MemoChange(object sender, EventArgs e)
        {
            if (Memo.Lines.Length > 200)
            {
                Memo.Clear();
            }
        }

        // =====================================================================
        // 对应 BtnRunClick
        // =====================================================================
        private void BtnRunClick(object sender, EventArgs e)
        {
            if (!ServerConnection)
            {
                SendTimer.Enabled = true;
                StartServerListener();
            }
        }

        // =====================================================================
        // 对应 CbAddrsChange
        // =====================================================================
        private void CbAddrsChange(object sender, EventArgs e)
        {
            ServerIndex = CbAddrs.SelectedIndex;
        }

        // =====================================================================
        // 对应 MemoDblClick
        // =====================================================================
        private void MemoDblClick(object sender, EventArgs e)
        {
            if (_frmShowIp == null) _frmShowIp = new FrmShowIp();
            var arr = new string[LackAddrs.Count];
            for (int i = 0; i < LackAddrs.Count; i++) arr[i] = LackAddrs[i];
            _frmShowIp.Memo.Lines = arr;
            _frmShowIp.Show();
        }

        // =====================================================================
        // 对应 FormCloseQuery
        // =====================================================================
        private void FrmMain_FormClosing(object sender, FormClosingEventArgs e)
        {
            var r = MessageBox.Show(
                "Would you want colse Sel.Chr. gate program ?",
                "Confirm",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Warning);
            if (r == DialogResult.Yes)
            {
                CloseM2Client();
                StopServerListener();
                for (int i = 0; i < MAX_USER; i++)
                {
                    try { UserInfos[i].Client?.Close(); } catch { }
                    UserInfos[i].Client = null;
                    UserInfos[i].Stream = null;
                    UserInfos[i].Addr = "";
                }
                e.Cancel = false;
            }
            else
            {
                e.Cancel = true;
            }
        }

        private void StopAll()
        {
            SendTimer.Stop();
            Timer1.Stop();
            DecodeTimer.Stop();
            StopServerListener();
            CloseM2Client();
        }

        // 跨线程往 DisplayMsg 加日志（线程安全）
        private void DisplayMsgAdd(string msg)
        {
            try
            {
                if (IsHandleCreated)
                    BeginInvoke(new Action(() => DisplayMsg.Add(msg)));
                else
                    DisplayMsg.Add(msg);
            }
            catch { }
        }
    }
}
