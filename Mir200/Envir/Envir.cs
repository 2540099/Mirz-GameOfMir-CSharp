using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Common.MudUtil;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    // ----------------------------------------------------------------------
    // Envir.pas 的 type 段
    // ----------------------------------------------------------------------
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TMapHeader
    {
        public ushort Width;
        public ushort Height;
        public ShortString16 Title;
        public TDouble UpdateDate;
        public Bytes20 Reserved;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TMapFileInfo
    {
        public ushort BkImg;
        public ushort MidImg;
        public ushort FrImg;
        public byte DoorIndex;
        public byte DoorOffset;
        public byte AniFrame;
        public byte AniTick;
        public byte Area;
        public byte light;
    }

    /// <summary>TDoorCore：多个格子共享同一个门核心（Delphi 用指针共享）。</summary>
    public class TDoorCore
    {
        public bool DoorOpenState;
        public bool Lock;
        public int LockKey;
        public uint OpenTime;
    }

    public class TDoorInfo
    {
        public int DoorX;
        public int DoorY;
        public int DoorNumber;
        public TDoorCore PCore;
    }

    public class TMapQuestInfo
    {
        public int SetNumber;
        public int Value;
        public string MonName = "";
        public string ItemName = "";
        public bool EnableGroup;
        public object QuestNpc;
    }

    /// <summary>
    /// TEnvirnoment —— Envir.pas 的 1:1 移植。
    ///
    /// 【设计说明】Delphi 的 `var pm: PTMapInfo` 是指向地图格数组元素的指针，
    /// 调用方通过它就地修改格子。C# 改成 out 下标 + `ref TMapInfo pm = ref MMap[idx]`，
    /// 语义等价（不是拷贝）。
    /// </summary>
    public class TEnvirnoment
    {
        public const int MAX_MINIMAP = 65;

        public string MapName = "";
        public string MapTitle = "";
        public TMapInfo[] MMap;              // PTMapInfoArr
        public int MiniMap;
        public int Server;
        public int NeedLevel;
        public int MapWidth;
        public int MapHeight;
        public bool Darkness;
        public bool DayLight;
        public TList DoorList;               // list of TDoorInfo
        public bool BoCanGetItem;
        public bool LawFull;
        public bool FightZone;
        public bool Fight3Zone;
        public bool QuizZone;
        public bool NoReconnect;
        public bool NeedHole;
        public bool NoRecall;
        public bool NoRandomMove;
        public bool NoDrug;
        public int MineMap;
        public bool NoPositionMove;
        public string BackMap = "";
        public object MapQuest;
        public int NeedSetNumber;
        public int NeedSetValue;
        public TList MapQuestList;

        public TEnvirnoment()
        {
            DoorList = new TList();
            MapQuestList = new TList();
        }

        // ------------------------------------------------------------------
        private void ResizeMap(int xsize, int ysize)
        {
            if (xsize > 1 && ysize > 1)
            {
                if (MMap != null)
                {
                    for (int i = 0; i < MapWidth; i++)
                    {
                        for (int j = 0; j < MapHeight; j++)
                        {
                            int idx = i * MapHeight + j;
                            if (MMap[idx].OBJList != null) MMap[idx].OBJList = null;
                        }
                    }
                    MMap = null;
                }
                MapWidth = xsize;
                MapHeight = ysize;
                MMap = new TMapInfo[MapWidth * MapHeight];
            }
        }

        public bool LoadMap(string map)
        {
            if (!File.Exists(Compat.Ansi.RealPath(map))) return false;

            FileStream fs;
            try { fs = new FileStream(Compat.Ansi.RealPath(map), FileMode.Open, FileAccess.Read, FileShare.None); }
            catch { return false; }

            try
            {
                if (!StructIO.Read(fs, out TMapHeader header)) return false;

                MapWidth = header.Width;
                MapHeight = header.Height;
                ResizeMap(MapWidth, MapHeight);

                TMapFileInfo[] mbuf = StructIO.ReadArray<TMapFileInfo>(fs, MapWidth * MapHeight);

                for (int i = 0; i < MapWidth; i++)
                {
                    int h = i * MapHeight;
                    for (int j = 0; j < MapHeight; j++)
                    {
                        if ((mbuf[h + j].BkImg & 0x8000) != 0)
                        {
                            ref TMapInfo pm = ref MMap[h + j];
                            pm.MoveAttr = 1;
                        }
                        if ((mbuf[h + j].FrImg & 0x8000) != 0)
                        {
                            ref TMapInfo pm = ref MMap[h + j];
                            pm.MoveAttr = 2;
                        }
                        if ((mbuf[h + j].DoorIndex & 0x80) != 0)
                        {
                            int door = mbuf[h + j].DoorIndex & 0x7F;
                            if (door > 0)
                            {
                                var pd = new TDoorInfo
                                {
                                    DoorX = i,
                                    DoorY = j,
                                    DoorNumber = door,
                                    PCore = null,
                                };
                                // 相同 Door 处理
                                for (int k = 0; k < DoorList.Count; k++)
                                {
                                    var dk = (TDoorInfo)DoorList[k];
                                    if (Math.Abs(pd.DoorX - dk.DoorX) <= 10 &&
                                        Math.Abs(pd.DoorY - dk.DoorY) <= 10 &&
                                        door == dk.DoorNumber)
                                    {
                                        pd.PCore = dk.PCore;
                                        break;
                                    }
                                }
                                if (pd.PCore == null)
                                {
                                    pd.PCore = new TDoorCore
                                    {
                                        DoorOpenState = false,
                                        Lock = false,
                                        LockKey = 0,
                                        OpenTime = 0,
                                    };
                                }
                                DoorList.Add(pd);
                            }
                        }
                    }
                }
                return true;
            }
            finally
            {
                fs.Dispose();
            }
        }

        /// <summary>返回格子下标（-1 表示越界）。</summary>
        public bool GetMapXY(int x, int y, out int pmi)
        {
            pmi = -1;
            if (x >= 0 && x < MapWidth && y >= 0 && y < MapHeight)
            {
                pmi = x * MapHeight + y;
                return true;
            }
            return false;
        }

        public TCreature GetCreature(int x, int y, bool aliveonly)
        {
            if (!GetMapXY(x, y, out int pmi)) return null;
            ref TMapInfo pm = ref MMap[pmi];
            if (pm.OBJList == null) return null;

            for (int i = pm.OBJList.Count - 1; i >= 0; i--)
            {
                var thing = (TAThing)pm.OBJList[i];
                if (thing.Shape == OS_MOVINGOBJECT)
                {
                    var cret = thing.AObject as TCreature;
                    if (cret != null)
                    {
                        if (!cret.BoGhost && cret.HoldPlace && (!aliveonly || !cret.Death))
                            return cret;
                    }
                }
            }
            return null;
        }

        public int GetAllCreature(int x, int y, bool aliveonly, TList list)
        {
            if (GetMapXY(x, y, out int pmi))
            {
                ref TMapInfo pm = ref MMap[pmi];
                if (pm.OBJList != null)
                {
                    for (int i = pm.OBJList.Count - 1; i >= 0; i--)
                    {
                        var thing = (TAThing)pm.OBJList[i];
                        if (thing.Shape == OS_MOVINGOBJECT)
                        {
                            var cret = thing.AObject as TCreature;
                            if (cret != null)
                            {
                                if (!cret.BoGhost && cret.HoldPlace && (!aliveonly || !cret.Death))
                                    list.Add(cret);
                            }
                        }
                    }
                }
            }
            return list.Count;
        }

        public int GetCreatureInRange(int x, int y, int wide, bool aliveonly, TList list)
        {
            for (int i = x - wide; i <= x + wide; i++)
                for (int k = y - wide; k <= y + wide; k++)
                    GetAllCreature(i, k, aliveonly, list);
            return list.Count;
        }

        public bool IsValidCreature(int x, int y, int checkrange, object cret)
        {
            for (int k = x - checkrange; k <= x + checkrange; k++)
            {
                for (int m = y - checkrange; m <= y + checkrange; m++)
                {
                    if (!GetMapXY(k, m, out int pmi)) continue;
                    ref TMapInfo pm = ref MMap[pmi];
                    if (pm.OBJList == null) continue;

                    for (int i = pm.OBJList.Count - 1; i >= 0; i--)
                    {
                        var thing = (TAThing)pm.OBJList[i];
                        if (thing.Shape == OS_MOVINGOBJECT && ReferenceEquals(thing.AObject, cret))
                            return true;
                    }
                }
            }
            return false;
        }

        public TMapItemRef GetItem(int x, int y)
        {
            BoCanGetItem = false;
            if (!GetMapXY(x, y, out int pmi)) return null;
            ref TMapInfo pm = ref MMap[pmi];
            if (pm.MoveAttr != MP_CANMOVE) return null;

            BoCanGetItem = true;
            if (pm.OBJList == null) return null;

            TMapItemRef result = null;
            for (int i = pm.OBJList.Count - 1; i >= 0; i--)
            {
                var thing = (TAThing)pm.OBJList[i];
                if (thing.Shape == OS_ITEMOBJECT)
                {
                    result = (TMapItemRef)thing.AObject;
                    break;
                }
                if (thing.Shape == OS_GATEOBJECT)
                {
                    BoCanGetItem = false;
                }
                if (thing.Shape == OS_MOVINGOBJECT)
                {
                    var obj = (TCreature)thing.AObject;
                    if (!obj.Death) BoCanGetItem = false;
                }
            }
            return result;
        }

        public TMapItemRef GetItemEx(int x, int y, out int itemcount)
        {
            itemcount = 0;
            BoCanGetItem = false;
            if (!GetMapXY(x, y, out int pmi)) return null;
            ref TMapInfo pm = ref MMap[pmi];
            if (pm.MoveAttr != MP_CANMOVE) return null;

            BoCanGetItem = true;
            if (pm.OBJList == null) return null;

            TMapItemRef result = null;
            for (int i = 0; i < pm.OBJList.Count; i++)
            {
                var thing = (TAThing)pm.OBJList[i];
                if (thing.Shape == OS_ITEMOBJECT)
                {
                    result = (TMapItemRef)thing.AObject;
                    itemcount++;
                }
                if (thing.Shape == OS_GATEOBJECT)
                {
                    BoCanGetItem = false;
                }
                if (thing.Shape == OS_MOVINGOBJECT)
                {
                    var obj = (TCreature)thing.AObject;
                    if (!obj.Death) BoCanGetItem = false;
                }
            }
            return result;
        }

        public object GetEvent(int x, int y)
        {
            BoCanGetItem = false;
            if (!GetMapXY(x, y, out int pmi)) return null;
            ref TMapInfo pm = ref MMap[pmi];
            if (pm.OBJList == null) return null;

            for (int i = pm.OBJList.Count - 1; i >= 0; i--)
            {
                var thing = (TAThing)pm.OBJList[i];
                if (thing.Shape == OS_EVENTOBJECT) return thing.AObject;
            }
            return null;
        }

        public int GetDupCount(int x, int y)
        {
            int arr = 0;
            if (!GetMapXY(x, y, out int pmi)) return 0;
            ref TMapInfo pm = ref MMap[pmi];
            if (pm.OBJList == null) return 0;

            for (int i = 0; i < pm.OBJList.Count; i++)
            {
                var thing = (TAThing)pm.OBJList[i];
                if (thing.Shape == OS_MOVINGOBJECT)
                {
                    var obj = (TCreature)thing.AObject;
                    if (!obj.BoGhost && obj.HoldPlace && !obj.Death &&
                        !obj.HideMode && !obj.BoSuperviserMode)
                        arr++;
                }
            }
            return arr;
        }

        public void GetMarkMovement(int x, int y, bool bocanmove)
        {
            if (!GetMapXY(x, y, out int pmi)) return;
            ref TMapInfo pm = ref MMap[pmi];
            pm.MoveAttr = bocanmove ? (byte)MP_CANMOVE : (byte)MP_HIGHWALL;
        }

        public bool CanWalk(int x, int y, bool allowdup)
        {
            if (!GetMapXY(x, y, out int pmi)) return false;
            ref TMapInfo pm = ref MMap[pmi];
            if (pm.MoveAttr != MP_CANMOVE) return false;

            if (!allowdup && pm.OBJList != null)
            {
                for (int i = 0; i < pm.OBJList.Count; i++)
                {
                    var thing = (TAThing)pm.OBJList[i];
                    if (thing.Shape == OS_MOVINGOBJECT)
                    {
                        var cret = (TCreature)thing.AObject;
                        if (cret != null)
                        {
                            if (!cret.BoGhost && cret.HoldPlace && !cret.Death &&
                                !cret.HideMode && !cret.BoSuperviserMode)
                                return false;
                        }
                    }
                }
            }
            return true;
        }

        public bool CanFireFly(int x, int y)
        {
            if (!GetMapXY(x, y, out int pmi)) return true;
            ref TMapInfo pm = ref MMap[pmi];
            return pm.MoveAttr != MP_HIGHWALL;
        }

        public bool CanFly(int x, int y, int dx, int dy)
        {
            double stepx = (dx - x) / 10.0;
            double stepy = (dy - y) / 10.0;
            for (int i = 0; i < 10; i++)
            {
                int rx = DelphiSys.Round(x + stepx);
                int ry = DelphiSys.Round(y + stepy);
                if (!CanWalk(rx, ry, true)) return false;
            }
            return true;
        }

        public bool CanSafeWalk(int x, int y)
        {
            if (!GetMapXY(x, y, out int pmi)) return true;
            ref TMapInfo pm = ref MMap[pmi];
            if (pm.OBJList == null) return true;

            bool result = true;
            for (int i = pm.OBJList.Count - 1; i >= 0; i--)
            {
                var thing = (TAThing)pm.OBJList[i];
                if (thing.Shape == OS_EVENTOBJECT)
                {
                    var ev = (TEvent)thing.AObject;
                    if (ev.Damage > 0) result = false;
                }
            }
            return result;
        }

        /// <summary>-1: 不可移动(地形)，0: 不可移动，1: 可移动。</summary>
        public int MoveToMovingObject(int x, int y, object obj, int nx, int ny, bool allowdup)
        {
            int result = 0;
            try
            {
                bool canmove = true;
                if (!allowdup)
                {
                    if (GetMapXY(nx, ny, out int pmi0))
                    {
                        ref TMapInfo pm0 = ref MMap[pmi0];
                        if (pm0.MoveAttr == MP_CANMOVE)
                        {
                            if (pm0.OBJList != null)
                            {
                                for (int i = 0; i < pm0.OBJList.Count; i++)
                                {
                                    var thing = (TAThing)pm0.OBJList[i];
                                    if (thing.Shape == OS_MOVINGOBJECT)
                                    {
                                        var cret = (TCreature)thing.AObject;
                                        if (cret != null)
                                        {
                                            if (!cret.BoGhost && cret.HoldPlace && !cret.Death &&
                                                !cret.HideMode && !cret.BoSuperviserMode)
                                            {
                                                canmove = false;
                                                break;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        else
                        {
                            result = -1;
                            canmove = false;
                        }
                    }
                }

                if (canmove)
                {
                    if (!GetMapXY(nx, ny, out int pmiN) || MMap[pmiN].MoveAttr != MP_CANMOVE)
                    {
                        result = -1;
                    }
                    else
                    {
                        if (GetMapXY(x, y, out int pmiOld))
                        {
                            ref TMapInfo pmOld = ref MMap[pmiOld];
                            if (pmOld.OBJList != null)
                            {
                                int i = 0;
                                while (true)
                                {
                                    if (i >= pmOld.OBJList.Count) break;
                                    var pthing = (TAThing)pmOld.OBJList[i];
                                    if (pthing.Shape == OS_MOVINGOBJECT && ReferenceEquals(pthing.AObject, obj))
                                    {
                                        pmOld.OBJList.Delete(i);
                                        if (pmOld.OBJList.Count <= 0)
                                        {
                                            pmOld.OBJList = null;
                                            break;
                                        }
                                        continue;
                                    }
                                    i++;
                                }
                            }
                        }

                        if (GetMapXY(nx, ny, out int pmiNew))
                        {
                            ref TMapInfo pmNew = ref MMap[pmiNew];
                            if (pmNew.OBJList == null) pmNew.OBJList = new TList();
                            var pthing = new TAThing
                            {
                                Shape = OS_MOVINGOBJECT,
                                AObject = obj,
                                ATime = GetTickCount(),
                            };
                            pmNew.OBJList.Add(pthing);
                            result = 1;
                        }
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[TEnvirnoment] MoveToMovingObject exception");
            }
            return result;
        }

        public object AddToMap(int x, int y, byte objtype, object obj)
        {
            object result = null;
            try
            {
                if (!GetMapXY(x, y, out int pmi)) return null;
                ref TMapInfo pm = ref MMap[pmi];

                bool flag = false;
                if (pm.MoveAttr != MP_CANMOVE) return null;

                if (pm.OBJList == null)
                {
                    pm.OBJList = new TList();
                }
                else
                {
                    if (objtype == OS_ITEMOBJECT)
                    {
                        if (((TMapItemRef)obj).Value.Name.Value == Globals.GOLD_ITEM_NAME)
                        {
                            for (int i = 0; i < pm.OBJList.Count; i++)
                            {
                                var pthing = (TAThing)pm.OBJList[i];
                                if (pthing.Shape == OS_ITEMOBJECT)
                                {
                                    var pmitem = (TMapItemRef)pthing.AObject;
                                    if (pmitem.Value.Name.Value == Globals.GOLD_ITEM_NAME)
                                    {
                                        int cnt = pmitem.Value.Count + ((TMapItemRef)obj).Value.Count;
                                        if (cnt <= TCreature.BAGGOLD)
                                        {
                                            pmitem.Value.Count = cnt;
                                            pmitem.Value.Looks = (ushort)GetGoldLooks(cnt);
                                            pmitem.Value.AniCount = 0;
                                            pmitem.Value.Reserved = 0;
                                            pthing.ATime = GetTickCount();
                                            result = pmitem;
                                            flag = true;
                                        }
                                    }
                                }
                            }
                        }
                        if (!flag && pm.OBJList.Count >= 5)
                        {
                            result = null;
                            flag = true;
                        }
                    }
                    if (objtype == OS_EVENTOBJECT)
                    {
                    }
                }

                if (!flag)
                {
                    var pthing = new TAThing
                    {
                        Shape = objtype,
                        AObject = obj,
                        ATime = GetTickCount(),
                    };
                    pm.OBJList.Add(pthing);
                    result = obj;
                }
            }
            catch
            {
                Globals.MainOutMessage("[TEnvirnoment] AddToMap exception");
            }
            return result;
        }

        public object AddToMapMineEvnet(int x, int y, byte objtype, object obj)
        {
            object result = null;
            try
            {
                if (!GetMapXY(x, y, out int pmi)) return null;
                ref TMapInfo pm = ref MMap[pmi];
                if (pm.MoveAttr == MP_CANMOVE) return null;   // 只有不可移动的格子才放

                if (pm.OBJList == null) pm.OBJList = new TList();
                else if (objtype == OS_EVENTOBJECT) { }

                var pthing = new TAThing
                {
                    Shape = objtype,
                    AObject = obj,
                    ATime = GetTickCount(),
                };
                pm.OBJList.Add(pthing);
                result = obj;
            }
            catch
            {
                Globals.MainOutMessage("[TEnvirnoment] AddToMapMineEvent exception");
            }
            return result;
        }

        public object AddToMapTreasure(int x, int y, byte objtype, object obj)
        {
            object result = null;
            try
            {
                if (!GetMapXY(x, y, out int pmi)) return null;
                ref TMapInfo pm = ref MMap[pmi];

                if (pm.OBJList == null) pm.OBJList = new TList();
                else if (objtype == OS_EVENTOBJECT) { }

                var pthing = new TAThing
                {
                    Shape = objtype,
                    AObject = obj,
                    ATime = GetTickCount(),
                };
                pm.OBJList.Add(pthing);
                result = obj;
            }
            catch
            {
                Globals.MainOutMessage("[TEnvirnoment] AddToMapMineEvent exception");
            }
            return result;
        }

        public int DeleteFromMap(int x, int y, byte objtype, object obj)
        {
            int result = -1;
            try
            {
                if (!GetMapXY(x, y, out int pmi))
                    return 0;

                ref TMapInfo pm = ref MMap[pmi];
                try
                {
                    if (pm.OBJList != null)
                    {
                        int i = 0;
                        while (true)
                        {
                            if (i >= pm.OBJList.Count) break;
                            var pthing = pm.OBJList[i] as TAThing;
                            if (pthing != null)
                            {
                                if (objtype == pthing.Shape && ReferenceEquals(obj, pthing.AObject))
                                {
                                    pm.OBJList.Delete(i);
                                    result = 1;
                                    if (pm.OBJList.Count <= 0)
                                    {
                                        pm.OBJList = null;
                                        break;
                                    }
                                    continue;
                                }
                            }
                            else
                            {
                                pm.OBJList.Delete(i);
                                if (pm.OBJList.Count <= 0)
                                {
                                    pm.OBJList = null;
                                    break;
                                }
                                continue;
                            }
                            i++;
                        }
                    }
                    else
                    {
                        result = -2;
                    }
                }
                catch
                {
                    Globals.MainOutMessage("[TEnvirnoment] DeleteFromMap -> Except 1 **" + DelphiString.IntToStr(objtype));
                }
            }
            catch
            {
                Globals.MainOutMessage("[TEnvirnoment] DeleteFromMap -> Except 2 **" + DelphiString.IntToStr(objtype));
            }
            return result;
        }

        public void VerifyMapTime(int x, int y, object obj)
        {
            try
            {
                if (!GetMapXY(x, y, out int pmi)) return;
                ref TMapInfo pm = ref MMap[pmi];
                if (pm.OBJList == null) return;

                for (int i = 0; i < pm.OBJList.Count; i++)
                {
                    var pthing = (TAThing)pm.OBJList[i];
                    if (pthing.Shape == OS_MOVINGOBJECT && ReferenceEquals(pthing.AObject, obj))
                    {
                        pthing.ATime = GetTickCount();
                        break;
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[TEnvirnoment] VerifyMapTime exception");
            }
        }

        public void ApplyDoors()
        {
            for (int i = 0; i < DoorList.Count; i++)
            {
                var pd = (TDoorInfo)DoorList[i];
                AddToMap(pd.DoorX, pd.DoorY, OS_DOOR, pd);
            }
        }

        public TDoorInfo FindDoor(int x, int y)
        {
            for (int i = 0; i < DoorList.Count; i++)
            {
                var d = (TDoorInfo)DoorList[i];
                if (d.DoorX == x && d.DoorY == y) return d;
            }
            return null;
        }

        public bool ArroundDoorOpened(int x, int y)
        {
            bool result = true;
            try
            {
                for (int i = 0; i < DoorList.Count; i++)
                {
                    var d = (TDoorInfo)DoorList[i];
                    if (Math.Abs(d.DoorX - x) <= 1 && Math.Abs(d.DoorY - y) <= 1)
                    {
                        if (!d.PCore.DoorOpenState)
                        {
                            result = false;
                            break;
                        }
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[TEnvirnoment] ArroundDoorOpened exception");
            }
            return result;
        }

        public bool AddMapQuest(int set1, int val1, string monname, string itemname, string qfile, bool enablegroup)
        {
            if (set1 >= 0)
            {
                var mqi = new TMapQuestInfo
                {
                    SetNumber = set1,
                };
                if (val1 > 1) val1 = 1;
                mqi.Value = val1;
                mqi.MonName = monname == "*" ? "" : monname;
                mqi.ItemName = itemname == "*" ? "" : itemname;
                if (qfile == "*") qfile = "";
                mqi.EnableGroup = enablegroup;

                // 【原文】创建一个隐身、不按地图名取脚本的 TMerchant 挂进 NpcList
                var npc = new TMerchant();
                npc.MapName.Value = "0";
                npc.CX = 0;
                npc.CY = 0;
                npc.UserName.Value = qfile;
                npc.NpcFace = 0;
                npc.Appearance = 0;
                npc.DefineDirectory = "MapQuest_def\\";
                npc.BoInvisible = true;
                npc.BoUseMapFileName = false;

                Globals.UserEngine.NpcList.Add(npc);

                mqi.QuestNpc = npc;
                MapQuestList.Add(mqi);
                return true;
            }
            return false;
        }

        public bool HasMapQuest() => MapQuestList.Count > 0;

        public object GetMapQuest(object who, string monname, string itemname, bool groupcall)
        {
            for (int i = 0; i < MapQuestList.Count; i++)
            {
                var mqi = (TMapQuestInfo)MapQuestList[i];

                int qval = ((TCreature)who).GetQuestMark(mqi.SetNumber);
                if (qval == mqi.Value && (groupcall == mqi.EnableGroup || !groupcall))
                {
                    bool flag = false;
                    if (mqi.MonName != "" && mqi.ItemName != "")
                    {
                        if (mqi.MonName == monname && mqi.ItemName == itemname) flag = true;
                    }
                    if (mqi.MonName != "" && mqi.ItemName == "")
                    {
                        if (mqi.MonName == monname && itemname == "") flag = true;
                    }
                    if (mqi.MonName == "" && mqi.ItemName != "")
                    {
                        if (mqi.ItemName == itemname) flag = true;
                    }
                    if (flag) return mqi.QuestNpc;
                }
            }
            return null;
        }
    }

    /// <summary>TEnvirList —— 地图集合。</summary>
    public class TEnvirList : TList
    {
        public int ServerIndex;

        public void InitEnvirnoments()
        {
            for (int i = 0; i < Count; i++)
                ((TEnvirnoment)this[i]).ApplyDoors();
        }

        public TEnvirnoment AddEnvir(string mapname, string title, int serverindex, int needlevel,
            bool lawful, bool fightzone, bool fight3zone, bool dark, bool sunny,
            bool quiz, bool norecon, bool needhole, bool norecall, bool norandommove, bool nodrug,
            int minemap, bool nopositionmove, string backmap,
            object npc, int setnumber, int setvalue)
        {
            var envir = new TEnvirnoment
            {
                MapName = mapname,
                MapTitle = title,
                Server = serverindex,
                NeedLevel = needlevel,
                LawFull = lawful,
                FightZone = fightzone,
                Fight3Zone = fight3zone,
                Darkness = dark,
                DayLight = sunny,
                QuizZone = quiz,
                NoReconnect = norecon,
                NeedHole = needhole,
                NoRecall = norecall,
                NoRandomMove = norandommove,
                NoDrug = nodrug,
                MineMap = minemap,
                NoPositionMove = nopositionmove,
                BackMap = backmap,
                MapQuest = npc,
                NeedSetNumber = setnumber,
                NeedSetValue = setvalue,
            };

            for (int i = 0; i < Globals.MiniMapList.Count; i++)
            {
                if (DelphiString.CompareText(Globals.MiniMapList[i], mapname) == 0)
                {
                    envir.MiniMap = (int)Globals.MiniMapList.Objects[i];
                    break;
                }
            }

            if (envir.LoadMap(Globals.MAPDIR + mapname + ".map"))
            {
                Add(envir);
                return envir;
            }
            else
            {
                MessageBox.Show("file not found..  " + Globals.MAPDIR + mapname + ".map");
                return null;
            }
        }

        public bool AddGate(string map, int x, int y, string entermap, int enterx, int entery)
        {
            TEnvirnoment envir = GetEnvir(map);
            TEnvirnoment enter = GetEnvir(entermap);
            if (envir != null && enter != null)
            {
                var pg = new TGateInfo
                {
                    GateType = 0,
                    EnterEnvir = enter,
                    EnterX = enterx,
                    EnterY = entery,
                };
                envir.AddToMap(x, y, OS_GATEOBJECT, pg);
                return true;
            }
            return false;
        }

        public TEnvirnoment GetEnvir(string mapname)
        {
            try
            {
                Globals.csShare.Enter();
                for (int i = 0; i < Count; i++)
                {
                    var e = (TEnvirnoment)this[i];
                    if (DelphiString.CompareText(e.MapName, mapname) == 0) return e;
                }
            }
            finally
            {
                Globals.csShare.Leave();
            }
            return null;
        }

        public TEnvirnoment ServerGetEnvir(int server, string mapname)
        {
            try
            {
                Globals.csShare.Enter();
                for (int i = 0; i < Count; i++)
                {
                    var e = (TEnvirnoment)this[i];
                    if (e.Server == server && DelphiString.CompareText(e.MapName, mapname) == 0)
                        return e;
                }
            }
            finally
            {
                Globals.csShare.Leave();
            }
            return null;
        }

        public int GetServer(string mapname)
        {
            try
            {
                Globals.csShare.Enter();
                for (int i = 0; i < Count; i++)
                {
                    var e = (TEnvirnoment)this[i];
                    if (DelphiString.CompareText(e.MapName, mapname) == 0) return e.Server;
                }
            }
            finally
            {
                Globals.csShare.Leave();
            }
            return 0;
        }
    }
}
