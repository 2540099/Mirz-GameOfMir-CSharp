using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using DBServer.Common;

namespace DBServer
{
    /// <summary>
    /// UsrSoc.pas — TFrmUserSoc 窗体（Gate 连接管理）1:1 直译
    /// 协议: %shandle/#body!$
    /// </summary>
    public class FrmUserSoc : Form
    {
        private const int MAXPLAYSERVER = 20;

        // ---- 控件（DFM 中无可视控件，仅保留日志句柄供 AddLog 使用）----
        private TextBox txtLog;

        // ---- 网络 ----
        public TcpListener GateListener;
        public bool GateRunning;
        public Thread GateListenThread;

        // ---- TGateInfo — 连接的 Gate ----
        public class TGateInfo
        {
            public TcpClient GateSocket;
            public string RemoteAddr = "";
            public string SocData = "";
            public List<TUserInfo> UserList = new List<TUserInfo>();
            public int ConnCheckTime;
        }

        // ---- TUserInfo — Gate 上的用户 ----
        public class TUserInfo
        {
            public ShortString10 UserId;
            public ShortString20 UserAddr;
            public string UserHandle = "";
            public int Certification;
            public TcpClient CSocket;
            public string UserSocData = "";
            public bool SelChrFinished;
            public bool QueryChrFinished;
            public uint ConnectTime;
            public uint LatestCmdTime;
        }

        // ---- TServerConnInfo — RunServer 地址 ----
        public class TServerConnInfo
        {
            public string Remote = "";
            public string Addr = "";
            public int Port;
            public string Addr2 = "";
            public int Port2;
            public string Addr3 = "";
            public int Port3;
        }

        // ---- 全局变量 ----
        public List<TServerConnInfo> ServerAddrTable = new List<TServerConnInfo>();
        public List<TGateInfo> GateList = new List<TGateInfo>();
        public TFileDB FDB;
        public TFileHumDB FHumDB;
        public int ServerIndex;
        public FrmDBSrv MainForm;

        // ---- 反作弊计数 ----
        public static int HackCountQueryChr = 0;
        public static int HackCountNewChr = 0;
        public static int HackCountDelChr = 0;
        public static int HackCountSelChr = 0;
        public static int HackCountErrorPacket1 = 0;
        public static int HackCountErrorPacket2 = 0;
        public static int HackCountErrorPacket3 = 0;
        public static int HackCountErrorPacket4 = 0;
        public static int HackCountErrorPacket5 = 0;

        public FrmUserSoc(FrmDBSrv mainForm)
        {
            MainForm = mainForm;
            FDB = mainForm.FDB;
            FHumDB = mainForm.FHumDB;
            Text = "FrmUserSoc";
            Size = new Size(157, 140);
            StartGateListener();
            LoadAddrTables();   // 台湾 UsrSoc.pas:261 FormCreate 内 Active:=TRUE 后调用；C# 此前漏调，地址表为空导致 525 下发默认 7000
        }

        // ======================================================================
        // StartGateListener — 对齐台湾 UsrSoc.pas:253 UserSocket.Port=5100; Active=TRUE
        // Gate 连 DBServer 的 5100 端口，转发用户角色请求
        // ======================================================================
        public void StartGateListener()
        {
            try
            {
                GateListener = new TcpListener(System.Net.IPAddress.Any, 5100);
                GateListener.Start();
                GateRunning = true;
                GateListenThread = new Thread(GateListenLoop) { IsBackground = true };
                GateListenThread.Start();
                AddLog("GateListener started on port 5100");
            }
            catch (Exception ex)
            {
                AddLog($"GateListener start error: {ex.Message}");
            }
        }

        private void GateListenLoop()
        {
            while (GateRunning)
            {
                try
                {
                    var client = GateListener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(GateReadLoop, client);
                }
                catch { break; }
            }
        }

