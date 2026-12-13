using System;
using System.Drawing;
using System.Windows.Forms;

namespace DBServer
{
    /// <summary>
    /// CreateChr.pas — TFrmCreateChr
    /// </summary>
    public class FrmCreateChr : Form
    {
        private TextBox edUserId, edChrName;
        public string UserId = "", ChrName = "";

        public static bool Execute(ref string userId, ref string chrName)
        {
            var dlg = App.FrmCreateChr; dlg.DialogResult = DialogResult.None;
            {
                dlg.edUserId.Text = userId;
                dlg.edChrName.Text = chrName;
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    userId = dlg.edUserId.Text.Trim();
                    chrName = dlg.edChrName.Text.Trim();
                    return true;
                }
                return false;
            }
        }

        public FrmCreateChr()
        {
            Text = "";
            Size = new Size(292, 187);

            Label lbl1 = new Label { Text = "ID", Left = 48, Top = 28, Width = 12, Height = 13 };
            edUserId = new TextBox { Left = 104, Top = 24, Width = 121, Height = 21 };
            Label lbl2 = new Label { Text = "Char Name", Left = 28, Top = 60, Width = 70, Height = 13 };
            edChrName = new TextBox { Left = 104, Top = 56, Width = 121, Height = 21 };
            Button btnOk = new Button { Text = "OK", Left = 32, Top = 112, Width = 75, Height = 25, DialogResult = DialogResult.OK };
            Button btnCancel = new Button { Text = "Cancel", Left = 176, Top = 112, Width = 75, Height = 25, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { lbl1, edUserId, lbl2, edChrName, btnOk, btnCancel });
        }
    }
}
