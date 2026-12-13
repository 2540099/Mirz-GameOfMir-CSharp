using System;
using System.Drawing;
using System.Windows.Forms;

namespace DBServer
{
    /// <summary>
    /// CreateId.pas — TFrmCreateId
    /// </summary>
    public class FrmCreateId : Form
    {
        private TextBox edId, edPasswd;
        public string Title = "";
        public string UserId = "", Passwd = "";

        public static bool Execute(string title, out string userId, out string passwd)
        {
            var dlg = App.FrmCreateId; dlg.DialogResult = DialogResult.None;
            {
                dlg.Text = title;
                dlg.edId.Text = "";
                dlg.edPasswd.Text = "";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    userId = dlg.edId.Text.Trim();
                    passwd = dlg.edPasswd.Text.Trim();
                    return true;
                }
                userId = passwd = "";
                return false;
            }
        }

        public FrmCreateId()
        {
            Text = "";
            Size = new Size(317, 172);

            Label lbl1 = new Label { Text = "ID", Left = 64, Top = 28, Width = 12, Height = 13 };
            edId = new TextBox { Left = 120, Top = 24, Width = 121, Height = 21 };
            Label lbl2 = new Label { Text = "Password", Left = 43, Top = 52, Width = 64, Height = 13 };
            edPasswd = new TextBox { Left = 120, Top = 48, Width = 121, Height = 21 };
            Button btnOk = new Button { Text = "OK", Left = 48, Top = 96, Width = 75, Height = 25, DialogResult = DialogResult.OK };
            Button btnCancel = new Button { Text = "Cancel", Left = 192, Top = 96, Width = 75, Height = 25, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { lbl1, edId, lbl2, edPasswd, btnOk, btnCancel });
        }
    }
}
