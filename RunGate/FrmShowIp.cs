using System.Drawing;
using System.Windows.Forms;
using RunGate.Controls;

namespace RunGate
{
    /// <summary>
    /// showip.pas / showip.dfm 的 1:1 移植（无代码逻辑，只有一个 Memo 和一个关闭按钮）。
    /// DFM: Width=218 Height=208 Position=poDesktopCenter Caption='랙있는 IP 리스트'
    /// </summary>
    public class TFrmShowIp : Form
    {
        /// <summary>.dpr 中的全局变量 FrmShowIp。</summary>
        public static TFrmShowIp FrmShowIp;

        public readonly TMemo Memo = new TMemo();

        public TFrmShowIp()
        {
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(210, 181);
            StartPosition = FormStartPosition.CenterScreen;   // poDesktopCenter
            Text = "랙있는 IP 리스트";
            BackColor = SystemColors.Control;
            Font = new Font("MS Sans Serif", 8.25F, FontStyle.Regular, GraphicsUnit.Point);

            Memo.ScrollBars = ScrollBars.Vertical;
            Memo.Location = new Point(8, 8);
            Memo.Size = new Size(193, 129);

            var BitBtn1 = new Button();
            BitBtn1.Location = new Point(64, 146);
            BitBtn1.Size = new Size(75, 25);
            BitBtn1.Text = "Close";
            BitBtn1.Click += (s, e) => Close();

            Controls.Add(Memo);
            Controls.Add(BitBtn1);

            // TForm.Close（非主窗体，Action=caHide）=> 隐藏而不是销毁
            FormClosing += (s, e) =>
            {
                e.Cancel = true;
                Hide();
            };
        }
    }
}
