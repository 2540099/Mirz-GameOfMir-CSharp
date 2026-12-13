using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 死亡与掉落（ObjBase.pas 2389-2580, 2581-2809, 2889-2914, 3622-3694, 3999-4009）。
    ///
    /// 【事实】Die 分三段 try/except，与原代码一一对应：
    ///   ① 经验结算（队友分摊 / 奴隶给主人）
    ///   ② PK 判定（红名/行会战/攻城战豁免、正当防卫）
    ///   ③ 掉落（装备/背包/金币）+ 三方战场计分 + 死亡流水日志 + RM_DEATH
    /// </summary>
    public partial class TCreature
    {
        private static readonly string DIE_KILLED =
            Globals.Zh("您杀了人。");   // 您殺了人。
        private static readonly string DIE_BEINGKILLED1 =
            Globals.Zh("[您被");                                     // [您被
        private static readonly string DIE_BEINGKILLED2 =
            Globals.Zh("杀害了。]");             // 殺害了。]
        private static readonly string DIE_GOODDEFENCE =
            Globals.Zh("[您会受到正当防卫的规则保护]"); // [您會受到正當防衛的規則保護]

        private static char BoolToChar(bool flag) => flag ? 'T' : 'F';

        // ------------------------------------------------------------------
        // ClearPkHiterList（2889）
        // ------------------------------------------------------------------
        public void ClearPkHiterList()
        {
            PKHiterList.Clear();
        }

        // ------------------------------------------------------------------
        // IsGoodKilling（2898）
        // ------------------------------------------------------------------
        public bool IsGoodKilling(TCreature target)
        {
            return target.BoIllegalAttack;
        }

        // ------------------------------------------------------------------
        // IncPKPoint（3999）
        // ------------------------------------------------------------------
        public void IncPKPoint(int point)
        {
            int old = PKLevel();
            PlayerKillingPoint = PlayerKillingPoint + point;
            if (old != PKLevel() && PKLevel() <= 2)
                ChangeNameColor();
        }

        // ------------------------------------------------------------------
        // CalcGetExp（3622）
        // ------------------------------------------------------------------
        public int CalcGetExp(int targlevel, int targhp)
        {
            int Result;
            if (Abil.Level < targlevel + 10) Result = targhp;
            else Result = targhp - Round((targhp / 15.0) * (Abil.Level - (targlevel + 10)));
            if (Result <= 0) Result = 1;
            return Result;
        }

        // ------------------------------------------------------------------
        // GainExp（3630）：组队时按等级分摊
        // ------------------------------------------------------------------
        public void GainExp(uint exp)
        {
            try
            {
                if (GroupOwner != null)
                {
                    double[] bonus = { 1, 1.2, 1.3, 1.4, 1.5, 1.6, 1.7, 1.8, 1.9, 2, 2.1, 2.2 };
                    int sumlv = 0;
                    int n = 0;

                    for (int i = 0; i < GroupOwner.GroupMembers.Count; i++)
                    {
                        var cret = (TCreature)GroupOwner.GroupMembers.Objects[i];
                        if (cret == null) continue;
                        if (!cret.Death && PEnvir == cret.PEnvir &&
                            Math.Abs(CX - cret.CX) <= 12 && Math.Abs(CY - cret.CY) <= 12)
                        {
                            sumlv += cret.Abil.Level;
                            n++;
                        }
                    }

                    if (sumlv > 0 && n > 1)
                    {
                        uint dexp = 0;
                        if (n >= 0 && n <= GROUPMAX)
                            dexp = (uint)Round(exp * bonus[n]);

                        for (int i = 0; i < GroupOwner.GroupMembers.Count; i++)
                        {
                            var cret = (TCreature)GroupOwner.GroupMembers.Objects[i];
                            if (cret == null) continue;
                            if (!cret.Death && PEnvir == cret.PEnvir &&
                                Math.Abs(CX - cret.CX) <= 12 && Math.Abs(CY - cret.CY) <= 12)
                            {
                                uint iexp = (uint)Round(dexp / (double)sumlv * cret.Abil.Level);
                                if (iexp > exp) iexp = exp;
                                cret.WinExp(iexp);
                            }
                        }
                    }
                    else
                    {
                        WinExp(exp);
                    }
                }
                else
                {
                    WinExp(exp);
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.GainExp");
            }
        }

        // ------------------------------------------------------------------
        // GainSlaveExp（3671）
        // ------------------------------------------------------------------
        public void GainSlaveExp(int exp)
        {
            int NextExp()
            {
                int[] slaveupexp = { 0, 0, 50, 100, 200, 300, 600 };
                int more = SlaveExpLevel <= 6 ? slaveupexp[SlaveExpLevel] : 0;
                return 100 + (Abil.Level * 15) + more;
            }

            SlaveExp = SlaveExp + exp;
            if (SlaveExp > NextExp())
            {
                SlaveExp = SlaveExp - NextExp();
                if (SlaveExpLevel < (SlaveMakeLevel * 2 + 1))
                {
                    SlaveExpLevel++;
                    RecalcAbilitys();
                    ChangeNameColor();
                }
            }
        }

        // ------------------------------------------------------------------
        // ScatterBagItems（2389）
        // ------------------------------------------------------------------
        public void ScatterBagItems(object itemownership)
        {
            TStringList dellist = null;

            bool boDropall = true;
            int dropwide;
            if (RaceServer == RC_USERHUMAN)
            {
                dropwide = 2;
                if (PKLevel() < 2) boDropall = false;     // 白名只掉 1/3
            }
            else
            {
                dropwide = 3;
            }

            try
            {
                for (int i = ItemList.Count - 1; i >= 0; i--)
                {
                    var pu = (TUserItemRef)ItemList[i];
                    TStdItem? pstd = Globals.GetStdItem?.Invoke(pu.Value.Index);
                    int rnd = Random(3);

                    if (BoTaiwanEventUser)
                    {
                        // 台湾活动物品必掉
                        if (pstd != null && pstd.Value.StdMode == TAIWANEVENTITEM)
                        {
                            if (DropItemDown(pu.Value, dropwide, true, itemownership, this))
                            {
                                if (RaceServer == RC_USERHUMAN)
                                    (dellist ??= new TStringList()).AddObject(Globals.GetStdItemName(pu.Value.Index), pu.Value.MakeIndex);
                                ItemList.Delete(i);
                            }
                        }
                    }
                    else
                    {
                        if (rnd == 0 || boDropall)
                        {
                            if (DropItemDown(pu.Value, dropwide, true, itemownership, this))
                            {
                                if (RaceServer == RC_USERHUMAN)
                                    (dellist ??= new TStringList()).AddObject(Globals.GetStdItemName(pu.Value.Index), pu.Value.MakeIndex);
                                ItemList.Delete(i);
                            }
                        }
                    }
                }

                if (dellist != null)
                    SendMsg(this, RM_DELITEMS, 0, TUserHuman.RegisterDelItemsList(dellist), 0, 0, "");
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.ScatterBagItems");
            }
        }

        // ------------------------------------------------------------------
        // ScatterGolds（2490）：每次最多 2000，最多 17 次
        // ------------------------------------------------------------------
        public void ScatterGolds(object itemownership)
        {
            const int dropmax = 2000;
            if (Gold <= 0) return;

            for (int i = 0; i <= 16; i++)
            {
                int ngold;
                if (Gold > dropmax)
                {
                    ngold = dropmax;
                    Gold = Gold - dropmax;
                }
                else
                {
                    ngold = Gold;
                    Gold = 0;
                }

                if (ngold > 0)
                {
                    if (!DropGoldDown(ngold, true, itemownership, this))
                    {
                        Gold = Gold + ngold;
                        break;
                    }
                }
                else break;
            }
            GoldChanged();
        }

        // ------------------------------------------------------------------
        // DropUseItems（2516）
        // ------------------------------------------------------------------
        public void DropUseItems(object itemownership)
        {
            TStringList dellist = null;

            try
            {
                // 旧版装备（BoOldVersionUser_Italy）不参与死亡爆装
                if (RaceServer == RC_USERHUMAN && !BoOldVersionUser_Italy)
                {
                    for (int i = 0; i <= 12; i++)
                    {
                        TStdItem? ps = Globals.GetStdItem?.Invoke(UseItems[i].Value.Index);
                        if (ps == null) continue;

                        if ((ps.Value.ItemDesc & IDC_DIEANDBREAK) != 0)
                        {
                            (dellist ??= new TStringList()).AddObject("", UseItems[i].Value.MakeIndex);

                            Globals.AddUserLog("16\t" +
                                               MapName.Value + "\t" +
                                               DelphiString.IntToStr(CX) + "\t" +
                                               DelphiString.IntToStr(CY) + "\t" +
                                               UserName.Value + "\t" +
                                               ps.Value.Name.Value + "\t" +
                                               DelphiString.IntToStr(UseItems[i].Value.MakeIndex) + "\t" +
                                               DelphiString.IntToStr(RaceServer == RC_USERHUMAN ? 1 : 0) + "\t0");

                            UseItems[i].Value.Index = 0;
                        }
                    }
                }

                int ran = PKLevel() > 2 ? 15 : 30;

                for (int i = 0; i <= 12; i++)
                {
                    if (Random(ran) != 0) continue;
                    if (DropItemDown(UseItems[i].Value, 2, true, itemownership, this))
                    {
                        TStdItem? ps = Globals.GetStdItem?.Invoke(UseItems[i].Value.Index);
                        if (ps != null)
                        {
                            if ((ps.Value.ItemDesc & IDC_NEVERLOSE) == 0)
                            {
                                if (RaceServer == RC_USERHUMAN)
                                    (dellist ??= new TStringList()).AddObject(
                                        Globals.GetStdItemName(UseItems[i].Value.Index), UseItems[i].Value.MakeIndex);
                                UseItems[i].Value.Index = 0;
                            }
                        }
                    }
                }

                if (dellist != null)
                    SendMsg(this, RM_DELITEMS, 0, TUserHuman.RegisterDelItemsList(dellist), 0, 0, "");
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.DropUseItems");
            }
        }

        // ------------------------------------------------------------------
        // Die（2581）
        // ------------------------------------------------------------------
        public virtual void Die()
        {
            if (NeverDie) return;

            Death = true;
            DeathTime = GetTickCount();
            ClearPkHiterList();

            if (Master != null)
            {
                ExpHiter = null;
                LastHiter = null;
            }

            IncSpell = 0;
            IncHealth = 0;
            IncHealing = 0;

            // ---- ① 经验结算 ----
            try
            {
                if (RaceServer != RC_USERHUMAN && LastHiter != null)
                {
                    if (ExpHiter != null)
                    {
                        if (ExpHiter.RaceServer == RC_USERHUMAN)
                        {
                            int exp = ExpHiter.CalcGetExp(Abil.Level, FightExp);
                            if (!Globals.BoVentureServer)
                                ExpHiter.GainExp((uint)exp);

                            // 任务 NPC 回调
                            if (PEnvir.HasMapQuest())
                            {
                                if (ExpHiter.GroupOwner != null)
                                {
                                    for (int i = 0; i < ExpHiter.GroupOwner.GroupMembers.Count; i++)
                                    {
                                        var cret = (TCreature)ExpHiter.GroupOwner.GroupMembers.Objects[i];
                                        if (cret == null) continue;
                                        if (!cret.Death &&
                                            ExpHiter.PEnvir == cret.PEnvir &&
                                            Math.Abs(ExpHiter.CX - cret.CX) <= 12 &&
                                            Math.Abs(ExpHiter.CY - cret.CY) <= 12)
                                        {
                                            bool bogroupcall = !ReferenceEquals(cret, ExpHiter);
                                            object qnpc = PEnvir.GetMapQuest(cret, UserName.Value, "", bogroupcall);
                                            if (qnpc != null) Globals.QuestNpcUserCall?.Invoke(qnpc, cret);
                                        }
                                    }
                                }
                                else
                                {
                                    object qnpc = PEnvir.GetMapQuest(ExpHiter, UserName.Value, "", false);
                                    if (qnpc != null) Globals.QuestNpcUserCall?.Invoke(qnpc, ExpHiter);
                                }
                            }
                        }
                        else if (ExpHiter.Master != null)
                        {
                            ExpHiter.GainSlaveExp(Abil.Level);

                            int exp = ExpHiter.Master.CalcGetExp(Abil.Level, FightExp);
                            if (!Globals.BoVentureServer)
                                ExpHiter.Master.GainExp((uint)exp);
                        }
                    }
                    else if (LastHiter.RaceServer == RC_USERHUMAN)
                    {
                        int exp = LastHiter.CalcGetExp(Abil.Level, FightExp);
                        if (!Globals.BoVentureServer)
                            LastHiter.GainExp((uint)exp);
                    }
                }
                Master = null;
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.Die 1");
            }

            // ---- ② PK 判定 ----
            try
            {
                bool boBadKill = false;

                if (!Globals.BoVentureServer && !PEnvir.FightZone && !PEnvir.Fight3Zone)
                {
                    if (RaceServer == RC_USERHUMAN && LastHiter != null && PKLevel() < 2)
                    {
                        if (LastHiter.RaceServer == RC_USERHUMAN)
                        {
                            boBadKill = true;
                            if (BoTaiwanEventUser) boBadKill = false;
                        }

                        if (LastHiter.Master != null && LastHiter.Master.RaceServer == RC_USERHUMAN)
                        {
                            LastHiter = LastHiter.Master;
                            boBadKill = true;
                        }
                    }
                }

                if (boBadKill && LastHiter != null)
                {
                    bool guildwarkill = false;

                    if (MyGuild != null && LastHiter.MyGuild != null)
                    {
                        if (Globals.GetGuildRelation(this, LastHiter) == 2)
                            guildwarkill = true;
                    }

                    if (Globals.IsCastleUnderAttack(this))
                    {
                        if (BoInFreePKArea || Globals.IsCastleWarArea(this, PEnvir))
                            guildwarkill = true;
                    }

                    if (!guildwarkill)
                    {
                        if (!LastHiter.IsGoodKilling(this))
                        {
                            LastHiter.IncPKPoint(100);
                            LastHiter.SysMsg(DIE_KILLED, 0);
                            SysMsg(DIE_BEINGKILLED1 + LastHiter.UserName.Value + DIE_BEINGKILLED2, 0);

                            LastHiter.AddBodyLuck(-500);

                            if (PKLevel() < 1)
                            {
                                if (Random(5) == 0)
                                    LastHiter.MakeWeaponUnlock();
                            }
                        }
                        else
                        {
                            LastHiter.SysMsg(DIE_GOODDEFENCE, 1);
                        }
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.Die 2");
            }

            // ---- ③ 掉落 / 计分 / 日志 / 广播 ----
            try
            {
                if (!PEnvir.FightZone && !PEnvir.Fight3Zone && !BoAnimal)
                {
                    TCreature ehiter = ExpHiter;
                    if (ExpHiter != null && ExpHiter.Master != null)
                        ehiter = ExpHiter.Master;

                    if (RaceServer != RC_USERHUMAN)
                    {
                        DropUseItems(ehiter);
                        if (Master == null && !BoNoItem)
                            ScatterBagItems(ehiter);
                        if (RaceServer >= RC_ANIMAL && Master == null && !BoNoItem)
                            ScatterGolds(ehiter);
                    }
                    else
                    {
                        if (ehiter != null)
                        {
                            if (ehiter.RaceServer != RC_USERHUMAN)
                                DropUseItems(null);
                        }
                        else
                        {
                            DropUseItems(null);
                        }

                        ScatterBagItems(null);

                        AddBodyLuck(-((MAXLEVEL - 1) - ((MAXLEVEL - 1) - Abil.Level * 5)));
                    }
                }

                if (PEnvir.Fight3Zone)
                {
                    FightZoneDieCount++;
                    Globals.OnFight3ZoneDeath?.Invoke(this, LastHiter);
                }

                if (RaceServer == RC_USERHUMAN)
                {
                    string str;
                    if (LastHiter != null)
                    {
                        str = LastHiter.RaceServer == RC_USERHUMAN
                            ? LastHiter.UserName.Value
                            : "#" + LastHiter.UserName.Value;
                    }
                    else
                    {
                        str = "######";
                    }

                    Globals.AddUserLog("19\t" +
                                       MapName.Value + "\t" +
                                       DelphiString.IntToStr(CX) + "\t" +
                                       DelphiString.IntToStr(CY) + "\t" +
                                       UserName.Value + "\t" +
                                       "FZ-" + BoolToChar(PEnvir.FightZone) + "_F3-" + BoolToChar(PEnvir.Fight3Zone) + "\t" +
                                       "0\t1\t" + str);
                }

                SendRefMsg(RM_DEATH, Dir, CX, CY, 1, "");
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.Die 3");
            }
        }
    }
}
