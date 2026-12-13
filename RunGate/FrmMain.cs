using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using RunGate.Common;
using RunGate.Sockets;

namespace RunGate
{
    // ======================================================================
    // BCmain2.pas 的 type 段（1:1）
    // 【说明】TUserInfo 在 Delphi 是 record。这里用 class 表示：
    //   本程序中从不整体赋值该记录，只按字段读写，语义完全一致。
    // ======================================================================

    public class TUserInfo
    {
        public TCustomWinSocket Socket;      // TCustomWinSocket
        public string SocData = "";          // 收包缓存
        public string SendData = "";         // 待发送缓存
        public int ServerUserIndex;          // 服务器侧 UserList 的 index
        public int PriviousCheckCode;
        public int CrackWanrningLevel;
        public bool BoLoginCode;
        public bool SendLock;
        public uint SendLatestTime;
        public int CheckSendLength;
        public bool SendAvailable;
        public bool SendCheck;
        public uint TimeOutTime;
        public int ReceiveLength;
        public uint ReceiveTime;
        public int shandle;
        public string RemoteAddr = "";
    }

    public class TSendUserData
    {
        public int uindex;      // 用户数组下标
        public int shandle;
        public string data = "";    // 数据
    }

    public class TReceiveData
    {
        public byte[] p;
        public int len;
    }

    /// <summary>
    /// BCmain2.pas 的 TFrmMain —— 1:1 移植。
    ///
    /// 所有过程/函数与原文的对应关系见各方法上方的注释。
    /// 单元级全局变量（BCmain2.pas 的 interface var 段）在这里用实例字段表示，
    /// 因为本程序只有一个 TFrmMain 实例，行为等价。
    /// </summary>
    public partial class TFrmMain : Form
    {
        // ---- const（BCmain2.pas）----
        public const string VER_STR = "v040225:";
        // Delphi: const FOREIGNVERSION = TRUE;  —— 用 static readonly 保留可读的 if/else 结构
        // （若用 const，编译器会把 else 分支判为不可达并报警告。）
        public static readonly bool FOREIGNVERSION = true;
        public const int MAX_USER = 1000;
        public const int MAX_CLIENTRECEIVELENGTH = 300;   // 100 BYTE PER SEC
        public const int MAX_CHECKSENDLENGTH = 512;
        public const int MAX_RADDR = 4;

        /// <summary>.dpr 中的全局变量 FrmMain。</summary>
        public static TFrmMain FrmMain;

        // ---- 端口（原始初值，随后被 mirgate.ini 覆盖）----
        private int ServerPort = 5100;
        private int GateBasePort = 7100;

        // ---- private 字段（BCmain2.pas 的 private 段）----
        private int UserCount;
        private string lastsendstr;           // 原文声明但未使用
        private readonly List<string> DisplayMsg = new List<string>();
        private uint chktime;
        private uint sendremtime;
        private bool connected;
        private readonly List<string> LackAddrs = new List<string>();
        private uint loopstarttime;
        private uint looptime, receivetime;
        private uint sendtime;
        private uint tryconntime;
        private uint displaytime;

        private int lt_receivelen;
        private uint lt_receivetime;
        private int lc_receivelen;
        private int lc_sendlen;
        private int lc_sendlenclient;
        private int lt_sendserver1;
        private int lt_sendserver2;
        private int lt_sendserver3;

        // DecodeTimerTimer 里的 typed const：busy: Boolean = FALSE
        // 【事实】原代码从未把它置 TRUE，因此这段保护实际不生效；此处照样保留。
        private bool busy;

        // ---- interface var 段 ----
        private readonly List<TReceiveData> ReceiveBuffers = new List<TReceiveData>();
        private byte[] pReceiveBuf;
        private int ReceiveBufLen;
        private readonly List<TSendUserData> ReceiveSocList = new List<TSendUserData>();
        private readonly List<TSendUserData> SendUserBuffer = new List<TSendUserData>();

        private readonly List<string> ServerAddrList = new List<string>();
        private int ServerIndex;

        private bool ServerConnection;
        private uint ServerCheckTime;
        private bool ServerBusy;
        private int SendHoldCount;
        private int ServerSendHolds;
        private int ActiveConnectionCount;
        // Delphi 的 UserInfos 是 record 数组，元素天生存在；C# 里类数组需要逐个 new。
        private readonly TUserInfo[] UserInfos = CreateUserInfoArray();
        private bool UserHold;
        private uint UserHoldTime;
        private readonly List<string> AbusiveList = new List<string>();
        private int SendToServerMaxTime;
        private uint MaxTime1;
        private uint MaxTime2;
        private bool BoShowByByte;

        private int ErrorCount1;
        private int ErrorCount2;
        private int ErrorCount3;
        private int ErrorCount4;
        private int ErrorCount5;

        // ==================================================================
        public TFrmMain()
        {
            InitializeComponent();
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            FormCreate();
        }

        private static TUserInfo[] CreateUserInfoArray()
        {
            var a = new TUserInfo[MAX_USER];
            for (int i = 0; i < MAX_USER; i++) a[i] = new TUserInfo();
            return a;
        }

        // 与 Delphi 的 GetTickCount 一致：DWORD（uint），差值天然支持回绕。
        private static uint GetTickCount() => unchecked((uint)Environment.TickCount);

        private static string IntToStr(int v) => v.ToString(CultureInfo.InvariantCulture);

        private static string IntToStr(uint v) => v.ToString(CultureInfo.InvariantCulture);

        // ==================================================================
        // function CheckListValid (alist: TStringList);
        // 【事实】原文循环条件为 i >= Count-1，即最后一个元素从不检查（原样保留）。
        // ==================================================================
        private static void CheckListValid(List<string> alist)
        {
            int i = 0;
            while (true)
            {
                if (i >= alist.Count - 1) break;
                if (alist[i].Trim() == "")
                {
                    alist.RemoveAt(i);
                    continue;
                }
                i++;
            }
        }

