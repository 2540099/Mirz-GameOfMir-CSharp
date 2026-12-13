// ============================================================================
// MasSock.pas — TFrmMasSoc 主网关 Socket 1:1 直译
// 负责接受外部网关（选择角色/游戏服）连接、分发账号验证与服间消息。
// TServerSocket(5600) → TcpListener + 每连接一条后台接收线程。
// ============================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Logsrv.Common;
using Logsrv.Compat;

namespace Logsrv
{
    /// <summary>
    /// TFrmMasSoc → FrmMasSoc（去 T 前缀）。
    /// </summary>
    public class FrmMasSoc : Form
    {
        // ---- const ----
        internal const int MAXSERVERADDR = 100;
        internal const string SERVERADDRFILE = ".\\!ServerAddr.txt";
        internal const string SERVERUSERCOUNTLIMITFILE = ".\\!UserLimit.txt";

        // ---- 原 Pascal 单元级全局变量（var 段）----
        internal static readonly string[] SAddrArr = new string[MAXSERVERADDR];
        internal static int ServerCount;
        internal static readonly TLimitServerUserInfo[] ServerUserCountArr = InitLimitArr();

        // TODO: 以下三个全局量原属 LMain 单元（由 LMain 的 ini/定时器读写）。
        //       LMain.cs 落地后应改由 LMain 持有，此处暂作桥接静态字段。
        internal static int ReadyServerCount;        // LMain: ini 'ReadyServers'
        internal static int TotalUserCount;          // LMain 定时器据此刷新 LbMasCount
        internal static int MaxTotalUserCount;

        // 原 Delphi 全局实例变量 FrmMasSoc: TFrmMasSoc
        public static FrmMasSoc Instance;

        // ---- 嵌套 record → nested class（引用类型，取代 PTMsgServerInfo 指针）----
        public class TMsgServerInfo
        {
            public string SocStr = "";          // 接收缓冲字符串
            public TcpClient Socket;            // 替代 TCustomWinSocket
            public string RemoteAddress = "";   // 记录远端 IP，便于连接校验/日志
            public string ServerName = "";      // 短名（来自 ISM_USERCOUNT 的 svname）
            public int ServerIndex;
            public int UserCount;
            public uint CheckTime;
        }

        public class TLimitServerUserInfo
        {
            public string ServerName = "";      // 长名
            public string ShortName = "";       // 短名
            public int CurrentUser;
            public int MaxUser;
        }

        private static TLimitServerUserInfo[] InitLimitArr()
        {
            var a = new TLimitServerUserInfo[MAXSERVERADDR];
            for (int i = 0; i < a.Length; i++) a[i] = new TLimitServerUserInfo();
            return a;
        }

        // ---- 字段 ----
        public List<TMsgServerInfo> ServerList = new List<TMsgServerInfo>(); // 原 TList
        private readonly object _listLock = new object();
        private TcpListener _listener;
        private bool _running;
        // Delphi 侧用 AnsiString 直接 ReadLn，字节原样保留。这里必须按 Latin-1 逐字节映射：
        // ① 才能与 !AddrTable.txt（TStringList.LoadFromFile 同样用 Ansi.Latin1）以及网关上报的
        //    ServerName 字节串逐字节相等，RecalcServerUserCount / IsValidServerLimitiation 的
        //    名字比较才不会失效；
        // ② 原来写的 GetEncoding(950)（Big5）会把 GBK 字节解进未定义区，界面上就是一串问号；
        // ③ 改成 936 也不行——那样得到的是 Unicode 汉字，与网关上报的字节串比不相等。
        // 界面显示统一在显示处用 Ansi.BytesToUi 还原为汉字。
        private static readonly Encoding FileEnc = Ansi.Latin1; // 字节语义；UI 显示另走 BytesToUi

        public FrmMasSoc()
        {
            // 对齐 MasSock.dfm：Width=153 Height=146 Caption='FrmMasSoc'（无可视控件）
            Text = "FrmMasSoc";
            // 本文件缺 using System.Drawing;，右边裸写 Icon 会被解析成 Form.Icon 实例属性，静态方法变实例调用报 CS0176；显式全限定后不依赖 using
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Width = 153;
            Height = 146;
            StartPosition = FormStartPosition.CenterScreen;
            Instance = this;
            FormCreate(null, EventArgs.Empty);
        }

