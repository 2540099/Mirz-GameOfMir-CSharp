using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 受击/伤害结算（ObjBase.pas 2816, 3431-3579, 7231, 5688）。
    ///
    /// 【事实】本轮只做「挨打」这一侧：护甲减免、气泡盾、装备掉持久、扣血。
    /// 主动攻击的 `_Attack` / `HitHit` / `HitXY` 仍是桩（下一轮）。
    /// </summary>
    public partial class TCreature
    {
        private static readonly string CB_ITEMGONE =
            Globals.Zh("  道具因持久值耗尽而消失");   // "  道具因持久值耗盡而消失"

        // ------------------------------------------------------------------
        // SetLastHiter（2816）
        // ------------------------------------------------------------------
        public void SetLastHiter(TCreature hiter)
        {
            LastHiter = hiter;
            LastHitTime = GetTickCount();
            if (ExpHiter == null)
            {
                ExpHiter = hiter;
                ExpHitTime = GetTickCount();
            }
            else if (ReferenceEquals(ExpHiter, hiter))
            {
                ExpHitTime = GetTickCount();
            }
        }

        // ------------------------------------------------------------------
        // GetHitStruckDamage（3431）
        // ------------------------------------------------------------------
        public int GetHitStruckDamage(TCreature hiter, int damage)
        {
            int armor = LoByte(WAbil.AC) + Random((sbyte)(HiByte(WAbil.AC) - LoByte(WAbil.AC)) + 1);
            damage = Math.Max(0, damage - armor);

            if (LifeAttrib == LA_UNDEAD && hiter != null)
                damage = damage + hiter.AddAbil.UndeadPower;

            if (damage > 0 && BoAbilMagBubbleDefence)
            {
                damage = Round(damage / 100.0 * (MagBubbleDefenceLevel + 2) * 8);
                DamageBubbleDefence();
            }
            return damage;
        }

        // ------------------------------------------------------------------
        // GetMagStruckDamage（3450）
        // ------------------------------------------------------------------
        public int GetMagStruckDamage(TCreature hiter, int damage)
        {
            int armor = LoByte(WAbil.MAC) + Random((sbyte)(HiByte(WAbil.MAC) - LoByte(WAbil.MAC)) + 1);
            damage = Math.Max(0, damage - armor);

            if (LifeAttrib == LA_UNDEAD && hiter != null)
                damage = damage + hiter.AddAbil.UndeadPower;

            if (damage > 0 && BoAbilMagBubbleDefence)
            {
                damage = Round(damage / 100.0 * (MagBubbleDefenceLevel + 2) * 8);
                DamageBubbleDefence();
            }
            return damage;
        }

        // ------------------------------------------------------------------
        // DamageBubbleDefence（7231）
        // ------------------------------------------------------------------
        public void DamageBubbleDefence()
        {
            if (StatusArr[STATE_BUBBLEDEFENCEUP] > 0)
            {
                if (StatusArr[STATE_BUBBLEDEFENCEUP] > 3)
                    StatusArr[STATE_BUBBLEDEFENCEUP] =
                        unchecked((ushort)(StatusArr[STATE_BUBBLEDEFENCEUP] - 3));
                else
                    StatusArr[STATE_BUBBLEDEFENCEUP] = 1;
            }
        }

        // ------------------------------------------------------------------
        // StruckDamage（3468）
        // 【事实】铠甲 100% 掉持久；其他 1..11 号位有 1/8 概率掉持久（跳过 U_BUJUK）。
        // ------------------------------------------------------------------
        public void StruckDamage(int damage, TCreature hiter = null)
        {
            if (damage <= 0) return;

            if (hiter != null) SetLastHiter(hiter);

            int wdam = Random(10) + 5;

            if (StatusArr[POISON_DAMAGEARMOR] > 0)
            {
                wdam = Round(wdam * 1.2);
                damage = Round(damage * 1.2);
            }

            bool bocalc = false;

            if (UseItems[U_DRESS].Value.Index > 0 && UseItems[U_DRESS].Value.Dura > 0)
            {
                int adura = UseItems[U_DRESS].Value.Dura;
                int old = Round(adura / 1000.0);
                adura = adura - wdam;

                if (adura <= 0)
                {
                    SysMsg(Globals.GetStdItemName(UseItems[U_DRESS].Value.Index) + CB_ITEMGONE, 0);
                    UseItems[U_DRESS].Value.Dura = 0;
                    bocalc = true;
                }
                else
                {
                    UseItems[U_DRESS].Value.Dura = unchecked((ushort)adura);
                }

                if (old != Round(adura / 1000.0))
                    SendMsg(this, RM_DURACHANGE, (ushort)U_DRESS, adura, UseItems[U_DRESS].Value.DuraMax, 0, "");
            }

            for (int i = 1; i <= 11; i++)     // 8->11：药品不参与掉持久
            {
                if (UseItems[i].Value.Index > 0 && UseItems[i].Value.Dura > 0 &&
                    Random(8) == 0 && i != U_BUJUK)
                {
                    int adura = UseItems[i].Value.Dura;
                    int old = Round(adura / 1000.0);
                    adura = adura - wdam;

                    if (adura <= 0)
                    {
                        SysMsg(Globals.GetStdItemName(UseItems[i].Value.Index) + CB_ITEMGONE, 0);
                        UseItems[i].Value.Dura = 0;
                        bocalc = true;
                    }
                    else
                    {
                        UseItems[i].Value.Dura = unchecked((ushort)adura);
                    }

                    if (old != Round(adura / 1000.0))
                        SendMsg(this, RM_DURACHANGE, (ushort)i, adura, UseItems[i].Value.DuraMax, 0, "");
                }
            }

            if (bocalc)
            {
                RecalcAbilitys();
                SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
                SendMsg(this, RM_SUBABILITY, 0, 0, 0, 0, "");
            }

            DamageHealth(damage);
        }

        // ------------------------------------------------------------------
        // HitMotion（5688）
        // ------------------------------------------------------------------
        public void HitMotion(int hitmsg, byte hitdir, int x, int y)
        {
            SendRefMsg((ushort)hitmsg, hitdir, x, y, 0, "");
        }
    }

    public partial class TUserHuman
    {
        // ------------------------------------------------------------------
        // SitdownXY（9549）
        // ------------------------------------------------------------------
        public bool SitdownXY(int x, int y, int dir)
        {
            SendRefMsg(RM_SITDOWN, 0, 0, 0, 0, "");
            return true;
        }

        // ------------------------------------------------------------------
        // GetMagic（9370）
        // ------------------------------------------------------------------
        public TUserMagic GetMagic(int mid)
        {
            for (int i = 0; i < MagicList.Count; i++)
            {
                var pum = (TUserMagic)MagicList[i];
                if (pum.pDef.Value.MagicId == mid)
                    return pum;
            }
            return null;
        }
    }
}
