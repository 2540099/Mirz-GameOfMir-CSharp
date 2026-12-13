// IDDB.pas — TFileIDDB 账号数据库 1:1 直译
//
// 对应 Delphi 单元: Logsrv\IDDB.pas (cp950/Big5)
// 负责账号文件数据库 (.DB) 的增删改查、密码校验、空白记录链表与索引文件 (.idx)。
// 磁盘布局与 Delphi 完全一致：FDBHeader 后紧跟 MaxCount 个定长 FIdRcd；
// 索引文件为 FDBIndexHeader + N 个 FIndexRcd。
//
// 注意：本文件内的 FDBHeader / FDBIndexHeader / FDBTemp / FIdRcd / FIdRcdInfo / FIndexRcd
// 与 Logsrv.Common.MfdbDef 中的同名结构布局不同（IDDB 的 Key 是 string[10]，
// FDBHeader 多了 FirstSpace、FDBIndexHeader 没有 BlankCount），因此全部嵌套在 FileIDDB 内。

using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Logsrv.Common;
using Logsrv.Compat;
using static Logsrv.Common.HUtil32;
using static Logsrv.Common.MudUtil;

namespace Logsrv
{
    /// <summary>
    /// TFileIDDB —— 账号文件数据库引擎（1:1 移植自 IDDB.pas）。
    /// </summary>
    public class FileIDDB
    {
        // ==================================================================
        // 磁盘记录布局（与 IDDB.pas 中 interface 段的 record 一一对应）
        // ==================================================================

        /// <summary>TUserInfo（IDDB.pas 第 20 行）——账号块。</summary>
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct TUserInfo
        {
            public TUserEntryInfo UInfo;
            public TUserEntryAddInfo UAdd;
            public int ServerIndex;        // 服务器索引
            public int PasswdFail;         // 密码失败次数
            public uint PasswdFailTime;    // 密码失败时间（longword）
            public ShortString20 Memo;
            public Bytes10 Demmy;          // array[0..9] of byte
        }

        /// <summary>FIdRcd（IDDB.pas 第 38 行）——定长记录。</summary>
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct FIdRcd
        {
            public bool Deleted;
            public TDouble MakeRcdDateTime;   // 记录创建时间
            public TDouble UpdateDateTime;   // 记录更新时间
            public ShortString10 Key;        // 账号名 string[10]
            public TUserInfo Block;
        }

        /// <summary>FIdRcdInfo（IDDB.pas 第 47 行）——空白/删除记录链表头（前 sizeof(FIdRcdInfo) 字节）。</summary>
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct FIdRcdInfo
        {
            public bool Deleted;
            public TDouble UpdateDateTime;
            public ShortString10 Key;
            public int NextSpace;
        }

        /// <summary>FDBTemp（IDDB.pas 第 55 行）——仅读前几个字段用的临时结构。</summary>
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct FDBTemp
        {
            public bool Deleted;
            public TDouble UpdateDateTime;
            public ShortString10 Key;
        }

        /// <summary>FDBHeader（IDDB.pas 第 62 行）——DB 文件头。</summary>
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct FDBHeader
        {
            public ShortString88 Title;
            public int LastChangeRecordPosition;
            public TDouble LastChangeDateTime;
            public int MaxCount;
            public int BlockSize;
            public int FirstSpace;
            public TDouble UpdateDateTime;
        }

        /// <summary>FDBIndexHeader（IDDB.pas 第 80 行）——索引文件头。</summary>
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct FDBIndexHeader
        {
            public ShortString96 Title;
            public int IdxCount;
            public int MaxCount;
            public int LastChangeRecordPosition;
            public TDouble LastChangeDateTime;
        }

        /// <summary>FIndexRcd（IDDB.pas 第 89 行）——索引项。</summary>
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct FIndexRcd
        {
            public ShortString10 Key;
            public int Position;
        }

        // ==================================================================
        // 全局变量（IDDB.pas var 段）
        // ==================================================================
        public static int CurIdLoading, ValidIdLoading, MaxIdLoading;
        public static bool IdLoaded;

        // ==================================================================
        // 私有字段
        // ==================================================================
        private int CurIndex;
        private int FirstSpace;
        private bool Updated;
        private int LatestRecordIndex;
        private double LatestUpdateTime;   // TDateTime = OADate

