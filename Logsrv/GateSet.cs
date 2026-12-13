// ============================================================================
// GateSet.pas （cp949 编码） -> C# .NET 9 WinForms 1:1 直译
//   unit GateSet;  TFrmGateSetting（网关设置对话框）
// 对应 Delphi 单元: Source\Logsrv\GateSet.pas / GateSet.dfm
//
// 【跨单元全局量（LMain.cs 已提供）】
//   LMain.MaxPubAddr       : int
//   LMain.PubAddrTable     : RAddr[]（长度即 MAX_PUBADDR=60；RAddr.ServerName/Title/
//                            RemoteAddr/PublicAddr/PubGates[i].Addr/.Port/.Enabled）
//   LMain.SaveAddressTable : static void
// ============================================================================
using System;
using System.Drawing;
using System.Windows.Forms;
using Logsrv.Common;
using Logsrv.Compat;

namespace Logsrv
{
    /// <summary>
    /// GateSet.pas — TFrmGateSetting（网关设置对话框）。
    /// 选择 Server → Gate，编辑私有/公有地址与 10 个 Gate 端口；
    /// OK 写回 PubAddrTable 并 SaveAddressTable。
    /// </summary>
    public class FrmGateSetting : Form
    {
        private ComboBox cbGateList;
        private ComboBox cbServerList;
        private TextBox edPrivateAddr;
        private TextBox edPublicAddr;
        private TextBox edTitle;
        private Button btnOk;
        private Button btnClose;
        private Button btnChangeTitle;

        private TextBox[] edGates = new TextBox[10];
        private CheckBox[] ckGates = new CheckBox[10];

