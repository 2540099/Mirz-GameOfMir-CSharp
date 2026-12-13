using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DBServer.Common;

namespace DBServer
{
    /// <summary>
    /// TFileDB — 定长记录 + 索引文件的 DB 引擎，1:1 移植自 M2。
    /// 使用 Unsafe.SizeOf + MemoryMarshal 读写（托管布局），不用 Marshal。
    /// </summary>
    public class TFileDB
    {
        public const string IDXTITLE = "legend of mir database index file 2001/7";
        public const int SIZEOFTHUMAN = 456;
        public const int SIZEOFFDB = 4944;

        public static readonly object CSDBLock = new object();
        public static int CurLoading, ValidLoading, DeleteCount, MaxLoading;
        public static bool MirLoaded;

        private int CurIndex;
        private FileStream fhandle;
        private bool Updated;
        private int LatestRecordIndex;
        private double LatestUpdateTime;

        public FDBHeader DBHeader;
        public TQuickList MemIndexList = new TQuickList();
        public List<object> BlankList = new List<object>();
        public string DBFileName = "";
        public string IDXFileName = "";

        public Action<TFileDB> OnRefresh;

        public TFileDB(string flname)
        {
            CurIndex = 0;
            MirLoaded = false;
            DBFileName = flname;
            IDXFileName = flname + ".idx";
            CurLoading = 0;
            MaxLoading = 0;
            LatestRecordIndex = -1;
            if (LoadIndexs()) MirLoaded = true;
            else BuildIndex();
        }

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

        // ---- PackDouble / SolveDouble ----
        public static TDouble PackDouble(double d)
        {
            byte[] bytes = BitConverter.GetBytes(d);
            return new TDouble
            {
                d0 = BitConverter.ToInt32(bytes, 0),
                d1 = BitConverter.ToInt32(bytes, 4)
            };
        }

        public static double SolveDouble(TDouble td)
        {
            byte[] bytes = new byte[8];
            BitConverter.GetBytes(td.d0).CopyTo(bytes, 0);
            BitConverter.GetBytes(td.d1).CopyTo(bytes, 4);
            return BitConverter.ToDouble(bytes, 0);
        }

        public void LockDB() { System.Threading.Monitor.Enter(CSDBLock); }
        public void UnlockDB() { System.Threading.Monitor.Exit(CSDBLock); }

