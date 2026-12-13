// =============================================================================
// 源文件: E:\台湾小火炬\GameOfMir\Source\Logsrv\FAccountView.pas  (cp950)
// 直译  : TFrmAccountView -> Logsrv.FrmAccountView
// 说明  : 账号查看窗体。EdFindID / EdFindIP 回车时在对应 ListBox 中定位匹配项。
// =============================================================================
using System;
using System.Drawing;
using System.Windows.Forms;

namespace Logsrv
{
    /// <summary>
    /// TFrmAccountView 1:1 直译。
    /// </summary>
    public class FrmAccountView : Form
    {
        private TextBox edFindID;
        private TextBox edFindIP;
        private ListBox listBox1;
        private ListBox listBox2;

        public FrmAccountView()
        {
            // 对齐 FAccountView.dfm：Width=410 Height=483
            Text = "Account View";
            Width = 410;
            Height = 483;
            StartPosition = FormStartPosition.CenterParent;

            listBox1 = new ListBox { Left = 8, Top = 8, Width = 193, Height = 393 };
            listBox2 = new ListBox { Left = 208, Top = 8, Width = 193, Height = 393 };
            edFindID = new TextBox { Left = 8, Top = 408, Width = 193 };
            edFindIP = new TextBox { Left = 208, Top = 408, Width = 185 };

            edFindID.KeyPress += EdFindIDKeyPress;
            edFindIP.KeyPress += EdFindIPKeyPress;

            Controls.AddRange(new Control[] { listBox1, listBox2, edFindID, edFindIP });
        }

        // ---- procedure EdFindIDKeyPress(Sender: TObject; var Key: Char) ----
        private void EdFindIDKeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)13)
            {
                e.Handled = true;   // Key := #0
                for (int i = 0; i <= listBox1.Items.Count - 1; i++)
                {
                    if (edFindID.Text == listBox1.Items[i]?.ToString())
                    {
                        listBox1.SelectedIndex = i;
                    }
                }
            }
        }

        // ---- procedure EdFindIPKeyPress(Sender: TObject; var Key: Char) ----
        private void EdFindIPKeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)13)
            {
                e.Handled = true;   // Key := #0
                for (int i = 0; i <= listBox2.Items.Count - 1; i++)
                {
                    if (edFindIP.Text == listBox2.Items[i]?.ToString())
                    {
                        listBox2.SelectedIndex = i;
                    }
                }
            }
        }
    }
}