        private void GateReadLoop(object state)
        {
            var client = (TcpClient)state;
            TGateInfo pg = null;
            try
            {
                using (client)
                {
                    var stream = client.GetStream();
                    pg = new TGateInfo
                    {
                        GateSocket = client,
                        RemoteAddr = ((System.Net.IPEndPoint)client.Client.RemoteEndPoint).Address.ToString(),
                        SocData = "",
                        ConnCheckTime = Environment.TickCount
                    };
                    lock (GateList) GateList.Add(pg);

                    byte[] buf = new byte[8192];
                    while (GateRunning && client.Connected)
                    {
                        int n = stream.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        lock (GateList)
                        {
                            pg.SocData += Encoding.Latin1.GetString(buf, 0, n);
                            if (pg.SocData.Length < 8192)
                            {
                                if (pg.SocData.IndexOf('$') >= 0)
                                    DecodeSocData(pg);
                            }
                            else
                            {
                                pg.SocData = "";
                            }
                        }
                    }
                }
            }
            catch { }
            finally
            {
                lock (GateList)
                {
                    if (pg != null) GateList.Remove(pg);
                }
            }
        }

        // ======================================================================
        // SendGateSocket — 发送 %shandle/#body!$ 格式消息
        // ======================================================================
        private void SendGateSocket(TcpClient asocket, string shandle, string socstr)
        {
            try
            {
                if (asocket.Connected)
                {
                    string packet = "%" + shandle + "/#" + socstr + "!$";
                    byte[] buf = Encoding.Latin1.GetBytes(packet);
                    asocket.GetStream().Write(buf, 0, buf.Length);
                }
            }
            catch { }
        }

        private void ReceiveCheckCode(TcpClient asocket)
        {
            try
            {
                if (asocket.Connected)
                {
                    byte[] buf = Encoding.Latin1.GetBytes("%++$");
                    asocket.GetStream().Write(buf, 0, buf.Length);
                }
            }
            catch { }
        }

        // ======================================================================
        // ReceiveOpenUser — 打开新用户
        // ======================================================================
        private void ReceiveOpenUser(string uhandle, string usraddr, TGateInfo pg)
        {
            foreach (var pu in pg.UserList)
            {
                if (pu.UserHandle == uhandle)
                {
                    pu.UserAddr.Value = usraddr;
                    pu.UserId.Value = "";
                    pu.Certification = 0;
                    pu.UserSocData = "";
                    pu.ConnectTime = (uint)Environment.TickCount;
                    pu.LatestCmdTime = (uint)Environment.TickCount;
                    pu.SelChrFinished = false;
                    pu.QueryChrFinished = false;
                    return;
                }
            }
            var newPu = new TUserInfo
            {
                UserId = new ShortString10(),
                UserAddr = new ShortString20(),
                UserHandle = uhandle,
                Certification = 0,
                CSocket = pg.GateSocket,
                UserSocData = "",
                ConnectTime = (uint)Environment.TickCount,
                LatestCmdTime = (uint)Environment.TickCount,
                SelChrFinished = false,
                QueryChrFinished = false
            };
            pg.UserList.Add(newPu);
        }

        // ======================================================================
        // ReceiveCloseUser — 关闭用户
        // ======================================================================
        private void ReceiveCloseUser(string uhandle, TGateInfo pg)
        {
            for (int i = pg.UserList.Count - 1; i >= 0; i--)
            {
                if (pg.UserList[i].UserHandle == uhandle)
                {
                    var pu = pg.UserList[i];
                    // 台湾 UsrSoc.pas:435-439 —— 未选中准入则上报关闭并删除准入
                    if (!App.FrmIDSoc.IsSelectedAdmision(pu.Certification))
                    {
                        App.FrmIDSoc.SendIDSMsg(Grobal2.ISM_USERCLOSED, pu.UserId.Value + "/" + pu.Certification);
                        App.FrmIDSoc.DelAdmission(pu.UserId.Value, pu.Certification);
                    }
                    pg.UserList.RemoveAt(i);
                    break;
                }
            }
        }

