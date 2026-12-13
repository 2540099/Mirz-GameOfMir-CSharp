using System;
using System.Buffers.Binary;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.EDCode;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// TUserHuman 下行发包（ObjBase.pas 8890-8950）。
    ///
    /// 包格式【事实】：
    ///   [4 字节 packetlen][20 字节 TMsgHeader][12 字节 TDefaultMessage][body + #0]
    /// 其中 packetlen = 20 + header.Length，不含前 4 字节自身。
    /// 短消息（pmsg = nil）时 header.Length 为负数，body 直接跟在头后面。
    /// </summary>
    public partial class TUserHuman
    {
        public virtual void SendSocket(TDefaultMessage? pmsg, string body)
        {
            byte[] pbuf = null;
            try
            {
                var header = new TMsgHeader
                {
                    Code = unchecked((int)0xAA55AA55),
                    SNumber = UserHandle,
                    UserGateIndex = (ushort)UserGateIndex,
                    Ident = GM_DATA,
                };

                if (pmsg.HasValue)
                {
                    if (body != "")                    {
                        header.length = DEFAULT_MSG_SIZE + body.Length + 1;
                        int packetlen = MSG_HEADER_SIZE + header.length;
                        pbuf = new byte[packetlen + 4];
                        BinaryPrimitives.WriteInt32LittleEndian(pbuf.AsSpan(0), packetlen);
                        WriteMsgHeader(pbuf, 4, header);
                        WriteDefaultMessage(pbuf, 4 + MSG_HEADER_SIZE, pmsg.Value);

                        byte[] bb = Ansi.GetBytesWithNul(body);
                        Array.Copy(bb, 0, pbuf, 4 + MSG_HEADER_SIZE + DEFAULT_MSG_SIZE, bb.Length);
                    }
                    else
                    {
                        header.length = DEFAULT_MSG_SIZE;
                        int packetlen = MSG_HEADER_SIZE + header.length;
                        pbuf = new byte[packetlen + 4];
                        BinaryPrimitives.WriteInt32LittleEndian(pbuf.AsSpan(0), packetlen);
                        WriteMsgHeader(pbuf, 4, header);
                        WriteDefaultMessage(pbuf, 4 + MSG_HEADER_SIZE, pmsg.Value);
                    }
                }
                else
                {
                    if (body != "")          // 短消息：长度为负
                    {
                        Globals.MainOutMessage?.Invoke("[DBG] SendShort " + body);
                        header.length = -(body.Length + 1);
                        int packetlen = MSG_HEADER_SIZE + Math.Abs(header.length);
                        pbuf = new byte[packetlen + 4];
                        BinaryPrimitives.WriteInt32LittleEndian(pbuf.AsSpan(0), packetlen);
                        WriteMsgHeader(pbuf, 4, header);

                        byte[] bb = Ansi.GetBytesWithNul(body);
                        Array.Copy(bb, 0, pbuf, 4 + MSG_HEADER_SIZE, bb.Length);
                    }
                }

                Globals.SendUserSocket(GateIndex, pbuf);
            }
            catch
            {
                Globals.MainOutMessage("Exception SendSocket..");
            }
        }

        public virtual void SendDefMessage(int msg, int recog, int param, int tag, int series, string addstr)
        {
            Def = MakeDefaultMsg((ushort)msg, recog, (ushort)param, (ushort)tag, (ushort)series);
            if (addstr != "")
                SendSocket(Def, EDCode.EncodeString(addstr));
            else
                SendSocket(Def, "");
        }

        public virtual void GuildRankChanged(int rank, string rname)
        {
            GuildRank = rank;
            GuildRankName = rname;
            SendMsg(this, RM_CHANGEGUILDNAME, 0, 0, 0, 0, "");
        }
    }
}
