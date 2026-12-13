using System;
using System.Drawing;
using System.Windows.Forms;
using DBServer.Common;

namespace DBServer
{
    /// <summary>
    /// FIDHum.pas — TFrmIDHum ID/角色管理窗体 1:1 直译
    /// UI 布局严格按 FIDHum.dfm 坐标
    /// </summary>
    public class FrmIDHum : Form
    {
        private DataGridView idGrid;
        private DataGridView chrGrid;
        private TextBox edit1;
        private TextBox edit2;
        private TextBox edChrName;
        private TextBox edUserId;
        private Button btnCreateChr;
        private Button btnEraseChr;
        private Button btnChrNameSearch;
        private Button btnSelAll;
        private CheckBox cbShowDelChr;
        private Button btnDeleteChr;
        private Button btnRevival;
        private Button speedButton1;
        private Button speedButton2;
        private Button btnDeleteChrAllInfo;
        private Button button1;

        public TFileHumDB FHumDB;

        // 对齐台湾 DBServer.dpr:41 —— 启动即 CreateForm，此时 FHumDB 尚未打开，后续由主窗体注入
        public FrmIDHum() : this(null) { }

        public FrmIDHum(TFileHumDB humDB)
        {
            FHumDB = humDB;

            // TForm: Width=689 Height=418 Caption='Char DB Manager' Color=clBtnFace
            // Font: MS Sans Serif, Height=-13 (9.75pt)
            Text = "Char DB Manager";
            Width = 689;
            Height = 418;
            BackColor = SystemColors.Control;
            Font = new Font("MS Sans Serif", 9.75f);
            StartPosition = FormStartPosition.CenterScreen;

            // Label2: TLabel Left=8 Top=12 Width=13 Height=16 Caption='ID'
            Label label2 = new Label { Text = "ID", Left = 8, Top = 12, Width = 13, Height = 16 };
            // EdUserId: TEdit Left=28 Top=8 Width=133 Height=24
            edUserId = new TextBox { Left = 28, Top = 8, Width = 133, Height = 24 };
            // Label3: TLabel Left=216 Top=12 Width=57 Height=16 Caption='ChrName'
            Label label3 = new Label { Text = "ChrName", Left = 216, Top = 12, Width = 57, Height = 16 };
            // EdChrName: TEdit Left=280 Top=8 Width=113 Height=24
            edChrName = new TextBox { Left = 280, Top = 8, Width = 113, Height = 24 };
            // BtnChrNameSearch: TSpeedButton Left=400 Top=8 Width=38 Height=25 Caption='Find'
            btnChrNameSearch = new Button { Text = "Find", Left = 400, Top = 8, Width = 38, Height = 25 };
            // BtnSelAll: TSpeedButton Left=448 Top=8 Width=65 Height=25 Caption='Find Like'
            btnSelAll = new Button { Text = "Find Like", Left = 448, Top = 8, Width = 65, Height = 25 };
            // CbShowDelChr: TCheckBox Left=531 Top=11 Width=110 Height=17 Caption='Show with deleted'
            cbShowDelChr = new CheckBox { Text = "Show with deleted", Left = 531, Top = 11, Width = 110, Height = 17 };
            // Label4: TLabel Left=8 Top=40 Width=13 Height=16 Caption='ID'
            Label label4 = new Label { Text = "ID", Left = 8, Top = 40, Width = 13, Height = 16 };

            // IdGrid: TStringGrid Left=8 Top=56 Width=665 Height=73 ColCount=8 ColWidths=(69,70,77,95,70,78,194,64)
            idGrid = new DataGridView
            {
                Left = 8,
                Top = 56,
                Width = 665,
                Height = 73,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None
            };
            int[] idWidths = { 69, 70, 77, 95, 70, 78, 194, 64 };
            foreach (var w in idWidths)
                idGrid.Columns.Add(new DataGridViewTextBoxColumn { Width = w });

            // Label5: TLabel Left=8 Top=136 Width=28 Height=16 Caption='Char'
            Label label5 = new Label { Text = "Char", Left = 8, Top = 136, Width = 28, Height = 16 };

            // ChrGrid: TStringGrid Left=8 Top=152 Width=665 Height=169 ColCount=6 ColWidths=(66,74,75,80,213,64)
            chrGrid = new DataGridView
            {
                Left = 8,
                Top = 152,
                Width = 665,
                Height = 169,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None
            };
            int[] chrWidths = { 66, 74, 75, 80, 213, 64 };
            foreach (var w in chrWidths)
                chrGrid.Columns.Add(new DataGridViewTextBoxColumn { Width = w });

            // BtnCreateChr: TSpeedButton Left=8 Top=328 Width=73 Height=25 Caption='Add Char'
            btnCreateChr = new Button { Text = "Add Char", Left = 8, Top = 328, Width = 73, Height = 25 };
            // BtnEraseChr: TSpeedButton Left=88 Top=328 Width=157 Height=25 Caption='Remove Char Rcd(HUM)'
            btnEraseChr = new Button { Text = "Remove Char Rcd(HUM)", Left = 88, Top = 328, Width = 157, Height = 25 };
            // BtnDeleteChr: TSpeedButton Left=248 Top=328 Width=89 Height=25 Caption='Mark Delete'
            btnDeleteChr = new Button { Text = "Mark Delete", Left = 248, Top = 328, Width = 89, Height = 25 };
            // BtnRevival: TSpeedButton Left=344 Top=328 Width=104 Height=25 Caption='Unmark delete'
            btnRevival = new Button { Text = "Unmark delete", Left = 344, Top = 328, Width = 104, Height = 25 };
            // SpeedButton2: TSpeedButton Left=456 Top=328 Width=161 Height=25 Caption='Find by index number'
            speedButton2 = new Button { Text = "Find by index number", Left = 456, Top = 328, Width = 161, Height = 25 };

            // SpeedButton1: TSpeedButton Left=8 Top=360 Width=281 Height=25 Caption='Professional FDB record tool'
            speedButton1 = new Button { Text = "Professional FDB record tool", Left = 8, Top = 360, Width = 281, Height = 25 };
            // BtnDeleteChrAllInfo: TSpeedButton Left=296 Top=360 Width=281 Height=25 Caption="Remove Charactor's all data (HUM + FDB)"
            btnDeleteChrAllInfo = new Button { Text = "Remove Charactor's all data (HUM + FDB)", Left = 296, Top = 360, Width = 281, Height = 25 };

            // Button1: TButton Left=8 Top=396 Width=165 Height=25 Caption='관리자정보다시읽기'
            button1 = new Button { Text = "관리자정보다시읽기", Left = 8, Top = 396, Width = 165, Height = 25 };

            // Edit1: TEdit Left=16 Top=432 Width=113 Height=21 PasswordChar='*'
            edit1 = new TextBox { Left = 16, Top = 432, Width = 113, Height = 21, PasswordChar = '*' };
            // Edit2: TEdit Left=152 Top=432 Width=113 Height=21 PasswordChar='*'
            edit2 = new TextBox { Left = 152, Top = 432, Width = 113, Height = 21, PasswordChar = '*' };
            // Label1: TLabel Left=288 Top=432 Width=41 Height=16 Caption='Label1'
            Label label1 = new Label { Text = "Label1", Left = 288, Top = 432, Width = 41, Height = 16 };

            Controls.Add(label2);
            Controls.Add(edUserId);
            Controls.Add(label3);
            Controls.Add(edChrName);
            Controls.Add(btnChrNameSearch);
            Controls.Add(btnSelAll);
            Controls.Add(cbShowDelChr);
            Controls.Add(label4);
            Controls.Add(idGrid);
            Controls.Add(label5);
            Controls.Add(chrGrid);
            Controls.Add(btnCreateChr);
            Controls.Add(btnEraseChr);
            Controls.Add(btnDeleteChr);
            Controls.Add(btnRevival);
            Controls.Add(speedButton2);
            Controls.Add(speedButton1);
            Controls.Add(btnDeleteChrAllInfo);
            Controls.Add(button1);
            Controls.Add(edit1);
            Controls.Add(edit2);
            Controls.Add(label1);

            edit2.KeyPress += Edit2KeyPress;
            edUserId.KeyPress += EdUserIdKeyPress;
            edChrName.KeyPress += EdChrNameKeyPress;
            btnChrNameSearch.Click += BtnChrNameSearchClick;
            btnSelAll.Click += BtnSelAllClick;
            btnEraseChr.Click += BtnEraseChrClick;
            chrGrid.Click += ChrGridClick;
            chrGrid.DoubleClick += ChrGridDblClick;
            btnDeleteChr.Click += BtnDeleteChrClick;
            btnRevival.Click += BtnRevivalClick;
            btnCreateChr.Click += BtnCreateChrClick;
            btnDeleteChrAllInfo.Click += BtnDeleteChrAllInfoClick;
            speedButton1.Click += SpeedButton1Click;
            speedButton2.Click += SpeedButton2Click;
            button1.Click += Button1Click;

            FormCreate(null, EventArgs.Empty);
        }