        // ======================================================================
        // ProcessUserData — 处理用户数据
        // ======================================================================
        private void ProcessUserData(TUserInfo pu)
        {
            int errcount = 0;
            while (pu.UserSocData != "")
            {
                int pExclaim = pu.UserSocData.IndexOf('!');
                if (pExclaim < 0) break;

                // 提取 #...! 格式的消息
                int pHash = pu.UserSocData.IndexOf('#');
                if (pHash < 0) break;

                string msg = pu.UserSocData.Substring(pHash, pExclaim - pHash + 1);
                pu.UserSocData = pu.UserSocData.Substring(pExclaim + 1);

                if (msg != "")
                {
                    msg = msg.Substring(1, msg.Length - 2); // 去掉 # 和 !
                    // 对齐台湾 UsrSoc.pas:457  msg := Copy(msg, 2, Length(msg)-1);
                    // ArrestStringEx 取出 #...! 之间内容后，还要再剥掉第一个字符
                    // （即 # 后紧跟的那个非 6-bit 起始字符，例如 '2'）
                    if (msg.Length > 0)
                        msg = msg.Substring(1);
                    if (msg.Length >= Grobal2.DEFBLOCKSIZE)
                    {
                        if (msg.Length > Grobal2.DEFBLOCKSIZE + 50)
                        {
                            HackCountErrorPacket5++;
                        }
                        else
                        {
                            DecodeMessages(msg, pu);
                        }
                    }
                    else
                    {
                        HackCountErrorPacket2++;
                    }
                }
                else
                {
                    HackCountErrorPacket1++;
                    if (errcount >= 1) pu.UserSocData = "";
                    errcount++;
                }
            }
        }

        // ======================================================================
        // DecodeSocData — 解码 Gate 发送的数据
        // 格式: %tag/data$
        // ======================================================================
        private void DecodeSocData(TGateInfo pg)
        {
            try
            {
                int errcount = 0;
                while (true)
                {
                    int pDollar = pg.SocData.IndexOf('$');
                    if (pDollar < 0) break;

                    // 提取 %...$ 格式的数据
                    int pPercent = pg.SocData.IndexOf('%');
                    if (pPercent < 0) break;

                    string data = pg.SocData.Substring(pPercent + 1, pDollar - pPercent - 1);
                    pg.SocData = pg.SocData.Substring(pDollar + 1);

                    if (data != "")
                    {
                        char tag = data[0];
                        data = data.Substring(1);

                        switch (tag)
                        {
                            case '-':
                                ReceiveCheckCode(pg.GateSocket);
                                pg.ConnCheckTime = Environment.TickCount;
                                break;

                            case 'O':
                                // Oshandle/addr
                                int pSlash = data.IndexOf('/');
                                if (pSlash >= 0)
                                {
                                    string shandle = data.Substring(0, pSlash);
                                    string addr = data.Substring(pSlash + 1);
                                    ReceiveOpenUser(shandle, addr, pg);
                                }
                                break;

                            case 'X':
                                // Xshandle
                                ReceiveCloseUser(data, pg);
                                break;

                            case 'A':
                                // Ashandle/#body!$
                                pSlash = data.IndexOf('/');
                                if (pSlash >= 0)
                                {
                                    string shandle = data.Substring(0, pSlash);
                                    string body = data.Substring(pSlash + 1);

                                    foreach (var pu in pg.UserList)
                                    {
                                        if (pu.UserHandle == shandle)
                                        {
                                            pu.UserSocData += body;
                                            if (pu.UserSocData.IndexOf('!') >= 0)
                                            {
                                                ProcessUserData(pu);
                                            }
                                            if (pu.UserSocData.Length > 512)
                                                pu.UserSocData = "";
                                            break;
                                        }
                                    }
                                }
                                break;

                            default:
                                if (errcount >= 1) pg.SocData = "";
                                HackCountErrorPacket4++;
                                errcount++;
                                break;
                        }
                    }
                    else
                    {
                        if (errcount >= 1) pg.SocData = "";
                        HackCountErrorPacket4++;
                        errcount++;
                    }
                }
            }
            catch { }
        }

