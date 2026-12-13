using System;
using System.Collections.Generic;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjBase.pas 9578-10086、10298-10473、10750-10786：TUserHuman 的 GM 命令处理函数。
    ///
    /// 行会/城堡相关命令（CmdCreateGuild / CmdDeleteGuild / CmdChangeUserCastleOwner /
    /// CmdOpenCloseUserCastleMainDoor 等）已随 ObjGuild/ 移植并入本文件；
    /// 第二批 GM 命令见 TUserHuman.Cmd2.cs。
    /// </summary>
    public partial class TUserHuman
    {
        private static readonly string MSG_CANT_FIND_TAIL = Globals.Zh("无法寻找。");   // 無法尋找。
        private static readonly string MSG_SUMMON_FAIL = Globals.Zh("召唤失败");                   // 召喚失敗
        private static readonly string MSG_NO_MISSION = Globals.Zh("没有指定任务"); // 沒有指定任務
        private static readonly string MSG_CMD_ERROR_XY = Globals.Zh("命令错误： X Y 怪物 数量"); // 命令錯誤： X Y 怪物 數量
        private static readonly string MSG_MINUTE = Globals.Zh("分");                                                             // 分
        private static readonly string MSG_BAN_TEXT = Globals.Zh("禁止聊天") + " + ";               // 禁止聊天 +
        private static readonly string MSG_QUEST_BEGIN = Globals.Zh(" (开始)");                          //  (開始)
        private static readonly string MSG_QUEST_READY = Globals.Zh(" (准备)");                          //  (準備)
        private static readonly string MSG_QUEST_END = Globals.Zh(" (结束)");                            //  (結束)
        private static readonly string MSG_QUEST_DOING = Globals.Zh(" (进行)");                          //  (進行)
        private static readonly string MSG_QUEST_TODO = Globals.Zh(" (未完)");                           //  (未完)

        // ------------------------------------------------------------------
        // 技能 / PK / 职业 / 性别（9583-9629）
        // ------------------------------------------------------------------

        public void CmdMakeOtherChangeSkillLevel(string who, string magname, byte lv)
        {
            var hum = Globals.UserEngine.GetUserHuman(who);
            if (hum != null) hum.ChangeSkillLevel(magname, lv);
            else SysMsg(who + MSG_CANT_FIND_TAIL, 0);
        }

        public void CmdDeletePKPoint(string whostr)
        {
            var hum = Globals.UserEngine.GetUserHuman(whostr);
            if (hum != null)
            {
                hum.PlayerKillingPoint = 0;
                hum.ChangeNameColor();
                SysMsg(whostr + " : PK point = 0.", 1);
            }
            else
                SysMsg(whostr + MSG_CANT_FIND_TAIL, 0);
        }

        public void CmdSendPKPoint(string whostr)
        {
            var hum = Globals.UserEngine.GetUserHuman(whostr);
            if (hum != null)
                SysMsg(whostr + " PK point = " + DelphiString.IntToStr(hum.PlayerKillingPoint), 1);
            else
                SysMsg(whostr + MSG_CANT_FIND_TAIL, 0);
        }

        // 字节取自原文 ObjBase.pas:9620/9621（戰=BE D4、魔=C5 5D）
        private static readonly string JOB_WARRIOR = Globals.Zh("战士");   // 戰士
        private static readonly string JOB_WIZARD = Globals.Zh("魔法师"); // 魔法師
        private static readonly string JOB_TAOIST = Globals.Zh("道士");   // 道士
        private static readonly string MSG_MISSION_TARGET = Globals.Zh("：Attack target"); // ：Attack target
        private static readonly string MSG_COUNT_UNIT = Globals.Zh("只");             // 隻

        public void CmdChangeJob(string jobname)
        {
            if (DelphiString.CompareText(jobname, JOB_WARRIOR) == 0) Job = 0;
            if (DelphiString.CompareText(jobname, JOB_WIZARD) == 0) Job = 1;
            if (DelphiString.CompareText(jobname, JOB_TAOIST) == 0) Job = 2;
        }

        public void CmdChangeSex()
        {
            if (Sex == 0) Sex = 1;
            else Sex = 0;
        }

        // ------------------------------------------------------------------
        // 刷怪（9631-9713）
        // ------------------------------------------------------------------

        public void CmdCallMakeMonster(string monname, string param)
        {
            int count = _MIN(100, Str_ToInt(param, 1));
            Globals.GetFrontPosition(this, out int nx, out int ny);
            for (int i = 0; i < count; i++)
                Globals.UserEngine.AddCreatureSysop(MapName.Value, nx, ny, monname);
        }

        public void CmdCallMakeSlaveMonster(string monname, string param, byte momlv)
        {
            int count = Str_ToInt(param, 1);
            if (momlv > 7) momlv = 0;
            for (int i = 0; i < count; i++)
            {
                if (SlaveList.Count >= 20) continue;
                Globals.GetFrontPosition(this, out int nx, out int ny);
                var cret = Globals.UserEngine.AddCreatureSysop(MapName.Value, nx, ny, monname);
                if (cret != null)
                {
                    cret.Master = this;
                    cret.MasterRoyaltyTime = GetTickCount() + 24u * 60 * 60 * 1000;
                    cret.SlaveMakeLevel = 3;
                    cret.SlaveExpLevel = momlv;
                    cret.UserNameChanged();
                    cret.RecalcAbilitys();
                    SlaveList.Add(cret);
                }
            }
        }

        public void CmdMissionSetting(string xstr, string ystr)
        {
            if (xstr == "")
            {
                BoSysHasMission = false;
                SysMsg("Mission Failed", 1);
            }
            else
            {
                int xx = Str_ToInt(xstr, 0);
                int yy = Str_ToInt(ystr, 0);
                BoSysHasMission = true;
                SysMission_Map = MapName.Value;
                SysMission_X = xx;
                SysMission_Y = yy;
                SysMsg("Mission" + MSG_MISSION_TARGET + MapName.Value + " " +
                       DelphiString.IntToStr(xx) + ":" + DelphiString.IntToStr(yy), 1);
            }
        }

        public void CmdCallMakeMonsterXY(string xstr, string ystr, string monname, string countstr)
        {
            if (!BoSysHasMission)
            {
                SysMsg(MSG_NO_MISSION, 0);
                return;
            }
            int count = _MIN(500, Str_ToInt(countstr, 0));
            int xx = Str_ToInt(xstr, 0);
            int yy = Str_ToInt(ystr, 0);
            var penv = Globals.GetEnvir(SysMission_Map);
            if (penv != null && count > 0 && xx > 0 && yy > 0)
            {
                for (int i = 0; i < count; i++)
                {
                    var cret = Globals.UserEngine.AddCreatureSysop(SysMission_Map, xx, yy, monname);
                    if (cret != null && BoSysHasMission)
                    {
                        cret.BoHasMission = true;
                        cret.Mission_X = SysMission_X;
                        cret.Mission_Y = SysMission_Y;
                    }
                }
                SysMsg(SysMission_Map + " " + DelphiString.IntToStr(xx) + ":" + DelphiString.IntToStr(yy) +
                       " => " + monname + " " + DelphiString.IntToStr(count) + MSG_COUNT_UNIT, 1);
            }
            else
                SysMsg(MSG_CMD_ERROR_XY, 0);
        }

        // ------------------------------------------------------------------
        // 移动 / 冲锋（9882-9902）
        // ------------------------------------------------------------------

        public void CmdFreeSpaceMove(string map, string xstr, string ystr)
        {
            var pev = Globals.GetEnvir(map);
            if (pev != null)
            {
                int x = Str_ToInt(xstr, 0);
                int y = Str_ToInt(ystr, 0);
                if (pev.CanWalk(x, y, true)) SpaceMove(map, x, y, 0);
                else SysMsg("Fail", 0);
            }
            else
                SysMsg("Fail", 0);
        }

        public void CmdRushAttack()
        {
            CharRushRush(Dir, 3);
        }

        // ------------------------------------------------------------------
        // 行会：退会 / 结盟 / 解除结盟（Guild.pas + ObjBase.pas 10736、14508-14576）
        // ------------------------------------------------------------------

        private static readonly string MSG_QUIT_GUILD = Globals.Zh("退出");   // 退出
        private static readonly string MSG_CANT_QUIT = Globals.Zh("取消");   // 取消
        private static readonly string MSG_ALLY_OK =
            Globals.Zh("公会已经和您的公会结盟完成。"); // 公會已經和您的公會結盟完成。
        private static readonly string MSG_BREAKALLY_OK =
            Globals.Zh("公会已经和您的公会解除结盟完成。"); // 公會已經和您的公會解除結盟完成。
        private static readonly string MSG_BREAKALLY_NOTIFY =
            Globals.Zh("公会解除了与您的公会的结盟。"); // 公會解除了與您的公會的結盟。

        /// <summary>GuildSecession（ObjBase.pas 10736）：会长（GuildRank=1）不能退会。</summary>
        public void GuildSecession()
        {
            if (MyGuild != null && GuildRank > 1)
            {
                var g = (TGuild)MyGuild;
                if (g.IsMember(UserName.Value))
                {
                    if (g.DelMember(UserName.Value))
                    {
                        Globals.SendInterMsg(ISM_RELOADGUILD, Globals.ServerIndex, g.GuildName);
                        MyGuild = null;
                        GuildRankChanged(0, "");
                        SysMsg(MSG_QUIT_GUILD, 1);
                    }
                }
            }
            else
                SysMsg(MSG_CANT_QUIT, 0);
        }

        /// <summary>ServerGetGuildMakeAlly（ObjBase.pas 14508）。</summary>
        public void ServerGetGuildMakeAlly()
        {
            int error = -1;
            var hum = GetFrontCret() as TUserHuman;
            if (hum != null && hum.RaceServer == RC_USERHUMAN)
            {
                if (ReferenceEquals(hum.GetFrontCret(), this))
                {
                    var tg = (TGuild)hum.MyGuild;
                    if (tg.AllowAllyGuild)
                    {
                        if (IsGuildMaster() && hum.IsGuildMaster())
                        {
                            var mg = (TGuild)MyGuild;
                            if (mg.CanAlly(tg) && tg.CanAlly(mg))
                            {
                                mg.MakeAllyGuild(tg);
                                tg.MakeAllyGuild(mg);
                                mg.GuildMsg(tg.GuildName + MSG_ALLY_OK);
                                tg.GuildMsg(mg.GuildName + MSG_ALLY_OK);
                                mg.MemberNameChanged();
                                tg.MemberNameChanged();
                                Globals.SendInterMsg(ISM_RELOADGUILD, Globals.ServerIndex, mg.GuildName);
                                Globals.SendInterMsg(ISM_RELOADGUILD, Globals.ServerIndex, tg.GuildName);
                                error = 0;
                            }
                            else error = -2;   // 同盟条件不足
                        }
                        else error = -3;       // 双方都必须为会长
                    }
                    else error = -4;           // 对方未开启同盟
                }
            }
            if (error == 0) SendDefMessage(SM_GUILDMAKEALLY_OK, 0, 0, 0, 0, "");
            else SendDefMessage(SM_GUILDMAKEALLY_FAIL, error, 0, 0, 0, "");
        }

        /// <summary>ServerGetGuildBreakAlly（ObjBase.pas 14548）。</summary>
        public void ServerGetGuildBreakAlly(string gname)
        {
            int error = -1;
            if (IsGuildMaster())
            {
                var aguild = Globals.GuildMan.GetGuild(gname);
                if (aguild != null)
                {
                    var mg = (TGuild)MyGuild;
                    if (mg.IsAllyGuild(aguild))
                    {
                        mg.BreakAlly(aguild);
                        aguild.BreakAlly(mg);
                        mg.GuildMsg(aguild.GuildName + MSG_BREAKALLY_OK);
                        aguild.GuildMsg(mg.GuildName + MSG_BREAKALLY_NOTIFY);
                        mg.MemberNameChanged();
                        aguild.MemberNameChanged();
                        Globals.SendInterMsg(ISM_RELOADGUILD, Globals.ServerIndex, mg.GuildName);
                        Globals.SendInterMsg(ISM_RELOADGUILD, Globals.ServerIndex, aguild.GuildName);
                        error = 0;
                    }
                    else error = -2;   // 不是同盟
                }
                else error = -3;       // 查无此会
            }
            if (error == 0) SendDefMessage(SM_GUILDBREAKALLY_OK, 0, 0, 0, 0, "");
            else SendDefMessage(SM_GUILDBREAKALLY_FAIL, error, 0, 0, 0, "");
        }

        // ------------------------------------------------------------------
        // 行会管理 / 城堡（10127-10371、10413-10424）
        // ------------------------------------------------------------------

        private static readonly string MSG_MAIN_SERVER_ONLY =
            Globals.Zh("这个命令只能使用在主伺服器上。"); // 這個命令只能使用在主伺服器上。
        private static readonly string MSG_ADD_GUILD = Globals.Zh("增加公会");     // 增加公會
        private static readonly string MSG_GUILD_MASTER_RANK = Globals.Zh("公会领袖"); // 公會領袖
        private static readonly string MSG_CREATE_GUILD_FAIL =
            Globals.Zh("新公会创立失败");               // 新公會創立失敗
        private static readonly string MSG_DEL_GUILD = Globals.Zh("删除公会");     // 刪除公會
        private static readonly string MSG_DEL_GUILD_FAIL =
            Globals.Zh("公会删除失败");                          // 公會刪除失敗
        private static readonly string MSG_GUILD_UPDATED =
            Globals.Zh("：公会更新完成。"); // ：公會更新完成。
        private static readonly string MSG_RELOAD_ALL_GUILD =
            Globals.Zh("重新读取所有公会讯息。"); // 重新讀取所有公會訊息。
        private static readonly string MSG_CASTLE_LORD_ONLY =
            Globals.Zh("此命令只有沙巴克的领主才可以使用。"); // 此命令只有沙巴克的領主才可以使用。
        private static readonly string MSG_CASTLE_LORD = Globals.Zh("沙巴克的领主："); // 沙巴克的領主：
        private static readonly string MSG_BECOME = Globals.Zh("已变成");                       // 已變成
        private static readonly string MSG_GUILD_NOTFOUND =
            Globals.Zh("找不到指定的公会。"); // 找不到指定的公會。

        public void CmdCreateGuild(string gname, string mastername)
        {
            if (Globals.ServerIndex != 0)
            {
                SysMsg(MSG_MAIN_SERVER_ONLY, 0);
                return;
            }
            bool flag = false;
            var hum = Globals.UserEngine.GetUserHuman(mastername);
            if (hum != null)
            {
                if (Globals.GuildMan.GetGuildFromMemberName(mastername) == null)
                {
                    if (Globals.GuildMan.AddGuild(gname, mastername))
                    {
                        Globals.SendInterMsg(ISM_ADDGUILD, Globals.ServerIndex, gname + "/" + mastername);
                        SysMsg(MSG_ADD_GUILD + gname + " " + MSG_GUILD_MASTER_RANK + ":" + mastername, 0);
                        flag = true;
                    }
                }
                // 【原文】用 hum（目标玩家）重新绑定行会，却把 MemberLogin 的返回值赋给 hum.GuildRankName
                hum.MyGuild = Globals.GuildMan.GetGuildFromMemberName(hum.UserName.Value);
                if (hum.MyGuild != null)
                {
                    int rank;
                    hum.GuildRankName = ((TGuild)hum.MyGuild).MemberLogin(this, out rank);
                }
            }
            if (!flag)
                SysMsg(MSG_CREATE_GUILD_FAIL, 0);
        }

        public void CmdDeleteGuild(string gname)
        {
            if (Globals.ServerIndex != 0)
            {
                SysMsg(MSG_MAIN_SERVER_ONLY, 0);
                return;
            }
            if (Globals.GuildMan.DelGuild(gname))
            {
                Globals.SendInterMsg(ISM_DELGUILD, Globals.ServerIndex, gname);
                SysMsg(MSG_DEL_GUILD + gname, 0);
            }
            else SysMsg(MSG_DEL_GUILD_FAIL, 0);
        }

        public void CmdReloadGuild(string gname)
        {
            if (Globals.ServerIndex == 0)
            {
                var g = Globals.GuildMan.GetGuild(gname);
                if (g != null)
                {
                    g.LoadGuild();
                    SysMsg(gname + MSG_GUILD_UPDATED, 0);
                    Globals.SendInterMsg(ISM_RELOADGUILD, Globals.ServerIndex, gname);
                }
            }
            else
                SysMsg(MSG_MAIN_SERVER_ONLY, 0);
        }

        public void CmdReloadGuildAll(string gname)
        {
            Globals.GuildMan.ClearGuildList();
            Globals.GuildMan.LoadGuildList();
            SysMsg(MSG_RELOAD_ALL_GUILD, 1);
        }

        /// <summary>CmdOpenCloseUserCastleMainDoor（10413）：原文里「開啟/關閉」两个分支都是空实现。</summary>
        public void CmdOpenCloseUserCastleMainDoor(string cmdstr)
        {
            if (IsGuildMaster() && ReferenceEquals(MyGuild, Globals.UserCastle.OwnerGuild))
            {
                if (DelphiString.CompareText(cmdstr, CMD_CASTLE_DOOR_OPEN) == 0)
                {
                    // 【原文】空
                }
                if (DelphiString.CompareText(cmdstr, CMD_CASTLE_DOOR_CLOSE) == 0)
                {
                    // 【原文】空
                }
            }
            else
                SysMsg(MSG_CASTLE_LORD_ONLY, 0);
        }

        private static readonly string CMD_CASTLE_DOOR_OPEN = Globals.Zh("开启");   // 開啟
        private static readonly string CMD_CASTLE_DOOR_CLOSE = Globals.Zh("关闭");  // 關閉

        /// <summary>CmdChangeUserCastleOwner（10347）。</summary>
        public void CmdChangeUserCastleOwner(string gldname, bool pass)
        {
            var guild = Globals.GuildMan.GetGuild(gldname);
            if (guild != null)
            {
                Globals.AddUserLog("27\t" + Globals.UserCastle.OwnerGuildName + "\t" + "0\t" + "0\t" +
                                   gldname + "\t" + UserName.Value + "\t" + "0\t" + "1\t" + "0");
                Globals.UserCastle.ChangeCastleOwner(guild);
                if (pass)
                    Globals.SendInterMsg(ISM_CHANGECASTLEOWNER, Globals.ServerIndex, gldname);
                SysMsg(MSG_CASTLE_LORD + gldname + MSG_BECOME, 1);
            }
            else
                SysMsg(gldname + MSG_GUILD_NOTFOUND, 0);
        }

        // ------------------------------------------------------------------
        // 收物 / 召人 / 重连 / 踢人 / 传送（9954-10069）
        // ------------------------------------------------------------------

        public void CmdEraseItem(string itmname, string countstr)
        {
            int count = Str_ToInt(countstr, 1);
            for (int k = 1; k <= count; k++)
            {
                for (int i = 0; i < ItemList.Count; i++)
                {
                    var pu = (TUserItemRef)ItemList[i];
                    if (DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), itmname) == 0)
                    {
                        Globals.AddUserLog("6\t" +
                            MapName.Value + "\t" +
                            DelphiString.IntToStr(CX) + "\t" +
                            DelphiString.IntToStr(CY) + "\t" +
                            UserName.Value + "\t" +
                            Globals.GetStdItemName(pu.Value.Index) + "\t" +
                            DelphiString.IntToStr(pu.Value.MakeIndex) + "\t" +
                            "1\t" + "0");
                        SendDelItem(pu.Value);
                        ItemList.Delete(i);
                        break;
                    }
                }
            }
        }

        public void CmdRecallMan(string man)
        {
            var hum = Globals.UserEngine.GetUserHuman(man);
            if (hum != null)
            {
                if (Globals.GetFrontPosition(this, out int nx, out int ny))
                {
                    if (hum.GetRecallPosition(nx, ny, 3, out int dx, out int dy))
                    {
                        hum.SendRefMsg(RM_SPACEMOVE_HIDE, 0, 0, 0, 0, "");
                        hum.SpaceMove(MapName.Value, dx, dy, 0);
                    }
                }
                else
                    SysMsg(MSG_SUMMON_FAIL, 0);
            }
            else
                SysMsg(man + MSG_CANT_FIND_TAIL, 0);
        }

        public void CmdReconnection(string saddr, string sport)
        {
            if (saddr != "" && sport != "")
                SendMsg(this, RM_RECONNECT, 0, 0, 0, 0, saddr + "/" + sport);
        }

        public void CmdKickUser(string uname)
        {
            var hum = Globals.UserEngine.GetUserHuman(uname);
            if (hum != null) hum.UserRequestClose = true;
        }

        public void CmdTingUser(string uname)
        {
            var hum = Globals.UserEngine.GetUserHuman(uname);
            if (hum != null) hum.RandomSpaceMove(hum.HomeMap.Value, 0);
            else SysMsg(uname + MSG_CANT_FIND_TAIL, 0);
        }

        public void CmdTingRangeUser(string uname, string rangestr)
        {
            var hum = Globals.UserEngine.GetUserHuman(uname);
            int range = _MIN(Str_ToInt(rangestr, 2), 10);
            if (hum != null)
            {
                var ulist = new TList();
                Globals.GetAreaUsers(hum.PEnvir, hum.CX, hum.CY, range, ulist);
                for (int i = 0; i < ulist.Count; i++)
                {
                    var h = (TUserHuman)ulist[i];
                    h.RandomSpaceMove(h.HomeMap.Value, 0);
                }
            }
            else
                SysMsg(uname + MSG_CANT_FIND_TAIL, 0);
        }

        // ------------------------------------------------------------------
        // 删技能（10071-10086）
        // ------------------------------------------------------------------

        public void CmdEraseMagic(string magname)
        {
            for (int i = MagicList.Count - 1; i >= 0; i--)
            {
                var pum = (TUserMagic)MagicList[i];
                if (DelphiString.CompareText(pum.pDef.Value.MagicName.Value, magname) == 0)
                {
                    SendDelMagic(pum);
                    MagicList.Delete(i);
                    break;
                }
            }
            RecalcAbilitys();
        }

        public void CmdThisManEraseMagic(string whostr, string magname)
        {
            var hum = Globals.UserEngine.GetUserHuman(whostr);
            if (hum != null) hum.CmdEraseMagic(magname);
            else SysMsg(whostr + MSG_CANT_FIND_TAIL, 0);
        }

        // ------------------------------------------------------------------
        // 等级信息（10298-10346）
        // ------------------------------------------------------------------

        public string GetLevelInfoString(TCreature cret)
        {
            return cret.UserName.Value +
                   " Map" + cret.MapName.Value +
                   " X" + DelphiString.IntToStr(cret.CX) +
                   " Y" + DelphiString.IntToStr(cret.CY) +
                   " Lv" + DelphiString.IntToStr(cret.Abil.Level) +
                   " Exp" + DelphiString.IntToStr((int)cret.Abil.Exp) +
                   " HP" + DelphiString.IntToStr(cret.WAbil.HP) + "/" + DelphiString.IntToStr(cret.WAbil.MaxHP) +
                   " MP" + DelphiString.IntToStr(cret.WAbil.MP) + "/" + DelphiString.IntToStr(cret.WAbil.MaxMP) +
                   " DC" + DelphiString.IntToStr(LoByte(cret.WAbil.DC)) + "-" + DelphiString.IntToStr(HiByte(cret.WAbil.DC)) +
                   " MC" + DelphiString.IntToStr(LoByte(cret.WAbil.MC)) + "-" + DelphiString.IntToStr(HiByte(cret.WAbil.MC)) +
                   " SC" + DelphiString.IntToStr(LoByte(cret.WAbil.SC)) + "-" + DelphiString.IntToStr(HiByte(cret.WAbil.SC)) +
                   " AC" + DelphiString.IntToStr(LoByte(cret.WAbil.AC)) + "-" + DelphiString.IntToStr(HiByte(cret.WAbil.AC)) +
                   " MAC" + DelphiString.IntToStr(LoByte(cret.WAbil.MAC)) + "-" + DelphiString.IntToStr(HiByte(cret.WAbil.MAC)) +
                   " Hit" + DelphiString.IntToStr(cret.AccuracyPoint) +
                   " Spd" + DelphiString.IntToStr(cret.SpeedPoint) +
                   " HitSpeed" + DelphiString.IntToStr(cret.HitSpeed) +
                   " Holy" + DelphiString.IntToStr(cret.AddAbil.UndeadPower);
        }

        public void CmdSendUserLevelInfos(string whostr)
        {
            var hum = Globals.UserEngine.GetUserHuman(whostr);
            if (hum != null) SysMsg(GetLevelInfoString(hum), 1);
            else SysMsg(whostr + MSG_CANT_FIND_TAIL, 0);
        }

        public void CmdSendMonsterLevelInfos()
        {
            var list = new TList();
            PEnvir.GetCreatureInRange(CX, CY, 2, true, list);
            for (int i = 0; i < list.Count; i++)
                SysMsg(GetLevelInfoString((TCreature)list[i]), 1);
        }

        // ------------------------------------------------------------------
        // 禁言表（10428-10473）
        // ------------------------------------------------------------------

        public void CmdAddShutUpList(string whostr, string minstr, bool pass)
        {
            int amin = Str_ToInt(minstr, 5);
            if (whostr != "")
            {
                int idx = Globals.ShutUpList.IndexOf(whostr);
                if (idx >= 0)
                    Globals.ShutUpList.Objects[idx] = (int)Globals.ShutUpList.Objects[idx] + amin * 60 * 1000;
                else
                    Globals.ShutUpList.AddObject(whostr, (int)Globals.GetCurrentTime() + amin * 60 * 1000);
                if (pass)
                    Globals.SendInterMsg(ISM_CHATPROHIBITION, Globals.ServerIndex, whostr + "/" + DelphiString.IntToStr(amin));
                SysMsg(whostr + MSG_BAN_TEXT + DelphiString.IntToStr(amin) + "min", 1);
            }
            else
                SysMsg(whostr + MSG_CANT_FIND_TAIL, 0);
        }

        public void CmdDelShutUpList(string whostr, bool pass)
        {
            int idx = Globals.ShutUpList.IndexOf(whostr);
            if (idx >= 0)
            {
                Globals.ShutUpList.Delete(idx);
                var hum = Globals.UserEngine.GetUserHuman(whostr);
                if (hum != null) hum.SysMsg("Released from chatting", 1);
                if (pass)
                    Globals.SendInterMsg(ISM_CHATPROHIBITIONCANCEL, Globals.ServerIndex, whostr);
                SysMsg(whostr + " " + "", 1);
            }
            else
                SysMsg(whostr + MSG_CANT_FIND_TAIL, 0);
        }

        public void CmdSendShutUpList()
        {
            for (int i = 0; i < Globals.ShutUpList.Count; i++)
            {
                int left = ((int)Globals.ShutUpList.Objects[i] - (int)Globals.GetCurrentTime()) / 60000;
                SysMsg(Globals.ShutUpList[i] + " " + DelphiString.IntToStr(left) + MSG_MINUTE, 1);
            }
        }

        // ------------------------------------------------------------------
        // 任务日记（10750-10786）
        // ------------------------------------------------------------------

        public void CmdSendTestQuestDiary(int unitnum)
        {
            var diary = Globals.QuestDiaryList;
            if (unitnum == 0)
            {
                for (int i = 0; i < diary.Count; i++)
                {
                    var list = diary[i];
                    if (list == null || list.Count == 0) continue;
                    string str;
                    if (GetQuestOpenIndexMark(i + 1) == 1) str = MSG_QUEST_BEGIN;
                    else str = MSG_QUEST_READY;
                    if (GetQuestFinIndexMark(i + 1) == 1) str = str + MSG_QUEST_END;
                    else str = str + MSG_QUEST_DOING;
                    SysMsg("[" + DelphiString.IntToStr(list[0].Index) + "] " + list[0].Title + str, 1);
                }
            }
            else
            {
                unitnum = unitnum - 1;
                if (unitnum < diary.Count)
                {
                    var list = diary[unitnum];
                    if (list != null)
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            var pqdd = list[i];
                            string str = GetQuestMark(pqdd.Index) == 1 ? MSG_QUEST_END : MSG_QUEST_TODO;
                            SysMsg("[" + DelphiString.IntToStr(pqdd.Index) + "] " + pqdd.Title + str, 2);
                            for (int k = 0; k < pqdd.SList.Count; k++)
                                SysMsg(pqdd.SList[k], 1);
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // RCmdUserChangeGoldOk（ObjBase.pas 9857）：离线改金币成功的回执。
        // 【事实】流水格式 `14/13 \t 地图 \t X \t Y \t 角色 \t 金幣 \t 数量 \t 1 \t 操作者`；
        //         igold 为负时转成正数并以 13（刪減）记账。
        // ------------------------------------------------------------------
        public void RCmdUserChangeGoldOk(string whostr, int igold)
        {
            string cmdstr;
            string msgstr;
            if (igold > 0)
            {
                cmdstr = "14\t";   // 絲蹺_（增加）
                msgstr = Globals.Zh("增加完成");  // 增加完成
            }
            else
            {
                cmdstr = "13\t";   // 絲餉_（刪減）
                msgstr = Globals.Zh("删减完成");  // 刪減完成
                igold = -igold;
            }

            SysMsg(whostr + Globals.Zh("的金币") +    // 的金幣
                   DelphiString.IntToStr(igold) +
                   Globals.Zh("金币") + msgstr, 1);              // 金幣

            Globals.AddUserLog(cmdstr +
                               MapName.Value + "\t" +
                               DelphiString.IntToStr(CX) + "\t" +
                               DelphiString.IntToStr(CY) + "\t" +
                               UserName.Value + "\t" +
                               Globals.Zh("金币") + "\t" +       // 金幣
                               DelphiString.IntToStr(igold) + "\t" +
                               "1\t" +
                               whostr);
        }
    }
}
