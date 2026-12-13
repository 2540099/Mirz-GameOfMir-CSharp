using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// TCreature 消息系统（ObjBase.pas 1241-1490）。
    ///
    /// 【事实】Delphi 用 csObjMsgLock 临界区串行化对 MsgList 的访问，
    /// 并且 GetMem(descptr) 保存描述串的字节副本；C# 用 string 保存，语义等价。
    /// </summary>
    public partial class TCreature
    {
        public void SendFastMsg(TCreature sender, ushort Ident, ushort wparam,
            int lParam1, int lParam2, int lParam3, string str)
        {
            try
            {
                Globals.csObjMsgLock.Enter();
                if (!BoGhost)
                {
                    var pmsg = new TMessageInfoPtr
                    {
                        Ident = Ident,
                        wParam = wparam,
                        lParam1 = lParam1,
                        lParam2 = lParam2,
                        lParam3 = lParam3,
                        sender = sender,
                        descptr = str ?? "",
                    };
                    MsgList.Insert(0, pmsg);
                }
            }
            finally
            {
                Globals.csObjMsgLock.Leave();
            }
        }

        public void SendMsg(TCreature sender, ushort Ident, ushort wparam,
            int lParam1, int lParam2, int lParam3, string str)
        {
            try
            {
                Globals.csObjMsgLock.Enter();
                if (!BoGhost)
                {
                    var pmsg = new TMessageInfoPtr
                    {
                        Ident = Ident,
                        wParam = wparam,
                        lParam1 = lParam1,
                        lParam2 = lParam2,
                        lParam3 = lParam3,
                        deliverytime = 0,
                        sender = sender,
                        descptr = str ?? "",
                    };
                    MsgList.Add(pmsg);
                }
            }
            finally
            {
                Globals.csObjMsgLock.Leave();
            }
        }

        public void SendDelayMsg(object sender, ushort Ident, ushort wparam,
            int lParam1, int lParam2, int lParam3, string str, int delay)
        {
            try
            {
                Globals.csObjMsgLock.Enter();
                if (!BoGhost)
                {
                    var pmsg = new TMessageInfoPtr
                    {
                        Ident = Ident,
                        wParam = wparam,
                        lParam1 = lParam1,
                        lParam2 = lParam2,
                        lParam3 = lParam3,
                        deliverytime = GetTickCount() + (uint)delay,
                        sender = sender,
                        descptr = str ?? "",
                    };
                    MsgList.Add(pmsg);
                }
            }
            finally
            {
                Globals.csObjMsgLock.Leave();
            }
        }

        public void UpdateDelayMsg(TCreature sender, ushort Ident, ushort wparam,
            int lParam1, int lParam2, int lParam3, string str, int delay)
        {
            try
            {
                Globals.csObjMsgLock.Enter();
                int i = 0;
                while (true)
                {
                    if (i >= MsgList.Count) break;
                    if (((TMessageInfoPtr)MsgList[i]).Ident == Ident)
                        MsgList.Delete(i);
                    else
                        i++;
                }
            }
            finally
            {
                Globals.csObjMsgLock.Leave();
            }
            SendDelayMsg(sender, Ident, wparam, lParam1, lParam2, lParam3, str, delay);
        }

        public void UpdateDelayMsgCheckParam1(TCreature sender, ushort Ident, ushort wparam,
            int lParam1, int lParam2, int lParam3, string str, int delay)
        {
            try
            {
                Globals.csObjMsgLock.Enter();
                int i = 0;
                while (true)
                {
                    if (i >= MsgList.Count) break;
                    var p = (TMessageInfoPtr)MsgList[i];
                    if (p.Ident == Ident && p.lParam1 == lParam1)
                        MsgList.Delete(i);
                    else
                        i++;
                }
            }
            finally
            {
                Globals.csObjMsgLock.Leave();
            }
            SendDelayMsg(sender, Ident, wparam, lParam1, lParam2, lParam3, str, delay);
        }

        public void UpdateMsg(TCreature sender, ushort Ident, ushort wparam,
            int lParam1, int lParam2, int lParam3, string str)
        {
            try
            {
                Globals.csObjMsgLock.Enter();
                int i = 0;
                while (true)
                {
                    if (i >= MsgList.Count) break;
                    if (((TMessageInfoPtr)MsgList[i]).Ident == Ident)
                        MsgList.Delete(i);
                    else
                        i++;
                }
            }
            finally
            {
                Globals.csObjMsgLock.Leave();
            }
            SendMsg(sender, Ident, wparam, lParam1, lParam2, lParam3, str);
        }

        public virtual bool GetMsg(out TMessageInfo msg)
        {
            msg = default;
            bool result = false;
            try
            {
                Globals.csObjMsgLock.Enter();
                int n = 0;
                msg.Ident = 0;
                while (MsgList.Count > n)
                {
                    var pmsg = (TMessageInfoPtr)MsgList[n];
                    if (pmsg.deliverytime != 0)
                    {
                        if (GetTickCount() < pmsg.deliverytime)
                        {
                            n++;
                            continue;
                        }
                    }
                    MsgList.Delete(n);
                    msg.Ident = pmsg.Ident;
                    msg.wParam = pmsg.wParam;
                    msg.lParam1 = pmsg.lParam1;
                    msg.lParam2 = pmsg.lParam2;
                    msg.lParam3 = pmsg.lParam3;
                    msg.sender = pmsg.sender;
                    msg.description = pmsg.descptr ?? "";
                    result = true;
                    break;
                }
            }
            finally
            {
                Globals.csObjMsgLock.Leave();
            }
            return result;
        }

        public bool GetMapCreatures(TEnvirnoment penv, int x, int y, int area, TList rlist)
        {
            if (rlist == null) return false;
            try
            {
                int stx = x - area;
                int enx = x + area;
                int sty = y - area;
                int eny = y + area;

                for (int i = stx; i <= enx; i++)
                {
                    for (int j = sty; j <= eny; j++)
                    {
                        if (!penv.GetMapXY(i, j, out int pmi)) continue;
                        ref TMapInfo pm = ref penv.MMap[pmi];
                        if (pm.OBJList == null) continue;

                        for (int k = pm.OBJList.Count - 1; k >= 0; k--)
                        {
                            if (pm.OBJList[k] == null) continue;
                            var thing = (TAThing)pm.OBJList[k];
                            if (thing.Shape == OS_MOVINGOBJECT)
                            {
                                var cret = thing.AObject as TCreature;
                                if (cret != null && !cret.BoGhost)
                                    rlist.Add(cret);
                            }
                        }
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[TCreature] GetMapCreatures exception");
            }
            return true;
        }
    }
}
