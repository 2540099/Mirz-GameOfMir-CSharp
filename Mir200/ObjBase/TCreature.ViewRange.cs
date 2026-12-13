using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// TCreature 视野扫描与外观（ObjBase.pas 1688-2101）。
    /// </summary>
    public partial class TCreature
    {
        /// <summary>
        /// procedure TCreature.SearchViewRange;
        /// 扫描 ViewRange 范围，维护 VisibleActors / VisibleItems / VisibleEvents 的
        /// 0(消失) / 1(保持) / 2(新增) 三态，并向玩家发送 RM_DISAPPEAR/RM_ITEMSHOW 等消息。
        /// </summary>
        public void SearchViewRange()
        {
            if (PEnvir == null)
            {
                Globals.MainOutMessage("nil PEnvir");
                return;
            }

            int down = 0;

            try
            {
                for (int i = 0; i < VisibleItems.Count; i++) ((TVisibleItemInfo)VisibleItems[i]).check = 0;
                for (int i = 0; i < VisibleEvents.Count; i++) ((TEvent)VisibleEvents[i]).check = 0;
                for (int i = 0; i < VisibleActors.Count; i++) ((TVisibleActor)VisibleActors[i]).check = 0;
            }
            catch
            {
                Globals.MainOutMessage("ObjBase SearchViewRange 0");
                KickException();
            }

            int stx = CX - ViewRange;
            int enx = CX + ViewRange;
            int sty = CY - ViewRange;
            int eny = CY + ViewRange;

            // 2003/02/11 SearchView Optimize：夹到地图边界内
            if (stx < 0) stx = 0;
            if (enx > PEnvir.MapWidth - 1) enx = PEnvir.MapWidth - 1;
            if (sty < 0) sty = 0;
            if (eny > PEnvir.MapHeight - 1) eny = PEnvir.MapHeight - 1;

            try
            {
                for (int i = stx; i <= enx; i++)
                {
                    for (int j = sty; j <= eny; j++)
                    {
                        if (!PEnvir.GetMapXY(i, j, out int pmi)) continue;
                        ref TMapInfo pm = ref PEnvir.MMap[pmi];
                        if (pm.OBJList == null) continue;

                        down = 1;
                        int k = 0;
                        while (true)
                        {
                            if (k >= pm.OBJList.Count) break;

                            if (pm.OBJList[k] != null)
                            {
                                var thing = (TAThing)pm.OBJList[k];

                                // {creature}
                                if (thing.Shape == OS_MOVINGOBJECT)
                                {
                                    if (GetTickCount() - thing.ATime >= 10 * 60 * 1000)
                                    {
                                        pm.OBJList.Delete(k);
                                        down = 2;
                                        if (pm.OBJList.Count <= 0)
                                        {
                                            down = 3;
                                            pm.OBJList = null;
                                            break;
                                        }
                                        continue;
                                    }

                                    var cret = thing.AObject as TCreature;
                                    down = 4;
                                    if (cret != null && !cret.BoGhost && !cret.HideMode && !cret.BoSuperviserMode)
                                    {
                                        down = 5;
                                        // 怪物不常驻视野
                                        if (RaceServer < RC_ANIMAL ||
                                            Master != null ||
                                            BoCrazyMode ||
                                            WantRefMsg ||
                                            (cret.Master != null &&
                                             Math.Abs(cret.CX - CX) <= 3 &&
                                             Math.Abs(cret.CY - CY) <= 3) ||
                                            cret.RaceServer == RC_USERHUMAN)
                                            UpdateVisibleGay(cret);
                                    }
                                }

                                if (RaceServer == RC_USERHUMAN)
                                {
                                    // {item}
                                    down = 6;
                                    if (thing.Shape == OS_ITEMOBJECT)
                                    {
                                        down = 7;
                                        if (GetTickCount() - thing.ATime > 60 * 60 * 1000)
                                        {
                                            pm.OBJList.Delete(k);
                                            down = 8;
                                            if (pm.OBJList.Count <= 0)
                                            {
                                                down = 9;
                                                pm.OBJList = null;
                                                break;
                                            }
                                            continue;
                                        }

                                        down = 10;
                                        var pmapitem = (TMapItemRef)thing.AObject;
                                        UpdateVisibleItems((ushort)i, (ushort)j, pmapitem);
                                        if (pmapitem.Value.Ownership != null || pmapitem.Value.Droper != null)
                                        {
                                            if (GetTickCount() - pmapitem.Value.Droptime > ANTI_MUKJA_DELAY)
                                            {
                                                pmapitem.Value.Ownership = null;
                                                pmapitem.Value.Droper = null;
                                            }
                                            else
                                            {
                                                if (pmapitem.Value.Ownership is TCreature o1 && o1.BoGhost)
                                                    pmapitem.Value.Ownership = null;
                                                if (pmapitem.Value.Droper is TCreature o2 && o2.BoGhost)
                                                    pmapitem.Value.Droper = null;
                                            }
                                        }
                                    }

                                    // {event}
                                    down = 11;
                                    if (thing.Shape == OS_EVENTOBJECT)
                                    {
                                        var ev = (TEvent)thing.AObject;
                                        if (ev.Visible)
                                            UpdateVisibleEvents(i, j, ev);
                                    }
                                }
                            }

                            k++;
                        }
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage(UserName.Value + " " + MapName.Value + "," +
                    DelphiString.IntToStr(CX) + "," + DelphiString.IntToStr(CY) +
                    " SearchViewRange 1-" + DelphiString.IntToStr(down));
                KickException();
            }

            try
            {
                int i = 0;
                while (true)
                {
                    if (i >= VisibleActors.Count) break;
                    var pva = (TVisibleActor)VisibleActors[i];

                    if (pva.check == 0)
                    {
                        if (RaceServer == RC_USERHUMAN)
                        {
                            var cret = (TCreature)pva.cret;
                            if (!cret.HideMode)
                                SendMsg(cret, RM_DISAPPEAR, 0, 0, 0, 0, "");
                        }
                        VisibleActors.Delete(i);
                        continue;
                    }
                    else
                    {
                        if (RaceServer == RC_USERHUMAN)
                        {
                            if (pva.check == 2)   // new enterance creature
                            {
                                var cret = (TCreature)pva.cret;
                                if (!ReferenceEquals(cret, this))
                                {
                                    if (cret.Death)
                                    {
                                        if (cret.BoSkeleton)
                                            SendMsg(cret, RM_SKELETON, cret.Dir, cret.CX, cret.CY, 0, "");
                                        else
                                            SendMsg(cret, RM_DEATH, cret.Dir, cret.CX, cret.CY, 0, "");
                                    }
                                    else
                                    {
                                        string uname = cret.GetUserName();
                                        SendMsg(cret, RM_TURN, cret.Dir, cret.CX, cret.CY, 0, uname);
                                        // [常显血条] 怪物进视野现身时主动同步一次当前 HP/MP/MaxHP：
                                        // 现身包（RM_TURN）本身不带血量，客户端拿不到初始最大血量，
                                        // 常显血条的红条会因 MaxHp=0 被跳过。复用 RM_HEALTHSPELLCHANGED 转发链路填血量。
                                        SendMsg(cret, RM_HEALTHSPELLCHANGED, 0,
                                            cret.WAbil.HP, cret.WAbil.MP, cret.WAbil.MaxHP, "");
                                    }
                                }
                            }
                        }
                    }
                    i++;
                }
            }
            catch
            {
                Globals.MainOutMessage(MapName.Value + "," + DelphiString.IntToStr(CX) + "," +
                    DelphiString.IntToStr(CY) + " SearchViewRange 2");
                KickException();
            }

            try
            {
                if (RaceServer == RC_USERHUMAN)
                {
                    int i = 0;
                    while (true)
                    {
                        if (i >= VisibleItems.Count) break;
                        var pvi = (TVisibleItemInfo)VisibleItems[i];
                        if (pvi.check == 0)
                        {
                            SendMsg(this, RM_ITEMHIDE, 0, pvi.Id, pvi.x, pvi.y, "");
                            VisibleItems.Delete(i);
                        }
                        else
                        {
                            if (pvi.check == 2)   // new visible item
                                SendMsg(this, RM_ITEMSHOW, pvi.looks, pvi.Id, pvi.x, pvi.y, pvi.Name.Value);
                            i++;
                        }
                    }

                    i = 0;
                    while (true)
                    {
                        if (i >= VisibleEvents.Count) break;
                        var ev = (TEvent)VisibleEvents[i];
                        if (ev.check == 0)
                        {
                            SendMsg(this, RM_HIDEEVENT, 0, ev.Id, ev.X, ev.Y, "");
                            VisibleEvents.Delete(i);
                            continue;
                        }
                        else
                        {
                            if (ev.check == 2)
                                SendMsg(this, RM_SHOWEVENT, unchecked((ushort)ev.EventType), ev.Id,
                                    MakeLong(ev.X, ev.EventParam), ev.Y, "");
                        }
                        i++;
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage(MapName.Value + "," + DelphiString.IntToStr(CX) + "," +
                    DelphiString.IntToStr(CY) + " SearchViewRange 3");
                KickException();
            }
        }

        // ------------------------------------------------------------------
        public int Feature() => GetRelFeature(null);

        public int GetRelFeature(TCreature who)
        {
            if (RaceServer == RC_USERHUMAN)
            {
                int dress = 0;
                if (UseItems[U_DRESS].Value.Index > 0)
                {
                    var ps = Globals.GetStdItem?.Invoke(UseItems[U_DRESS].Value.Index);
                    if (ps.HasValue) dress = ps.Value.Shape * 2;
                }
                dress += Sex;

                int weapon = 0;
                if (UseItems[U_WEAPON].Value.Index > 0)
                {
                    var ps = Globals.GetStdItem?.Invoke(UseItems[U_WEAPON].Value.Index);
                    if (ps.HasValue) weapon = ps.Value.Shape * 2;
                }
                weapon += Sex;

                int face = Hair * 2 + Sex;
                return MakeFeature(0, (byte)dress, (byte)weapon, (byte)face);
            }
            else
            {
                return MakeFeatureAp(RaceImage, DeathState, Appearance);
            }
        }

        public int GetCharStatus()
        {
            int s = 0;
            for (int i = 0; i <= 11; i++)
            {
                if (StatusArr[i] > 0)
                    s = unchecked((int)((uint)s | (0x80000000u >> i)));
            }
            return s | (CharStatusEx & 0x000FFFFF);
        }

        public void InitValues()
        {
            WAbil = Abil;
        }

        /// <summary>procedure TCreature.Finalize; —— 原文为空实现。</summary>
        public virtual void Finalize1()
        {
        }

        public void FeatureChanged()
        {
            SendRefMsg(RM_FEATURECHANGED, 0, Feature(), 0, 0, "");
        }

        public void CharStatusChanged()
        {
            SendRefMsg(RM_CHARSTATUSCHANGED, (ushort)HitSpeed, CharStatus, 0, 0, "");
        }

        public bool Appear()
        {
            object outofrange = PEnvir.AddToMap(CX, CY, OS_MOVINGOBJECT, this);
            bool result = outofrange != null;
            if (!HideMode)
                SendRefMsg(RM_TURN, Dir, CX, CY, 0, "");
            return result;
        }

        public bool Disappear()
        {
            PEnvir.DeleteFromMap(CX, CY, OS_MOVINGOBJECT, this);
            SendRefMsg(RM_DISAPPEAR, 0, 0, 0, 0, "");
            return true;
        }

        public void KickException()
        {
            if (RaceServer == RC_USERHUMAN)
            {
                MapName.Value = HomeMap.Value;
                CX = HomeX;
                CY = HomeY;
                var hum = (TUserHuman)this;
                hum.EmergencyClose = true;
            }
            else
            {
                Death = true;
                DeathTime = GetTickCount();
                MakeGhost();
            }
        }
    }
}
