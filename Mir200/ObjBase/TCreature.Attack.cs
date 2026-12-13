using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 主动攻击核心（ObjBase.pas 5191-5545, 5012, 7320）。
    ///
    /// 【事实】_Attack 负责：
    ///   · 计算攻击力（含幸运/诅咒）
    ///   · 六种进阶攻击的额外伤害（攻杀/烈火/刺杀/半月/逐日）
    ///   · 命中判定（AccuracyPoint vs Random(SpeedPoint)）
    ///   · 扣血 + 石头/吸血/技能经验
    ///
    /// `MakePoison`（→ TCreature.Hit.cs）与 `CheckMagicSpecialAbility`（→ TCreature.Monster.cs）
    /// 均已移植；调用点仍经 Globals 钩子统一转发。
    /// </summary>
    public partial class TCreature
    {
        // ------------------------------------------------------------------
        // GetAttackPower（5234）
        // ------------------------------------------------------------------
        public int GetAttackPower(int damage, int ranval)
        {
            if (ranval < 0) ranval = 0;

            if (Luck > 0)
            {
                if (Random(10 - Math.Min(9, Luck)) == 0)
                    return damage + ranval;            // 幸运：取上限
                return damage + Random(ranval + 1);
            }

            int Result = damage + Random(ranval + 1);
            if (Luck < 0)
            {
                if (Random(10 - Math.Max(0, -Luck)) == 0)
                    Result = damage;                   // 诅咒：取下限
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // DoDamageWeapon（5191）
        // ------------------------------------------------------------------
        public void DoDamageWeapon(int wdam)
        {
            if (!(UseItems[U_WEAPON].Value.Index > 0 && UseItems[U_WEAPON].Value.Dura > 0))
                return;

            int idura = UseItems[U_WEAPON].Value.Dura;
            int olddura = Round(idura / 1000.0);
            idura = idura - wdam;

            if (idura <= 0)
            {
                idura = 0;
                SysMsg(Globals.GetStdItemName(UseItems[U_WEAPON].Value.Index) + CB_ITEMGONE, 0);
                UseItems[U_WEAPON].Value.Dura = 0;
                RecalcAbilitys();
                SendMsg(this, RM_DURACHANGE, (ushort)U_WEAPON, UseItems[U_WEAPON].Value.Dura, UseItems[U_WEAPON].Value.DuraMax, 0, "");
                SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
                SendMsg(this, RM_SUBABILITY, 0, 0, 0, 0, "");
            }
            else
            {
                UseItems[U_WEAPON].Value.Dura = unchecked((ushort)idura);
            }

            if (olddura != Round(idura / 1000.0))
                SendMsg(this, RM_DURACHANGE, (ushort)U_WEAPON, UseItems[U_WEAPON].Value.Dura, UseItems[U_WEAPON].Value.DuraMax, 0, "");
        }

        // ------------------------------------------------------------------
        // TrainSkill（5012）
        // ------------------------------------------------------------------
        public void TrainSkill(TUserMagic pum, int train)
        {
            if (BoFastTraining) train = train * 3;
            pum.CurTrain = pum.CurTrain + train;
        }

        // ------------------------------------------------------------------
        // CheckMagicLevelup（7320）
        // ------------------------------------------------------------------
        public bool CheckMagicLevelup(TUserMagic pum)
        {
            int lv;
            if (pum.Level >= 0 && pum.Level <= 3 && pum.Level <= pum.pDef.Value.MaxTrainLevel)
                lv = pum.Level;
            else
                lv = 0;

            if (pum.Level < pum.pDef.Value.MaxTrainLevel)
            {
                if (pum.CurTrain >= pum.pDef.Value.MaxTrainAt(lv))
                {
                    if (pum.Level < pum.pDef.Value.MaxTrainLevel)
                    {
                        pum.CurTrain = pum.CurTrain - pum.pDef.Value.MaxTrainAt(lv);
                        pum.Level = unchecked((byte)(pum.Level + 1));
                        UpdateDelayMsgCheckParam1(this, RM_MAGIC_LVEXP, 0, pum.pDef.Value.MagicId,
                                                  pum.Level, pum.CurTrain, "", 800);
                        Globals.CheckMagicSpecialAbility?.Invoke(this, pum);
                    }
                    else
                    {
                        pum.CurTrain = pum.pDef.Value.MaxTrainAt(lv);
                    }
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // _Attack（5250）
        // ------------------------------------------------------------------
        public bool _Attack(ushort hitmode, TCreature targ)
        {
            // ---- 内嵌过程：一次直接命中 ----
            bool DirectAttack(TCreature target, int damage)
            {
                if (RaceServer == RC_USERHUMAN && target.RaceServer == RC_USERHUMAN &&
                    (target.InSafeZone() || InSafeZone()))
                    return false;

                if (IsProperTarget(target))
                {
                    if (Random(target.SpeedPoint) < AccuracyPoint)
                    {
                        target.StruckDamage(damage, this);
                        target.SendDelayMsg((object)RM_STRUCK, RM_REFMESSAGE, (ushort)damage,
                                            target.WAbil.HP, target.WAbil.MaxHP, ObjectId, "", 500);
                        if (target.RaceServer != RC_USERHUMAN)
                            target.SendMsg(target, RM_STRUCK, (ushort)damage,
                                           target.WAbil.HP, target.WAbil.MaxHP, ObjectId, "");
                        return true;
                    }
                }
                return false;
            }

            bool SwordLongAttack(int damage)
            {
                if (!Globals.GetNextPosition(PEnvir, CX, CY, Dir, 2, out int xx, out int yy)) return false;

                var target = PEnvir.GetCreature(xx, yy, true);
                if (damage > 0 && target != null && IsProperTarget(target))
                {
                    bool r = DirectAttack(target, damage);
                    SelectTarget(target);
                    return r;
                }
                return false;
            }

            bool SwordWideAttack(int damage)
            {
                int[] valarr = { 7, 1, 2 };
                bool Result = false;
                for (int i = 0; i <= 2; i++)
                {
                    int ndir = (Dir + valarr[i]) % 8;
                    if (!Globals.GetNextPosition(PEnvir, CX, CY, ndir, 1, out int xx, out int yy)) continue;

                    var target = PEnvir.GetCreature(xx, yy, true);
                    if (damage > 0 && target != null && IsProperTarget(target))
                    {
                        Result = DirectAttack(target, damage);
                        SelectTarget(target);
                    }
                }
                return Result;
            }

            bool SwordCrossAttack(int damage)
            {
                int[] valarr = { 7, 1, 2, 3, 4, 5, 6 };
                bool Result = false;
                for (int i = 0; i <= 6; i++)
                {
                    int ndir = (Dir + valarr[i]) % 8;
                    if (!Globals.GetNextPosition(PEnvir, CX, CY, ndir, 1, out int xx, out int yy)) continue;

                    var target = PEnvir.GetCreature(xx, yy, true);
                    if (damage > 0 && target != null && IsProperTarget(target))
                    {
                        Result = target.RaceServer != RC_USERHUMAN
                            ? DirectAttack(target, damage)
                            : DirectAttack(target, Round(damage * 0.8));
                        SelectTarget(target);
                    }
                }
                return Result;
            }

            bool Result = false;
            try
            {
                bool addplus = false;
                int weapondamage = 0;
                int dam;
                int seconddam = 0;

                if (targ != null)
                {
                    dam = GetAttackPower(LoByte(WAbil.DC), (sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC)));

                    if (hitmode == HM_POWERHIT && BoAllowPowerHit)
                    {
                        BoAllowPowerHit = false;
                        dam = dam + HitPowerPlus;
                        addplus = true;
                    }
                    if (hitmode == HM_FIREHIT && BoAllowFireHit)
                    {
                        BoAllowFireHit = false;
                        dam = dam + Round(dam / 100.0 * (HitDouble * 10));
                        addplus = true;
                    }
                }
                else
                {
                    dam = GetAttackPower(LoByte(WAbil.DC), (sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC)));

                    if (hitmode == HM_POWERHIT && BoAllowPowerHit)
                    {
                        BoAllowPowerHit = false;
                        dam = dam + HitPowerPlus;
                        addplus = true;
                    }
                }

                // 刺杀
                if (hitmode == HM_LONGHIT)
                {
                    seconddam = 0;
                    if (RaceServer == RC_USERHUMAN)
                    {
                        if (PLongHitSkill != null)
                            seconddam = Round(dam / (double)(PLongHitSkill.pDef.Value.MaxTrainLevel + 2) * (PLongHitSkill.Level + 2));
                    }
                    else seconddam = dam;

                    if (seconddam > 0) SwordLongAttack(seconddam);
                }

                // 半月
                if (hitmode == HM_WIDEHIT)
                {
                    seconddam = 0;
                    if (RaceServer == RC_USERHUMAN)
                    {
                        if (PWideHitSkill != null)
                            seconddam = Round(dam / (double)(PWideHitSkill.pDef.Value.MaxTrainLevel + 10) * (PWideHitSkill.Level + 2));
                    }
                    else seconddam = dam;

                    if (seconddam > 0) SwordWideAttack(seconddam);
                }

                // 逐日
                if (hitmode == HM_CROSSHIT)
                {
                    seconddam = 0;
                    if (RaceServer == RC_USERHUMAN)
                    {
                        if (PCrossHitSkill != null)
                            seconddam = Round(dam / (double)(PCrossHitSkill.pDef.Value.MaxTrainLevel + 11) * (PCrossHitSkill.Level + 3));
                    }
                    else seconddam = dam;

                    if (seconddam > 0) SwordCrossAttack(seconddam);
                }

                if (targ == null) return false;

                // 命中判定
                if (IsProperTarget(targ))
                {
                    if (!(AccuracyPoint > Random(targ.SpeedPoint)))
                        dam = 0;
                }
                else
                {
                    dam = 0;
                }

                if (dam > 0)
                {
                    dam = targ.GetHitStruckDamage(this, dam);
                    weapondamage = Random(5) + 2 - AddAbil.WeaponStrong;
                }

                if (dam > 0)
                {
                    targ.StruckDamage(dam, this);
                    targ.SendDelayMsg((object)RM_STRUCK, RM_REFMESSAGE, (ushort)dam,
                                      targ.WAbil.HP, targ.WAbil.MaxHP, ObjectId, "", 200);

                    // 麻痹戒指
                    if (BoAbilMakeStone)
                    {
                        if (Random(5 + targ.AntiPoison) == 0)
                            targ.MakePoison(POISON_STONE, 5, 0);
                    }

                    // 吸血
                    if (SuckupEnemyHealthRate > 0)
                    {
                        // 原文 ObjBase.pas:5458 用 Delphi 实数除法 `/`（结果 Extended），
                        // 这里必须用 / 100.0，否则 int 除法会先截断、吸血累积比例偏低。
                        SuckupEnemyHealth = SuckupEnemyHealth + (dam / 100.0 * SuckupEnemyHealthRate);
                        if (SuckupEnemyHealth >= 2)
                        {
                            int n = (int)SuckupEnemyHealth;      // Trunc
                            SuckupEnemyHealth = SuckupEnemyHealth - n;
                            DamageHealth(-n);
                        }
                    }

                    // 技能经验 1：基础剑术
                    if (PSwordSkill != null && targ.RaceServer >= RC_ANIMAL && PSwordSkill.Level < 3)
                    {
                        if (Abil.Level >= PSwordSkill.pDef.Value.NeedLevelAt(PSwordSkill.Level))
                        {
                            TrainSkill(PSwordSkill, 1 + Random(3));
                            if (!CheckMagicLevelup(PSwordSkill))
                                SendDelayMsg(this, RM_MAGIC_LVEXP, 0, PSwordSkill.pDef.Value.MagicId,
                                             PSwordSkill.Level, PSwordSkill.CurTrain, "", 3000);
                        }
                    }

                    // 技能经验 2：攻杀
                    if (addplus && PPowerHitSkill != null && targ.RaceServer >= RC_ANIMAL && PPowerHitSkill.Level < 3)
                    {
                        if (Abil.Level >= PPowerHitSkill.pDef.Value.NeedLevelAt(PPowerHitSkill.Level))
                        {
                            TrainSkill(PPowerHitSkill, 1 + Random(3));
                            if (!CheckMagicLevelup(PPowerHitSkill))
                                SendDelayMsg(this, RM_MAGIC_LVEXP, 0, PPowerHitSkill.pDef.Value.MagicId,
                                             PPowerHitSkill.Level, PPowerHitSkill.CurTrain, "", 3000);
                        }
                    }

                    // 技能经验 3：刺杀
                    if (hitmode == HM_LONGHIT && PLongHitSkill != null && targ.RaceServer >= RC_ANIMAL && PLongHitSkill.Level < 3)
                    {
                        if (Abil.Level >= PLongHitSkill.pDef.Value.NeedLevelAt(PLongHitSkill.Level))
                        {
                            TrainSkill(PLongHitSkill, 1);
                            if (!CheckMagicLevelup(PLongHitSkill))
                                UpdateDelayMsgCheckParam1(this, RM_MAGIC_LVEXP, 0, PLongHitSkill.pDef.Value.MagicId,
                                                          PLongHitSkill.Level, PLongHitSkill.CurTrain, "", 3000);
                        }
                    }

                    // 技能经验 4：半月
                    if (hitmode == HM_WIDEHIT && PWideHitSkill != null && targ.RaceServer >= RC_ANIMAL && PWideHitSkill.Level < 3)
                    {
                        if (Abil.Level >= PWideHitSkill.pDef.Value.NeedLevelAt(PWideHitSkill.Level))
                        {
                            TrainSkill(PWideHitSkill, 1);
                            if (!CheckMagicLevelup(PWideHitSkill))
                                UpdateDelayMsgCheckParam1(this, RM_MAGIC_LVEXP, 0, PWideHitSkill.pDef.Value.MagicId,
                                                          PWideHitSkill.Level, PWideHitSkill.CurTrain, "", 3000);
                        }
                    }

                    // 技能经验 5：烈火
                    if (hitmode == HM_FIREHIT && PFireHitSkill != null && targ.RaceServer >= RC_ANIMAL && PFireHitSkill.Level < 3)
                    {
                        if (Abil.Level >= PFireHitSkill.pDef.Value.NeedLevelAt(PFireHitSkill.Level))
                        {
                            TrainSkill(PFireHitSkill, 1);
                            if (!CheckMagicLevelup(PFireHitSkill))
                                UpdateDelayMsgCheckParam1(this, RM_MAGIC_LVEXP, 0, PFireHitSkill.pDef.Value.MagicId,
                                                          PFireHitSkill.Level, PFireHitSkill.CurTrain, "", 3000);
                        }
                    }

                    // 技能经验 6：逐日
                    if (hitmode == HM_CROSSHIT && PCrossHitSkill != null && targ.RaceServer >= RC_ANIMAL && PCrossHitSkill.Level < 3)
                    {
                        if (Abil.Level >= PCrossHitSkill.pDef.Value.NeedLevelAt(PCrossHitSkill.Level))
                        {
                            TrainSkill(PCrossHitSkill, 1);
                            if (!CheckMagicLevelup(PCrossHitSkill))
                                UpdateDelayMsgCheckParam1(this, RM_MAGIC_LVEXP, 0, PCrossHitSkill.pDef.Value.MagicId,
                                                          PCrossHitSkill.Level, PCrossHitSkill.CurTrain, "", 3000);
                        }
                    }

                    Result = true;
                }

                if (weapondamage > 0)
                {
                    if (UseItems[U_WEAPON].Value.Index > 0)
                        DoDamageWeapon(weapondamage);
                }

                // 非玩家单位要自己处理挨打消息
                if (targ.RaceServer != RC_USERHUMAN)
                    targ.SendMsg(targ, RM_STRUCK, (ushort)dam, targ.WAbil.HP, targ.WAbil.MaxHP, ObjectId, "");
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature._Attack");
            }
            return Result;
        }
    }
}
