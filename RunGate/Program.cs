using System;
using System.Windows.Forms;
using RunGate.Sockets;

namespace RunGate
{
    /// <summary>
    /// RunGate.dpr 的 1:1 移植。
    ///
    /// DelFly 原文：
    ///   Application.Initialize;
    ///   Application.CreateForm(TFrmMain, FrmMain);
    ///   Application.CreateForm(TFrmShowIp, FrmShowIp);
    ///   Application.CreateForm(TFrmWarning, FrmWarning);
    ///   Application.Run;
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // 原始程序使用 ScktComp（WSAAsyncSelect），这里直接 P/Invoke winsock，
            // 因此需要显式初始化 Winsock。
            WinSock.Startup();

            // 对应 .dpr 中三个 CreateForm，顺序保持一致。
            TFrmMain.FrmMain = new TFrmMain();
            TFrmShowIp.FrmShowIp = new TFrmShowIp();
            TFrmWarning.FrmWarning = new TFrmWarning();

            // 注意：不调用 Application.EnableVisualStyles()。
            // Delphi 7 程序是经典（非视觉样式）窗口，这样外观才与原件一致。
            Application.Run(TFrmMain.FrmMain);

            WinSock.Cleanup();
        }
    }
}