        // ---- 打开/关闭 ----
        public bool OpenRd()
        {
            LockDB();
            Updated = false;
            try
            {
                fhandle = new FileStream(DBFileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            }
            catch
            {
                fhandle = null;
            }
            if (fhandle != null)
            {
                ReadStruct(fhandle, out FDBHeader header);
                DBHeader = header;
                CurIndex = 0;
                return true;
            }
            return false;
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
                if (fhandle != null) ReadStruct(fhandle, out DBHeader);
            }
            else
            {
                try
                {
                    fhandle = new FileStream(DBFileName, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite);
                }
                catch { fhandle = null; }
                if (fhandle != null)
                {
                    var header = new FDBHeader();
                    header.Title.Value = "legend of mir database file 1999/1";
                    header.MaxCount = 0;
                    header.BlockSize = 0;
                    WriteStruct(fhandle, in header);
                }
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

        // ---- 索引构建 ----
        public void BuildIndex()
        {
            CurIndex = 0;
            MemIndexList.Clear();
            BlankList.Clear();
            CurLoading = 0;
            ValidLoading = 0;
            DeleteCount = 0;
            MaxLoading = 0;
            try
            {
                if (OpenWr())
                {
                    fhandle.Seek(0, SeekOrigin.Begin);
                    if (ReadStruct(fhandle, out FDBHeader header))
                    {
                        MaxLoading = header.MaxCount;
                        for (int i = 0; i < header.MaxCount; i++)
                        {
                            CurLoading++;
                            long curpos = SizeOf<FDBHeader>() + (long)i * SizeOf<FDBRecord>();
                            if (fhandle.Seek(curpos, SeekOrigin.Begin) == -1) break;
                            if (ReadStruct(fhandle, out FDBRecordInfo tmprcd))
                            {
                                if (!tmprcd.Deleted)
                                {
                                    if (tmprcd.Key.Value != "")
                                    {
                                        MemIndexList.AddObject(tmprcd.Key.Value, i);
                                        ValidLoading++;
                                    }
                                    else
                                    {
                                        BlankList.Add(i);
                                    }
                                }
                                else
                                {
                                    BlankList.Add(i);
                                    DeleteCount++;
                                }
                            }
                            else break;
                        }
                    }
                }
            }
            finally
            {
                Close();
            }

            MemIndexList.QuickSort();
            LatestRecordIndex = DBHeader.LastChangeRecordPosition;
            LatestUpdateTime = SolveDouble(DBHeader.LastChangeDateTime);
            MirLoaded = true;
        }

        public void Rebuild()
        {
            string tempfile = "Mir#$00.DB";
            if (File.Exists(tempfile)) File.Delete(tempfile);

            FileStream fh;
            try { fh = new FileStream(tempfile, FileMode.Create, FileAccess.ReadWrite); }
            catch { return; }

            int total = 0;
            try
            {
                if (OpenWr())
                {
                    fhandle.Seek(0, SeekOrigin.Begin);
                    if (ReadStruct(fhandle, out FDBHeader header))
                    {
                        WriteStruct(fh, in header);
                        while (true)
                        {
                            if (ReadStruct(fhandle, out FDBRecord rcd))
                            {
                                if (!rcd.Deleted)
                                {
                                    WriteStruct(fh, in rcd);
                                    total++;
                                }
                            }
                            else break;
                        }
                        header.MaxCount = total;
                        header.UpdateDateTime = PackDouble(DateTime.Now.ToOADate());
                        fh.Seek(0, SeekOrigin.Begin);
                        WriteStruct(fh, in header);
                    }
                }
            }
            finally
            {
                Close();
            }

            fh.Dispose();
            File.Copy(tempfile, DBFileName, true);
            File.Delete(tempfile);
        }

        public void SaveIndexs()
        {
            var IdxFileHeader = new FDBIndexHeader();
            IdxFileHeader.Title.Value = IDXTITLE;
            IdxFileHeader.IdxCount = MemIndexList.Count;
            IdxFileHeader.MaxCount = DBHeader.MaxCount;
            IdxFileHeader.BlankCount = BlankList.Count;
            IdxFileHeader.LastChangeRecordPosition = LatestRecordIndex;
            IdxFileHeader.LastChangeDateTime = PackDouble(LatestUpdateTime);

            FileStream f;
            try
            {
                f = File.Exists(IDXFileName)
                    ? new FileStream(IDXFileName, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)
                    : new FileStream(IDXFileName, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite);
            }
            catch { return; }

            WriteStruct(f, in IdxFileHeader);
            for (int i = 0; i < MemIndexList.Count; i++)
            {
                var IdxRcd = new FIndexRcd();
                IdxRcd.Key.Value = MemIndexList[i];
                IdxRcd.Position = (int)MemIndexList.Objects[i];
                WriteStruct(f, in IdxRcd);
            }
            for (int i = 0; i < BlankList.Count; i++)
            {
                int n = (int)BlankList[i];
                WriteStruct(f, in n);
            }
            f.Dispose();
        }

        public bool LoadIndexs()
        {
            bool result = false;
            var IdxFileHeader = new FDBIndexHeader();

            FileStream f;
            try
            {
                f = new FileStream(IDXFileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            }
            catch { return false; }

            if (ReadStruct(f, out IdxFileHeader))
            {
                if (IdxFileHeader.Title.Value == IDXTITLE)
                {
                    MemIndexList.Clear();
                    BlankList.Clear();
                    for (int i = 0; i < IdxFileHeader.IdxCount; i++)
                    {
                        if (ReadStruct(f, out FIndexRcd IdxRcd))
                        {
                            MemIndexList.AddObject(IdxRcd.Key.Value, IdxRcd.Position);
                        }
                        else break;
                    }
                    for (int i = 0; i < IdxFileHeader.BlankCount; i++)
                    {
                        int n;
                        if (ReadStruct(f, out n)) BlankList.Add(n);
                        else break;
                    }
                    LatestRecordIndex = IdxFileHeader.LastChangeRecordPosition;
                    LatestUpdateTime = SolveDouble(IdxFileHeader.LastChangeDateTime);
                    result = true;
                }
            }
            f.Dispose();
            return result;
        }

        // ---- 遍历 ----
        public int First() { CurIndex = 0; return CurIndex; }
        public int Next() { CurIndex++; return CurIndex; }
        public int Prior() { if (CurIndex >= 0) CurIndex--; return CurIndex; }

        // ---- 删除 ----
        private bool DeleteRecord(int index)
        {
            if (fhandle == null) return false;
            if (fhandle.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FDBRecord>() * index, SeekOrigin.Begin) != -1)
            {
                DateTime nowtime = DateTime.Now;
                LatestRecordIndex = index;
                LatestUpdateTime = nowtime.ToOADate();

                var rcdinfo = new FDBRecordInfo();
                rcdinfo.Deleted = true;
                rcdinfo.UpdateDateTime = PackDouble(nowtime.ToOADate());
                WriteStruct(fhandle, in rcdinfo);
                BlankList.Add(index);

                DBHeader.LastChangeRecordPosition = LatestRecordIndex;
                DBHeader.LastChangeDateTime = PackDouble(LatestUpdateTime);
                DBHeader.UpdateDateTime = PackDouble(DateTime.Now.ToOADate());
                fhandle.Seek(0, SeekOrigin.Begin);
                WriteStruct(fhandle, in DBHeader);
                Updated = true;
                return true;
            }
            return false;
        }

        public bool Delete(string uname)
        {
            int n = MemIndexList.FFind(uname);
            if (n >= 0)
            {
                if (DeleteRecord((int)MemIndexList.Objects[n]))
                {
                    MemIndexList.Delete(n);
                    return true;
                }
            }
            return false;
        }

        public bool DeleteIndex(int idx)
        {
            for (int i = 0; i < MemIndexList.Count; i++)
            {
                if ((int)MemIndexList.Objects[i] == idx)
                {
                    if (DeleteRecord((int)MemIndexList.Objects[i]))
                    {
                        MemIndexList.Delete(i);
                        return true;
                    }
                    break;
                }
            }
            return false;
        }

        public int GetRecordCount() => MemIndexList.Count;

        private bool ReadRecord(int index, out FDBRecord rcd)
        {
            rcd = default;
            if (fhandle == null) return false;
            if (fhandle.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FDBRecord>() * index, SeekOrigin.Begin) != -1)
            {
                ReadStruct(fhandle, out rcd);
                fhandle.Seek(-SizeOf<FDBRecord>(), SeekOrigin.Current);
                CurIndex = index;
                return true;
            }
            return false;
        }

        private bool WriteRecord(int index, FDBRecord rcd, bool asnew)
        {
            if (fhandle == null) return false;
            long rpos = SizeOf<FDBHeader>() + (long)SizeOf<FDBRecord>() * index;
            if (fhandle.Seek(rpos, SeekOrigin.Begin) != -1)
            {
                DateTime nowtime = DateTime.Now;
                LatestRecordIndex = index;
                LatestUpdateTime = nowtime.ToOADate();

                long opos = fhandle.Position;
                if (asnew)
                {
                    if (ReadStruct(fhandle, out FDBRecord rcd2))
                    {
                        if (!rcd2.Deleted && rcd2.Key.Value != "")
                            return false;
                    }
                }
                rcd.Deleted = false;
                rcd.UpdateDateTime = PackDouble(DateTime.Now.ToOADate());
                DBHeader.LastChangeRecordPosition = LatestRecordIndex;
                DBHeader.LastChangeDateTime = PackDouble(LatestUpdateTime);
                DBHeader.UpdateDateTime = PackDouble(DateTime.Now.ToOADate());
                fhandle.Seek(0, SeekOrigin.Begin);
                WriteStruct(fhandle, in DBHeader);
                fhandle.Seek(opos, SeekOrigin.Begin);
                WriteStruct(fhandle, in rcd);
                fhandle.Seek(-SizeOf<FDBRecord>(), SeekOrigin.Current);
                CurIndex = index;
                Updated = true;
                return true;
            }
            return false;
        }

        public int GetRecord(int index, out FDBRecord rcd)
        {
            int idx = (int)MemIndexList.Objects[index]!;
            if (ReadRecord(idx, out rcd)) return idx;
            return -1;
        }

        public bool GetRecordDr(int index, out FDBRecord rcd)
        {
            if (index >= 0) return ReadRecord(index, out rcd);
            rcd = default;
            return false;
        }

        public bool SetRecord(int index, FDBRecord rcd)
        {
            if (index < 0 || index >= MemIndexList.Count) return false;
            return WriteRecord((int)MemIndexList.Objects[index]!, rcd, false);
        }

        public bool AddRecord(FDBRecord rcd)
        {
            if (MemIndexList.FFind(rcd.Key.Value) >= 0) return false;

            FDBHeader oldheader = DBHeader;
            int rcdpos;
            if (BlankList.Count > 0)
            {
                rcdpos = (int)BlankList[0];
                BlankList.RemoveAt(0);
            }
            else
            {
                rcdpos = DBHeader.MaxCount;
                DBHeader.MaxCount++;
            }

            if (WriteRecord(rcdpos, rcd, true))
            {
                MemIndexList.QAddObject(rcd.Key.Value, rcdpos);
                return true;
            }
            DBHeader = oldheader;
            return false;
        }

        public int Find(string uname) => MemIndexList.FFind(uname);

        // ======================================================================
        // 时间戳设置
        // ======================================================================
        public bool SetRecordDate(int index, DateTime setdate)
        {
            if (fhandle == null) return false;
            long rpos = SizeOf<FDBHeader>() + (long)SizeOf<FDBRecord>() * index;
            if (fhandle.Seek(rpos, SeekOrigin.Begin) != -1)
            {
                long opos = fhandle.Position;
                if (ReadStruct(fhandle, out FDBRecordInfo rcdinfo))
                {
                    rcdinfo.UpdateDateTime = PackDouble(setdate.ToOADate());
                    fhandle.Seek(opos, SeekOrigin.Begin);
                    WriteStruct(fhandle, in rcdinfo);
                }
                Updated = true;
                return true;
            }
            return false;
        }

        public bool SetRecordTime(int index, DateTime settime)
        {
            if (index < 0 || index >= MemIndexList.Count) return false;
            return SetRecordDate((int)MemIndexList.Objects[index]!, settime);
        }

        // ======================================================================
        // 查询辅助
        // ======================================================================
        public int FindLike(string uname, List<string> flist)
        {
            flist.Clear();
            int count = 0;
            for (int i = 0; i < MemIndexList.Count; i++)
            {
                if (MemIndexList.Strings[i].IndexOf(uname, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    flist.Add(MemIndexList.Strings[i]);
                    count++;
                }
            }
            return count;
        }

        public bool FindRecord(string uname, out FDBRecord rcd)
        {
            rcd = default;
            int idx = Find(uname);
            if (idx < 0) return false;
            return GetRecordDr(idx, out rcd);
        }

        public void GetBlankList(List<string> blist)
        {
            blist.Clear();
            for (int i = 0; i < BlankList.Count; i++)
            {
                blist.Add(BlankList[i].ToString()!);
            }
        }

        // ======================================================================
        // 数据库时间
        // ======================================================================
        public DateTime GetDBUpdateDateTime()
        {
            return DateTime.FromOADate(SolveDouble(DBHeader.UpdateDateTime));
        }

        public void UpdateDBTime(string dbname)
        {
            // 简化实现
        }

        // ======================================================================
        // GetRcdFromFile — 从指定文件读取记录
        // ======================================================================
        public bool GetRcdFromFile(string dbfile, string uname, int idx, out FDBRecord rcd)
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
                    f.Seek((long)SizeOf<FDBRecord>() * idx, SeekOrigin.Begin);
                    return ReadStruct(f, out rcd);
                }
            }
            catch { return false; }
        }
    }
    public class TQuickList
    {
        public List<string> Strings = new List<string>();
        public List<object> Objects = new List<object>();

        public int Count => Strings.Count;
        public string this[int index] { get => Strings[index]; set => Strings[index] = value; }

        public void Clear() { Strings.Clear(); Objects.Clear(); }

        public void Add(string s) { Strings.Add(s); Objects.Add(0); }
        public void Add(string s, object obj) { Strings.Add(s); Objects.Add(obj); }
        public void AddObject(string s, object obj) { Strings.Add(s); Objects.Add(obj); }

        public void Delete(int index)
        {
            if (index >= 0 && index < Strings.Count)
            {
                Strings.RemoveAt(index);
                Objects.RemoveAt(index);
            }
        }

        public int FFind(string s)
        {
            for (int i = 0; i < Strings.Count; i++)
            {
                if (string.Compare(Strings[i], s, true) == 0) return i;
            }
            return -1;
        }

        public void QAddObject(string s, object obj)
        {
            // 简化：直接追加，不做有序插入
            Strings.Add(s);
            Objects.Add(obj);
        }

        public void QuickSort()
        {
            // 简化：按字符串排序
            var combined = new List<(string s, object o)>();
            for (int i = 0; i < Strings.Count; i++)
                combined.Add((Strings[i], Objects[i]));
            combined.Sort((a, b) => string.Compare(a.s, b.s, true));
            Strings.Clear();
            Objects.Clear();
            foreach (var item in combined)
            {
                Strings.Add(item.s);
                Objects.Add(item.o);
            }
        }
    }
}
