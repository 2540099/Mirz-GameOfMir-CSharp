using System;
using System.Drawing;
using System.Windows.Forms;

namespace DBServer
{
    /// <summary>
    /// qrfilename.pas — TFrmQueryFileName
    /// </summary>
    public class FrmQueryFileName : Form
    {
        private TextBox edFileName;
        public string FileName = "";

        public static bool Execute(out string fileName)
        {
            var dlg = App.FrmQueryFileName; dlg.DialogResult = DialogResult.None;
            {
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    fileName = dlg.edFileName.Text;
                    return true;
                }
                fileName = "";
                return false;
            }
        }

        public FrmQueryFileName()
        {
            Text = "";
            Size = new Size(365, 126);
            StartPosition = FormStartPosition.CenterParent;

            Label lbl1 = new Label { Text = "File :", Left = 8, Top = 20, Width = 22, Height = 13 };
            edFileName = new TextBox { Left = 40, Top = 16, Width = 305, Height = 21 };
            Button btnOk = new Button { Text = "OK", Left = 64, Top = 56, Width = 75, Height = 25, DialogResult = DialogResult.OK };
            Button btnCancel = new Button { Text = "Cancel", Left = 216, Top = 56, Width = 75, Height = 25, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { lbl1, edFileName, btnOk, btnCancel });
        }
    }
}
