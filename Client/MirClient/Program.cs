using System;
using System.IO;
using System.Threading;

namespace MirClient;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        try { Run(args); }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "startup_error.log"), ex.ToString());
        }
    }

    private static void Run(string[] args)
    {
        // ---------- 启动确认窗口（台湾 mir2.dpr @149/159：CreateForm(TFrmConfirmDlg) + ExecuteDlg）----------
        // 台湾流程本来就是「先弹窗，再 FrmMain.InitializeClient 加载素材」（@185），
        // 所以这里把 1.27 秒的 GDI 字形图集生成放到窗口存活期间（后台线程），
        // 窗口不会白屏假死，点「我同意」之后只剩几十毫秒的纹理上传。
        var dlg = new StartupDlg();
        dlg.Create();
        dlg.Show();

        GdiFontData fontData = null;
        var genThread = new Thread(() =>
        {
            try
            {
                // 台湾 Font.Size=9（≡ -12px 字符高）主字体，必须开窗期间算完。
                // 首次约 0.75s，之后走磁盘缓存（实测 76ms 量级）——缓存由 GdiFont.RasterizeCached 维护，
                // 与 Game1 用同一个目录（exe 同级 cache\），magic/字体名/字号不符会自动重建。
                var cacheDir = Path.Combine(AppContext.BaseDirectory, "cache");
                dlg.PostLog("正在加载中文字形图集（GDI 12px 宋体）…");
                var data = GdiFont.RasterizeCached(cacheDir, "宋体", GdiFont.CharHeight);
                dlg.PostLog($"字形 {data.Glyphs.Count} 个，图集 {data.AtlasW}x{data.AtlasH}，行高 {data.LineH}（{data.BuildMs}ms）");
                fontData = data;
                dlg.PostReady(data);
            }
            catch (Exception ex)
            {
                dlg.PostLog("字形生成失败：" + ex.Message);
                dlg.PostReady(null);
            }
        })
        { IsBackground = true, Name = "font-rasterize" };
        genThread.Start();

        dlg.RunMessageLoop();

        if (!dlg.Agreed) return;   // 点「我不同意」或关窗口 → 直接退出（台湾 TerminateNow := TRUE）

        // ---------- 应用启动窗选定的分辨率 ----------
        // 必须在 new Game1() 之前：PreferredBackBufferWidth/Height 与 _sceneRT/_fog 等
        // 都在构造函数/Initialize 里按 ScreenW/ScreenH 分配，之后再改就来不及了。
        Game1.SetResolution(dlg.ChosenW, dlg.ChosenH);

        // ---------- 主游戏 ----------
        // 8pt（Font.Size=8）图集不在这里生成：11px 宋体走 outline 合成，实测 5.8s（12px 仅 0.75s），
        // 放进启动窗口会把「我同意」等到 6 秒以上 → 改为 Game1 里后台线程生成、就绪后上传。
        using var game = new Game1(fontData);
        game.Run();
    }
}
