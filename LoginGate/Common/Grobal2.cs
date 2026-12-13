using System;
using System.Runtime.InteropServices;
using LoginGate.Compat;

namespace LoginGate.Common
{
    // ======================================================================
    // Grobal2.pas 的 1:1 移植。
    //
    // 【事实】工程未定义 MIR2EI（M2Server.dproj 的 DCC_Define 只有 RELEASE/DEBUG），
    // 因此采用 {$else} 的"传奇2"分支定义（TStdItem/TUserItem/TAbility/TAddAbility）。
    //
    // 【事实】部分记录直接参与 DB 文件二进制读写（例如 SIZEOFTHUMAN=456），
    // 所以 string[N] 用 Compat.ShortStringN 表达，保持 1 字节长度前缀 + N 字节的布局。
    // ======================================================================

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TAdmission
    {
        public ShortString14 usrid;
        public ShortString15 ipaddr;
        public int Certification;
        public int PayMode;         // 0:free 1:pay
        public bool Selected;
        public int AvailableMode;   // 1..4
        public int ClientVersion;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TMsgHeader
    {
        public int Code;            // $aa55aa55
        public int SNumber;         // socket number
        public ushort UserGateIndex;
        public ushort Ident;
        public ushort UserListIndex;
        public ushort temp;
        public int length;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TDefaultMessage
    {
        public int Recog;
        public ushort Ident;
        public ushort Param;
        public ushort Tag;
        public ushort Series;
    }

    public struct TChrMsg
    {
        public int ident;
        public int x;
        public int y;
        public int dir;
        public int feature;
        public int state;
        public string saying;
        public int sound;
    }

    public struct TMessageInfo
    {
        public ushort Ident;
        public ushort wParam;
        public int lParam1;
        public int lParam2;
        public int lParam3;
        public object sender;
        public object target;
        public string description;
    }

    /// <summary>
    /// TMessageInfoPtr —— Delphi 中以 PTMessageInfoPtr（new/Dispose）存入 TList，
    /// 因此用 class 表示。descptr 原为 PChar（描述串），这里直接用 string（StrPas 语义）。
    /// </summary>
    public class TMessageInfoPtr
    {
        public ushort Ident;
        public ushort wParam;
        public int lParam1;
        public int lParam2;
        public int lParam3;
        public object sender;
        public uint deliverytime;
        public string descptr = "";   // 原 PChar，指向描述字符串
    }

    public struct TShortMessage
    {
        public ushort Ident;
        public ushort msg;
    }

    public struct TMessageBodyW
    {
        public ushort Param1;
        public ushort Param2;
        public ushort Tag1;
        public ushort Tag2;
    }

    public struct TMessageBodyWL
    {
        public int lParam1;
        public int lParam2;
        public int lTag1;
        public int lTag2;
    }

    public struct TCharDesc
    {
        public int Feature;
        public int Status;
    }

    public struct TPowerClass
    {
        public byte Min;
        public byte Ever;
        public byte Max;
        public byte dummy;
    }

    public struct TNakedAbility
    {
        public ushort DC;
        public ushort MC;
        public ushort SC;
        public ushort AC;
        public ushort MAC;
        public ushort HP;
        public ushort MP;
        public ushort Hit;
        public ushort Speed;
        public ushort Reserved;
    }

    public struct TChgAttr
    {
        public byte attr;
        public byte min;
        public byte max;
    }

    // ----------------------------------------------------------------------
    // 传奇2（非 EI）分支
    // ----------------------------------------------------------------------
    // Delphi mir2.cfg: -$A+；整数按4字节对齐、word按2字节对齐。
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TStdItem
    {
        public ShortString14 Name;
        public byte StdMode;
        public byte Shape;
        public byte Weight;
        public byte AniCount;
        public sbyte SpecialPwr;
        public byte ItemDesc;
        public ushort Looks;
        public ushort DuraMax;
        public ushort AC;
        public ushort MAC;
        public ushort DC;
        public ushort MC;
        public ushort SC;
        public byte Need;
        public byte NeedLevel;
        public int Price;
        public int Stock;
        public byte AtkSpd;
        public byte Agility;
        public byte Accurate;
        public byte MgAvoid;
        public byte Strong;
        public byte Undead;
        public int HpAdd;
        public int MpAdd;
        public int ExpAdd;
        public byte EffType1;
        public byte EffRate1;
        public byte EffValue1;
        public byte EffType2;
        public byte EffRate2;
        public byte EffValue2;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TUserItem
    {
        public int MakeIndex;
        public ushort Index;
        public ushort Dura;
        public ushort DuraMax;
        public Bytes14 Desc;
        public byte ColorR;
        public byte ColorG;
        public byte ColorB;
        public Bytes13 Prefix;
    }

    public struct TAbility
    {
        public byte Level;
        public byte reserved1;
        public ushort AC;
        public ushort MAC;
        public ushort DC;
        public ushort MC;
        public ushort SC;
        public ushort HP;
        public ushort MP;
        public ushort MaxHP;
        public ushort MaxMP;
        public byte ExpCount;
        public byte ExpMaxCount;
        public uint Exp;
        public uint MaxExp;
        public ushort Weight;
        public ushort MaxWeight;
        public byte WearWeight;
        public byte MaxWearWeight;
        public byte HandWeight;
        public byte MaxHandWeight;
    }

    public struct TAddAbility
    {
        public ushort HP;
        public ushort MP;
        public ushort HIT;
        public ushort SPEED;
        public ushort AC;
        public ushort MAC;
        public ushort DC;
        public ushort MC;
        public ushort SC;
        public ushort AntiPoison;
        public ushort PoisonRecover;
        public ushort HealthRecover;
        public ushort SpellRecover;
        public ushort AntiMagic;
        public byte Luck;
        public byte UnLuck;
        public byte WeaponStrong;
        public byte UndeadPower;
        public sbyte HitSpeed;
    }

    /// <summary>
    /// ObjNpc.pas 的 TPricesInfo。
    /// 【事实】Delphi 里一律用 PTPricesInfo 指针存进 TList 并就地读写，
    /// 因此这里必须是引用类型（class），不能是 struct。
    /// </summary>
    public class TPricesInfo
    {
        public ushort Index;
        public int SellPrice;
    }

    public struct TClientGoods
    {
        public ShortString14 Name;
        public byte SubMenu;
        public int Price;
        public int Stock;
        public sbyte Grade;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TClientItem
    {
        public TStdItem S;
        public int MakeIndex;
        public ushort Dura;
        public ushort DuraMax;
    }

    public struct TUserStateInfo
    {
        public int Feature;
        public ShortString14 UserName;
        public int NameColor;
        public ShortString14 GuildName;
        public ShortString14 GuildRankName;
        public TClientItem UseItems0, UseItems1, UseItems2, UseItems3, UseItems4,
                            UseItems5, UseItems6, UseItems7, UseItems8, UseItems9,
                            UseItems10, UseItems11, UseItems12;
        // 注：Delphi 中为 array[0..12] of TClientItem；C# 固定长度数组字段无法直接内联，
        // 这里展开为 13 个字段以保持内存布局（访问器见 UserStateInfoItems）。
        public TClientItem GetUseItem(int i)
        {
            switch (i)
            {
                case 0: return UseItems0; case 1: return UseItems1; case 2: return UseItems2;
                case 3: return UseItems3; case 4: return UseItems4; case 5: return UseItems5;
                case 6: return UseItems6; case 7: return UseItems7; case 8: return UseItems8;
                case 9: return UseItems9; case 10: return UseItems10; case 11: return UseItems11;
                case 12: return UseItems12; default: return default;
            }
        }
        public void SetUseItem(int i, TClientItem v)
        {
            switch (i)
            {
                case 0: UseItems0 = v; break; case 1: UseItems1 = v; break; case 2: UseItems2 = v; break;
                case 3: UseItems3 = v; break; case 4: UseItems4 = v; break; case 5: UseItems5 = v; break;
                case 6: UseItems6 = v; break; case 7: UseItems7 = v; break; case 8: UseItems8 = v; break;
                case 9: UseItems9 = v; break; case 10: UseItems10 = v; break; case 11: UseItems11 = v; break;
                case 12: UseItems12 = v; break;
            }
        }
    }

    public struct TDropItem
    {
        public int Id;
        public ushort X;
        public ushort Y;
        public ushort Looks;
        public uint FlashTime;
        public bool BoFlash;
        public uint FlashStepTime;
        public int FlashStep;
        public ShortString14 Name;
    }

    /// <summary>
    /// TDefMagic —— 记录。它被 TClientMagic 内嵌并按 sizeof 编码发给客户端，
    /// 因此必须是 blittable struct（NeedLevel/MaxTrain 用 [InlineArray] 表达定长数组）。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TDefMagic
    {
        public ushort MagicId;
        public ShortString12 MagicName;
        public byte EffectType;
        public byte Effect;
        public ushort Spell;
        public ushort MinPower;
        public byte NeedLevel0, NeedLevel1, NeedLevel2, NeedLevel3;   // array[0..3] of byte
        public int MaxTrain0, MaxTrain1, MaxTrain2, MaxTrain3;        // array[0..3] of integer
        public byte MaxTrainLevel;
        public byte Job;
        public int DelayTime;
        public byte DefSpell;
        public byte DefMinPower;
        public ushort MaxPower;
        public byte DefMaxPower;
        public ShortString15 Desc;

        /// <summary>NeedLevel[i]（Delphi 的 array[0..3] of byte）。</summary>
        public byte NeedLevelAt(int i) => i switch
        {
            0 => NeedLevel0,
            1 => NeedLevel1,
            2 => NeedLevel2,
            _ => NeedLevel3,
        };

        /// <summary>MaxTrain[i]（Delphi 的 array[0..3] of integer）。</summary>
        public int MaxTrainAt(int i) => i switch
        {
            0 => MaxTrain0,
            1 => MaxTrain1,
            2 => MaxTrain2,
            _ => MaxTrain3,
        };
    }

    /// <summary>PTDefMagic —— 指向魔法定义记录的指针（引用包装）。</summary>
    public class TDefMagicRef
    {
        public TDefMagic Value;
    }

    /// <summary>
    /// TUserMagic —— Delphi 中以 PTUserMagic 形式存入 TList（指针语义），
    /// 因此这里用 class 表示，PTUserMagic 等价于 TUserMagic 引用。
    /// </summary>
    public class TUserMagic
    {
        public TDefMagicRef pDef;   // PTDefMagic（不允许为 nil）
        public ushort MagicId;
        public byte Level;
        public byte Key;            // Delphi Char = AnsiChar（1 字节）
        public int CurTrain;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TClientMagic
    {
        public byte Key;
        public byte Level;
        public int CurTrain;
        public TDefMagic Def;
    }

    public struct TFriend
    {
        public string CharID;
        public byte Status;
        public string Memo;
    }

    public struct TMail
    {
        public string Sender;
        public string Date;
        public string Mail;
        public byte Status;
    }

    public struct TSkillInfo
    {
        public ushort SkillIndex;
        public ushort Reserved;
        public int CurTrain;
    }

    public struct TMapItem
    {
        public TUserItem useritem;
        public ShortString14 Name;
        public ushort Looks;
        public byte AniCount;
        public byte Reserved;
        public int Count;
        public object Ownership;    // TObject
        public uint Droptime;
        public object Droper;
    }

    public class TVisibleItemInfo
    {
        public byte check;
        public ushort x;
        public ushort y;
        public int Id;
        public ShortString14 Name;
        public ushort looks;
    }

    public class TVisibleActor
    {
        public byte check;
        public object cret;
    }

    public struct TMapEventInfo
    {
        public byte check;
        public int X;
        public int Y;
        public object EventObject;  // TMapEvent
    }

    public class TGateInfo
    {
        public byte GateType;
        public object EnterEnvir;   // TEnvirnoment
        public int EnterX;
        public int EnterY;
    }

    public class TAThing
    {
        public byte Shape;
        public object AObject;
        public uint ATime;
    }

    public struct TMapInfo
    {
        public byte MoveAttr;       // 0:可走 1:不可走 2:不可走且不可飞
        public bool Door;
        public byte Area;
        public byte Reserved;
        public TList OBJList;       // list of TAThing
    }

    public struct TUserEntryInfo
    {
        public ShortString10 LoginId;
        public ShortString10 Password;
        public ShortString20 UserName;
        public ShortString14 SSNo;
        public ShortString14 Phone;
        public ShortString20 Quiz;
        public ShortString12 Answer;
        public ShortString40 EMail;
    }

    public struct TUserEntryAddInfo
    {
        public ShortString20 Quiz2;
        public ShortString12 Answer2;
        public ShortString10 Birthday;
        public ShortString13 MobilePhone;
        public ShortString20 Memo1;
        public ShortString20 Memo2;
    }

    public struct TUserCharacterInfo
    {
        public ShortString14 Name;
        public byte Sex;
        public byte Hair;
        public byte Job;
        public byte Level;
        public int Feature;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TLoadHuman
    {
        public Bytes21 UsrId;
        public Bytes20 ChrName;
        public Bytes15 UsrAddr;
        public int CertifyCode;
    }

    public struct TMonsterInfo
    {
        public ShortString14 Name;
        public byte Race;
        public byte RaceImg;
        public ushort Appr;
        public byte Level;
        public byte LifeAttrib;
        public byte CoolEye;
        public ushort Exp;
        public ushort HP;
        public ushort MP;
        public byte AC;
        public byte MAC;
        public byte DC;
        public byte MaxDC;
        public byte MC;
        public byte SC;
        public byte Speed;
        public byte Hit;
        public ushort WalkSpeed;
        public ushort WalkStep;
        public ushort WalkWait;
        public ushort AttackSpeed;
        public TList ItemList;
    }

    /// <summary>
    /// Grobal2.pas 670：刷怪区。
    /// 【事实】Delphi 里以 PTZenInfo（指针）到处传递，`ProcessMonsters` 会直接改 `pz.Mons` /
    /// `pz.StartTime`，因此这里必须是引用类型（class），不能用 struct。
    /// </summary>
    public class TZenInfo
    {
        public ShortString14 MapName;
        public int X;
        public int Y;
        public ShortString14 MonName;
        public int MonRace;
        public int Area;
        public int Count;
        public uint ZenTime;
        public uint StartTime;
        public TList Mons;
        public int SmallZenRate;
    }

    public struct TMonItemInfo
    {
        public int SelPoint;
        public int MaxPoint;
        public ShortString14 ItemName;
        public int Count;
    }

    /// <summary>
    /// ObjNpc.pas 的 TMarketProduct。
    /// 【事实】原文以 PTMarketProduct 指针存入 ProductList 并就地改 ZenTime，
    /// 因此这里必须是引用类型（class）。
    /// </summary>
    public class TMarketProduct
    {
        public ShortString14 GoodsName;
        public int Count;
        public int ZenHour;
        public uint ZenTime;
    }

    public struct TQDDinfo
    {
        public int Index;
        public string Title;
        public TStringList SList;
    }

    // ======================================================================
    // 常量（Grobal2.pas 的 const 段）
    // ======================================================================
    public static class Grobal2
    {
        /// <summary>sizeof(TMsgHeader) = 20.</summary>
        public const int MSG_HEADER_SIZE = 20;

        /// <summary>sizeof(TDefaultMessage) = 12.</summary>
        public const int DEFAULT_MSG_SIZE = 12;

        // ---- M2Share.pas 的等级经验表（NEEDEXPS 下标 1..MAXLEVEL）----
        public const int MAXLEVEL = 61;
        public static readonly uint[] NEEDEXPS = new uint[]
        {
            0,
            100, 200, 300, 400, 600, 900, 1200, 1700, 2500, 6000,
            8000, 10000, 15000, 30000, 40000, 50000, 70000, 100000, 120000, 140000,
            250000, 300000, 350000, 400000, 500000, 700000, 1000000, 1400000, 1800000, 2000000,
            2400000, 2800000, 3200000, 3600000, 4000000, 4800000, 5600000, 8200000, 9000000, 12000000,
            16000000, 30000000, 50000000, 80000000, 120000000, 160000000, 200000000, 250000000, 300000000, 350000000,
            400000000, 480000000, 560000000, 640000000, 740000000, 840000000, 950000000, 1070000000, 1200000000, 1500000000,
            1500000000
        };

        public const int DEFBLOCKSIZE = 16;
        public const int BUFFERSIZE = 10000;

        // ---- 非 EI 分支的容量常量 ----
        public const int MAXBAGITEM = 46;
        public const int MAXHORSEBAG = 30;
        public const int MAXUSERMAGIC = 20;
        public const int MAXSAVEITEM = 50;
        public const int MAXQUESTINDEXBYTE = 24;
        public const int MAXQUESTBYTE = 176;

        // 客户端/服务端通用
        public const int LOGICALMAPUNIT = 40;
        public const int UNITX = 48;
        public const int UNITY = 32;
        public const int HALFX = 24;
        public const int HALFY = 16;

        public const int OS_MOVINGOBJECT = 1;
        public const int OS_ITEMOBJECT = 2;
        public const int OS_EVENTOBJECT = 3;
        public const int OS_GATEOBJECT = 4;
        public const int OS_SWITCHOBJECT = 5;
        public const int OS_MAPEVENT = 6;
        public const int OS_DOOR = 7;
        public const int OS_ROON = 8;

        public const int POISON_DECHEALTH = 0;
        public const int POISON_DAMAGEARMOR = 1;
        public const int STATE_BLUECHAR = 2;
        public const int POISON_DONTMOVE = 4;
        public const int POISON_STONE = 5;
        public const int STATE_TRANSPARENT = 8;
        public const int STATE_DEFENCEUP = 9;
        public const int STATE_MAGDEFENCEUP = 10;
        public const int STATE_BUBBLEDEFENCEUP = 11;

        public const int EABIL_DCUP = 0;
        public const int EABIL_MCUP = 1;
        public const int EABIL_SCUP = 2;
        public const int EABIL_HITSPEEDUP = 3;
        public const int EABIL_HPUP = 4;
        public const int EABIL_MPUP = 5;

        public const int IDC_UNIDENTIFIED = 0x01;
        public const int IDC_UNABLETAKEOFF = 0x02;
        public const int IDC_NEVERTAKEOFF = 0x04;
        public const int IDC_DIEANDBREAK = 0x08;
        public const int IDC_NEVERLOSE = 0x10;

        public const int STATE_STONE_MODE = 0x00000001;
        public const int STATE_OPENHEATH = 0x00000002;

        public const int HAM_ALL = 0;
        public const int HAM_PEACE = 1;
        public const int HAM_GROUP = 2;
        public const int HAM_GUILD = 3;
        public const int HAM_PKATTACK = 4;
        public const int HAM_MAXCOUNT = 5;

        public const int AREA_FIGHT = 0x01;
        public const int AREA_SAFE = 0x02;
        public const int AREA_FREEPK = 0x04;

        public const int HM_HIT = 0;
        public const int HM_HEAVYHIT = 1;
        public const int HM_BIGHIT = 2;
        public const int HM_POWERHIT = 3;
        public const int HM_LONGHIT = 4;
        public const int HM_WIDEHIT = 5;
        public const int HM_CROSSHIT = 6;
        public const int HM_FIREHIT = 7;

        // SM_ 服务端 -> 客户端
        public const int SM_TEST = 1;
        public const int SM_STOPACTIONS = 2;
        public const int SM_ACTION_MIN = 5;
        public const int SM_THROW = 5;
        public const int SM_RUSH = 6;
        public const int SM_RUSHKUNG = 7;
        public const int SM_FIREHIT = 8;
        public const int SM_BACKSTEP = 9;
        public const int SM_TURN = 10;
        public const int SM_WALK = 11;
        public const int SM_SITDOWN = 12;
        public const int SM_RUN = 13;
        public const int SM_HIT = 14;
        public const int SM_HEAVYHIT = 15;
        public const int SM_BIGHIT = 16;
        public const int SM_SPELL = 17;
        public const int SM_POWERHIT = 18;
        public const int SM_LONGHIT = 19;
        public const int SM_DIGUP = 20;
        public const int SM_DIGDOWN = 21;
        public const int SM_FLYAXE = 22;
        public const int SM_LIGHTING = 23;
        public const int SM_WIDEHIT = 24;
        public const int SM_ACTION_MAX = 25;
        public const int SM_CROSSHIT = 35;
        public const int SM_ACTION2_MIN = 1000;
        public const int SM_ACTION2_MAX = 1099;
        public const int SM_DIE = 26;
        public const int SM_ALIVE = 27;
        public const int SM_MOVEFAIL = 28;
        public const int SM_HIDE = 29;
        public const int SM_DISAPPEAR = 30;
        public const int SM_STRUCK = 31;
        public const int SM_DEATH = 32;
        public const int SM_SKELETON = 33;
        public const int SM_NOWDEATH = 34;
        public const int SM_HEAR = 40;
        public const int SM_FEATURECHANGED = 41;
        public const int SM_USERNAME = 42;
        public const int SM_WINEXP = 44;
        public const int SM_LEVELUP = 45;
        public const int SM_DAYCHANGING = 46;
        public const int SM_LOGON = 50;
        public const int SM_NEWMAP = 51;
        public const int SM_ABILITY = 52;
        public const int SM_HEALTHSPELLCHANGED = 53;
        public const int SM_MAPDESCRIPTION = 54;
        public const int SM_SYSMESSAGE = 100;
        public const int SM_GROUPMESSAGE = 101;
        public const int SM_CRY = 102;
        public const int SM_WHISPER = 103;
        public const int SM_GUILDMESSAGE = 104;
        public const int SM_ADDITEM = 200;
        public const int SM_BAGITEMS = 201;
        public const int SM_DELITEM = 202;
        public const int SM_UPDATEITEM = 203;
        public const int SM_ADDMAGIC = 210;
        public const int SM_SENDMYMAGIC = 211;
        public const int SM_DELMAGIC = 212;
        public const int SM_VERSION_AVAILABLE = 500;
        public const int SM_VERSION_FAIL = 501;
        public const int SM_PASSWD_SUCCESS = 502;
        public const int SM_PASSWD_FAIL = 503;
        public const int SM_NEWID_SUCCESS = 504;
        public const int SM_NEWID_FAIL = 505;
        public const int SM_CHGPASSWD_SUCCESS = 506;
        public const int SM_CHGPASSWD_FAIL = 507;
        public const int SM_QUERYCHR = 520;
        public const int SM_NEWCHR_SUCCESS = 521;
        public const int SM_NEWCHR_FAIL = 522;
        public const int SM_DELCHR_SUCCESS = 523;
        public const int SM_DELCHR_FAIL = 524;
        public const int SM_STARTPLAY = 525;
        public const int SM_STARTFAIL = 526;
        public const int SM_QUERYCHR_FAIL = 527;
        public const int SM_OUTOFCONNECTION = 528;
        public const int SM_PASSOK_SELECTSERVER = 529;
        public const int SM_SELECTSERVER_OK = 530;
        public const int SM_NEEDUPDATE_ACCOUNT = 531;
        public const int SM_UPDATEID_SUCCESS = 532;
        public const int SM_UPDATEID_FAIL = 533;
        public const int SM_PASSOK_WRONGSSN = 534;
        public const int SM_NOT_IN_SERVICE = 535;
        public const int SM_DROPITEM_SUCCESS = 600;
        public const int SM_DROPITEM_FAIL = 601;
        public const int SM_ITEMSHOW = 610;
        public const int SM_ITEMHIDE = 611;
        public const int SM_OPENDOOR_OK = 612;
        public const int SM_OPENDOOR_LOCK = 613;
        public const int SM_CLOSEDOOR = 614;
        public const int SM_TAKEON_OK = 615;
        public const int SM_TAKEON_FAIL = 616;
        public const int SM_EXCHGTAKEON_OK = 617;
        public const int SM_EXCHGTAKEON_FAIL = 618;
        public const int SM_TAKEOFF_OK = 619;
        public const int SM_TAKEOFF_FAIL = 620;
        public const int SM_SENDUSEITEMS = 621;
        public const int SM_WEIGHTCHANGED = 622;
        public const int SM_CLEAROBJECTS = 633;
        public const int SM_CHANGEMAP = 634;
        public const int SM_EAT_OK = 635;
        public const int SM_EAT_FAIL = 636;
        public const int SM_BUTCH = 637;
        public const int SM_MAGICFIRE = 638;
        public const int SM_MAGICFIRE_FAIL = 639;
        public const int SM_MAGIC_LVEXP = 640;
        public const int SM_SOUND = 641;
        public const int SM_DURACHANGE = 642;
        public const int SM_MERCHANTSAY = 643;
        public const int SM_MERCHANTDLGCLOSE = 644;
        public const int SM_SENDGOODSLIST = 645;
        public const int SM_SENDUSERSELL = 646;
        public const int SM_SENDBUYPRICE = 647;
        public const int SM_USERSELLITEM_OK = 648;
        public const int SM_USERSELLITEM_FAIL = 649;
        public const int SM_BUYITEM_SUCCESS = 650;
        public const int SM_BUYITEM_FAIL = 651;
        public const int SM_SENDDETAILGOODSLIST = 652;
        public const int SM_GOLDCHANGED = 653;
        public const int SM_CHANGELIGHT = 654;
        public const int SM_LAMPCHANGEDURA = 655;
        public const int SM_CHANGENAMECOLOR = 656;
        public const int SM_CHARSTATUSCHANGED = 657;
        public const int SM_SENDNOTICE = 658;
        public const int SM_GROUPMODECHANGED = 659;
        public const int SM_CREATEGROUP_OK = 660;
        public const int SM_CREATEGROUP_FAIL = 661;
        public const int SM_GROUPADDMEM_OK = 662;
        public const int SM_GROUPDELMEM_OK = 663;
        public const int SM_GROUPADDMEM_FAIL = 664;
        public const int SM_GROUPDELMEM_FAIL = 665;
        public const int SM_GROUPCANCEL = 666;
        public const int SM_GROUPMEMBERS = 667;
        public const int SM_SENDUSERREPAIR = 668;
        public const int SM_USERREPAIRITEM_OK = 669;
        public const int SM_USERREPAIRITEM_FAIL = 670;
        public const int SM_SENDREPAIRCOST = 671;
        public const int SM_DEALMENU = 673;
        public const int SM_DEALTRY_FAIL = 674;
        public const int SM_DEALADDITEM_OK = 675;
        public const int SM_DEALADDITEM_FAIL = 676;
        public const int SM_DEALDELITEM_OK = 677;
        public const int SM_DEALDELITEM_FAIL = 678;
        public const int SM_DEALCANCEL = 681;
        public const int SM_DEALREMOTEADDITEM = 682;
        public const int SM_DEALREMOTEDELITEM = 683;
        public const int SM_DEALCHGGOLD_OK = 684;
        public const int SM_DEALCHGGOLD_FAIL = 685;
        public const int SM_DEALREMOTECHGGOLD = 686;
        public const int SM_DEALSUCCESS = 687;
        public const int SM_SENDUSERSTORAGEITEM = 700;
        public const int SM_STORAGE_OK = 701;
        public const int SM_STORAGE_FULL = 702;
        public const int SM_STORAGE_FAIL = 703;
        public const int SM_SAVEITEMLIST = 704;
        public const int SM_TAKEBACKSTORAGEITEM_OK = 705;
        public const int SM_TAKEBACKSTORAGEITEM_FAIL = 706;
        public const int SM_TAKEBACKSTORAGEITEM_FULLBAG = 707;
        public const int SM_AREASTATE = 708;
        public const int SM_DELITEMS = 709;
        public const int SM_READMINIMAP_OK = 710;
        public const int SM_READMINIMAP_FAIL = 711;
        public const int SM_SENDUSERMAKEDRUGITEMLIST = 712;
        public const int SM_MAKEDRUG_SUCCESS = 713;
        public const int SM_MAKEDRUG_FAIL = 714;
        public const int SM_ALLOWPOWERHIT = 715;
        public const int SM_NORMALEFFECT = 716;
        public const int SM_CHANGEGUILDNAME = 750;
        public const int SM_SENDUSERSTATE = 751;
        public const int SM_SUBABILITY = 752;
        public const int SM_OPENGUILDDLG = 753;
        public const int SM_OPENGUILDDLG_FAIL = 754;
        public const int SM_SENDGUILDHOME = 755;
        public const int SM_SENDGUILDMEMBERLIST = 756;
        public const int SM_GUILDADDMEMBER_OK = 757;
        public const int SM_GUILDADDMEMBER_FAIL = 758;
        public const int SM_GUILDDELMEMBER_OK = 759;
        public const int SM_GUILDDELMEMBER_FAIL = 760;
        public const int SM_GUILDRANKUPDATE_FAIL = 761;
        public const int SM_BUILDGUILD_OK = 762;
        public const int SM_BUILDGUILD_FAIL = 763;
        public const int SM_DONATE_FAIL = 764;
        public const int SM_DONATE_OK = 765;
        public const int SM_MYSTATUS = 766;
        public const int SM_MENU_OK = 767;
        public const int SM_GUILDMAKEALLY_OK = 768;
        public const int SM_GUILDMAKEALLY_FAIL = 769;
        public const int SM_GUILDBREAKALLY_OK = 770;
        public const int SM_GUILDBREAKALLY_FAIL = 771;
        public const int SM_DLGMSG = 772;
        public const int SM_SPACEMOVE_HIDE = 800;
        public const int SM_SPACEMOVE_SHOW = 801;
        public const int SM_RECONNECT = 802;
        public const int SM_GHOST = 803;
        public const int SM_SHOWEVENT = 804;
        public const int SM_HIDEEVENT = 805;
        public const int SM_SPACEMOVE_HIDE2 = 806;
        public const int SM_SPACEMOVE_SHOW2 = 807;
        public const int SM_TIMECHECK_MSG = 810;
        public const int SM_ADJUST_BONUS = 811;
        public const int SM_FRIEND_DELETE = 812;
        public const int SM_FRIEND_INFO = 813;
        public const int SM_FRIEND_RESULT = 814;
        public const int SM_TAG_ALARM = 815;
        public const int SM_TAG_LIST = 816;
        public const int SM_TAG_INFO = 817;
        public const int SM_TAG_REJECT_LIST = 818;
        public const int SM_TAG_REJECT_ADD = 819;
        public const int SM_TAG_REJECT_DELETE = 820;
        public const int SM_TAG_RESULT = 821;
        public const int SM_USER_INFO = 822;
        public const int SM_OPENHEALTH = 1100;
        public const int SM_CLOSEHEALTH = 1101;
        public const int SM_BREAKWEAPON = 1102;
        public const int SM_INSTANCEHEALGUAGE = 1103;
        public const int SM_CHANGEFACE = 1104;
        public const int SM_NEXTTIME_PASSWORD = 1105;
        public const int SM_CHECK_CLIENTVALID = 1106;
        public const int SM_PLAYDICE = 1200;
        public const int SM_GROUPPOS = 1312;

        // CM_ 客户端 -> 服务端
        public const int CM_PROTOCOL = 2000;
        public const int CM_IDPASSWORD = 2001;
        public const int CM_ADDNEWUSER = 2002;
        public const int CM_CHANGEPASSWORD = 2003;
        public const int CM_UPDATEUSER = 2004;
        public const int CM_QUERYCHR = 100;
        public const int CM_NEWCHR = 101;
        public const int CM_DELCHR = 102;
        public const int CM_SELCHR = 103;
        public const int CM_SELECTSERVER = 104;
        public const int CM_THROW = 3005;
        public const int CM_TURN = 3010;
        public const int CM_WALK = 3011;
        public const int CM_SITDOWN = 3012;
        public const int CM_RUN = 3013;
        public const int CM_HIT = 3014;
        public const int CM_HEAVYHIT = 3015;
        public const int CM_BIGHIT = 3016;
        public const int CM_SPELL = 3017;
        public const int CM_POWERHIT = 3018;
        public const int CM_LONGHIT = 3019;
        public const int CM_WIDEHIT = 3024;
        public const int CM_FIREHIT = 3025;
        public const int CM_SAY = 3030;
        public const int CM_CROSSHIT = 3035;
        public const int CM_QUERYUSERNAME = 80;
        public const int CM_QUERYBAGITEMS = 81;
        public const int CM_QUERYUSERSTATE = 82;
        public const int CM_DROPITEM = 1000;
        public const int CM_PICKUP = 1001;
        public const int CM_OPENDOOR = 1002;
        public const int CM_TAKEONITEM = 1003;
        public const int CM_TAKEOFFITEM = 1004;
        public const int CM_EXCHGTAKEONITEM = 1005;
        public const int CM_EAT = 1006;
        public const int CM_BUTCH = 1007;
        public const int CM_MAGICKEYCHANGE = 1008;
        public const int CM_SOFTCLOSE = 1009;
        public const int CM_CLICKNPC = 1010;
        public const int CM_MERCHANTDLGSELECT = 1011;
        public const int CM_MERCHANTQUERYSELLPRICE = 1012;
        public const int CM_USERSELLITEM = 1013;
        public const int CM_USERBUYITEM = 1014;
        public const int CM_USERGETDETAILITEM = 1015;
        public const int CM_DROPGOLD = 1016;
        public const int CM_TEST = 1017;
        public const int CM_LOGINNOTICEOK = 1018;
        public const int CM_GROUPMODE = 1019;
        public const int CM_CREATEGROUP = 1020;
        public const int CM_ADDGROUPMEMBER = 1021;
        public const int CM_DELGROUPMEMBER = 1022;
        public const int CM_USERREPAIRITEM = 1023;
        public const int CM_MERCHANTQUERYREPAIRCOST = 1024;
        public const int CM_DEALTRY = 1025;
        public const int CM_DEALADDITEM = 1026;
        public const int CM_DEALDELITEM = 1027;
        public const int CM_DEALCANCEL = 1028;
        public const int CM_DEALCHGGOLD = 1029;
        public const int CM_DEALEND = 1030;
        public const int CM_USERSTORAGEITEM = 1031;
        public const int CM_USERTAKEBACKSTORAGEITEM = 1032;
        public const int CM_WANTMINIMAP = 1033;
        public const int CM_USERMAKEDRUGITEM = 1034;
        public const int CM_OPENGUILDDLG = 1035;
        public const int CM_GUILDHOME = 1036;
        public const int CM_GUILDMEMBERLIST = 1037;
        public const int CM_GUILDADDMEMBER = 1038;
        public const int CM_GUILDDELMEMBER = 1039;
        public const int CM_GUILDUPDATENOTICE = 1040;
        public const int CM_GUILDUPDATERANKINFO = 1041;
        public const int CM_SPEEDHACKUSER = 1042;
        public const int CM_ADJUST_BONUS = 1043;
        public const int CM_GUILDMAKEALLY = 1044;
        public const int CM_GUILDBREAKALLY = 1045;
        public const int CM_FRIEND_ADD = 1046;
        public const int CM_FRIEND_DELETE = 1047;
        public const int CM_FRIEND_EDIT = 1048;
        public const int CM_FRIEND_LIST = 1049;
        public const int CM_TAG_ADD = 1050;
        public const int CM_TAG_DELETE = 1051;
        public const int CM_TAG_SETINFO = 1052;
        public const int CM_TAG_LIST = 1053;
        public const int CM_TAG_NOTREADCOUNT = 1054;
        public const int CM_TAG_REJECT_LIST = 1055;
        public const int CM_TAG_REJECT_ADD = 1056;
        public const int CM_TAG_REJECT_DELETE = 1057;
        public const int CM_CLIENT_CHECKTIME = 1100;

        // RM_ 服务端内部消息
        public const int RM_TURN = 10001;
        public const int RM_WALK = 10002;
        public const int RM_RUN = 10003;
        public const int RM_HIT = 10004;
        public const int RM_HEAVYHIT = 10005;
        public const int RM_BIGHIT = 10006;
        public const int RM_SPELL = 10007;
        public const int RM_POWERHIT = 10008;
        public const int RM_SITDOWN = 10009;
        public const int RM_MOVEFAIL = 10010;
        public const int RM_LONGHIT = 10011;
        public const int RM_WIDEHIT = 10012;
        public const int RM_PUSH = 10013;
        public const int RM_FIREHIT = 10014;
        public const int RM_RUSH = 10015;
        public const int RM_RUSHKUNG = 10016;
        public const int RM_CROSSHIT = 10017;
        public const int RM_DECREFOBJCOUNT = 10018;
        public const int RM_STRUCK = 10020;
        public const int RM_DEATH = 10021;
        public const int RM_DISAPPEAR = 10022;
        public const int RM_SKELETON = 10024;
        public const int RM_MAGSTRUCK = 10025;
        public const int RM_MAGHEALING = 10026;
        public const int RM_STRUCK_MAG = 10027;
        public const int RM_MAGSTRUCK_MINE = 10028;
        public const int RM_HEAR = 10030;
        public const int RM_WHISPER = 10031;
        public const int RM_CRY = 10032;
        public const int RM_LOGON = 10050;
        public const int RM_ABILITY = 10051;
        public const int RM_HEALTHSPELLCHANGED = 10052;
        public const int RM_DAYCHANGING = 10053;
        public const int RM_USERNAME = 10043;
        public const int RM_WINEXP = 10044;
        public const int RM_LEVELUP = 10045;
        public const int RM_CHANGENAMECOLOR = 10046;
        public const int RM_SYSMESSAGE = 10100;
        public const int RM_REFMESSAGE = 10101;
        public const int RM_GROUPMESSAGE = 10102;
        public const int RM_SYSMESSAGE2 = 10103;
        public const int RM_GUILDMESSAGE = 10104;
        public const int RM_SYSMSG_BLUE = 10105;
        public const int RM_ITEMSHOW = 10110;
        public const int RM_ITEMHIDE = 10111;
        public const int RM_OPENDOOR_OK = 10112;
        public const int RM_CLOSEDOOR = 10113;
        public const int RM_SENDUSEITEMS = 10114;
        public const int RM_WEIGHTCHANGED = 10115;
        public const int RM_FEATURECHANGED = 10116;
        public const int RM_CLEAROBJECTS = 10117;
        public const int RM_CHANGEMAP = 10118;
        public const int RM_BUTCH = 10119;
        public const int RM_MAGICFIRE = 10120;
        public const int RM_MAGICFIRE_FAIL = 10121;
        public const int RM_SENDMYMAGIC = 10122;
        public const int RM_MAGIC_LVEXP = 10123;
        public const int RM_SOUND = 10124;
        public const int RM_DURACHANGE = 10125;
        public const int RM_MERCHANTSAY = 10126;
        public const int RM_MERCHANTDLGCLOSE = 10127;
        public const int RM_SENDGOODSLIST = 10128;
        public const int RM_SENDUSERSELL = 10129;
        public const int RM_SENDBUYPRICE = 10130;
        public const int RM_USERSELLITEM_OK = 10131;
        public const int RM_USERSELLITEM_FAIL = 10132;
        public const int RM_BUYITEM_SUCCESS = 10133;
        public const int RM_BUYITEM_FAIL = 10134;
        public const int RM_SENDDETAILGOODSLIST = 10135;
        public const int RM_GOLDCHANGED = 10136;
        public const int RM_CHANGELIGHT = 10137;
        public const int RM_LAMPCHANGEDURA = 10138;
        public const int RM_CHARSTATUSCHANGED = 10139;
        public const int RM_GROUPCANCEL = 10140;
        public const int RM_SENDUSERREPAIR = 10141;
        public const int RM_SENDREPAIRCOST = 10142;
        public const int RM_USERREPAIRITEM_OK = 10143;
        public const int RM_USERREPAIRITEM_FAIL = 10144;
        public const int RM_SENDUSERSTORAGEITEM = 10146;
        public const int RM_SENDUSERSTORAGEITEMLIST = 10147;
        public const int RM_DELITEMS = 10148;
        public const int RM_SENDUSERMAKEDRUGITEMLIST = 10149;
        public const int RM_MAKEDRUG_SUCCESS = 10150;
        public const int RM_MAKEDRUG_FAIL = 10151;
        public const int RM_SENDUSERSPECIALREPAIR = 10152;
        public const int RM_ALIVE = 10153;
        public const int RM_DELAYMAGIC = 10154;
        public const int RM_RANDOMSPACEMOVE = 10155;
        public const int RM_DIGUP = 10200;
        public const int RM_DIGDOWN = 10201;
        public const int RM_FLYAXE = 10202;
        public const int RM_ALLOWPOWERHIT = 10203;
        public const int RM_LIGHTING = 10204;
        public const int RM_NORMALEFFECT = 10205;
        public const int RM_MAKEPOISON = 10300;
        public const int RM_CHANGEGUILDNAME = 10301;
        public const int RM_SUBABILITY = 10302;
        public const int RM_BUILDGUILD_OK = 10303;
        public const int RM_BUILDGUILD_FAIL = 10304;
        public const int RM_DONATE_FAIL = 10305;
        public const int RM_DONATE_OK = 10306;
        public const int RM_MYSTATUS = 10307;
        public const int RM_TRANSPARENT = 10308;
        public const int RM_MENU_OK = 10309;
        public const int RM_SPACEMOVE_HIDE = 10330;
        public const int RM_SPACEMOVE_SHOW = 10331;
        public const int RM_RECONNECT = 10332;
        public const int RM_HIDEEVENT = 10333;
        public const int RM_SHOWEVENT = 10334;
        public const int RM_SPACEMOVE_HIDE2 = 10335;
        public const int RM_SPACEMOVE_SHOW2 = 10336;
        public const int RM_ZEN_BEE = 10337;
        public const int RM_DELAYATTACK = 10338;
        public const int RM_ADJUST_BONUS = 10400;
        public const int RM_MAKE_SLAVE = 10401;
        public const int RM_OPENHEALTH = 10410;
        public const int RM_CLOSEHEALTH = 10411;
        public const int RM_DOOPENHEALTH = 10412;
        public const int RM_BREAKWEAPON = 10413;
        public const int RM_INSTANCEHEALGUAGE = 10414;
        public const int RM_CHANGEFACE = 10415;
        public const int RM_NEXTTIME_PASSWORD = 10416;
        public const int RM_DOSTARTUPQUEST = 10417;
        public const int RM_PLAYDICE = 10500;
        public const int RM_GROUPPOS = 11008;

        // ISM_ 登录网关/服务器间
        public const int ISM_PASSWDSUCCESS = 100;
        public const int ISM_CANCELADMISSION = 101;
        public const int ISM_USERCLOSED = 102;
        public const int ISM_USERCOUNT = 103;
        public const int ISM_TOTALUSERCOUNT = 104;
        public const int ISM_SHIFTVENTURESERVER = 110;
        public const int ISM_ACCOUNTEXPIRED = 111;
        public const int ISM_GAMETIMEOFTIMECARDUSER = 112;
        public const int ISM_USAGEINFORMATION = 113;
        public const int ISM_USERSERVERCHANGE = 200;
        public const int ISM_USERLOGON = 201;
        public const int ISM_USERLOGOUT = 202;
        public const int ISM_WHISPER = 203;
        public const int ISM_SYSOPMSG = 204;
        public const int ISM_ADDGUILD = 205;
        public const int ISM_DELGUILD = 206;
        public const int ISM_RELOADGUILD = 207;
        public const int ISM_GUILDMSG = 208;
        public const int ISM_CHATPROHIBITION = 209;
        public const int ISM_CHATPROHIBITIONCANCEL = 210;
        public const int ISM_CHANGECASTLEOWNER = 211;
        public const int ISM_RELOADCASTLEINFO = 212;
        public const int ISM_RELOADADMIN = 213;
        public const int ISM_FRIEND_INFO = 214;
        public const int ISM_FRIEND_DELETE = 215;
        public const int ISM_FRIEND_OPEN = 216;
        public const int ISM_FRIEND_CLOSE = 217;
        public const int ISM_FRIEND_RESULT = 218;
        public const int ISM_TAG_SEND = 219;
        public const int ISM_TAG_RESULT = 220;
        public const int ISM_USER_INFO = 221;
        public const int ISM_CHANGESERVERRECIEVEOK = 222;

        // DB_ / DBR_
        public const int DB_LOADHUMANRCD = 100;
        public const int DB_SAVEHUMANRCD = 101;
        public const int DB_SAVEANDCHANGE = 102;
        public const int DB_IDPASSWD = 103;
        public const int DB_NEWUSERID = 104;
        public const int DB_CHANGEPASSWD = 105;
        public const int DB_QUERYCHR = 106;
        public const int DB_NEWCHR = 107;
        public const int DB_GETOTHERNAMES = 108;
        public const int DB_ISVALIDUSER = 111;
        public const int DB_DELCHR = 112;
        public const int DB_ISVALIDUSERWITHID = 113;
        public const int DB_CONNECTIONOPEN = 114;
        public const int DB_CONNECTIONCLOSE = 115;
        public const int DB_SAVELOGO = 116;
        public const int DB_GETACCOUNT = 117;
        public const int DB_SAVESPECFEE = 118;
        public const int DB_SAVELOGO2 = 119;
        public const int DB_GETSERVER = 120;
        public const int DB_CHANGESERVER = 121;
        public const int DB_LOGINCLOSEUSER = 122;
        public const int DB_RUNCLOSEUSER = 123;
        public const int DB_UPDATEUSERINFO = 124;
        public const int DB_FRIEND_LIST = 125;
        public const int DB_FRIEND_ADD = 126;
        public const int DB_FRIEND_DELETE = 127;
        public const int DB_FRIEND_OWNLIST = 128;
        public const int DB_FRIEND_EDIT = 129;
        public const int DB_TAG_ADD = 130;
        public const int DB_TAG_DELETE = 131;
        public const int DB_TAG_DELETEALL = 132;
        public const int DB_TAG_LIST = 133;
        public const int DB_TAG_SETINFO = 134;
        public const int DB_TAG_REJECT_ADD = 135;
        public const int DB_TAG_REJECT_DELETE = 136;
        public const int DB_TAG_REJECT_LIST = 137;
        public const int DB_TAG_NOTREADCOUNT = 138;
        public const int DBR_LOADHUMANRCD = 1100;
        public const int DBR_SAVEHUMANRCD = 1101;
        public const int DBR_IDPASSWD = 1103;
        public const int DBR_NEWUSERID = 1104;
        public const int DBR_CHANGEPASSWD = 1105;
        public const int DBR_QUERYCHR = 1106;
        public const int DBR_NEWCHR = 1107;
        public const int DBR_GETOTHERNAMES = 1108;
        public const int DBR_ISVALIDUSER = 1111;
        public const int DBR_DELCHR = 1112;
        public const int DBR_ISVALIDUSERWITHID = 1113;
        public const int DBR_GETACCOUNT = 1117;
        public const int DBR_GETSERVER = 1200;
        public const int DBR_CHANGESERVER = 1201;
        public const int DBR_UPDATEUSERINFO = 1202;
        public const int DBR_FRIEND_LIST = 1203;
        public const int DBR_FRIEND_WONLIST = 1204;
        public const int DBR_FRIEND_RESULT = 1205;
        public const int DBR_TAG_LIST = 1206;
        public const int DBR_TAG_REJECT_LIST = 1207;
        public const int DBR_TAG_NOTREADCOUNT = 1208;
        public const int DBR_TAG_RESULT = 1209;
        public const int DBR_FAIL = 2000;
        public const int DBR_NONE = 2000;

        // MSM_ / MCM_
        public const int MSM_LOGIN = 1;
        public const int MSM_GETUSERKEY = 100;
        public const int MSM_SELECTUSERKEY = 101;
        public const int MSM_GETGROUPKEY = 102;
        public const int MSM_SELECTGROUPKEY = 103;
        public const int MSM_UPDATEFEERCD = 120;
        public const int MSM_DELETEFEERCD = 121;
        public const int MSM_ADDFEERCD = 122;
        public const int MSM_GETTIMEOUTLIST = 123;
        public const int MCM_PASSWDSUCCESS = 10;
        public const int MCM_PASSWDFAIL = 11;
        public const int MCM_IDONUSE = 12;
        public const int MCM_GETFEERCD = 1000;
        public const int MCM_ADDFEERCD = 1001;
        public const int MCM_ENDTIMEOUT = 1002;
        public const int MCM_ONUSETIMEOUT = 1003;

        // 网关消息
        public const int GM_OPEN = 1;
        public const int GM_CLOSE = 2;
        public const int GM_CHECKSERVER = 3;
        public const int GM_CHECKCLIENT = 4;
        public const int GM_DATA = 5;
        public const int GM_SERVERUSERINDEX = 6;
        public const int GM_RECEIVE_OK = 7;
        public const int GM_TEST = 20;

        // 种族 / 外观
        public const int RC_USERHUMAN = 0;
        public const int RC_NPC = 10;
        public const int RC_DOORGUARD = 11;
        public const int RC_PEACENPC = 15;
        public const int RC_ARCHERPOLICE = 20;
        public const int RC_ANIMAL = 50;
        public const int RC_DEER = 52;
        public const int RC_WOLF = 53;
        public const int RC_TRAINER = 55;
        public const int RC_MONSTER = 80;
        public const int RC_OMA = 81;
        public const int RC_SPITSPIDER = 82;
        public const int RC_SLOWMONSTER = 83;
        public const int RC_SCORPION = 84;
        public const int RC_KILLINGHERB = 85;
        public const int RC_SKELETON = 86;
        public const int RC_DUALAXESKELETON = 87;
        public const int RC_HEAVYAXESKELETON = 88;
        public const int RC_KNIGHTSKELETON = 89;
        public const int RC_BIGKUDEKI = 90;
        public const int RC_MAGCOWFACEMON = 91;
        public const int RC_COWFACEKINGMON = 92;
        public const int RC_THORNDARK = 93;
        public const int RC_LIGHTINGZOMBI = 94;
        public const int RC_DIGOUTZOMBI = 95;
        public const int RC_ZILKINZOMBI = 96;
        public const int RC_COWMON = 97;
        public const int RC_WHITESKELETON = 100;
        public const int RC_SCULTUREMON = 101;
        public const int RC_SCULKING = 102;
        public const int RC_BEEQUEEN = 103;
        public const int RC_ARCHERMON = 104;
        public const int RC_GASMOTH = 105;
        public const int RC_DUNG = 106;
        public const int RC_CENTIPEDEKING = 107;
        public const int RC_BLACKPIG = 108;
        public const int RC_CASTLEDOOR = 110;
        public const int RC_WALL = 111;
        public const int RC_ARCHERGUARD = 112;
        public const int RC_ELFMON = 113;
        public const int RC_ELFWARRIORMON = 114;
        public const int RC_BIGHEARTMON = 115;
        public const int RC_SPIDERHOUSEMON = 116;
        public const int RC_EXPLOSIONSPIDER = 117;
        public const int RC_HIGHRISKSPIDER = 118;
        public const int RC_BIGPOISIONSPIDER = 119;
        public const int RC_SOCCERBALL = 120;
        public const int RC_BAMTREE = 121;
        public const int RC_SCULKING_2 = 122;
        public const int RC_BLACKSNAKEKING = 123;
        public const int RC_NOBLEPIGKING = 124;
        public const int RC_FEATHERKINGOFKING = 125;
        public const int RC_SKELETONKING = 126;
        public const int RC_TOXICGHOST = 127;
        public const int RC_SKELETONSOLDIER = 128;
        public const int RC_BANYAGUARD = 129;
        public const int RC_DEADCOWKING = 130;
        public const int RCC_HUMAN = 0;
        public const int RCC_GUARD = 12;
        public const int RCC_GUARD2 = 24;
        public const int RCC_MERCHANT = 50;
        public const int LA_CREATURE = 0;
        public const int LA_UNDEAD = 1;

        public const int MP_CANMOVE = 0;
        public const int MP_WALL = 1;
        public const int MP_HIGHWALL = 2;

        public const int DR_UP = 0;
        public const int DR_UPRIGHT = 1;
        public const int DR_RIGHT = 2;
        public const int DR_DOWNRIGHT = 3;
        public const int DR_DOWN = 4;
        public const int DR_DOWNLEFT = 5;
        public const int DR_LEFT = 6;
        public const int DR_UPLEFT = 7;

        public const int U_DRESS = 0;
        public const int U_WEAPON = 1;
        public const int U_RIGHTHAND = 2;
        public const int U_NECKLACE = 3;
        public const int U_HELMET = 4;
        public const int U_ARMRINGL = 5;
        public const int U_ARMRINGR = 6;
        public const int U_RINGL = 7;
        public const int U_RINGR = 8;
        public const int U_BUJUK = 9;
        public const int U_BELT = 10;
        public const int U_BOOTS = 11;
        public const int U_CHARM = 12;

        public const int UD_USER = 0;
        public const int UD_USER2 = 1;
        public const int UD_OBSERVER = 2;
        public const int UD_SYSOP = 3;
        public const int UD_ADMIN = 4;
        public const int UD_SUPERADMIN = 5;

        public const int ET_DIGOUTZOMBI = 1;
        public const int ET_MINE = 2;
        public const int ET_PILESTONES = 3;
        public const int ET_HOLYCURTAIN = 4;
        public const int ET_FIRE = 5;
        public const int ET_SCULPEICE = 6;
        public const int ET_HEARTPALP = 7;
        public const int ET_MINE2 = 8;

        // ObjBase.pas 70-72：未鉴定装备的 Shape
        public const int RING_OF_UNKNOWN = 130;
        public const int BRACELET_OF_UNKNOWN = 131;
        public const int HELMET_OF_UNKNOWN = 132;
        public const int NE_HEARTPALP = 1;

        public const int SWD_LONGHIT = 12;
        public const int SWD_WIDEHIT = 25;
        public const int SWD_FIREHIT = 26;
        public const int SWD_RUSHRUSH = 27;
        public const int SWD_CROSSHIT = 34;

        // 脚本 IF / Action
        public const int QI_CHECK = 1;
        public const int QI_RANDOM = 2;
        public const int QI_GENDER = 3;
        public const int QI_DAYTIME = 4;
        public const int QI_CHECKOPENUNIT = 5;
        public const int QI_CHECKUNIT = 6;
        public const int QI_CHECKLEVEL = 7;
        public const int QI_CHECKJOB = 8;
        public const int QI_CHECKITEM = 20;
        public const int QI_CHECKITEMW = 21;
        public const int QI_CHECKGOLD = 22;
        public const int QI_ISTAKEITEM = 23;
        public const int QI_CHECKDURA = 24;
        public const int QI_CHECKDURAEVA = 25;
        public const int QI_DAYOFWEEK = 26;
        public const int QI_TIMEHOUR = 27;
        public const int QI_TIMEMIN = 28;
        public const int QI_CHECKPKPOINT = 29;
        public const int QI_CHECKLUCKYPOINT = 30;
        public const int QI_CHECKMON_MAP = 31;
        public const int QI_CHECKMON_AREA = 32;
        public const int QI_CHECKHUM = 33;
        public const int QI_CHECKBAGGAGE = 34;
        public const int QI_CHECKNAMELIST = 35;
        public const int QI_CHECKANDDELETENAMELIST = 36;
        public const int QI_CHECKANDDELETEIDLIST = 37;
        public const int QI_IFGETDAILYQUEST = 40;
        public const int QI_CHECKDAILYQUEST = 41;
        public const int QI_RANDOMEX = 42;
        public const int QI_EQUAL = 135;
        public const int QI_LARGE = 136;
        public const int QI_SMALL = 137;

        public const int QA_SET = 1;
        public const int QA_TAKE = 2;
        public const int QA_GIVE = 3;
        public const int QA_TAKEW = 4;
        public const int QA_CLOSE = 5;
        public const int QA_RESET = 6;
        public const int QA_OPENUNIT = 7;
        public const int QA_SETUNIT = 8;
        public const int QA_RESETUNIT = 9;
        public const int QA_BREAK = 10;
        public const int QA_TIMERECALL = 11;
        public const int QA_PARAM1 = 12;
        public const int QA_PARAM2 = 13;
        public const int QA_PARAM3 = 14;
        public const int QA_PARAM4 = 15;
        public const int QA_MAPMOVE = 20;
        public const int QA_MAPRANDOM = 21;
        public const int QA_TAKECHECKITEM = 22;
        public const int QA_MONGEN = 23;
        public const int QA_MONCLEAR = 24;
        public const int QA_MOV = 25;
        public const int QA_INC = 26;
        public const int QA_DEC = 27;
        public const int QA_SUM = 28;
        public const int QA_BREAKTIMERECALL = 29;
        public const int QA_MOVRANDOM = 50;
        public const int QA_EXCHANGEMAP = 51;
        public const int QA_RECALLMAP = 52;
        public const int QA_ADDBATCH = 53;
        public const int QA_BATCHDELAY = 54;
        public const int QA_BATCHMOVE = 55;
        public const int QA_PLAYDICE = 56;
        public const int QA_ADDNAMELIST = 57;
        public const int QA_DELETENAMELIST = 58;
        public const int QA_RANDOMSETDAILYQUEST = 60;
        public const int QA_SETDAILYQUEST = 61;
        public const int QA_GOTOQUEST = 100;
        public const int QA_ENDQUEST = 101;
        public const int QA_GOTO = 102;

        // 版本
        public const int VERSION_NUMBER = 20030422;
        public const int VERSION_NUMBER_030328 = 20030328;
        public const int VERSION_NUMBER_030317 = 20030317;
        public const int VERSION_NUMBER_030211 = 20030211;
        public const int VERSION_NUMBER_030122 = 20030122;
        public const int VERSION_NUMBER_020819 = 20020819;
        public const int VERSION_NUMBER_0522 = 20020522;
        public const int VERSION_NUMBER_02_0403 = 20020403;
        public const int VERSION_NUMBER_01_1006 = 20011006;
        public const int VERSION_NUMBER_0925 = 20010925;
        public const int VERSION_NUMBER_0704 = 20010704;
        public const int VERSION_NUMBER_0419 = 20010419;
        public const int VERSION_NUMBER_0407 = 20010407;
        public const int VERSION_NUMBER_0305 = 20010305;
        public const int VERSION_NUMBER_0216 = 20010216;

        // 命令结果
        public const int CR_SUCCESS = 0;
        public const int CR_FAIL = 1;
        public const int CR_DONTFINDUSER = 2;
        public const int CR_DONTADD = 3;
        public const int CR_DONTDELETE = 4;
        public const int CR_DONTUPDATE = 5;
        public const int CR_DONTACCESS = 6;
        public const int CR_LISTISMAX = 7;
        public const int CR_LISTISMIN = 8;
        public const int CR_DBWAIT = 9;

        // 连接状态
        public const int CONNSTATE_UNKNOWN = 0;
        public const int CONNSTATE_DISCONNECT = 1;
        public const int CONNSTATE_NOUSE1 = 2;
        public const int CONNSTATE_NOUSE2 = 3;
        public const int CONNSTATE_CONNECT_0 = 4;
        public const int CONNSTATE_CONNECT_1 = 5;
        public const int CONNSTATE_CONNECT_2 = 6;
        public const int CONNSTATE_CONNECT_3 = 7;

        // 关系
        public const int RT_FRIENDS = 1;
        public const int RT_LOVERS = 2;
        public const int RT_MASTER = 3;
        public const int RT_DISCIPLE = 4;
        public const int RT_BLACKLIST = 8;

        // 标记
        public const int TAGSTATE_NOTREAD = 0;
        public const int TAGSTATE_READ = 1;
        public const int TAGSTATE_DONTDELETE = 2;
        public const int TAGSTATE_DELETED = 3;
        public const int TAGSTATE_WANTDELETABLE = 3;

        // ---- 函数 ----
        public static byte RACEfeature(int feature) => (byte)(feature & 0xFF);

        public static byte WEAPONfeature(int feature) => (byte)((feature >> 8) & 0xFF);

        public static byte HAIRfeature(int feature) => (byte)((feature >> 16) & 0xFF);

        public static byte DRESSfeature(int feature) => (byte)((feature >> 24) & 0xFF);

        public static ushort APPRfeature(int feature) => (ushort)((feature >> 16) & 0xFFFF);

        public static int MakeFeature(byte race, byte dress, byte weapon, byte face)
            => DelphiSys.MakeLong(DelphiSys.MakeWord(race, weapon), DelphiSys.MakeWord(face, dress));

        public static int MakeFeatureAp(byte race, byte state, ushort appear)
            => DelphiSys.MakeLong(DelphiSys.MakeWord(race, state), appear);

        public static TDefaultMessage MakeDefaultMsg(ushort msg, int soul, ushort wparam, ushort atag, ushort nseries)
        {
            TDefaultMessage r;
            r.Ident = msg;
            r.Recog = soul;
            r.Param = wparam;
            r.Tag = atag;
            r.Series = nseries;
            return r;
        }

        public static int UpInt(double r) => r > (int)r ? (int)r + 1 : (int)r;
    }
}