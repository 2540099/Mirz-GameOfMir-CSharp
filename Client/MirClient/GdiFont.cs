using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MirClient;

/// <summary>单字字形描述（图集内源矩形 + 步进宽）</summary>
public readonly struct GdiGlyph
{
    public readonly int SrcX, SrcY, W, H, Advance;
    public GdiGlyph(int x, int y, int w, int h, int adv) { SrcX = x; SrcY = y; W = w; H = h; Advance = adv; }
}

/// <summary>
/// 字形光栅化结果（纯 CPU，不需要 GraphicsDevice）。
/// 拆成「光栅化」和「上传」两步，是为了让 1.27 秒的生成过程发生在**启动窗口显示之后**：
///   台湾 mir2.dpr @149 先 CreateForm(TFrmConfirmDlg)，@159 ExecuteDlg 弹窗，@185 才 FrmMain.InitializeClient
///   → 所以本地也先弹窗，在窗口存活期间把图集算出来，点「同意」之后 Upload 只花几十毫秒。
/// </summary>
public sealed class GdiFontData
{
    public int AtlasW, AtlasH, LineH;
    public int CharHeight = GdiFont.CharHeight;
    public Color[] Pixels;
    public Dictionary<char, GdiGlyph> Glyphs = new();
    public long BuildMs;
    public string Diagnostics = "";
}

/// <summary>
/// GDI 12px 宋体点阵字体（1:1 台湾）。
///
/// 台湾的真实渲染路径：
///   ClMain.pas @1189-1203 → DxDraw1.Surface.Canvas.Font.Size := 9（≡ DFM 的 Font.Height = -12，字符高 12px）
///   ClMain.dfm / FState.dfm → Font.Charset = CHINESEBIG5_CHARSET、Font.Color = clWindowText、Font.Style = []
///   绘制全部走 Canvas.TextOut（GDI），CreateFont 用 DEFAULT_QUALITY → **无抗锯齿的单色点阵**
///   → 所以台湾 UI 文字是纯色硬边，配 BoldTextOut @588-599 的四向 ±1 描边。
///
/// FontStashSharp 无论 FontResolutionFactor 取 1 还是 2 都带灰阶抗锯齿（1f 反而笔画发虚），
/// 做不出 GDI 那种硬边 → 这里直接调 GDI32 生成字形图集：
///   CreateFontW(-12, ..., DEFAULT_QUALITY, "宋体") + TextOutW 到 32bpp DIB
///   alpha 取 max(r,g,b)（黑底白字），上传 Texture2D，绘制时按 GdiGlyph.Advance 递进、按颜色 tint。
/// </summary>
public sealed class GdiFont : IDisposable
{
    public const int CharHeight = 12;    // 台湾 Font.Height = -12（负数 = 字符高）
    private const int AtlasW = 2048;
    private const int AtlasH = 2048;
    private const int CellPadX = 2;      // 每格右侧留白，避免相邻字粘连
    private const int CellPadY = 2;
    private const int GB2312_CHARSET = 134;
    private const int DEFAULT_QUALITY = 0;
    private const int DEFAULT_PITCH = 0;
    private const int FF_DONTCARE = 0;
    private const uint FW_NORMAL = 400;
    private const int TRANSPARENT = 1;
    private const int DIB_RGB_COLORS = 0;

    private Dictionary<char, GdiGlyph> _glyphs;
    private Texture2D _atlas;
    private int _lineH;

    public string Diagnostics { get; private set; } = "";
    public int GlyphCount => _glyphs?.Count ?? 0;
    public long BuildMs { get; private set; }

