using System;
using System.IO;
using System.Runtime.InteropServices;
using Mir200.Common;
using Mir200.Compat;

namespace Mir200.Forms
{
    /// <summary>
    /// LocalDB.pas 1370-2172：市场库存 / 物价 / 升级清单的二进制 DB 读写。
    ///
    /// 【事实】原文用的是 `FileOpen/FileRead/FileWrite/FileClose`：
    ///   - 文件不存在 → `FileOpen` 返回 -1，函数返回 -1；
    ///   - `FileCreate` 会截断，但 `FileOpen(fmOpenWrite)` **不截断**：
    ///     重写较短的文件时尾部旧数据会残留（读取方只看 header 里的 RecordCount，所以无影响）。
    ///     本实现用 `FileMode.Open` + Seek(0) 复现这一行为。
    /// </summary>
    public partial class TFrmDB
    {
        public const string MARKETDEFDIR = "Market_Def\\";
        public const string MARKETSAVEDDIR = ".\\Envir\\Market_Saved\\";
        public const string MARKETPRICESDIR = ".\\Envir\\Market_Prices\\";
        public const string MARKETUPGRADEDIR = ".\\Envir\\Market_Upg\\";
        public const string NPCDEFDIR = "Npc_def\\";

        /// <summary>TGoodsHeader：4 字节 RecordCount + 252 个整数占位 = 1012 字节。</summary>
        public const int GOODS_HEADER_SIZE = 4 + 252 * 4;

        /// <summary>TPricesInfo 的磁盘布局（ushort + int，按 4 对齐 → 8 字节）。</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct TPricesInfoRaw
        {
            public ushort Index;
            public int SellPrice;
        }

        /// <summary>
        /// TUpgradeInfo 的磁盘布局（Delphi 默认对齐）：
        /// UserName[15] + TUserItem(40, packed) + 4×byte → 59，
        /// TDateTime 按 8 对齐补 5 → 64，+8 = 72，longword = 76，整体按 8 取整 → **80 字节**。
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct TUpgradeInfoRaw
        {
            public ShortString14 UserName;
            public TUserItem uitem;
            public byte updc;
            public byte upsc;
            public byte upmc;
            public byte durapoint;
            public double readydate;
            public uint readycount;
        }

