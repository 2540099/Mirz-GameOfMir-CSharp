using System;
using System.Drawing;
using System.Windows.Forms;
using RunGate.Controls;
using RunGate.Sockets;

namespace RunGate
{
    /// <summary>
    /// BCmain2.dfm 的等价物：窗件、坐标、事件绑定逐项对照 DFM。
    /// </summary>
    partial class TFrmMain
    {
        private System.ComponentModel.IContainer components = null;

        private TServerSocket ServerSocket;
        private TMemo Memo;
        private System.Windows.Forms.Timer SendTimer;
        private TClientSocket ClientSocket;
        private Panel Panel1;
        private Label Label1;
        private Label LbConStatue;
        private Label LbHold;
        private Label LbLack;
        private Label Label2;
        private Label Label3;
        private Label Label4;
        private Label Label5;
        private Label Label6;
        private Label LbPort;
        private Label Label7;
        private TextBox EdUserCount;
        private Button BtnRun;
        private ComboBox CbAddrs;
        private CheckBox CbDisplay;
        private CheckBox CbShowSocData;
        private System.Windows.Forms.Timer Timer1;
        private System.Windows.Forms.Timer DecodeTimer;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (components != null) components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();

            this.ServerSocket = new TServerSocket();
            this.ClientSocket = new TClientSocket();
            this.Memo = new TMemo();
            this.Panel1 = new Panel();
            this.Label1 = new Label();
            this.LbConStatue = new Label();
            this.LbHold = new Label();
            this.LbLack = new Label();
            this.Label2 = new Label();
            this.Label3 = new Label();
            this.Label4 = new Label();
            this.Label5 = new Label();
            this.Label6 = new Label();
            this.LbPort = new Label();
            this.Label7 = new Label();
            this.EdUserCount = new TextBox();
            this.BtnRun = new Button();
            this.CbAddrs = new ComboBox();
            this.CbDisplay = new CheckBox();
            this.CbShowSocData = new CheckBox();
            this.SendTimer = new System.Windows.Forms.Timer(this.components);
            this.Timer1 = new System.Windows.Forms.Timer(this.components);
            this.DecodeTimer = new System.Windows.Forms.Timer(this.components);
            this.Panel1.SuspendLayout();
            this.SuspendLayout();

