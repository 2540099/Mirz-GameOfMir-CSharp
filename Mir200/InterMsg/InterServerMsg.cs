using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// InterServerMsg.pas TServerShiftUserInfo：换服时写到共享目录的角色快照。
    /// 原文是 packed-ish 记录（string[14] 定长），这里只按字段语义保存；
    /// 只有 MsgGetUserServerChange 用到它（校验和按原记录的字节和计算）。
    /// </summary>
    public class TServerShiftUserInfo
    {
        public ShortString14 UserName;
        public FDBRecord rcd;
        public int Certification;
        public ShortString14 GroupOwner;
        public ShortString14[] GroupMembers = NewStrings(9);
        public bool BoHearCry;
        public bool BoHearWhisper;
        public bool BoHearGuildMsg;
        public bool BoSysopMode;
        public bool BoSuperviserMode;
        public ShortString14[] WhisperBlockNames = NewStrings(10);
        public TSlaveInfo[] Slaves = new TSlaveInfo[5];
        public uint waittime;
        public byte[] ExtraAbil = new byte[6];
        public uint[] ExtraAbilTimes = new uint[6];

        private static ShortString14[] NewStrings(int n)
        {
            var a = new ShortString14[n];
            return a;
        }
    }

    // ------------------------------------------------------------------
    // TServerShiftUserInfo 的「内存镜像」结构（InterServerMsg.pas 14-38）。
    //
    // 【事实】原代码 WriteShiftUserData 用 FileWrite(fhandle, psui^, sizeof(...))
    //         把记录原样写进共享文件，MsgGetUserServerChange 再按同尺寸读回。
    //         这里用一个字段顺序/对齐规则一致的 blittable 结构生成同等字节：
    //         Delphi 默认 {$A8}，string[N] 对齐 1、integer 对齐 4、FDBRecord 对齐 8。
    // 【事实】按 Delphi 默认对齐手算：UserName 15（补到 16）→ FDBRecord 4944
    //   →Certification 4 → GroupOwner 15 → GroupMembers 135 → 5×Boolean
    //   → WhisperBlockNames 150 → Slaves(5×36，补到 4 对齐) 180
    //   → waittime 4 → ExtraAbil 6 →（补 2）→ ExtraAbilTimes 24 = 5488 字节。
    //   C# 镜像用同样的自然对齐（默认 Pack=0），`--sizes` 实测也是 5488。
    // ------------------------------------------------------------------
    [System.Runtime.CompilerServices.InlineArray(9)]
    public struct ShortString14x9 { private ShortString14 _e0; }

    [System.Runtime.CompilerServices.InlineArray(10)]
    public struct ShortString14x10 { private ShortString14 _e0; }

    [System.Runtime.CompilerServices.InlineArray(5)]
    public struct TSlaveInfo5 { private TSlaveInfo _e0; }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct TServerShiftUserInfoRec
    {
        public ShortString14 UserName;
        public FDBRecord rcd;
        public int Certification;
        public ShortString14 GroupOwner;
        public ShortString14x9 GroupMembers;
        public byte BoHearCry;
        public byte BoHearWhisper;
        public byte BoHearGuildMsg;
        public byte BoSysopMode;
        public byte BoSuperviserMode;
        public ShortString14x10 WhisperBlockNames;
        public TSlaveInfo5 Slaves;
        public uint waittime;
        public Bytes6 ExtraAbil;
        public DWords6 ExtraAbilTimes;
    }

    /// <summary>
    /// TServerShiftUserInfo ↔ 原始记录字节的互转（WriteShiftUserData / MsgGetUserServerChange 共用）。
    /// </summary>
    public static class ShiftUserInfoCodec
    {
        /// <summary>Delphi `sizeof(TServerShiftUserInfo)` 的镜像尺寸（本移植实测 5492）。</summary>
        public static int StructSize => Unsafe.SizeOf<TServerShiftUserInfoRec>();

        public static byte[] ToBytes(TServerShiftUserInfo s)
        {
            var rec = default(TServerShiftUserInfoRec);
            rec.UserName = s.UserName;
            rec.rcd = s.rcd;
            rec.Certification = s.Certification;
            rec.GroupOwner = s.GroupOwner;
            for (int i = 0; i < 9; i++) rec.GroupMembers[i] = s.GroupMembers[i];
            rec.BoHearCry = (byte)(s.BoHearCry ? 1 : 0);
            rec.BoHearWhisper = (byte)(s.BoHearWhisper ? 1 : 0);
            rec.BoHearGuildMsg = (byte)(s.BoHearGuildMsg ? 1 : 0);
            rec.BoSysopMode = (byte)(s.BoSysopMode ? 1 : 0);
            rec.BoSuperviserMode = (byte)(s.BoSuperviserMode ? 1 : 0);
            for (int i = 0; i < 10; i++) rec.WhisperBlockNames[i] = s.WhisperBlockNames[i];
            for (int i = 0; i < 5; i++) rec.Slaves[i] = s.Slaves[i];
            rec.waittime = s.waittime;
            for (int i = 0; i < 6; i++)
            {
                rec.ExtraAbil[i] = s.ExtraAbil[i];
                rec.ExtraAbilTimes[i] = s.ExtraAbilTimes[i];
            }

            var span = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref rec, 1));
            return span.ToArray();
        }

        public static TServerShiftUserInfo FromBytes(byte[] buf, int offset = 0)
        {
            var span = new ReadOnlySpan<byte>(buf, offset, StructSize);
            var rec = MemoryMarshal.Read<TServerShiftUserInfoRec>(span);

            var s = new TServerShiftUserInfo
            {
                UserName = rec.UserName,
                rcd = rec.rcd,
                Certification = rec.Certification,
                GroupOwner = rec.GroupOwner,
                BoHearCry = rec.BoHearCry != 0,
                BoHearWhisper = rec.BoHearWhisper != 0,
                BoHearGuildMsg = rec.BoHearGuildMsg != 0,
                BoSysopMode = rec.BoSysopMode != 0,
                BoSuperviserMode = rec.BoSuperviserMode != 0,
                waittime = rec.waittime,
            };
            for (int i = 0; i < 9; i++) s.GroupMembers[i] = rec.GroupMembers[i];
            for (int i = 0; i < 10; i++) s.WhisperBlockNames[i] = rec.WhisperBlockNames[i];
            for (int i = 0; i < 5; i++) s.Slaves[i] = rec.Slaves[i];
            for (int i = 0; i < 6; i++)
            {
                s.ExtraAbil[i] = rec.ExtraAbil[i];
                s.ExtraAbilTimes[i] = rec.ExtraAbilTimes[i];
            }
            return s;
        }
    }

    /// <summary>InterServerMsg.pas TServerMsgInfo。</summary>
    public class TServerMsgInfo
    {
        public object Socket;
        public string SocData = "";
    }

    /// <summary>
    /// InterServerMsg.pas：区服之间的消息总线（原 TFrmSrvMsg 窗体，去掉界面）。
    ///
    /// 协议文本：`(ident/snum64/body64)(...)`，外层圆括号分帧，
    /// `DecodeSocStr` 每收到一段就转发给其他服务器，并处理属于自己的消息。
    /// Socket 用 object 代表；真正发送由 Globals.InterServerSendText 钩子完成。
    /// </summary>
    public class TFrmSrvMsg
    {
        public const int MAXSERVER = 10;

        public TUserHuman WorkHum = new TUserHuman();
        public TServerMsgInfo[] ServerArr = new TServerMsgInfo[MAXSERVER];

        public TFrmSrvMsg()
        {
            for (int i = 0; i < MAXSERVER; i++) ServerArr[i] = new TServerMsgInfo();
        }

        /// <summary>Initialize：原代码只是把 MsgServer 监听端口设为 MsgServerPort。</summary>
        public void Initialize()
        {
            // 监听由宿主程序完成；这里只记录端口
            Globals.InterServerListenPort = Globals.MsgServerPort;
        }

        public void ClientConnect(object socket)
        {
            for (int i = 0; i < MAXSERVER; i++)
            {
                if (ServerArr[i].Socket == null)
                {
                    ServerArr[i].Socket = socket;
                    ServerArr[i].SocData = "";
                    break;
                }
            }
        }

        public void ClientDisconnect(object socket)
        {
            for (int i = 0; i < MAXSERVER; i++)
            {
                if (ReferenceEquals(ServerArr[i].Socket, socket))
                {
                    ServerArr[i].Socket = null;
                    ServerArr[i].SocData = "";
                    break;
                }
            }
        }

        public void ClientRead(object socket, string text)
        {
            for (int i = 0; i < MAXSERVER; i++)
            {
                if (ReferenceEquals(ServerArr[i].Socket, socket))
                {
                    ServerArr[i].SocData += text;
                    break;
                }
            }
        }

        /// <summary>SendSocket（172）：`(str)` 外层括号是分帧标记。</summary>
        public void SendSocket(object socket, string str)
        {
            Globals.InterServerSendText?.Invoke(socket, "(" + str + ")");
        }

        public void SendServerSocket(string msgstr)
        {
            for (int i = 0; i < MAXSERVER; i++)
            {
                if (ServerArr[i].Socket != null)
                    SendSocket(ServerArr[i].Socket, msgstr);
            }
        }

        /// <summary>DecodeSocStr（193）：处理一个槽位的缓冲。</summary>
        public void DecodeSocStr(TServerMsgInfo ps)
        {
            if (DelphiString.Pos(")", ps.SocData) <= 0) return;
            try
            {
                string BufStr = ps.SocData;
                ps.SocData = "";
                while (DelphiString.Pos(")", BufStr) > 0)
                {
                    BufStr = ArrestStringEx(BufStr, "(", ")", out string str);
                    if (str != "")
                    {
                        // 先转发给其他服务器
                        for (int i = 0; i < MAXSERVER; i++)
                        {
                            if (ServerArr[i].Socket != null && !ReferenceEquals(ServerArr[i].Socket, ps.Socket))
                                SendSocket(ServerArr[i].Socket, str);
                        }

                        string body = GetValidStr3(str, out string head, new[] { '/' });
                        body = GetValidStr3(body, out string snumstr, new[] { '/' });
                        int ident = Str_ToInt(head, 0);
                        int snum = Str_ToInt(EDCode.DecodeString(snumstr), -1);
                        switch (ident)
                        {
                            case ISM_USERSERVERCHANGE: MsgGetUserServerChange(snum, body); break;
                            case ISM_CHANGESERVERRECIEVEOK: MsgGetUserChangeServerRecieveOk(snum, body); break;
                            case ISM_USERLOGON: MsgGetUserLogon(snum, body); break;
                            case ISM_USERLOGOUT: MsgGetUserLogout(snum, body); break;
                            case ISM_WHISPER: MsgGetWhisper(snum, body); break;
                            case ISM_SYSOPMSG: MsgGetSysopMsg(snum, body); break;
                            case ISM_ADDGUILD: MsgGetAddGuild(snum, body); break;
                            case ISM_DELGUILD: MsgGetDelGuild(snum, body); break;
                            case ISM_RELOADGUILD: MsgGetReloadGuild(snum, body); break;
                            case ISM_GUILDMSG: MsgGetGuildMsg(snum, body); break;
                            case ISM_CHATPROHIBITION: MsgGetChatProhibition(snum, body); break;
                            case ISM_CHATPROHIBITIONCANCEL: MsgGetChatProhibitionCancel(snum, body); break;
                            case ISM_CHANGECASTLEOWNER: MsgGetChangeCastleOwner(snum, body); break;
                            case ISM_RELOADCASTLEINFO: MsgGetReloadCastleAttackers(snum); break;
                            case ISM_RELOADADMIN: MsgGetReloadAdmin(); break;
                        }
                    }
                    else
                        break;
                }
                ps.SocData = BufStr + ps.SocData;
            }
            catch
            {
                TServerMain.MainOutMessage("[Exception] FrmIdSoc.DecodeSocStr");
            }
        }

        /// <summary>MsgGetUserServerChange（297）：读共享目录里的换服快照并校验字节和。</summary>
        public void MsgGetUserServerChange(int snum, string body)
        {
            string ufilename = EDCode.DecodeString(body);
            TServerShiftUserInfo psui = null;
            if (Globals.ServerIndex == snum)
            {
                try
                {
                    string path = Globals.ShareBaseDir + ufilename;
                    int csum = 0, filechecksum = 0;
                    if (File.Exists(Compat.Ansi.RealPath(path)))
                    {
                        byte[] all = File.ReadAllBytes(Compat.Ansi.RealPath(path));
                        // 原文按 sizeof(TServerShiftUserInfo) 读结构，再读 4 字节校验；
                        // 这里按「除末尾 4 字节外全部」作为结构体段，逐字节求和。
                        int structsize = Math.Max(0, all.Length - 4);
                        csum = ChecksumBytes(all, structsize);
                        filechecksum = structsize + 4 <= all.Length
                            ? BitConverter.ToInt32(all, structsize)
                            : 0;
                        // 原文直接 FileRead(psui^, sizeof(...)) 整块读回；这里按同一布局反序列化。
                        if (structsize == ShiftUserInfoCodec.StructSize && csum == filechecksum)
                            psui = ShiftUserInfoCodec.FromBytes(all, 0);
                    }
                    try { File.Delete(Compat.Ansi.RealPath(path)); } catch { }

                    if (psui != null && csum == filechecksum)
                    {
                        Globals.UserEngine.AddServerWaitUser(psui);
                        Globals.UserEngine.SendInterServerMsg(
                            DelphiString.IntToStr(ISM_CHANGESERVERRECIEVEOK) + "/" +
                            EDCode.EncodeString(DelphiString.IntToStr(Globals.ServerIndex)) + "/" +
                            EDCode.EncodeString(ufilename));
                    }
                }
                catch
                {
                    TServerMain.MainOutMessage("[Exception] MsgGetUserServerChange..");
                }
            }
        }

        private static int ChecksumBytes(byte[] buf, int len)
        {
            int csum = 0;
            for (int i = 0; i < len && i < buf.Length; i++) csum += buf[i];
            return csum;
        }

        public void MsgGetUserChangeServerRecieveOk(int snum, string body)
        {
            string ufilename = EDCode.DecodeString(body);
            Globals.UserEngine.GetISMChangeServerReceive(ufilename);
        }

        public void MsgGetUserLogon(int snum, string body)
        {
            string uname = EDCode.DecodeString(body);
            Globals.UserEngine.OtherServerUserLogon(snum, uname);
        }

        public void MsgGetUserLogout(int snum, string body)
        {
            string uname = EDCode.DecodeString(body);
            Globals.UserEngine.OtherServerUserLogout(snum, uname);
        }

        public void MsgGetWhisper(int snum, string body)
        {
            if (snum == Globals.ServerIndex)
            {
                string str = EDCode.DecodeString(body);
                str = GetValidStr3(str, out string uname, new[] { '/' });
                var hum = Globals.UserEngine.GetUserHuman(uname);
                if (hum != null) hum.WhisperRe(str);
            }
        }

        public void MsgGetSysopMsg(int snum, string body)
        {
            Globals.UserEngine.SysMsgAll(EDCode.DecodeString(body));
        }

        public void MsgGetAddGuild(int snum, string body)
        {
            body = EDCode.DecodeString(body);
            string mname = GetValidStr3(body, out string gname, new[] { '/' });
            Globals.GuildMan.AddGuild(gname, mname);
        }

        public void MsgGetDelGuild(int snum, string body)
        {
            Globals.GuildMan.DelGuild(EDCode.DecodeString(body));
        }

        public void MsgGetReloadGuild(int snum, string body)
        {
            string gname = EDCode.DecodeString(body);
            if (snum == 0)
            {
                var g = Globals.GuildMan.GetGuild(gname);
                if (g != null)
                {
                    g.LoadGuild();
                    Globals.UserEngine.GuildMemberReLogin(g);
                }
            }
            else
            {
                if (Globals.ServerIndex != snum)
                {
                    var g = Globals.GuildMan.GetGuild(gname);
                    if (g != null)
                    {
                        g.LoadGuildFile(gname + "." + DelphiString.IntToStr(snum));
                        Globals.UserEngine.GuildMemberReLogin(g);
                        g.SaveGuild();
                    }
                }
            }
        }

        public void MsgGetGuildMsg(int snum, string body)
        {
            string str = EDCode.DecodeString(body);
            str = GetValidStr3(str, out string gname, new[] { '/' });
            if (gname != "")
            {
                var g = Globals.GuildMan.GetGuild(gname);
                if (g != null) g.GuildMsg(str);
            }
        }

        public void MsgGetChatProhibition(int snum, string body)
        {
            string str = EDCode.DecodeString(body);
            str = GetValidStr3(str, out string whostr, new[] { '/' });
            str = GetValidStr3(str, out string minstr, new[] { '/' });
            if (whostr != "") WorkHum.CmdAddShutUpList(whostr, minstr, false);
        }

        public void MsgGetChatProhibitionCancel(int snum, string body)
        {
            string whostr = EDCode.DecodeString(body);
            if (whostr != "") WorkHum.CmdDelShutUpList(whostr, false);
        }

        public void MsgGetChangeCastleOwner(int snum, string body)
        {
            string gldstr = EDCode.DecodeString(body);
            WorkHum.CmdChangeUserCastleOwner(gldstr, false);
        }

        public void MsgGetReloadCastleAttackers(int snum)
        {
            Globals.UserCastle.LoadAttackerList();
        }

        public void MsgGetReloadAdmin()
        {
            Forms.TFrmDB.LoadAdminFiles();
        }

        /// <summary>Run（482）：逐个槽位处理缓冲。</summary>
        public void Run()
        {
            for (int i = 0; i < MAXSERVER; i++)
            {
                if (ServerArr[i].Socket != null)
                    DecodeSocStr(ServerArr[i]);
            }
        }
    }
}