        // ------------------------------------------------------------------
        // 打开文件：等价 FileOpen
        // ------------------------------------------------------------------
        private static FileStream OpenRead(string path)
        {
            try
            {
                if (!File.Exists(Compat.Ansi.RealPath(path))) return null;
                return new FileStream(Compat.Ansi.RealPath(path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            }
            catch { return null; }
        }

        private static FileStream OpenWrite(string path)
        {
            try
            {
                if (File.Exists(Compat.Ansi.RealPath(path)))
                {
                    // 【原文】fmOpenWrite：不截断，从 0 开始覆盖
                    var fs = new FileStream(Compat.Ansi.RealPath(path), FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
                    fs.Seek(0, SeekOrigin.Begin);
                    return fs;
                }
                return new FileStream(Compat.Ansi.RealPath(path), FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite);
            }
            catch { return null; }
        }

        private static void WriteHeader(Stream s, int recordCount)
        {
            byte[] h = new byte[GOODS_HEADER_SIZE];
            BitConverter.GetBytes(recordCount).CopyTo(h, 0);
            s.Write(h, 0, h.Length);
        }

        private static bool ReadHeader(Stream s, out int recordCount)
        {
            byte[] h = new byte[GOODS_HEADER_SIZE];
            recordCount = 0;
            int read = 0;
            while (read < h.Length)
            {
                int n = s.Read(h, read, h.Length - read);
                if (n <= 0) break;
                read += n;
            }
            if (read != h.Length) return false;
            recordCount = BitConverter.ToInt32(h, 0);
            return true;
        }

        // ------------------------------------------------------------------
        // LoadMarketSavedGoods（LocalDB.pas 1997）
        // 【事实】分组判据是"和 list[0].Index 相同"，不是和上一条相同：
        //        序列 A,B,A 会切成 3 组。
        // ------------------------------------------------------------------
        public static int LoadMarketSavedGoods(TMerchant merchant, string marketname)
        {
            string flname = MARKETSAVEDDIR + marketname + ".sav";
            var fs = OpenRead(flname);
            if (fs == null) return -1;
            using (fs)
            {
                if (!ReadHeader(fs, out int recordCount)) return -1;
                TList list = null;
                for (int i = 0; i < recordCount; i++)
                {
                    if (!StructIO.Read<TUserItem>(fs, out TUserItem ui)) break;
                    var pu = new TUserItemRef { Value = ui };
                    if (list == null)
                    {
                        list = new TList();
                        list.Add(pu);
                    }
                    else
                    {
                        if (((TUserItemRef)list[0]).Value.Index == pu.Value.Index)
                        {
                            list.Add(pu);
                        }
                        else
                        {
                            merchant.GoodsList.Add(list);
                            list = new TList();
                            list.Add(pu);
                        }
                    }
                }
                if (list != null)
                    merchant.GoodsList.Add(list);
                return 1;
            }
        }

        /// <summary>WriteMarketSavedGoods（2040）。</summary>
        public static int WriteMarketSavedGoods(TMerchant merchant, string marketname)
        {
            string flname = MARKETSAVEDDIR + marketname + ".sav";
            var fs = OpenWrite(flname);
            if (fs == null) return -1;
            using (fs)
            {
                int total = 0;
                for (int i = 0; i < merchant.GoodsList.Count; i++)
                    total += ((TList)merchant.GoodsList[i]).Count;

                WriteHeader(fs, total);
                for (int i = 0; i < merchant.GoodsList.Count; i++)
                {
                    var list = (TList)merchant.GoodsList[i];
                    for (int k = 0; k < list.Count; k++)
                    {
                        var pu = (TUserItemRef)list[k];
                        StructIO.Write(fs, in pu.Value);
                    }
                }
                return 1;
            }
        }

        /// <summary>LoadMarketPrices（2073）。</summary>
        public static int LoadMarketPrices(TMerchant merchant, string marketname)
        {
            string flname = MARKETPRICESDIR + marketname + ".prc";
            var fs = OpenRead(flname);
            if (fs == null) return -1;
            using (fs)
            {
                if (!ReadHeader(fs, out int recordCount)) return -1;
                for (int i = 0; i < recordCount; i++)
                {
                    if (!StructIO.Read<TPricesInfoRaw>(fs, out var raw)) break;
                    merchant.PriceList.Add(new TPricesInfo { Index = raw.Index, SellPrice = raw.SellPrice });
                }
                return 1;
            }
        }

        /// <summary>WriteMarketPrices（2101）。</summary>
        public static int WriteMarketPrices(TMerchant merchant, string marketname)
        {
            string flname = MARKETPRICESDIR + marketname + ".prc";
            var fs = OpenWrite(flname);
            if (fs == null) return -1;
            using (fs)
            {
                WriteHeader(fs, merchant.PriceList.Count);
                for (int i = 0; i < merchant.PriceList.Count; i++)
                {
                    var pi = (TPricesInfo)merchant.PriceList[i];
                    var raw = new TPricesInfoRaw { Index = pi.Index, SellPrice = pi.SellPrice };
                    StructIO.Write(fs, in raw);
                }
                return 1;
            }
        }

        /// <summary>
        /// LoadMarketUpgradeInfos（2124）。
        /// 【事实】读入后 `readycount := 0`（原文如此），所以重登后升级计时会重新开始。
        /// </summary>
        public static int LoadMarketUpgradeInfos(string marketname, TList upglist)
        {
            string flname = MARKETUPGRADEDIR + marketname + ".upg";
            var fs = OpenRead(flname);
            if (fs == null) return -1;
            using (fs)
            {
                if (!StructIO.Read<int>(fs, out int count)) return -1;
                for (int i = 0; i < count; i++)
                {
                    if (!StructIO.Read<TUpgradeInfoRaw>(fs, out var raw)) break;
                    upglist.Add(new TUpgradeInfo
                    {
                        UserName = raw.UserName,
                        uitem = raw.uitem,
                        updc = raw.updc,
                        upsc = raw.upsc,
                        upmc = raw.upmc,
                        durapoint = raw.durapoint,
                        readydate = raw.readydate,
                        readycount = 0,
                    });
                }
                return 1;
            }
        }

        /// <summary>WriteMarketUpgradeInfos（2153）。</summary>
        public static int WriteMarketUpgradeInfos(string marketname, TList upglist)
        {
            string flname = MARKETUPGRADEDIR + marketname + ".upg";
            var fs = OpenWrite(flname);
            if (fs == null) return -1;
            using (fs)
            {
                StructIO.Write(fs, upglist.Count);
                for (int i = 0; i < upglist.Count; i++)
                {
                    var up = (TUpgradeInfo)upglist[i];
                    var raw = new TUpgradeInfoRaw
                    {
                        UserName = up.UserName,
                        uitem = up.uitem,
                        updc = up.updc,
                        upsc = up.upsc,
                        upmc = up.upmc,
                        durapoint = up.durapoint,
                        readydate = up.readydate,
                        readycount = up.readycount,
                    };
                    StructIO.Write(fs, in raw);
                }
                return 1;
            }
        }
    }
}
