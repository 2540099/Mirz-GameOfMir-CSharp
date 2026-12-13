using System;
using System.Runtime.CompilerServices;
using Mir200.Common;
using Mir200.Compat;

namespace Mir200
{
    // Array[0..5] of byte / longword / integer 等定长数组
    [InlineArray(6)] public struct Bytes6 { private byte _e0; }
    [InlineArray(6)] public struct DWords6 { private uint _e0; }
    [InlineArray(12)] public struct DWords12 { private uint _e0; }
    [InlineArray(10)] public struct Ints10 { private int _e0; }
    [InlineArray(13)] public struct UserItem13 { private TUserItem _e0; }

    public struct TSlaveInfo
    {
        public ShortString14 SlaveName;
        public int SlaveExp;
        public byte SlaveExpLevel;
        public byte SlaveMakeLevel;
        public int RemainRoyalty;
        public int HP;
        public int MP;
    }

    public struct TPkHiterInfo
    {
        public TCreature hiter;
        public uint hittime;
    }

    /// <summary>
    /// TCreature —— ObjBase.pas 声明骨架（M4a）。
    ///
    /// 字段与 Delphi 声明一一对应；方法体在 M4b 逐块填充，
    /// 未填充的方法调用 NotPorted.Throw（宁可抛异常，也不静默空实现）。
    /// </summary>
    public partial class TCreature
    {
        // ------------------------------------------------------------------
        // 【推断】Delphi 里 integer(self) / integer(sender) 是对象指针，被写进
        // TDefaultMessage.Recog 与若干 SM_* 包。指针值无法跨运行时复现，
        // 这里给每个对象分配稳定的递增编号代替。
        // 客户端不解析 Recog 的具体数值，行为不变。
        // ------------------------------------------------------------------
        private static int _nextObjectId = 1;
        public readonly int ObjectId = System.Threading.Interlocked.Increment(ref _nextObjectId);
        // ---- const（ObjBase.pas）----
        public const int HEALTHFILLTICK = 300;
        public const int SPELLFILLTICK = 800;
        public const int MAXGOLD = 2000000000;
        public const int BAGGOLD = 50000000;
        public const int DEFHIT = 5;
        public const int DEFSPEED = 15;          // FOR_ABIL_POINT 未定义
        public const int EXPERIANCELEVEL = 7;
        public const int GET_A_CMD = 6001001;
        public const int GET_SA_CMD = 6001010;
        public const int GET_A_PASSWD = 31490000;
        public const int GET_SA_PASSWD = 31490001;
        public const int CHG_ECHO_PASSWD = 31490100;
        public const int GET_INFO_PASSWD = 31490200;
        public const int KIL_SERVER_PASSWD = 231493149;
        public const int TAIWANEVENTITEM = 51;
        public const int DEFHP = 14;
        public const int DEFMP = 11;
        public const int DEF_STARTX = 334;
        public const int DEF_STARTY = 266;
        public const string BADMANHOMEMAP = "3";
        public const int BADMANSTARTX = 845;
        public const int BADMANSTARTY = 674;
        public const int MAXSAVELIMIT = 40;
        public const int MAXDEALITEM = 12;
        public const int MAXSLAVE = 1;
        public const int BODYLUCKUNIT = 5000;
        public const int GROUPMAX = 11;
        public const int ANTI_MUKJA_DELAY = 2 * 60 * 1000;
        public const int MAXGUILDMEMBER = 400;

