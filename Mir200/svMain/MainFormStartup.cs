using System;
using System.IO;
using System.Threading;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// svMain.pas TFrmMain 的非界面部分：
    /// FormCreate 初始化、StartTimer 100ms 启动、Timer1 2000ms 日志/统计、
    /// ConnectTimer 30000ms、SaveVariableTimer 10000ms、RunTimer 1ms 主循环、
    /// FormCloseQuery/TCloseTimer 关服流程、FormDestroy 清理。
    ///
    /// 【设计说明】原窗体用 VCL TTimer 驱动；这里用后台线程按相同间隔驱动。
    /// 界面控件（Memo/Label）不移植，日志仍进 MainMsg 并由 Timer1 落盘。
    /// </summary>
    public static partial class TServerMain
    {
        /// <summary>svMain.pas：serverruntime（运行时长统计起点）。</summary>
        public static uint serverruntime;

        /// <summary>Label3 的网关状态文本（TFrmMain.Label3 在 RefreshStatus 里读取它）。</summary>
        public static string GateStatusText = "";

        private static volatile bool _loopStop = true;
        private static volatile bool _runTimerEnabled;
        private static Thread _startThread;
        private static Thread _runThread;
        private static Thread _timer1Thread;
        private static Thread _connectThread;
        private static Thread _saveVarThread;
        private static Thread _idSrvThread;

        // ------------------------------------------------------------------
        // FormCreate 的前半段（不启动定时器）：初始化全局 + 读 !setup.txt。
        // 单独拆出便于无界面自测。
        // ------------------------------------------------------------------
        public static void FormCreateInit(string setupFile)
        {
            Globals.ServerIndex = 0;

            if (Globals.FrontEngine == null)
                Globals.FrontEngine = new TFrontEngine();

            // ---- 与原文一致的启动默认值（ini 缺项时保留）----
            Globals.UserEngine.HumLimitTime = 30;
            Globals.MonLimitTime = 30;
            Globals.ZenLimitTime = 5;
            Globals.NpcLimitTime = 5;
            Globals.SocLimitTime = 10;
            Globals.DecLimitTime = 20;

            minruncount = 99999;
            Globals.RunSocketInstance.maxsoctime = 0;
            Globals.UserEngine.maxusrtime = 0;
            Globals.UserEngine.maxhumtime = 0;
            Globals.UserEngine.maxmontime = 0;
            Globals.UserEngine.curhumrotatetime = 0;
            Globals.UserEngine.maxhumrotatetime = 0;
            Globals.UserEngine.humrotatecount = 0;

            // ---- ErrorLogFile = .\Log\yyyy-m-dd.hh-mm.log ----
            // 【事实】原文 402-408：年/月用 IntToStr，日/时/分用 svMain.IntTo_Str（不足两位补 0）。
            DecodeDate(Date, out ushort ayear, out ushort amon, out ushort aday);
            DecodeTime(Time, out ushort ahour, out ushort amin, out _, out _);
            string IntTo_Str(int v) => (v < 10 ? "0" : "") + DelphiString.IntToStr(v);
            Globals.ErrorLogFile = ".\\Log\\" +
                                   DelphiString.IntToStr(ayear) + "-" +
                                   DelphiString.IntToStr(amon) + "-" +
                                   IntTo_Str(aday) + "." +
                                   IntTo_Str(ahour) + "-" +
                                   IntTo_Str(amin) + ".log";
            try
            {
                string dir = Path.GetDirectoryName(Globals.ErrorLogFile);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(Compat.Ansi.RealPath(dir)))
                    Directory.CreateDirectory(Compat.Ansi.RealPath(dir));
                File.WriteAllBytes(Globals.ErrorLogFile, Array.Empty<byte>());
            }
            catch
            {
                MainOutMessage("Error on creating ErrorLog.");
            }

            LoadSetupIni(setupFile);
            LoadMultiServerTables();

            // M2Server.dpr 的 CreateForm(TFrmIDSoc)；MasSock 未被 dpr 引用，不创建也不监听
            Globals.IdSrv.FormCreate(setupFile);
            NetBootstrap.Start();

            // svMain.pas 580（非 EI 版）：Caption := ServerName + 日期 + 时间 + ' V' + VERSION_NUMBER
            SetMainCaption(Globals.ServerName + " " + DateToStr(Date) + " " +
                           TimeToHms(Time) + " V" + DelphiString.IntToStr(VERSION_NUMBER));

            RunDB.CurrentDBloadingTime = GetTickCount();
            serverruntime = GetTickCount();
        }

        /// <summary>svMain.FrmMain.Caption（无窗体时只保留文本）。</summary>
        public static string MainCaptionText = "";

        public static void SetMainCaption(string text)
        {
            MainCaptionText = text ?? "";
            if (Forms.TFrmMain.Instance != null)
                // UI 层：Latin-1 存串还原 ANSI 字节再解码，避免 ServerName 中文乱码
                Forms.TFrmMain.Instance.Text = Compat.Ansi.BytesToUi(MainCaptionText);
        }

        /// <summary>【待确认】Delphi TimeToStr 默认 ShortTimeFormat；这里固定 H:mm:ss（24 小时）。</summary>
        private static string TimeToHms(double t)
        {
            var dt = DateTime.FromOADate(t);
            return dt.Hour + ":" + dt.Minute.ToString("00") + ":" + dt.Second.ToString("00");
        }

        /// <summary>
        /// FormCreate（svMain 329）：完成后按 DFM 的 Active/Enabled 启动 GateSocket 与各定时器。
        /// </summary>
        public static void FormCreate(string setupFile)
        {
            FormCreateInit(setupFile);

            // DFM：GateSocket.Active = TRUE, Port = 5000
            StartGateSocket(TRunSocket.SERVERBASEPORT);

            StartTimers();
        }

        private static void StartTimers()
        {
            _loopStop = false;
            _runTimerEnabled = false;
            Globals.ServerClosing = false;

            // StartTimer：100ms 后执行一次完整载入（原文由 100ms 的 TTimer 触发）
            _startThread = new Thread(() =>
            {
                try { Thread.Sleep(100); } catch { }
                bool ok = StartTimer();
                if (ok)
                {
                    // 原文 985-991：ServerReady 后 Sleep(500)，再启 RunTimer 并重置统计起点
                    try { Thread.Sleep(500); } catch { }
                    _runTimerEnabled = true;   // RunTimer.Enabled := TRUE
                    runstart = GetTickCount();
                    rcount = 0;
                    Globals.UserEngine.humrotatetime = GetTickCount();
                }
            }) { IsBackground = true, Name = "M2StartTimer" };
            _startThread.Start();

            // RunTimer：1ms
            _runThread = new Thread(() =>
            {
                while (!_loopStop)
                {
                    if (_runTimerEnabled && Globals.ServerReady)
                    {
                        try { RunTick(); } catch { MainOutMessage("[svMain] RunTimer exception"); }
                    }
                    try { Thread.Sleep(1); } catch { break; }
                }
            }) { IsBackground = true, Name = "M2RunTimer" };
            _runThread.Start();

            // Timer1：2000ms
            _timer1Thread = new Thread(() =>
            {
                while (!_loopStop)
                {
                    try { Thread.Sleep(2000); } catch { break; }
                    if (_loopStop) break;
                    try { Timer1Timer(); } catch { MainOutMessage("[svMain] Timer1 exception"); }
                }
            }) { IsBackground = true, Name = "M2Timer1" };
            _timer1Thread.Start();

            // FrmIDSoc.Timer1：30000ms —— 未连接且地址非空时重连登录服
            _idSrvThread = new Thread(() =>
            {
                while (!_loopStop)
                {
                    try { Thread.Sleep(30000); } catch { break; }
                    if (_loopStop) break;
                    try { Globals.IdSrv?.Timer1Timer(); } catch { MainOutMessage("[svMain] IdSrv timer exception"); }
                }
            }) { IsBackground = true, Name = "M2IdSrvTimer" };
            _idSrvThread.Start();

            // ConnectTimer：30000ms（回调里重开 DBSocket，见 svMain/DBSocket.cs）
            _connectThread = new Thread(() =>
            {
                while (!_loopStop)
                {
                    try { Thread.Sleep(30000); } catch { break; }
                    if (_loopStop) break;
                    ConnectTimerTimer();
                }
            }) { IsBackground = true, Name = "M2ConnectTimer" };
            _connectThread.Start();

            // SaveVariableTimer：10000ms（原文 Interval=10000 且默认启用）
            _saveVarThread = new Thread(() =>
            {
                while (!_loopStop)
                {
                    try { Thread.Sleep(10000); } catch { break; }
                    if (_loopStop) break;
                    try { SaveItemNumber(); } catch { MainOutMessage("[svMain] SaveItemNumber exception"); }
                }
            }) { IsBackground = true, Name = "M2SaveVarTimer" };
            _saveVarThread.Start();
        }

        /// <summary>ConnectTimerTimer（1212）：DB socket 未连接则重开（TDBSocketClient.Active = true）。</summary>
        public static void ConnectTimerTimer()
        {
            Globals.DBReconnect?.Invoke();
        }

        /// <summary>
        /// Timer1Timer（998）：日志落盘 + 网关状态文本 + 统计峰值衰减。
        /// 【事实】原函数的主要副作用是 FlushMessages；界面 Caption 不移植。
        /// </summary>
        public static void Timer1Timer()
        {
            FlushMessages();
            UpdateGateStatusText();

            // 界面部分（svMain.pas 1061-1109）；没有窗体时（自测/无头）跳过
            Forms.TFrmMain.Instance?.RefreshStatus();

            // 原文末尾：Inc(minruncount); Dec(各 max*)
            minruncount++;
            Globals.RunSocketInstance.maxsoctime--;
            Globals.UserEngine.maxusrtime--;
            Globals.UserEngine.maxhumtime--;
            Globals.UserEngine.maxmontime--;
            Globals.UserEngine.maxhumrotatetime--;
        }

        /// <summary>Label3.Caption 的网关状态串（供宿主诊断/显示）。</summary>
        private static void UpdateGateStatusText()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < TRunSocket.MAXGATE; i++)
            {
                var pgate = Globals.RunSocketInstance.GateArr[i];
                if (pgate.Socket == null) continue;
                string sendb = pgate.sendbytes < 1024
                    ? DelphiString.IntToStr(pgate.sendbytes) + "b "
                    : DelphiString.IntToStr(pgate.sendbytes / 1024) + "kb ";
                sb.Append("[G").Append(i + 1).Append(": ")
                  .Append(pgate.curbuffercount).Append('/').Append(pgate.remainbuffercount).Append(' ')
                  .Append(sendb).Append(pgate.sendsoccount).Append("] ");
            }
            GateStatusText = sb.ToString();
        }

        /// <summary>
        /// FormCloseQuery 确认 + FormDestroy 清理（无界面版）：
        /// 停止循环、关全部网关、存 ItemNumber、存城堡、停前端线程。
        /// </summary>
        public static void Shutdown()
        {
            Globals.ServerClosing = true;
            _loopStop = true;
            _runTimerEnabled = false;

            try { Globals.RunSocketInstance.CloseAllGate(); } catch { }
            try { StopGateSocket(); } catch { }
            try { NetBootstrap.Stop(); } catch { }

            try { SaveItemNumber(); } catch { }
            try { Globals.UserCastle.SaveAll(); } catch { }
            try { Globals.FrontEngine?.FreeThread(); } catch { }
            try { FlushMessages(); } catch { }
        }

        /// <summary>宿主关服按钮/FormCloseQuery 用：是否已进入关服流程。</summary>
        public static bool ServerClosing => Globals.ServerClosing;
    }
}
