using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// Magic.pas 的 TMagicManager。
    ///
    /// 本文件：IsSwordSkill / MPow / MagPushArround / MagLightingShock / MagTurnUndead /
    ///         MagLightingSpaceMove / MagBigHealing / MagBigExplosion / MagElecBlizzard /
    ///         MagMakePrivateTransparent / MagMakeGroupTransparent /
    ///         MagMakeHolyCurtain / MagMakeFireCross（事件类见 Envir/Event.cs）。
    /// SpellNow 的 90 余个法术在 Magic/MagicManager.SpellNow.cs。
    /// </summary>
    public partial class TMagicManager
    {
        // ------------------------------------------------------------------
        // IsSwordSkill（46）
        // ------------------------------------------------------------------
        public bool IsSwordSkill(int mid)
        {
            switch (mid)
            {
                case 3: case 4: case 7: case 12: case 25: case 26: case 27: case 34:
                    return true;
                default:
                    return false;
            }
        }

        // ------------------------------------------------------------------
        // MPow（55）
        // ------------------------------------------------------------------
        public int MPow(TUserMagic pum)
        {
            var d = pum.pDef.Value;
            return d.MinPower + Random(d.MaxPower - d.MinPower);
        }

        // ------------------------------------------------------------------
        // MagPushArround（61）：把周围一圈目标推开
        // ------------------------------------------------------------------
        public int MagPushArround(TCreature user, int pushlevel)
        {
            int Result = 0;

            for (int i = 0; i < user.VisibleActors.Count; i++)
            {
                var cret = (TCreature)((TVisibleActor)user.VisibleActors[i]).cret;
                if (cret == null) continue;

                if (Math.Abs(user.CX - cret.CX) <= 1 && Math.Abs(user.CY - cret.CY) <= 1)
                {
                    if (!cret.Death && !ReferenceEquals(cret, user))
                    {
                        if (user.Abil.Level > cret.Abil.Level && !cret.StickMode)
                        {
                            int levelgap = user.Abil.Level - cret.Abil.Level;
                            if (Random(20) < 6 + pushlevel * 3 + levelgap)
                            {
                                if (user.IsProperTarget(cret))
                                {
                                    int push = 1 + Math.Max(0, pushlevel - 1) + Random(2);
                                    int ndir = Globals.GetNextDirection(user.CX, user.CY, cret.CX, cret.CY);
                                    cret.CharPushed(ndir, push);
                                    Result++;
                                }
                            }
                        }
                    }
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // MagLightingShock（87）：诱惑之光（定身 / 招降 / 致死）
        // ------------------------------------------------------------------
        public bool MagLightingShock(TCreature user, TCreature target, int x, int y, int shocklevel)
        {
            if (target.RaceServer != RC_USERHUMAN && Random(4 - shocklevel) == 0)
            {
                target.TargetCret = null;

                // 自己的宝宝：定住
                if (ReferenceEquals(target.Master, user))
                {
                    target.MakeHolySeize((10 + shocklevel * 5) * 1000);
                    return true;
                }

                if (Random(2) == 0)
                {
                    if (target.Abil.Level <= user.Abil.Level + 2)
                    {
                        if (Random(3) == 0)
                        {
                            if ((10 + target.Abil.Level) < Random(20 + user.Abil.Level + shocklevel * 5))
                            {
                                if (!target.NoMaster &&
                                    target.LifeAttrib == LA_CREATURE &&
                                    target.Abil.Level < MAXLEVEL - 1 &&
                                    user.SlaveList.Count < (2 + shocklevel))
                                {
                                    int ran = target.WAbil.MaxHP / 100;
                                    if (ran <= 2) ran = 2;
                                    else ran = ran + ran;

                                    if (!ReferenceEquals(target.Master, user) && Random(ran) == 0)
                                    {
                                        target.BreakCrazyMode();
                                        if (target.Master != null)
                                            target.WAbil.HP = unchecked((ushort)(target.WAbil.HP / 10));

                                        target.Master = user;
                                        target.MasterRoyaltyTime = GetTickCount() +
                                            (uint)(20 + shocklevel * 20 + Random(user.Abil.Level * 2)) * 60 * 1000;
                                        target.SlaveMakeLevel = unchecked((byte)shocklevel);
                                        if (target.SlaveLifeTime == 0) target.SlaveLifeTime = GetTickCount();

                                        target.BreakHolySeize();
                                        if (target.NextWalkTime > 1500 - shocklevel * 200)
                                            target.NextWalkTime = 1500 - shocklevel * 200;
                                        if (target.NextHitTime > 2000 - shocklevel * 200)
                                            target.NextHitTime = 2000 - shocklevel * 200;

                                        target.UserNameChanged();
                                        user.SlaveList.Add(target);
                                    }
                                    else
                                    {
                                        if (Random(20) == 0)
                                            target.WAbil.HP = 0;      // 直接死
                                    }
                                }
                                else
                                {
                                    if (target.LifeAttrib == LA_UNDEAD && Random(2) == 0)
                                        target.WAbil.HP = 0;
                                }
                            }
                            else
                            {
                                if (target.LifeAttrib != LA_UNDEAD && Random(2) == 0)
                                    target.MakeCrazyMode(10 + Random(20));
                            }
                        }
                        else
                        {
                            if (target.LifeAttrib != LA_UNDEAD)
                                target.MakeCrazyMode(10 + Random(20));
                        }
                    }
                }
                else
                {
                    target.MakeHolySeize((10 + shocklevel * 5) * 1000);
                }
                return true;
            }

            if (Random(2) == 0)
                return true;
            return false;
        }

        // ------------------------------------------------------------------
        // MagTurnUndead（164）：圣言术
        // ------------------------------------------------------------------
        public bool MagTurnUndead(TCreature user, TCreature target, int x, int y, int mlevel)
        {
            if (!target.NeverDie && target.LifeAttrib == LA_UNDEAD)
            {
                ((TAnimal)target).Struck(user);

                if (target.TargetCret == null)
                {
                    var an = (TAnimal)target;
                    an.BoRunAwayMode = true;
                    an.RunAwayStart = GetTickCount();
                    an.RunAwayTime = 10 * 1000;
                }

                user.SelectTarget(target);

                if (target.Abil.Level < (user.Abil.Level - 1 + Random(4)) &&
                    target.Abil.Level < MAXLEVEL - 1)
                {
                    int lvgap = user.Abil.Level - target.Abil.Level;
                    if (Random(100) < (15 + mlevel * 7 + lvgap))
                    {
                        target.SetLastHiter(user);
                        target.WAbil.HP = 0;
                        return true;
                    }
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // MagLightingSpaceMove（193）：瞬息移动
        // ------------------------------------------------------------------
        public bool MagLightingSpaceMove(TCreature user, int slevel)
        {
            if (user.BoTaiwanEventUser) return false;

            if (Random(11) < 4 + slevel * 2)
            {
                user.SendRefMsg(RM_SPACEMOVE_HIDE2, 0, 0, 0, 0, "");

                if (user is TUserHuman hum)
                {
                    var oldenvir = user.PEnvir;
                    hum.RandomSpaceMove(user.HomeMap.Value, 1);

                    if (!ReferenceEquals(oldenvir, user.PEnvir))
                    {
                        if (user.RaceServer == RC_USERHUMAN)
                            hum.BoTimeRecall = false;
                    }
                }
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // MagBigHealing（317）：群体治愈
        // ------------------------------------------------------------------
        public bool MagBigHealing(TCreature user, int pwr, int x, int y)
        {
            bool Result = false;
            var rlist = new TList();

            user.GetMapCreatures(user.PEnvir, x, y, 1, rlist);
            for (int i = 0; i < rlist.Count; i++)
            {
                var cret = (TCreature)rlist[i];
                if (user.IsProperFriend(cret))
                {
                    if (cret.WAbil.HP < cret.WAbil.MaxHP)
                    {
                        cret.SendDelayMsg(user, RM_MAGHEALING, 0, pwr, 0, 0, "", 800);
                        Result = true;
                    }
                    if (user.BoAbilSeeHealGauge)
                        user.SendMsg(cret, RM_INSTANCEHEALGUAGE, 0, 0, 0, 0, "");
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // MagBigExplosion（341）：地狱雷光
        // ------------------------------------------------------------------
        public bool MagBigExplosion(TCreature user, int pwr, int x, int y, int wide)
        {
            bool Result = false;
            var rlist = new TList();

            user.GetMapCreatures(user.PEnvir, x, y, wide, rlist);
            for (int i = 0; i < rlist.Count; i++)
            {
                var cret = (TCreature)rlist[i];
                if (user.IsProperTarget(cret))
                {
                    user.SelectTarget(cret);
                    cret.SendMsg(user, RM_MAGSTRUCK, 0, pwr, 0, 0, "");
                    Result = true;
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // MagElecBlizzard（361）：冰咆哮
        // ------------------------------------------------------------------
        public bool MagElecBlizzard(TCreature user, int pwr)
        {
            bool Result = false;
            var rlist = new TList();

            user.GetMapCreatures(user.PEnvir, user.CX, user.CY, 2, rlist);
            for (int i = 0; i < rlist.Count; i++)
            {
                var cret = (TCreature)rlist[i];
                int acpwr = cret.LifeAttrib != LA_UNDEAD ? pwr / 10 : pwr;

                if (user.IsProperTarget(cret))
                {
                    cret.SendMsg(user, RM_MAGSTRUCK, 0, acpwr, 0, 0, "");
                    Result = true;
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // MagMakePrivateTransparent（387）
        // ------------------------------------------------------------------
        public bool MagMakePrivateTransparent(TCreature user, int htime)
        {
            if (user.StatusArr[STATE_TRANSPARENT] > 0) return false;

            var rlist = new TList();
            user.GetMapCreatures(user.PEnvir, user.CX, user.CY, 9, rlist);
            for (int i = 0; i < rlist.Count; i++)
            {
                var cret = (TCreature)rlist[i];
                if (cret.RaceServer >= RC_ANIMAL)
                {
                    if (ReferenceEquals(cret.TargetCret, user))
                    {
                        if (Math.Abs(cret.CX - user.CX) > 1 || Math.Abs(cret.CY - user.CY) > 1 || Random(2) == 0)
                            cret.TargetCret = null;
                    }
                }
            }

            user.StatusArr[STATE_TRANSPARENT] = unchecked((ushort)htime);
            user.CharStatus = user.GetCharStatus();
            user.CharStatusChanged();
            user.BoHumHideMode = true;
            user.BoFixedHideMode = true;
            return true;
        }

        // ------------------------------------------------------------------
        // MagMakeGroupTransparent（418）
        // ------------------------------------------------------------------
        public bool MagMakeGroupTransparent(TCreature user, int x, int y, int htime)
        {
            bool Result = false;
            var rlist = new TList();

            user.GetMapCreatures(user.PEnvir, x, y, 1, rlist);
            for (int i = 0; i < rlist.Count; i++)
            {
                var cret = (TCreature)rlist[i];
                if (user.IsProperFriend(cret))
                {
                    if (cret.StatusArr[STATE_TRANSPARENT] == 0)
                    {
                        cret.SendDelayMsg(cret, RM_TRANSPARENT, 0, htime, 0, 0, "", 800);
                        Result = true;
                    }
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // MagMakeHolyCurtain（219）：神圣战甲术
        // ------------------------------------------------------------------
        public int MagMakeHolyCurtain(TCreature user, int htime, int x, int y)
        {
            int Result = 0;
            if (user.PEnvir.CanWalk(x, y, true))
            {
                var rlist = new TList();
                THolySeizeInfo phs = null;

                user.GetMapCreatures(user.PEnvir, x, y, 1, rlist);
                for (int i = 0; i < rlist.Count; i++)
                {
                    var cret = (TCreature)rlist[i];
                    if (cret.RaceServer >= RC_ANIMAL &&
                        cret.Abil.Level < user.Abil.Level - 1 + Random(4) &&
                        cret.Abil.Level < MAXLEVEL - 1 &&
                        cret.Master == null)
                    {
                        cret.MakeHolySeize(htime * 1000);
                        if (phs == null)
                        {
                            phs = new THolySeizeInfo();
                            phs.seizelist = new TList();
                            phs.OpenTime = GetTickCount();
                            phs.SeizeTime = unchecked((uint)(htime * 1000));
                        }
                        phs.seizelist.Add(cret);
                        Result++;
                    }
                    else
                    {
                        // 【事实】只要有一个不满足就清 0 并终止，之前定住的不回滚
                        Result = 0;
                        break;
                    }
                }

                if (Result > 0 && phs != null)
                {
                    // 8 个围栏格子（菱形）
                    int[] ex = { x - 1, x + 1, x - 2, x + 2, x - 2, x + 2, x - 1, x + 1 };
                    int[] ey = { y - 2, y - 2, y - 1, y - 1, y + 1, y + 1, y + 2, y + 2 };
                    for (int i = 0; i < 8; i++)
                    {
                        var ev = new THolyCurtainEvent(user.PEnvir, ex[i], ey[i], ET_HOLYCURTAIN, htime * 1000);
                        Globals.EventMan.AddEvent(ev);
                        phs.earr[i] = ev;
                    }

                    Globals.HolySeizeList.Add(phs);
                }
                // 【事实】Result = 0 时原代码只释放 phs，已经 MakeHolySeize 的目标保持定身
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // MagMakeFireCross（286）：火墙（5 格十字）
        // ------------------------------------------------------------------
        public int MagMakeFireCross(TCreature user, int dam, int htime, int x, int y)
        {
            if (user.PEnvir.GetEvent(x, y - 1) == null)
                Globals.EventMan.AddEvent(new TFireBurnEvent(user, x, y - 1, ET_FIRE, htime * 1000, dam));
            if (user.PEnvir.GetEvent(x - 1, y) == null)
                Globals.EventMan.AddEvent(new TFireBurnEvent(user, x - 1, y, ET_FIRE, htime * 1000, dam));
            if (user.PEnvir.GetEvent(x, y) == null)
                Globals.EventMan.AddEvent(new TFireBurnEvent(user, x, y, ET_FIRE, htime * 1000, dam));
            if (user.PEnvir.GetEvent(x + 1, y) == null)
                Globals.EventMan.AddEvent(new TFireBurnEvent(user, x + 1, y, ET_FIRE, htime * 1000, dam));
            if (user.PEnvir.GetEvent(x, y + 1) == null)
                Globals.EventMan.AddEvent(new TFireBurnEvent(user, x, y + 1, ET_FIRE, htime * 1000, dam));

            return 1;
        }
    }

    public partial class TCreature
    {
        // ------------------------------------------------------------------
        // MakeHolySeize（3382）
        // ------------------------------------------------------------------
        public void MakeHolySeize(int htime)
        {
            BoHolySeize = true;
            HolySeizeStart = GetTickCount();
            HolySeizeTime = unchecked((uint)htime);
            ChangeNameColor();
        }
    }
}
