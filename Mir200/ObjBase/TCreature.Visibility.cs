using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// TCreature 视野广播与可见对象维护（ObjBase.pas 1495-1686）。
    /// </summary>
    public partial class TCreature
    {
        /// <summary>
        /// procedure TCreature.SendRefMsg;
        /// 向周围 12 格内的对象广播消息；MsgTargetList 做 500ms 缓存。
        /// 【事实】缓存路径不会重新计算位置，只按记录的坐标做一次 11 格校验。
        /// </summary>
        public void SendRefMsg(ushort msg, ushort wparam, int lParam1, int lParam2, int lParam3, string str)
        {
            if (BoSuperviserMode || HideMode) return;

            try
            {
                Globals.csObjMsgLock.Enter();

                if (GetTickCount() - WatchTime >= 500 || MsgTargetList.Count == 0)
                {
                    WatchTime = GetTickCount();
                    MsgTargetList.Clear();

                    int stx = CX - 12;
                    int enx = CX + 12;
                    int sty = CY - 12;
                    int eny = CY + 12;

                    for (int i = stx; i <= enx; i++)
                    {
                        for (int j = sty; j <= eny; j++)
                        {
                            if (!PEnvir.GetMapXY(i, j, out int pmi)) continue;

                            ref TMapInfo pm = ref PEnvir.MMap[pmi];
                            if (pm.OBJList == null) continue;

                            for (int k = pm.OBJList.Count - 1; k >= 0; k--)
                            {
                                if (pm.OBJList[k] == null) continue;
                                var thing = (TAThing)pm.OBJList[k];
                                if (thing.Shape != OS_MOVINGOBJECT) continue;

                                if (GetTickCount() - thing.ATime >= 5 * 60 * 1000)
                                {
                                    // 超时搜索，移除对象
                                    pm.OBJList.Delete(k);
                                    if (pm.OBJList.Count <= 0)
                                    {
                                        pm.OBJList = null;
                                        break;
                                    }
                                    continue;
                                }

                                try
                                {
                                    var cret = thing.AObject as TCreature;
                                    if (cret != null && !cret.BoGhost)
                                    {
                                        if (cret.RaceServer == RC_USERHUMAN)
                                        {
                                            cret.SendMsg(this, msg, wparam, lParam1, lParam2, lParam3, str);
                                            MsgTargetList.AddObject("", cret);   // cashing..
                                        }
                                        else
                                        {
                                            if (cret.WantRefMsg &&
                                                (msg == RM_STRUCK || msg == RM_HEAR || msg == RM_DEATH))
                                            {
                                                cret.SendMsg(this, msg, wparam, lParam1, lParam2, lParam3, str);
                                                MsgTargetList.AddObject("", cret);
                                            }
                                        }
                                    }
                                }
                                catch
                                {
                                    pm.OBJList.Delete(k);
                                    if (pm.OBJList.Count <= 0) pm.OBJList = null;
                                    Globals.MainOutMessage("[Exception] TCreatre.SendRefMsg");
                                    break;
                                }
                            }
                        }
                    }
                }
                else
                {
                    if (MsgTargetList.Count > 0)
                    {
                        for (int i = 0; i < MsgTargetList.Count; i++)
                        {
                            var cret = (TCreature)MsgTargetList.Objects[i];
                            try
                            {
                                if (!cret.BoGhost)
                                {
                                    if (cret.MapName.Value == MapName.Value &&
                                        Math.Abs(cret.CX - CX) <= 11 &&
                                        Math.Abs(cret.CY - CY) <= 11)
                                    {
                                        if (cret.RaceServer == RC_USERHUMAN)
                                        {
                                            cret.SendMsg(this, msg, wparam, lParam1, lParam2, lParam3, str);
                                        }
                                        else
                                        {
                                            if (cret.WantRefMsg &&
                                                (msg == RM_STRUCK || msg == RM_HEAR || msg == RM_DEATH))
                                                cret.SendMsg(this, msg, wparam, lParam1, lParam2, lParam3, str);
                                        }
                                    }
                                }
                            }
                            catch
                            {
                                Globals.MainOutMessage("[Exception] TCreatre.SendRefMsg : Target Wrong :" + UserName.Value);
                                MsgTargetList.Delete(i);
                                break;
                            }
                        }
                    }
                }
            }
            finally
            {
                Globals.csObjMsgLock.Leave();
            }
        }

        /// <summary>procedure TCreature.UpdateVisibleGay (cret: TCreature);</summary>
        public void UpdateVisibleGay(TCreature cret)
        {
            bool flag = false;
            try
            {
                for (int i = 0; i < VisibleActors.Count; i++)
                {
                    var va = (TVisibleActor)VisibleActors[i];
                    if (ReferenceEquals(cret, va.cret))
                    {
                        va.check = 1;      // update
                        flag = true;
                        break;
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[TCreature] UpdateVisibleGay exception");
            }

            try
            {
                if (!flag)
                {
                    var va = new TVisibleActor { check = 2, cret = cret };
                    VisibleActors.Add(va);         // '2' : new
                    if (cret.RaceServer != RC_USERHUMAN && !cret.Death)
                        cret.RefObjCount++;
                }
            }
            catch
            {
                Globals.MainOutMessage("[TCreature] UpdateVisibleGay-2 exception");
            }
        }

        /// <summary>procedure TCreature.UpdateVisibleItems (xx, yy: word; pmi: PTMapItem);</summary>
        public void UpdateVisibleItems(ushort xx, ushort yy, TMapItemRef pmi)
        {
            bool flag = false;
            for (int i = 0; i < VisibleItems.Count; i++)
            {
                var pvitem = (TVisibleItemInfo)VisibleItems[i];
                if (pvitem.Id == pmi.Id)
                {
                    pvitem.check = 1;   // update mark
                    flag = true;
                    break;
                }
            }

            if (!flag)
            {
                var pvitem = new TVisibleItemInfo
                {
                    check = 2,          // new mark
                    x = xx,
                    y = yy,
                    Id = pmi.Id,
                    looks = pmi.Value.Looks,
                };
                pvitem.Name.Value = pmi.Value.Name.Value;
                VisibleItems.Add(pvitem);
            }
        }

        /// <summary>procedure TCreature.UpdateVisibleEvents (xx, yy: integer; mevent: TObject);</summary>
        public void UpdateVisibleEvents(int xx, int yy, object mevent)
        {
            bool flag = false;
            for (int i = 0; i < VisibleEvents.Count; i++)
            {
                var ev = (TEvent)VisibleEvents[i];
                if (ReferenceEquals(ev, mevent))
                {
                    ev.check = 1;       // update mark
                    flag = true;
                    break;
                }
            }

            if (!flag)
            {
                var ev = (TEvent)mevent;
                ev.check = 2;           // new
                ev.X = xx;
                ev.Y = yy;
                VisibleEvents.Add(mevent);
            }
        }
    }
}
