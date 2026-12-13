using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    // ======================================================================
    // Event.pas —— 地图事件（矿点 / 石堆 / 神圣战甲术幕 / 火墙）
    // ======================================================================

    public partial class TEvent
    {
        // ------------------------------------------------------------------
        // Create（85）
        // ------------------------------------------------------------------
        public TEvent(TEnvirnoment penv, int ax, int ay, int etype, int etime, bool bovisible)
        {
            OpenStartTime = GetTickCount();
            EventType = etype;
            EventParam = 0;
            ContinueTime = unchecked((uint)etime);
            Visible = bovisible;
            Closed = false;
            PEnvir = penv;
            X = ax;
            Y = ay;
            Active = true;
            Damage = 0;
            OwnCret = null;

            runstart = GetTickCount();
            runtick = 500;

            // 【事实】不可见或没有地图时一律置 Visible := FALSE（不会进对象列表）
            if (PEnvir != null && Visible)
                PEnvir.AddToMap(X, Y, (byte)OS_EVENTOBJECT, this);
            else
                Visible = false;
        }

        // ------------------------------------------------------------------
        // Close（114）
        // ------------------------------------------------------------------
        public void Close()
        {
            CloseTime = GetTickCount();
            if (Visible)
            {
                Visible = false;
                if (PEnvir != null)
                    PEnvir.DeleteFromMap(X, Y, (byte)OS_EVENTOBJECT, this);
                PEnvir = null;
            }
        }

        // ------------------------------------------------------------------
        // Run（125）：超时自动关闭
        // ------------------------------------------------------------------
        public virtual void Run()
        {
            if (GetTickCount() - OpenStartTime > ContinueTime)
            {
                Closed = true;
                Close();
            }
        }
    }

    // ----------------------------------------------------------------------
    // TStoneMineEvent（135）：矿点
    // ----------------------------------------------------------------------
    public class TStoneMineEvent : TEvent
    {
        public int MineCount;
        public int MineFillCount;
        public uint RefillTime;

        public TStoneMineEvent(TEnvirnoment penv, int ax, int ay, int etype)
            : base(penv, ax, ay, etype, 0, false)
        {
            PEnvir.AddToMapMineEvnet(ax, ay, (byte)OS_EVENTOBJECT, this);
            Visible = false;
            MineCount = Random(200);
            RefillTime = GetTickCount();
            Active = false;
            MineFillCount = Random(80);
        }

        public void Refill()
        {
            MineCount = MineFillCount;
            RefillTime = GetTickCount();
        }
    }

    // ----------------------------------------------------------------------
    // TPileStones（155）：石堆（可堆叠）
    // ----------------------------------------------------------------------
    public class TPileStones : TEvent
    {
        // 【事实】原代码把 bovisible 参数丢掉，固定传 TRUE
        public TPileStones(TEnvirnoment penv, int ax, int ay, int etype, int etime, bool bovisible)
            : base(penv, ax, ay, etype, etime, true)
        {
            EventParam = 1;
        }

        public void EnlargePile()
        {
            if (EventParam < 5) EventParam++;
        }
    }

    // ----------------------------------------------------------------------
    // THolyCurtainEvent（170）：神圣战甲术围栏
    // ----------------------------------------------------------------------
    public class THolyCurtainEvent : TEvent
    {
        public THolyCurtainEvent(TEnvirnoment penv, int ax, int ay, int etype, int etime)
            : base(penv, ax, ay, etype, etime, true)
        {
        }
    }

    // ----------------------------------------------------------------------
    // TFireBurnEvent（179）：火墙
    // ----------------------------------------------------------------------
    public class TFireBurnEvent : TEvent
    {
        private uint ticktime;

        public TFireBurnEvent(TCreature user, int ax, int ay, int etype, int etime, int dam)
            : base(user.PEnvir, ax, ay, etype, etime, true)
        {
            Damage = dam;
            OwnCret = user;
        }

        public override void Run()
        {
            if (GetTickCount() - ticktime > 3000)
            {
                ticktime = GetTickCount();

                var list = new TList();
                if (PEnvir != null)
                {
                    PEnvir.GetAllCreature(X, Y, true, list);
                    for (int i = 0; i < list.Count; i++)
                    {
                        var cret = list[i] as TCreature;
                        if (cret != null)
                        {
                            if (OwnCret.IsProperTarget(cret))
                                cret.SendMsg(OwnCret, RM_MAGSTRUCK_MINE, 0, Damage, 0, 0, "");
                        }
                    }
                }
            }

            base.Run();
        }
    }

    // ----------------------------------------------------------------------
    // TEventManager（215）
    // ----------------------------------------------------------------------
    public class TEventManager
    {
        public TList EventList;
        public TList ClosedList;

        public TEventManager()
        {
            EventList = new TList();
            ClosedList = new TList();
        }

        public void AddEvent(TEvent ev)
        {
            EventList.Add(ev);
        }

        public TEvent FindEvent(TEnvirnoment penvir, int x, int y, int evtype)
        {
            for (int i = 0; i < EventList.Count; i++)
            {
                var ev = (TEvent)EventList[i];
                if (ReferenceEquals(ev.PEnvir, penvir) && ev.X == x && ev.Y == y && ev.EventType == evtype)
                    return ev;
            }
            return null;
        }

        public void Run()
        {
            int i = 0;
            while (true)
            {
                if (i >= EventList.Count) break;

                var ev = (TEvent)EventList[i];
                if (ev.Active && GetTickCount() - ev.runstart > ev.runtick)
                {
                    ev.runstart = GetTickCount();
                    ev.Run();
                    if (ev.Closed)
                    {
                        ClosedList.Add(ev);
                        EventList.Delete(i);
                    }
                    else i++;
                }
                else i++;
            }

            // 【事实】原代码删掉一个后立即 break，本帧不会继续清理
            for (i = 0; i < ClosedList.Count; i++)
            {
                if (GetTickCount() - ((TEvent)ClosedList[i]).CloseTime > 5 * 60 * 1000)
                {
                    ClosedList.Delete(i);
                    break;
                }
            }
        }
    }
}
