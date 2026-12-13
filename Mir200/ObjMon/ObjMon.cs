using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    // ======================================================================
    // ObjMon.pas 的 26 个特殊怪物类（TMonster/TATMonster 基类见 Monster.cs）
    // ======================================================================

    /// <summary>TChickenDeer（28）：跑得快的鸡/鹿，见人就逃。</summary>
    public class TChickenDeer : TMonster
    {
        public TChickenDeer()
        {
            ViewRange = 5;
        }

        public override void Run()
        {
            int dis = 9999;
            TCreature nearcret = null;

            if (!Death && !RunDone && !BoGhost && StatusArr[POISON_STONE] == 0)
            {
                if (Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                {
                    // 先在可见对象里挑最近的可攻击目标
                    for (int i = 0; i < VisibleActors.Count; i++)
                    {
                        var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                        if (!cret.Death && IsProperTarget(cret) &&
                            (!cret.BoHumHideMode || BoViewFixedHide))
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
                    {
                        BoRunAwayMode = true;
                        TargetCret = nearcret;
                    }
                    else
                    {
                        BoRunAwayMode = false;
                        TargetCret = null;
                    }
                }

                if (BoRunAwayMode && TargetCret != null)
                {
                    if (Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                    {
                        if (Math.Abs(CX - TargetCret.CX) <= 6 &&
                            Math.Abs(CY - TargetCret.CY) <= 6)
                        {
                            int ndir = Globals.GetNextDirection(TargetCret.CX, TargetCret.CY, CX, CY);
                            Globals.GetNextPosition(PEnvir, TargetCret.CX, TargetCret.CY, ndir, 5,
                                                    out int tx, out int ty);
                            TargetX = tx;
                            TargetY = ty;
                        }
                    }
                }
            }

            base.Run();
        }
    }

    /// <summary>TSlowATMonster（44）：只是换掉搜索节奏，无额外行为。</summary>
    public class TSlowATMonster : TATMonster
    {
        public TSlowATMonster() { }
    }

    /// <summary>TScorpion（49）：动物属性。</summary>
    public class TScorpion : TATMonster
    {
        public TScorpion()
        {
            BoAnimal = true;
        }
    }

    /// <summary>TSpitSpider（55）：扇形喷吐，可附带中毒。</summary>
    public class TSpitSpider : TATMonster
    {
        public bool BoUsePoison;

        public TSpitSpider()
        {
            SearchRate = 1500 + unchecked((uint)Random(1500));
            BoAnimal = true;
            BoUsePoison = true;
        }

        protected int DcDamage()
            => LoByte(WAbil.DC) + Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);

        public void SpitAttack(byte dir)
        {
            Dir = dir;
            int dam = DcDamage();
            if (dam <= 0) return;

            SendRefMsg((ushort)RM_HIT, Dir, CX, CY, 0, "");

            for (int i = 0; i <= 4; i++)
            {
                for (int k = 0; k <= 4; k++)
                {
                    if (SpitMap[dir, i, k] != 1) continue;

                    int mx = CX - 2 + k;
                    int my = CY - 2 + i;
                    var cret = PEnvir.GetCreature(mx, my, true);
                    if (cret == null || ReferenceEquals(cret, this)) continue;

                    if (!IsProperTarget(cret)) continue;
                    if (Random(cret.SpeedPoint) >= AccuracyPoint) continue;

                    dam = cret.GetMagStruckDamage(this, dam);
                    if (dam <= 0) continue;

                    cret.StruckDamage(dam, this);
                    cret.SendDelayMsg((object)RM_STRUCK, RM_REFMESSAGE, (ushort)dam,
                                      cret.WAbil.HP, cret.WAbil.MaxHP, ObjectId, "", 300);

                    if (BoUsePoison)
                    {
                        if (Random(20 + cret.AntiPoison) == 0)
                            cret.MakePoison(POISON_DECHEALTH, 30, 1);
                    }
                }
            }
        }

        public override bool AttackTarget()
        {
            bool Result = false;
            if (TargetCret != null)
            {
                if (TargetInSpitRange(TargetCret, out byte targdir))
                {
                    if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                    {
                        HitTime = (int)Globals.GetCurrentTime();
                        TargetFocusTime = GetTickCount();
                        SpitAttack(targdir);
                        BreakHolySeize();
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
    }

    /// <summary>THighRiskSpider（64）：不中毒、非动物。</summary>
    public class THighRiskSpider : TSpitSpider
    {
        public THighRiskSpider()
        {
            BoAnimal = false;
            BoUsePoison = false;
        }
    }

    /// <summary>TBigPoisionSpider（69）：不中毒判定但攻击带毒。</summary>
    public class TBigPoisionSpider : TSpitSpider
    {
        public TBigPoisionSpider()
        {
            BoAnimal = false;
            BoUsePoison = true;
        }
    }

    /// <summary>TGasAttackMonster（74）：正面喷毒/石化。</summary>
    public class TGasAttackMonster : TATMonster
    {
        public TGasAttackMonster()
        {
            SearchRate = 1500 + unchecked((uint)Random(1500));
            BoAnimal = true;
        }

        protected int DcDamage()
            => LoByte(WAbil.DC) + Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);

        public virtual TCreature GasAttack(byte dir)
        {
            TCreature Result = null;
            Dir = dir;
            int dam = DcDamage();
            if (dam <= 0) return null;

            SendRefMsg((ushort)RM_HIT, Dir, CX, CY, 0, "");

            var cret = GetFrontCret();
            if (cret != null && IsProperTarget(cret))
            {
                if (Random(cret.SpeedPoint) < AccuracyPoint)
                {
                    dam = cret.GetMagStruckDamage(this, dam);
                    if (dam > 0)
                    {
                        cret.StruckDamage(dam, this);
                        cret.SendDelayMsg((object)RM_STRUCK, RM_REFMESSAGE, (ushort)dam,
                                          cret.WAbil.HP, cret.WAbil.MaxHP, ObjectId, "", 300);

                        if (RaceServer == RC_TOXICGHOST)
                        {
                            if (Random(20 + cret.AntiPoison) == 0)
                                cret.MakePoison(POISON_DECHEALTH, 30, 1);
                        }
                        else
                        {
                            if (Random(20 + cret.AntiPoison) == 0)
                                cret.MakePoison(POISON_STONE, 5, 0);
                        }
                        Result = cret;
                    }
                }
            }
            return Result;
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
                        GasAttack(targdir);
                        BreakHolySeize();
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
    }

    /// <summary>TCowMonster（82）。</summary>
    public class TCowMonster : TATMonster
    {
        public TCowMonster()
        {
            SearchRate = 1500 + unchecked((uint)Random(1500));
        }
    }

    /// <summary>TMagCowMonster（87）：正面魔法攻击。</summary>
    public class TMagCowMonster : TATMonster
    {
        public TMagCowMonster()
        {
            SearchRate = 1500 + unchecked((uint)Random(1500));
        }

        public void MagicAttack(byte dir)
        {
            Dir = dir;
            int dam = LoByte(WAbil.DC) +
                      Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);
            if (dam <= 0) return;

            SendRefMsg((ushort)RM_HIT, Dir, CX, CY, 0, "");

            var cret = GetFrontCret();
            if (cret != null && IsProperTarget(cret))
            {
                if (cret.AntiMagic <= Random(10))
                {
                    dam = cret.GetMagStruckDamage(this, dam);
                    if (dam > 0)
                    {
                        cret.StruckDamage(dam, this);
                        cret.SendDelayMsg((object)RM_STRUCK, RM_REFMESSAGE, (ushort)dam,
                                          cret.WAbil.HP, cret.WAbil.MaxHP, ObjectId, "", 300);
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
                        MagicAttack(targdir);
                        BreakHolySeize();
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
    }

    /// <summary>TCowKingMonster（95）：血量越低越狂暴，卡位时瞬移。</summary>
    public class TCowKingMonster : TATMonster
    {
        private uint JumpTime;
        private bool CrazyReadyMode;
        private bool CrazyKingMode;
        private int CrazyCount;
        private uint crazyready;
        private uint crazytime;
        private int oldhittime;
        private int oldwalktime;

        public TCowKingMonster()
        {
            SearchRate = 500 + unchecked((uint)Random(1500));
            JumpTime = GetTickCount();
            RushMode = true;
            CrazyCount = 0;
            CrazyReadyMode = false;
            CrazyKingMode = false;
        }

        public override void Attack(TCreature target, byte dir)
        {
            int pwr = GetAttackPower(LoByte(WAbil.DC),
                                     unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))));
            HitHit2(target, pwr / 2, pwr / 2, true);
        }

        public override void Initialize()
        {
            oldhittime = NextHitTime;
            oldwalktime = NextWalkTime;
            base.Initialize();
        }

        public override void Run()
        {
            if (!Death && !RunDone && !BoGhost)
            {
                if (GetTickCount() - JumpTime > 30u * 1000)
                {
                    JumpTime = GetTickCount();
                    if (TargetCret != null && SiegeLockCount() >= 5)
                    {
                        Globals.GetBackPosition(TargetCret, out int nx, out int ny);
                        if (PEnvir.CanWalk(nx, ny, false))
                            SpaceMove(PEnvir.MapName, nx, ny, 0);
                        else
                            RandomSpaceMove(PEnvir.MapName, 0);
                        return;
                    }
                }

                int old = CrazyCount;
                CrazyCount = 7 - WAbil.HP / (WAbil.MaxHP / 7);

                if (CrazyCount >= 2 && CrazyCount != old)
                {
                    CrazyReadyMode = true;
                    crazyready = GetTickCount();
                }

                if (CrazyReadyMode)
                {
                    if (GetTickCount() - crazyready < 8u * 1000)
                        NextHitTime = 10000;
                    else
                    {
                        CrazyReadyMode = false;
                        CrazyKingMode = true;
                        crazytime = GetTickCount();
                    }
                }
                if (CrazyKingMode)
                {
                    if (GetTickCount() - crazytime < 8u * 1000)
                    {
                        NextHitTime = 500;
                        NextWalkTime = 400;
                    }
                    else
                    {
                        CrazyKingMode = false;
                        NextHitTime = oldhittime;
                        NextWalkTime = oldwalktime;
                    }
                }
            }

            base.Run();
        }
    }

    /// <summary>TLightingZombi（112）：直线闪电穿透攻击。</summary>
    public class TLightingZombi : TMonster
    {
        public TLightingZombi()
        {
            SearchRate = 1500 + unchecked((uint)Random(1500));
        }

        public void LightingAttack(int dir)
        {
            Dir = (byte)dir;

            SendRefMsg((ushort)RM_LIGHTING, 1, CX, CY,
                       TargetCret != null ? TCreature.ObjIdOf(TargetCret) : 0, "");

            if (Globals.GetNextPosition(PEnvir, CX, CY, dir, 1, out int sx, out int sy))
            {
                Globals.GetNextPosition(PEnvir, CX, CY, dir, 9, out int tx, out int ty);
                int pwr = LoByte(WAbil.DC) +
                          Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);
                MagPassThroughMagic(sx, sy, tx, ty, dir, pwr, true);
            }

            BreakHolySeize();
        }

        public override void Run()
        {
            if (!Death && !RunDone && !BoGhost && StatusArr[POISON_STONE] == 0)
            {
                if (GetTickCount() - SearchEnemyTime > 8000 ||
                    (GetTickCount() - SearchEnemyTime > 1000 && TargetCret == null))
                {
                    SearchEnemyTime = GetTickCount();
                    MonsterNormalAttack();
                }

                if (Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                {
                    if (TargetCret != null &&
                        Math.Abs(CX - TargetCret.CX) <= 4 && Math.Abs(CY - TargetCret.CY) <= 4)
                    {
                        if (Math.Abs(CX - TargetCret.CX) <= 2 && Math.Abs(CY - TargetCret.CY) <= 2)
                        {
                            if (Random(3) != 0)
                            {
                                base.Run();
                                return;
                            }
                        }
                        Globals.GetBackPosition(this, out int bx, out int by);
                        TargetX = bx;
                        TargetY = by;
                    }
                }

                if (TargetCret != null &&
                    Math.Abs(CX - TargetCret.CX) < 6 && Math.Abs(CY - TargetCret.CY) < 6)
                {
                    if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                    {
                        HitTime = (int)Globals.GetCurrentTime();
                        int targdir = Globals.GetNextDirection(CX, CY, TargetCret.CX, TargetCret.CY);
                        LightingAttack(targdir);
                    }
                }
            }
            base.Run();
        }
    }

    /// <summary>TDigOutZombi（121）：藏在地下，玩家靠近才钻出。</summary>
    public class TDigOutZombi : TMonster
    {
        public TDigOutZombi()
        {
            RunDone = false;
            ViewRange = 7;
            SearchRate = 2500 + unchecked((uint)Random(1500));
            SearchTime = GetTickCount();
            RaceServer = RC_DIGOUTZOMBI;
            HideMode = true;
        }

        private void ComeOut()
        {
            var ev = new TEvent(PEnvir, CX, CY, ET_DIGOUTZOMBI, 5 * 60 * 1000, true);
            Globals.EventMan.AddEvent(ev);
            HideMode = false;
            SendRefMsg((ushort)RM_DIGUP, Dir, CX, CY, TCreature.ObjIdOf(ev), "");
        }

        public override void Run()
        {
            if (!BoGhost && !Death && StatusArr[POISON_STONE] == 0)
            {
                if (Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                {
                    if (HideMode)
                    {
                        for (int i = 0; i < VisibleActors.Count; i++)
                        {
                            var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                            if (!cret.Death && IsProperTarget(cret) &&
                                (!cret.BoHumHideMode || BoViewFixedHide))
                            {
                                if (Math.Abs(CX - cret.CX) <= 3 && Math.Abs(CY - cret.CY) <= 3)
                                {
                                    ComeOut();
                                    WalkTime = (int)Globals.GetCurrentTime() + 1000;
                                    break;
                                }
                            }
                        }
                    }
                    else
                    {
                        if (GetTickCount() - SearchEnemyTime > 8000 ||
                            (GetTickCount() - SearchEnemyTime > 1000 && TargetCret == null))
                        {
                            SearchEnemyTime = GetTickCount();
                            MonsterNormalAttack();
                        }
                    }
                }
            }
            base.Run();
        }
    }

    /// <summary>TZilKinZombi（129）：死后概率复活，血量/经验减半。</summary>
    public class TZilKinZombi : TATMonster
    {
        private uint deathstart;
        private int LifeCount;
        private uint RelifeTime;

        public TZilKinZombi()
        {
            ViewRange = 6;
            SearchRate = 2500 + unchecked((uint)Random(1500));
            SearchTime = GetTickCount();
            RaceServer = RC_ZILKINZOMBI;
            LifeCount = 0;
            if (Random(3) == 0)
                LifeCount = 1 + Random(3);
        }

        public override void Die()
        {
            base.Die();
            if (LifeCount > 0)
            {
                deathstart = GetTickCount();
                RelifeTime = unchecked((uint)((4 + Random(20)) * 1000));
            }
            LifeCount--;
        }

        public override void Run()
        {
            if (Death && !BoGhost && LifeCount >= 0 && StatusArr[POISON_STONE] == 0)
            {
                if (VisibleActors.Count > 0)
                {
                    if (GetTickCount() - deathstart >= RelifeTime)
                    {
                        Abil.MaxHP = (ushort)(Abil.MaxHP / 2);
                        FightExp /= 2;
                        Abil.HP = Abil.MaxHP;
                        WAbil.HP = Abil.MaxHP;
                        Alive();
                        WalkTime = (int)Globals.GetCurrentTime() + 1000;
                    }
                }
            }
            base.Run();
        }
    }

    /// <summary>TWhiteSkeleton（140）：第一帧从地下钻出，并按宝宝等级调整节奏。</summary>
    public class TWhiteSkeleton : TATMonster
    {
        private bool bofirst;

        public TWhiteSkeleton()
        {
            bofirst = true;
            HideMode = true;
            RaceServer = RC_WHITESKELETON;
            ViewRange = 6;
        }

        public override void RecalcAbilitys()
        {
            base.RecalcAbilitys();
            ResetSkeleton();
        }

        public void ResetSkeleton()
        {
            NextHitTime = 3000 - SlaveMakeLevel * 600;
            NextWalkTime = 1200 - SlaveMakeLevel * 250;
            WalkTime = (int)Globals.GetCurrentTime() + 2000;
        }

        public override void Run()
        {
            if (bofirst)
            {
                bofirst = false;
                Dir = 5;
                HideMode = false;
                SendRefMsg((ushort)RM_DIGUP, Dir, CX, CY, 0, "");
                ResetSkeleton();
            }
            base.Run();
        }
    }

    /// <summary>TScultureMonster（150）：石化状态，玩家靠近才解除。</summary>
    public class TScultureMonster : TMonster
    {
        public TScultureMonster()
        {
            SearchRate = 1500 + unchecked((uint)Random(1500));
            ViewRange = 7;
            BoStoneMode = true;
            CharStatusEx = STATE_STONE_MODE;
        }

        public void MeltStone()
        {
            CharStatusEx = 0;
            CharStatus = GetCharStatus();
            SendRefMsg((ushort)RM_DIGUP, Dir, CX, CY, 0, "");
            BoStoneMode = false;
        }

        public void MeltStoneAll()
        {
            MeltStone();
            var rlist = new TList();
            GetMapCreatures(PEnvir, CX, CY, 7, rlist);
            for (int i = 0; i < rlist.Count; i++)
            {
                var cret = (TCreature)rlist[i];
                if (cret.BoStoneMode && cret is TScultureMonster sc)
                    sc.MeltStone();
            }
        }

        public override void Run()
        {
            if (!BoGhost && !Death && StatusArr[POISON_STONE] == 0)
            {
                if (Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                {
                    if (BoStoneMode)
                    {
                        for (int i = 0; i < VisibleActors.Count; i++)
                        {
                            var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                            if (!cret.Death && IsProperTarget(cret) &&
                                (!cret.BoHumHideMode || BoViewFixedHide))
                            {
                                if (Math.Abs(CX - cret.CX) <= 2 && Math.Abs(CY - cret.CY) <= 2)
                                {
                                    MeltStoneAll();
                                    WalkTime = (int)Globals.GetCurrentTime() + 1000;
                                    break;
                                }
                            }
                        }
                    }
                    else
                    {
                        if (GetTickCount() - SearchEnemyTime > 8000 ||
                            (GetTickCount() - SearchEnemyTime > 1000 && TargetCret == null))
                        {
                            SearchEnemyTime = GetTickCount();
                            MonsterNormalAttack();
                        }
                    }
                }
            }
            base.Run();
        }
    }

    /// <summary>TScultureKingMonster（159）：石化 + 召唤祖玛随从。</summary>
    public class TScultureKingMonster : TMonster
    {
        private int DangerLevel;
        protected TList childlist;
        public bool BoCallFollower;

        public TScultureKingMonster()
        {
            SearchRate = 1500 + unchecked((uint)Random(1500));
            ViewRange = 8;
            BoStoneMode = true;
            CharStatusEx = STATE_STONE_MODE;
            Dir = 5;
            DangerLevel = 5;
            childlist = new TList();
            BoCallFollower = true;
        }

        public virtual void CallFollower()
        {
            int count = 6 + Random(6);
            Globals.GetFrontPosition(this, out int nx, out int ny);

            string[] followers =
            {
                Globals.__ZumaMonster1, Globals.__ZumaMonster2,
                Globals.__ZumaMonster3, Globals.__ZumaMonster4,
            };

            for (int i = 1; i <= count; i++)
            {
                if (childlist.Count < 30)
                {
                    string monname = followers[Random(4)];
                    var mon = Globals.UserEngine.AddCreatureSysop(MapName.Value, nx, ny, monname);
                    if (mon != null) childlist.Add(mon);
                }
            }
        }

        public void MeltStone()
        {
            CharStatusEx = 0;
            CharStatus = GetCharStatus();
            SendRefMsg((ushort)RM_DIGUP, Dir, CX, CY, 0, "");
            BoStoneMode = false;
            var ev = new TEvent(PEnvir, CX, CY, ET_SCULPEICE, 5 * 60 * 1000, true);
            Globals.EventMan.AddEvent(ev);
        }

        public override void Attack(TCreature target, byte dir)
        {
            int pwr = GetAttackPower(LoByte(WAbil.DC),
                                     unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))));
            HitHit2(target, 0, pwr, true);
        }

        public override void Run()
        {
            if (!BoGhost && !Death && StatusArr[POISON_STONE] == 0)
            {
                if (Globals.GetCurrentTime() - WalkTime > NextWalkTime)
                {
                    if (BoStoneMode)
                    {
                        for (int i = 0; i < VisibleActors.Count; i++)
                        {
                            var cret = (TCreature)((TVisibleActor)VisibleActors[i]).cret;
                            if (!cret.Death && IsProperTarget(cret) &&
                                (!cret.BoHumHideMode || BoViewFixedHide))
                            {
                                if (Math.Abs(CX - cret.CX) <= 2 && Math.Abs(CY - cret.CY) <= 2)
                                {
                                    MeltStone();
                                    WalkTime = (int)Globals.GetCurrentTime() + 2000;
                                    break;
                                }
                            }
                        }
                    }
                    else
                    {
                        if (GetTickCount() - SearchEnemyTime > 8000 ||
                            (GetTickCount() - SearchEnemyTime > 1000 && TargetCret == null))
                        {
                            SearchEnemyTime = GetTickCount();
                            MonsterNormalAttack();
                        }

                        if (BoCallFollower)
                        {
                            if (WAbil.MaxHP != 0 &&
                                ((double)WAbil.HP / WAbil.MaxHP * 5) < DangerLevel && DangerLevel > 0)
                            {
                                DangerLevel--;
                                CallFollower();
                            }
                            if (WAbil.HP == WAbil.MaxHP) DangerLevel = 5;
                        }
                    }

                    for (int i = childlist.Count - 1; i >= 0; i--)
                    {
                        var c = (TCreature)childlist[i];
                        if (c.Death || c.BoGhost) childlist.Delete(i);
                    }
                }
            }
            base.Run();
        }
    }

    /// <summary>TGasMothMonster（173）：喷毒并让隐身者短暂显形。</summary>
    public class TGasMothMonster : TGasAttackMonster
    {
        public TGasMothMonster()
        {
            ViewRange = 7;
        }

        public override TCreature GasAttack(byte dir)
        {
            var cret = base.GasAttack(dir);
            if (cret != null && Random(3) == 0)
            {
                if (cret.BoHumHideMode)
                    cret.StatusArr[STATE_TRANSPARENT] = 1;
            }
            return cret;
        }

        public override void Run()
        {
            if (!Death && !RunDone && !BoGhost && StatusArr[POISON_STONE] == 0)
            {
                if (GetTickCount() - SearchEnemyTime > 8000 ||
                    (GetTickCount() - SearchEnemyTime > 1000 && TargetCret == null))
                {
                    SearchEnemyTime = GetTickCount();
                    MonsterDetecterAttack();
                }
            }
            base.Run();
        }
    }

    /// <summary>TGasDungMonster（180）：石化喷毒。</summary>
    public class TGasDungMonster : TGasAttackMonster
    {
        public TGasDungMonster()
        {
            ViewRange = 7;
        }
    }

    /// <summary>TElfMonster（185）：待机怪物，遇敌变成精灵战士。</summary>
    public class TElfMonster : TMonster
    {
        private bool bofirst;

        public TElfMonster()
        {
            ViewRange = 6;
            HideMode = true;
            NoAttackMode = true;
            bofirst = true;
        }

        public override void RecalcAbilitys()
        {
            base.RecalcAbilitys();
            ResetElfMon();
        }

        public void ResetElfMon()
        {
            NextWalkTime = 500 - SlaveMakeLevel * 50;
            WalkTime = (int)Globals.GetCurrentTime() + 2000;
        }

        public void AppearNow()
        {
            bofirst = false;
            HideMode = false;
            RecalcAbilitys();
            WalkTime += 800;
        }

        public override void Run()
        {
            if (bofirst)
            {
                bofirst = false;
                HideMode = false;
                SendRefMsg((ushort)RM_DIGUP, Dir, CX, CY, 0, "");
                ResetElfMon();
            }

            if (Death)
            {
                if (GetTickCount() - DeathTime > 2u * 1000)
                    MakeGhost();
            }
            else
            {
                bool bochangeface = false;
                if (TargetCret != null) bochangeface = true;
                if (Master != null &&
                    (Master.TargetCret != null || Master.LastHiter != null))
                    bochangeface = true;

                if (bochangeface)
                {
                    var cret = MakeClone(Globals.__ShinSu1, this);
                    if (cret != null)
                    {
                        if (cret is TElfWarriorMonster warrior)
                            warrior.AppearNow();
                        Master = null;
                        KickException();
                    }
                }
            }
            base.Run();
        }
    }

    /// <summary>TElfWarriorMonster（196）：精灵战士，脱战 60 秒变回精灵。</summary>
    public class TElfWarriorMonster : TSpitSpider
    {
        private bool bofirst;
        private uint changefacetime;

        public TElfWarriorMonster()
        {
            ViewRange = 6;
            HideMode = true;
            bofirst = true;
            BoUsePoison = false;
        }

        public override void RecalcAbilitys()
        {
            base.RecalcAbilitys();
            ResetElfMon();
        }

        public void ResetElfMon()
        {
            NextHitTime = 1500 - SlaveMakeLevel * 100;
            NextWalkTime = 500 - SlaveMakeLevel * 50;
            WalkTime = (int)Globals.GetCurrentTime() + 2000;
        }

        public void AppearNow()
        {
            bofirst = false;
            HideMode = false;
            SendRefMsg((ushort)RM_DIGUP, Dir, CX, CY, 0, "");
            RecalcAbilitys();
            WalkTime += 800;
            changefacetime = GetTickCount();
        }

        public override void Run()
        {
            if (bofirst)
            {
                bofirst = false;
                HideMode = false;
                SendRefMsg((ushort)RM_DIGUP, Dir, CX, CY, 0, "");
                ResetElfMon();
            }

            if (Death)
            {
                if (GetTickCount() - DeathTime > 2u * 1000)
                    MakeGhost();
            }
            else
            {
                bool bochangeface = true;
                if (TargetCret != null) bochangeface = false;
                if (Master != null &&
                    (Master.TargetCret != null || Master.LastHiter != null))
                    bochangeface = false;

                if (bochangeface)
                {
                    if (GetTickCount() - changefacetime > 60u * 1000)
                    {
                        var cret = MakeClone(Globals.__ShinSu, this);
                        if (cret != null)
                        {
                            SendRefMsg((ushort)RM_DIGDOWN, Dir, CX, CY, 0, "");
                            SendRefMsg((ushort)RM_CHANGEFACE, 0, TCreature.ObjIdOf(this),
                                       TCreature.ObjIdOf(cret), 0, "");
                            if (cret is TElfMonster elf)
                                elf.AppearNow();
                            Master = null;
                            KickException();
                        }
                    }
                }
                else
                    changefacetime = GetTickCount();
            }
            base.Run();
        }
    }

    /// <summary>TCriticalMonster（208）：累积暴击，第 6 次或 10% 概率放闪电。</summary>
    public class TCriticalMonster : TATMonster
    {
        public int criticalpoint;

        public TCriticalMonster()
        {
            criticalpoint = 0;
        }

        public override void Attack(TCreature target, byte dir)
        {
            int pwr = GetAttackPower(LoByte(WAbil.DC),
                                     unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))));
            criticalpoint++;

            if (criticalpoint > 5 || Random(10) == 0)
            {
                criticalpoint = 0;
                pwr = Round(pwr * (Abil.MaxMP / 10.0));
                HitHitEx2(target, RM_LIGHTING, 0, pwr, true);
            }
            else
                HitHit2(target, 0, pwr, true);
        }
    }

    /// <summary>TDoubleCriticalMonster（215）：暴击时对周围扇形范围各打一次。</summary>
    public class TDoubleCriticalMonster : TATMonster
    {
        public int criticalpoint;

        public TDoubleCriticalMonster()
        {
            criticalpoint = 0;
        }

        public void DoubleCriticalAttack(int dam, byte dir)
        {
            Dir = dir;
            if (dam <= 0) return;

            SendRefMsg((ushort)RM_LIGHTING, Dir, CX, CY, 0, "");

            for (int i = 0; i <= 4; i++)
            {
                for (int k = 0; k <= 4; k++)
                {
                    if (SpitMap[dir, i, k] != 1) continue;

                    int mx = CX - 2 + k;
                    int my = CY - 2 + i;
                    var cret = PEnvir.GetCreature(mx, my, true);
                    if (cret == null || ReferenceEquals(cret, this)) continue;
                    if (!IsProperTarget(cret)) continue;
                    if (Random(cret.SpeedPoint) >= AccuracyPoint) continue;

                    dam = cret.GetMagStruckDamage(this, dam);
                    if (dam > 0)
                    {
                        cret.StruckDamage(dam, this);
                        cret.SendDelayMsg((object)RM_STRUCK, RM_REFMESSAGE, (ushort)dam,
                                          cret.WAbil.HP, cret.WAbil.MaxHP, ObjectId, "", 300);
                    }
                }
            }
        }

        public override void Attack(TCreature target, byte dir)
        {
            int pwr = GetAttackPower(LoByte(WAbil.DC),
                                     unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))));
            criticalpoint++;

            if (criticalpoint > 5 || Random(10) == 0)
            {
                criticalpoint = 0;
                pwr = Round(pwr * (Abil.MaxMP / 10.0));
                DoubleCriticalAttack(pwr, Dir);
            }
            else
                HitHit2(target, 0, pwr, true);
        }
    }

    /// <summary>TSkeletonKingMonster（224）：7 格内近战/远程链击，召唤白骷随从。</summary>
    public class TSkeletonKingMonster : TScultureKingMonster
    {
        public int ChainShot;
        public int ChainShotCount;

        public TSkeletonKingMonster()
        {
            ChainShotCount = 6;
            BoStoneMode = false;
            CharStatusEx = 0;
            CharStatus = GetCharStatus();
        }

        public override void CallFollower()
        {
            SendRefMsg((ushort)RM_LIGHTING, Dir, CX, CY, 0, "");
            int count = 4 + Random(4);
            Globals.GetFrontPosition(this, out int nx, out int ny);

            string[] followers =
            {
                Globals.Zh("白骷武将"),  // 白骷武將
                Globals.Zh("白骷箭手"),  // 白骷箭手
                Globals.Zh("白骷兵卒"),  // 白骷兵卒
            };

            for (int i = 1; i <= count; i++)
            {
                if (childlist.Count < 20)
                {
                    string monname = followers[Random(3)];
                    var mon = Globals.UserEngine.AddCreatureSysop(MapName.Value, nx, ny, monname);
                    if (mon != null) childlist.Add(mon);
                }
            }
        }

        public override void Attack(TCreature target, byte dir)
        {
            int pwr = GetAttackPower(LoByte(WAbil.DC),
                                     unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))));
            HitHit2(target, 0, pwr, true);
        }

        public virtual void RangeAttack(TCreature targ)
        {
            if (PEnvir.CanFly(CX, CY, targ.CX, targ.CY))
            {
                Dir = Globals.GetNextDirection(CX, CY, targ.CX, targ.CY);
                int dam = LoByte(WAbil.DC) +
                          Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);
                if (dam > 0)
                    dam = targ.GetHitStruckDamage(this, dam);
                if (dam > 0)
                {
                    targ.StruckDamage(dam, this);
                    targ.SendDelayMsg((object)RM_STRUCK, RM_REFMESSAGE, (ushort)dam,
                                      targ.WAbil.HP, targ.WAbil.MaxHP, ObjectId, "",
                                      600 + _MAX(Math.Abs(CX - targ.CX), Math.Abs(CY - targ.CY)) * 50);
                }
                SendRefMsg((ushort)RM_FLYAXE, Dir, CX, CY, TCreature.ObjIdOf(targ), "");
            }
        }

        public override bool AttackTarget()
        {
            bool Result = false;
            if (TargetCret != null)
            {
                if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                {
                    HitTime = (int)Globals.GetCurrentTime();
                    if (Math.Abs(CX - TargetCret.CX) <= 7 && Math.Abs(CY - TargetCret.CY) <= 7)
                    {
                        if (TargetInAttackRange(TargetCret, out byte targdir))
                        {
                            TargetFocusTime = GetTickCount();
                            Attack(TargetCret, targdir);
                            Result = true;
                        }
                        else
                        {
                            if (ChainShot < ChainShotCount - 1)
                            {
                                ChainShot++;
                                TargetFocusTime = GetTickCount();
                                RangeAttack(TargetCret);
                            }
                            else
                            {
                                if (Random(5) == 0) ChainShot = 0;
                            }
                            Result = true;
                        }
                    }
                    else
                    {
                        if (TargetCret.MapName.Value == MapName.Value)
                        {
                            if (Math.Abs(CX - TargetCret.CX) <= 11 && Math.Abs(CY - TargetCret.CY) <= 11)
                                SetTargetXY(TargetCret.CX, TargetCret.CY);
                        }
                        else
                            LoseTarget();
                    }
                }
            }
            return Result;
        }
    }

    /// <summary>TSkeletonSoldier（237）：扇形远程攻击。</summary>
    public class TSkeletonSoldier : TATMonster
    {
        public TSkeletonSoldier() { }

        public void RangeAttack(byte dir)
        {
            Dir = dir;
            int dam = LoByte(WAbil.DC) +
                      Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);
            if (dam <= 0) return;

            SendRefMsg((ushort)RM_HIT, Dir, CX, CY, 0, "");

            int pwr = GetAttackPower(LoByte(WAbil.DC),
                                     unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))));

            for (int i = 0; i <= 4; i++)
            {
                for (int k = 0; k <= 4; k++)
                {
                    if (SpitMap[dir, i, k] != 1) continue;

                    int mx = CX - 2 + k;
                    int my = CY - 2 + i;
                    var cret = PEnvir.GetCreature(mx, my, true);
                    if (cret == null || ReferenceEquals(cret, this)) continue;
                    if (!IsProperTarget(cret)) continue;
                    if (Random(cret.SpeedPoint) < AccuracyPoint)
                        HitHit2(cret, 0, pwr, true);
                }
            }
        }

        public override bool AttackTarget()
        {
            bool Result = false;
            if (TargetCret != null)
            {
                if (TargetInSpitRange(TargetCret, out byte targdir))
                {
                    if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                    {
                        HitTime = (int)Globals.GetCurrentTime();
                        TargetFocusTime = GetTickCount();
                        RangeAttack(targdir);
                        BreakHolySeize();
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
    }

    /// <summary>TDeadCowKingMonster（246）：近身 3x3 群伤 + 远程 5x5 群伤。</summary>
    public class TDeadCowKingMonster : TSkeletonKingMonster
    {
        public TDeadCowKingMonster()
        {
            ChainShotCount = 6;
            BoCallFollower = false;
        }

        public override void Attack(TCreature target, byte dir)
        {
            Dir = Globals.GetNextDirection(CX, CY, target.CX, target.CY);
            int pwr = GetAttackPower(LoByte(WAbil.DC),
                                     unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))));

            int ixf = _MAX(0, CX - 1), ixt = _MIN(PEnvir.MapWidth - 1, CX + 1);
            int iyf = _MAX(0, CY - 1), iyt = _MIN(PEnvir.MapHeight - 1, CY + 1);

            for (int ix = ixf; ix <= ixt; ix++)
            {
                for (int iy = iyf; iy <= iyt; iy++)
                {
                    var list = new TList();
                    PEnvir.GetAllCreature(ix, iy, true, list);
                    for (int i = 0; i < list.Count; i++)
                    {
                        var cret = (TCreature)list[i];
                        if (!IsProperTarget(cret)) continue;
                        int dam = cret.GetMagStruckDamage(this, pwr);
                        if (dam > 0)
                        {
                            cret.StruckDamage(dam, this);
                            cret.SendDelayMsg((object)RM_STRUCK, RM_REFMESSAGE, (ushort)dam,
                                              cret.WAbil.HP, cret.WAbil.MaxHP, ObjectId, "", 200);
                        }
                    }
                }
            }
            SendRefMsg((ushort)RM_HIT, Dir, CX, CY, TCreature.ObjIdOf(target), "");
        }

        public override void RangeAttack(TCreature targ)
        {
            Dir = Globals.GetNextDirection(CX, CY, targ.CX, targ.CY);
            SendRefMsg((ushort)RM_LIGHTING, Dir, CX, CY, TCreature.ObjIdOf(targ), "");
            if (Globals.GetNextPosition(PEnvir, CX, CY, Dir, 1, out _, out _))
            {
                Globals.GetNextPosition(PEnvir, CX, CY, Dir, 9, out _, out _);
                int pwr = LoByte(WAbil.DC) +
                          Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);

                int ixf = _MAX(0, targ.CX - 2), ixt = _MIN(PEnvir.MapWidth - 1, targ.CX + 2);
                int iyf = _MAX(0, targ.CY - 2), iyt = _MIN(PEnvir.MapHeight - 1, targ.CY + 2);

                for (int ix = ixf; ix <= ixt; ix++)
                {
                    for (int iy = iyf; iy <= iyt; iy++)
                    {
                        var list = new TList();
                        PEnvir.GetAllCreature(ix, iy, true, list);
                        for (int i = 0; i < list.Count; i++)
                        {
                            var cret = (TCreature)list[i];
                            if (!IsProperTarget(cret)) continue;
                            int dam = cret.GetMagStruckDamage(this, pwr);
                            if (dam > 0)
                            {
                                cret.StruckDamage(dam, this);
                                cret.SendDelayMsg((object)RM_STRUCK, RM_REFMESSAGE, (ushort)dam,
                                                  cret.WAbil.HP, cret.WAbil.MaxHP, ObjectId, "", 800);
                            }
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
                if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                {
                    HitTime = (int)Globals.GetCurrentTime();
                    if (Math.Abs(CX - TargetCret.CX) <= 7 && Math.Abs(CY - TargetCret.CY) <= 7)
                    {
                        if (TargetInAttackRange(TargetCret, out byte targdir) && Random(3) != 0)
                        {
                            TargetFocusTime = GetTickCount();
                            Attack(TargetCret, targdir);
                            Result = true;
                        }
                        else
                        {
                            if (ChainShot < ChainShotCount - 1)
                            {
                                ChainShot++;
                                TargetFocusTime = GetTickCount();
                                RangeAttack(TargetCret);
                            }
                            else
                            {
                                if (Random(5) == 0) ChainShot = 0;
                            }
                            Result = true;
                        }
                    }
                    else
                    {
                        if (TargetCret.MapName.Value == MapName.Value)
                        {
                            if (Math.Abs(CX - TargetCret.CX) <= 11 && Math.Abs(CY - TargetCret.CY) <= 11)
                                SetTargetXY(TargetCret.CX, TargetCret.CY);
                        }
                        else
                            LoseTarget();
                    }
                }
            }
            return Result;
        }
    }

    /// <summary>TBanyaGuardMonster（254）：近战 2/3、远程 1/3；远程为范围魔法。</summary>
    public class TBanyaGuardMonster : TSkeletonKingMonster
    {
        public TBanyaGuardMonster()
        {
            ChainShotCount = 6;
            BoCallFollower = false;
        }

        public override void Attack(TCreature target, byte dir)
        {
            int pwr = GetAttackPower(LoByte(WAbil.DC),
                                     unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))));
            HitHit2(target, 0, pwr, true);
        }

        public override void RangeAttack(TCreature targ)
        {
            Dir = Globals.GetNextDirection(CX, CY, targ.CX, targ.CY);
            SendRefMsg((ushort)RM_LIGHTING, Dir, CX, CY, TCreature.ObjIdOf(targ), "");
            if (Globals.GetNextPosition(PEnvir, CX, CY, Dir, 1, out _, out _))
            {
                Globals.GetNextPosition(PEnvir, CX, CY, Dir, 9, out _, out _);
                int pwr = LoByte(WAbil.DC) +
                          Random(unchecked((sbyte)(HiByte(WAbil.DC) - LoByte(WAbil.DC))) + 1);

                var list = new TList();
                PEnvir.GetAllCreature(targ.CX, targ.CY, true, list);
                for (int i = 0; i < list.Count; i++)
                {
                    var cret = (TCreature)list[i];
                    if (!IsProperTarget(cret)) continue;
                    int dam = cret.GetMagStruckDamage(this, pwr);
                    if (dam > 0)
                    {
                        cret.StruckDamage(dam, this);
                        cret.SendDelayMsg((object)RM_STRUCK, RM_REFMESSAGE, (ushort)dam,
                                          cret.WAbil.HP, cret.WAbil.MaxHP, ObjectId, "", 800);
                    }
                }
            }
        }

        public override bool AttackTarget()
        {
            bool Result = false;
            if (TargetCret != null)
            {
                if (Globals.GetCurrentTime() - HitTime > NextHitTime)
                {
                    HitTime = (int)Globals.GetCurrentTime();
                    if (Math.Abs(CX - TargetCret.CX) <= 7 && Math.Abs(CY - TargetCret.CY) <= 7)
                    {
                        if (TargetInAttackRange(TargetCret, out byte targdir) && Random(3) != 0)
                        {
                            TargetFocusTime = GetTickCount();
                            Attack(TargetCret, targdir);
                            Result = true;
                        }
                        else
                        {
                            if (ChainShot < ChainShotCount - 1)
                            {
                                ChainShot++;
                                TargetFocusTime = GetTickCount();
                                RangeAttack(TargetCret);
                            }
                            else
                            {
                                if (Random(5) == 0) ChainShot = 0;
                            }
                            Result = true;
                        }
                    }
                    else
                    {
                        if (TargetCret.MapName.Value == MapName.Value)
                        {
                            if (Math.Abs(CX - TargetCret.CX) <= 11 && Math.Abs(CY - TargetCret.CY) <= 11)
                                SetTargetXY(TargetCret.CX, TargetCret.CY);
                        }
                        else
                            LoseTarget();
                    }
                }
            }
            return Result;
        }
    }
}