        public const int RING_TRANSPARENT_ITEM = 111;
        public const int RING_SPACEMOVE_ITEM = 112;
        public const int RING_MAKESTONE_ITEM = 113;
        public const int RING_REVIVAL_ITEM = 114;
        public const int RING_FIREBALL_ITEM = 115;
        public const int RING_HEALING_ITEM = 116;
        public const int RING_ANGERENERGY_ITEM = 117;
        public const int RING_MAGICSHIELD_ITEM = 118;
        public const int RING_SUPERSTRENGTH_ITEM = 119;
        public const int NECTLACE_FASTTRAINING_ITEM = 120;
        public const int NECTLACE_SEARCH_ITEM = 121;
        public const int RING_CHUN_ITEM = 122;
        public const int NECKLACE_GI_ITEM = 123;
        public const int ARMRING_HAP_ITEM = 124;
        public const int HELMET_IL_ITEM = 125;
        public const int RING_OF_UNKNOWN = 130;
        public const int BRACELET_OF_UNKNOWN = 131;
        public const int HELMET_OF_UNKNOWN = 132;
        public const int RING_OF_MANATOHEALTH = 133;
        public const int BRACELET_OF_MANATOHEALTH = 134;
        public const int NECKLACE_OF_MANATOHEALTH = 135;
        public const int RING_OF_SUCKHEALTH = 136;
        public const int BRACELET_OF_SUCKHEALTH = 137;
        public const int NECKLACE_OF_SUCKHEALTH = 138;
        public const int RING_OF_HPUP = 140;
        public const int BRACELET_OF_HPUP = 141;
        public const int RING_OF_MPUP = 142;
        public const int BRACELET_OF_MPUP = 143;
        public const int RING_OF_HPMPUP = 144;
        public const int BRACELET_OF_HPMPUP = 145;
        public const int NECKLACE_OF_HPPUP = 146;
        public const int BRACELET_OF_HPPUP = 147;
        public const int RING_OH_HPPUP = 148;
        public const int CCHO_WEAPON = 23;
        public const int CCHO_NECKLACE = 149;
        public const int CCHO_RING = 150;
        public const int CCHO_HELMET = 151;
        public const int CCHO_BRACELET = 152;
        public const int PSET_NECKLACE_SHAPE = 153;
        public const int PSET_BRACELET_SHAPE = 154;
        public const int PSET_RING_SHAPE = 155;
        public const int HSET_NECKLACE_SHAPE = 156;
        public const int HSET_BRACELET_SHAPE = 157;
        public const int HSET_RING_SHAPE = 158;
        public const int YSET_NECKLACE_SHAPE = 159;
        public const int YSET_BRACELET_SHAPE = 160;
        public const int YSET_RING_SHAPE = 161;
        public const int HELMET_OF_LOVE = 210;
        public const int NECKLACE_OF_LOVE = 211;
        public const int RING_OF_LOVE = 212;
        public const int BRACELET_OF_LOVE = 213;
        public const int FASTFILL_ITEM = 1;
        public const int FREE_UNKNOWN_ITEM = 2;
        public const int INSTANTABILUP_DRUG = 12;
        public const int INSTANT_EXP_DRUG = 13;
        public const int AM_FIREBALL = 1;
        public const int AM_HEALING = 2;

        // ---- 持久化字段（写入 DB 的部分）----
        public ShortString16 MapName;
        public ShortString14 UserName;
        public int CX;
        public int CY;
        public byte Dir;
        public byte Sex;
        public byte Hair;
        public byte Job;
        public int Gold;
        public TAbility Abil;
        public int CharStatus;
        public Words12 StatusArr;
        public ShortString16 HomeMap;
        public int HomeX;
        public int HomeY;
        public ShortString20 NeckName;
        public int PlayerKillingPoint;
        public bool AllowGroup;
        public bool AllowEnterGuild;
        public byte FreeGulityCount;
        public int IncHealth;
        public int IncSpell;
        public int IncHealing;
        public int FightZoneDieCount;
        public int DBVersion;
        public byte BonusApply;
        public TNakedAbility BonusAbil;
        public TNakedAbility CurBonusAbil;
        public int BonusPoint;
        public uint HungryState;
        public byte TestServerResetCount;
        public double BodyLuck;
        public int BodyLuckLevel;
        public ushort CGHIUseTime;
        public bool BoEnableRecall;
        public ushort DailyQuestNumber;
        public ushort DailyQuestGetDate;
        public Bytes24 QuestIndexOpenStates;
        public Bytes24 QuestIndexFinStates;
        public Bytes176 QuestStates;

