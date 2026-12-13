using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TCreature
    {
        // ------------------------------------------------------------------
        // Initialize（ObjBase.pas 2027）：生物进图后的初始化
        // ------------------------------------------------------------------
        public virtual void Initialize()
        {
            InitValues();

            // 【事实】魔法等级越界（不在 0..3）一律归零
            for (int i = 0; i < MagicList.Count; i++)
            {
                var pum = (TUserMagic)MagicList[i];
                int n = pum.Level;
                if (!(n >= 0 && n <= 3))
                    pum.Level = 0;
            }

            // 能否站上去：站不上（或 Appear 失败）就标记 ErrorOnInit，由调用方重试
            ErrorOnInit = true;
            if (PEnvir.CanWalk(CX, CY, true))
            {
                if (Appear())
                    ErrorOnInit = false;
            }

            CharStatus = GetCharStatus();
            AddBodyLuck(0);
        }

        // ------------------------------------------------------------------
        // TargetInAttackRange（ObjBase.pas 6111）：3×3 内且不同格 → 命中并给出方向
        // ------------------------------------------------------------------
        public bool TargetInAttackRange(TCreature target, out byte targdir)
        {
            targdir = 0;
            if (target == null) return false;

            if (target.CX >= CX - 1 && target.CX <= CX + 1 &&
                target.CY >= CY - 1 && target.CY <= CY + 1 &&
                !(target.CX == CX && target.CY == CY))
            {
                if (target.CX == CX - 1 && target.CY == CY) targdir = DR_LEFT;
                else if (target.CX == CX + 1 && target.CY == CY) targdir = DR_RIGHT;
                else if (target.CX == CX && target.CY == CY - 1) targdir = DR_UP;
                else if (target.CX == CX && target.CY == CY + 1) targdir = DR_DOWN;
                else if (target.CX == CX - 1 && target.CY == CY - 1) targdir = DR_UPLEFT;
                else if (target.CX == CX + 1 && target.CY == CY - 1) targdir = DR_UPRIGHT;
                else if (target.CX == CX - 1 && target.CY == CY + 1) targdir = DR_DOWNLEFT;
                else if (target.CX == CX + 1 && target.CY == CY + 1) targdir = DR_DOWNRIGHT;
                else targdir = 0;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // CheckMagicSpecialAbility（ObjBase.pas 7343）
        // 【事实】目前只有一条规则：MagicId 28（开血量条）升到 2 级 → 开启血量显示
        // ------------------------------------------------------------------
        public void CheckMagicSpecialAbility(TUserMagic pum)
        {
            if (pum.pDef.Value.MagicId == 28)
            {
                if (pum.Level >= 2)
                    BoAbilSeeHealGauge = true;
            }
        }

        // ------------------------------------------------------------------
        // GetDailyQuest（ObjBase.pas 7353）/ SetDailyQuest（7366）
        // 【事实】日期用「月*31+日」压成一个 word，跨天就视为没有任务
        // ------------------------------------------------------------------
        public int GetDailyQuest()
        {
            var now = DateTime.Now;
            int calcdate = now.Month * 31 + now.Day;

            if (DailyQuestNumber == 0 || DailyQuestGetDate != calcdate)
                return 0;
            return DailyQuestNumber;
        }

        public void SetDailyQuest(int qnumber)
        {
            var now = DateTime.Now;
            DailyQuestNumber = unchecked((ushort)qnumber);
            DailyQuestGetDate = unchecked((ushort)(now.Month * 31 + now.Day));
        }

        // ------------------------------------------------------------------
        // HitHit2（ObjBase.pas 5693）：HitHitEx2 的 RM_HIT 封装
        // ------------------------------------------------------------------
        public void HitHit2(TCreature target, int hitpwr, int magpwr, bool all)
        {
            HitHitEx2(target, RM_HIT, hitpwr, magpwr, all);
        }

        // ------------------------------------------------------------------
        // HitHitEx2（ObjBase.pas 5698）：对目标格上的所有合法目标同时结算
        // 【事实】dam = 物理伤害 + 魔法伤害，>0 才结算；最后广播 rmmsg
        // ------------------------------------------------------------------
        public void HitHitEx2(TCreature target, int rmmsg, int hitpwr, int magpwr, bool all)
        {
            Dir = Globals.GetNextDirection(CX, CY, target.CX, target.CY);

            var list = new TList();
            PEnvir.GetAllCreature(target.CX, target.CY, true, list);

            for (int i = 0; i < list.Count; i++)
            {
                var cret = (TCreature)list[i];
                if (!IsProperTarget(cret)) continue;

                int dam = 0;
                dam += cret.GetHitStruckDamage(this, hitpwr);
                dam += cret.GetMagStruckDamage(this, magpwr);

                if (dam > 0)
                {
                    cret.StruckDamage(dam, this);

                    // 【事实】原代码写的是 SendDelayMsg(TCreature(RM_STRUCK), ...) —— 把消息号
                    // 强转成对象指针当 sender，是个笔误；实际传入的值就是整数 10014。
                    // 这里用 boxed int 还原同样的值语义。
                    cret.SendDelayMsg(unchecked((object)RM_STRUCK), RM_REFMESSAGE, unchecked((ushort)dam),
                                      cret.WAbil.HP, cret.WAbil.MaxHP, ObjectId, "", 200);
                }
            }

            SendRefMsg(unchecked((ushort)rmmsg), Dir, CX, CY, 0, "");
        }

        // ------------------------------------------------------------------
        // Alive（ObjBase.pas 2810）：复活
        // ------------------------------------------------------------------
        public void Alive()
        {
            Death = false;
            SendRefMsg(RM_ALIVE, Dir, CX, CY, 0, "");
        }

        // ------------------------------------------------------------------
        // ChangeLevel（ObjBase.pas 3815）：只改等级，不重算属性
        // 【事实】合法范围 1..40，超出直接忽略
        // ------------------------------------------------------------------
        public void ChangeLevel(int level)
        {
            if (level >= 1 && level <= 40)
                Abil.Level = unchecked((byte)level);
        }

        // ------------------------------------------------------------------
        // GetMyAbility（ObjBase.pas 5019）：Abil + AddAbil 合并后的“当前实际属性”
        // 【事实】DC/MC/SC/AC/MAC 都是 lo/hi 分别相加再 MakeWord；HP/MP 是直接相加
        // ------------------------------------------------------------------
        public TAbility GetMyAbility()
        {
            var r = Abil;
            r.HP = unchecked((ushort)(AddAbil.HP + Abil.HP));
            r.MP = unchecked((ushort)(AddAbil.MP + Abil.MP));
            r.AC = MakeWord(unchecked((byte)(LoByte(AddAbil.AC) + LoByte(Abil.AC))),
                            unchecked((byte)(HiByte(AddAbil.AC) + HiByte(Abil.AC))));
            r.MAC = MakeWord(unchecked((byte)(LoByte(AddAbil.MAC) + LoByte(Abil.MAC))),
                             unchecked((byte)(HiByte(AddAbil.MAC) + HiByte(Abil.MAC))));
            r.DC = MakeWord(unchecked((byte)(LoByte(AddAbil.DC) + LoByte(Abil.DC))),
                            unchecked((byte)(HiByte(AddAbil.DC) + HiByte(Abil.DC))));
            r.MC = MakeWord(unchecked((byte)(LoByte(AddAbil.MC) + LoByte(Abil.MC))),
                            unchecked((byte)(HiByte(AddAbil.MC) + HiByte(Abil.MC))));
            r.SC = MakeWord(unchecked((byte)(LoByte(AddAbil.SC) + LoByte(Abil.SC))),
                            unchecked((byte)(HiByte(AddAbil.SC) + HiByte(Abil.SC))));
            return r;
        }

        // ------------------------------------------------------------------
        // UserNameChanged（ObjBase.pas 3872）：广播屏上名字（含称号/行会等拼装）
        // ------------------------------------------------------------------
        public void UserNameChanged()
        {
            SendRefMsg(RM_USERNAME, 0, 0, 0, 0, GetUserName());
        }

        // ------------------------------------------------------------------
        // AddPkHiter（ObjBase.pas 2828）
        // 【事实】原代码里维护 PKHiterList 的整段（2843-2860）是注释掉的，
        //         现在只剩「非法攻击」标记：非红名打非红名、且不在战场 → 标记对方
        // ------------------------------------------------------------------
        public void AddPkHiter(TCreature hiter)
        {
            if (PKLevel() < 2 && hiter.PKLevel() < 2)
            {
                if (!PEnvir.FightZone && !PEnvir.Fight3Zone)
                {
                    if (!BoIllegalAttack)
                    {
                        hiter.IllegalAttackTime = GetTickCount();
                        if (!hiter.BoIllegalAttack)
                        {
                            hiter.BoIllegalAttack = true;
                            hiter.ChangeNameColor();
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // ClearPoison（ObjBase.pas 5921）：清掉指定状态位（0..11）
        // ------------------------------------------------------------------
        public void ClearPoison(int poison)
        {
            if (poison >= 0 && poison <= 11)
            {
                int old = CharStatus;
                if (StatusArr[poison] > 0)
                    StatusArr[poison] = 0;

                CharStatus = GetCharStatus();
                if (old != CharStatus)
                    CharStatusChanged();
            }
        }

        // ------------------------------------------------------------------
        // GetBackCret（ObjBase.pas 5946）：背后那只生物
        // ------------------------------------------------------------------
        public TCreature GetBackCret()
        {
            if (Globals.GetBackPosition(this, out int fx, out int fy))
                return PEnvir.GetCreature(fx, fy, true);
            return null;
        }

        // ------------------------------------------------------------------
        // TakeCretBagItems（ObjBase.pas 2364）：把目标背包里的东西全部转给 self
        // 【事实】背包满了就停（AddItem 返回 false），已转走的不回滚
        // ------------------------------------------------------------------
        public bool TakeCretBagItems(TCreature target)
        {
            bool Result = false;

            while (true)
            {
                if (target.ItemList.Count <= 0) break;

                var pu = (TUserItemRef)target.ItemList[0];
                if (!AddItem(pu)) break;

                if (RaceServer == RC_USERHUMAN && this is TUserHuman hum)
                {
                    hum.SendAddItem(pu.Value);
                    Result = true;
                }

                target.ItemList.Delete(0);
            }

            return Result;
        }

        // ------------------------------------------------------------------
        // ApplyMeatQuality（ObjBase.pas 2348）：把「肉」的持久改成尸体剩余肉量
        // 【事实】只处理 StdMode = 40 的物品（肉类的 StdMode）
        // ------------------------------------------------------------------
        public void ApplyMeatQuality()
        {
            for (int i = 0; i < ItemList.Count; i++)
            {
                var pu = (TUserItemRef)ItemList[i];
                var pstd = Globals.GetStdItem?.Invoke(pu.Value.Index);
                if (pstd != null && pstd.Value.StdMode == 40)
                    pu.Value.Dura = unchecked((ushort)MeatQuality);
            }
        }

        // ------------------------------------------------------------------
        // MakeSlave（ObjBase.pas 5983）：按名字造一只宝宝
        // ------------------------------------------------------------------
        public TCreature MakeSlave(string sname, int slevel, int max_slave, int royaltysec)
        {
            TCreature Result = null;

            if (SlaveList.Count < max_slave)
            {
                Globals.GetFrontPosition(this, out int nx, out int ny);
                var mon = Globals.UserEngine.AddCreatureSysop(PEnvir.MapName, nx, ny, sname);
                if (mon != null)
                {
                    mon.Master = this;
                    mon.MasterRoyaltyTime = GetTickCount() + unchecked((uint)royaltysec) * 1000;
                    mon.SlaveMakeLevel = unchecked((byte)slevel);
                    mon.SlaveExpLevel = unchecked((byte)slevel);
                    mon.RecalcAbilitys();

                    if (mon.WAbil.HP < mon.WAbil.MaxHP)
                        mon.WAbil.HP = unchecked((ushort)(mon.WAbil.HP + (mon.WAbil.MaxHP - mon.WAbil.HP) / 2));

                    mon.ChangeNameColor();
                    SlaveList.Add(mon);
                    Result = mon;
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // ApplySlaveLevelAbilitys（ObjBase.pas 3697）：宝宝等级加成
        // ------------------------------------------------------------------
        public void ApplySlaveLevelAbilitys()
        {
            WAbil.DC = MakeWord(LoByte(WAbil.DC), HiByte(Abil.DC));

            int chp;
            if (RaceServer == RC_WHITESKELETON ||
                RaceServer == RC_ELFMON ||
                RaceServer == RC_ELFWARRIORMON)
            {
                WAbil.DC = MakeWord(LoByte(WAbil.DC),
                    unchecked((byte)Round(HiByte(WAbil.DC) + (3 * (0.3 + SlaveExpLevel * 0.1) * SlaveExpLevel))));

                chp = 0;
                chp += Round(Abil.MaxHP * (0.3 + SlaveExpLevel * 0.1)) * SlaveExpLevel;
                // 【事实】原代码这里是 Abil.MaxHP + chp（等于把基础 HP 加了两次）
                chp = Abil.MaxHP + chp;

                WAbil.MaxHP = SlaveExpLevel > 0 ? unchecked((ushort)chp) : Abil.MaxHP;

                WAbil.DC = MakeWord(LoByte(WAbil.DC),
                    unchecked((byte)(HiByte(WAbil.DC) + ExtraAbil[EABIL_DCUP])));
            }
            else
            {
                chp = Abil.MaxHP;
                WAbil.DC = MakeWord(LoByte(WAbil.DC),
                    unchecked((byte)Round(HiByte(WAbil.DC) + (2 * SlaveExpLevel))));

                chp += Round(Abil.MaxHP * 0.15) * SlaveExpLevel;

                WAbil.MaxHP = unchecked((ushort)Math.Min(Round(Abil.MaxHP + 60 * SlaveExpLevel), chp));
                WAbil.MAC = 0;
            }

            AccuracyPoint = 15;
        }

        // ------------------------------------------------------------------
        // ClearAllSlaves（ObjBase.pas 6009）
        // ------------------------------------------------------------------
        public void ClearAllSlaves()
        {
            for (int i = 0; i < SlaveList.Count; i++)
            {
                var c = (TCreature)SlaveList[i];
                if (!c.Death)
                    c.MakeGhost();
            }
        }
    }
}
