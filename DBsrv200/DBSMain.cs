using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using DBServer.Common;

namespace DBServer
{
    /// <summary>
    /// DBSMain.pas — TFrmDBSrv 主窗体 1:1 直译
    /// 监听端口 6000，接收 M2Server 的角色数据加载/保存请求
    /// 协议: #certify/bodycc!
    /// </summary>
    public class FrmDBSrv : Form
    {
        // ---- 目录变量（与 Delphi 对齐）----
        public string FDBDir = ".\\MirData\\FDB\\";
        public string FHumDBDir = ".\\MirData\\FDB\\";
        public string FFeeDBDir = ".\\MirData\\FDB\\";
        public string FDBBackupDir = ".\\MirData\\Backup\\";
        public string ConnectDir = ".\\MirData\\Connect\\";
        public string LogDir = ".\\MirData\\Log\\";
        public string LogBaseDir = ".\\MirData\\Log\\";

        // ---- 统计计数器 ----
        public static int ReceiveCount = 0;
        public static int DecodeCount = 0;
        public static int SendCount = 0;
        public static int ErrorCount = 0;
        public static int FailCount = 0;

        // ---- 常量（与 Delphi 对齐）----
        // 台湾 Grobal2.pas 真实值：DB_ 100~123 / DBR_ 1100~1201 / DBR_FAIL=DBR_NONE=2000
        private const int DEFBLOCKSIZE = Grobal2.DEFBLOCKSIZE;   // 16
        private const int DB_LOADHUMANRCD = Grobal2.DB_LOADHUMANRCD;     // 100
        private const int DB_SAVEHUMANRCD = Grobal2.DB_SAVEHUMANRCD;     // 101
        private const int DB_SAVEANDCHANGE = Grobal2.DB_SAVEANDCHANGE;   // 102
        private const int DBR_LOADHUMANRCD = Grobal2.DBR_LOADHUMANRCD;   // 1100
        private const int DBR_SAVEHUMANRCD = Grobal2.DBR_SAVEHUMANRCD;   // 1101
        private const int DBR_SAVEANDCHANGE = Grobal2.DBR_SAVEHUMANRCD;  // 台湾无独立码，保存后回 DBR_SAVEHUMANRCD
        private const int DBR_FAIL = Grobal2.DBR_FAIL;                   // 2000

