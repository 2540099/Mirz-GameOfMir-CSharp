using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;

namespace Mir200
{
    /// <summary>
    /// TUserHuman 的物品/魔法下行（ObjBase.pas 10479-10672）。
    ///
    /// 【事实】这些包把 TClientItem / TClientMagic 记录按 sizeof 原样发送，
    /// 客户端按相同结构体解析，因此这里必须用 MemoryMarshal 取真实内存布局，
    /// 不能用逐字段手写序列化。
    ///
    /// 【推断】原代码 Recog 字段填的是 integer(self)（对象指针）。
    /// 指针值在不同运行时无法复现，改用 TCreature.ObjectId 作为稳定标识；
    /// 客户端在这些 SM_* 包里不使用 Recog，行为不受影响。
    /// </summary>
    public partial class TUserHuman
    {
        /// <summary>把 blittable 记录按 sizeof 转成字节（等价 Delphi 的 Move 到字符串）。</summary>
        internal static byte[] ToRecordBytes<T>(in T value) where T : struct
        {
            int size = Unsafe.SizeOf<T>();
            var buf = new byte[size];
            MemoryMarshal.Write(buf, in value);
            return buf;
        }

        /// <summary>
        /// 组装 TClientItem 并发送。
        /// 【事实】SendAddItem / SendUpdateItem / SendDelItem / SendBagItems / SendUseItems
        /// 的组装逻辑完全一致，只有消息号和 Def 参数不同，这里抽出一个共用例程；
        /// 各调用点仍逐行对应原过程。
        /// </summary>
        private bool BuildClientItem(in TUserItem ui, bool applyRingShape, out TClientItem citem, out TStdItem std)
        {
            citem = default;
            std = default;

            TStdItem? ps = Globals.GetStdItem?.Invoke(ui.Index);
            if (ps == null) return false;           // if ps <> nil then begin

            std = ps.Value;
            Globals.ItemMan.GetUpgradeStdItem(ui, ref std);

            citem.S = std;                          // Move (std, citem.S, sizeof(TStdItem))
            citem.MakeIndex = ui.MakeIndex;
            citem.Dura = ui.Dura;
            citem.DuraMax = ui.DuraMax;

            if (std.StdMode == 50)                  // 2003/03/15 武器名称显示持久力
                citem.S.Name.Value = citem.S.Name.Value + " #" + DelphiString.IntToStr(ui.Dura);

            if (applyRingShape)
            {
                // if ui.Desc[8] = 0 then citem.S.Shape := 0 else citem.S.Shape := RING_OF_UNKNOWN;
                citem.S.Shape = ui.Desc[8] == 0 ? (byte)0 : (byte)RING_OF_UNKNOWN;
            }

            return true;
        }

        public virtual void SendAddItem(TUserItem ui)
        {
            if (!BuildClientItem(ui, true, out TClientItem citem, out _)) return;
            Def = MakeDefaultMsg((ushort)SM_ADDITEM, ObjectId, 0, 0, 1);
            SendSocket(Def, EDCode.EncodeBuffer(ToRecordBytes(in citem), Unsafe.SizeOf<TClientItem>()));
        }

        public virtual void SendUpdateItem(TUserItem ui)
        {
            // 【事实】SendUpdateItem 没有 ring-shape 分支（原代码就没有）
            if (!BuildClientItem(ui, false, out TClientItem citem, out _)) return;
            Def = MakeDefaultMsg((ushort)SM_UPDATEITEM, ObjectId, 0, 0, 1);
            SendSocket(Def, EDCode.EncodeBuffer(ToRecordBytes(in citem), Unsafe.SizeOf<TClientItem>()));
        }

        public virtual void SendDelItem(TUserItem ui)
        {
            if (!BuildClientItem(ui, false, out TClientItem citem, out _)) return;
            Def = MakeDefaultMsg((ushort)SM_DELITEM, ObjectId, 0, 0, 1);
            SendSocket(Def, EDCode.EncodeBuffer(ToRecordBytes(in citem), Unsafe.SizeOf<TClientItem>()));
        }

