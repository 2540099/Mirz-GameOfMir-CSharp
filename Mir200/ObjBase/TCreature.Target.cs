using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 敌我判定（ObjBase.pas 3822, 6022, 7921-8172）。
    ///
    /// 【事实】行会与攻城判断（Guild.pas / Castle.pas，已移植于 ObjGuild/）经 Globals 钩子转发：
    ///   Globals.IsCastleWarArea / GetGuildRelation / IsGuildMember / IsAllyGuild
    /// 钩子默认实现与原文一致：无行会、无攻城时不会误判为敌人。
    /// </summary>
    public partial class TCreature
    {
        // ------------------------------------------------------------------
        // InSafeZone（3822）
        // ------------------------------------------------------------------
        public bool InSafeZone()
        {
            bool Result = PEnvir.LawFull;
            if (!Result)
            {
                Result = PEnvir.MapName == BADMANHOMEMAP &&
                         Math.Abs(CX - BADMANSTARTX) <= 10 && Math.Abs(CY - BADMANSTARTY) <= 10;

                if (!Result)
                {
                    for (int i = 0; i < Globals.StartPoints.Count; i++)
                    {
                        string map = Globals.StartPoints[i];
                        int packed = Globals.StartPoints.Objects[i] is int v ? v : 0;
                        int sx = LoWord(packed);
                        int sy = HiWord(packed);
                        if (map == PEnvir.MapName && Math.Abs(CX - sx) <= 10 && Math.Abs(CY - sy) <= 10)
                        {
                            Result = true;
                            break;
                        }
                    }
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // IsGroupMember（6022）
        // ------------------------------------------------------------------
        public bool IsGroupMember(TCreature cret)
        {
            if (GroupOwner != null)
            {
                for (int i = 0; i < GroupOwner.GroupMembers.Count; i++)
                    if (GroupOwner.GroupMembers.Objects[i] == cret)
                        return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // CheckAttackRule2（7921）
        // ------------------------------------------------------------------
        public bool CheckAttackRule2(TCreature target)
        {
            bool Result = true;
            if (target == null) return Result;

            if (InSafeZone() || target.InSafeZone())
                Result = false;

            if (!target.BoInFreePKArea)
            {
                if (PKLevel() >= 2 && Abil.Level > 10)
                {
                    if (target.Abil.Level <= 10 && target.PKLevel() < 2)
                        Result = false;
                }
                if (Abil.Level <= 10 && PKLevel() < 2)
                {
                    if (target.PKLevel() >= 2 && target.Abil.Level > 10)
                        Result = false;
                }
            }

            // 刚换图 3 秒内不能攻击
            if (GetTickCount() - MapMoveTime < 3000 || GetTickCount() - target.MapMoveTime < 3000)
                Result = false;

            return Result;
        }

        // ------------------------------------------------------------------
        // _IsProperTarget（7948）
        // ------------------------------------------------------------------
        public virtual bool _IsProperTarget(TCreature target)
        {
            bool GetNonPKServerRule(bool rslt)
            {
                bool r = rslt;
                if (target.RaceServer == RC_USERHUMAN)
                {
                    if (!PEnvir.FightZone && !PEnvir.Fight3Zone && target.RaceServer == RC_USERHUMAN)
                        r = false;

                    if (Globals.IsCastleUnderAttack(this))
                    {
                        if (BoInFreePKArea || Globals.IsCastleWarArea(this, PEnvir))
                            r = true;
                    }

                    if (MyGuild != null && target.MyGuild != null)
                    {
                        if (Globals.GetGuildRelation(this, target) == 2)   // 敌对
                            r = true;
                    }
                }
                return r;
            }

            bool Result = false;
            if (target == null) return false;
            if (ReferenceEquals(target, this)) return false;

            if (RaceServer >= RC_ANIMAL)
            {
                if (Master != null)
                {
                    if (ReferenceEquals(Master.LastHiter, target) ||
                        ReferenceEquals(Master.ExpHiter, target) ||
                        ReferenceEquals(Master.TargetCret, target))
                        Result = true;

                    if (target.TargetCret != null)
                    {
                        if (ReferenceEquals(target.TargetCret, Master) ||
                            (ReferenceEquals(target.TargetCret.Master, Master) && target.RaceServer != 0))
                            Result = true;
                    }

                    if (ReferenceEquals(target.TargetCret, this) && target.RaceServer >= RC_ANIMAL)
                        Result = true;

                    if (target.Master != null)
                    {
                        if (ReferenceEquals(target.Master, Master.LastHiter) ||
                            ReferenceEquals(target.Master, Master.TargetCret))
                            Result = true;
                    }

                    if (ReferenceEquals(target.Master, Master)) Result = false;
                    if (target.BoHolySeize) Result = false;
                    if (Master.BoSlaveRelax) Result = false;

                    if (target.RaceServer == RC_USERHUMAN)
                    {
                        if (target.InSafeZone())
                            Result = false;
                    }

                    BreakCrazyMode();
                }
                else
                {
                    if (target.RaceServer == RC_USERHUMAN)
                        Result = true;

                    if (RaceServer > RC_PEACENPC && RaceServer < RC_ANIMAL)
                        Result = true;

                    if (target.Master != null)
                        Result = true;
                }

                if (BoCrazyMode)
                    Result = true;
            }
            else
            {
                if (RaceServer == RC_USERHUMAN)
                {
                    switch (HumAttackMode)
                    {
                        case HAM_ALL:
                            if (!(target.RaceServer >= RC_NPC && target.RaceServer <= RC_PEACENPC))
                                Result = true;
                            if (BoNonPKServer)
                                Result = GetNonPKServerRule(Result);
                            break;

                        case HAM_PEACE:
                            if (target.RaceServer >= RC_ANIMAL)
                                Result = true;
                            break;

                        case HAM_GROUP:
                            if (!(target.RaceServer >= RC_NPC && target.RaceServer <= RC_PEACENPC))
                                Result = true;
                            if (target.RaceServer == RC_USERHUMAN)
                                if (IsGroupMember(target))
                                    Result = false;
                            if (BoNonPKServer)
                                Result = GetNonPKServerRule(Result);
                            break;

                        case HAM_GUILD:
                            if (!(target.RaceServer >= RC_NPC && target.RaceServer <= RC_PEACENPC))
                                Result = true;
                            if (target.RaceServer == RC_USERHUMAN && MyGuild != null)
                            {
                                if (Globals.IsGuildMember(this, target.UserName.Value))
                                    Result = false;
                                if (BoGuildWarArea && target.MyGuild != null)
                                {
                                    if (Globals.IsAllyGuild(this, target))
                                        Result = false;
                                }
                            }
                            if (BoNonPKServer)
                                Result = GetNonPKServerRule(Result);
                            break;

                        case HAM_PKATTACK:
                            if (!(target.RaceServer >= RC_NPC && target.RaceServer <= RC_PEACENPC))
                                Result = true;
                            if (target.RaceServer == RC_USERHUMAN)
                            {
                                if (PKLevel() >= 2)
                                    Result = target.PKLevel() < 2;
                                else
                                    Result = target.PKLevel() >= 2;
                            }
                            if (BoNonPKServer)
                                Result = GetNonPKServerRule(Result);
                            break;
                    }
                }
                else
                {
                    Result = true;
                }
            }

            if (target.BoSysopMode || target.BoStoneMode)
                Result = false;

            return Result;
        }

        // ------------------------------------------------------------------
        // IsProperTarget（8071）
        // ------------------------------------------------------------------
        public virtual bool IsProperTarget(TCreature target)
        {
            bool Result = _IsProperTarget(target);

            if (Result)
            {
                if (RaceServer == RC_USERHUMAN && target.RaceServer == RC_USERHUMAN)
                {
                    Result = CheckAttackRule2(target);
                    if (target.BoTaiwanEventUser)
                        Result = true;
                }
            }

            if (target != null && RaceServer == RC_USERHUMAN)
            {
                if (target.Master != null && target.RaceServer != RC_USERHUMAN)
                {
                    if (ReferenceEquals(target.Master, this))
                    {
                        if (HumAttackMode != HAM_ALL)
                            Result = false;
                    }
                    else
                    {
                        Result = _IsProperTarget(target.Master);
                        if (InSafeZone() || target.InSafeZone())
                            Result = false;
                    }
                }
            }

            return Result;
        }

        // ------------------------------------------------------------------
        // IsProperFriend（8099）
        // ------------------------------------------------------------------
        public virtual bool IsProperFriend(TCreature target)
        {
            bool IsFriend(TCreature cret)
            {
                bool r = false;
                if (cret.RaceServer == RC_USERHUMAN)
                {
                    switch (HumAttackMode)
                    {
                        case HAM_ALL:
                        case HAM_PEACE:
                            r = true;
                            break;

                        case HAM_GROUP:
                            if (ReferenceEquals(cret, this)) r = true;
                            if (IsGroupMember(cret)) r = true;
                            break;

                        case HAM_GUILD:
                            if (ReferenceEquals(cret, this)) r = true;
                            if (MyGuild != null)
                            {
                                if (Globals.IsGuildMember(this, cret.UserName.Value)) r = true;
                                if (BoGuildWarArea && cret.MyGuild != null)
                                {
                                    if (Globals.IsAllyGuild(this, cret)) r = true;
                                }
                            }
                            break;

                        case HAM_PKATTACK:
                            if (ReferenceEquals(cret, this)) r = true;
                            if (PKLevel() >= 2)
                            {
                                if (cret.PKLevel() >= 2) r = true;
                            }
                            else
                            {
                                if (cret.PKLevel() < 2) r = true;
                            }
                            break;
                    }
                }
                return r;
            }

            bool Result = false;
            if (target == null) return false;

            if (RaceServer >= RC_ANIMAL)
            {
                if (target.RaceServer >= RC_ANIMAL) Result = true;
                if (target.Master != null) Result = false;
            }
            else
            {
                if (RaceServer == RC_USERHUMAN)
                {
                    Result = IsFriend(target);
                    if (target.RaceServer >= RC_ANIMAL)
                    {
                        if (ReferenceEquals(target.Master, this)) Result = true;
                        else if (target.Master != null) Result = IsFriend(target.Master);
                    }
                }
                else
                {
                    Result = true;
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // SelectTarget / LoseTarget（8163 / 8169）
        // ------------------------------------------------------------------
        public virtual void SelectTarget(TCreature target)
        {
            TargetCret = target;
            TargetFocusTime = GetTickCount();
        }

        public virtual void LoseTarget()
        {
            TargetCret = null;
        }
    }
}