        // ==================================================================
        // 公开字段
        // ==================================================================
        public FileStream fhandle;
        public FDBHeader DBHeader;
        public TQuickList IdIndex;          // username + data position
        public string DBFileName;
        public string IDXFileName;

        public Action<FileIDDB> OnRefresh;   // TNotifyEvent

        // ==================================================================
        // 构造 / 析构
        // ==================================================================
        public FileIDDB(string flname)
        {
            CurIndex = 0;
            DBFileName = flname;
            IDXFileName = flname + ".idx";
            IdIndex = new TQuickList();
            IdIndex.CaseSensitive = false;
            CurIdLoading = 0;
            MaxIdLoading = 0;
            IdLoaded = false;
            LatestRecordIndex = -1;
            if (LoadIndexs())
            {
                IdLoaded = true;
            }
            else
            {
                BuildIndex();
            }
        }

        ~FileIDDB()
        {
            if (IdLoaded) SaveIndexs();
        }

        // ==================================================================
        // 文件助手（与 MfdbDef.TFileDB 同风格）
        // ==================================================================
        public static int SizeOf<T>() where T : struct => Unsafe.SizeOf<T>();

        public static bool ReadStruct<T>(FileStream fs, out T value) where T : struct
        {
            int size = Unsafe.SizeOf<T>();
            byte[] buf = new byte[size];
            int n = fs.Read(buf, 0, size);
            if (n != size) { value = default; return false; }
            value = MemoryMarshal.Read<T>(buf);
            return true;
        }

        private static void WriteStruct<T>(FileStream fs, in T value) where T : struct
        {
            int size = Unsafe.SizeOf<T>();
            byte[] buf = new byte[size];
            MemoryMarshal.Write(buf, in value);
            fs.Write(buf, 0, size);
        }

        // ==================================================================
        // 临界区
        // ==================================================================
        public void LockDB()
        {
            System.Threading.Monitor.Enter(TFileDB.CSDBLock);
        }

        public void UnlockDB()
        {
            System.Threading.Monitor.Exit(TFileDB.CSDBLock);
        }

