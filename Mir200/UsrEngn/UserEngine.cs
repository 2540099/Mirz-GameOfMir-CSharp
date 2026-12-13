using System;
using System.Collections.Generic;
using System.IO;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// UsrEngn.pas 的 TUserEngine —— 本轮移植「怪物工厂 + Monster.DB 内存表」部分：
    /// MonDefList / GetMonRace / ApplyMonsterAbility / MonGetRandomItems /
    /// AddCreature / AddCreatureSysop。
    ///
    /// 数据库读取见 Forms/TFrmDB.Database.cs（LoadMonsters）与 svMain/ServerStartup.cs；
    /// 自测里也可直接向 MonDefList 填表。
    /// </summary>
    public partial class TUserEngine
    {
        /// <summary>Monster.DB 的内存表（TList of TMonsterInfo）。</summary>
        public TList MonDefList = new TList();

        /// <summary>AdminList（AdminList.txt：用户名 → UD_* 权限等级）。</summary>
        public TStringList AdminList = new TStringList();

        /// <summary>MissionList（Mission.pas 的 TMission 列表）。</summary>
        public TList MissionList = new TList();

        // ---- 主循环计时器（UsrEngn.pas 的私有字段）----
        public uint timer10min;
        public uint timer10sec;
        public uint opendoorcheck;
        public uint missiontime;
        /// <summary>UniqueItemEvent 的触发间隔（毫秒）。</summary>
        public int UniqueItemEventInterval = 30 * 60 * 1000;
        public bool BoUniqueItemEvent;
        public uint eventitemtime;
        public uint onezentime;
        public uint runonetime;
        public int curusrcount;
        public int maxusrtime;

        // ---- NPC / 商人（ObjNpc 已移植，这里维护按 ObjectId 的全局表）----
        public TList MerchantList = new TList();
        public TList NpcList = new TList();
        /// <summary>UsrEngn.pas 72：当前可接纳的新玩家名额（登录/下线时 Inc/Dec）。</summary>
        public int FreeUserCount;

        /// <summary>UsrEngn.pas：ReadyList（前端已读档、等待建号的登录请求）。</summary>
        public TStringList ReadyList = new TStringList();
        /// <summary>UsrEngn.pas：SaveChangeOkList（离线改金币成功的回调）。</summary>
        public TList SaveChangeOkList = new TList();
        /// <summary>UsrEngn.pas：ClosePlayers（待关闭的玩家）。</summary>
        public TList ClosePlayers = new TList();
        private readonly object usLock = new object();

        // ------------------------------------------------------------------
        // AddNewUser（UsrEngn.pas 1224）
        // ------------------------------------------------------------------
        public void AddNewUser(TUserOpenInfo ui)
        {
            lock (usLock) ReadyList.AddObject(ui.Name, ui);
        }

        // ------------------------------------------------------------------
        // ChangeAndSaveOk（UsrEngn.pas 1254）
        // ------------------------------------------------------------------
        public void ChangeAndSaveOk(TChangeUserInfo pc)
        {
            lock (usLock) SaveChangeOkList.Add(pc);
        }

        // ------------------------------------------------------------------
        // SavePlayer（UsrEngn.pas 1240）：组一条存档记录交给前端线程。
        // ------------------------------------------------------------------
        public void SavePlayer(TUserHuman hum)
        {
            var p = new TSaveRcd
            {
                uId = hum.UserId.Value,
                uName = hum.UserName.Value,
                Certify = hum.Certification,
                Hum = hum
            };
            RunDB.FDBMakeHumRcd(hum, ref p.Rcd);
            Globals.FrontEngine?.AddSavePlayer(p);
        }

        // ------------------------------------------------------------------
        // ClosePlayer（UsrEngn.pas 1237）：登记待关闭玩家。
        // ------------------------------------------------------------------
        public void ClosePlayer(TUserHuman hum)
        {
            hum.GhostTime = GetTickCount();
            lock (usLock) ClosePlayers.Add(hum);
        }

        public TCreature GetMerchant(int id)
        {
            for (int i = 0; i < MerchantList.Count; i++)
            {
                var c = MerchantList[i] as TCreature;
                if (c != null && c.ObjectId == id) return c;
            }
            return null;
        }

        // ------------------------------------------------------------------
        // GetMyDegree（UsrEngn.pas 1268）：AdminList 里按用户名查 UD_* 等级
        // ------------------------------------------------------------------
        /// <summary>
        /// function TUserEngine.GetMyDegree：查不到返回 UD_USER(0)；
        /// AdminList.Objects[i] 存放整数等级。
        /// </summary>
        public int GetMyDegree(string uname)
        {
            int Result = UD_USER;
            for (int i = 0; i < AdminList.Count; i++)
            {
                if (DelphiString.CompareText(AdminList[i], uname) == 0)
                {
                    if (AdminList.Objects[i] is int n) Result = n;
                    else Result = Str_ToInt(AdminList.Objects[i]?.ToString() ?? "0", UD_USER);
                    break;
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // RandomUpgradeItem / RandomSetUnknownItem（UsrEngn.pas 590-636）
        // ------------------------------------------------------------------
        /// <summary>按 StdMode 调用 ItemMan 的随机加属性。</summary>
        public void RandomUpgradeItem(TUserItemRef pu)
        {
            var pstd = GetStdItem(pu.Value.Index);
            if (pstd == null) return;

            switch (pstd.Value.StdMode)
            {
                case 5:
                case 6:  Globals.ItemMan.UpgradeRandomWeapon(ref pu.Value); break;
                case 10:
                case 11: Globals.ItemMan.UpgradeRandomDress(ref pu.Value); break;
                case 19: Globals.ItemMan.UpgradeRandomNecklace19(ref pu.Value); break;
                case 20:
                case 21:
                case 24: Globals.ItemMan.UpgradeRandomNecklace(ref pu.Value); break;
                case 26: Globals.ItemMan.UpgradeRandomBarcelet(ref pu.Value); break;
                case 22: Globals.ItemMan.UpgradeRandomRings(ref pu.Value); break;
                case 23: Globals.ItemMan.UpgradeRandomRings23(ref pu.Value); break;
                case 15: Globals.ItemMan.UpgradeRandomHelmet(ref pu.Value); break;
            }
        }

        /// <summary>按 StdMode 调用 ItemMan 的未鉴定属性设置。</summary>
        public void RandomSetUnknownItem(TUserItemRef pu)
        {
            var pstd = GetStdItem(pu.Value.Index);
            if (pstd == null) return;

            switch (pstd.Value.StdMode)
            {
                case 15: Globals.ItemMan.RandomSetUnknownHelmet(ref pu.Value); break;
                case 22:
                case 23: Globals.ItemMan.RandomSetUnknownRing(ref pu.Value); break;
                case 24:
                case 26: Globals.ItemMan.RandomSetUnknownBracelet(ref pu.Value); break;
            }
        }

        public TCreature GetNpc(int id)
        {
            for (int i = 0; i < NpcList.Count; i++)
            {
                var c = NpcList[i] as TCreature;
                if (c != null && c.ObjectId == id) return c;
            }
            return null;
        }

        /// <summary>
        /// GetMerchantXY（UsrEngn.pas 435）：收集 env 内 |dx|&lt;=wide 且 |dy|&lt;=wide 的商人。
        /// 返回收集后的列表数量。
        /// </summary>
        public int GetMerchantXY(TEnvirnoment envir, int x, int y, int wide, TList npclist)
        {
            for (int i = 0; i < MerchantList.Count; i++)
            {
                var c = MerchantList[i] as TCreature;
                if (c == null) continue;
                if (ReferenceEquals(c.PEnvir, envir) &&
                    Math.Abs(c.CX - x) <= wide && Math.Abs(c.CY - y) <= wide)
                    npclist.Add(MerchantList[i]);
            }
            return npclist.Count;
        }

        /// <summary>GetNpcXY：与 GetMerchantXY 相同，数据源换成 NpcList。</summary>
        public int GetNpcXY(TEnvirnoment envir, int x, int y, int wide, TList npclist)
        {
            for (int i = 0; i < NpcList.Count; i++)
            {
                var c = NpcList[i] as TCreature;
                if (c == null) continue;
                if (ReferenceEquals(c.PEnvir, envir) &&
                    Math.Abs(c.CX - x) <= wide && Math.Abs(c.CY - y) <= wide)
                    npclist.Add(NpcList[i]);
            }
            return npclist.Count;
        }

        // ---- 在线角色（ProcessUserHumans 用）----
        /// <summary>RunUserList.Objects[i] = TUserHuman。</summary>
        public TStringList RunUserList;
        /// <summary>UsrEngn.pas：OtherUserNameList（在其他服务器的本服玩家名）。GetUserCount 用。</summary>
        public TStringList OtherUserNameList = new TStringList();
        public int HumCur;
        /// <summary>UsrEngn.pas：登录队列的 200ms 节流计时。</summary>
        public uint hum200time;
        public int HumLimitTime = 30;   // svMain.pas 423：init 30，读 ini 后覆盖
        public int HumRotCount;
        public int humrotatecount;
        public uint humrotatetime;
        public int curhumtime;
        public int maxhumtime;
        public int curhumrotatetime;
        public int maxhumrotatetime;

        // ---- 刷怪 / 怪物处理（ProcessMonsters 用）----
        public TList MonList;
        public int GenCur;
        public int MonCur;
        public int MonSubCur;
        public int MonCurCount;
        public int MonCurRunCount;
        public int MonCount;
        public int MonRunCount;
        public int curmontime;
        public int maxmontime;

        // ---- 商人 / NPC 处理游标（ProcessMerchants / ProcessNpcs 用，UsrEngn.pas 2368/2407）----
        public int MerCur;
        public int NpcCur;

        // UsrEngn.pas 684 的 '金幣'（cp950 原字节 AA F7 B9 F4）
        private static readonly string ITEM_GOLD = Globals.Zh("金币");

        public TUserEngine()
        {
            MonDefList = new TList();
            MonList = new TList();
            RunUserList = new TStringList();
        }

        // ==================================================================
        // ExecuteRun（UsrEngn.pas 2521）：服务端每 tick 的总驱动
        // ==================================================================
        public void ExecuteRun()
        {
            runonetime = GetTickCount();
            try
            {
                ProcessUserHumans();
                ProcessMonsters();
                ProcessMerchants();
                ProcessNpcs();

                if (GetTickCount() - missiontime > 1000)
                {
                    missiontime = GetTickCount();
                    ProcessMissions();
                    CheckServerWaitTimeOut();
                    CheckHolySeizeValid();
                }

                if (GetTickCount() - opendoorcheck > 500)
                {
                    opendoorcheck = GetTickCount();
                    CheckOpenDoors();
                }

                if (GetTickCount() - timer10min > 10 * 60 * 1000)
                {
                    timer10min = GetTickCount();
                    Globals.RefreshNoticeList();
                    Globals.MainOutMessage?.Invoke("User = " + Globals.GetRealUserCount());
                    Globals.SaveAllCastles();
                }

                if (GetTickCount() - timer10sec > 10 * 1000)
                {
                    timer10sec = GetTickCount();
                    Globals.SendUserCount(Globals.GetRealUserCount());
                    Globals.CheckGuildWarTimeOut();
                    Globals.RunUserCastle();

                    // 禁言到期清理
                    for (int i = Globals.ShutUpList.Count - 1; i >= 0; i--)
                    {
                        if ((int)Globals.GetCurrentTime() > (int)Globals.ShutUpList.Objects[i])
                            Globals.ShutUpList.Delete(i);
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("[UsrEngn] Raise Exception..");
            }

            curusrcount = (int)(GetTickCount() - runonetime);
            if (maxusrtime < curusrcount) maxusrtime = curusrcount;
        }

        // ---- 各实体处理（ProcessUserHumans / ProcessMonsters / ProcessMerchants / ProcessNpcs）----
        // 均已按 UsrEngn.pas 对应过程实现；列表为空时自然是空转。
        // GetRealUserCount（UsrEngn.pas 1315）
        // ------------------------------------------------------------------
        public int GetRealUserCount()
        {
            return RunUserList.Count;
        }

        // ------------------------------------------------------------------
        // GetUserCount（UsrEngn.pas 1309）
        // ------------------------------------------------------------------
        public int GetUserCount()
        {
            return RunUserList.Count + OtherUserNameList.Count;
        }

        // ------------------------------------------------------------------
        // GetMapMons（UsrEngn.pas 1165）：按地图统计存活怪物，list 非空时同时收集。
        // 【事实】只统计 not BoGhost and not Death and PEnvir = penvir 的怪物。
        // ------------------------------------------------------------------
        public int GetMapMons(TEnvirnoment penvir, TList list)
        {
            if (penvir == null) return 0;
            int count = 0;
            for (int i = 0; i < MonList.Count; i++)
            {
                var pz = MonList[i] as TZenInfo;
                if (pz == null) continue;
                for (int k = 0; k < pz.Mons.Count; k++)
                {
                    var cret = (TCreature)pz.Mons[k];
                    if (!cret.BoGhost && !cret.Death && cret.PEnvir == penvir)
                    {
                        list?.Add(cret);
                        count++;
                    }
                }
            }
            return count;
        }

        // ------------------------------------------------------------------
        // Initialize（UsrEngn.pas 2502）：商人/NPC 就位，刷怪点补齐 MonRace。
        // ------------------------------------------------------------------
        public void Initialize()
        {
            // LoadRefillCretInfos（原文档位实现）
            InitializeMerchants();
            InitializeNpcs();

            for (int i = 0; i < MonList.Count; i++)
            {
                var pz = MonList[i] as TZenInfo;
                if (pz != null)
                    pz.MonRace = GetMonRace(pz.MonName.Value);
            }
        }

        private void InitializeMerchants()
        {
            for (int i = MerchantList.Count - 1; i >= 0; i--)
            {
                var m = MerchantList[i] as TMerchant;
                if (m == null) continue;
                m.PEnvir = Globals.GrobalEnvir.GetEnvir(m.MapName.Value);
                if (m.PEnvir != null)
                {
                    m.Initialize();
                    if (m.ErrorOnInit)
                    {
                        Globals.MainOutMessage("Merchant Initalize fail... " + m.UserName.Value);
                        MerchantList.Delete(i);
                    }
                    else
                    {
                        m.LoadMerchantInfos();
                        m.LoadMarketSavedGoods();
                        // 原文靠 TMerchant.Run 每 5 分钟 RefillGoods 上货；本机 Envir\Market_Saved 里没有任何
                        // .sav（全新服务端），若等到第一次定时补货，玩家开局这 5 分钟进店会看到空列表。
                        // 这里在装载完成后立刻补一次，与「第一次定时补货」等价。
                        m.RefillGoods();
                        if (m.ProductList.Count > 0 && m.GoodsList.Count == 0)
                            Globals.MainOutMessage("Merchant has products but no goods: " + m.UserName.Value +
                                                   " (" + m.MarketName + "-" + m.MapName.Value + ")");
                    }
                }
                else
                {
                    Globals.MainOutMessage("Merchant Initalize fail... (m.PEnvir=nil) " + m.UserName.Value);
                    MerchantList.Delete(i);
                }
            }
        }

        private void InitializeNpcs()
        {
            for (int i = NpcList.Count - 1; i >= 0; i--)
            {
                var npc = NpcList[i] as TNormNpc;
                if (npc == null) continue;
                npc.PEnvir = Globals.GrobalEnvir.GetEnvir(npc.MapName.Value);
                if (npc.PEnvir != null)
                {
                    npc.Initialize();
                    if (npc.ErrorOnInit && !npc.BoInvisible)
                    {
                        Globals.MainOutMessage("Npc Initalize fail... " + npc.UserName.Value);
                        NpcList.Delete(i);
                    }
                    else
                    {
                        npc.LoadNpcInfos();
                    }
                }
                else
                {
                    Globals.MainOutMessage("Npc Initalize fail... (npc.PEnvir=nil) " + npc.UserName.Value);
                    NpcList.Delete(i);
                }
            }
        }

        // ------------------------------------------------------------------
        // 区服间消息（UsrEngn.pas SendInterServerMsg / SendInterMsg）
        // ------------------------------------------------------------------

        /// <summary>换服快照的等待表（CheckServerWaitTimeOut 用）。</summary>
        public TList WaitServerList = new TList();

        public bool AddServerWaitUser(TServerShiftUserInfo psui)
        {
            psui.waittime = GetTickCount();
            WaitServerList.Add(psui);
            return true;
        }

        public void CheckServerWaitTimeOut()
        {
            for (int i = WaitServerList.Count - 1; i >= 0; i--)
            {
                var psui = (TServerShiftUserInfo)WaitServerList[i];
                if (GetTickCount() - psui.waittime > 30 * 1000)
                    WaitServerList.Delete(i);
            }
        }

        public void SendInterServerMsg(string msgstr)
        {
            if (Globals.ServerIndex == 0)
                Globals.SrvMsg?.SendServerSocket(msgstr);
            else
                Globals.MsgClientSend?.Invoke(msgstr);
        }

        public void SendInterMsg(int ident, int svidx, string msgstr)
        {
            SendInterServerMsg(DelphiString.IntToStr(ident) + "/" +
                               EDCode.EncodeString(DelphiString.IntToStr(svidx)) + "/" +
                               EDCode.EncodeString(msgstr));
        }

        /// <summary>AccountExpired（UsrEngn.pas）：按账号标记到期。</summary>
        public void AccountExpired(string uid)
        {
            for (int i = 0; i < RunUserList.Count; i++)
            {
                var hum = RunUserList.Objects[i] as TUserHuman;
                if (hum != null && DelphiString.CompareText(hum.UserId.Value, uid) == 0)
                {
                    hum.BoAccountExpired = true;
                    break;
                }
            }
        }

        /// <summary>GetISMChangeServerReceive（UsrEngn）：换服对端确认。</summary>
        public void GetISMChangeServerReceive(string flname)
        {
            for (int i = 0; i < ClosePlayers.Count; i++)
            {
                var hum = ClosePlayers[i] as TUserHuman;
                if (hum != null && hum.TempStr == flname)
                {
                    hum.BoChangeServerOK = true;
                    break;
                }
            }
        }

        /// <summary>OtherServerUserLogon：其他服登录的本服玩家名（带 :apmode）。</summary>
        public void OtherServerUserLogon(int snum, string uname)
        {
            string apmode = GetValidStr3(uname, out string name, new[] { ':' });
            for (int i = OtherUserNameList.Count - 1; i >= 0; i--)
                if (DelphiString.CompareText(OtherUserNameList[i], name) == 0)
                    OtherUserNameList.Delete(i);
            OtherUserNameList.AddObject(name, snum);
            if (Str_ToInt(apmode, 0) == 1) FreeUserCount++;
        }

        public void OtherServerUserLogout(int snum, string uname)
        {
            string apmode = GetValidStr3(uname, out string name, new[] { ':' });
            for (int i = 0; i < OtherUserNameList.Count; i++)
            {
                if (DelphiString.CompareText(OtherUserNameList[i], name) == 0 &&
                    OtherUserNameList.Objects[i] is int v && v == snum)
                {
                    OtherUserNameList.Delete(i);
                    break;
                }
            }
            if (Str_ToInt(apmode, 0) == 1) FreeUserCount--;
        }

        /// <summary>GuildMemberReLogin：行会重载后让在线成员重新绑定职称。</summary>
        public void GuildMemberReLogin(TGuild guild)
        {
            for (int i = 0; i < RunUserList.Count; i++)
            {
                var hum = RunUserList.Objects[i] as TUserHuman;
                if (hum != null && ReferenceEquals(hum.MyGuild, guild))
                    guild.MemberLogin(hum, out _);
            }
        }

        // ------------------------------------------------------------------
        // SysMsgAll（UsrEngn.pas 1383）：给所有在线（非 BoGhost）玩家发系统提示，mode=0。
        // ------------------------------------------------------------------
        public void SysMsgAll(string saying)
        {
            for (int i = 0; i < RunUserList.Count; i++)
            {
                var hum = RunUserList.Objects[i] as TUserHuman;
                if (hum != null && !hum.BoGhost) hum.SysMsg(saying, 0);
            }
        }

        // ------------------------------------------------------------------
        // CryCry（UsrEngn.pas 1370）：范围内听到喊话的玩家广播
        // ------------------------------------------------------------------
        /// <summary>
        /// procedure TUserEngine.CryCry：同地图、BoHearCry、且 |dx| &lt; wide 且 |dy| &lt; wide 的玩家
        /// 收到 `SendMsg(nil, msgtype, 0, clBlack, clYellow, 0, saying)`。
        /// </summary>
        public void CryCry(ushort msgtype, TEnvirnoment env, int x, int y, int wide, string saying)
        {
            for (int i = 0; i < RunUserList.Count; i++)
            {
                var hum = RunUserList.Objects[i] as TUserHuman;
                if (hum == null) continue;
                if (hum.BoGhost) continue;
                if (!ReferenceEquals(hum.PEnvir, env)) continue;
                if (!hum.BoHearCry) continue;
                if (Math.Abs(hum.CX - x) < wide && Math.Abs(hum.CY - y) < wide)
                    hum.SendMsg(null, msgtype, 0, clBlack, clYellow, 0, saying);
            }
        }

        // ------------------------------------------------------------------
        // FindOtherServerUser（UsrEngn.pas 1296）：在跨服玩家表里查服务器号
        // ------------------------------------------------------------------
        public bool FindOtherServerUser(string who, out int svindex)
        {
            svindex = 0;
            for (int i = 0; i < OtherUserNameList.Count; i++)
            {
                if (DelphiString.CompareText(OtherUserNameList[i], who) == 0)
                {
                    if (OtherUserNameList.Objects[i] is int n) svindex = n;
                    else svindex = Str_ToInt(OtherUserNameList.Objects[i]?.ToString() ?? "0", 0);
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // GetAreaUsers（UsrEngn.pas 1337）：区域内在线玩家，list 非空时收集。
        // 【事实】范围判定是 Abs(CX-x) < wide 且 Abs(CY-y) < wide（严格小于）。
        // ------------------------------------------------------------------
        public int GetAreaUsers(TEnvirnoment env, int x, int y, int wide, TList ulist)
        {
            int n = 0;
            for (int i = 0; i < RunUserList.Count; i++)
            {
                var hum = RunUserList.Objects[i] as TUserHuman;
                if (hum == null) continue;
                if (!hum.BoGhost && hum.PEnvir == env)
                {
                    if (Math.Abs(hum.CX - x) < wide && Math.Abs(hum.CY - y) < wide)
                    {
                        ulist?.Add(hum);
                        n++;
                    }
                }
            }
            return n;
        }

        // ------------------------------------------------------------------
        // GetHumCount（UsrEngn.pas 1354）：按地图名统计在线人数。
        // 【原文】CompareText(hum.PEnvir.MapName, mapname) —— 地图名为空时 PEnvir 为 nil 会崩，
        //        这里保持一致：hum.PEnvir.MapName 为 null 时跳过。
        // ------------------------------------------------------------------
        public int GetHumCount(string mapname)
        {
            int n = 0;
            for (int i = 0; i < RunUserList.Count; i++)
            {
                var hum = RunUserList.Objects[i] as TUserHuman;
                if (hum == null) continue;
                if (!hum.BoGhost && hum.PEnvir != null &&
                    DelphiString.CompareText(hum.PEnvir.MapName, mapname) == 0)
                    n++;
            }
            return n;
        }

        // ==================================================================
        // 换服快照（UsrEngn.pas 1473-1695）
        // ==================================================================

        /// <summary>
        /// GetServerShiftInfo（1473）：在本服的 WaitServerList 里按
        /// (UserName, Certification) 找对端送来的换服快照。
        /// 【事实】CompareText 不区分大小写；只返回第一个匹配项。
        /// </summary>
        public TServerShiftUserInfo GetServerShiftInfo(string uname, int certify)
        {
            for (int i = 0; i < WaitServerList.Count; i++)
            {
                var psui = (TServerShiftUserInfo)WaitServerList[i];
                if (DelphiString.CompareText(psui.UserName.Value, uname) == 0 &&
                    psui.Certification == certify)
                    return psui;
            }
            return null;
        }

        /// <summary>
        /// MakeServerShiftData（1487）：把角色当前状态打包成换服快照。
        /// 【事实】只带 9 个行会成员、10 个拒聊名单、5 个宝宝；
        ///         宝宝的 RemainRoyalty 存的是「剩余秒数」，ExtraAbilTimes 存「剩余毫秒」。
        /// </summary>
        public void MakeServerShiftData(TUserHuman hum, TServerShiftUserInfo sui)
        {
            // Delphi: FillChar(sui, sizeof, #0)
            sui.UserName = default;
            sui.rcd = default;
            sui.Certification = 0;
            sui.GroupOwner = default;
            sui.GroupMembers = new ShortString14[9];
            sui.BoHearCry = sui.BoHearWhisper = sui.BoHearGuildMsg = false;
            sui.BoSysopMode = sui.BoSuperviserMode = false;
            sui.WhisperBlockNames = new ShortString14[10];
            sui.Slaves = new TSlaveInfo[5];
            sui.waittime = 0;
            sui.ExtraAbil = new byte[6];
            sui.ExtraAbilTimes = new uint[6];

            sui.UserName.Value = hum.UserName.Value;
            RunDB.FDBMakeHumRcd(hum, ref sui.rcd);
            sui.Certification = hum.Certification;

            if (hum.GroupOwner != null)
            {
                sui.GroupOwner.Value = hum.GroupOwner.UserName.Value;
                for (int i = 0; i < hum.GroupOwner.GroupMembers.Count; i++)
                {
                    // 【事实】原文没有上限判断，超过 8 个会越界；这里按容量截断。
                    if (i > 8) break;
                    sui.GroupMembers[i].Value = hum.GroupOwner.GroupMembers[i];
                }
            }

            sui.BoHearCry = hum.BoHearCry;
            sui.BoHearWhisper = hum.BoHearWhisper;
            sui.BoHearGuildMsg = hum.BoHearGuildMsg;
            sui.BoSysopMode = hum.BoSysopMode;
            sui.BoSuperviserMode = hum.BoSuperviserMode;

            for (int i = 0; i < hum.WhisperBlockList.Count; i++)
            {
                if (i > 9) break;
                sui.WhisperBlockNames[i].Value = hum.WhisperBlockList[i];
            }

            for (int i = 0; i < hum.SlaveList.Count; i++)
            {
                if (i > 4) break;
                var cret = (TCreature)hum.SlaveList[i];
                sui.Slaves[i].SlaveName.Value = cret.UserName.Value;
                sui.Slaves[i].SlaveExp = cret.SlaveExp;
                sui.Slaves[i].SlaveExpLevel = cret.SlaveExpLevel;
                sui.Slaves[i].SlaveMakeLevel = cret.SlaveMakeLevel;
                // Delphi: (cret.MasterRoyaltyTime - GetTickCount) div 1000（longword 无符号）
                sui.Slaves[i].RemainRoyalty =
                    (int)((cret.MasterRoyaltyTime - GetTickCount()) / 1000u);
                sui.Slaves[i].HP = cret.WAbil.HP;
                sui.Slaves[i].MP = cret.WAbil.MP;
            }

            for (int i = 0; i < 6; i++)
            {
                sui.ExtraAbil[i] = hum.ExtraAbil[i];
                if (hum.ExtraAbilTimes[i] > GetTickCount())
                    sui.ExtraAbilTimes[i] = hum.ExtraAbilTimes[i] - GetTickCount();
                else
                    sui.ExtraAbilTimes[i] = 0;
            }
        }

        /// <summary>
        /// LoadServerShiftData（1528）：把对端快照里的「非存档字段」灌回角色。
        /// 【事实】拒聊名单只恢复**第一个**非空项（原文 break）；
        ///         宝宝没有 break，5 个中所有非空的都会进 PrevServerSlaves。
        /// </summary>
        public void LoadServerShiftData(TServerShiftUserInfo psui, TUserHuman hum)
        {
            if (psui.GroupOwner.Value != "")
            {
                // 原文此处为空（组队信息不随换服恢复）
            }

            hum.BoHearCry = psui.BoHearCry;
            hum.BoHearWhisper = psui.BoHearWhisper;
            hum.BoHearGuildMsg = psui.BoHearGuildMsg;
            hum.BoSysopMode = psui.BoSysopMode;
            hum.BoSuperviserMode = psui.BoSuperviserMode;

            for (int i = 0; i <= 9; i++)
            {
                if (psui.WhisperBlockNames[i].Value != "")
                {
                    hum.WhisperBlockList.Add(psui.WhisperBlockNames[i].Value);
                    break;
                }
            }

            for (int i = 0; i <= 4; i++)
            {
                if (psui.Slaves[i].SlaveName.Value != "")
                    hum.PrevServerSlaves.Add(psui.Slaves[i]);
            }

            for (int i = 0; i <= 5; i++)
            {
                hum.ExtraAbil[i] = psui.ExtraAbil[i];
                if (psui.ExtraAbilTimes[i] > 0)
                    hum.ExtraAbilTimes[i] = psui.ExtraAbilTimes[i] + GetTickCount();
                else
                    hum.ExtraAbilTimes[i] = 0;
            }
        }

        /// <summary>ClearServerShiftData（1564）：从 WaitServerList 里按引用移除快照。</summary>
        public void ClearServerShiftData(TServerShiftUserInfo psui)
        {
            for (int i = 0; i < WaitServerList.Count; i++)
            {
                if (ReferenceEquals(WaitServerList[i], psui))
                {
                    WaitServerList.Delete(i);
                    break;
                }
            }
        }

        /// <summary>
        /// WriteShiftUserData（1577）：写 `$_&lt;本服&gt;_$_&lt;序号&gt;.shr`，
        /// 内容 = 记录原始字节 + 4 字节校验（各字节无符号累加）。
        /// </summary>
        public string WriteShiftUserData(TServerShiftUserInfo psui)
        {
            string result = "";
            string flname = "$_" + DelphiString.IntToStr(Globals.ServerIndex) +
                            "_$_" + DelphiString.IntToStr(Globals.ShareFileNameNum) + ".shr";
            Globals.ShareFileNameNum++;
            try
            {
                byte[] data = ShiftUserInfoCodec.ToBytes(psui);
                int checksum = 0;
                for (int i = 0; i < data.Length; i++) checksum += data[i];

                using (var fs = File.Create(Compat.Ansi.RealPath(Globals.ShareBaseDir + flname)))
                {
                    fs.Write(data, 0, data.Length);
                    byte[] c = BitConverter.GetBytes(checksum);
                    fs.Write(c, 0, c.Length);
                }
                result = flname;
            }
            catch
            {
                Globals.MainOutMessage("[Exception] WriteShiftUserData..");
            }
            return result;
        }

        /// <summary>
        /// UserServerChange（1622）：写快照并通知对端服务器。
        /// 【事实】写文件失败（flname=''）时返回 FALSE；成功才置 hum.TempStr。
        /// </summary>
        public bool UserServerChange(TUserHuman hum, int svindex)
        {
            var sui = new TServerShiftUserInfo();
            MakeServerShiftData(hum, sui);
            string flname = WriteShiftUserData(sui);
            if (flname != "")
            {
                hum.TempStr = flname;
                SendInterServerMsg(DelphiString.IntToStr(ISM_USERSERVERCHANGE) + "/" +
                                   EDCode.EncodeString(DelphiString.IntToStr(svindex)) + "/" +
                                   EDCode.EncodeString(flname));
                return true;
            }
            return false;
        }

        /// <summary>DoUserChangeServer（1657）：给客户端发 SM_RECONNECT 指向目标服。</summary>
        public bool DoUserChangeServer(TUserHuman hum, int svindex)
        {
            if (TServerMain.GetMultiServerAddrPort((byte)svindex, out string naddr, out int nport))
            {
                hum.SendDefMessage(SM_RECONNECT, 0, 0, 0, 0,
                                   naddr + "/" + DelphiString.IntToStr(nport));
                return true;
            }
            return false;
        }

        // ==================================================================
        // 登录（UsrEngn.pas 1738-2003）
        // ==================================================================

        /// <summary>
        /// GetRandomDefStart（2464）：从 StartPoints 前两项随机取出生点；
        /// 没有配置则退回 DefHomeMap/DefHomeX/DefHomeY。
        /// 【事实】StartPoints.Objects[n] 存 MakeLong(x, y)，低字 X、高字 Y。
        /// </summary>
        public void GetRandomDefStart(out string map, out int sx, out int sy)
        {
            if (Globals.StartPoints.Count > 0)
            {
                int n = Globals.StartPoints.Count > 1 ? Random(2) : 0;
                map = Globals.StartPoints[n];
                int packed = Globals.StartPoints.Objects[n] is int v ? v : 0;
                sx = LoWord(packed);
                sy = HiWord(packed);
            }
            else
            {
                map = Globals.DefHomeMap;
                sx = Globals.DefHomeX;
                sy = Globals.DefHomeY;
            }
        }

        /// <summary>
        /// MakeNewHuman（1738）：把前端读好的档变成一个可进世界的 TUserHuman。
        ///
        /// 两条路径：
        ///   1) 普通登录：FDBLoadHuman → 无 HomeMap 时随机出生点 → 城堡/战场修正
        ///      → 复活处理 → InitValues → 地图可走性检查（5 次重试）→ 本服没这张图就转服。
        ///   2) 换服登录（BoVentureServer=FALSE 且 WaitServerList 有匹配快照）：
        ///      用快照里的 rcd/地图/坐标装载，再恢复非存档字段；
        ///      若最终拿不到 PEnvir，原文 `goto ERROR_MAP` 会跳回随机出生点流程
        ///      （此时 LoginSign/BoServerShifted 保持 FALSE）。
        ///
        /// 返回 null 表示「已转服」或异常，与原文 `Result := nil` 一致。
        /// </summary>
        public TUserHuman MakeNewHuman(TUserOpenInfo pui)
        {
            try
            {
                var hum = new TUserHuman();
                TServerShiftUserInfo pshift;

                if (!Globals.BoVentureServer)
                    pshift = GetServerShiftInfo(pui.Name, pui.ReadyInfo.Certification);
                else
                    pshift = null;   // 冒险服不做 Shift

                if (pshift == null)
                {
                    // ---- 普通登录 ----
                    RunDB.FDBLoadHuman(in pui.Rcd, hum);
                    hum.RaceServer = (byte)RC_USERHUMAN;

                    bool randomStart = hum.HomeMap.Value == "";
                    if (!LoadHumanToWorldTail(hum, pui, randomStart))
                        return null;
                }
                else
                {
                    // ---- 换服登录 ----
                    RunDB.FDBLoadHuman(in pshift.rcd, hum);

                    // 地图/坐标/属性以快照记录为准
                    hum.MapName = pshift.rcd.Block.DBHuman.MapName;
                    hum.CX = pshift.rcd.Block.DBHuman.CX;
                    hum.CY = pshift.rcd.Block.DBHuman.CY;
                    hum.Abil = pshift.rcd.Block.DBHuman.Abil;

                    LoadServerShiftData(pshift, hum);
                    ClearServerShiftData(pshift);

                    var mapenvir = Globals.GrobalEnvir.ServerGetEnvir(Globals.ServerIndex, hum.MapName.Value);
                    if (mapenvir == null)
                    {
                        Globals.MainOutMessage("chg-server-fail-3 [" + Globals.ServerIndex + "]  " +
                                               hum.CX + ":" + hum.CY + " [" + hum.MapName.Value);
                        hum.MapName.Value = Globals.DefHomeMap;
                        mapenvir = Globals.GrobalEnvir.GetEnvir(Globals.DefHomeMap);
                        hum.CX = Globals.DefHomeX;
                        hum.CY = Globals.DefHomeY;
                    }
                    else if (!mapenvir.CanWalk(hum.CX, hum.CY, true))
                    {
                        Globals.MainOutMessage("chg-server-fail-4 [" + Globals.ServerIndex + "]  " +
                                               hum.CX + ":" + hum.CY + " [" + hum.MapName.Value);
                        hum.MapName.Value = Globals.DefHomeMap;
                        mapenvir = Globals.GrobalEnvir.GetEnvir(Globals.DefHomeMap);
                        hum.CX = Globals.DefHomeX;
                        hum.CY = Globals.DefHomeY;
                    }

                    hum.InitValues();
                    hum.PEnvir = mapenvir;
                    if (hum.PEnvir == null)
                    {
                        Globals.MainOutMessage("[Error] hum.PEnvir = nil");
                        // 原文 goto ERROR_MAP：重走随机出生点分支（不重读档）
                        if (!LoadHumanToWorldTail(hum, pui, true))
                            return null;
                    }
                    else
                    {
                        hum.ReadyRun = false;
                        hum.LoginSign = true;          // 换服登录不弹公告
                        hum.BoServerShifted = true;
                    }
                }

                // 两个分支最后都要写的连接信息
                hum.UserId.Value = pui.ReadyInfo.UserId;
                hum.UserAddress = pui.ReadyInfo.UserAddress;
                hum.UserHandle = pui.ReadyInfo.Shandle;
                hum.UserGateIndex = pui.ReadyInfo.UserGateIndex;
                hum.GateIndex = pui.ReadyInfo.GateIndex;
                hum.Certification = pui.ReadyInfo.Certification;
                hum.ApprovalMode = pui.ReadyInfo.ApprovalMode;
                hum.AvailableMode = pui.ReadyInfo.AvailableMode;
                hum.UserConnectTime = pui.ReadyInfo.ReadyStartTime;
                hum.ClientVersion = pui.ReadyInfo.ClientVersion;
                hum.LoginClientVersion = pui.ReadyInfo.LoginClientVersion;
                hum.ClientCheckSum = pui.ReadyInfo.ClientCheckSum;

                return hum;
            }
            catch
            {
                Globals.MainOutMessage("[TUserEngine] MakeNewHuman exception");
                return null;
            }
        }

        /// <summary>
        /// MakeNewHuman 的公共尾段（对应原文 ERROR_MAP 标签之后的全部流程）。
        /// doRandomStart=TRUE 等价于从 ERROR_MAP 进入（无条件重设出生点）。
        /// 返回 FALSE 表示「本服没有目标地图 → 已转服」。
        /// </summary>
        private bool LoadHumanToWorldTail(TUserHuman hum, TUserOpenInfo pui, bool doRandomStart)
        {
            if (doRandomStart)
            {
                GetRandomDefStart(out string hmap, out int hx, out int hy);
                hum.HomeMap.Value = hmap;
                hum.HomeX = hx;
                hum.HomeY = hy;

                hum.MapName.Value = hum.HomeMap.Value;
                hum.CX = hum.GetStartX();
                hum.CY = hum.GetStartY();

                if (hum.Abil.Level == 0)
                {
                    hum.Abil.Level = 1;
                    hum.Abil.AC = 0;
                    hum.Abil.MAC = 0;
                    hum.Abil.DC = MakeWord(1, 2);
                    hum.Abil.MC = MakeWord(1, 2);
                    hum.Abil.SC = MakeWord(1, 2);
                    hum.Abil.MP = 15;
                    hum.Abil.HP = 15;
                    hum.Abil.MaxHP = 15;
                    hum.Abil.MaxMP = 15;
                    hum.Abil.Exp = 0;
                    hum.Abil.MaxExp = 100;
                    hum.Abil.Weight = 0;
                    hum.Abil.MaxWeight = 30;
                    hum.FirstTimeConnection = true;
                }
            }

            var mapenvir = Globals.GrobalEnvir.ServerGetEnvir(Globals.ServerIndex, hum.MapName.Value);
            if (mapenvir != null)
            {
                if (mapenvir.Fight3Zone)
                {
                    if (hum.Abil.HP <= 0)
                    {
                        if (hum.FightZoneDieCount < 3)
                        {
                            hum.Abil.HP = hum.Abil.MaxHP;
                            hum.Abil.MP = hum.Abil.MaxMP;
                            hum.MustRandomMove = true;
                        }
                    }
                }
                else
                    hum.FightZoneDieCount = 0;
            }

            hum.MyGuild = Globals.GuildMan.GetGuildFromMemberName(hum.UserName.Value);

            if (mapenvir != null)
            {
                // 沙巴克核心/攻城区域：非守方送回 Home，守方回城起点
                if (ReferenceEquals(Globals.UserCastle.CorePEnvir, mapenvir) ||
                    (Globals.UserCastle.BoCastleUnderAttack &&
                     Globals.UserCastle.IsCastleWarArea(mapenvir, hum.CX, hum.CY)))
                {
                    if (!Globals.UserCastle.IsCastleMember(hum))
                    {
                        hum.MapName.Value = hum.HomeMap.Value;
                        hum.CX = hum.HomeX - 2 + Random(5);
                        hum.CY = hum.HomeY - 2 + Random(5);
                    }
                    else
                    {
                        if (ReferenceEquals(Globals.UserCastle.CorePEnvir, mapenvir))
                        {
                            hum.MapName.Value = Globals.UserCastle.GetCastleStartMap();
                            hum.CX = Globals.UserCastle.GetCastleStartX();
                            hum.CY = Globals.UserCastle.GetCastleStartY();
                        }
                    }
                }
            }

            // 2001-03-21 之后：DBVersion 1 升到 2（非 EI 分支只改版本号）
            if (hum.DBVersion <= 1 && hum.Abil.Level >= 1)
                hum.DBVersion = 2;

            // FOR_ABIL_POINT 未定义，无 4/16 补点逻辑

            if (Globals.GrobalEnvir.GetEnvir(hum.MapName.Value) == null)
                hum.Abil.HP = 0;

            if (hum.Abil.HP <= 0)
            {
                hum.ResetCharForRevival();
                if (hum.PKLevel() < 2)
                {
                    if (Globals.UserCastle.BoCastleUnderAttack &&
                        Globals.UserCastle.IsCastleMember(hum))
                    {
                        hum.MapName.Value = Globals.UserCastle.CastleMap;
                        hum.CX = Globals.UserCastle.GetCastleStartX();
                        hum.CY = Globals.UserCastle.GetCastleStartY();
                    }
                    else
                    {
                        hum.MapName.Value = hum.HomeMap.Value;
                        hum.CX = hum.HomeX - 2 + Random(5);
                        hum.CY = hum.HomeY - 2 + Random(5);
                    }
                }
                else
                {
                    hum.MapName.Value = TCreature.BADMANHOMEMAP;
                    hum.CX = TCreature.BADMANSTARTX - 6 + Random(13);
                    hum.CY = TCreature.BADMANSTARTY - 6 + Random(13);
                }
                hum.Abil.HP = 14;
            }
            hum.InitValues();

            mapenvir = Globals.GrobalEnvir.ServerGetEnvir(Globals.ServerIndex, hum.MapName.Value);
            if (mapenvir == null)
            {
                // 本服没有这张图 → 转服
                hum.Certification = pui.ReadyInfo.Certification;
                hum.UserHandle = pui.ReadyInfo.Shandle;
                hum.GateIndex = pui.ReadyInfo.GateIndex;
                hum.UserGateIndex = pui.ReadyInfo.UserGateIndex;
                hum.WAbil = hum.Abil;
                hum.ChangeToServerNumber = Globals.GrobalEnvir.GetServer(hum.MapName.Value);

                if (hum.Abil.HP != 14)
                    Globals.MainOutMessage("chg-server-fail-1 [" + Globals.ServerIndex + "] -> [" +
                                           hum.ChangeToServerNumber + "] [" + hum.MapName.Value);

                UserServerChange(hum, hum.ChangeToServerNumber);
                DoUserChangeServer(hum, hum.ChangeToServerNumber);
                return false;
            }
            else
            {
                for (int i = 0; i <= 4; i++)
                {
                    if (!mapenvir.CanWalk(hum.CX, hum.CY, true))
                    {
                        hum.CX = hum.CX - 3 + Random(6);
                        hum.CY = hum.CY - 3 + Random(6);
                    }
                    else
                        break;
                }
                if (!mapenvir.CanWalk(hum.CX, hum.CY, true))
                {
                    Globals.MainOutMessage("chg-server-fail-2 [" + Globals.ServerIndex + "] " +
                                           hum.CX + ":" + hum.CY + " [" + hum.MapName.Value);
                    hum.MapName.Value = Globals.DefHomeMap;
                    mapenvir = Globals.GrobalEnvir.GetEnvir(Globals.DefHomeMap);
                    hum.CX = Globals.DefHomeX;
                    hum.CY = Globals.DefHomeY;
                }
            }

            hum.PEnvir = mapenvir;
            if (hum.PEnvir == null)
            {
                Globals.MainOutMessage("[Error] hum.PEnvir = nil");
                // 原文 goto ERROR_MAP：再次走随机出生点，不再递归调用本函数
                return LoadHumanToWorldTail(hum, pui, true);
            }

            hum.ReadyRun = false;
            return true;
        }

        /// <summary>KickDoubleConnect（1398）：同名在线角色标记为请求关闭。</summary>
        public void KickDoubleConnect(string uname)
        {
            for (int i = 0; i < RunUserList.Count; i++)
            {
                if (DelphiString.CompareText(RunUserList[i], uname) == 0)
                {
                    ((TUserHuman)RunUserList.Objects[i]).UserRequestClose = true;
                    break;
                }
            }
        }

        /// <summary>ProcessUserHumans.OnUse（1722）：该角色是否已在存盘/在线列表里。</summary>
        private bool OnUse(string uname)
        {
            if (Globals.FrontEngine != null && Globals.FrontEngine.IsDoingSave(uname))
                return true;
            for (int k = 0; k < RunUserList.Count; k++)
            {
                if (DelphiString.CompareText(RunUserList[k], uname) == 0)
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // ProcessUserHumans（UsrEngn.pas 1721）：
        //   ① 200ms 一次的登录队列（ReadyList → MakeNewHuman → UserLoadingOk）
        //   ② 离线改金币回执（SaveChangeOkList → RCmdUserChangeGoldOk）
        //   ③ ClosePlayers：5 分钟释放 / 换服重试
        //   ④ 在线角色每帧驱动（RunNotice / Initialize / Operate / 存档）
        // ------------------------------------------------------------------
        protected virtual void ProcessUserHumans()
        {
            uint start = GetTickCount();

            // ---- ① 登录队列 + ② 改金币回执 ----
            if (GetTickCount() - hum200time > 200)
            {
                try
                {
                    hum200time = GetTickCount();
                    List<TUserHuman> newlist = null;
                    List<int> cuglist = null;
                    List<int> cuhlist = null;

                    lock (usLock)
                    {
                        for (int r = 0; r < ReadyList.Count; r++)
                        {
                            string uname = ReadyList[r];
                            if (!Globals.HasServerHeavyLoad() && !OnUse(uname))
                            {
                                var pui = ReadyList.Objects[r] as TUserOpenInfo;
                                var hum = MakeNewHuman(pui);
                                if (hum != null)
                                {
                                    RunUserList.AddObject(uname, hum);
                                    SendInterMsg(ISM_USERLOGON, Globals.ServerIndex,
                                                 hum.UserName.Value + ":" +
                                                 DelphiString.IntToStr(hum.ApprovalMode));

                                    if (hum.ApprovalMode == 1) FreeUserCount++;

                                    if (newlist == null) newlist = new List<TUserHuman>();
                                    newlist.Add(hum);
                                }
                            }
                            else
                            {
                                KickDoubleConnect(uname);
                                // 【事实】原文这里把 TUserOpenInfo 指针当 TUserHuman 读
                                //        (GateIndex/UserHandle) —— 是类型混淆 bug。
                                // 【推断】这里按意图取 ReadyInfo 的网关/句柄来断开重复连接。
                                var old = ReadyList.Objects[r] as TUserOpenInfo;
                                if (cuglist == null)
                                {
                                    cuglist = new List<int>();
                                    cuhlist = new List<int>();
                                }
                                cuglist.Add(old != null ? old.ReadyInfo.GateIndex : 0);
                                cuhlist.Add(old != null ? old.ReadyInfo.Shandle : 0);
                            }
                            // 原文 Dispose(PTUserOpenInfo(ReadyList.Objects[i]))；由 Clear 统一释放
                        }
                        ReadyList.Clear();

                        for (int i = 0; i < SaveChangeOkList.Count; i++)
                        {
                            var pc = (TChangeUserInfo)SaveChangeOkList[i];
                            var hum = GetUserHuman(pc.CommandWho);
                            hum?.RCmdUserChangeGoldOk(pc.UserName, pc.ChangeGold);
                        }
                        SaveChangeOkList.Clear();
                    }

                    if (newlist != null)
                    {
                        for (int i = 0; i < newlist.Count; i++)
                        {
                            var hum = newlist[i];
                            Globals.RunSocketInstance?.UserLoadingOk(hum.GateIndex, hum.UserHandle, hum);
                        }
                    }
                    if (cuglist != null)
                    {
                        for (int i = 0; i < cuglist.Count; i++)
                            Globals.RunSocketInstance?.CloseUser(cuglist[i], cuhlist[i]);
                    }
                }
                catch
                {
                    Globals.MainOutMessage("[UsrEngn] Exception Ready, Save, Load... ");
                }
            }

            // ---- ③ ClosePlayers ----
            try
            {
                // 5 分钟内等待存盘完成；超时则释放
                for (int i = 0; i < ClosePlayers.Count; i++)
                {
                    var hum = (TUserHuman)ClosePlayers[i];
                    if (GetTickCount() - hum.GhostTime > 5u * 60 * 1000)
                    {
                        ClosePlayers.Delete(i);
                        break;
                    }
                    else
                    {
                        if (hum.BoChangeServer)
                        {
                            if (hum.BoSaveOk)
                            {
                                if (UserServerChange(hum, hum.ChangeToServerNumber) ||
                                    hum.WriteChangeServerInfoCount > 20)
                                {
                                    hum.BoChangeServer = false;
                                    hum.BoChangeServerOK = false;
                                    hum.BoChangeServerNeedDelay = true;
                                    hum.ChangeServerDelayTime = GetTickCount();
                                }
                                else
                                    hum.WriteChangeServerInfoCount++;
                            }
                        }

                        if (hum.BoChangeServerNeedDelay)
                        {
                            if (hum.BoChangeServerOK ||
                                GetTickCount() - hum.ChangeServerDelayTime > 10u * 1000)
                            {
                                hum.ClearAllSlaves();
                                hum.BoChangeServerNeedDelay = false;
                                DoUserChangeServer(hum, hum.ChangeToServerNumber);
                            }
                        }
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage("[UsrEngn] ClosePlayer.Delete");
            }

            // ---- ④ 在线角色 ----
            bool lack = false;
            try
            {
                int tcount = (int)Globals.GetCurrentTime();
                int i = HumCur;

                while (true)
                {
                    if (i >= RunUserList.Count) break;

                    var hum = (TUserHuman)RunUserList.Objects[i];

                    if (tcount - hum.RunTime > hum.RunNextTick)
                    {
                        hum.RunTime = tcount;

                        if (!hum.BoGhost)
                        {
                            if (!hum.LoginSign)
                            {
                                try
                                {
                                    hum.RunNotice();
                                }
                                catch
                                {
                                    Globals.MainOutMessage?.Invoke("[UsrEngn] Exception RunNotice in ProcessHumans");
                                }
                            }
                            else
                            {
                                try
                                {
                                    if (!hum.ReadyRun)
                                    {
                                        hum.ReadyRun = true;
                                        hum.Initialize();
                                    }
                                    else
                                    {
                                        if (GetTickCount() - hum.SearchTime > hum.SearchRate)
                                        {
                                            hum.SearchTime = GetTickCount();
                                            hum.SearchViewRange();
                                            hum.ThinkEtc();
                                        }

                                        if (GetTickCount() - hum.LineNoticeTime > 5u * 60 * 1000)
                                        {
                                            hum.LineNoticeTime = GetTickCount();
                                            var notices = Globals.GetNoticeList("LineNotice");
                                            if (hum.LineNoticeNumber < notices.Count)
                                                hum.SysMsg(notices[hum.LineNoticeNumber], 2);

                                            hum.LineNoticeNumber++;
                                            if (hum.LineNoticeNumber >= notices.Count)
                                                hum.LineNoticeNumber = 0;
                                        }

                                        hum.Operate();

                                        if (!Globals.HasServerHeavyLoad() &&
                                            GetTickCount() > 15u * 60 * 1000 + hum.LastSaveTime)
                                        {
                                            hum.LastSaveTime = GetTickCount();
                                            hum.ReadySave();
                                            Globals.SavePlayer(hum);
                                        }
                                    }
                                }
                                catch
                                {
                                    Globals.MainOutMessage?.Invoke("[UsrEngn] Exception Hum.Operate in ProcessHumans");
                                }
                            }
                        }
                        else
                        {
                            int bugcount = 2;
                            try
                            {
                                RunUserList.Delete(i);
                                bugcount = 3;
                            }
                            catch
                            {
                                Globals.MainOutMessage?.Invoke("[UsrEngn] Exception Hum.Finalize in ProcessHumans " + bugcount);
                            }

                            try
                            {
                                Globals.ClosePlayer(hum);
                                hum.ReadySave();
                                Globals.SavePlayer(hum);
                                Globals.CloseUserSocket(hum.GateIndex, hum.UserHandle);
                            }
                            catch
                            {
                                Globals.MainOutMessage?.Invoke("[UsrEngn] Exception RunSocket.CloseUser in ProcessHumans " + bugcount);
                            }

                            Globals.SendInterMsg(ISM_USERLOGOUT, Globals.ServerIndex,
                                                  hum.UserName.Value + ":" + hum.ApprovalMode);
                            continue;
                        }
                    }

                    i++;

                    if (GetTickCount() - start > HumLimitTime)
                    {
                        lack = true;
                        HumCur = i;
                        break;
                    }
                }

                if (!lack) HumCur = 0;
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("[UsrEngn] ProcessHumans");
            }

            HumRotCount++;
            if (HumCur == 0)
            {
                HumRotCount = 0;
                humrotatecount = HumRotCount;
                int k = (int)(GetTickCount() - humrotatetime);
                curhumrotatetime = k;
                humrotatetime = GetTickCount();
                if (maxhumrotatetime < k) maxhumrotatetime = k;
            }

            curhumtime = (int)(GetTickCount() - start);
            if (maxhumtime < curhumtime) maxhumtime = curhumtime;
        }

        // ------------------------------------------------------------------
        // ProcessMonsters（UsrEngn.pas 2229）：刷怪 + 逐只驱动 Run
        // ------------------------------------------------------------------
        protected virtual void ProcessMonsters()
        {
            uint GetZenTime(uint ztime)
            {
                if (ztime < 30 * 60 * 1000)
                {
                    double r = (Globals.GetUserCount() - Globals.UserFullCount) / (double)Globals.ZenFastStep;
                    if (r > 0)
                    {
                        if (r > 6) r = 6;
                        return unchecked((uint)(ztime - Round((ztime / 10.0) * r)));
                    }
                    return ztime;
                }
                return ztime;
            }

            uint start = GetTickCount();
            TZenInfo pz = null;
            try
            {
                bool lack = false;
                int tcount = (int)Globals.GetCurrentTime();

                pz = null;
                if (GetTickCount() - onezentime > 200)
                {
                    onezentime = GetTickCount();
                    if (GenCur < MonList.Count)
                        pz = (TZenInfo)MonList[GenCur];
                    if (GenCur < MonList.Count - 1) GenCur++;
                    else GenCur = 0;

                    if (pz != null)
                    {
                        if (pz.MonName.Value != "" && !Globals.BoVentureServer)
                        {
                            if (pz.StartTime == 0 ||
                                GetTickCount() - pz.StartTime > GetZenTime(pz.ZenTime))
                            {
                                int zcount = GetMonCount(pz);
                                bool goodzen = true;
                                if (pz.Count > zcount)
                                    goodzen = RegenMonsters(pz, pz.Count - zcount);
                                if (goodzen)
                                    pz.StartTime = GetTickCount();
                            }
                            Globals.LatestGenStr = pz.MonName.Value + "," + GenCur + "/" + MonList.Count;
                        }
                    }
                }

                MonCurRunCount = 0;

                int i = MonCur;
                for (; i < MonList.Count; i++)
                {
                    pz = (TZenInfo)MonList[i];
                    int k = MonSubCur < pz.Mons.Count ? MonSubCur : 0;
                    MonSubCur = 0;

                    while (true)
                    {
                        if (k >= pz.Mons.Count) break;
                        var cret = (TCreature)pz.Mons[k];

                        if (!cret.BoGhost)
                        {
                            if (tcount - cret.RunTime > cret.RunNextTick)
                            {
                                cret.RunTime = tcount;

                                if (GetTickCount() > cret.SearchRate + cret.SearchTime)
                                {
                                    cret.SearchTime = GetTickCount();
                                    if (cret.RefObjCount > 0 || cret.HideMode)
                                        cret.SearchViewRange();
                                    else
                                        cret.RefObjCount = 0;
                                }

                                try
                                {
                                    cret.Run();
                                    MonCurRunCount++;
                                }
                                catch
                                {
                                    pz.Mons.Delete(k);
                                }
                            }
                            MonCurCount++;
                        }
                        else
                        {
                            // 变鬼 5 分钟后从刷怪表移除
                            if (GetTickCount() > 5u * 60 * 1000 + cret.GhostTime)
                            {
                                pz.Mons.Delete(k);
                                continue;
                            }
                        }

                        k++;
                        if (GetTickCount() - start > Globals.MonLimitTime)
                        {
                            Globals.LatestMonStr = cret.UserName.Value + "/" + i + "/" + k;
                            lack = true;
                            MonSubCur = k;
                            break;
                        }
                    }
                    if (lack) break;
                }

                if (i >= MonList.Count)
                {
                    MonCur = 0;
                    MonCount = MonCurCount;
                    MonCurCount = 0;
                    MonRunCount = (MonRunCount + MonCurRunCount) / 2;
                }

                MonCur = lack ? i : 0;
            }
            catch
            {
                Globals.MainOutMessage?.Invoke(pz != null
                    ? "[UsrEngn] ProcessMonsters : " + pz.MonName.Value
                    : "[UsrEngn] ProcessMonsters");
            }

            curmontime = (int)(GetTickCount() - start);
            if (maxmontime < curmontime) maxmontime = curmontime;
        }

        // ------------------------------------------------------------------
        // GetMonCount（UsrEngn.pas 1137）
        // ------------------------------------------------------------------
        public int GetMonCount(TZenInfo pz)
        {
            int n = 0;
            for (int i = 0; i < pz.Mons.Count; i++)
            {
                var c = (TCreature)pz.Mons[i];
                if (!c.Death && !c.BoGhost) n++;
            }
            return n;
        }

        // ------------------------------------------------------------------
        // GetGenCount（UsrEngn.pas 1149）：地图名相同的刷怪点存活数合计
        // ------------------------------------------------------------------
        public int GetGenCount(string mapname)
        {
            int count = 0;
            for (int i = 0; i < MonList.Count; i++)
            {
                var pz = MonList[i] as TZenInfo;
                if (pz == null) continue;
                if (DelphiString.CompareText(pz.MapName.Value, mapname) == 0)
                    count += GetMonCount(pz);
            }
            return count;
        }

        // ------------------------------------------------------------------
        // GetUniqueEvnetItemName（UsrEngn.pas 638）：取出一个活动礼包
        // ------------------------------------------------------------------
        /// <summary>
        /// 间隔未到或清单为空返回 FALSE；否则随机取一项、
        /// 把编号（起始编号 + 入表序号）带回并删除该项。
        /// 【事实】MonGetRandomItems 里对它的调用整段被注释（死代码），保留以备恢复。
        /// </summary>
        public bool GetUniqueEvnetItemName(out string iname, out int numb)
        {
            iname = "";
            numb = 0;
            if ((GetTickCount() - eventitemtime) > (uint)UniqueItemEventInterval &&
                Globals.EventItemList.Count > 0)
            {
                eventitemtime = GetTickCount();
                int n = Random(Globals.EventItemList.Count);
                iname = Globals.EventItemList[n];
                numb = Globals.EventItemList.Objects[n] is int v ? v : 0;
                Globals.EventItemList.Delete(n);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // LoadMission / StopMission（UsrEngn.pas 2437 / 2451）
        // ------------------------------------------------------------------
        public bool LoadMission(string flname)
        {
            var mission = new TMission(flname);
            if (!mission.BoPlay)
                return false;
            MissionList.Add(mission);
            return true;
        }

        public bool StopMission(string missionname)
        {
            for (int i = 0; i < MissionList.Count; i++)
            {
                var m = (TMission)MissionList[i];
                if (m.MissionName == missionname)
                {
                    m.BoPlay = false;
                    break;
                }
            }
            return true;
        }

        /// <summary>LoadRefillCretInfos（UsrEngn.pas 414）：原文空实现。</summary>
        public void LoadRefillCretInfos()
        {
        }

        // ------------------------------------------------------------------
        // RegenMonsters（UsrEngn.pas 1087）
        // ------------------------------------------------------------------
        public bool RegenMonsters(TZenInfo pz, int zcount)
        {
            bool Result = true;
            uint start = GetTickCount();
            try
            {
                int n = zcount;
                if (pz.MonRace > 0)
                {
                    if (Random(100) < pz.SmallZenRate)
                    {
                        int zzx = pz.X - pz.Area + Random(pz.Area * 2 + 1);
                        int zzy = pz.Y - pz.Area + Random(pz.Area * 2 + 1);
                        for (int i = 0; i < n; i++)
                        {
                            var cret = AddCreature(pz.MapName.Value,
                                                   zzx - 10 + Random(20),
                                                   zzy - 10 + Random(20),
                                                   pz.MonRace, pz.MonName.Value);
                            if (cret != null) pz.Mons.Add(cret);
                            if (GetTickCount() - start > Globals.ZenLimitTime) { Result = false; break; }
                        }
                    }
                    else
                    {
                        for (int i = 0; i < n; i++)
                        {
                            var cret = AddCreature(pz.MapName.Value,
                                                   pz.X - pz.Area + Random(pz.Area * 2 + 1),
                                                   pz.Y - pz.Area + Random(pz.Area * 2 + 1),
                                                   pz.MonRace, pz.MonName.Value);
                            if (cret != null) pz.Mons.Add(cret);
                            if (GetTickCount() - start > Globals.ZenLimitTime) { Result = false; break; }
                        }
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("[TUserEngine] RegenMonsters exception");
            }
            return Result;
        }
        /// <summary>
        /// ProcessMerchants（UsrEngn.pas 2356）：按 RunTime/RunNextTick 驱动商人 Run，
        /// 每 NpcLimitTime 毫秒让出一次（MerCur 续跑），异常只记一行日志。
        /// </summary>
        protected virtual void ProcessMerchants()
        {
            uint start = GetTickCount();
            bool lack = false;
            try
            {
                int tcount = (int)Globals.GetCurrentTime();
                for (int i = MerCur; i < MerchantList.Count; i++)
                {
                    var cret = MerchantList[i] as TCreature;
                    if (cret == null) continue;

                    if (!cret.BoGhost)
                    {
                        if (tcount - cret.RunTime > cret.RunNextTick)
                        {
                            if (GetTickCount() - cret.SearchTime > cret.SearchRate)
                            {
                                cret.SearchTime = GetTickCount();
                                cret.SearchViewRange();
                            }
                            if (tcount - cret.RunTime > cret.RunNextTick)
                            {
                                cret.RunTime = tcount;
                                cret.Run();
                            }
                        }
                    }

                    if (GetTickCount() - start > Globals.NpcLimitTime)
                    {
                        MerCur = i;          // 超时：下次从当前项继续
                        lack = true;
                        break;
                    }
                }
                if (!lack) MerCur = 0;
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("[UsrEngn] ProcessMerchants");
            }
        }

        /// <summary>ProcessNpcs（UsrEngn.pas 2396）：与 ProcessMerchants 同构，数据源 NpcList/NpcCur。</summary>
        protected virtual void ProcessNpcs()
        {
            uint start = GetTickCount();
            bool lack = false;
            try
            {
                int tcount = (int)Globals.GetCurrentTime();
                for (int i = NpcCur; i < NpcList.Count; i++)
                {
                    var cret = NpcList[i] as TCreature;
                    if (cret == null) continue;

                    if (!cret.BoGhost)
                    {
                        if (tcount - cret.RunTime > cret.RunNextTick)
                        {
                            if (GetTickCount() - cret.SearchTime > cret.SearchRate)
                            {
                                cret.SearchTime = GetTickCount();
                                cret.SearchViewRange();
                            }
                            if (tcount - cret.RunTime > cret.RunNextTick)
                            {
                                cret.RunTime = tcount;
                                cret.Run();
                            }
                        }
                    }

                    if (GetTickCount() - start > Globals.NpcLimitTime)
                    {
                        NpcCur = i;
                        lack = true;
                        break;
                    }
                }
                if (!lack) NpcCur = 0;
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("[UsrEngn] ProcessNpcs");
            }
        }
        /// <summary>
        /// ProcessMissions（UsrEngn.pas 2481）：倒序遍历 MissionList，
        /// BoPlay 为真则 Run，否则释放并移除；异常只记一行日志。
        /// 【事实】原文用 Free 释放 TMission（C# 由 GC 接管）。
        /// </summary>
        protected virtual void ProcessMissions()
        {
            try
            {
                for (int i = MissionList.Count - 1; i >= 0; i--)
                {
                    var mission = (TMission)MissionList[i];
                    if (mission.BoPlay)
                        mission.Run();
                    else
                        MissionList.Delete(i);
                }
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("[UsrEngn] ProcessMissions");
            }
        }

        // ------------------------------------------------------------------
        // UsrEngn.pas 336-364：SendRefMsgEx —— 以 (x,y) 为中心 12 格广播（无缓存）
        // ------------------------------------------------------------------
        /// <summary>
        /// procedure TUserEngine.SendRefMsgEx;
        /// 与 TCreature.SendRefMsg 的区别：不使用 MsgTargetList 缓存、不做超时清理，
        /// 且只发给 RC_USERHUMAN（玩家）。用于城门开/关这类按坐标广播的事件。
        /// </summary>
        public void SendRefMsgEx(TEnvirnoment envir, int x, int y, ushort msg, ushort wparam,
                                 int lParam1, int lParam2, int lParam3, string str)
        {
            int stx = x - 12;
            int enx = x + 12;
            int sty = y - 12;
            int eny = y + 12;

            for (int i = stx; i <= enx; i++)
            {
                for (int j = sty; j <= eny; j++)
                {
                    if (!envir.GetMapXY(i, j, out int pmi)) continue;

                    ref TMapInfo pm = ref envir.MMap[pmi];
                    if (pm.OBJList == null) continue;

                    for (int k = 0; k < pm.OBJList.Count; k++)
                    {
                        // creature
                        if (pm.OBJList[k] == null) continue;
                        var thing = (TAThing)pm.OBJList[k];
                        if (thing.Shape != OS_MOVINGOBJECT) continue;

                        var cret = thing.AObject as TCreature;
                        if (cret == null) continue;
                        if (cret.BoGhost) continue;
                        if (cret.RaceServer == RC_USERHUMAN)
                            cret.SendMsg(cret, msg, wparam, lParam1, lParam2, lParam3, str);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // UsrEngn.pas 367-380：OpenDoor
        // ------------------------------------------------------------------
        /// <summary>
        /// function TUserEngine.OpenDoor;
        /// 【事实】只有在「未开」且「未上锁」时才打开，并记录 OpenTime；
        /// 打开后广播 RM_OPENDOOR_OK(0, dx, dy, 0)，返回 TRUE。
        /// </summary>
        public bool OpenDoor(TEnvirnoment envir, int dx, int dy)
        {
            bool Result = false;
            var pd = envir.FindDoor(dx, dy);
            if (pd != null)
            {
                if (!pd.PCore.DoorOpenState && !pd.PCore.Lock)
                {
                    pd.PCore.DoorOpenState = true;
                    pd.PCore.OpenTime = GetTickCount();
                    SendRefMsgEx(envir, dx, dy, RM_OPENDOOR_OK, 0, dx, dy, 0, "");
                    Result = true;
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // UsrEngn.pas 382-393：CloseDoor
        // ------------------------------------------------------------------
        /// <summary>
        /// function TUserEngine.CloseDoor;
        /// 只在门是打开状态时关闭，并广播 RM_CLOSEDOOR(0, DoorX, DoorY, 0)。
        /// </summary>
        public bool CloseDoor(TEnvirnoment envir, TDoorInfo pd)
        {
            bool Result = false;
            if (pd != null)
            {
                if (pd.PCore.DoorOpenState)
                {
                    pd.PCore.DoorOpenState = false;
                    SendRefMsgEx(envir, pd.DoorX, pd.DoorY, RM_CLOSEDOOR, 0, pd.DoorX, pd.DoorY, 0, "");
                    Result = true;
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // UsrEngn.pas 395-409：CheckOpenDoors —— 开门 5 秒后自动关闭
        // ------------------------------------------------------------------
        /// <summary>
        /// procedure TUserEngine.CheckOpenDoors;
        /// 遍历全部环境，把所有打开超过 5000ms 的门关闭。
        /// </summary>
        protected virtual void CheckOpenDoors()
        {
            for (int k = 0; k < Globals.GrobalEnvir.Count; k++)
            {
                var e = (TEnvirnoment)Globals.GrobalEnvir[k];
                if (e == null) continue;

                for (int i = 0; i < e.DoorList.Count; i++)
                {
                    var pd = (TDoorInfo)e.DoorList[i];
                    if (pd.PCore.DoorOpenState)
                    {
                        if (GetTickCount() - pd.PCore.OpenTime > 5000)
                            CloseDoor(e, pd);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // CheckHolySeizeValid（UsrEngn.pas 1442）：清理失效的神圣战甲术围栏
        // ------------------------------------------------------------------
        public void CheckHolySeizeValid()
        {
            for (int i = Globals.HolySeizeList.Count - 1; i >= 0; i--)
            {
                var phs = (THolySeizeInfo)Globals.HolySeizeList[i];
                if (phs == null) continue;

                for (int k = phs.seizelist.Count - 1; k >= 0; k--)
                {
                    var cret = (TCreature)phs.seizelist[k];
                    if (cret.Death || cret.BoGhost || !cret.BoHolySeize)
                        phs.seizelist.Delete(k);
                }

                if (phs.seizelist.Count <= 0 ||
                    GetTickCount() - phs.OpenTime > phs.SeizeTime ||
                    GetTickCount() - phs.OpenTime > 3 * 60 * 1000)
                {
                    for (int k = 0; k < 8; k++)
                    {
                        if (phs.earr[k] != null)
                            ((TEvent)phs.earr[k]).Close();
                    }
                    Globals.HolySeizeList.Delete(i);
                }
            }
        }

        // ------------------------------------------------------------------
        // GetUserHuman（UsrEngn.pas）：按名字找在线角色
        // ------------------------------------------------------------------
        public TUserHuman GetUserHuman(string uname)
        {
            for (int i = 0; i < RunUserList.Count; i++)
            {
                var hum = RunUserList.Objects[i] as TUserHuman;
                if (hum == null) continue;
                if (DelphiString.CompareText(hum.UserName.Value, uname) == 0)
                    return hum;
            }
            return null;
        }

        // ------------------------------------------------------------------
        // GetMonRace：按名字查 Race（找不到返回 -1）
        // ------------------------------------------------------------------
        public int GetMonRace(string monname)
        {
            for (int i = 0; i < MonDefList.Count; i++)
            {
                var pm = (TMonsterInfo)MonDefList[i];
                if (DelphiString.CompareText(pm.Name.Value, monname) == 0)
                    return pm.Race;
            }
            return -1;
        }

        /// <summary>按名字取怪物定义（不存在返回 null）。</summary>
        public TMonsterInfo? GetMonsterInfo(string monname)
        {
            for (int i = 0; i < MonDefList.Count; i++)
            {
                var pm = (TMonsterInfo)MonDefList[i];
                if (DelphiString.CompareText(pm.Name.Value, monname) == 0)
                    return pm;
            }
            return null;
        }

        // ------------------------------------------------------------------
        // ReloadAllMonsterItems（UsrEngn.pas 441）：@ReloadMonItems 重读全部怪物爆率
        // ------------------------------------------------------------------
        /// <summary>
        /// procedure TUserEngine.ReloadAllMonsterItems;
        /// 对 MonDefList 中每个怪物重新执行 FrmDB.LoadMonItems(Name, Itemlist)；
        /// 【事实】返回值被忽略，文件不存在时 LoadMonItems 会把列表清空。
        /// </summary>
        public void ReloadAllMonsterItems()
        {
            for (int i = 0; i < MonDefList.Count; i++)
            {
                var pm = (TMonsterInfo)MonDefList[i];
                var ilist = pm.ItemList;
                Forms.TFrmDB.LoadMonItems(pm.Name.Value, ref ilist);
                pm.ItemList = ilist;
                MonDefList[i] = pm;
            }
        }

        // ------------------------------------------------------------------
        // ApplyMonsterAbility（UsrEngn.pas 558）
        // ------------------------------------------------------------------
        public void ApplyMonsterAbility(TCreature cret, string monname)
        {
            var found = GetMonsterInfo(monname);
            if (!found.HasValue) return;
            var pm = found.Value;

            cret.RaceServer = pm.Race;
            cret.RaceImage = pm.RaceImg;
            cret.Appearance = pm.Appr;
            cret.Abil.Level = pm.Level;
            cret.LifeAttrib = pm.LifeAttrib;
            cret.CoolEye = pm.CoolEye;
            cret.FightExp = pm.Exp;
            cret.Abil.HP = pm.HP;
            cret.Abil.MaxHP = pm.HP;
            cret.Abil.MP = pm.MP;
            cret.Abil.MaxMP = pm.MP;
            cret.Abil.AC = MakeWord(pm.AC, pm.AC);
            cret.Abil.MAC = MakeWord(pm.MAC, pm.MAC);
            cret.Abil.DC = MakeWord(pm.DC, pm.MaxDC);
            cret.Abil.MC = MakeWord(pm.MC, pm.MC);
            cret.Abil.SC = MakeWord(pm.SC, pm.SC);
            cret.SpeedPoint = pm.Speed;
            cret.AccuracyPoint = pm.Hit;

            cret.NextWalkTime = pm.WalkSpeed;
            cret.WalkStep = pm.WalkStep;
            cret.WalkWaitTime = pm.WalkWait;
            cret.NextHitTime = pm.AttackSpeed;
        }

        // ------------------------------------------------------------------
        // MonGetRandomItems（UsrEngn.pas 664）
        // 【事实】名字等于「金」的掉落项转成金币：Gold += Count div 2 + Random(Count)
        // ------------------------------------------------------------------
        public int MonGetRandomItems(TCreature mon)
        {
            var owner = GetMonsterInfo(mon.UserName.Value);
            var list = owner.HasValue ? owner.Value.ItemList : null;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var pmi = (TMonItemInfo)list[i];
                    if (pmi.SelPoint >= Random(pmi.MaxPoint))
                    {
                        if (DelphiString.CompareText(pmi.ItemName.Value, ITEM_GOLD) == 0)
                        {
                            mon.Gold += (pmi.Count / 2) + Random(pmi.Count);
                        }
                        else
                        {
                            string iname = pmi.ItemName.Value;

                            bool ok = false;
                            TUserItem item = default;
                            if (Globals.CopyToUserItemFromName != null)
                                ok = Globals.CopyToUserItemFromName(iname, ref item);

                            if (ok)
                            {
                                var pu = new TUserItemRef(item);
                                pu.Value.Dura = unchecked((ushort)Round((pu.Value.DuraMax / 100.0) * (20 + Random(80))));

                                var pstd = Globals.GetStdItem?.Invoke(pu.Value.Index);

                                // 隨機加屬性（1/10）
                                if (Random(10) == 0)
                                    Globals.RandomUpgradeItem(pu);

                                if (pstd != null)
                                {
                                    int sm = pstd.Value.StdMode;
                                    if (sm == 15 || sm == 19 || sm == 20 || sm == 21 || sm == 22 ||
                                        sm == 23 || sm == 24 || sm == 26 || sm == 52 || sm == 53 || sm == 54)
                                    {
                                        int sh = pstd.Value.Shape;
                                        if (sh == RING_OF_UNKNOWN || sh == BRACELET_OF_UNKNOWN || sh == HELMET_OF_UNKNOWN)
                                            Globals.RandomSetUnknownItem(pu);
                                    }
                                }

                                mon.ItemList.Add(pu);
                            }
                        }
                    }
                }
            }
            // [DBG-BUTCH] 临时诊断：挖肉链路复现后清除
            try
            {
                if (mon.BoAnimal)
                {
                    Globals.MainOutMessage($"[DBG-BUTCH] make {mon.UserName.Value} race={mon.RaceServer} template={(owner.HasValue ? "hit" : "MISS")} bag={mon.ItemList.Count}");
                    foreach (var it in mon.ItemList)
                    {
                        var pu = (TUserItemRef)it;
                        Globals.MainOutMessage($"[DBG-BUTCH]   made idx={pu.Value.Index} name={Globals.GetStdItemName(pu.Value.Index)}");
                    }
                }
            }
            catch { }
            return 1;
        }

        // ------------------------------------------------------------------
        // AddCreature（UsrEngn.pas 733）
        // 【事实】按 Race 分派到具体怪物类；原文 case 无 else 分支，
        //         未列出的 Race 使 cret 保持 nil 并返回 NULL（不抛异常）。
        // ------------------------------------------------------------------
        public TCreature AddCreature(string map, int x, int y, int race, string monname)
        {
            TCreature cret = null;
            var env = Globals.GrobalEnvir.GetEnvir(map);
            if (env == null) return null;

            switch (race)
            {
                case RC_DOORGUARD:
                    cret = new TSuperGuard();
                    break;

                case RC_TRAINER:
                    cret = new TTrainer();
                    cret.RaceServer = RC_TRAINER;
                    break;

                case RC_MONSTER:
                    cret = new TMonster();
                    break;

                case RC_ANIMAL + 1:              // 雞
                    cret = new TMonster();
                    cret.BoAnimal = true;
                    cret.MeatQuality = 3000 + Random(3500);
                    cret.BodyLeathery = 50;
                    break;

                case RC_DEER:                    // 鹿（1/30 是快鹿 TChickenDeer）
                    if (Random(30) == 0)
                    {
                        cret = new TChickenDeer();
                        cret.BoAnimal = true;
                        cret.MeatQuality = 10000 + Random(20000);
                        cret.BodyLeathery = 150;
                    }
                    else
                    {
                        cret = new TMonster();
                        cret.BoAnimal = true;
                        cret.MeatQuality = 8000 + Random(8000);
                        cret.BodyLeathery = 150;
                    }
                    break;

                case RC_WOLF:
                    cret = new TATMonster();
                    cret.BoAnimal = true;
                    cret.MeatQuality = 8000 + Random(8000);
                    cret.BodyLeathery = 150;
                    break;

                case RC_OMA:
                    cret = new TATMonster();
                    break;

                case RC_BLACKPIG:
                    cret = new TATMonster();
                    if (Random(2) == 0) cret.BoFearFire = true;
                    break;

                case RC_NOBLEPIGKING:            // 貴族豬王
                    cret = new TATMonster();
                    break;

                // ---- ObjMon.pas ----
                case RC_SPITSPIDER:
                    cret = new TSpitSpider();
                    break;

                case RC_SLOWMONSTER:
                    cret = new TSlowATMonster();
                    break;

                case RC_SCORPION:
                    cret = new TScorpion();
                    break;

                case RC_SKELETON:
                    cret = new TATMonster();
                    break;

                case RC_DUALAXESKELETON:
                    cret = new TDualAxeMonster();
                    break;

                case RC_ARCHERMON:
                    cret = new TArcherMonster();
                    break;

                case RC_THORNDARK:
                    cret = new TThornDarkMonster();
                    break;

                case RC_HEAVYAXESKELETON:
                    cret = new TATMonster();
                    break;

                case RC_KNIGHTSKELETON:
                    cret = new TATMonster();
                    break;

                case RC_BIGKUDEKI:
                    cret = new TGasAttackMonster();
                    break;

                case RC_COWMON:
                    cret = new TCowMonster();
                    if (Random(2) == 0) cret.BoFearFire = true;
                    break;

                case RC_MAGCOWFACEMON:
                    cret = new TMagCowMonster();
                    break;

                case RC_COWFACEKINGMON:
                    cret = new TCowKingMonster();
                    break;

                case RC_LIGHTINGZOMBI:
                    cret = new TLightingZombi();
                    break;

                case RC_DIGOUTZOMBI:
                    cret = new TDigOutZombi();
                    if (Random(2) == 0) cret.BoFearFire = true;
                    break;

                case RC_ZILKINZOMBI:
                    cret = new TZilKinZombi();
                    if (Random(4) == 0) cret.BoFearFire = true;
                    break;

                case RC_WHITESKELETON:
                    cret = new TWhiteSkeleton();
                    break;

                case RC_SCULTUREMON:
                    cret = new TScultureMonster();
                    cret.BoFearFire = true;
                    break;

                case RC_SCULKING:
                    cret = new TScultureKingMonster();
                    break;

                case RC_SCULKING_2:
                    cret = new TScultureKingMonster();
                    ((TScultureKingMonster)cret).BoCallFollower = false;
                    break;

                case RC_GASMOTH:
                    cret = new TGasMothMonster();
                    break;

                case RC_DUNG:
                    cret = new TGasDungMonster();
                    break;

                case RC_HIGHRISKSPIDER:
                    cret = new THighRiskSpider();
                    break;

                case RC_BIGPOISIONSPIDER:
                    cret = new TBigPoisionSpider();
                    break;

                case RC_BLACKSNAKEKING:
                    cret = new TDoubleCriticalMonster();
                    break;

                case RC_FEATHERKINGOFKING:
                    cret = new TDoubleCriticalMonster();
                    break;

                case RC_SKELETONKING:
                    cret = new TSkeletonKingMonster();
                    break;

                case RC_TOXICGHOST:
                    cret = new TGasAttackMonster();
                    break;

                case RC_SKELETONSOLDIER:
                    cret = new TSkeletonSoldier();
                    break;

                case RC_BANYAGUARD:
                    cret = new TBanyaGuardMonster();
                    break;

                case RC_DEADCOWKING:
                    cret = new TDeadCowKingMonster();
                    break;

                case RC_ELFMON:
                    cret = new TElfMonster();
                    break;

                case RC_ELFWARRIORMON:
                    cret = new TElfWarriorMonster();
                    break;

                // ---- ObjMon2.pas ----
                case RC_KILLINGHERB:             // 钻地类
                    cret = new TStickMonster();
                    break;

                case RC_BEEQUEEN:                // 蜂后
                    cret = new TBeeQueen();
                    break;

                case RC_CENTIPEDEKING:           // 蜈蚣王
                    cret = new TCentipedeKingMonster();
                    break;

                case RC_BIGHEARTMON:             // 大心脏
                    cret = new TBigHeartMonster();
                    break;

                case RC_BAMTREE:                 // 被砍树
                    cret = new TBamTreeMonster();
                    break;

                case RC_SPIDERHOUSEMON:          // 蜘蛛巢
                    cret = new TSpiderHouseMonster();
                    break;

                case RC_EXPLOSIONSPIDER:         // 自爆蜘蛛
                    cret = new TExplosionSpider();
                    break;

                case RC_CASTLEDOOR:              // 城堡大门
                    cret = new TCastleDoor();
                    break;

                case RC_WALL:                    // 城墙
                    cret = new TWallStructure();
                    break;

                case RC_ARCHERGUARD:             // 弓箭守卫
                    cret = new TArcherGuard();
                    break;

                case RC_ARCHERPOLICE:            // 弓箭刑警
                    cret = new TArcherPolice();
                    break;

                case RC_SOCCERBALL:              // 足球
                    cret = new TSoccerBall();
                    break;

                default:
                    // 【事实】原文 case 没有 else：未知 race 时 cret 保持 nil，
                    // 末尾 `Result := cret` 直接返回 NULL（调用方自行跳过）。
                    break;
            }

            if (cret != null)
            {
                ApplyMonsterAbility(cret, monname);
                cret.PEnvir = env;
                cret.MapName.Value = map;
                cret.CX = x;
                cret.CY = y;
                cret.Dir = unchecked((byte)Random(8));
                cret.UserName.Value = monname;
                cret.WAbil = cret.Abil;

                // 藍腳 杭 犬伏
                if (Random(100) < cret.CoolEye)
                    cret.BoViewFixedHide = true;

                MonGetRandomItems(cret);

                cret.Initialize();
                if (cret.ErrorOnInit)
                {
                    // 站不上去：沿路挪动最多 30 次，找不到位置就放弃这只怪
                    bool outofrange = false;
                    int stepx = cret.PEnvir.MapWidth < 50 ? 2 : 3;
                    int edge;
                    if (cret.PEnvir.MapHeight < 250)
                        edge = cret.PEnvir.MapHeight < 30 ? 2 : 20;
                    else
                        edge = 50;

                    for (int i = 0; i <= 30; i++)
                    {
                        if (!cret.PEnvir.CanWalk(cret.CX, cret.CY, true))
                        {
                            if (cret.CX < cret.PEnvir.MapWidth - edge - 1)
                                cret.CX += stepx;
                            else
                            {
                                cret.CX = edge + Random(cret.PEnvir.MapWidth / 2);
                                if (cret.CY < cret.PEnvir.MapHeight - edge - 1)
                                    cret.CY += stepx;
                                else
                                    cret.CY = edge + Random(cret.PEnvir.MapHeight / 2);
                            }
                        }
                        else
                        {
                            outofrange = cret.PEnvir.AddToMap(cret.CX, cret.CY, (byte)OS_MOVINGOBJECT, cret) != null;
                            break;
                        }
                    }

                    if (!outofrange)
                        cret = null;
                }
            }

            return cret;
        }

        // ------------------------------------------------------------------
        // AddCreatureSysop（UsrEngn.pas 1072）
        // ------------------------------------------------------------------
        public TCreature AddCreatureSysop(string map, int x, int y, string monname)
        {
            int race = GetMonRace(monname);
            var cret = AddCreature(map, x, y, race, monname);
            if (cret != null)
            {
                // 【原文】n := MonList.Count-1; if n<0 then n:=0; MonList[n].Mons.Add(cret)
                int n = MonList.Count - 1;
                if (n < 0) n = 0;
                ((TZenInfo)MonList[n]).Mons.Add(cret);
            }
            return cret;
        }
    }
}
