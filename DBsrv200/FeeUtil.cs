using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using DBServer.Common;

namespace DBServer
{
    /// <summary>
    /// FeeUtil.pas — TFrmFeeUtil 点卡管理窗体 1:1 直译
    /// 大部分核心逻辑在 Delphi 原版中被 (* ... *) 注释掉
    /// </summary>
    public class FrmFeeUtil : Form
    {
        private Panel panel1;
        private DataGridView fGrid;
        private TextBox edFindID;
        private Label label1;
        private Label label2;
        private TextBox edFindPC;
        private OpenFileDialog openDialog1;
        private Label label3;
        private Button btnConvert;
        private Button btnFindId;
        private Button btnFindIdAll;
        private Button btnFindGroup;
        private Button btnFindPCAll;
        private Button btnAddRcd;
        private Button btnDelRcd;
        private Button btnChangeRcd;
        private Button btnBack;
        private Label lbPlus;

        public TFileFeeDB FFeeDB;
        public FrmDBSrv MainForm;

        public FrmFeeUtil(FrmDBSrv mainForm)
        {
            MainForm = mainForm;
            FFeeDB = mainForm.FFeeDB;

            // --- TForm: 764 x 496, poScreenCenter ---
            Text = "계정 보기";
            Width = 764;
            Height = 496;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = SystemColors.Control;
            KeyPreview = true;

            // Dock=Fill 先加, Dock=Top 后加 (WinForms docking 顺序)
            fGrid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                ReadOnly = true,
                RowHeadersVisible = false
            };
            Controls.Add(fGrid);

            // --- Panel1: alTop, Height=63, BevelOuter=bvNone, Caption=' ' ---
            panel1 = new Panel { Dock = DockStyle.Top, Height = 63, BorderStyle = BorderStyle.None, Text = " " };

            label1 = new Label { Text = "아이디 / IP 찾기", Left = 4, Top = 36, Width = 95, Height = 13 };
            label2 = new Label { Text = "PC 방 찾기", Left = 8, Top = 8, Width = 65, Height = 13 };
            label3 = new Label { Text = " ", Left = 678, Top = 8, Width = 4, Height = 13 };

            btnConvert = new Button { Text = "데이타 변환", Left = 624, Top = 36, Width = 89, Height = 17 };
            btnFindId = new Button { Text = "찾기", Left = 244, Top = 32, Width = 33, Height = 22 };
            btnFindIdAll = new Button { Text = "다찾기(F6)", Left = 280, Top = 32, Width = 69, Height = 22 };
            btnFindGroup = new Button { Text = "찾기", Left = 244, Top = 4, Width = 33, Height = 22 };
            btnFindPCAll = new Button { Text = "다찾기(F5)", Left = 280, Top = 4, Width = 69, Height = 22 };
            btnAddRcd = new Button { Text = "추가(Ins)", Left = 432, Top = 4, Width = 64, Height = 21 };
            btnDelRcd = new Button { Text = "삭제(C+Del)", Left = 500, Top = 4, Width = 80, Height = 21 };
            btnChangeRcd = new Button { Text = "변경(C+Ent)", Left = 584, Top = 4, Width = 81, Height = 21 };
            btnBack = new Button { Text = "뒤로(F4)", Left = 352, Top = 4, Width = 57, Height = 22 };

            lbPlus = new Label { Text = "0", Left = 504, Top = 40, Width = 8, Height = 16, Font = new Font("굴림", 12f) };

            edFindID = new TextBox { Left = 104, Top = 32, Width = 133, Height = 21 };
            edFindPC = new TextBox { Left = 80, Top = 4, Width = 157, Height = 21 };

            panel1.Controls.Add(label1);
            panel1.Controls.Add(label2);
            panel1.Controls.Add(label3);
            panel1.Controls.Add(btnConvert);
            panel1.Controls.Add(btnFindId);
            panel1.Controls.Add(btnFindIdAll);
            panel1.Controls.Add(btnFindGroup);
            panel1.Controls.Add(btnFindPCAll);
            panel1.Controls.Add(btnAddRcd);
            panel1.Controls.Add(btnDelRcd);
            panel1.Controls.Add(btnChangeRcd);
            panel1.Controls.Add(btnBack);
            panel1.Controls.Add(lbPlus);
            panel1.Controls.Add(edFindID);
            panel1.Controls.Add(edFindPC);

            Controls.Add(panel1);

            openDialog1 = new OpenFileDialog();

            FormCreate(null, EventArgs.Empty);
        }

        private void FormCreate(object sender, EventArgs e)
        {
            fGrid.Columns.Add("col0", "#");
            fGrid.Columns.Add("col1", "ID / IP");
            fGrid.Columns.Add("col2", "PC cafe / chr. name");
            fGrid.Columns.Add("col3", "Representative");
            fGrid.Columns.Add("col4", "FeeSelection");
            fGrid.Columns.Add("col5", "Duplication");
            fGrid.Columns.Add("col6", "RegistrationDate");
            fGrid.Columns.Add("col7", "Quantity");
            fGrid.Columns.Add("col8", "ExpiryDate");
            fGrid.Columns.Add("col9", "Memo");

            // DFM ColWidths = (12, 107, 161, 51, 55, 34, 63, 37, 64, 138)
            int[] widths = { 12, 107, 161, 51, 55, 34, 63, 37, 64, 138 };
            for (int i = 0; i < widths.Length && i < fGrid.Columns.Count; i++)
                fGrid.Columns[i].Width = widths[i];
        }

        // ======================================================================
        // GetFeeInfo — 检查点卡信息
        // Delphi 原版中此函数大部分被 (* ... *) 注释掉
        // ======================================================================
        public bool GetFeeInfo(string uid, string uip, out DateTime remdate, out int dupcount, out bool isIPad, out bool specific)
        {
            remdate = DateTime.Now;
            dupcount = 0;
            isIPad = false;
            specific = false;
            // 原版被注释，简化实现
            return false;
        }
    }
}