        // ======================================================================
        // GetQueryChr — 查询角色列表
        // ======================================================================
        private bool GetQueryChr(string body, TUserInfo pu)
        {
            string decoded = EDCode.DecodeString(body);
            int pSlash = decoded.IndexOf('/');
            string uid, certifystr;
            if (pSlash >= 0)
            {
                uid = decoded.Substring(0, pSlash);
                certifystr = decoded.Substring(pSlash + 1);
            }
            else
            {
                uid = decoded;
                certifystr = "";
            }

            int certify = HUtil32.Str_ToInt(certifystr, -2);
            pu.Certification = certify;
            int count = 0;

            // 简化：不验证 Admission（IDSoc 组件）
            pu.UserId.Value = uid;
            string sdata = "";

            try
            {
                if (FHumDB.OpenWr())
                {
                    try
                    {
                        var strlist = FHumDB.FindUserId(uid);
                        if (strlist.Count > 0)
                        {
                            if (FDB.OpenRd())
                            {
                                try
                                {
                                    foreach (var humrcd in strlist)
                                    {
                                        if (!humrcd.Block.Delete && count < 2)
                                        {
                                            string uname = humrcd.Key.Value;
                                            int idx = FDB.Find(uname);
                                            if (idx >= 0)
                                            {
                                                if (FDB.GetRecord(idx, out FDBRecord rcd) >= 0)
                                                {
                                                    byte sex = rcd.Block.DBHuman.Sex;
                                                    string sjob = rcd.Block.DBHuman.Job.ToString();
                                                    string sface = rcd.Block.DBHuman.Hair.ToString();
                                                    string slevel = rcd.Block.DBHuman.Abil.Level.ToString();
                                                    if (humrcd.Block.Selected)
                                                        sdata += "*";
                                                    sdata += uname + "/" + sjob + "/" + sface + "/" + slevel + "/" + sex + "/";
                                                    count++;
                                                }
                                            }
                                        }
                                    }
                                }
                                finally { FDB.Close(); }
                            }
                        }
                    }
                    finally { FHumDB.Close(); }
                }
            }
            catch (Exception ex)
            {
                AddLog($"[QueryChr] {ex.Message}");
            }

            var def = MakeDefaultMsg(Grobal2.SM_QUERYCHR, count, 0, 0, 1);
            SendGateSocket(pu.CSocket, pu.UserHandle,
                EncodeMessage(def) + EDCode.EncodeString(sdata));
            return true;
        }

        // ======================================================================
        // CreateNewFDB — 创建新角色记录
        // ======================================================================
        private bool CreateNewFDB(string uname, int sex, int job, int hair)
        {
            bool result = false;
            try
            {
                if (FDB.OpenWr())
                {
                    try
                    {
                        int idx = FDB.Find(uname);
                        if (idx < 0)
                        {
                            var rcd = new FDBRecord();
                            rcd.Key.Value = uname;
                            rcd.Block.DBHuman.UserName.Value = uname;
                            rcd.Block.DBHuman.Sex = (byte)sex;
                            rcd.Block.DBHuman.Job = (byte)job;
                            rcd.Block.DBHuman.Hair = (byte)hair;
                            FDB.AddRecord(rcd);
                            result = true;
                        }
                    }
                    finally { FDB.Close(); }
                }
            }
            catch (Exception ex)
            {
                AddLog($"[CreateNewFDB] {ex.Message}");
            }
            return result;
        }

