using System;
using System.Drawing;
using System.Windows.Forms;

namespace DBServer
{
    /// <summary>
    /// GameTool.pas — TForm1 窗体
    /// 布局对齐 GameTool.dfm (HANGEUL_CHARSET / 굴림)
    /// </summary>
    public class FrmGameTool : Form
    {
        private Label label1;
        private TextBox edit1;
        private Label label2;
        private TextBox edit2;
        private Button speedButton1;
        private Button speedButton2;
        private DataGridView stringGrid1;
        private DataGridView stringGrid2;

        public FrmGameTool()
        {
            // Form: Width=615 Height=309 Caption='Form1' Font=굴림 -13 HANGEUL_CHARSET
            Text = "Form1";
            Width = 615;
            Height = 309;
            BackColor = SystemColors.Control;
            try
            {
                Font = new Font("굴림", 9f);
            }
            catch
            {
                Font = new Font("SystemDefault", 9f);
            }

            // Label1: Left=20 Top=12 Caption='아이디'
            label1 = new Label
            {
                Left = 20,
                Top = 12,
                Text = "아이디",
                AutoSize = false,
                Width = 39,
                Height = 13,
            };

            // Edit1: Left=64 Top=8 Width=101 Height=21
            edit1 = new TextBox
            {
                Left = 64,
                Top = 8,
                Width = 101,
                Height = 21,
            };

            // SpeedButton1: Left=168 Top=8 Width=41 Height=22 Caption='찾기'
            speedButton1 = new Button
            {
                Left = 168,
                Top = 8,
                Width = 41,
                Height = 22,
                Text = "찾기",
            };

            // Label2: Left=228 Top=12 Caption='캐릭이름'
            label2 = new Label
            {
                Left = 228,
                Top = 12,
                Text = "캐릭이름",
                AutoSize = false,
                Width = 52,
                Height = 13,
            };

            // Edit2: Left=284 Top=8 Width=101 Height=21
            edit2 = new TextBox
            {
                Left = 284,
                Top = 8,
                Width = 101,
                Height = 21,
            };

            // SpeedButton2: Left=388 Top=8 Width=41 Height=22 Caption='찾기'
            speedButton2 = new Button
            {
                Left = 388,
                Top = 8,
                Width = 41,
                Height = 22,
                Text = "찾기",
            };

            // StringGrid1: Left=8 Top=36 Width=589 Height=61 ColCount=7 RowCount=2
            // ColWidths=(72,66,74,81,64,64,125)
            stringGrid1 = new DataGridView
            {
                Left = 8,
                Top = 36,
                Width = 589,
                Height = 61,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                ColumnCount = 7,
                RowCount = 2,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
            };
            int[] w1 = { 72, 66, 74, 81, 64, 64, 125 };
            for (int i = 0; i < 7; i++)
            {
                stringGrid1.Columns[i].Width = w1[i];
            }

            // StringGrid2: Left=8 Top=100 Width=589 Height=89 RowCount=2
            // ColWidths=(72,66,74,209,64) → ColCount=5
            stringGrid2 = new DataGridView
            {
                Left = 8,
                Top = 100,
                Width = 589,
                Height = 89,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                ColumnCount = 5,
                RowCount = 2,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
            };
            int[] w2 = { 72, 66, 74, 209, 64 };
            for (int i = 0; i < 5; i++)
            {
                stringGrid2.Columns[i].Width = w2[i];
            }

            Controls.Add(label1);
            Controls.Add(edit1);
            Controls.Add(speedButton1);
            Controls.Add(label2);
            Controls.Add(edit2);
            Controls.Add(speedButton2);
            Controls.Add(stringGrid1);
            Controls.Add(stringGrid2);
        }
    }
}
