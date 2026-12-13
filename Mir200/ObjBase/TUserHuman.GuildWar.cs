using System;
using Mir200.Common;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TUserHuman
    {
        // ------------------------------------------------------------------
        // GuildDeclareWar（ObjBase.pas 10097）：行会领袖向目标行会宣战。
        // 【事实】只在主服（ServerIndex=0）生效；双方互相登记成功后广播
        //         ISM_RELOADGUILD；若对方反向登记失败，把己方登记的开始时间清零。
        // ------------------------------------------------------------------
        public void GuildDeclareWar(string gname)
        {
            if (IsGuildMaster())
            {
                if (Globals.ServerIndex != 0)
                {
                    SysMsg(TGuildOfficial.MSG_ONLY_MAIN_SERVER, 0);
                    return;
                }

                var guild = Globals.GuildMan.GetGuild(gname);
                if (guild != null)
                {
                    bool flag = false;
                    var pgw = ((TGuild)MyGuild).DeclareGuildWar(guild);
                    if (pgw != null)
                    {
                        if (guild.DeclareGuildWar((TGuild)MyGuild) == null)
                            pgw.WarStartTime = 0;
                        else
                            flag = true;
                    }
                    if (flag)
                    {
                        Globals.UserEngine.SendInterMsg(ISM_RELOADGUILD, Globals.ServerIndex,
                                                        ((TGuild)MyGuild).GuildName);
                        Globals.UserEngine.SendInterMsg(ISM_RELOADGUILD, Globals.ServerIndex, gname);
                    }
                }
                else
                    SysMsg(gname + TGuildOfficial.MSG_GUILD_NOT_FOUND_SUFFIX, 0);
            }
            else
                SysMsg(TGuildOfficial.MSG_ONLY_GUILDMASTER, 0);
        }
    }
}
