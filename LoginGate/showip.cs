using System;
using System.Drawing;
using System.Windows.Forms;

namespace LoginGate
{
    /// <summary>
    /// showip.pas — TFrmShowIp 1:1 直译
    /// 子窗体：显示 LackAddrs（各客户端发送队列积压情况）
    /// DFM: Caption 原始 Big5 已乱码，保留中性标题；Memo + BitBtn(Close)
    /// </summary>
    public class FrmShowIp : Form
    {
        public TextBox Memo;
        private Button BitBtn1;

        public FrmShowIp()
        {
            Text = "Lack Addrs";
            Font = new Font("MS Sans Serif", 8.25f);
            BackColor = SystemColors.Control;
            ClientSize = new Size(218, 208);
            StartPosition = FormStartPosition.CenterScreen;
            Location = new Point(291, 108);

            Memo = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Left = 8,
                Top = 8,
                Width = 193,
                Height = 129,
                BackColor = SystemColors.Window
            };

            BitBtn1 = new Button
            {
                Left = 64,
                Top = 146,
                Width = 75,
                Height = 25,
                Text = "Close",
                FlatStyle = FlatStyle.Standard
            };
            BitBtn1.Click += (s, e) => Close();

            Controls.Add(Memo);
            Controls.Add(BitBtn1);
        }
    }
}
