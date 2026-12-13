using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Logsrv.Common;
using Logsrv.Compat;
using static Logsrv.Common.Grobal2;
using static Logsrv.Common.HUtil32;
using static Logsrv.Common.MudUtil;
using static Logsrv.Common.EDCode;
using static Logsrv.Compat.DelphiSys;
using static Logsrv.Compat.DelphiString;

namespace Logsrv
{
    /// <summary>
    /// LMain.pas — TFrmMain 1:1 直译（Logsrv 日志/账号服务端主窗体）。
    /// 原 VCL TForm 改写为手写 WinForms Form；TServerSocket/TClientSocket
    /// 改写为 TcpListener/TcpClient + 异步接收线程。
    /// </summary>
    public class LMain : Form
    {
        // ==================================================================
        // 原 unit 级常量
        // ==================================================================
        private const bool KoreanVersion = false;
        private const bool ChinaVersion = false;

        private static string FIdDBDir = @"\MirData\FDB\";
        private static string WebLogDir = @"D:\Share\";
        private static string FeedIDListFile = @".\FeedIDList.txt";
        private static string FeedIPListFile = @".\FeedIPList.txt";
        private const int DEFBLOCKSIZE = 16;
        private const string ADDRTABLE = @".\!addrtable.txt";
        private const string SETUPFILE = @".\Logsrv.ini";
        private static string CountLogDir = @".\CountLog\";
        private const int MAX_PUBADDR = 60;
        private const int GATEBASEPORT = 5100;
        private static bool BoTestMode = false;
        private static bool BoEnableMakeID = true;

        // ==================================================================
        // 嵌套 record（原 TConnInfo/TRunGateInfo/TRAddr/TGateInfo/TUserInfo）
        // ==================================================================
        public class ConnInfo
        {
            public string UId = "";
            public string UAddr = "";
            public string ServerName = "";
            public int Certify;
            public bool CertifyIP;
            public bool FreeMode;
            public int OpenTime;
            public int AccountCheckTime;
            public bool Closing;
        }

        public class RunGateInfo
        {
            public string Addr = "";
            public int Port;
            public bool Enabled;
        }

        public class RAddr
        {
            public string ServerName = "";
            public string Title = "";
            public string RemoteAddr = "";
            public string PublicAddr = "";
            public int GIndex;
            public readonly RunGateInfo[] PubGates = new RunGateInfo[10];

            public RAddr()
            {
                for (int i = 0; i < 10; i++) PubGates[i] = new RunGateInfo();
            }
        }

        public class GateInfo
        {
            public TcpClient GateSocket;
            public string RemotePublicAddr = "";
            public string SocData = "";
            public TList UserList = new TList();          // list of UserInfo
            public int ConnCheckTime;
        }

        public enum ConnState { csIdPasswd, csTrySelChr, csSelChr, csTryRun, csRun }

        public class UserInfo
        {
            public string UserId = "";
            public string UserAddr = "";
            public string UserHandle = "";
            public int ClientVersion;
            public bool VersionAccept;
            public int Certification;
            public byte PayMode;
            public int IDDay;
            public int IDHour;
            public int IPDay;
            public int IPHour;
            public DateTime AccountMakeDate;
            public bool SelServerOk;
            public ConnState State = ConnState.csIdPasswd;
            public TcpClient CSocket;
            public string SocData = "";
            public int ConnectTime;
            public bool BoServerRun;
            public int LatestCmdTime;
        }

        // ==================================================================
        // 原窗体上的 VCL 控件（手写 WinForms）
        // ==================================================================
        private readonly TcpListener _gateListener;
        private bool _gateActive;
        private Thread _gateListenThread;
        private int _activeConnections;

        private System.Windows.Forms.Timer ExecTimer;
        private System.Windows.Forms.Timer Timer1;
        private System.Windows.Forms.Timer DebugTimer;
        private System.Windows.Forms.Timer StartTimer;
        private System.Windows.Forms.Timer WebLogTimer;
        private System.Windows.Forms.Timer LogTimer;
        private System.Windows.Forms.Timer CountLogTimer;
        private System.Windows.Forms.Timer MonitorTimer;

        private Panel Panel1;
        private TextBox Memo1;
        private Panel Panel2;
        private Label Label1;
        private Button BtnDump;
        private Label LbMasCount;
        private CheckBox CkLogin;
        private CheckBox CbViewLog;
        private Button BtnView;
        private Button BtnShowServerUsers;
        private Button SpeedButton1;
        private Button SpeedButton2;
        private StringGridMonitor MonitorGrid;

        // ==================================================================
        // 原 private/public 字段
        // ==================================================================
        private TDefaultMessage Def;
        private string CurrentRemotePublicAddr = "";

        // 原 public 字段
        public TList GateList = new TList();     // list of GateInfo
        public TList CertList = new TList();     // list of ConnInfo
        public TStringList ServerNameList = new TStringList();
        public TStringList ClogList = new TStringList();
        public TQuickList FeedIDList = new TQuickList();
        public TQuickList FeedIPList = new TQuickList();
        // TODO: TThreadParseList (Parse 单元) — 由其他子任务翻译
        public object LoadIPIDThread;

        // ==================================================================
        // 原 unit 级全局变量
        // ==================================================================
        public static LMain FrmMain;
        // TODO: TFileIDDB (IDDb 单元) — 由其他子任务翻译；暂用 dynamic
        public static FileIDDB FIDDB;
        public static int MagicNumber;
        public static int MaxPubAddr;
        public static int FCertification;
        public static readonly RAddr[] PubAddrTable = new RAddr[MAX_PUBADDR];
        public static string DBServerAddr = "";
        public static string FeeServerAddr = "";
        public static string LogServerAddr = "";
        public static int DBSPort, FeePort, LogPort;
        public static int ExecTime, ExecRunTime;
        public static int ReadyServerCount;
        public static TStringList PasswdLockList;
        public static int TotalUserCount;
        public static int MaxTotalUserCount;
        public static int OldMemoHeight;
        public static TStringList MsgList;
        public static TCriticalSection sLock;

        // 台湾 IDDB.pas 的 IdLoaded 是单元级全局变量，LMain 直接引用同一份。
        // C# 早期在 LMain 里重复声明成独立字段且无人赋值（恒 false），
        // 使 ExecTimerTimer 开头的 if busy or (not IdLoaded) 永远 return，ExecTimer 全程空转。
        // 改为转发到 FileIDDB 的真实标志（构造成功时置 true）。
        public static bool IdLoaded
        {
            get { return FileIDDB.IdLoaded; }
            set { FileIDDB.IdLoaded = value; }
        }
        public static int ServerCount;
        public static dynamic[] ServerUserCountArr;

        // TODO: 其他窗体单元（MasSock / FrmFindId / FAccountView / GateSet）
        public static dynamic FrmMasSoc;
        public static dynamic FrmFindUserId;
        public static dynamic FrmAccountView;
        public static dynamic FrmGateSetting;

        // ExecTimerTimer / DebugTimerTimer 的 static busy 标志
        private bool _busyExec;
        private bool _busyDebug;

        // ==================================================================
        // 内部小工具：StringGrid 替代（原 TStringGrid 的 Cells[x,y]）
        // ==================================================================
        // 原 TStringGrid 的 Cells[x,y] 替代：继承 DataGridView，保留 [col,row] 索引器与 RowCount
        private class StringGridMonitor : DataGridView
        {
            public StringGridMonitor()
            {
                ReadOnly = true;
                AllowUserToAddRows = false;
                RowHeadersVisible = false;
                ColumnHeadersVisible = false;
                ColumnCount = 6;
                RowCount = 2;
                // DFM ColWidths = (62,40,39,60,40,36)
                int[] widths = { 62, 40, 39, 60, 40, 36 };
                for (int i = 0; i < widths.Length && i < Columns.Count; i++)
                {
                    Columns[i].Width = widths[i];
                    Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
                }
            }
            public new string this[int col, int row]
            {
                get
                {
                    if (row < 0 || row >= RowCount || col < 0 || col >= ColumnCount) return "";
                    object v = Rows[row].Cells[col].Value;
                    return v == null ? "" : v.ToString();
                }
                set
                {
                    if (row < 0 || col < 0) return;
                    while (ColumnCount <= col) ColumnCount++;
                    while (RowCount <= row) RowCount++;
                    Rows[row].Cells[col].Value = value;
                }
            }
        }

        // ==================================================================
        // 构造函数（手写控件 + 末尾调用 FormCreate）
        // ==================================================================
        public LMain()
        {
            FrmMain = this;
            // --- 窗体（对齐 LMain.dfm）---
            Text = "LogIn Server (ID/Passwd)";
            ClientSize = new Size(295, 203);
            BackColor = SystemColors.Control;
            Font = new Font("MS Sans Serif", 8.25f);
            StartPosition = FormStartPosition.CenterScreen;

            // --- Panel1（alClient, clTeal, BevelOuter=bvNone）---
            Panel1 = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Teal,
                BorderStyle = BorderStyle.None,
                Text = " "
            };

            // MonitorGrid（alClient, TStringGrid）
            MonitorGrid = new StringGridMonitor { Dock = DockStyle.Fill };

            // --- Panel2（alTop, Height=39, ParentColor=True→clTeal）---
            Panel2 = new Panel
            {
                Dock = DockStyle.Top,
                Height = 39,
                BackColor = Color.Teal,
                Text = " "
            };
            CkLogin = new CheckBox
            {
                Text = "Login (0)",
                Location = new Point(8, 1),
                Size = new Size(65, 17),
                AutoSize = false,
                Enabled = false
            };
            CbViewLog = new CheckBox
            {
                Text = "View Log",
                Location = new Point(56, 22),
                Size = new Size(73, 17),
                AutoSize = false
            };
            SpeedButton2 = new Button
            {
                Text = "#",
                Location = new Point(121, 2),
                Size = new Size(15, 16),
                FlatStyle = FlatStyle.Flat
            };
            SpeedButton1 = new Button
            {
                Text = "ID Tool",
                Location = new Point(148, 2),
                Size = new Size(42, 17),
                FlatStyle = FlatStyle.Flat
            };
            BtnView = new Button
            {
                Text = "ID-View",
                Location = new Point(200, 2),
                Size = new Size(39, 16),
                FlatStyle = FlatStyle.Flat
            };
            BtnShowServerUsers = new Button
            {
                Text = "Shw-Sv",
                Location = new Point(241, 2),
                Size = new Size(42, 16),
                FlatStyle = FlatStyle.Flat
            };
            Label1 = new Label { Text = "00", Location = new Point(8, 24), AutoSize = true };
            LbMasCount = new Label { Text = "LbMasCount", Location = new Point(131, 24), Size = new Size(60, 13), AutoSize = false };

