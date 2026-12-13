using System;
using System.Drawing;
using System.Windows.Forms;

namespace DBServer
{
    /// <summary>
    /// AddrEdit.pas — TFrmEditAddr 服务器地址编辑窗体
    /// 布局对齐 AddrEdit.dfm
    /// </summary>
    public class FrmEditAddr : Form
    {
        private DataGridView addrGrid;
        private NumericUpDown erRowCount;
        private Button btnApplyRow;
        private Button btnApplyAndClose;

        public static void Execute()
        {
            var dlg = App.FrmEditAddr; dlg.DialogResult = DialogResult.None;
            {
                dlg.ShowDialog();
            }
        }

        public FrmEditAddr()
        {
            // Form: Width=636 Height=303 Caption='Edit Connection Address'
            Text = "Edit Connection Address";
            Width = 636;
            Height = 303;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            BackColor = SystemColors.Control;

            // Panel1: TPanel alBottom Height=41 BevelOuter=bvNone Caption=' '
            Panel panel1 = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 41,
                BorderStyle = BorderStyle.None,
                BackColor = SystemColors.Control,
            };

            // Label1: Left=8 Top=12 Caption='Row'
            Label label1 = new Label
            {
                Left = 8,
                Top = 12,
                Text = "Row",
                AutoSize = false,
                Width = 22,
                Height = 13,
            };

            // ERowCount: TSpinEdit Left=40 Top=8 Width=73 Height=22
            erRowCount = new NumericUpDown
            {
                Left = 40,
                Top = 8,
                Width = 73,
                Height = 22,
                Minimum = 0,
                Maximum = 0,
                Value = 0,
            };

            // BtnApplyRow: TSpeedButton Left=120 Top=8 Width=57 Height=22 Caption='Row Apply'
            btnApplyRow = new Button
            {
                Left = 120,
                Top = 8,
                Width = 57,
                Height = 22,
                Text = "Row Apply",
            };

            // BtnApplyAndClose: TButton Left=480 Top=8 Width=113 Height=25 Caption='Apply and Close'
            btnApplyAndClose = new Button
            {
                Left = 480,
                Top = 8,
                Width = 113,
                Height = 25,
                Text = "Apply and Close",
            };

            panel1.Controls.Add(label1);
            panel1.Controls.Add(erRowCount);
            panel1.Controls.Add(btnApplyRow);
            panel1.Controls.Add(btnApplyAndClose);

            // AddrGrid: TStringGrid alClient ColCount=7 RowCount=9 ColWidths=(106,100,55,98,46,100,64)
            addrGrid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                ColumnCount = 7,
                RowCount = 9,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
            };

            int[] colWidths = { 106, 100, 55, 98, 46, 100, 64 };
            string[] colHeaders = { "LocalAddr", "PublicAddr1", "Port1", "PublicAddr2", "Port2", "PublicAddr3", "Port3" };
            for (int i = 0; i < 7; i++)
            {
                addrGrid.Columns[i].Width = colWidths[i];
                addrGrid.Columns[i].HeaderText = colHeaders[i];
            }

            // 添加顺序：先 Fill 再 Bottom，WinForms Dock 倒序堆叠
            Controls.Add(addrGrid);
            Controls.Add(panel1);
        }
    }
}
