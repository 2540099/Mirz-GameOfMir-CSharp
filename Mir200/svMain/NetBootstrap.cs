using System;
using Mir200.Common;

namespace Mir200
{
    /// <summary>
    /// 把三个互联通道的协议层接到真实 TCP 上：
    ///   - FrmIDSoc（登录服客户端，主动连 IDSAddr:IDSPort）
    ///   - FrmSrvMsg（主服区服总线，监听 MsgServerPort）
    ///   - FrmMsgClient（子服客户端，主动连 MsgSrvAddr:MsgSrvPort）
    ///
    /// 【事实】MasSock.pas 没有被 M2Server.dpr 的 uses 引用、也没有任何单元引用它，
    /// 因此原 exe 里根本不存在 5600 监听；这里同样不启动它（TFrmMasSoc 类仅作为未链接单元的留存）。
    ///
    /// 协议层仍由各自的 TFrm* 类处理，这里只提供 TTextPeer 作为 Socket 身份。
    /// </summary>
    public static class NetBootstrap
    {
        private static TTextSocketClient _idSrv;
        private static TTextSocketClient _msgClient;
        private static TTextSocketServer _msgServer;
        private static bool _started;

        public static void Start()
        {
            if (_started) return;
            _started = true;

            // ---- 发送钩子：Socket 身份 = TTextPeer ----
            Globals.IdSrvSendText = (sock, text) => (sock as TTextPeer)?.SendText(text);
            Globals.MsgClientSendText = (sock, text) => (sock as TTextPeer)?.SendText(text);
            Globals.InterServerSendText = (sock, text) => (sock as TTextPeer)?.SendText(text);

            // ---- 登录服客户端 ----
            _idSrv = new TTextSocketClient
            {
                OnConnect = p => Globals.IdSrv.IDSocketConnect(p),
                OnDisconnect = () => Globals.IdSrv.IDSocketDisconnect(),
                OnText = t => Globals.IdSrv.IDSocketRead(t),
            };
            Globals.IdSrvConnect = ConnectIdSrv;
            Globals.FrmIDSocInitialize = () =>
            {
                Globals.IdSrv.Initialize();
                Globals.DecodeSocStr = () => Globals.IdSrv.DecodeSocStr();
            };

            // ---- 子服客户端 ----
            _msgClient = new TTextSocketClient
            {
                OnConnect = p => Globals.MsgClient.ClientConnect(p),
                OnDisconnect = () => Globals.MsgClient.ClientDisconnect(),
                OnText = t => Globals.MsgClient.ClientRead(t),
            };
            Globals.MsgClientConnect = ConnectMsgClient;

            // ---- 主服区服总线（InterServerMsg.MsgServer）----
            _msgServer = new TTextSocketServer
            {
                Port = Globals.MsgServerPort,
                OnAccept = p => Globals.SrvMsg.ClientConnect(p),
                OnDisconnect = p => Globals.SrvMsg.ClientDisconnect(p),
                OnText = (p, t) => Globals.SrvMsg.ClientRead(p, t),
            };
            _msgServer.Start();
        }

        public static void Stop()
        {
            try { _idSrv?.Disconnect(); } catch { }
            try { _msgClient?.Disconnect(); } catch { }
            try { _msgServer?.Stop(); } catch { }
        }

        private static void ConnectIdSrv()
        {
            if (_idSrv == null || _idSrv.Active) return;
            _idSrv.Address = Globals.IdSrvAddress;
            _idSrv.Port = Globals.IdSrvPort;
            _idSrv.Connect();
        }

        private static void ConnectMsgClient()
        {
            if (_msgClient == null || _msgClient.Active) return;
            _msgClient.Address = Globals.MsgServerAddress;
            _msgClient.Port = Globals.MsgServerPort;
            _msgClient.Connect();
        }
    }
}