        // ==================================================================
        // function LoadAbusiveList (flname: string): Boolean;
        // ==================================================================
        private bool LoadAbusiveList(string flname)
        {
            if (File.Exists(flname))
            {
                AbusiveList.Clear();
                AbusiveList.AddRange(ReadAllLinesAnsi(flname));
                CheckListValid(AbusiveList);
                return true;
            }
            return false;
        }

        /// <summary>TStringList.LoadFromFile 的等价实现（按 ANSI 字节读入，保留空行）。</summary>
        private static List<string> ReadAllLinesAnsi(string path)
        {
            byte[] all = File.ReadAllBytes(path);
            string text = Ansi.Latin1.GetString(all);
            var lines = new List<string>();
            int p = 0;
            while (p < text.Length)
            {
                int e = p;
                while (e < text.Length && text[e] != '\r' && text[e] != '\n') e++;
                lines.Add(text.Substring(p, e - p));
                if (e < text.Length)
                {
                    if (text[e] == '\r' && e + 1 < text.Length && text[e + 1] == '\n') e++;
                    e++;
                }
                p = e;
            }
            return lines;
        }

        // ==================================================================
        // function ChangeAbusiveText (var str: string): Boolean;
        // 内嵌 function strstr 逐行等价移植（含 DBCS 前导字节 0xB0 的跳字节逻辑）。
        // ==================================================================
        private bool ChangeAbusiveText(ref string str)
        {
            bool result = false;
            int dlen = str.Length;

            for (int i = 0; i < AbusiveList.Count; i++)
            {
                string element = AbusiveList[i];
                int slen = element.Length;
                if (slen <= dlen)
                {
                    int pl = element.Length;
                    int dl = str.Length;
                    while (true)
                    {
                        int fptr = StrStr(element, str, pl, dl);
                        if (fptr >= 0)
                        {
                            char[] arr = str.ToCharArray();
                            string before = str;
                            for (int k = 0; k < pl && fptr + k < arr.Length; k++)
                                arr[fptr + k] = '*';
                            str = new string(arr);
                            result = true;

                            // 【差异】原实现此处会无限循环（若词条全为 '*''），这里加保护。
                            if (str == before) break;
                        }
                        else
                        {
                            break;
                        }
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// 原 BCmain2.pas 内嵌的 strstr（按字节扫描，遇到 &gt;=$B0 的前导字节额外跳 1 字节）。
        /// 返回值是 d 中的字节下标，找不到返回 -1（对应原代码的 nil）。
        /// </summary>
        private static int StrStr(string e, string d, int elen, int dlen)
        {
            if (elen <= 0) return -1;   // 【保护】空词条不可能匹配，避免索引越界

            int result = -1;
            int old = elen;
            int dPos = 0;
            int ePos = 0;
            int el;
            int dl = dlen;

            while (true)
            {
                if (dl <= 0) break;
                if (d[dPos] == e[ePos])
                {
                    int eptr = ePos;
                    result = dPos;
                    el = old;
                    while (true)
                    {
                        if (d[dPos] != e[eptr])
                        {
                            result = -1;
                            break;
                        }
                        dl--;
                        el--;
                        if (dl <= 0 || el <= 0)
                        {
                            if (el > 0) result = -1;
                            return result;
                        }
                        dPos++;
                        eptr++;
                    }
                }
                else
                {
                    if (d[dPos] >= 0xB0)
                    {
                        dPos++;
                        dl--;
                    }
                }
                dPos++;
                dl--;
            }
            return result;
        }

        // ==================================================================
        // procedure TFrmMain.FormCreate(Sender: TObject);
        // ==================================================================
        private void FormCreate()
        {
            loopstarttime = GetTickCount();
            ServerAddrList.Clear();

            var ini = new IniFile(".\\mirgate.ini");

            Panel1.BackColor = HUtil32.GetDefColorByName(ini.ReadString("server", "Color", "LTGRAY"));
            Text = VER_STR + ini.ReadString("server", "Title", "");
            ServerPort = ini.ReadInteger("server", "ServerPort", ServerPort);
            GateBasePort = ini.ReadInteger("server", "GatePort", GateBasePort);
            int sidx = Math.Abs(ini.ReadInteger("server", "index", 0));
            string s1 = ini.ReadString("server", "Server1", "");
            string s2 = ini.ReadString("server", "Server2", "");
            string s3 = ini.ReadString("server", "Server3", "");
            string s4 = ini.ReadString("server", "Server4", "");
            string s5 = ini.ReadString("server", "Server5", "");

            int n = 0;
            if (s1 != "") { CbAddrs.Items.Add(s1 + " (" + IntToStr(n) + ")"); n++; }
            if (s2 != "") { CbAddrs.Items.Add(s2 + " (" + IntToStr(n) + ")"); n++; }
            if (s3 != "") { CbAddrs.Items.Add(s3 + " (" + IntToStr(n) + ")"); n++; }
            if (s4 != "") { CbAddrs.Items.Add(s4 + " (" + IntToStr(n) + ")"); n++; }
            if (s5 != "") { CbAddrs.Items.Add(s5 + " (" + IntToStr(n) + ")"); n++; }

            if (sidx < CbAddrs.Items.Count)
            {
                CbAddrs.SelectedIndex = sidx;
                ServerIndex = sidx;
            }

            UserCount = 0;
            BoShowByByte = true;

            // ReceiveBuffers / DisplayMsg / LackAddrs / AbusiveList / ReceiveSocList / SendUserBuffer
            // 在字段初始化处已创建。

            if (FOREIGNVERSION)
            {
                if (!LoadAbusiveList("!Abuse.txt"))
                    MessageBox.Show(this, "!Abuse.txt not found.");
            }
            else
            {
                // 原文件里的韩文 ANSI 字符串：'욕설정보.txt'
                if (!LoadAbusiveList("욕설정보.txt"))
                    MessageBox.Show(this, "욕설정보를 읽을 수 없습니다.");
            }

            ServerConnection = false;

            ServerBusy = false;
            SendHoldCount = 0;
            ServerSendHolds = 0;
            chktime = GetTickCount();

            UserHold = false;
            UserHoldTime = GetTickCount();

            for (int i = 0; i < MAX_USER; i++)
            {
                TUserInfo u = UserInfos[i];
                u.Socket = null;
                u.SocData = "";
                u.SendData = "";
                u.ServerUserIndex = 0;
                u.PriviousCheckCode = -1;
                u.CrackWanrningLevel = 0;
                u.BoLoginCode = true;
                u.SendLock = false;
                u.SendLatestTime = GetTickCount();
                u.SendAvailable = true;
                u.SendCheck = false;
                u.CheckSendLength = 0;
                u.ReceiveLength = 0;
                u.ReceiveTime = GetTickCount();
                u.shandle = -1;
                // 注意：原文没有初始化 RemoteAddr（保持空串）。
            }

            SendToServerMaxTime = 100;
            MaxTime1 = 50;
            MaxTime2 = 50;

            ClientSocket.Active = false;
            tryconntime = GetTickCount() - 25 * 1000;
            displaytime = GetTickCount();

            connected = false;

            BtnRunClick(null);
        }

        // ==================================================================
        // procedure TFrmMain.FormDestroy(Sender: TObject);
        // ==================================================================
        private void FormDestroy()
        {
            // Delphi 里是手工 Free；这里由 GC 回收，只需清空引用。
            ReceiveBuffers.Clear();
            AbusiveList.Clear();
            ReceiveSocList.Clear();
            SendUserBuffer.Clear();
        }

        // ==================================================================
        // procedure TFrmMain.ClearSendDataInfo;
        // ==================================================================
        private void ClearSendDataInfo()
        {
            for (int i = 0; i < MAX_USER; i++)
            {
                UserInfos[i].shandle = -1;
                UserInfos[i].Socket = null;
            }
        }

        // ==================================================================
        // procedure TFrmMain.ClientSocketConnect
        // ==================================================================
        private void ClientSocketConnect(TCustomWinSocket Socket)
        {
            ServerConnection = true;
            UserCount = 0;
            ServerCheckTime = GetTickCount();
            try
            {
                for (int i = 0; i < MAX_USER; i++)
                {
                    UserInfos[i].Socket = null;
                    UserInfos[i].shandle = -1;
                }
            }
            finally
            {
            }
            ClearSendDataInfo();
            connected = true;
        }

        // ==================================================================
        // procedure TFrmMain.ClientSocketDisconnect
        // ==================================================================
        private void ClientSocketDisconnect(TCustomWinSocket Socket)
        {
            for (int i = 0; i < MAX_USER; i++)
            {
                if (UserInfos[i].Socket != null)
                {
                    UserInfos[i].Socket.Close();
                    UserInfos[i].Socket = null;
                    UserInfos[i].shandle = -1;
                }
            }
            ClearSendDataInfo();

            pReceiveBuf = null;
            ReceiveBufLen = 0;

            ReceiveBuffers.Clear();

            ServerConnection = false;
            UserCount = 0;
            EdUserCount.Text = IntToStr(UserCount);
            connected = false;
        }

        // ==================================================================
        // procedure TFrmMain.ClientSocketError
        // ==================================================================
        private void ClientSocketError(TCustomWinSocket Socket, TErrorEvent ErrorEvent, ref int ErrorCode)
        {
            ClientSocket.Close();
            // ClientSocketDisconnect(Sender, Socket);   // 原文此行被注释
            ErrorCode = 0;
            connected = false;
        }

        // ==================================================================
        // procedure TFrmMain.ClientSocketRead
        // ==================================================================
        private void ClientSocketRead(TCustomWinSocket Socket)
        {
            try
            {
                uint start = GetTickCount();

                int len = Socket.ReceiveLength();
                byte[] p = new byte[len];
                Socket.ReceiveBuf(p, len);

                ProcReceiveBuffer(p, len);

                lt_receivelen += len;

                uint ll = GetTickCount() - start;
                if (ll > receivetime) receivetime = ll;
            }
            catch
            {
                Memo.Lines.Add("[Exception] ClientSocketRead");
            }
        }

        // ==================================================================
        // function CharCount (str: string; chr: char): integer;
        // ==================================================================
        private static int CharCount(string str, char chr)
        {
            int result = 0;
            for (int i = 0; i < str.Length; i++)
            {
                if (str[i] == chr) result++;
            }
            return result;
        }

        // ==================================================================
        // procedure TFrmMain.SendSocketS (pbin: PChar; len: integer);
        // ==================================================================
        public void SendSocketS(byte[] pbin, int len)
        {
            if (ClientSocket.Socket.Connected)
            {
                ClientSocket.Socket.SendBuf(pbin, len);
            }
        }

        // ==================================================================
        // procedure TFrmMain.SendSocketMsgS
        //   (ident: integer; uindex: word; socnum: integer; srvindex: word;
        //    len: integer; pbin: PChar);
        // ==================================================================
        public void SendSocketMsgS(int ident, int uindex, int socnum, int srvindex, int len, byte[] pbin)
        {
            var msg = new Grobal2.TMsgHeader
            {
                Code = unchecked((int)Grobal2.MSG_CODE),
                SNumber = socnum,
                UserGateIndex = unchecked((ushort)uindex),   // Delphi 的 word 形参隐式截断
                Ident = unchecked((ushort)ident),
                UserListIndex = unchecked((ushort)srvindex),
                temp = 0,                                    // 【事实】原文未给 temp 赋值
                Length = len,
            };

            int buflen = Grobal2.MSG_HEADER_SIZE + len;
            byte[] p = new byte[buflen];
            Grobal2.WriteMsgHeader(p, 0, msg);
            if (pbin != null)
            {
                Array.Copy(pbin, 0, p, Grobal2.MSG_HEADER_SIZE, len);
            }
            SendSocketS(p, Grobal2.MSG_HEADER_SIZE + len);
        }

        // ==================================================================
        // procedure TFrmMain.ProcReceiveBuffer (pReceive: PChar; reclen: integer);
        // ==================================================================
        private void ProcReceiveBuffer(byte[] pReceive, int reclen)
        {
            try
            {
                // ReAllocMem(pReceiveBuf, ReceiveBufLen + reclen) + Move(...)
                byte[] merged = new byte[ReceiveBufLen + reclen];
                if (ReceiveBufLen > 0)
                    Array.Copy(pReceiveBuf, 0, merged, 0, ReceiveBufLen);
                if (reclen > 0)
                    Array.Copy(pReceive, 0, merged, ReceiveBufLen, reclen);

                int len = ReceiveBufLen + reclen;
                int work = 0;

                while (len >= Grobal2.MSG_HEADER_SIZE)
                {
                    Grobal2.TMsgHeader pheader = Grobal2.ReadMsgHeader(merged, work);

                    if (unchecked((uint)pheader.Code) == Grobal2.MSG_CODE)
                    {
                        int bodyLen = Math.Abs(pheader.Length);
                        if (len < Grobal2.MSG_HEADER_SIZE + bodyLen) break;

                        int pbody = work + Grobal2.MSG_HEADER_SIZE;

                        switch ((int)pheader.Ident)
                        {
                            case Grobal2.GM_CHECKSERVER:
                                ServerBusy = false;
                                ServerCheckTime = GetTickCount();
                                break;

                            case Grobal2.GM_SERVERUSERINDEX:
                                if (pheader.UserGateIndex < MAX_USER)
                                {
                                    if (UserInfos[pheader.UserGateIndex].shandle == pheader.SNumber)
                                    {
                                        UserInfos[pheader.UserGateIndex].ServerUserIndex = pheader.UserListIndex;
                                    }
                                }
                                break;

                            case Grobal2.GM_RECEIVE_OK:
                                SendSocketMsgS(Grobal2.GM_RECEIVE_OK, 0, 0, 0, 0, null);
                                break;

                            case Grobal2.GM_DATA:
                                ProcessMakeSocketStr(pheader.SNumber, pheader.UserGateIndex, merged, pbody, pheader.Length);
                                break;

                            case Grobal2.GM_TEST:
                                // i := 0;
                                break;

                            default:
                                ErrorCount1++;
                                break;
                        }

                        work += Grobal2.MSG_HEADER_SIZE + bodyLen;
                        len -= Grobal2.MSG_HEADER_SIZE + bodyLen;
                    }
                    else
                    {
                        // 头不同步：逐字节滑动
                        work++;
                        len--;
                        ErrorCount2++;
                    }
                }

                if (len > 0)
                {
                    byte[] ptemp = new byte[len];
                    Array.Copy(merged, work, ptemp, 0, len);
                    pReceiveBuf = ptemp;
                    ReceiveBufLen = len;
                }
                else
                {
                    pReceiveBuf = null;
                    ReceiveBufLen = 0;
                }
            }
            catch
            {
                Memo.Lines.Add("[Exception] ProcReceiveBuffer");
            }
        }

        // ==================================================================
        // procedure TFrmMain.DecodeTimerTimer(Sender: TObject);
        // ==================================================================
        private void DecodeTimerTimer(object Sender)
        {
            uint ll;

            if (busy) return;

            try
            {
                // ---- 每秒刷新统计 ----
                if (GetTickCount() - lt_receivetime >= 1000)
                {
                    lt_receivetime = GetTickCount();

                    if (!BoShowByByte)
                    {
                        Label5.Text = IntToStr(lc_receivelen / 1024) + "KB/" +
                                      IntToStr(lt_receivelen / 1024) + "KB";
                        Label7.Text = IntToStr(lt_sendserver1 / 1024) + "KB/" +
                                      IntToStr(lt_sendserver2 / 1024) + "KB/" +
                                      IntToStr(lt_sendserver3 / 1024) + "KB - " +
                                      IntToStr(lc_sendlen / 1024) + "KB/" +
                                      IntToStr(lc_sendlenclient / 1024) + "KB";
                    }
                    else
                    {
                        Label5.Text = IntToStr(lc_receivelen) + "B/" +
                                      IntToStr(lt_receivelen) + "B";
                        Label7.Text = IntToStr(lt_sendserver1) + "B/" +
                                      IntToStr(lt_sendserver2) + "B/" +
                                      IntToStr(lt_sendserver3) + "B - " +
                                      IntToStr(lc_sendlen) + "B/" +
                                      IntToStr(lc_sendlenclient) + "B";
                    }

                    lt_receivelen = 0;
                    lc_receivelen = 0;
                    lc_sendlen = 0;
                    lc_sendlenclient = 0;
                    lt_sendserver1 = 0;
                    lt_sendserver2 = 0;
                    lt_sendserver3 = 0;
                }

                // ---- 客户端上行数据 -> 服务器 ----
                try
                {
                    uint start = GetTickCount();
                    while (true)
                    {
                        if (ReceiveSocList.Count <= 0) break;
                        TSendUserData psend = ReceiveSocList[0];
                        ReceiveSocList.RemoveAt(0);
                        ProcessUserPacket(psend);
                        if (GetTickCount() - start > MaxTime1) break;
                    }
                }
                catch
                {
                    Memo.Lines.Add("[Exception] DecodeTimerTImer->ProcessUserPacket");
                }

                // ---- 服务器下行数据 -> 客户端 ----
                try
                {
                    uint start = GetTickCount();
                    while (true)
                    {
                        if (SendUserBuffer.Count <= 0) break;
                        TSendUserData psend = SendUserBuffer[0];
                        SendUserBuffer.RemoveAt(0);
                        ProcessPacket(psend);
                        if (GetTickCount() - start > MaxTime2) break;
                    }
                }
                catch
                {
                    Memo.Lines.Add("[Exception] DecodeTimerTImer->ProcessPacket");
                }

                // ---- 自适应调度 + 冲刷各用户积压 ----
                try
                {
                    uint start = GetTickCount();
                    if (GetTickCount() - sendremtime > 300)
                    {
                        sendremtime = GetTickCount();

                        if (ReceiveSocList.Count > 0)
                        {
                            if (MaxTime1 < 300) MaxTime1++;
                        }
                        else
                        {
                            if (MaxTime1 > 30) MaxTime1--;
                        }

                        if (SendUserBuffer.Count > 0)
                        {
                            if (MaxTime2 < 300) MaxTime2++;
                        }
                        else
                        {
                            if (MaxTime2 > 30) MaxTime2--;
                        }

                        for (int i = 0; i < MAX_USER; i++)
                        {
                            if (UserInfos[i].Socket != null)
                            {
                                if (UserInfos[i].SendData != "")
                                {
                                    var sdata = new TSendUserData
                                    {
                                        uindex = i,
                                        shandle = UserInfos[i].shandle,
                                        data = "",
                                    };
                                    ProcessPacket(sdata);
                                    if (GetTickCount() - start > 20) break;
                                }
                            }
                        }
                    }
                }
                catch
                {
                    Memo.Lines.Add("[Exception] DecodeTimerTImer->ProcessPacket 2");
                }

                // ---- 每 2 秒一次：检查码 / 服务器心跳 ----
                if (GetTickCount() - chktime > 2000)
                {
                    chktime = GetTickCount();

                    if (ServerConnection)
                    {
                        SendSocketMsgS(Grobal2.GM_CHECKCLIENT, 0, 0, 0, 0, null);
                    }

                    if (GetTickCount() - ServerCheckTime > 60 * 1000)
                    {
                        ServerBusy = true;
                        ClientSocket.Close();
                    }

                    if (looptime > 50) looptime -= 20;
                    if (receivetime > 1) receivetime--;
                    if (sendtime > 1) sendtime--;
                }

                busy = false;
            }
            catch
            {
                Memo.Lines.Add("[Exception] DecodeTimer");
                busy = false;
            }

            ll = GetTickCount() - loopstarttime;
            loopstarttime = GetTickCount();
            if (ll > looptime) looptime = ll;

            if (GetTickCount() - displaytime > 1000)
            {
                displaytime = GetTickCount();
                Label2.Text = "Loop <" + IntToStr(looptime);
                Label3.Text = "Rece <" + IntToStr(receivetime);
                Label4.Text = "Send <" + IntToStr(sendtime) + " Lim" + IntToStr(MaxTime1) + "/" + IntToStr(MaxTime2);
            }
        }

        // ==================================================================
        // procedure TFrmMain.ProcessMakeSocketStr
        //   (shandle, uindex: integer; pbody: PChar; len: integer);
        // ==================================================================
        private void ProcessMakeSocketStr(int shandle, int uindex, byte[] pbody, int pbodyOff, int len)
        {
            try
            {
                string makestr = "";

                if (len < 0)
                {
                    // short message...
                    makestr = "#" + Grobal2.StrPas(pbody, pbodyOff) + "!";
                }
                else
                {
                    if (len >= Grobal2.DEFAULT_MSG_SIZE)
                    {
                        Grobal2.TDefaultMessage pdef = Grobal2.ReadDefaultMessage(pbody, pbodyOff);
                        if (len > Grobal2.DEFAULT_MSG_SIZE)
                        {
                            makestr = "#" + EDCode.EncodeMessage(pdef) +
                                      Grobal2.StrPas(pbody, pbodyOff + Grobal2.DEFAULT_MSG_SIZE) + "!";
                        }
                        else
                        {
                            makestr = "#" + EDCode.EncodeMessage(pdef) + "!";
                        }
                    }
                }

                if (uindex >= 0 && uindex < MAX_USER && makestr != "")
                {
                    var psend = new TSendUserData
                    {
                        uindex = uindex,
                        shandle = shandle,
                        data = makestr,
                    };
                    SendUserBuffer.Add(psend);
                }
            }
            catch
            {
                Memo.Lines.Add("[Exception] ProcessMakeSocketStr");
            }
        }

        // ==================================================================
        // procedure TFrmMain.ProcessUserPacket (psend: PTSendUserData);
        // 客户端 -> 服务器方向
        // ==================================================================
        private void ProcessUserPacket(TSendUserData psend)
        {
            int code, len, errcount;
            string workstr, data = "", head, body, say, whostr;
            byte[] pbuf;
            Grobal2.TDefaultMessage msg;

            try
            {
                errcount = 0;
                lt_sendserver1 += psend.data.Length;

                if (psend.uindex >= 0 && psend.uindex < MAX_USER)
                {
                    if (UserInfos[psend.uindex].shandle == psend.shandle &&
                        UserInfos[psend.uindex].CrackWanrningLevel < 10)
                    {
                        // 积压超过 20000 字节：判定为异常客户端
                        if (UserInfos[psend.uindex].SocData.Length > 20000)
                        {
                            UserInfos[psend.uindex].SocData = "";
                            UserInfos[psend.uindex].CrackWanrningLevel = 99;
                            psend.data = "";
                        }

                        workstr = UserInfos[psend.uindex].SocData + psend.data;

                        // ---- 按 '#' ... '!' 分帧 ----
                        while (CharCount(workstr, '!') >= 1)
                        {
                            data = "";
                            workstr = HUtil32.ArrestStringEx(workstr, "#", "!", out data);

                            if (data.Length > 2)
                            {
                                code = HUtil32.Str_ToInt(data.Substring(0, 1), 99);

                                if (code == UserInfos[psend.uindex].PriviousCheckCode)
                                {
                                    UserInfos[psend.uindex].CrackWanrningLevel++;
                                    continue;   // 校验码重复的包丢弃
                                }
                                else
                                {
                                    UserInfos[psend.uindex].PriviousCheckCode = code;
                                }

                                data = data.Substring(1);   // Copy(data, 2, Length(data)-1)
                                len = data.Length;

                                if (len >= Grobal2.DEFBLOCKSIZE)
                                {
                                    if (UserInfos[psend.uindex].BoLoginCode)
                                    {
                                        // 登录后第一条消息
                                        lt_sendserver2 += data.Length;
                                        UserInfos[psend.uindex].BoLoginCode = false;
                                        data = "#" + IntToStr(code) + data + "!";
                                        pbuf = Ansi.GetBytesWithNul(data);
                                        SendSocketMsgS(Grobal2.GM_DATA,
                                                       psend.uindex,
                                                       UserInfos[psend.uindex].Socket.SocketHandle,
                                                       UserInfos[psend.uindex].ServerUserIndex,
                                                       pbuf.Length,
                                                       pbuf);
                                    }
                                    else
                                    {
                                        lt_sendserver3 += data.Length;

                                        // 一般消息
                                        if (len == Grobal2.DEFBLOCKSIZE)
                                        {
                                            head = data;
                                            body = "";
                                        }
                                        else
                                        {
                                            head = HUtil32.DelphiCopy(data, 1, Grobal2.DEFBLOCKSIZE);
                                            body = HUtil32.DelphiCopy(data, Grobal2.DEFBLOCKSIZE + 1, data.Length - Grobal2.DEFBLOCKSIZE);
                                        }

                                        msg = EDCode.DecodeMessage(head);

                                        if (body != "")
                                        {
                                            if (msg.Ident == Grobal2.CM_SAY)
                                            {
                                                // 说话内容：脏话过滤
                                                say = EDCode.DecodeString(body);
                                                if (say != "")
                                                {
                                                    if (say[0] == '/')
                                                    {
                                                        say = HUtil32.GetValidStr3(say, out whostr, new[] { ' ' });
                                                        ChangeAbusiveText(ref say);
                                                        say = whostr + " " + say;
                                                    }
                                                    else
                                                    {
                                                        if (say[0] != '@')
                                                            ChangeAbusiveText(ref say);
                                                    }
                                                }
                                                body = EDCode.EncodeString(say);
                                            }

                                            byte[] bodyBytes = Ansi.GetBytesWithNul(body);
                                            pbuf = new byte[Grobal2.DEFAULT_MSG_SIZE + bodyBytes.Length];
                                            Grobal2.WriteDefaultMessage(pbuf, 0, msg);
                                            Array.Copy(bodyBytes, 0, pbuf, Grobal2.DEFAULT_MSG_SIZE, bodyBytes.Length);

                                            SendSocketMsgS(Grobal2.GM_DATA,
                                                           psend.uindex,
                                                           UserInfos[psend.uindex].Socket.SocketHandle,
                                                           UserInfos[psend.uindex].ServerUserIndex,
                                                           pbuf.Length,
                                                           pbuf);
                                        }
                                        else
                                        {
                                            pbuf = new byte[Grobal2.DEFAULT_MSG_SIZE];
                                            Grobal2.WriteDefaultMessage(pbuf, 0, msg);
                                            SendSocketMsgS(Grobal2.GM_DATA,
                                                           psend.uindex,
                                                           UserInfos[psend.uindex].Socket.SocketHandle,
                                                           UserInfos[psend.uindex].ServerUserIndex,
                                                           pbuf.Length,
                                                           pbuf);
                                        }
                                    }
                                }
                            }
                            else
                            {
                                if (errcount >= 1)
                                {
                                    workstr = "";
                                }
                                errcount++;
                                // break;
                            }
                        }

                        UserInfos[psend.uindex].SocData = workstr;
                    }
                    else
                    {
                        UserInfos[psend.uindex].SocData = "";
                    }
                }
            }
            catch
            {
                if (psend.uindex >= 0 && psend.uindex < MAX_USER)
                    data = "[" + UserInfos[psend.uindex].RemoteAddr + "]" + UserInfos[psend.uindex].SocData;
                Memo.Lines.Add("[Exception] ProcessUserPacket " + data);
            }
        }

        // ==================================================================
        // procedure TFrmMain.ProcessPacket (psend: PTSendUserData);
        // 服务器 -> 客户端方向
        // ==================================================================
        private void ProcessPacket(TSendUserData psend)
        {
            if (psend.uindex >= 0 && psend.uindex < MAX_USER)
            {
                if (UserInfos[psend.uindex].shandle == psend.shandle)
                {
                    lc_sendlen += psend.data.Length;
                    string makestr = UserInfos[psend.uindex].SendData + psend.data;

                    while (makestr != "")
                    {
                        string sstr;
                        if (makestr.Length > 250)
                        {
                            sstr = HUtil32.DelphiCopy(makestr, 1, 250);
                            makestr = HUtil32.DelphiCopy(makestr, 250 + 1, makestr.Length - 250);
                        }
                        else
                        {
                            sstr = makestr;
                            makestr = "";
                        }

                        TUserInfo u = UserInfos[psend.uindex];

                        if (!u.SendAvailable)
                        {
                            if (u.TimeOutTime < GetTickCount())
                            {
                                u.SendAvailable = true;
                                u.CheckSendLength = 0;
                                UserHold = true;
                                UserHoldTime = GetTickCount();
                            }
                        }

                        if (u.SendAvailable)
                        {
                            if (u.CheckSendLength >= 512)
                            {
                                if (!u.SendCheck)
                                {
                                    u.SendCheck = true;
                                    sstr = "*" + sstr;   // send verify code..
                                }

                                if (u.CheckSendLength >= 2048)
                                {
                                    u.SendAvailable = false;
                                    u.TimeOutTime = GetTickCount() + 3000;
                                }
                            }

                            if (u.Socket != null)
                            {
                                if (u.Socket.Connected)
                                {
                                    lc_sendlenclient += sstr.Length;
                                    u.Socket.SendText(sstr);
                                }
                            }

                            u.CheckSendLength += sstr.Length;
                        }
                        else
                        {
                            makestr = sstr + makestr;
                            break;
                        }
                    }

                    UserInfos[psend.uindex].SendData = makestr;
                }
            }
        }

        // ==================================================================
        // procedure TFrmMain.ServerSocketClientConnect
        // ==================================================================
        private void ServerSocketClientConnect(TCustomWinSocket Socket)
        {
            if (ServerConnection)
            {
                // 【差异】原文 uindex 未初始化（槽位满时使用栈上的垃圾值）；
                // 这里初始化为 -1，避免未定义行为。
                int uindex = -1;

                try
                {
                    for (int i = 0; i < MAX_USER; i++)
                    {
                        if (UserInfos[i].Socket == null)
                        {
                            UserInfos[i].Socket = Socket;
                            UserInfos[i].SocData = "";
                            UserInfos[i].SendData = "";
                            UserInfos[i].ServerUserIndex = 0;
                            UserInfos[i].PriviousCheckCode = -1;
                            UserInfos[i].CrackWanrningLevel = 0;
                            UserInfos[i].BoLoginCode = true;
                            UserInfos[i].SendLock = false;
                            UserInfos[i].SendLatestTime = GetTickCount();
                            UserInfos[i].SendAvailable = true;
                            UserInfos[i].SendCheck = false;
                            UserInfos[i].CheckSendLength = 0;
                            UserInfos[i].ReceiveLength = 0;
                            UserInfos[i].ReceiveTime = GetTickCount();
                            UserInfos[i].shandle = Socket.SocketHandle;
                            UserInfos[i].RemoteAddr = Socket.RemoteAddress;
                            uindex = i;
                            UserCount++;
                            break;
                        }
                    }
                }
                finally
                {
                }

                // send connection
                byte[] remote = Ansi.GetBytesWithNul(Socket.RemoteAddress);
                SendSocketMsgS(Grobal2.GM_OPEN, uindex, Socket.SocketHandle, 0,
                               Socket.RemoteAddress.Length + 1, remote);

                Socket.Data = uindex;
                EdUserCount.Text = IntToStr(UserCount);
                DisplayMsg.Add("Connect " + Socket.RemoteAddress);
            }
            else
            {
                Socket.Data = -1;
                Socket.Close();
                DisplayMsg.Add("Kick off " + Socket.RemoteAddress);
            }
        }

        // ==================================================================
        // procedure TFrmMain.ServerSocketClientDisconnect
        // ==================================================================
        private void ServerSocketClientDisconnect(TCustomWinSocket Socket)
        {
            int uindex = Socket.Data;

            if (uindex >= 0 && uindex < MAX_USER)
            {
                UserInfos[uindex].Socket = null;
                UserInfos[uindex].shandle = -1;
                UserCount--;

                if (ServerConnection)
                {
                    SendSocketMsgS(Grobal2.GM_CLOSE, 0, Socket.SocketHandle, 0, 0, null);
                    EdUserCount.Text = IntToStr(UserCount);
                    DisplayMsg.Add("Disconnect " + Socket.RemoteAddress);
                }
            }
        }

        // ==================================================================
        // procedure TFrmMain.ServerSocketClientError
        // ==================================================================
        private void ServerSocketClientError(TCustomWinSocket Socket, TErrorEvent ErrorEvent, ref int ErrorCode)
        {
            DisplayMsg.Add("Error " + IntToStr(ErrorCode) + ": " + Socket.RemoteAddress);
            Socket.Close();
            ErrorCode = 0;
        }

        // ==================================================================
        // procedure TFrmMain.ServerSocketClientRead
        // ==================================================================
        private void ServerSocketClientRead(TCustomWinSocket Socket)
        {
            try
            {
                uint start = GetTickCount();
                string data = Socket.ReceiveText();
                int uindex = Socket.Data;

                lc_receivelen += data.Length;

                if (CbShowSocData.Checked)
                    Memo.Lines.Add(data);

                if (uindex >= 0 && uindex < MAX_USER && data != "" && connected)
                {
                    if (UserInfos[uindex].Socket == Socket)
                    {
                        int n = data.IndexOf('*') + 1;   // pos('*', data)

                        if (n > 0)
                        {
                            // 客户端回送的校验码
                            UserInfos[uindex].SendAvailable = true;
                            UserInfos[uindex].SendCheck = false;
                            UserInfos[uindex].CheckSendLength = 0;
                            UserInfos[uindex].ReceiveTime = GetTickCount();

                            string temp = HUtil32.DelphiCopy(data, 1, n - 1);
                            data = temp + HUtil32.DelphiCopy(data, n + 1, data.Length);
                        }

                        if (data != "" && ServerConnection && !ServerBusy)
                        {
                            ReceiveSocList.Add(new TSendUserData
                            {
                                uindex = uindex,
                                shandle = Socket.SocketHandle,
                                data = data,
                            });
                        }
                    }
                }

                uint ll = GetTickCount() - start;
                if (ll > sendtime) sendtime = ll;
            }
            catch
            {
                Memo.Lines.Add("[Exception] ClientRead");
            }
        }

        // ==================================================================
        // procedure TFrmMain.MemoChange(Sender: TObject);
        // ==================================================================
        private void MemoChange(object Sender, EventArgs e)
        {
            if (Memo.Lines.Count > 500)
            {
                Memo.Lines.Clear();
            }
        }

        // ==================================================================
        // procedure TFrmMain.Timer1Timer(Sender: TObject);
        // ==================================================================
        private void Timer1Timer(object Sender)
        {
            if (CbDisplay.Checked)
            {
                for (int i = 0; i < DisplayMsg.Count; i++)
                    Memo.Lines.Add(DisplayMsg[i]);
            }
            DisplayMsg.Clear();
        }

        // ==================================================================
        // procedure TFrmMain.FormCloseQuery(Sender: TObject; var CanClose: Boolean);
        // ==================================================================
        private void FormCloseQuery(object Sender, FormClosingEventArgs e)
        {
            if (MessageBox.Show(this,
                    "Do you want to close RunGate program?",
                    "RunGate",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                // CanClose := TRUE
                ClientSocket.Close();
                ServerSocket.Close();

                for (int i = 0; i < MAX_USER; i++)
                {
                    if (UserInfos[i].Socket != null)
                    {
                        UserInfos[i].Socket.Close();
                        UserInfos[i].Socket = null;
                    }
                }

                ClientSocket.Active = false;
                ServerSocket.Active = false;
            }
            else
            {
                e.Cancel = true;
            }
        }

        // ==================================================================
        // procedure TFrmMain.SendTimerTimer(Sender: TObject);
        // ==================================================================
        private void SendTimerTimer(object Sender)
        {
            if (ServerSocket.Socket != null)
            {
                ActiveConnectionCount = ServerSocket.Socket.ActiveConnections;
            }

            if (UserHold)
            {
                LbHold.Text = IntToStr(ActiveConnectionCount) + "#";
                if (GetTickCount() - UserHoldTime > 3000)
                {
                    UserHold = false;
                }
            }
            else
            {
                LbHold.Text = IntToStr(ActiveConnectionCount);
            }

            // 长时间无收包的用户超时断开（1 小时）
            if (ServerConnection && !ServerBusy)
            {
                for (int i = 0; i < MAX_USER; i++)
                {
                    if (UserInfos[i].Socket != null)
                    {
                        if (GetTickCount() - UserInfos[i].ReceiveTime > 60 * 60 * 1000)
                        {
                            UserInfos[i].Socket.Close();
                            UserInfos[i].Socket = null;
                            UserInfos[i].shandle = -1;
                        }
                    }
                }
            }

            if (!ServerConnection)
            {
                LbConStatue.Text = "---]   [---";

                if (GetTickCount() - tryconntime > 30 * 1000)
                {
                    tryconntime = GetTickCount();

                    ClientSocket.Active = false;
                    ClientSocket.Port = ServerPort + ServerIndex;
                    ClientSocket.Address = CbAddrsItem(ServerIndex);
                    if (ClientSocket.Address != "")
                        ClientSocket.Active = true;

                    LbPort.Text = IntToStr(ServerSocket.Port);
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
                    LbLack.Text = IntToStr(ServerSendHolds) + "/" + IntToStr(SendHoldCount);
                }
            }
        }

        /// <summary>
        /// cbAddrs.Items[ServerIndex] 的安全取值。
        /// 【推断】Delphi 在索引越界时会抛 EStringListError；这里返回空串，
        /// 走原代码中 "if Address &lt;&gt; '' then Active := TRUE" 的不连接分支。
        /// </summary>
        private string CbAddrsItem(int index)
        {
            if (index >= 0 && index < CbAddrs.Items.Count)
                return (string)CbAddrs.Items[index];
            return "";
        }

        // ==================================================================
        // procedure TFrmMain.BtnRunClick(Sender: TObject);
        // ==================================================================
        private void BtnRunClick(object Sender)
        {
            if (!ServerConnection)
            {
                SendTimer.Enabled = true;

                ServerSocket.Active = false;
                ServerSocket.Port = GateBasePort + ServerIndex;   // 客户端连接进来的端口
                ServerSocket.Active = true;
            }

            if (!ClientSocket.Socket.Connected)
            {
                ClientSocket.Active = false;
                ClientSocket.Port = ServerPort + ServerIndex;
                ClientSocket.Address = CbAddrsItem(ServerIndex);
                if (ClientSocket.Address != "")
                    ClientSocket.Active = true;

                LbPort.Text = IntToStr(ServerSocket.Port);
            }

            looptime = 0;
            receivetime = 0;
            sendtime = 0;
        }

        // ==================================================================
        // procedure TFrmMain.MemoDblClick(Sender: TObject);
        // ==================================================================
        private void MemoDblClick(object Sender, EventArgs e)
        {
            if (TFrmShowIp.FrmShowIp != null)
            {
                TFrmShowIp.FrmShowIp.Memo.Lines.Clear();
                for (int i = 0; i < LackAddrs.Count; i++)
                    TFrmShowIp.FrmShowIp.Memo.Lines.Add(LackAddrs[i]);
                TFrmShowIp.FrmShowIp.Show();
            }
        }

        // ==================================================================
        // procedure TFrmMain.CbAddrsChange(Sender: TObject);
        // ==================================================================
        private void CbAddrsChange(object Sender, EventArgs e)
        {
            ServerIndex = CbAddrs.SelectedIndex;
        }

        // ==================================================================
        // procedure TFrmMain.Label5DblClick(Sender: TObject);
        // ==================================================================
        private void Label5DblClick(object Sender, EventArgs e)
        {
            BoShowByByte = !BoShowByByte;
        }

        // ==================================================================
        // procedure TFrmMain.EdUserCountDblClick(Sender: TObject);
        // ==================================================================
        private void EdUserCountDblClick(object Sender, EventArgs e)
        {
            if (ClientSize.Height == Panel1.Height)
            {
                ClientSize = new Size(ClientSize.Width, Panel1.Height * 2);
            }
            else
            {
                ClientSize = new Size(ClientSize.Width, Panel1.Height);
            }
        }
    }
}