        // ---- 运行期字段 ----
        public int CharStatusEx;
        public int FightExp;
        public TAbility WAbil;
        public TAddAbility AddAbil;
        public int ViewRange;
        public DWords12 StatusTimes;
        public Bytes6 ExtraAbil;
        public DWords6 ExtraAbilTimes;
        public ushort Appearance;
        public byte RaceServer;
        public byte RaceImage;
        public byte AccuracyPoint;
        public byte HitPowerPlus;
        public byte HitDouble;
        public uint CGHIstart;
        public bool BoCGHIEnable;
        public bool BoOldVersionUser_Italy;
        public bool BoReadyAdminPassword;
        public bool BoReadySuperAdminPassword;
        public byte HealthRecover;
        public byte SpellRecover;
        public byte AntiPoison;
        public byte PoisonRecover;
        public byte AntiMagic;
        public int Luck;
        public int PerHealth;
        public int PerHealing;
        public int PerSpell;
        public uint IncHealthSpellTime;
        public byte PoisonLevel;
        public int AvailableGold;
        public byte SpeedPoint;
        public byte UserDegree;
        public sbyte HitSpeed;
        public byte LifeAttrib;
        public byte CoolEye;
        public TCreature GroupOwner;
        public TStringList GroupMembers;
        public bool BoHearWhisper;
        public bool BoHearCry;
        public bool BoHearGuildMsg;
        public bool BoExchangeAvailable;
        public TStringList WhisperBlockList;
        public uint LatestCryTime;
        public TCreature Master;
        public uint MasterRoyaltyTime;
        public uint SlaveLifeTime;
        public int SlaveExp;
        public byte SlaveExpLevel;
        public byte SlaveMakeLevel;
        public TList SlaveList;
        public bool BoSlaveRelax;
        // ObjBase.pas CmdMissionSetting（9669）/ CmdCallMakeMonsterXY（9687）用的系统任务坐标
        public bool BoSysHasMission;
        public string SysMission_Map = "";
        public int SysMission_X;
        public int SysMission_Y;
        public byte HumAttackMode;
        public byte DefNameColor;
        public int Light;
        public bool BoGuildWarArea;
        public object Castle;
        public bool BoCrimeforCastle;
        public uint CrimeforCastleTime;
        public bool NeverDie;
        public bool HoldPlace;
        public bool BoFearFire;
        public bool BoAnimal;
        public bool BoNoItem;
        public bool HideMode;
        public bool StickMode;
        public bool RushMode;
        public bool NoAttackMode;
        public bool NoMaster;
        public bool BoSkeleton;
        public int MeatQuality;
        public int BodyLeathery;
        public bool BoHolySeize;
        public uint HolySeizeStart;
        public uint HolySeizeTime;
        public bool BoCrazyMode;
        public uint CrazyModeStart;
        public uint CrazyModeTime;
        public bool BoOpenHealth;
        public uint OpenHealthStart;
        public uint OpenHealthTime;
        public bool BoDuplication;
        public uint DupStartTime;
        public TEnvirnoment PEnvir;
        public bool BoGhost;
        public uint GhostTime;
        public bool Death;
        public uint DeathTime;
        public byte DeathState;
        public uint StruckTime;
        public bool WantRefMsg;
        public bool ErrorOnInit;
        public bool SpaceMoved;
        public bool BoDealing;
        public uint DealItemChangeTime;
        public TCreature DealCret;
        public object MyGuild;
        public int GuildRank;
        public string GuildRankName = "";
        public string LatestNpcCmd = "";
        public int AttackSkillCount;
        public int AttackSkillPointCount;
        public bool BoHasMission;
        public int Mission_X;
        public int Mission_Y;
        public bool BoHumHideMode;
        public bool BoStoneMode;
        public bool BoViewFixedHide;
        public bool BoNextTimeFreeCurseItem;
        public bool BoFixedHideMode;
        public bool BoNonPKServer;   // 非 PK 服务器
        public bool BoViewHackCode;  // 记录加速外挂日志
        public bool BoSysopMode;
        public bool BoSuperviserMode;
        public bool BoEcho;
        public bool BoTaiwanEventUser;
        public string TaiwanEventItemName = "";
        public bool BoAbilSpaceMove;
        public bool BoAbilMakeStone;
        public bool BoAbilRevival;
        public uint LatestRevivalTime;
        public bool BoAddMagicFireball;
        public bool BoAddMagicHealing;
        public bool BoAbilAngerEnergy;
        public bool BoMagicShield;
        public bool BoAbilSuperStrength;
        public bool BoFastTraining;
        public bool BoAbilSearch;
        public bool BoAbilSeeHealGauge;
        public bool BoAbilMagBubbleDefence;
        public byte MagBubbleDefenceLevel;
        public uint SearchRate;
        public uint SearchTime;
        public uint ThinkTime;          // ObjMon.Think 的节流计时
        public int RunTime;
        public int RunNextTick;
        public int HealthTick;
        public int SpellTick;
        public TCreature TargetCret;
        public uint TargetFocusTime;
        public TCreature LastHiter;
        public uint LastHitTime;
        public TCreature ExpHiter;
        public uint ExpHitTime;
        public uint LatestSpaceMoveTime;
        public uint LatestSpaceScrollTime;
        public uint LatestSearchWhoTime;
        public uint MapMoveTime;
        public bool BoIllegalAttack;
        public uint IllegalAttackTime;
        public int ManaToHealthPoint;
        public int SuckupEnemyHealthRate;
        public double SuckupEnemyHealth;
        public int RefObjCount;
        public uint poisontime;
        public uint time10min;
        public uint time500ms;
        public uint time30sec;
        public uint time10sec;
        public uint time5sec;
        public uint ticksec;

