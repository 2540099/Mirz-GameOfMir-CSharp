using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Common.MudUtil;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// TCreature 掉落与拾取（ObjBase.pas 6581-6807）。
    ///
    /// 【事实】原代码里 `integer(pmi)`（记录指针）被当作物品的唯一 Id 发给客户端，
    /// 这里统一改用 TMapItemRef.Id（自增编号），与 SearchViewRange 中的用法一致。
    /// </summary>
    public partial class TCreature
    {
        /// <summary>function TCreature.GetDropPosition (x, y, wide: integer; var dx, dy: integer): Boolean;</summary>
        public bool GetDropPosition(int x, int y, int wide, out int dx, out int dy)
        {
            int icount = 999;
            bool result = false;
            int ssx = 0, ssy = 0;
            dx = x;
            dy = y;

            for (int k = 1; k <= wide; k++)
            {
                for (int j = -k; j <= k; j++)
                {
                    for (int i = -k; i <= k; i++)
                    {
                        dx = x + i;
                        dy = y + j;
                        if (PEnvir.GetItemEx(dx, dy, out int dropcount) == null)
                        {
                            if (PEnvir.BoCanGetItem)
                            {
                                result = true;
                                break;
                            }
                        }
                        else
                        {
                            if (PEnvir.BoCanGetItem)
                            {
                                if (icount > dropcount)
                                {
                                    icount = dropcount;
                                    ssx = dx;
                                    ssy = dy;
                                }
                            }
                        }
                    }
                    if (result) break;
                }
                if (result) break;
            }

            if (!result)          // 否则就用自己脚下
            {
                if (icount < 8)
                {
                    dx = ssx;
                    dy = ssy;
                }
                else
                {
                    dx = x;
                    dy = y;
                }
            }
            return result;
        }

        /// <summary>function TCreature.GetRecallPosition (x, y, wide: integer; var dx, dy: integer): Boolean;</summary>
        public bool GetRecallPosition(int x, int y, int wide, out int dx, out int dy)
        {
            dx = x;
            dy = y;
            bool result = false;

            if (PEnvir.GetCreature(x, y, true) == null)
            {
                result = true;
                dx = x;
                dy = y;
            }

            if (!result)
            {
                for (int k = 1; k <= wide; k++)
                {
                    for (int j = -k; j <= k; j++)
                    {
                        for (int i = -k; i <= k; i++)
                        {
                            dx = x + i;
                            dy = y + j;
                            if (PEnvir.GetCreature(dx, dy, true) == null)
                            {
                                result = true;
                                break;
                            }
                        }
                        if (result) break;
                    }
                    if (result) break;
                }
            }

            if (!result)          // 否则就用自己脚下
            {
                dx = x;
                dy = y;
            }
            return result;
        }

        /// <summary>function TCreature.DropItemDown (ui: TUserItem; scatterrange: integer; diedrop: Boolean; ownership, droper: TObject): Boolean;</summary>
        public bool DropItemDown(TUserItem ui, int scatterrange, bool diedrop, object ownership, object droper)
        {
            var ps = Globals.GetStdItem?.Invoke(ui.Index);
            if (!ps.HasValue)
            {
                return false;
            }

            if (ps.Value.StdMode == 40)          // 武器类爆出会损失耐久
            {
                int idura = ui.Dura;
                idura -= 2000;
                if (idura < 0) idura = 0;
                ui.Dura = (ushort)idura;
            }

            var pmi = new TMapItemRef();
            pmi.Value.useritem = ui;
            pmi.Value.Name.Value = ps.Value.Name.Value;
            pmi.Value.Looks = ps.Value.Looks;
            if (ps.Value.StdMode == 45)          // 骰子等，随机外观
                pmi.Value.Looks = (ushort)GetRandomLook(pmi.Value.Looks, ps.Value.Shape);
            pmi.Value.AniCount = ps.Value.AniCount;
            pmi.Value.Reserved = 0;
            pmi.Value.Count = 1;
            pmi.Value.Ownership = ownership;
            pmi.Value.Droptime = GetTickCount();
            pmi.Value.Droper = droper;

            GetDropPosition(CX, CY, scatterrange, out int dx, out int dy);
            object pr = PEnvir.AddToMap(dx, dy, OS_ITEMOBJECT, pmi);   // 已存在 5 件以上时会合并/丢弃
            if (ReferenceEquals(pr, pmi))
            {
                SendRefMsg(RM_ITEMSHOW, pmi.Value.Looks, pmi.Id, dx, dy, pmi.Value.Name.Value);

                string logcap = diedrop ? "15\t" : "7\t";   // 死亡掉落 / 主动丢弃
                if (!Globals.IsCheapStuff(ps.Value.StdMode))
                {
                    Globals.AddUserLog(logcap +
                        MapName.Value + "\t" +
                        DelphiString.IntToStr(CX) + "\t" +
                        DelphiString.IntToStr(CY) + "\t" +
                        UserName.Value + "\t" +
                        Globals.GetStdItemName(ui.Index) + "\t" +
                        DelphiString.IntToStr(ui.MakeIndex) + "\t" +
                        DelphiString.IntToStr(BoolToInt(RaceServer == RC_USERHUMAN)) + "\t" +
                        "0");
                }
                return true;
            }
            return false;      // 被合并，pmi 丢弃
        }

        /// <summary>function TCreature.DropGoldDown (goldcount: integer; diedrop: Boolean; ownership, droper: TObject): Boolean;</summary>
        public bool DropGoldDown(int goldcount, bool diedrop, object ownership, object droper)
        {
            var pmi = new TMapItemRef();
            pmi.Value.Name.Value = Globals.GOLD_ITEM_NAME;
            pmi.Value.Count = goldcount;
            pmi.Value.Looks = (ushort)GetGoldLooks(goldcount);
            pmi.Value.Ownership = ownership;
            pmi.Value.Droptime = GetTickCount();
            pmi.Value.Droper = droper;

            GetDropPosition(CX, CY, 3, out int dx, out int dy);
            object pr = PEnvir.AddToMap(dx, dy, OS_ITEMOBJECT, pmi);
            if (pr != null)
            {
                var actual = ReferenceEquals(pr, pmi) ? pmi : (TMapItemRef)pr;
                SendRefMsg(RM_ITEMSHOW, actual.Value.Looks, actual.Id, dx, dy, Globals.GOLD_ITEM_NAME);

                if (RaceServer == RC_USERHUMAN)
                {
                    string logcap = diedrop ? "15\t" : "7\t";
                    Globals.AddUserLog(logcap +
                        MapName.Value + "\t" +
                        DelphiString.IntToStr(CX) + "\t" +
                        DelphiString.IntToStr(CY) + "\t" +
                        UserName.Value + "\t" +
                        Globals.GOLD_ITEM_NAME + "\t" +
                        DelphiString.IntToStr(goldcount) + "\t" +
                        DelphiString.IntToStr(BoolToInt(RaceServer == RC_USERHUMAN)) + "\t" +
                        "0");
                }
                return true;
            }
            return false;
        }

        /// <summary>
        /// procedure TCreature.DropEventItems（ObjBase.pas 2451）：
        /// 把所有 StdMode = TAIWANEVENTITEM 的活动物品就地丢出（范围 3），
        /// 玩家会收到一份 RM_DELITEMS 清单；丢弃失败则保留在背包。
        /// 【事实】原文整段包在 try/except 里，异常只写日志。
        /// </summary>
        public void DropEventItems()
        {
            int dropwide = 3;
            TStringList dellist = null;
            try
            {
                for (int i = ItemList.Count - 1; i >= 0; i--)
                {
                    var pu = (TUserItemRef)ItemList[i];
                    var pstd = Globals.GetStdItem?.Invoke(pu.Value.Index);
                    if (pstd != null && pstd.Value.StdMode == TAIWANEVENTITEM)
                    {
                        if (DropItemDown(pu.Value, dropwide, true, null, this))
                        {
                            if (RaceServer == RC_USERHUMAN)
                                (dellist ??= new TStringList()).AddObject(
                                    Globals.GetStdItemName(pu.Value.Index), pu.Value.MakeIndex);

                            ItemList.Delete(i);
                        }
                    }
                }

                if (dellist != null)
                    SendMsg(this, RM_DELITEMS, 0, TUserHuman.RegisterDelItemsList(dellist), 0, 0, "");
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TCreature.DropEventItems");
            }
        }

        /// <summary>
        /// function TCreature.UserDropItem (itmname: string; itemindex: integer): Boolean;
        /// 【事实】原文 `if pos(' ', itmname) >= 0` 恒为真（Pos 找不到返回 0），
        /// 且把 GetValidStr3 的返回值（空格之后的部分）赋回 itmname。
        /// 对不含空格的物品名，itmname 会变成空串 —— 原样保留。
        /// </summary>
        public bool UserDropItem(string itmname, int itemindex)
        {
            bool result = false;
            if (DelphiString.Pos(" ", itmname) >= 0)
                GetValidStr3(itmname, out itmname, new[] { ' ' });

            if (GetTickCount() - DealItemChangeTime > 3000)
            {
                for (int i = 0; i < ItemList.Count; i++)
                {
                    var pu = (TUserItemRef)ItemList[i];
                    var pstd = Globals.GetStdItem?.Invoke(pu.Value.Index);
                    if (!pstd.HasValue) continue;
                    if (pstd.Value.StdMode != TAIWANEVENTITEM)   // 事件物品不可丢
                    {
                        if (pu.Value.MakeIndex == itemindex)
                        {
                            if (DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), itmname) == 0)
                            {
                                if (DropItemDown(pu.Value, 1, false, null, this))
                                {
                                    ItemList.Delete(i);
                                    result = true;
                                    break;
                                }
                            }
                        }
                    }
                }
                if (result) WeightChanged();
            }
            return result;
        }

        /// <summary>function TCreature.UserDropGold (dropgold: integer): Boolean;</summary>
        public bool UserDropGold(int dropgold)
        {
            bool result = false;
            if (dropgold > 0 && dropgold <= Gold)
            {
                Gold -= dropgold;
                if (!DropGoldDown(dropgold, false, null, this))
                    Gold += dropgold;
                GoldChanged();
                result = true;
            }
            return result;
        }
    }
}
