using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// 经验/升级/吃药（ObjBase.pas 2958, 3737-3813, 6939-7082）。
    ///
    /// 【事实】EatItem 的三个分支对应 StdMode：
    ///   0 = 药品（按 Shape 细分）、1 = 卷轴类、2 = 食物、3 = 特殊药/书。
    /// UseScroll（3127，约 200 行，处理各种卷轴 Shape）见 TCreature.Scroll.cs；
    /// StdMode=3 的 default 分支直接调用它。
    /// </summary>
    public partial class TCreature
    {
        // ---- Big5 字面量（按 Latin-1 映射，与原 .pas 字节一致）----
        private static readonly string SJ_MSGW =
            Globals.Zh("在这里您无法使用。"); // 在這裡您無法使用。
        private static readonly string SJ_SEC =
            Globals.Zh("秒");                                                   // 秒
        private static readonly string SJ_DCUP =
            Globals.Zh("攻击力瞬间提高"); // 攻擊力瞬間提高
        private static readonly string SJ_MCUP =
            Globals.Zh("魔力瞬间提高");             // 魔力瞬間提高
        private static readonly string SJ_SCUP =
            Globals.Zh("精神力瞬间提高"); // 精神力瞬間提高
        private static readonly string SJ_HITSPEED =
            Globals.Zh("敏捷度瞬间提高"); // 敏捷度瞬間提高
        private static readonly string SJ_HPUP =
            Globals.Zh("体力值瞬间提高"); // 體力值瞬間提高
        private static readonly string SJ_MPUP =
            Globals.Zh("魔法值瞬间提高"); // 魔法值瞬間提高

        // ------------------------------------------------------------------
        // IncHealthSpell（2958）
        // ------------------------------------------------------------------
        public void IncHealthSpell(int hp, int mp)
        {
            if (hp >= 0 && mp >= 0)
            {
                if (WAbil.HP + hp < WAbil.MaxHP)
                    WAbil.HP = unchecked((ushort)(WAbil.HP + hp));
                else
                    WAbil.HP = WAbil.MaxHP;

                if (WAbil.MP + mp < WAbil.MaxMP)
                    WAbil.MP = unchecked((ushort)(WAbil.MP + mp));
                else
                    WAbil.MP = WAbil.MaxMP;

                HealthSpellChanged();
            }
        }

        // ------------------------------------------------------------------
        // GetNextLevelExp（3809）
        // ------------------------------------------------------------------
        public uint GetNextLevelExp(int lv)
        {
            if (lv >= 1 && lv <= MAXLEVEL) return NEEDEXPS[lv];
            return 0xFFFFFFFF;
        }

        // ------------------------------------------------------------------
        // AddBodyLuck（4023）
        // ------------------------------------------------------------------
        public void AddBodyLuck(double r)
        {
            if (r > 0 && BodyLuck < 5 * BODYLUCKUNIT)
                BodyLuck = BodyLuck + r;
            if (r < 0 && BodyLuck > -(5 * BODYLUCKUNIT))
                BodyLuck = BodyLuck + r;

            int n = (int)(BodyLuck / BODYLUCKUNIT);     // Trunc
            if (n > 5) n = 5;
            if (n < -10) n = -10;
            BodyLuckLevel = n;
        }

        // ------------------------------------------------------------------
        // HasLevelUp（3775，非 FOR_ABIL_POINT 分支）
        // ------------------------------------------------------------------
        public void HasLevelUp(int prevlevel)
        {
            Abil.MaxExp = GetNextLevelExp(Abil.Level);
            RecalcLevelAbilitys();
            RecalcAbilitys();
            SendMsg(this, RM_LEVELUP, 0, (int)Abil.Exp, 0, 0, "");
        }

        // ------------------------------------------------------------------
        // WinExp（3737）
        // ------------------------------------------------------------------
        public void WinExp(uint exp)
        {
            if (exp >= 60000) exp = 60000;

            if (Globals.BoTestServer)
                Abil.Exp = Abil.Exp + exp + exp;
            else
                Abil.Exp = Abil.Exp + exp;

            AddBodyLuck(exp * 0.002);

            if (Globals.BoTestServer)
                SendMsg(this, RM_WINEXP, 0, (int)(exp + exp), 0, 0, "");
            else
                SendMsg(this, RM_WINEXP, 0, (int)exp, 0, 0, "");

            if (Abil.Exp >= Abil.MaxExp)
            {
                Abil.Exp = Abil.Exp - Abil.MaxExp;
                Abil.Level = unchecked((byte)(Abil.Level + 1));
                HasLevelUp(Abil.Level - 1);
                AddBodyLuck(100);

                Globals.AddUserLog("12\t" +
                                   MapName + "\t" +
                                   DelphiString.IntToStr(Abil.Level) + "\t" +
                                   DelphiString.IntToStr((int)Abil.Exp) + "\t" +
                                   UserName + "\t" +
                                   "0\t0\t1\t0");

                IncHealthSpell(2000, 2000);
            }
        }

        // ------------------------------------------------------------------
        // EatItem（6939）
        // ------------------------------------------------------------------
        public bool EatItem(TStdItem std, TUserItemRef pu)
        {
            bool result = false;

            if (PEnvir.NoDrug)
            {
                SysMsg(SJ_MSGW, 0);
                return false;
            }

            switch (std.StdMode)
            {
                case 0:                                   // 药品
                    switch (std.Shape)
                    {
                        case FASTFILL_ITEM:
                            IncHealthSpell(std.AC, std.MAC);
                            result = true;
                            break;

                        case FREE_UNKNOWN_ITEM:
                            BoNextTimeFreeCurseItem = true;
                            result = true;
                            break;

                        default:
                            if (IncHealth + std.AC < 500 && std.AC > 0)
                                IncHealth = IncHealth + std.AC;
                            if (IncSpell + std.MAC < 500 && std.MAC > 0)
                                IncSpell = IncSpell + std.MAC;
                            result = true;
                            break;
                    }
                    break;

                case 1:                                   // 卷轴
                    result = true;
                    break;

                case 2:                                   // 食物
                    result = true;
                    break;

                case 3:                                   // 特殊药 / 书
                    switch (std.Shape)
                    {
                        case INSTANTABILUP_DRUG:
                            {
                                bool boneedrecalc = false;

                                if (LoByte(std.DC) > 0)
                                {
                                    ExtraAbil[EABIL_DCUP] = LoByte(std.DC);
                                    ExtraAbilTimes[EABIL_DCUP] = GetTickCount() + (uint)(HiByte(std.MAC) * 1000);
                                    SysMsg(SJ_DCUP + DelphiString.IntToStr(HiByte(std.MAC)) + SJ_SEC, 1);
                                    boneedrecalc = true;
                                }
                                if (LoByte(std.MC) > 0)
                                {
                                    ExtraAbil[EABIL_MCUP] = LoByte(std.MC);
                                    ExtraAbilTimes[EABIL_MCUP] = GetTickCount() + (uint)(HiByte(std.MAC) * 1000);
                                    SysMsg(SJ_MCUP + DelphiString.IntToStr(HiByte(std.MAC)) + SJ_SEC, 1);
                                    boneedrecalc = true;
                                }
                                if (LoByte(std.SC) > 0)
                                {
                                    ExtraAbil[EABIL_SCUP] = LoByte(std.SC);
                                    ExtraAbilTimes[EABIL_SCUP] = GetTickCount() + (uint)(HiByte(std.MAC) * 1000);
                                    SysMsg(SJ_SCUP + DelphiString.IntToStr(HiByte(std.MAC)) + SJ_SEC, 1);
                                    boneedrecalc = true;
                                }
                                if (HiByte(std.AC) > 0)
                                {
                                    ExtraAbil[EABIL_HITSPEEDUP] = HiByte(std.AC);
                                    ExtraAbilTimes[EABIL_HITSPEEDUP] = GetTickCount() + (uint)(HiByte(std.MAC) * 1000);
                                    SysMsg(SJ_HITSPEED + DelphiString.IntToStr(HiByte(std.MAC)) + SJ_SEC, 1);
                                    boneedrecalc = true;
                                }
                                if (LoByte(std.AC) > 0)
                                {
                                    ExtraAbil[EABIL_HPUP] = LoByte(std.AC);
                                    ExtraAbilTimes[EABIL_HPUP] = GetTickCount() + (uint)(HiByte(std.MAC) * 1000);
                                    SysMsg(SJ_HPUP + DelphiString.IntToStr(HiByte(std.MAC)) + SJ_SEC, 1);
                                    boneedrecalc = true;
                                }
                                if (LoByte(std.MAC) > 0)
                                {
                                    ExtraAbil[EABIL_MPUP] = LoByte(std.MAC);
                                    ExtraAbilTimes[EABIL_MPUP] = GetTickCount() + (uint)(HiByte(std.MAC) * 1000);
                                    SysMsg(SJ_MPUP + DelphiString.IntToStr(HiByte(std.MAC)) + SJ_SEC, 1);
                                    boneedrecalc = true;
                                }
                                if (boneedrecalc)
                                {
                                    RecalcAbilitys();
                                    SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
                                }
                                result = true;
                            }
                            break;

                        case INSTANT_EXP_DRUG:
                            WinExp((uint)(LoByte(std.AC) * 100));
                            result = true;
                            break;

                        default:
                            result = UseScroll(std.Shape);
                            break;
                    }
                    break;
            }

            return result;
        }

        // ------------------------------------------------------------------
        // ReadBook（7055）
        // ------------------------------------------------------------------
        public bool ReadBook(TStdItem std)
        {
            TDefMagicRef pdm = Globals.GetDefMagic?.Invoke(std.Name.Value);
            if (pdm == null) return false;

            if (IsMyMagic(pdm.Value.MagicId)) return false;

            if ((pdm.Value.Job == 99 || pdm.Value.Job == Job) &&
                Abil.Level >= pdm.Value.NeedLevel0)
            {
                var pum = new TUserMagic
                {
                    pDef = pdm,
                    MagicId = pdm.Value.MagicId,
                    Key = 0,
                    Level = 0,
                    CurTrain = 0,
                };
                MagicList.Add(pum);          // 新学的魔法排在最后
                RecalcAbilitys();
                if (RaceServer == RC_USERHUMAN)
                    ((TUserHuman)this).SendAddMagic(pum);
                return true;
            }

            return false;
        }
    }
}
