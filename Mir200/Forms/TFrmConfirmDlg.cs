using System;
using System.Drawing;
using System.Windows.Forms;
using Mir200.Compat;

namespace Mir200.Forms
{
    /// <summary>
    /// ConfirmDlg.pas：TFrmConfirmDlg（ConfirmDlg.dfm 1:1）。
    /// 用于把一段多行文本展示给管理员，必须点「Yes, I agree」才算确认。
    /// </summary>
    public class TFrmConfirmDlg : Form
    {
        public Panel Panel1;
        public Memo1Like Memo1;
        public Button Button1, Button2;

        /// <summary>TMemo 的替代（DFM 里是 TMemo，这里直接用 TextBox 多行只读）。</summary>
        public class Memo1Like : TextBox
        {
            public Memo1Like()
            {
                Multiline = true;
                ReadOnly = true;
                ScrollBars = ScrollBars.Vertical;
                WordWrap = true;
            }

            /// <summary>对应 Memo1.Lines.Assign(strlist)。</summary>
            public void AssignLines(TStringList list)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append("\r\n");
                    sb.Append(list[i]);
                }
                Text = sb.ToString();
            }
        }

        public TFrmConfirmDlg()
        {
            Text = "Legend of mir 2";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(423, 286);
            Font = new Font("MS Sans Serif", 8.25f);

            Panel1 = new Panel
            {
                Left = 0, Top = 252, Width = 423, Height = 34,
                Dock = DockStyle.Bottom,
            };
            Controls.Add(Panel1);

            Button1 = new Button
            {
                Text = "Yes, I agree",
                Left = 88, Top = 6, Width = 113, Height = 25,
                DialogResult = DialogResult.Yes,
            };
            Panel1.Controls.Add(Button1);
            AcceptButton = Button1;

            Button2 = new Button
            {
                Text = "No",
                Left = 256, Top = 6, Width = 75, Height = 25,
                DialogResult = DialogResult.No,
            };
            Panel1.Controls.Add(Button2);
            CancelButton = Button2;

            Memo1 = new Memo1Like
            {
                Left = 0, Top = 0, Width = 423, Height = 252,
                Dock = DockStyle.Fill,
            };
            Controls.Add(Memo1);
            Memo1.BringToFront();
            Panel1.BringToFront();
        }

        /// <summary>function TFrmConfirmDlg.ExecuteDlg（strlist）：mrYes 才算 TRUE。</summary>
        public bool ExecuteDlg(TStringList strlist)
        {
            Memo1.AssignLines(strlist);
            return ShowDialog() == DialogResult.Yes;
        }
    }
}