        public FrmGateSetting()
        {
            // ---- 窗体骨架（DFM: Width=482 Height=375 Caption='Gate 접속 제어창'）----
            Text = "Gate 설정 창 만들기";
            Width = 482;
            Height = 375;
            BackColor = SystemColors.Control;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;

            // Label1: (8,12) Caption='서버'
            Label label1 = new Label { Text = "서버", Left = 8, Top = 12, Width = 24, Height = 13 };
            // CbServerList: (40,8,193) csDropDownList
            cbServerList = new ComboBox { Left = 40, Top = 8, Width = 193, Height = 21, DropDownStyle = ComboBoxStyle.DropDownList };

            // Label2: (8,44) Caption='Gate'
            Label label2 = new Label { Text = "Gate", Left = 8, Top = 44, Width = 23, Height = 13 };
            // CbGateList: (40,40,193) csDropDownList
            cbGateList = new ComboBox { Left = 40, Top = 40, Width = 193, Height = 21, DropDownStyle = ComboBoxStyle.DropDownList };

            // EdTitle: (272,40,121) clNavy
            edTitle = new TextBox { Left = 272, Top = 40, Width = 121, Height = 21, ForeColor = Color.Navy };
            // BtnChangeTitle: (400,40,57,22) TSpeedButton Caption='이름변경'
            btnChangeTitle = new Button { Text = "이름변경", Left = 400, Top = 40, Width = 57, Height = 22 };

            // Label3: (64,96) 'Private Address'
            Label label3 = new Label { Text = "Private Address", Left = 64, Top = 96, Width = 74, Height = 13 };
            // Label4: (240,96) 'Public Address'
            Label label4 = new Label { Text = "Public Address", Left = 240, Top = 96, Width = 70, Height = 13 };
            // EdPrivateAddr: (64,112,121) Text='5.5.2.1'
            edPrivateAddr = new TextBox { Left = 64, Top = 112, Width = 121, Height = 21, Text = "5.5.2.1" };
            // EdPublicAddr: (240,112,121) Text='210.121.143.202'
            edPublicAddr = new TextBox { Left = 240, Top = 112, Width = 121, Height = 21, Text = "210.121.143.202" };

            // Label5: (48,152) '접속 주소'
            Label label5 = new Label { Text = "접속 주소", Left = 48, Top = 152, Width = 51, Height = 13 };
            // Label6: (184,152) '사용가능'
            Label label6 = new Label { Text = "사용가능", Left = 184, Top = 152, Width = 48, Height = 13 };
            // Label7: (272,152) '접속 주소'
            Label label7 = new Label { Text = "접속 주소", Left = 272, Top = 152, Width = 51, Height = 13 };
            // Label8: (408,152) '사용가능'
            Label label8 = new Label { Text = "사용가능", Left = 408, Top = 152, Width = 48, Height = 13 };

            // 数字标签 Label9..Label18: '1'..'10'
            Label[] numLabels = new Label[10];
            int[] numLefts  = { 31, 31, 31, 31, 31, 255, 255, 255, 255, 255 };
            int[] numTops   = { 172, 196, 220, 244, 268, 172, 196, 220, 244, 268 };
            for (int i = 0; i < 10; i++)
            {
                numLabels[i] = new Label { Text = (i + 1).ToString(), Left = numLefts[i], Top = numTops[i], Width = (i == 9 ? 12 : 6), Height = 13 };
            }

            // 10 对 Gate 编辑框 + CheckBox
            // 左列: EdGate1..5 x=48, CkGate1..5 x=200; 右列: EdGate6..10 x=272, CkGate6..10 x=424
            int[] gateLefts = { 48, 48, 48, 48, 48, 272, 272, 272, 272, 272 };
            int[] ckLefts   = { 200, 200, 200, 200, 200, 424, 424, 424, 424, 424 };
            int[] gateTops  = { 168, 192, 216, 240, 264, 168, 192, 216, 240, 264 };
            for (int i = 0; i < 10; i++)
            {
                edGates[i] = new TextBox { Left = gateLefts[i], Top = gateTops[i], Width = 121, Height = 21 };
                // Caption 按台湾 GateSet.dfm 原值：CkGate1 是 'CkGate1'，CkGate2..CkGate10 都是 'CheckBox1'
                // （Delphi 设计器复制控件的默认名，原版没改；控件宽 15px，文字不可见，但为 1:1 照样写回）。
                ckGates[i] = new CheckBox { Left = ckLefts[i], Top = gateTops[i], Width = 15, Height = 17, Checked = true, Text = (i == 0 ? "CkGate1" : "CheckBox1") };
            }

            // BtnOk: (64,312,105,25) TBitBtn Caption='설정적용'
            btnOk = new Button { Text = "설정적용", Left = 64, Top = 312, Width = 105, Height = 25 };
            // BtnClose: (336,312,75,25) TBitBtn bkClose
            btnClose = new Button { Text = "닫기", Left = 336, Top = 312, Width = 75, Height = 25, DialogResult = DialogResult.Cancel };

            // ---- 一次性添加全部控件 ----
            Controls.Add(label1);
            Controls.Add(cbServerList);
            Controls.Add(label2);
            Controls.Add(cbGateList);
            Controls.Add(edTitle);
            Controls.Add(btnChangeTitle);
            Controls.Add(label3);
            Controls.Add(label4);
            Controls.Add(edPrivateAddr);
            Controls.Add(edPublicAddr);
            Controls.Add(label5);
            Controls.Add(label6);
            Controls.Add(label7);
            Controls.Add(label8);
            foreach (Label nl in numLabels) Controls.Add(nl);
            for (int i = 0; i < 10; i++)
            {
                Controls.Add(edGates[i]);
                Controls.Add(ckGates[i]);
            }
            Controls.Add(btnOk);
            Controls.Add(btnClose);
            CancelButton = btnClose;

            // ---- 事件挂钩 ----
            Load += (s, e) => FormCreate();
            cbServerList.SelectedIndexChanged += (s, e) => CbServerListChange();
            cbGateList.SelectedIndexChanged += (s, e) => CbGateListChange();
            btnOk.Click += BtnOkClick;
            btnChangeTitle.Click += BtnChangeTitleClick;
        }

        // procedure TFrmGateSetting.FormCreate(Sender: TObject);
        private void FormCreate()
        {
            // Delphi 原文：EdGates[0]:=EdGate1 ... EdGates[9]:=EdGate10;
            //               CkGates[0]:=CkGate1 ... CkGates[9]:=CkGate10;
            // 这里 edGates / ckGates 数组在构造时即由 new 直接填入，控件即数组元素，无需拷贝。
        }

        // procedure TFrmGateSetting.FormDestroy(Sender: TObject);
        private void FormDestroy()
        {
            // ; （空实现，1:1）
        }

        // procedure TFrmGateSetting.Execute;
        public void Execute()
        {
            if (LMain.MaxPubAddr <= 0) return;
            cbServerList.Items.Clear();
            for (int i = 0; i <= LMain.MaxPubAddr - 1; i++)
            {
                bool flag = true;
                for (int j = 0; j <= cbServerList.Items.Count - 1; j++)
                {
                    if ((string)cbServerList.Items[j] == Ansi.BytesToUi(LMain.PubAddrTable[i].ServerName))
                        flag = false;
                }
                if (flag)
                    cbServerList.Items.Add(Ansi.BytesToUi(LMain.PubAddrTable[i].ServerName));
            }

            cbServerList.SelectedIndex = 0;
            CbServerListChange();
            ShowDialog();
        }

