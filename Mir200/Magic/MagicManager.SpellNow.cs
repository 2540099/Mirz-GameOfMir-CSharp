using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TMagicManager
    {
        // ------------------------------------------------------------------
        // 内嵌工具
        // ------------------------------------------------------------------
        private static byte GetRPow(ushort pw)
        {
            if (HiByte(pw) > LoByte(pw))
                return (byte)(LoByte(pw) + Random(HiByte(pw) - LoByte(pw) + 1));
            return (byte)LoByte(pw);
        }

        // ------------------------------------------------------------------
        // SpellNow（441）
        // ------------------------------------------------------------------
        public bool SpellNow(TCreature user, TUserMagic pum, int xx, int yy, TCreature target)
        {
            int GetPower(int pw)
            {
                var d = pum.pDef.Value;
                return Round(pw / (double)(d.MaxTrainLevel + 1) * (pum.Level + 1))
                       + (d.DefMinPower + Random(d.DefMaxPower - d.DefMinPower));
            }

            int GetPower13(int pw)
            {
                var d = pum.pDef.Value;
                double p1 = pw / 3.0;
                double p2 = pw - p1;
                return Round(p1 + p2 / (d.MaxTrainLevel + 1) * (pum.Level + 1)
                       + (d.DefMinPower + Random(d.DefMaxPower - d.DefMinPower)));
            }

            int CanUseBujuk(TCreature u, int count)
            {
                if (u.UseItems[U_BUJUK].Value.Index > 0)
                {
                    TStdItem? pstd = Globals.GetStdItem?.Invoke(u.UseItems[U_BUJUK].Value.Index);
                    if (pstd != null && pstd.Value.StdMode == 25 && pstd.Value.Shape == 5)
                    {
                        if (Round(u.UseItems[U_BUJUK].Value.Dura / 100.0) >= (count - 1))
                            return 1;
                    }
                }
                if (u.UseItems[U_ARMRINGL].Value.Index > 0)
                {
                    TStdItem? pstd = Globals.GetStdItem?.Invoke(u.UseItems[U_ARMRINGL].Value.Index);
                    if (pstd != null && pstd.Value.StdMode == 25 && pstd.Value.Shape == 5)
                    {
                        if (Round(u.UseItems[U_ARMRINGL].Value.Dura / 100.0) >= (count - 1))
                            return 2;
                    }
                }
                return 0;
            }

            void UseBujuk(TCreature u, int bhasItem)
            {
                // 【事实】原代码 UseBujuk(user) 忽视 bhasItem 参数，
                // 两条分支都会执行；此处保持一致。
                _ = bhasItem;

                if (u.UseItems[U_BUJUK].Value.Dura < 100)
                {
                    u.UseItems[U_BUJUK].Value.Dura = 0;
                    if (u.RaceServer == RC_USERHUMAN)
                        ((TUserHuman)u).SendDelItem(u.UseItems[U_BUJUK].Value);
                    u.UseItems[U_BUJUK].Value.Index = 0;
                }
                if (u.UseItems[U_ARMRINGL].Value.Index > 0)
                {
                    TStdItem? pstd = Globals.GetStdItem?.Invoke(u.UseItems[U_ARMRINGL].Value.Index);
                    if (pstd != null && pstd.Value.StdMode == 25)
                    {
                        if (u.UseItems[U_ARMRINGL].Value.Dura < 100)
                        {
                            u.UseItems[U_ARMRINGL].Value.Dura = 0;
                            if (u.RaceServer == RC_USERHUMAN)
                                ((TUserHuman)u).SendDelItem(u.UseItems[U_ARMRINGL].Value);
                            u.UseItems[U_ARMRINGL].Value.Index = 0;
                        }
                    }
                }
            }

            bool Result = false;
            if (IsSwordSkill(pum.MagicId)) return false;

            // 法术起手广播
            user.SendRefMsg(RM_SPELL, (ushort)pum.pDef.Value.Effect, xx, yy, pum.pDef.Value.MagicId, "");

            if (target != null && target.Death)
                target = null;

            bool train = false;
            bool nofire = false;
            bool needfire = true;
            int pwr = 0;

            switch (pum.MagicId)
            {
                case 1:    // 火球术
                case 5:    // 大火球
                    if (user.MagCanHitTarget(user.CX, user.CY, target))
                    {
                        if (user.IsProperTarget(target))
                        {
                            if (target.AntiMagic <= Random(10) &&
                                Math.Abs(target.CX - xx) <= 1 && Math.Abs(target.CY - yy) <= 1)
                            {
                                pwr = user.GetAttackPower(
                                    GetPower(MPow(pum)) + LoByte(user.WAbil.MC),
                                    (sbyte)(HiByte(user.WAbil.MC) - LoByte(user.WAbil.MC)) + 1);

                                user.SendDelayMsg(user, RM_DELAYMAGIC, (ushort)pwr, MakeLong(xx, yy), 2,
                                                  TCreature.ObjIdOf(target), "", 600);
                                if (target.RaceServer >= RC_ANIMAL) train = true;
                            }
                            else target = null;
                        }
                        else target = null;
                    }
                    else target = null;
                    break;

                case 37:   // 群体推力（道士）
                case 8:    // 抗拒火环
                    if (MagPushArround(user, pum.Level) > 0)
                        train = true;
                    break;

                case 9:    // 雷电术
                    {
                        int ndir = Globals.GetNextDirection(user.CX, user.CY, xx, yy);
                        if (Globals.GetNextPosition(user.PEnvir, user.CX, user.CY, ndir, 1, out int sx, out int sy))
                        {
                            Globals.GetNextPosition(user.PEnvir, user.CX, user.CY, ndir, 5, out xx, out yy);
                            pwr = user.GetAttackPower(
                                GetPower(MPow(pum)) + LoByte(user.WAbil.MC),
                                (sbyte)(HiByte(user.WAbil.MC) - LoByte(user.WAbil.MC)) + 1);
                            if (user.MagPassThroughMagic(sx, sy, xx, yy, ndir, pwr, false) > 0)
                                train = true;
                        }
                    }
                    break;

                case 10:   // 地狱火
                    {
                        int ndir = Globals.GetNextDirection(user.CX, user.CY, xx, yy);
                        if (Globals.GetNextPosition(user.PEnvir, user.CX, user.CY, ndir, 1, out int sx, out int sy))
                        {
                            Globals.GetNextPosition(user.PEnvir, user.CX, user.CY, ndir, 8, out xx, out yy);
                            pwr = user.GetAttackPower(
                                GetPower(MPow(pum)) + LoByte(user.WAbil.MC),
                                (sbyte)(HiByte(user.WAbil.MC) - LoByte(user.WAbil.MC)) + 1);
                            if (user.MagPassThroughMagic(sx, sy, xx, yy, ndir, pwr, true) > 0)
                                train = true;
                        }
                    }
                    break;

                case 35:   // 灭天火
                case 11:   // 灵魂火符
                    if (user.IsProperTarget(target))
                    {
                        if (target.AntiMagic <= Random(10))
                        {
                            pwr = user.GetAttackPower(
                                GetPower(MPow(pum)) + LoByte(user.WAbil.MC),
                                (sbyte)(HiByte(user.WAbil.MC) - LoByte(user.WAbil.MC)) + 1);

                            if (pum.MagicId == 11)
                            {
                                if (target.LifeAttrib == LA_UNDEAD) pwr = Round(pwr * 1.5);
                            }
                            else
                            {
                                if (target.LifeAttrib != LA_UNDEAD && target.RaceServer != RC_USERHUMAN)
                                    pwr = Round(pwr * 1.2);
                            }

                            user.SendDelayMsg(user, RM_DELAYMAGIC, (ushort)pwr, MakeLong(xx, yy), 2,
                                              TCreature.ObjIdOf(target), "", 600);
                            if (target.RaceServer >= RC_ANIMAL) train = true;
                        }
                        else target = null;
                    }
                    else target = null;
                    break;

                case 20:   // 诱惑之光
                    if (user.IsProperTarget(target))
                    {
                        if (MagLightingShock(user, target, xx, yy, pum.Level))
                            train = true;
                    }
                    break;

                case 32:   // 圣言术
                    if (user.IsProperTarget(target))
                    {
                        if (MagTurnUndead(user, target, xx, yy, pum.Level))
                            train = true;
                    }
                    break;

                case 21:   // 瞬息移动
                    user.SendRefMsg(RM_MAGICFIRE, 0,
                                    MakeWord((byte)pum.pDef.Value.EffectType, (byte)pum.pDef.Value.Effect),
                                    MakeLong(xx, yy), TCreature.ObjIdOf(target), "");
                    needfire = false;
                    if (MagLightingSpaceMove(user, pum.Level))
                        train = true;
                    break;

                case 22:   // 火墙
                    if (MagMakeFireCross(user,
                            user.GetAttackPower(GetPower(MPow(pum)) + LoByte(user.WAbil.MC),
                                                (sbyte)(HiByte(user.WAbil.MC) - LoByte(user.WAbil.MC)) + 1),
                            GetPower(10) + GetRPow(user.WAbil.MC) / 2, xx, yy) > 0)
                        train = true;
                    break;

                case 23:   // 地狱雷光
                case 33:   // 爆裂火焰
                    if (MagBigExplosion(user,
                            user.GetAttackPower(GetPower(MPow(pum)) + LoByte(user.WAbil.MC),
                                                (sbyte)(HiByte(user.WAbil.MC) - LoByte(user.WAbil.MC)) + 1),
                            xx, yy, 1))
                        train = true;
                    break;

                case 24:   // 冰咆哮
                    if (MagElecBlizzard(user,
                            user.GetAttackPower(GetPower(MPow(pum)) + LoByte(user.WAbil.MC),
                                                (sbyte)(HiByte(user.WAbil.MC) - LoByte(user.WAbil.MC)) + 1)))
                        train = true;
                    break;

                case 31:   // 魔法盾
                    if (user.MagBubbleDefenceUp(pum.Level, GetPower(15 + GetRPow(user.WAbil.MC))))
                        train = true;
                    break;

                case 2:    // 治愈术
                    {
                        if (target == null)
                        {
                            target = user;
                            xx = user.CX;
                            yy = user.CY;
                        }
                        if (user.IsProperFriend(target))
                        {
                            pwr = user.GetAttackPower(
                                GetPower(MPow(pum)) + LoByte(user.WAbil.SC) * 2,
                                (sbyte)(HiByte(user.WAbil.SC) - LoByte(user.WAbil.SC)) * 2 + 1);

                            if (target.WAbil.HP < target.WAbil.MaxHP)
                            {
                                target.SendDelayMsg(user, RM_MAGHEALING, 0, pwr, 0, 0, "", 800);
                                train = true;
                            }
                            if (user.BoAbilSeeHealGauge)
                                user.SendMsg(target, RM_INSTANCEHEALGUAGE, 0, 0, 0, 0, "");
                        }
                    }
                    break;

                case 29:   // 群体治愈
                    pwr = user.GetAttackPower(
                        GetPower(MPow(pum)) + LoByte(user.WAbil.SC) * 2,
                        (sbyte)(HiByte(user.WAbil.SC) - LoByte(user.WAbil.SC)) * 2 + 1);
                    if (MagBigHealing(user, pwr, xx, yy))
                        train = true;
                    break;

                case 6:    // 施毒术
                    {
                        nofire = true;
                        int bhasItem = 0;
                        TStdItem? pstd = null;

                        if (user.IsProperTarget(target))
                        {
                            if (user.UseItems[U_BUJUK].Value.Index > 0)
                            {
                                pstd = Globals.GetStdItem?.Invoke(user.UseItems[U_BUJUK].Value.Index);
                                if (pstd != null && pstd.Value.StdMode == 25 && pstd.Value.Shape <= 2)
                                {
                                    if (user.UseItems[U_BUJUK].Value.Dura >= 100)
                                    {
                                        user.UseItems[U_BUJUK].Value.Dura -= 100;
                                        user.SendMsg(user, RM_DURACHANGE, (ushort)U_BUJUK,
                                                     user.UseItems[U_BUJUK].Value.Dura,
                                                     user.UseItems[U_BUJUK].Value.DuraMax, 0, "");
                                        bhasItem = 1;
                                    }
                                }
                            }
                            if (user.UseItems[U_ARMRINGL].Value.Index > 0 && bhasItem == 0)
                            {
                                pstd = Globals.GetStdItem?.Invoke(user.UseItems[U_ARMRINGL].Value.Index);
                                if (pstd != null && pstd.Value.StdMode == 25 && pstd.Value.Shape <= 2)
                                {
                                    if (user.UseItems[U_ARMRINGL].Value.Dura >= 100)
                                    {
                                        user.UseItems[U_ARMRINGL].Value.Dura -= 100;
                                        user.SendMsg(user, RM_DURACHANGE, (ushort)U_ARMRINGL,
                                                     user.UseItems[U_ARMRINGL].Value.Dura,
                                                     user.UseItems[U_ARMRINGL].Value.DuraMax, 0, "");
                                        bhasItem = 2;
                                    }
                                }
                            }

                            if (pstd != null && bhasItem > 0)
                            {
                                if (6 >= Random(7 + target.AntiPoison))
                                {
                                    switch (pstd.Value.Shape)
                                    {
                                        case 1:   // 绿毒：持续掉血
                                            pwr = GetPower13(30) + 2 * GetRPow(user.WAbil.SC);
                                            target.SendDelayMsg(user, RM_MAKEPOISON, (ushort)POISON_DECHEALTH,
                                                                pwr, user.ObjectId, pum.Level, "", 1000);
                                            break;
                                        case 2:   // 红毒：降防
                                            pwr = GetPower13(40) + 2 * GetRPow(user.WAbil.SC);
                                            target.SendDelayMsg(user, RM_MAKEPOISON, (ushort)POISON_DAMAGEARMOR,
                                                                pwr, user.ObjectId, pum.Level, "", 1000);
                                            break;
                                    }

                                    if (target.RaceServer == RC_USERHUMAN || target.RaceServer >= RC_ANIMAL)
                                        train = true;
                                }
                                user.SelectTarget(target);
                                nofire = false;
                            }

                            // 毒药耗尽处理
                            if (bhasItem == 1 && user.UseItems[U_BUJUK].Value.Dura < 100)
                            {
                                user.UseItems[U_BUJUK].Value.Dura = 0;
                                if (user.RaceServer == RC_USERHUMAN)
                                    ((TUserHuman)user).SendDelItem(user.UseItems[U_BUJUK].Value);
                                user.UseItems[U_BUJUK].Value.Index = 0;
                            }
                            if (user.UseItems[U_ARMRINGL].Value.Index > 0 && bhasItem == 2)
                            {
                                TStdItem? ps2 = Globals.GetStdItem?.Invoke(user.UseItems[U_ARMRINGL].Value.Index);
                                if (ps2 != null && ps2.Value.StdMode == 25 &&
                                    user.UseItems[U_ARMRINGL].Value.Dura < 100)
                                {
                                    user.UseItems[U_ARMRINGL].Value.Dura = 0;
                                    if (user.RaceServer == RC_USERHUMAN)
                                        ((TUserHuman)user).SendDelItem(user.UseItems[U_ARMRINGL].Value);
                                    user.UseItems[U_ARMRINGL].Value.Index = 0;
                                }
                            }
                        }
                    }
                    break;

                case 28:   // 开血量条
                    if (target != null && !target.BoOpenHealth)
                    {
                        if (Random(6) <= 3 + pum.Level)
                        {
                            target.OpenHealthStart = GetTickCount();
                            target.OpenHealthTime = (uint)(GetPower13(30 + GetRPow(user.WAbil.SC) * 2) * 1000);
                            target.SendDelayMsg(target, RM_DOOPENHEALTH, 0, 0, 0, 0, "", 1500);
                            train = true;
                        }
                    }
                    break;

                // 13-19 / 36 组：共用「消耗护身符」链路
                case 36:
                case 13:
                case 14:
                case 15:
                case 16:
                case 17:
                case 18:
                case 19:
                    {
                        nofire = true;
                        int bhasItem = CanUseBujuk(user, 1);
                        if (bhasItem > 0)
                        {
                            if (bhasItem == 1)
                            {
                                if (user.UseItems[U_BUJUK].Value.Dura >= 100)
                                    user.UseItems[U_BUJUK].Value.Dura -= 100;
                                else user.UseItems[U_BUJUK].Value.Dura = 0;
                                user.SendMsg(user, RM_DURACHANGE, (ushort)U_BUJUK,
                                             user.UseItems[U_BUJUK].Value.Dura,
                                             user.UseItems[U_BUJUK].Value.DuraMax, 0, "");
                            }
                            if (bhasItem == 2)
                            {
                                if (user.UseItems[U_ARMRINGL].Value.Dura >= 100)
                                    user.UseItems[U_ARMRINGL].Value.Dura -= 100;
                                else user.UseItems[U_ARMRINGL].Value.Dura = 0;
                                user.SendMsg(user, RM_DURACHANGE, (ushort)U_ARMRINGL,
                                             user.UseItems[U_ARMRINGL].Value.Dura,
                                             user.UseItems[U_ARMRINGL].Value.DuraMax, 0, "");
                            }

                            switch (pum.MagicId)
                            {
                                case 13:
                                    if (user.MagCanHitTarget(user.CX, user.CY, target))
                                    {
                                        if (user.IsProperTarget(target))
                                        {
                                            if (target.AntiMagic <= Random(10) &&
                                                Math.Abs(target.CX - xx) <= 1 && Math.Abs(target.CY - yy) <= 1)
                                            {
                                                pwr = user.GetAttackPower(
                                                    GetPower(MPow(pum)) + LoByte(user.WAbil.SC),
                                                    (sbyte)(HiByte(user.WAbil.SC) - LoByte(user.WAbil.SC)) + 1);
                                                user.SendDelayMsg(user, RM_DELAYMAGIC, (ushort)pwr,
                                                                  MakeLong(xx, yy), 2, TCreature.ObjIdOf(target), "", 1200);
                                                if (target.RaceServer >= RC_ANIMAL) train = true;
                                            }
                                        }
                                    }
                                    else target = null;
                                    break;

                                case 14:
                                    pwr = user.GetAttackPower(
                                        GetPower13(60) + 5 * LoByte(user.WAbil.SC),
                                        5 * ((sbyte)(HiByte(user.WAbil.SC) - LoByte(user.WAbil.SC)) + 1));
                                    if (user.MagMakeDefenceArea(xx, yy, 3, pwr, true) > 0)
                                        train = true;
                                    break;

                                case 36:
                                    pwr = user.GetAttackPower(
                                        GetPower13(60) + 5 * LoByte(user.WAbil.SC),
                                        5 * ((sbyte)(HiByte(user.WAbil.SC) - LoByte(user.WAbil.SC)) + 1));
                                    if (user.MagDcUp(pwr, true))
                                        train = true;
                                    break;

                                case 15:
                                    pwr = user.GetAttackPower(
                                        GetPower13(60) + 5 * LoByte(user.WAbil.SC),
                                        5 * ((sbyte)(HiByte(user.WAbil.SC) - LoByte(user.WAbil.SC)) + 1));
                                    if (user.MagMakeDefenceArea(xx, yy, 3, pwr, false) > 0)
                                        train = true;
                                    break;

                                case 16:
                                    if (MagMakeHolyCurtain(user,
                                            GetPower13(40) + 3 * GetRPow(user.WAbil.SC), xx, yy) > 0)
                                        train = true;
                                    break;

                                case 17:
                                    if (!((TUserHuman)user).IsReservedMakingSlave)
                                    {
                                        if (user.MakeSlave(Globals.__WhiteSkeleton, pum.Level, 1, 10 * 24 * 60 * 60) != null)
                                            train = true;
                                    }
                                    break;

                                case 18:
                                    if (MagMakePrivateTransparent(user,
                                            GetPower13(30) + 3 * GetRPow(user.WAbil.SC)))
                                        train = true;
                                    break;

                                case 19:
                                    if (MagMakeGroupTransparent(user, xx, yy,
                                            GetPower13(30) + 3 * GetRPow(user.WAbil.SC)))
                                        train = true;
                                    break;
                            }

                            nofire = false;
                            UseBujuk(user, bhasItem);
                        }
                    }
                    break;

                case 30:   // 召唤神兽（消耗 5 点护身符耐久 = 500）
                    {
                        nofire = true;
                        int bhasItem = CanUseBujuk(user, 5);
                        if (bhasItem > 0)
                        {
                            if (bhasItem == 1)
                            {
                                if (user.UseItems[U_BUJUK].Value.Dura >= 500)
                                    user.UseItems[U_BUJUK].Value.Dura -= 500;
                                else user.UseItems[U_BUJUK].Value.Dura = 0;
                                user.SendMsg(user, RM_DURACHANGE, (ushort)U_BUJUK,
                                             user.UseItems[U_BUJUK].Value.Dura,
                                             user.UseItems[U_BUJUK].Value.DuraMax, 0, "");
                            }
                            if (bhasItem == 2)
                            {
                                if (user.UseItems[U_ARMRINGL].Value.Dura >= 500)
                                    user.UseItems[U_ARMRINGL].Value.Dura -= 500;
                                else user.UseItems[U_ARMRINGL].Value.Dura = 0;
                                user.SendMsg(user, RM_DURACHANGE, (ushort)U_ARMRINGL,
                                             user.UseItems[U_ARMRINGL].Value.Dura,
                                             user.UseItems[U_ARMRINGL].Value.DuraMax, 0, "");
                            }

                            if (!((TUserHuman)user).IsReservedMakingSlave)
                            {
                                if (user.MakeSlave(Globals.__ShinSu, pum.Level, 1, 10 * 24 * 60 * 60) != null)
                                    train = true;
                            }
                            nofire = false;
                        }
                    }
                    break;

                default:
                    // 【事实】原文 case 没有 else 分支：未列出的 MagicId 直接落到
                    // 后置逻辑（nofire=false/needfire=true）→ 广播 RM_MAGICFIRE 并返回 TRUE。
                    break;
            }

            if (!nofire)
            {
                if (needfire)
                    user.SendRefMsg(RM_MAGICFIRE, 0,
                                    MakeWord((byte)pum.pDef.Value.EffectType, (byte)pum.pDef.Value.Effect),
                                    MakeLong(xx, yy), TCreature.ObjIdOf(target), "");

                // 技能经验
                if (pum.Level < 3 && train)
                {
                    if (user.Abil.Level >= pum.pDef.Value.NeedLevelAt(pum.Level))
                    {
                        user.TrainSkill(pum, 1 + Random(3));
                        if (!user.CheckMagicLevelup(pum))
                            user.SendDelayMsg(user, RM_MAGIC_LVEXP, 0, pum.pDef.Value.MagicId,
                                              pum.Level, pum.CurTrain, "", 1000);
                    }
                }
                Result = true;
            }
            return Result;
        }
    }
}
