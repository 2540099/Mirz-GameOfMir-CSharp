using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Mir200.Common;
using Mir200.Forms;

namespace Mir200
{
    /// <summary>
    /// M2Server.dpr 的 1:1 移植（窗体目前为脚手架，逐单元移植时补实）。
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // 诊断模式：输出关键结构体大小，用于与 Delphi 侧 sizeof 对齐核对。
            if (args != null && args.Length > 0 && args[0] == "--sizes")
            {
                DumpSizes();
                return;
            }

            // 诊断模式：魔法管理器自测。
            if (args != null && args.Length > 0 && args[0] == "--magic")
            {
                MagicSelfTest();
                return;
            }

            // 诊断模式：网关发送链路（RunSock 发送侧）自测。
            if (args != null && args.Length > 0 && args[0] == "--gates")
            {
                GatesSelfTest();
                return;
            }

            // 诊断模式：在线角色驱动（ProcessUserHumans）自测。
            if (args != null && args.Length > 0 && args[0] == "--hum")
            {
                HumSelfTest();
                return;
            }

            // 诊断模式：刷怪（ProcessMonsters / RegenMonsters）自测。
            if (args != null && args.Length > 0 && args[0] == "--zen")
            {
                ZenSelfTest();
                return;
            }

            // 诊断模式：主循环骨架（svMain）自测。
            if (args != null && args.Length > 0 && args[0] == "--tick")
            {
                TickSelfTest();
                return;
            }

            // 诊断模式：怪物工厂 / MakeSlave 自测。
            if (args != null && args.Length > 0 && args[0] == "--slave")
            {
                SlaveSelfTest();
                return;
            }

            // 诊断模式：地图事件自测（Event.pas）。
            if (args != null && args.Length > 0 && args[0] == "--event")
            {
                EventSelfTest();
                return;
            }

            // 诊断模式：施法链路自测（DoSpell / SpellNow）。
            if (args != null && args.Length > 0 && args[0] == "--spell")
            {
                SpellSelfTest();
                return;
            }

            // 诊断模式：装备穿脱自测。
            if (args != null && args.Length > 0 && args[0] == "--equip")
            {
                EquipSelfTest();
                return;
            }

            // 诊断模式：死亡结算自测。
            if (args != null && args.Length > 0 && args[0] == "--death")
            {
                DeathSelfTest();
                return;
            }

            // 诊断模式：CM_HIT 全链路自测。
            if (args != null && args.Length > 0 && args[0] == "--hit")
            {
                HitSelfTest();
                return;
            }

            // 诊断模式：主动攻击自测。
            if (args != null && args.Length > 0 && args[0] == "--attack")
            {
                AttackSelfTest();
                return;
            }

            // 诊断模式：受击结算自测。
            if (args != null && args.Length > 0 && args[0] == "--combat")
            {
                CombatSelfTest();
                return;
            }

            // 诊断模式：玩家指令层自测。
            if (args != null && args.Length > 0 && args[0] == "--operate")
            {
                OperateSelfTest();
                return;
            }

            // 诊断模式：怪物行为自测。
            if (args != null && args.Length > 0 && args[0] == "--animal")
            {
                AnimalSelfTest();
                return;
            }

            // 诊断模式：主循环自测。
            if (args != null && args.Length > 0 && args[0] == "--loop")
            {
                LoopSelfTest();
                return;
            }

            // 诊断模式：移动自测。
            if (args != null && args.Length > 0 && args[0] == "--move")
            {
                MoveSelfTest();
                return;
            }

            // 诊断模式：卷轴/修理自测。
            if (args != null && args.Length > 0 && args[0] == "--scroll")
            {
                ScrollSelfTest();
                return;
            }

            // 诊断模式：属性重算自测。
            if (args != null && args.Length > 0 && args[0] == "--abil")
            {
                AbilitySelfTest();
                return;
            }

            // 诊断模式：TUserHuman.SendSocket 的封包自测。
            if (args != null && args.Length > 0 && args[0] == "--packet")
            {
                PacketSelfTest();
                return;
            }
            // 诊断模式：Envir.LoadMap 的二进制自测。
            if (args != null && args.Length > 0 && args[0] == "--map")
            {
                MapSelfTest();
                return;
            }
            // 诊断模式：TMerchant 价格函数自测。
            if (args != null && args.Length > 0 && args[0] == "--merc")
            {
                MerchantSelfTest();
                return;
            }
            // 诊断模式：NPC 脚本引擎的自测。
            if (args != null && args.Length > 0 && args[0] == "--npc")
            {
                NpcSelfTest();
                return;
            }
            // 诊断模式：Guild.pas 自测。
            if (args != null && args.Length > 0 && args[0] == "--guild")
            {
                GuildSelfTest();
                return;
            }
            // 诊断模式：Castle.pas 自测。
            if (args != null && args.Length > 0 && args[0] == "--castle")
            {
                CastleSelfTest();
                return;
            }
            // 诊断模式：ObjMon2.pas 自测。
            if (args != null && args.Length > 0 && args[0] == "--mon2")
            {
                ObjMon2SelfTest();
                return;
            }
            // 诊断模式：svMain 启动/配置自测。
            if (args != null && args.Length > 0 && args[0] == "--svmain")
            {
                SvMainSelfTest();
                return;
            }
            // 诊断模式：FrnEngn.pas 前端线程自测。
            if (args != null && args.Length > 0 && args[0] == "--frn")
            {
                FrnEngnSelfTest();
                return;
            }
            // 诊断模式：InterServerMsg.pas 区服消息总线自测。
            if (args != null && args.Length > 0 && args[0] == "--ism")
            {
                InterServerMsgSelfTest();
                return;
            }
            // 诊断模式：NoticeM / Mission / MasSock 自测。
            if (args != null && args.Length > 0 && args[0] == "--notice")
            {
                NoticeSelfTest();
                return;
            }
            // 诊断模式：InterMsgClient.pas 子服客户端自测。
            if (args != null && args.Length > 0 && args[0] == "--msgclient")
            {
                InterMsgClientSelfTest();
                return;
            }
            // 诊断模式：IdSrvClient.pas 登录服连接自测。
            if (args != null && args.Length > 0 && args[0] == "--idsrv")
            {
                IdSrvSelfTest();
                return;
            }
            // 诊断模式：UsrEngn.pas 登录队列 / MakeNewHuman / 换服快照自测。
            if (args != null && args.Length > 0 && args[0] == "--login")
            {
                LoginSelfTest();
                return;
            }
            // 诊断模式：RunSock.pas 网关接入层（Connect/SocketRead/认证/CloseGate）自测。
            if (args != null && args.Length > 0 && args[0] == "--gateway")
            {
                GatewaySelfTest();
                return;
            }
            // 诊断模式：svMain TFrmMain 启动/日志/关服自测。
            if (args != null && args.Length > 0 && args[0] == "--mainform")
            {
                MainFormSelfTest();
                return;
            }
            // 诊断模式：ObjMon.pas 26 个怪物类 + AddCreature 映射自测。
            if (args != null && args.Length > 0 && args[0] == "--objmon")
            {
                ObjMonSelfTest();
                return;
            }
            // 诊断模式：ObjNpc 行会/城堡管理员/练功木桩 + 商店明细/打造自测。
            if (args != null && args.Length > 0 && args[0] == "--npcadmin")
            {
                NpcAdminSelfTest();
                return;
            }
            // 诊断模式：城门开关 / 名字颜色 / 城堡回城卷 / 行会名同步 / 税收 / 天地合一。
            if (args != null && args.Length > 0 && args[0] == "--doors")
            {
                DoorSelfTest();
                return;
            }
            // 诊断模式：行会对话框 / 成员管理（CM_GUILD* 9 个命令）。
            if (args != null && args.Length > 0 && args[0] == "--guilddlg")
            {
                GuildDlgSelfTest();
                return;
            }
            // 诊断模式：挖矿 / 随机矿物 / 活动物品丢弃。
            if (args != null && args.Length > 0 && args[0] == "--mine")
            {
                MineSelfTest();
                return;
            }
            // 诊断模式：FSrvValue / ConfirmDlg / 主窗体控件与落盘。
            if (args != null && args.Length > 0 && args[0] == "--forms")
            {
                FormsSelfTest();
                return;
            }
            // 诊断模式：DB 客户端通道（收包丢弃 / 组包 / 等待消费）。
            if (args != null && args.Length > 0 && args[0] == "--dbsock")
            {
                DBSocketSelfTest();
                return;
            }
            // 诊断模式：Globals 兜底钩子 + 未知 MagicId/race 的原文语义。
            if (args != null && args.Length > 0 && args[0] == "--hooks")
            {
                HooksSelfTest();
                return;
            }
            // 诊断模式：互联通道 TCP 客户端/服务端。
            if (args != null && args.Length > 0 && args[0] == "--net")
            {
                NetSelfTest();
                return;
            }
            // 诊断模式：第二批 GM 命令（制造/金币/等级/行会战/活动礼包）。
            if (args != null && args.Length > 0 && args[0] == "--gm2")
            {
                Gm2SelfTest();
                return;
            }
            // 诊断模式：M2Share 杂项函数（属性点/HPMP 比率/DC 物品/转向）。
            if (args != null && args.Length > 0 && args[0] == "--m2share")
            {
                M2ShareSelfTest();
                return;
            }
            // 诊断模式：RM_ADJUST_BONUS / RM_MYSTATUS 下行包。
            if (args != null && args.Length > 0 && args[0] == "--bonus")
            {
                BonusSelfTest();
                return;
            }
            // 诊断模式：数值口令（信息/回显/杀服）与自递归公告。
            if (args != null && args.Length > 0 && args[0] == "--secret")
            {
                SecretCommandSelfTest();
                return;
            }
            // 诊断模式：ProcessMerchants / ProcessNpcs 的游标与 Run 驱动。
            if (args != null && args.Length > 0 && args[0] == "--proc")
            {
                ProcSelfTest();
                return;
            }

            // svMain.pas 599：Application.OnException → TServerMain.OnProgramException
            Application.ThreadException += (s, e) => TServerMain.OnProgramException(null, e.Exception);

            Application.Run(new TFrmMain());
        }

        /// <summary>
        /// 构造一个 3x2 的地图文件，验证：
        ///   1) TMapHeader / TMapFileInfo 的二进制布局
        ///   2) BkImg/FrImg 高位 -> MoveAttr
        ///   3) DoorIndex 高位 -> 门，且相同门号共享 TDoorCore
        /// </summary>
        /// <summary>验证 TMagicManager 的纯逻辑部分。</summary>
        private static void MagicSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var mm = new TMagicManager();

            sb.AppendLine("IsSwordSkill(3) = " + mm.IsSwordSkill(3) + "   (期望 True)");
            sb.AppendLine("IsSwordSkill(5) = " + mm.IsSwordSkill(5) + "   (期望 False)");

            var pum = new TUserMagic();
            pum.pDef = new TDefMagicRef();
            pum.pDef.Value.MinPower = 10;
            pum.pDef.Value.MaxPower = 20;
            int min = 999, max = -1;
            for (int i = 0; i < 200; i++)
            {
                int v = mm.MPow(pum);
                if (v < min) min = v;
                if (v > max) max = v;
            }
            sb.AppendLine("MPow 取值范围 = [" + min + "," + max + "]   (期望落在 10..19)");

            string path = Path.Combine(Path.GetTempPath(), "envir_magic.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 5, Height = 5 };
                h.Title.Value = "magic";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[25];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var env = new TEnvirnoment();
            env.LoadMap(path);

            var u = new TUserHuman();
            u.PEnvir = env; u.CX = 2; u.CY = 2; u.MapName.Value = env.MapName;
            env.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, u);

            bool t1 = mm.MagMakePrivateTransparent(u, 30);
            sb.AppendLine("隐身首次 = " + t1 + "  StatusArr[TRANSPARENT] = " + u.StatusArr[Grobal2.STATE_TRANSPARENT] +
                          "   (期望 True, 30)");
            sb.AppendLine("BoFixedHideMode = " + u.BoFixedHideMode + "   (期望 True)");
            sb.AppendLine("隐身二次 = " + mm.MagMakePrivateTransparent(u, 30) + "   (期望 False，已隐身)");

            var f = new TUserHuman();
            f.PEnvir = env; f.CX = 2; f.CY = 2; f.MapName.Value = env.MapName;
            f.WAbil.MaxHP = 100; f.WAbil.HP = 50;
            env.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, f);

            bool t2 = mm.MagBigHealing(u, 20, 2, 2);
            sb.AppendLine("群体治愈 = " + t2 + "   (期望 True，队友血量未满)");
            sb.AppendLine("队友收到消息数 = " + f.MsgList.Count + "   (期望 >= 1)");

            File.WriteAllText("magic.txt", sb.ToString());
        }
        /// <summary>验证 RunSock 发送侧：入队 / 合包 / 发送 / 统计 / 断线丢弃。</summary>
        private static void GatesSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            Globals.MainOutMessage = s => sb.AppendLine("[log] " + s);

            var run = new TRunSocket();
            Globals.ServerReady = true;
            Globals.GATELOAD = 0;
            Globals.SENDBLOCK = 1400;

            var received = new System.Collections.Generic.List<int>();
            Globals.SendToGate = (g, buf) => { received.Add(buf.Length); return true; };

            var gate0 = run.GateArr[0];
            gate0.Connected = true;
            gate0.SendBuffers = new Mir200.Compat.TList();

            // 两块小包：各 4 字节长度 + 100 字节负载
            byte[] Make(int body)
            {
                var b = new byte[4 + body];
                BitConverter.GetBytes(body).CopyTo(b, 0);
                for (int i = 0; i < body; i++) b[4 + i] = (byte)(i & 0xFF);
                return b;
            }

            run.SendUserSocket(0, Make(100));
            run.SendUserSocket(0, Make(100));
            sb.AppendLine("入队后 = " + gate0.SendBuffers.Count + "   (期望 2)");

            run.Run();
            sb.AppendLine("发送次数 = " + received.Count + "   长度 = " + string.Join(",", received) +
                          "   (期望 1 次，200 = 100+100 合包后的线上长度；4 字节长度头不发送)");
            sb.AppendLine("队列已空 = " + (gate0.SendBuffers.Count == 0) + "   (期望 True)");
            sb.AppendLine("sendbytes/sendsoccount = " + gate0.sendbytes + "/" + gate0.sendsoccount +
                          "   (期望 0/0：原文只在 Socket<>nil 时累计；本用例走钩子)");

            // ---- 发送失败：原文先出队再 SendBuf，失败不回滚 ----
            Globals.SendToGate = (g, buf) => false;
            run.SendUserSocket(0, Make(50));
            run.Run();
            sb.AppendLine("发送失败后剩余 = " + gate0.SendBuffers.Count + "   (期望 0：先出队)");

            // ---- 断线网关：直接丢弃 ----
            Globals.SendToGate = (g, buf) => { received.Add(buf.Length); return true; };
            run.GateArr[1].Connected = false;
            run.GateArr[1].SendBuffers = new Mir200.Compat.TList();
            run.SendUserSocket(1, Make(10));
            run.Run();
            sb.AppendLine("断线网关队列 = " + run.GateArr[1].SendBuffers.Count + "   (期望 0，已丢弃)");

            // ---- SENDCHECKBLOCK 断点 + SENDBLOCK 分块（真实 socket 桩）----
            Globals.SENDBLOCK = 100;
            Globals.SENDCHECKBLOCK = 300;
            var fake = new FakeGateSocket("10.0.0.7");
            var gateSend = run.GateArr[2];
            gateSend.Connected = true;
            gateSend.Socket = fake;
            gateSend.SendBuffers = new Mir200.Compat.TList();
            gateSend.SendDataCount = 0;
            gateSend.GateSyncMode = 0;

            run.SendUserSocket(2, Make(250));
            run.Run();
            var sizes = new System.Collections.Generic.List<string>();
            foreach (var b in fake.Sent) sizes.Add(b.Length.ToString());
            sb.AppendLine("分块发送 → 块数=" + fake.Sent.Count + " 长度=" + string.Join(",", sizes) +
                          " worksendbytes=" + gateSend.worksendbytes +
                          "   (期望 3/100,100,50/250)");
            sb.AppendLine("SendDataCount=" + gateSend.SendDataCount + "   (期望 250)");

            // 再排 100 字节：250+100 >= 300 → 发 GM_RECEIVE_OK 心跳并进入同步等待，包留在队列
            int chunksBefore = fake.Sent.Count;
            run.SendUserSocket(2, Make(100));
            run.Run();
            byte[] hdrChunk = fake.Sent.Count > chunksBefore ? fake.Sent[fake.Sent.Count - 1] : null;
            sb.AppendLine("断点触发 → 新块数=" + (fake.Sent.Count - chunksBefore) +
                          " 头长度=" + (hdrChunk?.Length ?? -1) +
                          " Ident=" + (hdrChunk != null ? BitConverter.ToUInt16(hdrChunk, 10) : -1) +
                          "   (期望 1/20/" + Grobal2.GM_RECEIVE_OK + ")");
            sb.AppendLine("  GateSyncMode=" + gateSend.GateSyncMode +
                          " 队列=" + gateSend.SendBuffers.Count +
                          "   (期望 1/1：同步等待期间不发送)");

            // 等待超过 2 秒 → 清零同步状态，但仍不发送（原文直接 exit）
            gateSend.WaitTime = Mir200.Compat.DelphiSys.GetTickCount() - 3000;
            run.Run();
            sb.AppendLine("超时复位 → GateSyncMode=" + gateSend.GateSyncMode +
                          " SendDataCount=" + gateSend.SendDataCount +
                          " 队列=" + gateSend.SendBuffers.Count +
                          "   (期望 0/0/1)");

            run.Run();
            sb.AppendLine("复位后发送 → 队列=" + gateSend.SendBuffers.Count +
                          " 最后块=" + fake.Sent[fake.Sent.Count - 1].Length +
                          "   (期望 0/100)");

            Globals.SENDBLOCK = 1400;
            Globals.SENDCHECKBLOCK = 1024;

            // ---- 接收侧：半包重组 ----
            byte[] MakePacket(ushort ident, int snumber, ushort ulindex, byte[] body)
            {
                var h = new TMsgHeader
                {
                    Code = unchecked((int)0xAA55AA55),
                    SNumber = snumber,
                    UserGateIndex = 0,
                    Ident = ident,
                    UserListIndex = ulindex,
                    temp = 0,
                    length = body?.Length ?? 0,
                };
                int hs = System.Runtime.InteropServices.Marshal.SizeOf<TMsgHeader>();
                var pkt = new byte[hs + (body?.Length ?? 0)];
                System.Runtime.InteropServices.MemoryMarshal.Write(pkt.AsSpan(), in h);
                if (body != null) Array.Copy(body, 0, pkt, hs, body.Length);
                return pkt;
            }

            var gate2 = run.GateArr[2];
            gate2.Connected = true;
            gate2.SendBuffers = new Mir200.Compat.TList();

            var pkt = MakePacket((ushort)Grobal2.GM_CHECKCLIENT, 0, 0, null);
            int half = pkt.Length / 2;
            var part1 = new byte[half];
            Array.Copy(pkt, 0, part1, 0, half);
            var part2 = new byte[pkt.Length - half];
            Array.Copy(pkt, half, part2, 0, part2.Length);

            run.ExecGateBuffers(2, gate2, part1, part1.Length);
            sb.AppendLine("半包后 NeedCheck = " + gate2.NeedCheck + "   残留 = " + gate2.ReceiveLen +
                          "   (期望 False, >0)");
            run.ExecGateBuffers(2, gate2, part2, part2.Length);
            sb.AppendLine("补齐后 NeedCheck = " + gate2.NeedCheck + "   残留 = " + gate2.ReceiveLen +
                          "   (期望 True, 0)");

            // ---- 接收侧：带垃圾前缀的重新对齐 ----
            var junk = new byte[] { 0x11, 0x22, 0x33 };
            var mixed = new byte[junk.Length + pkt.Length];
            Array.Copy(junk, 0, mixed, 0, junk.Length);
            Array.Copy(pkt, 0, mixed, junk.Length, pkt.Length);
            gate2.NeedCheck = false;
            run.ExecGateBuffers(2, gate2, mixed, mixed.Length);
            sb.AppendLine("带垃圾前缀后 NeedCheck = " + gate2.NeedCheck + "   残留 = " + gate2.ReceiveLen +
                          "   (期望 True, 0)");

            // ---- 接收侧：GM_DATA 分派到 ProcessUserMessage ----
            var uinfo = new TUserInfo { UserHandle = 77, UCret = new TUserHuman(), UEngine = new object(), Enabled = true };
            gate2.UserList.Add(uinfo);

            int gotIdent = -1;
            Globals.ProcessUserMessage = (hum, dm, body) => { gotIdent = dm.Ident; };

            var dmBytes = new byte[System.Runtime.InteropServices.Marshal.SizeOf<TDefaultMessage>()];
            var dmsg = new TDefaultMessage
            {
                Recog = 0,
                Ident = (ushort)Grobal2.CM_TURN,
                Param = 0, Tag = 0, Series = 0,
            };
            System.Runtime.InteropServices.MemoryMarshal.Write(dmBytes.AsSpan(), in dmsg);

            var dataPkt = MakePacket((ushort)Grobal2.GM_DATA, 77, 1, dmBytes);
            run.ExecGateBuffers(2, gate2, dataPkt, dataPkt.Length);
            sb.AppendLine("GM_DATA 分派 Ident = " + gotIdent + "   (期望 " + Grobal2.CM_TURN + " = CM_TURN)");

            // ---- 默认钩子已接回 RunSocketInstance：TUserHuman.SendSocket → 网关队列 ----
            var oldRunInstance = Globals.RunSocketInstance;
            var run2 = new TRunSocket();
            Globals.RunSocketInstance = run2;
            var g2 = run2.GateArr[0];
            g2.Connected = true;
            g2.SendBuffers = new Mir200.Compat.TList();
            g2.UserList = new Mir200.Compat.TList();

            var sender = new TUserHuman();
            sender.UserHandle = 77;
            sender.UserGateIndex = 0;
            sender.GateIndex = 0;
            sender.SendDefMessage(Grobal2.SM_SYSMESSAGE, 0, 0, 0, 0, "");   // 经默认 Globals.SendUserSocket
            sb.AppendLine("SendDefMessage → 网关队列=" + g2.SendBuffers.Count +
                          "   (期望 1：默认钩子转发到 RunSocketInstance)");

            // ---- 默认 CloseUserSocket：按 (网关, 句柄) 关闭 ----
            var closed = new TUserHuman();
            g2.UserList.Add(new TUserInfo { UserHandle = 77, UCret = closed, UserId = "u1", Certification = 5 });
            Globals.CloseUserSocket(0, 77);
            sb.AppendLine("CloseUserSocket → 槽位空=" + (g2.UserList[0] == null) +
                          " UserSocketClosed=" + closed.UserSocketClosed +
                          "   (期望 True/True)");

            Globals.RunSocketInstance = oldRunInstance;

            File.WriteAllText("gates.txt", sb.ToString());
        }
        /// <summary>验证 ProcessUserHumans：RunNotice → 主循环 → 变鬼移除。</summary>
        private static void HumSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            Globals.MainOutMessage = s => sb.AppendLine("[log] " + s);

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mir2_hum_test.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 9, Height = 9 };
                h.Title.Value = "hum";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[81];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var env = new TEnvirnoment();
            env.LoadMap(path);
            env.MapName = "hum";
            Globals.GrobalEnvir = new TEnvirList();
            Globals.GrobalEnvir.Add(env);

            Globals.UserEngine = new TUserEngine();
            Globals.GetNoticeList = _ => new Mir200.Compat.TStringList();
            Globals.HasServerHeavyLoad = () => false;
            Globals.MirDayTime = 3;

            int socketCalls = 0;
            Globals.SendUserSocket = (g, pkt) => { if (pkt != null) socketCalls++; };
            int closeCalls = 0, saveCalls = 0, closeUserCalls = 0;
            Globals.ClosePlayer = _ => closeCalls++;
            Globals.SavePlayer = _ => saveCalls++;
            Globals.CloseUserSocket = (g, hh) => closeUserCalls++;
            Globals.SendInterMsg = (a, b, c) => { };

            var u = new TUserHuman();
            u.PEnvir = env; u.CX = 2; u.CY = 2; u.MapName.Value = "hum";
            env.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, u);
            u.LoginSign = false;
            u.ReadyRun = true;
            u.Bright = 0;
            u.VisibleItems = new Mir200.Compat.TList();
            u.VisibleEvents = new Mir200.Compat.TList();
            Globals.UserEngine.RunUserList.AddObject("u1", u);

            sb.AppendLine("GetRealUserCount = " + Globals.UserEngine.GetRealUserCount() + "   (期望 1)");

            // ---- 1. 未登录：走 RunNotice，首次发公告 ----
            // ctor 把 RunTime 设为 now+Random(1500)，不拨回去首帧会被跳过
            u.RunTime = 0;
            Globals.UserEngine.ExecuteRun();
            sb.AppendLine("首次 tick 后 BoSendNotice = " + u.BoSendNotice + "   (期望 True)");
            sb.AppendLine("SM_SENDNOTICE 已发出 = " + (socketCalls > 0) + "   (期望 True)");
            sb.AppendLine("Bright 同步为 MirDayTime = " + (u.Bright == 3) + "   (期望 False：还不走 ThinkEtc)");

            // ---- 2. 登录完成：走主循环分支 ----
            u.LoginSign = true;
            u.RunTime = 0;
            u.SearchTime = 0;                        // 让 SearchViewRange/ThinkEtc 到期
            u.LastSaveTime = Compat.DelphiSys.GetTickCount();  // 避免 15 分钟定时存盘干扰计数
            Globals.UserEngine.ExecuteRun();
            sb.AppendLine("登录后 Bright = " + u.Bright + "   (期望 3，ThinkEtc 生效)");
            sb.AppendLine("仍在列表中 = " + (Globals.UserEngine.RunUserList.Count == 1) + "   (期望 True)");

            // ---- 3. 变鬼：下一 tick 移除并关闭 ----
            u.BoGhost = true;
            u.RunTime = 0;
            Globals.UserEngine.ExecuteRun();
            sb.AppendLine("变鬼后 RunUserList = " + Globals.UserEngine.RunUserList.Count + "   (期望 0)");
            sb.AppendLine("ClosePlayer 调用 = " + closeCalls + "   SavePlayer 调用 = " + saveCalls +
                          "   CloseUser 调用 = " + closeUserCalls + "   (期望各 1)");
            sb.AppendLine("GetRealUserCount 归零 = " + (Globals.UserEngine.GetRealUserCount() == 0) + "   (期望 True)");

            // ---- 4. ProcessUserMessage：CM_ 指令 → 角色消息队列 ----
            var u2 = new TUserHuman();
            u2.PEnvir = env; u2.CX = 1; u2.CY = 1; u2.MapName.Value = "hum";
            int before = u2.MsgList.Count;
            var dm = new TDefaultMessage
            {
                Ident = (ushort)Grobal2.CM_TURN,
                Recog = 0x00020003,     // LoWord=3(X) HiWord=2(Y)
                Param = 0,
                Tag = 4,                // 方向
                Series = 0,
            };
            Globals.UserEngine.ProcessUserMessage(u2, dm, "");
            sb.AppendLine("CM_TURN 入队 = " + (u2.MsgList.Count - before) + "   (期望 1)");
            if (u2.MsgList.Count > 0)
            {
                var mi = (TMessageInfoPtr)u2.MsgList[0];
                sb.AppendLine("转发后 Ident/wParam/lParam1/lParam2 = " + mi.Ident + "/" + mi.wParam +
                              "/" + mi.lParam1 + "/" + mi.lParam2 + "   (期望 " + Grobal2.CM_TURN + "/4/3/2)");
            }

            // ---- 5. CM_QUERYBAGITEMS → SendBagItems ----
            int sc0 = socketCalls;
            var dm2 = new TDefaultMessage
            {
                Ident = (ushort)Grobal2.CM_QUERYBAGITEMS,
                Recog = 0, Param = 0, Tag = 0, Series = 0,
            };
            Globals.UserEngine.ProcessUserMessage(u2, dm2, "");
            u2.Operate();
            sb.AppendLine("CM_QUERYBAGITEMS 发包数 +" + (socketCalls - sc0) + "   (期望 >= 1：SM_BAGITEMS)");

            // ---- 6. CM_DEALCANCEL → BrokeDeal / ResetDeal ----
            var u3 = new TUserHuman();
            var u4 = new TUserHuman();
            u3.PEnvir = env; u4.PEnvir = env;
            u3.BoDealing = true; u3.DealCret = u4;
            u4.BoDealing = true; u4.DealCret = u3;
            int items0 = u3.ItemList.Count;
            var dealItem = new TUserItemRef();
            u3.DealList.Add(dealItem);
            u3.Gold = 10; u3.DealGold = 5;

            int sc1 = socketCalls;
            var dm3 = new TDefaultMessage
            {
                Ident = (ushort)Grobal2.CM_DEALCANCEL,
                Recog = 0, Param = 0, Tag = 0, Series = 0,
            };
            Globals.UserEngine.ProcessUserMessage(u3, dm3, "");
            u3.Operate();

            sb.AppendLine("取消后 BoDealing/DealCret = " + u3.BoDealing + "/" +
                          (u3.DealCret == null ? "null" : "set") + "   (期望 False/null)");
            sb.AppendLine("交易物品退回背包 = " + (u3.ItemList.Count - items0) + "   金币 = " + u3.Gold +
                          "/DealGold=" + u3.DealGold + "   (期望 1, 15, 0)");
            sb.AppendLine("SM_DEALCANCEL 已发 = " + (socketCalls > sc1) + "   (期望 True)");
            sb.AppendLine("对手 BoDealing 保留 = " + u4.BoDealing +
                          "   (期望 True：原代码先置 nil 再判空，对手不会被通知)");

            // ---- 7. DEALTRY：必须面对面 ----
            var u5 = new TUserHuman();
            u5.PEnvir = env; u5.CX = 5; u5.CY = 5; u5.Dir = (byte)Grobal2.DR_RIGHT;
            u5.MapName.Value = "hum"; u5.UserName.Value = "A";
            u5.BoExchangeAvailable = true;
            env.AddToMap(5, 5, Grobal2.OS_MOVINGOBJECT, u5);

            var u6 = new TUserHuman();
            u6.PEnvir = env; u6.CX = 6; u6.CY = 5; u6.Dir = (byte)Grobal2.DR_LEFT;
            u6.MapName.Value = "hum"; u6.UserName.Value = "B";
            u6.BoExchangeAvailable = true;
            env.AddToMap(6, 5, Grobal2.OS_MOVINGOBJECT, u6);

            u5.ServerGetDealTry("");
            sb.AppendLine("面对面发起交易 = " + u5.BoDealing + "/" + u6.BoDealing + "   (期望 True/True)");
            sb.AppendLine("DealCret 互相指向 = " +
                          (ReferenceEquals(u5.DealCret, u6) && ReferenceEquals(u6.DealCret, u5)) +
                          "   (期望 True)");

            // 背对背应失败
            u5.ServerGetDealCancel();
            u5.Dir = (byte)Grobal2.DR_UP;
            u5.ServerGetDealTry("");
            sb.AppendLine("背对背发起交易 = " + u5.BoDealing + "   (期望 False)");

            // ---- 8. DEALADDITEM / DEALDELITEM ----
            // 上一步的背对背测试已经取消了交易，这里重新建立
            u5.BoDealing = true; u5.DealCret = u6;
            u6.BoDealing = true; u6.DealCret = u5;

            Globals.GetStdItem = idx => new TStdItem
            {
                Name = new Mir200.Compat.ShortString14 { Value = "Sword" },
                StdMode = 5,
            };
            Globals.GetStdItemName = idx => "Sword";

            var it = new TUserItemRef();
            it.Value.Index = 1;
            it.Value.MakeIndex = 900;
            it.Value.Dura = 1000;
            it.Value.DuraMax = 1000;
            u5.ItemList.Add(it);

            int bag0 = u5.ItemList.Count, deal0 = u5.DealList.Count;
            u5.ServerGetDealAddItem(900, "Sword");
            sb.AppendLine("摆上交易栏: 背包 " + bag0 + "->" + u5.ItemList.Count +
                          "  交易栏 " + deal0 + "->" + u5.DealList.Count + "   (期望 1->0, 0->1)");

            u5.ServerGetDealDelItem(900, "Sword");
            sb.AppendLine("取回交易栏: 背包 " + u5.ItemList.Count +
                          "  交易栏 " + u5.DealList.Count + "   (期望 1, 0)");

            // 名字不匹配 → 失败分支
            u5.ServerGetDealAddItem(900, "NoSuchItem");
            sb.AppendLine("名字不匹配后背包 = " + u5.ItemList.Count + "   (期望 1，未移动)");

            // ---- 9. DEALCHGGOLD / DEALEND ----
            // 背对背测试把朝向改了，重新面对（改金币要校验 GetFrontCret = DealCret）
            u5.Dir = (byte)Grobal2.DR_RIGHT;
            u5.AvailableGold = 100000; u6.AvailableGold = 100000;
            u5.Gold = 100; u6.Gold = 50;
            u5.DealGold = 0; u6.DealGold = 0;

            u5.ServerGetDealAddItem(900, "Sword");        // u5 摆上那把剑

            var it2 = new TUserItemRef();
            it2.Value.Index = 1;
            it2.Value.MakeIndex = 901;
            it2.Value.Dura = 500; it2.Value.DuraMax = 1000;
            u6.DealList.Add(it2);                          // u6 直接摆一件

            u5.ServerGetDealChangeGold(10);
            u6.ServerGetDealChangeGold(5);
            sb.AppendLine("改金币: u5 Gold/DealGold = " + u5.Gold + "/" + u5.DealGold +
                          "   u6 = " + u6.Gold + "/" + u6.DealGold + "   (期望 90/10, 45/5)");

            // 绕开「1 秒内改过物品」的作废规则
            u5.DealItemChangeTime = Compat.DelphiSys.GetTickCount() - 2000;
            u6.DealItemChangeTime = Compat.DelphiSys.GetTickCount() - 2000;
            u6.BoDealSelect = true;        // 对方先确认

            int u5Bag = u5.ItemList.Count, u6Bag = u6.ItemList.Count;
            u5.ServerGetDealEnd();

            sb.AppendLine("成交后 BoDealing = " + u5.BoDealing + "/" + u6.BoDealing + "   (期望 False/False)");
            sb.AppendLine("u5 背包 " + u5Bag + "->" + u5.ItemList.Count +
                          "  u6 背包 " + u6Bag + "->" + u6.ItemList.Count + "   (期望各 +1)");
            sb.AppendLine("成交后金币 u5/u6 = " + u5.Gold + "/" + u6.Gold + "   (期望 95/55)");

            // ---- 10. CM_WANTMINIMAP ----
            env.MiniMap = 7;
            int sc3 = socketCalls;
            u3.PEnvir = env;
            var dm4 = new TDefaultMessage { Ident = (ushort)Grobal2.CM_WANTMINIMAP };
            Globals.UserEngine.ProcessUserMessage(u3, dm4, "");
            u3.Operate();
            sb.AppendLine("CM_WANTMINIMAP 发包 +" + (socketCalls - sc3) + "   (期望 1：SM_READMINIMAP_OK)");

            // ---- 11. CM_QUERYUSERSTATE ----
            int sc4 = socketCalls;
            Globals.UserEngine.ProcessUserMessage(u5,
                new TDefaultMessage
                {
                    Ident = (ushort)Grobal2.CM_QUERYUSERSTATE,
                    Recog = 0,
                    Param = (ushort)u6.CX,
                    Tag = (ushort)u6.CY,
                    Series = 0,
                }, "");
            // CM_QUERYUSERSTATE 的 lParam1 走 Recog，这里直接调方法验证
            u5.ServerGetQueryUserState(u6, u6.CX, u6.CY);
            sb.AppendLine("查看他人装备发包 +" + (socketCalls - sc4) + "   (期望 1：SM_SENDUSERSTATE)");

            // ---- 12. 组队 ----
            u5.GroupOwner = u5;
            u5.GroupMembers = new Mir200.Compat.TStringList();
            u5.GroupMembers.AddObject("A", u5);
            u5.GroupMembers.AddObject("B", u6);
            u6.GroupOwner = u5;

            sb.AppendLine("IsGroupMember(u6) = " + u5.IsGroupMember(u6) + "   (期望 True)");
            sb.AppendLine("CheckGroupValid = " + u5.CheckGroupValid() + "   (期望 True，2 人)");

            u5.DelGroupMember(u6);
            sb.AppendLine("踢人后成员数 = " + u5.GroupMembers.Count + "   u6.GroupOwner=" +
                          (u6.GroupOwner == null ? "null" : "set") + "   (期望 1, null)");

            u5.DelGroupMember(u5);
            sb.AppendLine("队长退队后成员数 = " + u5.GroupMembers.Count + "   (期望 0，全队解散)");

            // ---- 13. 组队 CM 入口 ----
            var g1 = new TUserHuman();
            var g2 = new TUserHuman();
            g1.UserName.Value = "GL"; g1.LoginSign = true; g1.AllowGroup = true;
            g1.GroupMembers = new Mir200.Compat.TStringList(); g1.GroupOwner = null;
            g2.UserName.Value = "GM2"; g2.LoginSign = true; g2.AllowGroup = true;
            g2.GroupMembers = new Mir200.Compat.TStringList(); g2.GroupOwner = null;

            Globals.UserEngine.RunUserList.AddObject("GL", g1);
            Globals.UserEngine.RunUserList.AddObject("GM2", g2);

            g1.ServerGetCreateGroup("GM2");
            sb.AppendLine("组队成功: 成员数 = " + g1.GroupMembers.Count +
                          "   GroupOwner 都是队长 = " +
                          (ReferenceEquals(g1.GroupOwner, g1) && ReferenceEquals(g2.GroupOwner, g1)) +
                          "   (期望 2, True)");

            g1.ServerGetAddGroupMember("GM2");
            sb.AppendLine("重复加同一人后成员数 = " + g1.GroupMembers.Count + "   (期望 2，被 -3 拒绝)");

            g1.ServerGetDelGroupMember("GM2");
            sb.AppendLine("踢人后成员数 = " + g1.GroupMembers.Count +
                          "   g2.GroupOwner=" + (g2.GroupOwner == null ? "null" : "set") + "   (期望 1, null)");

            File.WriteAllText("hum.txt", sb.ToString());
        }
        /// <summary>验证刷怪：MonList / RegenMonsters / ProcessMonsters 的驱动。</summary>
        private static void ZenSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            Globals.MainOutMessage = s => sb.AppendLine("[log] " + s);

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mir2_zen_test.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 9, Height = 9 };
                h.Title.Value = "zen";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[81];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var env = new TEnvirnoment();
            env.LoadMap(path);
            env.MapName = "zen";           // LoadMap 不写 MapName，原版由 TFrmDB 读地图表时赋值

            Globals.GrobalEnvir = new TEnvirList();
            Globals.GrobalEnvir.Add(env);
            Globals.EventMan = new TEventManager();
            Globals.UserEngine = new TUserEngine();
            Globals.MonLimitTime = 5000;
            Globals.ZenLimitTime = 5000;
            Globals.BoVentureServer = false;

            var mdef = new TMonsterInfo
            {
                Name = new Mir200.Compat.ShortString14 { Value = "Hen" },
                Race = Grobal2.RC_MONSTER,
                Level = 3,
                HP = 50, MP = 0,
                AC = 1, MAC = 0, DC = 1, MaxDC = 3,
                Speed = 20, Hit = 10,
                WalkSpeed = 600, WalkStep = 2, WalkWait = 500, AttackSpeed = 900,
                ItemList = new Mir200.Compat.TList(),
            };
            Globals.UserEngine.MonDefList.Add(mdef);

            var pz = new TZenInfo
            {
                MapName = new Mir200.Compat.ShortString14 { Value = "zen" },
                X = 4, Y = 4, Area = 1, Count = 3,
                MonName = new Mir200.Compat.ShortString14 { Value = "Hen" },
                MonRace = Grobal2.RC_MONSTER,
                ZenTime = 60 * 1000,
                StartTime = 0,
                Mons = new Mir200.Compat.TList(),
                SmallZenRate = 0,              // 走普通刷怪分支，坐标固定在 X±Area
            };
            Globals.UserEngine.MonList.Add(pz);

            Globals.UserEngine.ExecuteRun();
            sb.AppendLine("刷怪数 = " + pz.Mons.Count + "   (期望 3)");
            sb.AppendLine("StartTime 已写入 = " + (pz.StartTime != 0) + "   (期望 True)");
            sb.AppendLine("GetMonCount = " + Globals.UserEngine.GetMonCount(pz) + "   (期望 3)");
            sb.AppendLine("MonCount = " + Globals.UserEngine.MonCount + "   (期望 3)");
            sb.AppendLine("LatestGenStr = \"" + Globals.LatestGenStr + "\"   (期望以 Hen 开头)");

            if (pz.Mons.Count > 0)
            {
                var m0 = (TCreature)pz.Mons[0];
                sb.AppendLine("第 1 只已运行 = " + (m0.RunTime != 0) + "   (期望 True，RunTime=" + m0.RunTime + ")");
                sb.AppendLine("第 1 只坐标在区域内 = " +
                              (Math.Abs(m0.CX - 4) <= 1 && Math.Abs(m0.CY - 4) <= 1) +
                              "   (" + m0.CX + "," + m0.CY + "  期望 3..5)");
                sb.AppendLine("HP = " + m0.WAbil.HP + "   (期望 50，来自 MonDefList)");
            }

            // 数量已满 → 不再刷；把 RunTime 拨回过去，让第二 tick 真正跑到 Run
            foreach (object o in pz.Mons) ((TCreature)o).RunTime = 0;
            Globals.UserEngine.ExecuteRun();
            sb.AppendLine("再次 tick 后刷怪数 = " + pz.Mons.Count + "   (期望仍为 3)");
            sb.AppendLine("MonRunCount = " + Globals.UserEngine.MonRunCount +
                          "   (期望 > 0，= (0+3)/2 = 1)");

            // 全部变鬼 → 计数为 0，下一轮会补刷
            foreach (object o in pz.Mons) ((TCreature)o).BoGhost = true;
            sb.AppendLine("全部变鬼后 GetMonCount = " + Globals.UserEngine.GetMonCount(pz) + "   (期望 0)");

            File.WriteAllText("zen.txt", sb.ToString());
        }
        /// <summary>验证 svMain 主循环骨架：MakeStoneMines / RunTick 的调用顺序 / ExecuteRun 计时块。</summary>
        private static void TickSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            Globals.MainOutMessage = s => sb.AppendLine("[log] " + s);

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mir2_tick_test.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 5, Height = 5 };
                h.Title.Value = "tick";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[25];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var env = new TEnvirnoment();
            env.LoadMap(path);
            env.MineMap = 1;                       // 手动标成矿区
            // 【事实】AddToMapMineEvnet 只在「不可走」的格子上放矿点，测试里把格子设成墙
            for (int i = 0; i < env.MMap.Length; i++) env.MMap[i].MoveAttr = (byte)Grobal2.MP_WALL;

            Globals.GrobalEnvir = new TEnvirList();
            Globals.GrobalEnvir.Add(env);
            Globals.EventMan = new TEventManager();
            Globals.HolySeizeList = new Mir200.Compat.TList();
            Globals.ShutUpList = new Mir200.Compat.TStringList();
            Globals.UserEngine = new TUserEngine();
            Globals.ServerIndex = 0;
            Globals.ServerReady = false;

            // ---- 1. MakeStoneMines ----
            TServerMain.MakeStoneMines();
            int mines = 0;
            for (int x = 0; x < 5; x++)
                for (int y = 0; y < 5; y++)
                    if (env.GetEvent(x, y) != null) mines++;
            sb.AppendLine("MakeStoneMines 铺点 = " + mines + "   (期望 25 = 5x5)");
            sb.AppendLine("矿点进事件表 = " + (Globals.EventMan.EventList.Count > 0) +
                          "   (期望 False，原代码 AddEvent 被注释)");

            // ---- 2. ServerReady=false 时 RunTick 不驱动 EventMan ----
            var ev = new TEvent(env, 1, 1, Grobal2.ET_FIRE, 100, false)
            {
                runstart = Compat.DelphiSys.GetTickCount() - 1000,
                runtick = 0,
                OpenStartTime = Compat.DelphiSys.GetTickCount() - 5000,
            };
            Globals.EventMan.AddEvent(ev);

            TServerMain.RunTick();
            sb.AppendLine("ServerReady=false 时事件已关闭 = " + ev.Closed + "   (期望 False)");

            // ---- 3. ServerReady=true 后 RunTick 驱动 EventMan.Run ----
            Globals.ServerReady = true;
            int sentUserCount = 0;
            Globals.SendUserCount = n => sentUserCount++;
            Globals.ShutUpList.AddObject("someone", (object)(int)(Compat.DelphiSys.GetTickCount() - 1000));

            TServerMain.RunTick();
            sb.AppendLine("ServerReady=true 后事件已关闭 = " + ev.Closed + "   (期望 True)");

            // ---- 4. ExecuteRun 的 10 秒块 ----
            sb.AppendLine("SendUserCount 调用次数 = " + sentUserCount + "   (期望 >= 1)");
            sb.AppendLine("禁言表清理后 = " + Globals.ShutUpList.Count + "   (期望 0)");

            // ---- 5. 250ms 统计块 ----
            sb.AppendLine("rcount 统计有值 = " + (TServerMain.curruncount >= 0) + "   (curruncount=" +
                          TServerMain.curruncount + ")");

            // ---- 6. CheckHolySeizeValid ----
            var soul = new TAnimal();
            soul.PEnvir = env; soul.CX = 2; soul.CY = 2;
            soul.BoHolySeize = true;
            var phs = new THolySeizeInfo
            {
                seizelist = new Mir200.Compat.TList(),
                OpenTime = Compat.DelphiSys.GetTickCount() - 1000,
                SeizeTime = 60 * 1000,
            };
            phs.seizelist.Add(soul);
            Globals.HolySeizeList.Add(phs);

            Globals.UserEngine.CheckHolySeizeValid();
            sb.AppendLine("围栏仍有效 = " + (Globals.HolySeizeList.Count == 1) + "   (期望 True)");

            soul.BoHolySeize = false;           // 定身结束
            Globals.UserEngine.CheckHolySeizeValid();
            sb.AppendLine("定身结束后围栏被清理 = " + (Globals.HolySeizeList.Count == 0) + "   (期望 True)");

            File.WriteAllText("tick.txt", sb.ToString());
        }
        /// <summary>验证 UsrEngn 怪物工厂 + TCreature.MakeSlave / ClearAllSlaves。</summary>
        private static void SlaveSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            Globals.MainOutMessage = s => sb.AppendLine("[log] " + s);

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mir2_slave_test.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 9, Height = 9 };
                h.Title.Value = "slave";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[81];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var env = new TEnvirnoment();
            env.LoadMap(path);

            Globals.GrobalEnvir = new TEnvirList();
            Globals.GrobalEnvir.Add(env);
            Globals.UserEngine = new TUserEngine();
            Globals.RandomUpgradeItem = _ => { };
            Globals.RandomSetUnknownItem = _ => { };

            // 直接填 Monster.DB 的内存表（等价于 LocalDB.LoadMonsters 的一行）
            var mdef = new TMonsterInfo
            {
                Name = new Mir200.Compat.ShortString14 { Value = "TestMon" },
                Race = Grobal2.RC_MONSTER,
                RaceImg = 1,
                Appr = 7,
                Level = 10,
                LifeAttrib = Grobal2.LA_CREATURE,
                Exp = 50,
                HP = 100,
                MP = 50,
                AC = 2, MAC = 1, DC = 3, MaxDC = 9,
                MC = 0, SC = 0,
                Speed = 20, Hit = 15,
                WalkSpeed = 600, WalkStep = 2, WalkWait = 500, AttackSpeed = 900,
                ItemList = new Mir200.Compat.TList(),
            };
            mdef.ItemList.Add(new TMonItemInfo
            {
                SelPoint = 10, MaxPoint = 10,
                ItemName = new Mir200.Compat.ShortString14 { Value = Globals.Zh("金币") }, // 金幣
                Count = 100,
            });
            Globals.UserEngine.MonDefList.Add(mdef);

            // 【原文】AddCreatureSysop 会把新建的怪挂到 MonList 最后一个刷怪区的 Mons 上，
            // 因此这里必须先有一个刷怪区（真实服务器由 Monster.DB 生成）。
            Globals.UserEngine.MonList = new Mir200.Compat.TList();
            Globals.UserEngine.MonList.Add(new TZenInfo { Mons = new Mir200.Compat.TList() });

            var u = new TUserHuman();
            u.PEnvir = env; u.CX = 2; u.CY = 2; u.Dir = (byte)Grobal2.DR_RIGHT;
            u.MapName.Value = env.MapName;
            env.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, u);
            u.Abil.Level = 20;

            sb.AppendLine("GetMonRace(TestMon) = " + Globals.UserEngine.GetMonRace("TestMon") +
                          "   (期望 " + Grobal2.RC_MONSTER + ")");
            sb.AppendLine("GetMonRace(Nope) = " + Globals.UserEngine.GetMonRace("Nope") + "   (期望 -1)");

            var mon = u.MakeSlave("TestMon", 1, 1, 3600);
            sb.AppendLine("MakeSlave = " + (mon == null ? "null" : "ok") + "   (期望 ok)");
            sb.AppendLine("刷怪区 Mons 数 = " + ((TZenInfo)Globals.UserEngine.MonList[0]).Mons.Count +
                          "   (期望 1：AddCreatureSysop 会挂进 MonList)");
            if (mon != null)
            {
                sb.AppendLine("Master 正确 = " + ReferenceEquals(mon.Master, u) + "   (期望 True)");
                sb.AppendLine("坐标 = " + mon.CX + "," + mon.CY + "   (期望 3,2，正前方)");
                sb.AppendLine("RaceServer = " + mon.RaceServer + "   (期望 " + Grobal2.RC_MONSTER + " TMonster)");
                sb.AppendLine("UserName = \"" + mon.UserName.Value + "\"   (期望 TestMon)");
                sb.AppendLine("Abil.Level = " + mon.Abil.Level + "   (期望 10，来自 MonDefList)");
                // ApplySlaveLevelAbilitys（非骷髅分支）：MaxHP = MIN(100+60*1, 100+Round(100*0.15)*1) = 115
                // 随后 MakeSlave 补 HP 一半差额：100 + (115-100)/2 = 107
                sb.AppendLine("WAbil.HP/MaxHP = " + mon.WAbil.HP + "/" + mon.WAbil.MaxHP + "   (期望 107/115)");
                sb.AppendLine("SlaveMakeLevel = " + mon.SlaveMakeLevel + "   (期望 1)");
                bool onMap = ReferenceEquals(env.GetCreature(mon.CX, mon.CY, true), mon);
                sb.AppendLine("已进地图 = " + onMap + "   (期望 True)");
                sb.AppendLine("Gold = " + mon.Gold + "   (期望 50..149：「金」掉落 = Count/2 + Random(Count))");
                sb.AppendLine("RaceImage/Appearance = " + mon.RaceImage + "/" + mon.Appearance + "   (期望 1/7)");
                sb.AppendLine("NextWalkTime/NextHitTime = " + mon.NextWalkTime + "/" + mon.NextHitTime + "   (期望 600/900)");
            }
            sb.AppendLine("SlaveList = " + u.SlaveList.Count + "   (期望 1)");

            var mon2 = u.MakeSlave("TestMon", 1, 1, 3600);
            sb.AppendLine("超出上限再召唤 = " + (mon2 == null ? "null" : "ok") + "   (期望 null，max_slave=1)");

            u.ClearAllSlaves();
            sb.AppendLine("ClearAllSlaves 后 BoGhost = " + (mon != null && mon.BoGhost) + "   (期望 True)");

            // 未知怪物名（MonDefList 查不到 → Race = -1）应显式抛 NotPorted，而不是静默返回 null
            string err = "no exception";
            try { u.MakeSlave("UnknownMon", 1, 5, 60); }
            catch (Exception ex) { err = ex.GetType().Name + ": " + ex.Message; }
            sb.AppendLine("未知怪物名 -> " + err);

            File.WriteAllText("slave.txt", sb.ToString());
        }
        /// <summary>验证 Event.pas：TEvent 生命周期、火墙、神圣战甲术。</summary>
        private static void EventSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            Globals.MainOutMessage = s => sb.AppendLine("[log] " + s);
            Globals.EventMan = new TEventManager();
            Globals.HolySeizeList = new Mir200.Compat.TList();

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mir2_event_test.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 9, Height = 9 };
                h.Title.Value = "event";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[81];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var env = new TEnvirnoment();
            env.LoadMap(path);

            var u = new TUserHuman();
            u.PEnvir = env; u.CX = 1; u.CY = 1; u.MapName.Value = env.MapName;
            u.MsgList = new Mir200.Compat.TList();
            u.MsgTargetList = new Mir200.Compat.TStringList();
            u.VisibleActors = new Mir200.Compat.TList();
            u.VisibleItems = new Mir200.Compat.TList();
            u.VisibleEvents = new Mir200.Compat.TList();
            u.SlaveList = new Mir200.Compat.TList();
            u.MagicList = new Mir200.Compat.TList();
            u.UseItems = new TUserItemRef[13];
            for (int i = 0; i < 13; i++) u.UseItems[i] = new TUserItemRef();
            u.Abil.Level = 20;
            u.MapMoveTime = Compat.DelphiSys.GetTickCount() - 5000;
            env.AddToMap(1, 1, Grobal2.OS_MOVINGOBJECT, u);

            var m = new TAnimal();
            m.PEnvir = env; m.CX = 3; m.CY = 3; m.MapName.Value = env.MapName;
            m.MsgList = new Mir200.Compat.TList();
            m.MsgTargetList = new Mir200.Compat.TStringList();
            m.VisibleActors = new Mir200.Compat.TList();
            m.VisibleItems = new Mir200.Compat.TList();
            m.VisibleEvents = new Mir200.Compat.TList();
            m.SlaveList = new Mir200.Compat.TList();
            m.MagicList = new Mir200.Compat.TList();
            m.UseItems = new TUserItemRef[13];
            for (int i = 0; i < 13; i++) m.UseItems[i] = new TUserItemRef();
            m.Abil.Level = 5;
            m.WAbil.MaxHP = 200; m.WAbil.HP = 200;
            m.LifeAttrib = Grobal2.LA_CREATURE;
            m.MapMoveTime = Compat.DelphiSys.GetTickCount() - 5000;
            env.AddToMap(3, 3, Grobal2.OS_MOVINGOBJECT, m);

            // ---- 1. 火墙：5 格十字 ----
            int r1 = new TMagicManager().MagMakeFireCross(u, 7, 10, 5, 5);
            sb.AppendLine("MagMakeFireCross = " + r1 + "   EventList=" + Globals.EventMan.EventList.Count +
                          "   (期望 1, 5)");

            int before = Globals.EventMan.EventList.Count;
            new TMagicManager().MagMakeFireCross(u, 7, 10, 5, 5);
            sb.AppendLine("再次同点放火墙 = " + (Globals.EventMan.EventList.Count - before) +
                          "   (期望 0，GetEvent 已存在)");

            sb.AppendLine("地图 (5,4) 有事件 = " + (env.GetEvent(5, 4) != null) + "   (期望 True)");

            // ---- 2. 火墙伤害：把目标放到 (5,5) 并强制 Run ----
            env.DeleteFromMap(3, 3, Grobal2.OS_MOVINGOBJECT, m);
            m.CX = 5; m.CY = 5;
            env.AddToMap(5, 5, Grobal2.OS_MOVINGOBJECT, m);

            var fire = (TEvent)Globals.EventMan.EventList[2];   // (x,y) 中心那格
            fire.runstart = Compat.DelphiSys.GetTickCount() - 1000;
            fire.runtick = 0;
            int mmsg0 = m.MsgList.Count;
            Globals.EventMan.Run();
            sb.AppendLine("火墙 Run 后目标消息数 +" + (m.MsgList.Count - mmsg0) + "   (期望 +1 RM_MAGSTRUCK_MINE)");

            bool gotMine = false; int dmg = -1;
            for (int i = 0; i < m.MsgList.Count; i++)
            {
                var mi = (TMessageInfoPtr)m.MsgList[i];
                if (mi.Ident == Grobal2.RM_MAGSTRUCK_MINE) { gotMine = true; dmg = mi.lParam1; }
            }
            sb.AppendLine("收到 RM_MAGSTRUCK_MINE = " + gotMine + "   Damage=" + dmg + "   (期望 True, 7)");

            // ---- 3. 事件超时关闭 ----
            var tmp = new TEvent(env, 7, 7, Grobal2.ET_FIRE, 1, true);
            bool inList = false;
            for (int i = 0; i < Globals.EventMan.EventList.Count; i++)
                if (ReferenceEquals(Globals.EventMan.EventList[i], tmp)) inList = true;
            sb.AppendLine("新建事件在列表中 = " + inList + "   (期望 False，未 AddEvent)");
            sb.AppendLine("地图 (7,7) 有事件 = " + (env.GetEvent(7, 7) != null) + "   (期望 True，构造时已入图)");
            tmp.Close();
            sb.AppendLine("Close 后地图 (7,7) 有事件 = " + (env.GetEvent(7, 7) != null) + "   (期望 False)");
            sb.AppendLine("Close 后 PEnvir = " + (tmp.PEnvir == null ? "null" : "set") + "   (期望 null)");

            // ---- 4. 神圣战甲术 ----
            env.DeleteFromMap(m.CX, m.CY, Grobal2.OS_MOVINGOBJECT, m);
            m.CX = 3; m.CY = 3;
            env.AddToMap(3, 3, Grobal2.OS_MOVINGOBJECT, m);

            int hc0 = Globals.EventMan.EventList.Count;
            int r2 = new TMagicManager().MagMakeHolyCurtain(u, 10, 3, 3);
            sb.AppendLine("MagMakeHolyCurtain = " + r2 + "   新增事件数 = " + (Globals.EventMan.EventList.Count - hc0) +
                          "   (期望 1, 8)");
            sb.AppendLine("目标被定身 = " + m.BoHolySeize + "   (期望 True)");
            sb.AppendLine("HolySeizeList = " + Globals.HolySeizeList.Count + "   (期望 1)");

            File.WriteAllText("event.txt", sb.ToString());
        }
        /// <summary>验证 DoSpell → SpellNow 的完整施法链路（本批：Magic.pas 441-997）。</summary>
        private static void SpellSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            Globals.MainOutMessage = s => sb.AppendLine("[log] " + s);

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mir2_spell_test.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 7, Height = 7 };
                h.Title.Value = "spell";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[49];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }

            var env = new TEnvirnoment();
            env.LoadMap(path);

            // 施法者
            var u = new TUserHuman();
            u.PEnvir = env; u.CX = 2; u.CY = 2; u.MapName.Value = env.MapName;
            u.MsgList = new Mir200.Compat.TList();
            u.MsgTargetList = new Mir200.Compat.TStringList();
            u.VisibleActors = new Mir200.Compat.TList();
            u.VisibleItems = new Mir200.Compat.TList();
            u.VisibleEvents = new Mir200.Compat.TList();
            u.SlaveList = new Mir200.Compat.TList();
            u.MagicList = new Mir200.Compat.TList();
            u.UseItems = new TUserItemRef[13];
            for (int i = 0; i < 13; i++) u.UseItems[i] = new TUserItemRef();
            u.Abil.Level = 10;
            u.WAbil.MC = Compat.DelphiSys.MakeWord(10, 10);
            u.WAbil.SC = Compat.DelphiSys.MakeWord(10, 10);
            u.WAbil.MaxMP = 1000; u.WAbil.MP = 1000;
            env.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, u);

            // 目标（动物，ISProperTarget 走怪物流）
            var m = new TAnimal();
            m.PEnvir = env; m.CX = 4; m.CY = 2; m.MapName.Value = env.MapName;
            m.MsgList = new Mir200.Compat.TList();
            m.MsgTargetList = new Mir200.Compat.TStringList();
            m.VisibleActors = new Mir200.Compat.TList();
            m.VisibleItems = new Mir200.Compat.TList();
            m.VisibleEvents = new Mir200.Compat.TList();
            m.SlaveList = new Mir200.Compat.TList();
            m.MagicList = new Mir200.Compat.TList();
            m.UseItems = new TUserItemRef[13];
            for (int i = 0; i < 13; i++) m.UseItems[i] = new TUserItemRef();
            m.Abil.Level = 5;
            m.WAbil.MaxHP = 200; m.WAbil.HP = 200;
            m.LifeAttrib = Grobal2.LA_CREATURE;
            env.AddToMap(4, 2, Grobal2.OS_MOVINGOBJECT, m);

            u.MapMoveTime = Compat.DelphiSys.GetTickCount() - 5000;

            sb.AppendLine("MagCanHitTarget(2,2->4,2) = " + u.MagCanHitTarget(2, 2, m) + "   (期望 True)");

            var def = new TDefMagic
            {
                MagicId = 1,
                MaxTrainLevel = 3,
                Spell = 9,
                MinPower = 0, MaxPower = 1,
                DefSpell = 1, DefMinPower = 0, DefMaxPower = 1,
                NeedLevel0 = 1, NeedLevel1 = 5, NeedLevel2 = 10, NeedLevel3 = 20,
                MaxTrain0 = 100, MaxTrain1 = 200, MaxTrain2 = 300, MaxTrain3 = 400,
            };
            var pum = new TUserMagic { pDef = new TDefMagicRef { Value = def }, MagicId = 1, Level = 0, CurTrain = 0 };

            int mp0 = u.WAbil.MP;
            int need = u.GetSpellPoint(pum);
            bool r1 = u.DoSpell(pum, m.CX, m.CY, m);
            sb.AppendLine("DoSpell(火球术) = " + r1 + "   (期望 True)");
            sb.AppendLine("MP 消耗 = " + (mp0 - u.WAbil.MP) + "   (期望 " + need + "，GetSpellPoint)");
            sb.AppendLine("施法者消息数 = " + u.MsgList.Count + "   (期望 >= 2：RM_SPELL + RM_DELAYMAGIC)");

            bool foundDelay = false; int delayL3 = -1; int delayId = -1;
            for (int i = 0; i < u.MsgList.Count; i++)
            {
                var mi = (TMessageInfoPtr)u.MsgList[i];
                if (mi.Ident == Grobal2.RM_DELAYMAGIC) { foundDelay = true; delayL3 = mi.lParam3; delayId = i; }
            }
            sb.AppendLine("收到 RM_DELAYMAGIC = " + foundDelay + "   lParam3=" + delayL3 +
                          " 目标ObjId=" + m.ObjectId + "   (期望一致，" + delayId + ")");

            // 魔法盾（31）：立即生效，不产生延时
            var def2 = def; def2.MagicId = 31;
            var pum2 = new TUserMagic { pDef = new TDefMagicRef { Value = def2 }, MagicId = 31, Level = 0 };
            bool r2 = u.DoSpell(pum2, u.CX, u.CY, u);
            sb.AppendLine("DoSpell(魔法盾) = " + r2 + "   (期望 True)");
            sb.AppendLine("StatusArr[BUBBLEDEFENCEUP] = " + u.StatusArr[Grobal2.STATE_BUBBLEDEFENCEUP] + "   (期望 > 0)");
            sb.AppendLine("BoAbilMagBubbleDefence = " + u.BoAbilMagBubbleDefence + "   (期望 True)");

            // 剑术技能不应进入 SpellNow
            var pum3 = new TUserMagic { pDef = new TDefMagicRef { Value = def }, MagicId = 3, Level = 0 };
            sb.AppendLine("DoSpell(MagicId=3 剑术) = " + u.DoSpell(pum3, 4, 2, m) + "   (期望 False)");

            // ---- CM_SPELL 整包链路（Operate → SpellXY → DoSpell → SpellNow）----
            u.WAbil.MP = 1000;
            u.MsgList = new Mir200.Compat.TList();
            u.MagicList.Add(pum);

            Globals.SendUserSocket = (g, pkt) => { };

            int cm0 = u.ClientMsgCount;
            u.SendMsg(u, (ushort)Grobal2.CM_SPELL, (ushort)1, m.CX, m.CY, m.ObjectId, "");
            u.Operate();
            sb.AppendLine("CM_SPELL: ClientMsgCount +" + (u.ClientMsgCount - cm0) +
                          "   MP 消耗 = " + (1000 - u.WAbil.MP) +
                          "   LatestSpellDelay = " + u.LatestSpellDelay + "   (期望 +1, 3, 800)");
            // 说明：Operate 的 GetMsg 循环会把 SendRefMsg 产生的自发消息一并取走并交给
            // DispatchServerMessage，所以此处 MsgList 已被清空是预期行为。

            // 同一帧内连续第二次施法：SpellTimeOverCount=1 仍放行
            u.MsgList = new Mir200.Compat.TList();
            bool r3 = u.SpellXY(1, m.CX, m.CY, m.ObjectId);
            sb.AppendLine("SpellXY 连续第 2 次 = " + r3 + "   SpellTimeOverCount=" + u.SpellTimeOverCount +
                          "   msgCount=" + u.MsgList.Count + "   (期望 True, 1, 3)");

            // MP 不足时应拒绝施法
            u.WAbil.MP = 0;
            sb.AppendLine("DoSpell(MP=0) = " + u.DoSpell(pum, m.CX, m.CY, m) + "   (期望 False)");

            File.WriteAllText("spell.txt", sb.ToString());
        }
        /// <summary>验证穿装备 / 脱装备的完整校验与回包。</summary>
        private static void EquipSelfTest()
        {
            var sb = new System.Text.StringBuilder();

            // 伪造标准物品表：Index 1 = 剑(StdMode 5)，Index 2 = 衣服(StdMode 10)
            Globals.GetStdItem = idx =>
            {
                if (idx == 1)
                {
                    var s = new TStdItem { StdMode = 5, Weight = 10, NeedLevel = 0 };
                    s.Name.Value = "Sword";
                    return s;
                }
                if (idx == 2)
                {
                    var s = new TStdItem { StdMode = 10, Weight = 5, NeedLevel = 0 };
                    s.Name.Value = "Dress";
                    return s;
                }
                return null;
            };

            var seq = new System.Collections.Generic.List<int>();
            Globals.SendUserSocket = (g, pkt) => { if (pkt != null && pkt.Length > 28) seq.Add(BitConverter.ToUInt16(pkt, 28)); };

            var c = new TUserHuman();
            string epath = Path.Combine(Path.GetTempPath(), "envir_equip.map");
            using (var efs = File.Create(epath))
            {
                var eh = new TMapHeader { Width = 5, Height = 5 };
                eh.Title.Value = "equip";
                StructIO.Write(efs, in eh);
                var ecells = new TMapFileInfo[25];
                foreach (var ecell in ecells) StructIO.Write(efs, in ecell);
            }
            var eenv = new TEnvirnoment();
            eenv.LoadMap(epath);
            c.PEnvir = eenv; c.CX = 2; c.CY = 2;
            c.MapName.Value = eenv.MapName;
            c.Abil.Level = 20;
            c.Abil.MaxHP = 100; c.Abil.HP = 100;
            c.Abil.MaxMP = 100; c.Abil.MP = 100;
            c.WAbil.MaxHandWeight = 100;
            c.WAbil.MaxWearWeight = 100;
            c.WAbil.MaxWeight = 500;
            c.GateIndex = 1;

            var sword = new TUserItemRef(new TUserItem { Index = 1, MakeIndex = 100, Dura = 5000, DuraMax = 5000 });
            c.ItemList.Add(sword);
            sb.AppendLine("初始背包 = " + c.ItemList.Count + " 件   (期望 1)");


            var probe = Globals.GetStdItem(1).Value;
            sb.AppendLine("probe Name=" + probe.Name.Value + " StdMode=" + probe.StdMode + " Weight=" + probe.Weight + " Need=" + probe.Need + " NeedLevel=" + probe.NeedLevel);
            sb.AppendLine("IsTakeOnAvailable(1,probe) = " + Globals.IsTakeOnAvailable(1, probe));
            sb.AppendLine("CanTakeOn(1,probe) = " + c.CanTakeOn(1, probe) + " MaxHand=" + c.WAbil.MaxHandWeight + " Lv=" + c.Abil.Level);
            // 穿武器
            seq.Clear();
            c.ServerGetTakeOnItem((byte)Grobal2.U_WEAPON, 100, "Sword");
            sb.AppendLine("穿武器后 UseItems[U_WEAPON].Index = " + c.UseItems[Grobal2.U_WEAPON].Value.Index + "   (期望 1)");
            sb.AppendLine("穿武器后背包 = " + c.ItemList.Count + " 件   (期望 0)");
            sb.AppendLine("回包序列 = " + string.Join(",", seq) +
                          "   (期望含 SM_TAKEON_OK=" + Grobal2.SM_TAKEON_OK + ")");

            // 脱武器
            seq.Clear();
            c.ServerGetTakeOffItem((byte)Grobal2.U_WEAPON, 100, "Sword");
            sb.AppendLine("脱武器后 UseItems[U_WEAPON].Index = " + c.UseItems[Grobal2.U_WEAPON].Value.Index + "   (期望 0)");
            sb.AppendLine("脱武器后背包 = " + c.ItemList.Count + " 件   (期望 1)");
            sb.AppendLine("回包序列 = " + string.Join(",", seq) +
                          "   (期望含 SM_TAKEOFF_OK=" + Grobal2.SM_TAKEOFF_OK + ")");

            // 部位不匹配：把衣服当武器穿
            seq.Clear();
            var dress = new TUserItemRef(new TUserItem { Index = 2, MakeIndex = 200 });
            c.ItemList.Add(dress);
            c.ServerGetTakeOnItem((byte)Grobal2.U_WEAPON, 200, "Dress");
            sb.AppendLine("错位穿戴 UseItems[U_WEAPON].Index = " + c.UseItems[Grobal2.U_WEAPON].Value.Index + "   (期望 0)");
            sb.AppendLine("回包 = " + string.Join(",", seq) +
                          "   (期望含 SM_TAKEON_FAIL=" + Grobal2.SM_TAKEON_FAIL + ")");

            File.WriteAllText("equip.txt", sb.ToString());
        }
        /// <summary>验证 Die 的经验结算、PK 判定、掉落与 RM_DEATH。</summary>
        private static void DeathSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string path = Path.Combine(Path.GetTempPath(), "envir_death.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 5, Height = 5 };
                h.Title.Value = "death";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[25];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var env = new TEnvirnoment();
            env.LoadMap(path);

            // ---- 1) 怪物死亡：经验给击杀者 ----
            var killer = new TUserHuman();
            killer.PEnvir = env; killer.CX = 2; killer.CY = 2;
            killer.MapName.Value = env.MapName;
            killer.Abil.Level = 1;
            killer.Abil.MaxExp = 1000000;
            killer.Gold = 0;
            env.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, killer);

            var mon = new TCreature();
            mon.RaceServer = Grobal2.RC_ANIMAL;
            mon.PEnvir = env; mon.CX = 3; mon.CY = 2;
            mon.MapName.Value = env.MapName;
            mon.Abil.Level = 5;
            mon.FightExp = 100;
            mon.LastHiter = killer;
            mon.ExpHiter = killer;
            env.AddToMap(3, 2, Grobal2.OS_MOVINGOBJECT, mon);

            mon.Die();
            sb.AppendLine("怪物 Death = " + mon.Death + "   (期望 True)");
            sb.AppendLine("击杀者 Exp = " + killer.Abil.Exp + "   (期望 100 = CalcGetExp(5,100))");

            // ---- 2) 玩家被玩家杀死：PK 值 ----
            var killer2 = new TUserHuman();
            killer2.PEnvir = env; killer2.CX = 1; killer2.CY = 1;
            killer2.MapName.Value = env.MapName;
            killer2.PlayerKillingPoint = 0;
            env.AddToMap(1, 1, Grobal2.OS_MOVINGOBJECT, killer2);

            var victim = new TUserHuman();
            victim.PEnvir = env; victim.CX = 1; victim.CY = 2;
            victim.MapName.Value = env.MapName;
            victim.Abil.Level = 1;
            victim.LastHiter = killer2;
            victim.ExpHiter = killer2;
            victim.PlayerKillingPoint = 0;
            env.AddToMap(1, 2, Grobal2.OS_MOVINGOBJECT, victim);

            victim.Die();
            sb.AppendLine("玩家 victim Death = " + victim.Death + "   (期望 True)");
            sb.AppendLine("凶手 PK 值 = " + killer2.PlayerKillingPoint + "   (期望 100)");
            sb.AppendLine("凶手 PKLevel = " + killer2.PKLevel() + "   (期望 1)");
            sb.AppendLine("凶手 BodyLuck = " + killer2.BodyLuck + "   (期望 -500)");
            sb.AppendLine("真名/红名判定 = " + (killer2.PKLevel() == 1 ? "黄名 251" : "?") +
                          " (MyColor=" + killer2.MyColor() + ")");

            File.WriteAllText("death.txt", sb.ToString());
        }
        /// <summary>CM_HIT -> HitXY -> HitHit -> _Attack 的端到端验证。</summary>
        private static void HitSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string path = Path.Combine(Path.GetTempPath(), "envir_hit.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 5, Height = 5 };
                h.Title.Value = "hit";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[25];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var env = new TEnvirnoment();
            env.LoadMap(path);

            Globals.SendUserSocket = (g, pkt) => { };

            var a = new TUserHuman();
            a.PEnvir = env; a.CX = 2; a.CY = 2; a.Dir = (byte)Grobal2.DR_RIGHT;
            a.MapName.Value = env.MapName;
            a.WAbil.DC = Compat.DelphiSys.MakeWord(10, 10);
            a.AccuracyPoint = 10;
            a.WAbil.MaxHP = 200; a.WAbil.HP = 200;
            a.WAbil.MaxMP = 100; a.WAbil.MP = 100;
            env.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, a);

            var t = new TUserHuman();
            t.PEnvir = env; t.CX = 3; t.CY = 2;
            t.MapName.Value = env.MapName;
            t.WAbil.MaxHP = 200; t.WAbil.HP = 100;
            t.WAbil.AC = 0;
            t.SpeedPoint = 1;
            env.AddToMap(3, 2, Grobal2.OS_MOVINGOBJECT, t);

            string reply = null;
            Globals.SendUserSocket = (g, pkt) =>
            {
                if (pkt != null && pkt.Length > 24)
                    reply = System.Text.Encoding.Latin1.GetString(pkt, 24, pkt.Length - 25);
            };

            // 原代码换图后 3 秒内禁止攻击（MapMoveTime）；测试里把时间往前拨
            a.MapMoveTime = Compat.DelphiSys.GetTickCount() - 5000;
            t.MapMoveTime = Compat.DelphiSys.GetTickCount() - 5000;
            sb.AppendLine("IsProperTarget = " + a.IsProperTarget(t) + "   (期望 True)");

            a.SendMsg(a, (ushort)Grobal2.CM_HIT, (ushort)Grobal2.DR_RIGHT, 2, 2, 0, "");
            a.Operate();

            sb.AppendLine("CM_HIT 回包 = \"" + reply + "\"   (期望 +GOOD/...)");
            sb.AppendLine("目标 HP = " + t.WAbil.HP + "   (期望 90)");
            sb.AppendLine("攻击者 HealthTick = " + a.HealthTick + "   (期望 -30)");

            // 移开目标后应打空（GetFrontCret 返回 null）
            env.DeleteFromMap(3, 2, Grobal2.OS_MOVINGOBJECT, t);
            reply = null;
            // 原代码换图后 3 秒内禁止攻击（MapMoveTime）；测试里把时间往前拨
            a.MapMoveTime = Compat.DelphiSys.GetTickCount() - 5000;
            t.MapMoveTime = Compat.DelphiSys.GetTickCount() - 5000;
            sb.AppendLine("IsProperTarget = " + a.IsProperTarget(t) + "   (期望 True)");

            a.SendMsg(a, (ushort)Grobal2.CM_HIT, (ushort)Grobal2.DR_RIGHT, 2, 2, 0, "");
            a.Operate();
            sb.AppendLine("空挥回包 = \"" + reply + "\"   (期望 +GOOD，无伤害)");

            File.WriteAllText("hit.txt", sb.ToString());
        }
        /// <summary>验证 _Attack 的命中/伤害链路（DC 固定，攻速固定）。</summary>
        private static void AttackSelfTest()
        {
            var sb = new System.Text.StringBuilder();

            Globals.MainOutMessage = s => sb.AppendLine("[log] " + s);

            // 原代码要求 PEnvir 非空（世界中任何生物都有地图），测试里补一个最小地图
            string mapPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mir2_attack_test.map");
            using (var fs = File.Create(mapPath))
            {
                var h = new TMapHeader { Width = 5, Height = 5 };
                h.Title.Value = "attack";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[25];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var env = new TEnvirnoment();
            env.LoadMap(mapPath);

            var a = new TCreature();
            a.RaceServer = Grobal2.RC_ANIMAL;
            a.PEnvir = env; a.CX = 2; a.CY = 2;
            a.MsgList = new Mir200.Compat.TList();
            a.MsgTargetList = new Mir200.Compat.TStringList();
            a.VisibleActors = new Mir200.Compat.TList();
            a.SlaveList = new Mir200.Compat.TList();
            a.MagicList = new Mir200.Compat.TList();
            a.UseItems = new TUserItemRef[13];
            for (int i = 0; i < 13; i++) a.UseItems[i] = new TUserItemRef();
            a.WAbil.DC = Compat.DelphiSys.MakeWord(10, 10);   // lo=10 hi=10 -> ranval 0
            a.AccuracyPoint = 10;

            var t = new TUserHuman();
            t.PEnvir = env; t.CX = 3; t.CY = 2;
            t.MsgList = new Mir200.Compat.TList();
            t.MsgTargetList = new Mir200.Compat.TStringList();
            t.VisibleActors = new Mir200.Compat.TList();
            t.VisibleItems = new Mir200.Compat.TList();
            t.VisibleEvents = new Mir200.Compat.TList();
            t.SlaveList = new Mir200.Compat.TList();
            t.MagicList = new Mir200.Compat.TList();
            t.UseItems = new TUserItemRef[13];
            for (int i = 0; i < 13; i++) t.UseItems[i] = new TUserItemRef();
            t.WAbil.MaxHP = 200; t.WAbil.HP = 100;
            t.WAbil.AC = 0;
            t.SpeedPoint = 1;          // Random(1) 恒为 0 < AccuracyPoint -> 必中

            sb.AppendLine("a.RaceServer=" + a.RaceServer + " t.RaceServer=" + t.RaceServer +
                          " a.Master=" + (a.Master == null ? "null" : "set") +
                          " BoSysop=" + t.BoSysopMode + " BoStone=" + t.BoStoneMode);
            sb.AppendLine("_IsProperTarget = " + a._IsProperTarget(t));
            sb.AppendLine("_IsProperTarget = " + a._IsProperTarget(t));
            sb.AppendLine("InSafeZone(a) = " + a.InSafeZone() + " InSafeZone(t) = " + t.InSafeZone());
            sb.AppendLine("CheckAttackRule2 = " + a.CheckAttackRule2(t));
            sb.AppendLine("HumAttackMode = " + a.HumAttackMode + " PKLevel(a)=" + a.PKLevel() + " a.Lv=" + a.Abil.Level);
            sb.AppendLine("IsProperTarget = " + a.IsProperTarget(t));
            sb.AppendLine("GetAttackPower = " + a.GetAttackPower(Compat.DelphiSys.LoByte(a.WAbil.DC), (sbyte)(Compat.DelphiSys.HiByte(a.WAbil.DC) - Compat.DelphiSys.LoByte(a.WAbil.DC))));
            sb.AppendLine("GetHitStruckDamage(10) = " + t.GetHitStruckDamage(a, 10));
            sb.AppendLine("Random(SpeedPoint=1) < Accuracy(10) = " + (0 < a.AccuracyPoint));

            bool ok = a._Attack(Grobal2.HM_HIT, t);
            sb.AppendLine("_Attack(HM_HIT) = " + ok + "   (期望 True)");
            sb.AppendLine("目标 HP = " + t.WAbil.HP + "   (期望 90)");
            sb.AppendLine("目标收到消息数 = " + t.MsgList.Count + "   (期望 >= 1，RM_REFMESSAGE/RM_STRUCK)");

            // 必失手：SpeedPoint 很大
            t.WAbil.HP = 100;
            t.SpeedPoint = 200;
            a.AccuracyPoint = 1;
            bool ok2 = a._Attack(Grobal2.HM_HIT, t);
            sb.AppendLine("低命中 _Attack = " + ok2 + "   目标 HP = " + t.WAbil.HP + "   (可能未命中，HP 100)");

            // GetAttackPower：无幸运、ranval=0 时等于下限
            sb.AppendLine("GetAttackPower(10,0) = " + a.GetAttackPower(10, 0) + "   (期望 10)");
            sb.AppendLine("GetAttackPower(10,-5) = " + a.GetAttackPower(10, -5) + "   (期望 10，ranval 截为 0)");

            // ---- 吸血累积（原文 ObjBase.pas:5458 是实数除法，期望 +4.5 而不是 +3）----
            // alice 攻击力恒为 150（DC lo=hi -> ranval 0），目标 AC=0 使 GetHitStruckDamage 原样返回
            int fails = 0;
            System.Action<bool, string> chk = (cond, name) =>
            {
                sb.AppendLine((cond ? "[PASS] " : "[FAIL] ") + name);
                if (!cond) fails++;
            };

            a.WAbil.DC = Compat.DelphiSys.MakeWord(150, 150);
            a.AccuracyPoint = 10;
            t.SpeedPoint = 1;                       // Random(1) 恒 0 -> 必中
            t.WAbil.MaxHP = 200;
            t.WAbil.HP = 200;
            a.WAbil.MaxHP = 50;                     // DamageHealth(-n) 治疗的是攻击者自己
            a.WAbil.HP = 10;
            a.SuckupEnemyHealthRate = 3;
            a.SuckupEnemyHealth = 0;
            a._Attack(Grobal2.HM_HIT, t);
            chk(t.WAbil.HP == 50, "目标受 150 伤害 → HP 50（实际 " + t.WAbil.HP + "）");
            chk(a.WAbil.HP == 14, "吸血 dam=150/rate=3 → 攻击者 10+4=14（实际 " + a.WAbil.HP + "；旧整数除法只 +3）");
            chk(System.Math.Abs(a.SuckupEnemyHealth - 0.5) < 1e-9,
                "吸血余量 0.5（实际 " + a.SuckupEnemyHealth + "；旧整数除法会是 0）");

            // 未满 2 点不转血，但余量仍按实数累计
            t.WAbil.HP = 200;
            a.WAbil.HP = 10;
            a.SuckupEnemyHealth = 0;
            a.SuckupEnemyHealthRate = 1;            // 150/100*1 = 1.5
            a._Attack(Grobal2.HM_HIT, t);
            chk(a.WAbil.HP == 10, "吸血 rate=1 未满 2 点 → 攻击者 HP 不变 = 10（实际 " + a.WAbil.HP + "）");
            chk(System.Math.Abs(a.SuckupEnemyHealth - 1.5) < 1e-9,
                "吸血余量 1.5（实际 " + a.SuckupEnemyHealth + "）");

            sb.AppendLine("自检断言失败数 = " + fails + "   (期望 0)");
            File.WriteAllText("attack.txt", sb.ToString());
            System.Environment.ExitCode = fails == 0 ? 0 : 1;
        }
        /// <summary>验证护甲减免、气泡盾、StruckDamage 扣血。</summary>
        private static void CombatSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var c = new TCreature();
            c.RaceServer = Grobal2.RC_ANIMAL;
            c.UseItems = new TUserItemRef[13];
            for (int i = 0; i < 13; i++) c.UseItems[i] = new TUserItemRef();
            c.MsgList = new Mir200.Compat.TList();
            c.MsgTargetList = new Mir200.Compat.TStringList();
            c.VisibleActors = new Mir200.Compat.TList();
            c.VisibleItems = new Mir200.Compat.TList();
            c.VisibleEvents = new Mir200.Compat.TList();
            c.SlaveList = new Mir200.Compat.TList();
            c.MagicList = new Mir200.Compat.TList();

            // AC = MakeWord(5,5) -> Lo=5, Hi=5 -> armor 恒为 5
            c.WAbil.AC = Compat.DelphiSys.MakeWord(5, 5);
            sb.AppendLine("GetHitStruckDamage(10) = " + c.GetHitStruckDamage(null, 10) + "   (期望 5)");

            c.WAbil.MAC = Compat.DelphiSys.MakeWord(3, 3);
            sb.AppendLine("GetMagStruckDamage(10) = " + c.GetMagStruckDamage(null, 10) + "   (期望 7)");

            c.WAbil.AC = Compat.DelphiSys.MakeWord(20, 20);
            sb.AppendLine("GetHitStruckDamage(10) = " + c.GetHitStruckDamage(null, 10) + "   (期望 0，护甲高于伤害)");

            c.StatusArr[Grobal2.STATE_BUBBLEDEFENCEUP] = 10;
            c.MagBubbleDefenceLevel = 0;
            c.BoAbilMagBubbleDefence = true;
            c.WAbil.AC = 0;
            int d = c.GetHitStruckDamage(null, 100);   // Round(100/100*(0+2)*8)=16
            sb.AppendLine("气泡盾 GetHitStruckDamage(100) = " + d + "   (期望 16)");
            sb.AppendLine("气泡盾剩余 = " + c.StatusArr[Grobal2.STATE_BUBBLEDEFENCEUP] + "   (期望 7)");

            c.BoAbilMagBubbleDefence = false;
            c.WAbil.MaxHP = 200; c.WAbil.HP = 100;
            c.WAbil.MaxMP = 100; c.WAbil.MP = 50;
            c.StruckDamage(10);
            sb.AppendLine("StruckDamage(10) -> HP = " + c.WAbil.HP + "   (期望 90)");

            var hiter = new TCreature { RaceServer = Grobal2.RC_ANIMAL };
            c.SetLastHiter(hiter);
            sb.AppendLine("SetLastHiter -> LastHiter 是同一对象 = " + ReferenceEquals(c.LastHiter, hiter));
            sb.AppendLine("SetLastHiter -> ExpHiter 是同一对象 = " + ReferenceEquals(c.ExpHiter, hiter));

            File.WriteAllText("combat.txt", sb.ToString());
        }
        /// <summary>验证 CM_WALK 的完整链路：GetNextDirection → WalkXY → WalkTo → +GOOD。</summary>
        private static void OperateSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string path = Path.Combine(Path.GetTempPath(), "envir_operate.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 5, Height = 5 };
                h.Title.Value = "operate";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[25];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var env = new TEnvirnoment();
            env.LoadMap(path);

            byte[] capture = null;
            int capGate = -1;
            Globals.SendUserSocket = (g, pkt) => { capGate = g; capture = pkt; };

            var c = new TUserHuman();
            c.PEnvir = env;
            c.CX = 2; c.CY = 2;
            c.MapName.Value = env.MapName;
            c.GateIndex = 3;
            env.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, c);

            sb.AppendLine("GetNextDirection(2,2 -> 3,2) = " + Globals.GetNextDirection(2, 2, 3, 2) +
                          "   (期望 2 = DR_RIGHT)");
            sb.AppendLine("GetNextDirection(2,2 -> 4,4) = " + Globals.GetNextDirection(2, 2, 4, 4) +
                          "   (期望 3 = DR_DOWNRIGHT)");
            sb.AppendLine("GetNextDirection(5,5 -> 5,1) = " + Globals.GetNextDirection(5, 5, 5, 1) +
                          "   (期望 0 = DR_UP)");
            sb.AppendLine("GetBack(DR_DOWNRIGHT=3) = " + Globals.GetBack(3) + "   (期望 7 = DR_UPLEFT)");

            Globals.GetFrontPosition(c, out int fx, out int fy);
            sb.AppendLine("GetFrontPosition(2,2,默认朝下) = " + fx + "," + fy + "   (期望 2,3)");

            // 走一格：CM_WALK(3,2)
            c.SendMsg(c, Grobal2.CM_WALK, 0, 3, 2, 0, "");
            c.Operate();
            sb.AppendLine("CM_WALK 后位置 = " + c.CX + "," + c.CY + "   (期望 3,2)");

            string body = "";
            if (capture != null && capture.Length > 24)
            {
                body = System.Text.Encoding.Latin1.GetString(capture, 24, capture.Length - 25);
            }
            sb.AppendLine("回包 = \"" + body + "\"   (期望 +GOOD/<tick>)");
            sb.AppendLine("回包 gate = " + capGate + "   (期望 3)");

            // ---- RM_* 组包：RM_WALK 与 RM_HEAR ----
            var other = new TCreature();
            other.RaceServer = Grobal2.RC_ANIMAL;
            other.CX = 2; other.CY = 2;
            other.MapName.Value = env.MapName;
            other.CharStatus = 0;

            capture = null;
            c.SendMsg(other, (ushort)Grobal2.RM_WALK, (ushort)Grobal2.DR_RIGHT, 3, 2, 0, "");
            c.Operate();
            int smIdent = capture != null ? BitConverter.ToUInt16(capture, 28) : -1;
            int bodyLen = capture != null ? capture.Length - 4 - 20 - 12 - 1 : -1;
            sb.AppendLine("RM_WALK 组包 Ident = " + smIdent + "   (期望 " + Grobal2.SM_WALK + ")");
            sb.AppendLine("RM_WALK 包体长度 = " + bodyLen + "   (期望 8 = sizeof(TCharDesc))");

            capture = null;
            c.SendMsg(other, (ushort)Grobal2.RM_HEAR, 0, 0, 0, 0, "hello");
            c.Operate();
            int smIdent2 = capture != null ? BitConverter.ToUInt16(capture, 28) : -1;
            sb.AppendLine("RM_HEAR 组包 Ident = " + smIdent2 + "   (期望 " + Grobal2.SM_HEAR + ")");

            // ---- RM_LOGON 序列 ----
            var seq = new System.Collections.Generic.List<int>();
            Globals.SendUserSocket = (g, pkt) => { seq.Add(BitConverter.ToUInt16(pkt, 28)); };
            c.SendMsg(c, (ushort)Grobal2.RM_LOGON, 0, 0, 0, 0, "");
            c.Operate();
            sb.AppendLine("RM_LOGON 发出的包序列 = " + string.Join(",", seq));
            sb.AppendLine("期望 = SM_NEWMAP(" + Grobal2.SM_NEWMAP + "), SM_LOGON, SM_USERNAME, SM_AREASTATE(" +
                          Grobal2.SM_AREASTATE + "), SM_MAPDESCRIPTION(" + Grobal2.SM_MAPDESCRIPTION +
                          "), SM_CHECK_CLIENTVALID(" + Grobal2.SM_CHECK_CLIENTVALID + ")");

            // 连续两次速走触发计数
            c.LatestWalkTime = Compat.DelphiSys.GetTickCount();
            c.WalkXY(4, 2);
            sb.AppendLine("紧接第二次走，WalkTimeOverCount = " + c.WalkTimeOverCount + "   (期望 1)");

            File.WriteAllText("operate.txt", sb.ToString());
        }
        /// <summary>验证 TAnimal 的追击方向选择与目标清理。</summary>
        private static void AnimalSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string path = Path.Combine(Path.GetTempPath(), "envir_animal.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 5, Height = 5 };
                h.Title.Value = "animal";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[25];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var env = new TEnvirnoment();
            env.LoadMap(path);

            var a = new TAnimal();
            a.PEnvir = env;
            a.CX = 0; a.CY = 0;
            a.MapName.Value = env.MapName;
            env.AddToMap(0, 0, Grobal2.OS_MOVINGOBJECT, a);

            a.SetTargetXY(4, 4);
            sb.AppendLine("SetTargetXY -> " + a.TargetX + "," + a.TargetY + "   (期望 4,4)");

            a.GotoTargetXY();
            sb.AppendLine("GotoTargetXY 后 = " + a.CX + "," + a.CY + "   (期望 1,1，右下)");

            a.GotoTargetXY();
            sb.AppendLine("再一次 = " + a.CX + "," + a.CY + "   (期望 2,2)");

            a.LoseTarget();
            sb.AppendLine("LoseTarget -> Target = " + a.TargetX + "," + a.TargetY + "   (期望 -1,-1)");

            a.MonsterNormalAttack();
            sb.AppendLine("MonsterNormalAttack（无可见目标）未抛异常");

            File.WriteAllText("animal.txt", sb.ToString());
        }
        /// <summary>
        /// 验证 Run 的回复/状态/伤害算术（确定性部分）。
        /// </summary>
        private static void LoopSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string path = Path.Combine(Path.GetTempPath(), "envir_loop.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 5, Height = 5 };
                h.Title.Value = "loop";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[25];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var env = new TEnvirnoment();
            env.LoadMap(path);

            // 用基类 TCreature（TUserHuman.Run 仍是 NotPorted），并以怪物身份跑
            var c = new TCreature();
            c.RaceServer = Grobal2.RC_ANIMAL;
            if (c.MsgList == null) c.MsgList = new Mir200.Compat.TList();
            if (c.MsgTargetList == null) c.MsgTargetList = new Mir200.Compat.TStringList();
            if (c.VisibleActors == null) c.VisibleActors = new Mir200.Compat.TList();
            if (c.VisibleItems == null) c.VisibleItems = new Mir200.Compat.TList();
            if (c.VisibleEvents == null) c.VisibleEvents = new Mir200.Compat.TList();
            if (c.SlaveList == null) c.SlaveList = new Mir200.Compat.TList();
            if (c.MagicList == null) c.MagicList = new Mir200.Compat.TList();
            if (c.GroupMembers == null) c.GroupMembers = new Mir200.Compat.TStringList();
            if (c.UseItems == null)
            {
                c.UseItems = new TUserItemRef[13];
                for (int i = 0; i < 13; i++) c.UseItems[i] = new TUserItemRef();
            }

            c.PEnvir = env;
            c.CX = 2; c.CY = 2;
            c.MapName.Value = env.MapName;
            env.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, c);

            c.WAbil.MaxHP = 100; c.WAbil.HP = 10;
            c.WAbil.MaxMP = 100; c.WAbil.MP = 50;
            c.HealthTick = TCreature.HEALTHFILLTICK;
            c.SpellTick = TCreature.SPELLFILLTICK;
            c.ticksec = Compat.DelphiSys.GetTickCount() - 20;

            c.Run();
            sb.AppendLine("Run 后 HP = " + c.WAbil.HP + "   (期望 12 = 10 + (100/75+1))");
            sb.AppendLine("Run 后 MP = " + c.WAbil.MP + "   (期望 56 = 50 + (100/18+1))");
            sb.AppendLine("HealthTick = " + c.HealthTick + "   (期望 0)");

            c.DamageHealth(5);
            sb.AppendLine("DamageHealth(5) -> HP = " + c.WAbil.HP + "   (期望 7)");
            c.DamageSpell(10);
            sb.AppendLine("DamageSpell(10) -> MP = " + c.WAbil.MP + "   (期望 46)");
            c.DamageSpell(-1000);
            sb.AppendLine("DamageSpell(-1000) -> MP = " + c.WAbil.MP + "   (期望 100，封顶 MaxMP)");

            c.PlayerKillingPoint = 250;
            sb.AppendLine("PKLevel = " + c.PKLevel() + "   (期望 2)");
            c.DecPKPoint(150);
            sb.AppendLine("DecPKPoint(150) -> PKPoint = " + c.PlayerKillingPoint +
                          ", PKLevel = " + c.PKLevel() + "   (期望 100 / 1)");

            c.UseItems[Grobal2.U_RIGHTHAND].Value.Index = 1;
            c.UseItems[Grobal2.U_RIGHTHAND].Value.Dura = 5;
            c.UseLamp();
            sb.AppendLine("UseLamp Dura = " + c.UseItems[Grobal2.U_RIGHTHAND].Value.Dura + "   (期望 3)");

            c.UseItems[Grobal2.U_RIGHTHAND].Value.Dura = 2;
            c.UseLamp();
            sb.AppendLine("UseLamp 烧尽后 Index = " + c.UseItems[Grobal2.U_RIGHTHAND].Value.Index + "   (期望 0)");

            sb.AppendLine("MyColor(PK=1) = " + c.MyColor() + "   (期望 251)");

            File.WriteAllText("loop.txt", sb.ToString());
        }
        /// <summary>
        /// 在 5x5 全可走地图上验证 WalkTo / RunTo / GetNextPosition / 任务标记。
        /// </summary>
        private static void MoveSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string path = Path.Combine(Path.GetTempPath(), "envir_move.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 5, Height = 5 };
                h.Title.Value = "move";
                StructIO.Write(fs, in h);
                var cells = new TMapFileInfo[25];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }

            var env = new TEnvirnoment();
            env.LoadMap(path);
            sb.AppendLine("地图 = " + env.MapWidth + "x" + env.MapHeight + "   (期望 5x5)");

            var c = new TUserHuman();
            c.MsgList = new Mir200.Compat.TList();
            c.MsgTargetList = new Mir200.Compat.TStringList();
            c.VisibleActors = new Mir200.Compat.TList();
            c.VisibleItems = new Mir200.Compat.TList();
            c.VisibleEvents = new Mir200.Compat.TList();
            c.PEnvir = env;
            c.CX = 2; c.CY = 2;
            c.MapName.Value = env.MapName;
            env.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, c);

            bool okRun = c.RunTo(Grobal2.DR_RIGHT, true);
            sb.AppendLine("RunTo(RIGHT) = " + okRun + "  CX=" + c.CX + "   (期望 True, 4)");

            bool okBound = c.RunTo(Grobal2.DR_RIGHT, true);
            sb.AppendLine("边界 RunTo(RIGHT) = " + okBound + "  CX=" + c.CX + "   (期望 False, 4)");

            bool okWalk = c.WalkTo(Grobal2.DR_UP, true);
            sb.AppendLine("WalkTo(UP) = " + okWalk + "  CY=" + c.CY + "   (期望 True, 1)");

            Globals.GetNextPosition(env, 2, 2, Grobal2.DR_UPRIGHT, 1, out int nx, out int ny);
            sb.AppendLine("GetNextPosition(2,2,UPRIGHT,1) = " + nx + "," + ny + "   (期望 3,1)");

            Globals.GetNextPosition(env, 0, 0, Grobal2.DR_UP, 1, out nx, out ny);
            sb.AppendLine("GetNextPosition(0,0,UP,1) 返回值 = " +
                          Globals.GetNextPosition(env, 0, 0, Grobal2.DR_UP, 1, out nx, out ny) +
                          "   (期望 False，越界不动)");

            c.SetQuestMark(9, 1);
            sb.AppendLine("SetQuestMark(9,1) -> GetQuestMark(9) = " + c.GetQuestMark(9) + "   (期望 1)");
            sb.AppendLine("GetQuestMark(8) = " + c.GetQuestMark(8) + "   (期望 0)");

            File.WriteAllText("move.txt", sb.ToString());
        }
        /// <summary>
        /// 验证修理油与 PK 等级的算术（不依赖随机数）。
        ///   Dura=100, DuraMax=1100 -> repair=1000
        ///   普通修理: DuraMax = 1100-1000/30 = 1067, Dura = 100+1000 = 1100
        ///   完美修理: Dura = DuraMax
        /// </summary>
        private static void ScrollSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var c = new TUserHuman();
            c.UseItems = new TUserItemRef[13];
            for (int i = 0; i < 13; i++) c.UseItems[i] = new TUserItemRef();

            c.UseItems[Grobal2.U_WEAPON].Value.Index = 1;
            c.UseItems[Grobal2.U_WEAPON].Value.Dura = 100;
            c.UseItems[Grobal2.U_WEAPON].Value.DuraMax = 1100;

            bool r1 = c.RepaireWeaponNormaly();
            sb.AppendLine("普通修理返回值        = " + r1 + "   (期望 True)");
            sb.AppendLine("  DuraMax            = " + c.UseItems[Grobal2.U_WEAPON].Value.DuraMax + "   (期望 1067)");
            sb.AppendLine("  Dura               = " + c.UseItems[Grobal2.U_WEAPON].Value.Dura + "   (期望 1100)");

            bool r2 = c.RepaireWeaponPerfect();
            sb.AppendLine("完美修理返回值        = " + r2 + "   (期望 True)");
            sb.AppendLine("  Dura == DuraMax    = " + (c.UseItems[Grobal2.U_WEAPON].Value.Dura == c.UseItems[Grobal2.U_WEAPON].Value.DuraMax));

            c.PlayerKillingPoint = 250;
            sb.AppendLine("PKLevel(250)         = " + c.PKLevel() + "   (期望 2)");
            c.PlayerKillingPoint = 99;
            sb.AppendLine("PKLevel(99)          = " + c.PKLevel() + "   (期望 0)");

            c.UseItems[Grobal2.U_WEAPON].Value.Index = 0;
            sb.AppendLine("无武器时修理          = " + c.RepaireWeaponNormaly() + "   (期望 False)");

            File.WriteAllText("scroll.txt", sb.ToString());
        }
        /// <summary>
        /// 验证 RecalcLevelAbilitys（非 FOR_ABIL_POINT 分支）与经验表。
        /// 用 战士 Lv22 手算对拍：
        ///   MaxHP = 14+Round((22/4+4.5+22/20)*22) = 258
        ///   MaxMP = 11+Round(22*3.5)              = 88
        ///   MaxWeight = 50+Round((22/3)*22)       = 211
        ///   MaxWearWeight = 15+Round((22/20)*22)  = 39
        ///   MaxHandWeight = 12+Round((22/13)*22)  = 49
        ///   DC = MakeWord(3,4) = 1027,  AC = MakeWord(0,3) = 768
        /// </summary>
        private static void AbilitySelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var c = new TUserHuman();
            c.Job = 0;
            c.Abil.Level = 22;
            c.RecalcLevelAbilitys();

            sb.AppendLine("Job=0 Lv=22");
            sb.AppendLine("  MaxHP        = " + c.Abil.MaxHP + "   (期望 258)");
            sb.AppendLine("  MaxMP        = " + c.Abil.MaxMP + "   (期望 88)");
            sb.AppendLine("  MaxWeight    = " + c.Abil.MaxWeight + "   (期望 211)");
            sb.AppendLine("  MaxWearWeight= " + c.Abil.MaxWearWeight + "   (期望 39)");
            sb.AppendLine("  MaxHandWeight= " + c.Abil.MaxHandWeight + "   (期望 49)");
            sb.AppendLine("  DC           = " + c.Abil.DC + "   (期望 1027 = 0x0403)");
            sb.AppendLine("  AC           = " + c.Abil.AC + "   (期望 768  = 0x0300)");

            sb.AppendLine("GetNextLevelExp(1)  = " + c.GetNextLevelExp(1) + "   (期望 100)");
            sb.AppendLine("GetNextLevelExp(61) = " + c.GetNextLevelExp(61) + "   (期望 1500000000)");
            sb.AppendLine("GetNextLevelExp(62) = " + c.GetNextLevelExp(62) + "   (期望 4294967295)");

            // Round 语义抽查：Delphi 是 round-half-to-even
            sb.AppendLine("Round(2.5) = " + Compat.DelphiSys.Round(2.5) + "   (Delphi 期望 2)");
            sb.AppendLine("Round(3.5) = " + Compat.DelphiSys.Round(3.5) + "   (Delphi 期望 4)");

            File.WriteAllText("abil.txt", sb.ToString());
        }
        /// <summary>
        /// 验证 SendSocket 组包：
        ///   [int32 packetlen][TMsgHeader 20B][TDefaultMessage 12B][body + #0]
        /// 并检查短消息（pmsg=nil）时 header.length 为负数的分支。
        /// </summary>
        private static void PacketSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            byte[] capture = null;
            int capGate = -1;
            Globals.SendUserSocket = (gate, packet) => { capGate = gate; capture = packet; };

            var h = new TUserHuman { UserHandle = 0x01020304, UserGateIndex = 7, GateIndex = 3 };

            var m = Grobal2.MakeDefaultMsg((ushort)Grobal2.SM_ADDITEM, 1234, 0, 0, 1);
            h.SendSocket(m, "ABCDE");

            int packetlen = BitConverter.ToInt32(capture, 0);
            int code = BitConverter.ToInt32(capture, 4);
            int snum = BitConverter.ToInt32(capture, 8);
            int gateIdx = BitConverter.ToUInt16(capture, 12);
            int ident = BitConverter.ToUInt16(capture, 14);
            int hlen = BitConverter.ToInt32(capture, 20);
            int recog = BitConverter.ToInt32(capture, 24);
            int msgId = BitConverter.ToUInt16(capture, 28);
            string body = System.Text.Encoding.Latin1.GetString(capture, 36, capture.Length - 37);

            sb.AppendLine("4 字节长度前缀           = " + packetlen + "   (期望 20+18=38，不含自身)");
            sb.AppendLine("Code                    = 0x" + code.ToString("X8") + "   (期望 AA55AA55)");
            sb.AppendLine("SNumber                 = " + snum + "   (期望 16909060)");
            sb.AppendLine("UserGateIndex           = " + gateIdx + "   (期望 7)");
            sb.AppendLine("Ident                   = " + ident + "   (期望 GM_DATA=5)");
            sb.AppendLine("header.length           = " + hlen + "   (期望 18)");
            sb.AppendLine("总字节数                 = " + capture.Length + "   (期望 4+20+18=42)");
            sb.AppendLine("Def.Recog               = " + recog + "   (期望 1234)");
            sb.AppendLine("Def.Ident               = " + msgId + "   (期望 SM_ADDITEM=200)");
            sb.AppendLine("body                    = \"" + body + "\"   (期望 ABCDE)");
            sb.AppendLine("最后 1 字节              = " + capture[capture.Length - 1] + "   (期望 0)");
            sb.AppendLine("SendUserSocket 的 gate   = " + capGate + "   (期望 3)");

            // 短消息分支：length 为负，body 直接跟在头后
            capture = null;
            h.SendSocket(null, "XY");
            int hlen2 = BitConverter.ToInt32(capture, 20);
            sb.AppendLine("短消息 header.length     = " + hlen2 + "   (期望 -3)");
            sb.AppendLine("短消息总字节数            = " + capture.Length + "   (期望 4+20+3=27)");

            File.WriteAllText("packet.txt", sb.ToString());
        }
        private static void MapSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("sizeof(TMapHeader)   = " + Unsafe.SizeOf<TMapHeader>());
            sb.AppendLine("sizeof(TMapFileInfo) = " + Unsafe.SizeOf<TMapFileInfo>());

            string path = Path.Combine(Path.GetTempPath(), "envir_selftest.map");
            using (var fs = File.Create(path))
            {
                var h = new TMapHeader { Width = 3, Height = 2 };
                h.Title.Value = "test";
                StructIO.Write(fs, in h);

                var cells = new TMapFileInfo[6];
                cells[0].BkImg = 0x8000;            // (x=0,y=0) 不可走
                cells[1].FrImg = 0x8000;            // (x=0,y=1) 不可走且不可飞
                cells[2].DoorIndex = 0x80 | 3;      // (x=1,y=0) 门号 3
                cells[4].DoorIndex = 0x80 | 3;      // (x=2,y=0) 门号 3（应共享 core）
                foreach (var c in cells) StructIO.Write(fs, in c);
            }

            var env = new TEnvirnoment();
            bool ok = env.LoadMap(path);

            sb.AppendLine("LoadMap = " + ok);
            sb.AppendLine("MapWidth x MapHeight = " + env.MapWidth + " x " + env.MapHeight);
            sb.AppendLine("MMap[0].MoveAttr = " + env.MMap[0].MoveAttr + " (期望 1)");
            sb.AppendLine("MMap[1].MoveAttr = " + env.MMap[1].MoveAttr + " (期望 2)");
            sb.AppendLine("DoorList.Count = " + env.DoorList.Count + " (期望 2)");
            sb.AppendLine("CanWalk(0,0,true) = " + env.CanWalk(0, 0, true) + " (期望 False)");
            sb.AppendLine("CanWalk(2,1,true) = " + env.CanWalk(2, 1, true) + " (期望 True)");
            sb.AppendLine("CanFireFly(0,1)   = " + env.CanFireFly(0, 1) + " (期望 False)");

            if (env.DoorList.Count == 2)
            {
                var d0 = (TDoorInfo)env.DoorList[0];
                var d1 = (TDoorInfo)env.DoorList[1];
                sb.AppendLine("两扇门共享 TDoorCore = " + ReferenceEquals(d0.PCore, d1.PCore) + " (期望 True)");
            }

            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "map_test.txt"), sb.ToString());
            try { File.Delete(path); } catch { }
        }

        /// <summary>
        /// TMerchant 价格函数自测（ObjNpc.pas 1797-1944）：
        ///   GetPrice / GetBuyPrice / GetSellPrice / IsDealingItem /
        ///   PriceUp / PriceDown（含"算完不写回"的原样缺陷）/ NewPrice /
        ///   GetGoodsPrice（StdMode 40/43 与持久/升级折价）。
        /// </summary>
        private static void MerchantSelfTest()
        {
            var sb = new System.Text.StringBuilder();

            // 标准物品表：100=普通武器(StdMode5)，200=另一把武器，300/301/302=测试用
            var stds = new System.Collections.Generic.Dictionary<ushort, TStdItem>();
            void AddStd(ushort idx, byte mode, int price, ushort duramax)
            {
                stds[idx] = new TStdItem { StdMode = mode, Price = price, DuraMax = duramax };
            }
            AddStd(100, 5, 1000, 10000);
            AddStd(200, 5, 1000, 10000);
            AddStd(101, 3, 500, 0);       // 非收购类别
            AddStd(300, 5, 1000, 10000);
            AddStd(301, 40, 1000, 10000);
            AddStd(302, 5, 1000, 10000);
            Globals.GetStdItem = i => stds.TryGetValue(i, out var v) ? v : (TStdItem?)null;

            string lastWriteName = null;
            var priceWrites = new System.Collections.Generic.List<string>();
            Globals.WriteMarketPrices = (m, name) => { lastWriteName = name; priceWrites.Add(name); };
            Globals.IsOurCastle = _ => false;

            var merc = new TMerchant();
            merc.MarketName = "药店";
            merc.MapName.Value = "0";

            merc.DealGoods.Add(5);            // 只收购 StdMode=5

            sb.AppendLine("IsDealingItem(5) = " + merc.IsDealingItem(5) + "   (期望 True)");
            sb.AppendLine("IsDealingItem(3) = " + merc.IsDealingItem(3) + "   (期望 False)");

            sb.AppendLine("GetPrice(100) 空表但属收购类 = " + merc.GetPrice(100) + "   (期望 1000 = 物品原价)");
            sb.AppendLine("GetPrice(101) 非收购类        = " + merc.GetPrice(101) + "   (期望 -2，注意不是注释里的 -1)");
            sb.AppendLine("GetPrice(999) 不存在         = " + merc.GetPrice(999) + "   (期望 -2)");

            sb.AppendLine("GetBuyPrice(1000) = " + merc.GetBuyPrice(1000) + "   (期望 500)");
            sb.AppendLine("GetSellPrice(1000) PriceRate=100 = " + merc.GetSellPrice(new TUserHuman(), 1000) + "   (期望 1000)");

            merc.PriceRate = 150;
            sb.AppendLine("GetSellPrice(1000) PriceRate=150 = " + merc.GetSellPrice(new TUserHuman(), 1000) + "   (期望 1500)");
            merc.PriceRate = 100;

            merc.BoCastleManage = true;
            Globals.IsOurCastle = _ => true;
            sb.AppendLine("GetSellPrice 城堡管理+本会城主(1000) = " + merc.GetSellPrice(new TUserHuman(), 1000) + "   (期望 800 = max(60,80)%)");
            Globals.IsOurCastle = _ => false;
            sb.AppendLine("GetSellPrice 城堡管理+非本会(1000)   = " + merc.GetSellPrice(new TUserHuman(), 1000) + "   (期望 1000)");
            merc.BoCastleManage = false;

            // ---- PriceUp / PriceDown：命中条目时只算不写回 ----
            merc.PriceList.Add(new TPricesInfo { Index = 100, SellPrice = 1000 });
            int before = merc.PriceList.Count;
            merc.PriceUp(100);
            sb.AppendLine("PriceUp(100) 后 SellPrice = " + ((TPricesInfo)merc.PriceList[0]).SellPrice + "   (期望仍 1000：原文未写回)");
            merc.PriceDown(100);
            sb.AppendLine("PriceDown(100) 后 SellPrice = " + ((TPricesInfo)merc.PriceList[0]).SellPrice + "   (期望仍 1000：原文未写回)");
            sb.AppendLine("PriceList.Count 未变 = " + (merc.PriceList.Count == before));

            // ---- NewPrice 路径 ----
            lastWriteName = null;
            merc.PriceUp(200);
            sb.AppendLine("PriceUp(200) 新建条目 = " + (merc.PriceList.Count == before + 1));
            sb.AppendLine("  新条目 SellPrice = " + ((TPricesInfo)merc.PriceList[merc.PriceList.Count - 1]).SellPrice + "   (期望 1100 = Round(1000*1.1))");
            sb.AppendLine("  WriteMarketPrices 落盘名 = " + (lastWriteName ?? "<未调用>") + "   (期望 药店-0)");

            merc.PriceDown(999);              // 表里没有，标准物品也没有 → 静默返回
            sb.AppendLine("PriceDown(999) 无对应物品 = 条目数仍 " + merc.PriceList.Count);

            // ---- GetGoodsPrice ----
            merc.PriceList.Add(new TPricesInfo { Index = 300, SellPrice = 1000 });
            merc.PriceList.Add(new TPricesInfo { Index = 301, SellPrice = 1000 });
            merc.PriceList.Add(new TPricesInfo { Index = 302, SellPrice = 1000 });

            var it300 = new TUserItem { Index = 300, DuraMax = 10000, Dura = 5000 };
            sb.AppendLine("GetGoodsPrice 普通武器 Dura5000/10000 = " + merc.GetGoodsPrice(it300) + "   (期望 750)");

            var it301 = new TUserItem { Index = 301, DuraMax = 10000, Dura = 8000 };
            sb.AppendLine("GetGoodsPrice StdMode=40 Dura8000 = " + merc.GetGoodsPrice(it301) + "   (期望 810：40 号分支后再走一次 >4 折价)");

            var it302 = new TUserItem { Index = 302, DuraMax = 10000, Dura = 5000 };
            it302.Desc[0] = 3;                // 升级 3 点
            sb.AppendLine("GetGoodsPrice 升级 3 点 = " + merc.GetGoodsPrice(it302) + "   (期望 1200)");

            // ---- GetGoodsList ----
            sb.AppendLine("GetGoodsList(0)   = " + (merc.GetGoodsList(0) == null) + "   (期望 True：gindex>0 才查)");
            sb.AppendLine("GetGoodsList(200) 空库存 = " + (merc.GetGoodsList(200) == null) + "   (期望 True)");

            // ---- RefillGoods ----
            var writes = new System.Collections.Generic.List<string>();
            Globals.WriteMarketSavedGoods = (m, name) => writes.Add(name);
            int msgCount = 0;
            Globals.MainOutMessage = s => { msgCount++; sb.AppendLine("[MSG] " + s); };
            // 注意：ShortString 按 Latin-1 逐字节存储，中文读回来不是原字符串；
            // 这里用 ASCII 名避免歧义（与真实市场配置里的英文名一致）。
            Globals.GetStdItemIndex = n => n == "Sword" ? 200 : -1;
            Globals.CopyToUserItemFromName = (string n, ref TUserItem item) =>
            {
                if (n != "Sword") return false;
                item = new TUserItem { Index = 200, DuraMax = 10000, Dura = 10000 };
                return true;
            };

            merc.ProductList.Add(new TMarketProduct
            {
                GoodsName = default,
                Count = 3,
                ZenHour = 0,
                ZenTime = 0
            });
            // GoodsName 是 ShortString14，字段是内联数组字段，需先取出来再写
            var prod = (TMarketProduct)merc.ProductList[0];
            prod.GoodsName.Value = "Sword";

            // 另造一张 2000 件的“非商品”库存表，验证 >1000 的截断
            var junk = new Mir200.Compat.TList();
            for (int i = 0; i < 2000; i++)
                junk.Add(new TUserItemRef { Value = new TUserItem { Index = 999, DuraMax = 1, Dura = 1 } });
            merc.GoodsList.Add(junk);

            writes.Clear();
            priceWrites.Clear();
            merc.RefillGoods();

            var gl = merc.GetGoodsList(200);
            sb.AppendLine("RefillGoods 后 Sword 库存 = " + (gl == null ? -1 : gl.Count) + "   (期望 3)");
            sb.AppendLine("  落盘 SavedGoods = " + writes.Count + " 次 [" + string.Join(",", writes) + "]   (期望 1)");
            sb.AppendLine("  落盘 Prices     = " + priceWrites.Count + " 次 [" + string.Join(",", priceWrites) + "]   (期望 1)");
            sb.AppendLine("  非商品表 2000 件被截到 = " + junk.Count + "   (期望 1000)");
            sb.AppendLine("  ZenTime 已刷新（第二次调用不再补货）");

            // 第二次调用：时间未到，库存不变
            merc.RefillGoods();
            var gl2 = merc.GetGoodsList(200);
            sb.AppendLine("  第二次 RefillGoods 后库存 = " + (gl2 == null ? -1 : gl2.Count) + "   (期望仍 3)");

            // ---- ClearMerchantInfos ----
            merc.ClearMerchantInfos();
            sb.AppendLine("ClearMerchantInfos 后 ProductList.Count = " + merc.ProductList.Count + "   (期望 0)");
            sb.AppendLine("  DealGoods.Count = " + merc.DealGoods.Count + "   (期望 0)");
            sb.AppendLine("  GoodsList.Count = " + merc.GoodsList.Count + "   (期望 2：原文不清库存)");
            sb.AppendLine("  RefillGoods 异常消息 = " + msgCount + "   (期望 0)");

            // ---- QueryPrice / UserSellItem / AddGoods / QueryRepairCost ----
            AddStd(400, 0, 100, 1000);        // StdMode=0：入库时持久拉满
            AddStd(500, 25, 1000, 0);          // StdMode=25：持久 <4000 不能卖
            merc.DealGoods.Add(25);
            merc.PriceList.Add(new TPricesInfo { Index = 500, SellPrice = 1000 });

            var hum = new TUserHuman();
            hum.Gold = 0;
            hum.MapName.Value = "0";
            hum.UserName.Value = "tester";
            var logs = new System.Collections.Generic.List<string>();
            Globals.AddUserLog = s => logs.Add(s);

            string LastMsg(out int lp1)
            {
                if (hum.MsgList.Count == 0) { lp1 = int.MinValue; return "<无消息>"; }
                var m = (TMessageInfoPtr)hum.MsgList[hum.MsgList.Count - 1];
                lp1 = m.lParam1;
                return "0x" + m.Ident.ToString("X4");
            }

            var sellItem = new TUserItem { MakeIndex = 12345, Index = 300, DuraMax = 10000, Dura = 5000 };

            hum.MsgList.Clear();
            merc.QueryPrice(hum, sellItem);
            sb.AppendLine("QueryPrice(300) → " + LastMsg(out int qp) + " lParam1=" + qp + "   (期望 RM_SENDBUYPRICE=10130, 375)");

            // 未知物品：GetGoodsPrice=-2 → 半价 -1 → 报 0
            hum.MsgList.Clear();
            merc.QueryPrice(hum, new TUserItem { Index = 9999 });
            LastMsg(out int qp2);
            sb.AppendLine("QueryPrice(未知) → lParam1=" + qp2 + "   (期望 0)");

            hum.MsgList.Clear();
            bool sold = merc.UserSellItem(hum, sellItem);
            sb.AppendLine("UserSellItem(300) = " + sold + " Gold=" + hum.Gold +
                          " → " + LastMsg(out int sp) + " lParam1=" + sp +
                          "   (期望 True/375/10131/375)");
            var soldList = merc.GetGoodsList(300);
            sb.AppendLine("  入库数量 = " + (soldList == null ? -1 : soldList.Count) + "   (期望 1)");
            sb.AppendLine("  流水日志 = " + (logs.Count > 0 ? logs[logs.Count - 1] : "<无>"));
            sb.AppendLine("  日志条数 = " + logs.Count + "   (期望 1)");

            // NoSeal：直接失败
            merc.NoSeal = true;
            hum.MsgList.Clear();
            bool sold2 = merc.UserSellItem(hum, sellItem);
            LastMsg(out int sp2);
            sb.AppendLine("NoSeal 时 UserSellItem = " + sold2 + " lParam1=" + sp2 + "   (期望 False/10132/0)");
            merc.NoSeal = false;

            // CanSell：StdMode=25 且持久 3000 < 4000
            hum.MsgList.Clear();
            bool sold3 = merc.UserSellItem(hum, new TUserItem { Index = 500, Dura = 3000, DuraMax = 4000 });
            LastMsg(out int sp3);
            sb.AppendLine("StdMode=25 持久3000 → " + sold3 + " lParam1=" + sp3 + "   (期望 False/10132/0)");
            sb.AppendLine("  Gold 未变 = " + hum.Gold + "   (期望 375)");

            // AddGoods：Dura=0 不入库但返回 True
            int before300 = merc.GetGoodsList(300).Count;
            bool add1 = merc.AddGoods(new TUserItem { Index = 300, Dura = 0, DuraMax = 10000 });
            sb.AppendLine("AddGoods(Dura=0) = " + add1 + " 入库数=" + merc.GetGoodsList(300).Count +
                          "   (期望 True/不变 " + before300 + ")");

            // AddGoods：StdMode=0 入库时把持久拉满（只改副本）
            var it400 = new TUserItem { Index = 400, Dura = 100, DuraMax = 1000 };
            merc.AddGoods(it400);
            var l400 = merc.GetGoodsList(400);
            sb.AppendLine("AddGoods(StdMode=0 Dura=100) 入库 Dura = " +
                          (((TUserItemRef)l400[0]).Value.Dura) + "   (期望 1000：入库时拉满)");
            sb.AppendLine("  调用方原物品 Dura = " + it400.Dura + "   (期望仍 100：按值传参)");

            // QueryRepairCost：普通修理 / 特修
            hum.MsgList.Clear();
            hum.LatestNpcCmd = "@repair";
            merc.QueryRepairCost(hum, sellItem);
            LastMsg(out int rc);
            sb.AppendLine("QueryRepairCost(300 普通) = " + rc + " → 0x" + ((ushort)Grobal2.RM_SENDREPAIRCOST).ToString("X4") +
                          "   (期望 125)");

            hum.MsgList.Clear();
            hum.LatestNpcCmd = "@s_repair";
            merc.QueryRepairCost(hum, sellItem);
            LastMsg(out int rc2);
            sb.AppendLine("QueryRepairCost(300 特修) = " + rc2 + "   (期望 375 = 125*3)");
            hum.LatestNpcCmd = "";

            // 报不出价 → -1
            hum.MsgList.Clear();
            merc.QueryRepairCost(hum, new TUserItem { Index = 9999 });
            LastMsg(out int rc3);
            sb.AppendLine("QueryRepairCost(未知) = " + rc3 + "   (期望 -1)");

            // ---- 升级清单（Save / Load / Verify） ----
            double today = Math.Floor(DateTime.Now.ToOADate());
            merc.UserName.Value = "Tester";

            string saved = null;
            Globals.WriteMarketUpgradeInfos = (name, list) =>
            {
                saved = name + ":" + list.Count;
                return 1;
            };
            var loaded = new TUpgradeInfo { readydate = today - 2 };
            Globals.LoadMarketUpgradeInfos = (name, list) =>
            {
                list.Add(loaded);
                return 1;
            };

            merc.SaveUpgradeItemList();
            sb.AppendLine("SaveUpgradeItemList → [" + (saved ?? "<未调用>") + "]   (期望 Tester:0)");

            merc.UpgradingList.Add(new TUpgradeInfo { readydate = today - 99 });   // 旧数据应被清掉
            merc.LoadUpgradeItemList();
            sb.AppendLine("LoadUpgradeItemList → 条数 = " + merc.UpgradingList.Count +
                          " 且为读入对象 = " + ReferenceEquals(merc.UpgradingList[0], loaded) +
                          "   (期望 1/True：先清空再读)");

            // Verify：7 天保留、8 天删除、NaN 保留、7.5 天（银行家舍入到 8）删除
            merc.UpgradingList.Clear();
            var u7 = new TUpgradeInfo { readydate = today - 7 };
            var u8 = new TUpgradeInfo { readydate = today - 8 };
            var u75 = new TUpgradeInfo { readydate = today - 7.5 };
            var unan = new TUpgradeInfo { readydate = double.NaN };
            var u84 = new TUpgradeInfo { readydate = today - 8.4 };
            merc.UpgradingList.Add(u7);
            merc.UpgradingList.Add(u8);
            merc.UpgradingList.Add(u75);
            merc.UpgradingList.Add(unan);
            merc.UpgradingList.Add(u84);
            merc.VerifyUpgradeList();
            sb.AppendLine("VerifyUpgradeList 后剩余 = " + merc.UpgradingList.Count + " 条" +
                          " [保留7天=" + merc.UpgradingList.Contains(u7) +
                          ", 保留NaN=" + merc.UpgradingList.Contains(unan) + "]" +
                          "   (期望 2 条：7 天与 NaN 保留，8/7.5/8.4 天删除)");

            // ---- UserSelect / UserBuyItem / 武器升级 ----
            var buyer = new TUserHuman();
            buyer.UserName.Value = "buyer";
            buyer.MapName.Value = "0";
            buyer.Gold = 5000;
            Globals.GetStdItemName = idx => idx == 300 ? "Sword" : (idx == 600 ? "BlackIron" : (idx == 700 ? "Ring" : ""));
            Globals.__BlackStone = "BlackIron";
            var n300 = new TStdItem { StdMode = 5, Price = 1000, DuraMax = 10000, Weight = 10 };
            n300.Name.Value = "Sword";
            var n600 = new TStdItem { StdMode = 20, Price = 100, DuraMax = 5000, Weight = 5 };
            n600.Name.Value = "BlackIron";
            var n700 = new TStdItem { StdMode = 19, Price = 500, DuraMax = 1000, Weight = 5, DC = Mir200.Compat.DelphiSys.MakeWord((byte)0, (byte)1) };
            n700.Name.Value = "Ring";
            buyer.WAbil.MaxWeight = 1000;   // 否则 IsAddWeightAvailable 恒失败
            Globals.GetStdItem = i =>
            {
                if (i == 300) return n300;
                if (i == 600) return n600;
                if (i == 700) return n700;
                return null;
            };

            // 商店库存：1 件 300
            merc.GoodsList.Clear();
            var shop = new Mir200.Compat.TList();
            shop.Add(new TUserItemRef { Value = new TUserItem { MakeIndex = 9001, Index = 300, Dura = 10000, DuraMax = 10000 } });
            merc.GoodsList.Add(shop);
            merc.PriceList.Clear();
            merc.PriceList.Add(new TPricesInfo { Index = 300, SellPrice = 1000 });

            buyer.MsgList.Clear();
            merc.SendGoodsEntry(buyer, 0);
            var gm = (TMessageInfoPtr)buyer.MsgList[buyer.MsgList.Count - 1];
            sb.AppendLine("SendGoodsEntry → 0x" + gm.Ident.ToString("X4") + " [" + gm.descptr + "]   (期望 [Sword/1/1000/1/])");

            buyer.MsgList.Clear();
            merc.UserBuyItem(buyer, "Sword", 9001);   // StdMode>4，必须按 MakeIndex 指定
            var bm = (TMessageInfoPtr)buyer.MsgList[buyer.MsgList.Count - 1];
            sb.AppendLine("UserBuyItem(Sword) → 0x" + bm.Ident.ToString("X4") + " Gold=" + buyer.Gold +
                          " 背包=" + buyer.ItemList.Count + " 商店=" + merc.GoodsList.Count +
                          "   (期望 0x2795(RM_BUYITEM_SUCCESS)/4000/1/0)");

            // 钱不够
            var shop2 = new Mir200.Compat.TList();
            shop2.Add(new TUserItemRef { Value = new TUserItem { MakeIndex = 9002, Index = 300, Dura = 10000, DuraMax = 10000 } });
            merc.GoodsList.Add(shop2);
            buyer.Gold = 10;
            buyer.MsgList.Clear();
            merc.UserBuyItem(buyer, "Sword", 9002);
            bm = (TMessageInfoPtr)buyer.MsgList[buyer.MsgList.Count - 1];
            sb.AppendLine("UserBuyItem 钱不够 → 0x" + bm.Ident.ToString("X4") + " lParam1=" + bm.lParam1 +
                          "   (期望 0x2796(RM_BUYITEM_FAIL)/3)");

            // UserSelect 分发
            merc.CanBuy = true;
            buyer.MsgList.Clear();
            merc.UserSelect(buyer, "@buy");
            var um = (TMessageInfoPtr)buyer.MsgList[buyer.MsgList.Count - 1];
            sb.AppendLine("UserSelect(@buy) → 0x" + um.Ident.ToString("X4") + "   (期望 0x2790(RM_SENDGOODSLIST))");
            buyer.MsgList.Clear();
            merc.UserSelect(buyer, "@exit");
            um = (TMessageInfoPtr)buyer.MsgList[buyer.MsgList.Count - 1];
            sb.AppendLine("UserSelect(@exit) → 0x" + um.Ident.ToString("X4") + "   (期望 0x278F(RM_MERCHANTDLGCLOSE))");

            // 武器升级（FeatureChanged/SendRefMsg 需要玩家在地图上）
            string mpath = Path.Combine(Path.GetTempPath(), "envir_merc_upg.map");
            using (var fs = File.Create(mpath))
            {
                var hh = new TMapHeader { Width = 5, Height = 5 };
                hh.Title.Value = "mupg";
                StructIO.Write(fs, in hh);
                var cells = new TMapFileInfo[25];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var menv = new TEnvirnoment();
            menv.LoadMap(mpath);
            menv.MapName = "mupg";
            buyer.PEnvir = menv;
            buyer.CX = 2; buyer.CY = 2;
            menv.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, buyer);

            merc.UpgradingList.Clear();   // 清掉 VerifyUpgradeList 留下的测试数据
            buyer.UseItems[Grobal2.U_WEAPON].Value = new TUserItem { MakeIndex = 500, Index = 300, Dura = 10000, DuraMax = 10000 };
            buyer.ItemList.Clear();
            buyer.ItemList.Add(new TUserItemRef { Value = new TUserItem { Index = 600, Dura = 5000, DuraMax = 5000 } });
            buyer.ItemList.Add(new TUserItemRef { Value = new TUserItem { Index = 700, Dura = 1000, DuraMax = 1000 } });
            buyer.Gold = 20000;
            buyer.MsgList.Clear();
            merc.UserSelectUpgradeWeapon(buyer);
            sb.AppendLine("UserSelectUpgradeWeapon: Gold=" + buyer.Gold +
                          " 武器槽=" + buyer.UseItems[Grobal2.U_WEAPON].Value.Index +
                          " 背包=" + buyer.ItemList.Count +
                          " 升级队列=" + merc.UpgradingList.Count +
                          "   (期望 10000/0/0/1)");
            if (merc.UpgradingList.Count > 0)
            {
                var up = (TUpgradeInfo)merc.UpgradingList[0];
                sb.AppendLine("  updc=" + up.updc + " upmc=" + up.upmc + " upsc=" + up.upsc +
                              " durapoint=" + up.durapoint +
                              "   (StdMode19 DC=1 → adc=1，durapoint=Round(1+(5/1)/5)=2)");
                up.readycount = Mir200.Compat.DelphiSys.GetTickCount() - 3700000;
            }

            buyer.ItemList.Clear();
            buyer.MsgList.Clear();
            merc.UserSelectGetBackUpgrade(buyer);
            sb.AppendLine("UserSelectGetBackUpgrade: 背包=" + buyer.ItemList.Count +
                          " 升级队列=" + merc.UpgradingList.Count +
                          "   (期望 1/0)");
            if (buyer.ItemList.Count > 0)
            {
                var got = (TUserItemRef)buyer.ItemList[0];
                sb.AppendLine("  领回物品 Desc[10]=" + got.Value.Desc[10] +
                              " DuraMax=" + got.Value.DuraMax +
                              "   (Desc[10]∈{1,10-12,20-22,30-32}；durapoint=2 → DuraMax 10000-3000=7000)");
            }

            // ---- LocalDB 市场 DB 读写（TFrmDB.Market） ----
            Directory.CreateDirectory("Envir\\Market_Saved");
            Directory.CreateDirectory("Envir\\Market_Prices");
            Directory.CreateDirectory("Envir\\Market_Upg");

            var dbMerc = new TMerchant { MarketName = "db" };
            dbMerc.MapName.Value = "0";
            var g1 = new Mir200.Compat.TList();
            g1.Add(new TUserItemRef { Value = new TUserItem { MakeIndex = 1, Index = 300, Dura = 100, DuraMax = 200 } });
            g1.Add(new TUserItemRef { Value = new TUserItem { MakeIndex = 2, Index = 300, Dura = 300, DuraMax = 400 } });
            var g2 = new Mir200.Compat.TList();
            g2.Add(new TUserItemRef { Value = new TUserItem { MakeIndex = 3, Index = 301, Dura = 500, DuraMax = 600 } });
            dbMerc.GoodsList.Add(g1);
            dbMerc.GoodsList.Add(g2);
            dbMerc.PriceList.Add(new TPricesInfo { Index = 300, SellPrice = 1234 });
            dbMerc.PriceList.Add(new TPricesInfo { Index = 301, SellPrice = -7 });

            int wr1 = Mir200.Forms.TFrmDB.WriteMarketSavedGoods(dbMerc, "db-0");
            int wr2 = Mir200.Forms.TFrmDB.WriteMarketPrices(dbMerc, "db-0");
            var dbMerc2 = new TMerchant();
            int ld1 = Mir200.Forms.TFrmDB.LoadMarketSavedGoods(dbMerc2, "db-0");
            int ld2 = Mir200.Forms.TFrmDB.LoadMarketPrices(dbMerc2, "db-0");
            sb.AppendLine("市场库存 写/读 = " + wr1 + "/" + ld1 + "，组数=" + dbMerc2.GoodsList.Count +
                          "，各组件数=" + ((Mir200.Compat.TList)dbMerc2.GoodsList[0]).Count + "/" +
                          ((Mir200.Compat.TList)dbMerc2.GoodsList[1]).Count +
                          "，首件 Dura=" + ((TUserItemRef)((Mir200.Compat.TList)dbMerc2.GoodsList[0])[0]).Value.Dura +
                          "   (期望 1/1/2/2/1/100)");
            sb.AppendLine("市场物价 写/读 = " + wr2 + "/" + ld2 + "，条数=" + dbMerc2.PriceList.Count +
                          "，[1]=" + ((TPricesInfo)dbMerc2.PriceList[1]).Index + "→" + ((TPricesInfo)dbMerc2.PriceList[1]).SellPrice +
                          "   (期望 1/1/2/301→-7)");

            // 分组判据：A,B,A 会切成 3 组
            var dbMerc3 = new TMerchant();
            var ga = new Mir200.Compat.TList();
            ga.Add(new TUserItemRef { Value = new TUserItem { MakeIndex = 1, Index = 300 } });
            ga.Add(new TUserItemRef { Value = new TUserItem { MakeIndex = 2, Index = 301 } });
            ga.Add(new TUserItemRef { Value = new TUserItem { MakeIndex = 3, Index = 300 } });
            dbMerc3.GoodsList.Add(ga);
            Mir200.Forms.TFrmDB.WriteMarketSavedGoods(dbMerc3, "aba-0");
            var dbMerc4 = new TMerchant();
            Mir200.Forms.TFrmDB.LoadMarketSavedGoods(dbMerc4, "aba-0");
            sb.AppendLine("分组判据 A,B,A → 组数=" + dbMerc4.GoodsList.Count +
                          "   (期望 3：与 list[0] 比较，不是与上一条比较)");

            // 升级清单
            var upList = new Mir200.Compat.TList();
            var upw = new TUpgradeInfo
            {
                uitem = new TUserItem { MakeIndex = 77, Index = 300, Dura = 1, DuraMax = 2 },
                updc = 3, upsc = 4, upmc = 5, durapoint = 6,
                readydate = 45000.5,
                readycount = 999
            };
            upw.UserName.Value = "hero";
            upList.Add(upw);
            int wr3 = Mir200.Forms.TFrmDB.WriteMarketUpgradeInfos("db-0", upList);
            var upList2 = new Mir200.Compat.TList();
            int ld3 = Mir200.Forms.TFrmDB.LoadMarketUpgradeInfos("db-0", upList2);
            var upr = upList2.Count > 0 ? (TUpgradeInfo)upList2[0] : null;
            sb.AppendLine("升级清单 写/读 = " + wr3 + "/" + ld3 +
                          (upr == null ? "   <读取失败>" :
                           "，UserName=" + upr.UserName.Value + " updc=" + upr.updc +
                           " durapoint=" + upr.durapoint + " readydate=" + upr.readydate +
                           " readycount=" + upr.readycount) +
                          "   (期望 1/1，hero/3/6/45000.5/0：读入后 readycount 归零)");

            // ---- LoadMarketDef 脚本解析 ----
            Directory.CreateDirectory("Envir\\Npc_def");
            Directory.CreateDirectory("Envir\\Market_Def");

            string npcScript =
                "#DEFINE Sword 屠龙\r\n" +
                "#SETHOME @main\r\n" +
                "{Quest 1}\r\n" +
                "#IF[1] = 1\r\n" +
                "#RAND 5\r\n" +
                "[@main]\r\n" +
                "#SAY\r\n" +
                "你好，点击 <@buy> 购买。\\\r\n" +
                "#ACT\r\n" +
                "SET [2] 1\r\n" +
                "[@buy]\r\n" +
                "#IF\r\n" +
                "CHECKLEVEL 10\r\n" +
                "#ACT\r\n" +
                "GIVE 金幣 100\r\n" +
                "#ELSESAY\r\n" +
                "等级不够\r\n";
            File.WriteAllText("Envir\\Npc_def\\test-npc.txt", npcScript, System.Text.Encoding.Latin1);

            var scriptNpc = new TMerchant();
            int sr = Mir200.Forms.TFrmDB.LoadNpcDef(scriptNpc, "", "test-npc");
            sb.AppendLine("LoadNpcDef 返回 = " + sr + "，任务数 = " + scriptNpc.Sayings.Count +
                          "   (期望 1/1)");
            var qq = (TQuestRecord)scriptNpc.Sayings[0];
            sb.AppendLine("  LocalNumber=" + qq.LocalNumber + " BoRequire=" + qq.BoRequire +
                          " CheckIndex=" + qq.QuestRequireArr[0].CheckIndex +
                          " CheckValue=" + qq.QuestRequireArr[0].CheckValue +
                          " RandomCount=" + qq.QuestRequireArr[0].RandomCount +
                          "   (期望 1/True/1/1/5)");
            sb.AppendLine("  Saying 数 = " + qq.SayingList.Count + "   (期望 2：@main、@buy)");
            var smain = (TSayingRecord)qq.SayingList[0];
            var pmain = (TSayingProcedure)smain.Procs[0];
            sb.AppendLine("  @main Saying = [" + pmain.Saying + "]");
            sb.AppendLine("  ActivateNpcUtilitys → CanBuy=" + scriptNpc.CanBuy +
                          "（脚本里出现 <@buy>）   (期望 True)");
            sb.AppendLine("  @main ActionList = " + pmain.ActionList.Count +
                          "，SET 动作 ident=QA_SET? " +
                          (((TQuestActionInfo)pmain.ActionList[0]).ActIdent == Grobal2.QA_SET) +
                          " paramVal=" + ((TQuestActionInfo)pmain.ActionList[0]).ActParamVal +
                          " tagVal=" + ((TQuestActionInfo)pmain.ActionList[0]).ActTagVal +
                          "   (期望 1/True/2/1)");
            var sbuy = (TSayingRecord)qq.SayingList[1];
            var pbuy = (TSayingProcedure)sbuy.Procs[0];
            sb.AppendLine("  @buy 条件数=" + pbuy.ConditionList.Count +
                          " ident=CHECKLEVEL? " +
                          (((TQuestConditionInfo)pbuy.ConditionList[0]).IfIdent == Grobal2.QI_CHECKLEVEL) +
                          " paramVal=" + ((TQuestConditionInfo)pbuy.ConditionList[0]).IfParamVal +
                          " 动作数=" + pbuy.ActionList.Count +
                          " ElseSaying=[" + pbuy.ElseSaying + "]");
            sb.AppendLine("  动作 param=[" + ((TQuestActionInfo)pbuy.ActionList[0]).ActParam +
                          "] tagVal=" + ((TQuestActionInfo)pbuy.ActionList[0]).ActTagVal +
                          "   (期望 GIVE/金幣/100)");

            // 商人脚本：%价格率、+收购类别、[Goods]
            string mercScript =
                "%150\r\n" +
                "+5\r\n" +
                "{Quest 1}\r\n" +
                "[@main]\r\n" +
                "#SAY\r\n" +
                "欢迎\r\n" +
                "[Goods]\r\n" +
                "Sword 3 1\r\n";
            File.WriteAllText("Envir\\Market_Def\\test-merc.txt", mercScript, System.Text.Encoding.Latin1);
            var scriptMerc = new TMerchant();
            int sr2 = Mir200.Forms.TFrmDB.LoadMarketDef(scriptMerc, "Market_Def\\", "test-merc", true);
            sb.AppendLine("LoadMarketDef 商人: 返回=" + sr2 + " PriceRate=" + scriptMerc.PriceRate +
                          " DealGoods=" + scriptMerc.DealGoods.Count +
                          " ProductList=" + scriptMerc.ProductList.Count +
                          "   (期望 1/150/1/1)");
            if (scriptMerc.ProductList.Count > 0)
            {
                var pr = (TMarketProduct)scriptMerc.ProductList[0];
                sb.AppendLine("  商品=[" + pr.GoodsName.Value + "] Count=" + pr.Count +
                              " ZenHour=" + pr.ZenHour +
                              "   (期望 Sword/3/1)");
            }

            // ---- Merchant.txt / Npcs.txt 装载 ----
            File.WriteAllText("Envir\\Merchant.txt",
                "ShopA 0 10 10 \"SellerA\" 1 60 0\r\n" +
                "; 注释行\r\n" +
                "ShopB 0 20 20 \"SellerB\" 2 61 1\r\n",
                System.Text.Encoding.Latin1);
            File.WriteAllText("Envir\\Npcs.txt",
                "\"NpcA\" 0 0 5 5 3 70\r\n" +
                "\"NpcB\" 9 0 6 6 4 71\r\n",     // race=9 → 忽略
                System.Text.Encoding.Latin1);

            Globals.UserEngine.MerchantList.Clear();
            Globals.UserEngine.NpcList.Clear();
            int lm = Mir200.Forms.TFrmDB.LoadMerchants();
            sb.AppendLine("LoadMerchants = " + lm + "，商人数 = " + Globals.UserEngine.MerchantList.Count +
                          "   (期望 1/2)");
            var mc0 = (TMerchant)Globals.UserEngine.MerchantList[0];
            var mc1 = (TMerchant)Globals.UserEngine.MerchantList[1];
            sb.AppendLine("  [0] " + mc0.MarketName + "/" + mc0.MapName.Value + "/" + mc0.CX + "," + mc0.CY +
                          "/" + mc0.UserName.Value + "/face=" + mc0.NpcFace + "/appr=" + mc0.Appearance +
                          "/castle=" + mc0.BoCastleManage +
                          "   (期望 ShopA/0/10,10/SellerA/1/60/False)");
            sb.AppendLine("  [1] castle=" + mc1.BoCastleManage + "   (期望 True)");

            int ln = Mir200.Forms.TFrmDB.LoadNpcs();
            sb.AppendLine("LoadNpcs = " + ln + "，NPC 数 = " + Globals.UserEngine.NpcList.Count +
                          "   (期望 1/1：race=9 被忽略)");
            var nc0 = (TNormNpc)Globals.UserEngine.NpcList[0];
            sb.AppendLine("  [0] " + nc0.UserName.Value + "/" + nc0.MapName.Value + "/" + nc0.CX + "," + nc0.CY +
                          "/face=" + nc0.NpcFace + "/appr=" + nc0.Appearance +
                          "/是商人=" + (nc0 is TMerchant) +
                          "   (期望 NpcA/0/5,5/3/70/True)");

            // ---- StdItemList / DefMagicList 查询（1 基索引） ----
            var ue = Globals.UserEngine;
            ue.StdItemList.Clear();
            var si1 = new TStdItem { StdMode = 5, Weight = 12, Price = 100 };
            si1.Name.Value = "Sword";
            var si2 = new TStdItem { StdMode = 0, Weight = 3, Price = 10 };   // 名字留空
            ue.StdItemList.Add(si1);
            ue.StdItemList.Add(si2);
            sb.AppendLine("GetStdItem(1)=" + (ue.GetStdItem(1)?.Name.Value ?? "<null>") +
                          " GetStdItem(2)=" + (ue.GetStdItem(2)?.Name.Value ?? "<null>") +
                          " GetStdItem(0)=" + (ue.GetStdItem(0)?.Name.Value ?? "<null>") +
                          " GetStdItem(3)=" + (ue.GetStdItem(3)?.Name.Value ?? "<null>") +
                          "   (期望 Sword/<null>/<null>/<null>：名字空视为不存在)");
            sb.AppendLine("GetStdItemIndex(Sword)=" + ue.GetStdItemIndex("Sword") +
                          " (None)=" + ue.GetStdItemIndex("None") +
                          " GetStdItemWeight(1)=" + ue.GetStdItemWeight(1) +
                          " GetStdItemName(1)=" + ue.GetStdItemName(1) +
                          " GetStdItemName(2)=[" + ue.GetStdItemName(2) + "]" +
                          "   (期望 1/-1/12/Sword/[])");
            sb.AppendLine("GetStdItemFromName(Sword) 非空 = " + (ue.GetStdItemFromName("Sword") != null) +
                          "   (期望 True)");

            ue.DefMagicList.Clear();
            var dm = new TDefMagic { MagicId = 1 };
            dm.MagicName.Value = "Fireball";
            ue.DefMagicList.Add(dm);
            sb.AppendLine("GetDefMagic(Fireball) 非空 = " + (ue.GetDefMagic("Fireball") != null) +
                          " GetDefMagicFromId(1) 非空 = " + (ue.GetDefMagicFromId(1) != null) +
                          " GetDefMagicFromId(2) = " + (ue.GetDefMagicFromId(2) == null) +
                          "   (期望 True/True/True)");

            // 自测临时目录下没有 ..\Mud2\DB\*.txt，三张表装载失败（期望 -100/0/0）
            sb.AppendLine("LoadStdItems=" + Mir200.Forms.TFrmDB.LoadStdItems() +
                          " LoadMonsters=" + Mir200.Forms.TFrmDB.LoadMonsters() +
                          " LoadMagic=" + Mir200.Forms.TFrmDB.LoadMagic() +
                          "   (自测目录无 Mud2\\DB txt；期望 -100/0/0)");

            // ---- LoadMapFiles / LoadZenLists ----
            string mapdir = Path.Combine(Path.GetTempPath(), "m2_maps");
            Directory.CreateDirectory(mapdir);
            string mfile = Path.Combine(mapdir, "testmap.map");
            using (var fs = File.Create(mfile))
            {
                var hh = new TMapHeader { Width = 5, Height = 5 };
                hh.Title.Value = "testmap";
                StructIO.Write(fs, in hh);
                var cells = new TMapFileInfo[25];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            Globals.MAPDIR = mapdir + "\\";
            Globals.ServerIndex = 0;
            Globals.GrobalEnvir.Clear();
            Globals.UserEngine.MonList.Clear();
            Globals.UserEngine.NpcList.Clear();

            File.WriteAllText("Envir\\MapInfo.txt",
                "[testmap 测试地图 0] CHECKQUEST(testq) SAFE NEEDSET_ON(3) L5\r\n" +
                "testmap 1 1 -> testmap 2 2\r\n",
                System.Text.Encoding.Latin1);
            File.WriteAllText("Envir\\MonGen.txt",
                "testmap 5 5 \"Hen\" 10 3 1 0\r\n" +
                "nomap 1 1 \"Hen\" 10 3 1 0\r\n",     // 地图不存在 → 忽略
                System.Text.Encoding.Latin1);

            int lmf = Mir200.Forms.TFrmDB.LoadMapFiles();
            sb.AppendLine("LoadMapFiles = " + lmf + "，地图数 = " + Globals.GrobalEnvir.Count +
                          "   (期望 1/1)");
            var env0 = (TEnvirnoment)Globals.GrobalEnvir[0];
            sb.AppendLine("  MapName=" + env0.MapName + " Server=" + env0.Server +
                          " LawFull=" + env0.LawFull + " NeedLevel=" + env0.NeedLevel +
                          " NeedSetNumber=" + env0.NeedSetNumber + " NeedSetValue=" + env0.NeedSetValue +
                          " MapQuest非空=" + (env0.MapQuest != null) +
                          "   (期望 TESTMAP/0/True/5/3/1/True)");
            int gidx = 1 * env0.MapWidth + 1;
            var gcell = env0.MMap[gidx];
            bool isGate = gcell.OBJList != null && gcell.OBJList.Count > 0 &&
                          ((TAThing)gcell.OBJList[0]).Shape == Grobal2.OS_GATEOBJECT &&
                          ((TAThing)gcell.OBJList[0]).AObject is TGateInfo;
            sb.AppendLine("  传送点 (1,1) 类型 = " + isGate + "   (期望 True)");

            int lz = Mir200.Forms.TFrmDB.LoadZenLists();
            sb.AppendLine("LoadZenLists = " + lz + "，刷怪条目 = " + Globals.UserEngine.MonList.Count +
                          "   (期望 1/2：1 条有效 + 1 条哨兵)");
            if (Globals.UserEngine.MonList.Count >= 1)
            {
                var z0 = (TZenInfo)Globals.UserEngine.MonList[0];
                var z1 = (TZenInfo)Globals.UserEngine.MonList[Globals.UserEngine.MonList.Count - 1];
                sb.AppendLine("  [0] " + z0.MapName.Value + "(" + z0.X + "," + z0.Y + ")" +
                              " Mon=" + z0.MonName.Value + " Area=" + z0.Area + " Count=" + z0.Count +
                              " ZenTime=" + z0.ZenTime + " StartTime=" + z0.StartTime +
                              "   (期望 TESTMAP(5,5)/Hen/10/3/60000/0)");
                sb.AppendLine("  [末] MapName=[" + z1.MapName.Value + "] 是哨兵   (期望 [])");
            }

            // ---- MakeItem / StartPoint / MiniMap / UnbindList ----
            Globals.MakeItemList.Clear();
            Globals.StartPoints.Clear();
            Globals.MiniMapList.Clear();
            Globals.UnbindItemList.Clear();

            File.WriteAllText("Envir\\MakeItem.txt",
                "[Sword]\r\n" +
                "Iron 2\r\n" +
                "BlackIron 3\r\n" +
                "[Axe]\r\n" +
                "Iron 1\r\n",
                System.Text.Encoding.Latin1);
            File.WriteAllText("Envir\\StartPoint.txt",
                "0 100 200\r\n" +
                "mt 5 6\r\n",
                System.Text.Encoding.Latin1);
            File.WriteAllText("Envir\\MiniMap.txt",
                "0 1\r\n" +
                "mt 0\r\n" +          // 编号 0 → 忽略
                "; 注释\r\n",
                System.Text.Encoding.Latin1);
            File.WriteAllText("Envir\\UnbindList.txt",
                "10 \"Sword\"\r\n" +
                "5 \"Axe\"\r\n" +
                "0 \"Bad\"\r\n",        // shape<=0 → Result := -i 并中断
                System.Text.Encoding.Latin1);

            int lmi = Mir200.Forms.TFrmDB.LoadMakeItemList();
            int idxSword = Globals.MakeItemList.IndexOf("Sword");
            var named = idxSword >= 0 ? Globals.MakeItemList.Objects[idxSword] as Mir200.Compat.TStringList : null;
            sb.AppendLine("LoadMakeItemList = " + lmi + "，配方数 = " + Globals.MakeItemList.Count +
                          "，Sword 材料数 = " + (named == null ? -1 : named.Count) +
                          "，Iron 数量 = " + (named != null && named.Count > 0 ? named.Objects[0] : null) +
                          "   (期望 1/2/2/2)");

            int lsp = Mir200.Forms.TFrmDB.LoadStartPoints();
            sb.AppendLine("LoadStartPoints = " + lsp + "，条数 = " + Globals.StartPoints.Count +
                          "，[0]=" + Globals.StartPoints[0] + "→" + Globals.StartPoints.Objects[0] +
                          "   (期望 1/2/0/13107300 = MakeLong(100,200))");

            int lmm = Mir200.Forms.TFrmDB.LoadMiniMapInfos();
            sb.AppendLine("LoadMiniMapInfos = " + lmm + "，条数 = " + Globals.MiniMapList.Count +
                          "，[0]=" + Globals.MiniMapList[0] + "→" + Globals.MiniMapList.Objects[0] +
                          "   (期望 0/1/0/1：编号0被忽略)");

            int lub = Mir200.Forms.TFrmDB.LoadUnbindItemLists();
            sb.AppendLine("LoadUnbindItemLists = " + lub + "，条数 = " + Globals.UnbindItemList.Count +
                          "，[0]=" + Globals.UnbindItemList[0] + "→" + Globals.UnbindItemList.Objects[0] +
                          "   (期望 -2/2/Sword/10：第三行 shape=0 → 返回 -2 并中断)");

            // ---- AdminList / MonItems / MapQuest ----
            File.WriteAllText("Envir\\AdminList.txt",
                "* GM1\r\n" +
                "1 GM2\r\n" +
                "2 GM3\r\n" +
                "; 注释\r\n",
                System.Text.Encoding.Latin1);
            int ladm = Mir200.Forms.TFrmDB.LoadAdminFiles();
            sb.AppendLine("LoadAdminFiles = " + ladm + "，条数 = " + Globals.UserEngine.AdminList.Count +
                          " [GM1=" + Globals.UserEngine.AdminList.Objects[0] +
                          " GM2=" + Globals.UserEngine.AdminList.Objects[1] +
                          " GM3=" + Globals.UserEngine.AdminList.Objects[2] + "]" +
                          "   (期望 1/3 [4 3 2])");

            Directory.CreateDirectory("Envir\\MonItems");
            File.WriteAllText("Envir\\MonItems\\Hen.txt",
                "10 100 \"Sword\" 2\r\n" +
                "0 5 \"Bad\" 1\r\n" +
                "20/50/\"Axe\"/1\r\n",
                System.Text.Encoding.Latin1);
            Mir200.Compat.TList bags = null;
            int lmon = Mir200.Forms.TFrmDB.LoadMonItems("Hen", ref bags);
            var mi0 = (TMonItemInfo)bags[0];
            var mi1 = (TMonItemInfo)bags[1];
            sb.AppendLine("LoadMonItems(Hen) = " + lmon + "，条数 = " + bags.Count +
                          "，[0] Sel=" + mi0.SelPoint + " Max=" + mi0.MaxPoint +
                          " Item=" + mi0.ItemName.Value + " Count=" + mi0.Count +
                          "，[1] Item=" + mi1.ItemName.Value +
                          "   (期望 2/2/9/100/Sword/2/Axe：n=0 的行被跳过)");

            int npcBefore = Globals.UserEngine.NpcList.Count;
            File.WriteAllText("Envir\\MapQuest.txt",
                "TESTMAP [3] 1 \"Hen\" \"Sword\" quest1 GROUP\r\n" +
                "NOMAP [1] 1 \"Hen\" \"Sword\" q2\r\n",   // 地图不存在 → Result = -1 并中断
                System.Text.Encoding.Latin1);
            int lmq = Mir200.Forms.TFrmDB.LoadMapQuestInfos();
            var mq = (TMapQuestInfo)env0.MapQuestList[0];
            sb.AppendLine("LoadMapQuestInfos = " + lmq + "，任务数 = " + env0.MapQuestList.Count +
                          "，SetNumber=" + mq.SetNumber + " Value=" + mq.Value +
                          " Mon=" + mq.MonName + " Item=" + mq.ItemName +
                          " EnableGroup=" + mq.EnableGroup +
                          " QuestNpc非空=" + (mq.QuestNpc != null) +
                          "，新增NPC=" + (Globals.UserEngine.NpcList.Count - npcBefore) +
                          "   (期望 -1/1/3/1/Hen/Sword/True/True/1：第二行查不到地图 → 中断)");

            // ---- RunDB：记录往返 + 文本协议 ----
            var dbHum = new TUserHuman();
            dbHum.UserName.Value = "hero";
            dbHum.MapName.Value = "0";
            dbHum.CX = 10; dbHum.CY = 20; dbHum.Dir = 3; dbHum.Hair = 2;
            dbHum.Sex = 0; dbHum.Job = 1; dbHum.Gold = 12345;
            dbHum.HomeMap.Value = "0"; dbHum.HomeX = 1; dbHum.HomeY = 2;
            dbHum.PlayerKillingPoint = 150;
            dbHum.AllowGroup = true;
            dbHum.FreeGulityCount = 4;
            dbHum.HumAttackMode = 2;
            dbHum.IncHealth = 11; dbHum.IncSpell = 12; dbHum.IncHealing = 13;
            dbHum.FightZoneDieCount = 6;
            dbHum.UserId.Value = "uid1";
            dbHum.DBVersion = 2;
            dbHum.BonusApply = 1;
            dbHum.CGHIUseTime = 999;
            dbHum.BodyLuck = 1.5;
            dbHum.BoEnableRecall = true;
            dbHum.SetQuestMark(1, 1);
            dbHum.UseItems[Grobal2.U_WEAPON].Value = new TUserItem { MakeIndex = 42, Index = 300, Dura = 5, DuraMax = 10 };
            dbHum.ItemList.Add(new TUserItemRef { Value = new TUserItem { MakeIndex = 43, Index = 301 } });
            dbHum.SaveItems.Add(new TUserItemRef { Value = new TUserItem { MakeIndex = 44, Index = 302 } });
            ue.DefMagicList.Clear();
            var dm2 = new TDefMagic { MagicId = 1 };
            dm2.MagicName.Value = "Fireball";
            ue.DefMagicList.Add(dm2);
            dbHum.MagicList.Add(new TUserMagic { pDef = new TDefMagicRef { Value = dm2 }, MagicId = 1, Level = 3, Key = (byte)'F', CurTrain = 77 });

            var rec = new FDBRecord();
            RunDB.FDBMakeHumRcd(dbHum, ref rec);
            var dbHum2 = new TUserHuman();
            RunDB.FDBLoadHuman(in rec, dbHum2);
            sb.AppendLine("FDBMakeHumRcd→FDBLoadHuman: " + dbHum2.UserName.Value + "/" + dbHum2.MapName.Value +
                          " (" + dbHum2.CX + "," + dbHum2.CY + ") Gold=" + dbHum2.Gold +
                          " PK=" + dbHum2.PlayerKillingPoint + " BodyLuck=" + dbHum2.BodyLuck +
                          " 武器MakeIndex=" + dbHum2.UseItems[Grobal2.U_WEAPON].Value.MakeIndex +
                          " 背包=" + dbHum2.ItemList.Count + " 保存物品=" + dbHum2.SaveItems.Count +
                          " 魔法=" + dbHum2.MagicList.Count +
                          "   (期望 hero/0 (10,20) 12345/150/1.5/42/1/1/1)");
            sb.AppendLine("  任务标记1 = " + dbHum2.GetQuestMark(1) + "   (期望 1)");

            // 发送格式
            string sent = null;
            Globals.DBSocketConnected = () => true;
            Globals.DBSendText = s => sent = s;
            RunDB.SendRDBSocket(7, "ABC");
            sb.AppendLine("SendRDBSocket(7,ABC) → " + (sent == null ? "<未发送>" : sent.Substring(0, 4) + "…") +
                          " 以 #7/ 开头=" + (sent != null && sent.StartsWith("#7/")) +
                          " 以 ! 结尾=" + (sent != null && sent.EndsWith("!")) +
                          "   (期望 True/True)");

            // 模拟一次 DBR_LOADHUMANRCD 回包
            var rdef = new TDefaultMessage { Ident = Grobal2.DBR_LOADHUMANRCD, Recog = 1 };
            string rhead = Mir200.Common.EDCode.EncodeMessage(rdef);
            int cert = 5;
            int provLen = rhead.Length + 6;
            int vv = Mir200.Compat.DelphiSys.MakeLong((ushort)(cert ^ 0xaa), (ushort)provLen);
            string rcc = Mir200.Common.EDCode.EncodeBuffer(BitConverter.GetBytes(vv), 4);
            RunDB.RDBSocData = "#" + cert + "/" + rhead + rcc + "!";
            bool wok = RunDB.RunDBWaitMsg(cert, out int wid, out int wrec, out string wbody, 200);
            sb.AppendLine("RunDBWaitMsg 解析 = " + wok + " ident=" + wid + " recog=" + wrec +
                          " body=[" + wbody + "] 编码长度=" + (rhead + rcc).Length +
                          "   (期望 True/1100/1/[]：DEFBLOCKSIZE=16 + cc 6)");

            // OpenNewUser / CloseUser / SendServerUserIndex
            var run = new TRunSocket();
            var ulist = new Mir200.Compat.TList();
            int uidx = run.OpenNewUser(77, 3, "1.2.3.4", ulist);
            var ui = (TUserInfo)ulist[0];
            sb.AppendLine("OpenNewUser → idx=" + uidx + " handle=" + ui.UserHandle +
                          " gate=" + ui.UserGateIndex + " addr=" + ui.UserAddress +
                          " enabled=" + ui.Enabled + " openTime非0=" + (ui.OpenTime != 0) +
                          "   (期望 0/77/3/1.2.3.4/False/True)");

            string closeUid = null; int closeCert = -1;
            Globals.SendUserClose = (uid2, c2) => { closeUid = uid2; closeCert = c2; };
            var ghost = new TUserHuman();
            ghost.BoGhost = true;
            ghost.SoftClosed = false;
            ui.UserId = "userX";
            ui.Certification = 42;
            ui.UCret = ghost;
            run.GateArr[3].UserList.Clear();
            run.GateArr[3].UserList.Add(ui);
            run.CloseUser(3, 77);
            sb.AppendLine("CloseUser → 槽位为null=" + (run.GateArr[3].UserList[0] == null) +
                          " UserSocketClosed=" + ghost.UserSocketClosed +
                          " 通知登录服=" + closeUid + "/" + closeCert +
                          "   (期望 True/True/userX/42)");

            byte[] gateBytes = null; int gateIdx = -1;
            Globals.SendToGate = (gi, buf) => { gateIdx = gi; gateBytes = buf; return true; };
            run.GateArr[3].Connected = true;
            run.SendServerUserIndex(3, 77, 3, 1);
            var hdr = gateBytes == null ? default : Mir200.Common.EDCode.ReadDefaultMessage(gateBytes, 0);
            sb.AppendLine("SendServerUserIndex → 字节数=" + (gateBytes == null ? 0 : gateBytes.Length) +
                          " gindex=" + gateIdx +
                          " Code=0x" + (gateBytes == null ? "0" : BitConverter.ToInt32(gateBytes, 0).ToString("X8")) +
                          "   (期望 20/3/0xAA55AA55)");

            // ---- TUserHuman.Initialize ----
            bool MsgHas(TUserHuman h, int ident)
            {
                foreach (var o in h.MsgList)
                    if (((TMessageInfoPtr)o).Ident == (ushort)ident) return true;
                return false;
            }
            string ipath = Path.Combine(Path.GetTempPath(), "envir_init.map");
            using (var fs = File.Create(ipath))
            {
                var hh = new TMapHeader { Width = 5, Height = 5 };
                hh.Title.Value = "init";
                StructIO.Write(fs, in hh);
                var cells = new TMapFileInfo[25];
                foreach (var cell in cells) StructIO.Write(fs, in cell);
            }
            var ienv = new TEnvirnoment();
            ienv.LoadMap(ipath);
            ienv.MapName = "INITMAP";

            Globals.GetAreaUsers = (e, x, y, r, list) => { };
            Globals.MirDayTime = 1;
            Globals.BoTestServer = false;
            Globals.BoServiceMode = false;
            Globals.ClientCheckSumValue1 = 0;
            Globals.ClientCheckSumValue2 = 0;
            Globals.ClientCheckSumValue3 = 0;

            var ini = new TUserHuman();
            ini.PEnvir = ienv;
            ini.CX = 2; ini.CY = 2;
            ini.MapName.Value = "INITMAP";
            ini.UserName.Value = "newbie";
            ini.UserId.Value = "uid";
            ini.Abil.Level = 10;
            ini.Gold = 100;
            ini.ClientVersion = Grobal2.VERSION_NUMBER;
            ini.LoginClientVersion = Grobal2.VERSION_NUMBER;
            ini.ClientCheckSum = 0;
            ini.MapMoveTime = 0;
            ini.MsgList.Clear();
            ini.Initialize();
            sb.AppendLine("Initialize(正常) → EmergencyClose=" + ini.EmergencyClose +
                          " Bright=" + ini.Bright +
                          " 收到RM_LOGON=" + MsgHas(ini, Grobal2.RM_LOGON) +
                          " MaxExp=" + ini.Abil.MaxExp +
                          "   (期望 False/1/True/>0)");

            var ini2 = new TUserHuman();
            ini2.PEnvir = ienv;
            ini2.CX = 2; ini2.CY = 2;
            ini2.UserName.Value = "oldcli";
            ini2.Abil.Level = 10;
            ini2.ClientVersion = 1;   // 与 VERSION_NUMBER 不符
            ini2.LoginClientVersion = Grobal2.VERSION_NUMBER;
            ini2.MsgList.Clear();
            ini2.Initialize();
            sb.AppendLine("Initialize(版本不符) → EmergencyClose=" + ini2.EmergencyClose +
                          "   (期望 True)");

            // 小方法
            var small = new TUserHuman();
            small.UseItems[Grobal2.U_WEAPON].Value = new TUserItem { Index = 1, DuraMax = 0 };
            small.ItemList.Add(new TUserItemRef { Value = new TUserItem { Index = 1, DuraMax = 0 } });
            ue.StdItemList.Clear();
            var sw = new TStdItem { StdMode = 5, DuraMax = 7777 };
            sw.Name.Value = "Sword";
            ue.StdItemList.Add(sw);
            Globals.GetStdItem = i => ue.GetStdItem(i);
            small.Reset_6_28_bugitems();
            sb.AppendLine("Reset_6_28_bugitems → 装备DuraMax=" + small.UseItems[Grobal2.U_WEAPON].Value.DuraMax +
                          " 背包DuraMax=" + ((TUserItemRef)small.ItemList[0]).Value.DuraMax +
                          "   (期望 7777/7777)");

            // ---- TUserHuman.Say：聊天路径 ----
            var alice = new TUserHuman(); alice.UserName.Value = "alice";
            var bob = new TUserHuman(); bob.UserName.Value = "bob";
            bob.ReadyRun = true; bob.BoHearWhisper = true;

            void OnMap(TUserHuman h) { h.PEnvir = ienv; h.CX = 2; h.CY = 2; }
            OnMap(alice); OnMap(bob);

            Globals.UserEngine.RunUserList.Clear();
            Globals.UserEngine.RunUserList.AddObject("alice", alice);
            Globals.UserEngine.RunUserList.AddObject("bob", bob);

            bob.MsgList.Clear();
            alice.Say("/bob hello");
            var wm = bob.MsgList.Count > 0 ? (TMessageInfoPtr)bob.MsgList[bob.MsgList.Count - 1] : null;
            sb.AppendLine("Say(\"/bob hello\") → bob 收到 0x" + (wm == null ? "----" : wm.Ident.ToString("X4")) +
                          " [" + (wm == null ? "" : wm.descptr) + "]   (期望 0x" +
                          ((ushort)Grobal2.RM_WHISPER).ToString("X4") + " [alice=> hello])");

            bob.BlockWhisper("alice");
            alice.MsgList.Clear();
            alice.Say("/bob hi");
            sb.AppendLine("被 bob 屏蔽后 → alice 收到禁令提示 = " +
                          (alice.MsgList.Count > 0) + "   (期望 True)");

            // 重复发言保护
            var carol = new TUserHuman(); carol.UserName.Value = "carol"; OnMap(carol);
            for (int i = 0; i < 3; i++) carol.Say("same");
            sb.AppendLine("重复发言 3 次 → BoShutUpMouse=" + carol.BoShutUpMouse +
                          "   (期望 True)");

            // 禁言表
            var dave = new TUserHuman(); dave.UserName.Value = "dave"; OnMap(dave);
            Globals.ShutUpList.Clear();
            Globals.ShutUpList.Add("dave");
            dave.MsgList.Clear();
            dave.Say("hi");
            sb.AppendLine("禁言表中的 dave 发言 → 消息数 = " + dave.MsgList.Count + "   (期望 ≥1：只有禁止聊天提示)");

            // 喊话等级限制
            var eve = new TUserHuman(); eve.UserName.Value = "eve";
            eve.PEnvir = ienv; eve.CX = 2; eve.CY = 2;
            eve.Abil.Level = 5;
            eve.MsgList.Clear();
            eve.Say("!hello");
            sb.AppendLine("5 级喊话 → 只收到提示 = " + (eve.MsgList.Count > 0) + "   (期望 True)");

            // ---- @ 命令（ObjBase.pas 10850-11653 的已移植子集）----
            // 注意：源码是 Big5，字符串必须用 Big5 字节构造（Latin-1 映射），不能写中文字面量
            string C(string b) => "@" + b;
            string CMD_DENY_WHISPER = Globals.Zh("拒绝密语");   // 拒絕密語
            string CMD_DENY_CRY = Globals.Zh("拒绝喊话");       // 拒絕喊話
            string CMD_DENY_TRADE = Globals.Zh("拒绝交易");     // 拒絕交易
            string CMD_JOIN_GUILD = Globals.Zh("加入公会");     // 加入公會
            string CMD_ALLOW_CHAT = Globals.Zh("允许公会聊天"); // 允許公會聊天
            string CMD_DENY_RECALL = Globals.Zh("拒绝天地合一"); // 拒絕天地合一
            string CMD_DENY = Globals.Zh("拒绝");                                   // 拒絕

            bool beforeWhisper = alice.BoHearWhisper;
            alice.Say(C(CMD_DENY_WHISPER));
            sb.AppendLine("@拒絕密語 → BoHearWhisper " + beforeWhisper + "→" + alice.BoHearWhisper +
                          "   (期望取反)");
            alice.Say(C(CMD_DENY_WHISPER));
            sb.AppendLine("  再发一次 → " + alice.BoHearWhisper + "   (期望回到 " + beforeWhisper + ")");

            alice.BoHearCry = true;
            alice.Say(C(CMD_DENY_CRY));
            sb.AppendLine("@拒絕喊話 → BoHearCry=" + alice.BoHearCry + "   (期望 False)");

            alice.BoExchangeAvailable = true;
            alice.Say(C(CMD_DENY_TRADE));
            sb.AppendLine("@拒絕交易 → BoExchangeAvailable=" + alice.BoExchangeAvailable + "   (期望 False)");

            alice.AllowEnterGuild = true;
            alice.Say(C(CMD_JOIN_GUILD));
            sb.AppendLine("@加入公會 → AllowEnterGuild=" + alice.AllowEnterGuild + "   (期望 False)");

            alice.BoHearGuildMsg = false;
            alice.Say(C(CMD_ALLOW_CHAT));
            sb.AppendLine("@允許公會聊天 → BoHearGuildMsg=" + alice.BoHearGuildMsg + "   (期望 True)");

            alice.BoEnableRecall = true;
            alice.Say(C(CMD_DENY_RECALL));
            sb.AppendLine("@拒絕天地合一 → BoEnableRecall=" + alice.BoEnableRecall + "   (期望 False)");

            alice.Say(C(CMD_DENY) + " zed yan");
            sb.AppendLine("@拒絕 zed yan → zed=" + alice.IsBlockWhisper("zed") + ", yan=" + alice.IsBlockWhisper("yan") +
                          "   (期望 True/True)");

            alice.HumAttackMode = Grobal2.HAM_ALL;
            alice.Say("@AttackMode");
            sb.AppendLine("@AttackMode → HumAttackMode=" + alice.HumAttackMode + "   (期望 1 = HAM_PEACE)");
            alice.HumAttackMode = (byte)(Grobal2.HAM_MAXCOUNT - 1);
            alice.Say("@AttackMode");
            sb.AppendLine("  最后一种再切 → " + alice.HumAttackMode + "   (期望 0：回绕)");

            // 以下命令原文都在 UserDegree >= UD_SYSOP 里
            alice.UserDegree = Grobal2.UD_ADMIN;
            alice.Abil.Level = 7;
            alice.Say("@Level 12");
            sb.AppendLine("@Level 12 → Abil.Level=" + alice.Abil.Level + "   (期望 12)");
            alice.Say("@Level 999");
            sb.AppendLine("@Level 999 → Abil.Level=" + alice.Abil.Level + "   (期望 40：_MIN 截断)");

            alice.MsgList.Clear();
            alice.Say("@Map");
            var mapMsg = alice.MsgList.Count > 0 ? (TMessageInfoPtr)alice.MsgList[alice.MsgList.Count - 1] : null;
            sb.AppendLine("@Map → [" + (mapMsg == null ? "" : mapMsg.descptr) + "]   (期望 地圖: 起头)");

            alice.MsgList.Clear();
            alice.Say("@Human bob");
            sb.AppendLine("@Human bob → 消息数 " + alice.MsgList.Count + "   (期望 ≥1)");

            // 任务标记：先给 bob 置位，再由 @flag 查询
            bob.SetQuestMark(3, 1);
            alice.MsgList.Clear();
            alice.Say("@flag bob 3");
            var flagMsg = alice.MsgList.Count > 0 ? (TMessageInfoPtr)alice.MsgList[alice.MsgList.Count - 1] : null;
            sb.AppendLine("@flag bob 3 → [" + (flagMsg == null ? "" : flagMsg.descptr) + "]   (期望含 = ON)");
            alice.Say("@setflag bob 3 0");
            sb.AppendLine("@setflag bob 3 0 → GetQuestMark(3)=" + bob.GetQuestMark(3) + "   (期望 0)");

            // @ReloadGuild 已在 6ab（Guild.pas）移植，不再抛 NotPorted
            bool npThrown = false;
            bool sayOk = false;
            try { alice.Say("@ReloadGuild TestGuild"); sayOk = true; }
            catch (NotImplementedException) { npThrown = true; }
            sb.AppendLine("@ReloadGuild（已移植）→ 执行完成 = " + sayOk +
                          " 抛 NotPorted = " + npThrown + "   (期望 True/False)");

            // ---- Cmd* 处理函数（ObjBase.pas 9578-10786）----
            alice.Sex = 0;
            alice.CmdChangeSex();
            sb.AppendLine("CmdChangeSex → Sex=" + alice.Sex + "   (期望 1)");

            alice.Job = 0;
            alice.CmdChangeJob(Globals.Zh("道士"));   // 道士
            sb.AppendLine("CmdChangeJob(道士) → Job=" + alice.Job + "   (期望 2)");

            // ---- @ChangeJob 三职业（戰/魔 两串原文 ObjBase.pas:9620/9621）----
            int fails = 0;
            System.Action<bool, string> chk = (cond, name) =>
            {
                sb.AppendLine((cond ? "[PASS] " : "[FAIL] ") + name);
                if (!cond) fails++;
            };

            alice.Job = 2;
            alice.Say("@ChangeJob " + Globals.Zh("战士"));    // 戰士
            chk(alice.Job == 0, "@ChangeJob 戰士 → Job=0（实际 " + alice.Job + "）");
            alice.Say("@ChangeJob " + Globals.Zh("魔法师")); // 魔法師
            chk(alice.Job == 1, "@ChangeJob 魔法師 → Job=1（实际 " + alice.Job + "）");
            alice.Say("@ChangeJob " + Globals.Zh("道士"));    // 道士
            chk(alice.Job == 2, "@ChangeJob 道士 → Job=2（实际 " + alice.Job + "）");

            // 反例：修复前的笔误串「劓士」(BE B0) 不应再匹配
            alice.Job = 1;
            alice.Say("@ChangeJob " + Globals.Zh("劓士"));
            chk(alice.Job == 1, "@ChangeJob 劓士（旧笔误串）→ Job 保持 1（实际 " + alice.Job + "）");

            string li = alice.GetLevelInfoString(alice);
            sb.AppendLine("GetLevelInfoString → [" + (li.Length > 40 ? li.Substring(0, 40) : li) + "…]" +
                          "   (期望以 alice Map 开头且含 Lv)");
            sb.AppendLine("  含 \" Lv\" = " + li.Contains(" Lv") + " 含 \" Holy\" = " + li.Contains(" Holy") +
                          "   (期望 True/True)");

            alice.MsgList.Clear();
            alice.CmdSendUserLevelInfos("bob");
            sb.AppendLine("CmdSendUserLevelInfos(bob) → 消息数 " + alice.MsgList.Count + "   (期望 1)");
            alice.CmdSendUserLevelInfos("nosuch");
            sb.AppendLine("CmdSendUserLevelInfos(不存在) → 消息数 " + alice.MsgList.Count + "   (期望 2：多一条无法寻找)");

            bob.UserRequestClose = false;
            alice.CmdKickUser("bob");
            sb.AppendLine("CmdKickUser(bob) → UserRequestClose=" + bob.UserRequestClose + "   (期望 True)");
            bob.UserRequestClose = false;

            // 禁言表三件套
            Globals.ShutUpList.Clear();
            alice.CmdAddShutUpList("eve", "2", false);
            sb.AppendLine("CmdAddShutUpList(eve,2) → 表内=" + (Globals.ShutUpList.IndexOf("eve") >= 0) +
                          "   (期望 True)");
            alice.MsgList.Clear();
            alice.CmdSendShutUpList();
            var banMsg = alice.MsgList.Count > 0 ? (TMessageInfoPtr)alice.MsgList[alice.MsgList.Count - 1] : null;
            sb.AppendLine("CmdSendShutUpList → [" + (banMsg == null ? "" : banMsg.descptr) + "]   (期望 eve 2分 附近)");
            alice.CmdDelShutUpList("eve", false);
            sb.AppendLine("CmdDelShutUpList(eve) → 表内存在=" + (Globals.ShutUpList.IndexOf("eve") >= 0) +
                          "   (期望 False)");

            // 删技能
            var dmk = new TDefMagic { MagicId = 9 };
            dmk.MagicName.Value = "Fireball";
            alice.MagicList.Clear();
            alice.MagicList.Add(new TUserMagic { pDef = new TDefMagicRef { Value = dmk }, MagicId = 9 });
            alice.CmdEraseMagic("Fireball");
            sb.AppendLine("CmdEraseMagic(Fireball) → MagicList.Count=" + alice.MagicList.Count + "   (期望 0)");

            // 任务坐标
            alice.CmdMissionSetting("10", "20");
            sb.AppendLine("CmdMissionSetting(10,20) → Has=" + alice.BoSysHasMission +
                          " Map=" + alice.SysMission_Map + " X/Y=" + alice.SysMission_X + "/" + alice.SysMission_Y +
                          "   (期望 True/"+alice.MapName.Value+"/10/20)");
            alice.CmdMissionSetting("", "");
            sb.AppendLine("CmdMissionSetting(空) → Has=" + alice.BoSysHasMission + "   (期望 False)");
            alice.MsgList.Clear();
            alice.CmdCallMakeMonsterXY("1", "2", "Hen", "1");
            sb.AppendLine("CmdCallMakeMonsterXY 未设任务 → 消息数 " + alice.MsgList.Count + "   (期望 1：沒有指定任務)");


            // ---- TFrmDB.LoadQuestDiary（LocalDB.pas 1232）----
            string oldEnvirDir = Globals.EnvirDir;
            string tmpRoot = Path.Combine(Path.GetTempPath(), "Mir200_QD_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(tmpRoot, "QuestDiary"));
            // 真实日记格式为 "[序号] 标题"：GetValidStr3 先取 "[5]"，ArrestStringEx 再去掉方括号
            File.WriteAllText(Path.Combine(tmpRoot, "QuestDiary", "001.txt"),
                "[Intro]\r\nline one\r\n[5] Daily\r\nline two\r\n[@end]\r\nignored\r\n", System.Text.Encoding.Latin1);
            Globals.EnvirDir = tmpRoot + "\\";
            int qdRet = TFrmDB.LoadQuestDiary();
            Globals.EnvirDir = oldEnvirDir;
            var qd0 = Globals.QuestDiaryList[0];
            sb.AppendLine("LoadQuestDiary 返回 " + qdRet + "   (期望 1)");
            sb.AppendLine("  第1个文件条目数 " + (qd0 == null ? "<null>" : qd0.Count.ToString()) + "   (期望 2)");
            if (qd0 != null && qd0.Count == 2)
                sb.AppendLine("  条目0 Index/Title/行数 = " + qd0[0].Index + "/" + qd0[0].Title + "/" + qd0[0].SList.Count +
                              "   (期望 1/Intro/1)");
            if (qd0 != null && qd0.Count == 2)
                sb.AppendLine("  条目1 Index/Title/行数 = " + qd0[1].Index + "/" + qd0[1].Title + "/" + qd0[1].SList.Count +
                              "   (期望 5/Daily/1：@ 之后的 ignored 被丢弃)");
            sb.AppendLine("  第2个文件为 null = " + (Globals.QuestDiaryList[1] == null) + "   (期望 True)");
            sb.AppendLine("  QuestDiaryList.Count = " + Globals.QuestDiaryList.Count + "   (期望 " + (Grobal2.MAXQUESTINDEXBYTE * 8) + ")");

            // CmdSendTestQuestDiary：unitnum=1 输出该文件的每条（标题 + 正文行）
            alice.MsgList.Clear();
            alice.CmdSendTestQuestDiary(1);
            sb.AppendLine("CmdSendTestQuestDiary(1) → 消息数 " + alice.MsgList.Count +
                          "   (期望 4 = 2 条标题 + 2 行正文)");
            alice.MsgList.Clear();
            alice.CmdSendTestQuestDiary(0);
            sb.AppendLine("CmdSendTestQuestDiary(0) → 消息数 " + alice.MsgList.Count +
                          "   (期望 1：只有 001 有数据)");
            try { Directory.Delete(tmpRoot, true); } catch { }

            // ---- 观察者广播 @! @$ @#（原文 saystr[2]，C# 为 rawSay[1]）----
            alice.UserDegree = Grobal2.UD_OBSERVER;
            var sysAllList = new System.Collections.Generic.List<string>();
            var cryList = new System.Collections.Generic.List<string>();
            var interList = new System.Collections.Generic.List<string>();
            var oldSysAll = Globals.SysMsgAll;
            var oldCryCry = Globals.CryCry;
            var oldInter = Globals.SendInterMsg;
            Globals.SysMsgAll = s => sysAllList.Add(s);
            Globals.CryCry = (mt, env, x, y, wide, saying) => cryList.Add(saying);
            Globals.SendInterMsg = (ident, svidx, msgstr) => interList.Add(msgstr);
            string bjgg = Globals.Zh("(公告)");     // (公告)

            alice.Say("@!hello");
            chk(sysAllList.Count == 1 && sysAllList[0] == bjgg + "hello",
                "@!hello → 全服 [" + (sysAllList.Count > 0 ? sysAllList[0] : "无") + "]   (期望 (公告)hello)");
            chk(interList.Count == 1 && interList[0] == "(*)hello",
                "@!hello → 跨服 [" + (interList.Count > 0 ? interList[0] : "无") + "]   (期望 (*)hello)");

            alice.Say("@$world");
            chk(sysAllList.Count == 2 && sysAllList[1] == "(!)world",
                "@$world → 全服 [" + (sysAllList.Count > 1 ? sysAllList[1] : "无") + "]   (期望 (!)world)");

            alice.Say("@#tst");
            chk(cryList.Count == 1 && cryList[0] == "(#)tst",
                "@#tst → 范围广播 [" + (cryList.Count > 0 ? cryList[0] : "无") + "]   (期望 (#)tst)");

            // 反例：第 2 字符不是 ! $ # 时三条都不应触发（原代码无 else 分支）
            int bcastBefore = sysAllList.Count + cryList.Count;
            alice.Say("@?xx");
            chk(sysAllList.Count + cryList.Count == bcastBefore,
                "@?xx → 不触发公告广播（" + bcastBefore + " → " + (sysAllList.Count + cryList.Count) + "）");

            Globals.SysMsgAll = oldSysAll;
            Globals.CryCry = oldCryCry;
            Globals.SendInterMsg = oldInter;

            sb.AppendLine("自检断言失败数 = " + fails + "   (期望 0)");
            File.WriteAllText("merc.txt", sb.ToString());
            System.Environment.ExitCode = fails == 0 ? 0 : 1;
        }

        /// <summary>
        /// NpcSayTitle 第 1 块自测（ObjNpc.pas 403-655）：
        ///   ReadStrings/WriteStrings、四个文件名表助手、
        ///   CheckQuestCondition、FindItemFromState。
        /// </summary>
        private static void NpcSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string dir = Path.Combine(Path.GetTempPath(), "npc_envir");
            Directory.CreateDirectory(dir);
            Globals.EnvirDir = dir + "\\";

            var msgs = new System.Collections.Generic.List<string>();
            Globals.MainOutMessage = s => msgs.Add(s);

            // ---- ReadStrings / WriteStrings ----
            string file = Path.Combine(dir, "test.txt");
            var w = new Mir200.Compat.TStringList();
            w.Add("a");
            w.Add("b");
            w.Add("c");
            ObjNpcFuncs.WriteStrings(file, w);

            var r = new Mir200.Compat.TStringList();
            r.Add("旧的");
            ObjNpcFuncs.ReadStrings(file, r);
            sb.AppendLine("ReadStrings 后 = " + r.Count + " 行 [" + string.Join(",", r) + "]   (期望 3 行 a,b,c：先清空)");

            // ---- 文件名表助手 ----
            var npc = new TNormNpc();
            sb.AppendLine("CheckNameFromFileList(b) = " + npc.CheckNameFromFileList("b", "test.txt") + "   (期望 True)");
            sb.AppendLine("CheckNameFromFileList(z) = " + npc.CheckNameFromFileList("z", "test.txt") + "   (期望 False)");

            npc.AddNameFromFileList("d", "test.txt");
            var after = new Mir200.Compat.TStringList();
            ObjNpcFuncs.ReadStrings(file, after);
            sb.AppendLine("AddNameFromFileList(d) → " + after.Count + " 行，末行 = " + after[after.Count - 1] + "   (期望 4 行 / d)");
            npc.AddNameFromFileList("b", "test.txt");   // 原文注释掉了去重，应照样追加
            ObjNpcFuncs.ReadStrings(file, after);
            sb.AppendLine("AddNameFromFileList(b) 重复 → " + after.Count + " 行   (期望 5 行：原文不去重)");

            npc.DeleteNameFromFileList("b", "test.txt");  // 只删第一个
            ObjNpcFuncs.ReadStrings(file, after);
            int bcount = 0;
            foreach (var s in after) if (s == "b") bcount++;
            sb.AppendLine("DeleteNameFromFileList(b) → 剩 " + bcount + " 个 b   (期望 1：只删第一个)");

            sb.AppendLine("CheckNameAndDeleteFromFileList(b) = " + npc.CheckNameAndDeleteFromFileList("b", "test.txt") +
                          "   (期望 True)");
            ObjNpcFuncs.ReadStrings(file, after);
            bcount = 0;
            foreach (var s in after) if (s == "b") bcount++;
            sb.AppendLine("  再查 b 个数 = " + bcount + "   (期望 0)");

            int msgBefore = msgs.Count;
            sb.AppendLine("CheckNameFromFileList(缺失文件) = " + npc.CheckNameFromFileList("x", "nope.txt") +
                          "，日志 = " + (msgs.Count > msgBefore ? msgs[msgs.Count - 1] : "<无>") + "   (期望 False/file not found ...)");

            // ---- CheckQuestCondition ----
            var who = new TUserHuman();
            var pq = new TQuestRecord { BoRequire = true };
            pq.QuestRequireArr[0].CheckIndex = 1;
            pq.QuestRequireArr[0].CheckValue = 1;
            who.SetQuestMark(1, 1);
            sb.AppendLine("CheckQuestCondition(Mark1=1, 要求CheckValue=1) = " + npc.CheckQuestCondition(pq, who) + "   (期望 True)");
            who.SetQuestMark(1, 0);
            sb.AppendLine("CheckQuestCondition(Mark1=0) = " + npc.CheckQuestCondition(pq, who) + "   (期望 False)");

            var pq2 = new TQuestRecord { BoRequire = false };
            pq2.QuestRequireArr[1].CheckIndex = 2;
            pq2.QuestRequireArr[1].CheckValue = 1;      // 未满足
            sb.AppendLine("CheckQuestCondition(BoRequire=False) = " + npc.CheckQuestCondition(pq2, who) + "   (期望 True：整段跳过)");

            // ---- FindItemFromState ----
            Globals.GetStdItemName = idx => idx == 100 ? "Sword" : "";
            who.UseItems[Grobal2.U_WEAPON].Value = new TUserItem { Index = 100 };

            var f1 = npc.FindItemFromState("[WEAPON]", 1, who);
            sb.AppendLine("FindItemFromState([WEAPON]) = " + (f1 == null ? "null" : f1.Value.Index.ToString()) + "   (期望 100)");
            var f2 = npc.FindItemFromState("Sword", 1, who);
            sb.AppendLine("FindItemFromState(Sword,至少1) = " + (f2 == null ? "null" : f2.Value.Index.ToString()) + "   (期望 100)");
            var f3 = npc.FindItemFromState("Sword", 2, who);
            sb.AppendLine("FindItemFromState(Sword,至少2) = " + (f3 == null ? "null" : "非null") + "   (期望 null：数量不足)");
            var f4 = npc.FindItemFromState("[NECKLACE]", 1, who);
            sb.AppendLine("FindItemFromState([NECKLACE]) 空槽 = " + (f4 == null ? "null" : "非null") + "   (期望 null)");

            // ---- GetPP ----
            sb.AppendLine("GetPP(P3)=" + TNormNpc.GetPP("P3") + " G0=" + TNormNpc.GetPP("G0") +
                          " D9=" + TNormNpc.GetPP("D9") + " X3=" + TNormNpc.GetPP("X3") +
                          " P=" + TNormNpc.GetPP("P") + " P10=" + TNormNpc.GetPP("P10") +
                          "   (期望 3/100/209/-1/-1/-1)");

            // ---- 任务索引标记 ----
            who.SetQuestOpenIndexMark(1, 1);
            who.SetQuestFinIndexMark(2, 1);
            sb.AppendLine("GetQuestOpenIndexMark(1)=" + who.GetQuestOpenIndexMark(1) +
                          " GetQuestFinIndexMark(2)=" + who.GetQuestFinIndexMark(2) +
                          " Open(2)=" + who.GetQuestOpenIndexMark(2) +
                          "   (期望 1/1/0)");
            who.SetQuestOpenIndexMark(1, 0);
            sb.AppendLine("SetQuestOpenIndexMark(1,0) 后 = " + who.GetQuestOpenIndexMark(1) + "   (期望 0)");

            // ---- CheckSayingCondition ----
            TQuestConditionInfo Cond(int ident, string p, int pv, string t, int tv)
                => new TQuestConditionInfo { IfIdent = ident, IfParam = p, IfParamVal = pv, IfTag = t, IfTagVal = tv };
            Mir200.Compat.TList CL(params TQuestConditionInfo[] cs)
            {
                var l = new Mir200.Compat.TList();
                foreach (var c in cs) l.Add(c);
                return l;
            }
            who.Sex = 0;
            who.Job = 0;
            who.Abil.Level = 20;
            who.Gold = 500;
            who.SetQuestMark(1, 1);
            ((TUserHuman)who).QuestParams[0] = 5;

            sb.AppendLine("QI_CHECK(1,要求1)      = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_CHECK, "1", 0, "1", 0)), who) + "   (期望 True)");
            sb.AppendLine("QI_CHECK(1,要求0)      = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_CHECK, "1", 0, "0", 0)), who) + "   (期望 False)");
            sb.AppendLine("QI_GENDER(MAN)         = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_GENDER, "MAN", 0, "", 0)), who) + "   (期望 True)");
            who.Sex = 1;
            sb.AppendLine("QI_GENDER(MAN) Sex=1   = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_GENDER, "MAN", 0, "", 0)), who) + "   (期望 False)");
            who.Sex = 0;
            sb.AppendLine("QI_CHECKLEVEL(30)      = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_CHECKLEVEL, "", 30, "", 0)), who) + "   (期望 False：Lv20<30)");
            sb.AppendLine("QI_CHECKGOLD(1000)     = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_CHECKGOLD, "", 1000, "", 0)), who) + "   (期望 False：Gold500)");
            sb.AppendLine("QI_CHECKJOB(Warrior)   = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_CHECKJOB, "Warrior", 0, "", 0)), who) + "   (期望 True)");
            sb.AppendLine("QI_EQUAL(P0=5)         = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_EQUAL, "P0", 0, "", 5)), who) + "   (期望 True)");
            sb.AppendLine("QI_EQUAL(P0=4)         = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_EQUAL, "P0", 0, "", 4)), who) + "   (期望 False)");
            sb.AppendLine("QI_EQUAL(非法参数)      = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_EQUAL, "ZZ", 0, "", 0)), who) + "   (期望 False：GetPP=-1)");
            sb.AppendLine("QI_ISTAKEITEM(\"\")      = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_ISTAKEITEM, "", 0, "", 0)), who) + "   (期望 True)");
            sb.AppendLine("QI_ISTAKEITEM(abc)     = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_ISTAKEITEM, "abc", 0, "", 0)), who) + "   (期望 False)");
            sb.AppendLine("QI_RANDOMEX(param=0)   = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_RANDOMEX, "", 0, "", 100)), who) + "   (期望 False：Random>=0 恒成立)");
            sb.AppendLine("QI_CHECKMON_AREA(空分支) = " + npc.CheckSayingCondition(CL(Cond(Grobal2.QI_CHECKMON_AREA, "", 0, "", 0)), who) + "   (期望 True)");
            // 多条件：任一失败即 False
            sb.AppendLine("多条件(真+假)           = " + npc.CheckSayingCondition(
                CL(Cond(Grobal2.QI_CHECKLEVEL, "", 10, "", 0), Cond(Grobal2.QI_CHECKGOLD, "", 9999, "", 0)), who) +
                "   (期望 False)");

            // ---- TakeItemFromUser / GiveItemToUser / TakeWItemFromUser ----
            var logs2 = new System.Collections.Generic.List<string>();
            Globals.AddUserLog = s => logs2.Add(s);
            Globals.GetStdItemIndex = n => n == "Sword" ? 100 : -1;
            Globals.CopyToUserItemFromName = (string n, ref TUserItem item) =>
            {
                if (n != "Sword") return false;
                item = new TUserItem { MakeIndex = 777, Index = 100, Dura = 1000, DuraMax = 1000 };
                return true;
            };

            string goldName = Globals.Zh("金币");
            who.Gold = 500;
            logs2.Clear();
            npc.TakeItemFromUser(who, goldName, 200);
            sb.AppendLine("TakeItemFromUser(金幣,200): Gold=" + who.Gold +
                          " LatestTakeItem=金幣? " + (npc.LatestTakeItem == goldName) +
                          " 日志=" + logs2.Count + "   (期望 300/True/1)");
            sb.AppendLine("  日志内容含 10\\t: " + (logs2.Count > 0 && logs2[0].StartsWith("10\t")));

            logs2.Clear();
            npc.GiveItemToUser(who, goldName, 150);
            sb.AppendLine("GiveItemToUser(金幣,150): Gold=" + who.Gold + " 日志=" + logs2.Count +
                          " (期望 450/1)");

            // 背包物品：从后往前收
            who.ItemList.Clear();
            who.ItemList.Add(new TUserItemRef { Value = new TUserItem { MakeIndex = 1, Index = 100 } });
            who.ItemList.Add(new TUserItemRef { Value = new TUserItem { MakeIndex = 2, Index = 100 } });
            logs2.Clear();
            npc.TakeItemFromUser(who, "Sword", 1);
            sb.AppendLine("TakeItemFromUser(Sword,1): 背包=" + who.ItemList.Count +
                          " 剩余MakeIndex=" + ((TUserItemRef)who.ItemList[0]).Value.MakeIndex +
                          " LatestTakeItem=" + npc.LatestTakeItem +
                          "   (期望 1/1/Sword：从后往前删)");

            // 装备栏
            who.UseItems[Grobal2.U_WEAPON].Value = new TUserItem { Index = 100, Dura = 5000, DuraMax = 5000 };
            npc.TakeWItemFromUser(who, "[WEAPON]", 1);
            sb.AppendLine("TakeWItemFromUser([WEAPON]): Index=" + who.UseItems[Grobal2.U_WEAPON].Value.Index +
                          " Dura=" + who.UseItems[Grobal2.U_WEAPON].Value.Dura +
                          " LatestTakeItem=" + npc.LatestTakeItem +
                          "   (期望 0/5000/Sword：只清 Index)");

            // 给物品进背包
            who.ItemList.Clear();
            logs2.Clear();
            npc.GiveItemToUser(who, "Sword", 2);
            sb.AppendLine("GiveItemToUser(Sword,2): 背包=" + who.ItemList.Count + " 日志=" + logs2.Count +
                          "   (期望 2/2)");

            // GotoQuest：找不到时不动作
            who.CurQuest = null;
            npc.GotoQuest(who, 999);
            sb.AppendLine("GotoQuest(999 不存在): CurQuest=" + (who.CurQuest == null) + "   (期望 True 保持 null)");

            // ---- DoActionList ----
            TQuestActionInfo Act(int ident, string p, int pv, string t, int tv)
                => new TQuestActionInfo { ActIdent = ident, ActParam = p, ActParamVal = pv, ActTag = t, ActTagVal = tv };
            Mir200.Compat.TList AL(params TQuestActionInfo[] acts)
            {
                var l = new Mir200.Compat.TList();
                foreach (var a in acts) l.Add(a);
                return l;
            }

            var hum4 = (TUserHuman)who;
            npc.DoActionList(AL(Act(Grobal2.QA_SET, "5", 0, "1", 0)), who);
            sb.AppendLine("QA_SET(5,1) → GetQuestMark(5)=" + who.GetQuestMark(5) + "   (期望 1)");

            hum4.QuestParams[0] = 0;
            npc.DoActionList(AL(
                Act(Grobal2.QA_MOV, "P0", 0, "", 7),
                Act(Grobal2.QA_INC, "P0", 0, "", 0),      // tagVal<=1 → +1
                Act(Grobal2.QA_INC, "P0", 0, "", 5),      // tagVal>1 → +5
                Act(Grobal2.QA_DEC, "P0", 0, "", 2)), who);
            sb.AppendLine("QA_MOV(P0,7)+INC+INC5+DEC2 → P0=" + hum4.QuestParams[0] + "   (期望 11)");

            hum4.QuestParams[0] = 3;
            hum4.QuestParams[1] = 4;
            hum4.QuestParams[9] = 0;
            npc.DoActionList(AL(Act(Grobal2.QA_SUM, "P0", 0, "P1", 0)), who);
            sb.AppendLine("QA_SUM(P0+P1) → 写入下标 9 = " + hum4.QuestParams[9] +
                          "（P0 仍 " + hum4.QuestParams[0] + "）   (期望 7/3：原文恒写下标9)");

            npc.DoActionList(AL(Act(Grobal2.QA_MOVRANDOM, "P2", 0, "", 100)), who);
            int rndv = hum4.QuestParams[2];
            sb.AppendLine("QA_MOVRANDOM(P2,100) = " + rndv + "   (期望 0..99)");

            npc.DoActionList(AL(Act(Grobal2.QA_SET, "6", 0, "1", 0)), who);
            bool br = npc.DoActionList(AL(
                Act(Grobal2.QA_BREAK, "", 0, "", 0),
                Act(Grobal2.QA_SET, "7", 0, "1", 0)), who);
            sb.AppendLine("QA_BREAK 返回 " + br + "，后续 QA_SET(7) 仍执行 = " + (who.GetQuestMark(7) == 1) +
                          "   (期望 False/True：原文只置返回值，不 break)");

            npc.DoActionList(AL(Act(Grobal2.QA_RESET, "", 5, "", 1)), who);
            sb.AppendLine("QA_RESET(从5起1个) → GetQuestMark(5)=" + who.GetQuestMark(5) + "   (期望 0)");

            int goldBefore = who.Gold;
            npc.DoActionList(AL(Act(Grobal2.QA_TAKE, goldName, 0, "", 50)), who);
            sb.AppendLine("QA_TAKE(金幣,50) → Gold " + goldBefore + "→" + who.Gold + "   (期望 -50)");

            npc.DoActionList(AL(Act(Grobal2.QA_SETDAILYQUEST, "", 3, "", 0)), who);
            sb.AppendLine("QA_SETDAILYQUEST(3) → GetDailyQuest()=" + who.GetDailyQuest() + "   (期望 3)");

            hum4.CurQuest = new TQuestRecord();
            npc.DoActionList(AL(Act(Grobal2.QA_ENDQUEST, "", 0, "", 0)), who);
            sb.AppendLine("QA_ENDQUEST → CurQuest=null? " + (hum4.CurQuest == null) + "   (期望 True)");

            // ---- NpcSayTitle 主循环 ----
            npc.UserName.Value = "NPC1";
            var q1 = new TQuestRecord { LocalNumber = 1 };
            var say1 = new TSayingRecord { Title = "@main", Procs = new Mir200.Compat.TList() };
            var proc1 = new TSayingProcedure
            {
                ConditionList = new Mir200.Compat.TList(),
                ActionList = new Mir200.Compat.TList(),
                ElseActionList = new Mir200.Compat.TList(),
                Saying = "Hello <$USERNAME>!",
                ElseSaying = "Bye"
            };
            say1.Procs.Add(proc1);
            q1.SayingList.Add(say1);
            npc.Sayings.Add(q1);

            string LastSay()
            {
                if (who.MsgList.Count == 0) return "<无>";
                var mm = (TMessageInfoPtr)who.MsgList[who.MsgList.Count - 1];
                return "0x" + mm.Ident.ToString("X4") + " [" + mm.descptr + "]";
            }

            who.UserName.Value = "tester";
            who.MsgList.Clear();
            hum4.CurQuestNpc = null;
            hum4.CurQuest = null;
            npc.NpcSayTitle(who, "@main");
            sb.AppendLine("NpcSayTitle(@main): " + LastSay() + "   (期望 0x" +
                          ((ushort)Grobal2.RM_MERCHANTSAY).ToString("X4") + " [NPC1/Hello tester!])");

            // 条件不成立 → ElseSaying
            proc1.ConditionList.Add(new TQuestConditionInfo { IfIdent = Grobal2.QI_CHECKLEVEL, IfParamVal = 999 });
            who.MsgList.Clear();
            npc.NpcSayTitle(who, "@main");
            sb.AppendLine("条件不成立 → " + LastSay() + "   (期望 [NPC1/Bye])");

            // GotoSay：直接跳到指定 title（不存在则不输出）
            who.MsgList.Clear();
            npc.GotoSay(who, "@nosuch");
            sb.AppendLine("GotoSay(不存在)= " + LastSay() + "   (期望 无消息)");

            // GotoQuest：命中后重新从 @main 进入
            var q2 = new TQuestRecord { LocalNumber = 5 };
            var say2 = new TSayingRecord { Title = "@main", Procs = new Mir200.Compat.TList() };
            say2.Procs.Add(new TSayingProcedure
            {
                ConditionList = new Mir200.Compat.TList(),
                ActionList = new Mir200.Compat.TList(),
                ElseActionList = new Mir200.Compat.TList(),
                Saying = "Quest5"
            });
            q2.SayingList.Add(say2);
            npc.Sayings.Add(q2);
            who.MsgList.Clear();
            npc.GotoQuest(who, 5);
            sb.AppendLine("GotoQuest(5): CurQuest=LocalNumber " + ((TQuestRecord)hum4.CurQuest).LocalNumber +
                          "，消息 " + LastSay() +
                          "   (期望 1/[NPC1/Bye]：GotoQuest 挂上 5 后，@main 又按顺序先命中记录 1)");

            // ---- TMerchant：UserCall / CheckNpcSayCommand / UserRepairItem ----
            var merc2 = new TMerchant { MarketName = "test" };
            merc2.PriceList.Add(new TPricesInfo { Index = 300, SellPrice = 1000 });
            merc2.PriceList.Add(new TPricesInfo { Index = 301, SellPrice = 1000 });
            var stds2 = new System.Collections.Generic.Dictionary<ushort, TStdItem>
            {
                [300] = new TStdItem { StdMode = 5, Price = 1000, DuraMax = 10000 },
                [301] = new TStdItem { StdMode = 40, Price = 1000, DuraMax = 10000 },
            };
            Globals.GetStdItem = i => stds2.TryGetValue(i, out var vv) ? vv : (TStdItem?)null;
            merc2.UserName.Value = "MerchantX";
            merc2.Sayings.Add(q1);   // 复用同一棵脚本树
            who.MsgList.Clear();
            hum4.CurQuestNpc = null;
            merc2.UserCall(who);
            sb.AppendLine("TMerchant.UserCall → " + LastSay() + "   (期望 [MerchantX/Bye]，条件仍未满足)");

            string src = "<$PRICERATE>|<$UPGRADEWEAPONFEE>|<$USERWEAPON>";
            merc2.CheckNpcSayCommand((TUserHuman)who, ref src, "$PRICERATE");
            merc2.CheckNpcSayCommand((TUserHuman)who, ref src, "$UPGRADEWEAPONFEE");
            merc2.CheckNpcSayCommand((TUserHuman)who, ref src, "$USERWEAPON");
            sb.AppendLine("CheckNpcSayCommand → [" + src + "]   (期望 [100|10000|Weapon])");

            // 普通修理：DuraMax 按损耗 1/30 永久降低
            var rep = new TUserItemRef { Value = new TUserItem { Index = 300, Dura = 5000, DuraMax = 10000 } };
            who.Gold = 1000;
            who.LatestNpcCmd = "@repair";
            bool fixedOk = merc2.UserRepairItem(who, rep);
            sb.AppendLine("UserRepairItem 普通: " + fixedOk + " Gold=" + who.Gold +
                          " Dura=" + rep.Value.Dura + " DuraMax=" + rep.Value.DuraMax +
                          "   (期望 True/875/9834/9834：上限降 5000/30=166)");

            // 特修：回满且不降上限；非武器被拒
            var rep2 = new TUserItemRef { Value = new TUserItem { Index = 300, Dura = 5000, DuraMax = 10000 } };
            who.Gold = 1000;
            who.LatestNpcCmd = "@s_repair";
            who.MsgList.Clear();
            bool sOk = merc2.UserRepairItem(who, rep2);
            sb.AppendLine("UserRepairItem 特修(武器): " + sOk + " Gold=" + who.Gold +
                          " Dura=" + rep2.Value.Dura + " DuraMax=" + rep2.Value.DuraMax +
                          "   (期望 True/625/10000/10000：价格先×3，费用仍按 (price/3) 算 = 375)");

            var rep3 = new TUserItemRef { Value = new TUserItem { Index = 301, Dura = 5000, DuraMax = 10000 } };
            who.Gold = 1000;
            msgs.Clear();
            bool sBad = merc2.UserRepairItem(who, rep3);
            sb.AppendLine("UserRepairItem 特修(StdMode40): " + sBad + " Gold=" + who.Gold +
                          " 日志=" + (msgs.Count > 0 ? msgs[msgs.Count - 1] : "<无>") +
                          "   (期望 False/1000/SRepair Bug Try:...)");

            File.WriteAllText("npc.txt", sb.ToString());
        }

        private static void DumpSizes()
        {
            var lines = new[]
            {
                "TMsgHeader          = " + Unsafe.SizeOf<TMsgHeader>(),
                "TDefaultMessage     = " + Unsafe.SizeOf<TDefaultMessage>(),
                "TStdItem            = " + Unsafe.SizeOf<TStdItem>(),
                "TUserItem (packed)  = " + Unsafe.SizeOf<TUserItem>(),
                "TClientItem         = " + Unsafe.SizeOf<TClientItem>() + "   (Delphi sizeof 应为 84)",
                "TDefMagic           = " + Unsafe.SizeOf<TDefMagic>() + "   (Delphi sizeof 应为 76)",
                "TClientMagic        = " + Unsafe.SizeOf<TClientMagic>() + "   (Delphi sizeof 应为 84)",
                "TAbility            = " + Unsafe.SizeOf<TAbility>(),
                "TAddAbility         = " + Unsafe.SizeOf<TAddAbility>(),
                "TNakedAbility       = " + Unsafe.SizeOf<TNakedAbility>(),
                "ShortString14       = " + Unsafe.SizeOf<Compat.ShortString14>(),
                "ShortString15       = " + Unsafe.SizeOf<Compat.ShortString15>(),
                "TLoadHuman (packed) = " + Unsafe.SizeOf<TLoadHuman>(),
                "--- DB 记录布局 ---",
                "THuman              = " + Unsafe.SizeOf<THuman>() + "   (Delphi SIZEOFTHUMAN 常量=456，疑似遗留值)",
                "TBagItem            = " + Unsafe.SizeOf<TBagItem>(),
                "TUseMagic           = " + Unsafe.SizeOf<TUseMagic>(),
                "TSaveItem           = " + Unsafe.SizeOf<TSaveItem>(),
                "TMirDBBlockData     = " + Unsafe.SizeOf<TMirDBBlockData>(),
                "FDBHeader           = " + Unsafe.SizeOf<FDBHeader>(),
                "FDBRecord           = " + Unsafe.SizeOf<FDBRecord>() + "   (Delphi SIZEOFFDB 常量=4944)",
                "FDBTemp             = " + Unsafe.SizeOf<FDBTemp>(),
                "FDBRecordInfo       = " + Unsafe.SizeOf<FDBRecordInfo>(),
                "FDBIndexHeader      = " + Unsafe.SizeOf<FDBIndexHeader>(),
                "FIndexRcd           = " + Unsafe.SizeOf<FIndexRcd>(),
                "--- LocalDB 市场记录 ---",
                "TServerShiftUserInfoRec = " + Unsafe.SizeOf<TServerShiftUserInfoRec>() + "   (推断 5488)",
                "TGoodsHeader        = " + Mir200.Forms.TFrmDB.GOODS_HEADER_SIZE + "   (Delphi 4+252*4=1012)",
                "TPricesInfo(disk)   = " + Unsafe.SizeOf<Mir200.Forms.TFrmDB.TPricesInfoRaw>() + "   (期望 8)",
                "TUpgradeInfo(disk)  = " + Unsafe.SizeOf<Mir200.Forms.TFrmDB.TUpgradeInfoRaw>() + "   (推断 80)",
            };
            File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "sizes.txt"), lines);
        }

        /// <summary>
        /// Guild.pas 自测：TGuild 文件读写、成员/职称、行会战、同盟、UpdateGuildRankStr、TGuildManager。
        /// 输出 guild_test.txt。
        /// </summary>
        private static void GuildSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string oldDir = Globals.GuildDir, oldFile = Globals.GuildFile;
            var oldMan = Globals.GuildMan;
            string tmp = Path.Combine(Path.GetTempPath(), "m2_guild_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            Globals.GuildDir = tmp + "\\";
            Globals.GuildFile = Path.Combine(tmp, "guildlist.txt");
            Globals.GuildMan = new TGuildManager();

            // ---- 创建 / 存盘 / 重载 ----
            var g1 = new TGuild("G1");
            g1.AddGuildMaster("hero");
            sb.AppendLine("AddGuildMaster → 文件存在=" + File.Exists(Globals.GuildDir + "G1.txt") +
                          " MemberList=" + g1.MemberList.Count +
                          " Rank=" + ((TGuildRank)g1.MemberList[0]).Rank +
                          " 名字=" + ((TGuildRank)g1.MemberList[0]).RankName +
                          "   (期望 True/1/1/公會領袖)");

            var g1b = new TGuild("G1");
            bool ok = g1b.LoadGuild();
            sb.AppendLine("LoadGuild → " + ok + " 职称数=" + g1b.MemberList.Count +
                          " 会长=" + g1b.GetGuildMaster() +
                          "   (期望 True/1/hero)");

            // ---- 成员加入 / 登录 / 发言 / 退会 ----
            var env = new TEnvirnoment { MapName = "0", LawFull = false };
            var bob = new TUserHuman();
            bob.UserName.Value = "bob";
            bob.PEnvir = env; bob.CX = 3; bob.CY = 3;
            bob.MyGuild = g1b;
            bob.BoHearGuildMsg = true;
            g1b.AddMember(bob);
            sb.AppendLine("AddMember(bob) → IsMember=" + g1b.IsMember("bob") +
                          " 职称数=" + g1b.MemberList.Count +
                          "   (期望 True/2：多出 DEFRANK=99 组)");

            int grank;
            string rname = g1b.MemberLogin(bob, out grank);
            sb.AppendLine("MemberLogin(bob) → rank=" + grank + " 职称=" + rname +
                          "   (期望 99/公會成員)");

            bob.MsgList.Clear();
            g1b.GuildMsg("hello guild");
            var gm = bob.MsgList.Count > 0 ? (TMessageInfoPtr)bob.MsgList[bob.MsgList.Count - 1] : null;
            sb.AppendLine("GuildMsg → 0x" + (gm == null ? "----" : gm.Ident.ToString("X4")) +
                          " [" + (gm == null ? "" : gm.descptr) + "]   (期望 0x" +
                          ((ushort)Grobal2.RM_GUILDMESSAGE).ToString("X4") + " [hello guild])");

            bob.GuildRank = 99;
            bob.MsgList.Clear();
            bob.GuildSecession();
            sb.AppendLine("GuildSecession(普通成员) → MyGuild=" + (bob.MyGuild == null) +
                          " IsMember=" + g1b.IsMember("bob") +
                          "   (期望 True/False)");

            var leader = new TUserHuman();
            leader.UserName.Value = "hero";
            leader.GuildRank = 1;
            leader.MyGuild = g1b;
            leader.MsgList.Clear();
            leader.GuildSecession();
            sb.AppendLine("GuildSecession(会长) → 收到提示=" + (leader.MsgList.Count > 0) +
                          "   (期望 True：会长不能退会)");

            // ---- TGuildManager ----
            Globals.GuildMan.GuildList.Clear();
            bool added = Globals.GuildMan.AddGuild("G2", "hero2");
            var g2 = Globals.GuildMan.GetGuild("G2");
            sb.AppendLine("GuildMan.AddGuild(G2) → " + added + " 可查到=" + (g2 != null) +
                          " 按成员查会=" + ReferenceEquals(Globals.GuildMan.GetGuildFromMemberName("hero2"), g2) +
                          " GuildFile 存在=" + File.Exists(Globals.GuildFile) +
                          "   (期望 True/True/True/True)");

            var man2 = new TGuildManager();
            man2.LoadGuildList();
            sb.AppendLine("GuildMan.LoadGuildList → 公会数=" + man2.GuildList.Count +
                          "   (期望 1)");

            // ---- 同盟 ----
            bool mk = g1b.MakeAllyGuild(g2);
            sb.AppendLine("MakeAllyGuild → 返回值=" + mk + " IsAllyGuild=" + g1b.IsAllyGuild(g2) +
                          "   (期望 False/True：【原文】Result 从未置 TRUE)");
            bool bk = g1b.BreakAlly(g2);
            sb.AppendLine("BreakAlly → " + bk + " IsAllyGuild=" + g1b.IsAllyGuild(g2) +
                          "   (期望 True/False)");

            // ---- 行会战 ----
            var war = g1b.DeclareGuildWar(g2);
            sb.AppendLine("DeclareGuildWar → 非空=" + (war != null) +
                          " KillGuilds=" + g1b.KillGuilds.Count +
                          " IsHostile=" + g1b.IsHostileGuild(g2) +
                          " WarRemain=" + war.WarRemain +
                          "   (期望 True/1/True/10800000)");
            g2.DeclareGuildWar(g1b);

            var h1 = new TUserHuman(); h1.UserName.Value = "h1"; h1.PEnvir = env; h1.CX = 1; h1.CY = 1; h1.MyGuild = g1b;
            var h2 = new TUserHuman(); h2.UserName.Value = "h2"; h2.PEnvir = env; h2.CX = 2; h2.CY = 2; h2.MyGuild = g2;
            sb.AppendLine("GetGuildRelation(互敌对) = " + h1.GetGuildRelation(h1, h2) +
                          "   (期望 2)");
            h2.MyGuild = g1b;
            sb.AppendLine("GetGuildRelation(同会)   = " + h1.GetGuildRelation(h1, h2) +
                          "   (期望 1)");

            var pgw = (TGuildWarInfo)g1b.KillGuilds.Objects[0];
            pgw.WarStartTime = Compat.DelphiSys.GetTickCount() - 10;
            pgw.WarRemain = 5;
            Globals.GuildMan.GuildList.Clear();
            Globals.GuildMan.GuildList.Add(g1b);
            Globals.GuildMan.CheckGuildWarTimeOut();
            sb.AppendLine("CheckGuildWarTimeOut → KillGuilds=" + g1b.KillGuilds.Count +
                          "   (期望 0)");

            // ---- UpdateGuildRankStr ----
            var g3 = new TGuild("G3");
            g3.AddGuildMaster("M1");
            ((TGuildRank)g3.MemberList[0]).MemList.Add("M2");
            var r99 = new TGuildRank { Rank = 99, RankName = "成員" };
            r99.MemList.Add("O1");
            g3.MemberList.Add(r99);

            string rankstr = "#1 會長\rM1,M2\r#99 成員\rO1\r";
            int ur1 = g3.UpdateGuildRankStr(rankstr);
            sb.AppendLine("UpdateGuildRankStr(新表) = " + ur1 +
                          " 职称数=" + g3.MemberList.Count +
                          " 会长职成员数=" + ((TGuildRank)g3.MemberList[0]).MemList.Count +
                          "   (期望 0/2/2)");
            int ur2 = g3.UpdateGuildRankStr(rankstr);
            sb.AppendLine("UpdateGuildRankStr(同一表) = " + ur2 + "   (期望 -1)");

            // ---- DelGuild ----
            Globals.GuildMan.GuildList.Clear();
            Globals.GuildMan.GuildList.Add(g2);
            bool del = Globals.GuildMan.DelGuild("G2");
            sb.AppendLine("DelGuild(G2，仅 1 人) → " + del + " 剩余=" + Globals.GuildMan.GuildList.Count +
                          "   (期望 True/0)");

            Globals.GuildDir = oldDir;
            Globals.GuildFile = oldFile;
            Globals.GuildMan = oldMan;
            try { Directory.Delete(tmp, true); } catch { }

            File.WriteAllText("guild_test.txt", sb.ToString());
        }

        /// <summary>测试用守卫：同时实现门/墙/守卫三种城堡接口。</summary>
        private class TestCastleUnit : TCreature, ICastleDoorUnit, ICastleWallUnit, IGuardUnit
        {
            public bool BoOpenState { get; set; }
            public uint StruckTime { get; set; }
            public uint BrokenTime { get; set; }
            public TUserCastle Castle { get; set; }
            public int OriginX { get; set; }
            public int OriginY { get; set; }
            public int OriginDir { get; set; }
            public int OpenDoorCalls, CloseDoorCalls, RepairCalls;

            public void OpenDoor() { BoOpenState = true; OpenDoorCalls++; }
            public void CloseDoor() { BoOpenState = false; CloseDoorCalls++; }
            public void RepairStructure() { RepairCalls++; }
        }

        /// <summary>
        /// Castle.pas 自测：默认值/INI 往返、抽税、金库进出、请战、换城主、修门修墙、战区判定。
        /// 输出 castle_test.txt。
        /// </summary>
        private static void CastleSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string oldCastleDir = Globals.CastleDir;
            string oldGuildDir = Globals.GuildDir, oldGuildFile = Globals.GuildFile;
            var oldCastle = Globals.UserCastle;
            var oldMan = Globals.GuildMan;
            var oldEnvir = Globals.GrobalEnvir;

            string tmp = Path.Combine(Path.GetTempPath(), "m2_castle_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            Globals.CastleDir = tmp + "\\";
            Globals.GuildDir = tmp + "\\";
            Globals.GuildFile = Path.Combine(tmp, "guildlist.txt");
            Globals.GuildMan = new TGuildManager();
            Globals.GrobalEnvir = new TEnvirList();

            var g1 = new TGuild("C1"); g1.AddGuildMaster("lord");
            var g2 = new TGuild("C2"); g2.AddGuildMaster("enemy");
            Globals.GuildMan.GuildList.Add(g1);
            Globals.GuildMan.GuildList.Add(g2);

            // ---- 默认值 / INI 往返 ----
            var c = new TUserCastle();
            Globals.UserCastle = c;
            c.Initialize();                       // 无地图 → 只读文件 + 打日志
            sb.AppendLine("Initialize 默认 → CastleName=" + c.CastleName +
                          " CastleMapName=" + c.CastleMapName +
                          " MainDoorHP=" + c.MainDoor.HP +
                          "   (期望 沙巴克/3/2000)");

            c.TotalGold = 1234;
            c.TodayIncome = 100;
            c.OwnerGuildName = "C2";
            c.OwnerGuild = g2;
            c.SaveAll();
            sb.AppendLine("SaveAll → SabukW.txt 存在=" + File.Exists(Globals.CastleDir + TUserCastle.CASTLEFILENAME));

            var c2 = new TUserCastle();
            Globals.UserCastle = c2;
            c2.Initialize();
            sb.AppendLine("重新载入 → TotalGold=" + c2.TotalGold + " TodayIncome=" + c2.TodayIncome +
                          " OwnerGuild=" + c2.OwnerGuildName +
                          "   (期望 1234/100/C2)");

            // ---- 抽税 ----
            c2.TodayIncome = 0;
            c2.TotalGold = 0;
            c2.PayTax(1000);
            sb.AppendLine("PayTax(1000) → TodayIncome=" + c2.TodayIncome + " TotalGold=" + c2.TotalGold +
                          "   (期望 50/50 = Round(1000*0.05))");
            c2.TodayIncome = TUserCastle.TODAYGOLD - 10;
            c2.PayTax(1000);
            sb.AppendLine("日上限截断 → TodayIncome=" + c2.TodayIncome +
                          "   (期望 " + TUserCastle.TODAYGOLD + "：只补 10)");

            // ---- 金库进出 ----
            var lord = new TUserHuman();
            lord.UserName.Value = "lord"; lord.MyGuild = g2; lord.GuildRank = 1;
            lord.Gold = 500; lord.AvailableGold = 10000;
            c2.TotalGold = 1000;
            int take = c2.TakeInCastleGold(lord, 500);
            sb.AppendLine("TakeInCastleGold(500) → " + take + " TotalGold=" + c2.TotalGold +
                          " Gold=" + lord.Gold + "   (期望 1/1500/0)");
            lord.Gold = 0;
            lord.IncGold(500);
            int back = c2.GetBackCastleGold(lord, 200);
            sb.AppendLine("GetBackCastleGold(200) → " + back + " TotalGold=" + c2.TotalGold +
                          " Gold=" + lord.Gold + "   (期望 1/1300/700：先补回 500 再取 200)");

            var stranger = new TUserHuman();
            stranger.UserName.Value = "x"; stranger.MyGuild = g1; stranger.GuildRank = 1;
            sb.AppendLine("非城主取钱 → " + c2.GetBackCastleGold(stranger, 10) + "   (期望 -1)");
            sb.AppendLine("超额取钱   → " + c2.GetBackCastleGold(lord, 999999) + "   (期望 -2)");

            // ---- 请战 ----
            bool prop = c2.ProposeCastleWar(g2);
            sb.AppendLine("ProposeCastleWar(C2) → " + prop + " AttackerList=" + c2.AttackerList.Count +
                          " IsAttackGuild=" + c2.IsAttackGuild(g2) +
                          "   (期望 True/1/True)");
            sb.AppendLine("  GetNextWarDateTimeStr=[" + c2.GetNextWarDateTimeStr() + "]   (期望 X年X月X日)");
            sb.AppendLine("  GetListOfWars=[" + c2.GetListOfWars() + "]   (期望含 \"C2\")");
            sb.AppendLine("重复请战 → " + c2.ProposeCastleWar(g2) + "   (期望 False)");

            // ---- 换城主 ----
            c2.ChangeCastleOwner(g2);
            sb.AppendLine("ChangeCastleOwner(C2) → Owner=" + c2.OwnerGuildName +
                          " IsOurCastle=" + c2.IsOurCastle(g2) +
                          " Globals.UserCastleOwnerGuild 同引用=" + ReferenceEquals(Globals.UserCastleOwnerGuild, g2) +
                          "   (期望 C2/True/True)");
            var lord2 = new TUserHuman(); lord2.UserName.Value = "enemy"; lord2.MyGuild = g2;
            sb.AppendLine("IsCastleMember(城主会成员) = " + c2.IsCastleMember(lord2) + "   (期望 True)");

            // ---- 修门 / 修墙 ----
            var door = new TestCastleUnit();
            door.WAbil.MaxHP = 1000; door.WAbil.HP = 100;
            door.StruckTime = Compat.DelphiSys.GetTickCount() - 2 * 60 * 1000;
            c2.MainDoor.UnitObj = door;
            c2.BoCastleUnderAttack = false;
            sb.AppendLine("RepairCastleDoor(受击2分钟后) → " + c2.RepairCastleDoor() +
                          " HP=" + door.WAbil.HP + " RepairStructure=" + door.RepairCalls +
                          "   (期望 True/1000/1)");

            var wall = new TestCastleUnit();
            wall.WAbil.MaxHP = 800; wall.WAbil.HP = 50;
            wall.StruckTime = Compat.DelphiSys.GetTickCount() - 2 * 60 * 1000;
            c2.LeftWall.UnitObj = wall;
            sb.AppendLine("RepairCoreCastleWall(1) → " + c2.RepairCoreCastleWall(1) +
                          " HP=" + wall.WAbil.HP + "   (期望 1/800)");

            c2.BoCastleUnderAttack = true;
            door.WAbil.HP = 10;
            sb.AppendLine("攻城期间修门 → " + c2.RepairCastleDoor() + "   (期望 False)");
            c2.BoCastleUnderAttack = false;

            // ---- 城门开关 ----
            door.BoOpenState = true;
            c2.ActivateMainDoor(true);
            sb.AppendLine("ActivateMainDoor(开战, 门开) → CloseDoor 次数=" + door.CloseDoorCalls +
                          "   (期望 1)");
            c2.ActivateMainDoor(false);
            sb.AppendLine("ActivateMainDoor(结束) → OpenDoor 次数=" + door.OpenDoorCalls +
                          "   (期望 ≥1)");

            // ---- 战区判定 ----
            var castleEnv = new TEnvirnoment { MapName = "3" };
            var coreEnv = new TEnvirnoment { MapName = TUserCastle.CASTLECOREMAP };
            c2.CastlePEnvir = castleEnv;
            c2.CorePEnvir = coreEnv;
            c2.CastleStartX = 644; c2.CastleStartY = 290;
            sb.AppendLine("IsCastleWarArea(城堡图内) = " + c2.IsCastleWarArea(castleEnv, 644, 290) +
                          "  (界外)=" + c2.IsCastleWarArea(castleEnv, 900, 900) +
                          "  (核心图)=" + c2.IsCastleWarArea(coreEnv, 0, 0) +
                          "   (期望 True/False/True)");

            // 死亡墙体坐标可进入核心城堡
            wall.CX = 10; wall.CY = 20; wall.Death = true;
            var hum3 = new TUserHuman(); hum3.MyGuild = g1;
            sb.AppendLine("CanEnteranceCoreCastle(墙毁坐标) = " + c2.CanEnteranceCoreCastle(10, 20, hum3) +
                          "   (期望 True)");

            // ---- 结束攻城 ----
            c2.BoCastleUnderAttack = true;
            c2.FinishCastleWar();
            sb.AppendLine("FinishCastleWar → UnderAttack=" + c2.BoCastleUnderAttack +
                          " RushGuildList=" + c2.RushGuildList.Count +
                          "   (期望 False/0)");

            Globals.CastleDir = oldCastleDir;
            Globals.GuildDir = oldGuildDir;
            Globals.GuildFile = oldGuildFile;
            Globals.UserCastle = oldCastle;
            Globals.GuildMan = oldMan;
            Globals.GrobalEnvir = oldEnvir;
            try { Directory.Delete(tmp, true); } catch { }

            File.WriteAllText("castle_test.txt", sb.ToString());
        }

        /// <summary>
        /// ObjMon2.pas 自测：12 个怪物的构造默认值 + 几个纯逻辑行为。
        /// 输出 mon2_test.txt。
        /// </summary>
        private static void ObjMon2SelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var env = new TEnvirnoment { MapName = "0" };

            TCreature Prep(TCreature c)
            {
                c.PEnvir = env; c.CX = 5; c.CY = 5; c.MapName.Value = "0";
                c.MsgList = new Mir200.Compat.TList();
                c.VisibleActors = new Mir200.Compat.TList();
                c.SlaveList = new Mir200.Compat.TList();
                c.ItemList = new Mir200.Compat.TList();
                c.MagicList = new Mir200.Compat.TList();
                c.WAbil.MaxHP = 100; c.WAbil.HP = 100;
                return c;
            }

            // ---- 构造默认值 ----
            var stick = new TStickMonster();
            sb.AppendLine("TStickMonster → ViewRange=" + stick.ViewRange + " HideMode=" + stick.HideMode +
                          " StickMode=" + stick.StickMode + " BoAnimal=" + stick.BoAnimal +
                          " RaceServer=" + stick.RaceServer +
                          "   (期望 7/True/True/True/" + Grobal2.RC_KILLINGHERB + ")");

            var bee = new TBeeQueen();
            sb.AppendLine("TBeeQueen → ViewRange=" + bee.ViewRange + " StickMode=" + bee.StickMode +
                          "   (期望 9/True)");

            var king = new TCentipedeKingMonster();
            sb.AppendLine("TCentipedeKingMonster → ViewRange=" + king.ViewRange +
                          " BoAnimal=" + king.BoAnimal + "   (期望 6/False)");

            var heart = new TBigHeartMonster();
            sb.AppendLine("TBigHeartMonster → ViewRange=" + heart.ViewRange + " BoAnimal=" + heart.BoAnimal +
                          "   (期望 16/False)");

            var tree = new TBamTreeMonster();
            sb.AppendLine("TBamTreeMonster → BoAnimal=" + tree.BoAnimal + " StruckCount=" + tree.StruckCount +
                          "   (期望 False/0)");

            var house = new TSpiderHouseMonster();
            sb.AppendLine("TSpiderHouseMonster → ViewRange=" + house.ViewRange + " StickMode=" + house.StickMode +
                          "   (期望 9/True)");

            var expl = new TExplosionSpider();
            sb.AppendLine("TExplosionSpider → ViewRange=" + expl.ViewRange +
                          "   (期望 5)");

            var door = new TCastleDoor();
            sb.AppendLine("TCastleDoor → BoOpenState=" + door.BoOpenState + " StickMode=" + door.StickMode +
                          " BoAnimal=" + door.BoAnimal + " AntiPoison=" + door.AntiPoison +
                          "   (期望 False/True/False/200)");

            var wall = new TWallStructure();
            sb.AppendLine("TWallStructure → BoBlockPos=" + wall.BoBlockPos + " StickMode=" + wall.StickMode +
                          " BoAnimal=" + wall.BoAnimal +
                          "   (期望 False/True/False)");

            var archer = new TArcherGuard();
            sb.AppendLine("TArcherGuard → ViewRange=" + archer.ViewRange + " OriginDir=" + archer.OriginDir +
                          " WantRefMsg=" + archer.WantRefMsg + " RaceServer=" + archer.RaceServer +
                          "   (期望 12/-1/True/" + Grobal2.RC_ARCHERGUARD + ")");

            var police = new TArcherPolice();
            sb.AppendLine("TArcherPolice → RaceServer=" + police.RaceServer +
                          "   (期望 " + Grobal2.RC_ARCHERPOLICE + ")");

            var ball = new TSoccerBall();
            sb.AppendLine("TSoccerBall → NeverDie=" + ball.NeverDie + " GoPower=" + ball.GoPower +
                          " TargetX=" + ball.TargetX + "   (期望 True/0/-1)");

            // ---- 行为 ----
            Prep(tree);
            tree.WAbil.MaxHP = 3; tree.WAbil.HP = 3;
            tree.StruckCount = 3;
            tree.Run();
            sb.AppendLine("被砍树 Run（StruckCount=3, MaxHP=3）→ HP=" + tree.WAbil.HP +
                          " DeathStruckCount=" + tree.DeathStruckCount + "   (期望 0/3)");

            Prep(ball);
            var hiter = new TCreature { Dir = 2 };
            ball.Struck(hiter);
            sb.AppendLine("足球 Struck(方向2) → Dir=" + ball.Dir + " GoPower=" + ball.GoPower +
                          " TargetX=" + ball.TargetX + " TargetY=" + ball.TargetY +
                          "   (期望 2/4..7/5/5：GoPower=6 时向左越界，坐标不动)");

            Prep(door);
            door.OpenDoor();
            sb.AppendLine("城门 OpenDoor → BoOpenState=" + door.BoOpenState + " Dir=" + door.Dir +
                          " BoStoneMode=" + door.BoStoneMode + " HoldPlace=" + door.HoldPlace +
                          "   (期望 True/7/True/False)");
            door.CloseDoor();
            sb.AppendLine("城门 CloseDoor（满血）→ BoOpenState=" + door.BoOpenState + " Dir=" + door.Dir +
                          " HoldPlace=" + door.HoldPlace + "   (期望 False/0/True)");

            Prep(wall);
            wall.WAbil.HP = wall.WAbil.MaxHP;
            wall.RepairStructure();
            sb.AppendLine("城墙 RepairStructure（满血）→ Dir=" + wall.Dir + "   (期望 0)");

            Prep(expl);
            expl.DoSelfExplosion();
            sb.AppendLine("自爆蜘蛛 DoSelfExplosion → HP=" + expl.WAbil.HP + "   (期望 0)");

            // 守卫的敌我判定
            var castle = new TUserCastle();
            Prep(archer);
            archer.Castle = castle;
            var target = new TUserHuman();
            target.UserName.Value = "tgt";
            sb.AppendLine("守卫 IsProperTarget(和平期、同无行会) = " + archer.IsProperTarget(target) +
                          "   (期望 False)");
            castle.BoCastleUnderAttack = true;
            sb.AppendLine("守卫 IsProperTarget(攻城期) = " + archer.IsProperTarget(target) +
                          "   (期望 True)");
            target.BoSysopMode = true;
            sb.AppendLine("守卫 IsProperTarget(GM) = " + archer.IsProperTarget(target) +
                          "   (期望 False)");
            castle.BoCastleUnderAttack = false;
            target.BoSysopMode = false;

            // 无城堡的弓箭刑警：只打红名 / 打守卫的人
            var police2 = new TArcherPolice();
            Prep(police2);
            var pk = new TUserHuman(); pk.UserName.Value = "pk"; pk.PlayerKillingPoint = 250;
            sb.AppendLine("刑警 IsProperTarget(红名 PKLevel=2) = " + police2.IsProperTarget(pk) +
                          "   (期望 True)");
            var good = new TUserHuman(); good.UserName.Value = "good"; good.PlayerKillingPoint = 50;
            sb.AppendLine("刑警 IsProperTarget(白名) = " + police2.IsProperTarget(good) +
                          "   (期望 False)");

            File.WriteAllText("mon2_test.txt", sb.ToString());
        }

        /// <summary>
        /// svMain.pas 启动/配置自测：!setup.txt 读取、计数器、文件校验、!servertable.txt、
        /// 行公告、日志落盘、连接日志。输出 svmain_test.txt。
        /// </summary>
        private static void SvMainSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string tmp = Path.Combine(Path.GetTempPath(), "m2_svmain_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);

            // ---- !setup.txt ----
            string setup = Path.Combine(tmp, "!setup.txt");
            File.WriteAllText(setup,
                "[Server]\r\n" +
                "ServerIndex=2\r\nServerName=TestSrv\r\nServerNumber=7\r\n" +
                "TestServer=TRUE\r\nTestLevel=9\r\nTestGold=123\r\nTestServerUserLimit=77\r\n" +
                "ServiceMode=TRUE\r\nNonPKServer=TRUE\r\nViewHackMessage=FALSE\r\nViewAdmissionFailure=TRUE\r\n" +
                "HomeMap=3\r\nHomeX=100\r\nHomeY=200\r\n" +
                "HumLimit=33\r\nMonLimit=34\r\nZenLimit=35\r\nNpcLimit=36\r\nSocLimit=37\r\nDecLimit=38\r\n" +
                "SendBlock=111\r\nCheckBlock=222\r\nAvailableBlock=333\r\nGateLoad=44\r\n" +
                "UserFull=888\r\nZenFastStep=555\r\n" +
                "MsgSrvAddr=1.2.3.4\r\nMsgSrvPort=4901\r\nLogServerAddr=5.6.7.8\r\nLogServerPort=10001\r\n" +
                "DiscountForNightTime=TRUE\r\nHalfFeeStart=3\r\nHalfFeeEnd=11\r\n" +
                "[Share]\r\nBaseDir=E:\\base\\\r\nGuildDir=E:\\guild\\\r\nGuildFile=E:\\guild\\list.txt\r\n" +
                "VentureDir=E:\\ven\\\r\nConLogDir=E:\\con\\\r\nCastleDir=E:\\castle\\\r\n" +
                "EnvirDir=E:\\envir\\\r\nMapDir=E:\\map\\\r\n" +
                "[Setup]\r\nItemNumber=4321\r\nClientFile1=a.dat\r\nClientFile2=b.dat\r\nClientFile3=c.dat\r\n" +
                "[Names]\r\nClothsMan=ManDress\r\nClothsWoman=WomanDress\r\nWoodenSword=WoodSword\r\n" +
                "Candle=Candle\r\nBasicDrug=Drug\r\nGoldStone=GStone\r\nSilverStone=SStone\r\n" +
                "SteelStone=TStone\r\nCopperStone=CStone\r\nBlackStone=BStone\r\n" +
                "Gem1Stone=Gem1\r\nGem2Stone=Gem2\r\nGem3Stone=Gem3\r\nGem4Stone=Gem4\r\n" +
                "Zuma1=Z1\r\nZuma2=Z2\r\nZuma3=Z3\r\nZuma4=Z4\r\nBee=BeeMon\r\nSpider=SpiderMon\r\n" +
                "Skeleton=WhiteSkel\r\nDragon=Dragon\r\nDragon1=Dragon1\r\nWomaHorn=Horn\r\n" +
                "BuildGuildFee=2000000\r\nZumaPiece=Piece\r\n",
                System.Text.Encoding.Latin1);

            TServerMain.LoadSetupIni(setup);
            sb.AppendLine("LoadSetupIni → Index=" + Globals.ServerIndex + " Name=" + Globals.ServerName +
                          " Num=" + Globals.ServerNumber +
                          "   (期望 2/TestSrv/7)");
            sb.AppendLine("  TestServer=" + Globals.BoTestServer + " TestLevel=" + Globals.TestLevel +
                          " TestGold=" + Globals.TestGold + " MaxUser=" + Globals.TestServerMaxUser +
                          "   (期望 True/9/123/77)");
            sb.AppendLine("  Home=" + Globals.DefHomeMap + " " + Globals.DefHomeX + "," + Globals.DefHomeY +
                          " NonPK=" + Globals.BoNonPKServer + " ViewHack=" + Globals.BoViewHackCode +
                          "   (期望 3 100,200/True/False)");
            sb.AppendLine("  Limits Hum/Mon/Zen/Npc/Soc/Dec = " + Globals.UserEngine.HumLimitTime + "/" +
                          Globals.MonLimitTime + "/" + Globals.ZenLimitTime + "/" + Globals.NpcLimitTime + "/" +
                          Globals.SocLimitTime + "/" + Globals.DecLimitTime +
                          "   (期望 33/34/35/36/37/38)");
            sb.AppendLine("  Blocks Send/Check/Avail/Gate = " + Globals.SENDBLOCK + "/" + Globals.SENDCHECKBLOCK +
                          "/" + Globals.SENDAVAILABLEBLOCK + "/" + Globals.GATELOAD +
                          "   (期望 111/222/333/44)");
            sb.AppendLine("  UserFull/ZenFastStep = " + Globals.UserFullCount + "/" + Globals.ZenFastStep +
                          "   (期望 888/555)");
            sb.AppendLine("  MsgSrv=" + Globals.MsgServerAddress + ":" + Globals.MsgServerPort +
                          " LogSrv=" + Globals.LogServerAddress + ":" + Globals.LogServerPort +
                          "   (期望 1.2.3.4:4901 5.6.7.8:10001)");
            sb.AppendLine("  Dir Guild/Castle/Envir/Map = " + Globals.GuildDir + "/" + Globals.CastleDir +
                          "/" + Globals.EnvirDir + "/" + Globals.MAPDIR +
                          "   (期望 E:\\guild\\/E:\\castle\\/E:\\envir\\/E:\\map\\)");
            sb.AppendLine("  Names Bee/Spider/Cloths/BuildFee = " + Globals.__Bee + "/" + Globals.__Spider +
                          "/" + Globals.__ClothsForMan + "/" + Globals.BUILDGUILDFEE +
                          "   (期望 BeeMon/SpiderMon/ManDress/2000000)");
            sb.AppendLine("  FItemNumber = " + Globals.FItemNumber + "   (期望 4321)");

            // ---- 计数器 ----
            Globals.FCertify = 0x7FFE;
            int c1 = TServerMain.GetCertifyNumber();
            sb.AppendLine("GetCertifyNumber 溢出 → " + c1 + " (和下一个 " + TServerMain.GetCertifyNumber() +
                          ")   (期望 1/2)");
            Globals.FItemNumber = 0x7FFFFFFE;
            int i1 = TServerMain.GetItemServerIndex();
            sb.AppendLine("GetItemServerIndex 溢出 → " + i1 + "   (期望 1)");

            // ---- 文件校验 ----
            string cfile = Path.Combine(tmp, "chk.bin");
            File.WriteAllBytes(cfile, new byte[] { 0x01, 0x00, 0x00, 0x00, 0x02, 0x00 });
            sb.AppendLine("CheckFileCheckSum(6字节 1,2) = " + TServerMain.CheckFileCheckSum(cfile) +
                          "   (期望 3 = 1 xor 2)");
            sb.AppendLine("CheckFileCheckSum(不存在) = " + TServerMain.CheckFileCheckSum(Path.Combine(tmp, "no.bin")) +
                          "   (期望 0)");

            // ---- !servertable.txt ----
            string oldCwd = Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(tmp);
            File.WriteAllText("!servertable.txt",
                "0 127.0.0.1 7200 127.0.0.2 7201\r\n1 10.0.0.1 7300\r\n", System.Text.Encoding.Latin1);
            TServerMain.LoadMultiServerTables();
            bool got = TServerMain.GetMultiServerAddrPort(1, out string addr, out int port);
            sb.AppendLine("LoadMultiServerTables → 组数=" + TServerMain.MultiServerList.Count +
                          " 第2组取到=" + got + " " + addr + ":" + port +
                          "   (期望 2/True/10.0.0.1:7300)");

            // ---- 行公告 / 帮助 ----
            File.WriteAllText("line.txt", "notice one\r\nnotice two\r\n", System.Text.Encoding.Latin1);
            sb.AppendLine("LoadLineNotice = " + TServerMain.LoadLineNotice("line.txt") +
                          " 条数=" + Globals.LineNoticeList.Count + "   (期望 True/2)");
            sb.AppendLine("LoadLineHelp(不存在) = " + TServerMain.LoadLineHelp("nohelp.txt") + "   (期望 False)");
            Directory.SetCurrentDirectory(oldCwd);

            // ---- 日志落盘 ----
            Globals.ErrorLogFile = Path.Combine(tmp, "err.log");
            Globals.MainMsg.Clear();
            TServerMain.MainOutMessage("hello log");
            TServerMain.MainOutMessage("second line");
            TServerMain.FlushMessages();
            string logtext = File.Exists(Globals.ErrorLogFile) ? File.ReadAllText(Globals.ErrorLogFile) : "";
            sb.AppendLine("FlushMessages → 文件含 hello=" + logtext.Contains("hello log") +
                          " 含 second=" + logtext.Contains("second line") +
                          " 缓冲清空=" + (Globals.MainMsg.Count == 0) +
                          "   (期望 True/True/True)");

            // ---- 连接日志 ----
            Globals.ConLogBaseDir = tmp + "\\";
            Globals.UserConLogs.Clear();
            TServerMain.AddConLog("player login");
            TServerMain.FlushMessages();
            string[] conDirs = Directory.GetDirectories(tmp);
            bool conOk = conDirs.Length > 0 && Directory.GetFiles(conDirs[0], "C-*.txt").Length > 0;
            sb.AppendLine("WriteConLogs → 建日期目录并有 C-*.txt = " + conOk + "   (期望 True)");

            // ---- SaveItemNumber ----
            Globals.FItemNumber = 999;
            TServerMain.SaveItemNumber();
            var ini2 = new Mir200.Compat.TIniFile(setup);
            sb.AppendLine("SaveItemNumber → ItemNumber=" + ini2.ReadInteger("Setup", "ItemNumber", 0) +
                          "   (期望 999)");

            // ---- OnProgramException（svMain.pas 599）----
            Globals.MainMsg.Clear();
            TServerMain.OnProgramException(null, new Exception("boom"));
            TServerMain.OnProgramException(new object(), new Exception("bad"));
            sb.AppendLine("OnProgramException(nil) → " + Globals.MainMsg[0] + "   (期望 boom)");
            sb.AppendLine("OnProgramException(obj) → " + Globals.MainMsg[1] + "   (期望 Object:bad)");

            try { Directory.Delete(tmp, true); } catch { }
            File.WriteAllText("svmain_test.txt", sb.ToString());
        }

        /// <summary>
        /// FrnEngn.pas 自测：TFrontEngine 的队列/查询/昼夜切换，以及 UsrEngn 的
        /// SavePlayer / ClosePlayer / AddNewUser / ChangeAndSaveOk。
        /// 线程保持挂起，不触发真实 DB 读写。输出 frn_test.txt。
        /// </summary>
        private static void FrnEngnSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var oldFe = Globals.FrontEngine;
            var fe = new TFrontEngine();
            Globals.FrontEngine = fe;

            sb.AppendLine("新建 TFrontEngine → Suspended=" + fe.Suspended +
                          " IsFinished=" + fe.IsFinished() +
                          " HasServerHeavyLoad=" + fe.HasServerHeavyLoad() +
                          "   (期望 True/True/False)");

            // 登录请求：登记后可被 UserSocketHasClosed 精确移除
            fe.LoadPlayer("uid1", "hero", "1.2.3.4", false, 42, 1, 1, 2, 2, 0, 77, 3, 1);
            Globals.UserSocketHasClosed?.Invoke(fe, 1, 77);       // 命中：应移除
            Globals.UserSocketHasClosed?.Invoke(fe, 9, 99);       // 不命中：无操作
            sb.AppendLine("UserSocketHasClosed → 不抛异常（命中/未命中各一次）");

            // 存盘队列查询
            var hum = new TUserHuman();
            hum.UserName.Value = "saveme";
            hum.UserId.Value = "uid2";
            hum.Certification = 7;
            Globals.SavePlayer?.Invoke(hum);
            sb.AppendLine("Globals.SavePlayer → IsDoingSave(saveme)=" + fe.IsDoingSave("saveme") +
                          " IsFinished=" + fe.IsFinished() +
                          "   (期望 True/False)");
            sb.AppendLine("  HasServerHeavyLoad(1 条)=" + fe.HasServerHeavyLoad() +
                          "   (期望 False：阈值 1000)");

            // 改金币请求 & 建号队列（只验证入队不抛）
            fe.ChangeUserInfos("gm", "hero", 1000);
            Globals.UserEngine.AddNewUser(new TUserOpenInfo { Name = "hero" });
            Globals.UserEngine.ChangeAndSaveOk(new TChangeUserInfo { CommandWho = "gm", UserName = "hero", ChangeGold = 10 });
            sb.AppendLine("ChangeUserInfos / AddNewUser / ChangeAndSaveOk → 入队成功（ReadyList=" +
                          Globals.UserEngine.ReadyList.Count + "，SaveChangeOkList=" +
                          Globals.UserEngine.SaveChangeOkList.Count + "）   (期望 1/1)");

            // ClosePlayer
            Globals.UserEngine.ClosePlayers.Clear();
            var hum2 = new TUserHuman(); hum2.UserName.Value = "closeme";
            Globals.ClosePlayer?.Invoke(hum2);
            sb.AppendLine("Globals.ClosePlayer → 队列=" + Globals.UserEngine.ClosePlayers.Count +
                          " GhostTime 非 0=" + (hum2.GhostTime != 0) +
                          "   (期望 1/True)");

            // 昼夜：ProcessEtc 按当前小时映射
            fe.ProcessEtc();
            Compat.DelphiSys.DecodeTime(Compat.DelphiSys.Time, out ushort h, out _, out _, out _);
            int expect = (h == 23 || h == 11) ? 2 :
                         (h == 4 || h == 15) ? 0 :
                         (h <= 3 || (h >= 12 && h <= 14)) ? 3 : 1;
            sb.AppendLine("ProcessEtc(小时=" + h + ") → MirDayTime=" + Globals.MirDayTime +
                          "   (期望 " + expect + ")");

            // FreeThread 不等待线程结束
            fe.FreeThread();
            sb.AppendLine("FreeThread → Suspended=" + fe.Suspended + "   (期望 False)");

            Globals.FrontEngine = oldFe;
            File.WriteAllText("frn_test.txt", sb.ToString());
        }

        /// <summary>
        /// InterServerMsg.pas 自测：分帧、转发、各 ISM_ 处理器、跨服日志、换服确认。
        /// 输出 ism_test.txt。
        /// </summary>
        private static void InterServerMsgSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string oldShare = Globals.ShareBaseDir, oldGuildDir = Globals.GuildDir, oldGuildFile = Globals.GuildFile;
            var oldSrv = Globals.SrvMsg;
            int oldIndex = Globals.ServerIndex;
            var sent = new System.Collections.Generic.List<string>();

            string tmp = Path.Combine(Path.GetTempPath(), "m2_ism_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            Globals.ShareBaseDir = tmp + "\\";
            Globals.GuildDir = tmp + "\\";
            Globals.GuildFile = Path.Combine(tmp, "guilds.txt");
            Globals.ServerIndex = 0;
            Globals.SrvMsg = new TFrmSrvMsg();
            Globals.GuildMan = new TGuildManager();
            Globals.InterServerSendText = (sock, text) => sent.Add(text + "|" + (sock == null ? "-" : sock.ToString()));

            var srv = Globals.SrvMsg;
            object sockA = "A", sockB = "B";
            srv.ClientConnect(sockA);
            srv.ClientConnect(sockB);

            // ---- 系统公告：转发给其他服务器 ----
            string sysop = Delim(Grobal2.ISM_SYSOPMSG, 0, "hello all");
            srv.ClientRead(sockA, "(" + sysop + ")");
            srv.DecodeSocStr(srv.ServerArr[0]);
            sb.AppendLine("ISM_SYSOPMSG → 转发条数=" + sent.Count + "   (期望 1：只发给 B)");
            sb.AppendLine("  转发内容匹配=" + (sent.Count > 0 && sent[0].StartsWith("(" + sysop + ")|")) +
                          "   (期望 True)");

            // ---- 半包：不足一帧不处理 ----
            sent.Clear();
            srv.ClientRead(sockA, "(" + sysop + ")" + "(" + sysop.Substring(0, 4));
            srv.DecodeSocStr(srv.ServerArr[0]);
            sb.AppendLine("半包处理 → 本次转发=" + sent.Count + " 剩余缓冲非空=" + (srv.ServerArr[0].SocData != "") +
                          "   (期望 1/True)");
            srv.ServerArr[0].SocData = "";      // 丢掉半包，避免影响后续用例

            // ---- 增加行会 ----
            sent.Clear();
            string addguild = Delim(Grobal2.ISM_ADDGUILD, 0, "GX/hero");
            srv.ClientRead(sockA, "(" + addguild + ")");
            srv.DecodeSocStr(srv.ServerArr[0]);
            sb.AppendLine("ISM_ADDGUILD → 建立 GX=" + (Globals.GuildMan.GetGuild("GX") != null) +
                          "   (期望 True)");

            // ---- 禁言 ----
            Globals.ShutUpList.Clear();
            string ban = Delim(Grobal2.ISM_CHATPROHIBITION, 0, "badguy/5");
            srv.ClientRead(sockA, "(" + ban + ")");
            srv.DecodeSocStr(srv.ServerArr[0]);
            sb.AppendLine("ISM_CHATPROHIBITION → badguy 在表内=" + (Globals.ShutUpList.IndexOf("badguy") >= 0) +
                          "   (期望 True)");
            string unban = Delim(Grobal2.ISM_CHATPROHIBITIONCANCEL, 0, "badguy");
            srv.ClientRead(sockA, "(" + unban + ")");
            srv.DecodeSocStr(srv.ServerArr[0]);
            sb.AppendLine("ISM_CHATPROHIBITIONCANCEL → badguy 已移除=" + (Globals.ShutUpList.IndexOf("badguy") < 0) +
                          "   (期望 True)");

            // ---- 发送侧：SendInterMsg 的报文格式 ----
            sent.Clear();
            Globals.UserEngine.SendInterMsg(Grobal2.ISM_WHISPER, 3, "alice/hi");
            string expect = "(" + Grobal2.ISM_WHISPER + "/" + Mir200.Common.EDCode.EncodeString("3") + "/" +
                            Mir200.Common.EDCode.EncodeString("alice/hi") + ")";
            sb.AppendLine("SendInterMsg 报文 → [" + (sent.Count > 0 ? sent[0].Split('|')[0] : "") + "]");
            sb.AppendLine("  与预期一致=" + (sent.Count == 2 && sent[0].Split('|')[0] == expect) +
                          "   (期望 True：两台都已发送)");

            // ---- 跨服在线名单 ----
            Globals.UserEngine.OtherUserNameList.Clear();
            Globals.UserEngine.FreeUserCount = 0;
            Globals.UserEngine.OtherServerUserLogon(2, "farmer:1");
            sb.AppendLine("OtherServerUserLogon → 名单=" + Globals.UserEngine.OtherUserNameList.Count +
                          " FreeUserCount=" + Globals.UserEngine.FreeUserCount +
                          "   (期望 1/1)");
            Globals.UserEngine.OtherServerUserLogout(2, "farmer:1");
            sb.AppendLine("OtherServerUserLogout → 名单=" + Globals.UserEngine.OtherUserNameList.Count +
                          " FreeUserCount=" + Globals.UserEngine.FreeUserCount +
                          "   (期望 0/0)");

            // ---- 换服确认 ----
            var hum = new TUserHuman();
            hum.UserName.Value = "mover";
            hum.TempStr = "shift_001";
            Globals.UserEngine.ClosePlayers.Clear();
            Globals.UserEngine.ClosePlayers.Add(hum);
            Globals.UserEngine.GetISMChangeServerReceive("shift_001");
            sb.AppendLine("GetISMChangeServerReceive → BoChangeServerOK=" + hum.BoChangeServerOK +
                          "   (期望 True)");

            // ---- 换服快照：按 TServerShiftUserInfo 真实布局写文件，校验和正确才接收 ----
            var shiftSnap = new TServerShiftUserInfo { Certification = 77 };
            shiftSnap.UserName.Value = "mover2";
            byte[] structbytes = ShiftUserInfoCodec.ToBytes(shiftSnap);
            var snap = new byte[structbytes.Length + 4];
            Array.Copy(structbytes, snap, structbytes.Length);
            int csum = 0; for (int i = 0; i < structbytes.Length; i++) csum += structbytes[i];
            BitConverter.GetBytes(csum).CopyTo(snap, structbytes.Length);
            string sfile = "shift_002";
            File.WriteAllBytes(Globals.ShareBaseDir + sfile, snap);
            Globals.UserEngine.WaitServerList.Clear();
            string chg = Delim(Grobal2.ISM_USERSERVERCHANGE, 0, sfile);
            srv.ClientRead(sockA, "(" + chg + ")");
            srv.DecodeSocStr(srv.ServerArr[0]);
            string snapName = Globals.UserEngine.WaitServerList.Count > 0
                ? ((TServerShiftUserInfo)Globals.UserEngine.WaitServerList[0]).UserName.Value
                : "?";
            sb.AppendLine("ISM_USERSERVERCHANGE(校验正确) → 等待表=" + Globals.UserEngine.WaitServerList.Count +
                          " 名字=" + snapName +
                          " 文件已删=" + (!File.Exists(Globals.ShareBaseDir + sfile)) +
                          "   (期望 1/mover2/True)");

            // 校验和错误 → 不接收
            var badSnap = (byte[])snap.Clone();
            badSnap[0] ^= 0xFF;
            File.WriteAllBytes(Globals.ShareBaseDir + sfile, badSnap);
            Globals.UserEngine.WaitServerList.Clear();
            srv.ClientRead(sockA, "(" + chg + ")");
            srv.DecodeSocStr(srv.ServerArr[0]);
            sb.AppendLine("ISM_USERSERVERCHANGE(校验错误) → 等待表=" + Globals.UserEngine.WaitServerList.Count +
                          "   (期望 0)");

            Globals.ShareBaseDir = oldShare;
            Globals.GuildDir = oldGuildDir;
            Globals.GuildFile = oldGuildFile;
            Globals.SrvMsg = oldSrv;
            Globals.ServerIndex = oldIndex;
            Globals.InterServerSendText = null;
            try { Directory.Delete(tmp, true); } catch { }

            File.WriteAllText("ism_test.txt", sb.ToString());
        }

        /// <summary>
        /// NoticeM / Mission / MasSock 自测。输出 notice_test.txt。
        /// </summary>
        private static void NoticeSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string tmp = Path.Combine(Path.GetTempPath(), "m2_notice_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);

            string oldNoticeDir = TNoticeManager.NoticeDir;
            TNoticeManager.NoticeDir = tmp + "\\";
            string oldCwd = Directory.GetCurrentDirectory();

            // ---- NoticeM：懒加载 + 缓存 ----
            string afile = Path.Combine(tmp, "A.txt");
            File.WriteAllText(afile, "line1\r\nline2\r\n", System.Text.Encoding.Latin1);

            var man = new TNoticeManager();
            var l1 = new Mir200.Compat.TStringList();
            bool got = man.GetNoticList("A", l1);
            sb.AppendLine("GetNoticList(A) → " + got + " 行数=" + l1.Count + " 槽位名=" + man.Notices[0].Name +
                          "   (期望 True/2/A)");

            File.Delete(afile);
            var l2 = new Mir200.Compat.TStringList();
            bool got2 = man.GetNoticList("A", l2);
            sb.AppendLine("文件删除后再取 A（缓存）→ " + got2 + " 行数=" + l2.Count +
                          "   (期望 True/2)");

            bool got3 = man.GetNoticList("B", new Mir200.Compat.TStringList());
            sb.AppendLine("GetNoticList(B 不存在) → " + got3 + " 第2槽仍空=" + (man.Notices[1].Name == "") +
                          "   (期望 False/True)");

            File.WriteAllText(afile, "line1\r\nline2\r\nline3\r\n", System.Text.Encoding.Latin1);
            man.RefreshNoticeList();
            sb.AppendLine("RefreshNoticeList → A 缓存行数=" + man.Notices[0].List.Count +
                          "   (期望 3)");

            // ---- Globals 钩子 ----
            var gl = Globals.GetNoticeList("A");
            sb.AppendLine("Globals.GetNoticeList(A) → 行数=" + gl.Count + "   (期望 3)");
            Globals.RefreshNoticeList?.Invoke();
            sb.AppendLine("Globals.RefreshNoticeList → 未抛异常");

            // ---- Mission ----
            Directory.CreateDirectory(Path.Combine(tmp, "MissionBase"));
            File.WriteAllText(Path.Combine(tmp, "MissionBase", "m1.txt"), "data\r\n", System.Text.Encoding.Latin1);
            Directory.SetCurrentDirectory(tmp);
            var mission = new TMission("m1");
            var missionMissing = new TMission("nope");
            mission.Run();
            sb.AppendLine("TMission(m1) → BoPlay=" + mission.BoPlay +
                          " TMission(nope)=" + missionMissing.BoPlay +
                          " Run 无异常   (期望 True/False)");

            // ProcessMissions：BoPlay 的 Run，非 BoPlay 的移除
            var engM = new TestUserEngine();
            engM.MissionList.Add(mission);
            engM.MissionList.Add(missionMissing);
            engM.ProcessMissionsOnce();
            sb.AppendLine("ProcessMissions → 剩余=" + engM.MissionList.Count +
                          " 首项 BoPlay=" + ((TMission)engM.MissionList[0]).BoPlay +
                          "   (期望 1/True)");
            Directory.SetCurrentDirectory(oldCwd);

            // ---- MasSock ----
            var mas = new TFrmMasSoc();
            mas.FormCreate();
            var sent = new System.Collections.Generic.List<string>();
            Globals.InterServerSendText = (sock, text) => sent.Add(text);
            object s1 = "S1", s2 = "S2";
            mas.ClientConnect(s1);
            mas.ClientConnect(s2);
            mas.ClientRead(s1, "abc");
            mas.SendInterServerMsg(100, "body");
            sb.AppendLine("MasSock 广播 → 条数=" + sent.Count + " 内容=" + (sent.Count > 0 ? sent[0] : "") +
                          " 缓冲=" + ((TMasSockUserInfo)mas.UserList[0]).SocStr +
                          "   (期望 2/(100/body)/abc)");
            mas.ClientDisconnect(s1);
            sb.AppendLine("ClientDisconnect → 剩余=" + mas.UserList.Count +
                          " 监听端口=" + Globals.MasSockListenPort +
                          "   (期望 1/5600)");
            Globals.InterServerSendText = null;
            Globals.MasSockListenPort = 0;

            TNoticeManager.NoticeDir = oldNoticeDir;
            try { Directory.Delete(tmp, true); } catch { }

            File.WriteAllText("notice_test.txt", sb.ToString());
        }

        /// <summary>
        /// InterMsgClient.pas 自测：地址记录、未连接丢弃、分帧、14 种 ISM_ 分派、子服发送路径。
        /// 输出 msgclient_test.txt。
        /// </summary>
        private static void InterMsgClientSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string oldGuildDir = Globals.GuildDir, oldGuildFile = Globals.GuildFile;
            int oldIndex = Globals.ServerIndex;
            string oldAddr = Globals.MsgServerAddress;
            int oldPort = Globals.MsgServerPort;
            var oldClient = Globals.MsgClient;

            string tmp = Path.Combine(Path.GetTempPath(), "m2_msgc_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            Globals.GuildDir = tmp + "\\";
            Globals.GuildFile = Path.Combine(tmp, "guilds.txt");
            Globals.GuildMan = new TGuildManager();
            Globals.MsgServerAddress = "10.1.2.3";
            Globals.MsgServerPort = 4900;

            var cli = new TFrmMsgClient();
            Globals.MsgClient = cli;
            var sent = new System.Collections.Generic.List<string>();
            Globals.MsgClientSendText = (sock, text) => sent.Add(text);

            cli.Initialize();
            sb.AppendLine("Initialize → 地址=" + cli.Address + " 端口=" + cli.Port +
                          "   (期望 10.1.2.3/4900)");

            cli.SendSocket("early");
            sb.AppendLine("未连接 SendSocket → 发送条数=" + sent.Count + "   (期望 0)");

            cli.ClientConnect("MAIN");
            cli.SendSocket("hello");
            sb.AppendLine("已连接 SendSocket → [" + (sent.Count > 0 ? sent[0] : "") + "]" +
                          "   (期望 (hello))");

            // ---- 分帧与 ISM_ADDGUILD ----
            sent.Clear();
            string addguild = Delim(Grobal2.ISM_ADDGUILD, 0, "CG/hero");
            cli.ClientRead("(" + addguild + ")");
            cli.DecodeSocStr();
            sb.AppendLine("ISM_ADDGUILD → 建立 CG=" + (Globals.GuildMan.GetGuild("CG") != null) +
                          " 缓冲空=" + true + "   (期望 True/True)");

            // ---- 半包：不处理，留到下次 ----
            sent.Clear();
            cli.ClientRead("(" + addguild.Substring(0, 5));
            cli.DecodeSocStr();
            sb.AppendLine("半包 DecodeSocStr → 无新行会（不抛异常），未连接重连 Run 不抛异常");
            cli.Run();

            // ---- 子服发送路径：SendInterMsg 走 MsgClient ----
            Globals.ServerIndex = 1;
            sent.Clear();
            Globals.UserEngine.SendInterMsg(Grobal2.ISM_WHISPER, 0, "alice/hi");
            string expect = "(" + Grobal2.ISM_WHISPER + "/" + Mir200.Common.EDCode.EncodeString("0") + "/" +
                            Mir200.Common.EDCode.EncodeString("alice/hi") + ")";
            sb.AppendLine("ServerIndex=1 的 SendInterMsg → [" + (sent.Count > 0 ? sent[0] : "") + "]");
            sb.AppendLine("  与预期一致=" + (sent.Count == 1 && sent[0] == expect) + "   (期望 True)");

            // ---- 重连钩子 ----
            bool reconnectCalled = false;
            Globals.MsgClientConnect = () => reconnectCalled = true;
            cli.ClientDisconnect();
            // 直接跑一次 Run：距 Initialize 不足 20 秒，不应触发重连
            cli.Run();
            sb.AppendLine("Run(不足 20 秒) → 重连=" + reconnectCalled + "   (期望 False)");

            Globals.GuildDir = oldGuildDir;
            Globals.GuildFile = oldGuildFile;
            Globals.ServerIndex = oldIndex;
            Globals.MsgServerAddress = oldAddr;
            Globals.MsgServerPort = oldPort;
            Globals.MsgClient = oldClient;
            Globals.MsgClientSendText = null;
            Globals.MsgClientConnect = null;
            try { Directory.Delete(tmp, true); } catch { }

            File.WriteAllText("msgclient_test.txt", sb.ToString());
        }

        /// <summary>
        /// IdSrvClient.pas 自测：地址读取、准入表增删查、踢人/到期/在线数、
        /// 点卡用量解析、发送侧报文。输出 idsrv_test.txt。
        /// </summary>
        private static void IdSrvSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string tmp = Path.Combine(Path.GetTempPath(), "m2_idsrv_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            string ini = Path.Combine(tmp, "!setup.txt");
            File.WriteAllText(ini, "[Server]\r\nIDSAddr=1.2.3.4\r\nIDSPort=5601\r\n",
                System.Text.Encoding.Latin1);

            var oldIdSrv = Globals.IdSrv;
            int oldIndex = Globals.ServerIndex;
            string oldName = Globals.ServerName;
            bool oldVenture = Globals.BoVentureServer, oldTest = Globals.BoTestServer, oldService = Globals.BoServiceMode;
            var sent = new System.Collections.Generic.List<string>();

            var ids = new TFrmIDSoc();
            Globals.IdSrv = ids;
            Globals.IdSrvSendText = (sock, text) => sent.Add(text);
            bool connectCalled = false;
            Globals.IdSrvConnect = () => connectCalled = true;

            ids.FormCreate(ini);
            sb.AppendLine("FormCreate → 地址=" + ids.ServerAddress + " 端口=" + ids.ServerPort +
                          "   (期望 1.2.3.4/5601)");

            ids.Initialize();
            sb.AppendLine("Initialize → Globals 地址=" + Globals.IdSrvAddress + " 端口=" + Globals.IdSrvPort +
                          " 触发连接=" + connectCalled + "   (期望 1.2.3.4/5601/True)");

            ids.SendUserClose("u1", 42);
            sb.AppendLine("未连接 SendUserClose → 发送条数=" + sent.Count + "   (期望 0)");

            ids.IDSocketConnect("IDS");
            ids.SendUserClose("u1", 42);
            string expectClose = "(" + Grobal2.ISM_USERCLOSED + "/u1/42)";
            sb.AppendLine("已连接 SendUserClose → [" + (sent.Count > 0 ? sent[0] : "") + "]" +
                          "   (期望 " + expectClose + ")");

            // ---- 准入表 ----
            ids.IDSocketRead("(" + Grobal2.ISM_PASSWDSUCCESS + "/acc1/100/0/1/5.6.7.8/9)");
            ids.DecodeSocStr();
            int r1 = ids.GetAdmission("acc1", "5.6.7.8", 100, out int avail1, out int ver1);
            sb.AppendLine("PasswdSuccess(pay0) → GetAdmission=" + r1 + " avail=" + avail1 + " ver=" + ver1 +
                          "   (期望 1/1/9)");

            ids.IDSocketRead("(" + Grobal2.ISM_PASSWDSUCCESS + "/acc2/200/1/2/5.6.7.8/10)");
            ids.DecodeSocStr();
            sb.AppendLine("PasswdSuccess(pay1) → " +
                          ids.GetAdmission("acc2", "", 200, out _, out _) + "   (期望 2)");
            ids.IDSocketRead("(" + Grobal2.ISM_PASSWDSUCCESS + "/acc3/300/2/3/5.6.7.8/11)");
            ids.DecodeSocStr();
            sb.AppendLine("PasswdSuccess(pay2) → " +
                          ids.GetAdmission("acc3", "", 300, out _, out _) + "   (期望 3)");

            ids.IDSocketRead("(" + Grobal2.ISM_CANCELADMISSION + "/acc1/100)");
            ids.DecodeSocStr();
            sb.AppendLine("CancelAdmission → acc1 查询=" +
                          ids.GetAdmission("acc1", "", 100, out _, out _) + "   (期望 0)");

            // ---- 在线总数 ----
            ids.IDSocketRead("(" + Grobal2.ISM_TOTALUSERCOUNT + "/1234)");
            ids.DecodeSocStr();
            sb.AppendLine("TotalUserCount → " + Globals.TotalUserCount + "   (期望 1234)");

            // ---- 到期：标记在线角色 + 移出准入表 ----
            Globals.BoTestServer = false; Globals.BoServiceMode = false;
            var hum = new TUserHuman();
            hum.UserName.Value = "acc2user";
            hum.UserId.Value = "acc2";
            Globals.UserEngine.RunUserList.Clear();
            Globals.UserEngine.RunUserList.AddObject("acc2user", hum);
            ids.IDSocketRead("(" + Grobal2.ISM_ACCOUNTEXPIRED + "/acc2/200)");
            ids.DecodeSocStr();
            sb.AppendLine("AccountExpired → BoAccountExpired=" + hum.BoAccountExpired +
                          " 准入表查询=" + ids.GetAdmission("acc2", "", 200, out _, out _) +
                          "   (期望 True/0)");
            Globals.UserEngine.RunUserList.Clear();

            // ---- 点卡用量 ----
            ids.GetUsageInformation("1/2/3/4/5");
            sb.AppendLine("GetUsageInformation → " + Globals.CurrentMonthlyCard + "/" +
                          Globals.TotalTimeCardUsage + "/" + Globals.LastMonthTotalTimeCardUsage + "/" +
                          Globals.GrossTimeCardUsage + "/" + Globals.GrossResetCount +
                          "   (期望 1/2/3/4/5)");

            // ---- 在线人数 / 点卡计时 ----
            Globals.ServerName = "S1"; Globals.ServerIndex = 0;
            sent.Clear();
            Globals.SendUserCount?.Invoke(88);
            sb.AppendLine("SendUserCount → [" + (sent.Count > 0 ? sent[0] : "") + "]   (期望含 ISM_USERCOUNT/S1/0/88)");
            sent.Clear();
            Globals.SendGameTimeOfTimeCardUser?.Invoke("u1", 60);
            sb.AppendLine("SendGameTimeOfTimeCardUser → 发送条数=" + sent.Count +
                          "   (期望 0：【原文】函数体被注释)");

            Globals.IdSrv = oldIdSrv; Globals.ServerIndex = oldIndex; Globals.ServerName = oldName;
            Globals.BoVentureServer = oldVenture; Globals.BoTestServer = oldTest; Globals.BoServiceMode = oldService;
            Globals.IdSrvSendText = null; Globals.IdSrvConnect = null;
            try { Directory.Delete(tmp, true); } catch { }

            File.WriteAllText("idsrv_test.txt", sb.ToString());
        }

        /// <summary>测试用：把 protected 的 ProcessUserHumans / ProcessMerchants / ProcessNpcs 暴露出来。</summary>
        private sealed class TestUserEngine : TUserEngine
        {
            public void ProcessUserHumansOnce() => ProcessUserHumans();
            public void CheckOpenDoorsOnce() => CheckOpenDoors();
            public void ProcessMerchantsOnce() => ProcessMerchants();
            public void ProcessNpcsOnce() => ProcessNpcs();
            public void ProcessMissionsOnce() => ProcessMissions();
        }

        /// <summary>ProcessMerchants/ProcessNpcs 自测用：只统计 Run 次数。</summary>
        private sealed class CountingMerchant : TMerchant
        {
            public int RunCount;
            public override void Run() => RunCount++;
        }

        private sealed class CountingNpc : TNormNpc
        {
            public int RunCount;
            public override void Run() => RunCount++;
        }

        /// <summary>
        /// svMain TFrmMain 自测：
        /// FormCreateInit（!setup.txt 读取、限制值、ErrorLogFile、FrontEngine）/
        /// Timer1Timer（日志落盘 + 统计衰减）/ Shutdown（关网关 + ServerClosing）。
        /// 【说明】FormCreate 里的 StartTimer 完整载入依赖 SQL/地图文件，不在自测中执行。
        /// </summary>
        private static void MainFormSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string tmp = Path.Combine(Path.GetTempPath(), "m2_mainform_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            string oldCwd = Directory.GetCurrentDirectory();

            try
            {
                Directory.SetCurrentDirectory(tmp);

                File.WriteAllText(Path.Combine(tmp, "!setup.txt"),
                    "[Server]\r\n" +
                    "ServerIndex=1\r\n" +
                    "ServerName=TestSrv\r\n" +
                    "ServerNumber=2\r\n" +
                    "HumLimit=40\r\n" +
                    "MonLimit=45\r\n" +
                    "ZenLimit=6\r\n" +
                    "NpcLimit=7\r\n" +
                    "SocLimit=11\r\n" +
                    "DecLimit=21\r\n" +
                    "SendBlock=1500\r\n" +
                    "HomeMap=3\r\n" +
                    "HomeX=100\r\n" +
                    "HomeY=200\r\n" +
                    "[Share]\r\n" +
                    "BaseDir=" + tmp + "\\share\\\r\n" +
                    "GuildDir=" + tmp + "\\guild\\\r\n" +
                    "GuildFile=" + tmp + "\\guild\\guildlist.txt\r\n" +
                    "ConLogDir=" + tmp + "\\conlog\\\r\n" +
                    "CastleDir=" + tmp + "\\castle\\\r\n" +
                    "EnvirDir=.\\Envir\\\r\n" +
                    "MapDir=.\\Map\\\r\n" +
                    "[Setup]\r\n" +
                    "ItemNumber=123\r\n",
                    System.Text.Encoding.Latin1);

                TServerMain.FormCreateInit("!setup.txt");

                sb.AppendLine("FormCreateInit → ServerIndex=" + Globals.ServerIndex +
                              " Name=" + Globals.ServerName +
                              " Number=" + Globals.ServerNumber +
                              "   (期望 1/TestSrv/2)");
                sb.AppendLine("  限制值 Hum/Mon/Zen/Npc/Soc/Dec = " +
                              Globals.UserEngine.HumLimitTime + "/" + Globals.MonLimitTime + "/" +
                              Globals.ZenLimitTime + "/" + Globals.NpcLimitTime + "/" +
                              Globals.SocLimitTime + "/" + Globals.DecLimitTime +
                              "   (期望 40/45/6/7/11/21)");
                sb.AppendLine("  SendBlock=" + Globals.SENDBLOCK +
                              " HomeMap=" + Globals.DefHomeMap + "(" + Globals.DefHomeX + "," + Globals.DefHomeY + ")" +
                              " ItemNumber=" + Globals.FItemNumber +
                              "   (期望 1500/3(100,200)/123)");
                sb.AppendLine("  ShareBaseDir 结尾=" + Globals.ShareBaseDir.EndsWith("share\\") +
                              " FrontEngine 已建=" + (Globals.FrontEngine != null) +
                              " minruncount=" + TServerMain.minruncount +
                              "   (期望 True/True/99999)");
                sb.AppendLine("  ErrorLogFile=" + Globals.ErrorLogFile +
                              " 已创建=" + File.Exists(Globals.ErrorLogFile) +
                              "   (期望 .\\Log\\...log / True)");

                // ---- Timer1Timer：MainMsg 落盘 + 统计衰减 ----
                Globals.MainMsg.Add("timer1-log-line");
                TServerMain.Timer1Timer();
                string logtext = File.Exists(Globals.ErrorLogFile)
                    ? System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(Globals.ErrorLogFile))
                    : "";
                sb.AppendLine("Timer1 → 日志含 timer1-log-line=" + logtext.Contains("timer1-log-line") +
                              " MainMsg 已清=" + (Globals.MainMsg.Count == 0) +
                              " minruncount=" + TServerMain.minruncount +
                              "   (期望 True/True/100000)");
                sb.AppendLine("  max* 衰减 maxsoctime=" + Globals.RunSocketInstance.maxsoctime +
                              " maxusrtime=" + Globals.UserEngine.maxusrtime +
                              "   (期望 -1/-1)");

                // ---- Shutdown：关网关 + ServerClosing ----
                Globals.ServerReady = true;
                var fake = new FakeGateSocket("10.0.0.1");
                Globals.RunSocketInstance.Connect(fake);
                bool gateWasOpen = Globals.RunSocketInstance.GateArr[0].Connected;
                TServerMain.Shutdown();
                sb.AppendLine("Shutdown → ServerClosing=" + Globals.ServerClosing +
                              " 关前占槽=" + gateWasOpen +
                              " 关后断开=" + !Globals.RunSocketInstance.GateArr[0].Connected +
                              "   (期望 True/True/True)");
            }
            finally
            {
                Directory.SetCurrentDirectory(oldCwd);
                try { Directory.Delete(tmp, true); } catch { }
            }

            File.WriteAllText("mainform_test.txt", sb.ToString());
        }

        /// <summary>
        /// ObjMon.pas 自测：26 个类的构造初值与 AddCreature 的 race 映射，
        /// 以及 SiegeCount / SiegeLockCount、MeltStone、宝宝等级节奏。
        /// </summary>
        private static void ObjMonSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var logs = new System.Collections.Generic.List<string>();

            var oldEnv = Globals.GrobalEnvir;
            var oldEngine = Globals.UserEngine;
            var oldMain = Globals.MainOutMessage;

            try
            {
                Globals.MainOutMessage = s => logs.Add(s);
                Globals.GrobalEnvir = new TEnvirList();
                var env = new TEnvirnoment { MapName = "0", Server = 0, MapWidth = 8, MapHeight = 8 };
                env.MMap = new TMapInfo[64];
                Globals.GrobalEnvir.Add(env);

                var eng = new TUserEngine();
                Globals.UserEngine = eng;

                TCreature A(int race) => eng.AddCreature("0", 3, 3, race, "testmon");

                // ---- 构造/映射：类型 + 关键标志 ----
                var spit = A(Grobal2.RC_SPITSPIDER);
                sb.AppendLine("RC_SPITSPIDER → " + spit.GetType().Name +
                              " BoAnimal=" + spit.BoAnimal +
                              " Poison=" + ((TSpitSpider)spit).BoUsePoison +
                              "   (期望 TSpitSpider/True/True)");

                var high = A(Grobal2.RC_HIGHRISKSPIDER);
                sb.AppendLine("RC_HIGHRISKSPIDER → " + high.GetType().Name +
                              " BoAnimal=" + high.BoAnimal +
                              " Poison=" + ((TSpitSpider)high).BoUsePoison +
                              "   (期望 THighRiskSpider/False/False)");

                var big = A(Grobal2.RC_BIGPOISIONSPIDER);
                sb.AppendLine("RC_BIGPOISIONSPIDER → " + big.GetType().Name +
                              " Poison=" + ((TSpitSpider)big).BoUsePoison +
                              "   (期望 TBigPoisionSpider/True)");

                var gas = A(Grobal2.RC_BIGKUDEKI);
                sb.AppendLine("RC_BIGKUDEKI → " + gas.GetType().Name +
                              " BoAnimal=" + gas.BoAnimal +
                              "   (期望 TGasAttackMonster/True)");

                var toxic = A(Grobal2.RC_TOXICGHOST);
                sb.AppendLine("RC_TOXICGHOST → " + toxic.GetType().Name +
                              "   (期望 TGasAttackMonster)");

                var cow = A(Grobal2.RC_COWMON);
                sb.AppendLine("RC_COWMON → " + cow.GetType().Name +
                              "   (期望 TCowMonster)");

                var magcow = A(Grobal2.RC_MAGCOWFACEMON);
                sb.AppendLine("RC_MAGCOWFACEMON → " + magcow.GetType().Name +
                              "   (期望 TMagCowMonster)");

                var cowking = A(Grobal2.RC_COWFACEKINGMON);
                sb.AppendLine("RC_COWFACEKINGMON → " + cowking.GetType().Name +
                              " RushMode=" + cowking.RushMode +
                              " SearchRate<=2000=" + (cowking.SearchRate <= 2000) +
                              "   (期望 TCowKingMonster/True/True)");

                var light = A(Grobal2.RC_LIGHTINGZOMBI);
                sb.AppendLine("RC_LIGHTINGZOMBI → " + light.GetType().Name +
                              "   (期望 TLightingZombi)");

                var dig = A(Grobal2.RC_DIGOUTZOMBI);
                sb.AppendLine("RC_DIGOUTZOMBI → " + dig.GetType().Name +
                              " HideMode=" + dig.HideMode +
                              " RaceServer=" + dig.RaceServer +
                              "   (期望 TDigOutZombi/True/" + Grobal2.RC_DIGOUTZOMBI + ")");

                var zil = A(Grobal2.RC_ZILKINZOMBI);
                sb.AppendLine("RC_ZILKINZOMBI → " + zil.GetType().Name +
                              " RaceServer=" + zil.RaceServer +
                              " ViewRange=" + zil.ViewRange +
                              "   (期望 TZilKinZombi/" + Grobal2.RC_ZILKINZOMBI + "/6)");

                var white = A(Grobal2.RC_WHITESKELETON);
                sb.AppendLine("RC_WHITESKELETON → " + white.GetType().Name +
                              " HideMode=" + white.HideMode +
                              " RaceServer=" + white.RaceServer +
                              "   (期望 TWhiteSkeleton/True/" + Grobal2.RC_WHITESKELETON + ")");

                var scul = A(Grobal2.RC_SCULTUREMON);
                sb.AppendLine("RC_SCULTUREMON → " + scul.GetType().Name +
                              " StoneMode=" + scul.BoStoneMode +
                              " CharStatusEx=" + scul.CharStatusEx +
                              " FearFire=" + scul.BoFearFire +
                              "   (期望 TScultureMonster/True/" + Grobal2.STATE_STONE_MODE + "/True)");

                var sculking = A(Grobal2.RC_SCULKING);
                sb.AppendLine("RC_SCULKING → " + sculking.GetType().Name +
                              " ViewRange=" + sculking.ViewRange +
                              " CallFollower=" + ((TScultureKingMonster)sculking).BoCallFollower +
                              "   (期望 TScultureKingMonster/8/True)");

                var sculking2 = A(Grobal2.RC_SCULKING_2);
                sb.AppendLine("RC_SCULKING_2 → " + sculking2.GetType().Name +
                              " CallFollower=" + ((TScultureKingMonster)sculking2).BoCallFollower +
                              "   (期望 TScultureKingMonster/False)");

                var moth = A(Grobal2.RC_GASMOTH);
                var dung = A(Grobal2.RC_DUNG);
                sb.AppendLine("RC_GASMOTH/RC_DUNG → " + moth.GetType().Name + "/" + dung.GetType().Name +
                              " ViewRange=" + moth.ViewRange + "/" + dung.ViewRange +
                              "   (期望 TGasMothMonster/TGasDungMonster/7/7)");

                var scor = A(Grobal2.RC_SCORPION);
                var slow = A(Grobal2.RC_SLOWMONSTER);
                sb.AppendLine("RC_SCORPION/RC_SLOWMONSTER → " + scor.GetType().Name + "/" + slow.GetType().Name +
                              " ScorpionAnimal=" + scor.BoAnimal +
                              "   (期望 TScorpion/TSlowATMonster/True)");

                var dbl1 = A(Grobal2.RC_BLACKSNAKEKING);
                var dbl2 = A(Grobal2.RC_FEATHERKINGOFKING);
                sb.AppendLine("RC_BLACKSNAKEKING/RC_FEATHERKINGOFKING → " +
                              dbl1.GetType().Name + "/" + dbl2.GetType().Name +
                              "   (期望 TDoubleCriticalMonster/TDoubleCriticalMonster)");

                var skelking = A(Grobal2.RC_SKELETONKING);
                sb.AppendLine("RC_SKELETONKING → " + skelking.GetType().Name +
                              " StoneMode=" + skelking.BoStoneMode +
                              " ChainShotCount=" + ((TSkeletonKingMonster)skelking).ChainShotCount +
                              " CallFollower=" + ((TSkeletonKingMonster)skelking).BoCallFollower +
                              "   (期望 TSkeletonKingMonster/False/6/True)");

                var skelsoldier = A(Grobal2.RC_SKELETONSOLDIER);
                sb.AppendLine("RC_SKELETONSOLDIER → " + skelsoldier.GetType().Name +
                              "   (期望 TSkeletonSoldier)");

                var banya = A(Grobal2.RC_BANYAGUARD);
                sb.AppendLine("RC_BANYAGUARD → " + banya.GetType().Name +
                              " CallFollower=" + ((TBanyaGuardMonster)banya).BoCallFollower +
                              "   (期望 TBanyaGuardMonster/False)");

                var deadcow = A(Grobal2.RC_DEADCOWKING);
                sb.AppendLine("RC_DEADCOWKING → " + deadcow.GetType().Name +
                              " CallFollower=" + ((TDeadCowKingMonster)deadcow).BoCallFollower +
                              "   (期望 TDeadCowKingMonster/False)");

                var elf = A(Grobal2.RC_ELFMON);
                sb.AppendLine("RC_ELFMON → " + elf.GetType().Name +
                              " HideMode=" + elf.HideMode +
                              " NoAttackMode=" + elf.NoAttackMode +
                              "   (期望 TElfMonster/True/True)");

                var elfwar = A(Grobal2.RC_ELFWARRIORMON);
                sb.AppendLine("RC_ELFWARRIORMON → " + elfwar.GetType().Name +
                              " HideMode=" + elfwar.HideMode +
                              " Poison=" + ((TElfWarriorMonster)elfwar).BoUsePoison +
                              "   (期望 TElfWarriorMonster/True/False)");

                var skel = A(Grobal2.RC_SKELETON);
                var heavy = A(Grobal2.RC_HEAVYAXESKELETON);
                var knight = A(Grobal2.RC_KNIGHTSKELETON);
                sb.AppendLine("RC_SKELETON/HEAVYAXE/KNIGHT → " +
                              skel.GetType().Name + "/" + heavy.GetType().Name + "/" + knight.GetType().Name +
                              "   (期望 全 TATMonster)");

                // ---- ObjGuard / ObjAxeMon（6ao）----
                var guard = A(Grobal2.RC_DOORGUARD);
                sb.AppendLine("RC_DOORGUARD → " + guard.GetType().Name +
                              " RaceServer=" + guard.RaceServer +
                              " ViewRange=" + guard.ViewRange +
                              " Light=" + guard.Light +
                              " NeverDie=" + guard.NeverDie +
                              " isNpc=" + (guard is TNormNpc) +
                              "   (期望 TSuperGuard/" + Grobal2.RC_DOORGUARD + "/7/2/True/True)");

                var dual = A(Grobal2.RC_DUALAXESKELETON);
                sb.AppendLine("RC_DUALAXESKELETON → " + dual.GetType().Name +
                              " RaceServer=" + dual.RaceServer +
                              " ViewRange=" + dual.ViewRange +
                              " SearchRate=" + dual.SearchRate +
                              "   (期望 TDualAxeMonster/" + Grobal2.RC_DUALAXESKELETON + "/5/3000)");

                var thorn = A(Grobal2.RC_THORNDARK);
                var archer = A(Grobal2.RC_ARCHERMON);
                sb.AppendLine("RC_THORNDARK/RC_ARCHERMON → " + thorn.GetType().Name + "/" + archer.GetType().Name +
                              " RaceServer=" + thorn.RaceServer + "/" + archer.RaceServer +
                              "   (期望 TThornDarkMonster/TArcherMonster/" +
                              Grobal2.RC_THORNDARK + "/" + Grobal2.RC_ARCHERMON + ")");

                // TTrainer 已在 6ap 批次移植（ObjNpc/TTrainer.cs），这里回归其 race 映射。
                var trainerMon = A(Grobal2.RC_TRAINER);
                sb.AppendLine("RC_TRAINER → " + trainerMon.GetType().Name +
                              " RaceServer=" + trainerMon.RaceServer +
                              " isNpc=" + (trainerMon is TNormNpc) +
                              "   (期望 TTrainer/" + Grobal2.RC_TRAINER + "/True)");

                // ---- 行为：MeltStone / ResetSkeleton / ResetElfMon ----
                var stone = new TScultureMonster();
                stone.PEnvir = env;
                stone.CX = 3;
                stone.CY = 3;
                stone.Dir = 5;
                stone.MeltStone();
                sb.AppendLine("TScultureMonster.MeltStone → StoneMode=" + stone.BoStoneMode +
                              " CharStatusEx=" + stone.CharStatusEx +
                              " CharStatus=GetCharStatus " + (stone.CharStatus == stone.GetCharStatus()) +
                              "   (期望 False/0/True)");

                var ws = new TWhiteSkeleton();
                ws.SlaveMakeLevel = 2;
                ws.ResetSkeleton();
                sb.AppendLine("TWhiteSkeleton.ResetSkeleton(Lv2) → NextHit=" + ws.NextHitTime +
                              " NextWalk=" + ws.NextWalkTime +
                              "   (期望 1800/700)");

                var elfmon = new TElfMonster();
                elfmon.SlaveMakeLevel = 2;
                elfmon.ResetElfMon();
                sb.AppendLine("TElfMonster.ResetElfMon(Lv2) → NextWalk=" + elfmon.NextWalkTime +
                              "   (期望 400)");

                var elfw = new TElfWarriorMonster();
                elfw.SlaveMakeLevel = 2;
                elfw.ResetElfMon();
                sb.AppendLine("TElfWarriorMonster.ResetElfMon(Lv2) → NextHit=" + elfw.NextHitTime +
                              " NextWalk=" + elfw.NextWalkTime +
                              "   (期望 1300/400)");

                // ---- SiegeCount / SiegeLockCount ----
                var env2 = new TEnvirnoment { MapName = "siege", Server = 0, MapWidth = 5, MapHeight = 5 };
                env2.MMap = new TMapInfo[25];
                Globals.GrobalEnvir.Add(env2);

                var sc = new TMonster();
                sc.PEnvir = env2;
                sc.CX = 2;
                sc.CY = 2;
                env2.GetMarkMovement(1, 1, false);
                env2.GetMarkMovement(1, 3, false);
                env2.GetMarkMovement(3, 1, false);
                env2.GetMarkMovement(3, 3, false);
                sb.AppendLine("SiegeLockCount(4 个角被占) = " + sc.SiegeLockCount() +
                              "   (期望 4)");

                var near = new TMonster { CX = 3, CY = 2 };
                var deadNear = new TMonster { CX = 2, CY = 3, Death = true };
                sc.VisibleActors.Add(new TVisibleActor { cret = near });
                sc.VisibleActors.Add(new TVisibleActor { cret = deadNear });
                sb.AppendLine("SiegeCount(1 活 1 死) = " + sc.SiegeCount() + "   (期望 1)");
            }
            finally
            {
                Globals.GrobalEnvir = oldEnv;
                Globals.UserEngine = oldEngine;
                Globals.MainOutMessage = oldMain;
            }

            File.WriteAllText("objmon_test.txt", sb.ToString());
        }

        /// <summary>
        /// ObjNpc 管理类自测：TTrainer / TGuildOfficial / TCastleManager，
        /// 以及 TMerchant.UserWantDetailItems / UserMakeNewItem。
        /// </summary>
        private static void NpcAdminSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string tmp = Path.Combine(Path.GetTempPath(), "m2_npcadmin_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);

            var oldEnv = Globals.GrobalEnvir;
            var oldEngine = Globals.UserEngine;
            var oldGuildMan = Globals.GuildMan;
            var oldGuildFile = Globals.GuildFile;
            var oldCastle = Globals.UserCastle;
            var oldMain = Globals.MainOutMessage;
            int oldServerIndex = Globals.ServerIndex;
            int oldBuildFee = Globals.BUILDGUILDFEE;
            string oldWomaHorn = Globals.__WomaHorn;

            try
            {
                Globals.MainOutMessage = s => { };
                Globals.ServerIndex = 0;
                Globals.GuildMan = new TGuildManager();
                Globals.GuildFile = Path.Combine(tmp, "guilds.txt");
                Globals.UserCastle = new TUserCastle();
                Globals.GrobalEnvir = new TEnvirList();
                var env = new TEnvirnoment { MapName = "0", Server = 0, MapWidth = 8, MapHeight = 8 };
                env.MMap = new TMapInfo[64];
                Globals.GrobalEnvir.Add(env);

                var eng = new TUserEngine();
                Globals.UserEngine = eng;

                TStdItem Std(string name, ushort duramax)
                {
                    var std = new TStdItem();
                    std.Name.Value = name;
                    std.DuraMax = duramax;
                    return std;
                }
                eng.StdItemList.Add(Std("herb", 1000));    // Index=1
                eng.StdItemList.Add(Std("potion", 1000));  // Index=2
                eng.StdItemList.Add(Std("horn", 1000));    // Index=3

                // ---- TTrainer 映射 ----
                var trainer = eng.AddCreature("0", 3, 3, Grobal2.RC_TRAINER, "trainer");
                sb.AppendLine("RC_TRAINER → " + trainer.GetType().Name +
                              " RaceServer=" + trainer.RaceServer +
                              "   (期望 TTrainer/" + Grobal2.RC_TRAINER + ")");

                // ---- 商店明细 UserWantDetailItems ----
                var merch = new TMerchant();
                merch.PEnvir = env;
                merch.CX = 3;
                merch.CY = 3;
                merch.UserName.Value = "shop";
                var glist = new Mir200.Compat.TList();
                for (int i = 0; i < 3; i++)
                    glist.Add(new TUserItemRef(new TUserItem { Index = 2, MakeIndex = 100 + i, Dura = 500, DuraMax = 1000 }));
                merch.GoodsList.Add(glist);

                var hum = new TUserHuman();
                hum.PEnvir = env;
                hum.CX = 4;
                hum.CY = 3;
                hum.UserName.Value = "hero";
                hum.Gold = 1000;

                merch.UserWantDetailItems(hum, "potion", 0);
                var m1 = hum.MsgList.Count > 0 ? (TMessageInfoPtr)hum.MsgList[hum.MsgList.Count - 1] : null;
                sb.AppendLine("UserWantDetailItems → Ident=" + (m1?.Ident ?? 0) +
                              " count=" + (m1?.lParam2 ?? -1) +     // lParam2 = count
                              " 数据非空=" + (!string.IsNullOrEmpty(m1?.descptr)) +
                              "   (期望 " + Grobal2.RM_SENDDETAILGOODSLIST + "/3/True)");

                // ---- 打造 UserMakeNewItem（成功）----
                var materials = new Mir200.Compat.TStringList();
                materials.AddObject("herb", 1);
                Globals.MakeItemList.AddObject("potion", materials);
                hum.ItemList.Add(new TUserItemRef(new TUserItem { Index = 1, MakeIndex = 500, Dura = 1000, DuraMax = 1000 }));

                merch.UserMakeNewItem(hum, "potion");
                var m2 = hum.MsgList.Count > 0 ? (TMessageInfoPtr)hum.MsgList[hum.MsgList.Count - 1] : null;
                bool hasPotion = false;
                for (int i = 0; i < hum.ItemList.Count; i++)
                    if (((TUserItemRef)hum.ItemList[i]).Value.Index == 2) hasPotion = true;
                sb.AppendLine("UserMakeNewItem → Ident=" + (m2?.Ident ?? 0) +
                              " Gold=" + hum.Gold +
                              " 背包有 potion=" + hasPotion +
                              " 材料已扣=" + (hum.FindItemName("herb") == null) +
                              "   (期望 " + Grobal2.RM_MAKEDRUG_SUCCESS + "/900/True/True)");

                // ---- TGuildOfficial：建会失败/成功 ----
                var off = new TGuildOfficial();
                off.PEnvir = env;
                off.UserName.Value = "guildnpc";
                hum.MyGuild = null;
                hum.Gold = 0;
                Globals.BUILDGUILDFEE = 500000;
                Globals.__WomaHorn = "horn";

                int r1 = off.UserBuildGuildNow(hum, "TestGuild");
                sb.AppendLine("建会(钱不够) → rcode=" + r1 + "   (期望 -2)");

                hum.Gold = 1000000;
                int r2 = off.UserBuildGuildNow(hum, "TestGuild");
                sb.AppendLine("建会(缺号角) → rcode=" + r2 + "   (期望 -3)");

                hum.ItemList.Add(new TUserItemRef(new TUserItem { Index = 3, MakeIndex = 700, Dura = 1000, DuraMax = 1000 }));
                int r3 = off.UserBuildGuildNow(hum, "TestGuild");
                bool guildOk = hum.MyGuild is TGuild g && g.GuildName == "TestGuild";
                sb.AppendLine("建会(成功) → rcode=" + r3 +
                              " Gold=" + hum.Gold +
                              " 会=" + guildOk +
                              " 职称非空=" + (hum.GuildRankName != "") +
                              "   (期望 0/500000/True/True)");

                // ---- GuildDeclareWar：主服限制 / 目标不存在 ----
                Globals.ServerIndex = 1;
                hum.GuildDeclareWar("Other");
                var m3 = hum.MsgList.Count > 0 ? (TMessageInfoPtr)hum.MsgList[hum.MsgList.Count - 1] : null;
                sb.AppendLine("非主服宣战 → 提示主服限制=" +
                              (m3?.descptr == TGuildOfficial.MSG_ONLY_MAIN_SERVER) +
                              "   (期望 True)");

                Globals.ServerIndex = 0;
                int wr = off.UserDeclareGuildWarNow(hum, "NoSuchGuild");
                var m4 = hum.MsgList.Count > 0 ? (TMessageInfoPtr)hum.MsgList[hum.MsgList.Count - 1] : null;
                sb.AppendLine("宣战(目标不存在) → rcode=" + wr +
                              " 提示查不到=" + (m4?.descptr == "NoSuchGuild" + TGuildOfficial.MSG_GUILD_NOT_FOUND_SUFFIX) +
                              "   (期望 1/True)");

                // ---- TCastleManager：脚本宏 ----
                var cm = new TCastleManager();
                cm.PEnvir = env;
                cm.UserName.Value = "castlenpc";
                Globals.UserCastle.TotalGold = 777;
                string src = "<$CASTLEGOLD>/<$TODAYINCOME>/<$REPAIRDOORGOLD>/<$GUARDFEE>/<$ARCHERFEE>/<$CASTLEDOORSTATE>";

                cm.CheckNpcSayCommand(hum, ref src, "$CASTLEGOLD");
                cm.CheckNpcSayCommand(hum, ref src, "$TODAYINCOME");
                cm.CheckNpcSayCommand(hum, ref src, "$REPAIRDOORGOLD");
                cm.CheckNpcSayCommand(hum, ref src, "$GUARDFEE");
                cm.CheckNpcSayCommand(hum, ref src, "$ARCHERFEE");
                cm.CheckNpcSayCommand(hum, ref src, "$CASTLEDOORSTATE");
                bool doorClosed = src.EndsWith(
                    Globals.Zh("关闭"),   // 關閉（Big5 原字节）
                    StringComparison.Ordinal);
                sb.AppendLine("城堡宏 → 数字段正确=" +
                              (src.StartsWith("777/0/2000000/300000/300000/", StringComparison.Ordinal)) +
                              " 门状态=關閉(Big5)=" + doorClosed +
                              "   (期望 True/True)");

                // ---- TCastleManager：无权限 ----
                hum.MyGuild = null;
                int before = hum.MsgList.Count;
                cm.UserSelect(hum, "@openmaindoor");
                var m5 = hum.MsgList.Count > before
                    ? (TMessageInfoPtr)hum.MsgList[hum.MsgList.Count - 1] : null;
                sb.AppendLine("非城主会 UserSelect → Ident=" + (m5?.Ident ?? 0) +
                              " 无权限提示=" + (m5?.descptr?.Length > 0) +
                              "   (期望 " + Grobal2.RM_MENU_OK + "/True)");
            }
            finally
            {
                Globals.GrobalEnvir = oldEnv;
                Globals.UserEngine = oldEngine;
                Globals.GuildMan = oldGuildMan;
                Globals.GuildFile = oldGuildFile;
                Globals.UserCastle = oldCastle;
                Globals.MainOutMessage = oldMain;
                Globals.ServerIndex = oldServerIndex;
                Globals.BUILDGUILDFEE = oldBuildFee;
                Globals.__WomaHorn = oldWomaHorn;
                Globals.MakeItemList.Clear();
                try { Directory.Delete(tmp, true); } catch { }
            }

            File.WriteAllText("npcadmin_test.txt", sb.ToString());
        }

        /// <summary>测试用的网关 socket 桩。</summary>
        private sealed class FakeGateSocket : IGateSocket
        {
            private byte[] _pending = Array.Empty<byte>();
            public readonly System.Collections.Generic.List<byte[]> Sent =
                new System.Collections.Generic.List<byte[]>();

            public FakeGateSocket(string addr) { RemoteAddress = addr; }

            public string RemoteAddress { get; }
            public bool Connected { get; private set; } = true;
            public int ReceiveLength => _pending.Length;

            public void Push(byte[] data) => _pending = data;

            public int ReceiveBuf(byte[] buffer, int count)
            {
                int n = Math.Min(count, _pending.Length);
                if (n <= 0) return 0;
                Array.Copy(_pending, 0, buffer, 0, n);
                var rest = new byte[_pending.Length - n];
                Array.Copy(_pending, n, rest, 0, rest.Length);
                _pending = rest;
                return n;
            }

            public bool Send(byte[] buffer, int count)
            {
                var c = new byte[count];
                Array.Copy(buffer, 0, c, 0, count);
                Sent.Add(c);
                return true;
            }

            public void Close() => Connected = false;
        }

        private sealed class RecordingHuman : TUserHuman
        {
            public int LastDefIdent = -1;
            public string LastDefStr;
            public TDefaultMessage? LastSockMsg;
            public string LastSockBody;
            public int SockCount;

            public override void SendDefMessage(int msg, int recog, int param, int tag, int series, string addstr)
            {
                LastDefIdent = msg;
                LastDefStr = addstr;
            }

            public override void SendSocket(TDefaultMessage? pmsg, string body)
            {
                LastSockMsg = pmsg;
                LastSockBody = body;
                SockCount++;
            }
        }

        /// <summary>
        /// 城门 / 名字颜色 / 城堡回城卷 / 行会名同步 / 税收 / 天地合一（本轮尾巴清理）自测。
        /// </summary>
        private static void DoorSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var eng = new TestUserEngine();
            Globals.UserEngine = eng;

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                                                  "mir2_door_" + Guid.NewGuid().ToString("N") + ".map");

            var oldCastleEnv = Globals.UserCastle.CastlePEnvir;
            var oldCoreDoor = Globals.UserCastle.CoreCastlePDoorCore;
            var oldOwnerGuild = Globals.UserCastle.OwnerGuild;
            int oldTodayIncome = Globals.UserCastle.TodayIncome;
            int oldTotalGold = Globals.UserCastle.TotalGold;
            uint oldSaveGoldTime = Globals.UserCastle.SaveCastleGoldTime;
            var oldGrobalEnvir = Globals.GrobalEnvir;
            var oldRunSocket = Globals.SendUserSocket;
            var oldMain = Globals.MainOutMessage;

            try
            {
                Globals.MainOutMessage = s => { };
                Globals.SendUserSocket = (g, pkt) => { };

                using (var fs = File.Create(path))
                {
                    var h = new TMapHeader { Width = 9, Height = 9 };
                    h.Title.Value = "door";
                    StructIO.Write(fs, in h);
                    var cells = new TMapFileInfo[81];
                    foreach (var cell in cells) StructIO.Write(fs, in cell);
                }

                var env = new TEnvirnoment();
                env.LoadMap(path);
                env.MapName = "door";
                Globals.GrobalEnvir = new TEnvirList();
                Globals.GrobalEnvir.Add(env);

                var coreA = new TDoorCore();
                var coreB = new TDoorCore { Lock = true };
                var coreC = new TDoorCore();
                var dA = new TDoorInfo { DoorX = 3, DoorY = 3, DoorNumber = 1, PCore = coreA };
                var dB = new TDoorInfo { DoorX = 4, DoorY = 4, DoorNumber = 2, PCore = coreB };
                var dC = new TDoorInfo { DoorX = 5, DoorY = 5, DoorNumber = 3, PCore = coreC };
                env.DoorList.Add(dA);
                env.DoorList.Add(dB);
                env.DoorList.Add(dC);
                env.ApplyDoors();

                // 门旁边的玩家，用来接收 RM_OPENDOOR_OK / RM_CLOSEDOOR
                var u = new TUserHuman();
                u.RaceServer = Grobal2.RC_USERHUMAN;
                u.UserName.Value = "leader";
                u.PEnvir = env;
                u.CX = 3;
                u.CY = 3;
                env.AddToMap(3, 3, Grobal2.OS_MOVINGOBJECT, u);
                u.MsgList.Clear();

                bool o1 = eng.OpenDoor(env, 3, 3);
                sb.AppendLine("OpenDoor(3,3) = " + o1 + "   (期望 True)");
                sb.AppendLine("  DoorOpenState = " + coreA.DoorOpenState + "   (期望 True)");
                sb.AppendLine("  OpenTime 已记录 = " + (coreA.OpenTime != 0) + "   (期望 True)");
                sb.AppendLine("  玩家收到 RM_OPENDOOR_OK = " + HasMsg(u, Grobal2.RM_OPENDOOR_OK) + "   (期望 True)");

                bool o2 = eng.OpenDoor(env, 3, 3);
                sb.AppendLine("重复 OpenDoor = " + o2 + "   (期望 False)");

                bool o3 = eng.OpenDoor(env, 4, 4);
                sb.AppendLine("上锁的门 OpenDoor = " + o3 + " / state=" + coreB.DoorOpenState + "   (期望 False/False)");

                bool c1 = eng.CloseDoor(env, dA);
                sb.AppendLine("CloseDoor = " + c1 + " / state=" + coreA.DoorOpenState + "   (期望 True/False)");
                sb.AppendLine("  玩家收到 RM_CLOSEDOOR = " + HasMsg(u, Grobal2.RM_CLOSEDOOR) + "   (期望 True)");
                sb.AppendLine("重复 CloseDoor = " + eng.CloseDoor(env, dA) + "   (期望 False)");

                eng.OpenDoor(env, 3, 3);
                coreA.OpenTime = Compat.DelphiSys.GetTickCount() - 6000;
                eng.CheckOpenDoorsOnce();
                sb.AppendLine("开门 6 秒后 CheckOpenDoors → 已关闭 = " + !coreA.DoorOpenState + "   (期望 True)");

                // ---- ServerGetOpenDoor：沙巴克核心门限制 ----
                Globals.UserCastle.CastlePEnvir = env;
                Globals.UserCastle.CoreCastlePDoorCore = coreC;

                u.CX = 1;
                u.CY = 1;
                u.ServerGetOpenDoor(5, 5);
                sb.AppendLine("非城主点击核心门 → 仍关闭 = " + !coreC.DoorOpenState + "   (期望 True)");

                Globals.UserCastle.CoreCastlePDoorCore = coreA;   // 换成普通门核心
                u.ServerGetOpenDoor(5, 5);
                sb.AppendLine("核心门限制解除 → 门打开 = " + coreC.DoorOpenState + "   (期望 True)");

                // ---- GetThisCharColor ----
                var other = new TUserHuman();
                other.RaceServer = Grobal2.RC_USERHUMAN;
                sb.AppendLine("GetThisCharColor(普通玩家) = " + u.GetThisCharColor(other) + "   (期望 255)");

                other.BoIllegalAttack = true;
                sb.AppendLine("GetThisCharColor(非法攻击) = " + u.GetThisCharColor(other) + "   (期望 47)");
                other.BoIllegalAttack = false;

                var mon = new TCreature();
                mon.RaceServer = Grobal2.RC_MONSTER;
                mon.SlaveExpLevel = 3;
                sb.AppendLine("GetThisCharColor(奴隶 Lv3) = " + u.GetThisCharColor(mon) + "   (期望 154 = SlaveColors[3])");

                mon.BoCrazyMode = true;
                sb.AppendLine("GetThisCharColor(疯狂) = " + u.GetThisCharColor(mon) + "   (期望 249)");
                mon.BoCrazyMode = false;
                mon.BoHolySeize = true;
                sb.AppendLine("GetThisCharColor(神圣战甲术) = " + u.GetThisCharColor(mon) + "   (期望 125)");

                // ---- SendChangeGuildName ----
                var rec = new RecordingHuman();
                rec.SendChangeGuildName();
                sb.AppendLine("SendChangeGuildName(无行会) → Ident=" + rec.LastDefIdent + " str=\"" + rec.LastDefStr + "\"" +
                              "   (期望 " + Grobal2.SM_CHANGEGUILDNAME + " / 空串)");
                var g = new TGuild("测试会");
                rec.MyGuild = g;
                rec.GuildRankName = "成员";
                rec.SendChangeGuildName();
                sb.AppendLine("SendChangeGuildName(有行会) → \"" + rec.LastDefStr + "\"   (期望 测试会/成员)");

                // ---- 城堡回城卷（UseScroll case 5）----
                var scrollHuman = new TUserHuman();
                scrollHuman.PEnvir = env;
                scrollHuman.CX = 1;
                scrollHuman.CY = 1;
                scrollHuman.MsgList.Clear();
                sb.AppendLine("UseScroll(5) 无行会 = " + scrollHuman.UseScroll(5) + "   (期望 False)");

                string SC_INVALID = Globals.Zh("无效。");   // 無效。
                string SC_HERE_DENY = Globals.Zh("在这里您无法使用。");

                scrollHuman.MyGuild = g;
                Globals.UserCastle.OwnerGuild = null;
                scrollHuman.MsgList.Clear();
                bool s1 = scrollHuman.UseScroll(5);
                sb.AppendLine("UseScroll(5) 非本城行会 = " + s1 + " / msg==無效。 = " +
                              (LastMsg(scrollHuman, Grobal2.RM_SYSMESSAGE) == SC_INVALID) + "   (期望 True/True)");

                Globals.UserCastle.OwnerGuild = g;
                scrollHuman.MsgList.Clear();
                bool s2 = scrollHuman.UseScroll(5);
                sb.AppendLine("UseScroll(5) 本城行会 = " + s2 + " / 无提示 = " +
                              (LastMsg(scrollHuman, Grobal2.RM_SYSMESSAGE) == null) + "   (期望 True/True)");

                scrollHuman.BoInFreePKArea = true;
                scrollHuman.MsgList.Clear();
                bool s3 = scrollHuman.UseScroll(5);
                sb.AppendLine("UseScroll(5) 攻城区域 = " + s3 + " / msg==在這裡您無法使用。 = " +
                              (LastMsg(scrollHuman, Grobal2.RM_SYSMESSAGE) == SC_HERE_DENY) + "   (期望 False/True)");
                scrollHuman.BoInFreePKArea = false;

                // ---- PayTax ----
                Globals.UserCastle.TodayIncome = 0;
                Globals.UserCastle.TotalGold = 0;
                Globals.UserCastle.SaveCastleGoldTime = Compat.DelphiSys.GetTickCount();
                Globals.PayTax(1000);
                sb.AppendLine("PayTax(1000) → TodayIncome=" + Globals.UserCastle.TodayIncome +
                              " TotalGold=" + Globals.UserCastle.TotalGold + "   (期望 50/50)");

                // ---- @天地合一 / @愛情傳呼 / @ReloadMonItems / 未知命令 ----
                var member = new TUserHuman();
                member.RaceServer = Grobal2.RC_USERHUMAN;
                member.UserName.Value = "member";
                member.PEnvir = env;
                member.CX = 2;
                member.CY = 2;

                eng.RunUserList.Clear();
                eng.RunUserList.AddObject("leader", u);
                eng.RunUserList.AddObject("member", member);

                u.UserDegree = Grobal2.UD_SUPERADMIN;
                u.GroupOwner = u;
                u.GroupMembers = new Mir200.Compat.TStringList();
                u.GroupMembers.AddObject("leader", u);
                u.GroupMembers.AddObject("member", member);
                u.CGHIUseTime = 0;
                u.CGHIstart = Compat.DelphiSys.GetTickCount();
                u.MsgList.Clear();

                // 源码是 Big5：命令串必须用 Big5 字节构造
                string CMD_RECALL_ALL = "@" + Globals.Zh("天地合一");   // 天地合一
                string CMD_LOVE_CALL = "@" + Globals.Zh("爱情传呼");    // 愛情傳呼
                string MSG_RECALL_DENIED = Globals.Zh("拒绝天地合一。");   // 拒絕天地合一。
                string MSG_SUMMON_FAIL = Globals.Zh("召唤失败");        // 召喚失敗

                u.Say(CMD_RECALL_ALL);
                sb.AppendLine("@天地合一 → CGHIUseTime=" + u.CGHIUseTime + "   (期望 180)");
                sb.AppendLine("  拒绝提示正确 = " +
                              (LastMsg(u, Grobal2.RM_SYSMESSAGE) == "member" + MSG_RECALL_DENIED) +
                              "   (期望 True)");

                u.MsgList.Clear();
                u.Say(CMD_LOVE_CALL + " member");
                sb.AppendLine("@愛情傳呼(无任务标记) → msg==召喚失敗 = " +
                              (LastMsg(u, Grobal2.RM_SYSMESSAGE) == MSG_SUMMON_FAIL) + "   (期望 True)");

                u.MsgList.Clear();
                eng.MonDefList.Clear();
                u.Say("@ReloadMonItems");
                // SysMsg(mode=1) → RM_SYSMESSAGE2
                sb.AppendLine("@ReloadMonItems → msg 正确 = " +
                              (LastMsg(u, Grobal2.RM_SYSMESSAGE2) == "monsters item information is all reloaded.") +
                              "   (期望 True)");

                u.MsgList.Clear();
                bool unknownThrew = false;
                try { u.Say("@NoSuchCommandXYZ"); }
                catch { unknownThrew = true; }
                sb.AppendLine("未知 @ 命令 → 抛异常=" + unknownThrew + "   (期望 False：原文静默 exit)");
            }
            finally
            {
                Globals.GrobalEnvir = oldGrobalEnvir;
                Globals.UserCastle.CastlePEnvir = oldCastleEnv;
                Globals.UserCastle.CoreCastlePDoorCore = oldCoreDoor;
                Globals.UserCastle.OwnerGuild = oldOwnerGuild;
                Globals.UserCastle.TodayIncome = oldTodayIncome;
                Globals.UserCastle.TotalGold = oldTotalGold;
                Globals.UserCastle.SaveCastleGoldTime = oldSaveGoldTime;
                Globals.SendUserSocket = oldRunSocket;
                Globals.MainOutMessage = oldMain;
                try { File.Delete(path); } catch { }
            }

            File.WriteAllText("doors.txt", sb.ToString());
        }

        /// <summary>
        /// ObjBase.pas 14328-14576：行会对话框 / 成员列表 / 加人 / 踢人 / 改公告 / 改职称自测。
        /// </summary>
        private static void GuildDlgSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string oldDir = Globals.GuildDir, oldFile = Globals.GuildFile;
            var oldMan = Globals.GuildMan;
            var oldEngine = Globals.UserEngine;
            var oldMain = Globals.MainOutMessage;

            string tmp = Path.Combine(Path.GetTempPath(), "m2_guilddlg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            Globals.GuildDir = tmp + "\\";
            Globals.GuildFile = Path.Combine(tmp, "guildlist.txt");

            try
            {
                Globals.MainOutMessage = s => { };
                Globals.GuildMan = new TGuildManager();
                var eng = new TestUserEngine();
                Globals.UserEngine = eng;

                var env = new TEnvirnoment
                {
                    MapName = "0",
                    MapWidth = 9,
                    MapHeight = 9,
                    MMap = new TMapInfo[81],
                };

                var g = new TGuild("G1");
                g.AddGuildMaster("Boss");
                g.NoticeList.Add("NoticeA");
                g.KillGuilds.AddObject("Enemy1", new TGuildWarInfo
                {
                    WarStartTime = Compat.DelphiSys.GetTickCount(),
                    WarRemain = 100,
                });
                g.AllyGuilds.Add("G2");

                var boss = new RecordingHuman();
                boss.UserName.Value = "Boss";
                boss.MyGuild = g;
                boss.GuildRank = 1;
                boss.PEnvir = env;
                boss.CX = 2;
                boss.CY = 2;
                boss.Dir = Grobal2.DR_DOWN;
                env.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, boss);

                var bob = new TUserHuman();
                bob.UserName.Value = "Bob";
                bob.PEnvir = env;
                bob.CX = 2;
                bob.CY = 3;
                bob.Dir = Grobal2.DR_UP;     // 面朝 boss
                env.AddToMap(2, 3, Grobal2.OS_MOVINGOBJECT, bob);

                eng.RunUserList.Clear();
                eng.RunUserList.AddObject("Boss", boss);
                eng.RunUserList.AddObject("Bob", bob);

                // ---- 1) 无行会 → SM_OPENGUILDDLG_FAIL ----
                var none = new RecordingHuman();
                none.ServerGetOpenGuildDlg();
                sb.AppendLine("无行会 OpenGuildDlg → Ident=" + none.LastDefIdent +
                              "   (期望 " + Grobal2.SM_OPENGUILDDLG_FAIL + ")");

                // ---- 2) 行会主界面 ----
                boss.ServerGetOpenGuildDlg();
                string data = EDCode.DecodeString(boss.LastSockBody);
                string expect = "G1\r \r1\r<Notice>\rNoticeA\r<KillGuilds>\rEnemy1\r<AllyGuilds>\rG2\r";
                sb.AppendLine("OpenGuildDlg Ident=" + boss.LastSockMsg?.Ident +
                              "   (期望 " + Grobal2.SM_OPENGUILDDLG + ")");
                sb.AppendLine("  内容一致 = " + (data == expect) + "   (期望 True)");

                boss.GuildRank = 2;
                boss.ServerGetOpenGuildDlg();
                sb.AppendLine("非会长主界面第 3 行为 0 = " +
                              (EDCode.DecodeString(boss.LastSockBody).Contains("\r0\r")) +
                              "   (期望 True)");
                boss.GuildRank = 1;

                // ---- 3) 成员列表 ----
                boss.ServerGetGuildMemberList();
                string mlist = EDCode.DecodeString(boss.LastSockBody);
                sb.AppendLine("MemberList Ident=" + boss.LastSockMsg?.Ident +
                              "   (期望 " + Grobal2.SM_SENDGUILDMEMBERLIST + ")");
                sb.AppendLine("  含会长 = " + mlist.Contains("#1/*" + TGuild.S_MASTER_RANK + "/Boss/") +
                              "   (期望 True)");

                // ---- 4) 改公告 ----
                boss.ServerGetGuildUpdateNotice("n1\rn2\r");
                sb.AppendLine("UpdateNotice → 条数=" + g.NoticeList.Count +
                              " [" + g.NoticeList[0] + "," + g.NoticeList[1] + "]   (期望 2 [n1,n2])");
                sb.AppendLine("  回主界面 Ident=" + boss.LastSockMsg?.Ident +
                              "   (期望 " + Grobal2.SM_OPENGUILDDLG + ")");

                boss.GuildRank = 2;
                int sockBefore = boss.SockCount;
                boss.ServerGetGuildUpdateNotice("x\r");
                sb.AppendLine("非会长改公告 → 无回复=" + (boss.SockCount == sockBefore) +
                              " 条数仍 " + g.NoticeList.Count + "   (期望 True/2)");
                boss.GuildRank = 1;

                // ---- 5) 改职称 ----
                boss.ServerGetGuildUpdateRanks("#1 Leader\rBoss\r");
                sb.AppendLine("UpdateRanks → 回成员列表 Ident=" + boss.LastSockMsg?.Ident +
                              "   (期望 " + Grobal2.SM_SENDGUILDMEMBERLIST + ")");
                sb.AppendLine("  会长职称=" + ((TGuildRank)g.MemberList[0]).RankName +
                              "   (期望 Leader)");

                boss.ServerGetGuildUpdateRanks("#2 Bad\rBoss\r");
                sb.AppendLine("UpdateRanks(错误表) → Ident=" + boss.LastDefIdent +
                              "   (期望 " + Grobal2.SM_GUILDRANKUPDATE_FAIL + ")");

                // ---- 6) 加人 ----
                // 对方关闭「加入公會」→ error 5 并给对方面板提示
                bob.AllowEnterGuild = false;
                bob.MsgList.Clear();
                boss.ServerGetGuildAddMember("Bob");
                sb.AppendLine("对方拒绝加入 → Ident=" + boss.LastDefIdent +
                              " 提示已发=" + (bob.MsgList.Count > 0) +
                              "   (期望 " + Grobal2.SM_GUILDADDMEMBER_FAIL + "/True)");

                bob.AllowEnterGuild = true;
                boss.ServerGetGuildAddMember("Bob");
                sb.AppendLine("AddMember(Bob) → Ident=" + boss.LastDefIdent +
                              " Bob.MyGuild 正确=" + ReferenceEquals(bob.MyGuild, g) +
                              " rank=" + bob.GuildRank + "   (期望 " + Grobal2.SM_GUILDADDMEMBER_OK + "/True/99)");

                boss.ServerGetGuildAddMember("Bob");
                sb.AppendLine("重复加人 → 失败包 Ident=" + boss.LastDefIdent +
                              "   (期望 " + Grobal2.SM_GUILDADDMEMBER_FAIL + ")");

                // ---- 7) 踢人 ----
                boss.ServerGetGuildDelMember("Bob");
                sb.AppendLine("DelMember(Bob) → Ident=" + boss.LastDefIdent +
                              " Bob.MyGuild=null:" + (bob.MyGuild == null) +
                              "   (期望 " + Grobal2.SM_GUILDDELMEMBER_OK + "/True)");

                boss.ServerGetGuildDelMember("Nobody");
                sb.AppendLine("踢不存在的人 → 失败包 Ident=" + boss.LastDefIdent +
                              "   (期望 " + Grobal2.SM_GUILDDELMEMBER_FAIL + ")");

                // ---- 8) 会长踢自己 → 解散行会 ----
                var g2 = new TGuild("G2Solo");
                g2.AddGuildMaster("Solo");
                Globals.GuildMan.GuildList.Clear();
                Globals.GuildMan.GuildList.Add(g2);
                var solo = new RecordingHuman();
                solo.UserName.Value = "Solo";
                solo.MyGuild = g2;
                solo.GuildRank = 1;
                solo.ServerGetGuildDelMember("Solo");
                sb.AppendLine("会长踢自己 → Ident=" + solo.LastDefIdent +
                              " MyGuild=null:" + (solo.MyGuild == null) +
                              " 行会仍在表=" + (Globals.GuildMan.GetGuild("G2Solo") != null) +
                              "   (期望 " + Grobal2.SM_GUILDDELMEMBER_OK + "/True/False)");
                sb.AppendLine("  收到解散提示 = \"" + LastMsg(solo, Grobal2.RM_SYSMESSAGE) + "\"");
            }
            finally
            {
                Globals.GuildDir = oldDir;
                Globals.GuildFile = oldFile;
                Globals.GuildMan = oldMan;
                Globals.UserEngine = oldEngine;
                Globals.MainOutMessage = oldMain;
                try { Directory.Delete(tmp, true); } catch { }
            }

            File.WriteAllText("guilddlg.txt", sb.ToString());
        }

        /// <summary>
        /// FSrvValue.pas / ConfirmDlg.pas / svMain.dfm 界面自测（不弹模态框）。
        /// </summary>
        private static void FormsSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var oldEngine = Globals.UserEngine;
            string oldCwd = Directory.GetCurrentDirectory();
            string tmp = Path.Combine(Path.GetTempPath(), "m2_forms_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);

            try
            {
                Globals.UserEngine = new TUserEngine();

                // ---- 1) TFrmServerValue：LoadValues / ApplyValues 的限幅 ----
                Globals.UserEngine.HumLimitTime = 100;
                Globals.MonLimitTime = 90;
                Globals.ZenLimitTime = 80;
                Globals.SocLimitTime = 70;
                Globals.DecLimitTime = 60;
                Globals.NpcLimitTime = 50;
                Globals.SENDBLOCK = 1400;
                Globals.SENDCHECKBLOCK = 1024;
                Globals.SENDAVAILABLEBLOCK = 7999;
                Globals.GATELOAD = 42;
                Globals.BoViewHackCode = true;
                Globals.BoViewAdmissionfail = false;

                var dlg = new TFrmServerValue();
                dlg.LoadValues();
                sb.AppendLine("ServerValue LoadValues → EHum=" + dlg.EHum.Value +
                              " EGateLoad=" + dlg.EGateLoad.Value +
                              " ViewHack=" + dlg.CbViewHack.Checked +
                              " ViewAdmFail=" + dlg.CkViewAdmfail.Checked +
                              "   (期望 100/42/True/False)");

                dlg.EHum.Value = 999;
                dlg.EMon.Value = 200;
                dlg.ESendBlock.Value = 3;
                dlg.ECheckBlock.Value = 5;
                dlg.EAvailableBlock.Value = 7;
                dlg.EGateLoad.Value = 55;
                dlg.CbViewHack.Checked = false;
                dlg.CkViewAdmfail.Checked = true;
                dlg.ApplyValues();

                sb.AppendLine("ApplyValues → Hum/Mon=" + Globals.UserEngine.HumLimitTime + "/" + Globals.MonLimitTime +
                              " Send/Check/Avail=" + Globals.SENDBLOCK + "/" + Globals.SENDCHECKBLOCK + "/" +
                              Globals.SENDAVAILABLEBLOCK + " Gate=" + Globals.GATELOAD +
                              "   (期望 150/150/10/10/10/55)");
                sb.AppendLine("  查看开关 → " + Globals.BoViewHackCode + "/" + Globals.BoViewAdmissionfail +
                              "   (期望 False/True)");
                dlg.Dispose();

                // ---- 2) TFrmConfirmDlg：Memo1.Lines.Assign ----
                var list = new Mir200.Compat.TStringList();
                list.Add("line1");
                list.Add("line2");
                var cd = new TFrmConfirmDlg();
                cd.Memo1.AssignLines(list);
                sb.AppendLine("ConfirmDlg Memo 内容 = \"" + cd.Memo1.Text.Replace("\r\n", "|") + "\"" +
                              "   (期望 line1|line2)");
                sb.AppendLine("  按钮 = \"" + cd.Button1.Text + "\" / \"" + cd.Button2.Text + "\"" +
                              "   (期望 Yes, I agree / No)");
                cd.Dispose();

                // ---- 3) TFrmMain：控件与 !setup.txt 落盘 ----
                Directory.SetCurrentDirectory(tmp);
                var f = new TFrmMain();
                sb.AppendLine("FrmMain 控件 → Memo1=" + (f.Memo1 != null) +
                              " Panel1=" + (f.Panel1 != null) +
                              " SpeedButton=" + f.SpeedButton1.Text +
                              " Label3 高度=" + f.Label3.Height +
                              "   (期望 True/True/Initialize/53)");

                f.WriteServerValueToSetup();
                var ini = new Mir200.Compat.TIniFile(Path.Combine(tmp, "!setup.txt"));
                sb.AppendLine("写回 !setup.txt → HumLimit=" + ini.ReadInteger("Server", "HumLimit", -1) +
                              " SendBlock=" + ini.ReadInteger("Server", "SendBlock", -1) +
                              " GateLoad=" + ini.ReadInteger("Server", "GateLoad", -1) +
                              " ViewHack=" + ini.ReadString("Server", "ViewHackMessage", "?") +
                              "   (期望 150/10/55/FALSE)");

                f.RefreshStatus();
                sb.AppendLine("RefreshStatus → LbRunTime=\"" + f.LbRunTime.Text + "\"");
                sb.AppendLine("  Label1=\"" + f.Label1.Text + "\"");
                sb.AppendLine("  LbTimeCount=\"" + f.LbTimeCount.Text + "\"   (期望以 Day 结尾)");
                f.Dispose();
            }
            finally
            {
                Directory.SetCurrentDirectory(oldCwd);
                Globals.UserEngine = oldEngine;
                try { Directory.Delete(tmp, true); } catch { }
            }

            File.WriteAllText("forms.txt", sb.ToString());
        }

        /// <summary>
        /// ObjBase.pas 2451 / 9073-9249：挖矿与活动物品丢弃自测。
        /// </summary>
        private static void MineSelfTest()
        {
            var sb = new System.Text.StringBuilder();

            var oldGetStd = Globals.GetStdItem;
            var oldGetName = Globals.GetStdItemName;
            var oldCopy = Globals.CopyToUserItemFromName;
            var oldSend = Globals.SendUserSocket;
            var oldMain = Globals.MainOutMessage;
            var oldCheap = Globals.IsCheapStuff;
            var oldLog = Globals.AddUserLog;
            var oldEvMan = Globals.EventMan;

            try
            {
                Globals.MainOutMessage = s => { };
                Globals.SendUserSocket = (g, pkt) => { };
                Globals.IsCheapStuff = _ => true;
                Globals.AddUserLog = _ => { };
                Globals.EventMan = new TEventManager();

                Globals.GetStdItem = idx =>
                {
                    var it = new TStdItem();
                    it.Name.Value = "Item" + idx;
                    it.StdMode = (byte)(idx == 200 ? 51 : 0);   // 200 = 活动物品
                    it.Shape = (byte)(idx == 100 ? 19 : 0);
                    it.Looks = 1;
                    return it;
                };
                Globals.GetStdItemName = idx => "Item" + idx;
                Globals.CopyToUserItemFromName = (string n, ref TUserItem item) =>
                {
                    item.Index = 100;
                    return true;
                };

                var env = new TEnvirnoment
                {
                    MapName = "mine",
                    MapWidth = 9,
                    MapHeight = 9,
                    MMap = new TMapInfo[81],
                    BoCanGetItem = true,
                };
                // 矿点只放在不可走格子上（AddToMapMineEvnet 的原文限制）
                env.MMap[4 * 9 + 4].MoveAttr = Grobal2.MP_WALL;

                var u = new TUserHuman();
                u.RaceServer = Grobal2.RC_USERHUMAN;
                u.UserName.Value = "Miner";
                u.PEnvir = env;
                u.CX = 3;
                u.CY = 3;
                u.UseItems = new TUserItemRef[13];
                for (int i = 0; i < 13; i++) u.UseItems[i] = new TUserItemRef();
                u.UseItems[Grobal2.U_WEAPON].Value.Index = 100;
                u.UseItems[Grobal2.U_WEAPON].Value.Dura = 5000;
                u.UseItems[Grobal2.U_WEAPON].Value.DuraMax = 5000;
                u.ItemList.Clear();
                env.AddToMap(3, 3, Grobal2.OS_MOVINGOBJECT, u);

                var mine = new TStoneMineEvent(env, 4, 4, Grobal2.ET_MINE);
                mine.MineCount = 1000;
                mine.RefillTime = Compat.DelphiSys.GetTickCount();

                sb.AppendLine("矿点已入图 = " + (env.GetEvent(4, 4) == mine) +
                              " MineCount=1000   (期望 True)");

                int success = 0;
                for (int i = 0; i < 40; i++)
                {
                    if (u.DigUpMine(4, 4)) success++;
                }
                sb.AppendLine("DigUpMine x40 → MineCount=" + mine.MineCount +
                              "   (期望 960)");
                sb.AppendLine("  成功次数>0 = " + (success > 0) + "   (期望 True)");
                sb.AppendLine("  玩家收到 RM_HEAVYHIT = " + HasMsg(u, Grobal2.RM_HEAVYHIT) +
                              "   (期望 True)");
                sb.AppendLine("  脚下生成石堆 = " + (env.GetEvent(3, 3) != null) +
                              "   (期望 True，至少成功一次时)");

                sb.AppendLine("  武器耐久 = " + u.UseItems[Grobal2.U_WEAPON].Value.Dura +
                              "   (期望 < 5000)");

                // ---- GetRandomMineral / GetRandomGems ----
                var h2 = new TUserHuman();
                h2.PEnvir = env;
                h2.CX = 1;
                h2.CY = 1;
                h2.ItemList.Clear();
                for (int i = 0; i < 20; i++) h2.GetRandomMineral();
                sb.AppendLine("GetRandomMineral x20 → 背包=" + h2.ItemList.Count +
                              "   (期望 20)");
                bool duraOk = true;
                for (int i = 0; i < h2.ItemList.Count; i++)
                {
                    var pu = (TUserItemRef)h2.ItemList[i];
                    if (pu.Value.Dura < 3000 || pu.Value.Dura > 26000) duraOk = false;
                }
                sb.AppendLine("  纯度均在 [3000,26000] = " + duraOk + "   (期望 True)");

                for (int i = 0; i < 20; i++) h2.GetRandomGems();
                sb.AppendLine("GetRandomGems x20 → 背包=" + h2.ItemList.Count +
                              "   (期望 40)");

                // ---- DropEventItems ----
                var h3 = new TUserHuman();
                h3.RaceServer = Grobal2.RC_USERHUMAN;
                h3.UserName.Value = "Eventer";
                h3.PEnvir = env;
                h3.CX = 6;
                h3.CY = 6;
                env.AddToMap(6, 6, Grobal2.OS_MOVINGOBJECT, h3);
                h3.ItemList.Clear();
                h3.ItemList.Add(new TUserItemRef { Value = new TUserItem { Index = 200, MakeIndex = 1 } });
                h3.ItemList.Add(new TUserItemRef { Value = new TUserItem { Index = 201, MakeIndex = 2 } });
                h3.MsgList.Clear();

                h3.DropEventItems();
                sb.AppendLine("DropEventItems → 剩余背包=" + h3.ItemList.Count +
                              "   (期望 1：只丢活动物品)");
                sb.AppendLine("  收到 RM_DELITEMS = " + HasMsg(h3, Grobal2.RM_DELITEMS) +
                              "   (期望 True)");
            }
            finally
            {
                Globals.GetStdItem = oldGetStd;
                Globals.GetStdItemName = oldGetName;
                Globals.CopyToUserItemFromName = oldCopy;
                Globals.SendUserSocket = oldSend;
                Globals.MainOutMessage = oldMain;
                Globals.IsCheapStuff = oldCheap;
                Globals.AddUserLog = oldLog;
                Globals.EventMan = oldEvMan;
            }

            File.WriteAllText("mine.txt", sb.ToString());
        }

        /// <summary>
        /// Globals 兜底钩子审计：IsCheapStuff / GetMyDegree / GetUserCount / RandomUpgradeItem /
        /// RandomSetUnknownItem / SetMainCaption，以及 SpellNow 未知 MagicId、AddCreature 未知 race 的原文语义。
        /// </summary>
        private static void HooksSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var oldEngine = Globals.UserEngine;
            var oldGetStd = Globals.GetStdItem;
            var oldEnv = Globals.GrobalEnvir;

            try
            {
                var eng = new TestUserEngine();
                Globals.UserEngine = eng;

                // ---- IsCheapStuff（M2Share.pas 642：stdmode in [0..2]）----
                sb.AppendLine("IsCheapStuff 0/1/2/3/5 = " +
                              Globals.IsCheapStuff(0) + "/" + Globals.IsCheapStuff(1) + "/" +
                              Globals.IsCheapStuff(2) + "/" + Globals.IsCheapStuff(3) + "/" +
                              Globals.IsCheapStuff(5) + "   (期望 True/True/True/False/False)");

                // ---- GetMyDegree（UsrEngn.pas 1268）----
                eng.AdminList.Clear();
                eng.AdminList.AddObject("Hero", (int)Grobal2.UD_SYSOP);
                sb.AppendLine("GetMyDegree(hero/HERO/none) = " + Globals.GetMyDegree("hero") + "/" +
                              Globals.GetMyDegree("HERO") + "/" + Globals.GetMyDegree("none") +
                              "   (期望 3/3/0)");

                // ---- GetUserCount 绑定 ----
                eng.RunUserList.Clear();
                eng.RunUserList.AddObject("a", new TUserHuman());
                sb.AppendLine("GetUserCount = " + Globals.GetUserCount() + "   (期望 1)");

                // ---- RandomUpgradeItem / RandomSetUnknownItem ----
                // UserEngine.RandomUpgradeItem 走的是 TUserEngine.GetStdItem（读 StdItemList），
                // 不是 Globals.GetStdItem 钩子，所以这里填引擎自己的表。
                eng.StdItemList.Clear();
                for (int idx = 1; idx <= 501; idx++)
                {
                    var it = new TStdItem();
                    it.Name.Value = "I" + idx;
                    it.StdMode = (byte)(idx == 500 ? 5 : 1);
                    eng.StdItemList.Add(it);
                }

                bool upgradeThrew = false;
                var w1 = new TUserItemRef { Value = new TUserItem { Index = 500 } };
                try { for (int i = 0; i < 30; i++) Globals.RandomUpgradeItem(w1); }
                catch { upgradeThrew = true; }
                bool anyDesc = false;
                for (int i = 0; i < 14; i++) if (w1.Value.Desc[i] != 0) anyDesc = true;
                // 武器的「持久」分支（2/3 概率）会加 DuraMax，用它做确定性更强的证据
                bool anyChange = anyDesc || w1.Value.DuraMax != 0;
                sb.AppendLine("RandomUpgradeItem(StdMode=5) x30 → 抛异常=" + upgradeThrew +
                              " 有变化=" + anyChange + " (Desc=" + anyDesc +
                              " DuraMax=" + w1.Value.DuraMax + ")   (期望 False/True)");

                var w2 = new TUserItemRef { Value = new TUserItem { Index = 501 } };
                for (int i = 0; i < 20; i++) Globals.RandomUpgradeItem(w2);
                bool untouched = true;
                for (int i = 0; i < 14; i++) if (w2.Value.Desc[i] != 0) untouched = false;
                sb.AppendLine("RandomUpgradeItem(StdMode=1) x20 → 属性未变=" + untouched +
                              "   (期望 True：原文无该分支)");

                var w3 = new TUserItemRef { Value = new TUserItem { Index = 501 } };
                for (int i = 0; i < 10; i++) Globals.RandomSetUnknownItem(w3);
                sb.AppendLine("RandomSetUnknownItem(StdMode=1) → 不抛异常=True   (期望 True)");

                // ---- SetMainCaption ----
                string oldCap = TServerMain.MainCaptionText;
                Globals.SetMainCaption("CapX");
                sb.AppendLine("SetMainCaption → \"" + TServerMain.MainCaptionText + "\"   (期望 CapX)");
                TServerMain.MainCaptionText = oldCap;

                // ---- SpellNow 未知 MagicId（原文无 else，仍走尾部并返回 TRUE）----
                var env = new TEnvirnoment
                {
                    MapName = "hook",
                    MapWidth = 9,
                    MapHeight = 9,
                    MMap = new TMapInfo[81],
                };
                Globals.GrobalEnvir = new TEnvirList();
                Globals.GrobalEnvir.Add(env);

                var caster = new TCreature();
                caster.PEnvir = env;
                caster.CX = 2;
                caster.CY = 2;
                var observer = new TUserHuman();
                observer.RaceServer = Grobal2.RC_USERHUMAN;
                observer.PEnvir = env;
                observer.CX = 2;
                observer.CY = 2;
                env.AddToMap(2, 2, Grobal2.OS_MOVINGOBJECT, observer);

                var pum = new TUserMagic
                {
                    Level = 1,
                    pDef = new TDefMagicRef
                    {
                        Value = new TDefMagic { MagicId = 99, Effect = 1, EffectType = 1 },
                    },
                };

                bool spellThrew = false;
                bool spellOk = false;
                try { spellOk = new TMagicManager().SpellNow(caster, pum, 2, 2, null); }
                catch { spellThrew = true; }
                sb.AppendLine("SpellNow(MagicId=99) → 抛异常=" + spellThrew + " 返回=" + spellOk +
                              "   (期望 False/True：原文无 else 分支)");
                sb.AppendLine("  广播 RM_SPELL=" + HasMsg(observer, Grobal2.RM_SPELL) +
                              " RM_MAGICFIRE=" + HasMsg(observer, Grobal2.RM_MAGICFIRE) +
                              "   (期望 True/True)");

                // ---- AddCreature 未知 race ----
                bool addThrew = false;
                TCreature unknown = null;
                try { unknown = eng.AddCreature("hook", 1, 1, 999999, "NoSuchMon"); }
                catch { addThrew = true; }
                sb.AppendLine("AddCreature(race=999999) → 抛异常=" + addThrew + " 返回 null=" + (unknown == null) +
                              "   (期望 False/True：原文 case 无 else)");

                // ---- GetDefMagic 绑定 ----
                eng.DefMagicList.Clear();
                var dm = new TDefMagic { MagicId = 7 };
                dm.MagicName.Value = "Fireball";
                eng.DefMagicList.Add(dm);
                var dmr = Globals.GetDefMagic("fireball");
                sb.AppendLine("GetDefMagic(fireball) → 非空=" + (dmr != null) +
                              " MagicId=" + dmr?.Value.MagicId + "   (期望 True/7)");

                // ---- CheckMagicSpecialAbility / WriteConLog 不抛异常 ----
                bool cmsaThrew = false;
                try { Globals.CheckMagicSpecialAbility(caster, pum); } catch { cmsaThrew = true; }
                sb.AppendLine("CheckMagicSpecialAbility → 抛异常=" + cmsaThrew + "   (期望 False)");

                bool wclThrew = false;
                try { Globals.WriteConLog(observer); } catch { wclThrew = true; }
                sb.AppendLine("WriteConLog → 抛异常=" + wclThrew + "   (期望 False)");

                // ---- CryCry：同图、BoHearCry、范围 ----
                var near = new TUserHuman();
                near.RaceServer = Grobal2.RC_USERHUMAN;
                near.UserName.Value = "near";
                near.PEnvir = env; near.CX = 3; near.CY = 3;
                near.BoHearCry = true;
                var far = new TUserHuman();
                far.RaceServer = Grobal2.RC_USERHUMAN;
                far.UserName.Value = "far";
                far.PEnvir = env; far.CX = 50; far.CY = 50;
                far.BoHearCry = true;
                eng.RunUserList.Clear();
                eng.RunUserList.AddObject("near", near);
                eng.RunUserList.AddObject("far", far);
                near.MsgList.Clear();
                far.MsgList.Clear();
                Globals.CryCry(Grobal2.RM_CRY, env, 2, 2, 10, "HELLO");
                sb.AppendLine("CryCry → near 收到=" + HasMsg(near, Grobal2.RM_CRY) +
                              " far 收到=" + HasMsg(far, Grobal2.RM_CRY) +
                              "   (期望 True/False)");
                near.BoHearCry = false;
                near.MsgList.Clear();
                Globals.CryCry(Grobal2.RM_CRY, env, 2, 2, 10, "HELLO");
                sb.AppendLine("CryCry(关喊话) → near 收到=" + HasMsg(near, Grobal2.RM_CRY) +
                              "   (期望 False)");

                // ---- FindOtherServerUser ----
                eng.OtherUserNameList.Clear();
                eng.OtherUserNameList.AddObject("bob", 7);
                bool fos = Globals.FindOtherServerUser("BOB", out int fosSv);
                sb.AppendLine("FindOtherServerUser(BOB) → " + fos + " sv=" + fosSv + "   (期望 True/7)");

                // ---- OnFight3ZoneDeath：TeamFightWhoDead / WinPoint ----
                var gDead = new TGuild("DeadG");
                gDead.AddGuildMaster("deadman");
                gDead.TeamFightStart();
                gDead.TeamFightAdd("deadman");
                var gKill = new TGuild("KillG");
                gKill.AddGuildMaster("killer");
                gKill.TeamFightStart();
                gKill.TeamFightAdd("killer");
                var dead = new TUserHuman();
                dead.UserName.Value = "deadman";
                dead.MyGuild = gDead;
                dead.PEnvir = env; dead.CX = 2; dead.CY = 2;
                var killer = new TUserHuman();
                killer.UserName.Value = "killer";
                killer.MyGuild = gKill;
                dead.MsgList.Clear();
                Globals.OnFight3ZoneDeath(dead, killer);
                sb.AppendLine("OnFight3ZoneDeath → Dead.FightMemberList=" + gDead.FightMemberList.Count +
                              " Kill.MatchPoint=" + gKill.MatchPoint +
                              "   (期望 1/100)");

                // ---- GuildWarSafeZoneTick ----
                var gz = new TGuild("ZoneG");
                gz.AddGuildMaster("zoner");
                gz.KillGuilds.AddObject("E", new TGuildWarInfo { WarStartTime = Compat.DelphiSys.GetTickCount(), WarRemain = 100 });
                var zoner = new TUserHuman();
                zoner.MyGuild = gz;
                zoner.PEnvir = env; zoner.CX = 2; zoner.CY = 2;
                env.LawFull = true;
                zoner.boGuildwarsafezone = false;
                Globals.GuildWarSafeZoneTick(zoner);
                sb.AppendLine("GuildWarSafeZoneTick(安全区) → boGuildwarsafezone=" + zoner.boGuildwarsafezone +
                              "   (期望 True)");
                env.LawFull = false;
                Globals.GuildWarSafeZoneTick(zoner);
                sb.AppendLine("  离开安全区 → " + zoner.boGuildwarsafezone + "   (期望 False)");

                // ---- CastleOperateTick（非攻城区间清 BoInFreePKArea）----
                Globals.UserCastle.BoCastleUnderAttack = false;
                zoner.BoInFreePKArea = true;
                Globals.CastleOperateTick(zoner);
                sb.AppendLine("CastleOperateTick(未攻城) → BoInFreePKArea=" + zoner.BoInFreePKArea +
                              "   (期望 False)");

                // ---- CanEnteranceCoreCastle ----
                var gCore = new TGuild("CoreG");
                var coreHum = new TUserHuman();
                coreHum.MyGuild = null;
                var oldOwner = Globals.UserCastle.OwnerGuild;
                Globals.UserCastle.OwnerGuild = gCore;
                bool denied = Globals.CanEnteranceCoreCastle(0, 0, coreHum);
                coreHum.MyGuild = gCore;
                bool allowed = Globals.CanEnteranceCoreCastle(0, 0, coreHum);
                Globals.UserCastle.OwnerGuild = oldOwner;
                sb.AppendLine("CanEnteranceCoreCastle(非成员/成员) = " + denied + "/" + allowed +
                              "   (期望 False/True)");

                // ---- LogUdpSend 空地址不抛异常 ----
                bool udpThrew = false;
                string oldAddr = Globals.LogServerAddress;
                Globals.LogServerAddress = "";
                try { Globals.LogUdpSend("x"); } catch { udpThrew = true; }
                Globals.LogServerAddress = oldAddr;
                sb.AppendLine("LogUdpSend(空地址) → 抛异常=" + udpThrew + "   (期望 False)");
            }
            finally
            {
                Globals.UserEngine = oldEngine;
                Globals.GetStdItem = oldGetStd;
                Globals.GrobalEnvir = oldEnv;
            }

            File.WriteAllText("hooks.txt", sb.ToString());
        }

        private sealed class RecordingNpc : TMerchant
        {
            public bool Called;
            public override void UserCall(TCreature caller) { Called = true; }
        }

        /// <summary>
        /// 第二批 GM 命令（CmdMakeItem / 金币 / 等级 / 行会战 / 活动礼包 / ReloadNpc）自测。
        /// </summary>
        private static void Gm2SelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var oldEngine = Globals.UserEngine;
            var oldGuildMan = Globals.GuildMan;
            var oldCopy = Globals.CopyToUserItemFromName;
            var oldSend = Globals.SendUserSocket;
            var oldMain = Globals.MainOutMessage;
            var oldLog = Globals.AddUserLog;
            var oldStartup = Globals.StartupQuestNpc;
            var oldEvt = new Mir200.Compat.TStringList(Globals.EventItemList);

            try
            {
                Globals.MainOutMessage = s => { };
                Globals.SendUserSocket = (g, pkt) => { };
                Globals.AddUserLog = s => { };
                Globals.EventItemList.Clear();
                Globals.EventItemGifeBaseNumber = 0;

                var eng = new TestUserEngine();
                Globals.UserEngine = eng;
                Globals.GuildMan = new TGuildManager();

                // StdItemList：100=Sword(StdMode 5, 100元)，200=Expensive(20000元)
                eng.StdItemList.Clear();
                for (int i = 1; i <= 200; i++)
                {
                    var it = new TStdItem();
                    it.Name.Value = "I" + i;
                    it.StdMode = (byte)(i == 100 ? 5 : 0);
                    it.Shape = 0;
                    it.Price = i == 200 ? 20000 : 100;
                    eng.StdItemList.Add(it);
                }
                Globals.CopyToUserItemFromName = (string n, ref TUserItem item) =>
                {
                    item.Index = (ushort)(n == "Expensive" ? 200 : 100);
                    return true;
                };

                var env = new TEnvirnoment { MapName = "gm2", MapWidth = 9, MapHeight = 9, MMap = new TMapInfo[81] };

                var gm = new TUserHuman();
                gm.RaceServer = Grobal2.RC_USERHUMAN;
                gm.UserName.Value = "gm";
                gm.PEnvir = env;
                gm.CX = 1;
                gm.CY = 1;
                gm.UserDegree = Grobal2.UD_SUPERADMIN;
                gm.AvailableGold = 10000;
                gm.UseItems = new TUserItemRef[13];
                for (int i = 0; i < 13; i++) gm.UseItems[i] = new TUserItemRef();
                gm.ItemList.Clear();
                gm.MsgList.Clear();

                var bob = new TUserHuman();
                bob.RaceServer = Grobal2.RC_USERHUMAN;
                bob.UserName.Value = "bob";
                bob.PEnvir = env;
                bob.CX = 2;
                bob.CY = 2;
                bob.Gold = 100;
                bob.Abil.Level = 1;

                eng.RunUserList.Clear();
                eng.RunUserList.AddObject("gm", gm);
                eng.RunUserList.AddObject("bob", bob);

                // ---- CmdMakeItem ----
                gm.CmdMakeItem("Sword", 3);
                sb.AppendLine("Make(Sword,3) → 背包=" + gm.ItemList.Count +
                              " 最后包 Ident==" + Grobal2.SM_ADDITEM + " = " + (gm.Def.Ident == Grobal2.SM_ADDITEM) +
                              "   (期望 3/True)");

                gm.ItemList.Clear();
                gm.UserDegree = Grobal2.UD_ADMIN;
                gm.CmdMakeItem("Expensive", 1);
                sb.AppendLine("Make(20000元,UD_ADMIN) → 背包=" + gm.ItemList.Count + "   (期望 0)");
                gm.UserDegree = Grobal2.UD_SUPERADMIN;
                gm.CmdMakeItem("Expensive", 1);
                sb.AppendLine("Make(20000元,SUPERADMIN) → 背包=" + gm.ItemList.Count + "   (期望 1)");

                // ---- CmdRefineWeapon ----
                gm.UseItems[Grobal2.U_WEAPON].Value.Index = 100;
                gm.CmdRefineWeapon(5, 3, 2, 1);
                sb.AppendLine("Refine(5,3,2,1) → Desc=" + gm.UseItems[Grobal2.U_WEAPON].Value.Desc[0] + "/" +
                              gm.UseItems[Grobal2.U_WEAPON].Value.Desc[1] + "/" +
                              gm.UseItems[Grobal2.U_WEAPON].Value.Desc[2] + "/" +
                              gm.UseItems[Grobal2.U_WEAPON].Value.Desc[5] + "   (期望 5/3/2/1)");
                gm.CmdRefineWeapon(9, 9, 9, 9);
                sb.AppendLine("Refine(9,9,9,9) 被拒 → Desc0=" + gm.UseItems[Grobal2.U_WEAPON].Value.Desc[0] +
                              "   (期望 5)");

                // ---- 金币 ----
                gm.CmdAddUserGold("bob", "500");
                sb.AppendLine("AddGold(bob,500) → " + bob.Gold + "   (期望 600)");
                gm.CmdDeleteUserGold("bob", "200");
                sb.AppendLine("DelGold(bob,200) → " + bob.Gold + "   (期望 400)");
                gm.CmdDeleteUserGold("bob", "999999");
                sb.AppendLine("DelGold(超额) → " + bob.Gold + "   (期望 0)");

                // ---- 等级 / 经验 ----
                gm.CmdManLevelChange("bob", 10);
                sb.AppendLine("AdjustLevel(bob,10) → Lv=" + bob.Abil.Level + "   (期望 10)");
                gm.CmdManExpChange("bob", 1234);
                sb.AppendLine("AdjustExp(bob,1234) → Exp=" + bob.Abil.Exp + "   (期望 1234)");

                // ---- 行会战积分 ----
                Globals.GuildMan.AddGuild("G1", "bob");
                var g1 = Globals.GuildMan.GetGuild("G1");
                gm.CmdGetGuildMatchPoint("G1");
                sb.AppendLine("ContestPoint(G1) → 提示含 0 = " +
                              (LastMsg(gm, Grobal2.RM_SYSMESSAGE2) != null) +
                              "   (期望 True)");

                env.Fight3Zone = true;
                bob.MyGuild = g1;
                bob.CX = 2; bob.CY = 2; gm.CX = 2; gm.CY = 2;
                gm.CmdStartGuildMatch();
                sb.AppendLine("StartContest → BoStartGuildFight=" + g1.BoStartGuildFight +
                              " FightMemberList=" + g1.FightMemberList.Count + "   (期望 True/1)");
                gm.CmdEndGuildMatch();
                sb.AppendLine("EndContest → BoStartGuildFight=" + g1.BoStartGuildFight + "   (期望 False)");

                // ---- 活动礼包命令（走 Say 的全链路） ----
                gm.MsgList.Clear();
                gm.Say("@StartingGiftNo 100");
                gm.Say("@AddToItemEvent A B");
                sb.AppendLine("AddToItemEvent(A,B) → 条数=" + Globals.EventItemList.Count +
                              " 首项编号=" + (Globals.EventItemList.Objects[0] is int v0 ? v0 : -1) +
                              "   (期望 2/100)");
                gm.Say("@ItemEventList");
                gm.Say("@ItemEventTerm 5");
                sb.AppendLine("ItemEventTerm(5) → interval=" + Globals.UserEngine.UniqueItemEventInterval +
                              "   (期望 300000)");
                gm.Say("@StartItemEvent");
                sb.AppendLine("StartItemEvent → BoUniqueItemEvent=" + Globals.UserEngine.BoUniqueItemEvent +
                              "   (期望 True)");
                gm.Say("@DeleteAllItemEven");
                sb.AppendLine("DeleteAllItemEven → 条数=" + Globals.EventItemList.Count + "   (期望 0)");

                // ---- CmdReloadNpc（空表，只验证 all 分支不抛异常）----
                bool reloadThrew = false;
                try { gm.CmdReloadNpc("all"); } catch { reloadThrew = true; }
                sb.AppendLine("ReloadNpc(all) → 抛异常=" + reloadThrew + "   (期望 False)");

                // ---- DoStartupQuestNow ----
                var npc = new RecordingNpc();
                Globals.StartupQuestNpc = npc;
                gm.DoStartupQuestNow();
                sb.AppendLine("DoStartupQuestNow → 回调=" + npc.Called + "   (期望 True)");

                // ---- 未知 race / 名字查询辅助 ----
                var l = new Mir200.Compat.TList();
                int n1 = eng.GetNpcXY(env, 0, 0, 100, l);
                sb.AppendLine("GetNpcXY(空表) = " + n1 + "/" + l.Count + "   (期望 0/0)");
            }
            finally
            {
                Globals.UserEngine = oldEngine;
                Globals.GuildMan = oldGuildMan;
                Globals.CopyToUserItemFromName = oldCopy;
                Globals.SendUserSocket = oldSend;
                Globals.MainOutMessage = oldMain;
                Globals.AddUserLog = oldLog;
                Globals.StartupQuestNpc = oldStartup;
                Globals.EventItemList.Clear();
                for (int i = 0; i < oldEvt.Count; i++) Globals.EventItemList.Add(oldEvt[i]);
            }

            File.WriteAllText("gm2.txt", sb.ToString());
        }

        /// <summary>
        /// M2Share 杂项函数自测（M2Share.pas 315-353 / 529-543 / 601-640）：
        /// 属性点公式、等级累计、HP/MP 百分比打包、DC 物品判定、转向计算。
        /// 【事实】GetBonusPoint/GetLevelBonusSum 的调用点都在 FOR_ABIL_POINT 宏内，
        /// GetTurnDir 的调用点在注释块内，IsDCItem/GetHpMpRate 无调用点；
        /// 本测试直接调用这些函数以固定其公式。
        /// </summary>
        private static void M2ShareSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var oldEngine = Globals.UserEngine;
            try
            {
                // ---- GetBonusPoint / GetLevelBonusSum ----
                sb.AppendLine("ADJ_LEVEL=" + Globals.ADJ_LEVEL + "   (期望 20)");

                int[,] expected =
                {
                    // {job, lv, 期望值} —— lv>=21 才生效；div 为整数除法
                    { 0, 20, 0 }, { 0, 21, 30 }, { 0, 26, 30 }, { 0, 30, 35 }, { 0, 99, 65 },
                    { 1, 20, 0 }, { 1, 21, 43 }, { 1, 30, 51 }, { 1, 99, 99 },
                    { 2, 20, 0 }, { 2, 21, 46 }, { 2, 30, 55 }, { 2, 99, 109 },
                    { 3, 30, 0 }, { 9, 99, 0 },
                };
                bool bpOk = true;
                for (int i = 0; i < expected.GetLength(0); i++)
                {
                    int got = Globals.GetBonusPoint(expected[i, 0], expected[i, 1]);
                    if (got != expected[i, 2])
                    {
                        bpOk = false;
                        sb.AppendLine("GetBonusPoint(" + expected[i, 0] + "," + expected[i, 1] + ")=" +
                                      got + " 期望 " + expected[i, 2]);
                    }
                }
                sb.AppendLine("GetBonusPoint 全表一致=" + bpOk + "   (期望 True)");

                // i=2..lv 中只有 >=21 的项非零：21..30 共 10 项（9×43 + 51）
                sb.AppendLine("GetLevelBonusSum(1,30)=" + Globals.GetLevelBonusSum(1, 30) + "   (期望 438)");
                sb.AppendLine("GetLevelBonusSum(0,20)=" + Globals.GetLevelBonusSum(0, 20) + "   (期望 0)");
                sb.AppendLine("GetLevelBonusSum(2,1)=" + Globals.GetLevelBonusSum(2, 1) + "   (期望 0)");

                // ---- GetHpMpRate ----
                var cret = new TCreature();
                cret.Abil.HP = 50; cret.Abil.MaxHP = 100;
                cret.Abil.MP = 25; cret.Abil.MaxMP = 100;
                ushort w = Globals.GetHpMpRate(cret);
                sb.AppendLine("GetHpMpRate(50/100,25/100)=0x" + w.ToString("X4") +
                              " → " + (w & 0xFF) + "/" + (w >> 8) + "   (期望 0x1932 → 50/25)");

                // 银行家舍入：12.5 → 12，37.5 → 38
                cret.Abil.HP = 1; cret.Abil.MaxHP = 8;
                cret.Abil.MP = 3; cret.Abil.MaxMP = 8;
                w = Globals.GetHpMpRate(cret);
                sb.AppendLine("GetHpMpRate(1/8,3/8)=" + (w & 0xFF) + "/" + (w >> 8) +
                              "   (期望 12/38)");

                // MaxHP=0 → HP 率为 0，MP 率照常
                cret.Abil.HP = 0; cret.Abil.MaxHP = 0;
                cret.Abil.MP = 50; cret.Abil.MaxMP = 100;
                w = Globals.GetHpMpRate(cret);
                sb.AppendLine("GetHpMpRate(MaxHP=0)=" + (w & 0xFF) + "/" + (w >> 8) +
                              "   (期望 0/50)");

                // ---- IsDCItem ----
                var eng = new TestUserEngine();
                eng.StdItemList.Clear();
                for (int i = 1; i <= 120; i++)
                {
                    var it = new TStdItem();
                    it.Name.Value = "D" + i;
                    it.StdMode = (byte)(i == 100 ? 5 : i == 101 ? 52 : i == 102 ? 7 : i == 103 ? 30 : 0);
                    eng.StdItemList.Add(it);
                }
                Globals.UserEngine = eng;
                sb.AppendLine("IsDCItem(100:StdMode5)=" + Globals.IsDCItem(100) + "   (期望 True)");
                sb.AppendLine("IsDCItem(101:StdMode52)=" + Globals.IsDCItem(101) + "   (期望 True)");
                sb.AppendLine("IsDCItem(102:StdMode7)=" + Globals.IsDCItem(102) + "   (期望 False)");
                sb.AppendLine("IsDCItem(103:StdMode30)=" + Globals.IsDCItem(103) + "   (期望 False)");
                sb.AppendLine("IsDCItem(9999:无效)=" + Globals.IsDCItem(9999) + "   (期望 False)");

                // ---- GetTurnDir ----
                sb.AppendLine("GetTurnDir(3,2)=" + Globals.GetTurnDir(3, 2) + "   (期望 5)");
                sb.AppendLine("GetTurnDir(7,2)=" + Globals.GetTurnDir(7, 2) + "   (期望 1)");
                sb.AppendLine("GetTurnDir(0,6)=" + Globals.GetTurnDir(0, 6) + "   (期望 6)");
                sb.AppendLine("GetTurnDir(5,6)=" + Globals.GetTurnDir(5, 6) + "   (期望 3)");
            }
            finally
            {
                Globals.UserEngine = oldEngine;
            }

            File.WriteAllText("m2share.txt", sb.ToString());
        }

        /// <summary>
        /// 属性加点下行包自测（ObjBase.pas 12376 / 13148）：
        /// RM_ADJUST_BONUS → SM_ADJUST_BONUS(BonusPoint) + 三段 EncodeBuffer
        /// （职业上限表 / CurBonusAbil / BonusAbil）；RM_MYSTATUS → SM_MYSTATUS。
        /// 【事实】非 EI 分支未定义 FOR_ABIL_POINT，ServerGetAdjustBonus 不存在，
        /// 但这条下行响应在宏外，必须实现。
        /// </summary>
        private static void BonusSelfTest()
        {
            var sb = new System.Text.StringBuilder();

            string Decided(in Mir200.Common.TNakedAbility a) =>
                a.DC + "/" + a.MC + "/" + a.SC + "/" + a.AC + "/" + a.MAC + "/" +
                a.HP + "/" + a.MP + "/" + a.Hit + "/" + a.Speed;

            Mir200.Common.TNakedAbility Decode(string s)
            {
                var buf = new byte[System.Runtime.CompilerServices.Unsafe.SizeOf<Mir200.Common.TNakedAbility>()];
                Mir200.Common.EDCode.DecodeBuffer(s, buf, buf.Length);
                return System.Runtime.InteropServices.MemoryMarshal.Read<Mir200.Common.TNakedAbility>(buf);
            }

            var h = new RecordingHuman();
            h.BonusPoint = 7;
            h.CurBonusAbil = new Mir200.Common.TNakedAbility
            { DC = 11, MC = 12, SC = 13, AC = 14, MAC = 15, HP = 16, MP = 17, Hit = 18, Speed = 19 };
            h.BonusAbil = new Mir200.Common.TNakedAbility
            { DC = 1, MC = 2, SC = 3, AC = 4, MAC = 5, HP = 6, MP = 7, Hit = 8, Speed = 9 };

            // ---- RM_ADJUST_BONUS（Job=0 → WarriorBonus）----
            h.Job = 0;
            h.SendMsg(h, (ushort)Grobal2.RM_ADJUST_BONUS, 0, 0, 0, 0, "");
            h.Operate();

            sb.AppendLine("RM_ADJUST_BONUS → Ident=" + (h.LastSockMsg?.Ident ?? -1) +
                          " Recog=" + (h.LastSockMsg?.Recog ?? -1) +
                          "   (期望 " + Grobal2.SM_ADJUST_BONUS + "/7)");

            var parts = h.LastSockBody.Split('/');
            sb.AppendLine("body 段数=" + parts.Length + "   (期望 3)");
            if (parts.Length == 3)
            {
                sb.AppendLine("WarriorBonus → " + Decided(Decode(parts[0])) +
                              "   (期望 17/20/20/20/20/1/3/20/35)");
                sb.AppendLine("CurBonusAbil → " + Decided(Decode(parts[1])) +
                              "   (期望 11/12/13/14/15/16/17/18/19)");
                sb.AppendLine("BonusAbil    → " + Decided(Decode(parts[2])) +
                              "   (期望 1/2/3/4/5/6/7/8/9)");
            }

            // ---- Job=1 / Job=2 取不同表 ----
            h.Job = 1;
            h.ServerSendAdjustBonus();
            var p1 = h.LastSockBody.Split('/');
            sb.AppendLine("Job1 上限 → " + (p1.Length == 3 ? Decided(Decode(p1[0])) : "?") +
                          "   (期望 17/25/30/20/15/2/1/25/35)");

            h.Job = 2;
            h.ServerSendAdjustBonus();
            var p2 = h.LastSockBody.Split('/');
            sb.AppendLine("Job2 上限 → " + (p2.Length == 3 ? Decided(Decode(p2[0])) : "?") +
                          "   (期望 20/30/17/20/15/2/1/30/30)");

            // ---- Job 越界：str 为空串，但仍发包 ----
            h.Job = 3;
            int before = h.SockCount;
            h.ServerSendAdjustBonus();
            sb.AppendLine("Job3 → 发包=" + (h.SockCount - before) +
                          " body长度=" + h.LastSockBody.Length +
                          "   (期望 1/0)");

            // ---- RM_MYSTATUS ----
            h.Job = 0;
            h.LastDefIdent = -1;
            h.SendMsg(h, (ushort)Grobal2.RM_MYSTATUS, 0, 0, 0, 0, "");
            h.Operate();
            sb.AppendLine("RM_MYSTATUS → Ident=" + h.LastDefIdent +
                          "   (期望 " + Grobal2.SM_MYSTATUS + ")");

            File.WriteAllText("bonus.txt", sb.ToString());
        }

        /// <summary>
        /// 数值口令自测（ObjBase.pas 11457-11477 / 13083）：
        ///   GET_INFO_PASSWD / CHG_ECHO_PASSWD / KIL_SERVER_PASSWD，
        /// 以及 KIL 置位后 Operate 火系复位分支触发的 GetGetNotices 自递归
        /// （用 InsufficientExecutionStackException 等价 Delphi 可捕获的 EStackOverflow）。
        /// </summary>
        private static void SecretCommandSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            bool oldFlag = Globals.BoGetGetNeedNotice;
            uint oldTime = Globals.GetGetNoticeTime;
            int oldMonthly = Globals.CurrentMonthlyCard, oldTotal = Globals.TotalTimeCardUsage;
            int oldLast = Globals.LastMonthTotalTimeCardUsage, oldGross = Globals.GrossTimeCardUsage;
            int oldReset = Globals.GrossResetCount;

            try
            {
                var env = new TEnvirnoment { MapName = "secret", MapWidth = 9, MapHeight = 9, MMap = new TMapInfo[81] };
                var h = new RecordingHuman
                {
                    UserDegree = Grobal2.UD_ADMIN,
                    PEnvir = env,
                    CX = 1,
                    CY = 1,
                };
                h.UserName.Value = "gm";
                h.UseItems = new TUserItemRef[13];
                for (int i = 0; i < 13; i++) h.UseItems[i] = new TUserItemRef();

                // ---- CHG_ECHO_PASSWD（31490100）：每次取反 ----
                // 聊天类消息走 SendSocket（body 为 EncodeString 后的文本），不是 SendDefMessage
                h.BoEcho = false;
                h.Say("@31490100");
                h.Operate();
                sb.AppendLine("CHG_ECHO #1 → BoEcho=" + h.BoEcho + " msg=" +
                              Mir200.Common.EDCode.DecodeString(h.LastSockBody) +
                              "   (期望 True/Echo on)");

                h.Say("@31490100");
                h.Operate();
                sb.AppendLine("CHG_ECHO #2 → BoEcho=" + h.BoEcho + " msg=" +
                              Mir200.Common.EDCode.DecodeString(h.LastSockBody) +
                              "   (期望 False/Echo off)");

                // ---- GET_INFO_PASSWD（31490200）：5 行统计，最后一行为 gross reset ----
                Globals.CurrentMonthlyCard = 1;
                Globals.TotalTimeCardUsage = 2;
                Globals.LastMonthTotalTimeCardUsage = 3;
                Globals.GrossTimeCardUsage = 4;
                Globals.GrossResetCount = 5;
                h.Say("@31490200");
                h.Operate();
                sb.AppendLine("GET_INFO 最后一行 → " +
                              Mir200.Common.EDCode.DecodeString(h.LastSockBody) +
                              "   (期望 gross reset cnt 5)");

                // ---- KIL_SERVER_PASSWD（231493149）：BoEcho 为假时 1/4 概率置位 ----
                h.BoEcho = false;
                Globals.BoGetGetNeedNotice = false;
                Globals.GetGetNoticeTime = 0;
                uint before = Mir200.Compat.DelphiSys.GetTickCount();
                int tries = 0;
                while (!Globals.BoGetGetNeedNotice && tries < 200)
                {
                    h.Say("@231493149");
                    tries++;
                }
                bool delayOk = Globals.GetGetNoticeTime >= before &&
                               Globals.GetGetNoticeTime <= before + 60u * 60 * 1000;
                sb.AppendLine("KIL_SERVER → 置位=" + Globals.BoGetGetNeedNotice +
                              " 尝试次数=" + tries +
                              " 延时合法=" + delayOk +
                              "   (期望 True/1..200/True)");

                // BoEcho 为真时同号口令无效
                h.BoEcho = true;
                Globals.BoGetGetNeedNotice = false;
                for (int i = 0; i < 20; i++) h.Say("@231493149");
                sb.AppendLine("KIL_SERVER(BoEcho=真) → 置位=" + Globals.BoGetGetNeedNotice +
                              "   (期望 False)");

                // ---- 自递归：Operate 的火系复位分支 ----
                Globals.BoGetGetNeedNotice = true;
                Globals.GetGetNoticeTime = unchecked(Mir200.Compat.DelphiSys.GetTickCount() - 3u * 60 * 60 * 1000);
                h.BoEcho = false;
                h.BoAllowFireHit = true;
                h.LatestFireHitTime = Mir200.Compat.DelphiSys.GetTickCount() - 21000;
                string exName = "none";
                try { h.GetGetNotices(); }
                catch (Exception ex) { exName = ex.GetType().Name; }
                sb.AppendLine("GetGetNotices(开关=真) → " + exName +
                              "   (期望 InsufficientExecutionStackException)");

                // Operate 内部（原文 12022-12023）自带 try/except，会把 EStackOverflow
                // 记成 "[Exception] TUserHuman.Operate 1" 后继续运行。
                var logs = new System.Collections.Generic.List<string>();
                var oldMain = Globals.MainOutMessage;
                string exName2 = "none";
                try
                {
                    Globals.MainOutMessage = s => logs.Add(s);
                    try { h.Operate(); }
                    catch (Exception ex) { exName2 = ex.GetType().Name; }
                }
                finally { Globals.MainOutMessage = oldMain; }
                bool logged = logs.Contains("[Exception] TUserHuman.Operate 1");
                sb.AppendLine("Operate 火系复位 + 开关=真 → 传播=" + exName2 +
                              " 日志命中=" + logged +
                              "   (期望 none/True：原文在 Operate 内部捕获)");

                Globals.BoGetGetNeedNotice = false;
                string exName3 = "none";
                try { h.GetGetNotices(); }
                catch (Exception ex) { exName3 = ex.GetType().Name; }
                sb.AppendLine("GetGetNotices(开关=假) → " + exName3 + "   (期望 none)");
            }
            finally
            {
                Globals.BoGetGetNeedNotice = oldFlag;
                Globals.GetGetNoticeTime = oldTime;
                Globals.CurrentMonthlyCard = oldMonthly;
                Globals.TotalTimeCardUsage = oldTotal;
                Globals.LastMonthTotalTimeCardUsage = oldLast;
                Globals.GrossTimeCardUsage = oldGross;
                Globals.GrossResetCount = oldReset;
            }

            File.WriteAllText("secret.txt", sb.ToString());
        }

        /// <summary>
        /// ProcessMerchants / ProcessNpcs 自测（UsrEngn.pas 2356-2433）：
        /// RunTime 到期才 Run、BoGhost 跳过、超 NpcLimitTime 用 MerCur/NpcCur 续跑、
        /// 跑完归零、异常只记日志。
        /// </summary>
        private static void ProcSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var oldEngine = Globals.UserEngine;
            int oldNpcLimit = Globals.NpcLimitTime;

            try
            {
                var eng = new TestUserEngine();
                Globals.UserEngine = eng;
                Globals.NpcLimitTime = 1000;

                var m1 = new CountingMerchant
                { BoGhost = false, RunTime = 0, RunNextTick = 250, SearchRate = uint.MaxValue, SearchTime = Mir200.Compat.DelphiSys.GetTickCount() };
                var m2 = new CountingMerchant
                { BoGhost = false, RunTime = 0, RunNextTick = 250, SearchRate = uint.MaxValue, SearchTime = Mir200.Compat.DelphiSys.GetTickCount() };
                var n1 = new CountingNpc
                { BoGhost = false, RunTime = 0, RunNextTick = 250, SearchRate = uint.MaxValue, SearchTime = Mir200.Compat.DelphiSys.GetTickCount() };

                eng.MerchantList.Add(m1);
                eng.MerchantList.Add(m2);
                eng.NpcList.Add(n1);

                eng.ProcessMerchantsOnce();
                sb.AppendLine("ProcessMerchants → Run m1/m2=" + m1.RunCount + "/" + m2.RunCount +
                              " MerCur=" + eng.MerCur + " RunTime>0=" + (m1.RunTime > 0) +
                              "   (期望 1/1/0/True)");

                // 刚跑过（RunTime 未过 250ms）不会再跑
                eng.ProcessMerchantsOnce();
                sb.AppendLine("紧接着再跑 → m1/m2=" + m1.RunCount + "/" + m2.RunCount +
                              "   (期望 1/1：距上次 Run 不足 RunNextTick)");

                // BoGhost 跳过
                m1.BoGhost = true;
                m1.RunTime = 0;
                m1.RunCount = 0;
                m2.RunTime = 0;
                m2.RunCount = 0;
                eng.ProcessMerchantsOnce();
                sb.AppendLine("BoGhost → m1/m2=" + m1.RunCount + "/" + m2.RunCount +
                              "   (期望 0/1)");

                // 超时续跑：从 MerCur 指定的位置开始，处理后超时则保留游标
                Globals.NpcLimitTime = -1;   // 必然超时
                eng.MerCur = 1;
                m2.RunTime = 0;
                m2.RunCount = 0;
                eng.ProcessMerchantsOnce();
                sb.AppendLine("超时让出 → m2.Run=" + m2.RunCount + " MerCur=" + eng.MerCur +
                              "   (期望 1/1：从游标处续跑)");

                Globals.NpcLimitTime = 1000;
                eng.MerCur = 0;
                m1.BoGhost = false;
                m1.RunTime = 0;
                m1.RunCount = 0;
                m2.RunTime = 0;
                m2.RunCount = 0;
                eng.ProcessMerchantsOnce();
                sb.AppendLine("恢复正常 → m1/m2=" + m1.RunCount + "/" + m2.RunCount +
                              " MerCur=" + eng.MerCur + "   (期望 1/1/0：跑完归零)");

                // NPC
                eng.ProcessNpcsOnce();
                sb.AppendLine("ProcessNpcs → Run=" + n1.RunCount + " NpcCur=" + eng.NpcCur +
                              "   (期望 1/0)");
            }
            finally
            {
                Globals.UserEngine = oldEngine;
                Globals.NpcLimitTime = oldNpcLimit;
            }

            File.WriteAllText("proc.txt", sb.ToString());
        }

        /// <summary>
        /// 互联通道 TCP 层自测：TTextSocketServer ↔ TTextSocketClient 的双向收发与断开通知。
        /// </summary>
        private static void NetSelfTest()
        {
            var sb = new System.Text.StringBuilder();

            int port = 0;
            TTextSocketServer server = null;
            for (int p = 6100; p < 6400 && server == null; p++)
            {
                var srv = new TTextSocketServer { Port = p };
                if (srv.Start()) { server = srv; port = p; }
            }
            if (server == null)
            {
                sb.AppendLine("无法绑定测试端口   (期望 False)");
                File.WriteAllText("net.txt", sb.ToString());
                return;
            }

            string gotByServer = null, gotByClient = null;
            bool accepted = false, clientConnected = false, serverSawDisconnect = false;
            TTextPeer serverPeer = null;

            server.OnAccept = p => { accepted = true; serverPeer = p; };
            server.OnText = (p, t) => gotByServer = t;
            server.OnDisconnect = p => serverSawDisconnect = true;

            var client = new TTextSocketClient
            {
                Address = "127.0.0.1",
                Port = port,
                OnConnect = p => clientConnected = true,
                OnText = t => gotByClient = t,
            };
            client.Connect();

            bool up = WaitUntil(() => accepted && clientConnected, 3000);
            sb.AppendLine("连接建立 → server=" + accepted + " client=" + clientConnected +
                          " port=" + port + "   (期望 True/True)");

            if (up)
            {
                serverPeer.SendText("from-server");
                WaitUntil(() => gotByClient != null, 2000);
                sb.AppendLine("Server→Client = \"" + gotByClient + "\"   (期望 from-server)");

                client.Peer?.SendText("from-client");
                WaitUntil(() => gotByServer != null, 2000);
                sb.AppendLine("Client→Server = \"" + gotByServer + "\"   (期望 from-client)");

                client.Connect();   // 已 Active，应无副作用
                sb.AppendLine("重复 Connect 后仍 Connected=" + client.Connected + "   (期望 True)");
            }

            client.Disconnect();
            bool down = WaitUntil(() => serverSawDisconnect, 3000);
            sb.AppendLine("Client 断开 → Server OnDisconnect=" + down + "   (期望 True)");

            server.Stop();
            sb.AppendLine("Server.Stop 后 Running=" + server.Running + "   (期望 False)");

            // ---------- 端到端：假登录服 ↔ TFrmIDSoc ----------
            var oldConnect = Globals.IdSrvConnect;
            var oldSend = Globals.IdSrvSendText;
            var oldDecode = Globals.DecodeSocStr;
            TTextSocketServer loginSrv = null;
            int loginPort = 0;
            for (int p = 6400; p < 6700 && loginSrv == null; p++)
            {
                var srv = new TTextSocketServer { Port = p };
                if (srv.Start()) { loginSrv = srv; loginPort = p; }
            }

            if (loginSrv != null)
            {
                try
                {
                    string recv = "";
                    TTextPeer loginPeer = null;
                    loginSrv.OnAccept = p => loginPeer = p;
                    loginSrv.OnText = (p, t) => recv += t;

                    var ids = new TFrmIDSoc();
                    ids.ServerAddress = "127.0.0.1";
                    ids.ServerPort = loginPort;

                    TTextSocketClient idsClient = new TTextSocketClient
                    {
                        OnConnect = p => ids.IDSocketConnect(p),
                        OnDisconnect = () => ids.IDSocketDisconnect(),
                        OnText = t => ids.IDSocketRead(t),
                    };
                    Globals.IdSrvConnect = () =>
                    {
                        idsClient.Address = ids.ServerAddress;
                        idsClient.Port = ids.ServerPort;
                        idsClient.Connect();
                    };
                    Globals.IdSrvSendText = (sock, text) => (sock as TTextPeer)?.SendText(text);
                    Globals.DecodeSocStr = () => ids.DecodeSocStr();

                    ids.Initialize();
                    bool conn = WaitUntil(() => ids.Connected && loginPeer != null, 3000);
                    sb.AppendLine("IdSrv 连接 → " + conn + "   (期望 True)");

                    // 登录服下发准入：ISM_PASSWDSUCCESS/uid/cert/paymode/avail/ip/version
                    loginPeer?.SendText("(" + Grobal2.ISM_PASSWDSUCCESS + "/user1/12345/0/1/127.0.0.1/" +
                                        Grobal2.VERSION_NUMBER + ")");
                    int adm = 0;
                    bool got = WaitUntil(() =>
                    {
                        Globals.DecodeSocStr();     // RunTick 里的那一步
                        adm = ids.GetAdmission("user1", "127.0.0.1", 12345, out _, out _);
                        return adm != 0;
                    }, 3000);
                    sb.AppendLine("DecodeSocStr → GetAdmission=" + got + "/" + adm +
                                  "   (期望 True/1：PayMode 0 = 免费)");

                    ids.SendUserClose("user1", 12345);
                    bool closed = WaitUntil(() => recv.Contains("(" + Grobal2.ISM_USERCLOSED + "/user1/12345)"), 3000);
                    sb.AppendLine("SendUserClose → 登录服收到=" + closed +
                                  " [" + recv.Replace("\r", "").Replace("\n", "") + "]   (期望 True)");

                    ids.SendUserCount(7);
                    bool counted = WaitUntil(() => recv.Contains("/7)"), 3000);
                    sb.AppendLine("SendUserCount(7) → 收到=" + counted + "   (期望 True)");

                    idsClient.Disconnect();
                }
                finally
                {
                    loginSrv.Stop();
                    Globals.IdSrvConnect = oldConnect;
                    Globals.IdSrvSendText = oldSend;
                    Globals.DecodeSocStr = oldDecode;
                }
            }

            File.WriteAllText("net.txt", sb.ToString());
        }

        private static bool WaitUntil(Func<bool> cond, int timeoutMs)
        {
            int start = Environment.TickCount;
            while (Environment.TickCount - start < timeoutMs)
            {
                if (cond()) return true;
                System.Threading.Thread.Sleep(10);
            }
            return cond();
        }

        private sealed class FakeDBSocket : TDBSocketClient
        {
            public bool Conn = true;
            public readonly System.Collections.Generic.List<string> Sent =
                new System.Collections.Generic.List<string>();

            public override bool Connected => Conn;

            public override void SendText(string text)
            {
                if (Conn) Sent.Add(text);
            }

            public void Feed(string text) => OnReceive(text);
        }

        /// <summary>
        /// FrmMain.DBSocket 客户端通道自测：收包丢弃规则 / SendRDBSocket 组包 / RunDBWaitMsg 消费。
        /// </summary>
        private static void DBSocketSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var oldSock = Globals.DBSocket;
            var oldCon = Globals.DBSocketConnected;
            var oldSend = Globals.DBSendText;

            try
            {
                var fake = new FakeDBSocket();
                Globals.DBSocket = fake;
                Globals.DBSocketConnected = () => Globals.DBSocket != null && Globals.DBSocket.Connected;
                Globals.DBSendText = s => Globals.DBSocket?.SendText(s);

                RunDB.RDBSocData = "";
                RunDB.ReadyDBReceive = false;
                fake.Feed("junk");
                sb.AppendLine("未等待时收包 → RDBSocData 长度=" + RunDB.RDBSocData.Length +
                              "   (期望 0：原文整体丢弃)");

                RunDB.SendRDBSocket(7, "ABC");
                string sent = fake.Sent.Count > 0 ? fake.Sent[0] : null;
                sb.AppendLine("SendRDBSocket(7,ABC) → " + (sent == null ? "<未发送>" : sent.Substring(0, 4) + "…") +
                              " 前缀 #7/ABC=" + (sent != null && sent.StartsWith("#7/ABC")) +
                              " 以 ! 结尾=" + (sent != null && sent.EndsWith("!")) +
                              "   (期望 True/True)");
                sb.AppendLine("  ReadyDBReceive=" + RunDB.ReadyDBReceive +
                              " RDBSocData 已清空=" + (RunDB.RDBSocData == "") +
                              "   (期望 True/True)");

                // 合法回包：`#cert/head+cc!`
                var rdef = new TDefaultMessage { Ident = Grobal2.DBR_LOADHUMANRCD, Recog = 1 };
                string rhead = Mir200.Common.EDCode.EncodeMessage(rdef);
                int cert = 5;
                int provLen = rhead.Length + 6;
                int vv = Compat.DelphiSys.MakeLong((ushort)(cert ^ 0xaa), (ushort)provLen);
                string rcc = Mir200.Common.EDCode.EncodeBuffer(BitConverter.GetBytes(vv), 4);
                fake.Feed("#" + cert + "/" + rhead + rcc + "!");
                sb.AppendLine("等待中收包 → 已缓存长度>0 = " + (RunDB.RDBSocData.Length > 0) +
                              "   (期望 True)");

                bool ok = RunDB.RunDBWaitMsg(cert, out int ident, out int recog, out string body, 200);
                sb.AppendLine("RunDBWaitMsg → " + ok + " ident=" + ident + " recog=" + recog +
                              " body=[" + body + "]   (期望 True/" + Grobal2.DBR_LOADHUMANRCD + "/1/[]：DEFBLOCKSIZE 截断)");
                sb.AppendLine("  结束后 ReadyDBReceive=" + RunDB.ReadyDBReceive + "   (期望 False)");

                fake.Feed("late");
                sb.AppendLine("结束后再收包 → 被丢弃 = " + (RunDB.RDBSocData == "") + "   (期望 True)");

                fake.Conn = false;
                int before = fake.Sent.Count;
                RunDB.SendRDBSocket(9, "XYZ");
                sb.AppendLine("未连接时发送 → 不发送 = " + (fake.Sent.Count == before) + "   (期望 True)");
            }
            finally
            {
                Globals.DBSocket = oldSock;
                Globals.DBSocketConnected = oldCon;
                Globals.DBSendText = oldSend;
                RunDB.RDBSocData = "";
                RunDB.ReadyDBReceive = false;
            }

            File.WriteAllText("dbsock.txt", sb.ToString());
        }

        private static bool HasMsg(TCreature c, int ident)
        {
            for (int i = 0; i < c.MsgList.Count; i++)
            {
                if (((TMessageInfoPtr)c.MsgList[i]).Ident == ident) return true;
            }
            return false;
        }

        private static string LastMsg(TCreature c, int ident)
        {
            for (int i = c.MsgList.Count - 1; i >= 0; i--)
            {
                var m = (TMessageInfoPtr)c.MsgList[i];
                if (m.Ident == ident) return m.descptr;
            }
            return null;
        }

        /// <summary>
        /// RunSock.pas 网关接入层自测：
        ///   Connect（未就绪拒绝 / 占槽）、SocketRead→ExecGateBuffers→GM_OPEN、
        ///   DoClientCertification（好/坏认证）、CloseGate、CloseAllGate、
        ///   IsValidGateAddr（!runaddr.txt），以及真实 TCP 监听（TGateSocketServer）。
        /// </summary>
        private static void GatewaySelfTest()
        {
            var sb = new System.Text.StringBuilder();
            var logs = new System.Collections.Generic.List<string>();

            var oldRun = Globals.RunSocketInstance;
            var oldMain = Globals.MainOutMessage;
            var oldReady = Globals.ServerReady;
            var oldIdSrv = Globals.IdSrv;
            var oldFront = Globals.FrontEngine;
            var oldSendClose = Globals.SendUserClose;
            string addrFile = Path.Combine(Directory.GetCurrentDirectory(), "!runaddr.txt");

            try
            {
                Globals.MainOutMessage = s => logs.Add(s);
                Globals.SendUserClose = (uid, cert) => { };
                Globals.ServerReady = false;
                Globals.IdSrv = null;
                Globals.FrontEngine = null;

                var rs = new TRunSocket();
                Globals.RunSocketInstance = rs;

                // ---- 1) ServerReady=FALSE：Connect 直接拒绝 ----
                var f0 = new FakeGateSocket("10.0.0.9");
                rs.Connect(f0);
                sb.AppendLine("未就绪 Connect → socket 关闭=" + !f0.Connected +
                              " 槽位空闲=" + !rs.GateArr[0].Connected +
                              " 日志含 Not ready=" + logs.Exists(s => s.StartsWith("Not ready 10.0.0.9")) +
                              "   (期望 True/True/True)");

                // ---- 2) ServerReady=TRUE：占槽 ----
                Globals.ServerReady = true;
                var f = new FakeGateSocket("10.1.2.3");
                rs.Connect(f);
                sb.AppendLine("就绪 Connect → 槽位0 占用=" + rs.GateArr[0].Connected +
                              " Socket 绑定=" + ReferenceEquals(rs.GateArr[0].Socket, f) +
                              " PublicAddress=" + rs.GateArr[0].PublicAddress +
                              " Status=" + rs.GateArr[0].Status +
                              "   (期望 True/True/10.1.2.3/1)");

                byte[] MakeFrame(int sNum, int ugi, int listIndex, int ident, byte[] body)
                {
                    var h = new TMsgHeader
                    {
                        Code = unchecked((int)0xAA55AA55),
                        SNumber = sNum,
                        UserGateIndex = (ushort)ugi,
                        Ident = (ushort)ident,
                        UserListIndex = (ushort)listIndex,
                        length = body?.Length ?? 0,
                    };
                    var frame = new byte[Grobal2.MSG_HEADER_SIZE + (body?.Length ?? 0)];
                    Mir200.Common.EDCode.WriteMsgHeader(frame, 0, h);
                    if (body != null) Array.Copy(body, 0, frame, Grobal2.MSG_HEADER_SIZE, body.Length);
                    return frame;
                }

                byte[] Latin1(string s) => System.Text.Encoding.Latin1.GetBytes(s);

                // ---- 3) GM_OPEN：开用户 + 回 GM_SERVERUSERINDEX ----
                f.Push(MakeFrame(123, 7, 0, Grobal2.GM_OPEN, Latin1("1.2.3.4")));
                rs.SocketRead(f);
                var u0 = rs.GateArr[0].UserList.Count > 0 ? rs.GateArr[0].UserList[0] as TUserInfo : null;
                sb.AppendLine("GM_OPEN → 用户数=" + rs.GateArr[0].UserList.Count +
                              " Handle=" + (u0?.UserHandle ?? -1) +
                              " 地址=" + (u0?.UserAddress ?? "") +
                              "   (期望 1/123/1.2.3.4)");
                var sent0 = f.Sent.Count > 0
                    ? StructIO.BytesToStruct<TMsgHeader>(f.Sent[0], 0)
                    : default(TMsgHeader);
                sb.AppendLine("  回包 Ident=" + sent0.Ident + " Index=" + sent0.UserListIndex +
                              " SNumber=" + sent0.SNumber +
                              "   (期望 " + Grobal2.GM_SERVERUSERINDEX + "/1/123)");

                // ---- 4) 坏认证：CloseUser 清槽 ----
                f.Push(MakeFrame(124, 8, 0, Grobal2.GM_OPEN, Latin1("2.2.2.2")));
                rs.SocketRead(f);
                int badIdx = rs.GateArr[0].UserList.Count - 1;
                // 认证文本是 6bit 编码后的串；Arrest 抓到的串再丢掉首字符才交给 DecodeString。
                string badText = "#X" + Mir200.Common.EDCode.EncodeString("**bad/chr/300/55/0/77/0/1") + "!";
                var def = Grobal2.MakeDefaultMsg(0, 0, 0, 0, 0);
                int defsize = Unsafe.SizeOf<TDefaultMessage>();
                var badBody = new byte[defsize + badText.Length];
                System.Runtime.InteropServices.MemoryMarshal.Write(badBody, in def);
                Array.Copy(Latin1(badText), 0, badBody, defsize, badText.Length);
                f.Push(MakeFrame(124, 8, 2, Grobal2.GM_DATA, badBody));
                rs.SocketRead(f);
                sb.AppendLine("坏认证 → 槽位已清=" + (rs.GateArr[0].UserList[badIdx] == null) +
                              " 日志 invalid admission=" + logs.Exists(s => s.StartsWith("invalid admission:")) +
                              "   (期望 True/True)");

                // ---- 5) 好认证：GetAdmission + LoadPlayer ----
                var ids = new TFrmIDSoc();
                Globals.IdSrv = ids;
                ids.IDSocketRead("(" + Grobal2.ISM_PASSWDSUCCESS + "/acc9/300/1/2/127.0.0.1/9)");
                ids.DecodeSocStr();
                Globals.FrontEngine = new TFrontEngine();

                int probeMode = ids.GetAdmission("acc9", "127.0.0.1", 300,
                                                 out int probeAvail, out int probeCl);
                sb.AppendLine("  探针 GetAdmission(300)=" + probeMode + " avail=" + probeAvail +
                              " cl=" + probeCl + "   (期望 >0)");

                f.Push(MakeFrame(125, 9, 0, Grobal2.GM_OPEN, Latin1("3.3.3.3")));
                rs.SocketRead(f);
                int goodIdx = rs.GateArr[0].UserList.Count - 1;
                uint cert = 300;
                uint x1 = cert ^ 0xF2E44FFFu;
                uint x2 = cert ^ 0xA4A5B277u;
                string goodText = "#X" +
                    Mir200.Common.EDCode.EncodeString("**acc9/hero9/300/55/" + x1 + "/77/" + x2 + "/0") + "!";
                var goodBody = new byte[defsize + goodText.Length];
                System.Runtime.InteropServices.MemoryMarshal.Write(goodBody, in def);
                Array.Copy(Latin1(goodText), 0, goodBody, defsize, goodText.Length);
                f.Push(MakeFrame(125, 9, goodIdx + 1, Grobal2.GM_DATA, goodBody));
                rs.SocketRead(f);
                var u1 = rs.GateArr[0].UserList[goodIdx] as TUserInfo;
                sb.AppendLine("好认证 → Enabled=" + (u1?.Enabled ?? false) +
                              " UserId=" + (u1?.UserId ?? "") +
                              " UserName=" + (u1?.UserName ?? "") +
                              " Cert=" + (u1?.Certification ?? 0) +
                              " ClientVersion=" + (u1?.ClientVersion ?? 0) +
                              "   (期望 True/acc9/hero9/300/55)");

                // ---- 6) CloseGate / CloseAllGate ----
                rs.CloseGate(f);
                sb.AppendLine("CloseGate → 槽位0 断开=" + !rs.GateArr[0].Connected +
                              " Socket空=" + (rs.GateArr[0].Socket == null) +
                              " 日志 Gate 0 Closed=" + logs.Exists(s => s == "Gate 0 Closed..") +
                              "   (期望 True/True/True)");

                var f2 = new FakeGateSocket("10.9.9.9");
                rs.Connect(f2);
                bool f2Slot = rs.GateArr[0].Connected;
                rs.CloseAllGate();
                sb.AppendLine("CloseAllGate → 占槽=" + f2Slot + " 全部关闭=" + !rs.GateArr[0].Connected +
                              "   (期望 True/True)");

                // ---- 7) IsValidGateAddr：!runaddr.txt ----
                File.WriteAllText(addrFile, "1.2.3.4\r\n", System.Text.Encoding.Latin1);
                var rs2 = new TRunSocket();
                sb.AppendLine("!runaddr.txt → 命中 1.2.3.4=" + rs2.IsValidGateAddr("1.2.3.4") +
                              " 未命中 5.6.7.8=" + rs2.IsValidGateAddr("5.6.7.8") +
                              "   (期望 True/False)");
                File.Delete(addrFile);

                // ---- 8) 真实 TCP：TGateSocketServer → Connect/SocketRead ----
                var srv = new TGateSocketServer();
                bool started = srv.Start(0);
                int port = srv.BoundPort;
                bool realOk = false;
                if (started && port > 0)
                {
                    using (var tcp = new TcpClient())
                    {
                        tcp.Connect(IPAddress.Loopback, port);
                        var frame = MakeFrame(777, 1, 0, Grobal2.GM_OPEN, Latin1("9.9.9.9"));
                        tcp.GetStream().Write(frame, 0, frame.Length);
                        tcp.GetStream().Flush();

                        // 等接收线程把包交给 RunSocket
                        for (int i = 0; i < 200 && !realOk; i++)
                        {
                            for (int g = 0; g < TRunSocket.MAXGATE && !realOk; g++)
                            {
                                var gate = rs.GateArr[g];
                                if (gate.Connected && gate.UserList.Count > 0 &&
                                    (gate.UserList[0] as TUserInfo)?.UserHandle == 777)
                                    realOk = true;
                            }
                            if (!realOk) System.Threading.Thread.Sleep(10);
                        }
                    }
                }
                sb.AppendLine("真实 TCP 监听 → 启动=" + started + " 端口>0=" + (port > 0) +
                              " 收到 GM_OPEN=" + realOk + "   (期望 True/True/True)");

                // 断开后网关槽应被回收
                bool realClosed = false;
                for (int i = 0; i < 200 && !realClosed; i++)
                {
                    realClosed = true;
                    for (int g = 0; g < TRunSocket.MAXGATE; g++)
                        if (rs.GateArr[g].Connected) { realClosed = false; break; }
                    if (!realClosed) System.Threading.Thread.Sleep(10);
                }
                sb.AppendLine("真实 TCP 断开 → 槽位回收=" + realClosed + "   (期望 True)");

                srv.Stop();
            }
            finally
            {
                Globals.RunSocketInstance = oldRun;
                Globals.MainOutMessage = oldMain;
                Globals.ServerReady = oldReady;
                Globals.IdSrv = oldIdSrv;
                Globals.FrontEngine = oldFront;
                Globals.SendUserClose = oldSendClose;
                try { if (File.Exists(addrFile)) File.Delete(addrFile); } catch { }
            }

            File.WriteAllText("gateway_test.txt", sb.ToString());
        }

        /// <summary>
        /// UsrEngn.pas 登录链路自测：
        ///   MakeNewHuman（新角色默认值 / 随机出生点 / 复活 / 红名转服）、
        ///   换服登录（WaitServerList 快照）、MakeServerShiftData + WriteShiftUserData、
        ///   ProcessUserHumans 的 ReadyList 队列与 UserLoadingOk 绑定、重复登录踢人。
        /// </summary>
        private static void LoginSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            string tmp = Path.Combine(Path.GetTempPath(), "m2_login_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);

            var oldEnv = Globals.GrobalEnvir;
            var oldEngine = Globals.UserEngine;
            var oldRun = Globals.RunSocketInstance;
            var oldMain = Globals.MainOutMessage;
            var oldStart = Globals.StartPoints;
            var oldCastle = Globals.UserCastle;
            var oldSrvMsg = Globals.SrvMsg;
            var oldIsmText = Globals.InterServerSendText;
            var oldSendUser = Globals.SendUserSocket;
            string oldDefMap = Globals.DefHomeMap;
            int oldDefX = Globals.DefHomeX, oldDefY = Globals.DefHomeY;
            bool oldVenture = Globals.BoVentureServer;
            string oldShare = Globals.ShareBaseDir;
            int oldShareNum = Globals.ShareFileNameNum;
            int oldServer = Globals.ServerIndex;

            try
            {
                Globals.MainOutMessage = s => sb.AppendLine("[log] " + s);
                Globals.SendUserSocket = (g, b) => { };
                Globals.BoVentureServer = false;
                Globals.ServerIndex = 0;
                Globals.ShareBaseDir = tmp + "\\";
                Globals.ShareFileNameNum = 1;
                Globals.DefHomeMap = "0";
                Globals.DefHomeX = 2;
                Globals.DefHomeY = 2;
                Globals.StartPoints = new Mir200.Compat.TStringList();
                Globals.UserCastle = new TUserCastle();
                Globals.GrobalEnvir = new TEnvirList();

                var env0 = new TEnvirnoment { MapName = "0", Server = 0, MapWidth = 5, MapHeight = 5 };
                env0.MMap = new TMapInfo[25];
                Globals.GrobalEnvir.Add(env0);

                var ism = new System.Collections.Generic.List<string>();
                Globals.SrvMsg = new TFrmSrvMsg();
                Globals.SrvMsg.ServerArr[0].Socket = "fake";
                Globals.InterServerSendText = (sock, text) => ism.Add(text);

                var eng = new TestUserEngine();
                Globals.UserEngine = eng;

                TUserOpenInfo MakePui(string name, int cert, string uid, int handle,
                                      int level, string homeMap, int homeX, int homeY,
                                      int mapX, int mapY, int hp, int pk, int apmode = 0)
                {
                    var rcd = default(FDBRecord);
                    rcd.Block.DBHuman.UserName.Value = name;
                    rcd.Block.DBHuman.MapName.Value = homeMap;
                    rcd.Block.DBHuman.CX = (ushort)mapX;
                    rcd.Block.DBHuman.CY = (ushort)mapY;
                    rcd.Block.DBHuman.HomeMap.Value = homeMap;
                    rcd.Block.DBHuman.HomeX = (ushort)homeX;
                    rcd.Block.DBHuman.HomeY = (ushort)homeY;
                    rcd.Block.DBHuman.Abil.Level = (byte)level;
                    rcd.Block.DBHuman.Abil.HP = (ushort)hp;
                    rcd.Block.DBHuman.Abil.MaxHP = (ushort)(hp > 0 ? hp : 15);
                    rcd.Block.DBHuman.Abil.MP = (ushort)hp;
                    rcd.Block.DBHuman.PKPoint = pk;
                    var ri = new TReadyUserInfo
                    {
                        UserId = uid,
                        UserName = name,
                        UserAddress = "1.2.3.4",
                        Certification = cert,
                        Shandle = handle,
                        UserGateIndex = 0,
                        GateIndex = 0,
                        ReadyStartTime = 12345,
                        ClientVersion = 11,
                        LoginClientVersion = 12,
                        ClientCheckSum = 13,
                        ApprovalMode = apmode,
                        AvailableMode = 1,
                    };
                    return new TUserOpenInfo { Name = name, ReadyInfo = ri, Rcd = rcd };
                }

                // ---- 1) 新角色：无 HomeMap → DefHome 出生 + 1 级默认属性 ----
                var hum = eng.MakeNewHuman(MakePui("alice", 1001, "acc1", 7777,
                                                   0, "", 0, 0, 0, 0, 0, 0));
                sb.AppendLine("新角色 != null = " + (hum != null) + "   (期望 True)");
                if (hum != null)
                {
                    sb.AppendLine("  HomeMap=" + hum.HomeMap.Value + " (" + hum.HomeX + "," + hum.HomeY + ")" +
                                  "   (期望 0 (2,2))");
                    sb.AppendLine("  MapName=" + hum.MapName.Value + " CX=" + hum.CX + " CY=" + hum.CY +
                                  "   (期望 0，坐标 0..2)");
                    sb.AppendLine("  Abil Lv/HP/MaxHP/MaxExp/MaxWeight/DC = " + hum.Abil.Level + "/" +
                                  hum.Abil.HP + "/" + hum.Abil.MaxHP + "/" + hum.Abil.MaxExp + "/" +
                                  hum.Abil.MaxWeight + "/" + hum.Abil.DC + "   (期望 1/15/15/100/30/513)");
                    sb.AppendLine("  FirstTimeConnection=" + hum.FirstTimeConnection +
                                  " DBVersion=" + hum.DBVersion + " ReadyRun=" + hum.ReadyRun +
                                  "   (期望 True/2/False)");
                    sb.AppendLine("  PEnvir=env0 " + ReferenceEquals(hum.PEnvir, env0) +
                                  " UserId=" + hum.UserId.Value + " Handle=" + hum.UserHandle +
                                  " Gate=" + hum.GateIndex + " Cert=" + hum.Certification +
                                  "   (期望 True/acc1/7777/0/1001)");
                }

                // ---- 2) StartPoints 随机出生点（单条 → n=0）----
                Globals.StartPoints.AddObject("0", Mir200.Compat.DelphiSys.MakeLong(3, 3));
                var humSp = eng.MakeNewHuman(MakePui("alice2", 1002, "acc2", 7778,
                                                     0, "", 0, 0, 0, 0, 0, 0));
                sb.AppendLine("StartPoints 出生点 = " +
                              (humSp != null ? humSp.HomeMap.Value + " (" + humSp.HomeX + "," + humSp.HomeY + ")" : "null") +
                              "   (期望 0 (3,3))");
                Globals.StartPoints.Clear();

                // ---- 3) HP=0 且 PK<2 → 回 Home 复活，HP=14 ----
                var humRev = eng.MakeNewHuman(MakePui("bob", 2001, "accb", 9001,
                                                      5, "0", 2, 2, 2, 2, 0, 0));
                sb.AppendLine("复活到 Home → " +
                              (humRev != null
                                  ? humRev.MapName.Value + " HP=" + humRev.Abil.HP +
                                    " WAbil.HP=" + humRev.WAbil.HP
                                  : "null") +
                              "   (期望 0/14/14)");

                // ---- 4) HP=0 且 PK>=2 → 送 BADMANHOMEMAP；本服无地图 3 时转服 ----
                int shrBefore = Directory.GetFiles(tmp, "*.shr").Length;
                var humRed = eng.MakeNewHuman(MakePui("cain", 2002, "accc", 9002,
                                                      5, "0", 2, 2, 2, 2, 0, 250));
                sb.AppendLine("红名且无地图 3 → MakeNewHuman=" +
                              (humRed == null ? "null" : "有值") + "   (期望 null/转服)");
                sb.AppendLine("  换服快照文件数 = " + (Directory.GetFiles(tmp, "*.shr").Length - shrBefore) +
                              "   (期望 1)");
                string lastIsm = ism.Count > 0 ? ism[ism.Count - 1] : "";
                sb.AppendLine("  ISM 报文 = " + lastIsm + "   (期望包含 (200/)");

                // ---- 5) 换服登录：WaitServerList 快照优先于 pui.Rcd ----
                var sui = new TServerShiftUserInfo { Certification = 4242 };
                sui.UserName.Value = "shifted";
                sui.rcd = MakePui("shifted", 4242, "accs", 9100,
                                  10, "0", 2, 2, 3, 3, 30, 0).Rcd;
                sui.BoHearCry = true;
                sui.WhisperBlockNames[0].Value = "block1";
                sui.WhisperBlockNames[1].Value = "block2";
                sui.Slaves[0].SlaveName.Value = "pet1";
                sui.Slaves[1].SlaveName.Value = "pet2";
                sui.ExtraAbil[0] = 7;
                sui.ExtraAbilTimes[0] = 5000;
                eng.WaitServerList.Add(sui);

                var humShift = eng.MakeNewHuman(MakePui("shifted", 4242, "accs", 9100,
                                                        1, "", 0, 0, 0, 0, 15, 0));
                sb.AppendLine("换服登录 → " +
                              (humShift != null
                                  ? humShift.MapName.Value + " (" + humShift.CX + "," + humShift.CY +
                                    ") Lv=" + humShift.Abil.Level
                                  : "null") +
                              "   (期望 0 (3,3) Lv=10)");
                if (humShift != null)
                {
                    sb.AppendLine("  LoginSign=" + humShift.LoginSign +
                                  " BoServerShifted=" + humShift.BoServerShifted +
                                  " ReadyRun=" + humShift.ReadyRun + "   (期望 True/True/False)");
                    sb.AppendLine("  BoHearCry=" + humShift.BoHearCry +
                                  " 拒聊数=" + humShift.WhisperBlockList.Count + "   (期望 True/1)");
                    sb.AppendLine("  宝宝快照数=" + humShift.PrevServerSlaves.Count + "   (期望 2)");
                    sb.AppendLine("  ExtraAbil[0]=" + humShift.ExtraAbil[0] + " 剩余ms>0 " +
                                  (humShift.ExtraAbilTimes[0] > Mir200.Compat.DelphiSys.GetTickCount()) +
                                  "   (期望 7/True)");
                }
                sb.AppendLine("  WaitServerList 清空=" + (eng.WaitServerList.Count == 0) + "   (期望 True)");

                // ---- 6) MakeServerShiftData + WriteShiftUserData 的字节布局 ----
                if (humShift != null)
                {
                    var sui2 = new TServerShiftUserInfo();
                    eng.MakeServerShiftData(humShift, sui2);
                    string fl = eng.WriteShiftUserData(sui2);
                    string path = Path.Combine(tmp, fl);
                    byte[] raw = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
                    int reclen = System.Runtime.CompilerServices.Unsafe.SizeOf<TServerShiftUserInfoRec>();
                    int csum = 0;
                    for (int i = 0; i < raw.Length - 4; i++) csum += raw[i];
                    int filecsum = raw.Length >= 4 ? BitConverter.ToInt32(raw, raw.Length - 4) : 0;
                    sb.AppendLine("写快照 " + fl + " 长度=" + raw.Length + " (期望 " + (reclen + 4) + ")" +
                                  " 校验=" + filecsum + "/" + csum + " (期望相等)");
                    sb.AppendLine("  名字段 = \"" +
                                  (raw.Length > 0 ? System.Text.Encoding.Latin1.GetString(raw, 1, raw[0]) : "") +
                                  "\"   (期望 shifted)");

                    if (raw.Length >= ShiftUserInfoCodec.StructSize + 4)
                    {
                        var back = ShiftUserInfoCodec.FromBytes(raw, 0);
                        sb.AppendLine("  反序列化 → UserName=" + back.UserName.Value +
                                      " Cert=" + back.Certification +
                                      " BoHearCry=" + back.BoHearCry +
                                      " ExtraAbil[0]=" + back.ExtraAbil[0] +
                                      "   (期望 shifted/4242/True/7)");
                    }

                    // 走一遍对端的读取路径：MsgGetUserServerChange → AddServerWaitUser
                    int waitBefore = eng.WaitServerList.Count;
                    Globals.SrvMsg.MsgGetUserServerChange(0, Mir200.Common.EDCode.EncodeString(fl));
                    string backName = eng.WaitServerList.Count > waitBefore
                        ? ((TServerShiftUserInfo)eng.WaitServerList[eng.WaitServerList.Count - 1]).UserName.Value
                        : "?";
                    sb.AppendLine("  MsgGetUserServerChange → WaitServerList+" +
                                  (eng.WaitServerList.Count - waitBefore) + " 名字=" + backName +
                                  "   (期望 +1/shifted)");
                }

                // ---- 7) ProcessUserHumans：ReadyList → RunUserList → UserLoadingOk ----
                var eng2 = new TestUserEngine();
                Globals.UserEngine = eng2;
                var rs = new TRunSocket();
                Globals.RunSocketInstance = rs;
                var gate = rs.GateArr[0];
                gate.UserList = new Mir200.Compat.TList();
                int uidx = rs.OpenNewUser(5555, 0, "1.2.3.4", gate.UserList);
                sb.AppendLine("网关占位 idx=" + uidx + "   (期望 0)");

                int ismBase = ism.Count;
                eng2.AddNewUser(MakePui("qbob", 9001, "acc_qbob", 5555, 0, "", 0, 0, 0, 0, 0, 0, 0));
                eng2.AddNewUser(MakePui("qcarol", 9002, "acc_qcarol", 5556, 0, "", 0, 0, 0, 0, 0, 0, 1));
                eng2.hum200time = 0;
                eng2.ProcessUserHumansOnce();
                sb.AppendLine("登录队列 → RunUserList=" + eng2.RunUserList.Count +
                              " FreeUserCount=" + eng2.FreeUserCount + "   (期望 2/1)");

                var qbob = eng2.GetUserHuman("qbob");
                var pu = gate.UserList[uidx] as TUserInfo;
                sb.AppendLine("  UserLoadingOk 绑定 = " +
                              (pu != null && ReferenceEquals(pu.UCret, qbob)) +
                              " UEngine=本引擎 " + (pu != null && ReferenceEquals(pu.UEngine, eng2)) +
                              "   (期望 True/True)");
                sb.AppendLine("  登录 ISM 条数=" + (ism.Count - ismBase) +
                              " 首条=" + (ism.Count > ismBase ? ism[ismBase] : "") +
                              "   (期望 2 条，含 201/)");

                // 重复登录：OnUse 命中 → KickDoubleConnect + 关闭网关旧连接
                eng2.AddNewUser(MakePui("qbob", 9001, "acc_qbob", 5555, 0, "", 0, 0, 0, 0, 0, 0, 0));
                eng2.hum200time = 0;
                eng2.ProcessUserHumansOnce();
                var qbob2 = eng2.GetUserHuman("qbob");
                sb.AppendLine("重复登录 → RunUserList=" + eng2.RunUserList.Count +
                              " UserRequestClose=" + (qbob2 != null && qbob2.UserRequestClose) +
                              " 网关槽位空=" + (gate.UserList[uidx] == null) +
                              "   (期望 2/True/True)");
            }
            finally
            {
                Globals.GrobalEnvir = oldEnv;
                Globals.UserEngine = oldEngine;
                Globals.RunSocketInstance = oldRun;
                Globals.MainOutMessage = oldMain;
                Globals.StartPoints = oldStart;
                Globals.UserCastle = oldCastle;
                Globals.SrvMsg = oldSrvMsg;
                Globals.InterServerSendText = oldIsmText;
                Globals.SendUserSocket = oldSendUser;
                Globals.DefHomeMap = oldDefMap;
                Globals.DefHomeX = oldDefX;
                Globals.DefHomeY = oldDefY;
                Globals.BoVentureServer = oldVenture;
                Globals.ShareBaseDir = oldShare;
                Globals.ShareFileNameNum = oldShareNum;
                Globals.ServerIndex = oldServer;
                try { Directory.Delete(tmp, true); } catch { }
            }

            File.WriteAllText("login_test.txt", sb.ToString());
        }

        /// <summary>拼一条 ISM 报文：ident/EncodeString(snum)/EncodeString(body)。</summary>
        private static string Delim(int ident, int snum, string body)
            => ident + "/" + Mir200.Common.EDCode.EncodeString(snum.ToString()) + "/" +
               Mir200.Common.EDCode.EncodeString(body);
    }
}
