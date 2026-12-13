using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MirClient;

/// <summary>
/// 地图单元（对照台湾源码 MapUnit.pas 的 TMapInfo，packed 12 字节）
/// 字段：BkImg word / MidImg word / FrImg word / DoorIndex / DoorOffset /
///       AniFrame / AniTick / Area / light
/// 障碍判定：BkImg/FrImg 的 bit15（$8000）；帧索引 = 值 & $7FFF（1 基，0=空）
/// </summary>
public struct MapCell
{
    public ushort BkImg;
    public ushort MidImg;
    public ushort FrImg;
    public byte DoorIndex;
    public byte DoorOffset;
    public byte AniFrame;
    public byte AniTick;
    public byte Area;
    public byte Light;

    /// <summary>是否不可行走（BkImg/FrImg 高位障碍标志）</summary>
    public bool IsBlocked => (BkImg & 0x8000) != 0 || (FrImg & 0x8000) != 0;

    /// <summary>Tiles.wil 帧号（0 基，-1 表示无）</summary>
    public int BkFrame => (BkImg & 0x7FFF) - 1;
    /// <summary>SmTiles.wil 帧号（0 基，-1 表示无）</summary>
    public int MidFrame => (MidImg & 0x7FFF) - 1;
}

/// <summary>
/// 传奇 .map 文件加载器（按需分块，对齐台湾 TMap 的懒加载语义）。
/// 格式（1.76 客户端）：
///   头 52 字节：Width word@0, Height word@2, Title string[20]@4,
///              UpdateDate double@25, Reserved char[19]@33
///   数据区 @52：Width×Height 个 12 字节 TMapInfo，x 主序（偏移 = (x*Height+y)*12）
///
/// 加载策略与台湾一致：
///   - Load() 只读头、分配全零 Cells，**不碰数据区**（台湾 TMap.LoadMap 同样只设尺寸）；
///   - 真正的格子内容由 Ensure(x0,y0,x1,y1) 按 32×32 块从磁盘补入并缓存；
///   - 调用方在绘制/判定前调一次 Ensure 即可，重复调用只做块号查表，开销极小。
/// 这样传送瞬间只读 52 字节，图越大反而越省（旧实现是 700×700 一次性读 588KB + 解析 49 万格）。
/// </summary>
public sealed class MapFile
{
    public const int HeaderSize = 52;
    public const int CellSize = 12;
    /// <summary>逻辑格像素尺寸（Tiles.wil 一帧 96×64 覆盖 2×2 格）</summary>
    public const int UnitX = 48;
    public const int UnitY = 32;
    /// <summary>按需加载的块边长（格）。32 格 = 32×32，一屏 1920×1080 约 40×34 格，一块刚好覆盖。</summary>
    private const int BlockSize = 32;

    public int Width { get; }
    public int Height { get; }
    public string Title { get; }
    public MapCell[,] Cells { get; }

    /// <summary>地图文件绝对路径；空白地图（Empty）时为 null，Ensure 直接跳过。</summary>
    private readonly string? _path;
    /// <summary>
    /// 已从磁盘补入的块标记（key = bx * 4096 + by）。**只增不删是刻意的 —— 不要加 LRU / 容量上限淘汰**：
    /// LoadBlock 是「整格重写」，连 DoorIndex / DoorOffset 一起还原成文件原值；一旦把某块移出这里，
    /// 下次 Ensure 命中该块时会重读文件，把 OpenDoor / CloseDoor 改过的 DoorOffset 冲回去 ——
    /// 已经打开的门会自己关上（CanMove 也会重新变不可走）。
    /// 内存代价可忽略：700×700 的图最多 484 个块，每项一个 int（含 HashSet 节点开销约 20~40B，合计 20KB 级）；
    /// 且每张地图都是独立的 MapFile 实例（Load 每次 new），换图时整个实例连同本集合一起被回收，不存在跨图累积。
    /// </summary>
    private readonly HashSet<int> _loadedBlocks = new HashSet<int>();

    private MapFile(int w, int h, string title, MapCell[,] cells, string? path)
    {
        Width = w; Height = h; Title = title; Cells = cells; _path = path;
    }

    /// <summary>
    /// 空白地图（对齐台湾 TMap.loadmapinfo @124-135：<c>Result := FALSE</c> 时
    /// width/height 保持调用方初值、格子全空，地图照常可用、绝不抛异常）。
    /// 客户端缺某个 .map 时用它占位，保证 <c>_map</c> 永不为 null。
    /// </summary>
    public static MapFile Empty(int w = 700, int h = 700, string title = "无地图")
    {
        if (w <= 0) w = 700;
        if (h <= 0) h = 700;
        var cells = new MapCell[w, h];   // 默认全 0：无背景图、不阻挡、无光
        return new MapFile(w, h, title, cells, null);
    }

