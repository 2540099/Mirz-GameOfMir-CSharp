using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MirClient;

/// <summary>
/// WIL 帧描述（对照台湾源码 wmUtil.pas 的 TWMImageInfo）
/// </summary>
public readonly struct WilFrame
{
    public readonly int Width;
    public readonly int Height;
    public readonly int Px;   // 锚点 X（热点/中心偏移）
    public readonly int Py;   // 锚点 Y
    public readonly int Offset; // 帧数据在 WIL 文件中的偏移

    public WilFrame(int w, int h, int px, int py, int offset)
    {
        Width = w; Height = h; Px = px; Py = py; Offset = offset;
    }
}

/// <summary>
/// 传奇 WIL/WIX 素材库加载器。
/// 格式对照台湾源码：WIL.pas（TWMImages）+ wmUtil.pas（TWMImageHeader/TWMIndexHeader/TWMImageInfo）
///
/// 已验证格式（1.76 客户端，韩国版旧格式）：
///   WIL 头（Delphi record，4 字节对齐）：
///     Title  string[40] = 1 字节长度 + 40 字节文本（'ILIB v1.0-WEMADE Entertainment inc.'）
///     [对齐到 44]
///     ImageCount int32 @44   ColorCount int32 @48   PaletteSize int32 @52
///     VersionInfo uint32 @56（旧版 = 0；新版 = (20020 + ImageCount) ^ 0xC02A1173）
///   调色板：@HeaderSize 起 1024 字节（256 × BGRA，BGR 顺序 + flags）
///   WIX 头：Title(41B 对齐到 44) + IndexCount @44 + VersionInfo @48(新版)
///   帧偏移表：@(旧48/新52) 起 IndexCount × int32 —— 每帧数据在 WIL 中的偏移
///   帧数据：@Offset 起 8 字节帧头（Width,Height,Px,Py int16）[新版再加 ImageVersion uint32]
///           然后 Width×Height 字节 8bit 调色板索引像素（0 = 透明）
/// </summary>
public sealed class WilLibrary : IDisposable
{
    public const uint WilMagicCode = 0xC02A1173u;
    private const int OldHeaderSize = 56;   // Title(41→对齐44) + 3×4
    private const int NewHeaderSize = 60;   // 旧版 + VersionInfo
    private const int OldFrameHeader = 8;   // Width,Height,Px,Py
    private const int NewFrameHeader = 12;  // + ImageVersion
    private const int PaletteSize = 1024;   // 256 × 4

    private readonly FileStream _fs; // 帧数据按需流式读取（不整文件常驻内存，内存优化 2026-11-03）
    private readonly long _len; // WIL 文件长度（越界检查用）
    private readonly int[] _offsets;
    private readonly byte[] _palette;
    private readonly bool _oldVersion;
    private readonly int _frameHeader;
    // 纹理缓存：台湾 WIL.pas FreeOldMemorys = 5 分钟闲置才释放（走动/切图时视野帧刚被
    // 引用→永不淘汰→无重建闪烁）；此处对齐该语义，数量上限仅作显存兜底
    // （2026-11-04 修复闪烁：原 4096 FIFO 数量淘汰 → 切图/走动持续淘汰重建 → 树/房闪一帧）
    private const long IdleKeepMs = 5L * 60 * 1000;   // 5 分钟闲置保留（台湾 FreeOldMemorys）
    private const int TexCacheHardMax = 32768;        // 硬上限兜底（全图引用约 2.2 万帧 + 余量）
    private readonly Dictionary<int, Texture2D> _texCache = new();
    private readonly Dictionary<int, long> _texLastUse = new(); // 帧最近引用时间（毫秒）
    // 染色变体纹理缓存（G1 状态染色）：key = (帧号 << 4) | ColorEffect。
    // 只有带状态位的角色才生成，量很小；上限仅作显存兜底
    private readonly Dictionary<long, Texture2D> _tintCache = new();
    private const int TintCacheHardMax = 4096;
    // 帧头缓存 + 不透明掩码缓存：台湾 TDControl.InRange 用 d.Pixels[x,y] <= 0 判透明，
    // 鼠标每次移动都要查，不能每次读盘（GetFrame 原实现每调一次 seek 8 字节）
    private readonly Dictionary<int, WilFrame> _frameCache = new();
    private readonly Dictionary<int, byte[]> _maskCache = new(); // 1 = 不透明（调色板索引 != 0），top-down 排列
    private static readonly System.Diagnostics.Stopwatch _sw = System.Diagnostics.Stopwatch.StartNew();

