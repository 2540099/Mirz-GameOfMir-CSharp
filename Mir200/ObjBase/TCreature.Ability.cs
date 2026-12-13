using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 属性重算与装备/魔法派生（ObjBase.pas 4093-5010，非 IFDEF 分支）。
    ///
    /// 【事实】TCreature.RecalcLevelAbilitys 在源码里有两份：
    /// 第一份在 `{$IFDEF FOR_ABIL_POINT}` 内（用 ADJ_LEVEL/DEFHP/DEFMP），
    /// 第二份在 `{$ELSE}` 内（硬编码 14/11）。M2Server.dproj 未定义 FOR_ABIL_POINT，
    /// 因此这里只移植第二份（`{$ELSE}` 分支）。
    /// </summary>
    public partial class TCreature
    {
        private const int ADJ_LEVEL = 20;   // M2Share.pas:136（当前分支未使用，保留备查）

        // ------------------------------------------------------------------
        // GetMyLight（5032）
        // ------------------------------------------------------------------
        public int GetMyLight()
        {
            if (BoTaiwanEventUser)
                return 4;

            if (UseItems[U_RIGHTHAND].Value.Index > 0 && UseItems[U_RIGHTHAND].Value.Dura > 0)
                return 3;
            return 0;
        }

        // ------------------------------------------------------------------
        // RecalcLevelAbilitys（4163：{$ELSE} 分支）
        // ------------------------------------------------------------------
        public void RecalcLevelAbilitys()
        {
            switch (Job)
            {
                case 0:   // 战士
                    Abil.MaxHP = unchecked((ushort)(14 + Round((Abil.Level / 4.0 + 4.5 + (Abil.Level / 20.0)) * Abil.Level)));
                    Abil.MaxMP = unchecked((ushort)(11 + Round(Abil.Level * 3.5)));
                    Abil.MaxWeight = unchecked((ushort)(50 + Round((Abil.Level / 3.0) * Abil.Level)));
                    Abil.MaxWearWeight = unchecked((byte)(15 + Round((Abil.Level / 20.0) * Abil.Level)));
                    // 2003/02/11 上限 255
                    if (12 + Round((Abil.Level / 13.0) * Abil.Level) > 255)
                        Abil.MaxHandWeight = 255;
                    else
                        Abil.MaxHandWeight = unchecked((byte)(12 + Round((Abil.Level / 13.0) * Abil.Level)));
                    Abil.DC = MakeWord(unchecked((byte)Math.Max(Abil.Level / 5 - 1, 1)),
                                       unchecked((byte)Math.Max(1, Abil.Level / 5)));
                    Abil.SC = 0;
                    Abil.MC = 0;
                    Abil.AC = MakeWord((byte)0, unchecked((byte)(Abil.Level / 7)));
                    Abil.MAC = 0;
                    break;

                case 1:   // 法师
                    Abil.MaxHP = unchecked((ushort)(14 + Round((Abil.Level / 15.0 + 1.8) * Abil.Level)));
                    Abil.MaxMP = unchecked((ushort)(13 + Round((Abil.Level / 5.0 + 2) * 2.2 * Abil.Level)));
                    Abil.MaxWeight = unchecked((ushort)(50 + Round((Abil.Level / 5.0) * Abil.Level)));
                    Abil.MaxWearWeight = unchecked((byte)(15 + Round((Abil.Level / 100.0) * Abil.Level)));
                    Abil.MaxHandWeight = unchecked((byte)(12 + Round((Abil.Level / 90.0) * Abil.Level)));
                    {
                        int n = Abil.Level / 7;
                        Abil.DC = MakeWord(unchecked((byte)Math.Max(n - 1, 0)), unchecked((byte)Math.Max(1, n)));
                        Abil.MC = MakeWord(unchecked((byte)Math.Max(n - 1, 0)), unchecked((byte)Math.Max(1, n)));
                    }
                    Abil.SC = 0;
                    Abil.AC = 0;
                    Abil.MAC = 0;
                    break;

                case 2:   // 道士
                    Abil.MaxHP = unchecked((ushort)(14 + Round((Abil.Level / 6.0 + 2.5) * Abil.Level)));
                    Abil.MaxMP = unchecked((ushort)(13 + Round((Abil.Level / 8.0) * 2.2 * Abil.Level)));
                    Abil.MaxWeight = unchecked((ushort)(50 + Round((Abil.Level / 4.0) * Abil.Level)));
                    Abil.MaxWearWeight = unchecked((byte)(15 + Round((Abil.Level / 50.0) * Abil.Level)));
                    Abil.MaxHandWeight = unchecked((byte)(12 + Round((Abil.Level / 42.0) * Abil.Level)));
                    {
                        int n = Abil.Level / 7;
                        Abil.DC = MakeWord(unchecked((byte)Math.Max(n - 1, 0)), unchecked((byte)Math.Max(1, n)));
                        Abil.MC = 0;
                        Abil.SC = MakeWord(unchecked((byte)Math.Max(n - 1, 0)), unchecked((byte)Math.Max(1, n)));
                        Abil.AC = 0;
                        int n2 = Round(Abil.Level / 6.0);
                        Abil.MAC = MakeWord(unchecked((byte)(n2 / 2)), unchecked((byte)(n2 + 1)));
                    }
                    break;
            }

            if (Abil.HP > Abil.MaxHP) Abil.HP = Abil.MaxHP;
            if (Abil.MP > Abil.MaxMP) Abil.MP = Abil.MaxMP;
        }

        // ------------------------------------------------------------------
        // RecalcHitSpeed（4233）：按已学魔法决定攻击方式与命中/攻速
        // ------------------------------------------------------------------
        public void RecalcHitSpeed()
        {
            AccuracyPoint = unchecked((byte)(DEFHIT + BonusAbil.Hit));
            HitPowerPlus = 0;
            HitDouble = 0;
            if (Job == 2)                       // 道士攻速 +3
                SpeedPoint = unchecked((byte)(DEFSPEED + BonusAbil.Speed + 3));
            else
                SpeedPoint = unchecked((byte)(DEFSPEED + BonusAbil.Speed));

            PSwordSkill = null;
            PPowerHitSkill = null;
            PLongHitSkill = null;
            PWideHitSkill = null;
            PFireHitSkill = null;
            PCrossHitSkill = null;

            for (int i = 0; i < MagicList.Count; i++)
            {
                var pum = (TUserMagic)MagicList[i];
                switch (pum.MagicId)
                {
                    case 3:   // 基本剑术
                        PSwordSkill = pum;
                        if (pum.Level > 0)
                            AccuracyPoint = unchecked((byte)(AccuracyPoint + Round(9 / 3.0 * pum.Level)));
                        break;

                    case 7:   // 攻杀剑术
                        PPowerHitSkill = pum;
                        if (pum.Level > 0)
                            AccuracyPoint = unchecked((byte)(AccuracyPoint + Round(3 / 3.0 * pum.Level)));
                        HitPowerPlus = unchecked((byte)(5 + pum.Level));
                        AttackSkillCount = 7 - PPowerHitSkill.Level;
                        AttackSkillPointCount = Random(AttackSkillCount);
                        break;

                    case 12:  // 刺杀剑术
                        PLongHitSkill = pum;
                        break;

                    case 25:  // 半月弯刀
                        PWideHitSkill = pum;
                        break;

                    case 26:  // 烈火剑法
                        PFireHitSkill = pum;
                        HitDouble = unchecked((byte)(4 + pum.Level * 4));
                        break;

                    case 34:  // 逐日剑法
                        HitPowerPlus = unchecked((byte)(5 + pum.Level));
                        PCrossHitSkill = pum;
                        break;

                    case 4:   // 精神力战法
                        PSwordSkill = pum;
                        if (pum.Level > 0)
                            AccuracyPoint = unchecked((byte)(AccuracyPoint + Round(8 / 3.0 * pum.Level)));
                        break;
                }
            }
        }

        // ------------------------------------------------------------------
        // AddMagicWithItem / DelMagicWithItem（4306 / 4336）
        // 【事实】'火球術'/'治癒術' 在 .pas 里是 Big5 字节，按 Latin-1 映射成字符串比较。
        // ------------------------------------------------------------------
        private static readonly string BIG5_FIREBALL =
            Globals.Zh("火球术");   // 火球術

        private static readonly string BIG5_HEALING =
            Globals.Zh("治愈术");   // 治癒術

        public void AddMagicWithItem(int magic)
        {
            TDefMagicRef pdm = null;
            if (magic == AM_FIREBALL)
                pdm = Globals.GetDefMagic?.Invoke(BIG5_FIREBALL);
            if (magic == AM_HEALING)
                pdm = Globals.GetDefMagic?.Invoke(BIG5_HEALING);

            if (pdm != null && !IsMyMagic(pdm.Value.MagicId))
            {
                var pum = new TUserMagic
                {
                    pDef = pdm,
                    MagicId = pdm.Value.MagicId,
                    Key = 0,
                    Level = 1,
                    CurTrain = 0,
                };
                MagicList.Add(pum);                 // 后加入的排在后面
                if (RaceServer == RC_USERHUMAN)
                    ((TUserHuman)this).SendAddMagic(pum);
            }
        }

        public void DelMagicWithItem(int magic)
        {
            if (RaceServer != RC_USERHUMAN) return;

            if (magic == AM_FIREBALL && Job != 1)
                DelMagicByName(BIG5_FIREBALL);
            if (magic == AM_HEALING && Job != 2)
                DelMagicByName(BIG5_HEALING);

            void DelMagicByName(string mname)
            {
                for (int i = MagicList.Count - 1; i >= 0; i--)
                {
                    var pum = (TUserMagic)MagicList[i];
                    if (pum.pDef.Value.MagicName.Value == mname)
                    {
                        ((TUserHuman)this).SendDelMagic(pum);
                        MagicList.Delete(i);
                        break;
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // IsMyMagic（7042）
        // ------------------------------------------------------------------
        public bool IsMyMagic(int magid)
        {
            for (int i = 0; i < MagicList.Count; i++)
                if (((TUserMagic)MagicList[i]).MagicId == magid)
                    return true;
            return false;
        }

        // ------------------------------------------------------------------
        // GetSpellPoint（7084）
        // ------------------------------------------------------------------
        public int GetSpellPoint(TUserMagic pum)
        {
            return Round(pum.pDef.Value.Spell / (double)(pum.pDef.Value.MaxTrainLevel + 1) * (pum.Level + 1))
                   + pum.pDef.Value.DefSpell;
        }

        // ------------------------------------------------------------------
        // ItemDamageRevivalRing（4367）：复活戒指掉持久
        // ------------------------------------------------------------------
        public void ItemDamageRevivalRing()
        {
            for (int i = 0; i <= 12; i++)
            {
                if (UseItems[i].Value.Index == 0) continue;

                TStdItem? ps = Globals.GetStdItem?.Invoke(UseItems[i].Value.Index);
                if (ps == null) continue;

                if (i != U_RINGR && i != U_RINGL) continue;
                if (ps.Value.Shape != RING_REVIVAL_ITEM) continue;

                int idura = UseItems[i].Value.Dura;
                int olddura = Round(idura / 1000.0);
                idura = idura - 1000;
                if (idura <= 0)
                {
                    idura = 0;
                    UseItems[i].Value.Dura = unchecked((ushort)idura);
                    if (RaceServer == RC_USERHUMAN)
                        ((TUserHuman)this).SendDelItem(UseItems[i].Value);   // 通知客户端戒指消失
                    UseItems[i].Value.Index = 0;
                    RecalcAbilitys();
                }
                else
                {
                    UseItems[i].Value.Dura = unchecked((ushort)idura);
                }

                if (olddura != Round(idura / 1000.0))
                    SendMsg(this, RM_DURACHANGE, (ushort)i, idura, UseItems[i].Value.DuraMax, 0, "");
                break;
            }
        }

        // ------------------------------------------------------------------
        // RecalcAbilitys（4406）
        // ------------------------------------------------------------------
        public virtual void RecalcAbilitys()
        {
            bool[] cghi = new bool[4];
            TStdItem? pstd;
            TAbility temp;
            bool oldhmode;
            bool mh_ring, mh_bracelet, mh_necklace;
            bool sh_ring, sh_bracelet, sh_necklace;
            bool hp_ring, hp_bracelet;
            bool mp_ring, mp_bracelet;
            bool hpmp_ring, hpmp_bracelet;
            bool hpp_necklace, hpp_bracelet, hpp_ring;
            bool cho_weapon, cho_necklace, cho_ring, cho_helmet, cho_bracelet;
            bool pset_necklace, pset_bracelet, pset_ring;
            bool hset_necklace, hset_bracelet, hset_ring;
            bool yset_necklace, yset_bracelet, yset_ring;
            bool lv_ring, lv_bracelet, lv_necklace, lv_helmet;

            AddAbil = default;                          // FillChar(AddAbil, sizeof, 0)
            temp = WAbil;
            WAbil = Abil;
            WAbil.HP = temp.HP;
            WAbil.MP = temp.MP;
            WAbil.Weight = 0;
            WAbil.WearWeight = 0;
            WAbil.HandWeight = 0;
            AntiPoison = 0;
            PoisonRecover = 0;
            HealthRecover = 0;
            SpellRecover = 0;
            AntiMagic = 1;                              // 基础 10%
            Luck = 0;
            HitSpeed = 0;
            oldhmode = BoHumHideMode;
            BoHumHideMode = false;

            BoAbilSpaceMove = false;
            BoAbilMakeStone = false;
            BoAbilRevival = false;
            BoAddMagicFireball = false;
            BoAddMagicHealing = false;
            BoAbilAngerEnergy = false;
            BoMagicShield = false;
            BoAbilSuperStrength = false;
            BoFastTraining = false;
            BoAbilSearch = false;
            BoOldVersionUser_Italy = false;

            ManaToHealthPoint = 0;
            mh_ring = mh_bracelet = mh_necklace = false;

            SuckupEnemyHealthRate = 0;
            SuckupEnemyHealth = 0;
            sh_ring = sh_bracelet = sh_necklace = false;

            hp_ring = hp_bracelet = false;
            mp_ring = mp_bracelet = false;
            hpmp_ring = hpmp_bracelet = false;
            hpp_necklace = hpp_bracelet = hpp_ring = false;
            cho_weapon = cho_necklace = cho_ring = cho_helmet = cho_bracelet = false;
            pset_necklace = pset_bracelet = pset_ring = false;
            hset_necklace = hset_bracelet = hset_ring = false;
            yset_necklace = yset_bracelet = yset_ring = false;
            lv_ring = lv_bracelet = lv_necklace = lv_helmet = false;

            BoCGHIEnable = false;
            cghi[0] = cghi[1] = cghi[2] = cghi[3] = false;

            // 装备属性叠加
            if (RaceServer == RC_USERHUMAN || Master != null)
            {
                for (int i = 0; i <= 12; i++)
                {
                    if (!(UseItems[i].Value.Index > 0 && UseItems[i].Value.Dura > 0)) continue;

                    ApplyItemParameters(UseItems[i].Value, ref AddAbil);
                    ApplyItemParametersEx(UseItems[i].Value, ref WAbil);

                    pstd = Globals.GetStdItem?.Invoke(UseItems[i].Value.Index);
                    if (pstd == null) continue;
                    TStdItem std = pstd.Value;

                    if (i == U_WEAPON || i == U_RIGHTHAND)
                        WAbil.HandWeight = unchecked((byte)(WAbil.HandWeight + std.Weight));
                    else
                        WAbil.WearWeight = unchecked((byte)(WAbil.WearWeight + std.Weight));
                    WAbil.Weight = unchecked((ushort)(WAbil.Weight + std.Weight));

                    if (i == U_WEAPON)
                    {
                        if (std.SpecialPwr >= 1 && std.SpecialPwr <= 10)
                            AddAbil.WeaponStrong = unchecked((byte)std.SpecialPwr);

                        if (std.SpecialPwr <= -1 && std.SpecialPwr >= -50)
                            AddAbil.UndeadPower = unchecked((byte)(AddAbil.UndeadPower + (-std.SpecialPwr)));

                        if (std.SpecialPwr <= -51 && std.SpecialPwr >= -100)
                            AddAbil.UndeadPower = unchecked((byte)(AddAbil.UndeadPower + (std.SpecialPwr + 50)));

                        if (std.Shape == CCHO_WEAPON)
                            cho_weapon = true;
                    }

                    // 项链
                    if (i == U_NECKLACE)
                    {
                        if (std.Shape == NECTLACE_FASTTRAINING_ITEM) BoFastTraining = true;
                        if (std.Shape == NECTLACE_SEARCH_ITEM) BoAbilSearch = true;
                        if (std.Shape == NECKLACE_GI_ITEM) cghi[1] = true;
                        if (std.Shape == NECKLACE_OF_MANATOHEALTH)
                        {
                            mh_necklace = true;
                            ManaToHealthPoint = ManaToHealthPoint + std.AniCount;
                        }
                        if (std.Shape == NECKLACE_OF_SUCKHEALTH)
                        {
                            sh_necklace = true;
                            SuckupEnemyHealthRate = SuckupEnemyHealthRate + std.AniCount;
                        }
                        if (std.Shape == NECKLACE_OF_HPPUP) hpp_necklace = true;
                        if (std.Shape == CCHO_NECKLACE) cho_necklace = true;
                        if (std.Shape == PSET_NECKLACE_SHAPE) pset_necklace = true;
                        if (std.Shape == HSET_NECKLACE_SHAPE) hset_necklace = true;
                        if (std.Shape == YSET_NECKLACE_SHAPE) yset_necklace = true;
                        if (std.Shape == NECKLACE_OF_LOVE) lv_necklace = true;
                    }

                    // 戒指
                    if (i == U_RINGR || i == U_RINGL)
                    {
                        if (std.Shape == RING_TRANSPARENT_ITEM)
                        {
                            StatusArr[STATE_TRANSPARENT] = 60000;
                            BoHumHideMode = true;
                        }
                        if (std.Shape == RING_SPACEMOVE_ITEM) BoAbilSpaceMove = true;
                        if (std.Shape == RING_MAKESTONE_ITEM) BoAbilMakeStone = true;
                        if (std.Shape == RING_REVIVAL_ITEM) BoAbilRevival = true;
                        if (std.Shape == RING_FIREBALL_ITEM) BoAddMagicFireball = true;
                        if (std.Shape == RING_HEALING_ITEM) BoAddMagicHealing = true;
                        if (std.Shape == RING_ANGERENERGY_ITEM) BoAbilAngerEnergy = true;
                        if (std.Shape == RING_MAGICSHIELD_ITEM) BoMagicShield = true;
                        if (std.Shape == RING_SUPERSTRENGTH_ITEM) BoAbilSuperStrength = true;
                        if (std.Shape == RING_CHUN_ITEM) cghi[0] = true;
                        if (std.Shape == RING_OF_MANATOHEALTH)
                        {
                            mh_ring = true;
                            ManaToHealthPoint = ManaToHealthPoint + std.AniCount;
                        }
                        if (std.Shape == RING_OF_SUCKHEALTH)
                        {
                            sh_ring = true;
                            SuckupEnemyHealthRate = SuckupEnemyHealthRate + std.AniCount;
                        }
                        if (std.Shape == RING_OF_HPUP) hp_ring = true;
                        if (std.Shape == RING_OF_MPUP) mp_ring = true;
                        if (std.Shape == RING_OF_HPMPUP) hpmp_ring = true;
                        if (std.Shape == RING_OH_HPPUP) hpp_ring = true;
                        if (std.Shape == CCHO_RING) cho_ring = true;
                        if (std.Shape == PSET_RING_SHAPE) pset_ring = true;
                        if (std.Shape == HSET_RING_SHAPE) hset_ring = true;
                        if (std.Shape == YSET_RING_SHAPE) yset_ring = true;
                        if (std.Shape == RING_OF_LOVE) lv_ring = true;
                    }

                    // 手镯
                    if (i == U_ARMRINGL || i == U_ARMRINGR)
                    {
                        if (std.Shape == ARMRING_HAP_ITEM) cghi[2] = true;
                        if (std.Shape == BRACELET_OF_MANATOHEALTH)
                        {
                            mh_bracelet = true;
                            ManaToHealthPoint = ManaToHealthPoint + std.AniCount;
                        }
                        if (std.Shape == BRACELET_OF_SUCKHEALTH)
                        {
                            sh_bracelet = true;
                            SuckupEnemyHealthRate = SuckupEnemyHealthRate + std.AniCount;
                        }
                        if (std.Shape == BRACELET_OF_HPUP) hp_bracelet = true;
                        if (std.Shape == BRACELET_OF_MPUP) mp_bracelet = true;
                        if (std.Shape == BRACELET_OF_HPMPUP) hpmp_bracelet = true;
                        if (std.Shape == BRACELET_OF_HPPUP) hpp_bracelet = true;
                        if (std.Shape == CCHO_BRACELET) cho_bracelet = true;
                        if (std.Shape == PSET_BRACELET_SHAPE) pset_bracelet = true;
                        if (std.Shape == HSET_BRACELET_SHAPE) hset_bracelet = true;
                        if (std.Shape == YSET_BRACELET_SHAPE) yset_bracelet = true;
                        if (std.Shape == BRACELET_OF_LOVE) lv_bracelet = true;
                    }

                    // 头盔
                    if (i == U_HELMET)
                    {
                        if (std.Shape == HELMET_IL_ITEM) cghi[3] = true;
                        if (std.Shape == CCHO_HELMET) cho_helmet = true;
                        if (std.Shape == HELMET_OF_LOVE) lv_helmet = true;
                    }
                }

                //----- 套装效果
                if (cghi[0] && cghi[1] && cghi[2] && cghi[3])
                    BoCGHIEnable = true;

                if (mh_necklace && mh_bracelet && mh_ring)
                    ManaToHealthPoint = ManaToHealthPoint + 50;

                if (sh_necklace && sh_bracelet && sh_ring)
                    AddAbil.HIT = unchecked((ushort)(AddAbil.HIT + 2));

                if (hp_bracelet && hp_ring)
                    AddAbil.HP = unchecked((ushort)(AddAbil.HP + 50));
                if (mp_bracelet && mp_ring)
                    AddAbil.MP = unchecked((ushort)(AddAbil.MP + 50));
                if (hpmp_bracelet && hpmp_ring)
                {
                    AddAbil.HP = unchecked((ushort)(AddAbil.HP + 30));
                    AddAbil.MP = unchecked((ushort)(AddAbil.MP + 30));
                }
                if (hpp_necklace && hpp_bracelet && hpp_ring)
                {
                    AddAbil.HP = unchecked((ushort)(AddAbil.HP + (WAbil.MaxHP * 30) / 100));
                    AddAbil.AC = unchecked((ushort)(AddAbil.AC + MakeWord((byte)2, (byte)2)));
                }
                if (cho_weapon && cho_necklace && cho_ring && cho_helmet && cho_bracelet)
                {
                    AddAbil.HitSpeed = -2;
                    AddAbil.DC = unchecked((ushort)(AddAbil.DC + MakeWord((byte)2, (byte)5)));
                    BoOldVersionUser_Italy = true;
                }
                if (pset_bracelet && pset_ring)
                {
                    AddAbil.HitSpeed = unchecked((sbyte)(AddAbil.HitSpeed + 1));
                    if (pset_necklace)
                        AddAbil.DC = unchecked((ushort)(AddAbil.DC + MakeWord((byte)1, (byte)3)));
                }
                if (hset_bracelet && hset_ring)
                {
                    WAbil.MaxWeight = unchecked((ushort)(WAbil.MaxWeight + 20));
                    WAbil.MaxWearWeight = unchecked((byte)(WAbil.MaxWearWeight + 5));
                    if (hset_necklace)
                        AddAbil.MC = unchecked((ushort)(AddAbil.MC + MakeWord((byte)1, (byte)2)));
                }
                if (yset_bracelet && yset_ring)
                {
                    AddAbil.UndeadPower = unchecked((byte)(AddAbil.UndeadPower + 3));
                    if (yset_necklace)
                        AddAbil.SC = unchecked((ushort)(AddAbil.SC + MakeWord((byte)1, (byte)2)));
                }
                if (lv_ring && lv_bracelet && lv_necklace && lv_helmet)
                    BoOldVersionUser_Italy = true;

                WAbil.Weight = unchecked((ushort)CalcBagWeight());
            }

            if (BoFixedHideMode && StatusArr[STATE_TRANSPARENT] > 0)
                BoHumHideMode = true;

            if (BoHumHideMode)
            {
                if (!oldhmode)
                {
                    CharStatus = GetCharStatus();
                    CharStatusChanged();
                }
            }
            else
            {
                if (oldhmode)
                {
                    StatusArr[STATE_TRANSPARENT] = 0;
                    CharStatus = GetCharStatus();
                    CharStatusChanged();
                }
            }

            RecalcHitSpeed();

            int oldlight = Light;
            Light = GetMyLight();
            if (oldlight != Light)
                SendRefMsg(RM_CHANGELIGHT, 0, 0, 0, 0, "");

            SpeedPoint = unchecked((byte)(SpeedPoint + AddAbil.SPEED));
            AccuracyPoint = unchecked((byte)(AccuracyPoint + AddAbil.HIT));
            AntiPoison = unchecked((byte)(AntiPoison + AddAbil.AntiPoison));
            PoisonRecover = unchecked((byte)(PoisonRecover + AddAbil.PoisonRecover));
            HealthRecover = unchecked((byte)(HealthRecover + AddAbil.HealthRecover));
            SpellRecover = unchecked((byte)(SpellRecover + AddAbil.SpellRecover));
            AntiMagic = unchecked((byte)(AntiMagic + AddAbil.AntiMagic));
            Luck = Luck + AddAbil.Luck;
            Luck = Luck - AddAbil.UnLuck;
            HitSpeed = unchecked((sbyte)AddAbil.HitSpeed);

            WAbil.MaxHP = unchecked((ushort)(Abil.MaxHP + AddAbil.HP));
            WAbil.MaxMP = unchecked((ushort)(Abil.MaxMP + AddAbil.MP));
            if (RaceServer == RC_USERHUMAN && WAbil.HP > WAbil.MaxHP &&
                !mh_necklace && !mh_bracelet && !mh_ring)
                WAbil.HP = WAbil.MaxHP;
            if (RaceServer == RC_USERHUMAN && WAbil.MP > WAbil.MaxMP)
                WAbil.MP = WAbil.MaxMP;

            WAbil.AC = MakeWord((byte)(LoByte(AddAbil.AC) + LoByte(Abil.AC)), (byte)(HiByte(AddAbil.AC) + HiByte(Abil.AC)));
            WAbil.MAC = MakeWord((byte)(LoByte(AddAbil.MAC) + LoByte(Abil.MAC)), (byte)(HiByte(AddAbil.MAC) + HiByte(Abil.MAC)));
            WAbil.DC = MakeWord((byte)(LoByte(AddAbil.DC) + LoByte(Abil.DC)), (byte)(HiByte(AddAbil.DC) + HiByte(Abil.DC)));
            WAbil.MC = MakeWord((byte)(LoByte(AddAbil.MC) + LoByte(Abil.MC)), (byte)(HiByte(AddAbil.MC) + HiByte(Abil.MC)));
            WAbil.SC = MakeWord((byte)(LoByte(AddAbil.SC) + LoByte(Abil.SC)), (byte)(HiByte(AddAbil.SC) + HiByte(Abil.SC)));

            // 魔法状态加成
            if (StatusArr[STATE_DEFENCEUP] > 0)
                WAbil.AC = MakeWord(LoByte(WAbil.AC), (byte)(HiByte(WAbil.AC) + 2 + (Abil.Level / 7)));
            if (StatusArr[STATE_MAGDEFENCEUP] > 0)
                WAbil.MAC = MakeWord(LoByte(WAbil.MAC), (byte)(HiByte(WAbil.MAC) + 2 + (Abil.Level / 7)));

            // 药水瞬时加成
            if (ExtraAbil[EABIL_DCUP] > 0)
                WAbil.DC = MakeWord(LoByte(WAbil.DC), (byte)(HiByte(WAbil.DC) + ExtraAbil[EABIL_DCUP]));
            if (ExtraAbil[EABIL_MCUP] > 0)
                WAbil.MC = MakeWord(LoByte(WAbil.MC), (byte)(HiByte(WAbil.MC) + ExtraAbil[EABIL_MCUP]));
            if (ExtraAbil[EABIL_SCUP] > 0)
                WAbil.SC = MakeWord(LoByte(WAbil.SC), (byte)(HiByte(WAbil.SC) + ExtraAbil[EABIL_SCUP]));
            if (ExtraAbil[EABIL_HITSPEEDUP] > 0)
                HitSpeed = unchecked((sbyte)(HitSpeed + ExtraAbil[EABIL_HITSPEEDUP]));
            if (ExtraAbil[EABIL_HPUP] > 0)
                WAbil.MaxHP = unchecked((ushort)(WAbil.MaxHP + ExtraAbil[EABIL_HPUP]));
            if (ExtraAbil[EABIL_MPUP] > 0)
                WAbil.MaxMP = unchecked((ushort)(WAbil.MaxMP + ExtraAbil[EABIL_MPUP]));

            // 戒指附带的魔法
            if (BoAddMagicFireball) AddMagicWithItem(AM_FIREBALL);
            else DelMagicWithItem(AM_FIREBALL);

            if (BoAddMagicHealing) AddMagicWithItem(AM_HEALING);
            else DelMagicWithItem(AM_HEALING);

            if (BoAbilSuperStrength)
            {
                WAbil.MaxWeight = unchecked((ushort)(WAbil.MaxWeight * 2));
                WAbil.MaxWearWeight = unchecked((byte)(WAbil.MaxWearWeight * 2));
                if (WAbil.MaxHandWeight * 2 > 255)
                    WAbil.MaxHandWeight = 255;
                else
                    WAbil.MaxHandWeight = unchecked((byte)(WAbil.MaxHandWeight * 2));
            }

            // 魔力转生命
            if (ManaToHealthPoint > 0)
            {
                if (ManaToHealthPoint >= WAbil.MaxMP) ManaToHealthPoint = WAbil.MaxMP - 1;
                WAbil.MaxMP = unchecked((ushort)(WAbil.MaxMP - ManaToHealthPoint));
                WAbil.MaxHP = unchecked((ushort)(WAbil.MaxHP + ManaToHealthPoint));
                if (RaceServer == RC_USERHUMAN && WAbil.HP > WAbil.MaxHP)
                    WAbil.HP = WAbil.MaxHP;
            }

            if (RaceServer == RC_USERHUMAN)
                UpdateMsg(this, RM_CHARSTATUSCHANGED, (ushort)HitSpeed, CharStatus, 0, 0, "");

            if (RaceServer >= RC_ANIMAL)
                ApplySlaveLevelAbilitys();
        }

        // ------------------------------------------------------------------
        // ApplyItemParameters（4897）：把一件装备的属性累加进 TAddAbility
        // 【事实】switch 用的是 ps.StdMode（原始标准表），不是升级后的 std.StdMode。
        // ------------------------------------------------------------------
        public void ApplyItemParameters(TUserItem uitem, ref TAddAbility aabil)
        {
            TStdItem? ps = Globals.GetStdItem?.Invoke(uitem.Index);
            if (ps == null) return;

            TStdItem std = ps.Value;
            Globals.ItemMan.GetUpgradeStdItem(uitem, ref std);

            switch (ps.Value.StdMode)
            {
                case 5:
                case 6:   // 武器：AC=命中 MAC=攻速
                    aabil.HIT = unchecked((ushort)(aabil.HIT + HiByte(std.AC)));
                    if (HiByte(std.MAC) > 10)
                        aabil.HitSpeed = unchecked((sbyte)(aabil.HitSpeed + (HiByte(std.MAC) - 10)));
                    else
                        aabil.HitSpeed = unchecked((sbyte)(aabil.HitSpeed - HiByte(std.MAC)));
                    aabil.Luck = unchecked((byte)(aabil.Luck + LoByte(std.AC)));
                    aabil.UnLuck = unchecked((byte)(aabil.UnLuck + LoByte(std.MAC)));
                    break;

                case 19:  // 项链
                    aabil.AntiMagic = unchecked((ushort)(aabil.AntiMagic + HiByte(std.AC)));
                    aabil.UnLuck = unchecked((byte)(aabil.UnLuck + LoByte(std.MAC)));
                    aabil.Luck = unchecked((byte)(aabil.Luck + HiByte(std.MAC)));
                    break;

                case 20:
                case 24:  // 项链 / 手镯
                    aabil.HIT = unchecked((ushort)(aabil.HIT + HiByte(std.AC)));
                    aabil.SPEED = unchecked((ushort)(aabil.SPEED + HiByte(std.MAC)));
                    break;

                case 21:  // 项链
                    aabil.HealthRecover = unchecked((ushort)(aabil.HealthRecover + HiByte(std.AC)));
                    aabil.SpellRecover = unchecked((ushort)(aabil.SpellRecover + HiByte(std.MAC)));
                    aabil.HitSpeed = unchecked((sbyte)(aabil.HitSpeed + LoByte(std.AC)));
                    aabil.HitSpeed = unchecked((sbyte)(aabil.HitSpeed - LoByte(std.MAC)));
                    break;

                case 23:  // 戒指
                    aabil.AntiPoison = unchecked((ushort)(aabil.AntiPoison + HiByte(std.AC)));
                    aabil.PoisonRecover = unchecked((ushort)(aabil.PoisonRecover + HiByte(std.MAC)));
                    aabil.HitSpeed = unchecked((sbyte)(aabil.HitSpeed + LoByte(std.AC)));
                    aabil.HitSpeed = unchecked((sbyte)(aabil.HitSpeed - LoByte(std.MAC)));
                    break;

                case 53:  // 药品（直接加 HP/MP）
                    aabil.HP = unchecked((ushort)(aabil.HP + std.HpAdd));
                    aabil.MP = unchecked((ushort)(aabil.MP + std.MpAdd));
                    break;

                default:
                    aabil.AC = MakeWord((byte)(LoByte(aabil.AC) + LoByte(std.AC)), (byte)(HiByte(aabil.AC) + HiByte(std.AC)));
                    aabil.MAC = MakeWord((byte)(LoByte(aabil.MAC) + LoByte(std.MAC)), (byte)(HiByte(aabil.MAC) + HiByte(std.MAC)));
                    break;
            }

            aabil.DC = MakeWord((byte)(LoByte(aabil.DC) + LoByte(std.DC)), (byte)(HiByte(aabil.DC) + HiByte(std.DC)));
            aabil.MC = MakeWord((byte)(LoByte(aabil.MC) + LoByte(std.MC)), (byte)(HiByte(aabil.MC) + HiByte(std.MC)));
            aabil.SC = MakeWord((byte)(LoByte(aabil.SC) + LoByte(std.SC)), (byte)(HiByte(aabil.SC) + HiByte(std.SC)));
        }

        // ------------------------------------------------------------------
        // ApplyItemParametersEx（4961）：只处理 StdMode=52 的负重类装备
        // 【事实】EffType2 的 MaxHandWeight 分支里原代码用的是 std.EffValue1（不是 EffValue2），
        // 这里按原样保留。
        // ------------------------------------------------------------------
        public void ApplyItemParametersEx(TUserItem uitem, ref TAbility AWabil)
        {
            TStdItem? ps = Globals.GetStdItem?.Invoke(uitem.Index);
            if (ps == null) return;

            TStdItem std = ps.Value;
            Globals.ItemMan.GetUpgradeStdItem(uitem, ref std);

            if (ps.Value.StdMode != 52) return;

            if (std.EffType1 > 0)
            {
                switch (std.EffType1)
                {
                    case 1:
                        if (AWabil.MaxHandWeight + std.EffValue1 > 255)
                            AWabil.MaxHandWeight = 255;
                        else
                            AWabil.MaxHandWeight = unchecked((byte)(AWabil.MaxHandWeight + std.EffValue1));
                        break;
                    case 2:
                        AWabil.MaxWearWeight = unchecked((byte)(AWabil.MaxWearWeight + std.EffValue1));
                        break;
                }
            }
            if (std.EffType2 > 0)
            {
                switch (std.EffType2)
                {
                    case 1:
                        if (AWabil.MaxHandWeight + std.EffValue1 > 255)
                            AWabil.MaxHandWeight = 255;
                        else
                            AWabil.MaxHandWeight = unchecked((byte)(AWabil.MaxHandWeight + std.EffValue2));
                        break;
                    case 2:
                        AWabil.MaxWearWeight = unchecked((byte)(AWabil.MaxWearWeight + std.EffValue2));
                        break;
                }
            }
        }
    }
}