        // ======================================================================
        // GetNewChr — 创建新角色
        // ======================================================================
        private void GetNewChr(string body, TUserInfo pu)
        {
            int error = -1;
            string decoded = EDCode.DecodeString(body);
            string str = decoded;
            string uid, uname, shair, sjob, ssex;

            int p1 = str.IndexOf('/');
            if (p1 >= 0) { uid = str.Substring(0, p1); str = str.Substring(p1 + 1); }
            else { uid = str; str = ""; }

            int p2 = str.IndexOf('/');
            if (p2 >= 0) { uname = str.Substring(0, p2); str = str.Substring(p2 + 1); }
            else { uname = str; str = ""; }

            int p3 = str.IndexOf('/');
            if (p3 >= 0) { shair = str.Substring(0, p3); str = str.Substring(p3 + 1); }
            else { shair = str; str = ""; }

            int p4 = str.IndexOf('/');
            if (p4 >= 0) { sjob = str.Substring(0, p4); str = str.Substring(p4 + 1); }
            else { sjob = str; str = ""; }

            // 第 5 段 sex（对齐台湾 GetValidStr3 第 5 次切分）：取走后剩余留 str 供尾部校验
            int p5 = str.IndexOf('/');
            if (p5 >= 0) { ssex = str.Substring(0, p5); str = str.Substring(p5 + 1); }
            else { ssex = str; str = ""; }

            if (str.Trim() != "") error = 0;

            uname = uname.Trim();
            if (uname.Length < 3) error = 0;

            // 名称非法字符检查（简化）
            for (int i = 0; i < uname.Length; i++)
            {
                char c = uname[i];
                if (" /@?'\"\\.,:;`~!#$%^&*()_+-=|[]{}".IndexOf(c) >= 0)
                {
                    error = 0;
                    break;
                }
            }

            // 检查是否已存在
            try
            {
                FDB.LockDB();
                if (FDB.Find(uname) >= 0) error = 2;
            }
            finally { FDB.UnlockDB(); }

            var fhum = new TFileHumDB.FHumRcd();
            if (error == -1)
            {
                try
                {
                    if (FHumDB.OpenWr())
                    {
                        try
                        {
                            int userIdCount = FHumDB.FindUserIdCount(pu.UserId.Value);
                            if (userIdCount < 2)
                            {
                                fhum.Block.ChrName.Value = uname;
                                fhum.Block.UserId.Value = pu.UserId.Value;
                                fhum.Block.Delete = false;
                                fhum.Block.Mark = 0;
                                fhum.Key.Value = uname;
                                if (fhum.Key.Value != "")
                                {
                                    if (!FHumDB.AddRecord(fhum))
                                        error = 2;
                                }
                            }
                            else
                            {
                                error = 3;
                            }
                        }
                        finally { FHumDB.Close(); }
                    }
                }
                catch (Exception ex)
                {
                    AddLog($"[NewChr] {ex.Message}");
                    error = 4;
                }

                if (error == -1)
                {
                    if (CreateNewFDB(uname, HUtil32.Str_ToInt(ssex, 0), HUtil32.Str_ToInt(sjob, 0), HUtil32.Str_ToInt(shair, 0)))
                    {
                        error = 1;
                    }
                    else
                    {
                        error = 4;
                    }
                }
            }

            var def = error == 1
                ? MakeDefaultMsg(Grobal2.SM_NEWCHR_SUCCESS, error, 0, 0, 0)
                : MakeDefaultMsg(Grobal2.SM_NEWCHR_FAIL, error, 0, 0, 0);
            SendGateSocket(pu.CSocket, pu.UserHandle, EncodeMessage(def));
        }

        // ======================================================================
        // GetDelChr — 删除角色
        // ======================================================================
        private void GetDelChr(string body, TUserInfo pu)
        {
            string uname = EDCode.DecodeString(body);
            bool fail = true;

            try
            {
                if (FHumDB.OpenWr())
                {
                    try
                    {
                        int idx = FHumDB.Find(uname);
                        if (idx >= 0)
                        {
                            FHumDB.GetRecord(idx, out TFileHumDB.FHumRcd humrcd);
                            if (humrcd.Block.UserId.Value == pu.UserId.Value)
                            {
                                humrcd.Block.Delete = true;
                                humrcd.Block.DeleteDate = TFileDB.PackDouble(DateTime.Now.ToOADate());
                                FHumDB.SetRecord(idx, humrcd);
                                fail = false;
                            }
                        }
                    }
                    finally { FHumDB.Close(); }
                }
            }
            catch (Exception ex)
            {
                AddLog($"[DelChr] {ex.Message}");
            }

            var def = !fail
                ? MakeDefaultMsg(Grobal2.SM_DELCHR_SUCCESS, 1, 0, 0, 0)
                : MakeDefaultMsg(Grobal2.SM_DELCHR_FAIL, 0, 0, 0, 0);
            SendGateSocket(pu.CSocket, pu.UserHandle, EncodeMessage(def));
        }

