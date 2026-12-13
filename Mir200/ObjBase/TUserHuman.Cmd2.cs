using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjBase.pas 9715-10410 / 11780：第二批 GM 命令处理函数（第一批见 TUserHuman.Cmd.cs）。
    /// </summary>
    public partial class TUserHuman
    {
        // ---- Big5 字面量 ----
        private static readonly string MSG_GOLD_SUFFIX = Globals.Zh("的金币");   // 的金幣
        private static readonly string MSG_GOLD_DECREASED = Globals.Zh("被减少");  // 被減少
        private static readonly string MSG_GOLD_INCREASED =
            Globals.Zh("金币被增加。");   // 金幣被增加。
        private static readonly string MSG_IS_ON_SERVER =
            Globals.Zh("是") + "" ;
        private static readonly string MSG_IS_ON_SERVER_SUFFIX =
            Globals.Zh("对方在那台伺服器上。");
            // 是 / 對方在那台伺服器上。
        private static readonly string MSG_LEVEL_ADJUSTED =
            Globals.Zh("[等级调整] ");   // [等級調整]
        private static readonly string MSG_EXP_ADJUSTED =
            Globals.Zh("[经验值调整] "); // [經驗值調整]
        private static readonly string MSG_GUILD_WAR_START =
            Globals.Zh("公会战争已爆发。");   // 公會戰爭已爆發。
        private static readonly string MSG_GUILD_WAR_START_CRY =
            Globals.Zh("– ") + MSG_GUILD_WAR_START;   // – 公會戰爭已爆發。
        private static readonly string MSG_GUILD_JOINED =
            Globals.Zh("–参加的公会：");
            // –參加的公會：
        private static readonly string MSG_GUILD_WAR_END =
            Globals.Zh("公会战争结束");   // 公會戰爭結束
        private static readonly string MSG_GUILD_WAR_SUMMARY =
            Globals.Zh("公会战争总结");   // 公會戰爭總結
        private static readonly string MSG_NOT_THIS_MAP = "this command is not usable on this map!";

        /// <summary>
        /// procedure TUserHuman.CmdMakeItem（9715）。
        /// </summary>
        public void CmdMakeItem(string itmname, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (ItemList.Count >= MAXBAGITEM) break;

                var pu = new TUserItemRef();
                pu.Value = default;
                if (Globals.CopyToUserItemFromName != null &&
                    Globals.CopyToUserItemFromName(itmname, ref pu.Value))
                {
                    var pstd = Globals.UserEngine.GetStdItem(pu.Value.Index);

                    if (pstd != null && pstd.Value.Price >= 15000)
                    {
                        if (!Globals.BoTestServer && UserDegree < UD_SUPERADMIN)
                            return;
                    }

                    if (Random(10) == 0)
                        Globals.RandomUpgradeItem(pu);

                    if (pstd != null)
                    {
                        switch (pstd.Value.StdMode)
                        {
                            case 15:
                            case 19:
                            case 20:
                            case 21:
                            case 22:
                            case 23:
                            case 24:
                            case 26:
                            case 52:
                            case 53:
                            case 54:
                                if (pstd.Value.Shape == RING_OF_UNKNOWN ||
                                    pstd.Value.Shape == BRACELET_OF_UNKNOWN ||
                                    pstd.Value.Shape == HELMET_OF_UNKNOWN)
                                {
                                    Globals.RandomSetUnknownItem(pu);
                                }
                                break;
                        }
                    }

                    ItemList.Add(pu);
                    SendAddItem(pu.Value);

                    if (BoEcho)
                    {
                        Globals.MainOutMessage?.Invoke("MakeItem] " + UserName.Value + " : " + itmname + " " +
                                                       DelphiString.IntToStr(pu.Value.MakeIndex));
                        Globals.AddUserLog("5\t" +
                                           MapName.Value + "\t" +
                                           DelphiString.IntToStr(CX) + "\t" +
                                           DelphiString.IntToStr(CY) + "\t" +
                                           UserName.Value + "\t" +
                                           Globals.GetStdItemName(pu.Value.Index) + "\t" +
                                           DelphiString.IntToStr(pu.Value.MakeIndex) + "\t1\t0");
                    }
                }
                else
                    break;
            }
        }

        /// <summary>procedure TUserHuman.CmdRefineWeapon（9772）：dc+mc+sc &gt; 10 直接拒绝。</summary>
        public void CmdRefineWeapon(int dc, int mc, int sc, int acc)
        {
            if (dc + mc + sc > 10) return;
            if (UseItems[U_WEAPON].Value.Index > 0)
            {
                UseItems[U_WEAPON].Value.Desc[0] = (byte)dc;
                UseItems[U_WEAPON].Value.Desc[1] = (byte)mc;
                UseItems[U_WEAPON].Value.Desc[2] = (byte)sc;
                UseItems[U_WEAPON].Value.Desc[5] = (byte)acc;
                SendUpdateItem(UseItems[U_WEAPON].Value);
                RecalcAbilitys();
                SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
                SendMsg(this, RM_SUBABILITY, 0, 0, 0, 0, "");
            }
        }

        /// <summary>procedure TUserHuman.CmdDeleteUserGold（9787）。</summary>
        public void CmdDeleteUserGold(string whostr, string goldstr)
        {
            var hum = Globals.UserEngine.GetUserHuman(whostr);
            int igold = Str_ToInt(goldstr, 0);
            if (igold <= 0) return;

            if (hum != null)
            {
                if (hum.Gold > igold) hum.Gold -= igold;
                else { igold = hum.Gold; hum.Gold = 0; }
                hum.GoldChanged();
                SysMsg(whostr + MSG_GOLD_SUFFIX + DelphiString.IntToStr(igold) + MSG_GOLD_DECREASED, 1);

                Globals.AddUserLog("13\t" +
                                   MapName.Value + "\t" +
                                   DelphiString.IntToStr(CX) + "\t" +
                                   DelphiString.IntToStr(CY) + "\t" +
                                   UserName.Value + "\t" +
                                   MSG_GOLD_SUFFIX + "\t" +
                                   DelphiString.IntToStr(igold) + "\t1\t" + whostr);
            }
            else
            {
                if (Globals.FindOtherServerUser(whostr, out int svidx))
                    SysMsg(whostr + MSG_IS_ON_SERVER + DelphiString.IntToStr(svidx) + MSG_IS_ON_SERVER_SUFFIX, 1);
                else
                    Globals.FrontEngine?.ChangeUserInfos(UserName.Value, whostr, -igold);
            }
        }

        /// <summary>procedure TUserHuman.CmdAddUserGold（9822）：上限取执行者自己的 AvailableGold。</summary>
        public void CmdAddUserGold(string whostr, string goldstr)
        {
            var hum = Globals.UserEngine.GetUserHuman(whostr);
            int igold = Str_ToInt(goldstr, 0);
            if (igold <= 0) return;

            if (hum != null)
            {
                if (hum.Gold + igold < AvailableGold) hum.Gold += igold;
                else { igold = AvailableGold - hum.Gold; hum.Gold = AvailableGold; }
                hum.GoldChanged();
                SysMsg(whostr + MSG_GOLD_SUFFIX + DelphiString.IntToStr(igold) + MSG_GOLD_INCREASED, 1);

                Globals.AddUserLog("14\t" +
                                   MapName.Value + "\t" +
                                   DelphiString.IntToStr(CX) + "\t" +
                                   DelphiString.IntToStr(CY) + "\t" +
                                   UserName.Value + "\t" +
                                   MSG_GOLD_SUFFIX + "\t" +
                                   DelphiString.IntToStr(igold) + "\t1\t" + whostr);
            }
            else
            {
                if (Globals.FindOtherServerUser(whostr, out int svidx))
                    SysMsg(whostr + MSG_IS_ON_SERVER + DelphiString.IntToStr(svidx) + MSG_IS_ON_SERVER_SUFFIX, 1);
                else
                    Globals.FrontEngine?.ChangeUserInfos(UserName.Value, whostr, igold);
            }
        }

        /// <summary>procedure TUserHuman.CmdManLevelChange（9904）。</summary>
        public void CmdManLevelChange(string man, int level)
        {
            var hum = Globals.UserEngine.GetUserHuman(man);
            if (hum != null)
            {
                Globals.MainOutMessage?.Invoke("ChgLv] " + man + " : " +
                                               DelphiString.IntToStr(hum.Abil.Level) + " -> " +
                                               DelphiString.IntToStr(level) + " by " + UserName.Value);
                int oldlv = hum.Abil.Level;
                hum.ChangeLevel(level);
                hum.HasLevelUp(oldlv);

                Globals.AddUserLog("17\t" + man + "\t" +
                                   DelphiString.IntToStr(oldlv) + "\t" +
                                   DelphiString.IntToStr(level) + "\t" +
                                   UserName.Value + "\t0\t0\t1\t0");
                SysMsg(MSG_LEVEL_ADJUSTED + man + " " + DelphiString.IntToStr(oldlv) +
                       "->" + DelphiString.IntToStr(level), 1);
            }
        }

        /// <summary>procedure TUserHuman.CmdManExpChange（9929）。</summary>
        public void CmdManExpChange(string man, int exp)
        {
            var hum = Globals.UserEngine.GetUserHuman(man);
            if (hum != null)
            {
                Globals.MainOutMessage?.Invoke("ChgExp] " + man + " : " +
                                               DelphiString.IntToStr((int)hum.Abil.Exp) + " -> " +
                                               DelphiString.IntToStr(exp) + " by " + UserName.Value);
                int oldexp = (int)hum.Abil.Exp;
                hum.Abil.Exp = unchecked((uint)exp);
                // 【原文】这里用的是 self.Abil.Level，而不是 hum.Abil.Level
                hum.HasLevelUp(Abil.Level);

                Globals.AddUserLog("18\t" + man + "\t" +
                                   DelphiString.IntToStr(oldexp) + "\t" +
                                   DelphiString.IntToStr(exp) + "\t" +
                                   UserName.Value + "\t0\t0\t1\t0");
                SysMsg(MSG_EXP_ADJUSTED + man + " " + DelphiString.IntToStr(exp), 1);
            }
        }

        /// <summary>procedure TUserHuman.CmdGetGuildMatchPoint（10173）。</summary>
        public void CmdGetGuildMatchPoint(string gname)
        {
            var guild = Globals.GuildMan.GetGuild(gname);
            if (guild != null)
                SysMsg(gname + "'s point : " + DelphiString.IntToStr(guild.MatchPoint), 1);
            else
                SysMsg(gname + " is not valid guild name", 0);
        }

        /// <summary>procedure TUserHuman.CmdStartGuildMatch（10185）。</summary>
        public void CmdStartGuildMatch()
        {
            if (PEnvir.Fight3Zone)
            {
                var ulist = new TList();
                var glist = new TList();
                Globals.UserEngine.GetAreaUsers(PEnvir, CX, CY, 1000, ulist);

                for (int i = 0; i < ulist.Count; i++)
                {
                    var hum = (TUserHuman)ulist[i];
                    if (hum.BoSuperviserMode || hum.BoSysopMode) continue;

                    hum.FightZoneDieCount = 0;
                    if (hum.MyGuild != null)
                    {
                        bool flag = false;
                        for (int k = 0; k < glist.Count; k++)
                        {
                            if (ReferenceEquals(glist[k], hum.MyGuild)) { flag = true; break; }
                        }
                        if (!flag) glist.Add(hum.MyGuild);
                    }
                }

                SysMsg(MSG_GUILD_WAR_START, 1);
                Globals.CryCry(RM_CRY, PEnvir, CX, CY, 10000, MSG_GUILD_WAR_START_CRY);

                string str = "";
                for (int i = 0; i < glist.Count; i++)
                {
                    var g = (TGuild)glist[i];
                    g.TeamFightStart();
                    for (int k = 0; k < ulist.Count; k++)
                    {
                        var hum = (TUserHuman)ulist[k];
                        if (ReferenceEquals(hum.MyGuild, g))
                            g.TeamFightAdd(hum.UserName.Value);
                    }
                    str += g.GuildName + " ";
                }
                Globals.CryCry(RM_CRY, PEnvir, CX, CY, 10000, MSG_GUILD_JOINED + str);
            }
            else
                SysMsg(MSG_NOT_THIS_MAP, 0);
        }

        /// <summary>procedure TUserHuman.CmdEndGuildMatch（10235）。</summary>
        public void CmdEndGuildMatch()
        {
            if (PEnvir.Fight3Zone)
            {
                var ulist = new TList();
                var glist = new TList();
                Globals.UserEngine.GetAreaUsers(PEnvir, CX, CY, 1000, ulist);

                for (int i = 0; i < ulist.Count; i++)
                {
                    var hum = (TUserHuman)ulist[i];
                    if (hum.BoSuperviserMode || hum.BoSysopMode) continue;

                    if (hum.MyGuild != null)
                    {
                        bool flag = false;
                        for (int k = 0; k < glist.Count; k++)
                        {
                            if (ReferenceEquals(glist[k], hum.MyGuild)) { flag = true; break; }
                        }
                        if (!flag) glist.Add(hum.MyGuild);
                    }
                }

                for (int i = 0; i < glist.Count; i++)
                {
                    var g = (TGuild)glist[i];
                    g.TeamFightEnd();
                    Globals.CryCry(RM_CRY, PEnvir, CX, CY, 10000, " -" + g.GuildName + MSG_GUILD_WAR_END);
                }
            }
        }

        /// <summary>procedure TUserHuman.CmdAnnounceGuildMembersMatchPoint（10271）。</summary>
        public void CmdAnnounceGuildMembersMatchPoint(string gname)
        {
            if (PEnvir.Fight3Zone)
            {
                var guild = Globals.GuildMan.GetGuild(gname);
                if (guild != null)
                {
                    Globals.CryCry(RM_CRY, PEnvir, CX, CY, 10000, " -" + gname + MSG_GUILD_WAR_SUMMARY);
                    for (int i = 0; i < guild.FightMemberList.Count; i++)
                    {
                        int n = guild.FightMemberList.Objects[i] is int v ? v : 0;
                        Globals.CryCry(RM_CRY, PEnvir, CX, CY, 10000,
                                       " -" + guild.FightMemberList[i] + " : " +
                                       DelphiString.IntToStr(HiWord(n)) + " point / " +
                                       DelphiString.IntToStr(LoWord(n)) + " dead");
                    }
                    Globals.CryCry(RM_CRY, PEnvir, CX, CY, 10000,
                                   " -[" + guild.GuildName + "] " + DelphiString.IntToStr(guild.MatchPoint));
                    Globals.CryCry(RM_CRY, PEnvir, CX, CY, 10000, "------------------------------------");
                }
            }
            else
                SysMsg(MSG_NOT_THIS_MAP, 0);
        }

        /// <summary>procedure TUserHuman.CmdReloadNpc（10371）。</summary>
        public void CmdReloadNpc(string cmdstr)
        {
            if (DelphiString.CompareText(cmdstr, "all") == 0)
            {
                Forms.TFrmDB.ReloadNpcs();
                Forms.TFrmDB.ReloadMerchants();

                int n = 0;
                for (int i = 0; i < Globals.UserEngine.NpcList.Count; i++)
                {
                    var npc = (TNormNpc)Globals.UserEngine.NpcList[i];
                    npc.ClearNpcInfos();
                    npc.LoadNpcInfos();
                    n++;
                }
                for (int i = 0; i < Globals.UserEngine.MerchantList.Count; i++)
                {
                    var m = (TMerchant)Globals.UserEngine.MerchantList[i];
                    m.ClearMerchantInfos();
                    m.LoadMerchantInfos();
                    n++;
                }
                SysMsg("Reload npc information is successful : " + DelphiString.IntToStr(n), 1);
            }
            else
            {
                var list = new TList();
                Globals.UserEngine.GetNpcXY(PEnvir, CX, CY, 9, list);
                for (int i = 0; i < list.Count; i++)
                {
                    var npc = (TNormNpc)list[i];
                    npc.ClearNpcInfos();
                    npc.LoadNpcInfos();
                    SysMsg(npc.UserName.Value + " is reloaded", 1);
                }
                list.Clear();
                Globals.UserEngine.GetMerchantXY(PEnvir, CX, CY, 9, list);
                for (int i = 0; i < list.Count; i++)
                {
                    var m = (TMerchant)list[i];
                    m.ClearMerchantInfos();
                    m.LoadMerchantInfos();
                    SysMsg(((TNormNpc)list[i]).UserName.Value + " is reloaded", 1);
                }
            }
        }

        /// <summary>procedure TUserHuman.DoStartupQuestNow（11780）：RM_DOSTARTUPQUEST。</summary>
        public void DoStartupQuestNow()
        {
            if (Globals.StartupQuestNpc != null)
                Globals.StartupQuestNpc.UserCall(this);
        }
    }
}