            Panel2.Controls.Add(CkLogin);
            Panel2.Controls.Add(CbViewLog);
            Panel2.Controls.Add(SpeedButton2);
            Panel2.Controls.Add(SpeedButton1);
            Panel2.Controls.Add(BtnView);
            Panel2.Controls.Add(BtnShowServerUsers);
            Panel2.Controls.Add(Label1);
            Panel2.Controls.Add(LbMasCount);

            // BtnDump（DFM 坐标 Left=568,Top=2 超出 Panel1 宽度，按原样放置）
            BtnDump = new Button
            {
                Text = "Dump",
                Location = new Point(568, 2),
                Size = new Size(57, 17)
            };

            // Panel1.Dock 顺序：先 Add Fill(MonitorGrid)，再 Add Top(Panel2)，最后绝对定位 BtnDump
            Panel1.Controls.Add(MonitorGrid);
            Panel1.Controls.Add(Panel2);
            Panel1.Controls.Add(BtnDump);

            // --- Memo1（alTop, Height=39, Fixedsys）---
            Memo1 = new TextBox
            {
                Multiline = true,
                Dock = DockStyle.Top,
                Height = 39,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = false,
                ReadOnly = true,
                HideSelection = false,
                Font = new Font("Fixedsys", 8.25f)
            };

            // Form.Dock 顺序：先 Add Fill(Panel1)，再 Add Top(Memo1)
            Controls.Add(Panel1);
            Controls.Add(Memo1);

            // 事件绑定
            BtnDump.Click += (s, e) => BtnDumpClick(s, e);
            SpeedButton1.Click += (s, e) => SpeedButton1Click(s, e);
            BtnView.Click += (s, e) => BtnViewClick(s, e);
            BtnShowServerUsers.Click += (s, e) => BtnShowServerUsersClick(s, e);
            SpeedButton2.Click += (s, e) => SpeedButton2Click(s, e);
            Memo1.DoubleClick += (s, e) => Memo1DblClick(s, e);
            FormClosing += LMain_FormClosing;

            // 定时器
            ExecTimer = new System.Windows.Forms.Timer();
            ExecTimer.Interval = 1;   // 对齐 LMain.dfm:163  ExecTimer.Interval = 1（Enabled=False，由 StartTimer 收尾时启用）
            ExecTimer.Tick += (s, e) => ExecTimerTimer(s, e);
            Timer1 = new System.Windows.Forms.Timer();
            Timer1.Interval = 100;   // 对齐 LMain.dfm:168  Timer1 未写 Interval，VCL TTimer 默认 100
            Timer1.Tick += (s, e) => Timer1Timer(s, e);
            DebugTimer = new System.Windows.Forms.Timer();
            DebugTimer.Tick += (s, e) => DebugTimerTimer(s, e);
            StartTimer = new System.Windows.Forms.Timer();
            StartTimer.Tick += (s, e) => StartTimerTimer(s, e);
            WebLogTimer = new System.Windows.Forms.Timer();
            WebLogTimer.Interval = 60000;   // 对齐 LMain.dfm:186  WebLogTimer.Interval = 60000
            WebLogTimer.Tick += (s, e) => WebLogTimerTimer(s, e);
            LogTimer = new System.Windows.Forms.Timer();
            LogTimer.Interval = 100;   // 对齐 LMain.dfm:191  LogTimer 未写 Interval，VCL TTimer 默认 100
            LogTimer.Tick += (s, e) => LogTimerTimer(s, e);
            CountLogTimer = new System.Windows.Forms.Timer();
            CountLogTimer.Interval = 300000;   // 对齐 LMain.dfm:197  CountLogTimer.Interval = 300000
            CountLogTimer.Tick += (s, e) => CountLogTimerTimer(s, e);
            MonitorTimer = new System.Windows.Forms.Timer();
            MonitorTimer.Interval = 3000;   // 对齐 LMain.dfm:203  MonitorTimer.Interval = 3000
            MonitorTimer.Tick += (s, e) => MonitorTimerTimer(s, e);
            // 台湾 LMain.dfm 只有 8 个定时器（ExecTimer / Timer1 / DebugTimer / StartTimer /
            // WebLogTimer / LogTimer / CountLogTimer / MonitorTimer），没有一个叫 ReloadFeedTimer 的组件；
            // 原版只在 LMain.pas 里留了一个空方法 ReloadFeedTimerTimer（方法体 //LoadFeedList (FALSE); 被注释掉）。
            // 这里不创建组件，只保留下面的空方法，与台湾一致。

            // GSocket 监听（端口 5500）
            _gateListener = new TcpListener(IPAddress.Any, 5500);

            FormCreate(null, EventArgs.Empty);
        }

        private void LMain_FormClosing(object sender, FormClosingEventArgs e)
        {
            CanCloseQuery(out bool canClose);
            if (!canClose) e.Cancel = true;
            else FormDestroy(sender, e);
        }

        // ==================================================================
        // 原 unit 级函数（实现区）
        // ==================================================================
        public static int GetCertification()
        {
            FCertification++;
            if (FCertification >= (int)0x7FFFFFFF) FCertification = 2;
            return FCertification;
        }

        public static void MakeDefMsg(ref TDefaultMessage DMsg, ushort msg, int llong, ushort atag, ushort nseries)
        {
            DMsg.Ident = msg;
            DMsg.Recog = llong;
            DMsg.Tag = atag;
            DMsg.Series = nseries;
        }

        private static void WriteUserCountLog(string str)
        {
            string IntTo_Str(int val) => val < 10 ? "0" + IntToStr(val) : IntToStr(val);

            if (str == "") return;

            ushort ayear, amon, aday, ahour, amin, asec, amsec;
            DecodeDate(DelphiSys.Now, out ayear, out amon, out aday);
            DecodeTime(DelphiSys.Now, out ahour, out amin, out asec, out amsec);

            string dirname = CountLogDir + IntToStr(ayear) + "-" + IntTo_Str(amon);
            if (!Directory.Exists(dirname))
            {
                try { Directory.CreateDirectory(dirname); } catch { }
            }
            string flname = Path.Combine(dirname,
                IntToStr(ayear) + "-" + IntTo_Str(amon) + "-" + IntToStr(aday) + ".txt");

            try
            {
                using (var w = new StreamWriter(flname, true, Encoding.Default))
                {
                    w.WriteLine(str + "\t" + DateTime.Now.ToLongTimeString());
                }
            }
            catch { }
        }

        public static void ShowMsg(string msgstr)
        {
            try
            {
                sLock.Enter();
                MsgList.Add(msgstr);
            }
            finally
            {
                sLock.Leave();
            }
        }

        public static void SendSocket(TcpClient socket, string uhandle, string data)
        {
            try
            {
                if (socket == null || !socket.Connected) return;
                // 台湾为 Socket.SendText(...)（AnsiString 字节原样发送）。data 由 EncodeMessage/EncodeString 产出，
                // 是字节语义串，按 Latin-1 取字节与 AnsiString 完全等价；改用 ASCII 会静默丢字节。
                byte[] buf = Ansi.Latin1.GetBytes("%" + uhandle + "/#" + data + "!$");
                socket.GetStream().Write(buf, 0, buf.Length);
            }
            catch { }
        }

        public static void LoadAddressTable()
        {
            for (int i = 0; i < MAX_PUBADDR; i++) PubAddrTable[i] = new RAddr();

            TStringList strlist = new TStringList();
            if (File.Exists(ADDRTABLE))
            {
                strlist.LoadFromFile(ADDRTABLE);
                int n = 0;
                for (int i = 0; i < strlist.Count; i++)
                {
                    string str = strlist[i];
                    if (str == "") continue;
                    if (str[0] == ';') continue;
                    string serverstr, data, privateaddr, publicaddr;
                    str = GetValidStr3(str, out serverstr, new char[] { ' ' });
                    str = GetValidStr3(str, out data, new char[] { ' ' });
                    str = GetValidStr3(str, out privateaddr, new char[] { ' ' });
                    str = GetValidStr3(str, out publicaddr, new char[] { ' ' });
                    str = DelphiString.Trim(str);
                    if (data != "" && privateaddr != "" && publicaddr != "" && n < MAX_PUBADDR)
                    {
                        PubAddrTable[n].ServerName = serverstr;
                        PubAddrTable[n].Title = data;
                        PubAddrTable[n].RemoteAddr = privateaddr;
                        PubAddrTable[n].PublicAddr = publicaddr;
                        int maxg = 0;
                        while (str != "")
                        {
                            if (maxg > 9) break;
                            str = GetValidStr3(str, out data, new char[] { ' ' });
                            if (data != "")
                            {
                                if (data[0] == '*')
                                {
                                    data = DelphiString.Copy(data, 2, data.Length - 1);
                                    PubAddrTable[n].PubGates[maxg].Enabled = false;
                                }
                                else
                                {
                                    PubAddrTable[n].PubGates[maxg].Enabled = true;
                                }
                                string portstr;
                                portstr = GetValidStr3(data, out data, new char[] { ':' });
                                PubAddrTable[n].PubGates[maxg].Addr = data;
                                PubAddrTable[n].PubGates[maxg].Port = Logsrv.Common.HUtil32.Str_ToInt(portstr, 0);
                                PubAddrTable[n].GIndex = 0;
                                maxg++;
                            }
                            str = DelphiString.Trim(str);
                        }
                        n++;
                    }
                }
                MaxPubAddr = n;
            }

            if (FrmMain != null) FrmMain.LoadServerNames();
        }

