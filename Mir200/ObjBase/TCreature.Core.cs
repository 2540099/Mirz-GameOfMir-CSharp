using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// TCreature —— 构造/析构与基础状态（ObjBase.pas 926-1239）。
    /// </summary>
    public partial class TCreature
    {
        /// <summary>constructor TCreature.Create;</summary>
        private void CreateInit()
        {
            BoGhost = false;
            GhostTime = 0;
            Death = false;
            DeathTime = 0;
            WatchTime = GetTickCount();
            Dir = DR_DOWN;
            RaceServer = RC_ANIMAL;
            RaceImage = 0;
            Hair = 0;
            Job = 0;
            Gold = 0;
            Appearance = 0;
            HoldPlace = true;
            ViewRange = 5;
            HomeMap.Value = "0";
            NeckName.Value = "";
            UserDegree = 0;
            Light = 0;
            DefNameColor = 255;
            HitPowerPlus = 0;
            HitDouble = 0;
            BodyLuck = 0;
            CGHIUseTime = 0;
            CGHIstart = GetTickCount();
            BoCGHIEnable = false;
            BoOldVersionUser_Italy = false;
            BoReadyAdminPassword = false;
            BoReadySuperAdminPassword = false;

            BoFearFire = false;
            BoAbilSeeHealGauge = false;

            BoAllowPowerHit = false;
            BoAllowLongHit = false;
            BoAllowWideHit = false;
            BoAllowFireHit = false;
            BoAllowCrossHit = false;

            AccuracyPoint = DEFHIT;
            SpeedPoint = DEFSPEED;
            HitSpeed = 0;
            LifeAttrib = LA_CREATURE;
            AntiPoison = 0;
            PoisonRecover = 0;
            HealthRecover = 0;
            SpellRecover = 0;
            AntiMagic = 0;
            Luck = 0;
            IncSpell = 0;
            IncHealth = 0;
            IncHealing = 0;
            PerHealth = 5;
            PerHealing = 5;
            PerSpell = 5;
            IncHealthSpellTime = GetTickCount();
            PoisonLevel = 0;
            FightZoneDieCount = 0;
            AvailableGold = BAGGOLD;

            CharStatus = 0;
            CharStatusEx = 0;
            StatusArr = default;            // FillChar(StatusArr, sizeof(word)*12, 0)
            BonusAbil = default;
            CurBonusAbil = default;
            ExtraAbil = default;
            ExtraAbilTimes = default;

            AllowGroup = false;
            AllowEnterGuild = false;
            FreeGulityCount = 0;

            HumAttackMode = (byte)HAM_ALL;
            FBoInFreePKArea = false;
            BoGuildWarArea = false;
            BoCrimeforCastle = false;

            NeverDie = false;
            BoSkeleton = false;
            RushMode = false;
            BoHolySeize = false;
            BoCrazyMode = false;
            BoOpenHealth = false;

            BoDuplication = false;

            BoAnimal = false;
            BoNoItem = false;
            BodyLeathery = 50;
            HideMode = false;
            StickMode = false;
            NoAttackMode = false;
            NoMaster = false;
            BoIllegalAttack = false;

            ManaToHealthPoint = 0;
            SuckupEnemyHealthRate = 0;
            SuckupEnemyHealth = 0;

            AddAbil = default;

            MsgList = new TList();
            MsgTargetList = new TStringList();
            PKHiterList = new TList();

            VisibleActors = new TList();
            VisibleItems = new TList();
            VisibleEvents = new TList();
            ItemList = new TList();
            DealList = new TList();
            DealGold = 0;
            MagicList = new TList();
            SaveItems = new TList();
            // FillChar(UseItems, sizeof(TUserItem)*13, 0) —— 13 个空槽（Index=0）
            UseItems = new TUserItemRef[13];
            for (int i = 0; i < 13; i++) UseItems[i] = new TUserItemRef();

            PSwordSkill = null;
            PPowerHitSkill = null;
            PLongHitSkill = null;
            PWideHitSkill = null;
            PFireHitSkill = null;
            PCrossHitSkill = null;

            GroupOwner = null;
            Castle = null;

            Master = null;
            SlaveExp = 0;
            SlaveExpLevel = 0;
            BoSlaveRelax = false;

            GroupMembers = new TStringList();
            BoHearWhisper = true;
            BoHearCry = true;
            BoHearGuildMsg = true;
            BoExchangeAvailable = true;
            BoEnableRecall = false;
            DailyQuestNumber = 0;
            DailyQuestGetDate = 0;

            WhisperBlockList = new TStringList();
            SlaveList = new TList();
            QuestStates = default;
            QuestIndexOpenStates = default;
            QuestIndexFinStates = default;

            Abil = default;
            Abil.Level = 1;
            Abil.AC = 0;
            Abil.MAC = 0;
            Abil.DC = MakeWord(1, 4);
            Abil.MC = MakeWord(1, 2);
            Abil.SC = MakeWord(1, 2);
            Abil.MP = 15;
            Abil.HP = 15;
            Abil.MaxHP = 15;
            Abil.MaxMP = 15;
            Abil.Exp = 0;
            Abil.MaxExp = 50;
            Abil.Weight = 0;
            Abil.MaxWeight = 100;

            WantRefMsg = false;
            BoDealing = false;
            DealCret = null;
            MyGuild = null;
            GuildRank = 0;
            GuildRankName = "";
            LatestNpcCmd = "";

            BoHasMission = false;
            BoHumHideMode = false;
            BoStoneMode = false;
            BoViewFixedHide = false;
            BoNextTimeFreeCurseItem = false;

            BoFixedHideMode = false;
            BoSysopMode = false;
            BoSuperviserMode = false;
            BoEcho = true;
            BoTaiwanEventUser = false;

            RunTime = unchecked((int)(Globals.GetCurrentTime() + (uint)DelphiSys.Random(1500)));
            RunNextTick = 250;
            SearchRate = 2000 + (uint)DelphiSys.Random(2000);
            SearchTime = GetTickCount();
            time10min = GetTickCount();
            time500ms = GetTickCount();
            poisontime = GetTickCount();
            time30sec = GetTickCount();
            time10sec = GetTickCount();
            time5sec = GetTickCount();
            ticksec = GetTickCount();
            LatestCryTime = 0;
            LatestSpaceMoveTime = 0;
            LatestSpaceScrollTime = 0;
            LatestSearchWhoTime = 0;
            MapMoveTime = GetTickCount();
            SlaveLifeTime = 0;

            NextWalkTime = 1400;
            NextHitTime = 3000;
            WalkCurStep = 0;
            WalkWaitCurTime = GetTickCount();
            BoWalkWaitMode = false;

            HealthTick = 0;
            SpellTick = 0;

            TargetCret = null;
            LastHiter = null;
            ExpHiter = null;
            RefObjCount = 0;
        }

        /// <summary>
        /// destructor TCreature.Destroy;
        /// C# 由 GC 回收，这里只做与原件一致的“释放引用”动作（清空容器）。
        /// </summary>
        public virtual void Destroy()
        {
            try
            {
                lock (_objRegistry) _objRegistry.Remove(ObjectId);
                MsgList.Clear();
                MsgTargetList.Clear();
                PKHiterList.Clear();
                VisibleActors.Clear();
                VisibleItems.Clear();
                VisibleEvents.Clear();
                ItemList.Clear();
                DealList.Clear();
                MagicList.Clear();
                SaveItems.Clear();
                GroupMembers.Clear();
                WhisperBlockList.Clear();
                SlaveList.Clear();
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.Destroy " + UserName.Value);
            }
        }

        /// <summary>procedure TCreature.SetBoInFreePKArea (flag: Boolean);</summary>
        private void SetBoInFreePKArea(bool flag)
        {
            if (FBoInFreePKArea != flag)
            {
                FBoInFreePKArea = flag;
                AreaStateOrNameChanged = true;
            }
        }

        /// <summary>
        /// procedure TCreature.DecRefObjCount;
        /// 【事实】原文在 Delete(i) 之后仍 Inc(i)，会跳过紧随其后的元素——原样保留。
        /// </summary>
        public void DecRefObjCount()
        {
            RefObjCount--;
            if (RefObjCount <= 0 && VisibleActors.Count > 0)
            {
                RefObjCount = 0;
                int i = 0;
                while (true)
                {
                    if (i >= VisibleActors.Count) break;
                    VisibleActors.Delete(i);
                    i++;
                }
            }
        }
    }
}
