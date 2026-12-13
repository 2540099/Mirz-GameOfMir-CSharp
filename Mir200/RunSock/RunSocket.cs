using System;
using System.Collections.Generic;
using System.IO;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>RunSock.pas 25：!runaddr.txt 的「远端地址 → 对外地址」映射项。</summary>
    public struct TRAddr
    {
        public ShortString20 RemoteAddr;
        public ShortString20 PublicAddr;
    }

    /// <summary>RunSock.pas 10：单个网关连接的发送状态。</summary>
    public class TRunGateInfo
    {
        public bool Connected;
        /// <summary>真实 socket（RunSock.pas 的 TCustomWinSocket）；由 TGateSocketServer 接入。</summary>
        public IGateSocket Socket;
        public string PublicAddress = "";
        /// <summary>0: disconnected, 1: good, 2: heavy traffic</summary>
        public int Status;
        public uint SendDataTime;
        public TList SendBuffers;          // 每项是 byte[]，前 4 字节为长度
        public int curbuffercount;
        public int remainbuffercount;
        public int sendbytes;
        public int sendsoccount;
        public int worksendbytes;
        public int worksendsoccount;
        public uint sendchecktime;
        public bool NeedCheck;
        public int GateSyncMode;
        public int SendDataCount;
        public uint WaitTime;

        // ---- 接收侧 ----
        public byte[] ReceiveBuffer;
        public int ReceiveLen;
        public TList UserList = new TList();   // 元素为 TUserInfo
    }

    /// <summary>
    /// RunSock.pas 的 TRunSocket —— 「发送侧」：
    /// SendUserSocket（入队）/ SendGateBuffers（合包 + 分块发送 + SENDCHECKBLOCK 断点）/
    /// Run（排空 + 统计 + 心跳）。
    ///
    /// 【实现】真实 socket 走 IGateSocket（见 RunSock/GateSocket.cs）；
    /// 无 socket 的自测场景退回 Globals.SendToGate 钩子，等价于原文的 Socket.SendBuf。
    public partial class TRunSocket
    {
        public const int MAXGATE = 20;
        public const int SERVERBASEPORT = 5000;
        public const string GATEADDRFILE = ".\\!runaddr.txt";
        public const int MAX_PUBADDR = 30;

        public readonly TRunGateInfo[] GateArr = new TRunGateInfo[MAXGATE];
        public uint gateloadtesttime;
        public int cursoctime;
        public int maxsoctime;

        /// <summary>RunSock.pas 72：!runaddr.txt 的白名单（LoadRunAddress）。</summary>
        private readonly TStringList RunAddressList = new TStringList();
        /// <summary>RunSock.pas 73：原文从未给 MaxPubAddr 赋值（始终 0），照抄。</summary>
        private int MaxPubAddr;
        private readonly TRAddr[] PubAddrTable = new TRAddr[MAX_PUBADDR];
        public int DecGateIndex;

        public TRunSocket()
        {
            for (int i = 0; i < MAXGATE; i++)
            {
                GateArr[i] = new TRunGateInfo();
                GateArr[i].Connected = false;
                GateArr[i].Socket = null;
                GateArr[i].NeedCheck = false;
                GateArr[i].curbuffercount = 0;
                GateArr[i].remainbuffercount = 0;
                GateArr[i].sendchecktime = GetTickCount();
                GateArr[i].sendbytes = 0;
                GateArr[i].sendsoccount = 0;
            }
            LoadRunAddress();
            DecGateIndex = 0;
        }

        // ------------------------------------------------------------------
        // LoadRunAddress（142）
        // 【事实】原文直接 LoadFromFile；文件缺失会抛异常。这里保留同样的载入语义，
        //         但把缺失/读失败折成日志，避免无 !runaddr.txt 的自测环境在构造时就崩。
        // ------------------------------------------------------------------
        private void LoadRunAddress()
        {
            RunAddressList.Clear();
            try
            {
                if (File.Exists(Compat.Ansi.RealPath(GATEADDRFILE)))
                    RunAddressList.LoadFromFile(GATEADDRFILE);
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("[RunSock] LoadRunAddress exception");
            }
            MudUtil.CheckListValid(RunAddressList);
        }

        /// <summary>IsValidGateAddr（148）：按 !runaddr.txt 精确匹配（区分大小写）。</summary>
        public bool IsValidGateAddr(string addr)
        {
            bool result = false;
            ruLock.Enter();
            try
            {
                for (int i = 0; i < RunAddressList.Count; i++)
                {
                    if (RunAddressList[i] == addr)
                    {
                        result = true;
                        break;
                    }
                }
            }
            finally { ruLock.Leave(); }
            return result;
        }

        /// <summary>GetPublicAddr（165）：原文 MaxPubAddr 恒为 0，所以总是原样返回。</summary>
        private string GetPublicAddr(string raddr)
        {
            string result = raddr;
            for (int i = 0; i < MaxPubAddr; i++)
            {
                if (PubAddrTable[i].RemoteAddr.Value == raddr)
                {
                    result = PubAddrTable[i].PublicAddr.Value;
                    break;
                }
            }
            return result;
        }

        // ------------------------------------------------------------------
        // Connect（178）：占一个空闲网关槽。
        // 【事实】ServerReady=FALSE 时直接关掉刚接入的 socket（日志 'Not ready <addr>'）。
        // ------------------------------------------------------------------
        public void Connect(IGateSocket socket)
        {
            if (Globals.ServerReady)
            {
                string remote = socket.RemoteAddress;
                for (int i = 0; i < MAXGATE; i++)
                {
                    if (!GateArr[i].Connected)
                    {
                        var gate = GateArr[i];
                        gate.Connected = true;
                        gate.Socket = socket;
                        gate.PublicAddress = GetPublicAddr(remote);
                        gate.Status = 1;
                        gate.UserList = new TList();
                        gate.ReceiveBuffer = null;
                        gate.ReceiveLen = 0;
                        gate.SendBuffers = new TList();
                        gate.NeedCheck = false;
                        gate.GateSyncMode = 0;
                        gate.SendDataCount = 0;
                        gate.SendDataTime = GetTickCount();
                        Globals.MainOutMessage?.Invoke("Gate " + i + " Opened..");
                        break;
                    }
                }
            }
            else
            {
                Globals.MainOutMessage?.Invoke("Not ready " + socket.RemoteAddress);
                socket.Close();
            }
        }

        /// <summary>Disconnect（215）：等价 CloseGate。</summary>
        public void Disconnect(IGateSocket socket) => CloseGate(socket);

        /// <summary>SocketError（220）：关掉连接并把 ErrorCode 清零。</summary>
        public void SocketError(IGateSocket socket, ref int errorCode)
        {
            if (socket.Connected) socket.Close();
            errorCode = 0;
        }

        /// <summary>SocketRead（226）：把该 socket 的已收字节交给 ExecGateBuffers。</summary>
        public void SocketRead(IGateSocket socket)
        {
            for (int i = 0; i < MAXGATE; i++)
            {
                if (ReferenceEquals(GateArr[i].Socket, socket))
                {
                    try
                    {
                        int len = socket.ReceiveLength;
                        var p = new byte[len];
                        socket.ReceiveBuf(p, len);
                        ExecGateBuffers(i, GateArr[i], p, len);
                    }
                    catch
                    {
                        Globals.MainOutMessage?.Invoke("Exception] SocketRead");
                    }
                    break;
                }
            }
        }

        /// <summary>CloseAllGate（247）。</summary>
        public void CloseAllGate()
        {
            for (int i = 0; i < MAXGATE; i++)
                if (GateArr[i].Socket != null)
                    CloseGate(GateArr[i].Socket);
        }

        /// <summary>
        /// CloseGate（256）：清空该网关上的全部用户。
        /// 【事实】每个用户：UCret 存在则 EmergencyClose=TRUE；非 SoftClosed 才通知登录服；
        ///         槽位只置 nil（不 Dispose 列表本身），随后释放收/发缓冲并断开槽位。
        /// </summary>
        public void CloseGate(IGateSocket socket)
        {
            try
            {
                ruLock.Enter();
                for (int i = 0; i < MAXGATE; i++)
                {
                    if (!ReferenceEquals(GateArr[i].Socket, socket)) continue;

                    var ulist = GateArr[i].UserList;
                    for (int j = 0; j < ulist.Count; j++)
                    {
                        var uinf = ulist[j] as TUserInfo;
                        if (uinf == null) continue;
                        if (uinf.UCret is TUserHuman hum)
                        {
                            hum.EmergencyClose = true;
                            if (!hum.SoftClosed)
                                Globals.SendUserClose?.Invoke(uinf.UserId, uinf.Certification);
                        }
                        ulist[j] = null;
                    }

                    GateArr[i].ReceiveBuffer = null;
                    GateArr[i].ReceiveLen = 0;
                    GateArr[i].SendBuffers = null;
                    GateArr[i].Connected = false;
                    GateArr[i].Socket = null;
                    Globals.MainOutMessage?.Invoke("Gate " + i + " Closed..");
                    break;
                }
            }
            finally { ruLock.Leave(); }
        }

        /// <summary>
        /// 发送一块已编码包：优先走真实 socket，其次走 Globals.SendToGate 钩子。
        /// 原文直接 Socket.SendBuf；钩子是 C# 侧为无 socket 自测保留的等价入口。
        /// </summary>
        public bool SendGateBytes(int gindex, byte[] buf)
        {
            if (gindex < 0 || gindex >= MAXGATE) return false;
            var sock = GateArr[gindex].Socket;
            if (sock != null)
                return sock.Send(buf, buf.Length);
            return Globals.SendToGate != null && Globals.SendToGate(gindex, buf);
        }

        /// <summary>把一块已编码好的包挂到该网关的发送队列（RunSock.pas 523）。</summary>
        public void SendUserSocket(int gindex, byte[] pbuf)
        {
            if (pbuf == null) return;

            bool flag = false;
            if (gindex >= 0 && gindex < MAXGATE)
            {
                var gate = GateArr[gindex];
                // 原文条件：SendBuffers<>nil 且 Connected 且 Socket<>nil。
                // 无 socket 的自测场景用 Globals.SendToGate 钩子顶替 Socket，故一并放行。
                if (gate.SendBuffers != null && gate.Connected &&
                    (gate.Socket != null || Globals.SendToGate != null))
                {
                    // 【事实】原代码里按 SENDBLOCK 分块的整段是注释掉的，这里同样直接入队
                    gate.SendBuffers.Add(pbuf);
                    flag = true;
                }
            }

            // flag = false 时原代码 FreeMem(pbuf) —— C# 交给 GC
            _ = flag;
        }

        /// <summary>
        /// SendGateBuffers（RunSock.pas 842）：
        /// 先把相邻且合计小于 SENDBLOCK 的包合并，再逐块发送。
        /// </summary>
        public bool SendGateBuffers(int gindex, TRunGateInfo CGate, TList slist)
        {
            if (slist.Count == 0) return true;
            uint start = GetTickCount();

            // 同步等待模式：2 秒内不发送
            if (CGate.GateSyncMode > 0)
            {
                if (GetTickCount() - CGate.WaitTime > 2000)
                {
                    CGate.GateSyncMode = 0;
                    CGate.SendDataCount = 0;
                }
                return true;      // 原代码直接 exit（Result 仍是 TRUE）
            }

            // ---- 合包 ----
            try
            {
                int curn = 0;
                while (true)
                {
                    if (curn + 1 >= slist.Count) break;

                    int len = BitConverter.ToInt32((byte[])slist[curn], 0);
                    int newlen = BitConverter.ToInt32((byte[])slist[curn + 1], 0);

                    if (len + newlen < Globals.SENDBLOCK)
                    {
                        var psend = (byte[])slist[curn];
                        var pwork = (byte[])slist[curn + 1];
                        slist.Delete(curn + 1);

                        int totlen = len + newlen;
                        var pnew = new byte[4 + totlen];
                        BitConverter.GetBytes(totlen).CopyTo(pnew, 0);
                        Array.Copy(psend, 4, pnew, 4, len);
                        Array.Copy(pwork, 4, pnew, 4 + len, newlen);
                        slist[curn] = pnew;
                    }
                    else curn++;
                }
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("Exception SendGateBuffers..");
            }

            // ---- 发送（RunSock.pas 896-960）----
            // 【事实】原文按 SENDBLOCK 分块 SendBuf，并在发送前做 SENDCHECKBLOCK 断点：
            //   与已发送字节合计越界时，先给网关发 GM_RECEIVE_OK 心跳并进入 GateSyncMode=1
            //   （最多等 2 秒），本帧不再发送；单包自身就超限则直接丢弃。
            while (slist.Count > 0)
            {
                var buf = (byte[])slist[0];
                if (buf == null) { slist.Delete(0); continue; }

                int sendlen = BitConverter.ToInt32(buf, 0);

                if (CGate.GateSyncMode == 0 &&
                    sendlen + CGate.SendDataCount >= Globals.SENDCHECKBLOCK)
                {
                    if (CGate.SendDataCount == 0 && sendlen >= Globals.SENDCHECKBLOCK)
                    {
                        // 单包就超过检查阈值：丢弃
                        slist.Delete(0);
                    }
                    else
                    {
                        SendGateCheck(CGate.Socket, GM_RECEIVE_OK);
                        CGate.GateSyncMode = 1;
                        CGate.WaitTime = GetTickCount();
                    }
                    break;
                }

                // 原文先出队再发送：发送失败不回滚（由 TCP/网关侧处理）
                slist.Delete(0);

                int off = 4;
                while (sendlen > 0)
                {
                    if (sendlen >= Globals.SENDBLOCK)
                    {
                        if (CGate.Socket != null)
                        {
                            if (CGate.Socket.Connected)
                                SendGateChunk(gindex, CGate.Socket, buf, off, Globals.SENDBLOCK);
                            CGate.worksendsoccount++;
                            CGate.worksendbytes += Globals.SENDBLOCK;
                        }
                        else if (Globals.SendToGate != null)
                        {
                            // 自测钩子顶替 Socket；原文没有这条路径，也不计统计
                            SendGateChunk(gindex, null, buf, off, Globals.SENDBLOCK);
                        }
                        CGate.SendDataCount += Globals.SENDBLOCK;
                        off += Globals.SENDBLOCK;
                        sendlen -= Globals.SENDBLOCK;
                    }
                    else
                    {
                        if (CGate.Socket != null)
                        {
                            if (CGate.Socket.Connected)
                                SendGateChunk(gindex, CGate.Socket, buf, off, sendlen);
                            CGate.worksendsoccount++;
                            CGate.worksendbytes += sendlen;
                            CGate.SendDataCount += sendlen;
                        }
                        else if (Globals.SendToGate != null)
                        {
                            SendGateChunk(gindex, null, buf, off, sendlen);
                            CGate.SendDataCount += sendlen;
                        }
                        sendlen = 0;
                        break;
                    }
                }

                if (GetTickCount() - start > (uint)Globals.SocLimitTime)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// 发送分块：真实 socket 走 IGateSocket.Send；无 socket 时退回 Globals.SendToGate
        /// 钩子（自测用），语义等价于原文的 `Socket.SendBuf(pwork^, len)`。
        /// </summary>
        private bool SendGateChunk(int gindex, IGateSocket sock, byte[] buf, int offset, int count)
        {
            if (sock != null)
            {
                if (offset == 0 && count == buf.Length)
                    return sock.Send(buf, count);
                var chunk = new byte[count];
                Array.Copy(buf, offset, chunk, 0, count);
                return sock.Send(chunk, count);
            }

            if (Globals.SendToGate != null)
            {
                byte[] chunk = (offset == 0 && count == buf.Length) ? buf : new byte[count];
                if (!ReferenceEquals(chunk, buf))
                    Array.Copy(buf, offset, chunk, 0, count);
                return Globals.SendToGate(gindex, chunk);
            }
            return false;
        }

        /// <summary>Run（RunSock.pas 966）：每 tick 排空各网关的发送队列。</summary>
        public void Run()
        {
            uint start = GetTickCount();
            if (Globals.ServerReady)
            {
                try
                {
                    // Gate Load Test（GATELOAD 为 !setup.txt 配置，默认 0 不启用）
                    if (Globals.GATELOAD > 0)
                    {
                        if (GetTickCount() - gateloadtesttime >= 100)
                        {
                            gateloadtesttime = GetTickCount();
                            for (int i = 0; i < MAXGATE; i++)
                                if (GateArr[i].SendBuffers != null)
                                    for (int k = 0; k < Globals.GATELOAD; k++)
                                        SendGateLoadTest(i);
                        }
                    }

                    for (int i = 0; i < MAXGATE; i++)
                    {
                        var pgate = GateArr[i];
                        if (pgate.SendBuffers == null) continue;

                        pgate.curbuffercount = pgate.SendBuffers.Count;
                        if (!SendGateBuffers(i, pgate, pgate.SendBuffers))
                        {
                            pgate.remainbuffercount = pgate.SendBuffers.Count;
                            break;
                        }
                        pgate.remainbuffercount = pgate.SendBuffers.Count;
                    }

                    for (int i = 0; i < MAXGATE; i++)
                    {
                        var pgate = GateArr[i];
                        if (!pgate.Connected) continue;

                        if (GetTickCount() - pgate.sendchecktime >= 1000)
                        {
                            pgate.sendchecktime = GetTickCount();
                            pgate.sendbytes = pgate.worksendbytes;
                            pgate.sendsoccount = pgate.worksendsoccount;
                            pgate.worksendbytes = 0;
                            pgate.worksendsoccount = 0;
                        }
                        if (pgate.NeedCheck)
                        {
                            pgate.NeedCheck = false;
                            SendGateCheck(pgate.Socket, GM_CHECKSERVER);
                        }
                    }
                }
                catch
                {
                    Globals.MainOutMessage?.Invoke("[RunSock] TRunSocket.Run exception");
                }
            }

            cursoctime = (int)(GetTickCount() - start);
            if (cursoctime > maxsoctime) maxsoctime = cursoctime;
        }

        /// <summary>SendGateLoadTest（406）：GATELOAD 压测包。</summary>
        public void SendGateLoadTest(int gindex)
        {
            var pbuf = new byte[4 + 1];
            BitConverter.GetBytes(1).CopyTo(pbuf, 0);
            pbuf[4] = 0;
            SendUserSocket(gindex, pbuf);
        }

        /// <summary>
        /// SendGateCheck（452）：直接向网关 socket 写一个 20 字节 TMsgHeader
        /// （Code=$AA55AA55、SNumber=0、Ident=msg、Length=0），**不入发送队列**。
        /// </summary>
        public void SendGateCheck(IGateSocket socket, int msg)
        {
            if (socket == null || !socket.Connected) return;

            var header = new TMsgHeader
            {
                Code = unchecked((int)0xAA55AA55),
                SNumber = 0,
                Ident = (ushort)msg,
                length = 0,
            };
            var buf = new byte[20];
            EDCode.WriteMsgHeader(buf, 0, header);
            socket.Send(buf, buf.Length);
        }
    }
}
