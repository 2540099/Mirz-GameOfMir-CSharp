using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// InterMsgClient.pas 19-179：TFrmMsgClient —— 子服连主服的客户端。
    ///
    /// 协议与 InterServerMsg 相同：`(ident/EncodeString(snum)/body...)`，
    /// 只是子服**不转发**，直接交给 FrmSrvMsg 的处理器。
    /// socket 用 object/布尔状态抽象，实际连接由宿主通过 Globals.MsgClientConnect 完成。
    /// </summary>
    public class TFrmMsgClient
    {
        private uint start;
        private string SocData = "";
        public object Socket;
        public bool Connected;
        public string Address = "";
        public int Port;

        /// <summary>Initialize（43）：记录主服地址与端口。</summary>
        public void Initialize()
        {
            Address = Globals.MsgServerAddress;
            Port = Globals.MsgServerPort;
            start = GetTickCount();
        }

        public void ClientConnect(object socket)
        {
            Socket = socket;
            Connected = true;
            SocData = "";
        }

        public void ClientDisconnect()
        {
            Connected = false;
            Socket = null;
        }

        public void ClientRead(string text)
        {
            SocData += text;
        }

        /// <summary>SendSocket（74）：`(str)`，未连接时丢弃。</summary>
        public void SendSocket(string str)
        {
            if (!Connected) return;
            Globals.MsgClientSendText?.Invoke(Socket, "(" + str + ")");
        }

        /// <summary>DecodeSocStr（82）：与主服相同的 14 种 ISM_，但不转发。</summary>
        public void DecodeSocStr()
        {
            if (DelphiString.Pos(")", SocData) <= 0) return;

            try
            {
                string BufStr = SocData;
                SocData = "";
                while (DelphiString.Pos(")", BufStr) > 0)
                {
                    BufStr = ArrestStringEx(BufStr, "(", ")", out string str);
                    if (str != "")
                    {
                        string body = GetValidStr3(str, out string head, new[] { '/' });
                        body = GetValidStr3(body, out string snumstr, new[] { '/' });
                        int ident = Str_ToInt(head, 0);
                        int snum = Str_ToInt(EDCode.DecodeString(snumstr), -1);
                        var srv = Globals.SrvMsg;
                        switch (ident)
                        {
                            case ISM_USERSERVERCHANGE: srv.MsgGetUserServerChange(snum, body); break;
                            case ISM_USERLOGON: srv.MsgGetUserLogon(snum, body); break;
                            case ISM_USERLOGOUT: srv.MsgGetUserLogout(snum, body); break;
                            case ISM_WHISPER: srv.MsgGetWhisper(snum, body); break;
                            case ISM_SYSOPMSG: srv.MsgGetSysopMsg(snum, body); break;
                            case ISM_ADDGUILD: srv.MsgGetAddGuild(snum, body); break;
                            case ISM_DELGUILD: srv.MsgGetDelGuild(snum, body); break;
                            case ISM_RELOADGUILD: srv.MsgGetReloadGuild(snum, body); break;
                            case ISM_GUILDMSG: srv.MsgGetGuildMsg(snum, body); break;
                            case ISM_CHATPROHIBITION: srv.MsgGetChatProhibition(snum, body); break;
                            case ISM_CHATPROHIBITIONCANCEL: srv.MsgGetChatProhibitionCancel(snum, body); break;
                            case ISM_CHANGECASTLEOWNER: srv.MsgGetChangeCastleOwner(snum, body); break;
                            case ISM_RELOADCASTLEINFO: srv.MsgGetReloadCastleAttackers(snum); break;
                            case ISM_RELOADADMIN: srv.MsgGetReloadAdmin(); break;
                        }
                    }
                    else
                        break;
                }
                SocData = BufStr + SocData;
            }
            catch
            {
                TServerMain.MainOutMessage("[Exception] FrmIdSoc.DecodeSocStr");
            }
        }

        /// <summary>Run（158）：断线时每 20 秒重连一次，然后处理缓冲。</summary>
        public void Run()
        {
            if (!Connected)
            {
                if (GetTickCount() - start > 20 * 1000)
                {
                    start = GetTickCount();
                    Globals.MsgClientConnect?.Invoke();
                }
            }
            DecodeSocStr();
        }
    }
}
