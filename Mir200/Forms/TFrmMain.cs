using System;
using System.Drawing;
using System.Windows.Forms;
using Mir200.Common;
using Mir200.Compat;

namespace Mir200.Forms
{
    /// <summary>
    /// svMain.pas TFrmMain 的窗体部分（M2Server.dpr 的 Application.Run 入口）。
    ///
    /// FormCreate → TServerMain.FormCreate（读 !setup.txt、开 GateSocket 5000、启动各定时器）；
    /// FormCloseQuery → 确认框 + CloseAllGate + TCloseTimer（在线人数为 0 且存盘完成才真正关闭）；
    /// FormDestroy → TServerMain.Shutdown；
    /// Panel1DblClick → TFrmServerValue 调整服务器限制并写回 !setup.txt；
    /// SpeedButton1Click → 重连子服客户端 + 重读日志服务器/客户端校验文件配置。
    /// </summary>
    public partial class TFrmMain : Form
    {
        private Timer _closeTimer;
        private bool _created;

        // DFM 控件（名字与 svMain.dfm 保持一致）
        public TextBox Memo1;
        public Panel Panel1;
        public Label LbRunTime, LbUserCount, Label1, Label2, Label3, Label4, Label5, LbTimeCount;
        public Panel Panel2;
        public Button SpeedButton1;

        internal static TFrmMain Instance;

        public TFrmMain()
        {
            Text = "FrmMain";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            ClientSize = new Size(339, 265);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("宋体", 9f);

            Memo1 = new TextBox
            {
                Left = 0, Top = 0, Width = 339, Height = 145,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
            };
            Controls.Add(Memo1);

            Panel1 = new Panel
            {
                Left = 0, Top = 145, Width = 339, Height = 120,
            };
            Panel1.DoubleClick += (s, e) => Panel1DblClick();
            Controls.Add(Panel1);

            LbRunTime = MakeLabel(Panel1, "LbRunTime", 160, 2, 60);
            LbUserCount = MakeLabel(Panel1, "Count", 260, 2, 75);
            Label1 = MakeLabel(Panel1, "Label1", 0, 2, 155);
            Label2 = MakeLabel(Panel1, "Label2", 0, 18, 200);
            Label5 = MakeLabel(Panel1, "Label5", 0, 34, 200);
            Label4 = MakeLabel(Panel1, "** B-Count/Remain SendBytes SendCount", 0, 50, 200);
            LbTimeCount = MakeLabel(Panel1, "LbTimeCount", 200, 50, 60);

            Label3 = new Label
            {
                Left = 0, Top = 62, Width = 339, Height = 58,
                AutoSize = false,
                BackColor = SystemColors.ControlDark,
                Text = "Label3",
            };
            Panel1.Controls.Add(Label3);

            Panel2 = new Panel { Left = 290, Top = 2, Width = 46, Height = 22, BorderStyle = BorderStyle.Fixed3D };
            SpeedButton1 = new Button { Left = 2, Top = 2, Width = 42, Height = 18, Text = "Init" };
            SpeedButton1.Click += (s, e) => SpeedButton1Click();
            Panel2.Controls.Add(SpeedButton1);
            Panel1.Controls.Add(Panel2);
        }