        // private
        public TList MsgList;
        public TStringList MsgTargetList;
        public TList VisibleItems;
        public TList VisibleEvents;
        public uint WatchTime;
        public bool FBoInFreePKArea;
        public TList PKHiterList;

        // protected
        public int FindPathRate;
        public uint FindpathTime;
        public int HitTime;
        public int WalkTime;
        public uint SearchEnemyTime;
        public bool AreaStateOrNameChanged;

        // public（列表与技能）
        public TList VisibleActors;
        public TList ItemList;
        public TList DealList;
        public int DealGold;
        public bool BoDealSelect;
        public TList MagicList;
        /// <summary>UseItems：Delphi 的 array[0..12] of TUserItem，用对象引用数组表达"元素指针"语义。</summary>
        public TUserItemRef[] UseItems;
        public TList SaveItems;
        public int NextWalkTime;
        public int WalkStep;
        public int WalkCurStep;
        public int WalkWaitTime;
        public uint WalkWaitCurTime;
        public bool BoWalkWaitMode;
        public int NextHitTime;
        public TUserMagic PSwordSkill;
        public TUserMagic PPowerHitSkill;
        public TUserMagic PLongHitSkill;
        public TUserMagic PWideHitSkill;
        public TUserMagic PFireHitSkill;
        public TUserMagic PCrossHitSkill;
        public bool BoAllowPowerHit;
        public bool BoAllowLongHit;
        public bool BoAllowWideHit;
        public bool BoAllowFireHit;
        public bool BoAllowCrossHit;
        public uint LatestFireHitTime;
        public uint LatestRushRushTime;

        public bool BoInFreePKArea
        {
            get => FBoInFreePKArea;
            set => SetBoInFreePKArea(value);
        }

        public TCreature()
        {
            CreateInit();          // 对应 constructor TCreature.Create
            RegisterObject(this);  // 登记 ObjectId 反查表，供 FromId 按编号还原对象
        }

