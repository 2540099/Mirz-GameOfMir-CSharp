using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Mir200.Compat;
using static Mir200.Common.HUtil32;
using static Mir200.Common.MudUtil;

namespace Mir200.Common
{
    // ----------------------------------------------------------------------
    // 定长数组（Delphi array[0..N] of T）
    // ----------------------------------------------------------------------
    [InlineArray(12)] public struct Words12 { private ushort _e0; }
    [InlineArray(8)] public struct SkillInfo8 { private TSkillInfo _e0; }
    [InlineArray(20)] public struct UseMagicInfo20 { private TUseMagicInfo _e0; }
    [InlineArray(46)] public struct UserItem46 { private TUserItem _e0; }
    [InlineArray(50)] public struct UserItem50 { private TUserItem _e0; }

    public struct TUseMagicInfo
    {
        public ushort MagicId;
        public byte Level;
        public byte Key;
        public int CurTrain;
    }

    /// <summary>THuman（非 EI 分支）。</summary>
    public struct THuman
    {
        public ShortString14 UserName;
        public ShortString16 MapName;
        public ushort CX;
        public ushort CY;
        public byte Dir;
        public byte Hair;
        public byte Sex;
        public byte Job;
        public int Gold;
        public TAbility Abil;
        public Words12 StatusArr;
        public ShortString16 HomeMap;
        public ushort HomeX;
        public ushort HomeY;
        public ShortString20 NeckName;
        public SkillInfo8 SkillArr;
        public int PKPoint;
        public byte AllowParty;
        public byte FreeGulityCount;
        public byte AttackMode;
        public byte IncHealth;
        public byte IncSpell;
        public byte IncHealing;
        public byte FightZoneDie;
        public ShortString10 UserId;
        public byte DBVersion;
        public byte BonusApply;
        public TNakedAbility BonusAbil;
        public TNakedAbility CurBonusAbil;
        public int BonusPoint;
        public uint HungryState;
        public byte TestServerResetCount;
        public ushort CGHIUseTime;
        public TDouble BodyLuck;
        public bool BoEnableGRecall;
        public Bytes28 Reserved;
        public Bytes24 QuestOpenIndex;
        public Bytes24 QuestFinIndex;
        public Bytes176 Quest;
    }

    /// <summary>TBagItem（非 EI 分支）。</summary>
    public struct TBagItem
    {
        public TUserItem uDress;
        public TUserItem uWeapon;
        public TUserItem uRightHand;
        public TUserItem uHelmet;
        public TUserItem uNecklace;
        public TUserItem uArmRingL;
        public TUserItem uArmRingR;
        public TUserItem uRingL;
        public TUserItem uRingR;
        public UserItem46 Bags;
    }

    public struct TUseMagic
    {
        public UseMagicInfo20 Magics;
    }

    public struct TSaveItem
    {
        public UserItem50 Items;
    }

    public struct TMirDBBlockData
    {
        public THuman DBHuman;
        public TBagItem DBBagItem;
        public TUseMagic DBUseMagic;
        public TSaveItem DBSaveItem;
    }

    public struct FDBHeader
    {
        public ShortString88 Title;
        public int LastChangeRecordPosition;
        public TDouble LastChangeDateTime;
        public int MaxCount;
        public int BlockSize;
        public int Reserved;
        public TDouble UpdateDateTime;
    }

    public struct FDBRecord
    {
        public bool Deleted;
        public TDouble UpdateDateTime;
        public ShortString14 Key;
        public TMirDBBlockData Block;
    }

    public struct FDBTemp
    {
        public bool Deleted;
        public TDouble UpdateDateTime;
        public ShortString14 Key;
    }

    public struct FDBRecordInfo
    {
        public bool Deleted;
        public TDouble UpdateDateTime;
        public ShortString14 Key;
        public int Reserved;
    }

    public struct FDBIndexHeader
    {
        public ShortString96 Title;
        public int IdxCount;
        public int MaxCount;
        public int BlankCount;
        public int LastChangeRecordPosition;
        public TDouble LastChangeDateTime;
    }

    public struct FIndexRcd
    {
        public ShortString14 Key;
        public int Position;
    }

    /// <summary>M2Server 用于“程序是否已退出”的判断（对应 Application.Terminated）。</summary>
    public static class DelphiApp
    {
        public static bool Terminated;
    }