        private static Label MakeLabel(Control parent, string text, int x, int y, int w)
        {
            var l = new Label { Text = text, Left = x, Top = y, Width = w, AutoSize = true };
            parent.Controls.Add(l);
            return l;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Memo1 == null || Panel1 == null) return;
            int pw = ClientSize.Width;
            int ph = ClientSize.Height;
            int panelH = Panel1.Height;
            Memo1.SetBounds(0, 0, pw, ph - panelH);
            Panel1.SetBounds(0, ph - panelH, pw, panelH);
            if (Label3 != null) Label3.Width = pw;
            if (Panel2 != null) Panel2.Left = pw - 49;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_created) return;
            _created = true;
            Instance = this;
            TServerMain.FormCreate(".\\!setup.txt");
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (ReferenceEquals(Instance, this)) Instance = null;
            base.OnFormClosed(e);
        }

        /// <summary>FormCloseQuery（1321）+ TCloseTimerTimer（1333）。</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!Globals.ServerClosing)
            {
                e.Cancel = true;

                // 【事实】原文 MessageDlg('要離開伺服器嗎？（yes=離開）', ...)
                var r = MessageBox.Show("要离开服务器吗？（是=离开）", "M2Server",
                                        MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;

                Globals.ServerClosing = true;
                Globals.RunSocketInstance.CloseAllGate();

                // TCloseTimer：100ms 检查，在线 0 人且 FrontEngine 存盘完成才 Close
                if (_closeTimer == null)
                {
                    _closeTimer = new Timer { Interval = 100 };
                    _closeTimer.Tick += (s, a) =>
                    {
                        if (Globals.UserEngine.GetRealUserCount() == 0 &&
                            (Globals.FrontEngine == null || Globals.FrontEngine.IsFinished()))
                        {
                            _closeTimer.Stop();
                            Close();
                        }
                    };
                }
                _closeTimer.Start();
                return;
            }

            TServerMain.Shutdown();
            base.OnFormClosing(e);
        }

        /// <summary>
        /// procedure TFrmMain.Panel1DblClick（1340）：打开服务器参数对话框，
        /// 确认后把 6 个限制值、3 个 Block 值、GateLoad 和两个查看开关写回 !setup.txt。
        /// 【事实】原文没有写 AvailableBlock（读取时用但保存时漏掉）。
        /// </summary>
        public void Panel1DblClick()
        {
            var dlg = new TFrmServerValue();
            if (!dlg.Execute()) return;
            WriteServerValueToSetup();
        }

        /// <summary>Panel1DblClick 的落盘部分（拆出来便于自测，不改行为）。</summary>
        public void WriteServerValueToSetup()
        {
            const string fname = ".\\!setup.txt";
            var ini = new TIniFile(fname);
            ini.WriteInteger("Server", "HumLimit", Globals.UserEngine.HumLimitTime);
            ini.WriteInteger("Server", "MonLimit", Globals.MonLimitTime);
            ini.WriteInteger("Server", "ZenLimit", Globals.ZenLimitTime);
            ini.WriteInteger("Server", "SocLimit", Globals.SocLimitTime);
            ini.WriteInteger("Server", "DecLimit", Globals.DecLimitTime);
            ini.WriteInteger("Server", "NpcLimit", Globals.NpcLimitTime);

            ini.WriteInteger("Server", "SendBlock", Globals.SENDBLOCK);
            ini.WriteInteger("Server", "CheckBlock", Globals.SENDCHECKBLOCK);
            ini.WriteInteger("Server", "GateLoad", Globals.GATELOAD);

            ini.WriteString("Server", "ViewHackMessage",
                            Globals.BoViewHackCode ? "TRUE" : "FALSE");
            ini.WriteString("Server", "ViewAdmissionFailure",
                            Globals.BoViewAdmissionfail ? "TRUE" : "FALSE");
        }

        /// <summary>
        /// procedure TFrmMain.SpeedButton1Click（1372）：
        /// 1) 推进 IdSrv 定时器；2) 子服强制重连主服；
        /// 3) 重读 !setup.txt 的日志服务器与客户端校验文件名；4) 重载多服表 / ShareIP / 校验和。
        /// </summary>
        public void SpeedButton1Click()
        {
            Globals.IdSrv?.Timer1Timer();

            if (Globals.ServerIndex != 0)
            {
                // 原文：if not MsgClient.Socket.Connected then MsgClient.Active := TRUE
                if (Globals.MsgClient != null && !Globals.MsgClient.Connected)
                    Globals.MsgClientConnect?.Invoke();
            }

            const string fname = ".\\!setup.txt";
            if (System.IO.File.Exists(Compat.Ansi.RealPath(fname)))
            {
                var ini = new TIniFile(fname);
                Globals.LogServerAddress = ini.ReadString("Server", "LogServerAddr", "192.168.0.152");
                Globals.LogServerPort = ini.ReadInteger("Server", "LogServerPort", 10000);

                Globals.ClientFileName1 = ini.ReadString("Setup", "ClientFile1", "");
                Globals.ClientFileName2 = ini.ReadString("Setup", "ClientFile2", "");
                Globals.ClientFileName3 = ini.ReadString("Setup", "ClientFile3", "");
            }

            TServerMain.LoadMultiServerTables();
            Globals.IdSrv?.LoadShareIPList();
            TServerMain.LoadClientFileCheckSum();
        }

        /// <summary>Timer1Timer 的界面部分（svMain.pas 1061-1109）。</summary>
        internal void RefreshStatus()
        {
            try
            {
                string checkstr;
                if (Globals.ServerIndex == 0) checkstr = "[M]";
                else if (Globals.MsgClient != null && Globals.MsgClient.Connected) checkstr = "[S]";
                else checkstr = "[ ]";

                uint runsec = (Compat.DelphiSys.GetTickCount() - TServerMain.serverruntime) / 1000;
                uint ahour = runsec / 3600;
                uint amin = (runsec % 3600) / 60;
                uint asec = runsec % 60;
                LbRunTime.Text = DelphiString.IntToStr((int)ahour) + ":" + DelphiString.IntToStr((int)amin) + ":" +
                                 DelphiString.IntToStr((int)asec) + " " + checkstr;

                LbUserCount.Text = "(" + DelphiString.IntToStr(Globals.UserEngine.MonCount) + ")   " +
                                   DelphiString.IntToStr(Globals.UserEngine.GetRealUserCount()) + "/" +
                                   DelphiString.IntToStr(Globals.UserEngine.GetUserCount()) + "/" +
                                   DelphiString.IntToStr(Globals.UserEngine.FreeUserCount);

                Label1.Text = "Run" + DelphiString.IntToStr(TServerMain.curruncount) + "/" +
                              DelphiString.IntToStr(TServerMain.minruncount) + " " +
                              "Soc" + DelphiString.IntToStr(Globals.RunSocketInstance.cursoctime) + "/" +
                              DelphiString.IntToStr(Globals.RunSocketInstance.maxsoctime) + " " +
                              "Usr" + DelphiString.IntToStr(Globals.UserEngine.curusrcount) + "/" +
                              DelphiString.IntToStr(Globals.UserEngine.maxusrtime);

                Label2.Text = "Hum" + DelphiString.IntToStr(Globals.UserEngine.curhumtime) + "/" +
                              DelphiString.IntToStr(Globals.UserEngine.maxhumtime) + " " +
                              "Mon" + DelphiString.IntToStr(Globals.UserEngine.curmontime) + "/" +
                              DelphiString.IntToStr(Globals.UserEngine.maxmontime) + " " +
                              "UsrRot" + DelphiString.IntToStr(Globals.UserEngine.curhumrotatetime) + "/" +
                              DelphiString.IntToStr(Globals.UserEngine.maxhumrotatetime) +
                              "(" + DelphiString.IntToStr(Globals.UserEngine.humrotatecount) + ")";

                Label5.Text = Compat.Ansi.BytesToUi(Globals.LatestGenStr + " - " + Globals.LatestMonStr) + "    ";

                double r = Compat.DelphiSys.GetTickCount() / (1000.0 * 60 * 60 * 24);
                if (r >= 36) LbTimeCount.ForeColor = Color.Red;
                LbTimeCount.Text = HUtil32.FloatToString(r) + "Day";

                var sb = new System.Text.StringBuilder();
                var rs = Globals.RunSocketInstance;
                for (int i = 0; i < TRunSocket.MAXGATE; i++)
                {
                    var pgate = rs.GateArr[i];
                    if (pgate == null || pgate.Socket == null) continue;
                    string sendb = pgate.sendbytes < 1024
                        ? DelphiString.IntToStr(pgate.sendbytes) + "b "
                        : DelphiString.IntToStr(pgate.sendbytes / 1024) + "kb ";
                    sb.Append("[G").Append(DelphiString.IntToStr(i + 1)).Append(": ")
                      .Append(DelphiString.IntToStr(pgate.curbuffercount)).Append('/')
                      .Append(DelphiString.IntToStr(pgate.remainbuffercount)).Append(' ')
                      .Append(sendb)
                      .Append(DelphiString.IntToStr(pgate.sendsoccount))
                      .Append("] ");
                }
                Label3.Text = sb.ToString();
            }
            catch
            {
                // 原文没有 try/except；这里避免界面刷新打断计时器线程
            }
        }
    }
}