        // ---- 方法（M4b 填充实现）----
        // Initialize -> TCreature.Monster.cs
        // RunMsg -> TCreature.Loop.cs
        // Run -> TCreature.Loop.cs
        // UseLamp -> TCreature.Loop.cs
        // UserNameChanged -> TCreature.Monster.cs
        // Walk -> TCreature.Move.cs
        // EnterAnotherMap -> TCreature.Move.cs
        // Turn -> TCreature.Move.cs
        // RunTo -> TCreature.Move.cs
        // WalkTo -> TCreature.Move.cs
        // ScatterBagItems -> TCreature.Death.cs
        // DropEventItems -> TCreature.Drop.cs
        // ScatterGolds -> TCreature.Death.cs
        // ApplyMeatQuality -> TCreature.Monster.cs
        // TakeCretBagItems -> TCreature.Monster.cs
        // DropUseItems -> TCreature.Death.cs
        // Die -> TCreature.Death.cs
        // Alive -> TCreature.Monster.cs
        // SetLastHiter -> TCreature.Combat.cs
        // AddPkHiter / CheckTimeOutPkHiterList -> TCreature.Monster.cs
        // CheckTimeOutPkHiterList -> TCreature.Loop.cs
        // ClearPkHiterList -> TCreature.Death.cs
        // IsGoodKilling -> TCreature.Death.cs
        // SetAllowLongHit -> TUserHuman.Items.cs
        // SetAllowWideHit -> TUserHuman.Items.cs
        // SetAllowFireHit -> TCreature.Rush.cs
        // SetAllowCrossHit -> TUserHuman.Items.cs
        // IncHealthSpell -> 见 TCreature.Exp.cs
        // 传送/卷轴 -> TCreature.Scroll.cs
        // 传送/卷轴 -> TCreature.Scroll.cs
        // 传送/卷轴 -> TCreature.Scroll.cs
        // 传送/卷轴 -> TCreature.Scroll.cs
        // 传送/卷轴 -> TCreature.Scroll.cs
        // 传送/卷轴 -> TCreature.Scroll.cs
        // 传送/卷轴 -> TCreature.Scroll.cs
        // 传送/卷轴 -> TCreature.Scroll.cs
        // MakeHolySeize -> Magic/MagicManager.cs
        // BreakHolySeize -> TCreature.Loop.cs
        // MakeCrazyMode -> TCreature.Loop.cs
        // BreakCrazyMode -> TCreature.Loop.cs
        // MakeOpenHealth -> TCreature.Loop.cs
        // BreakOpenHealth -> TCreature.Loop.cs
        // GetHitStruckDamage -> TCreature.Combat.cs
        // GetMagStruckDamage -> TCreature.Combat.cs
        // StruckDamage -> TCreature.Combat.cs
        // DamageHealth -> TCreature.Loop.cs
        // DamageSpell -> TCreature.Loop.cs
        // CalcGetExp -> TCreature.Death.cs
        // GainExp -> TCreature.Death.cs
        // GainSlaveExp -> TCreature.Death.cs
        // ApplySlaveLevelAbilitys -> TCreature.Monster.cs
        // WinExp -> 见 TCreature.Exp.cs
        // HasLevelUp -> 见 TCreature.Exp.cs
        // RecalcLevelAbilitys -> 见 partial 实现
        // RecalcHitSpeed -> 见 partial 实现
        // AddMagicWithItem -> 见 partial 实现
        // DelMagicWithItem -> 见 partial 实现
        // ItemDamageRevivalRing -> 见 partial 实现
        // RecalcAbilitys -> 见 partial 实现
        // ApplyItemParameters -> 见 partial 实现
        // ApplyItemParametersEx -> 见 partial 实现
        // GetMyAbility -> TCreature.Monster.cs
        // GetNextLevelExp -> 见 TCreature.Exp.cs
        // MakeWeaponUnlock -> TCreature.Scroll.cs
        // TrainSkill -> TCreature.Attack.cs
        // GetMyLight -> 见 partial 实现
        // ChangeLevel -> TCreature.Monster.cs
        // InSafeZone -> TCreature.Target.cs
        // InGuildWarSafeZone / GetGuildRelation / IsGuildMaster -> TCreature.Guild.cs
        // PKLevel -> TCreature.Scroll.cs
        // ChangeNameColor -> TCreature.Loop.cs
        // MyColor -> TCreature.Loop.cs
        // GetThisCharColor -> TCreature.CharColor.cs
        // IncPKPoint -> TCreature.Death.cs
        // DecPKPoint -> TCreature.Loop.cs
        // AddBodyLuck -> 见 TCreature.Exp.cs
        // GetUserName -> TUserHuman.Login.cs
        // GetHungryState -> TUserHuman.Login.cs
        // GetQuestMark -> TCreature.Move.cs
        // SetQuestMark -> TCreature.Move.cs
        // GetQuestOpenIndexMark / SetQuestOpenIndexMark / GetQuestFinIndexMark / SetQuestFinIndexMark
        //   -> TCreature.Move.cs
        // DoDamageWeapon -> TCreature.Attack.cs
        // GetAttackPower -> TCreature.Attack.cs
        // _Attack -> TCreature.Attack.cs
        // HitHit -> TCreature.Hit.cs
        // HitMotion -> TCreature.Combat.cs
        // HitHit2 / HitHitEx2 -> TCreature.Monster.cs