    /// <summary>
    /// TFileDB —— 定长记录 + 索引文件的 DB 引擎，1:1 移植。
    ///
    /// 文件布局：FDBHeader 后紧跟 MaxCount 个 sizeof(FDBRecord) 的定长记录；
    /// 索引文件为 FDBIndexHeader + N 个 FIndexRcd + 空白记录号数组。
    /// </summary>
    public class TFileDB
    {
        public const string IDXTITLE = "legend of mir database index file 2001/7";
        public const int SIZEOFTHUMAN = 456;
        public const int SIZEOFFDB = 4944;
        public const int SIZEOFEIFDB = 4128;

        public static readonly object CSDBLock = new object();
        public static int CurLoading, ValidLoading, DeleteCount, MaxLoading;
        public static bool MirLoaded;

        private int CurIndex;
        private FileStream fhandle;
        private bool Updated;
        private int LatestRecordIndex;
        private double LatestUpdateTime;

        public FDBHeader DBHeader;
        public TQuickList MemIndexList;
        public TList BlankList;
        public string DBFileName;
        public string IDXFileName;

        public Action<TFileDB> OnRefresh;

        public TFileDB(string flname)
        {
            CurIndex = 0;
            MirLoaded = false;
            DBFileName = flname;
            IDXFileName = flname + ".idx";
            MemIndexList = new TQuickList();
            BlankList = new TList();
            CurLoading = 0;
            MaxLoading = 0;
            LatestRecordIndex = -1;
            if (LoadIndexs()) MirLoaded = true;
            else BuildIndex();
        }

        ~TFileDB()
        {
            if (MirLoaded) SaveIndexs();
        }

        public void LockDB() { System.Threading.Monitor.Enter(CSDBLock); }

        public void UnlockDB() { System.Threading.Monitor.Exit(CSDBLock); }

        // ---- 文件助手 ----
        private static int SizeOf<T>() where T : struct => Unsafe.SizeOf<T>();

        private static bool ReadStruct<T>(FileStream fs, out T value) where T : struct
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

        // ---- 打开/关闭 ----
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
            if (Updated) OnRefresh?.Invoke(this);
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
                            if (ReadStruct(fhandle, out FDBTemp tmprcd))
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

            QuickSortStrListNoCase(MemIndexList, 0, MemIndexList.Count - 1);
            LatestRecordIndex = DBHeader.LastChangeRecordPosition;
            LatestUpdateTime = SolveDouble(DBHeader.LastChangeDateTime);
            MirLoaded = true;
        }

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
            FileCopy(tempfile, DBFileName);
            File.Delete(Compat.Ansi.RealPath(tempfile));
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
                f = File.Exists(Compat.Ansi.RealPath(IDXFileName))
                    ? new FileStream(Compat.Ansi.RealPath(IDXFileName), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)
                    : new FileStream(Compat.Ansi.RealPath(IDXFileName), FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite);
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
            FDBHeader header = default;

            FileStream f = null;
            if (File.Exists(Compat.Ansi.RealPath(IDXFileName)))
            {
                try { f = new FileStream(Compat.Ansi.RealPath(IDXFileName), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite); }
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
                            if (IdxFileHeader.MaxCount != header.MaxCount) result = false;
                            if (IdxFileHeader.Title.Value != IDXTITLE) result = false;
                        }
                        if (IdxFileHeader.LastChangeRecordPosition != header.LastChangeRecordPosition)
                            result = false;