        // ==================================================================
        // 打开 / 关闭
        // ==================================================================
        public bool OpenRd()
        {
            LockDB();
            Updated = false;
            try
            {
                fhandle = new FileStream(Compat.Ansi.RealPath(DBFileName), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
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
            if (File.Exists(Compat.Ansi.RealPath(DBFileName)))
            {
                try
                {
                    fhandle = new FileStream(Compat.Ansi.RealPath(DBFileName), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
                }
                catch { fhandle = null; }
                if (fhandle != null) ReadStruct(fhandle, out DBHeader);
            }
            else
            {
                try
                {
                    fhandle = new FileStream(Compat.Ansi.RealPath(DBFileName), FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite);
                }
                catch { fhandle = null; }
                if (fhandle != null)
                {
                    var header = new FDBHeader();
                    header.Title.Value = "legend of mir database file 1999/1";
                    header.MaxCount = 0;
                    header.BlockSize = 0;
                    header.FirstSpace = -1;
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

        // ==================================================================
        // BuildIndex（IDDB.pas 第 312 行）
        // ==================================================================
        public void BuildIndex()
        {
            int curidx = 0;
            CurIndex = 0;
            FirstSpace = -1;
            IdIndex.Clear();
            CurIdLoading = 0;
            ValidIdLoading = 0;
            MaxIdLoading = 0;
            try
            {
                if (OpenWr())
                {
                    fhandle.Seek(0, SeekOrigin.Begin);
                    if (ReadStruct(fhandle, out FDBHeader header))
                    {
                        MaxIdLoading = header.MaxCount;
                        for (int i = 0; i < header.MaxCount; i++)
                        {
                            CurIdLoading++;
                            if (ReadStruct(fhandle, out FIdRcd rcd))
                            {
                                if (!rcd.Deleted)
                                {
                                    IdIndex.AddObject(rcd.Key.Value, curidx);
                                    ValidIdLoading++;
                                }
                                else
                                {
                                    long oldpos = fhandle.Position;
                                    fhandle.Seek(-SizeOf<FIdRcd>(), SeekOrigin.Current);
                                    ReadStruct(fhandle, out FIdRcdInfo rcdinfo);
                                    fhandle.Seek(-SizeOf<FIdRcdInfo>(), SeekOrigin.Current);
                                    rcdinfo.NextSpace = FirstSpace;
                                    FirstSpace = curidx;
                                    WriteStruct(fhandle, in rcdinfo);
                                    fhandle.Seek(oldpos, SeekOrigin.Begin);
                                }
                            }
                            else
                            {
                                break;
                            }
                            curidx++;
                            Application.DoEvents();
                            if (DelphiApp.Terminated)
                            {
                                Close();
                                return;
                            }
                        }
                    }
                }
            }
            finally
            {
                Close();
            }
            QuickSortStrListNoCase(IdIndex, 0, IdIndex.Count - 1);
            LatestRecordIndex = DBHeader.LastChangeRecordPosition;
            LatestUpdateTime = SolveDouble(DBHeader.LastChangeDateTime);
            IdLoaded = true;
        }

        // ==================================================================
        // Rebuild（IDDB.pas 第 367 行）
        // ==================================================================
        public void Rebuild()
        {
            string tempfile = "Mir#$00.DB";
            if (File.Exists(Compat.Ansi.RealPath(tempfile))) File.Delete(tempfile);

            FileStream fh;
            try { fh = new FileStream(Compat.Ansi.RealPath(tempfile), FileMode.Create, FileAccess.ReadWrite); }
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
                            if (ReadStruct(fhandle, out FIdRcd rcd))
                            {
                                if (!rcd.Deleted)
                                {
                                    WriteStruct(fh, in rcd);
                                    total++;
                                }
                            }
                            else
                            {
                                break;
                            }
                        }
                        header.MaxCount = total;
                        header.FirstSpace = -1;
                        header.UpdateDateTime = PackDouble(DelphiSys.Now);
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
            FileCopy(tempfile, DBFileName);
            File.Delete(Compat.Ansi.RealPath(tempfile));
        }

        // ==================================================================
        // SaveIndexs（IDDB.pas 第 410 行）
        // ==================================================================
        public void SaveIndexs()
        {
            var IdxFileHeader = new FDBIndexHeader();
            IdxFileHeader.Title.Value = "legend of mir database index file 2001/3";
            IdxFileHeader.MaxCount = DBHeader.MaxCount;
            IdxFileHeader.IdxCount = IdIndex.Count;
            IdxFileHeader.LastChangeRecordPosition = LatestRecordIndex;
            IdxFileHeader.LastChangeDateTime = PackDouble(LatestUpdateTime);

            FileStream f;
            try
            {
                f = File.Exists(Compat.Ansi.RealPath(IDXFileName))
                    ? new FileStream(Compat.Ansi.RealPath(IDXFileName), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)
                    : new FileStream(Compat.Ansi.RealPath(IDXFileName), FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite);
            }
            catch { return; }

            WriteStruct(f, in IdxFileHeader);
            for (int i = 0; i < IdIndex.Count; i++)
            {
                var IdxRcd = new FIndexRcd();
                IdxRcd.Key.Value = IdIndex[i];
                IdxRcd.Position = (int)IdIndex.Objects[i];
                WriteStruct(f, in IdxRcd);
            }
            f.Dispose();
        }

        // ==================================================================
        // LoadIndexs（IDDB.pas 第 446 行）
        // ==================================================================
        public bool LoadIndexs()
        {
            bool result = false;
            var IdxFileHeader = new FDBIndexHeader();
            FDBHeader header = default;

            FileStream f = null;
            if (File.Exists(Compat.Ansi.RealPath(IDXFileName)))
            {
                try
                {
                    f = new FileStream(Compat.Ansi.RealPath(IDXFileName), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
                }
                catch { f = null; }
            }

            if (f != null)
            {
                result = true;
                ReadStruct(f, out IdxFileHeader);

                try
                {
                    if (OpenWr())
                    {
                        fhandle.Seek(0, SeekOrigin.Begin);
                        if (ReadStruct(fhandle, out header))
                        {
                            if (IdxFileHeader.MaxCount != header.MaxCount)
                                result = false;
                        }
                        if (IdxFileHeader.LastChangeRecordPosition != header.LastChangeRecordPosition)
                        {
                            result = false;
                        }
                        if (IdxFileHeader.LastChangeRecordPosition > -1)
                        {
                            fhandle.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FIdRcd>() * IdxFileHeader.LastChangeRecordPosition, SeekOrigin.Begin);
                            if (ReadStruct(fhandle, out FIdRcd rcd))
                            {
                                if (SolveDouble(IdxFileHeader.LastChangeDateTime) != SolveDouble(rcd.UpdateDateTime))
                                    result = false;
                            }
                        }
                    }
                }
                finally
                {
                    Close();
                }

                if (result)
                {
                    LatestRecordIndex = IdxFileHeader.LastChangeRecordPosition;
                    LatestUpdateTime = SolveDouble(IdxFileHeader.LastChangeDateTime);
                    for (int i = 0; i < IdxFileHeader.IdxCount; i++)
                    {
                        if (ReadStruct(f, out FIndexRcd IdxRcd))
                        {
                            IdIndex.AddObject(IdxRcd.Key.Value, IdxRcd.Position);
                        }
                        else
                        {
                            result = false;
                            break;
                        }
                    }
                }
                f.Dispose();
            }

            if (result)
            {
                CurIdLoading = header.MaxCount;
                MaxIdLoading = header.MaxCount;
            }
            else
            {
                IdIndex.Clear();
            }
            return result;
        }

        // ==================================================================
        // 游标遍历
        // ==================================================================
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

        public int Get(out FIdRcd rcd)
        {
            rcd = default;
            return 0;
        }

        // ==================================================================
        // 私有：删除记录（IDDB.pas 第 539 行）
        // ==================================================================
        private bool DeleteRecord(int index)
        {
            if (fhandle == null) return false;
            if (fhandle.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FIdRcd>() * index, SeekOrigin.Begin) != -1)
            {
                DateTime nowtime = DateTime.Now;
                LatestRecordIndex = index;
                LatestUpdateTime = nowtime.ToOADate();

                var rcdinfo = new FIdRcdInfo();
                rcdinfo.Deleted = true;
                rcdinfo.UpdateDateTime = PackDouble(LatestUpdateTime);
                rcdinfo.NextSpace = FirstSpace;
                FirstSpace = index;
                WriteStruct(fhandle, in rcdinfo);

                DBHeader.LastChangeRecordPosition = LatestRecordIndex;
                DBHeader.LastChangeDateTime = PackDouble(LatestUpdateTime);
                DBHeader.FirstSpace = FirstSpace;
                DBHeader.UpdateDateTime = PackDouble(DelphiSys.Now);
                fhandle.Seek(0, SeekOrigin.Begin);
                WriteStruct(fhandle, in DBHeader);
                Updated = true;
                return true;
            }
            return false;
        }

        // ==================================================================
        // 按账号名删除（IDDB.pas 第 570 行）
        // ==================================================================
        public bool Delete(string uname)
        {
            int n = IdIndex.FFind(uname);
            if (n >= 0)
            {
                if (DeleteRecord((int)IdIndex.Objects[n]))
                {
                    IdIndex.Delete(n);
                    return true;
                }
            }
            return false;
        }

        // ==================================================================
        // GetBlankList（IDDB.pas 第 584 行）
        // ==================================================================
        public void GetBlankList(TStringList blist)
        {
            int fspace = FirstSpace;
            for (int i = 0; i < 10000000; i++)
            {
                if (fspace == -1) break;
                blist.Add(DelphiString.IntToStr(fspace));
                fhandle.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FIdRcd>() * fspace, SeekOrigin.Begin);
                if (ReadStruct(fhandle, out FIdRcdInfo rcdinfo))
                {
                    fspace = rcdinfo.NextSpace;
                }
                else
                {
                    fspace = -1;
                }
            }
        }

        public int GetRecordCount() => IdIndex.Count;

        // ==================================================================
        // 私有：读记录（IDDB.pas 第 606 行）
        // ==================================================================
        private bool ReadRecord(int index, out FIdRcd rcd)
        {
            rcd = default;
            if (fhandle == null) return false;
            if (fhandle.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FIdRcd>() * index, SeekOrigin.Begin) != -1)
            {
                ReadStruct(fhandle, out rcd);
                fhandle.Seek(-SizeOf<FIdRcd>(), SeekOrigin.Current);
                CurIndex = index;
                return true;
            }
            return false;
        }

        // ==================================================================
        // 私有：设置记录时间（IDDB.pas 第 617 行）
        // ==================================================================
        private bool SetRecordDate(int index, double setdate)
        {
            if (fhandle == null) return false;
            if (fhandle.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FIdRcd>() * index, SeekOrigin.Begin) != -1)
            {
                long opos = fhandle.Position;
                if (ReadStruct(fhandle, out FIdRcdInfo rcdinfo))
                {
                    rcdinfo.UpdateDateTime = PackDouble(setdate);
                    fhandle.Seek(opos, SeekOrigin.Begin);
                    WriteStruct(fhandle, in rcdinfo);
                }
                Updated = true;
                return true;
            }
            return false;
        }

        // ==================================================================
        // 私有：找空白记录（IDDB.pas 第 635 行）
        // ==================================================================
        private int FindBlankRecord()
        {
            int icount = 0;
            fhandle.Seek(SizeOf<FDBHeader>(), SeekOrigin.Begin);
            while (true)
            {
                if (ReadStruct(fhandle, out FIdRcdInfo rcdinfo))
                {
                    if (rcdinfo.Deleted)
                    {
                        // Delphi 源码：if rcdinfo.Deleted then Result := icount;
                        // 但后面无条件 Result := icount; 保留原逻辑
                    }
                }
                else
                {
                    icount = -1;
                    break;
                }
                icount++;
            }
            return icount;
        }

        // ==================================================================
        // 私有：写记录（IDDB.pas 第 654 行）
        // ==================================================================
        private bool WriteRecord(int index, FIdRcd rcd, bool asnew)
        {
            if (fhandle == null) return false;
            long rpos = SizeOf<FDBHeader>() + (long)SizeOf<FIdRcd>() * index;
            if (fhandle.Seek(rpos, SeekOrigin.Begin) == rpos)
            {
                double nowtime = DelphiSys.Now;
                LatestRecordIndex = index;
                LatestUpdateTime = nowtime;

                long opos = fhandle.Position;
                if (asnew)
                {
                    if (ReadStruct(fhandle, out FIdRcdInfo rcdinfo))
                    {
                        if (rcdinfo.Deleted)
                        {
                            FirstSpace = rcdinfo.NextSpace;
                        }
                        else
                        {
                            FirstSpace = -1;
                            return false;
                        }
                    }
                    rcd.MakeRcdDateTime = PackDouble(nowtime);
                }
                rcd.Deleted = false;
                rcd.UpdateDateTime = PackDouble(nowtime);

                DBHeader.LastChangeRecordPosition = LatestRecordIndex;
                DBHeader.LastChangeDateTime = PackDouble(LatestUpdateTime);
                DBHeader.FirstSpace = FirstSpace;
                DBHeader.UpdateDateTime = PackDouble(DelphiSys.Now);

                fhandle.Seek(0, SeekOrigin.Begin);
                WriteStruct(fhandle, in DBHeader);
                fhandle.Seek(opos, SeekOrigin.Begin);
                WriteStruct(fhandle, in rcd);
                fhandle.Seek(-SizeOf<FIdRcd>(), SeekOrigin.Current);

                CurIndex = index;
                Updated = true;
                return true;
            }
            return false;
        }

        // ==================================================================
        // GetRecord（IDDB.pas 第 702 行）
        // ==================================================================
        public int GetRecord(int index, out FIdRcd rcd)
        {
            rcd = default;
            int idx = (int)IdIndex.Objects[index];
            if (ReadRecord(idx, out rcd)) return idx;
            return -1;
        }

        public bool GetRecordDr(int index, out FIdRcd rcd)
        {
            rcd = default;
            if (index >= 0) return ReadRecord(index, out rcd);
            return false;
        }

        public bool SetRecordTime(int index, double settime)
        {
            return SetRecordDate((int)IdIndex.Objects[index], settime);
        }

        // ==================================================================
        // SetRecord（IDDB.pas 第 728 行）
        // ==================================================================
        public bool SetRecord(int index, FIdRcd rcd)
        {
            if (index < 0 || index >= IdIndex.Count) return false;
            return WriteRecord((int)IdIndex.Objects[index], rcd, false);
        }

        // ==================================================================
        // AddRecord（IDDB.pas 第 763 行）
        // ==================================================================
        public bool AddRecord(FIdRcd rcd)
        {
            if (IdIndex.FFind(rcd.Key.Value) >= 0) return false;

            FDBHeader oldheader = DBHeader;
            int rcdpos;
            if (FirstSpace == -1)
            {
                rcdpos = DBHeader.MaxCount;
                DBHeader.MaxCount = DBHeader.MaxCount + 1;
            }
            else
            {
                rcdpos = FirstSpace;
            }

            if (WriteRecord(rcdpos, rcd, true))
            {
                IdIndex.QAddObject(rcd.Key.Value, rcdpos);
                return true;
            }
            DBHeader = oldheader;
            return false;
        }

        public int Find(string uname) => IdIndex.FFind(uname);

        // ==================================================================
        // FindLike（IDDB.pas 第 804 行）
        // ==================================================================
        public int FindLike(string uname, TStringList flist)
        {
            int result = -1;
            for (int i = 0; i < IdIndex.Count; i++)
            {
                if (CompareLStr(IdIndex[i], uname, uname.Length))
                {
                    flist.AddObject(IdIndex[i], IdIndex.Objects[i]);
                }
            }
            return flist.Count;
        }

        // ==================================================================
        // FindRecord（IDDB.pas 第 817 行）
        // ==================================================================
        public bool FindRecord(string uname, out FIdRcd rcd)
        {
            rcd = default;
            int i = IdIndex.FFind(uname);
            if (i >= 0)
            {
                int index = (int)IdIndex.Objects[i];
                return ReadRecord(index, out rcd);
            }
            return false;
        }

        // ==================================================================
        // GetDBUpdateDateTime（IDDB.pas 第 829 行）
        // ==================================================================
        public double GetDBUpdateDateTime(string dbname)
        {
            double result = 0;
            FileStream fh = null;
            try
            {
                fh = new FileStream(Compat.Ansi.RealPath(dbname), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                if (ReadStruct(fh, out FDBHeader header))
                {
                    result = SolveDouble(header.UpdateDateTime);
                }
            }
            catch { }
            finally { fh?.Dispose(); }
            return result;
        }

        // ==================================================================
        // UpdateDBTime（IDDB.pas 第 849 行）
        // ==================================================================
        public void UpdateDBTime(string dbname)
        {
            FileStream fh = null;
            try
            {
                fh = new FileStream(Compat.Ansi.RealPath(dbname), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
                if (ReadStruct(fh, out FDBHeader header))
                {
                    header.UpdateDateTime = PackDouble(DelphiSys.Now);
                    fh.Seek(0, SeekOrigin.Begin);
                    WriteStruct(fh, in header);
                }
            }
            catch { }
            finally { fh?.Dispose(); }
        }

        // ==================================================================
        // DBSaveAs（IDDB.pas 第 870 行）
        // ==================================================================
        public bool DBSaveAs(string dbname, string targname, int backuptime)
        {
            if (DBFileName != targname && File.Exists(Compat.Ansi.RealPath(dbname)))
            {
                if (File.Exists(Compat.Ansi.RealPath(targname)))
                {
                    double utime = GetDBUpdateDateTime(targname);
                    if (TimeIsOut(utime, backuptime, 0))
                    {
                        FileCopyEx(dbname, targname);
                        UpdateDBTime(targname);
                        return true;
                    }
                }
                else
                {
                    FileCopyEx(dbname, targname);
                    UpdateDBTime(targname);
                    return true;
                }
            }
            return false;
        }

        // ==================================================================
        // GetRcdFromFile（IDDB.pas 第 901 行）
        // ==================================================================
        public bool GetRcdFromFile(string dbfile, string uname, int idx, out FIdRcd rcd)
        {
            rcd = default;
            if (dbfile == DBFileName) return false;

            FileStream fs;
            try { fs = new FileStream(Compat.Ansi.RealPath(dbfile), FileMode.Open, FileAccess.Read, FileShare.ReadWrite); }
            catch { return false; }

            bool result = false;
            try
            {
                if (ReadStruct(fs, out FDBHeader head))
                {
                    if (idx < head.MaxCount)
                    {
                        idx = idx - 1;
                        if (idx < 0) idx = 0;
                    }
                    for (int i = idx; i <= idx + 2; i++)
                    {
                        if (fs.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FIdRcd>() * i, SeekOrigin.Begin) != -1)
                        {
                            if (ReadStruct(fs, out FDBTemp temp))
                            {
                                if (temp.Key.Value == uname)
                                {
                                    fs.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FIdRcd>() * i, SeekOrigin.Begin);
                                    ReadStruct(fs, out rcd);
                                    result = true;
                                    break;
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                fs.Dispose();
            }
            return result;
        }
    }
}