        // ======================================================================
        // GetSelChr — 选中角色
        // ======================================================================
        private bool GetSelChr(string body, TUserInfo pu)
        {
            string decoded = EDCode.DecodeString(body);
            int pSlash = decoded.IndexOf('/');
            string chrname, uid;
            if (pSlash >= 0)
            {
                // 台湾 UsrSoc.pas:783  uid=第一段(Dest)，chrname=第二段(Result)
                uid = decoded.Substring(0, pSlash);
                chrname = decoded.Substring(pSlash + 1);
            }
            else
            {
                chrname = decoded;
                uid = "";
            }

            bool ok = false;
            string map = "";

            if (uid == pu.UserId.Value)
            {
                try
                {
                    if (FHumDB.OpenWr())
                    {
                        try
                        {
                            var strlist = FHumDB.FindUserId(uid);
                            for (int i = 0; i < strlist.Count; i++)
                            {
                                var humrcd = strlist[i];
                                if (humrcd.Block.ChrName.Value == chrname)
                                {
                                    humrcd.Block.Selected = true;
                                    FHumDB.SetRecord(humrcd);
                                }
                                else if (humrcd.Block.Selected)
                                {
                                    humrcd.Block.Selected = false;
                                    FHumDB.SetRecord(humrcd);
                                }
                            }
                        }
                        finally { FHumDB.Close(); }
                    }
                }
                catch { }

                try
                {
                    if (FDB.OpenRd())
                    {
                        try
                        {
                            int idx = FDB.Find(chrname);
                            if (idx >= 0)
                            {
                                FDB.GetRecord(idx, out FDBRecord rcd);
                                map = rcd.Block.DBHuman.MapName.Value;
                                ok = true;
                            }
                        }
                        finally { FDB.Close(); }
                    }
                }
                catch { }
            }

            if (ok)
            {
                var def = MakeDefaultMsg(Grobal2.SM_STARTPLAY, 0, 0, 0, 0);
                string addr = GetRunServerAddr();
                int port = GetRunServerPort();
                SendGateSocket(pu.CSocket, pu.UserHandle,
                    EncodeMessage(def) + EDCode.EncodeString(addr + "/" + port));
                // 台湾 UsrSoc.pas:837 —— 选中角色后标记准入为已选
                App.FrmIDSoc.CheckSelectedAdmission(pu.Certification);
                return true;
            }
            else
            {
                var def = MakeDefaultMsg(Grobal2.SM_STARTFAIL, 0, 0, 0, 0);
                SendGateSocket(pu.CSocket, pu.UserHandle, EncodeMessage(def));
                return false;
            }
        }

        // 台湾 UsrSoc.pas:849-853 SendOutofConnection
        private void SendOutofConnection(TUserInfo pu)
        {
            var def = MakeDefaultMsg(Grobal2.SM_OUTOFCONNECTION, 0, 0, 0, 0);
            SendGateSocket(pu.CSocket, pu.UserHandle, EncodeMessage(def));
        }

        private string GetRunServerAddr()
        {
            // 台湾 UsrSoc.pas:193 —— 取 GateConnArr 的 Addr（不是 Remote）
            if (ServerAddrTable.Count > 0) return ServerAddrTable[0].Addr;
            return "127.0.0.1";
        }

        private int GetRunServerPort()
        {
            if (ServerAddrTable.Count > 0) return ServerAddrTable[0].Port;
            return 7000;
        }

        // ======================================================================
        // LoadAddrTables — 加载服务器地址表
        // ======================================================================
        public void LoadAddrTables()
        {
            // 台湾 UsrSoc.pas:105-135 LoadAddrTables —— 读 !serverinfo.txt
            // 格式：raddr laddr sport [laddr2 sport2 [laddr3 sport3]]
            ServerAddrTable.Clear();
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "!serverinfo.txt");
                if (!File.Exists(path)) { return; }
                string[] lines = File.ReadAllLines(path, Encoding.Default);
                for (int i = 0; i < lines.Length; i++)
                {
                    string str = lines[i].Trim();
                    if (str.Length == 0) continue;
                    string[] parts = str.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 3) continue;

