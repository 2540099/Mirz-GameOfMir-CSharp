using System;
using System.Drawing;
using System.Windows.Forms;

namespace DBServer
{
    /// <summary>
    /// FSMemo.pas — TFrmSysMemo
    /// </summary>
    public class FrmSysMemo : Form
    {
        private TextBox edMemo;
        public string UName = "";
        public string MemoStr = "";

        public static bool Execute(string uname, out string memo)
        {
            var dlg = App.FrmSysMemo; dlg.DialogResult = DialogResult.None;
            {
                dlg.UName = uname;
                dlg.Text = uname + " : memo";
                dlg.edMemo.Text = "";
                dlg.ShowDialog();
                memo = dlg.edMemo.Text;
                return true;
            }
        }

        public FrmSysMemo()
        {
            Text = "Sysop Memo";
            Size = new Size(284, 173);

            Label lbl1 = new Label { Text = "Memo", Left = 32, Top = 24, Width = 38, Height = 13 };
            edMemo = new TextBox { Text = "EdMemo", Left = 32, Top = 48, Width = 209, Height = 21 };
            Button btnOk = new Button { Text = "OK", Left = 160, Top = 96, Width = 75, Height = 25, DialogResult = DialogResult.OK };
            Controls.AddRange(new Control[] { lbl1, edMemo, btnOk });
        }
    }
}
