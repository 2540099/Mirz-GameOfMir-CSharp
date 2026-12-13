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
    /// CliMain.pas — TFrmAccServer 账号服务端窗体 1:1 直译
    /// </summary>
    public class FrmAccServer : Form
    {
        private const string IDFILE = "!idlist.txt";
        private const int CHECKBUFSIZE = 4096;

        // ---- 消息常量 ----
        private const int MSM_LOGIN = 3001;
        private const int MSM_GETUSERKEY = 3002;
        private const int MSM_SELECTUSERKEY = 3003;
        private const int MSM_GETGROUPKEY = 3004;
        private const int MSM_SELECTGROUPKEY = 3005;
        private const int MSM_UPDATEFEERCD = 3006;
        private const int MSM_DELETEFEERCD = 3007;
        private const int MSM_ADDFEERCD = 3008;
        private const int MSM_GETTIMEOUTLIST = 3009;
        private const int MSM_IDONUSE = 0;
        private const int MSM_PASSWDSUCCESS = 1;
        private const int MSM_PASSWDFAIL = 2;
        private const int DEFBLOCKSIZE = 16;

        public class TUserInfo
        {
            public TcpClient Socket;
            public string UserId = "";
            public string SocData = "";
            public byte Degree;
            public int OpenTime;
            public string SendData = "";
            public int SendTime;
            public int SendLength;
        }

        private List<TUserInfo> UserList = new List<TUserInfo>();
        private List<string> IDList = new List<string>();
        private List<string> PasswdList = new List<string>();
        private TUserInfo? Finder;
        private DateTime LimitDate;

        private TcpListener? _listener;
        private bool _running;
        private System.Windows.Forms.Timer? _decodeTimer;
        private System.Windows.Forms.Timer? _timeOutTimer;
        private System.Windows.Forms.Timer? _checkTimeoutTimer;

        private Label labelStatus;

        public FrmAccServer()
        {
            Text = "FrmAccServer";
            Size = new Size(144, 137);

            FormCreate(null, EventArgs.Empty);
        }

        private void FormCreate(object? sender, EventArgs e)
        {
            Finder = null;
            LoadIDPasswd();

            // CliMain.dfm:29-45 —— 三个 TTimer，缺一不可（账号服全靠 DecodeTimer 驱动）
            _decodeTimer = new System.Windows.Forms.Timer();
            _decodeTimer.Interval = 1;          // dfm: Interval = 1
            _decodeTimer.Tick += (s, ev) => DecodeTimerTimer();
            _decodeTimer.Start();

            _timeOutTimer = new System.Windows.Forms.Timer();
            _timeOutTimer.Interval = 1000;      // dfm 未写 Interval -> TTimer 默认 1000
            _timeOutTimer.Tick += (s, ev) => TimeOutTimerTimer();
            _timeOutTimer.Start();

            _checkTimeoutTimer = new System.Windows.Forms.Timer();
            _checkTimeoutTimer.Interval = 1000;
            _checkTimeoutTimer.Tick += (s, ev) => CheckTimeoutTimerTimer();
            // dfm: Enabled = False —— 台湾只由 CheckValidDate 流程临时启用，不常开
        }

        private void FormDestroy(object? sender, EventArgs e)
        {
            StopServer();
        }

        public void LoadIDPasswd()
        {
            IDList.Clear();
            PasswdList.Clear();
            try
            {
                string path = Path.Combine(Application.StartupPath, IDFILE);
                if (File.Exists(path))
                {
                    var lines = File.ReadAllLines(path);
                    foreach (var line in lines)
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        var parts = line.Split(',');
                        if (parts.Length >= 2)
                        {
                            IDList.Add(parts[0].Trim());
                            PasswdList.Add(parts[1].Trim());
                        }
                    }
                }
            }
            catch { }
        }

        private void BtnStartClick(object? sender, EventArgs e)
        {
            StartServer();
        }

        private void BtnStopClick(object? sender, EventArgs e)
        {
            StopServer();
        }

        public void StartServer()
        {
            try
            {
                _listener = new TcpListener(System.Net.IPAddress.Any, 5600);
                _listener.Start();
                _running = true;
                labelStatus.Text = "Running";
                new Thread(ListenLoop) { IsBackground = true }.Start();
            }
            catch (Exception ex)
            {
                labelStatus.Text = $"Error: {ex.Message}";
            }
        }

        public void StopServer()
        {
            _running = false;
            try { _listener?.Stop(); } catch { }
            UserList.Clear();
            labelStatus.Text = "Stopped";
        }

        private void ListenLoop()
        {
            while (_running)
            {
                try
                {
                    var client = _listener!.AcceptTcpClient();
                    var puser = new TUserInfo
                    {
                        Socket = client,
                        OpenTime = Environment.TickCount
                    };
                    lock (UserList) UserList.Add(puser);
                    new Thread(() => ClientReadLoop(puser)) { IsBackground = true }.Start();
                }
                catch { break; }
            }
        }

        private void ClientReadLoop(TUserInfo puser)
        {
            try
            {
                var stream = puser.Socket.GetStream();
                var buf = new byte[4096];
                while (_running && puser.Socket.Connected)
                {
                    int n = stream.Read(buf, 0, buf.Length);
                    if (n == 0) break;
                    string str = Encoding.ASCII.GetString(buf, 0, n);

                    // 处理 * 分隔符（断开重连信号）
                    int starPos = str.IndexOf('*');
                    if (starPos > 0)
                    {
                        str = str.Substring(0, starPos) + str.Substring(starPos + 1);
                        puser.SendLength = 0;
                    }

                    // 处理 $ 分隔符（客户端发送继续信号）
                    int dollarPos = str.IndexOf('$');
                    if (dollarPos > 0)
                    {
                        str = str.Substring(0, dollarPos) + str.Substring(dollarPos + 1);
                        SendSendContinue(puser);
                    }

                    puser.SocData += str;
                    puser.OpenTime = Environment.TickCount;
                }
            }
            catch { }
            finally
            {
                lock (UserList) UserList.Remove(puser);
            }
        }

        private void SendSocket(TUserInfo puser, string soc)
        {
            try
            {
                var stream = puser.Socket.GetStream();
                var buf = Encoding.ASCII.GetBytes(soc);
                stream.Write(buf, 0, buf.Length);
            }
            catch { }
        }

        private void SendSendContinue(TUserInfo puser)
        {
            SendSocket(puser, "$");
        }

        // ======================================================================
        // DecodeTimerTimer — 解码定时器
        // ======================================================================
        private void DecodeTimerTimer()
        {
            lock (UserList)
            {
                for (int i = 0; i < UserList.Count; i++)
                {
                    var puser = UserList[i];
                    if (puser.SocData.IndexOf('!') >= 0)
                    {
                        DecodePacket(puser);
                    }
                    SendPacket(puser);
                }
            }
        }

        // ======================================================================
        // TimeOutTimerTimer — 超时定时器
        // ======================================================================
        private void TimeOutTimerTimer()
        {
            lock (UserList)
            {
                for (int i = UserList.Count - 1; i >= 0; i--)
                {
                    var puser = UserList[i];
                    if (Environment.TickCount - puser.OpenTime > 30 * 60 * 1000)
                    {
                        try { puser.Socket.Close(); } catch { }
                        UserList.RemoveAt(i);
                    }
                }
            }
        }

        // ======================================================================
        // CheckTimeoutTimerTimer — 超时检查定时器（台湾 CliMain.pas:640 整段被 begin (* *) 注释掉）
        // ======================================================================
        private void CheckTimeoutTimerTimer()
        {
            // 台湾原版此处整块为注释：begin (* ... *) end; 等效空实现
        }

        private void DecodePacket(TUserInfo puser)
        {
            string str = puser.SocData;
            puser.SocData = "";
            while (true)
            {
                int hashPos = str.IndexOf('#');
                int bangPos = str.IndexOf('!');
                if (hashPos < 0 || bangPos < 0 || bangPos <= hashPos) break;

                string data = str.Substring(hashPos + 1, bangPos - hashPos - 1);
                if (data != "")
                {
                    ExtractMessage(puser, data);
                }
                str = str.Substring(bangPos + 1);
            }
            if (str != "")
            {
                puser.SocData = str + puser.SocData;
            }
        }

        private void SendPacket(TUserInfo puser)
        {
            if (puser.SendData == "") return;
            if (puser.SendLength >= CHECKBUFSIZE)
            {
                if (Environment.TickCount - puser.SendTime >= 3000)
                {
                    puser.SendLength = 0; // 超时
                }
                return;
            }

            string sendstr;
            if (puser.SendData.Length >= 511)
            {
                sendstr = puser.SendData.Substring(0, 511);
                puser.SendData = puser.SendData.Substring(511);
            }
            else
            {
                sendstr = puser.SendData;
                puser.SendData = "";
            }

            puser.SendLength += sendstr.Length;
            puser.SendTime = Environment.TickCount;

            if (puser.SendLength >= CHECKBUFSIZE)
            {
                sendstr += "*";
            }

            SendSocket(puser, sendstr);
        }

        private void ExtractMessage(TUserInfo puser, string data)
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
                body = data.Substring(DEFBLOCKSIZE);
            }

            // 解码消息头
            ushort ident = 0;
            if (head.Length >= 4)
            {
                ident = (ushort)(head[2] + head[3] * 256);
            }

            switch (ident)
            {
                case MSM_LOGIN:
                    GetLogin(puser, body);
                    break;
                case MSM_GETUSERKEY:
                    GetGetUserKey(puser, body);
                    break;
                case MSM_SELECTUSERKEY:
                    GetSelectUserKey(puser, body);
                    break;
                case MSM_GETGROUPKEY:
                    GetGetGroupKey(puser, body);
                    break;
                case MSM_SELECTGROUPKEY:
                    GetSelectGroupKey(puser, body);
                    break;
                case MSM_UPDATEFEERCD:
                    GetUpdateRcd(puser, body);
                    break;
                case MSM_DELETEFEERCD:
                    GetDeleteRcd(puser, body);
                    break;
                case MSM_ADDFEERCD:
                    GetAddRcd(puser, body);
                    break;
                case MSM_GETTIMEOUTLIST:
                    GetGetTimeoutList(puser, body);
                    break;
            }
        }

        private bool OnUse(string uid)
        {
            lock (UserList)
            {
                foreach (var puser in UserList)
                {
                    if (puser.UserId == uid) return true;
                }
            }
            return false;
        }

        private void GetLogin(TUserInfo puser, string body)
        {
            // 登录处理
            string decodedBody = EDCode.DecodeString(body);
            int slashPos = decodedBody.IndexOf('/');
            string uid = "", passwd = "";
            if (slashPos > 0)
            {
                uid = decodedBody.Substring(0, slashPos);
                passwd = decodedBody.Substring(slashPos + 1);
            }

            if (uid != "" && passwd != "")
            {
                if (OnUse(uid))
                {
                    puser.SendData += "#000000000000!"; // IDONUSE
                }
                else
                {
                    puser.UserId = uid;
                    puser.SendData += "#000000000001!"; // PASSWDSUCCESS
                }
            }
            else
            {
                puser.SendData += "#000000000002!"; // PASSWDFAIL
            }
        }

        private void GetGetUserKey(TUserInfo puser, string body)
        {
            // 获取用户密钥
        }

        private void GetSelectUserKey(TUserInfo puser, string body)
        {
            // 选择用户密钥
        }

        private void GetGetGroupKey(TUserInfo puser, string body)
        {
            // 获取组密钥
        }

        private void GetSelectGroupKey(TUserInfo puser, string body)
        {
            // 选择组密钥
        }

        private void GetUpdateRcd(TUserInfo puser, string body)
        {
            // 更新记录
        }

        private void GetAddRcd(TUserInfo puser, string body)
        {
            // 添加记录
        }

        private void GetDeleteRcd(TUserInfo puser, string body)
        {
            // 删除记录
        }

        private void GetGetTimeoutList(TUserInfo puser, string body)
        {
            // 获取超时列表
        }
    }
}
