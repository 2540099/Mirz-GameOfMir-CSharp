using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 攻击入口与中毒（ObjBase.pas 5548-5687, 5896-5919, 5936-5944, 9280-9368）。
    ///
    /// 链路：客户端 CM_HIT 组 → HitXY（攻速/时长校验）→ HitHit（选目标/武器升级鉴定/选消息）
    ///       → _Attack（伤害）→ HitMotion（广播）。
    /// </summary>
    public partial class TCreature
    {
        private static readonly string HIT_WEAPONBROKEN =
            Globals.Zh("您的武器已经碎裂。"); // 您的武器已經碎裂。
        private static readonly string HIT_WEAPONUP =
            Globals.Zh("您的武器已经升级了。"); // 您的武器已經升級了。
        private static readonly string HIT_POISONED =
            Globals.Zh("您中毒了。");   // 您中毒了。

        // ------------------------------------------------------------------
        // GetFrontCret（5936）
        // ------------------------------------------------------------------
        public TCreature GetFrontCret()
        {
            if (Globals.GetFrontPosition(this, out int fx, out int fy))
                return PEnvir.GetCreature(fx, fy, true);
            return null;
        }

        // ------------------------------------------------------------------
        // MakePoison（5896）
        // ------------------------------------------------------------------
        public bool MakePoison(int poison, int sec, int poisonlv)
        {
            if (poison >= 0 && poison <= 11)
            {
                int old = CharStatus;

                if (StatusArr[poison] > 0)
                {
                    if (sec > StatusArr[poison])
                        StatusArr[poison] = unchecked((ushort)sec);
                }
                else
                {
                    StatusArr[poison] = unchecked((ushort)sec);
                }

                StatusTimes[poison] = GetTickCount();
                CharStatus = GetCharStatus();
                PoisonLevel = unchecked((byte)poisonlv);

                if (old != CharStatus)
                    CharStatusChanged();

                if (RaceServer == RC_USERHUMAN)
                    SysMsg(HIT_POISONED, 0);

                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // HitHit（5548）
        // ------------------------------------------------------------------
        public void HitHit(TCreature target, ushort hitmode, ushort dir)
        {
            // ---- 武器鉴定（升级结果揭晓）----
            void IdentifyWeapon(ref TUserItem ui)
            {
                if (ui.Desc[0] + ui.Desc[1] + ui.Desc[2] < 20)
                {
                    switch (ui.Desc[10])
                    {
                        case 10: case 11: case 12: case 13:
                            ui.Desc[0] = unchecked((byte)(ui.Desc[0] + (ui.Desc[10] - 9)));
                            break;
                        case 20: case 21: case 22: case 23:
                            ui.Desc[1] = unchecked((byte)(ui.Desc[1] + (ui.Desc[10] - 19)));
                            break;
                        case 30: case 31: case 32: case 33:
                            ui.Desc[2] = unchecked((byte)(ui.Desc[2] + (ui.Desc[10] - 29)));
                            break;
                        case 1:
                            ui.Index = 0;        // 武器碎裂
                            break;
                    }
                }
                else
                {
                    ui.Index = 0;
                }
                ui.Desc[10] = 0;
            }

            void CheckWeaponUpgradeResult()
            {
                if (UseItems[U_WEAPON].Value.Desc[10] == 0) return;

                TUserItem oldweapon = UseItems[U_WEAPON].Value;
                IdentifyWeapon(ref UseItems[U_WEAPON].Value);

                if (UseItems[U_WEAPON].Value.Index == 0)
                {
                    SysMsg(HIT_WEAPONBROKEN, 0);
                    ((TUserHuman)this).SendDelItem(oldweapon);
                    SendRefMsg(RM_BREAKWEAPON, 0, 0, 0, 0, "");

                    Globals.AddUserLog("21\t" +
                                       MapName.Value + "\t" +
                                       DelphiString.IntToStr(CX) + "\t" +
                                       DelphiString.IntToStr(CY) + "\t" +
                                       UserName.Value + "\t" +
                                       Globals.GetStdItemName(oldweapon.Index) + "\t" +
                                       DelphiString.IntToStr(oldweapon.MakeIndex) + "\t" +
                                       "1\t0");
                    FeatureChanged();
                }
                else
                {
                    SysMsg(HIT_WEAPONUP, 1);
                    ((TUserHuman)this).SendUpdateItem(UseItems[U_WEAPON].Value);

                    Globals.AddUserLog("20\t" +
                                       MapName.Value + "\t" +
                                       DelphiString.IntToStr(CX) + "\t" +
                                       DelphiString.IntToStr(CY) + "\t" +
                                       UserName.Value + "\t" +
                                       Globals.GetStdItemName(UseItems[U_WEAPON].Value.Index) + "\t" +
                                       DelphiString.IntToStr(UseItems[U_WEAPON].Value.MakeIndex) + "\t" +
                                       "1\t0");
                    RecalcAbilitys();
                    SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
                    SendMsg(this, RM_SUBABILITY, 0, 0, 0, 0, "");
                }
            }

            int GetSWSpell(TUserMagic pum)
            {
                return Round(pum.pDef.Value.Spell / (double)(pum.pDef.Value.MaxTrainLevel + 1) * (pum.Level + 1));
            }

            // ---- 半月/逐日耗蓝 ----
            if (hitmode == HM_WIDEHIT)
            {
                if (PWideHitSkill != null)
                {
                    if (WAbil.MP > 0)
                    {
                        DamageSpell(GetSWSpell(PWideHitSkill) + PWideHitSkill.pDef.Value.DefSpell);
                        HealthSpellChanged();
                    }
                    else
                    {
                        hitmode = RM_HIT;       // 蓝不够
                    }
                }
            }

            if (hitmode == HM_CROSSHIT)
            {
                if (PCrossHitSkill != null)
                {
                    if (WAbil.MP > 0)
                    {
                        DamageSpell(GetSWSpell(PCrossHitSkill) + PCrossHitSkill.pDef.Value.DefSpell);
                        HealthSpellChanged();
                    }
                    else
                    {
                        hitmode = RM_HIT;
                    }
                }
            }

            // 转向
            Dir = (byte)dir;
            TCreature targ = target ?? GetFrontCret();

            if (targ != null)
            {
                if (UseItems[U_WEAPON].Value.Index != 0)
                    CheckWeaponUpgradeResult();
            }

            bool bopower = BoAllowPowerHit;
            bool bofire = BoAllowFireHit;

            if (_Attack(hitmode, targ))
                SelectTarget(targ);

            int msg = RM_HIT;
            if (RaceServer == RC_USERHUMAN)
            {
                switch (hitmode)
                {
                    case HM_HIT: msg = RM_HIT; break;
                    case HM_HEAVYHIT: msg = RM_HEAVYHIT; break;
                    case HM_BIGHIT: msg = RM_BIGHIT; break;
                    case HM_POWERHIT:
                        if (bopower) msg = RM_POWERHIT;
                        break;
                    case HM_LONGHIT:
                        if (PLongHitSkill != null) msg = RM_LONGHIT;
                        break;
                    case HM_WIDEHIT:
                        if (PWideHitSkill != null) msg = RM_WIDEHIT;
                        break;
                    case HM_FIREHIT:
                        if (bofire) msg = RM_FIREHIT;
                        break;
                    case HM_CROSSHIT:
                        if (PCrossHitSkill != null) msg = RM_CROSSHIT;
                        break;
                }
            }

            HitMotion(msg, Dir, CX, CY);
        }
    }

    public partial class TUserHuman
    {
        // ------------------------------------------------------------------
        // HitXY（9280）
        // 【事实】攻速门槛 = 900 - HitSpeed*60 毫秒；连点超限 8 次强制断线。
        // ------------------------------------------------------------------
        public bool HitXY(int hitid, int x, int y, int dir)
        {
            bool Result = false;

            if (GetTickCount() - LatestHitTime < unchecked((uint)(900 - (uint)(HitSpeed * 60))))
            {
                HitTimeOverCount++;
                HitTimeOverSum++;
            }
            else
            {
                HitTimeOverCount = 0;
                if (HitTimeOverSum > 0) HitTimeOverSum--;
            }

            if (HitTimeOverCount < 4 && HitTimeOverSum < 6)
            {
                if (!Death)
                {
                    if (x == CX && y == CY)
                    {
                        Result = true;
                        LatestHitTime = GetTickCount();

                        // 挖矿（鹤嘴锄 Shape=19）
                        if (hitid == CM_HEAVYHIT &&
                            UseItems[U_WEAPON].Value.Index > 0 &&
                            Globals.GetFrontPosition(this, out int fx, out int fy))
                        {
                            if (!PEnvir.CanWalk(fx, fy, false))
                            {
                                TStdItem? pstd = Globals.GetStdItem?.Invoke(UseItems[U_WEAPON].Value.Index);
                                if (pstd != null && pstd.Value.Shape == 19 && this is TUserHuman hum)
                                {
                                    if (hum.DigUpMine(fx, fy))
                                        hum.SendSocket(null, "=DIG");

                                    // 【原文】挖矿分支扣体力/魔法后直接 exit，不再走普通攻击
                                    HealthTick -= 30;
                                    SpellTick -= 50;
                                    SpellTick = Math.Max(0, SpellTick);
                                    PerHealth -= 2;
                                    PerSpell -= 2;
                                    return true;
                                }
                            }
                        }

                        if (hitid == CM_HIT) HitHit(null, HM_HIT, (ushort)dir);
                        if (hitid == CM_HEAVYHIT) HitHit(null, HM_HEAVYHIT, (ushort)dir);
                        if (hitid == CM_BIGHIT) HitHit(null, HM_BIGHIT, (ushort)dir);
                        if (hitid == CM_POWERHIT) HitHit(null, HM_POWERHIT, (ushort)dir);
                        if (hitid == CM_LONGHIT) HitHit(null, HM_LONGHIT, (ushort)dir);
                        if (hitid == CM_WIDEHIT) HitHit(null, HM_WIDEHIT, (ushort)dir);
                        if (hitid == CM_FIREHIT) HitHit(null, HM_FIREHIT, (ushort)dir);
                        if (hitid == CM_CROSSHIT) HitHit(null, HM_CROSSHIT, (ushort)dir);

                        // 攻杀剑术的蓄力计数
                        if (PPowerHitSkill != null && UseItems[U_WEAPON].Value.Index > 0)
                        {
                            AttackSkillCount--;
                            if (AttackSkillPointCount == AttackSkillCount)
                            {
                                BoAllowPowerHit = true;
                                SendSocket(null, "+PWR");
                            }
                            if (AttackSkillCount <= 0)
                            {
                                AttackSkillCount = 7 - PPowerHitSkill.Level;
                                AttackSkillPointCount = Random(AttackSkillCount);
                            }
                        }

                        HealthTick = HealthTick - 30;
                        SpellTick = SpellTick - 100;
                        SpellTick = Math.Max(0, SpellTick);
                        PerHealth--;
                        PerSpell--;
                    }
                    else
                    {
                        Result = false;
                    }
                }
            }
            else
            {
                LatestHitTime = GetTickCount();

                SpeedHackTimerOverCount++;
                if (SpeedHackTimerOverCount > 8)
                    EmergencyClose = true;
                Globals.OnSpeedHackDetected?.Invoke(this, "11000-Hit");
            }

            return Result;
        }
    }
}
