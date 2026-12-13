using System.Windows.Forms;

namespace Mir200.Forms
{
    // ======================================================================
    // 脚手架：M2Server.dpr 里的 6 个窗体。
    // 各单元移植时会把对应窗体替换为真实实现（BCmain 式逐控件还原 DFM）。
    // ======================================================================

    /// <summary>svMain.pas 的 TFrmMain（启动/关服见 Forms/TFrmMain.cs）。</summary>
    public partial class TFrmMain : Form { }

    /// <summary>LocalDB.pas 的 TFrmDB（市场/物价/升级清单的 DB 读写见 TFrmDB.Market.cs）。</summary>
    public partial class TFrmDB : Form { }

    /// <summary>IdSrvClient.pas 的 TFrmIDSoc。</summary>
    public class TFrmIDSoc : Form { }

    // TFrmServerValue 见 Forms/TFrmServerValue.cs（FSrvValue.pas）
    // TFrmConfirmDlg  见 Forms/TFrmConfirmDlg.cs（ConfirmDlg.pas）

    /// <summary>InterServerMsg.pas 的 TFrmSrvMsg。</summary>
    public class TFrmSrvMsg : Form { }

    /// <summary>InterMsgClient.pas 的 TFrmMsgClient。</summary>
    public class TFrmMsgClient : Form { }
}
