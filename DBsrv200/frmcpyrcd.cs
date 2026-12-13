using System;
using System.Drawing;
using System.Windows.Forms;

namespace DBServer
{
    /// <summary>
    /// frmcpyrcd.pas — TFrmCopyRcd
    /// </summary>
    public class FrmCopyRcd : Form
    {
        private TextBox edit1, edit2, edWithID;
        public string SrcName = "", TargName = "", WithID = "";

        public static bool Execute(out string src, out string targ, out string withID)
        {
            var dlg = App.FrmCopyRcd; dlg.DialogResult = DialogResult.None;
            {
                dlg.edit1.Text = "";
                dlg.edit2.Text = "";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    src = dlg.edit1.Text;
                    targ = dlg.edit2.Text;
                    withID = dlg.edWithID.Text;
                    return true;
                }
                src = targ = withID = "";
                return false;
            }
        }

        public FrmCopyRcd()
        {
            Text = "FrmCopyRcd";
            Size = new Size(295, 209);

            Label lbl1 = new Label { Text = "Source Rcd", Left = 24, Top = 24, Width = 57, Height = 13 };
            edit1 = new TextBox { Left = 96, Top = 24, Width = 121, Height = 21 };
            Label lbl2 = new Label { Text = "Target Rcd", Left = 24, Top = 48, Width = 54, Height = 13 };
            edit2 = new TextBox { Left = 96, Top = 48, Width = 121, Height = 21 };
            Label lbl3 = new Label { Text = "User ID", Left = 24, Top = 72, Width = 36, Height = 13 };
            edWithID = new TextBox { Left = 96, Top = 72, Width = 121, Height = 21 };
            Button btnOk = new Button { Text = "OK", Left = 48, Top = 128, Width = 75, Height = 25, DialogResult = DialogResult.OK };
            Button btnCancel = new Button { Text = "Cancel", Left = 168, Top = 128, Width = 75, Height = 25, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { lbl1, edit1, lbl2, edit2, lbl3, edWithID, btnOk, btnCancel });
        }
    }
}
