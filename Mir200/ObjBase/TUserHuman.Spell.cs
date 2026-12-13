using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TUserHuman
    {
        // ------------------------------------------------------------------
        // SpellXY（ObjBase.pas 9383）：CM_SPELL 的入口
        //
        // 三个职责：
        //   1. 施法节流（SpellTimeOverCount / LatestSpellDelay）
        //   2. 五种「开关型」剑术技能（长刺/半月/烈火/突刺/十字）
        //   3. 其余全部交给 TCreature.DoSpell → TMagicManager.SpellNow
        // ------------------------------------------------------------------
        public bool SpellXY(int magid, int targetx, int targety, int targcret)
        {
            bool Result = false;

            // 【事实】中毒麻痹（POISON_STONE）期间不能施法
            if (StatusArr[POISON_STONE] != 0)
                return false;

            if (GetTickCount() - LatestSpellTime > unchecked((uint)LatestSpellDelay))
                SpellTimeOverCount = 0;
            else
                SpellTimeOverCount++;

            if (SpellTimeOverCount < 2)
            {
                SpellTick -= 450;
                if (SpellTick < 0) SpellTick = 0;

                var pum = GetMagic(magid);
                if (pum != null)
                {
                    if (Globals.MagicMan.IsSwordSkill(pum.MagicId))
                        LatestSpellDelay = 0;                      // 剑术不设延迟
                    else
                        LatestSpellDelay = pum.pDef.Value.DelayTime + 800;

                    LatestSpellTime = GetTickCount();

                    switch (pum.MagicId)
                    {
                        case SWD_LONGHIT:                              // 长刺
                            if (PLongHitSkill != null)
                            {
                                if (!BoAllowLongHit)
                                {
                                    SetAllowLongHit(true);
                                    SendSocket(null, "+LNG");
                                }
                                else
                                {
                                    SetAllowLongHit(false);
                                    SendSocket(null, "+ULNG");
                                }
                            }
                            Result = true;
                            break;

                        case SWD_WIDEHIT:                              // 半月弯刀
                            if (PWideHitSkill != null)
                            {
                                if (!BoAllowWideHit)
                                {
                                    if (BoAllowCrossHit)
                                    {
                                        SetAllowCrossHit(false);
                                        SendSocket(null, "+UCRS");
                                    }
                                    SetAllowWideHit(true);
                                    SendSocket(null, "+WID");
                                }
                                else
                                {
                                    SetAllowWideHit(false);
                                    SendSocket(null, "+UWID");
                                }
                            }
                            Result = true;
                            break;

                        case SWD_FIREHIT:                              // 烈火剑法
                            if (PFireHitSkill != null)
                            {
                                if (SetAllowFireHit())
                                {
                                    int spell = GetSpellPoint(pum);
                                    if (WAbil.MP >= spell)
                                    {
                                        if (spell > 0)
                                        {
                                            DamageSpell(spell);
                                            HealthSpellChanged();
                                        }
                                        SendSocket(null, "+FIR");
                                    }
                                }
                                Result = true;
                            }
                            break;

                        case SWD_RUSHRUSH:                             // 突刺（野蛮冲撞）
                            Result = true;
                            if (GetTickCount() - LatestRushRushTime > 3000)
                            {
                                LatestRushRushTime = GetTickCount();
                                Dir = unchecked((byte)targetx);        // wParam 里放的是方向

                                int spell = GetSpellPoint(pum);
                                if (spell > 0)
                                {
                                    if (WAbil.MP >= spell)
                                    {
                                        DamageSpell(spell);
                                        HealthSpellChanged();
                                    }
                                    else return true;                  // 【事实】原代码 exit 时 Result 已是 TRUE
                                }

                                if (CharRushRush(Dir, pum.Level))
                                {
                                    if (pum.Level < 3)
                                    {
                                        if (Abil.Level >= pum.pDef.Value.NeedLevelAt(pum.Level))
                                        {
                                            TrainSkill(pum, 1 + Random(3));
                                            if (!CheckMagicLevelup(pum))
                                                SendDelayMsg(this, RM_MAGIC_LVEXP, 0,
                                                            pum.pDef.Value.MagicId, pum.Level,
                                                            pum.CurTrain, "", 1000);
                                        }
                                    }
                                }
                            }
                            break;

                        case SWD_CROSSHIT:                             // 十字斩
                            if (PCrossHitSkill != null)
                            {
                                if (!BoAllowCrossHit)
                                {
                                    if (BoAllowWideHit)
                                    {
                                        SetAllowWideHit(false);
                                        SendSocket(null, "+UWID");
                                    }
                                    SetAllowCrossHit(true);
                                    SendSocket(null, "+CRS");
                                }
                                else
                                {
                                    SetAllowCrossHit(false);
                                    SendSocket(null, "+UCRS");
                                }
                            }
                            Result = true;
                            break;

                        default:
                            {
                                int ndir = Globals.GetNextDirection(CX, CY, targetx, targety);
                                Dir = unchecked((byte)ndir);

                                TCreature targ = null;
                                var targCret = TCreature.FromId(targcret);
                                if (targCret != null && CretInNearXY(targCret, targetx, targety))
                                {
                                    targ = targCret;
                                    targetx = targ.CX;
                                    targety = targ.CY;
                                }

                                if (!DoSpell(pum, targetx, targety, targ))
                                    SendRefMsg(RM_MAGICFIRE_FAIL, 0, 0, 0, 0, "");

                                Result = true;
                            }
                            break;
                    }
                }
            }
            else
            {
                // 连续超频施法：剑术直接忽略，其余按外挂计时器处理
                var pum = GetMagic(magid);
                if (pum != null && Globals.MagicMan.IsSwordSkill(pum.MagicId))
                {
                    SpellTimeOverCount = 0;
                    return false;
                }

                LatestSpellTime = GetTickCount();

                SpeedHackTimerOverCount++;
                if (SpeedHackTimerOverCount > 8)
                    EmergencyClose = true;

                if (BoViewHackCode)
                    Globals.MainOutMessage?.Invoke("[11001-Mag] " + UserName.Value + " " +
                                                   DateTime.Now.ToString("HH:mm:ss"));
            }

            return Result;
        }
    }
}
