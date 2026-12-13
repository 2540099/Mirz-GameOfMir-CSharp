using System;
using System.Collections.Generic;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 对象主循环（ObjBase.pas 7379-7920）与相关小工具（2864/3390-3428/3583/4011/3877）。
    ///
    /// 【事实】Run 是每个怪物/玩家每 tick 的调度器：
    ///   1) 取消息队列 → RunMsg 分发
    ///   2) HP/MP 回复、复活戒指、死亡→幽灵
    ///   3) 药水持续回复（IncHealth/IncSpell/IncHealing）
    ///   4) 目标/仇人/经验来源超时清理、主人与奴隶关系、状态计时
    ///   5) 每 1/5/10/30 秒的定时任务
    ///   6) 状态位与药水加成的倒计时
    ///   7) 中毒掉血
    ///
    /// 【推断】原代码用 "TCreature(RM_STRUCK)" 这种把整数强转成对象指针的写法传递
    /// 引用消息号，用 "Longint(self)" 传递对象指针。移植版：
    ///   · 消息号 → 装箱的 int 放进 msg.sender
    ///   · 对象指针 → TCreature.ObjectId（int），用 FromId() 还原
    /// </summary>
    public partial class TCreature
    {
        // ------------------------------------------------------------------
        // ObjectId ↔ 对象 的反查表（弱引用，避免阻止 GC）
        // ------------------------------------------------------------------
        private static readonly Dictionary<int, WeakReference<TCreature>> _objRegistry =
            new Dictionary<int, WeakReference<TCreature>>();

        private static void RegisterObject(TCreature c)
        {
            lock (_objRegistry)
                _objRegistry[c.ObjectId] = new WeakReference<TCreature>(c);
        }

        public static TCreature FromId(int id)
        {
            if (id == 0) return null;
            lock (_objRegistry)
                return _objRegistry.TryGetValue(id, out var w) && w.TryGetTarget(out var c) ? c : null;
        }

        /// <summary>把一个 object（可能是 TCreature，也可能是装箱的 int 指针/消息号）取成整数。</summary>
        internal static int ObjIdOf(object o)
        {
            switch (o)
            {
                case null: return 0;
                case int i: return i;
                case TCreature c: return c.ObjectId;
                default: return 0;
            }
        }

        // ---- Big5 字面量 ----
        private static readonly string LP_DEFUP =
            Globals.Zh("防御力回复正常"); // 防禦力回復正常
        private static readonly string LP_MAGDEFUP =
            Globals.Zh("魔法防御力回复正常"); // 魔法防禦力回復正常
        private static readonly string LP_DCUP =
            Globals.Zh("攻击力回复正常"); // 攻擊力回復正常
        private static readonly string LP_MCUP =
            Globals.Zh("魔力回复正常");             // 魔力回復正常
        private static readonly string LP_SCUP =
            Globals.Zh("精神力回复正常"); // 精神力回復正常
        private static readonly string LP_HITSPEED =
            Globals.Zh("敏捷度回复正常"); // 敏捷度回復正常
        private static readonly string LP_HPUP =
            Globals.Zh("体力值回复正常"); // 體力值回復正常
        private static readonly string LP_MPUP =
            Globals.Zh("魔法值回复正常"); // 魔法值回復正常
        private static readonly string LP_REVIVE =
            Globals.Zh("戒指的力量令您复活了。"); // 戒指的力量令您復活了。

        // ------------------------------------------------------------------
        // RunMsg（7379）：基础消息分发
        // ------------------------------------------------------------------
        public virtual void RunMsg(TMessageInfo msg)
        {
            switch (msg.Ident)
            {
                case RM_REFMESSAGE:
                    {
                        int refid = ObjIdOf(msg.sender);
                        SendRefMsg((ushort)refid, msg.wParam, msg.lParam1, msg.lParam2, msg.lParam3, msg.description);
                        if (refid == RM_STRUCK)
                        {
                            if (RaceServer != RC_USERHUMAN)
                                SendMsg(this, RM_STRUCK, msg.wParam, msg.lParam1, msg.lParam2, msg.lParam3, msg.description);
                        }
                    }
                    break;

                case RM_DELAYMAGIC:
                    {
                        int magpwr = msg.wParam;
                        int magx = LoWord(msg.lParam1);
                        int magy = HiWord(msg.lParam1);
                        int range = msg.lParam2;
                        var target = FromId(msg.lParam3);
                        if (target != null)
                        {
                            int n = target.GetMagStruckDamage(this, magpwr);
                            if (n > 0)
                            {
                                SelectTarget(target);
                                if (target.RaceServer >= RC_ANIMAL)
                                    magpwr = Round(magpwr * 1.2);
                                if (Math.Abs(magx - target.CX) <= range && Math.Abs(magy - target.CY) <= range)
                                    target.SendMsg(this, RM_MAGSTRUCK, 0, magpwr, 0, 0, "");
                            }
                        }
                    }
                    break;

                case RM_MAGSTRUCK:
                case RM_MAGSTRUCK_MINE:
                    {
                        // 被魔法打中时延迟下次移动
                        if (msg.Ident == RM_MAGSTRUCK && RaceServer >= RC_ANIMAL && !RushMode)
                        {
                            if (Abil.Level < MAXLEVEL - 1)
                                WalkTime = WalkTime + 800 + Random(1000);
                        }

                        int v1 = GetMagStruckDamage(null, msg.lParam1);
                        if (v1 > 0)
                        {
                            StruckDamage(v1);
                            HealthSpellChanged();
                            SendRefMsg(RM_STRUCK_MAG, (ushort)v1, WAbil.HP, WAbil.MP, ObjIdOf(msg.sender), "");
                            if (RaceServer != RC_USERHUMAN)
                            {
                                if (BoAnimal)
                                    MeatQuality = MeatQuality - v1 * 1000;
                                SendMsg(this, RM_STRUCK, (ushort)v1, WAbil.HP, WAbil.MP, ObjIdOf(msg.sender), "");
                            }
                        }
                    }
                    break;

                case RM_MAGHEALING:
                    if (IncHealing + msg.lParam1 < 300)
                    {
                        IncHealing = IncHealing + msg.lParam1;
                        PerHealing = 5;
                    }
                    else
                    {
                        IncHealing = 300;
                    }
                    break;

                case RM_MAKEPOISON:
                    {
                        var hiter = FromId(msg.lParam2);
                        if (hiter != null)
                        {
                            if (IsProperTarget(hiter))
                            {
                                SelectTarget(hiter);
                                if (RaceServer == RC_USERHUMAN && hiter.RaceServer == RC_USERHUMAN)
                                    AddPkHiter(hiter);
                                if (Abil.Level < 60)
                                    SetLastHiter(hiter);
                            }
                        }
                        MakePoison(msg.wParam, msg.lParam1, msg.lParam3);
                    }
                    break;

                case RM_DOOPENHEALTH:
                    MakeOpenHealth();
                    break;

                case RM_TRANSPARENT:
                    Globals.MagMakePrivateTransparent?.Invoke(this, msg.lParam1);
                    break;

                case RM_RANDOMSPACEMOVE:
                    RandomSpaceMove(msg.description, msg.wParam);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // UseLamp（7494）：右手灯持久
        // ------------------------------------------------------------------
        public void UseLamp()
        {
            try
            {
                if (UseItems[U_RIGHTHAND].Value.Index > 0)
                {
                    int old = Round(UseItems[U_RIGHTHAND].Value.Dura / 1000.0);
                    int dura = UseItems[U_RIGHTHAND].Value.Dura - 2;
                    if (dura <= 0)
                    {
                        UseItems[U_RIGHTHAND].Value.Dura = 0;
                        if (RaceServer == RC_USERHUMAN)
                            ((TUserHuman)this).SendDelItem(UseItems[U_RIGHTHAND].Value);

                        UseItems[U_RIGHTHAND].Value.Index = 0;
                        Light = GetMyLight();
                        SendRefMsg(RM_CHANGELIGHT, 0, 0, 0, 0, "");
                        SendMsg(this, RM_LAMPCHANGEDURA, 0, UseItems[U_RIGHTHAND].Value.Dura, 0, 0, "");
                    }
                    else
                    {
                        UseItems[U_RIGHTHAND].Value.Dura = unchecked((ushort)dura);
                    }

                    if (old != Round(dura / 1000.0))
                        SendMsg(this, RM_LAMPCHANGEDURA, 0, UseItems[U_RIGHTHAND].Value.Dura, 0, 0, "");
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.UseLamp");
            }
        }

        // ------------------------------------------------------------------
        // Run（7530）
        // ------------------------------------------------------------------
        public virtual void Run()
        {
            // 1) 取出所有消息并处理
            try
            {
                while (GetMsg(out TMessageInfo msg))
                    RunMsg(msg);
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.Run 0");
            }

            // 2) HP/MP 回复、复活、死亡
            try
            {
                if (NeverDie)
                {
                    WAbil.HP = WAbil.MaxHP;
                    WAbil.MP = WAbil.MaxMP;
                }

                int n = (int)((GetTickCount() - ticksec) / 20);
                ticksec = GetTickCount();
                HealthTick = HealthTick + n;
                SpellTick = SpellTick + n;

                if (!Death)
                {
                    if (WAbil.HP < WAbil.MaxHP)
                    {
                        if (HealthTick >= HEALTHFILLTICK)
                        {
                            int plus = WAbil.MaxHP / 75 + 1;
                            if (WAbil.HP + plus < WAbil.MaxHP) WAbil.HP = unchecked((ushort)(WAbil.HP + plus));
                            else WAbil.HP = WAbil.MaxHP;
                            HealthSpellChanged();
                        }
                    }
                    if (WAbil.MP < WAbil.MaxMP)
                    {
                        if (SpellTick >= SPELLFILLTICK)
                        {
                            int plus = WAbil.MaxMP / 18 + 1;
                            if (WAbil.MP + plus < WAbil.MaxMP) WAbil.MP = unchecked((ushort)(WAbil.MP + plus));
                            else WAbil.MP = WAbil.MaxMP;
                            HealthSpellChanged();
                        }
                    }

                    if (WAbil.HP == 0)
                    {
                        if (BoAbilRevival)
                        {
                            if (GetTickCount() - LatestRevivalTime > 60 * 1000)
                            {
                                LatestRevivalTime = GetTickCount();
                                ItemDamageRevivalRing();
                                WAbil.HP = WAbil.MaxHP;
                                HealthSpellChanged();
                                SysMsg(LP_REVIVE, 1);
                            }
                        }
                        if (WAbil.HP == 0)
                            Die();
                    }

                    if (HealthTick >= HEALTHFILLTICK) HealthTick = 0;
                    if (SpellTick >= SPELLFILLTICK) SpellTick = 0;
                }
                else
                {
                    if (GetTickCount() - DeathTime > 3 * 60 * 1000)
                        MakeGhost();
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.Run 1");
            }

            // 3) 药水持续回复
            try
            {
                if (!Death && (IncSpell > 0 || IncHealth > 0 || IncHealing > 0))
                {
                    uint inchstime = (uint)(600 - Math.Min(400, Abil.Level * 10));
                    if (GetTickCount() - IncHealthSpellTime >= inchstime && !Death)
                    {
                        long diff = (long)(GetTickCount() - IncHealthSpellTime) - inchstime;
                        int n = (int)Math.Min(200, diff);
                        IncHealthSpellTime = GetTickCount() + (uint)n;

                        if (IncHealth > 0 || IncSpell > 0 || PerHealing > 0)
                        {
                            if (PerHealth <= 0) PerHealth = 1;
                            if (PerSpell <= 0) PerSpell = 1;
                            if (PerHealing <= 0) PerHealing = 1;

                            int hp, mp;
                            if (IncHealth < PerHealth) { hp = IncHealth; IncHealth = 0; }
                            else { hp = PerHealth; IncHealth = IncHealth - PerHealth; }

                            if (IncSpell < PerSpell) { mp = IncSpell; IncSpell = 0; }
                            else { mp = PerSpell; IncSpell = IncSpell - PerSpell; }

                            if (IncHealing < PerHealing) { hp = hp + IncHealing; IncHealing = 0; }
                            else { hp = hp + PerHealing; IncHealing = IncHealing - PerHealing; }

                            PerHealth = 5 + (Abil.Level / 10);
                            PerSpell = 5 + (Abil.Level / 10);
                            PerHealing = 5;

                            IncHealthSpell(hp, mp);

                            if (WAbil.HP == WAbil.MaxHP)
                            {
                                IncHealth = 0;
                                IncHealing = 0;
                            }
                            if (WAbil.MP == WAbil.MaxMP)
                            {
                                IncSpell = 0;
                            }
                        }
                    }
                }
                else
                {
                    IncHealthSpellTime = GetTickCount();
                }

                if (HealthTick < -HEALTHFILLTICK)
                {
                    if (WAbil.HP > 1)
                    {
                        WAbil.HP = unchecked((ushort)(WAbil.HP - 1));
                        HealthTick = HealthTick + HEALTHFILLTICK;
                        HealthSpellChanged();
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.Run 2");
            }

            // 4) 目标/仇人/主人/奴隶/状态
            try
            {
                if (TargetCret != null)
                {
                    if (GetTickCount() - TargetFocusTime > 30 * 1000 ||
                        TargetCret.Death || TargetCret.BoGhost ||
                        Math.Abs(TargetCret.CX - CX) > 15 ||
                        Math.Abs(TargetCret.CY - CY) > 15)
                    {
                        TargetCret = null;
                    }
                }
                if (LastHiter != null)
                {
                    if (GetTickCount() - LastHitTime > 30 * 1000 ||
                        LastHiter.Death || LastHiter.BoGhost)
                        LastHiter = null;
                }
                if (ExpHiter != null)
                {
                    if (GetTickCount() - ExpHitTime > 6 * 1000 ||
                        ExpHiter.Death || ExpHiter.BoGhost)
                        ExpHiter = null;
                }

                if (Master != null)
                {
                    BoNoItem = true;
                    if ((Master.Death && GetTickCount() - Master.DeathTime > 1000) ||
                        (Master.BoGhost && GetTickCount() - Master.GhostTime > 1000))
                    {
                        WAbil.HP = 0;
                    }
                }

                for (int i = SlaveList.Count - 1; i >= 0; i--)
                {
                    var sl = (TCreature)SlaveList[i];
                    if (sl.Death || sl.BoGhost || sl.Master != this)
                        SlaveList.Delete(i);
                }

                if (BoHolySeize && GetTickCount() - HolySeizeStart > HolySeizeTime)
                    BreakHolySeize();

                if (BoCrazyMode && GetTickCount() - CrazyModeStart > CrazyModeTime)
                    BreakCrazyMode();

                if (BoOpenHealth && GetTickCount() - OpenHealthStart > OpenHealthTime)
                    BreakOpenHealth();
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.Run 3");
            }

            // 5) 定时任务
            try
            {
                if (GetTickCount() - time10min > 2 * 1000 * 60)
                {
                    time10min = GetTickCount();
                    if (PlayerKillingPoint > 0)
                        DecPKPoint(1);
                }

                if (GetTickCount() - time500ms > 1000)
                {
                    time500ms = time500ms + 1000;
                    if (RaceServer == RC_USERHUMAN)
                        UseLamp();
                }

                if (GetTickCount() - time5sec > 5 * 1000)
                {
                    time5sec = GetTickCount();
                    if (RaceServer == RC_USERHUMAN)
                        CheckTimeOutPkHiterList();
                }

                if (GetTickCount() - time10sec > 10 * 1000)
                {
                    time10sec = GetTickCount();

                    if (Master != null)
                    {
                        if (GetTickCount() > MasterRoyaltyTime)
                        {
                            for (int i = Master.SlaveList.Count - 1; i >= 0; i--)
                            {
                                if (Master.SlaveList[i] == this)
                                {
                                    Master.SlaveList.Delete(i);
                                    break;
                                }
                            }
                            Master = null;
                            WAbil.HP = unchecked((ushort)(WAbil.HP / 10));
                            UserNameChanged();
                        }

                        if (SlaveLifeTime != 0)
                        {
                            if (GetTickCount() - SlaveLifeTime > 12u * 60 * 60 * 1000)
                                WAbil.HP = 0;
                        }
                    }
                }

                if (GetTickCount() - time30sec > 30 * 1000)
                {
                    time30sec = GetTickCount();

                    if (GroupOwner != null)
                    {
                        if (GroupOwner.Death || GroupOwner.BoGhost)
                            GroupOwner = null;
                    }
                    if (GroupOwner == this)
                    {
                        for (int i = GroupMembers.Count - 1; i >= 0; i--)
                        {
                            var cret = (TCreature)GroupMembers.Objects[i];
                            if (cret.Death || cret.BoGhost)
                                GroupMembers.Delete(i);
                        }
                    }
                    if (DealCret != null && DealCret.BoGhost)
                        DealCret = null;

                    PEnvir.VerifyMapTime(CX, CY, this);
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.Run 4");
            }

            // 6) 状态位与药水加成倒计时
            try
            {
                bool chg = false;
                bool needrecalc = false;

                for (int i = 0; i <= 11; i++)
                {
                    if (StatusArr[i] > 0)
                    {
                        if (StatusArr[i] < 60000)
                        {
                            if (GetTickCount() - StatusTimes[i] > 1000)
                            {
                                StatusArr[i] = unchecked((ushort)(StatusArr[i] - 1));
                                StatusTimes[i] = StatusTimes[i] + 1000;
                                if (StatusArr[i] == 0)
                                {
                                    chg = true;
                                    switch (i)
                                    {
                                        case STATE_DEFENCEUP:
                                            needrecalc = true;
                                            SysMsg(LP_DEFUP, 1);
                                            break;
                                        case STATE_MAGDEFENCEUP:
                                            needrecalc = true;
                                            SysMsg(LP_MAGDEFUP, 1);
                                            break;
                                        case STATE_TRANSPARENT:
                                            BoHumHideMode = false;
                                            break;
                                        case STATE_BUBBLEDEFENCEUP:
                                            BoAbilMagBubbleDefence = false;
                                            break;
                                    }
                                }
                            }
                        }
                    }
                }

                for (int i = 0; i <= 5; i++)
                {
                    if (ExtraAbil[i] > 0)
                    {
                        if (GetTickCount() > ExtraAbilTimes[i])
                        {
                            ExtraAbil[i] = 0;
                            needrecalc = true;
                            switch (i)
                            {
                                case EABIL_DCUP: SysMsg(LP_DCUP, 1); break;
                                case EABIL_MCUP: SysMsg(LP_MCUP, 1); break;
                                case EABIL_SCUP: SysMsg(LP_SCUP, 1); break;
                                case EABIL_HITSPEEDUP: SysMsg(LP_HITSPEED, 1); break;
                                case EABIL_HPUP: SysMsg(LP_HPUP, 1); break;
                                case EABIL_MPUP: SysMsg(LP_MPUP, 1); break;
                            }
                        }
                    }
                }

                if (chg)
                {
                    CharStatus = GetCharStatus();
                    CharStatusChanged();
                }
                if (needrecalc)
                {
                    RecalcAbilitys();
                    SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.Run 5");
            }

            // 7) 中毒掉血
            try
            {
                if (GetTickCount() - poisontime > 2500)
                {
                    poisontime = GetTickCount();
                    if (StatusArr[POISON_DECHEALTH] > 0)
                    {
                        if (BoAnimal)
                            MeatQuality = MeatQuality - 1000;

                        DamageHealth(1 + PoisonLevel);
                        HealthTick = 0;
                        SpellTick = 0;
                        HealthSpellChanged();
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.Run 6");
            }
        }

        // ------------------------------------------------------------------
        // 状态相关小方法（3390-3428, 3877, 4011, 2864, 3583, 3610）
        // ------------------------------------------------------------------
        public void BreakHolySeize()
        {
            BoHolySeize = false;
            ChangeNameColor();
        }

        public void MakeCrazyMode(int csec)
        {
            BoCrazyMode = true;
            CrazyModeStart = GetTickCount();
            CrazyModeTime = (uint)(csec * 1000);
            ChangeNameColor();
        }

        public void BreakCrazyMode()
        {
            if (BoCrazyMode)
            {
                BoCrazyMode = false;
                ChangeNameColor();
            }
        }

        public void MakeOpenHealth()
        {
            BoOpenHealth = true;
            OpenHealthStart = GetTickCount();
            CharStatusEx = CharStatusEx | STATE_OPENHEATH;
            CharStatus = GetCharStatus();
            Globals.MainOutMessage($"[DBG-HEALTH] make {UserName.Value} HP={WAbil.HP} MaxHP={WAbil.MaxHP} AbilMax={Abil.MaxHP}");
            SendRefMsg(RM_OPENHEALTH, 0, WAbil.HP, WAbil.MaxHP, 0, "");
        }

        public void BreakOpenHealth()
        {
            if (BoOpenHealth)
            {
                BoOpenHealth = false;
                CharStatusEx = CharStatusEx ^ STATE_OPENHEATH;
                CharStatus = GetCharStatus();
                SendRefMsg(RM_CLOSEHEALTH, 0, 0, 0, 0, "");
            }
        }

        public void ChangeNameColor()
        {
            SendRefMsg(RM_CHANGENAMECOLOR, 0, 0, 0, 0, "");
        }

        public byte MyColor()
        {
            byte result = DefNameColor;
            if (PKLevel() == 1) result = 251;      // yellow
            if (PKLevel() >= 2) result = 249;      // red
            return result;
        }

        public void DecPKPoint(int point)
        {
            int old = PKLevel();
            PlayerKillingPoint = PlayerKillingPoint - point;
            if (PlayerKillingPoint < 0) PlayerKillingPoint = 0;
            if (old != PKLevel() && old > 0 && old <= 2)
                ChangeNameColor();
        }

        public void CheckTimeOutPkHiterList()
        {
            if (BoIllegalAttack)
            {
                if (GetTickCount() - IllegalAttackTime > 60 * 1000)
                {
                    BoIllegalAttack = false;
                    ChangeNameColor();
                }
            }
        }

        public void DamageHealth(int damage)
        {
            if (BoMagicShield && damage > 0 && WAbil.MP > 0)
            {
                int spdam = Round(damage * 1.5);
                if (WAbil.MP >= spdam)
                {
                    WAbil.MP = unchecked((ushort)(WAbil.MP - spdam));
                    spdam = 0;
                }
                else
                {
                    spdam = spdam - WAbil.MP;
                    WAbil.MP = 0;
                }
                damage = Round(spdam / 1.5);
                HealthSpellChanged();
            }

            if (damage > 0)
            {
                if (WAbil.HP - damage > 0) WAbil.HP = unchecked((ushort)(WAbil.HP - damage));
                else WAbil.HP = 0;
            }
            else
            {
                if (WAbil.HP - damage < WAbil.MaxHP) WAbil.HP = unchecked((ushort)(WAbil.HP - damage));
                else WAbil.HP = WAbil.MaxHP;
            }
        }

        /// <summary>val &gt; 0 扣蓝，val &lt; 0 回蓝。</summary>
        public void DamageSpell(int val)
        {
            if (val > 0)
            {
                if (WAbil.MP - val > 0) WAbil.MP = unchecked((ushort)(WAbil.MP - val));
                else WAbil.MP = 0;
            }
            else
            {
                if (WAbil.MP - val < WAbil.MaxMP) WAbil.MP = unchecked((ushort)(WAbil.MP - val));
                else WAbil.MP = WAbil.MaxMP;
            }
        }
    }
}