        public static void SaveAddressTable()
        {
            TStringList strlist = new TStringList();
            strlist.Add(";No space allowed");
            strlist.Add(fmStr(";Server", 15) + fmStr("Title", 15) + fmStr("Remote", 17) + fmStr("Public", 17) + "Gates...");
            for (int i = 0; i < MaxPubAddr; i++)
            {
                string str = fmStr(PubAddrTable[i].ServerName, 15) +
                             fmStr(PubAddrTable[i].Title, 15) +
                             fmStr(PubAddrTable[i].RemoteAddr, 17) +
                             fmStr(PubAddrTable[i].PublicAddr, 17);
                for (int j = 0; j < 10; j++)
                {
                    if (PubAddrTable[i].PubGates[j].Addr != "")
                    {
                        string str2 = PubAddrTable[i].PubGates[j].Addr;
                        if (!PubAddrTable[i].PubGates[j].Enabled) str2 = "*" + str2;
                        str2 = str2 + ":" + IntToStr(PubAddrTable[i].PubGates[j].Port);
                        str = str + fmStr(str2, 17);
                    }
                    else break;
                }
                strlist.Add(str);
            }
            strlist.SaveToFile(ADDRTABLE);
        }

        public static bool IsValidGateAddr(string addr)
        {
            for (int i = 0; i < MaxPubAddr; i++)
            {
                if (PubAddrTable[i].RemoteAddr == addr) return true;
            }
            return false;
        }

        public static string GetPublicAddr(string raddr)
        {
            string result = raddr;
            for (int i = 0; i < MaxPubAddr; i++)
            {
                if (PubAddrTable[i].RemoteAddr == raddr)
                {
                    result = PubAddrTable[i].PublicAddr;
                    break;
                }
            }
            return result;
        }

        public static string GetUserGateAddr(string svname, string addr, ref int port)
        {
            string result = "";
            for (int i = 0; i < MaxPubAddr; i++)
            {
                if (PubAddrTable[i].ServerName == svname && PubAddrTable[i].PublicAddr == addr)
                {
                    int mg = 0;
                    for (int j = 0; j < 10; j++)
                    {
                        if (PubAddrTable[i].PubGates[j].Addr != "" && PubAddrTable[i].PubGates[j].Enabled) mg++;
                    }
                    if (mg > 0)
                    {
                        int n = PubAddrTable[i].GIndex;
                        bool flag = false;
                        for (int j = n + 1; j < 10; j++)
                        {
                            if (PubAddrTable[i].PubGates[j].Addr != "" && PubAddrTable[i].PubGates[j].Enabled)
                            {
                                PubAddrTable[i].GIndex = j;
                                flag = true;
                                break;
                            }
                        }
                        if (!flag)
                        {
                            for (int j = 0; j <= n; j++)
                            {
                                if (PubAddrTable[i].PubGates[j].Addr != "" && PubAddrTable[i].PubGates[j].Enabled)
                                {
                                    PubAddrTable[i].GIndex = j;
                                    break;
                                }
                            }
                        }
                        n = PubAddrTable[i].GIndex;
                        port = PubAddrTable[i].PubGates[n].Port;
                        result = PubAddrTable[i].PubGates[n].Addr;
                    }
                    break;
                }
            }
            return result;
        }

        // ==================================================================
        // TFrmMain 方法实现
        // ==================================================================
        private void FormCreate(object sender, EventArgs e)
        {
            FIDDB = null;
            MsgList = new TStringList();
            sLock = new TCriticalSection();

            TIniFile ini = new TIniFile(SETUPFILE);
            if (ini != null)
            {
                DBServerAddr = ini.ReadString("server", "DBServer", "5.5.1.3");
                FeeServerAddr = ini.ReadString("server", "FeeServer", "5.5.1.3");
                LogServerAddr = ini.ReadString("server", "LogServer", "5.5.1.3");
                DBSPort = ini.ReadInteger("server", "DBSPort", 16300);
                FeePort = ini.ReadInteger("server", "FeePort", 16301);
                LogPort = ini.ReadInteger("server", "LogPort", 16302);
                FIdDBDir = ini.ReadString("DB", "IdDir", FIdDBDir);
                // 现场 LogSrv.ini 把值写成 IDDir='.\IDDB\'（两端带单引号）。Delphi 的
                // TIniFile.ReadString 也不剥引号，原版能跑只是因为 ini 本来就没引号；
                // 这里只做防御性剥离，保证带引号的配置同样能定位到真实库路径。
                if (FIdDBDir != null && FIdDBDir.Length >= 2)
                {
                    string q1 = FIdDBDir.Substring(0, 1);
                    string q2 = FIdDBDir.Substring(FIdDBDir.Length - 1);
                    if ((q1 == "'" && q2 == "'") || (q1 == "\"" && q2 == "\""))
                        FIdDBDir = FIdDBDir.Substring(1, FIdDBDir.Length - 2);
                }
                // 配置里是相对路径（如 '.\IDDB\'）。相对路径按进程工作目录解析，而单文件
                // exe 经快捷方式、计划任务或从其它目录拉起时，工作目录并不等于 exe 所在目录，
                // 于是 .\IDDB\Id.DB 定位失败 → FileIDDB 构造抛异常 → FIDDB 恒为 null →
                // 登录链 if (FIDDB != null && FIDDB.OpenWr()) 全程短路 → success 保持 0 →
                // 客户端一律显示「ID 不存在」。这里统一按 exe 目录绝对化，消除这一条静默失败路径。
                if (FIdDBDir != null && FIdDBDir.Length > 0 && !System.IO.Path.IsPathRooted(FIdDBDir))
                    FIdDBDir = System.IO.Path.GetFullPath(
                        System.IO.Path.Combine(AppContext.BaseDirectory, FIdDBDir));
                ReadyServerCount = ini.ReadInteger("server", "ReadyServers", 0);
                WebLogDir = ini.ReadString("server", "WebLogDir", WebLogDir);
                CountLogDir = ini.ReadString("server", "CountLogDir", CountLogDir);
                FeedIDListFile = ini.ReadString("server", "FeedIDList", FeedIDListFile);
                FeedIPListFile = ini.ReadString("server", "FeedIPList", FeedIPListFile);

                string str = ini.ReadString("Server", "TestServer", "FALSE");
                BoTestMode = (CompareText(str, "TRUE") == 0);

                str = ini.ReadString("Server", "EnableMakingID", "TRUE");
                BoEnableMakeID = (CompareText(str, "TRUE") == 0);
            }
            else
            {
                MessageBox.Show("Fatal error expected.");
            }

            PasswdLockList = new TStringList();

            // GSocket: Active := FALSE; Port := 5500; Active := TRUE;
            try
            {
                _gateListener.Start();
                _gateActive = true;
                _gateListenThread = new Thread(GateListenLoop) { IsBackground = true };
                _gateListenThread.Start();
            }
            catch (Exception ex)
            {
                Memo1Append("GSocket start fail: " + ex.Message);
            }

            FCertification = 1;
            MagicNumber = 1;
            OldMemoHeight = Memo1.ClientSize.Height;

            GateList = new TList();
            CertList = new TList();
            ServerNameList = new TStringList();
            ClogList = new TStringList();
            FeedIDList = new TQuickList();
            FeedIPList = new TQuickList();

            // TODO: LoadIPIDThread := TThreadParseList.Create;
            LoadIPIDThread = null;

            LoadAddressTable();
            //LoadFeedList (TRUE);

            MonitorGrid[0, 0] = "ServerName";
            MonitorGrid[1, 0] = "UserCount";
            MonitorGrid[2, 0] = "Status";
            MonitorGrid[3, 0] = "ServerName";
            MonitorGrid[4, 0] = "UserCount";
            MonitorGrid[5, 0] = "Status";

            // 启动定时器
            Timer1.Enabled = true;
            WebLogTimer.Enabled = true;
            LogTimer.Enabled = true;
            CountLogTimer.Enabled = true;
            MonitorTimer.Enabled = true;
            StartTimer.Enabled = true;
        }

        private void FormDestroy(object sender, EventArgs e)
        {
            try
            {
                _gateActive = false;
                try { _gateListener?.Stop(); } catch { }

                if (FIDDB != null) { try { FIDDB.Close(); } catch { } }
                // TODO: FrmMasSoc.Finialize();
                try
                {
                    for (int i = 0; i < GateList.Count; i++)
                    {
                        var ginfo = (GateInfo)GateList[i];
                        ginfo.UserList.Clear();
                        try { ginfo.GateSocket?.Close(); } catch { }
                    }
                }
                catch { }

                GateList?.Clear();
                CertList?.Clear();
                ServerNameList?.Clear();
                ClogList?.Clear();
                PasswdLockList?.Clear();
                sLock?.Leave();
                //LoadIPIDThread.Free;
            }
            catch { }
        }

