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
        // ServerGetButch（ObjBase.pas 13431）：挖肉
        // ------------------------------------------------------------------
        public void ServerGetButch(TCreature animal, int x, int y, int ndir)
        {
            // [DBG-BUTCH] 临时诊断：挖肉链路复现后清除
            try
            {
                Globals.MainOutMessage($"[DBG-BUTCH] in animal={(animal == null ? "null" : animal.UserName.Value)} x={x},y={y} self=({CX},{CY})");
                if (animal != null)
                {
                    Globals.MainOutMessage($"[DBG-BUTCH] Death={animal.Death} Skel={animal.BoSkeleton} BoAnimal={animal.BoAnimal} Race={animal.RaceServer} Meat={animal.MeatQuality} Leather={animal.BodyLeathery} Bag={animal.ItemList.Count}");
                    foreach (var it in animal.ItemList)
                    {
                        var pu = (TUserItemRef)it;
                        Globals.MainOutMessage($"[DBG-BUTCH]   bag idx={pu.Value.Index} name={Globals.GetStdItemName(pu.Value.Index)}");
                    }
                }
            }
            catch { }

            if (Math.Abs(x - CX) <= 2 && Math.Abs(y - CY) <= 2)
            {
                if (PEnvir.IsValidCreature(x, y, 2, animal))
                {
                    if (animal.Death && !animal.BoSkeleton && animal.BoAnimal)
                    {
                        // 掉皮 5..20、掉肉 100..300
                        int n = 5 + Random(16);
                        int m = 100 + Random(201);
                        animal.BodyLeathery -= n;
                        animal.MeatQuality -= m;
                        if (animal.MeatQuality < 0) animal.MeatQuality = 0;

                        if (animal.BodyLeathery <= 0)
                        {
                            if (animal.RaceServer >= RC_ANIMAL && animal.RaceServer < RC_MONSTER)
                            {
                                animal.BoSkeleton = true;
                                animal.ApplyMeatQuality();
                                animal.SendRefMsg(RM_SKELETON, animal.Dir, animal.CX, animal.CY, 0, "");
                            }
                            bool taken = TakeCretBagItems(animal);
                            Globals.MainOutMessage($"[DBG-BUTCH] taken={taken} bagAfter={animal.ItemList.Count}"); // [DBG-BUTCH]
                            if (!taken)
                                SysMsg(Globals.MSG_BUTCH_EMPTY, 0);
                            animal.BodyLeathery = 50;
                        }
                        DeathTime = GetTickCount();
                    }
                    else
                    {
                        Globals.MainOutMessage($"[DBG-BUTCH] reject Death={animal.Death} Skel={animal.BoSkeleton} BoAnimal={animal.BoAnimal}"); // [DBG-BUTCH]
                    }
                }
                else
                {
                    Globals.MainOutMessage("[DBG-BUTCH] invalid creature range"); // [DBG-BUTCH]
                }
                Dir = unchecked((byte)ndir);
            }
            SendRefMsg(RM_BUTCH, Dir, CX, CY, 0, "");
        }

        // ------------------------------------------------------------------
        // ServerGetMagicKeyChange（ObjBase.pas 13463）：改技能快捷键
        // 【事实】找不到 magid 就什么也不做，也不回包
        // ------------------------------------------------------------------
        public void ServerGetMagicKeyChange(int magid, int key)
        {
            for (int i = 0; i < MagicList.Count; i++)
            {
                var pum = (TUserMagic)MagicList[i];
                if (pum.pDef.Value.MagicId == magid)
                {
                    pum.Key = unchecked((byte)key);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------
        // ServerGetClickNpc（ObjBase.pas 13475）：点 NPC
        //
        // 原代码最后一步是 TNormNpc(npc).UserCall(self)。
        // ObjNpc 已移植（ObjNpc/），这里经 Globals.NpcUserCall 钩子统一转发；
        // 目标不是 TNormNpc 时按原文的强制类型转换语义抛错，避免静默失败。
        // ------------------------------------------------------------------
        public void ServerGetClickNpc(int clickid)
        {
            if (BoDealing) return;      // 交易中不能点 NPC

            var npc = Globals.UserEngine.GetMerchant(clickid);
            if (npc == null) npc = Globals.UserEngine.GetNpc(clickid);
            if (npc == null) return;

            if (ReferenceEquals(npc.PEnvir, PEnvir) &&
                Math.Abs(npc.CX - CX) <= 15 && Math.Abs(npc.CY - CY) <= 15)
            {
                Globals.NpcUserCall(npc, this);
            }
        }
    }
}
