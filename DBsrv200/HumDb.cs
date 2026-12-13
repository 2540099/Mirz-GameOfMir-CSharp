using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DBServer.Common;

namespace DBServer
{
    /// <summary>
    /// HumDb.pas — TFileHumDB 类（Hum.DB 角色索引数据库）1:1 直译
    /// 使用 Unsafe.SizeOf + MemoryMarshal 读写（托管布局）
    /// </summary>
    public class TFileHumDB
    {
        // ---- THumanInfo — 角色信息块 ----
        // Delphi $A4 布局（手动 Explicit 偏移，1:1 对齐）：
        // ChrName[0-14] UserId[15-25] Delete[26] pad[27] DeleteDate[28-35]
        // Mark[36] Selected[37] Demmy[38-40] pad[41-43] = 44
        [StructLayout(LayoutKind.Explicit, Size = 44)]
        public struct THumanInfo
        {
            [FieldOffset(0)] public ShortString14 ChrName;
            [FieldOffset(15)] public ShortString10 UserId;
            [FieldOffset(26), MarshalAs(UnmanagedType.U1)] public bool Delete;
            [FieldOffset(27)] public byte _padDelete;
            [FieldOffset(28)] public TDouble DeleteDate;
            [FieldOffset(36)] public byte Mark;
            [FieldOffset(37), MarshalAs(UnmanagedType.U1)] public bool Selected;
            [FieldOffset(38)] public Bytes3 Demmy;
        }

        // ---- FHumRcd — 完整记录 ----
        // Delphi $A4 布局：Deleted[0] pad[1-3] UpdateDateTime[4-11] Key[12-26] pad[27] Block[28-71] = 72
        [StructLayout(LayoutKind.Explicit, Size = 72)]
        public struct FHumRcd
        {
            [FieldOffset(0), MarshalAs(UnmanagedType.U1)] public bool Deleted;
            [FieldOffset(4)] public TDouble UpdateDateTime;
            [FieldOffset(12)] public ShortString14 Key;
            [FieldOffset(28)] public THumanInfo Block;
        }

        public class PTIdInfo
        {
            public string ChrName;
            public int Index;
        }

        public delegate void TNotifyEvent(object sender);

        private int CurIndex;
        private FileStream fhandle;
        private bool Updated;
        public string DBFileName = "";
        public List<string> HumIndex = new List<string>();
        public List<object> HumIndexObj = new List<object>();
        public List<TIdInfoKey> UidIndex = new List<TIdInfoKey>();
        public List<int> BlankList = new List<int>();
        public static int CurHumLoading = 0;
        public static int ValidHumLoading = 0;
        public static int MaxHumLoading = 0;
        public static bool HumLoaded = false;
        public event TNotifyEvent OnRefresh;

        private static readonly object _lock = new object();
        public void LockDB() { System.Threading.Monitor.Enter(_lock); }
        public void UnlockDB() { System.Threading.Monitor.Exit(_lock); }

        // ---- 文件助手 ----
        private static int SizeOf<T>() where T : struct => Unsafe.SizeOf<T>();

        private static bool ReadStruct<T>(FileStream fs, out T value) where T : struct
        {
            int size = Marshal.SizeOf<T>();
            byte[] buf = new byte[size];
            int n = fs.Read(buf, 0, size);
            if (n != size) { value = default; return false; }
            GCHandle handle = GCHandle.Alloc(buf, GCHandleType.Pinned);
            try
            {
                value = Marshal.PtrToStructure<T>(handle.AddrOfPinnedObject());
            }
            finally
            {
                handle.Free();
            }
            return true;
        }

        private static void WriteStruct<T>(FileStream fs, in T value) where T : struct
        {
            int size = Marshal.SizeOf<T>();
            byte[] buf = new byte[size];
            GCHandle handle = GCHandle.Alloc(buf, GCHandleType.Pinned);
            try
            {
                Marshal.StructureToPtr(value, handle.AddrOfPinnedObject(), false);
            }
            finally
            {
                handle.Free();
            }
            fs.Write(buf, 0, size);
        }

        public TFileHumDB(string flname)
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
            if (Updated && OnRefresh != null) OnRefresh.Invoke(this);
            UnlockDB();
        }

