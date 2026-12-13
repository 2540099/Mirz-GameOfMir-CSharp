using System;
using Mir200.Common;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// svMain.pas 的主循环骨架。
    ///
    /// 【事实】TFrmMain.RunTimerTimer（1222）的全部内容就是下面的 5 步 + 250ms 统计；
    /// 界面刷新（Timer1Timer）与服务器关闭流程不在此处。
    /// </summary>
    public static partial class TServerMain
    {
        private static int rcount;
        internal static uint runstart;
        public static int curruncount;
        public static int minruncount;

        /// <summary>svMain.dfm 的 GateSocket（TServerSocket）。</summary>
        public static TGateSocketServer GateServer;

        /// <summary>
        /// 对应 DFM 里 GateSocket.Active = TRUE、Port = 5000（SERVERBASEPORT）。
        /// 原文在 FormCreate 时即开始监听；这里由宿主（TFrmMain）在初始化时调用。
        /// </summary>
        public static bool StartGateSocket(int port = TRunSocket.SERVERBASEPORT)
        {
            StopGateSocket();
            GateServer = new TGateSocketServer();
            bool ok = GateServer.Start(port);
            if (ok) Globals.MainOutMessage("GateSocket listen " + port + "..");
            return ok;
        }

        /// <summary>关闭 GateSocket 监听（FormDestroy / 关服时调用）。</summary>
        public static void StopGateSocket()
        {
            GateServer?.Stop();
            GateServer = null;
        }

        /// <summary>
        /// svMain.pas 599：Application.OnException —— 有 Sender 时记
        /// `Sender.ClassName + ':' + E.Message`，否则只记 `E.Message`。
        /// 【推断】WinForms 没有“发异常的组件”这一概念，接入点（Program.Main 的
        /// Application.ThreadException）传 null，等价于原文的 `Sender = nil` 分支。
        /// </summary>
        public static void OnProgramException(object sender, Exception e)
        {
            if (e == null) return;
            if (sender != null)
                MainOutMessage(sender.GetType().Name + ":" + e.Message);
            else
                MainOutMessage(e.Message);
        }

        /// <summary>RunTimerTimer（svMain.pas 1222）：每个 tick 调用一次。</summary>
        public static void RunTick()
        {
            if (Globals.ServerReady)
            {
                Globals.RunSocket?.Invoke();          // RunSocket.Run
                Globals.DecodeSocStr?.Invoke();       // FrmIDSoc.DecodeSocStr
                Globals.UserEngine.ExecuteRun();      // UserEngine.ExecuteRun
                Globals.EventMan.Run();               // EventMan.Run

                if (Globals.ServerIndex == 0)
                    Globals.SrvMsgRun?.Invoke();      // FrmSrvMsg.Run
                else
                    Globals.MsgClientRun?.Invoke();   // FrmMsgClient.Run
            }

            rcount++;
            if (GetTickCount() - runstart > 250)
            {
                runstart = GetTickCount();
                curruncount = rcount;
                if (minruncount > curruncount) minruncount = curruncount;
                rcount = 0;
            }
        }

        /// <summary>
        /// MakeStoneMines（svMain.pas 1125）：给所有矿区地图铺满矿点。
        /// 【事实】原代码最后一行 EventMan.AddEvent 是注释掉的——矿点只登记到地图，
        ///         不进事件表（靠玩家挖矿时直接查地图）。
        /// </summary>
        public static void MakeStoneMines()
        {
            for (int i = 0; i < Globals.GrobalEnvir.Count; i++)
            {
                var env = (TEnvirnoment)Globals.GrobalEnvir[i];
                if (env.MineMap <= 0) continue;

                for (int x = 0; x < env.MapWidth; x++)
                {
                    for (int y = 0; y < env.MapHeight; y++)
                    {
                        if (env.MineMap == 1)
                            _ = new TStoneMineEvent(env, x, y, ET_MINE);
                        else
                            _ = new TStoneMineEvent(env, x, y, ET_MINE2);
                    }
                }
            }
        }
    }
}
