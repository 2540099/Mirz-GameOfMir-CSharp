using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;

namespace Mir200
{
    /// <summary>RunSock.pas：网关里登记的一个用户连接。</summary>
    public class TUserInfo
    {
        public int UserHandle;
        public int UserGateIndex;
        public string UserId = "";
        public string UserName = "";
        public string UserAddress = "";
        public int Certification;
        public int ClientVersion;
        public uint OpenTime;
        public object UCret;        // TUserHuman（登录完成前为 null）
        public object UEngine;      // 所属引擎（登录完成前为 null）
        public object FEngine;      // TFrontEngine（FrnEngn/FrnEngn.cs；登录完成前为 null）
        public bool Enabled;
        public int UserListIndex;
    }

    public partial class TRunSocket
    {
        // ------------------------------------------------------------------
        // ExecGateBuffers（RunSock.pas 783）：粘包/半包重组的入口
        //
        // 【事实】按 TMsgHeader 逐帧切分：
        //   1. 把新数据追加到 CGate.ReceiveBuffer
        //   2. 循环：头部 Code 不等于 $AA55AA55 就前移 1 字节重新对齐
        //   3. 长度够一整帧才调用 ExecGateMsg；不够就 break
        //   4. 结束时把剩余不足一帧的字节留在 ReceiveBuffer 里
        // ------------------------------------------------------------------
        public void ExecGateBuffers(int gindex, TRunGateInfo CGate, byte[] pBuffer, int buflen)
        {
            try
            {
                if (pBuffer != null)
                {
                    int oldlen = CGate.ReceiveBuffer?.Length ?? 0;
                    var nb = new byte[oldlen + buflen];
                    if (oldlen > 0) Array.Copy(CGate.ReceiveBuffer, 0, nb, 0, oldlen);
                    Array.Copy(pBuffer, 0, nb, oldlen, buflen);
                    CGate.ReceiveBuffer = nb;
                }
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("Exception] ExecGateBuffers->pBuffer");
            }

            int len = (CGate.ReceiveBuffer?.Length ?? 0);
            int pos = 0;

            try
            {
                int hdrSize = System.Runtime.InteropServices.Marshal.SizeOf<TMsgHeader>();

                while (len >= hdrSize)
                {
                    var header = StructIO.BytesToStruct<TMsgHeader>(CGate.ReceiveBuffer, pos);

                    if (header.Code == unchecked((int)0xAA55AA55))
                    {
                        if (len < hdrSize + header.length) break;

                        var body = new byte[header.length];
                        Array.Copy(CGate.ReceiveBuffer, pos + hdrSize, body, 0, header.length);

                        ExecGateMsg(gindex, CGate, header, body, header.length);

                        pos += hdrSize + header.length;
                        len -= hdrSize + header.length;
                    }
                    else
                    {
                        pos += 1;
                        len -= 1;
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("Exception] ExecGateBuffers->@pwork,ExecGateMsg");
            }

            try
            {
                if (len > 0)
                {
                    var rest = new byte[len];
                    Array.Copy(CGate.ReceiveBuffer, pos, rest, 0, len);
                    CGate.ReceiveBuffer = rest;
                    CGate.ReceiveLen = len;
                }
                else
                {
                    CGate.ReceiveBuffer = null;
                    CGate.ReceiveLen = 0;
                }
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("Exception] ExecGateBuffers->FreeMem");
            }
        }

        // ------------------------------------------------------------------
        // ExecGateMsg（RunSock.pas 709）：按 Ident 分派网关包
        // ------------------------------------------------------------------
        public void ExecGateMsg(int gindex, TRunGateInfo CGate, TMsgHeader pheader, byte[] pdata, int len)
        {
            int debug = 0;
            try
            {
                switch (pheader.Ident)
                {
                    case GM_OPEN:
                        {
                            debug = 1;
                            int uidx = OpenNewUser(pheader.SNumber, pheader.UserGateIndex,
                                                   Lat1Str(pdata), CGate.UserList);
                            SendServerUserIndex(gindex, pheader.SNumber, pheader.UserGateIndex, uidx + 1);
                        }
                        break;

                    case GM_CLOSE:
                        debug = 2;
                        CloseUser(gindex, pheader.SNumber);
                        break;

                    case GM_CHECKCLIENT:
                        debug = 3;
                        CGate.NeedCheck = true;
                        break;

                    case GM_RECEIVE_OK:
                        debug = 4;
                        CGate.GateSyncMode = 0;
                        CGate.SendDataCount = 0;
                        break;

                    case GM_DATA:
                        {
                            debug = 5;
                            TUserInfo puser = null;

                            if (pheader.UserListIndex >= 1)
                            {
                                int uidx = pheader.UserListIndex - 1;
                                if (uidx < CGate.UserList.Count)
                                {
                                    puser = CGate.UserList[uidx] as TUserInfo;
                                    if (puser != null && puser.UserHandle != pheader.SNumber)
                                        puser = null;
                                }
                            }

                            if (puser == null)
                            {
                                for (int i = 0; i < CGate.UserList.Count; i++)
                                {
                                    var u = CGate.UserList[i] as TUserInfo;
                                    if (u == null) continue;
                                    if (u.UserHandle == pheader.SNumber) { puser = u; break; }
                                }
                            }

                            debug = 6;
                            if (puser != null)
                            {
                                if (puser.UCret != null && puser.UEngine != null)
                                {
                                    if (puser.Enabled)
                                    {
                                        int dmsize = System.Runtime.InteropServices.Marshal.SizeOf<TDefaultMessage>();
                                        if (len >= dmsize)
                                        {
                                            var dm = StructIO.BytesToStruct<TDefaultMessage>(pdata, 0);
                                            string body = "";
                                            if (len > dmsize)
                                                body = StrPasBytes(pdata, dmsize, len - dmsize);

                                            Globals.ProcessUserMessage?.Invoke((TUserHuman)puser.UCret, dm, body);
                                        }
                                    }
                                }
                                else
                                {
                                    // 认证阶段：默认钩子转调 RunSocket.Auth.cs 的 DoClientCertification
                                    Globals.DoClientCertification?.Invoke(gindex, puser, pheader.SNumber, Lat1Str(pdata));
                                }
                            }
                            else
                            {
                                Globals.MainOutMessage?.Invoke("[DBG] GM_DATA no-user SNumber=" + pheader.SNumber + " idx=" + pheader.UserListIndex + " len=" + len + " cnt=" + CGate.UserList.Count);
                            }
                        }
                        break;
                }
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("[Exception] ExecGateMsg.. " + debug);
            }
        }

        // ---- 辅助：Latin-1 取串（原代码直接 StrPas(PChar)） ----
        private static string Lat1Str(byte[] b) => b == null ? "" : System.Text.Encoding.Latin1.GetString(b);

        private static string Lat1Str(byte[] b, int off, int count)
            => b == null ? "" : System.Text.Encoding.Latin1.GetString(b, off, count);

        // ---- 对应原版 pbody: PChar 的 StrPas(pbody)：取到第一个 #0 为止 ----
        // 原版 ProcessUserMessage 里 body := StrPas(pbody)；pbody 不是按长度切的，
        // 而是以 #0 结尾的串。网关包体尾部常带 0x00 填充，若整段当 body 交给
        // Decode6BitBuf，遇到 < $3C 的字节会走 else 分支把 bufpos 归 0，
        // 末尾 buf[bufpos]:=#0 就会把已解出的首字节抹成 0（StrPas 于是返回空串）。
        private static string StrPasBytes(byte[] b, int off, int count)
        {
            if (b == null || count <= 0 || off >= b.Length) return "";
            int end = off + count;
            if (end > b.Length) end = b.Length;
            int p = off;
            while (p < end && b[p] != 0) p++;
            return System.Text.Encoding.Latin1.GetString(b, off, p - off);
        }

        // ------------------------------------------------------------------
        // 登录相关入口（RunSock.pas 314 / 342 / 471）
        // ------------------------------------------------------------------

        private readonly TCriticalSection ruLock = new TCriticalSection();

        /// <summary>
        /// OpenNewUser（314）：在网关的用户表里占一个空位并返回下标。
        /// 【事实】优先填 `nil` 空位，没有空位才追加；返回的是 0 基下标。
        /// </summary>
        public int OpenNewUser(int shandle, int uindex, string addr, TList ulist)
        {
            var uinfo = new TUserInfo
            {
                UserId = "",
                UserName = "",
                UserAddress = addr,
                UserHandle = shandle,
                UserGateIndex = uindex,
                Certification = 0,
                UEngine = null,
                FEngine = null,
                UCret = null,
                OpenTime = DelphiSys.GetTickCount(),
                Enabled = false,
            };

            for (int i = 0; i < ulist.Count; i++)
            {
                if (ulist[i] == null)
                {
                    ulist[i] = uinfo;   // 复用空位
                    return i;
                }
            }
            ulist.Add(uinfo);
            return ulist.Count - 1;
        }

        /// <summary>
        /// CloseUser（342）：按 (网关, 句柄) 关闭一个用户。
        /// 【事实】四段 try/except 各自只打日志；命中后把槽位置 `nil`（不删元素）再 break。
        /// `FrmIDSoc.SendUserClose` 与 `FrontEngine.UserSocketHasClosed` 走钩子，
        /// 已分别转发到 IdSrv/IdSrvClient.cs 与 FrnEngn/FrnEngn.cs。
        /// </summary>
        public void CloseUser(int gateindex, int uhandle)
        {
            if (gateindex < 0 || gateindex >= MAXGATE) return;
            if (GateArr[gateindex].UserList == null) return;

            try
            {
                ruLock.Enter();
                try
                {
                    for (int i = 0; i < GateArr[gateindex].UserList.Count; i++)
                    {
                        if (GateArr[gateindex].UserList[i] == null) continue;
                        var puser = (TUserInfo)GateArr[gateindex].UserList[i];
                        if (puser.UserHandle != uhandle) continue;

                        try
                        {
                            if (puser.FEngine != null)
                                Globals.UserSocketHasClosed(puser.FEngine, gateindex, puser.UserHandle);
                        }
                        catch { Globals.MainOutMessage("[RunSock] TRunSocket.CloseUser exception 1"); }

                        try
                        {
                            if (puser.UCret is TUserHuman hum)
                                hum.UserSocketClosed = true;
                        }
                        catch { Globals.MainOutMessage("[RunSock] TRunSocket.CloseUser exception 2"); }

                        try
                        {
                            if (puser.UCret is TUserHuman hum2 && ((TCreature)hum2).BoGhost)
                            {
                                if (!hum2.SoftClosed)   // 非软关闭才通知登录服
                                    Globals.SendUserClose(puser.UserId, puser.Certification);
                            }
                        }
                        catch { Globals.MainOutMessage("[RunSock] TRunSocket.CloseUser exception 3"); }

                        try
                        {
                            GateArr[gateindex].UserList[i] = null;
                        }
                        catch { Globals.MainOutMessage("[RunSock] TRunSocket.CloseUser exception 4"); }

                        break;
                    }
                }
                catch { Globals.MainOutMessage("[RunSock] TRunSocket.CloseUser exception"); }
                finally { ruLock.Leave(); }
            }
            catch { }
        }

        /// <summary>
        /// UserLoadingOk（RunSock.pas 570）：角色对象建好后，把它绑定到网关用户槽。
        /// 【事实】只按 (gateindex, shandle) 找第一个匹配项；FEngine 置 nil，
        ///         UEngine 指向引擎，UCret 指向角色对象。
        /// </summary>
        public void UserLoadingOk(int gateindex, int shandle, object cret)
        {
            if (gateindex < 0 || gateindex >= MAXGATE) return;
            if (GateArr[gateindex].UserList == null) return;

            ruLock.Enter();
            try
            {
                for (int i = 0; i < GateArr[gateindex].UserList.Count; i++)
                {
                    var puser = GateArr[gateindex].UserList[i] as TUserInfo;
                    if (puser == null) continue;
                    if (puser.UserHandle == shandle)
                    {
                        puser.FEngine = null;
                        puser.UEngine = Globals.UserEngine;
                        puser.UCret = cret;
                        break;
                    }
                }
            }
            finally
            {
                ruLock.Leave();
            }
        }

        /// <summary>
        /// SendServerUserIndex（471）：把分配的 UserListIndex（1 基）发回网关。
        /// 【事实】header.Code = $AA55AA55、Length = 0。
        /// </summary>
        /// <summary>
        /// CloseUserId（RunSock.pas 466）：按账号或认证号踢人。
        /// 命中后：通知前端线程 → 标记 EmergencyClose → 发强制断开帧 → 槽位置空。
        /// </summary>
        public void CloseUserId(string uid, int cert)
        {
            for (int gi = 0; gi < MAXGATE; gi++)
            {
                if (!GateArr[gi].Connected || GateArr[gi].UserList == null) continue;
                for (int k = 0; k < GateArr[gi].UserList.Count; k++)
                {
                    var pu = GateArr[gi].UserList[k] as TUserInfo;
                    if (pu == null) continue;
                    if (pu.UserId == uid || pu.Certification == cert)
                    {
                        if (pu.FEngine != null)
                            Globals.UserSocketHasClosed?.Invoke(pu.FEngine, gi, pu.UserHandle);
                        if (pu.UCret is TUserHuman hum)
                        {
                            hum.EmergencyClose = true;
                            hum.UserSocketClosed = true;
                            SendForcedClose(gi, pu.UserHandle);
                        }
                        GateArr[gi].UserList[k] = null;   // 原文只置空，不删除槽位
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// SendForcedClose（RunSock.pas 428）：给网关发「强制断开」帧。
        /// 与 SendServerUserIndex 不同，这一帧带 4 字节长度前缀（原文 Move(packetlen, pbuf^, 4)）。
        /// </summary>
        public void SendForcedClose(int gindex, int uhandle)
        {
            if (gindex < 0 || gindex >= MAXGATE) return;
            if (!GateArr[gindex].Connected) return;

            var def = MakeDefaultMsg((ushort)SM_OUTOFCONNECTION, 0, 0, 0, 0);
            int defsize = System.Runtime.CompilerServices.Unsafe.SizeOf<TDefaultMessage>();
            int packetlen = MSG_HEADER_SIZE + defsize;

            var header = new TMsgHeader
            {
                Code = unchecked((int)0xaa55aa55),
                SNumber = uhandle,
                UserGateIndex = 0,
                Ident = GM_DATA,
                UserListIndex = 0,
                temp = 0,
                length = defsize,
            };

            byte[] buf = new byte[4 + packetlen];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(0), packetlen);
            EDCode.WriteMsgHeader(buf, 4, header);
            System.Runtime.InteropServices.MemoryMarshal.Write(buf.AsSpan(4 + MSG_HEADER_SIZE), in def);

            SendGateBytes(gindex, buf);
        }

        public void SendServerUserIndex(int gindex, int shandle, int userGateIndex, int index)
        {
            if (gindex < 0 || gindex >= MAXGATE) return;
            if (!GateArr[gindex].Connected) return;

            var header = new TMsgHeader
            {
                Code = unchecked((int)0xaa55aa55),
                SNumber = shandle,
                UserGateIndex = (ushort)userGateIndex,
                Ident = GM_SERVERUSERINDEX,
                UserListIndex = (ushort)index,
                length = 0,
            };
            byte[] buf = new byte[MSG_HEADER_SIZE];
            EDCode.WriteMsgHeader(buf, 0, header);
            SendGateBytes(gindex, buf);
        }
    }
}