        // ====================================================================
        // 实现段顶层过程 LoadServerLimitiation（原非成员过程）
        // ====================================================================
        private static void LoadServerLimitiation()
        {
            if (File.Exists(SERVERUSERCOUNTLIMITFILE))
            {
                var strlist = File.ReadAllLines(SERVERUSERCOUNTLIMITFILE, FileEnc);
                int sv = 0;
                for (int i = 0; i < strlist.Length; i++)
                {
                    string str = strlist[i];
                    str = HUtil32.GetValidStr3(str, out string svname, new char[] { ' ', '\t' });
                    str = HUtil32.GetValidStr3(str, out string shortname, new char[] { ' ', '\t' });
                    str = HUtil32.GetValidStr3(str, out string scount, new char[] { ' ', '\t' });
                    if (svname != "")
                    {
                        ServerUserCountArr[sv].ServerName = svname;
                        ServerUserCountArr[sv].ShortName = shortname;
                        ServerUserCountArr[sv].MaxUser = HUtil32.Str_ToInt(scount, 3000);
                        ServerUserCountArr[sv].CurrentUser = 0;
                        sv++;
                    }
                }
                ServerCount = sv;
            }
            else
            {
                MessageBox.Show("[Critical Failure] file not found. " + SERVERUSERCOUNTLIMITFILE);
            }
        }

        // ====================================================================
        // FormCreate / FormDestroy
        // ====================================================================
        private void FormCreate(object sender, EventArgs e)
        {
            // ServerList := TList.Create （字段初始化器已完成）
            // with MSocket do begin Port := 5600; Active := TRUE; end;
            try
            {
                _listener = new TcpListener(IPAddress.Any, 5600);
                _listener.Start();
                _running = true;
                new Thread(ListenLoop) { IsBackground = true }.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show("MasSoc listen 5600 failed: " + ex.Message);
            }
            LoadServerAddrs();
            LoadServerLimitiation();
        }

        private void FormDestroy(object sender, EventArgs e)
        {
            _running = false;
            try { _listener?.Stop(); } catch { }
            lock (_listLock) ServerList.Clear();
        }

        public void Finialize()
        {
            // 原 Pascal 中的批量 Close 循环已被注释掉，保持空实现
            //for i:=0 to ServerList.Count-1 do
            //   ServerList[i].Socket.Close;
        }

        // ====================================================================
        // LoadServerAddrs
        // ====================================================================
        public void LoadServerAddrs()
        {
            int n = 0;
            Array.Clear(SAddrArr, 0, SAddrArr.Length);
            if (File.Exists(SERVERADDRFILE))
            {
                var strlist = File.ReadAllLines(SERVERADDRFILE, FileEnc);
                for (int i = 0; i < strlist.Length; i++)
                {
                    string str = DelphiString.Trim(strlist[i]);
                    if (str != "")
                    {
                        if (str[0] != ';')
                        {
                            if (HUtil32.CharCount(str, '.') == 3)
                            {
                                SAddrArr[n] = str;
                                n++;
                                if (n >= MAXSERVERADDR) break;
                            }
                        }
                    }
                }
            }
        }

        public bool ConnectionReadyOk()
        {
            bool result = false;
            if (ServerList.Count >= ReadyServerCount)
                result = true;
            return result;
        }

        // ====================================================================
        // 连接接受 / 断开 / 错误
        // ====================================================================
        private void ListenLoop()
        {
            while (_running)
            {
                TcpClient client;
                try { client = _listener.AcceptTcpClient(); }
                catch { break; }

                string remoteAddr = ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();

                bool flag = false;
                for (int i = 0; i < MAXSERVERADDR; i++)
                {
                    if (SAddrArr[i] == remoteAddr) { flag = true; break; } // 允许的网关地址
                }

                if (flag)
                {
                    var p = new TMsgServerInfo
                    {
                        SocStr = "",
                        Socket = client,
                        RemoteAddress = remoteAddr
                    };
                    lock (_listLock) ServerList.Add(p);
                    new Thread(() => ClientReadLoop(p)) { IsBackground = true }.Start();
                }
                else
                {
                    LogMsg("Invalid address connection tried.. [MasSoc] " + remoteAddr);
                    try { client.Close(); } catch { }
                }
            }
        }