                        if (IdxFileHeader.LastChangeRecordPosition > -1)
                        {
                            fhandle.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FDBRecord>() * IdxFileHeader.LastChangeRecordPosition, SeekOrigin.Begin);
                            if (ReadStruct(fhandle, out FDBRecord rcd))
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
                            MemIndexList.AddObject(IdxRcd.Key.Value, IdxRcd.Position);
                        else { result = false; break; }
                    }
                    for (int i = 0; i < IdxFileHeader.BlankCount; i++)
                    {
                        if (ReadStruct(f, out int n))
                            BlankList.Add(n);
                        else { result = false; break; }
                    }
                }
                f.Dispose();
            }

            if (result)
            {
                CurLoading = MemIndexList.Count;
                ValidLoading = MemIndexList.Count;
                MaxLoading = header.MaxCount;
                QuickSortStrListNoCase(MemIndexList, 0, MemIndexList.Count - 1);
            }
            else
            {
                MemIndexList.Clear();
            }
            return result;
        }

        // ---- 游标 ----
        public int First() { CurIndex = 0; return CurIndex; }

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

        public int Get(out FDBRecord rcd)
        {
            rcd = default;
            return -1;
        }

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

        public void GetBlankList(TStringList blist)
        {
            for (int i = 0; i < BlankList.Count; i++)
                blist.Add(DelphiString.IntToStr((int)BlankList[i]));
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

        private bool SetRecordDate(int index, double setdate)
        {
            if (fhandle == null) return false;
            if (fhandle.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FDBRecord>() * index, SeekOrigin.Begin) != -1)
            {
                long opos = fhandle.Position;
                if (ReadStruct(fhandle, out FDBRecordInfo rcdinfo))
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
            int idx = (int)MemIndexList.Objects[index];
            if (ReadRecord(idx, out rcd)) return idx;
            return -1;
        }

        public bool GetRecordDr(int index, out FDBRecord rcd)
        {
            if (index >= 0) return ReadRecord(index, out rcd);
            rcd = default;
            return false;
        }

        public bool SetRecordTime(int index, double settime)
            => SetRecordDate((int)MemIndexList.Objects[index], settime);

        public bool SetRecord(int index, FDBRecord rcd)
        {
            if (index < 0 || index >= MemIndexList.Count) return false;
            return WriteRecord((int)MemIndexList.Objects[index], rcd, false);
        }

        public bool AddRecord(FDBRecord rcd)
        {
            if (MemIndexList.FFind(rcd.Key.Value) >= 0) return false;

            FDBHeader oldheader = DBHeader;
            int rcdpos;
            if (BlankList.Count > 0)
            {
                rcdpos = (int)BlankList[0];
                BlankList.Delete(0);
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

        public int FindLike(string uname, TStringList flist)
        {
            for (int i = 0; i < MemIndexList.Count; i++)
            {
                if (CompareLStr(MemIndexList[i], uname, uname.Length))
                    flist.AddObject(MemIndexList[i], MemIndexList.Objects[i]);
            }
            return flist.Count;
        }

        public bool FindRecord(string uname, out FDBRecord rcd)
        {
            rcd = default;
            int i = MemIndexList.FFind(uname);
            if (i >= 0)
            {
                int index = (int)MemIndexList.Objects[i];
                return ReadRecord(index, out rcd);
            }
            return false;
        }

        public double GetDBUpdateDateTime(string dbname)
        {
            double result = 0;
            FileStream fh = null;
            try
            {
                fh = new FileStream(Compat.Ansi.RealPath(dbname), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                if (ReadStruct(fh, out FDBHeader header))
                    result = SolveDouble(header.UpdateDateTime);
            }
            catch { }
            finally { fh?.Dispose(); }
            return result;
        }

        public void UpdateDBTime(string dbname)
        {
            FileStream fh = null;
            try
            {
                fh = new FileStream(Compat.Ansi.RealPath(dbname), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
                if (ReadStruct(fh, out FDBHeader header))
                {
                    header.UpdateDateTime = PackDouble(DateTime.Now.ToOADate());
                    fh.Seek(0, SeekOrigin.Begin);
                    WriteStruct(fh, in header);
                }
            }
            catch { }
            finally { fh?.Dispose(); }
        }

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

        public bool GetRcdFromFile(string dbfile, string uname, int idx, out FDBRecord rcd)
        {
            rcd = default;
            if (dbfile == DBFileName) return false;

            FileStream fs;
            try { fs = new FileStream(Compat.Ansi.RealPath(dbfile), FileMode.Open, FileAccess.Read, FileShare.ReadWrite); }
            catch { return false; }

            bool result = false;
            try
            {
                FDBHeader head;
                if (ReadStruct(fs, out head))
                {
                    if (idx < head.MaxCount)
                    {
                        idx = idx - 1;
                        if (idx < 0) idx = 0;
                    }
                    for (int i = idx; i <= idx + 2; i++)
                    {
                        if (fs.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FDBRecord>() * i, SeekOrigin.Begin) != -1)
                        {
                            if (ReadStruct(fs, out FDBTemp temp))
                            {
                                if (temp.Key.Value == uname)
                                {
                                    fs.Seek(SizeOf<FDBHeader>() + (long)SizeOf<FDBRecord>() * i, SeekOrigin.Begin);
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
