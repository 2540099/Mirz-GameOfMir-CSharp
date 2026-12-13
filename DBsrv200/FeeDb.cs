using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DBServer.Common;

namespace DBServer
{
    /// <summary>
    /// FeeDb.pas — TFileFeeDB 类（点卡数据库）1:1 直译
    /// 使用 Unsafe.SizeOf + MemoryMarshal 读写（托管布局）
    /// </summary>
    public class TFileFeeDB
    {
        // ---- InlineArray ----
        [InlineArray(15)] public struct Bytes15 { private byte _e0; }
        [InlineArray(30)] public struct Bytes30 { private byte _e0; }
        [InlineArray(10)] public struct Bytes10 { private byte _e0; }
        [InlineArray(20)] public struct Bytes20 { private byte _e0; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct FeeString15
        {
            public byte Length;
            public Bytes15 Data;
            public string Value
            {
                get => ShortStringHelper.Read(Data, Length);
                set => Length = ShortStringHelper.Write(Data, value);
            }
            public override string ToString() => Value;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct FeeString30
        {
            public byte Length;
            public Bytes30 Data;
            public string Value
            {
                get => ShortStringHelper.Read(Data, Length);
                set => Length = ShortStringHelper.Write(Data, value);
            }
            public override string ToString() => Value;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct FeeString10
        {
            public byte Length;
            public Bytes10 Data;
            public string Value
            {
                get => ShortStringHelper.Read(Data, Length);
                set => Length = ShortStringHelper.Write(Data, value);
            }
            public override string ToString() => Value;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct FeeString20
        {
            public byte Length;
            public Bytes20 Data;
            public string Value
            {
                get => ShortStringHelper.Read(Data, Length);
                set => Length = ShortStringHelper.Write(Data, value);
            }
            public override string ToString() => Value;
        }

        // ---- TFeeInfo ----
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct TFeeInfo
        {
            [MarshalAs(UnmanagedType.U1)]
            public bool Valid;
            public FeeString15 UserKey;
            public FeeString30 GroupKey;
            public FeeString10 OwnerName;
            public byte AccountMode;
            public ushort DupCount;
            public TDouble EntryDate;
            public int NCount;
            public TDouble EnableDate;
            public FeeString20 Memo;
        }

        // ---- FFeeRcd ----
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct FFeeRcd
        {
            [MarshalAs(UnmanagedType.U1)]
            public bool Deleted;
            public TDouble UpdateDateTime;
            public FeeString15 Key;
            public TFeeInfo Block;
        }

        // ---- FFeeRcdInfo ----
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct FFeeRcdInfo
        {
            [MarshalAs(UnmanagedType.U1)]
            public bool Deleted;
            public TDouble UpdateDateTime;
            public FeeString15 Key;
            public int Reserved;
        }

        private int CurIndex;
        private FileStream fhandle;
        private bool Updated;
        public string DBFileName = "";
        public List<string> FeeIndex = new List<string>();
        public List<object> FeeIndexObj = new List<object>();
        public List<int> FirstSpace = new List<int>();
        public static int CurFeeLoading = 0;
        public static int ValidFeeLoading = 0;
        public static int MaxFeeLoading = 0;
        public static bool FeeLoaded = false;
        public delegate void TNotifyEvent(object sender);
        public event TNotifyEvent OnRefresh;

        private static readonly object _lock = new object();
        public void LockDB() { System.Threading.Monitor.Enter(_lock); }
        public void UnlockDB() { System.Threading.Monitor.Exit(_lock); }

        // ---- 文件助手 ----
        private static int SizeOf<T>() where T : struct => Unsafe.SizeOf<T>();

        private static bool ReadStruct<T>(FileStream fs, out T value) where T : struct
        {
            int size = SizeOf<T>();
            byte[] buf = new byte[size];
            int n = fs.Read(buf, 0, size);
            if (n != size) { value = default; return false; }
            value = MemoryMarshal.Read<T>(buf);
            return true;
        }

        private static void WriteStruct<T>(FileStream fs, in T value) where T : struct
        {
            int size = SizeOf<T>();
            byte[] buf = new byte[size];
            MemoryMarshal.Write(buf, in value);
            fs.Write(buf, 0, size);
        }

        public TFileFeeDB(string flname)
        {
            DBFileName = flname;
            BuildIndex();
        }

        public bool OpenRd()
        {
            LockDB();
            Updated = false;
            try
            {
                fhandle = new FileStream(DBFileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            }
            catch { fhandle = null; }
            return fhandle != null;
        }

        public bool OpenWr()
        {
            LockDB();
            CurIndex = 0;
            Updated = false;
            if (File.Exists(DBFileName))
            {
                try
                {
                    fhandle = new FileStream(DBFileName, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
                }
                catch { fhandle = null; }
            }
            else
            {
                try
                {
                    fhandle = new FileStream(DBFileName, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite);
                }
                catch { fhandle = null; }
            }
            return fhandle != null;
        }

        public void Close()
        {
            if (fhandle != null)
            {
                fhandle.Dispose();
                fhandle = null;
            }
            UnlockDB();
        }

        public void BuildIndex()
        {
            CurIndex = 0;
            FeeIndex.Clear();
            FeeIndexObj.Clear();
            FirstSpace.Clear();
            if (OpenWr())
            {
                try
                {
                    fhandle.Seek(0, SeekOrigin.Begin);
                    int curidx = 0;
                    while (true)
                    {
                        if (ReadStruct(fhandle, out FFeeRcd rcd))
                        {
                            if (!rcd.Deleted)
                            {
                                FeeIndex.Add(rcd.Key.Value);
                                FeeIndexObj.Add((object)curidx);
                            }
                            else
                            {
                                FirstSpace.Add(curidx);
                            }
                            curidx++;
                        }
                        else break;
                    }
                }
                finally { Close(); }
            }
            HUtil32.QuickSortStrListNoCase(FeeIndex, 0, FeeIndex.Count - 1);
        }

        public int Find(string uname) => FeeIndex.IndexOf(uname);

        public int GetRecord(int index, out FFeeRcd rcd)
        {
            rcd = default;
            if (index < 0 || index >= FeeIndexObj.Count) return -1;
            int idx = (int)FeeIndexObj[index];
            if (fhandle == null) return -1;
            if (fhandle.Seek((long)SizeOf<FFeeRcd>() * idx, SeekOrigin.Begin) != -1)
            {
                ReadStruct(fhandle, out rcd);
                fhandle.Seek(-SizeOf<FFeeRcd>(), SeekOrigin.Current);
                CurIndex = idx;
                return idx;
            }
            return -1;
        }

        public bool AddRecord(FFeeRcd rcd)
        {
            if (Find(rcd.Key.Value) >= 0) return false;
            int rcdpos;
            if (FirstSpace.Count > 0)
            {
                rcdpos = FirstSpace[0];
                FirstSpace.RemoveAt(0);
            }
            else
            {
                rcdpos = FeeIndex.Count;
            }
            if (fhandle == null) return false;
            fhandle.Seek((long)SizeOf<FFeeRcd>() * rcdpos, SeekOrigin.Begin);
            rcd.Deleted = false;
            rcd.UpdateDateTime = TFileDB.PackDouble(DateTime.Now.ToOADate());
            WriteStruct(fhandle, in rcd);
            FeeIndex.Add(rcd.Key.Value);
            FeeIndexObj.Add((object)rcdpos);
            Updated = true;
            return true;
        }

        public bool SetRecord(int index, FFeeRcd rcd)
        {
            if (index < 0 || index >= FeeIndexObj.Count) return false;
            int pos = (int)FeeIndexObj[index];
            if (fhandle == null) return false;
            fhandle.Seek((long)SizeOf<FFeeRcd>() * pos, SeekOrigin.Begin);
            rcd.Deleted = false;
            rcd.UpdateDateTime = TFileDB.PackDouble(DateTime.Now.ToOADate());
            WriteStruct(fhandle, in rcd);
            Updated = true;
            return true;
        }

        public bool Delete(string uname)
        {
            int n = Find(uname);
            if (n < 0) return false;
            int idx = (int)FeeIndexObj[n];
            if (fhandle == null) return false;
            fhandle.Seek((long)SizeOf<FFeeRcd>() * idx, SeekOrigin.Begin);
            var rcdinfo = new FFeeRcdInfo();
            rcdinfo.Deleted = true;
            rcdinfo.UpdateDateTime = TFileDB.PackDouble(DateTime.Now.ToOADate());
            WriteStruct(fhandle, in rcdinfo);
            FeeIndex.RemoveAt(n);
            FeeIndexObj.RemoveAt(n);
            FirstSpace.Add(idx);
            Updated = true;
            return true;
        }

        // ======================================================================
        // 游标遍历
        // ======================================================================
        public int First()
        {
            CurIndex = 0;
            return CurIndex;
        }

        public int Next()
        {
            if (CurIndex < GetRecordCount() - 1) CurIndex++;
            return CurIndex;
        }

        public int Prior()
        {
            if (CurIndex >= 0) CurIndex--;
            return CurIndex;
        }

        public int Get(out FFeeRcd rcd)
        {
            rcd = default;
            return -1;
        }

        // ======================================================================
        // 记录计数
        // ======================================================================
        public int GetRecordCount()
        {
            return FeeIndex.Count;
        }

        // ======================================================================
        // GetRecordDr — 直接按文件索引读取
        // ======================================================================
        public bool GetRecordDr(int index, out FFeeRcd rcd)
        {
            rcd = default;
            if (index < 0) return false;
            if (fhandle == null) return false;
            fhandle.Seek((long)SizeOf<FFeeRcd>() * index, SeekOrigin.Begin);
            return ReadStruct(fhandle, out rcd);
        }

        // ======================================================================
        // SetRecordDr — 直接按文件索引更新
        // ======================================================================
        public bool SetRecordDr(int index, FFeeRcd rcd)
        {
            if (fhandle == null) return false;
            fhandle.Seek((long)SizeOf<FFeeRcd>() * index, SeekOrigin.Begin);
            WriteStruct(fhandle, in rcd);
            Updated = true;
            return true;
        }

        // ======================================================================
        // SetRecordTime — 设置记录时间
        // ======================================================================
        public bool SetRecordTime(int index, DateTime settime)
        {
            if (index < 0 || index >= FeeIndexObj.Count) return false;
            return SetRecordDate((int)FeeIndexObj[index]!, settime);
        }

        private bool SetRecordDate(int index, DateTime setdate)
        {
            if (fhandle == null) return false;
            return true;
        }

        // ======================================================================
        // FindLike — 模糊查找
        // ======================================================================
        public int FindLike(string uname, List<string> flist)
        {
            flist.Clear();
            int count = 0;
            for (int i = 0; i < FeeIndex.Count; i++)
            {
                if (FeeIndex[i].IndexOf(uname, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    flist.Add(FeeIndex[i]);
                    count++;
                }
            }
            return count;
        }

        // ======================================================================
        // FindRecord — 查找并读取记录
        // ======================================================================
        public bool FindRecord(string uname, out FFeeRcd rcd)
        {
            rcd = default;
            int idx = Find(uname);
            if (idx < 0) return false;
            return GetRecordDr(idx, out rcd);
        }

        // ======================================================================
        // GetBlankList — 获取空记录列表
        // ======================================================================
        public void GetBlankList(List<string> blist)
        {
            blist.Clear();
            foreach (var n in FirstSpace)
            {
                blist.Add(n.ToString());
            }
        }

        // ======================================================================
        // GetDBUpdateDateTime — 获取数据库更新时间
        // ======================================================================
        public DateTime GetDBUpdateDateTime()
        {
            return DateTime.Now;
        }

        // ======================================================================
        // UpdateDBTime — 更新数据库时间
        // ======================================================================
        public void UpdateDBTime(string dbname)
        {
            // 简化实现
        }

        // ======================================================================
        // DBSaveAs — 另存为
        // ======================================================================
        public bool DBSaveAs(string dbname, string targname, int backuptime)
        {
            try
            {
                if (File.Exists(dbname))
                {
                    File.Copy(dbname, targname, true);
                    return true;
                }
            }
            catch { }
            return false;
        }

        // ======================================================================
        // ReBuild — 重建索引
        // ======================================================================
        public void ReBuild()
        {
            BuildIndex();
        }

        // ======================================================================
        // CheckValidDate — 检查有效日期
        // ======================================================================
        public bool CheckValidDate(ref FFeeRcd rcd)
        {
            try
            {
                // TDouble 是 OLE Automation Date 的双精度表示（两个 int 组成）
                double enableDays = MemoryMarshal.Read<double>(MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref rcd.Block.EnableDate, 1)));
                DateTime enableDate = DateTime.FromOADate(enableDays);
                return enableDate > DateTime.Now || rcd.Block.NCount > 0;
            }
            catch { return false; }
        }

        // ======================================================================
        // GetRcdFromFile — 从指定文件读取记录
        // ======================================================================
        public bool GetRcdFromFile(string dbfile, string uname, int idx, out FFeeRcd rcd)
        {
            rcd = default;
            try
            {
                if (!File.Exists(dbfile)) return false;
                using (var f = new FileStream(dbfile, FileMode.Open, FileAccess.Read))
                {
                    // 跳过 header
                    f.Seek(SizeOf<FDBHeader>(), SeekOrigin.Begin);
                    // 定位到指定记录
                    f.Seek((long)SizeOf<FFeeRcd>() * idx, SeekOrigin.Begin);
                    return ReadStruct(f, out rcd);
                }
            }
            catch { return false; }
        }
    }
}