        // CharPushed -> TCreature.Push.cs
        // CharRushRush -> TCreature.Rush.cs
        // SiegeCount / SiegeLockCount -> TCreature.Siege.cs
        // MakePoison -> TCreature.Hit.cs
        // ClearPoison -> TCreature.Monster.cs
        // CheckAttackRule2 -> TCreature.Target.cs
        // _IsProperTarget -> TCreature.Target.cs
        // IsProperTarget -> TCreature.Target.cs
        // IsProperFriend -> TCreature.Target.cs
        // SelectTarget -> TCreature.Target.cs
        // LoseTarget -> TCreature.Target.cs
        // TargetInAttackRange -> TCreature.Monster.cs
        // TargetInSpitRange -> TCreature.Range.cs
        // TargetInCrossRange -> TCreature.Range.cs
        // GetFrontCret -> TCreature.Hit.cs
        // GetBackCret -> TCreature.Monster.cs
        // CretInNearXY -> TUserHuman.Login.cs
        // MakeSlave / ClearAllSlaves -> TCreature.Monster.cs
        // IsGroupMember -> TCreature.Target.cs
        // CheckGroupValid -> TCreature.Group.cs
        // DelGroupMember -> TCreature.Group.cs
        // EnterGroup -> TCreature.Group.cs
        // LeaveGroup -> TCreature.Group.cs
        // DenyGroup -> TCreature.Group.cs
        // EatItem -> 见 TCreature.Exp.cs
        // IsMyMagic -> 见 partial 实现
        // ReadBook -> 见 TCreature.Exp.cs
        // DoSpell -> TCreature.Magic.cs
        // GetSpellPoint -> 见 partial 实现
        // MagPassThroughMagic / MagCanHitTarget / MagDefenceUp / MagMagDefenceUp /
        // MagMakeDefenceArea / MagDcUp / MagBubbleDefenceUp -> TCreature.Magic.cs
        // DamageBubbleDefence -> TCreature.Combat.cs
        // CheckMagicLevelup -> TCreature.Attack.cs
        // CheckMagicSpecialAbility / GetDailyQuest / SetDailyQuest -> TCreature.Monster.cs
    }

    public partial class TAnimal : TCreature
    {
        public int TargetX;
        public int TargetY;
        public bool BoRunAwayMode;
        public uint RunAwayStart;
        public int RunAwayTime;

