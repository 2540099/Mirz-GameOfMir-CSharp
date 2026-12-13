using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using DBServer.Common;

namespace DBServer
{
    /// <summary>
    /// IDSocCli.pas — TFrmIDSoc 窗体（ID 服务端连接）1:1 直译
    /// </summary>
    public class FrmIDSoc : Form
    {
        private Button btnConnect;
        private Label lblStatus;
        private TextBox txtAddr;
        private TextBox txtPort;

        public TcpClient IDClient;
        public NetworkStream IDStream;
        public string IDAddr = "210.121.143.204";
        public int IDPort = 5600;
        public bool Connected;
        public Thread RecvThread;
        public uint UserCount;

        // 台湾 IDSocCli.pas:62-63 —— FormCreate 从 .\dbsrc.ini [Server] IDSAddr/IDSPort 读取
        public string ServerAddress = "210.121.143.204";
        public int ServerPort = 5600;

        // 台湾 IDSocCli.dfm:29-40 —— Timer1=30000（重连）/ Timer2=10000（SendUserCount）
        private System.Windows.Forms.Timer _timer1;
        private System.Windows.Forms.Timer _timer2;

        public List<TAdmission> AdmissionList = new List<TAdmission>();

        // 台湾 IDSocCli.pas:29 IDSocStr —— 跨包粘包缓冲
        private string _socStr = "";

        public FrmIDSoc()
        {
            Text = "FrmIDSoc";
            ClientSize = new Size(153, 122);

            LoadServerConfig();
            IDAddr = ServerAddress;
            IDPort = ServerPort;

            _timer1 = new System.Windows.Forms.Timer();
            _timer1.Interval = 30000;
            _timer1.Tick += (s, e) => Timer1Tick();
            _timer1.Start();

            _timer2 = new System.Windows.Forms.Timer();
            _timer2.Interval = 10000;
            _timer2.Tick += (s, e) => Timer2Tick();
            _timer2.Start();
        }

