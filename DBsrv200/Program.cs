using System;
using System.Text;
using System.Windows.Forms;

namespace DBServer
{
    /// <summary>
    /// 窗体全局实例表 —— 对齐台湾 DBServer.dpr:34-51 的 Application.CreateForm 序列。
    /// 台湾在启动时一次性创建 18 个窗体并全程复用，不再二次 new。
    /// </summary>
    public static class App
    {
        public static FrmDBSrv FrmDBSrv;
        public static FrmFDBExplore FrmFDBExplore;
        public static FrmFDBViewer FrmFDBViewer;
        public static FrmNewChr FrmNewChr;
        public static FrmQueryFileName FrmQueryFileName;
        public static PasswordDlg PasswordDlg;
        public static FrmCopyRcd FrmCopyRcd;
        public static FrmIDHum FrmIDHum;
        public static FrmCreateId FrmCreateId;
        public static FrmCreateChr FrmCreateChr;
        public static FrmSysMemo FrmSysMemo;
        public static FrmFeeUtil FrmFeeUtil;
        public static FrmAccountForm FrmAccountForm;
        public static FrmAccServer FrmAccServer;
        public static FrmUserSoc FrmUserSoc;
        public static FrmIDSoc FrmIDSoc;
        public static FrmEditAddr FrmEditAddr;
        public static FrmInputID FrmInputID;

        public static void CreateForms()
        {
            // 顺序严格按 DBServer.dpr:34-51
            FrmDBSrv = new FrmDBSrv();
            FrmFDBExplore = new FrmFDBExplore(FrmDBSrv);
            FrmFDBViewer = new FrmFDBViewer();
            FrmNewChr = new FrmNewChr();
            FrmQueryFileName = new FrmQueryFileName();
            PasswordDlg = new PasswordDlg();
            FrmCopyRcd = new FrmCopyRcd();
            FrmIDHum = new FrmIDHum();
            FrmCreateId = new FrmCreateId();
            FrmCreateChr = new FrmCreateChr();
            FrmSysMemo = new FrmSysMemo();
            FrmFeeUtil = new FrmFeeUtil(FrmDBSrv);
            FrmAccountForm = new FrmAccountForm();
            FrmAccServer = new FrmAccServer();
            FrmUserSoc = new FrmUserSoc(FrmDBSrv);
            FrmIDSoc = new FrmIDSoc();
            FrmEditAddr = new FrmEditAddr();
            FrmInputID = new FrmInputID();
        }
    }

    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            // 注册 GBK(936) 编码提供程序：仅用于日志显示边界把 Latin1 映射串还原成中文
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            ApplicationConfiguration.Initialize();
            App.CreateForms();
            Application.Run(App.FrmDBSrv);
        }
    }
}