        // TAnimal 的方法体见 TAnimal.cs
        // TAnimal 的方法体见 TAnimal.cs
        // TAnimal 的方法体见 TAnimal.cs
        // TAnimal 的方法体见 TAnimal.cs
        // TAnimal 的方法体见 TAnimal.cs
        // TAnimal 的方法体见 TAnimal.cs
        // TAnimal 的方法体见 TAnimal.cs
        // TAnimal 的方法体见 TAnimal.cs
        // TAnimal 的方法体见 TAnimal.cs
        // TAnimal 的方法体见 TAnimal.cs
    }

    public partial class TUserHuman : TAnimal
    {
        public TDefaultMessage Def;
        public TList SendBuffers;
        public string LatestSayStr = "";
        public int BombSayCount;
        public uint BombSayTime;
        public bool BoShutUpMouse;
        public uint ShutUpMouseTime;
        public uint operatetime;
        public uint operatetime_30sec;
        public uint operatetime_sec;
        public uint operatetime_500m;
        public bool boGuildwarsafezone;
        public uint FirstClientTime;
        public uint FirstServerTime;

        public ShortString10 UserId;
        public string UserAddress = "";
        public int UserHandle;
        public int UserGateIndex;
        public uint LastSocTime;
        public int GateIndex;
        public int ClientVersion;
        public int LoginClientVersion;
        public int ClientCheckSum;
        public double LoginDateTime;
        public uint LoginTime;
        public bool ReadyRun;
        public int Certification;
        public int ApprovalMode;
        public int AvailableMode;
        public uint UserConnectTime;
        public int ChangeToServerNumber;
        public bool EmergencyClose;
        public bool UserSocketClosed;
        public bool UserRequestClose;
        public bool SoftClosed;
        public bool BoSaveOk;
        public TList PrevServerSlaves;
        public string TempStr = "";
        public bool BoChangeServerOK;
        public bool BoChangeServer;
        public int WriteChangeServerInfoCount;
        public string ChangeMapName = "";
        public int ChangeCX, ChangeCY;
        public bool BoChangeServerNeedDelay;
        public uint ChangeServerDelayTime;
        public uint HumStruckTime;
        public int ClientMsgCount;
        public int ClientSpeedHackDetect;
        public uint LatestSpellTime;
        public int LatestSpellDelay;
        public uint LatestHitTime;
        public uint LatestWalkTime;
        public int HitTimeOverCount;
        public int HitTimeOverSum;
        public int SpellTimeOverCount;
        public int WalkTimeOverCount;
        public int WalkTimeOverSum;
        public int SpeedHackTimerOverCount;
        public bool MustRandomMove;
        public object CurQuest;      // 原文是 PTQuestRecord 指针，C# 用 object 承载 TQuestRecord
        public TCreature CurQuestNpc;
        public object CurSayProc;    // 原文是 PTSayingProcedure 指针
        public Ints10 QuestParams;
        public Ints10 DiceParams;
        public bool BoTimeRecall;
        public uint TimeRecallEnd;
        public string TimeRecallMap = "";
        public int TimeRecallX, TimeRecallY;
        public byte PriviousCheckCode;
        public int CrackWanrningLevel;
        public uint LastSaveTime;
        public int Bright;
        public bool FirstTimeConnection;
        public bool BoSendNotice;
        public bool LoginSign;
        public bool BoServerShifted;
        public bool BoAccountExpired;
        public uint LineNoticeTime;
        public int LineNoticeNumber;