    /// <summary>只读头 + 分配全零 Cells，不读数据区（对齐台湾 TMap.LoadMap）。</summary>
    public static MapFile Load(string mapPath)
    {
        if (!File.Exists(mapPath))
            throw new FileNotFoundException("地图文件不存在", mapPath);

        var (w, h, title) = PeekInfo(mapPath);
        if (w <= 0 || h <= 0)
            throw new InvalidDataException($"地图头尺寸非法: {w}x{h}");

        long need = (long)HeaderSize + (long)w * h * CellSize;
        long actual = new FileInfo(mapPath).Length;
        if (actual != need)
            throw new InvalidDataException(
                $"地图尺寸不符: 头52+{w}x{h}x{CellSize}={need}, 实际{actual}（可能不是 1.76 旧格式）");

        var cells = new MapCell[w, h];   // 全零，等 Ensure 按块填
        return new MapFile(w, h, title, cells, mapPath);
    }

    /// <summary>只读地图头返回宽高与标题（对应台湾 TMap.loadmapinfo）</summary>
    public static (int Width, int Height, string Title) PeekInfo(string mapPath)
    {
        byte[] d = new byte[HeaderSize];
        using (var fs = File.OpenRead(mapPath))
            fs.ReadExactly(d, 0, HeaderSize);
        int w = BitConverter.ToUInt16(d, 0);
        int h = BitConverter.ToUInt16(d, 2);
        int titleLen = d[4];
        string title = Encoding.ASCII.GetString(d, 5, Math.Min(titleLen, 20)).TrimEnd('\0');
        return (w, h, title);
    }

    /// <summary>
    /// 确保 [x0..x1]×[y0..y1] 范围的格子已从磁盘补入（按块粒度）。
    /// 绘制、碰撞、门判定在访问 Cells 前调一次即可；已缓存的块只做一次字典查表。
    /// 越界入参自动夹到地图范围；空白地图（无 path）直接返回。
    /// </summary>
    public void Ensure(int x0, int y0, int x1, int y1)
    {
        if (_path == null) return;
        if (x0 < 0) x0 = 0;
        if (y0 < 0) y0 = 0;
        if (x1 >= Width) x1 = Width - 1;
        if (y1 >= Height) y1 = Height - 1;
        if (x0 > x1 || y0 > y1) return;

        int bx0 = x0 / BlockSize, bx1 = x1 / BlockSize;
        int by0 = y0 / BlockSize, by1 = y1 / BlockSize;
        for (int bx = bx0; bx <= bx1; bx++)
        {
            for (int by = by0; by <= by1; by++)
            {
                int key = (bx * 4096) + by;
                if (_loadedBlocks.Contains(key)) continue;
                if (LoadBlock(bx, by)) _loadedBlocks.Add(key);
            }
        }
    }

    /// <summary>
    /// 从文件补入一个 32×32 块。文件是 x 主序（偏移=(x*Height+y)*12），
    /// 块内逐列 seek 读连续 32 格，共 32 次 seek；一块 12KB，比整图 588KB 小两个数量级。
    /// </summary>
    private bool LoadBlock(int bx, int by)
    {
        int xs = bx * BlockSize;
        int ys = by * BlockSize;
        int xe = Math.Min(xs + BlockSize, Width);
        int ye = Math.Min(ys + BlockSize, Height);
        if (xs >= xe || ys >= ye) return false;

        int rowBytes = (ye - ys) * CellSize;
        int colStride = Height * CellSize;
        try
        {
            using var fs = new FileStream(_path!, FileMode.Open, FileAccess.Read, FileShare.Read);
            var buf = new byte[Math.Max(rowBytes, CellSize)];
            for (int x = xs; x < xe; x++)
            {
                long off = HeaderSize + (long)x * colStride + (long)ys * CellSize;
                fs.Position = off;
                fs.ReadExactly(buf, 0, rowBytes);
                for (int i = 0, y = ys; y < ye; i += CellSize, y++)
                {
                    Cells[x, y] = new MapCell
                    {
                        BkImg = BitConverter.ToUInt16(buf, i),
                        MidImg = BitConverter.ToUInt16(buf, i + 2),
                        FrImg = BitConverter.ToUInt16(buf, i + 4),
                        DoorIndex = buf[i + 6],
                        DoorOffset = buf[i + 7],
                        AniFrame = buf[i + 8],
                        AniTick = buf[i + 9],
                        Area = buf[i + 10],
                        Light = buf[i + 11],
                    };
                }
            }
            return true;
        }
        catch (Exception)
        {
            return false;   // 读盘失败按空白格处理，不抛（台湾 loadmapinfo 失败也是返回 FALSE）
        }
    }