        // procedure TFrmGateSetting.CbServerListChange(Sender: TObject);
        private void CbServerListChange()
        {
            int sidx = cbServerList.SelectedIndex;
            if (sidx < 0) return;
            string sname = (string)cbServerList.Items[sidx];

            cbGateList.Items.Clear();
            for (int i = 0; i <= LMain.MaxPubAddr - 1; i++)
                if (Ansi.BytesToUi(LMain.PubAddrTable[i].ServerName) == sname)
                    cbGateList.Items.Add(Ansi.BytesToUi(LMain.PubAddrTable[i].Title));
            cbGateList.SelectedIndex = 0;
            CbGateListChange();
        }

        // procedure TFrmGateSetting.CbGateListChange(Sender: TObject);
        private void CbGateListChange()
        {
            int sidx = cbServerList.SelectedIndex;
            if (sidx < 0) return;
            string svname = (string)cbServerList.Items[sidx];

            int n = cbGateList.SelectedIndex;
            if (n < 0) return;
            string gname = (string)cbGateList.Items[n];
            edTitle.Text = gname;
            int gn = -1;
            for (int i = 0; i <= LMain.PubAddrTable.Length - 1; i++)   // MAX_PUBADDR-1
            {
                if (Ansi.BytesToUi(LMain.PubAddrTable[i].Title) == gname)
                {
                    gn = i;
                    break;
                }
            }
            if (gn >= 0)
            {
                edPrivateAddr.Text = LMain.PubAddrTable[gn].RemoteAddr;
                edPublicAddr.Text = LMain.PubAddrTable[gn].PublicAddr;
                for (int i = 0; i <= 9; i++)
                {
                    if (LMain.PubAddrTable[gn].PubGates[i].Addr != "")
                        edGates[i].Text = LMain.PubAddrTable[gn].PubGates[i].Addr + ":" + DelphiString.IntToStr(LMain.PubAddrTable[gn].PubGates[i].Port);
                    else
                        edGates[i].Text = "";
                    ckGates[i].Checked = LMain.PubAddrTable[gn].PubGates[i].Enabled;
                }
            }
        }

        // procedure TFrmGateSetting.BtnOkClick(Sender: TObject);
        private void BtnOkClick(object sender, EventArgs e)
        {
            int n = cbGateList.SelectedIndex;
            if (n < 0) return;
            for (int i = 0; i <= 9; i++)
            {
                if (edGates[i].Text != "")
                {
                    string portstr = HUtil32.GetValidStr3(DelphiString.Trim(edGates[i].Text), out string addrstr, new[] { ':' });
                    if (addrstr != "")
                        if (HUtil32.Str_ToInt(portstr, 0) == 0)
                        {
                            System.Media.SystemSounds.Beep.Play();   // Beep;
                            return;
                        }
                }
            }

            n = cbGateList.SelectedIndex;
            if (n < 0) return;
            string gname = (string)cbGateList.Items[n];
            int gn = -1;
            for (int i = 0; i <= LMain.PubAddrTable.Length - 1; i++)   // MAX_PUBADDR-1
            {
                if (Ansi.BytesToUi(LMain.PubAddrTable[i].Title) == gname)
                {
                    gn = i;
                    break;
                }
            }

            if (gn >= 0)
            {
                LMain.PubAddrTable[gn].RemoteAddr = edPrivateAddr.Text;
                LMain.PubAddrTable[gn].PublicAddr = edPublicAddr.Text;
                for (int i = 0; i <= 9; i++)
                {
                    string portstr = HUtil32.GetValidStr3(DelphiString.Trim(edGates[i].Text), out string addrstr, new[] { ':' });
                    if (addrstr != "")
                    {
                        LMain.PubAddrTable[gn].PubGates[i].Addr = addrstr;
                        LMain.PubAddrTable[gn].PubGates[i].Port = HUtil32.Str_ToInt(portstr, 0);
                        LMain.PubAddrTable[gn].PubGates[i].Enabled = ckGates[i].Checked;
                    }
                }
                LMain.SaveAddressTable();
            }
        }

        // procedure TFrmGateSetting.BtnChangeTitleClick(Sender: TObject);
        private void BtnChangeTitleClick(object sender, EventArgs e)
        {
            int n = cbGateList.SelectedIndex;
            if (n < 0) return;
            string str = HUtil32.ReplaceChar(DelphiString.Trim(edTitle.Text), ' ', '_');
            cbGateList.Items[n] = str;
            // str 来自 edTitle（Unicode 汉字），必须转回 Latin-1 字节语义串；
            // 否则 SaveAddressTable 用 Ansi.GetBytes(Latin-1) 落盘时汉字字节会丢，!AddrTable.txt 被写坏。
            LMain.PubAddrTable[n].Title = Ansi.UiToString(str);   // 原文如此（按下拉序号 n 而非表下标 gn）
            cbGateList.SelectedIndex = n;
        }
    }
}