        /// <summary>constructor TUserHuman.Create（ObjBase.pas 8375）：在 TCreature.Create 之后覆盖玩家专属初值。</summary>
        public TUserHuman()
        {
            uint now = Mir200.Compat.DelphiSys.GetTickCount();

            RaceServer = (int)Mir200.Common.Grobal2.RC_USERHUMAN;
            EmergencyClose = false;
            BoChangeServer = false;
            SoftClosed = false;
            UserRequestClose = false;
            UserSocketClosed = false;
            ReadyRun = false;
            PriviousCheckCode = 0;
            CrackWanrningLevel = 0;
            LastSaveTime = now;
            WantRefMsg = true;
            BoSaveOk = false;
            MustRandomMove = false;
            CurQuest = null;
            CurSayProc = null;

            BoTimeRecall = false;
            TimeRecallMap = "";
            TimeRecallX = 0;
            TimeRecallY = 0;

            RunTime = (int)Globals.GetCurrentTime();
            RunNextTick = 250;
            SearchRate = 1000;
            SearchTime = now;
            ViewRange = 12;
            FirstTimeConnection = false;
            LoginSign = false;
            BoServerShifted = false;
            BoAccountExpired = false;

            BoSendNotice = false;
            operatetime = now;
            operatetime_sec = now;
            operatetime_500m = now;
            boGuildwarsafezone = false;

            ClientMsgCount = 0;
            ClientSpeedHackDetect = 0;
            LatestSpellTime = now;
            LatestSpellDelay = 0;
            LatestHitTime = now;
            LatestWalkTime = now;
            HitTimeOverCount = 0;
            HitTimeOverSum = 0;
            SpellTimeOverCount = 0;
            WalkTimeOverCount = 0;
            WalkTimeOverSum = 0;
            SpeedHackTimerOverCount = 0;

            SendBuffers = new TList();
            PrevServerSlaves = new TList();

            LatestSayStr = "";
            BombSayCount = 0;
            BombSayTime = now;
            BoShutUpMouse = false;
            ShutUpMouseTime = now;

            LoginDateTime = Mir200.Compat.DelphiSys.Now;
            LoginTime = now;

            FirstClientTime = 0;
            FirstServerTime = 0;

            BoChangeServer = false;
            BoChangeServerNeedDelay = false;
            WriteChangeServerInfoCount = 0;

            LineNoticeTime = now;
            LineNoticeNumber = 0;
        }

        // ResetCharForRevival / Clear_5_9_bugitems -> TUserHuman.Revival.cs

        // Reset_6_28_bugitems / GetUserMassCount / WriteConLog / ChangeSkillLevel / CmdMakeFullSkill
        //   -> TUserHuman.Core.cs
        // Say / Initialize -> TUserHuman.Say.cs
        // 【事实】Run / RunMsg 在原文里只由 TAnimal 重写，TUserHuman **不**覆盖，直接继承。
        // Operate -> TUserHuman.Operate.cs

        /// <summary>
        /// GetGetNotices（ObjBase.pas 13083）：全局开关为真时**无条件自递归**。
        /// 【事实】这是原文的“杀服”路径：Delphi 在栈耗尽时抛可捕获的 EStackOverflow，
        /// 由 UsrEngn.ProcessUserHumans 的 try/except 记录后跳过本角色。
        /// 【实现】C# 的真栈溢出不可捕获，用 RuntimeHelpers.EnsureSufficientExecutionStack
        /// 在栈将尽时抛可捕获的 InsufficientExecutionStackException，等价于 EStackOverflow。
        /// </summary>
        public void GetGetNotices()
        {
            if (Globals.BoGetGetNeedNotice)
            {
                System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
                GetGetNotices();
            }
        }
        // ReadySave -> TUserHuman.Notice.cs
        // SendLogon -> TUserHuman.Login.cs
        // SendAreaState -> TUserHuman.Login.cs
        // SendBagItems  -> TUserHuman.SendItems.cs
        // SendUseItems  -> TUserHuman.SendItems.cs
        // SendAddItem  -> TUserHuman.SendItems.cs
        // SendUpdateItem  -> TUserHuman.SendItems.cs
        // SendDelItem  -> TUserHuman.SendItems.cs
        // SendDelItems  -> TUserHuman.SendItems.cs
        // SendAddMagic  -> TUserHuman.SendItems.cs
        // SendDelMagic  -> TUserHuman.SendItems.cs
        // SendMyMagics  -> TUserHuman.SendItems.cs
        // StartDeal -> TUserHuman.Trade.cs
        // BrokeDeal / ResetDeal -> TUserHuman.Trade.cs
        // ResetDeal -> TUserHuman.Trade.cs
    }
}
