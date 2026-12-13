using System.Drawing;
using System.Windows.Forms;

namespace RunGate
{
    /// <summary>
    /// WarningMsg.pas / WarningMsg.dfm 的 1:1 移植。
    /// DFM: BorderStyle=bsDialog ClientHeight=29 ClientWidth=388 FormStyle=fsStayOnTop
    /// </summary>
    public class TFrmWarning : Form
    {
        /// <summary>.dpr 中的全局变量 FrmWarning。</summary>
        public static TFrmWarning FrmWarning;

        private readonly Label Label1 = new Label();

        public TFrmWarning()
        {
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(388, 29);
            FormBorderStyle = FormBorderStyle.FixedDialog;   // bsDialog
            TopMost = true;                                  // fsStayOnTop
            StartPosition = FormStartPosition.Manual;
            Text = "FrmWarning";
            BackColor = SystemColors.Control;
            Font = new Font("MS Sans Serif", 8.25F, FontStyle.Regular, GraphicsUnit.Point);

            Label1.Dock = DockStyle.Fill;
            Label1.TextAlign = ContentAlignment.MiddleCenter;
            Label1.Font = new Font("MS Sans Serif", 14.25F, FontStyle.Regular, GraphicsUnit.Point);
            Label1.Text = "Client-SocketRead function is not work!";
            Controls.Add(Label1);

            FormClosing += (s, e) =>
            {
                e.Cancel = true;
                Hide();
            };
        }

        /// <summary>procedure TFrmWarning.Execute (msgtitle: string);</summary>
        public void Execute(string msgtitle)
        {
            Text = msgtitle;
            Show();
        }
    }
}