        public virtual void SendDelItems(TStringList ilist)
        {
            string data = "";
            for (int i = 0; i < ilist.Count; i++)
                data = data + ilist[i] + "/" + DelphiString.IntToStr(PtrToInt(ilist.Objects[i])) + "/";

            Def = MakeDefaultMsg((ushort)SM_DELITEMS, 0, 0, 0, (ushort)ilist.Count);
            SendSocket(Def, EDCode.EncodeString(data));
        }

        public virtual void SendBagItems()
        {
            string data = "";
            for (int i = 0; i < ItemList.Count; i++)
            {
                var pu = (TUserItemRef)ItemList[i];
                if (!BuildClientItem(pu.Value, false, out TClientItem citem, out _)) continue;
                data = data + EDCode.EncodeBuffer(ToRecordBytes(in citem), Unsafe.SizeOf<TClientItem>()) + "/";
            }
            if (data != "")
            {
                Def = MakeDefaultMsg((ushort)SM_BAGITEMS, ObjectId, 0, 0, (ushort)ItemList.Count);
                SendSocket(Def, data);
            }
        }

        public virtual void SendUseItems()
        {
            string data = "";
            for (int i = 0; i <= 12; i++)                 // 8->12
            {
                if (UseItems[i].Value.Index == 0) continue;   // if UseItems[i].Index > 0

                if (!BuildClientItem(UseItems[i].Value, false, out TClientItem citem, out _)) continue;
                data = data + DelphiString.IntToStr(i) + "/" +
                       EDCode.EncodeBuffer(ToRecordBytes(in citem), Unsafe.SizeOf<TClientItem>()) + "/";
            }
            if (data != "")
            {
                Def = MakeDefaultMsg((ushort)SM_SENDUSEITEMS, 0, 0, 0, 0);
                SendSocket(Def, data);
            }
        }

        // ------------------------------------------------------------------ Magic

        public virtual void SendAddMagic(TUserMagic pum)
        {
            var cmag = new TClientMagic
            {
                Key = pum.Key,
                Level = pum.Level,
                CurTrain = pum.CurTrain,
                Def = pum.pDef.Value,
            };
            Def = MakeDefaultMsg((ushort)SM_ADDMAGIC, 0, 0, 0, 1);
            SendSocket(Def, EDCode.EncodeBuffer(ToRecordBytes(in cmag), Unsafe.SizeOf<TClientMagic>()));
        }

        public virtual void SendDelMagic(TUserMagic pum)
        {
            Def = MakeDefaultMsg((ushort)SM_DELMAGIC, pum.MagicId, 0, 0, 1);
            SendSocket(Def, "");
        }

        public virtual void SendMyMagics()
        {
            string data = "";
            int mdelay = 0;
            for (int i = 0; i < MagicList.Count; i++)
            {
                var pum = (TUserMagic)MagicList[i];
                var cmag = new TClientMagic
                {
                    Key = pum.Key,
                    Level = pum.Level,
                    CurTrain = pum.CurTrain,
                    Def = pum.pDef.Value,
                };
                mdelay = mdelay + pum.pDef.Value.DelayTime;

                data = data + EDCode.EncodeBuffer(ToRecordBytes(in cmag), Unsafe.SizeOf<TClientMagic>()) + "/";
            }
            Def = MakeDefaultMsg((ushort)SM_SENDMYMAGIC,
                                 unchecked((mdelay ^ (int)0x773F1A34) ^ (int)0x4BBC2255),
                                 0, 0, (ushort)MagicList.Count);
            SendSocket(Def, data);
        }

        /// <summary>
        /// Integer(ilist.objects[i])：原代码把对象指针当整数发给客户端。
        /// 【推断】移植版里 TStringList.Objects 存放的通常是装箱的整型索引；
        /// 其他情况退化为 ObjectId/哈希，仅保证每次调用稳定。
        /// </summary>
        private static int PtrToInt(object o)
        {
            switch (o)
            {
                case null: return 0;
                case int i: return i;
                case TUserItemRef r: return r.Id;
                case TCreature c: return c.ObjectId;
                default: return o.GetHashCode();
            }
        }
    }
}