            // ---- FrmMain ----
            // DFM: Left=280 Top=105 Width=257 Height=135 -> ClientWidth=249 ClientHeight=108
            this.AutoScaleMode = AutoScaleMode.None;
            this.ClientSize = new Size(249, 108);
            this.StartPosition = FormStartPosition.Manual;
            this.Location = new Point(280, 105);
            this.Text = "RunGate (Max=1000)";
            this.BackColor = SystemColors.Control;
            this.Font = new Font("MS Sans Serif", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
            this.Name = "FrmMain";
            this.FormClosing += new FormClosingEventHandler(this.FormCloseQuery);
            this.FormClosed += new FormClosedEventHandler(this.TFrmMain_FormClosed);

            // ---- Memo: TMemo, Align=alClient, Height=0 ----
            this.Memo.Multiline = true;
            this.Memo.ScrollBars = ScrollBars.None;
            this.Memo.WordWrap = true;
            this.Memo.Dock = DockStyle.Fill;
            this.Memo.Name = "Memo";
            this.Memo.TextChanged += new EventHandler(this.MemoChange);
            this.Memo.DoubleClick += new EventHandler(this.MemoDblClick);

            // ---- Panel1: TPanel, Align=alBottom, Height=108, BevelOuter=bvNone ----
            this.Panel1.Dock = DockStyle.Bottom;
            this.Panel1.Height = 108;
            this.Panel1.BorderStyle = BorderStyle.None;
            this.Panel1.BackColor = SystemColors.Control;
            this.Panel1.Name = "Panel1";

            // 子控件坐标（相对 Panel1，直接取自 DFM）
            this.Label1.AutoSize = true;
            this.Label1.Location = new Point(5, 6);
            this.Label1.Size = new Size(59, 13);
            this.Label1.Text = "Connections";

            this.LbConStatue.AutoSize = true;
            this.LbConStatue.Location = new Point(126, 5);
            this.LbConStatue.Size = new Size(3, 13);
            this.LbConStatue.Text = " ";

            this.LbHold.AutoSize = true;
            this.LbHold.Location = new Point(109, 6);
            this.LbHold.Size = new Size(3, 13);
            this.LbHold.Text = " ";

            this.LbLack.AutoSize = true;
            this.LbLack.Location = new Point(180, 57);
            this.LbLack.Size = new Size(17, 13);
            this.LbLack.Text = "0/0";

            this.Label2.AutoSize = false;
            this.Label2.Location = new Point(4, 36);
            this.Label2.Size = new Size(69, 17);
            this.Label2.Text = "-----";

            this.Label3.AutoSize = false;
            this.Label3.Location = new Point(68, 36);
            this.Label3.Size = new Size(69, 17);
            this.Label3.Text = "-----";

            this.Label4.AutoSize = false;
            this.Label4.Location = new Point(132, 36);
            this.Label4.Size = new Size(117, 17);
            this.Label4.Text = "-----";

            this.Label5.AutoSize = true;
            this.Label5.Location = new Point(216, 5);
            this.Label5.Size = new Size(32, 13);
            this.Label5.TextAlign = ContentAlignment.MiddleRight;
            this.Label5.Text = "Label5";
            this.Label5.DoubleClick += new EventHandler(this.Label5DblClick);

            this.Label6.AutoSize = true;
            this.Label6.Location = new Point(8, 77);
            this.Label6.Size = new Size(19, 13);
            this.Label6.Text = "Port";

            this.LbPort.AutoSize = true;
            this.LbPort.Location = new Point(32, 77);
            this.LbPort.Size = new Size(33, 16);
            this.LbPort.Font = new Font("MS Sans Serif", 9.75F, FontStyle.Bold, GraphicsUnit.Point);
            this.LbPort.Text = "1000";

            this.Label7.AutoSize = true;
            this.Label7.Location = new Point(216, 21);
            this.Label7.Size = new Size(32, 13);
            this.Label7.TextAlign = ContentAlignment.MiddleRight;
            this.Label7.Text = "Label5";
            this.Label7.DoubleClick += new EventHandler(this.Label5DblClick);

            this.EdUserCount.Location = new Point(72, 2);
            this.EdUserCount.Size = new Size(29, 21);
            this.EdUserCount.ReadOnly = true;
            this.EdUserCount.BackColor = Color.White;
            this.EdUserCount.Text = " ";
            this.EdUserCount.DoubleClick += new EventHandler(this.EdUserCountDblClick);

            this.BtnRun.Location = new Point(136, 52);
            this.BtnRun.Size = new Size(35, 21);
            this.BtnRun.Text = "Run";
            this.BtnRun.Click += (s, e) => this.BtnRunClick(s);

            this.CbAddrs.Location = new Point(8, 52);
            this.CbAddrs.Size = new Size(121, 21);
            this.CbAddrs.DropDownStyle = ComboBoxStyle.DropDownList;
            this.CbAddrs.BackColor = Color.Lime;
            this.CbAddrs.SelectedIndexChanged += new EventHandler(this.CbAddrsChange);

            this.CbDisplay.Location = new Point(120, 76);
            this.CbDisplay.Size = new Size(105, 17);
            this.CbDisplay.Text = "Show Messages";

            this.CbShowSocData.Location = new Point(120, 92);
            this.CbShowSocData.Size = new Size(121, 17);
            this.CbShowSocData.Text = "Show SocketRead";

            this.Panel1.Controls.Add(this.Label1);
            this.Panel1.Controls.Add(this.LbConStatue);
            this.Panel1.Controls.Add(this.LbHold);
            this.Panel1.Controls.Add(this.LbLack);
            this.Panel1.Controls.Add(this.Label2);
            this.Panel1.Controls.Add(this.Label3);
            this.Panel1.Controls.Add(this.Label4);
            this.Panel1.Controls.Add(this.Label5);
            this.Panel1.Controls.Add(this.Label6);
            this.Panel1.Controls.Add(this.LbPort);
            this.Panel1.Controls.Add(this.Label7);
            this.Panel1.Controls.Add(this.EdUserCount);
            this.Panel1.Controls.Add(this.BtnRun);
            this.Panel1.Controls.Add(this.CbAddrs);
            this.Panel1.Controls.Add(this.CbDisplay);
            this.Panel1.Controls.Add(this.CbShowSocData);

            // 先加 Memo（前景），再加 Panel1（背景）：
            // WinForms 按 z 序从后往前做停靠，Fill 必须最后停靠，才会拿到剩余区域。
            this.Controls.Add(this.Memo);
            this.Controls.Add(this.Panel1);
            this.Memo.BringToFront();

            // ---- 定时器 ----
            // SendTimer: TTimer Interval=5000 Enabled=False
            this.SendTimer.Interval = 5000;
            this.SendTimer.Enabled = false;
            this.SendTimer.Tick += new EventHandler(this.TFrmMain_SendTimerTick);

            // Timer1: TTimer 默认 Enabled=True, Interval=1000
            this.Timer1.Interval = 1000;
            this.Timer1.Enabled = true;
            this.Timer1.Tick += new EventHandler(this.TFrmMain_Timer1Tick);

            // DecodeTimer: Interval=1, Enabled=True
            this.DecodeTimer.Interval = 1;
            this.DecodeTimer.Enabled = true;
            this.DecodeTimer.Tick += new EventHandler(this.TFrmMain_DecodeTimerTick);

            // ---- 套接字事件（对应 DFM 里的 OnClientXxx 绑定）----
            this.ServerSocket.OnClientConnect += this.ServerSocketClientConnect;
            this.ServerSocket.OnClientDisconnect += this.ServerSocketClientDisconnect;
            this.ServerSocket.OnClientRead += this.ServerSocketClientRead;
            this.ServerSocket.OnClientError += this.ServerSocketClientError;

            this.ClientSocket.OnConnect += this.ClientSocketConnect;
            this.ClientSocket.OnDisconnect += this.ClientSocketDisconnect;
            this.ClientSocket.OnRead += this.ClientSocketRead;
            this.ClientSocket.OnError += this.ClientSocketError;

            this.Name = "FrmMain";
            this.Panel1.ResumeLayout(false);
            this.Panel1.PerformLayout();
            this.ResumeLayout(false);
        }

        // 事件适配：把 (object, EventArgs) 转成原文的 (Sender) 形式
        private void TFrmMain_SendTimerTick(object sender, EventArgs e) => SendTimerTimer(sender);

        private void TFrmMain_Timer1Tick(object sender, EventArgs e) => Timer1Timer(sender);

        private void TFrmMain_DecodeTimerTick(object sender, EventArgs e) => DecodeTimerTimer(sender);

        private void TFrmMain_FormClosed(object sender, FormClosedEventArgs e) => FormDestroy();
    }
}