        private void FormCreate(object sender, EventArgs e)
        {
            edit1.Text = "";
            edit2.Text = "";
        }

        private void Edit2KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)Keys.Enter)
            {
                e.Handled = true;
            }
        }

        private void EdUserIdKeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)Keys.Enter)
            {
                e.Handled = true;
            }
        }

        private void EdChrNameKeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)Keys.Enter)
            {
                BtnChrNameSearchClick(sender, e);
                e.Handled = true;
            }
        }

        private void BtnChrNameSearchClick(object sender, EventArgs e)
        {
            // 按角色名搜索
        }

        private void BtnSelAllClick(object sender, EventArgs e)
        {
            // 全选
        }

        private void BtnEraseChrClick(object sender, EventArgs e)
        {
            // 擦除角色
        }

        private void ChrGridClick(object sender, EventArgs e)
        {
            // 单击选中
        }

        private void ChrGridDblClick(object sender, EventArgs e)
        {
            // 双击查看记录
        }

        private void BtnDeleteChrClick(object sender, EventArgs e)
        {
            // 删除角色
        }

        private void BtnRevivalClick(object sender, EventArgs e)
        {
            // 恢复角色
        }

        private void BtnCreateChrClick(object sender, EventArgs e)
        {
            // 创建角色
        }

        private void BtnDeleteChrAllInfoClick(object sender, EventArgs e)
        {
            // 删除所有信息
        }

        private void SpeedButton1Click(object sender, EventArgs e)
        {
            // Professional FDB record tool
        }

        private void SpeedButton2Click(object sender, EventArgs e)
        {
            // Find by index number
        }

        private void Button1Click(object sender, EventArgs e)
        {
            // 관리자정보다시읽기 (관리자 정보 다시 읽기)
        }
    }
}
