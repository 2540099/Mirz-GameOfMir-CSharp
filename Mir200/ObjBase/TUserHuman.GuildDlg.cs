using System;
using System.Text;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjBase.pas 14328-14576：行会对话框 / 成员管理（CM_GUILD* 9 个命令的服务端处理）。
    /// `ServerGetGuildMakeAlly` / `ServerGetGuildBreakAlly` 已在 TUserHuman.Cmd.cs（6ab），
    /// 本文件补齐其余 7 个。
    /// </summary>
    public partial class TUserHuman
    {
        private static readonly string MSG_JOIN_GUILD_DENIED =
            Globals.Zh("您拒绝加入公会。 [允许命令为@加入公会] ");
            // 您拒絕加入公會。 [允許命令為@加入公會]
        private static readonly string MSG_GUILD_CANCELLED =
            Globals.Zh("公会已经被取消了。");   // 公會已經被取消了。

        /// <summary>
        /// procedure TUserHuman.ServerGetOpenGuildDlg（14328）：
        /// 打包 `行会名\r 空格\r 会长标志\r &lt;Notice&gt;… &lt;KillGuilds&gt;… &lt;AllyGuilds&gt;…`，
        /// 每段超过 5000 字符即停止追加（原文 Length 判的是字节）。
        /// </summary>
        public void ServerGetOpenGuildDlg()
        {
            if (MyGuild != null)
            {
                var g = (TGuild)MyGuild;
                var data = new StringBuilder();

                data.Append(g.GuildName).Append('\r');
                data.Append(' ').Append('\r');            // 【原文】第二行固定为一个空格
                data.Append(GuildRank == 1 ? '1' : '0').Append('\r');   // 1 会长 / 0 非会长

                data.Append("<Notice>").Append('\r');
                for (int i = 0; i < g.NoticeList.Count; i++)
                {
                    if (data.Length > 5000) break;
                    data.Append(g.NoticeList[i]).Append('\r');
                }

                data.Append("<KillGuilds>").Append('\r');
                for (int i = 0; i < g.KillGuilds.Count; i++)
                {
                    if (data.Length > 5000) break;
                    data.Append(g.KillGuilds[i]).Append('\r');
                }

                data.Append("<AllyGuilds>").Append('\r');
                for (int i = 0; i < g.AllyGuilds.Count; i++)
                {
                    if (data.Length > 5000) break;
                    data.Append(g.AllyGuilds[i]).Append('\r');
                }

                Def = MakeDefaultMsg((ushort)SM_OPENGUILDDLG, 0, 0, 0, 1);
                SendSocket(Def, EDCode.EncodeString(data.ToString()));
            }
            else
                SendDefMessage(SM_OPENGUILDDLG_FAIL, 0, 0, 0, 0, "");
        }

        /// <summary>procedure TUserHuman.ServerGetGuildHome（14364）：直接复用 OpenGuildDlg。</summary>
        public void ServerGetGuildHome()
        {
            ServerGetOpenGuildDlg();
        }

        /// <summary>
        /// procedure TUserHuman.ServerGetGuildMemberList（14369）：
        /// 每个职级输出 `#等级/*职称/成员/成员/…`，超 5000 字符停止追加成员。
        /// 【事实】原文无门会时直接不回复。
        /// </summary>
        public void ServerGetGuildMemberList()
        {
            if (MyGuild != null)
            {
                var g = (TGuild)MyGuild;
                var data = new StringBuilder();

                for (int i = 0; i < g.MemberList.Count; i++)
                {
                    var pgrank = (TGuildRank)g.MemberList[i];
                    data.Append('#').Append(DelphiString.IntToStr(pgrank.Rank))
                        .Append("/*").Append(pgrank.RankName).Append('/');

                    for (int k = 0; k < pgrank.MemList.Count; k++)
                    {
                        if (data.Length > 5000) break;
                        data.Append(pgrank.MemList[k]).Append('/');
                    }
                }

                Def = MakeDefaultMsg((ushort)SM_SENDGUILDMEMBERLIST, 0, 0, 0, 1);
                SendSocket(Def, EDCode.EncodeString(data.ToString()));
            }
        }

        /// <summary>
        /// procedure TUserHuman.ServerGetGuildAddMember（14391）：
        /// 会长必须面对目标、目标开启「加入公會」、目标无行会、人数未满。
        /// 错误码：1 非会长 / 2 对象无效或未面对 / 3 已在会 / 4 人数满或已有行会 / 5 对方拒绝。
        /// </summary>
        public void ServerGetGuildAddMember(string who)
        {
            int error = 1;   // 不是会长
            if (IsGuildMaster())
            {
                var hum = Globals.UserEngine.GetUserHuman(who);
                if (hum != null)
                {
                    if (ReferenceEquals(hum.GetFrontCret(), this))
                    {
                        if (hum.AllowEnterGuild)
                        {
                            var g = (TGuild)MyGuild;
                            if (!g.IsMember(who))
                            {
                                if (hum.MyGuild == null && g.MemberList.Count < MAXGUILDMEMBER)
                                {
                                    g.AddMember(hum);
                                    Globals.SendInterMsg(ISM_RELOADGUILD, Globals.ServerIndex, g.GuildName);

                                    // 【事实】MemberLogin 的 GuildRank 是 var 参数
                                    hum.MyGuild = MyGuild;
                                    hum.GuildRankName = g.MemberLogin(hum, out hum.GuildRank);
                                    error = 0;
                                }
                                else
                                    error = 4;
                            }
                            else
                                error = 3;
                        }
                        else
                        {
                            error = 5;
                            hum.SysMsg(MSG_JOIN_GUILD_DENIED, 0);
                        }
                    }
                    else
                        error = 2;
                }
                else
                    error = 2;
            }

            if (error == 0) SendDefMessage(SM_GUILDADDMEMBER_OK, 0, 0, 0, 0, "");
            else SendDefMessage(SM_GUILDADDMEMBER_FAIL, error, 0, 0, 0, "");
        }

        /// <summary>
        /// procedure TUserHuman.ServerGetGuildDelMember（14431）：
        /// 删除普通成员；若删除的是自己（会长），则整个行会解散。
        /// 错误码：1 非会长 / 2 查无此人 / 3 会长自己（走解散）/ 4 删除失败。
        /// </summary>
        public void ServerGetGuildDelMember(string who)
        {
            int error = 1;
            if (IsGuildMaster())
            {
                var g = (TGuild)MyGuild;
                if (g.IsMember(who))
                {
                    if (!string.Equals(UserName.Value, who, StringComparison.Ordinal))
                    {
                        if (g.DelMember(who))
                        {
                            var hum = Globals.UserEngine.GetUserHuman(who);
                            if (hum != null)
                            {
                                hum.MyGuild = null;
                                hum.GuildRankChanged(0, "");
                            }
                            Globals.SendInterMsg(ISM_RELOADGUILD, Globals.ServerIndex, g.GuildName);
                            error = 0;
                        }
                        else
                            error = 4;
                    }
                    else
                    {
                        error = 3;
                        string gname = g.GuildName;
                        if (g.DelGuildMaster(who))
                        {
                            Globals.GuildMan.DelGuild(gname);
                            Globals.SendInterMsg(ISM_DELGUILD, Globals.ServerIndex, gname);
                            MyGuild = null;
                            GuildRankChanged(0, "");
                            SysMsg("\"" + gname + MSG_GUILD_CANCELLED, 0);
                            error = 0;
                        }
                    }
                }
                else
                    error = 2;
            }

            if (error == 0) SendDefMessage(SM_GUILDDELMEMBER_OK, 0, 0, 0, 0, "");
            else SendDefMessage(SM_GUILDDELMEMBER_FAIL, error, 0, 0, 0, "");
        }

        /// <summary>
        /// procedure TUserHuman.ServerGetGuildUpdateNotice（14471）：
        /// 只有会长（GuildRank = 1）可以改公告；按 \r 拆分后整体替换。
        /// </summary>
        public void ServerGetGuildUpdateNotice(string body)
        {
            if (MyGuild == null) return;
            if (GuildRank != 1) return;

            var g = (TGuild)MyGuild;
            g.NoticeList.Clear();

            while (true)
            {
                if (body == "") break;
                body = GetValidStr3(body, out string data, new[] { '\r' });
                g.NoticeList.Add(data);
            }

            g.SaveGuild();
            Globals.SendInterMsg(ISM_RELOADGUILD, Globals.ServerIndex, g.GuildName);

            ServerGetOpenGuildDlg();
        }

        /// <summary>
        /// procedure TUserHuman.ServerGetGuildUpdateRanks（14491）：
        /// 成功回成员列表；error &lt;= -2 回失败包；-1（内容未变）不回复。
        /// </summary>
        public void ServerGetGuildUpdateRanks(string body)
        {
            if (MyGuild == null) return;
            if (GuildRank != 1) return;

            var g = (TGuild)MyGuild;
            int error = g.UpdateGuildRankStr(body);
            if (error == 0)
            {
                Globals.SendInterMsg(ISM_RELOADGUILD, Globals.ServerIndex, g.GuildName);
                ServerGetGuildMemberList();
            }
            else if (error <= -2)
                SendDefMessage(SM_GUILDRANKUPDATE_FAIL, error, 0, 0, 0, "");
        }
    }
}