        private void CanCloseQuery(out bool canClose)
        {
            DialogResult r = MessageBox.Show("Would you terminate Login-Server ?",
                "Confirm", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
            canClose = (r == DialogResult.OK);
        }

        private void Memo1Append(string line)
        {
            if (IsDisposed) return;
            if (Memo1.InvokeRequired)
            {
                try { Memo1.Invoke(new Action<string>(Memo1Append), line); } catch { }
                return;
            }
            Memo1.AppendText(line + "\r\n");
        }

        // ---- GSocket accept/read 线程 ----
        private void GateListenLoop()
        {
            while (_gateActive)
            {
                TcpClient client;
                try { client = _gateListener.AcceptTcpClient(); }
                catch { break; }
                try { GSocketClientConnect(client); }
                catch { try { client.Close(); } catch { } }
            }
        }

        private void GateReadLoop(TcpClient client, GateInfo ginfo)
        {
            var buf = new byte[4096];
            try
            {
                var stream = client.GetStream();
                while (_gateActive && client.Connected)
                {
                    int n = stream.Read(buf, 0, buf.Length);
                    if (n == 0) break;
                    // 台湾原文是 SocData := SocData + Socket.ReceiveText（AnsiString，字节原样，不做任何转换）。
                    // ASCII 解码会把所有 >0x7F 的字节压成 '?'，网关一旦在此通道带上中文字节（服务器名、地址别名）就会永久损坏；
                    // 按 Latin-1 逐字节映射保持原字节，与 MasSock 的 FileEnc 口径一致，界面显示处再套 Ansi.BytesToUi。
                    string text = Ansi.Latin1.GetString(buf, 0, n);
                    GSocketClientRead(client, text);
                }
            }
            catch { }
            finally
            {
                try { GSocketClientDisconnect(client); } catch { }
            }
        }

        private void GSocketClientConnect(TcpClient Socket)
        {
            if (!ExecTimer.Enabled)
            {
                try { Socket.Close(); } catch { }
                return;
            }
            var ginfo = new GateInfo
            {
                GateSocket = Socket,
                RemotePublicAddr = "",
                SocData = "",
                UserList = new TList(),
                ConnCheckTime = Environment.TickCount
            };
            try
            {
                try
                {
                    var ep = Socket.Client.RemoteEndPoint as IPEndPoint;
                    if (ep != null) ginfo.RemotePublicAddr = GetPublicAddr(ep.Address.ToString());
                }
                catch { }

                sLock.Enter();
                GateList.Add(ginfo);
                Interlocked.Increment(ref _activeConnections);
            }
            finally
            {
                sLock.Leave();
            }
            var t = new Thread(() => GateReadLoop(Socket, ginfo)) { IsBackground = true };
            t.Start();
        }

        private void GSocketClientDisconnect(TcpClient Socket)
        {
            try
            {
                sLock.Enter();
                for (int i = 0; i < GateList.Count; i++)
                {
                    var ginfo = (GateInfo)GateList[i];
                    if (ginfo.GateSocket == Socket)
                    {
                        for (int j = 0; j < ginfo.UserList.Count; j++)
                        {
                            var u = (UserInfo)ginfo.UserList[j];
                            if (CbViewLog.Checked) Memo1Append("Close : " + u.UserAddr);
                        }
                        ginfo.UserList.Clear();
                        try { ginfo.GateSocket?.Close(); } catch { }
                        GateList.Delete(i);
                        Interlocked.Decrement(ref _activeConnections);
                        break;
                    }
                }
            }
            finally
            {
                sLock.Leave();
            }
        }

        private void GSocketClientRead(TcpClient Socket, string receiveText)
        {
            try
            {
                sLock.Enter();
                for (int i = 0; i < GateList.Count; i++)
                {
                    var ginfo = (GateInfo)GateList[i];
                    if (ginfo.GateSocket == Socket)
                    {
                        ginfo.SocData += receiveText;
                        break;
                    }
                }
            }
            finally
            {
                sLock.Leave();
            }
        }

        private void LoadFeedList(bool bofast)
        {
            // 原实现整段被注释，保持空实现
        }

        public void LoadServerNames()
        {
            ServerNameList.Clear();
            for (int i = 0; i < MaxPubAddr; i++)
            {
                bool flag = true;
                for (int j = 0; j < ServerNameList.Count; j++)
                {
                    if (ServerNameList[j] == PubAddrTable[i].ServerName) flag = false;
                }
                if (flag) ServerNameList.Add(PubAddrTable[i].ServerName);
            }
        }

        private bool IsDoubbleConnection(string uid)
        {
            for (int i = 0; i < CertList.Count; i++)
            {
                if (((ConnInfo)CertList[i]).UId == uid) return true;
            }
            return false;
        }

        private void MarkCertListClose(string uid)
        {
            for (int i = 0; i < CertList.Count; i++)
            {
                var pc = (ConnInfo)CertList[i];
                if (pc.UId == uid && !pc.Closing)
                {
                    // TODO: FrmMasSoc.SendNamedServerMsg(pc.ServerName, ISM_CANCELADMISSION, pc.Uid + "/" + IntToStr(pc.Certify));
                    try { FrmMasSoc?.SendNamedServerMsg(pc.ServerName, ISM_CANCELADMISSION, pc.UId + "/" + IntToStr(pc.Certify)); } catch { }
                    pc.OpenTime = Environment.TickCount;
                    pc.Closing = true;
                }
            }
        }

        private void CheckCertListTimeOuts()
        {
            for (int i = CertList.Count - 1; i >= 0; i--)
            {
                var pc = (ConnInfo)CertList[i];
                if (pc.Closing)
                {
                    if (Environment.TickCount - pc.OpenTime > 5 * 1000)
                    {
                        CertList.Delete(i);
                    }
                }
            }
        }

        private void CheckAccountExpire()
        {
            for (int i = CertList.Count - 1; i >= 0; i--)
            {
                var pc = (ConnInfo)CertList[i];
                if (!pc.Closing && !BoTestMode)
                {
                    if (!pc.FreeMode)
                    {
                        if (Environment.TickCount - pc.AccountCheckTime > 60 * 60 * 1000)
                        {
                            pc.AccountCheckTime = Environment.TickCount;
                            if (!CheckAccountAvailable(pc.UId, pc.UAddr))
                            {
                                try { FrmMasSoc?.SendNamedServerMsg(pc.ServerName, ISM_ACCOUNTEXPIRED, pc.UId + "/" + IntToStr(pc.Certify)); } catch { }
                                CertList.Delete(i);
                            }
                        }
                    }
                }
            }
        }

        private void AddCertify(string uid, string uaddr, int cert, bool ipmode, bool freemode)
        {
            var pci = new ConnInfo
            {
                UId = uid,
                UAddr = uaddr,
                Certify = cert,
                CertifyIP = ipmode,
                FreeMode = freemode,
                OpenTime = Environment.TickCount,
                AccountCheckTime = Environment.TickCount,
                Closing = false
            };
            CertList.Add(pci);
        }

        private void ModifyCertify(int cert, string svname, bool freemode)
        {
            for (int i = 0; i < CertList.Count; i++)
            {
                var pc = (ConnInfo)CertList[i];
                if (pc.Certify == cert)
                {
                    pc.ServerName = svname;
                    pc.FreeMode = freemode;
                    break;
                }
            }
        }

        private void DelCertify(int cert)
        {
            for (int i = 0; i < CertList.Count; i++)
            {
                if (((ConnInfo)CertList[i]).Certify == cert)
                {
                    CertList.Delete(i);
                    break;
                }
            }
        }

        private bool IsValidCertification(int cert)
        {
            for (int i = 0; i < CertList.Count; i++)
            {
                var pc = (ConnInfo)CertList[i];
                if (pc.Certify == cert)
                {
                    if (!pc.Closing) return true;
                    break;
                }
            }
            return false;
        }

        public bool CheckAccountAvailable(string uid, string uaddr)
        {
            try
            {
                sLock.Enter();
                if (FeedIDList.FFind(uid) >= 0 || FeedIPList.FFind(uaddr) >= 0) return true;
                return false;
            }
            finally
            {
                sLock.Leave();
            }
        }

        public void CertifyCloseUser(string uid, int cert)
        {
            for (int i = CertList.Count - 1; i >= 0; i--)
            {
                var pc = (ConnInfo)CertList[i];
                if (pc.UId == uid || pc.Certify == cert)
                {
                    try { FrmMasSoc?.SendNamedServerMsg(pc.ServerName, ISM_CANCELADMISSION, pc.UId + "/" + IntToStr(pc.Certify)); } catch { }
                    CertList.Delete(i);
                }
            }
        }

        private bool KickOffSocket(UserInfo puser)
        {
            bool result = false;
            try
            {
                sLock.Enter();
                for (int i = 0; i < GateList.Count; i++)
                {
                    var ginfo = (GateInfo)GateList[i];
                    for (int j = 0; j < ginfo.UserList.Count; j++)
                    {
                        if (puser == ginfo.UserList[j])
                        {
                            if (CbViewLog.Checked) Memo1Append("Kick  : " + puser.UserAddr);
                            SendKickUser(ginfo.GateSocket, puser.UserHandle);
                            ginfo.UserList.Delete(j);
                            result = true;
                            return result;
                        }
                    }
                }
            }
            finally
            {
                sLock.Leave();
            }
            return result;
        }

        private void SendKickUser(TcpClient Socket, string uhandle)
        {
            try
            {
                if (Socket == null || !Socket.Connected) return;
                byte[] buf = Ansi.Latin1.GetBytes("%+-" + uhandle + "$");   // 台湾 Socket.SendText，字节原样
                Socket.GetStream().Write(buf, 0, buf.Length);
            }
            catch { }
        }

        private void ReceiveCheckCode(TcpClient asocket)
        {
            try
            {
                if (asocket != null && asocket.Connected)
                {
                    byte[] buf = Ansi.Latin1.GetBytes("%++$");   // 台湾 asocket.SendText，字节原样
                    asocket.GetStream().Write(buf, 0, buf.Length);
                }
            }
            catch { }
        }

        public bool AlreadyUsing(string uid)
        {
            try
            {
                sLock.Enter();
                for (int i = 0; i < GateList.Count; i++)
                {
                    var ginfo = (GateInfo)GateList[i];
                    for (int j = 0; j < ginfo.UserList.Count; j++)
                    {
                        var puinfo = (UserInfo)ginfo.UserList[j];
                        if (puinfo.Certification != 0)
                        {
                            if (puinfo.UserId == uid) return true;
                        }
                    }
                }
            }
            finally
            {
                sLock.Leave();
            }
            return false;
        }

        // ---------- StartTimer / ExecTimer ----------
        private void StartTimerTimer(object sender, EventArgs e)
        {
            StartTimer.Enabled = false;
            Memo1Append("1) Loading...");
            Application.DoEvents();

            // 对齐台湾 LMain.pas 的  FIdDb := TFileIdDB.Create (FIdDBDir + 'Id.DB')；
            // 构造内部只做 LoadIndexs / BuildIndex（与 IDDB.pas 的 Create 一致），不长期持有句柄。
            // 之前这行被 TODO 掉并直接置 nil，导致 FIDDB 恒为 null：Dump 取不到 DBFileName，
            // 且所有 if (FIDDB != null && FIDDB.OpenWr()) 分支（建号/改密/改资料）全部走空。
            try
            {
                FIDDB = new FileIDDB(FIdDBDir + "Id.DB");
            }
            catch (Exception ex)
            {
                FIDDB = null;
                Memo1Append("FIdDb create failure: " + ex.Message);
            }

            Memo1Append("2) Waiting Server Connections..");
            while (true)
            {
                Application.DoEvents();
                if (DelphiApp.Terminated) return;
                // 对齐 MasSock.pas:154 ConnectionReadyOk = (ServerList.Count >= ReadyServerCount)。
                // FrmMasSoc 由 Program.Main 按 dpr 的 Application.CreateForm 创建；
                // dynamic 下 "?.ConnectionReadyOk" 缺括号会被当成属性访问而静默失败，故显式判空 + 带括号调用。
                bool ready = false;
                try { if (FrmMasSoc != null) ready = (bool)FrmMasSoc.ConnectionReadyOk(); } catch { }
                if (ready) break;
                Sleep(1);
            }
            Memo1Append("3) Well Started..");
            ExecTimer.Enabled = true;
        }

        private void ExecTimerTimer(object sender, EventArgs e)
        {
            if (_busyExec || !IdLoaded) return;
            try
            {
                try
                {
                    ExecTime = Environment.TickCount;
                    _busyExec = true;
                    int n = 0;
                    while (true)
                    {
                        if (n >= GateList.Count) break;
                        var ginfo = (GateInfo)GateList[n];
                        if (ginfo.SocData != "")
                        {
                            DecodeGateData(ginfo);
                            CurrentRemotePublicAddr = ginfo.RemotePublicAddr;
                            int i = 0;
                            while (true)
                            {
                                if (i >= ginfo.UserList.Count) break;
                                var puinfo = (UserInfo)ginfo.UserList[i];
                                if (puinfo.SocData != "") DecodeUserData(puinfo);
                                i++;
                            }
                        }
                        n++;
                    }
                    if (ExecRunTime < ExecTime) ExecRunTime = Environment.TickCount - ExecTime;
                    if (ExecRunTime > 100) ExecRunTime -= 100;
                }
                catch
                {
                    Memo1Append("Exception !!!!!!!!!!!!!");
                }
            }
            finally
            {
                _busyExec = false;
            }
        }

        private void Timer1Timer(object sender, EventArgs e)
        {
            Label1.Text = IntToStr(ExecRunTime);
            CkLogin.Checked = _gateActive && _activeConnections > 0;
            CkLogin.Text = "Login (" + IntToStr(_activeConnections) + ")";
            LbMasCount.Text = IntToStr(TotalUserCount) + "/" + IntToStr(MaxTotalUserCount);

            if (Memo1.Lines.Length > 2000) Memo1.Clear();

            try
            {
                sLock.Enter();
                for (int i = 0; i < MsgList.Count; i++) Memo1Append(MsgList[i]);
                MsgList.Clear();
            }
            finally
            {
                sLock.Leave();
            }

            int idx = 0;
            while (true)
            {
                if (idx >= PasswdLockList.Count) break;
                int objTime = 0;
                var o = PasswdLockList.Objects[idx];
                if (o is int) objTime = (int)o;
                if (Environment.TickCount - objTime > 60 * 1000) PasswdLockList.Delete(idx);
                else idx++;
            }

            CheckCertListTimeOuts();
            CheckAccountExpire();
        }

        private bool IsLockIP(string ip)
        {
            for (int i = 0; i < PasswdLockList.Count; i++)
            {
                if (PasswdLockList[i] == ip) return true;
            }
            return false;
        }

        private void LockIP(string ip)
        {
            PasswdLockList.AddObject(ip, Environment.TickCount);
        }

        // ---------- DecodeGateData ----------
        private void DecodeGateData(GateInfo ginfo)
        {
            try
            {
                int errcount = 0;
                while (true)
                {
                    if (Logsrv.Common.HUtil32.CharCount(ginfo.SocData, '$') <= 0) break;
                    string msg;
                    ginfo.SocData = ArrestStringEx(ginfo.SocData, "%", "$", out msg);
                    if (msg != "")
                    {
                        char tag = msg[0];
                        msg = DelphiString.Copy(msg, 2, msg.Length - 1);
                        switch (tag)
                        {
                            case '-':
                                ReceiveCheckCode(ginfo.GateSocket);
                                ginfo.ConnCheckTime = Environment.TickCount;
                                break;
                            case 'O':
                            {
                                string str, data;
                                data = GetValidStr3(msg, out str, new char[] { '/' });
                                string shandle = str;
                                string addr = data;
                                ReceiveOpenUser(shandle, addr, ginfo);
                                break;
                            }
                            case 'X':
                            {
                                string shandle = msg;
                                ReceiveCloseUser(shandle, ginfo);
                                break;
                            }
                            case 'A':
                            {
                                string shandle, data;
                                data = GetValidStr3(msg, out shandle, new char[] { '/' });
                                ReceiveSendData(shandle, ginfo, data);
                                break;
                            }
                        }
                    }
                    else
                    {
                        if (errcount >= 1) ginfo.SocData = "";
                        errcount++;
                    }
                }
            }
            catch
            {
                Memo1Append("Exception DecodeGateData !!!!!!!!!!!!!");
            }
        }

        private void ReceiveOpenUser(string uhandle, string usraddr, GateInfo ginfo)
        {
            for (int i = 0; i < ginfo.UserList.Count; i++)
            {
                var puinfo = (UserInfo)ginfo.UserList[i];
                if (puinfo.UserHandle == uhandle)
                {
                    puinfo.UserAddr = usraddr;
                    puinfo.UserId = "";
                    puinfo.Certification = 0;
                    puinfo.SocData = "";
                    puinfo.ConnectTime = Environment.TickCount;
                    puinfo.LatestCmdTime = Environment.TickCount;
                    return;
                }
            }
            var puser = new UserInfo
            {
                UserId = "",
                UserAddr = usraddr,
                UserHandle = uhandle,
                ClientVersion = 0,
                VersionAccept = false,
                Certification = 0,
                State = ConnState.csIdPasswd,
                CSocket = ginfo.GateSocket,
                SocData = "",
                ConnectTime = Environment.TickCount,
                LatestCmdTime = Environment.TickCount,
                BoServerRun = false
            };
            ginfo.UserList.Add(puser);
            if (CbViewLog.Checked) Memo1Append("Open  : " + usraddr);
        }

        private void ReceiveCloseUser(string uhandle, GateInfo ginfo)
        {
            for (int i = 0; i < ginfo.UserList.Count; i++)
            {
                var p = (UserInfo)ginfo.UserList[i];
                if (p.UserHandle == uhandle)
                {
                    if (CbViewLog.Checked) Memo1Append("Close : " + p.UserAddr);
                    if (!p.SelServerOk) DelCertify(p.Certification);
                    ginfo.UserList.Delete(i);
                    break;
                }
            }
        }

        private void ReceiveSendData(string uhandle, GateInfo ginfo, string data)
        {
            for (int i = 0; i < ginfo.UserList.Count; i++)
            {
                var p = (UserInfo)ginfo.UserList[i];
                if (p.UserHandle == uhandle)
                {
                    if (p.SocData.Length < 4096) p.SocData += data;
                    break;
                }
            }
        }

        private void DecodeUserData(UserInfo puser)
        {
            try
            {
                int errcount = 0;
                while (puser.SocData != "")
                {
                    if (Logsrv.Common.HUtil32.CharCount(puser.SocData, '!') <= 0) break;
                    string msg;
                    puser.SocData = ArrestStringEx(puser.SocData, "#", "!", out msg);
                    if (msg != "")
                    {
                        if (msg.Length >= DEFBLOCKSIZE + 1)
                        {
                            msg = DelphiString.Copy(msg, 2, msg.Length - 1);
                            DecodeLogMessages(msg, puser);
                        }
                    }
                    else
                    {
                        if (errcount >= 1) puser.SocData = "";
                        errcount++;
                    }
                }
            }
            catch
            {
                Memo1Append("Exception DecodeUserData !!!!!!!!!!!!!");
            }
        }

        // ---------- LoginGetIdPasswd ----------
        private void LoginGetIdPasswd(UserInfo puser, string body)
        {
            int idx, runport, ididx, ipidx, idaval, ipaval;
            string str, uid, passwd, runaddr;
            int success;
            FileIDDB.FIdRcd ircd = default; // FIdRcd
            TDefaultMessage msg = default;
            bool boneededitaccount, ipmode;
            dynamic ue = null; // TUserEntryInfo

            str = DecodeString(body);
            passwd = GetValidStr3(str, out uid, new char[] { '/' });
            success = 0;
            boneededitaccount = false;

            // TODO: 原 with FIdDb do ... OpenWr/Find/GetRecord/SetRecord/Close
            try
            {
                if (FIDDB != null && FIDDB.OpenWr())
                {
                    idx = FIDDB.Find(uid);
                    if (idx >= 0)
                    {
                        ircd = default;
                        int gr = FIDDB.GetRecord(idx, out ircd);
                        if (gr >= 0)
                        {
                            if ((int)ircd.Block.PasswdFail < 5 ||
                                (Environment.TickCount - (int)ircd.Block.PasswdFailTime > 60 * 1000))
                            {
                                if (passwd == ircd.Block.UInfo.Password.Value)
                                {
                                    ircd.Block.PasswdFail = 0;
                                    if (string.IsNullOrEmpty(ircd.Block.UInfo.UserName.Value) ||
                                        string.IsNullOrEmpty(ircd.Block.UAdd.Quiz2.Value))
                                    {
                                        ue = ircd.Block.UInfo;
                                        boneededitaccount = true;
                                    }
                                    puser.AccountMakeDate = DateTime.FromOADate(SolveDouble(ircd.MakeRcdDateTime));
                                    success = 1;
                                }
                                else
                                {
                                    ircd.Block.PasswdFail = ircd.Block.PasswdFail + 1;
                                    ircd.Block.PasswdFailTime = (uint)Environment.TickCount;
                                    success = -1;
                                }
                                FIDDB.SetRecord(idx, ircd);
                            }
                            else
                            {
                                success = -2;
                                ircd.Block.PasswdFailTime = (uint)Environment.TickCount;
                                FIDDB.SetRecord(idx, ircd);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Memo1Append("LoginGetIdPasswd FDb: " + ex.Message);
            }
            finally
            {
                try { FIDDB?.Close(); } catch { }
            }

            if (success == 1)
            {
                if (IsDoubbleConnection(uid))
                {
                    MarkCertListClose(uid);
                    success = -3;
                }
            }

            if (boneededitaccount)
            {
                msg = MakeDefaultMsg(SM_NEEDUPDATE_ACCOUNT, 0, 0, 0, 0);
                // TODO: EncodeBuffer(@ue, sizeof(TUserEntryInfo)) — 待 IDDB/MfdbDef 提供序列化
                SendSocket(puser.CSocket, puser.UserHandle, EncodeMessage(msg));
            }

            if (success == 1)
            {
                puser.UserId = uid;
                puser.Certification = GetCertification();
                puser.SelServerOk = false;

                try
                {
                    sLock.Enter();
                    ididx = FeedIDList.FFind(puser.UserId);
                    ipidx = FeedIPList.FFind(puser.UserAddr);
                    idaval = 0;
                    ipaval = 0;
                    ipmode = false;
                    if (ididx >= 0) idaval = (int)FeedIDList.Objects[ididx];
                    if (ipidx >= 0)
                    {
                        ipaval = (int)FeedIPList.Objects[ipidx];
                        ipmode = true;
                    }
                }
                finally
                {
                    sLock.Leave();
                }

                if (ididx >= 0 || ipidx >= 0) puser.PayMode = 1;
                else puser.PayMode = 0;

                puser.IDDay = LoWord(idaval);
                puser.IDHour = HiWord(idaval);
                puser.IPDay = LoWord(ipaval);
                puser.IPHour = HiWord(ipaval);

                if (puser.PayMode == 0)
                    msg = MakeDefaultMsg(SM_PASSOK_SELECTSERVER, 0, 0, 0, 0);
                else
                    msg = MakeDefaultMsg(SM_PASSOK_SELECTSERVER, idaval, LoWord(ipaval), HiWord(ipaval), 0);

                SendSocket(puser.CSocket, puser.UserHandle, EncodeMessage(msg));

                AddCertify(uid, puser.UserAddr, puser.Certification, ipmode, false);

                WriteConLog("LOGIN", uid, puser.UserAddr);
            }
            else
            {
                msg = MakeDefaultMsg(SM_PASSWD_FAIL, success, 0, 0, 0);
                SendSocket(puser.CSocket, puser.UserHandle, EncodeMessage(msg));
            }
        }

        private void LoginGetSelectServer(UserInfo puser, string body)
        {
            string svname;
            int runport = 0;
            TDefaultMessage msg = default;
            bool freemode;

            svname = DecodeString(body);
            if (puser.UserId != "" && svname != "" && IsValidCertification(puser.Certification))
            {
                if (CbViewLog.Checked) Memo1Append("Server : " + svname + " " + CurrentRemotePublicAddr);
                string runaddr = GetUserGateAddr(svname, CurrentRemotePublicAddr, ref runport);
                if (runaddr != "" && runport > 0)
                {
                    puser.SelServerOk = true;
                    freemode = false;

                    int availabletype = 5;
                    if (puser.IDHour > 0) availabletype = 2;
                    if (puser.IPHour > 0) availabletype = 4;
                    if (puser.IPDay > 0) availabletype = 3;
                    if (puser.IDDay > 0) availabletype = 1;

                    if (KoreanVersion)
                    {
                        if (svname == "沙場伺服器" || svname == "BongWangServer" || svname == "混沌伺服器")
                        {
                            if (DateTime.Now < DateTime.FromOADate(CalcDay(puser.AccountMakeDate.ToOADate(), 20)))
                            {
                                puser.PayMode = 2;
                                freemode = true;
                            }
                        }
                    }

                    bool valid = false;
                    try { valid = (bool)(FrmMasSoc?.IsValidServerLimitiation(svname) ?? false); } catch { }
                    if (valid)
                    {
                        ModifyCertify(puser.Certification, svname, freemode);
                        try
                        {
                            FrmMasSoc?.SendNamedServerMsg(svname, ISM_PASSWDSUCCESS,
                                puser.UserId + "/" + IntToStr(puser.Certification) + "/" +
                                IntToStr(puser.PayMode) + "/" + IntToStr(availabletype) + "/" +
                                puser.UserAddr + "/" + IntToStr(puser.ClientVersion));
                        }
                        catch { }

                        msg = MakeDefaultMsg(SM_SELECTSERVER_OK, puser.Certification, 0, 0, 0);
                        SendSocket(puser.CSocket, puser.UserHandle,
                            EncodeMessage(msg) + EncodeString(runaddr + "/" + IntToStr(runport) + "/" + IntToStr(puser.Certification)));
                    }
                    else
                    {
                        DelCertify(puser.Certification);
                        msg = MakeDefaultMsg(SM_STARTFAIL, 0, 0, 0, 0);
                        SendSocket(puser.CSocket, puser.UserHandle, EncodeMessage(msg));
                    }
                }
            }
        }

        // 台湾 LMain.pas:1224  procedure TFrmMain.WriteLog (cmd: string; ue: TUserEntryInfo; ua: TUserEntryAddInfo);
        // 参数必须是强类型：写成 dynamic 时 (string)ue.EMail 会在运行期抛
        // InvalidCastException "Cannot convert type 'ShortString40' to 'string'"，
        // 且异常被 DecodeLogMessages 的 catch 吞成「Exception DecodeLogMessages 2002」。
        public void WriteLog(string cmd, TUserEntryInfo ue, TUserEntryAddInfo ua)
        {
            ushort ayear, amon, aday;
            DecodeDate(DelphiSys.Now, out ayear, out amon, out aday);
            string monstr = @".\ChrLog\" + IntToStr(ayear) + "-" + IntToStr(amon);
            if (!Directory.Exists(monstr))
            {
                try { Directory.CreateDirectory(monstr); } catch { }
            }
            string flname;
            if (aday < 10) flname = Path.Combine(monstr, "Id_0" + IntToStr(aday) + ".log");
            else flname = Path.Combine(monstr, "Id_" + IntToStr(aday) + ".log");

            string line = "*" + cmd + "* " +
                fmStr2(ue.LoginId.Value, 11) +
                fmStr2("\"" + ue.Password.Value + "\"", 13) +
                fmStr2(ue.UserName.Value, 21) +
                fmStr2(ue.SSNo.Value, 15) +
                fmStr2(ue.Phone.Value, 15) +
                fmStr2(ue.Quiz.Value, 21) +
                fmStr2(ue.Answer.Value, 13) +
                fmStr2(ue.EMail.Value, 41) +
                fmStr2(ua.Quiz2.Value, 21) +
                fmStr2(ua.Answer2.Value, 13) +
                fmStr2(ua.Birthday.Value, 11) +
                fmStr2(ua.MobilePhone.Value, 14) +
                "[" + DateTime.Now.ToLongTimeString();
            try
            {
                File.AppendAllText(flname, line + "\r\n", Encoding.Default);
            }
            catch { }
        }

        public void WriteConLog(string cmd, string uid, string addr)
        {
            ClogList.Add(fmStr2(cmd, 6) +
                         fmStr2(uid, 11) +
                         fmStr2(addr, 16) +
                         "[" + DateTime.Now.ToLongTimeString());
        }

        private void LoginGetNewUser(UserInfo puser, string body)
        {
            TUserEntryInfo ue = default;
            TUserEntryAddInfo ua = default;
            int idx, size1, success;
            string uestr, uastr;
            FileIDDB.FIdRcd rcd = default; // FIdRcd
            TDefaultMessage msg = default;
            bool bovalid;

            success = -1;
            // 台湾 LMain.pas:1282  size1 := UpInt (sizeof(TUserEntryInfo) * 4 / 3)
            // sizeof(TUserEntryInfo)=148 → 148*4/3 = 197.33 → 198 字符；ua 段 101 字节 → 135 字符。
            // Pascal 的 '/' 是实数除法，C# 必须写 3.0；写成 3 会整除得 197，切分点整体左移 1 字符，
            // 后续两段 DecodeBuffer 全部错位。客户端 MirSocket.SendNewAccount 也按 198/135 拼包。
            size1 = UpInt(FileIDDB.SizeOf<TUserEntryInfo>() * 4.0 / 3);
            bovalid = false;
            uestr = DelphiString.Copy(body, 1, size1);
            uastr = DelphiString.Copy(body, size1 + 1, body.Length - size1);
            if (uestr != "" && uastr != "")
            {
                // 台湾 LMain.pas:1287-1288
                //   DecodeBuffer (uestr, @ue, sizeof(TUserEntryInfo));
                //   DecodeBuffer (uastr, @ua, sizeof(TUserEntryAddInfo));
                byte[] ueBuf = new byte[FileIDDB.SizeOf<TUserEntryInfo>()];
                byte[] uaBuf = new byte[FileIDDB.SizeOf<TUserEntryAddInfo>()];
                EDCode.DecodeBuffer(uestr, ueBuf, ueBuf.Length);
                EDCode.DecodeBuffer(uastr, uaBuf, uaBuf.Length);
                ue = MemoryMarshal.Read<TUserEntryInfo>(ueBuf);
                ua = MemoryMarshal.Read<TUserEntryAddInfo>(uaBuf);
                try
                {
                    // 台湾 LMain.pas:1289-1295：ChinaVersion 走 IsValidFileName，否则 IsValidUserName
                    if (ChinaVersion) bovalid = IsValidFileName(ue.LoginId.Value);
                    else bovalid = IsValidUserName(ue.LoginId.Value);
                }
                catch { }
                if (bovalid)
                {
                    try
                    {
                        if (FIDDB != null && FIDDB.OpenWr())
                        {
                            idx = FIDDB.Find(ue.LoginId.Value);
                            if (idx < 0)
                            {
                                // 台湾 LMain.pas:1302-1308
                                //   FillChar (rcd, sizeof(FIdRcd), #0);
                                //   rcd.Block.UInfo := ue; rcd.Block.UAdd := ua; rcd.Key := ue.LoginId;
                                //   if rcd.Key <> '' then if AddRecord (rcd) then success := 1;
                                rcd = default;
                                rcd.Block.UInfo = ue;
                                rcd.Block.UAdd = ua;
                                rcd.Key = ue.LoginId;
                                if (rcd.Key.Value != "")
                                {
                                    if (FIDDB.AddRecord(rcd)) success = 1;
                                }
                            }
                            else success = 0; // 已存在
                        }
                    }
                    finally
                    {
                        try { FIDDB?.Close(); } catch { }
                    }
                }
            }
            else
            {
                Memo1Append("[AddNewUser Fail] " + uestr + "/" + uastr);
            }

            if (success == 1)
            {
                WriteLog("new", ue, ua);
                msg = MakeDefaultMsg(SM_NEWID_SUCCESS, 0, 0, 0, 0);
            }
            else
            {
                msg = MakeDefaultMsg(SM_NEWID_FAIL, success, 0, 0, 0);
            }
            SendSocket(puser.CSocket, puser.UserHandle, EncodeMessage(msg));
        }

        private void LoginGetUpdateUser(UserInfo puser, string body)
        {
            TUserEntryInfo ue = default;
            TUserEntryAddInfo ua = default;
            int idx, size1, success;
            string uestr, uastr;
            FileIDDB.FIdRcd rcd = default;
            TDefaultMessage msg = default;

            // 台湾 LMain.pas:1340-1346（与 LoginGetNewUser 同构，切分点 198/135 字符）
            size1 = UpInt(FileIDDB.SizeOf<TUserEntryInfo>() * 4.0 / 3);
            uestr = DelphiString.Copy(body, 1, size1);
            uastr = DelphiString.Copy(body, size1 + 1, body.Length - size1);
            byte[] ueBuf = new byte[FileIDDB.SizeOf<TUserEntryInfo>()];
            byte[] uaBuf = new byte[FileIDDB.SizeOf<TUserEntryAddInfo>()];
            EDCode.DecodeBuffer(uestr, ueBuf, ueBuf.Length);
            EDCode.DecodeBuffer(uastr, uaBuf, uaBuf.Length);
            ue = MemoryMarshal.Read<TUserEntryInfo>(ueBuf);
            ua = MemoryMarshal.Read<TUserEntryAddInfo>(uaBuf);
            success = -1;
            // 台湾 LMain.pas:1348  if (puser.UserId = ue.LoginId) and IsValidUserName (ue.LoginId) then
            if (puser.UserId == ue.LoginId.Value && IsValidUserName(ue.LoginId.Value))
            {
                try
                {
                    if (FIDDB != null && FIDDB.OpenWr())
                    {
                        idx = FIDDB.Find(ue.LoginId.Value);
                        if (idx >= 0)
                        {
                            rcd = default;
                            int gr = FIDDB.GetRecord(idx, out rcd);
                            if (gr >= 0)
                            {
                                // 台湾 LMain.pas:1355-1357
                                //   rcd.Block.UInfo := ue; rcd.Block.UAdd := ua; SetRecord (idx, rcd);
                                rcd.Block.UInfo = ue;
                                rcd.Block.UAdd = ua;
                                FIDDB.SetRecord(idx, rcd);
                                success = 1;
                            }
                        }
                        else success = 0; // 없음
                    }
                }
                finally
                {
                    try { FIDDB?.Close(); } catch { }
                }
            }
            if (success == 1)
            {
                WriteLog("upg", ue, ua);
                msg = MakeDefaultMsg(SM_UPDATEID_SUCCESS, 0, 0, 0, 0);
            }
            else
            {
                msg = MakeDefaultMsg(SM_UPDATEID_FAIL, success, 0, 0, 0);
            }
            SendSocket(puser.CSocket, puser.UserHandle, EncodeMessage(msg));
        }

        // usrid / passwd / new passwd
        private void LoginChangePasswd(UserInfo puser, string body)
        {
            int idx;
            string str, uid, passwd, newpass;
            int success;
            FileIDDB.FIdRcd ircd = default;
            // 台湾 LMain.pas:1386-1387  ue: TUserEntryInfo; ua: TUserEntryAddInfo;
            TUserEntryInfo ue = default;
            TUserEntryAddInfo ua = default;
            TDefaultMessage msg = default;

            str = DecodeString(body);
            str = GetValidStr3(str, out uid, new char[] { '\t' });
            newpass = GetValidStr3(str, out passwd, new char[] { '\t' });
            success = 0;
            try
            {
                if (FIDDB != null && FIDDB.OpenWr() && newpass.Length >= 3)
                {
                    idx = FIDDB.Find(uid);
                    if (idx >= 0)
                    {
                        ircd = default;
                        int gr = FIDDB.GetRecord(idx, out ircd);
                        if (gr >= 0)
                        {
                            if ((int)ircd.Block.PasswdFail >= 5 ||
                                (Environment.TickCount - (int)ircd.Block.PasswdFailTime > 3 * 60 * 1000))
                            {
                                if (passwd == ircd.Block.UInfo.Password.Value)
                                {
                                    ircd.Block.PasswdFail = 0;
                                    ircd.Block.UInfo.Password.Value = newpass;
                                    success = 1;
                                }
                                else
                                {
                                    ircd.Block.PasswdFail = ircd.Block.PasswdFail + 1;
                                    ircd.Block.PasswdFailTime = (uint)Environment.TickCount;
                                    success = -1;
                                }
                                FIDDB.SetRecord(idx, ircd);
                            }
                            else
                            {
                                success = -2;
                                if (Environment.TickCount < (int)ircd.Block.PasswdFailTime)
                                {
                                    ircd.Block.PasswdFailTime = (uint)Environment.TickCount;
                                    FIDDB.SetRecord(idx, ircd);
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                try { FIDDB?.Close(); } catch { }
            }

            if (success == 1)
            {
                msg = MakeDefaultMsg(SM_CHGPASSWD_SUCCESS, 0, 0, 0, 0);
                // 台湾 LMain.pas:1427-1432
                //   FillChar (ue, sizeof(TUserEntryInfo), #0); FillChar (ua, sizeof(TUserEntryAddInfo), #0);
                //   ue.LoginId := uid; ue.Password := passwd;
                //   ue.UserName := '-> "' + newpass + '"'; ue.SSNo := puser.UserAddr;
                ue = default;
                ua = default;
                ue.LoginId.Value = uid;
                ue.Password.Value = passwd;
                ue.UserName.Value = "-> \"" + newpass + "\"";
                ue.SSNo.Value = puser.UserAddr;
                WriteLog("chg", ue, ua);
            }
            else
            {
                msg = MakeDefaultMsg(SM_CHGPASSWD_FAIL, success, 0, 0, 0);
            }
            SendSocket(puser.CSocket, puser.UserHandle, EncodeMessage(msg));
        }

        private bool DecodeLogMessages(string data, UserInfo puser)
        {
            void SendVersionFail()
            {
                var m = MakeDefaultMsg(SM_VERSION_FAIL, 0, 0, 0, 0);
                SendSocket(puser.CSocket, puser.UserHandle, EncodeMessage(m));
            }

            TDefaultMessage msg;
            string head, body;
            head = DelphiString.Copy(data, 1, DEFBLOCKSIZE);
            body = DelphiString.Copy(data, DEFBLOCKSIZE + 1, data.Length - DEFBLOCKSIZE);
            msg = DecodeMessage(head);

            try
            {
                switch (msg.Ident)
                {
                    case CM_PROTOCOL:
                        if (msg.Recog < VERSION_NUMBER) SendVersionFail();
                        else
                        {
                            puser.ClientVersion = msg.Recog;
                            puser.VersionAccept = true;
                        }
                        break;
                    case CM_IDPASSWORD:
                        if (puser.UserId == "") LoginGetIdPasswd(puser, body);
                        else KickOffSocket(puser);
                        break;
                    case CM_SELECTSERVER:
                        if (!puser.SelServerOk) LoginGetSelectServer(puser, body);
                        break;
                    case CM_ADDNEWUSER:
                        if (BoEnableMakeID)
                        {
                            if (Environment.TickCount - puser.LatestCmdTime > 5 * 1000)
                            {
                                puser.LatestCmdTime = Environment.TickCount;
                                LoginGetNewUser(puser, body);
                            }
                            else Memo1Append("[Hacker Attack] ADDNEWACCOUNT " + puser.UserId + "/" + puser.UserAddr);
                        }
                        break;
                    case CM_UPDATEUSER:
                        if (Environment.TickCount - puser.LatestCmdTime > 5 * 1000)
                        {
                            puser.LatestCmdTime = Environment.TickCount;
                            LoginGetUpdateUser(puser, body);
                        }
                        else Memo1Append("[Hacker Attack] UPDATEUSER " + puser.UserId + "/" + puser.UserAddr);
                        break;
                    case CM_CHANGEPASSWORD:
                        if (puser.UserId == "")
                        {
                            if (Environment.TickCount - puser.LatestCmdTime > 5 * 1000)
                            {
                                puser.LatestCmdTime = Environment.TickCount;
                                LoginChangePasswd(puser, body);
                            }
                            else Memo1Append("[Hacker Attack] CHANGEPASSWORD " + puser.UserId + "/" + puser.UserAddr);
                        }
                        else
                        {
                            puser.UserId = "";
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                Memo1Append("Exception DecodeLogMessages " + IntToStr(msg.Ident) + " " + ex.Message);
            }
            return true;
        }

        private void Memo1DblClick(object sender, EventArgs e)
        {
            try { FrmGateSetting?.Execute(); } catch { }
            LoadServerNames();
        }

        private void DebugTimerTimer(object sender, EventArgs e)
        {
            // 原实现首行即 exit
            return;
            // 以下为原代码（不可达），保留结构 1:1
            if (_busyDebug) return;
            _busyDebug = true;
            while (true)
            {
                Application.DoEvents();
                if (DelphiApp.Terminated) return;
            }
            // ReSharper disable once FunctionNeverReturns
            _busyDebug = false;
        }

        private void SpeedButton1Click(object sender, EventArgs e)
        {
            try { FrmFindUserId?.Show(); } catch { }
        }

        private void BtnViewClick(object sender, EventArgs e)
        {
            try
            {
                sLock.Enter();
                // TODO: FrmAccountView.ListBox1.Items.Assign(FeedIDList) / ListBox2
                try { FrmAccountView?.ListBox1?.Items?.Assign(FeedIDList); } catch { }
                try { FrmAccountView?.ListBox2?.Items?.Assign(FeedIPList); } catch { }
            }
            finally
            {
                sLock.Leave();
            }
            try { FrmAccountView?.Show(); } catch { }
        }

        private void BtnShowServerUsersClick(object sender, EventArgs e)
        {
            for (int i = 0; i < ServerCount; i++)
            {
                var s = ServerUserCountArr[i];
                Memo1Append(Ansi.BytesToUi((string)s.ServerName) + " " +
                            IntToStr((int)s.CurrentUser) + "/" +
                            IntToStr((int)s.MaxUser));
            }
        }

        public void MakeApply_ID_List(TQuickList idlist)
        {
            try
            {
                sLock.Enter();
                FeedIDList.Clear();
                FeedIDList.Assign(idlist);
            }
            finally
            {
                sLock.Leave();
            }
        }

        public void MakeApply_IP_List(TQuickList iplist)
        {
            try
            {
                sLock.Enter();
                FeedIPList.Clear();
                FeedIPList.Assign(iplist);
            }
            finally
            {
                sLock.Leave();
            }
        }

        // 台湾 LMain.pas:1777-1780 原文：
        //   procedure TFrmMain.ReloadFeedTimerTimer(Sender: TObject);
        //   begin
        //      //LoadFeedList (FALSE);
        //   end;
        // 方法体整段被注释，且 dfm 无对应 Timer 组件 —— 是原版自带的死代码。
        // 为保持 1:1，方法保留（无调用者），组件不创建。
        private void ReloadFeedTimerTimer(object sender, EventArgs e)
        {
            //LoadFeedList (FALSE);
        }

        private void ApplyUserPrivateInfo(string str)
        {
            string tag = DelphiString.Trim(DelphiString.Copy(str, 1, 5));
            str = DelphiString.Copy(str, 6, str.Length);

            if (CompareText(tag, "*ch1*") == 0)
            {
                string uid = DelphiString.Trim(DelphiString.Copy(str, 1, 11)); str = DelphiString.Copy(str, 12, str.Length);
                string quiz = DelphiString.Trim(DelphiString.Copy(str, 1, 21)); str = DelphiString.Copy(str, 22, str.Length);
                string answer = DelphiString.Trim(DelphiString.Copy(str, 1, 13)); str = DelphiString.Copy(str, 14, str.Length);
                string quiz2 = DelphiString.Trim(DelphiString.Copy(str, 1, 21)); str = DelphiString.Copy(str, 22, str.Length);
                string answer2 = DelphiString.Trim(DelphiString.Copy(str, 1, 13)); str = DelphiString.Copy(str, 14, str.Length);
                string uname = DelphiString.Trim(DelphiString.Copy(str, 1, 21)); str = DelphiString.Copy(str, 22, str.Length);
                //string birthday = DelphiString.Trim(DelphiString.Copy(str, 1, 15)); str = DelphiString.Copy(str, 16, str.Length);
                string phone = DelphiString.Trim(DelphiString.Copy(str, 1, 15)); str = DelphiString.Copy(str, 16, str.Length);
                string email = DelphiString.Trim(DelphiString.Copy(str, 1, 26));

                bool flag = false;
                FileIDDB.FIdRcd rcd = default;
                try
                {
                    if (FIDDB != null && FIDDB.OpenWr())
                    {
                        int idx = FIDDB.Find(uid);
                        if (idx >= 0)
                        {
                            int gr = FIDDB.GetRecord(idx, out rcd);
                            if (gr >= 0)
                            {
                                var ue = rcd.Block.UInfo;
                                var ua = rcd.Block.UAdd;
                                ue.UserName.Value = uname;
                                ue.Phone.Value = phone;
                                ue.Quiz.Value = quiz;
                                ue.Answer.Value = answer;
                                ue.EMail.Value = email;
                                ua.Quiz2.Value = quiz2;
                                ua.Answer2.Value = answer2;
                                rcd.Block.UInfo = ue;
                                rcd.Block.UAdd = ua;
                                FIDDB.SetRecord(idx, rcd);
                                flag = true;
                            }
                        }
                    }
                }
                finally
                {
                    try { FIDDB?.Close(); } catch { }
                }
                if (!flag) Memo1Append(uid + "Record not found..  update fail");
            }

            if (CompareText(tag, "*chg*") == 0)
            {
                string uid = DelphiString.Trim(DelphiString.Copy(str, 1, 11)); str = DelphiString.Copy(str, 12, str.Length);
                string passwd;
                CaptureString(str, out passwd);

                bool flag = false;
                FileIDDB.FIdRcd rcd = default;
                try
                {
                    if (FIDDB != null && FIDDB.OpenWr())
                    {
                        int idx = FIDDB.Find(uid);
                        if (idx >= 0)
                        {
                            int gr = FIDDB.GetRecord(idx, out rcd);
                            if (gr >= 0)
                            {
                                var ue = rcd.Block.UInfo;
                                ue.Password.Value = passwd;
                                rcd.Block.UInfo = ue;
                                FIDDB.SetRecord(idx, rcd);
                                flag = true;
                            }
                        }
                    }
                }
                finally
                {
                    try { FIDDB?.Close(); } catch { }
                }
                if (!flag) Memo1Append(uid + "Record not found..  update fail");
            }
        }

        private void WebLogTimerTimer(object sender, EventArgs e)
        {
            string flname = WebLogDir + "InfoChg.txt";
            if (File.Exists(flname))
            {
                try
                {
                    TStringList strlist = new TStringList();
                    strlist.LoadFromFile(flname);
                    for (int i = 0; i < strlist.Count; i++)
                    {
                        string str = DelphiString.Trim(strlist[i]);
                        if (str != "") ApplyUserPrivateInfo(str);
                    }
                }
                catch
                {
                    Memo1Append(flname + " Update failure.");
                }
                try { File.Delete(flname); } catch { }
            }
        }

        private void BtnDumpClick(object sender, EventArgs e)
        {
            // 1:1 对齐 LMain.pas:1950-1995
            //   FileOpen(DBFileName, fmOpenRead or fmShareDenyNone) -> FileSeek(0)
            //   -> FileRead(FDBHeader) -> 循环 MaxCount 次 FileRead(FIdRcd)
            //   未删除记录拼成 "*new* " + 8 个 FmStr2 + "[" + TimeToStr(Time)
            // 注意 EMail 宽度此处是 26（台湾原文第 1977 行），与 WriteLog 里的 41 不同，不可混用。
            TStringList strlist = new TStringList();
            if (FIDDB != null)
            {
                try
                {
                    using (FileStream fs = new FileStream((string)FIDDB.DBFileName,
                        FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        fs.Seek(0, SeekOrigin.Begin);
                        if (FileIDDB.ReadStruct(fs, out FileIDDB.FDBHeader header))
                        {
                            for (int i = 0; i < header.MaxCount; i++)
                            {
                                if (FileIDDB.ReadStruct(fs, out FileIDDB.FIdRcd rcd))
                                {
                                    if (!rcd.Deleted)
                                    {
                                        var ue = rcd.Block.UInfo;
                                        strlist.Add("*new* " +
                                            fmStr2(ue.LoginId.Value, 11) +
                                            fmStr2("\"" + ue.Password.Value + "\"", 13) +
                                            fmStr2(ue.UserName.Value, 21) +
                                            fmStr2(ue.SSNo.Value, 15) +
                                            fmStr2(ue.Phone.Value, 15) +
                                            fmStr2(ue.Quiz.Value, 21) +
                                            fmStr2(ue.Answer.Value, 13) +
                                            fmStr2(ue.EMail.Value, 26) +
                                            "[" + DateTime.Now.ToLongTimeString());
                                    }
                                }
                                else
                                {
                                    break;
                                }

                                Application.DoEvents();
                                if (DelphiApp.Terminated)
                                {
                                    Close();
                                    return;
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // 与台湾一致：读失败不抛出，仍落盘已有内容
                }
            }
            strlist.SaveToFile("IDDump.txt");
        }

        private void LogTimerTimer(object sender, EventArgs e)
        {
            if (ClogList.Count > 0)
            {
                ushort ayear, amon, aday;
                DecodeDate(DelphiSys.Now, out ayear, out amon, out aday);
                string monstr = @".\ConLog\" + IntToStr(ayear) + "-" + IntToStr(amon);
                if (!Directory.Exists(monstr))
                {
                    try { Directory.CreateDirectory(monstr); } catch { }
                }
                string flname;
                if (aday < 10) flname = Path.Combine(monstr, "Con_0" + IntToStr(aday) + ".log");
                else flname = Path.Combine(monstr, "Con_" + IntToStr(aday) + ".log");

                try
                {
                    using (var w = new StreamWriter(flname, true, Encoding.Default))
                    {
                        for (int i = 0; i < ClogList.Count; i++) w.WriteLine(ClogList[i]);
                    }
                }
                catch { }
                ClogList.Clear();
            }
        }

        private void MonitorTimerTimer(object sender, EventArgs e)
        {
            int svcCount = 0;
            dynamic svcList = null;
            try { svcList = FrmMasSoc?.ServerList; svcCount = svcList != null ? svcList.Count : 0; } catch { }

            if ((svcCount / 2) < 2) MonitorGrid.RowCount = 2;
            else MonitorGrid.RowCount = (svcCount / 2) + 1 + (svcCount % 2);

            for (int i = 0; i < svcCount; i++)
            {
                int jump = (i % 2) * 3;
                dynamic info = svcList[i];
                // ServerName 是 Latin-1 字节语义串（网关上报的 GBK 原字节），直接赋给表格会显示成乱码，
                // 显示前统一用 BytesToUi 还原为汉字；下面的空串判断与比较仍按原字节串进行。
                string svname = Ansi.BytesToUi((string)info.ServerName);
                if (svname != "")
                {
                    if ((int)info.ServerIndex == 99)
                        MonitorGrid[jump, 1 + i / 2] = svname + " [DB]";
                    else
                        MonitorGrid[jump, 1 + i / 2] = svname + " " + IntToStr((int)info.ServerIndex);
                    MonitorGrid[jump + 1, 1 + i / 2] = IntToStr((int)info.UserCount);
                    if (Environment.TickCount - (int)info.CheckTime < 30 * 1000)
                        MonitorGrid[jump + 2, 1 + i / 2] = "Good";
                    else
                        MonitorGrid[jump + 2, 1 + i / 2] = "Timeout";
                }
                else
                {
                    MonitorGrid[jump, 1 + i / 2] = "-";
                    MonitorGrid[jump + 1, 1 + i / 2] = "-";
                    MonitorGrid[jump + 2, 1 + i / 2] = "-";
                }
            }
        }

        private void CountLogTimerTimer(object sender, EventArgs e)
        {
            WriteUserCountLog(IntToStr(TotalUserCount) + "/" + IntToStr(MaxTotalUserCount));
            MaxTotalUserCount = 0;
        }

        private void SpeedButton2Click(object sender, EventArgs e)
        {
            if (Memo1.ClientSize.Height == OldMemoHeight)
                Memo1.ClientSize = new Size(Memo1.ClientSize.Width, OldMemoHeight * 4);
            else
                Memo1.ClientSize = new Size(Memo1.ClientSize.Width, OldMemoHeight);
        }
    }
}