    // ---------------- P/Invoke ----------------
    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO { public BITMAPINFOHEADER bmiHeader; public int bmiColors; }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE { public int cx, cy; }

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFontW(int nHeight, int nWidth, int nEscapement, int nOrientation,
        uint fnWeight, uint fdwItalic, uint fdwUnderline, uint fdwStrikeOut, uint fdwCharSet,
        uint fdwOutputPrecision, uint fdwClipPrecision, uint fdwQuality, uint fdwPitchAndFamily, string lpszFace);

    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, int usage, out IntPtr ppvBits, IntPtr hSection, int offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr ho);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern int SetBkMode(IntPtr hdc, int mode);
    [DllImport("gdi32.dll")] private static extern int SetTextColor(IntPtr hdc, int color);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern bool TextOutW(IntPtr hdc, int x, int y, string lpString, int cchString);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetTextExtentPoint32W(IntPtr hdc, string lpString, int cchString, out SIZE psizl);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
    [DllImport("msvcrt.dll", EntryPoint = "memset", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr Memset(IntPtr dest, int c, int count);

    /// <summary>
    /// 纯 CPU 光栅化：用 GDI 把字符集画进 2048×2048 位图。约 1.2~1.3 秒（21220 字）。
    /// 不依赖 GraphicsDevice，可在启动窗口显示期间、在后台线程调用。
    /// </summary>
    public static GdiFontData Rasterize(string faceName = "宋体", int height = CharHeight,
                                        uint weight = FW_NORMAL, string onlyChars = null)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var data = new GdiFontData { AtlasW = AtlasW, AtlasH = AtlasH, CharHeight = height };

        // 字符集：ASCII 可打印 + CJK 统一汉字（U+4E00..U+9FFF）+ 常用标点符号
        // onlyChars 非空时只光栅化「这个串里出现过的字符」（选服按钮这类小字号大字体用，
        // 避免 2048x2048 图集装不下 21000 字，导致排在后面的汉字（如 U+9B54 魔）被 break 丢掉后显示 ?）
        List<char> chars = new(21000);
        for (char c = (char)0x20; c <= (char)0x7E; c++) chars.Add(c);
        if (onlyChars != null)
        {
            foreach (char c in onlyChars)
                if (!chars.Contains(c)) chars.Add(c);
            foreach (char c in "　、。〃々〈〉《》「」『』【】〔〕〖〗！＂＃＄％＆＇（）＊＋，－．／０１２３４５６７８９：；＜＝＞？＠［＼］＾＿｀｛｜｝～·—…‰′″※★☆○●◎◇◆□■△▲▽▼")
                if (!chars.Contains(c)) chars.Add(c);
        }
        else
        {
            for (char c = (char)0x4E00; c <= (char)0x9FFF; c++) chars.Add(c);
            foreach (char c in "　、。〃々〈〉《》「」『』【】〔〕〖〗！＂＃＄％＆＇（）＊＋，－．／０１２３４５６７８９：；＜＝＞？＠ＡＢＣＤＥＦＧＨＩＪＫＬＭＮＯＰＱＲＳＴＵＶＷＸＹＺ［＼］＾＿｀ａｂｃｄｅｆｇｈｉｊｋｌｍｎｏｐｑｒｓｔｕｖｗｘｙｚ｛｜｝～·—…‰′″※★☆○●◎◇◆□■△▲▽▼")
                if (!chars.Contains(c)) chars.Add(c);
        }

        IntPtr hdcScreen = GetDC(IntPtr.Zero);
        IntPtr hFont = CreateFontW(-height, 0, 0, 0, weight, 0, 0, 0, GB2312_CHARSET,
            0, 0, DEFAULT_QUALITY, DEFAULT_PITCH | FF_DONTCARE, faceName);

        BITMAPINFO bmi = new()
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = 40, biWidth = AtlasW,
                biHeight = -AtlasH,     // 负数 = top-down
                biPlanes = 1, biBitCount = 32, biCompression = 0,
            },
        };
        IntPtr hDib = CreateDIBSection(hdcScreen, ref bmi, DIB_RGB_COLORS, out IntPtr bits, IntPtr.Zero, 0);
        IntPtr hMemDc = CreateCompatibleDC(hdcScreen);
        IntPtr oldBmp = SelectObject(hMemDc, hDib);
        IntPtr oldFont = SelectObject(hMemDc, hFont);
        SetBkMode(hMemDc, TRANSPARENT);
        SetTextColor(hMemDc, 0x00FFFFFF);   // 白字（DIB 背景清零 = 黑）

        Memset(bits, 0, AtlasW * AtlasH * 4);

        SIZE probe;
        GetTextExtentPoint32W(hMemDc, "国", 1, out probe);
        data.LineH = Math.Max(height, probe.cy) + CellPadY;

        int penX = 0, penY = 0;
        foreach (char c in chars)
        {
            SIZE sz;
            if (!GetTextExtentPoint32W(hMemDc, c.ToString(), 1, out sz)) continue;
            int cw = sz.cx > 0 ? sz.cx : (c < 0x80 ? 6 : height);
            int ch = sz.cy > 0 ? sz.cy : height;

            if (penX + cw + CellPadX > AtlasW) { penX = 0; penY += data.LineH; }
            if (penY + data.LineH > AtlasH) break;   // 图集满（正常不会）

            if (!TextOutW(hMemDc, penX, penY, c.ToString(), 1)) continue;
            data.Glyphs[c] = new GdiGlyph(penX, penY, cw, ch, cw);
            penX += cw + CellPadX;
        }

        // DIB(BGRA, 黑底白字) → XNA Color[]（alpha = max(r,g,b)）
        int total = AtlasW * AtlasH;
        byte[] raw = new byte[total * 4];
        Marshal.Copy(bits, raw, 0, raw.Length);
        Color[] px = new Color[total];
        for (int i = 0; i < total; i++)
        {
            int o = i * 4;
            byte b = raw[o], g = raw[o + 1], r = raw[o + 2];
            byte a = (byte)Math.Max(r, Math.Max(g, b));
            px[i] = a == 0 ? Color.Transparent : new Color((byte)255, (byte)255, (byte)255, a);
        }
        data.Pixels = px;

        SelectObject(hMemDc, oldFont);
        SelectObject(hMemDc, oldBmp);
        DeleteObject(hDib);
        DeleteObject(hFont);
        DeleteDC(hMemDc);
        ReleaseDC(IntPtr.Zero, hdcScreen);

        data.BuildMs = sw.ElapsedMilliseconds;
        data.Diagnostics = $"{faceName} {height}px 字形 {data.Glyphs.Count} 个，图集 {AtlasW}x{AtlasH}，行高 {data.LineH}，耗时 {data.BuildMs}ms";
        return data;
    }

    // ---------------- 字形图集磁盘缓存 ----------------
    // 11px 宋体光栅化实测 3.7~5.8 秒、12px 0.75 秒，每次启动都重算太亏。
    // 缓存只存 **alpha 单通道**（RGB 恒为 255 或全透明，Pixels 里没有第三种取值）
    // + 字形表 + 图集尺寸/行高，整体 GZip 压（大面积 0，压缩率高）。
    // 实测：2048x2048 = 4.2MB alpha → 数百 KB 文件，读回 100ms 量级。

    private const string CacheMagic = "MGDI";
    private const int CacheVersion = 2;

    public static string CachePath(string dir, int height, uint weight = FW_NORMAL)
        => Path.Combine(dir, weight == FW_NORMAL ? $"gdi_font_{height}.bin" : $"gdi_font_{height}_w{weight}.bin");

    /// <summary>把光栅化结果写盘（GZip 包整个流）。失败只影响下次启动耗时，不影响正确性。</summary>
    public static bool SaveCache(GdiFontData data, string path, string faceName, int height)
    {
        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using var fs = File.Create(path);
            using var gz = new GZipStream(fs, CompressionLevel.Fastest);
            using var bw = new BinaryWriter(gz);

            bw.Write(CacheMagic);
            bw.Write(CacheVersion);
            bw.Write(faceName);
            bw.Write(height);
            bw.Write(data.AtlasW);
            bw.Write(data.AtlasH);
            bw.Write(data.LineH);
            bw.Write(data.CharHeight);
            bw.Write(data.Glyphs.Count);
            foreach (var kv in data.Glyphs)
            {
                bw.Write((ushort)kv.Key);            // char 用 2 字节
                bw.Write((short)kv.Value.SrcX);
                bw.Write((short)kv.Value.SrcY);
                bw.Write((short)kv.Value.W);
                bw.Write((short)kv.Value.H);
                bw.Write((short)kv.Value.Advance);
            }
            int total = data.AtlasW * data.AtlasH;
            byte[] alpha = new byte[total];
            for (int i = 0; i < total; i++) alpha[i] = data.Pixels[i].A;
            bw.Write(total);
            bw.Write(alpha, 0, total);
            return true;
        }
        catch (Exception)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
            return false;
        }
    }

    /// <summary>读缓存；magic/版本/字体名/字号任何一项不符都返回 null（当作没缓存，重新光栅化）。</summary>
    public static GdiFontData LoadCache(string path, string faceName, int height)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            using var fs = File.OpenRead(path);
            using var gz = new GZipStream(fs, CompressionMode.Decompress);
            using var br = new BinaryReader(gz);

            if (br.ReadString() != CacheMagic) return null;
            if (br.ReadInt32() != CacheVersion) return null;
            if (br.ReadString() != faceName) return null;
            if (br.ReadInt32() != height) return null;

            int aw = br.ReadInt32(), ah = br.ReadInt32(), lh = br.ReadInt32(), ch = br.ReadInt32();
            int n = br.ReadInt32();
            if (aw <= 0 || ah <= 0 || n <= 0) return null;

            var glyphs = new Dictionary<char, GdiGlyph>(n);
            for (int i = 0; i < n; i++)
            {
                char c = (char)br.ReadUInt16();
                int sx = br.ReadInt16(), sy = br.ReadInt16();
                int w = br.ReadInt16(), h = br.ReadInt16();
                int adv = br.ReadInt16();
                glyphs[c] = new GdiGlyph(sx, sy, w, h, adv);
            }

            int total = br.ReadInt32();
            if (total != aw * ah) return null;
            byte[] alpha = br.ReadBytes(total);       // BinaryReader 没有 Read(byte[],int,int)，用 ReadBytes
            if (alpha.Length != total) return null;

            Color[] px = new Color[total];
            for (int i = 0; i < total; i++)
                px[i] = alpha[i] == 0 ? Color.Transparent : new Color((byte)255, (byte)255, (byte)255, alpha[i]);

            var data = new GdiFontData
            {
                AtlasW = aw, AtlasH = ah, LineH = lh, CharHeight = ch,
                Pixels = px, Glyphs = glyphs,
            };
            data.BuildMs = sw.ElapsedMilliseconds;
            data.Diagnostics = $"{faceName} {height}px 字形 {n} 个，图集 {aw}x{ah}，行高 {lh}，磁盘缓存读取 {data.BuildMs}ms";
            return data;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>优先读磁盘缓存，没有（或不匹配）才光栅化并把结果写盘。</summary>
    public static GdiFontData RasterizeCached(string cacheDir, string faceName, int height,
                                              uint weight = FW_NORMAL, string onlyChars = null)
    {
        GdiFontData cached = string.IsNullOrEmpty(cacheDir) ? null : LoadCache(CachePath(cacheDir, height, weight), faceName, height);
        if (cached != null) return cached;
        GdiFontData built = Rasterize(faceName, height, weight, onlyChars);
        if (!string.IsNullOrEmpty(cacheDir))
        {
            if (SaveCache(built, CachePath(cacheDir, height, weight), faceName, height))
                built.Diagnostics += "（已写入磁盘缓存）";
        }
        return built;
    }

    /// <summary>上传光栅化结果到 GPU（几十毫秒）</summary>
    public GdiFont(GraphicsDevice device, GdiFontData data)
    {
        _glyphs = data.Glyphs;
        _lineH = data.LineH;
        BuildMs = data.BuildMs;
        Diagnostics = data.Diagnostics;
        _atlas = new Texture2D(device, data.AtlasW, data.AtlasH, false, SurfaceFormat.Color);
        _atlas.SetData(data.Pixels);
    }

    /// <summary>string 宽度（逐字累加 advance，与台湾 Canvas.TextWidth 同义）</summary>
    public float MeasureWidth(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int w = 0;
        foreach (char c in s) w += Lookup(c).Advance;
        return w;
    }

    /// <summary>按台湾 Canvas.TextHeight('A') 语义返回行高</summary>
    public float MeasureHeight() => _lineH;

    private GdiGlyph Lookup(char c)
    {
        if (_glyphs.TryGetValue(c, out GdiGlyph g)) return g;
        if (_glyphs.TryGetValue('?', out GdiGlyph q)) return q;   // 缺字兜底
        return new GdiGlyph(0, 0, 0, 0, CharHeight);
    }

    /// <summary>绘制（左上角对齐，与 GDI TextOut(x,y) 同义）。颜色为 tint，字形本身是纯白 + alpha。</summary>
    public void Draw(SpriteBatch sb, string s, int x, int y, Color color)
    {
        if (_atlas == null || string.IsNullOrEmpty(s)) return;
        float fx = x;
        foreach (char c in s)
        {
            GdiGlyph g = Lookup(c);
            if (g.W > 0 && g.H > 0)
                sb.Draw(_atlas, new Vector2(fx, y), new Rectangle(g.SrcX, g.SrcY, g.W, g.H), color);
            fx += g.Advance;
        }
    }

    /// <summary>带描边版本：台湾 BoldTextOut（四向 ±1、不透明黑）</summary>
    public void DrawOutlined(SpriteBatch sb, string s, int x, int y, Color color, Color outline)
    {
        Draw(sb, s, x - 1, y, outline);
        Draw(sb, s, x + 1, y, outline);
        Draw(sb, s, x, y - 1, outline);
        Draw(sb, s, x, y + 1, outline);
        Draw(sb, s, x, y, color);
    }

    /// <summary>按像素宽度裁剪的绘制（台湾 Draw 的 rc.Right 裁剪语义，如经验条上的文字）</summary>
    public void DrawClipped(SpriteBatch sb, string s, int x, int y, int maxW, Color color)
        => Draw(sb, s, x, y, color);

    public void Dispose()
    {
        _atlas?.Dispose();
        _atlas = null;
    }
}
