using System;
using System.Drawing;
using System.Windows.Forms;

namespace DBServer
{
    /// <summary>
    /// passwd.pas — TPasswordDlg
    /// </summary>
    public class PasswordDlg : Form
    {
        private TextBox edPassword;
        public static bool Execute()
        {
            var dlg = App.PasswordDlg; dlg.DialogResult = DialogResult.None;
            {
                return dlg.ShowDialog() == DialogResult.OK && dlg.edPassword.Text == "amir#05!";
            }
        }

        public PasswordDlg()
        {
            Text = "Password Dialog";
            ClientSize = new Size(233, 93);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;

            Label lbl1 = new Label { Text = "Enter password:", Left = 8, Top = 9, Width = 76, Height = 13 };
            edPassword = new TextBox { Left = 8, Top = 27, Width = 217, Height = 21, PasswordChar = '*' };
            Button btnOk = new Button { Text = "OK", Left = 70, Top = 59, Width = 75, Height = 25, DialogResult = DialogResult.OK };
            Button btnCancel = new Button { Text = "Cancel", Left = 150, Top = 59, Width = 75, Height = 25, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { lbl1, edPassword, btnOk, btnCancel });
            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }
    }
}