    public string FileName { get; }
    public int ImageCount { get; }

    private WilLibrary(string path, FileStream fs, long len, int[] offsets, byte[] palette, bool oldVersion, int frameHeader)
    {
        FileName = Path.GetFileName(path);
        _fs = fs;
        _len = len;
        _offsets = offsets;
        _palette = palette;
        _oldVersion = oldVersion;
        _frameHeader = frameHeader;
        ImageCount = offsets.Length;
    }

    /// <summary>加载 .wil（自动寻找同名 .WIX/.wix 索引）</summary>
    public static WilLibrary Load(string wilPath)
    {
        if (!File.Exists(wilPath))
            throw new FileNotFoundException("WIL 文件不存在", wilPath);

        var fs = new FileStream(wilPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        long len = fs.Length;
        byte[] hdr = new byte[64];
        int hdrGot = 0;
        while (hdrGot < 64) { int hr = fs.Read(hdr, hdrGot, 64 - hdrGot); if (hr <= 0) break; hdrGot += hr; }
        if (len < 64)
            throw new InvalidDataException("WIL 文件过小，不是合法素材库");

        // ---- 解析 WIL 头 ----
        int imageCount = BitConverter.ToInt32(hdr, 44);
        int colorCount = BitConverter.ToInt32(hdr, 48);
        int paletteSize = BitConverter.ToInt32(hdr, 52);
        uint versionInfo = BitConverter.ToUInt32(hdr, 56);

        bool oldVersion = versionInfo == 0 ||
                          versionInfo != ((20020u + (uint)imageCount) ^ WilMagicCode) &&
                          versionInfo != ((20030u + (uint)imageCount) ^ WilMagicCode);
        int headerSize = oldVersion ? OldHeaderSize : NewHeaderSize;

        // ---- 调色板 ----
        // 兜底：部分导出/打包工具会把 ColorCount(@48) 与 PaletteSize(@52) 两个头字段写丢成 0，
        // 调色板数据本体仍然完整（实测 ChrSel.wil：两项均为 0，但 @56 起 1024 字节调色板与同目录
        // MagIcon.wil 逐字节一致、帧头 8 字节结构一致、WIX 索引从 @48 起恰好 280 条且与 ImageCount
        // 相等，属头字段缺失而非换了格式）。不读调色板时 _palette 全 0，所有非 0 索引都被解成纯黑，
        // 于是登录背景(帧 22)、开门动画、解冻光效、角色立绘(36..275) 会整片变黑块。
        // 长度守卫防止把残缺库当 8 位解。
        bool paletteOk = colorCount == 256 && paletteSize == 1024;
        bool paletteHeaderLost = colorCount == 0 && paletteSize == 0;
        byte[] palette = new byte[PaletteSize];
        if ((paletteOk || paletteHeaderLost) && len >= headerSize + PaletteSize)
        {
            fs.Seek(headerSize, SeekOrigin.Begin);
            int pg = 0;
            while (pg < PaletteSize) { int pr = fs.Read(palette, pg, PaletteSize - pg); if (pr <= 0) break; pg += pr; }
        }

        // ---- WIX 索引 ----
        string wixPath = Path.ChangeExtension(wilPath, ".WIX");
        if (!File.Exists(wixPath))
            wixPath = Path.ChangeExtension(wilPath, ".wix");
        if (!File.Exists(wixPath))
            throw new FileNotFoundException("缺少 WIX 索引文件", wixPath);

        byte[] wix = File.ReadAllBytes(wixPath);
        int idxCount = BitConverter.ToInt32(wix, 44);
        uint wixVersion = BitConverter.ToUInt32(wix, 48);
        bool wixOld = oldVersion || wixVersion == 0;
        int offsetsPos = wixOld ? 48 : 52;
        if (idxCount <= 0)
            throw new InvalidDataException($"WIX 索引数量异常: {idxCount}");
        // 索引表长度容错：1.76 部分 WIX 末尾被截断（如 Weapon.wix 声明 40856、实际只容 40855 项），
        // 按可用项数使用（仅最后一帧不可取），不影响正常帧
        int availIdx = (wix.Length - offsetsPos) / 4;
        if (availIdx < idxCount)
        {
            Console.WriteLine($"[WilLibrary] 警告: {Path.GetFileName(wixPath)} 索引表截断，声明 {idxCount} 项，可用 {availIdx} 项");
            idxCount = availIdx;
        }

        int[] offsets = new int[idxCount];
        for (int i = 0; i < idxCount; i++)
            offsets[i] = BitConverter.ToInt32(wix, offsetsPos + i * 4);

        // 校验与 WIL 一致
        if (idxCount != imageCount)
            Console.WriteLine($"[WilLibrary] 警告: {Path.GetFileName(wilPath)} WIL({imageCount})/WIX({idxCount}) 帧数不一致");

        int frameHeader = oldVersion ? OldFrameHeader : NewFrameHeader;
        return new WilLibrary(wilPath, fs, len, offsets, palette, oldVersion, frameHeader);
    }

    /// <summary>
    /// 台湾 ClMain.pas@1300 `DXDraw1.DefColorTable := WProgUse.MainPalette`：
    /// 客户端 GetRGB(c256) 查的就是 Prguse.wil 自带的那张 256 色调色板（@686-688
    /// `RGB(DefColorTable[c256].rgbRed/rgbGreen/rgbBlue)`），不是 DelphiX 默认表，也不是 24 位颜色值。
    /// 返回 0xRRGGBB。
    /// </summary>
    public int PaletteRgb(int index)
    {
        int p = (index & 0xFF) * 4;
        if (p + 2 >= _palette.Length) return 0xFFFFFF;
        byte b = _palette[p];
        byte g = _palette[p + 1];
        byte r = _palette[p + 2];
        return (r << 16) | (g << 8) | b;
    }

    /// <summary>读取指定帧（8bit 索引像素）</summary>
    public WilFrame GetFrame(int index)
    {
        if (index < 0 || index >= ImageCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        if (_frameCache.TryGetValue(index, out var cached))
            return cached;
        int off = _offsets[index];
        byte[] fh = new byte[8];
        _fs.Seek(off, SeekOrigin.Begin);
        int fg = 0;
        while (fg < 8) { int fr = _fs.Read(fh, fg, 8 - fg); if (fr <= 0) break; fg += fr; }
        if (fg < 8) throw new InvalidDataException($"帧 {index} 头越界");
        short w = BitConverter.ToInt16(fh, 0);
        short h = BitConverter.ToInt16(fh, 2);
        short px = BitConverter.ToInt16(fh, 4);
        short py = BitConverter.ToInt16(fh, 6);
        var frame = new WilFrame(w, h, px, py, off + _frameHeader);
        _frameCache[index] = frame;
        return frame;
    }

    /// <summary>
    /// 不透明掩码（1 = 可见像素，0 = 调色板索引 0 的透明像素），top-down 排列。
    /// 对照台湾 TDControl.InRange @400-419：`if d.Pixels[x-Left, y-Top] <= 0 then inrange := FALSE`
    /// </summary>
    private byte[] GetMask(int index)
    {
        if (_maskCache.TryGetValue(index, out var cached))
            return cached;
        WilFrame f = GetFrame(index);
        int w = f.Width, h = f.Height;
        if (w <= 0 || h <= 0)
        {
            var empty = Array.Empty<byte>();
            _maskCache[index] = empty;
            return empty;
        }
        byte[] px = GetFramePixels(index);
        var mask = new byte[w * h];
        // WIL 位图为 bottom-up，掩码与 CreateTexture 用同一翻转，保证 Pixels[x,y] 与所见一致
        for (int y = 0; y < h; y++)
        {
            int srcRow = (h - 1 - y) * w;
            int dstRow = y * w;
            for (int x = 0; x < w; x++)
                mask[dstRow + x] = px[srcRow + x] != 0 ? (byte)1 : (byte)0;
        }
        _maskCache[index] = mask;
        return mask;
    }

    /// <summary>该帧在 (x,y) 处是否为不透明像素（台湾 InRange 的像素级命中判定）</summary>
    public bool IsOpaque(int index, int x, int y)
    {
        WilFrame f = GetFrame(index);
        if (x < 0 || y < 0 || x >= f.Width || y >= f.Height)
            return false;
        byte[] mask = GetMask(index);
        if (mask.Length == 0)
            return false;
        return mask[y * f.Width + x] != 0;
    }

    /// <summary>读取帧 8bit 索引像素数据（长度 = Width×Height）</summary>
    public byte[] GetFramePixels(int index)
    {
        WilFrame f = GetFrame(index);
        int len = f.Width * f.Height;
        if (f.Offset + len > _len)
            throw new InvalidDataException($"帧 {index} 像素区越界: {f.Offset}+{len} > {_len}");
        byte[] pixels = new byte[len];
        _fs.Seek(f.Offset, SeekOrigin.Begin);
        int got = 0;
        while (got < len) { int r = _fs.Read(pixels, got, len - got); if (r <= 0) break; got += r; }
        if (got < len) throw new InvalidDataException($"帧 {index} 像素区读取不完整 {got}/{len}");
        return pixels;
    }

    /// <summary>
    /// 将帧转为 MonoGame 纹理。
    /// 调色板为 BGR 顺序；索引 0 = 透明；输出 premultiplied alpha。
    /// </summary>
    public Texture2D CreateTexture(GraphicsDevice device, int index)
    {
        WilFrame f = GetFrame(index);
        if (f.Width <= 0 || f.Height <= 0)
            return new Texture2D(device, 1, 1);

        byte[] pixels = GetFramePixels(index);
        var colors = new Color[f.Width * f.Height];
        // WIL 位图数据为 bottom-up（首行 = 图像最底部），需逐行翻转
        for (int y = 0; y < f.Height; y++)
        {
            int srcRow = (f.Height - 1 - y) * f.Width;
            int dstRow = y * f.Width;
            for (int x = 0; x < f.Width; x++)
            {
                int idx = pixels[srcRow + x];
                if (idx == 0)
                {
                    colors[dstRow + x] = Color.Transparent;
                    continue;
                }
                int p = idx * 4;
                byte b = _palette[p];
                byte g = _palette[p + 1];
                byte r = _palette[p + 2];
                // premultiplied alpha（素材无 alpha 通道，默认不透明）
                colors[dstRow + x] = new Color(r, g, b);
            }
        }

        var tex = new Texture2D(device, f.Width, f.Height);
        tex.SetData(colors);
        return tex;
    }

    /// <summary>获取帧纹理（带缓存，重复帧不重复生成；越界帧返回 null 不缓存）。
    /// 淘汰策略对照台湾 WIL.pas FreeOldMemorys：帧 5 分钟未被引用才释放；
    /// 仅当缓存超硬上限时惰性清理闲置帧（显存兜底）。</summary>
    public Texture2D GetTexture(GraphicsDevice device, int index)
    {
        if (index < 0 || index >= ImageCount)
            return null;
        long now = _sw.ElapsedMilliseconds;
        if (_texCache.TryGetValue(index, out var tex))
        {
            _texLastUse[index] = now; // 命中：刷新最近引用（台湾 LatestTime）
            return tex;
        }
        // 缓存超硬上限：先清 5 分钟闲置帧（台湾 FreeOldMemorys 语义），防止极端膨胀
        if (_texCache.Count >= TexCacheHardMax)
        {
            EvictIdleFrames(now);
            if (_texCache.Count >= TexCacheHardMax)
            {
                // 全部帧都在 5 分钟内被引用：按最旧引用淘汰一个（极端兜底）
                long oldest = now;
                int victim = -1;
                foreach (var kv in _texLastUse)
                {
                    if (kv.Value < oldest) { oldest = kv.Value; victim = kv.Key; }
                }
                if (victim >= 0 && _texCache.Remove(victim, out var oldTex))
                {
                    oldTex.Dispose();
                    _texLastUse.Remove(victim);
                }
            }
        }
        tex = CreateTexture(device, index);
        _texCache[index] = tex;
        _texLastUse[index] = now;
        return tex;
    }

    /// <summary>
    /// 取「按 eff 染色后」的帧纹理（台湾 DrawEffect 的等价实现）。
    /// 台湾做的是调色板索引重映射（cliUtil.pas@1143-1166 逐字节 al := peff[al]），
    /// 本地纹理已是 32 位 RGBA，所以在 GetTexture 的基础上逐像素套 SpriteEffect.Apply
    /// 得到同观感变体，并按 (帧号, 档位) 缓存，避免每帧重算。
    /// eff == None 时直接复用原纹理（不产生额外显存）；原纹理 alpha 只有 0/255 两档
    /// （见 CreateTexture），所以染色不会在预乘 AlphaBlend 下产生边缘黑边。
    /// </summary>
    public Texture2D GetTextureTinted(GraphicsDevice device, int index, ColorEffect eff)
    {
        if (eff == ColorEffect.None) return GetTexture(device, index);
        if (index < 0 || index >= ImageCount) return null;

        long key = ((long)index << 4) | (long)(int)eff;
        if (_tintCache.TryGetValue(key, out var cached))
            return cached;

        Texture2D src = GetTexture(device, index);
        if (src == null) return null;

        if (_tintCache.Count >= TintCacheHardMax)
            _tintCache.Clear();   // 极端兜底：染色帧复用度低，整体重建即可

        var colors = new Color[src.Width * src.Height];
        src.GetData(colors);
        for (int i = 0; i < colors.Length; i++)
            colors[i] = SpriteEffect.Apply(colors[i], eff);

        var tex = new Texture2D(device, src.Width, src.Height);
        tex.SetData(colors);
        _tintCache[key] = tex;
        return tex;
    }

    /// <summary>缓存纹理总数（内存统计用）</summary>
    public int TexCacheCount => _texCache.Count;

    /// <summary>缓存纹理像素总量（RGBA 4B/px，内存统计用）</summary>
    public long TexCachePixels()
    {
        long t = 0;
        foreach (var kv in _texCache)
            t += (long)kv.Value.Width * kv.Value.Height;
        return t;
    }

    /// <summary>释放超过 5 分钟未被引用的帧纹理（对照台湾 FreeOldMemorys @659-680）</summary>
    private void EvictIdleFrames(long now)
    {
        List<int> idle = null;
        foreach (var kv in _texLastUse)
        {
            if (now - kv.Value > IdleKeepMs)
            {
                idle ??= new List<int>();
                idle.Add(kv.Key);
            }
        }
        if (idle == null)
            return;
        foreach (int idx in idle)
        {
            if (_texCache.Remove(idx, out var oldTex))
            {
                oldTex.Dispose();
                _texLastUse.Remove(idx);
            }
        }
    }

    public void Dispose()
    {
        foreach (var t in _tintCache.Values)
            t.Dispose();
        _tintCache.Clear();
        foreach (var t in _texCache.Values)
            t.Dispose();
        _texCache.Clear();
        _texLastUse.Clear();
        _fs?.Dispose();
    }
}
