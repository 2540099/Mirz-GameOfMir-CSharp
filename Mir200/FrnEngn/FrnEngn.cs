using System;
using System.Threading;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>FrnEngn.pas PTReadyUserInfo：等待前端线程读档的登录请求。</summary>
    public class TReadyUserInfo
    {
        public string UserId = "";
        public string UserName = "";
        public string UserAddress = "";
        public bool StartNew;
        public int Certification;
        public int ClientVersion;
        public int LoginClientVersion;
        public int ClientCheckSum;
        public int ApprovalMode;
        public int AvailableMode;
        public int Shandle;
        public int UserGateIndex;
        public int GateIndex;
        public uint ReadyStartTime;
        public bool Closed;
    }

    /// <summary>FrnEngn.pas PTChangeUserInfo：异步改玩家金币的请求。</summary>
    public class TChangeUserInfo
    {
        public string CommandWho = "";
        public string UserName = "";
        public int ChangeGold;
    }

    /// <summary>FrnEngn.pas PTSaveRcd：待存盘的角色记录。</summary>
    public class TSaveRcd
    {
        public string uId = "";
        public string uName = "";
        public int Certify;
        public FDBRecord Rcd;
        public int SaveFail;
        public TUserHuman Hum;
    }

    /// <summary>UsrEngn.pas PTUserOpenInfo：前端读完档后交给 UserEngine 的登录信息。</summary>
    public class TUserOpenInfo
    {
        public string Name = "";
        public TReadyUserInfo ReadyInfo;
        public FDBRecord Rcd;
    }

    /// <summary>
    /// FrnEngn.pas 62-346：TFrontEngine —— 独立线程，负责
    /// ① 把 ReadyUsers 里的登录请求读档 ② 把 SavePlayers 里的角色存盘 ③ 处理改金币请求。
    /// 原文以 TThread(Suspend 启动) 运行，这里用后台 Thread + Suspended 标志等价实现。
    /// </summary>
    public class TFrontEngine
    {
        private readonly TList ReadyUsers = new TList();
        private readonly TList SavePlayers = new TList();
        private readonly TList ChangeUsers = new TList();
        private readonly object fuLock = new object();

        private readonly Thread _thread;
        private volatile bool _terminate;
        private volatile bool _suspended = true;

        public TFrontEngine()
        {
            _thread = new Thread(ExecuteLoop) { IsBackground = true, Name = "TFrontEngine" };
            _thread.Start();
        }

        public bool Suspended => _suspended;

        public void Resume() => _suspended = false;

        /// <summary>FreeThread（338）：若挂起先解除，再置终止标志。</summary>
        public void FreeThread()
        {
            _suspended = false;
            _terminate = true;
        }

        public void UserSocketHasClosed(int gateindex, int uhandle)
        {
            lock (fuLock)
            {
                for (int i = 0; i < ReadyUsers.Count; i++)
                {
                    var pu = (TReadyUserInfo)ReadyUsers[i];
                    if (pu.GateIndex == gateindex && pu.Shandle == uhandle)
                    {
                        ReadyUsers.Delete(i);
                        break;
                    }
                }
            }
        }

        public void LoadPlayer(string uid, string chrname, string uaddr, bool startnew,
            int certify, int certmode, int availmode,
            int clversion, int loginclversion, int clientchecksum,
            int shandle, int userremotegateindex, int gateindex)
        {
            var pu = new TReadyUserInfo
            {
                UserId = uid,
                UserName = chrname,
                UserAddress = uaddr,
                StartNew = startnew,
                Certification = certify,
                ClientVersion = clversion,
                LoginClientVersion = loginclversion,
                ClientCheckSum = clientchecksum,
                ApprovalMode = certmode,
                AvailableMode = availmode,
                Shandle = shandle,
                UserGateIndex = userremotegateindex,
                GateIndex = gateindex,
                ReadyStartTime = GetTickCount(),
                Closed = false
            };
            lock (fuLock) ReadyUsers.Add(pu);
        }

        public void ChangeUserInfos(string cmdr, string chrname, int chggold)
        {
            var pc = new TChangeUserInfo { CommandWho = cmdr, UserName = chrname, ChangeGold = chggold };
            lock (fuLock) ChangeUsers.Add(pc);
        }

        public bool IsFinished()
        {
            lock (fuLock) return SavePlayers.Count == 0;
        }

        public bool HasServerHeavyLoad()
        {
            lock (fuLock) return SavePlayers.Count >= 1000;
        }

        public void AddSavePlayer(TSaveRcd psr)
        {
            lock (fuLock) SavePlayers.Add(psr);
        }

        public bool IsDoingSave(string chrname)
        {
            lock (fuLock)
            {
                for (int i = 0; i < SavePlayers.Count; i++)
                    if (((TSaveRcd)SavePlayers[i]).uName == chrname) return true;
            }
            return false;
        }

        /// <summary>OpenUserCharactor（185）。</summary>
        private bool OpenUserCharactor(TReadyUserInfo pu)
        {
            FDBRecord rcd = default;
            if (!RunDB.LoadHumanCharacter(pu.UserId, pu.UserName, pu.UserAddress, pu.Certification, ref rcd))
            {
                // 读档失败：通知网关断开这个连接
                Globals.RunSocketInstance?.SendForcedClose(pu.GateIndex, pu.Shandle);
                return false;
            }
            var pui = new TUserOpenInfo { Name = pu.UserName, ReadyInfo = pu, Rcd = rcd };
            Globals.UserEngine.AddNewUser(pui);
            return true;
        }

        /// <summary>OpenChangeSaveUserInfo（204）：离线改金币。</summary>
        private bool OpenChangeSaveUserInfo(TChangeUserInfo pc)
        {
            FDBRecord rcd = default;
            if (RunDB.LoadHumanCharacter("1", pc.UserName, "1", 1, ref rcd))
            {
                int newgold = rcd.Block.DBHuman.Gold + pc.ChangeGold;
                if (newgold > 0 && newgold < TCreature.MAXGOLD)
                {
                    rcd.Block.DBHuman.Gold = newgold;
                    if (RunDB.SaveHumanCharacter("1", pc.UserName, 1, rcd))
                    {
                        Globals.UserEngine.ChangeAndSaveOk(pc);
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>ProcessReadyPlayers（221）：存盘 → 读档 → 改金币。</summary>
        public void ProcessReadyPlayers()
        {
            TList savelist = null, loadlist = null, chglist = null;
            lock (fuLock)
            {
                if (SavePlayers.Count > 0)
                {
                    savelist = new TList();
                    for (int i = 0; i < SavePlayers.Count; i++) savelist.Add(SavePlayers[i]);
                }
                if (ReadyUsers.Count > 0)
                {
                    loadlist = new TList();
                    for (int i = 0; i < ReadyUsers.Count; i++) loadlist.Add(ReadyUsers[i]);
                    ReadyUsers.Clear();
                }
                if (ChangeUsers.Count > 0)
                {
                    chglist = new TList();
                    for (int i = 0; i < ChangeUsers.Count; i++) chglist.Add(ChangeUsers[i]);
                    ChangeUsers.Clear();
                }
            }

            if (savelist != null)
            {
                for (int i = 0; i < savelist.Count; i++)
                {
                    var p = (TSaveRcd)savelist[i];
                    if (RunDB.SaveHumanCharacter(p.uId, p.uName, p.Certify, p.Rcd) || p.SaveFail > 50)
                    {
                        if (p.Hum != null) p.Hum.BoSaveOk = true;
                        lock (fuLock)
                        {
                            for (int k = 0; k < SavePlayers.Count; k++)
                            {
                                if (ReferenceEquals(SavePlayers[k], p))
                                {
                                    SavePlayers.Delete(k);
                                    break;
                                }
                            }
                        }
                    }
                    else
                        p.SaveFail++;
                }
            }

            if (loadlist != null)
            {
                for (int i = 0; i < loadlist.Count; i++)
                {
                    var pu = (TReadyUserInfo)loadlist[i];
                    if (!OpenUserCharactor(pu))
                        Globals.RunSocketInstance?.CloseUser(pu.GateIndex, pu.Shandle);
                }
            }

            if (chglist != null)
            {
                for (int i = 0; i < chglist.Count; i++)
                    OpenChangeSaveUserInfo((TChangeUserInfo)chglist[i]);
            }
        }

        /// <summary>ProcessEtc（306）：按小时切换昼夜（0 早/1 午/2 晚/3 夜）。</summary>
        public void ProcessEtc()
        {
            DecodeTime(Time, out ushort ahour, out _, out _, out _);
            switch (ahour)
            {
                case 23:
                case 11:
                    Globals.MirDayTime = 2;
                    break;
                case 4:
                case 15:
                    Globals.MirDayTime = 0;
                    break;
                case 0:
                case 1:
                case 2:
                case 3:
                case 12:
                case 13:
                case 14:
                    Globals.MirDayTime = 3;
                    break;
                default:
                    Globals.MirDayTime = 1;
                    break;
            }
        }

        /// <summary>Execute（323）：挂起 → 1ms 循环；每轮捕异常后继续。</summary>
        private void ExecuteLoop()
        {
            while (!_terminate)
            {
                if (_suspended)
                {
                    Thread.Sleep(1);
                    continue;
                }
                try
                {
                    ProcessReadyPlayers();
                    ProcessEtc();
                }
                catch
                {
                    TServerMain.MainOutMessage("[FrnEngn] raise exception..");
                }
                Thread.Sleep(1);
            }
        }
    }
}
