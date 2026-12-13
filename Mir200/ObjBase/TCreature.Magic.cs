using System;
using Mir200.Common;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TCreature
    {
        // ------------------------------------------------------------------
        // DoSpell（ObjBase.pas 7091）：扣魔后交给 TMagicManager.SpellNow
        // ------------------------------------------------------------------
        public bool DoSpell(TUserMagic pum, int xx, int yy, TCreature target)
        {
            if (Globals.MagicMan != null && Globals.MagicMan.IsSwordSkill(pum.MagicId))
                return false;

            int spell = GetSpellPoint(pum);
            if (spell > 0)
            {
                if (WAbil.MP >= spell)
                {
                    DamageSpell(spell);
                    HealthSpellChanged();
                }
                else return false;
            }

            return Globals.MagicMan.SpellNow(this, pum, xx, yy, target);
        }

        // ------------------------------------------------------------------
        // MagPassThroughMagic（ObjBase.pas 7116）：直线穿透魔法
        // ------------------------------------------------------------------
        public int MagPassThroughMagic(int sx, int sy, int tx, int ty, int ndir, int magpwr, bool undeadattack)
        {
            int tcount = 0;
            for (int i = 0; i <= 12; i++)
            {
                var cret = PEnvir.GetCreature(sx, sy, true);
                if (cret != null)
                {
                    if (IsProperTarget(cret))
                    {
                        if (cret.AntiMagic <= Random(10))
                        {
                            int acpwr = undeadattack ? Round(magpwr * 1.5) : magpwr;
                            cret.SendDelayMsg(this, RM_MAGSTRUCK, 0, acpwr, 0, 0, "", 600);
                            tcount++;
                        }
                    }
                }

                if (!(Math.Abs(sx - tx) <= 0 && Math.Abs(sy - ty) <= 0))
                {
                    ndir = Globals.GetNextDirection(sx, sy, tx, ty);
                    if (!Globals.GetNextPosition(PEnvir, sx, sy, ndir, 1, out int nsx, out int nsy))
                        break;
                    sx = nsx; sy = nsy;
                }
                else break;
            }
            return tcount;
        }

        // ------------------------------------------------------------------
        // MagCanHitTarget（7148）：判定魔法是否可命中（视线/距离）
        // ------------------------------------------------------------------
        public bool MagCanHitTarget(int sx, int sy, TCreature target)
        {
            if (target == null) return false;

            int olddis = Math.Abs(sx - target.CX) + Math.Abs(sy - target.CY);
            for (int i = 0; i <= 12; i++)
            {
                int ndir = Globals.GetNextDirection(sx, sy, target.CX, target.CY);
                if (!Globals.GetNextPosition(PEnvir, sx, sy, ndir, 1, out int nsx, out int nsy))
                    break;
                sx = nsx; sy = nsy;

                if (!PEnvir.CanFireFly(sx, sy))
                    break;

                if (sx == target.CX && sy == target.CY)
                    return true;

                int dis = Math.Abs(sx - target.CX) + Math.Abs(sy - target.CY);
                if (dis > olddis)
                    return true;
                dis = olddis;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // MagDefenceUp（7175）：物理防御上升
        // ------------------------------------------------------------------
        public bool MagDefenceUp(int sec)
        {
            bool Result = false;
            if (StatusArr[STATE_DEFENCEUP] > 0)
            {
                if (sec > StatusArr[STATE_DEFENCEUP])
                {
                    StatusArr[STATE_DEFENCEUP] = unchecked((ushort)sec);
                    Result = true;
                }
            }
            else
            {
                StatusArr[STATE_DEFENCEUP] = unchecked((ushort)sec);
                Result = true;
            }
            StatusTimes[STATE_DEFENCEUP] = GetTickCount();

            SysMsg(Globals.MSG_DEFENCEUP + Mir200.Compat.DelphiString.IntToStr(sec) + Globals.Zh("秒"), 1);
            RecalcAbilitys();
            SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
            return Result;
        }

        // ------------------------------------------------------------------
        // MagMagDefenceUp（7194）：魔法防御上升
        // ------------------------------------------------------------------
        public bool MagMagDefenceUp(int sec)
        {
            bool Result = false;
            if (StatusArr[STATE_MAGDEFENCEUP] > 0)
            {
                if (sec > StatusArr[STATE_MAGDEFENCEUP])
                {
                    StatusArr[STATE_MAGDEFENCEUP] = unchecked((ushort)sec);
                    Result = true;
                }
            }
            else
            {
                StatusArr[STATE_MAGDEFENCEUP] = unchecked((ushort)sec);
                Result = true;
            }
            StatusTimes[STATE_MAGDEFENCEUP] = GetTickCount();

            SysMsg(Globals.MSG_MAGDEFENCEUP + Mir200.Compat.DelphiString.IntToStr(sec) + Globals.Zh("秒"), 1);
            RecalcAbilitys();
            SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
            return Result;
        }

        // ------------------------------------------------------------------
        // MagBubbleDefenceUp（7213）：魔法盾
        // ------------------------------------------------------------------
        public bool MagBubbleDefenceUp(int mlevel, int sec)
        {
            if (StatusArr[STATE_BUBBLEDEFENCEUP] != 0) return false;

            int old = CharStatus;
            StatusArr[STATE_BUBBLEDEFENCEUP] = unchecked((ushort)sec);
            StatusTimes[STATE_BUBBLEDEFENCEUP] = GetTickCount();
            CharStatus = GetCharStatus();
            if (old != CharStatus)
                CharStatusChanged();
            BoAbilMagBubbleDefence = true;
            MagBubbleDefenceLevel = unchecked((byte)mlevel);
            return true;
        }

        // ------------------------------------------------------------------
        // MagMakeDefenceArea（7244）：范围防御（BoMag=true 为魔法防御）
        // ------------------------------------------------------------------
        public int MagMakeDefenceArea(int xx, int yy, int range, int sec, bool BoMag)
        {
            int tcount = 0;
            int stx = xx - range, enx = xx + range;
            int sty = yy - range, eny = yy + range;

            for (int i = stx; i <= enx; i++)
            {
                for (int j = sty; j <= eny; j++)
                {
                    if (!PEnvir.GetMapXY(i, j, out int pmi)) continue;
                    var pm = PEnvir.MMap[pmi];
                    if (pm.OBJList == null) continue;

                    for (int k = 0; k < pm.OBJList.Count; k++)
                    {
                        var pat = (TAThing)pm.OBJList[k];
                        if (pat.Shape != OS_MOVINGOBJECT) continue;

                        var cret = pat.AObject as TCreature;
                        if (cret == null) continue;
                        if (cret.BoGhost) continue;

                        if (IsProperFriend(cret))
                        {
                            if (!BoMag) cret.MagDefenceUp(sec);
                            else cret.MagMagDefenceUp(sec);
                            tcount++;
                        }
                    }
                }
            }
            return tcount;
        }

        // ------------------------------------------------------------------
        // MagDcUp（7282）：攻击力提升（同时加给宝宝）
        // ------------------------------------------------------------------
        public bool MagDcUp(int sec, bool BoSlaveDCUp)
        {
            int UpDC = ((HiByte(WAbil.SC) - 1) / 5) + 1;
            if (UpDC > 8) UpDC = 8;

            ExtraAbil[EABIL_DCUP] = unchecked((byte)UpDC);
            ExtraAbilTimes[EABIL_DCUP] = GetTickCount() + (uint)(sec * 1000);
            SysMsg(Globals.MSG_DCUP + Mir200.Compat.DelphiString.IntToStr(sec) + Globals.Zh("秒"), 1);

            RecalcAbilitys();
            SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");

            if (SlaveList.Count >= 1)
            {
                for (int i = 0; i < SlaveList.Count; i++)
                {
                    var cret = SlaveList[i] as TCreature;
                    if (cret == null) continue;
                    cret.ExtraAbil[EABIL_DCUP] = unchecked((byte)UpDC);
                    cret.ExtraAbilTimes[EABIL_DCUP] = GetTickCount() + (uint)(sec * 1000);
                    cret.RecalcAbilitys();
                }
            }
            return true;
        }
    }

    public partial class TUserHuman
    {
        // ------------------------------------------------------------------
        // IsReservedMakingSlave（ObjBase.pas 14039）
        // 【事实】2003/06/12 改版后只剩 PrevServerSlaves.Count > 0 判断，
        //        原本扫描 MsgList 找 RM_MAKE_SLAVE 的循环已被注释掉。
        // ------------------------------------------------------------------
        public bool IsReservedMakingSlave => PrevServerSlaves.Count > 0;
    }
}
