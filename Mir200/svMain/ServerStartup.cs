using System;
using System.IO;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// svMain.pas 的启动与配置部分（不含 WinForms 界面）：
    /// FormCreate 的 !setup.txt 读取、MainOutMessage/AddUserLog/AddConLog 缓冲、
    /// LoadMultiServerTables、LoadLineNotice/LoadLineHelp、CheckFileCheckSum、
    /// StartTimerTimer 的载入顺序、StartServer、Timer1 的日志落盘。
    /// </summary>
    public static partial class TServerMain
    {
        public const string LINENOTICEFILE = "Notice\\LineNotice.txt";
        public const string LINEHELPFILE = "LineHelp.txt";
        public const int DEFAULT_BUILDGUILDFEE = 1000000;

        /// <summary>!servertable.txt：每行「服务器号 addr port [addr port ...]」。</summary>
        public static TList MultiServerList = new TList();   // of TStringList

        /// <summary>!setup.txt 的实际路径（SaveItemNumber 用）。</summary>
        public static string SetupFileName = ".\\!setup.txt";

        // ==================================================================
        // 日志缓冲（svMain 752-780）：真正的落盘在 FlushMessages
        // ==================================================================

        public static void MainOutMessage(string str)
        {
            lock (Globals.MainMsg) Globals.MainMsg.Add(Compat.Ansi.UiToString(str));
        }

        public static void AddUserLog(string str)
        {
            lock (Globals.UserLogs) Globals.UserLogs.Add(str);
        }

        public static void AddConLog(string str)
        {
            lock (Globals.UserConLogs) Globals.UserConLogs.Add(str);
        }

        // ==================================================================
        // 计数器（svMain 652-664）
        // ==================================================================

        public static int GetCertifyNumber()
        {
            Globals.FCertify++;
            if (Globals.FCertify > 0x7FFE) Globals.FCertify = 1;
            return Globals.FCertify;
        }

        public static int GetItemServerIndex()
        {
            Globals.FItemNumber++;
            if (Globals.FItemNumber > 0x7FFFFFFE) Globals.FItemNumber = 1;
            return Globals.FItemNumber;
        }

        // ==================================================================
        // 文件校验（svMain 293）
        // ==================================================================

        /// <summary>CheckFileCheckSum：按 32 位小端整字做 XOR，尾部补 0 到 4 字节。</summary>
        public static int CheckFileCheckSum(string flname)
        {
            if (!File.Exists(Compat.Ansi.RealPath(flname))) return 0;
            try
            {
                byte[] b = File.ReadAllBytes(Compat.Ansi.RealPath(flname));
                int words = (b.Length + 3) / 4;
                int csum = 0;
                for (int i = 0; i < words; i++)
                {
                    int v = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int idx = i * 4 + k;
                        if (idx < b.Length) v |= b[idx] << (8 * k);
                    }
                    csum ^= v;
                }
                return csum;
            }
            catch { return 0; }
        }

        public static bool LoadClientFileCheckSum()
        {
            MainOutMessage("loading client version information..");
            if (Globals.ClientFileName1 != "")
                Globals.ClientCheckSumValue1 = CheckFileCheckSum(Globals.ClientFileName1);
            if (Globals.ClientFileName2 != "")
                Globals.ClientCheckSumValue2 = CheckFileCheckSum(Globals.ClientFileName2);
            if (Globals.ClientFileName3 != "")
                Globals.ClientCheckSumValue3 = CheckFileCheckSum(Globals.ClientFileName3);

            if (Globals.ClientCheckSumValue1 == 0 && Globals.ClientCheckSumValue2 == 0 &&
                Globals.ClientCheckSumValue3 == 0)
            {
                MainOutMessage("Loading client version information failed. check !setup.txt -> [setup] -> clientfile1,..");
                return false;
            }
            MainOutMessage("Ok.");
            return true;
        }

        // ==================================================================
        // !servertable.txt（svMain 666）
        // ==================================================================

        public static void LoadMultiServerTables()
        {
            for (int i = 0; i < MultiServerList.Count; i++)
                _ = MultiServerList[i];              // 原文逐个 Free，C# 交给 GC
            MultiServerList.Clear();

            if (File.Exists(Compat.Ansi.RealPath("!servertable.txt")))
            {
                var strlist = new TStringList();
                strlist.LoadFromFile("!servertable.txt");
                for (int i = 0; i < strlist.Count; i++)
                {
                    string str = DelphiString.Trim(strlist[i]);
                    if (str == "") continue;
                    if (str[0] == ';') continue;
                    str = GetValidStr3(str, out string snum, new[] { ' ', '\t' });
                    if (str != "")
                    {
                        var slist = new TStringList();
                        for (int k = 0; k < 30; k++)
                        {
                            if (str == "") break;
                            str = GetValidStr3(str, out string saddr, new[] { ' ', '\t' });
                            str = GetValidStr3(str, out string sport, new[] { ' ', '\t' });
                            if (saddr != "" && sport != "")
                                slist.AddObject(saddr, Str_ToInt(sport, 0));
                        }
                        MultiServerList.Add(slist);
                    }
                }
            }
            else
                MainOutMessage("File not found... <!servertable.txt>");
        }

        public static bool GetMultiServerAddrPort(byte servernum, out string addr, out int port)
        {
            addr = "";
            port = 0;
            if (servernum < MultiServerList.Count)
            {
                var slist = (TStringList)MultiServerList[servernum];
                int n = Random(slist.Count);
                addr = slist[n];
                port = slist.Objects[n] is int v ? v : 0;
                return true;
            }
            MainOutMessage("GetMultiServerAddrPort Fail.. IntToStr(servernum)");
            return false;
        }

        // ==================================================================
        // 行公告 / 帮助（svMain 702-720）
        // ==================================================================

        public static bool LoadLineNotice(string flname)
        {
            if (!File.Exists(Compat.Ansi.RealPath(flname))) return false;
            Globals.LineNoticeList.LoadFromFile(flname);
            MudUtil.CheckListValid(Globals.LineNoticeList);
            return true;
        }

        public static bool LoadLineHelp(string flname)
        {
            if (!File.Exists(Compat.Ansi.RealPath(flname))) return false;
            Globals.LineHelpList.LoadFromFile(flname);
            MudUtil.CheckListValid(Globals.LineHelpList);
            return true;
        }

        // ==================================================================
        // !setup.txt（FormCreate 430-545）
        // ==================================================================

        public static void LoadSetupIni(string fname)
        {
            SetupFileName = fname;
            Globals.ServerIndex = 0;

            if (File.Exists(Compat.Ansi.RealPath(fname)))
            {
                var ini = new TIniFile(fname);
                Globals.ServerIndex = ini.ReadInteger("Server", "ServerIndex", 0);
                Globals.ServerName = ini.ReadString("Server", "ServerName", "");
                Globals.ServerNumber = ini.ReadInteger("Server", "ServerNumber", 0);
                Globals.BoVentureServer = IsTrue(ini.ReadString("Server", "VentureServer", "FALSE"));
                Globals.BoTestServer = IsTrue(ini.ReadString("Server", "TestServer", "FALSE"));
                Globals.TestLevel = ini.ReadInteger("Server", "TestLevel", 1);
                Globals.TestGold = ini.ReadInteger("Server", "TestGold", 0);
                Globals.TestServerMaxUser = ini.ReadInteger("Server", "TestServerUserLimit", 5000);
                Globals.BoServiceMode = IsTrue(ini.ReadString("Server", "ServiceMode", "FALSE"));
                Globals.BoNonPKServer = IsTrue(ini.ReadString("Server", "NonPKServer", "FALSE"));
                Globals.BoViewHackCode = IsTrue(ini.ReadString("Server", "ViewHackMessage", "TRUE"));
                Globals.BoViewAdmissionfail = IsTrue(ini.ReadString("Server", "ViewAdmissionFailure", "FALSE"));

                Globals.DefHomeMap = ini.ReadString("Server", "HomeMap", "0");
                Globals.DefHomeX = ini.ReadInteger("Server", "HomeX", 289);
                Globals.DefHomeY = ini.ReadInteger("Server", "HomeY", 618);

                // DBSocket.Address/Port + Active := TRUE（svMain.pas 463-467）
                Globals.DBSocket.Address = ini.ReadString("Server", "DBAddr", "210.121.143.205");
                Globals.DBSocket.Port = ini.ReadInteger("Server", "DBPort", 6000);
                Globals.DBSocket.Active = true;

                Globals.FItemNumber = ini.ReadInteger("Setup", "ItemNumber", 0);

                Globals.UserEngine.HumLimitTime = ini.ReadInteger("Server", "HumLimit", 30);
                Globals.MonLimitTime = ini.ReadInteger("Server", "MonLimit", 30);
                Globals.ZenLimitTime = ini.ReadInteger("Server", "ZenLimit", 5);
                Globals.NpcLimitTime = ini.ReadInteger("Server", "NpcLimit", 5);
                Globals.SocLimitTime = ini.ReadInteger("Server", "SocLimit", 10);
                Globals.DecLimitTime = ini.ReadInteger("Server", "DecLimit", 20);

                Globals.SENDBLOCK = ini.ReadInteger("Server", "SendBlock", Globals.SENDBLOCK);
                Globals.SENDCHECKBLOCK = ini.ReadInteger("Server", "CheckBlock", Globals.SENDCHECKBLOCK);
                Globals.SENDAVAILABLEBLOCK = ini.ReadInteger("Server", "AvailableBlock", Globals.SENDAVAILABLEBLOCK);
                Globals.GATELOAD = ini.ReadInteger("Server", "GateLoad", Globals.GATELOAD);

                Globals.UserFullCount = ini.ReadInteger("Server", "UserFull", 500);
                Globals.ZenFastStep = ini.ReadInteger("Server", "ZenFastStep", 300);

                Globals.MsgServerAddress = ini.ReadString("Server", "MsgSrvAddr", "210.121.143.205");
                Globals.MsgServerPort = ini.ReadInteger("Server", "MsgSrvPort", 4900);
                Globals.LogServerAddress = ini.ReadString("Server", "LogServerAddr", "192.168.0.152");
                Globals.LogServerPort = ini.ReadInteger("Server", "LogServerPort", 10000);

                Globals.DiscountForNightTime = ini.ReadBool("Server", "DiscountForNightTime", false);
                Globals.HalfFeeStart = ini.ReadInteger("Server", "HalfFeeStart", 2);
                Globals.HalfFeeEnd = ini.ReadInteger("Server", "HalfFeeEnd", 10);

                Globals.ShareBaseDir = ini.ReadString("Share", "BaseDir", "D:\\");
                Globals.ShareFileNameNum = 1;
                Globals.GuildDir = ini.ReadString("Share", "GuildDir", "D:\\");
                Globals.GuildFile = ini.ReadString("Share", "GuildFile", "D:\\");
                Globals.ShareVentureDir = ini.ReadString("Share", "VentureDir", "D:\\");
                Globals.ConLogBaseDir = ini.ReadString("Share", "ConLogDir", "D:\\");
                Globals.CastleDir = ini.ReadString("Share", "CastleDir", "D:\\");
                Globals.EnvirDir = ini.ReadString("Share", "EnvirDir", ".\\Envir\\");
                Globals.MAPDIR = ini.ReadString("Share", "MapDir", ".\\Map\\");

                Globals.ClientFileName1 = ini.ReadString("Setup", "ClientFile1", "");
                Globals.ClientFileName2 = ini.ReadString("Setup", "ClientFile2", "");
                Globals.ClientFileName3 = ini.ReadString("Setup", "ClientFile3", "");

                Globals.__ClothsForMan = ini.ReadString("Names", "ClothsMan", "");
                Globals.__ClothsForWoman = ini.ReadString("Names", "ClothsWoman", "");
                Globals.__WoodenSword = ini.ReadString("Names", "WoodenSword", "");
                Globals.__Candle = ini.ReadString("Names", "Candle", "");
                Globals.__BasicDrug = ini.ReadString("Names", "BasicDrug", "");

                Globals.__GoldStone = ini.ReadString("Names", "GoldStone", "");
                Globals.__SilverStone = ini.ReadString("Names", "SilverStone", "");
                Globals.__SteelStone = ini.ReadString("Names", "SteelStone", "");
                Globals.__CopperStone = ini.ReadString("Names", "CopperStone", "");
                Globals.__BlackStone = ini.ReadString("Names", "BlackStone", "");
                Globals.__Gem1Stone = ini.ReadString("Names", "Gem1Stone", "");
                Globals.__Gem2Stone = ini.ReadString("Names", "Gem2Stone", "");
                Globals.__Gem3Stone = ini.ReadString("Names", "Gem3Stone", "");
                Globals.__Gem4Stone = ini.ReadString("Names", "Gem4Stone", "");

                Globals.__ZumaMonster1 = ini.ReadString("Names", "Zuma1", "");
                Globals.__ZumaMonster2 = ini.ReadString("Names", "Zuma2", "");
                Globals.__ZumaMonster3 = ini.ReadString("Names", "Zuma3", "");
                Globals.__ZumaMonster4 = ini.ReadString("Names", "Zuma4", "");

                Globals.__Bee = ini.ReadString("Names", "Bee", "");
                Globals.__Spider = ini.ReadString("Names", "Spider", "");
                Globals.__WhiteSkeleton = ini.ReadString("Names", "Skeleton", "");
                Globals.__ShinSu = ini.ReadString("Names", "Dragon", "");
                Globals.__ShinSu1 = ini.ReadString("Names", "Dragon1", "");

                Globals.__WomaHorn = ini.ReadString("Names", "WomaHorn", "");
                Globals.BUILDGUILDFEE = ini.ReadInteger("Names", "BuildGuildFee", DEFAULT_BUILDGUILDFEE);
                Globals.__ZumaPiece = ini.ReadString("Names", "ZumaPiece", "");
            }
            else
                MainOutMessage("重大錯誤！缺少檔案!setup.txt... ");

            // 【原文】缺项只弹提示，不终止启动
            if (Globals.__ClothsForMan == "" || Globals.__ClothsForWoman == "" ||
                Globals.__WoodenSword == "" || Globals.__Candle == "" || Globals.__BasicDrug == "" ||
                Globals.__GoldStone == "" || Globals.__SilverStone == "" || Globals.__SteelStone == "" ||
                Globals.__CopperStone == "" || Globals.__BlackStone == "" ||
                Globals.__Gem1Stone == "" || Globals.__Gem2Stone == "" || Globals.__Gem3Stone == "" ||
                Globals.__Gem4Stone == "" ||
                Globals.__ZumaMonster1 == "" || Globals.__ZumaMonster2 == "" ||
                Globals.__ZumaMonster3 == "" || Globals.__ZumaMonster4 == "" ||
                Globals.__Bee == "" || Globals.__Spider == "" || Globals.__WhiteSkeleton == "" ||
                Globals.__ShinSu == "" || Globals.__ShinSu1 == "" || Globals.__WomaHorn == "" ||
                Globals.__ZumaPiece == "")
                MainOutMessage("Check your !setup.txt file. [Names] -> ClothsForMan ...");
        }

        private static bool IsTrue(string s) => DelphiString.CompareText(s, "TRUE") == 0;

        /// <summary>SaveItemNumber（svMain 639）：把 FItemNumber 写回 !setup.txt。</summary>
        public static void SaveItemNumber()
        {
            var ini = new TIniFile(SetupFileName);
            ini.WriteInteger("Setup", "ItemNumber", Globals.FItemNumber);
        }

        // ==================================================================
        // 日志落盘（Timer1 1009-1055 的非界面部分）
        // ==================================================================

        /// <summary>把 MainMsg 写日志文件、UserLogs 交给 UDP、UserConLogs 写连接日志。</summary>
        public static void FlushMessages()
        {
            lock (Globals.MainMsg)
            {
                if (Globals.MainMsg.Count > 0)
                {
                    var lines = new string[Globals.MainMsg.Count];
                    for (int i = 0; i < Globals.MainMsg.Count; i++) lines[i] = Globals.MainMsg[i];

                    // 【事实】原文 WriteLn(TextFile) 按 AnsiString 原始字节写盘；这里用 Latin-1 保持字节一致
                    if (Globals.ErrorLogFile != "")
                    {
                        try { File.AppendAllLines(Compat.Ansi.RealPath(Globals.ErrorLogFile), lines, Compat.Ansi.Latin1); }
                        catch { MainOutMessage("Error on writing ErrorLog."); }
                    }

                    // 同步推到主窗口 Memo1（原文 TMemo.Lines.Add；跨线程用 BeginInvoke）
                    var frm = Forms.TFrmMain.Instance;
                    if (frm != null && !frm.IsDisposed)
                    {
                        try { frm.BeginInvoke(new Action(() => AppendToMemo1(frm, lines))); }
                        catch { }
                    }
                }
                Globals.MainMsg.Clear();
            }

            lock (Globals.UserLogs)
            {
                for (int i = 0; i < Globals.UserLogs.Count; i++)
                {
                    string str = "1\t" + DelphiString.IntToStr(Globals.ServerNumber) + "\t" +
                                 DelphiString.IntToStr(Globals.ServerIndex) + "\t" + Globals.UserLogs[i];
                    Globals.LogUdpSend?.Invoke(str);
                }
                Globals.UserLogs.Clear();
            }

            lock (Globals.UserConLogs)
            {
                if (Globals.UserConLogs.Count > 0)
                {
                    WriteConLogs(Globals.UserConLogs);
                    Globals.UserConLogs.Clear();
                }
            }
        }

        /// <summary>
        /// 在 UI 线程把日志行追加到 Memo1（原文 svMain 1009 左右的 Memo.Lines.Add）。
        /// Latin-1 存串按 Big5 解码后显示；超长时只保留末尾约 16KB。
        /// </summary>
        private static void AppendToMemo1(Forms.TFrmMain frm, string[] lines)
        {
            var tb = frm.Memo1;
            if (tb == null || tb.IsDisposed) return;

            var sb = new System.Text.StringBuilder();
            foreach (var ln in lines)
                sb.AppendLine(Compat.Ansi.BytesToUi(ln));
            tb.AppendText(sb.ToString());

            // 限制内存：超过 16K 字符就砍掉前面部分
            const int maxKeep = 16384;
            if (tb.TextLength > maxKeep)
            {
                int start = tb.TextLength - maxKeep;
                tb.SelectionStart = start;
                tb.SelectionLength = tb.TextLength - start;
                tb.SelectedText = "";
                tb.SelectionStart = 0;
            }
            tb.SelectionStart = tb.TextLength;
            tb.ScrollToCaret();
        }

        /// <summary>
        /// svMain 的 LogUDP.SendStream（TNMUDP）：把日志文本按 Latin-1 字节发到
        /// LogServerAddress:LogServerPort。地址为空或发送失败时静默跳过。
        /// </summary>
        public static void SendLogUdp(string text)        {
            if (string.IsNullOrEmpty(Globals.LogServerAddress) || Globals.LogServerPort <= 0) return;
            try
            {
                var bytes = Compat.Ansi.GetBytes(text ?? "");
                lock (_logUdpLock)
                {
                    if (_logUdp == null)
                    {
                        _logUdp = new System.Net.Sockets.UdpClient();
                        _logUdp.Connect(Globals.LogServerAddress, Globals.LogServerPort);
                    }
                    _logUdp.Send(bytes, bytes.Length);
                }
            }
            catch
            {
                // 原文 UDP 发送同样不做错误处理
            }
        }

        private static readonly object _logUdpLock = new object();
        private static System.Net.Sockets.UdpClient _logUdp;

        /// <summary>WriteConLogs（svMain 782）：按天目录 + 每 10 分钟一个文件。</summary>
        public static void WriteConLogs(TStringList slist)
        {
            if (slist.Count == 0) return;

            DecodeDate(Date, out ushort ayear, out ushort amon, out ushort aday);
            DecodeTime(Time, out ushort ahour, out ushort amin, out _, out _);

            // 【事实】原文 794/799：月/日/时/分钟段都用 svMain.IntTo_Str（不足两位补 0）。
            string IntTo_Str(int v) => (v < 10 ? "0" : "") + DelphiString.IntToStr(v);

            string dirname = Globals.ConLogBaseDir + DelphiString.IntToStr(ayear) + "-" +
                             IntTo_Str(amon) + "-" + IntTo_Str(aday);
            try { if (!Directory.Exists(Compat.Ansi.RealPath(dirname))) Directory.CreateDirectory(dirname); }
            catch { return; }

            string flname = dirname + "\\C-" + DelphiString.IntToStr(Globals.ServerIndex) + "-" +
                            IntTo_Str(ahour) + "H" + IntTo_Str(amin / 10 * 10) + "M.txt";

            try
            {
                using (var sw = new StreamWriter(Compat.Ansi.RealPath(flname), append: true, Ansi.Latin1))
                {
                    for (int i = 0; i < slist.Count; i++)
                        sw.WriteLine("1\t" + slist[i] + "\t0");
                }
            }
            catch { /* 原文用 try/except 包住整个写文件 */ }
        }

        // ==================================================================
        // StartTimerTimer（svMain 835）：启动载入顺序
        // ==================================================================

        /// <summary>
        /// 【事实】原文载入失败会弹框并 Close 主窗体；这里改为返回 false + 日志，便于无界面自测。
        /// 返回 false 时调用方不应继续启动。
        /// </summary>
        public static bool StartTimer()
        {
            try
            {
                if (Unsafe_SizeOfFDBRecord() != TFileDB.SIZEOFFDB)
                {
                    MainOutMessage("sizeof(THuman) <> SIZEOFTHUMAN");
                    return false;
                }

                if (!LoadClientFileCheckSum()) return false;

                MainOutMessage("loading StdItem.DB...");
                int error = Forms.TFrmDB.LoadStdItems();
                if (error < 0) { MainOutMessage("StdItems.DB：讀取失敗code= " + error); return false; }
                MainOutMessage("StdItem.DB loaded.");

                MainOutMessage("loading MiniMap.txt...");
                error = Forms.TFrmDB.LoadMiniMapInfos();
                if (error < 0) { MainOutMessage("MiniMap.txt：讀取失敗code= " + error); return false; }
                MainOutMessage("MiniMap information loaded.");

                MainOutMessage("loading MapFiles...");
                error = Forms.TFrmDB.LoadMapFiles();
                if (error < 0) { MainOutMessage("：读取地图档案失败code= " + error); return false; }
                MainOutMessage("Mapfile loaded.");

                MainOutMessage("loading Monster.DB...");
                error = Forms.TFrmDB.LoadMonsters();
                if (error <= 0) { MainOutMessage("Monster.DB：讀取失敗code= " + error); return false; }
                MainOutMessage("Monster.DB loaded.");

                MainOutMessage("loading Magic.DB...");
                error = Forms.TFrmDB.LoadMagic();
                if (error <= 0) { MainOutMessage("Magic.DB：讀取失敗code= " + error); return false; }
                MainOutMessage("Magic.DB loaded.");

                MainOutMessage("loading MonGen.txt...");
                error = Forms.TFrmDB.LoadZenLists();
                if (error <= 0) { MainOutMessage("MonGen.txt：讀取失敗code= " + error); return false; }
                MainOutMessage("MonGen.txt loaded.");

                MainOutMessage("loading UnbindList.txt...");
                error = Forms.TFrmDB.LoadUnbindItemLists();
                if (error < 0) { MainOutMessage("UnbindList.txt：讀取失敗code= " + error); return false; }
                MainOutMessage("UnbindList information loaded.");

                MainOutMessage("loading MapQuest.txt...");
                error = Forms.TFrmDB.LoadMapQuestInfos();
                if (error < 0) { MainOutMessage("MapQuest.txt：讀取失敗code= " + error); return false; }
                MainOutMessage("MapQuest information loaded.");

                MainOutMessage("loading StartupQuest.txt...");
                error = Forms.TFrmDB.LoadStartupQuest();
                if (error < 0) { MainOutMessage("StartupQuest.txt：讀取失敗code= " + error); return false; }
                MainOutMessage("StartupQuest information loaded..");

                MainOutMessage("loading QuestDiary\\*.txt...");
                error = Forms.TFrmDB.LoadQuestDiary();
                if (error < 0) { MainOutMessage("QuestDiary\\*.txt：讀取失敗code= " + error); return false; }
                MainOutMessage("QuestDiary information loaded.");

                if (MudUtil.LoadAbusiveList("!Abuse.txt"))
                    MainOutMessage("!Abuse.txt loaded..");

                if (LoadLineNotice(LINENOTICEFILE))
                    MainOutMessage(LINENOTICEFILE + " loaded..");
                else
                    MainOutMessage(LINENOTICEFILE + " loading failure !!!!!!!!!");

                if (LoadLineHelp(LINEHELPFILE))
                    MainOutMessage(LINEHELPFILE + " loaded..");
                else
                    MainOutMessage(LINEHELPFILE + " loading failure !!!!!!!!!");

                Forms.TFrmDB.LoadAdminFiles();
                MainOutMessage("AdminList loaded..");

                Globals.GuildMan.LoadGuildList();
                MainOutMessage("GuildList loaded..");

                Globals.UserCastle.Initialize();
                MainOutMessage("Castle initialized..");

                // svMain.pas 975-979：主服装配区服总线，子服装配主服客户端
                if (Globals.ServerIndex == 0)
                {
                    Globals.SrvMsg.Initialize();
                }
                else
                {
                    Globals.MsgClient.Initialize();
                }

                StartServer();

                Globals.ServerReady = true;

                runstart = GetTickCount();
                return true;
            }
            catch
            {
                MainOutMessage("starttimer exception...");
                return false;
            }
        }

        /// <summary>StartServer（svMain 1146）。</summary>
        public static bool StartServer()
        {
            try
            {
                if (Globals.FrmIDSocInitialize != null)
                {
                    Globals.FrmIDSocInitialize();
                    MainOutMessage("IDSoc Initialized..");
                }

                Globals.GrobalEnvir.InitEnvirnoments();
                MainOutMessage("GrobalEnvir loaded..");

                MakeStoneMines();
                MainOutMessage("MakeStoneMines...");

                int error = Forms.TFrmDB.LoadMerchants();
                if (error < 0) { MainOutMessage("merchant.txt：讀取失敗code= " + error); return false; }
                MainOutMessage("merchant loaded...");

                if (!Globals.BoVentureServer)
                {
                    error = Forms.TFrmDB.LoadGuards();
                    if (error < 0) { MainOutMessage("Guardlist.txt：讀取失敗code= " + error); return false; }
                }

                error = Forms.TFrmDB.LoadNpcs();
                if (error < 0) { MainOutMessage("Npc.txt：讀取失敗code= " + error); return false; }
                MainOutMessage("Npc loaded..");

                error = Forms.TFrmDB.LoadMakeItemList();
                if (error < 0) { MainOutMessage("MakeItem.txt：讀取失敗code= " + error); return false; }
                MainOutMessage("MakeItem loaded..");

                error = Forms.TFrmDB.LoadStartPoints();
                if (error < 0) { MainOutMessage("StartPoint.txt：讀取失敗code= " + error); return false; }
                MainOutMessage("StartPoints loaded..");

                Globals.FrontEngineResume?.Invoke();
                MainOutMessage("F-Engine resumed..");

                Globals.UserEngine.Initialize();
                MainOutMessage("U-Engine initialized..");
                return true;
            }
            catch
            {
                MainOutMessage("startsever exception..");
                return false;
            }
        }

        private static int Unsafe_SizeOfFDBRecord()
            => System.Runtime.CompilerServices.Unsafe.SizeOf<FDBRecord>();
    }
}
