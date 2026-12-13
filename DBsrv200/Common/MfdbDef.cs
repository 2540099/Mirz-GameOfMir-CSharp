using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DBServer.Common
{
    // ======================================================================
    // MfdbDef.pas — 人物数据库结构定义（与 M2 项目 1:1 对齐）
    // 使用托管内存布局（Unsafe.SizeOf + MemoryMarshal 读写），
    // 不用 Marshal.StructureToPtr / PtrToStructure。
    // SIZEOFTHUMAN=456, SIZEOFFDB=4944
    // ======================================================================

    public static class MfdbDef
    {
        // 台湾 MfdbDef.pas:12 SIZEOFTHUMAN = 456 是遗留值（{$else} 非 EI 版分支里
        // 注释还留着 "//576 //456" 两套数字，说明台湾自己也没同步）。
        // 实测非 EI 版 THuman 结构 = 556 字节，C# Unsafe/Marshal 实测同样 556，
        // 且 FDBRecord = 4944 与真实库 Mir.DB(39,676B) 完美整除：39,552 = 4944 × 8。
        // 这里保留台湾原值 456 以维持 1:1，不要按 556 改。
        public const int SIZEOFTHUMAN = 456;
        public const int SIZEOFFDB = 4944;
        // 台湾 MfdbDef.pas:15 SIZEOFEIFDB = 4128（EI 版额外块，C# 侧原缺此常量）
        public const int SIZEOFEIFDB = 4128;
    }

    // ---- InlineArray 定长数组类型（与 M2 一致）----
    [InlineArray(12)] public struct Words12 { private ushort _e0; }
    [InlineArray(8)] public struct SkillInfo8 { private TSkillInfo _e0; }
    [InlineArray(20)] public struct UseMagicInfo20 { private TUseMagicInfo _e0; }
    [InlineArray(46)] public struct UserItem46 { private TUserItem _e0; }
    [InlineArray(50)] public struct UserItem50 { private TUserItem _e0; }

    /// <summary>HUtil32.pas 中的 TDouble（按两个 longint 解释的 8 字节）。</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TDouble
    {
        public int d0;
        public int d1;
    }

    // ---- TSkillInfo — 与 M2 一致 ----
    public struct TSkillInfo
    {
        public ushort SkillIndex;
        public ushort Reserved;
        public int CurTrain;
    }

    // ---- TUseMagicInfo — 与 M2 一致 ----
    public struct TUseMagicInfo
    {
        public ushort MagicId;
        public byte Level;
        public byte Key;        // Delphi Char = AnsiChar
        public int CurTrain;
    }

    // ======================================================================
    // THuman — Pack=4，SIZEOFTHUMAN=456
    // 字段顺序与 M2 Grobal2.cs 完全一致
    // ======================================================================
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct THuman
    {
        public ShortString14 UserName;      // string[14]
        public ShortString16 MapName;       // string[16]
        public ushort CX;
        public ushort CY;
        public byte Dir;
        public byte Hair;
        public byte Sex;
        public byte Job;
        public int Gold;
        public TAbility Abil;
        public Words12 StatusArr;           // array[0..11] of word
        public ShortString16 HomeMap;      // string[16]
        public ushort HomeX;
        public ushort HomeY;
        public ShortString20 NeckName;      // string[20]
        public SkillInfo8 SkillArr;        // array[0..7] of TSkillInfo
        public int PKPoint;
        public byte AllowParty;
        public byte FreeGulityCount;
        public byte AttackMode;
        public byte IncHealth;
        public byte IncSpell;
        public byte IncHealing;
        public byte FightZoneDie;
        public ShortString10 UserId;       // string[10]
        public byte DBVersion;
        public byte BonusApply;
        public TNakedAbility BonusAbil;
        public TNakedAbility CurBonusAbil;
        public int BonusPoint;
        public uint HungryState;
        public byte TestServerResetCount;
        public ushort CGHIUseTime;
        public TDouble BodyLuck;
        [MarshalAs(UnmanagedType.U1)]
        public bool BoEnableGRecall;
        public Bytes28 Reserved;             // array[0..27] of byte
        public Bytes24 QuestOpenIndex;       // array[0..23] of byte
        public Bytes24 QuestFinIndex;        // array[0..23] of byte
        public Bytes176 Quest;               // array[0..175] of byte
    }

    // ---- TBagItem ----
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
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

    // ---- TUseMagic ----
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TUseMagic
    {
        public UseMagicInfo20 Magics;
    }

    // ---- TSaveItem ----
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TSaveItem
    {
        public UserItem50 Items;
    }

    // ---- TMirDBBlockData ----
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TMirDBBlockData
    {
        public THuman DBHuman;
        public TBagItem DBBagItem;
        public TUseMagic DBUseMagic;
        public TSaveItem DBSaveItem;
    }

    // ---- FDBHeader ----
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct FDBHeader
    {
        public ShortString88 Title;         // string[88]
        public int LastChangeRecordPosition;
        public TDouble LastChangeDateTime;
        public int MaxCount;
        public int BlockSize;
        public int Reserved;
        public TDouble UpdateDateTime;
    }

    // ---- FDBRecord ----
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct FDBRecord
    {
        [MarshalAs(UnmanagedType.U1)]
        public bool Deleted;
        public TDouble UpdateDateTime;
        public ShortString14 Key;           // string[14]
        public TMirDBBlockData Block;
    }

    // ---- FDBRecordInfo（索引用）----
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct FDBRecordInfo
    {
        [MarshalAs(UnmanagedType.U1)]
        public bool Deleted;
        public TDouble UpdateDateTime;
        public ShortString14 Key;
        public int Reserved;
    }

    // ---- FDBIndexHeader（索引用）----
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct FDBIndexHeader
    {
        public ShortString96 Title;
        public int IdxCount;
        public int MaxCount;
        public int BlankCount;
        public int LastChangeRecordPosition;
        public TDouble LastChangeDateTime;
    }

    // ---- FIndexRcd（索引记录）----
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct FIndexRcd
    {
        public ShortString14 Key;
        public int Position;
    }
}
