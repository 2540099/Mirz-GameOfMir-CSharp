using System;
using System.Drawing;
using System.Windows.Forms;

namespace DBServer
{
    /// <summary>
    /// FrmInID.pas — TFrmInputID
    /// </summary>
    public class FrmInputID : Form
    {
        private TextBox edID;
        public string ID = "";

        public static bool Execute(out string id)
        {
            var dlg = App.FrmInputID; dlg.DialogResult = DialogResult.None;
            {
                dlg.edID.Text = "";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    id = dlg.edID.Text;
                    return true;
                }
                id = "";
                return false;
            }
        }

        public FrmInputID()
        {
            Text = "FrmInputID";
            Size = new Size(398, 133);

            Label lbl1 = new Label { Text = "Input ID", Left = 32, Top = 32, Width = 38, Height = 13 };
            edID = new TextBox { Left = 88, Top = 32, Width = 129, Height = 21 };
            Button btnOk = new Button { Text = "OK", Left = 288, Top = 16, Width = 75, Height = 25, DialogResult = DialogResult.OK };
            Button btnCancel = new Button { Text = "Cancel", Left = 288, Top = 56, Width = 75, Height = 25, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { lbl1, edID, btnOk, btnCancel });
        }
    }
}