    /// <summary>
    /// 台湾 <c>TMap.GetDoor@290-300</c>：<c>DoorIndex and $80</c> 置位表示有门，
    /// 返回 <c>DoorIndex and $7F</c>（门编号），无门返回 0。
    /// </summary>
    public int GetDoor(int mx, int my)
    {
        if (mx < 0 || my < 0 || mx >= Width || my >= Height) return 0;
        Ensure(mx, my, mx, my);
        MapCell c = Cells[mx, my];
        if ((c.DoorIndex & 0x80) != 0) return c.DoorIndex & 0x7F;
        return 0;
    }

    /// <summary>台湾 <c>TMap.IsDoorOpen@302-312</c>：有门且 <c>DoorOffset and $80</c> 非 0 即已开。</summary>
    public bool IsDoorOpen(int mx, int my)
    {
        if (mx < 0 || my < 0 || mx >= Width || my >= Height) return false;
        Ensure(mx, my, mx, my);
        MapCell c = Cells[mx, my];
        if ((c.DoorIndex & 0x80) != 0) return (c.DoorOffset & 0x80) != 0;
        return false;
    }

    /// <summary>
    /// 台湾 <c>TMap.OpenDoor@314-331</c>：一扇门由同 <c>DoorIndex&amp;$7F</c> 的多格组成，
    /// 原文在 (cx-10..cx+10, cy-10..cy+10) 内把同编号格全部置 <c>DoorOffset or $80</c>。
    /// 原文边界写的是 <c>if (i &gt; 0) and (j &gt; 0)</c>（把 0 当图外）；本地 Cells 以 0 起，
    /// 故改为完整边界 <c>0&lt;=i&lt;Width</c> / <c>0&lt;=j&lt;Height</c>，避免漏掉第 0 列或第 0 行。
    /// </summary>
    public void OpenDoor(int mx, int my)
    {
        if (mx < 0 || my < 0 || mx >= Width || my >= Height) return;
        Ensure(mx - 10, my - 10, mx + 10, my + 10);   // 判定与改写范围都要先补入
        if ((Cells[mx, my].DoorIndex & 0x80) == 0) return;
        int idx = Cells[mx, my].DoorIndex & 0x7F;
        for (int i = mx - 10; i <= mx + 10; i++)
        {
            if (i < 0 || i >= Width) continue;
            for (int j = my - 10; j <= my + 10; j++)
            {
                if (j < 0 || j >= Height) continue;
                if ((Cells[i, j].DoorIndex & 0x7F) != idx) continue;
                MapCell c = Cells[i, j];
                c.DoorOffset = (byte)(c.DoorOffset | 0x80);
                Cells[i, j] = c;
            }
        }
    }

    /// <summary>
    /// 台湾 <c>TMap.CloseDoor@333-349</c>：范围 (cx-8..cx+10, cy-8..cy+10)，
    /// 与 OpenDoor 的 ±10 不对称，照原文保留。
    /// </summary>
    public void CloseDoor(int mx, int my)
    {
        if (mx < 0 || my < 0 || mx >= Width || my >= Height) return;
        Ensure(mx - 10, my - 10, mx + 10, my + 10);
        if ((Cells[mx, my].DoorIndex & 0x80) == 0) return;
        int idx = Cells[mx, my].DoorIndex & 0x7F;
        for (int i = mx - 8; i <= mx + 10; i++)
        {
            if (i < 0 || i >= Width) continue;
            for (int j = my - 8; j <= my + 10; j++)
            {
                if (j < 0 || j >= Height) continue;
                if ((Cells[i, j].DoorIndex & 0x7F) != idx) continue;
                MapCell c = Cells[i, j];
                c.DoorOffset = (byte)(c.DoorOffset & 0x7F);
                Cells[i, j] = c;
            }
        }
    }

    /// <summary>判断格子是否可通行（含门逻辑，对照 TMap.CanMove）</summary>
    public bool CanMove(int mx, int my)
    {
        if (mx < 0 || my < 0 || mx >= Width || my >= Height) return false;
        Ensure(mx, my, mx, my);
        var c = Cells[mx, my];
        if ((c.BkImg & 0x8000) != 0 || (c.FrImg & 0x8000) != 0) return false;
        // 门：DoorIndex 高位置位表示有门，DoorOffset 高位=0 表示门关
        if ((c.DoorIndex & 0x80) != 0 && (c.DoorOffset & 0x80) == 0) return false;
        return true;
    }
}
