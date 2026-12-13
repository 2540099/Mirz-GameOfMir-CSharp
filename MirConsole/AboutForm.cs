using System.Windows.Forms;
using System.Drawing;

namespace MirConsole;

public class AboutForm : Form
{
    public AboutForm()
    {
        Text = "关于 / 更新说明";
        ClientSize = new Size(500, 400);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Font = new Font("Segoe UI", 9f);

        TextBox txt = new TextBox();
        txt.Multiline = true;
        txt.ReadOnly = true;
        txt.ScrollBars = ScrollBars.Vertical;
        txt.Dock = DockStyle.Fill;
        txt.Font = new Font("Consolas", 9f);
        txt.Text = "传奇服务端控制台 MirConsole v1.0\r\n\r\n" +
            "【功能列表】\r\n" +
            "✓ 一键启动 / 一键关闭七个服务端进程\r\n" +
            "✓ 窗口嵌入 MDI 界面\r\n" +
            "✓ 平铺 / 层叠 / 全部最小化\r\n" +
            "✓ 七个进程单独配置 EXE 路径\r\n" +
            "✓ 游戏名 / 登录端口 / 网关端口 / 内外网IP 配置\r\n" +
            "✓ 配置自动保存到 config.ini\r\n" +
            "✓ 进程状态指示灯（绿=运行中，灰=已停止）\r\n" +
            "✓ 崩溃自动重启\r\n" +
            "✓ 定时自动重启（设置时间如 05:00）\r\n" +
            "✓ 关闭前确认（三选一）\r\n\r\n" +
            "【七个进程】\r\n" +
            "1. DBServer        - 数据库服务\r\n" +
            "2. LoginSrv        - 登录服务\r\n" +
            "3. M2Server        - 游戏主引擎\r\n" +
            "4. SelGate         - 角色网关\r\n" +
            "5. LoginGate       - 登录网关\r\n" +
            "6. RunGate         - 游戏网关\r\n" +
            "7. LogDataServer   - 日志服务\r\n\r\n" +
            "【使用说明】\r\n" +
            "1. 点【设置】配置每个程序的完整路径\r\n" +
            "2. 点【一键启动】自动启动并嵌入所有窗口\r\n" +
            "3. 点【平铺窗口】自动排列 7 个窗口\r\n" +
            "4. 不需要时点【一键关闭】全部关闭\r\n" +
            "5. 定时重启留空则不启用\r\n\r\n" +
            "【技术说明】\r\n" +
            "- .NET 9 WinForms\r\n" +
            "- MDI 多文档界面嵌入外部进程窗口\r\n" +
            "- SetParent + EnumWindows 实现窗口抓取\r\n";

        Button btnOK = new Button();
        btnOK.Text = "确定";
        btnOK.Dock = DockStyle.Bottom;
        btnOK.Height = 30;
        btnOK.DialogResult = DialogResult.OK;

        Controls.Add(txt);
        Controls.Add(btnOK);
    }
}
