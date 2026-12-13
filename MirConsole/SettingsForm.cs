using System.Windows.Forms;
using System.Drawing;

namespace MirConsole;

public class SettingsForm : Form
{
    public string GameName;
    public int LoginPort;
    public int GatePort;
    public string InnerIP;
    public string OuterIP;
    public string RestartTime;
    public string[] ProcessPaths;

    private TextBox txtGameName;
    private NumericUpDown numLoginPort;
    private NumericUpDown numGatePort;
    private TextBox txtInnerIP;
    private TextBox txtOuterIP;
    private TextBox txtRestartTime;
    private TextBox[] txtPaths;
    private Button[] btnBrowses;
    private Button btnOK;
    private Button btnCancel;

    private string[] processNames = { "DBServer", "LoginSrv", "M2Server", "SelGate", "LoginGate", "RunGate", "LogDataServer" };

    public SettingsForm(string game, int login, int gate, string innerIP, string outerIP, string restartTime, string[] paths)
    {
        GameName = game;
        LoginPort = login;
        GatePort = gate;
        InnerIP = innerIP;
        OuterIP = outerIP;
        RestartTime = restartTime;
        ProcessPaths = paths;

        Text = "设置";
        ClientSize = new Size(600, 480);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Font = new Font("Segoe UI", 9f);

        BuildUI();
    }

    private void BuildUI()
    {
        int y = 20;

        // 游戏设置组
        GroupBox grpGame = new GroupBox();
        grpGame.Text = "游戏设置";
        grpGame.Location = new Point(10, y);
        grpGame.Size = new Size(580, 120);

        Label lblGameName = new Label();
        lblGameName.Text = "游戏名字:";
        lblGameName.Location = new Point(15, 25);
        lblGameName.AutoSize = true;

        txtGameName = new TextBox();
        txtGameName.Location = new Point(80, 23);
        txtGameName.Width = 120;
        txtGameName.Text = GameName;

        Label lblLoginPort = new Label();
        lblLoginPort.Text = "登录端口:";
        lblLoginPort.Location = new Point(220, 25);
        lblLoginPort.AutoSize = true;

        numLoginPort = new NumericUpDown();
        numLoginPort.Location = new Point(285, 23);
        numLoginPort.Minimum = 1;
        numLoginPort.Maximum = 65535;
        numLoginPort.Width = 70;
        numLoginPort.Value = LoginPort;

        Label lblGatePort = new Label();
        lblGatePort.Text = "网关端口:";
        lblGatePort.Location = new Point(380, 25);
        lblGatePort.AutoSize = true;

        numGatePort = new NumericUpDown();
        numGatePort.Location = new Point(445, 23);
        numGatePort.Minimum = 1;
        numGatePort.Maximum = 65535;
        numGatePort.Width = 70;
        numGatePort.Value = GatePort;

        Label lblInnerIP = new Label();
        lblInnerIP.Text = "内网IP:";
        lblInnerIP.Location = new Point(15, 55);
        lblInnerIP.AutoSize = true;

        txtInnerIP = new TextBox();
        txtInnerIP.Location = new Point(80, 53);
        txtInnerIP.Width = 120;
        txtInnerIP.Text = InnerIP;

        Label lblOuterIP = new Label();
        lblOuterIP.Text = "外网IP:";
        lblOuterIP.Location = new Point(220, 55);
        lblOuterIP.AutoSize = true;

        txtOuterIP = new TextBox();
        txtOuterIP.Location = new Point(285, 53);
        txtOuterIP.Width = 120;
        txtOuterIP.Text = OuterIP;

        Label lblRestart = new Label();
        lblRestart.Text = "定时重启:";
        lblRestart.Location = new Point(430, 55);
        lblRestart.AutoSize = true;

        txtRestartTime = new TextBox();
        txtRestartTime.Location = new Point(495, 53);
        txtRestartTime.Width = 60;
        txtRestartTime.Text = RestartTime;
        txtRestartTime.PlaceholderText = "如 05:00";

        grpGame.Controls.AddRange(new Control[] { lblGameName, txtGameName, lblLoginPort, numLoginPort, lblGatePort, numGatePort, lblInnerIP, txtInnerIP, lblOuterIP, txtOuterIP, lblRestart, txtRestartTime });

        y += 130;

        // 进程路径组
        GroupBox grpPaths = new GroupBox();
        grpPaths.Text = "服务端进程路径";
        grpPaths.Location = new Point(10, y);
        grpPaths.Size = new Size(580, 260);

        txtPaths = new TextBox[7];
        btnBrowses = new Button[7];

        for (int i = 0; i < 7; i++)
        {
            int rowY = 20 + i * 32;

            Label lblName = new Label();
            lblName.Text = processNames[i] + ":";
            lblName.Location = new Point(15, rowY + 3);
            lblName.Size = new Size(80, 20);
            lblName.TextAlign = ContentAlignment.MiddleRight;

            txtPaths[i] = new TextBox();
            txtPaths[i].Location = new Point(100, rowY);
            txtPaths[i].Width = 400;
            txtPaths[i].Text = ProcessPaths[i];

            btnBrowses[i] = new Button();
            btnBrowses[i].Text = "...";
            btnBrowses[i].Location = new Point(505, rowY - 1);
            btnBrowses[i].Size = new Size(30, 23);
            int idx = i;
            btnBrowses[i].Click += (s, e) =>
            {
                using OpenFileDialog dlg = new OpenFileDialog();
                dlg.Filter = "EXE程序|*.exe";
                dlg.FileName = txtPaths[idx].Text;
                if (dlg.ShowDialog() == DialogResult.OK)
                    txtPaths[idx].Text = dlg.FileName;
            };

            grpPaths.Controls.Add(lblName);
            grpPaths.Controls.Add(txtPaths[i]);
            grpPaths.Controls.Add(btnBrowses[i]);
        }

        y += 270;

        // 按钮
        btnOK = new Button();
        btnOK.Text = "确定";
        btnOK.Location = new Point(400, y);
        btnOK.Size = new Size(75, 25);
        btnOK.DialogResult = DialogResult.OK;
        btnOK.Click += (s, e) =>
        {
            GameName = txtGameName.Text;
            LoginPort = (int)numLoginPort.Value;
            GatePort = (int)numGatePort.Value;
            InnerIP = txtInnerIP.Text;
            OuterIP = txtOuterIP.Text;
            RestartTime = txtRestartTime.Text.Trim();
            for (int i = 0; i < 7; i++)
                ProcessPaths[i] = txtPaths[i].Text;
        };

        btnCancel = new Button();
        btnCancel.Text = "取消";
        btnCancel.Location = new Point(490, y);
        btnCancel.Size = new Size(75, 25);
        btnCancel.DialogResult = DialogResult.Cancel;

        Controls.Add(grpGame);
        Controls.Add(grpPaths);
        Controls.Add(btnOK);
        Controls.Add(btnCancel);
    }
}