                    var info = new TServerConnInfo();
                    info.Remote = parts[0];
                    info.Addr = parts[1];
                    info.Port = StrToIntDef(parts[2], 0);
                    if (parts.Length >= 5)
                    {
                        info.Addr2 = parts[3];
                        info.Port2 = StrToIntDef(parts[4], 0);
                    }
                    ServerAddrTable.Add(info);
                }
            }
            catch { }
        }

        private static int StrToIntDef(string s, int def)
        {
            int v;
            return int.TryParse(s, out v) ? v : def;
        }

        public TServerConnInfo GetServerFromMap(int mapId)
        {
            if (ServerAddrTable.Count > 0) return ServerAddrTable[0];
            return null;
        }

        // ======================================================================
        // DecodeMessages — 解码用户消息
        // ======================================================================
        private void DecodeMessages(string data, TUserInfo pu)
        {
            string head = data.Substring(0, Math.Min(Grobal2.DEFBLOCKSIZE, data.Length));
            string body = data.Length > Grobal2.DEFBLOCKSIZE
                ? data.Substring(Grobal2.DEFBLOCKSIZE)
                : "";

            var msg = DecodeMessage(head);

            switch (msg.Ident)
            {
                case Grobal2.CM_QUERYCHR:
                    if (!pu.QueryChrFinished || Environment.TickCount - pu.LatestCmdTime > 200)
                    {
                        pu.LatestCmdTime = (uint)Environment.TickCount;
                        if (GetQueryChr(body, pu))
                            pu.QueryChrFinished = true;
                    }
                    else
                    {
                        HackCountQueryChr++;
                    }
                    break;

                case Grobal2.CM_NEWCHR:
                    if (Environment.TickCount - pu.LatestCmdTime > 1000)
                    {
                        pu.LatestCmdTime = (uint)Environment.TickCount;
                        if (pu.UserId.Value != "" && App.FrmIDSoc.GetAdmission(pu.UserId.Value, pu.UserAddr.Value, pu.Certification))
                        {
                            GetNewChr(body, pu);
                            pu.QueryChrFinished = false;
                        }
                        else
                            SendOutofConnection(pu);
                    }
                    else
                    {
                        HackCountNewChr++;
                    }
                    break;

                case Grobal2.CM_DELCHR:
                    if (Environment.TickCount - pu.LatestCmdTime > 1000)
                    {
                        pu.LatestCmdTime = (uint)Environment.TickCount;
                        if (pu.UserId.Value != "" && App.FrmIDSoc.GetAdmission(pu.UserId.Value, pu.UserAddr.Value, pu.Certification))
                        {
                            GetDelChr(body, pu);
                            pu.QueryChrFinished = false;
                        }
                        else SendOutofConnection(pu);
                    }
                    else
                    {
                        HackCountDelChr++;
                    }
                    break;

                case Grobal2.CM_SELCHR:
                    if (!pu.SelChrFinished)
                    {
                        if (pu.UserId.Value != "" && App.FrmIDSoc.GetAdmission(pu.UserId.Value, pu.UserAddr.Value, pu.Certification))
                        {
                            if (GetSelChr(body, pu))
                                pu.SelChrFinished = true;
                        }
                        else
                            SendOutofConnection(pu);
                    }
                    else
                    {
                        HackCountSelChr++;
                    }
                    break;

                default:
                    HackCountErrorPacket3++;
                    break;
            }
        }

        // ======================================================================
        // 辅助方法
        // ======================================================================
        private TDefaultMessage MakeDefaultMsg(ushort msg, int recog, ushort tag, ushort series, ushort param)
        {
            return new TDefaultMessage
            {
                Ident = msg,
                Recog = recog,
                Param = param,
                Tag = tag,
                Series = series
            };
        }

        private string EncodeMessage(TDefaultMessage msg)
        {
            byte[] buf = DefaultMessageHelper.Encode(msg);
            return EDCode.EncodeBufferToString(buf);
        }

        private TDefaultMessage DecodeMessage(string str)
        {
            byte[] buf = EDCode.DecodeBuffer(str, 12);
            return DefaultMessageHelper.Decode(buf);
        }

        private void AddLog(string msg)
        {
            if (InvokeRequired) { Invoke(new Action<string>(AddLog), msg); return; }
            if (txtLog == null) return;
            txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\r\n");
        }
    }
}
