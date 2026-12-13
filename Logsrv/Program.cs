using System;
using System.Windows.Forms;

namespace Logsrv
{
    static class Program
    {
        // 对齐 LoginSrv.dpr 的 Application.CreateForm：Delphi 在 Application.Run 之前
        // 就创建了全部 7 个窗体，其中 TFrmMasSoc.FormCreate 立刻监听 5600。
        // C# 版原先只 new 了 LMain，导致 LMain.FrmMasSoc 恒为 null，于是
        // MasSock.ConnectionReadyOk 恒为 false，InitServer 的 while(true) 死循环，
        // 界面永远停在 "2) Waiting Server Connections.."，ExecTimer 不启用，
        // 5500 虽在监听却永远不处理登录请求（表现为「服务打不开/连不上」）。
        static FrmGateSetting _gateSetting;
        static FrmUserInfoEdit _userInfoEdit;
        static FrmMonSoc _monSoc;

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 顺序严格对齐 dpr：FrmMain → FrmGateSetting → FrmMasSoc → FrmFindUserId
            // → FrmUserInfoEdit → FrmMonSoc → FrmAccountView
            var main = new LMain();

            _gateSetting = new FrmGateSetting();
            LMain.FrmGateSetting = _gateSetting;

            var masSoc = new FrmMasSoc();          // 构造内调 FormCreate → 监听 5600
            LMain.FrmMasSoc = masSoc;

            LMain.FrmFindUserId = new FrmFindUserId();
            _userInfoEdit = new FrmUserInfoEdit();
            _monSoc = new FrmMonSoc();
            LMain.FrmAccountView = new FrmAccountView();

            Application.Run(main);
        }
    }
}