        private void ClientReadLoop(TMsgServerInfo p)
        {
            try
            {
                var stream = p.Socket.GetStream();
                var buf = new byte[4096];
                while (_running && p.Socket.Connected)
                {
                    int n = stream.Read(buf, 0, buf.Length);
                    if (n == 0) break;
                    // ASCII 解码会把任何非 ASCII 字节替换成 '?'：网关上报的服务器名是 GBK，
                    // 一旦走 ASCII，监控表里整列名字就变成 ??????。按 Latin-1 逐字节映射保持原字节。
                    string s = Ansi.Latin1.GetString(buf, 0, n);
                    lock (_listLock)
                    {
                        p.SocStr += s;
                        MSocketClientRead(p);
                    }
                }
            }
            catch { }
            finally
            {
                OnClientDisconnected(p);
                try { p.Socket.Close(); } catch { }
            }
        }

        // 对应 MSocketClientDisconnect：按 Socket 找出并释放条目
        private void OnClientDisconnected(TMsgServerInfo p)
        {
            lock (_listLock)
            {
                for (int i = 0; i < ServerList.Count; i++)
                {
                    if (ServerList[i] == p)
                    {
                        ServerList.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        // 对应 MSocketClientError
        private void MSocketClientError(TMsgServerInfo p)
        {
            // ErrorCode := 0;
            try { p.Socket.Close(); } catch { }
        }

        // ====================================================================
        // RecalcServerUserCount / GetServerShortName / IsValidServerLimitiation
        // ====================================================================
        private void RecalcServerUserCount(string svname)
        {
            int count = 0;
            for (int i = 0; i < ServerList.Count; i++)
            {
                if (ServerList[i].ServerName == svname)
                    count = count + ServerList[i].UserCount;
            }
            for (int i = 0; i < ServerCount; i++)
            {
                if (ServerUserCountArr[i].ShortName == svname)
                {
                    ServerUserCountArr[i].CurrentUser = count;
                    break;
                }
            }
        }

        public string GetServerShortName(string svlongname)
        {
            string result = "";
            for (int i = 0; i < ServerCount; i++)
            {
                if (ServerUserCountArr[i].ServerName == svlongname)
                {
                    result = ServerUserCountArr[i].ShortName;
                    break;
                }
            }
            return result;
        }

        public bool IsValidServerLimitiation(string svname)
        {
            bool result = true;
            for (int i = 0; i < ServerCount; i++)
            {
                if (ServerUserCountArr[i].ServerName == svname)
                {
                    if (ServerUserCountArr[i].CurrentUser > ServerUserCountArr[i].MaxUser)
                        result = false;
                    break;
                }
            }
            return result;
        }

        // ====================================================================
        // ArrangeNameServerList — 同名服按 ServerIndex 排序插入
        // ====================================================================
        public void ArrangeNameServerList(int index)
        {
            int i, k, j, n;
            TMsgServerInfo ms;
            if (index >= ServerList.Count) return;
            ms = ServerList[index];
            ServerList.RemoveAt(index);

            for (i = 0; i < ServerList.Count; i++)
            {
                if (ServerList[i].ServerName == ms.ServerName)
                {
                    // 把该服条目插入到同组中 ServerIndex 正确的位置
                    if (ms.ServerIndex > ServerList[i].ServerIndex)
                    {
                        ServerList.Insert(i, ms);
                    }
                    else
                    {
                        n = i + 1;
                        for (k = n; k < ServerList.Count; k++)
                        {
                            if (ServerList[k].ServerName == ms.ServerName)
                            {
                                if (ms.ServerIndex > ServerList[k].ServerIndex)
                                {
                                    ServerList.Insert(k, ms);
                                    for (j = k + 1; j < ServerList.Count; j++)
                                    {
                                        if ((ServerList[j].ServerName == ms.ServerName) &&
                                            (ServerList[j].ServerIndex == ms.ServerIndex))
                                        {
                                            ServerList.RemoveAt(j); // 删除同 index 旧条目
                                            break;
                                        }
                                    }
                                    return;
                                }
                                n = k + 1; // ServerList.Insert(k+1, ms);
                            }
                        }
                        ServerList.Insert(n, ms);
                    }
                    return;
                }
            }
            ServerList.Add(ms);
        }

        // ====================================================================
        // MSocketClientRead — 收包解析 '(ident/body)' 并分发
        // ====================================================================
        private void MSocketClientRead(TMsgServerInfo p)
        {
            string bufStr = p.SocStr;
            while (DelphiString.Pos(")", bufStr) > 0)
            {
                bufStr = HUtil32.ArrestStringEx(bufStr, "(", ")", out string str);
                if (str != "")
                {
                    str = HUtil32.GetValidStr3(str, out string data, new char[] { '/' });
                    int ident = HUtil32.Str_ToInt(data, -1);
                    switch (ident)
                    {
                        case Grobal2.ISM_USERCLOSED:
                        {
                            str = HUtil32.GetValidStr3(str, out string uid, new char[] { '/' });
                            CertifyCloseUser(uid, HUtil32.Str_ToInt(str, 0));
                            break;
                        }
                        case Grobal2.ISM_SHIFTVENTURESERVER:
                        {
                            SendInterServerMsg(Grobal2.ISM_SHIFTVENTURESERVER, str);
                            break;
                        }
                        case Grobal2.ISM_USERCOUNT:
                        {
                            str = HUtil32.GetValidStr3(str, out string svname, new char[] { '/' });
                            str = HUtil32.GetValidStr3(str, out string data2, new char[] { '/' });
                            p.ServerName = svname;
                            p.ServerIndex = HUtil32.Str_ToInt(data2, 0);
                            p.UserCount = HUtil32.Str_ToInt(str, 0);
                            p.CheckTime = (uint)Environment.TickCount;
                            int idx = ServerList.IndexOf(p);
                            if (idx >= 0) ArrangeNameServerList(idx);
                            TotalUserCount = GetTotalUserCount();
                            if (TotalUserCount > MaxTotalUserCount)
                                MaxTotalUserCount = TotalUserCount;
                            SendInterServerMsg(Grobal2.ISM_TOTALUSERCOUNT, TotalUserCount.ToString());
                            RecalcServerUserCount(svname);
                            break;
                        }
                    }
                }
            }
            p.SocStr = bufStr;
        }

        public int GetTotalUserCount()
        {
            int result = 0;
            for (int i = 0; i < ServerList.Count; i++)
                result = result + ServerList[i].UserCount;
            return result;
        }

        // ====================================================================
        // 发送系列
        // ====================================================================
        private void SendText(TcpClient socket, string s)
        {
            try
            {
                var stream = socket.GetStream();
                // 同上：ASCII 会把非 ASCII 字节变成 '?' 发出去。按 Latin-1 逐字节还原，
                // 与 Delphi AnsiString 的发包字节完全一致（纯 ASCII 报文行为不变）。
                var b = Ansi.GetBytes(s);
                stream.Write(b, 0, b.Length);
            }
            catch { }
        }

        // 广播给所有已连接服
        public void SendInterServerMsg(int msg, string body)
        {
            string str = "(" + msg + "/" + body + ")";
            for (int i = 0; i < ServerList.Count; i++)
            {
                if (ServerList[i].Socket.Connected)
                    SendText(ServerList[i].Socket, str);
            }
        }

        // 发给指定短名（shrname 为空则广播）的服
        public void SendNamedServerMsg(string svname, int msg, string body)
        {
            string shrname = GetServerShortName(svname);
            string str = "(" + msg + "/" + body + ")";
            var targets = new List<string>();
            for (int i = 0; i < ServerList.Count; i++)
            {
                if ((ServerList[i].Socket.Connected) &&
                    ((ServerList[i].ServerName == shrname) || (shrname == "")))
                {
                    if (ServerList[i].Socket.Connected)
                    {
                        SendText(ServerList[i].Socket, str);
                        targets.Add(ServerList[i].ServerName + "@" + ServerList[i].RemoteAddress);
                    }
                }
            }
        }

        // 发给指定 socket
        // TODO: 原参数为 TCustomWinSocket；LMain 侧若持有 TcpClient 可直接调用。
        public void SendServerMsg(TcpClient socket, int msg, string body)
        {
            string str = "(" + msg + "/" + body + ")";
            SendText(socket, str);
        }

        // ====================================================================
        // 跨单元（LMain）桥接钩子 —— TODO 待 LMain.cs 落地后接管
        // ====================================================================
        // TODO: 原 FrmMain.Memo1.Lines.Add(...)；现暂写调试输出。
        private void LogMsg(string msg)
        {
            Debug.WriteLine(msg);
        }

        // 对应台湾 MasSock.pas:316 FrmMain.CertifyCloseUser(uid, cert)：
        // M2 下线/踢人经 ISM_USERCLOSED 通知，转发 LMain 主窗体清除 CertList 准入记录。
        private void CertifyCloseUser(string uid, int cert)
        {
            try { LMain.FrmMain?.CertifyCloseUser(uid, cert); } catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            FormDestroy(null, EventArgs.Empty);
        }
    }
}
