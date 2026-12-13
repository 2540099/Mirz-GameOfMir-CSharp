using System;
using System.Drawing;
using System.Windows.Forms;

namespace DBServer
{
    /// <summary>
    /// newchr.pas — TFrmNewChr
    /// </summary>
    public class FrmNewChr : Form
    {
        private TextBox edName;
        public string NewName = "";

        public static bool NewChar(out string newname)
        {
            var dlg = App.FrmNewChr; dlg.DialogResult = DialogResult.None;
            {
                dlg.edName.Text = "";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    newname = dlg.edName.Text;
                    return newname != "";
                }
                newname = "";
                return false;
            }
        }

        public FrmNewChr()
        {
            Text = "FrmNewChr";
            Size = new Size(288, 145);

            edName = new TextBox { Left = 24, Top = 32, Width = 129, Height = 21 };
            Button btnOk = new Button { Text = "Ok", Left = 176, Top = 32, Width = 75, Height = 25, DialogResult = DialogResult.OK };
            Controls.AddRange(new Control[] { edName, btnOk });
        }
    }
}