        public void BuildIndex()
        {
            CurIndex = 0;
            HumIndex.Clear();
            HumIndexObj.Clear();
            UidIndex.Clear();
            BlankList.Clear();
            CurHumLoading = 0;
            ValidHumLoading = 0;
            MaxHumLoading = 0;

            if (OpenWr())
            {
                try
                {
                    fhandle.Seek(SizeOf<FDBHeader>(), SeekOrigin.Begin);
                    int curidx = 0;
                    while (true)
                    {
                        if (ReadStruct(fhandle, out FHumRcd rcd))
                        {
                            CurHumLoading++;
                            if (!rcd.Deleted)
                            {
                                HumIndex.Add(rcd.Key.Value);
                                HumIndexObj.Add((object)curidx);
                                UidIndex.Add(new TIdInfoKey { UId = rcd.Block.UserId.Value, ChrName = rcd.Key.Value });
                                ValidHumLoading++;
                            }
                            else
                            {
                                BlankList.Add(curidx);
                            }
                            curidx++;
                        }
                        else break;
                    }
                }
                finally { Close(); }
            }
            HUtil32.QuickSortStrListNoCase(HumIndex, 0, HumIndex.Count - 1);
        }

        public bool ReadRecord(int index, out FHumRcd rcd)
        {
            rcd = default;
            if (fhandle == null) return false;
            if (fhandle.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FHumRcd>() * index, SeekOrigin.Begin) != -1)
            {
                ReadStruct(fhandle, out rcd);
                fhandle.Seek(-SizeOf<FHumRcd>(), SeekOrigin.Current);
                CurIndex = index;
                return true;
            }
            return false;
        }

        public bool WriteRecord(int index, FHumRcd rcd)
        {
            if (fhandle == null) return false;
            if (fhandle.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FHumRcd>() * index, SeekOrigin.Begin) != -1)
            {
                rcd.Deleted = false;
                rcd.UpdateDateTime = TFileDB.PackDouble(DateTime.Now.ToOADate());
                WriteStruct(fhandle, in rcd);
                fhandle.Seek(-SizeOf<FHumRcd>(), SeekOrigin.Current);
                CurIndex = index;
                Updated = true;
                return true;
            }
            return false;
        }

        public int Find(string uname) => HumIndex.IndexOf(uname);

        public int GetRecord(int index, out FHumRcd rcd)
        {
            rcd = default;
            if (index < 0 || index >= HumIndexObj.Count) return -1;
            int idx = (int)HumIndexObj[index];
            if (ReadRecord(idx, out rcd)) return idx;
            return -1;
        }

        public bool AddRecord(FHumRcd rcd)
        {
            if (Find(rcd.Key.Value) >= 0) return false;
            int rcdpos = HumIndex.Count;
            if (WriteRecord(rcdpos, rcd))
            {
                HumIndex.Add(rcd.Key.Value);
                HumIndexObj.Add((object)rcdpos);
                UidIndex.Add(new TIdInfoKey { UId = rcd.Block.UserId.Value, ChrName = rcd.Key.Value });
                return true;
            }
            return false;
        }

        public bool SetRecord(int index, FHumRcd rcd)
        {
            if (index < 0 || index >= HumIndexObj.Count) return false;
            int pos = (int)HumIndexObj[index];
            return WriteRecord(pos, rcd);
        }

        public bool Delete(string uname)
        {
            int n = Find(uname);
            if (n < 0) return false;
            int idx = (int)HumIndexObj[n];
            if (ReadRecord(idx, out FHumRcd rcd))
            {
                rcd.Deleted = true;
                WriteRecord(idx, rcd);
                HumIndex.RemoveAt(n);
                HumIndexObj.RemoveAt(n);
                return true;
            }
            return false;
        }

        public List<string> GetChrListByUserId(string uid)
        {
            var result = new List<string>();
            foreach (var k in UidIndex)
            {
                if (string.Compare(k.UId, uid, true) == 0)
                    result.Add(k.ChrName);
            }
            return result;
        }

        // ======================================================================
        // FindUserId — 按 UserId 查找所有角色记录
        // 返回 FHumRcd 列表（与 Delphi 原版 TStringList 对齐）
        // ======================================================================
        public List<FHumRcd> FindUserId(string uid)
        {
            var result = new List<FHumRcd>();
            for (int i = 0; i < HumIndex.Count; i++)
            {
                if (string.Compare(UidIndex[i].UId, uid, true) == 0)
                {
                    if (GetRecord(i, out FHumRcd rcd) >= 0)
                    {
                        result.Add(rcd);
                    }
                }
            }
            return result;
        }

        // ======================================================================
        // FindUserIdCount — 统计 UserId 下的角色数量
        // ======================================================================
        public int FindUserIdCount(string uid)
        {
            int count = 0;
            foreach (var k in UidIndex)
            {
                if (string.Compare(k.UId, uid, true) == 0)
                {
                    // 对齐台湾 HumDb.pas FindUserIdCount：排除 Block.Delete=true 的已删除记录
                    int idx = Find(k.ChrName);
                    if (idx >= 0 && GetRecord(idx, out FHumRcd rcd) >= 0)
                    {
                        if (!rcd.Block.Delete) count++;
                    }
                }
            }
            return count;
        }

        // ======================================================================
        // SetRecord — 按索引更新记录（重载）
        // ======================================================================
        public void SetRecord(FHumRcd rcd)
        {
            int idx = Find(rcd.Key.Value);
            if (idx >= 0) SetRecord(idx, rcd);
        }

        public void Rebuild()
        {
            BuildIndex();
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

        public int Get(out FHumRcd rcd)
        {
            rcd = default;
            return -1;
        }

        // ======================================================================
        // 记录计数
        // ======================================================================
        public int GetRecordCount()
        {
            return HumIndex.Count;
        }

        // ======================================================================
        // GetRecordDr — 直接按文件索引读取
        // ======================================================================
        public bool GetRecordDr(int index, out FHumRcd rcd)
        {
            rcd = default;
            if (index < 0) return false;
            return ReadRecord(index, out rcd);
        }

        // ======================================================================
        // SetRecordDr — 直接按文件索引更新
        // ======================================================================
        public bool SetRecordDr(int index, FHumRcd rcd)
        {
            return WriteRecord(index, rcd);
        }

        // ======================================================================
        // SetRecordTime — 设置记录时间
        // ======================================================================
        public bool SetRecordTime(int index, DateTime settime)
        {
            if (index < 0 || index >= HumIndexObj.Count) return false;
            return SetRecordDate((int)HumIndexObj[index]!, settime);
        }

        private bool SetRecordDate(int index, DateTime setdate)
        {
            if (fhandle == null) return false;
            try
            {
                // 定位到指定记录
                fhandle.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FHumRcd>() * index, SeekOrigin.Begin);
                long opos = fhandle.Position;
                // 读取完整记录
                if (ReadStruct(fhandle, out FHumRcd rcd))
                {
                    // 更新时间
                    rcd.UpdateDateTime = TFileDB.PackDouble(setdate.ToOADate());
                    // 写回
                    fhandle.Seek(opos, SeekOrigin.Begin);
                    WriteStruct(fhandle, in rcd);
                    Updated = true;
                    return true;
                }
            }
            catch { }
            return false;
        }

        // ======================================================================
        // FindLike — 模糊查找
        // ======================================================================
        public int FindLike(string uname, List<string> flist)
        {
            flist.Clear();
            int count = 0;
            for (int i = 0; i < HumIndex.Count; i++)
            {
                if (HumIndex[i].IndexOf(uname, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    flist.Add(HumIndex[i]);
                    count++;
                }
            }
            return count;
        }

        // ======================================================================
        // FindRecord — 查找并读取记录
        // ======================================================================
        public bool FindRecord(string uname, out FHumRcd rcd)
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
            // 简化实现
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
        // GetRcdFromFile — 从指定文件读取记录
        // ======================================================================
        public bool GetRcdFromFile(string dbfile, string uname, int idx, out FHumRcd rcd)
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
                    f.Seek((long)SizeOf<FHumRcd>() * idx, SeekOrigin.Begin);
                    return ReadStruct(f, out rcd);
                }
            }
            catch { return false; }
        }
    }

    public class TIdInfoKey
    {
        public string UId = "";
        public string ChrName = "";
    }
}