        /// <summary>
        /// 台湾 IDSocCli.pas:55-65 FormCreate —— 读 .\dbsrc.ini [Server] IDSAddr / IDSPort
        /// </summary>
        private void LoadServerConfig()
        {
            try
            {
                string iniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dbsrc.ini");
                if (!File.Exists(iniPath)) return;
                string section = "";
                foreach (var rawLine in File.ReadAllLines(iniPath, Encoding.Default))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0) continue;
                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        section = line.Substring(1, line.Length - 2);
                        continue;
                    }
                    if (section != "Server") continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    if (key == "IDSAddr" && val.Length > 0) ServerAddress = val;
                    else if (key == "IDSPort") ServerPort = HUtil32.Str_ToInt(val, 5600);
                }
            }
            catch { }
        }

        /// <summary>
        /// 台湾 IDSocCli.pas:194 Initialize —— Active:=FALSE; Address:=ServerAddress; Port:=ServerPort; Active:=TRUE
        /// </summary>
        public void Initialize()
        {
            try { if (Connected) DisconnectID(); } catch { }
            IDAddr = ServerAddress;
            IDPort = ServerPort;
            ConnectID();
        }

        /// <summary>
        /// 台湾 IDSocCli.pas:187 Timer1Timer —— IDSocket.Address<>'' 且未 Active 则重连
        /// </summary>
        private void Timer1Tick()
        {
            if (string.IsNullOrEmpty(ServerAddress)) return;
            if (!Connected) ConnectID();
        }

        /// <summary>
        /// 台湾 IDSocCli.pas:276 Timer2Timer —— SendUserCount
        /// </summary>
        private void Timer2Tick()
        {
            SendUserCount();
        }

        private void BtnConnect_Click(object sender, EventArgs e)
        {
            if (Connected) DisconnectID();
            else ConnectID();
        }

        public void ConnectID()
        {
            try
            {
                // 台湾 IDSocCli.pas:194 —— Address/Port 来自 ServerAddress/ServerPort（不是界面文本框）
                IDClient = new TcpClient();
                IDClient.Connect(IDAddr, IDPort);
                IDStream = IDClient.GetStream();
                Connected = true;
                if (btnConnect != null) btnConnect.Text = "Disconnect";
                if (lblStatus != null) lblStatus.Text = $"Connected to {IDAddr}:{IDPort}";
                RecvThread = new Thread(RecvLoop) { IsBackground = true };
                RecvThread.Start();
            }
            catch
            {
                Connected = false;
                if (lblStatus != null) lblStatus.Text = "Connection failed";
            }
        }

        public void DisconnectID()
        {
            Connected = false;
            try { IDClient?.Close(); } catch { }
            btnConnect.Text = "Connect";
            lblStatus.Text = "Disconnected";
        }

        private void RecvLoop()
        {
            byte[] buf = new byte[8192];
            while (Connected)
            {
                try
                {
                    int n = IDStream.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    string recv = Encoding.Latin1.GetString(buf, 0, n);
                    // 台湾 IDSocCli.pas:182 IdSocStr := IdSocStr + ReceiveText; 含 ')' 才解码
                    _socStr += recv;
                    if (_socStr.IndexOf(')') >= 0)
                        DecodeSocStr();
                }
                catch { break; }
            }
            Connected = false;
        }

        // 台湾 GetValidStr3: 取第一个 sep 前的字段，返回剩余串
        private static string TakeField(ref string body, char sep, out string field)
        {
            int p = body.IndexOf(sep);
            if (p < 0) { field = body; return ""; }
            field = body.Substring(0, p);
            return body.Substring(p + 1);
        }

        private void DecodeSocStr()
        {
            // 台湾 IDSocCli.pas:204-233 DecodeSocStr —— 循环拆 (ident/body)，残留回缓冲
            string buf = _socStr;
            _socStr = "";
            while (buf.IndexOf(')') >= 0)
            {
                int open = buf.IndexOf('(');
                if (open < 0) break;
                int close = buf.IndexOf(')', open);
                if (close < 0) break;
                string str = buf.Substring(open + 1, close - open - 1);
                buf = buf.Substring(close + 1);
                if (str.Length == 0) break;

                string head;
                string body = TakeField(ref str, '/', out head);
                int msgId = HUtil32.Str_ToInt(head, 0);

                switch (msgId)
                {
                    case Grobal2.ISM_PASSWDSUCCESS:
                        GetPasswdSuccess(body);
                        break;
                    case Grobal2.ISM_CANCELADMISSION:
                        GetCancelAdmission(body);
                        break;
                }
            }
            _socStr = buf + _socStr;
        }

        private void GetPasswdSuccess(string body)
        {
            // 台湾 IDSocCli.pas:235-248 —— uid/certstr/paystr/availablestr/ipaddr/cversion
            string uid, certstr, paystr, availablestr, ipaddr, cversion;
            body = TakeField(ref body, '/', out uid);
            body = TakeField(ref body, '/', out certstr);
            body = TakeField(ref body, '/', out paystr);
            body = TakeField(ref body, '/', out availablestr);
            body = TakeField(ref body, '/', out ipaddr);
            cversion = body;
            int avail = HUtil32.Str_ToInt(availablestr, 0);
            AddAdmission(uid, ipaddr, HUtil32.Str_ToInt(certstr, 0),
                HUtil32.Str_ToInt(paystr, 0), avail, HUtil32.Str_ToInt(cversion, 0));
        }

        private void GetCancelAdmission(string body)
        {
            string uid;
            body = TakeField(ref body, '/', out uid);
            int cert = HUtil32.Str_ToInt(body, 0);
            DelAdmission(uid, cert);
        }

        public void AddAdmission(string uid, string ipaddr, int certify, int paymode, int available, int clversion)
        {
            var adm = new TAdmission
            {
                usrid = new ShortString14 { Value = uid },
                ipaddr = new ShortString15 { Value = ipaddr },
                Certification = certify,
                PayMode = paymode,
                Selected = false,
                AvailableMode = available,
                ClientVersion = clversion
            };
            AdmissionList.Add(adm);
        }

        public void DelAdmission(string usrid, int certify)
        {
            AdmissionList.RemoveAll(a => a.Certification == certify || a.usrid.Value == usrid);
        }

        public void ClearSelectedAdmission(int cert)
        {
            for (int i = 0; i < AdmissionList.Count; i++)
                if (AdmissionList[i].Certification == cert)
                {
                    var a = AdmissionList[i]; a.Selected = false; AdmissionList[i] = a;
                    break;
                }
        }

        public void CheckSelectedAdmission(int cert)
        {
            for (int i = 0; i < AdmissionList.Count; i++)
                if (AdmissionList[i].Certification == cert)
                {
                    var a = AdmissionList[i]; a.Selected = true; AdmissionList[i] = a;
                    break;
                }
        }

        public bool IsSelectedAdmision(int cert)
        {
            foreach (var a in AdmissionList)
                if (a.Certification == cert) return a.Selected;
            return false;
        }

        // 台湾 GetAdmission: 比对 usrid + cert（ipaddr 注释掉）
        public bool GetAdmission(string uid, string uaddr, int cert)
        {
            foreach (var a in AdmissionList)
                if (a.usrid.Value == uid && a.Certification == cert) return true;
            return false;
        }

        public void SendIDSMsg(int msgId, string body)
        {
            if (!Connected) return;
            string send = $"({msgId}/{body})";
            byte[] buf = Encoding.Latin1.GetBytes(send);
            try { IDStream.Write(buf, 0, buf.Length); } catch { }
        }

        /// <summary>
        /// 台湾是 Delphi AnsiString（GBK）程序，ServerName 本身就是 GBK 字节；.NET 从 ini 读进来的是真 Unicode。
        /// SendIDSMsg 用 Latin-1 逐字节发，汉字会被替换成 '?'（LoginSrv 监控表显示 "???? [DB]"），
        /// 故发送前先按 GBK 编成字节再落回 Latin-1 串。
        /// </summary>
        private static Encoding _gbk;
        private static Encoding Gbk
        {
            get
            {
                if (_gbk == null)
                {
                    Encoding e;
                    try
                    {
                        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                        e = Encoding.GetEncoding(936);
                    }
                    catch { e = Encoding.Latin1; }
                    _gbk = e;
                }
                return _gbk;
            }
        }

        public void SendUserCount()
        {
            // 台湾 IDSocCli.pas:269-273 —— '(' + ISM_USERCOUNT + '/' + ServerName + '/99/0)'
            string serverName = App.FrmDBSrv != null ? App.FrmDBSrv.ServerName : "DB";
            serverName = Encoding.Latin1.GetString(Gbk.GetBytes(serverName));
            SendIDSMsg(Grobal2.ISM_USERCOUNT, $"{serverName}/99/0");
        }
    }
}