        // ---- TLoadHuman — 加载角色请求的 body 结构（packed record）----
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct TLoadHuman
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 21)]
            public string UsrId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 20)]
            public string ChrName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 15)]
            public string UsrAddr;
            public int CertifyCode;
        }

        // ---- 控件（与 DBSMain.dfm 1:1 对齐）----
        // 主窗体区域
        private TextBox txtLog;                 // Memo1 (alClient)
        private Panel Panel1;                   // alTop, Height=64
        private Panel Panel2;                   // alBottom, Height=59, Green

        // Panel1 子控件
        private Label lblStatus;                // Label1: 'Disconnected !!'
        public Label Label3;
        public Label Label4;                  // ForeColor=Maroon
        public Label LbAutoClean;              // ForeColor=Gray，由 FrmFDBExplore.Timer1 写 AutoCleanIndex/CleanCount/max
        private Label LbTransCount;
        private Label Label2;                  // 'Connections 0', 右对齐
        private Label Label6;                  // 'User Connections'
        private Label LbUserCount;              // '000000'
        private Label Label8;
        private Label Label9;
        private Label Label10;
        private Label Label11;
        private CheckBox ckViewHackMsg;         // CkViewHackMsg

        // Panel2 子控件
        private Label Label5;                   // alTop, Green, WordWrap
        private Button BtnUserDBTool;           // TSpeedButton -> Button
        private Button BtnReloadAddr;
        private Button BtnEditAddrs;

        private TcpListener _listener;
        private bool _running;
        private Thread _listenThread;
        private string _curCertify = "";   // 对齐台湾 CurCertify：保存当前请求的 certify，回包沿用（DBSMain.pas:453,706）

        // DBSMain.dfm —— StartTimer(100, 一次性) / AniTimer(300) / Timer2(5000)
        private System.Windows.Forms.Timer _startTimer;
        private System.Windows.Forms.Timer _aniTimer;
        private System.Windows.Forms.Timer _timer2;
        private int AniCount = 0;
        public TFileDB FDB;
        public TFileHumDB FHumDB;
        public TFileFeeDB FFeeDB;
        public int ListenPort = 6000;

        private int _errorCount = 0;
        private int _failCount = 0;

        // ---- UserIdList 管理（对齐 Delphi DBSMain.pas）----
        private int MagicNumber = 10000;
        public List<TUserIdInfo> UserIdList = new List<TUserIdInfo>();

        public class TUserIdInfo
        {
            public string UsrId = "";
            public string ChrName = "";
            public int Certification;
            public object ServerSocket;
            public bool RunConnect;
            public int ServerIndex = -1;
            public bool Connecting;
            public DateTime OpenTime;
            public int OnUseCount;
            public bool DoDeath;
        }

        public int GetCertificationNumber()
        {
            int result = MagicNumber;
            MagicNumber++;
            return result;
        }

        public int AddUserId(string uid)
        {
            for (int i = 0; i < UserIdList.Count; i++)
            {
                if (UserIdList[i].UsrId == uid)
                {
                    var puid = UserIdList[i];
                    if (puid.OnUseCount < 4)
                    {
                        puid.OnUseCount++;
                        return 0; // fail
                    }
                    else
                    {
                        UserIdList.RemoveAt(i);
                        break;
                    }
                }
            }
            var newPuid = new TUserIdInfo
            {
                UsrId = uid,
                ChrName = "",
                Certification = GetCertificationNumber(),
                ServerSocket = null,
                RunConnect = false,
                ServerIndex = -1,
                Connecting = false,
                OpenTime = DateTime.Now,
                OnUseCount = 0,
                DoDeath = false
            };
            UserIdList.Add(newPuid);
            return newPuid.Certification;
        }

        public void EraseHumDb(string uname)
        {
            // 从 UserIdList 中删除
            for (int i = UserIdList.Count - 1; i >= 0; i--)
            {
                if (UserIdList[i].ChrName == uname)
                {
                    UserIdList.RemoveAt(i);
                }
            }
        }

        public FrmDBSrv()
        {
            // ---- 窗体本身（对齐 DFM FrmDBSrv）----
            Text = "SelChr/Hum/DB Server";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("MS Sans Serif", 8.25f);
            BackColor = SystemColors.Control;
            FormBorderStyle = FormBorderStyle.Sizable;
            ControlBox = true;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(541, 133);
            ClientSize = new Size(307, 159); // DFM Width=315 Height=185 扣除边框/标题
            // 注意：不锁定尺寸，但保持接近 Delphi 外观
            MaximizeBox = true;

            // ---- Panel1 (alTop, Height=64) ----
            Panel1 = new Panel
            {
                Dock = DockStyle.Top,
                Height = 64,
                BorderStyle = BorderStyle.None,
                Text = " ",
                BackColor = SystemColors.Control
            };

            // Panel1 内子控件（坐标相对于 Panel1）
            lblStatus = new Label
            {
                Left = 8, Top = 17, Width = 75, Height = 13,
                Text = "Disconnected !!",
                TextAlign = ContentAlignment.MiddleCenter
            };
            Label3 = new Label
            {
                Left = 10, Top = 1, Width = 32, Height = 13,
                Text = "Label3",
                TextAlign = ContentAlignment.MiddleLeft
            };
            Label4 = new Label
            {
                Left = 50, Top = 1, Width = 32, Height = 13,
                Text = "Label4",
                ForeColor = Color.Maroon,
                TextAlign = ContentAlignment.MiddleLeft
            };
            LbAutoClean = new Label
            {
                Left = 230, Top = 1, Width = 34, Height = 13,
                Text = "LbAuto",
                ForeColor = Color.Gray,
                TextAlign = ContentAlignment.MiddleLeft
            };
            LbTransCount = new Label
            {
                Left = 204, Top = 17, Width = 67, Height = 13,
                Text = "LbTransCount",
                TextAlign = ContentAlignment.MiddleLeft
            };
            Label2 = new Label
            {
                Left = 111, Top = 17, Width = 68, Height = 13,
                Text = "Connections 0",
                TextAlign = ContentAlignment.MiddleRight
            };
            Label6 = new Label
            {
                Left = 8, Top = 32, Width = 84, Height = 13,
                Text = "User Connections",
                TextAlign = ContentAlignment.MiddleLeft
            };
            LbUserCount = new Label
            {
                Left = 96, Top = 32, Width = 36, Height = 13,
                Text = "000000",
                TextAlign = ContentAlignment.MiddleLeft
            };
            Label8 = new Label
            {
                Left = 8, Top = 48, Width = 32, Height = 13,
                Text = "Label8",
                TextAlign = ContentAlignment.MiddleLeft
            };
            Label9 = new Label
            {
                Left = 80, Top = 48, Width = 32, Height = 13,
                Text = "Label9",
                TextAlign = ContentAlignment.MiddleLeft
            };
            Label10 = new Label
            {
                Left = 152, Top = 48, Width = 38, Height = 13,
                Text = "Label10",
                TextAlign = ContentAlignment.MiddleLeft
            };
            Label11 = new Label
            {
                Left = 224, Top = 48, Width = 38, Height = 13,
                Text = "Label11",
                TextAlign = ContentAlignment.MiddleLeft
            };
            ckViewHackMsg = new CheckBox
            {
                Left = 152, Top = 32, Width = 113, Height = 17,
                Text = "View Hack-Msgs",
                Checked = false,
                FlatStyle = FlatStyle.Standard
            };

            Panel1.Controls.Add(lblStatus);
            Panel1.Controls.Add(Label3);
            Panel1.Controls.Add(Label4);
            Panel1.Controls.Add(LbAutoClean);
            Panel1.Controls.Add(LbTransCount);
            Panel1.Controls.Add(Label2);
            Panel1.Controls.Add(Label6);
            Panel1.Controls.Add(LbUserCount);
            Panel1.Controls.Add(Label8);
            Panel1.Controls.Add(Label9);
            Panel1.Controls.Add(Label10);
            Panel1.Controls.Add(Label11);
            Panel1.Controls.Add(ckViewHackMsg);

            // ---- Panel2 (alBottom, Height=59, Green) ----
            Panel2 = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 59,
                BorderStyle = BorderStyle.None,
                Text = " ",
                BackColor = Color.Green
            };

            Label5 = new Label
            {
                Dock = DockStyle.Top,
                Height = 33,
                Width = 307,
                AutoSize = false,
                BackColor = Color.Green,
                ForeColor = SystemColors.ControlText,
                Text = "Label5",
                TextAlign = ContentAlignment.TopLeft
            };
            // WordWrap 行为：AutoSize=false + Dock=Top 时多行自动换行
            BtnUserDBTool = new Button
            {
                Left = 128, Top = 39, Width = 169, Height = 17,
                Text = "Record Tools",
                FlatStyle = FlatStyle.Standard
            };
            BtnReloadAddr = new Button
            {
                Left = 232, Top = 20, Width = 65, Height = 17,
                Text = "Reload Addr",
                FlatStyle = FlatStyle.Standard
            };
            BtnEditAddrs = new Button
            {
                Left = 166, Top = 20, Width = 61, Height = 17,
                Text = "Edit Addrs",
                FlatStyle = FlatStyle.Standard
            };

            Panel2.Controls.Add(Label5);
            Panel2.Controls.Add(BtnUserDBTool);
            Panel2.Controls.Add(BtnReloadAddr);
            Panel2.Controls.Add(BtnEditAddrs);

            // ---- Memo1 (alClient) -> txtLog ----
            txtLog = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                ReadOnly = true,
                Dock = DockStyle.Fill,
                WordWrap = true,
                BackColor = SystemColors.Window
            };

            // WinForms Dock 顺序：Fill 先加（位于 z-order 后端，最后填充剩余空间）
            Controls.Add(txtLog);
            Controls.Add(Panel2);
            Controls.Add(Panel1);

            // ---- 自动启动服务器（对齐 Delphi OnCreate/OnShow 行为）----
            Shown += (s, e) => StartServer();
            FormClosed += (s, e) => StopServer();
        }

        public void Init()
        {
            // 台湾 DBSMain.pas:258-285 FormCreate —— 先读 .\dbsrc.ini，再按配置目录建库
            string iniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dbsrc.ini");
            if (File.Exists(iniPath))
            {
                IniFile ini = new IniFile(iniPath);
                FDBDir = ini.ReadString("DB", "dir", FDBDir);
                FHumDBDir = ini.ReadString("DB", "HumDir", FHumDBDir);
                FFeeDBDir = ini.ReadString("DB", "FeeDir", FFeeDBDir);
                FDBBackupDir = ini.ReadString("DB", "backup", FDBBackupDir);
                ConnectDir = ini.ReadString("DB", "ConnectDir", ConnectDir);
                LogDir = ini.ReadString("DB", "LogDir", LogDir);
                ListenPort = ini.ReadInteger("Setup", "Port", 6000);
                ckViewHackMsg.Checked = ini.ReadBool("Setup", "ViewHackMsg", false);
                ServerName = ini.ReadString("Setup", "ServerName", "DB");
                BoEnableNewChar = ini.ReadBool("Setup", "EnableNewChar", true);
                AddLog($"ini: dir={FDBDir}, HumDir={FHumDBDir}, Backup={FDBBackupDir}, Port={ListenPort}");
            }
            else
            {
                AddLog($"ini not found: {iniPath}（按台湾默认值 \\MirData\\FDB\\ 建库）");
            }

            Directory.CreateDirectory(FDBDir);
            Directory.CreateDirectory(FHumDBDir);
            Directory.CreateDirectory(FDBBackupDir);
            Directory.CreateDirectory(ConnectDir);
            Directory.CreateDirectory(LogDir);

            FDB = new TFileDB(Path.Combine(FDBDir, "Mir.DB"));
            FHumDB = new TFileHumDB(Path.Combine(FHumDBDir, "Hum.DB"));
            try
            {
                FFeeDB = new TFileFeeDB(Path.Combine(FFeeDBDir, "Fee.DB"));
            }
            catch (Exception ex)
            {
                AddLog($"FeeDB open failed: {ex.Message}");
            }
            AddLog($"FDB: {FDBDir}Mir.DB  records={FDB.GetRecordCount()}");
            AddLog($"HumDB: {FHumDBDir}Hum.DB  records={FHumDB.HumIndex.Count}");

            // 日志根目录改用 ini 的 [DB] LogDir（台湾 DBSMain.pas:277 ini.ReadString('DB','LogDir',...)）
            RuntimeLogDir = LogDir;

            // 台湾 FrmIDHum 用全局 FrmDBSrv.FHumDB，这里把打开后的库注入启动期创建的单例
            if (App.FrmIDHum != null) App.FrmIDHum.FHumDB = FHumDB;

            // 启动期（CreateForm）早于库打开，子窗体构造里取的 mainForm.FDB/FHumDB/FFeeDB 都是 null，
            // 打开完成后统一回填，等价于台湾的全局变量直取
            if (App.FrmFDBExplore != null) App.FrmFDBExplore.FDB = FDB;
            if (App.FrmUserSoc != null) { App.FrmUserSoc.FDB = FDB; App.FrmUserSoc.FHumDB = FHumDB; }
            if (App.FrmFeeUtil != null) App.FrmFeeUtil.FFeeDB = FFeeDB;
        }

        private void StartServer()
        {
            try
            {
                // 台湾 DBSMain.dfm: StartTimer Interval=100 / AniTimer Interval=300 / Timer2 Interval=5000
                // 台湾 FormCreate 立即 ServerSocket1.Active:=TRUE，StartTimer 100ms 后才打开库。
                // 这里把「打开库 + 开始监听」整体放到 StartTimer 的第一次 Tick，等价且避免库未开时被连入。
                _startTimer = new System.Windows.Forms.Timer();
                _startTimer.Interval = 100;
                _startTimer.Tick += (s, e) =>
                {
                    _startTimer.Stop();
                    _startTimer.Dispose();
                    _startTimer = null;
                    StartTimerTick();
                };
                _startTimer.Start();

                _aniTimer = new System.Windows.Forms.Timer();
                _aniTimer.Interval = 300;
                _aniTimer.Tick += (s, e) => AniTimerTick();
                _aniTimer.Start();

                _timer2 = new System.Windows.Forms.Timer();
                _timer2.Interval = 5000;
                _timer2.Tick += (s, e) => Timer2Timer();
                _timer2.Start();

                lblStatus.Text = "Starting...";
                AddLog("DBServer starting...");
            }
            catch (Exception ex)
            {
                AddLog($"Start error: {ex.Message}");
            }
        }

        /// <summary>
        /// 台湾 DBSMain.pas:331 StartTimerTimer —— StartTimer.Enabled:=FALSE;
        /// FDBloading:=TRUE; 打开 Hum.DB / Mir.DB; AutoClean:=TRUE; FrmIDSoc.Initialize; AddLog('Server started..')
        /// </summary>
        private void StartTimerTick()
        {
            try
            {
                Init();
                _listener = new TcpListener(System.Net.IPAddress.Any, ListenPort);
                _listener.Start();
                _running = true;
                lblStatus.Text = $"Running on {ListenPort}";
                // 台湾 StartTimerTimer: AutoClean := TRUE; Label4.Caption := ''
                AutoClean = true;
                Label4.Text = "";
                try { App.FrmIDSoc?.Initialize(); } catch { }
                AddLog("Server started..");
                _listenThread = new Thread(ListenLoop) { IsBackground = true };
                _listenThread.Start();
            }
            catch (Exception ex)
            {
                AddLog($"Start error: {ex.Message}");
            }
        }

        /// <summary>
        /// 台湾 DBSMain.pas:1292 AniTimerTimer —— AniCount 0..7 循环，Label3 显示转圈符
        /// </summary>
        private void AniTimerTick()
        {
            if (AniCount > 7) AniCount = 0; else AniCount++;
            switch (AniCount)
            {
                case 0: Label3.Text = " |"; break;
                case 1: Label3.Text = "/"; break;
                case 2: Label3.Text = "--"; break;
                case 3: Label3.Text = "\\"; break;
                case 4: Label3.Text = " |"; break;
                case 5: Label3.Text = "/"; break;
                case 6: Label3.Text = "--"; break;
                case 7: Label3.Text = "\\"; break;
            }
        }

        private void StopServer()
        {
            _running = false;
            try { _listener?.Stop(); } catch { }
            lblStatus.Text = "Stopped";
        }

        private void ListenLoop()
        {
            while (_running)
            {
                try
                {
                    var client = _listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(HandleClient, client);
                }
                catch { break; }
            }
        }

        private void HandleClient(object state)
        {
            var client = (TcpClient)state;
            try
            {
                using (client)
                {
                    var stream = client.GetStream();
                    byte[] buf = new byte[8192];
                    string socData = "";
                    while (_running && client.Connected)
                    {
                        int n = stream.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        string raw = Encoding.Latin1.GetString(buf, 0, n);
                        socData += raw;

                        // 处理完整的 #...! 消息
                        while (true)
                        {
                            int pStart = socData.IndexOf('#');
                            int pEnd = socData.IndexOf('!');
                            if (pStart < 0 || pEnd < 0 || pEnd <= pStart) break;
                            string packet = socData.Substring(pStart, pEnd - pStart + 1);
                            socData = socData.Substring(pEnd + 1);
                            DecodeSocData(packet, stream);
                        }
                    }
                }
            }
            catch { }
        }

        // ======================================================================
        // DecodeSocData — 解析 #certify/bodycc! 格式
        // 与 Delphi 原版逐行对齐
        // ======================================================================
        private void DecodeSocData(string str, NetworkStream usock)
        {
            try
            {
                // ArrestStringEx: 提取 # 和 ! 之间的内容到 data
                // 假设 str = "#certify/bodycc!"
                string data = str.Substring(1, str.Length - 2);  // 去掉 # 和 !

                // GetValidStr3: 用 / 分割，前面的是 certify，后面的留在 data
                int pSlash = data.IndexOf('/');
                if (pSlash < 0)
                {
                    _errorCount++;
                    AddLog($"[Error{_errorCount}] no / in packet");
                    SendFail(usock);
                    return;
                }
                string certify = data.Substring(0, pSlash);
                _curCertify = certify;   // 对齐台湾 CurCertify（DBSMain.pas:453）
                data = data.Substring(pSlash + 1);

                int len = data.Length;
                if (len < DEFBLOCKSIZE || certify == "")
                {
                    _errorCount++;
                    AddLog($"[Error{_errorCount}] len={len} too small");
                    SendFail(usock);
                    return;
                }

                // 校验和验证（台湾 DBSMain.pas:449-454）
                int w1 = HUtil32.Str_ToInt(certify, 0) ^ 0xAA;
                int w2 = (ushort)len;
                int v = HUtil32.MakeLong(w1, w2);
                byte[] vBytes = BitConverter.GetBytes(v);
                string cc = EDCode.EncodeBufferToString(vBytes);

                // CompareBackLStr：cc 位于报文末尾，从结尾往前比较（台湾 HUtil32.pas:1223）
                if (data.Length < cc.Length || !HUtil32.CompareBackLStr(data, cc, cc.Length))
                {
                    _errorCount++;
                    AddLog($"[Error{_errorCount}] checksum mismatch");
                    SendFail(usock);
                    return;
                }

                // 台湾 455：传入完整 data；body 截取时再去掉末尾 6 字符 cc（见 DecodeMessagePacket）
                DecodeMessagePacket(data, usock);
            }
            catch (Exception ex)
            {
                AddLog($"[DecodeSocData] {ex.Message}");
            }
        }

        // ======================================================================
        // DecodeMessagePacket — 解码消息包
        // head = 前 DEFBLOCKSIZE(16) 个字符（编码的消息头）
        // body = 剩余部分（编码的 body 数据）
        // ======================================================================
        private void DecodeMessagePacket(string data, NetworkStream usock)
        {
            string head, body;
            if (data.Length == DEFBLOCKSIZE)
            {
                head = data;
                body = "";
            }
            else
            {
                head = data.Substring(0, DEFBLOCKSIZE);
                body = data.Substring(DEFBLOCKSIZE, data.Length - DEFBLOCKSIZE - 6);
            }

            // DecodeMessage: 解码 head 为 TDefaultMessage
            var msg = DecodeMessage(head);

            switch (msg.Ident)
            {
                case DB_LOADHUMANRCD:
                    GetLoadHumanRcd(body, usock);
                    break;
                case DB_SAVEHUMANRCD:
                    GetSaveHumanRcd(msg.Recog, body, usock);
                    break;
                case DB_SAVEANDCHANGE:
                    GetSaveAndChange(msg.Recog, body, usock);
                    break;
                default:
                    _failCount++;
                    AddLog($"[Fail{_failCount}] Unknown Ident={msg.Ident}");
                    SendFail(usock);
                    break;
            }
        }

        // ======================================================================
        // DecodeMessage — 6-bit 解码字符串为 TDefaultMessage
        // ======================================================================
        private TDefaultMessage DecodeMessage(string str)
        {
            byte[] buf = EDCode.DecodeBuffer(str, 12);
            return DefaultMessageHelper.Decode(buf);
        }

        // ======================================================================
        // GetLoadHumanRcd — 加载角色记录
        // body 是 TLoadHuman 的 6-bit 编码
        // ======================================================================
        private void GetLoadHumanRcd(string body, NetworkStream usock)
        {
            // 台湾 Grobal2.pas:635 TLoadHuman: char[21]+char[20]+char[15]+integer(4) = 60 字节
            byte[] lhumanBytes = EDCode.DecodeBuffer(body, 60);
            string uid = ReadCString(lhumanBytes, 0, 21);
            string uname = ReadCString(lhumanBytes, 21, 20);
            int certify = BitConverter.ToInt32(lhumanBytes, 56);

            int rr = -1;
            FDBRecord rcd = new FDBRecord();
            if (uid != "" && uname != "")
            {
                rr = 1;
            }

            int idx = -1;
            if (rr == 1)
            {
                try
                {
                    if (FDB.OpenRd())
                    {
                        try
                        {
                            idx = FDB.Find(uname);
                            if (idx >= 0)
                            {
                                int getResult = FDB.GetRecord(idx, out rcd);
                                if (getResult < 0)
                                    rr = -2;
                            }
                            else
                            {
                                rr = -3;
                            }
                        }
                        finally { FDB.Close(); }
                    }
                    else
                    {
                        rr = -4;
                    }
                }
                catch
                {
                    rr = -5;
                }
            }

            if (rr == 1)
            {
                // 响应: EncodeMessage(Def) + EncodeString(uname) + '/' + EncodeBuffer(@rcd, sizeof(FDBRecord))
                var def = MakeDefaultMsg(DBR_LOADHUMANRCD, 1, 0, 1);
                string response = EncodeMessage(def) +
                                  EDCode.EncodeString(uname) + "/" +
                                  EDCode.EncodeBufferToString(StructToBytes(rcd));
                SendResponse(usock, response);
            }
            else
            {
                var def = MakeDefaultMsg(DBR_LOADHUMANRCD, rr, 0, 0);
                string response = EncodeMessage(def);
                SendResponse(usock, response);
            }
        }

        // ======================================================================
        // GetSaveHumanRcd — 保存角色记录
        // body 格式: encoded_uid/encoded_uname/encoded_fdbrecord
        // ======================================================================
        private void GetSaveHumanRcd(int certify, string body, NetworkStream usock)
        {
            string str = body;
            string uid, uname;

            // GetValidStr3: 用 / 分割
            int p1 = str.IndexOf('/');
            if (p1 < 0) { SendSaveResult(usock, 0); return; }
            uid = str.Substring(0, p1);
            str = str.Substring(p1 + 1);

            int p2 = str.IndexOf('/');
            if (p2 < 0) { SendSaveResult(usock, 0); return; }
            uname = str.Substring(0, p2);
            str = str.Substring(p2 + 1);

            uid = EDCode.DecodeString(uid);
            uname = EDCode.DecodeString(uname);

            AddLog($"[SaveHuman] uid={ToGbkDisplay(uid)} chr={ToGbkDisplay(uname)}");

            bool fail = false;
            var rcd = new FDBRecord();

            // 检查长度是否正确
            int expectedLen = (int)Math.Ceiling((double)Unsafe.SizeOf<FDBRecord>() * 4 / 3);
            if (str.Length != expectedLen)
            {
                fail = true;
                AddLog($"[SaveHuman] len mismatch: got={str.Length} expected={expectedLen}");
            }
            else
            {
                byte[] rcdBytes = EDCode.DecodeBuffer(str, Unsafe.SizeOf<FDBRecord>());
                rcd = BytesToStruct<FDBRecord>(rcdBytes);
            }

            if (uname == "") fail = true;

            if (!fail)
            {
                try
                {
                    if (FDB.OpenWr())
                    {
                        try
                        {
                            int idx = FDB.Find(uname);
                            if (idx < 0)
                            {
                                rcd.Key.Value = uname;
                                FDB.AddRecord(rcd);
                                idx = FDB.Find(uname);
                            }
                            if (idx >= 0)
                            {
                                rcd.Key.Value = uname;
                                FDB.SetRecord(idx, rcd);
                                fail = false;
                            }
                            else
                            {
                                fail = true;
                            }
                        }
                        finally { FDB.Close(); }
                    }
                    else
                    {
                        fail = true;
                    }
                }
                catch (Exception ex)
                {
                    AddLog($"[SaveHuman] FDB error: {ex.Message}");
                    fail = true;
                }
            }

            if (!fail)
            {
                SendSaveResult(usock, 1);
                AddLog($"[SaveHuman] OK {ToGbkDisplay(uname)}");
            }
            else
            {
                SendSaveResult(usock, 0);
                AddLog($"[SaveHuman] Fail {ToGbkDisplay(uname)}");
            }
        }

        private void SendSaveResult(NetworkStream usock, int result)
        {
            var def = MakeDefaultMsg(DBR_SAVEHUMANRCD, result, 0, 0);
            SendResponse(usock, EncodeMessage(def));
        }

        // ======================================================================
        // GetSaveAndChange — 保存并切换服务器
        // ======================================================================
        private void GetSaveAndChange(int certify, string body, NetworkStream usock)
        {
            // 简化：直接调用 GetSaveHumanRcd
            GetSaveHumanRcd(certify, body, usock);
        }

        // ======================================================================
        // MakeDefaultMsg — 构造 TDefaultMessage
        // ======================================================================
        private TDefaultMessage MakeDefaultMsg(ushort msg, int recog, ushort tag, ushort series)
        {
            return new TDefaultMessage
            {
                Ident = msg,
                Recog = recog,
                Param = 0,
                Tag = tag,
                Series = series
            };
        }

        // ======================================================================
        // EncodeMessage — 编码 TDefaultMessage 为 6-bit 字符串
        // ======================================================================
        private string EncodeMessage(TDefaultMessage msg)
        {
            byte[] buf = DefaultMessageHelper.Encode(msg);
            return EDCode.EncodeBufferToString(buf);
        }

        private void SendFail(NetworkStream usock)
        {
            var def = MakeDefaultMsg(DBR_FAIL, 0, 0, 0);
            SendResponse(usock, EncodeMessage(def));
        }

        private void SendResponse(NetworkStream usock, string body)
        {
            try
            {
                // 台湾 DBSMain.pas:696-707 SendSocket：certify 沿用当前请求 CurCertify，校验和长度=Length(str)+6
                int certifyNum = HUtil32.Str_ToInt(_curCertify, 0);
                int w1 = certifyNum ^ 0xAA;
                int w2 = (ushort)(body.Length + 6);
                int v = HUtil32.MakeLong(w1, w2);
                byte[] vBytes = BitConverter.GetBytes(v);
                string cc = EDCode.EncodeBufferToString(vBytes);

                string packet = $"#{_curCertify}/{body}{cc}!";
                byte[] sendBuf = Encoding.Latin1.GetBytes(packet);
                usock.Write(sendBuf, 0, sendBuf.Length);
            }
            catch (Exception ex)
            {
                AddLog($"[SendResponse] {ex.Message}");
            }
        }

        // ======================================================================
        // 结构体 <-> 字节数组转换
        // ======================================================================
        private static byte[] StructToBytes<T>(T value) where T : struct
        {
            int size = Unsafe.SizeOf<T>();
            byte[] buf = new byte[size];
            MemoryMarshal.Write(buf, in value);
            return buf;
        }

        private static T BytesToStruct<T>(byte[] buf) where T : struct
        {
            return MemoryMarshal.Read<T>(buf);
        }

        // 从字节缓冲按 0 终止读取定长 ANSI 字符串。
        // 与 ShortString / EDCode / UsrSoc 口径一致：内部字符串用 Latin1 映射等价 Delphi AnsiString
        // 字节流（1 字符 = 1 字节），保证 FDB.Find 字节比较、线上 6bit 编解码、写库往返无损。
        private static string ReadCString(byte[] buf, int offset, int len)
        {
            if (buf == null) return "";
            int max = Math.Min(offset + len, buf.Length);
            int end = offset;
            while (end < max && buf[end] != 0) end++;
            byte[] raw = new byte[end - offset];
            Array.Copy(buf, offset, raw, 0, raw.Length);
            return Encoding.Latin1.GetString(raw).TrimEnd();
        }

        // 日志显示边界：内部串是 Latin1 映射的 GBK 字节，仅在写日志时按 936 还原成中文显示。
        // 比较 / 线上 6bit 编解码 / 写库仍保持 Latin1 口径，勿把此结果回灌业务。
        private static string ToGbkDisplay(string latin1)
        {
            if (string.IsNullOrEmpty(latin1)) return latin1;
            try
            {
                byte[] raw = Encoding.Latin1.GetBytes(latin1);
                var gbk = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
                return gbk.GetString(raw);
            }
            catch
            {
                return latin1;
            }
        }

        private void AddLog(string msg)
        {
            if (InvokeRequired) { Invoke(new Action<string>(AddLog), msg); return; }
            txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\r\n");
        }

        // ======================================================================
        // 反作弊计数器
        // ======================================================================
        public int HackCountQueryChr = 0;
        public int HackCountNewChr = 0;
        public int HackCountDelChr = 0;
        public int HackCountSelChr = 0;
        public int HackCountErrorPacket1 = 0;
        public int HackCountErrorPacket2 = 0;
        public int HackCountErrorPacket3 = 0;
        public int HackCountErrorPacket4 = 0;
        public int HackCountErrorPacket5 = 0;
        public int HackCountHeavyPacket = 0;

        public bool AutoClean = false;
        public string ServerName = "DB";
        public bool BoEnableNewChar = true;

        // ======================================================================
        // 连接管理
        // ======================================================================
        public void EmergencyServerClosed(NetworkStream usock)
        {
            // 紧急关闭服务器
            try { usock.Close(); } catch { }
        }

        public void LoginCloseUserId(string uid)
        {
            for (int i = UserIdList.Count - 1; i >= 0; i--)
            {
                if (UserIdList[i].UsrId == uid)
                {
                    UserIdList.RemoveAt(i);
                }
            }
        }

        public void RunCloseUserId(string uid)
        {
            for (int i = UserIdList.Count - 1; i >= 0; i--)
            {
                if (UserIdList[i].UsrId == uid)
                {
                    UserIdList[i].RunConnect = false;
                }
            }
        }

        public void PrepareRunConnect(string uid, string chrname)
        {
            for (int i = 0; i < UserIdList.Count; i++)
            {
                if (UserIdList[i].UsrId == uid)
                {
                    UserIdList[i].ChrName = chrname;
                    UserIdList[i].RunConnect = true;
                    break;
                }
            }
        }

        // ======================================================================
        // 记录复制
        // ======================================================================
        public bool CopyFDB(string source, string target)
        {
            try
            {
                if (File.Exists(source))
                {
                    File.Copy(source, target, true);
                    return true;
                }
            }
            catch { }
            return false;
        }

        public bool CopyFDB2(string source, string target, string withid)
        {
            // 简化实现
            return CopyFDB(source, target);
        }

        // ======================================================================
        // 配置保存
        // ======================================================================
        public void SaveDBSrvINI()
        {
            // 台湾 DBSMain.pas:313-323 SaveDBSrvINI —— 只写 [Setup] EnableNewChar，不动其他节
            try
            {
                string iniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dbsrc.ini");
                IniFile ini = new IniFile(iniPath);
                ini.WriteBool("Setup", "EnableNewChar", BoEnableNewChar);
            }
            catch { }
        }

        // ======================================================================
        // 时间转换
        // ======================================================================
        private string ConvertDateTime()
        {
            return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        // ======================================================================
        // LoadHumanRcd — 加载角色记录
        // ======================================================================
        public bool LoadHumanRcd(string uname, out FDBRecord rcd)
        {
            rcd = default;
            try
            {
                if (FDB.OpenRd())
                {
                    int idx = FDB.Find(uname);
                    if (idx >= 0)
                    {
                        if (FDB.GetRecordDr(idx, out rcd))
                        {
                            FDB.Close();
                            return true;
                        }
                    }
                    FDB.Close();
                }
            }
            catch { }
            return false;
        }

        // ======================================================================
        // GetGetOtherNames — 获取其他名称
        // ======================================================================
        private void GetGetOtherNames(string body, NetworkStream usock)
        {
            // 简化实现
        }

        // ======================================================================
        // WriteLog — 写入日志文件
        // ======================================================================
        /// <summary>
        /// 运行期日志根目录 —— 由 Init() 从 dbsrc.ini [DB] LogDir 注入，
        /// 不再硬编码 .\MirData\Log\（运行目录里根本没有 MirData）
        /// </summary>
        public static string RuntimeLogDir = @".\MirData\Log\";

        public static void WriteLog(string str)
        {
            if (string.IsNullOrEmpty(str)) return;
            try
            {
                string baseDir = RuntimeLogDir;
                string dirname = Path.Combine(baseDir, DateTime.Now.ToString("yyyy-MM"));
                if (!Directory.Exists(dirname))
                {
                    Directory.CreateDirectory(dirname);
                }
                string flname = Path.Combine(dirname, DateTime.Now.ToString("MM-dd") + ".txt");
                File.AppendAllText(flname, $"[{DateTime.Now:HH:mm:ss}] {str}\r\n");
            }
            catch { }
        }

        // ======================================================================
        // Timer2Timer — 清理超时的 UserIdList
        // ======================================================================
        public void Timer2Timer()
        {
            lock (UserIdList)
            {
                int i = 0;
                while (i < UserIdList.Count)
                {
                    var puid = UserIdList[i];
                    if (!puid.RunConnect)
                    {
                        if (puid.Connecting)
                        {
                            // 正在连接，20秒超时
                            if ((DateTime.Now - puid.OpenTime).TotalMilliseconds > 20 * 1000)
                            {
                                UserIdList.RemoveAt(i);
                                continue;
                            }
                        }
                        else
                        {
                            // 未连接，2分钟超时
                            if ((DateTime.Now - puid.OpenTime).TotalMilliseconds > 2 * 60 * 1000)
                            {
                                UserIdList.RemoveAt(i);
                                continue;
                            }
                        }
                    }
                    else
                    {
                        // 已连接，40分钟超时
                        if ((DateTime.Now - puid.OpenTime).TotalMilliseconds > 60 * 40 * 1000)
                        {
                            UserIdList.RemoveAt(i);
                            continue;
                        }
                    }
                    i++;
                }
            }
        }
    }
}
