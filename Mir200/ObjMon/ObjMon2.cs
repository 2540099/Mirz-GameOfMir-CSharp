using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>ObjMon2.pas 15：TDoorState。</summary>
    public enum TDoorState { dsOpen, dsClose, dsBroken }

    /// <summary>
    /// ObjMon2.pas 161-280：钻地类（TStickMonster）。
    /// 平时隐藏，探测到范围内目标后钻出攻击；目标离开 DigdownRange 后钻回。
    /// </summary>
    public class TStickMonster : TAnimal
    {
        protected bool RunDone;
        protected int DigupRange;
        protected int DigdownRange;

        public TStickMonster()
        {
            RunDone = false;
            ViewRange = 7;
            RunNextTick = 250;
            SearchRate = 2500 + (uint)Random(1500);
            SearchTime = GetTickCount();
            RaceServer = (byte)RC_KILLINGHERB;
            DigupRange = 4;
            DigdownRange = 4;
            HideMode = true;
            StickMode = true;
            BoAnimal = true;
        }

        protected virtual bool AttackTarget()
        {
            bool Result = false;
            if (TargetCret != null)
            {
                if (TargetInAttackRange(TargetCret, out byte targdir))
                {
                    if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                    {
                        HitTime = (int)Globals.GetCurrentTime();
                        TargetFocusTime = GetTickCount();
                        Attack(TargetCret, targdir);
                    }
                    Result = true;
                }
                else
                {
                    if (TargetCret.MapName.Value == MapName.Value)
                        SetTargetXY(TargetCret.CX, TargetCret.CY);
                    else
                        LoseTarget();
                }
            }
            return Result;
        }

        protected virtual void ComeOut()
        {
            HideMode = false;
            SendRefMsg(RM_DIGUP, Dir, CX, CY, 0, "");
        }

        protected virtual void ComeDown()
        {
            SendRefMsg(RM_DIGDOWN, Dir, CX, CY, 0, "");
            try { VisibleActors.Clear(); }
            catch { Globals.MainOutMessage("[Exception] TStickMonster VisbleActors Dispose(..)"); }
            HideMode = true;
        }

        protected virtual void CheckComeOut()
        {
            for (int i = 0; i < VisibleActors.Count; i++)
            {
                var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                if (cret != null && !cret.Death && IsProperTarget(cret) && (!cret.BoHumHideMode || BoViewFixedHide))
                {
                    if (Math.Abs(CX - cret.CX) <= DigupRange && Math.Abs(CY - cret.CY) <= DigdownRange)
                    {
                        ComeOut();
                        break;
                    }
                }
            }
        }

        public override void RunMsg(TMessageInfo msg)
        {
            base.RunMsg(msg);
        }

        public override void Run()
        {
            if (!BoGhost && !Death && StatusArr[POISON_STONE] == 0)
            {
                if (Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                {
                    WalkTime = (int)Globals.GetCurrentTime();
                    if (HideMode)
                    {
                        CheckComeOut();
                    }
                    else
                    {
                        if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                        {
                            // 【原文】这里没有更新 HitTime，由 AttackTarget 负责
                            MonsterNormalAttack();
                        }

                        bool boidle;
                        if (TargetCret != null)
                            boidle = Math.Abs(TargetCret.CX - CX) > DigdownRange ||
                                     Math.Abs(TargetCret.CY - CY) > DigdownRange;
                        else
                            boidle = true;

                        if (boidle)
                            ComeDown();
                        else if (AttackTarget())
                        {
                            base.Run();
                            return;
                        }
                    }
                }
            }

            base.Run();
        }
    }

    /// <summary>ObjMon2.pas 288-358：蜂后，攻击时召小蜂。</summary>
    public class TBeeQueen : TAnimal
    {
        private TList childlist = new TList();

        public TBeeQueen()
        {
            ViewRange = 9;
            RunNextTick = 250;
            SearchRate = 2500 + (uint)Random(1500);
            SearchTime = GetTickCount();
            StickMode = true;
        }

        protected void MakeChildBee()
        {
            if (childlist.Count < 15)
            {
                SendRefMsg(RM_HIT, Dir, CX, CY, 0, "");
                SendDelayMsg(this, RM_ZEN_BEE, 0, 0, 0, 0, "", 500);
            }
        }

        public override void RunMsg(TMessageInfo msg)
        {
            if (msg.Ident == RM_ZEN_BEE)
            {
                string monname = Globals.__Bee;
                var mon = Globals.UserEngine.AddCreatureSysop(PEnvir.MapName, CX, CY, monname);
                if (mon != null)
                {
                    mon.SelectTarget(TargetCret);
                    childlist.Add(mon);
                }
            }
            base.RunMsg(msg);
        }

        public override void Run()
        {
            if (!BoGhost && !Death && StatusArr[POISON_STONE] == 0)
            {
                if (Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                {
                    WalkTime = (int)Globals.GetCurrentTime();
                    if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                    {
                        HitTime = (int)GetTickCount();
                        MonsterNormalAttack();
                        if (TargetCret != null)
                            MakeChildBee();
                    }

                    for (int i = childlist.Count - 1; i >= 0; i--)
                    {
                        var ch = (TCreature)childlist[i];
                        if (ch.Death || ch.BoGhost) childlist.Delete(i);
                    }
                }
            }

            base.Run();
        }
    }

    /// <summary>ObjMon2.pas 366-478：蜈蚣王（钻地 + 范围毒）。</summary>
    public class TCentipedeKingMonster : TStickMonster
    {
        private uint appeartime;

        public TCentipedeKingMonster()
        {
            ViewRange = 6;
            DigupRange = 4;
            DigdownRange = 6;
            BoAnimal = false;
            appeartime = GetTickCount();
        }

        protected bool FindTarget()
        {
            for (int i = 0; i < VisibleActors.Count; i++)
            {
                var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                if (cret != null && !cret.Death && IsProperTarget(cret))
                {
                    if (Math.Abs(CX - cret.CX) <= ViewRange && Math.Abs(CY - cret.CY) <= ViewRange)
                        return true;
                }
            }
            return false;
        }

        protected override bool AttackTarget()
        {
            bool Result = false;
            if (FindTarget())
            {
                if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                {
                    HitTime = (int)Globals.GetCurrentTime();
                    HitMotion(RM_HIT, Dir, CX, CY);

                    int pwr = LoByte(WAbil.DC) +
                              Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);

                    for (int i = 0; i < VisibleActors.Count; i++)
                    {
                        var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                        if (cret != null && !cret.Death && IsProperTarget(cret))
                        {
                            if (Math.Abs(CX - cret.CX) <= ViewRange && Math.Abs(CY - cret.CY) <= ViewRange)
                            {
                                TargetFocusTime = GetTickCount();
                                SendDelayMsg(this, RM_DELAYMAGIC, (ushort)pwr, MakeLong(cret.CX, cret.CY),
                                    2, cret.ObjectId, "", 600);
                                if (Random(4) == 0)
                                {
                                    if (Random(3) != 0)
                                        cret.MakePoison(POISON_DECHEALTH, 60, 3);
                                    else
                                        cret.MakePoison(POISON_STONE, 5, 0);
                                }
                                TargetCret = cret;
                            }
                        }
                    }
                }
                Result = true;
            }
            return Result;
        }

        protected override void ComeOut()
        {
            base.ComeOut();
            WAbil.HP = WAbil.MaxHP;     // 每次钻出满血
        }

        public override void Run()
        {
            if (!BoGhost && !Death && StatusArr[POISON_STONE] == 0)
            {
                if (Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                {
                    WalkTime = (int)Globals.GetCurrentTime();
                    if (HideMode)
                    {
                        if (GetTickCount() - appeartime > 10 * 1000)
                        {
                            for (int i = 0; i < VisibleActors.Count; i++)
                            {
                                var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                                if (cret != null && !cret.Death && IsProperTarget(cret) &&
                                    (!cret.BoHumHideMode || BoViewFixedHide))
                                {
                                    if (Math.Abs(CX - cret.CX) <= DigupRange && Math.Abs(CY - cret.CY) <= DigupRange)
                                    {
                                        ComeOut();
                                        appeartime = GetTickCount();
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        if (GetTickCount() - appeartime > 3 * 1000)
                        {
                            if (AttackTarget())
                            {
                                base.Run();
                                return;
                            }
                            else
                            {
                                if (GetTickCount() - appeartime > 10 * 1000)
                                {
                                    ComeDown();
                                    appeartime = GetTickCount();
                                }
                            }
                        }
                    }
                }
            }

            base.Run();
        }
    }

    /// <summary>ObjMon2.pas 484-536：大心脏（范围魔法攻击）。</summary>
    public class TBigHeartMonster : TAnimal
    {
        public TBigHeartMonster()
        {
            ViewRange = 16;
            BoAnimal = false;
        }

        protected virtual bool AttackTarget()
        {
            bool Result = false;
            if (Globals.GetCurrentTime() - HitTime > NextHitTime)
            {
                HitTime = (int)Globals.GetCurrentTime();
                HitMotion(RM_HIT, Dir, CX, CY);

                int pwr = LoByte(WAbil.DC) +
                          Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);

                for (int i = 0; i < VisibleActors.Count; i++)
                {
                    var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                    if (cret != null && !cret.Death && IsProperTarget(cret))
                    {
                        if (Math.Abs(CX - cret.CX) <= ViewRange && Math.Abs(CY - cret.CY) <= ViewRange)
                        {
                            SendDelayMsg(this, RM_DELAYMAGIC, (ushort)pwr, MakeLong(cret.CX, cret.CY),
                                1, cret.ObjectId, "", 200);
                            SendRefMsg(RM_NORMALEFFECT, 0, cret.CX, cret.CY, NE_HEARTPALP, "");
                        }
                    }
                }
                Result = true;
            }
            return Result;
        }

        public override void Run()
        {
            if (!BoGhost && !Death && StatusArr[POISON_STONE] == 0)
            {
                if (VisibleActors.Count > 0)
                    AttackTarget();
            }
            base.Run();
        }
    }

    /// <summary>ObjMon2.pas 543-567：被砍树，受击计数到 MaxHP 才倒。</summary>
    public class TBamTreeMonster : TAnimal
    {
        public int StruckCount, DeathStruckCount;

        public TBamTreeMonster()
        {
            BoAnimal = false;
            StruckCount = 0;
            DeathStruckCount = 0;
        }

        public override void Struck(TCreature hiter)
        {
            base.Struck(hiter);
            StruckCount++;
        }

        public override void Run()
        {
            if (DeathStruckCount == 0)
                DeathStruckCount = WAbil.MaxHP;
            WAbil.HP = WAbil.MaxHP;
            if (StruckCount >= DeathStruckCount)
                WAbil.HP = 0;

            base.Run();
        }
    }

    /// <summary>ObjMon2.pas 575-652：蜘蛛巢，攻击时在正下方召小蜘蛛。</summary>
    public class TSpiderHouseMonster : TAnimal
    {
        private TList childlist = new TList();

        public TSpiderHouseMonster()
        {
            ViewRange = 9;
            RunNextTick = 250;
            SearchRate = 2500 + (uint)Random(1500);
            SearchTime = GetTickCount();
            StickMode = true;
        }

        protected void MakeChildSpider()
        {
            if (childlist.Count < 15)
            {
                SendRefMsg(RM_HIT, Dir, CX, CY, 0, "");
                SendDelayMsg(this, RM_ZEN_BEE, 0, 0, 0, 0, "", 500);
            }
        }

        public override void RunMsg(TMessageInfo msg)
        {
            if (msg.Ident == RM_ZEN_BEE)
            {
                string monname = Globals.__Spider;
                int nx = CX;
                int ny = CY + 1;
                if (PEnvir.CanWalk(nx, ny, true))
                {
                    var mon = Globals.UserEngine.AddCreatureSysop(PEnvir.MapName, nx, ny, monname);
                    if (mon != null)
                    {
                        mon.SelectTarget(TargetCret);
                        childlist.Add(mon);
                    }
                }
            }
            base.RunMsg(msg);
        }

        public override void Run()
        {
            if (!BoGhost && !Death && StatusArr[POISON_STONE] == 0)
            {
                if (Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                {
                    WalkTime = (int)Globals.GetCurrentTime();
                    if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                    {
                        HitTime = (int)GetTickCount();
                        MonsterNormalAttack();
                        if (TargetCret != null)
                            MakeChildSpider();
                    }

                    for (int i = childlist.Count - 1; i >= 0; i--)
                    {
                        var ch = (TCreature)childlist[i];
                        if (ch.Death || ch.BoGhost) childlist.Delete(i);
                    }
                }
            }

            base.Run();
        }
    }

    /// <summary>ObjMon2.pas 659-729：自爆蜘蛛。</summary>
    public class TExplosionSpider : TMonster
    {
        public uint maketime;

        public TExplosionSpider()
        {
            ViewRange = 5;
            RunNextTick = 250;
            SearchRate = 2500 + (uint)Random(1500);
            SearchTime = 0;
            maketime = GetTickCount();
        }

        public void DoSelfExplosion()
        {
            WAbil.HP = 0;

            int pwr = LoByte(WAbil.DC) +
                      Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);

            for (int i = 0; i < VisibleActors.Count; i++)
            {
                var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                if (cret == null) continue;
                if (Math.Abs(cret.CX - CX) <= 1 && Math.Abs(cret.CY - CY) <= 1)
                {
                    if (!cret.Death && IsProperTarget(cret))
                    {
                        int dam = 0;
                        dam += cret.GetHitStruckDamage(this, pwr / 2);
                        dam += cret.GetMagStruckDamage(this, pwr / 2);
                        if (dam > 0)
                        {
                            cret.StruckDamage(dam, this);
                            cret.SendDelayMsg(RM_STRUCK, RM_REFMESSAGE, (ushort)dam,
                                cret.WAbil.HP, cret.WAbil.MaxHP, ObjectId, "", 700);
                        }
                    }
                }
            }
        }

        public override bool AttackTarget()
        {
            bool Result = false;
            if (TargetCret != null)
            {
                if (TargetInAttackRange(TargetCret, out byte targdir))
                {
                    if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                    {
                        HitTime = (int)Globals.GetCurrentTime();
                        TargetFocusTime = GetTickCount();
                        DoSelfExplosion();
                    }
                    Result = true;
                }
                else
                {
                    if (TargetCret.MapName.Value == MapName.Value)
                        SetTargetXY(TargetCret.CX, TargetCret.CY);
                    else
                        LoseTarget();
                }
            }
            return Result;
        }

        public override void Run()
        {
            if (!Death && !BoGhost)
            {
                if (GetTickCount() - maketime > 1 * 60 * 1000)
                {
                    maketime = GetTickCount();
                    DoSelfExplosion();
                }
            }
            base.Run();
        }
    }

    /// <summary>ObjMon2.pas 735-809：城堡守卫/门/墙的基类（含城堡犯罪判定）。</summary>
    public class TGuardUnit : TAnimal, IGuardUnit
    {
        public int OriginX, OriginY, OriginDir;

        TUserCastle IGuardUnit.Castle { get => Castle as TUserCastle; set => Castle = value; }
        int IGuardUnit.OriginX { get => OriginX; set => OriginX = value; }
        int IGuardUnit.OriginY { get => OriginY; set => OriginY = value; }
        int IGuardUnit.OriginDir { get => OriginDir; set => OriginDir = value; }

        public override void Struck(TCreature hiter)
        {
            base.Struck(hiter);
            if (Castle != null)
            {
                hiter.BoCrimeforCastle = true;
                hiter.CrimeforCastleTime = GetTickCount();
            }
        }

        public override bool IsProperTarget(TCreature target)
        {
            bool Result = false;
            var castle = Castle as TUserCastle;
            if (castle != null)
            {
                if (LastHiter == target) Result = true;

                if (target.BoCrimeforCastle)
                {
                    if (GetTickCount() - target.CrimeforCastleTime < 2 * 60 * 1000)
                    {
                        Result = true;
                    }
                    else
                        target.BoCrimeforCastle = false;

                    if (target.Castle != null)
                    {
                        target.BoCrimeforCastle = false;
                        Result = false;
                    }
                }

                // 攻城期间：所有非友方单位都可攻击
                if (castle.BoCastleUnderAttack)
                    Result = true;

                if (castle.OwnerGuild != null)
                {
                    if (target.Master == null)
                    {
                        if ((castle.OwnerGuild == target.MyGuild ||
                             castle.OwnerGuild.IsAllyGuild(target.MyGuild as TGuild)) &&
                            LastHiter != target)
                            Result = false;
                    }
                    else
                    {
                        if ((castle.OwnerGuild == target.Master.MyGuild ||
                             castle.OwnerGuild.IsAllyGuild(target.Master.MyGuild as TGuild)) &&
                            LastHiter != target.Master && LastHiter != target)
                            Result = false;
                    }
                }

                if (target.BoSysopMode || target.BoStoneMode ||
                    (target.RaceServer >= RC_NPC && target.RaceServer < RC_ANIMAL) ||
                    ReferenceEquals(target, this) ||
                    ReferenceEquals(target.Castle, Castle))
                    Result = false;
            }
            else
            {
                // 无城堡的守卫（如 ArcherPolice）：只打红名/攻击守卫的人
                if (LastHiter == target) Result = true;

                if (target.TargetCret != null)
                    if (target.TargetCret.RaceServer == RC_ARCHERGUARD)
                        Result = true;

                if (target.PKLevel() >= 2)
                    Result = true;

                if (target.BoSysopMode || target.BoStoneMode || ReferenceEquals(target, this))
                    Result = false;
            }
            return Result;
        }
    }

    /// <summary>ObjMon2.pas 817-891：弓箭守卫。</summary>
    public class TArcherGuard : TGuardUnit
    {
        public TArcherGuard()
        {
            ViewRange = 12;
            WantRefMsg = true;
            Castle = null;
            OriginDir = -1;
            RaceServer = (byte)RC_ARCHERGUARD;
        }

        protected void ShotArrow(TCreature targ)
        {
            Dir = Globals.GetNextDirection(CX, CY, targ.CX, targ.CY);

            int dam = LoByte(WAbil.DC) +
                      Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);
            if (dam > 0)
                dam = targ.GetHitStruckDamage(this, dam);
            if (dam > 0)
            {
                targ.SetLastHiter(this);
                targ.ExpHiter = null;      // 防止分经验
                targ.StruckDamage(dam, this);
                targ.SendDelayMsg(RM_STRUCK, RM_REFMESSAGE, (ushort)dam,
                    targ.WAbil.HP, targ.WAbil.MaxHP, ObjectId, "",
                    600 + _MAX(Math.Abs(CX - targ.CX), Math.Abs(CY - targ.CY)) * 50);
            }
            SendRefMsg(RM_FLYAXE, Dir, CX, CY, targ.ObjectId, "");
        }

        public override void Run()
        {
            int dis = 9999;
            TCreature nearcret = null;

            if (!Death && !BoGhost && StatusArr[POISON_STONE] == 0)
            {
                if (Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                {
                    WalkTime = (int)Globals.GetCurrentTime();
                    for (int i = 0; i < VisibleActors.Count; i++)
                    {
                        var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                        if (cret != null && !cret.Death && IsProperTarget(cret))
                        {
                            int d = Math.Abs(CX - cret.CX) + Math.Abs(CY - cret.CY);
                            if (d < dis)
                            {
                                dis = d;
                                nearcret = cret;
                            }
                        }
                    }
                    if (nearcret != null)
                        SelectTarget(nearcret);
                    else
                        LoseTarget();
                }
                if (TargetCret != null)
                {
                    if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                    {
                        HitTime = (int)Globals.GetCurrentTime();
                        ShotArrow(TargetCret);
                    }
                }
                else
                {
                    if (OriginDir >= 0 && OriginDir != Dir)
                        Turn((byte)OriginDir);
                }
            }
            base.Run();
        }
    }

    /// <summary>ObjMon2.pas 898-902：弓箭刑警。</summary>
    public class TArcherPolice : TArcherGuard
    {
        public TArcherPolice()
        {
            RaceServer = (byte)RC_ARCHERPOLICE;
        }
    }

    /// <summary>ObjMon2.pas 908-1019：城堡大门。</summary>
    public class TCastleDoor : TGuardUnit, ICastleDoorUnit
    {
        public uint BrokenTime;
        public bool BoOpenState;

        bool ICastleDoorUnit.BoOpenState { get => BoOpenState; set => BoOpenState = value; }
        uint ICastleDoorUnit.BrokenTime => BrokenTime;
        uint ICastleDoorUnit.StruckTime => StruckTime;

        public TCastleDoor()
        {
            BoAnimal = false;
            StickMode = true;
            BoOpenState = false;      // 初始关闭
            AntiPoison = 200;
        }

        public override void Initialize()
        {
            Dir = 0;
            base.Initialize();
            if (WAbil.HP > 0)
            {
                if (BoOpenState) ActiveDoorWall(TDoorState.dsOpen);
                else ActiveDoorWall(TDoorState.dsClose);
            }
            else
                ActiveDoorWall(TDoorState.dsBroken);
        }

        public void RepairStructure()
        {
            if (!BoOpenState)
            {
                int newdir = 3 - Round(WAbil.HP / (double)WAbil.MaxHP * 3);
                if (newdir < 0 || newdir > 2) newdir = 0;
                Dir = (byte)newdir;
                SendRefMsg(RM_ALIVE, Dir, CX, CY, 0, "");
            }
        }

        public void ActiveDoorWall(TDoorState dstate)
        {
            PEnvir.GetMarkMovement(CX, CY - 2, true);
            PEnvir.GetMarkMovement(CX + 1, CY - 1, true);
            PEnvir.GetMarkMovement(CX + 1, CY - 2, true);
            bool bomove = dstate != TDoorState.dsClose;

            PEnvir.GetMarkMovement(CX, CY, bomove);
            PEnvir.GetMarkMovement(CX, CY - 1, bomove);
            PEnvir.GetMarkMovement(CX, CY - 2, bomove);
            PEnvir.GetMarkMovement(CX + 1, CY - 1, bomove);
            PEnvir.GetMarkMovement(CX + 1, CY - 2, bomove);
            PEnvir.GetMarkMovement(CX - 1, CY, bomove);
            PEnvir.GetMarkMovement(CX - 2, CY, bomove);
            PEnvir.GetMarkMovement(CX - 1, CY - 1, bomove);
            PEnvir.GetMarkMovement(CX - 1, CY + 1, bomove);
            if (dstate == TDoorState.dsOpen)
            {
                PEnvir.GetMarkMovement(CX, CY - 2, false);
                PEnvir.GetMarkMovement(CX + 1, CY - 1, false);
                PEnvir.GetMarkMovement(CX + 1, CY - 2, false);
            }
        }

        public void OpenDoor()
        {
            if (!Death)
            {
                Dir = 7;
                SendRefMsg(RM_DIGUP, Dir, CX, CY, 0, "");
                BoOpenState = true;
                BoStoneMode = true;
                ActiveDoorWall(TDoorState.dsOpen);
                HoldPlace = false;
            }
        }

        public void CloseDoor()
        {
            if (!Death)
            {
                int newdir = 3 - Round(WAbil.HP / (double)WAbil.MaxHP * 3);
                if (newdir < 0 || newdir > 2) newdir = 0;
                Dir = (byte)newdir;
                SendRefMsg(RM_DIGDOWN, Dir, CX, CY, 0, "");
                BoOpenState = false;
                BoStoneMode = false;
                ActiveDoorWall(TDoorState.dsClose);
                HoldPlace = true;
            }
        }

        public override void Die()
        {
            base.Die();
            BrokenTime = GetTickCount();
            ActiveDoorWall(TDoorState.dsBroken);
        }

        public override void Run()
        {
            if (Death && Castle != null)
                DeathTime = GetTickCount();
            else
                HealthTick = 0;

            if (!BoOpenState)
            {
                int newdir = 3 - Round(WAbil.HP / (double)WAbil.MaxHP * 3);
                if (newdir != Dir && newdir < 3)
                {
                    Dir = (byte)newdir;
                    SendRefMsg(RM_TURN, Dir, CX, CY, 0, "");
                }
            }

            base.Run();
        }
    }

    /// <summary>ObjMon2.pas 1027-1087：城堡城墙。</summary>
    public class TWallStructure : TGuardUnit, ICastleWallUnit
    {
        public uint BrokenTime;
        public bool BoBlockPos;

        uint ICastleWallUnit.StruckTime => StruckTime;
        uint ICastleWallUnit.BrokenTime => BrokenTime;

        public TWallStructure()
        {
            BoAnimal = false;
            StickMode = true;
            BoBlockPos = false;
            AntiPoison = 200;
        }

        public override void Initialize()
        {
            Dir = 0;
            base.Initialize();
        }

        public void RepairStructure()
        {
            int newdir = WAbil.HP > 0 ? 3 - Round(WAbil.HP / (double)WAbil.MaxHP * 3) : 4;
            if (newdir < 0 || newdir > 4) newdir = 0;
            Dir = (byte)newdir;
            SendRefMsg(RM_ALIVE, Dir, CX, CY, 0, "");
        }

        public override void Die()
        {
            base.Die();
            BrokenTime = GetTickCount();
        }

        public override void Run()
        {
            if (Death)
            {
                DeathTime = GetTickCount();
                if (BoBlockPos)
                {
                    PEnvir.GetMarkMovement(CX, CY, true);
                    BoBlockPos = false;
                }
            }
            else
            {
                HealthTick = 0;
                if (!BoBlockPos)
                {
                    PEnvir.GetMarkMovement(CX, CY, false);
                    BoBlockPos = true;
                }
            }

            int newdir = WAbil.HP > 0 ? 3 - Round(WAbil.HP / (double)WAbil.MaxHP * 3) : 4;
            if (newdir != Dir && newdir < 5)
            {
                Dir = (byte)newdir;
                SendRefMsg(RM_DIGUP, Dir, CX, CY, 0, "");
            }

            base.Run();
        }
    }

    /// <summary>ObjMon2.pas 1094-1154：足球（被击退，撞墙反弹）。</summary>
    public class TSoccerBall : TAnimal
    {
        public int GoPower;

        public TSoccerBall()
        {
            BoAnimal = false;
            NeverDie = true;
            GoPower = 0;
            TargetX = -1;
        }

        public override void Struck(TCreature hiter)
        {
            if (hiter != null)
            {
                Dir = hiter.Dir;
                GoPower = GoPower + 4 + Random(4);
                GoPower = _MIN(20, GoPower);
                Globals.GetNextPosition(PEnvir, CX, CY, Dir, GoPower, out int nx, out int ny);
                TargetX = nx;
                TargetY = ny;
            }
        }

        public override void Run()
        {
            bool bohigh = false;
            if (GoPower > 0)
            {
                if (Globals.GetNextPosition(PEnvir, CX, CY, Dir, 1, out int nx, out int ny))
                {
                    if (!PEnvir.CanWalk(nx, ny, bohigh))
                    {
                        switch (Dir)
                        {
                            case 0: Dir = 4; break;
                            case 1: Dir = 7; break;
                            case 2: Dir = 6; break;
                            case 3: Dir = 5; break;
                            case 4: Dir = 0; break;
                            case 5: Dir = 3; break;
                            case 6: Dir = 2; break;
                            case 7: Dir = 1; break;
                        }
                        Globals.GetNextPosition(PEnvir, CX, CY, Dir, GoPower, out int nx2, out int ny2);
                        TargetX = nx2;
                        TargetY = ny2;
                    }
                }
            }
            else
                TargetX = -1;

            if (TargetX != -1)
            {
                GotoTargetXY();
                if (TargetX == CX && TargetY == CY)
                    GoPower = 0;
            }

            base.Run();
        }
    }
}
