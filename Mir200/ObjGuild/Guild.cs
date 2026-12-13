using System;
using System.IO;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>Guild.pas TGuildRank。原文以 PTGuildRank 指针存入 TList，故用 class。</summary>
    public class TGuildRank
    {
        public int Rank;
        public string RankName = "";
        public TStringList MemList = new TStringList();     // Objects[i] = 在线的 TUserHuman（离线为 null）
    }

    /// <summary>Guild.pas TGuildWarInfo（PTGuildWarInfo 指针语义）。</summary>
    public class TGuildWarInfo
    {
        public TGuild WarGuild;
        public uint WarStartTime;
        public uint WarRemain;
    }

    /// <summary>
    /// Guild.pas 154-917：TGuild。
    /// 文件格式：`公會公告` / `敵對公會` / `結盟公會` / `公會成員` 四段，
    /// 段内以 `+` 起头，成员段用 `#等级 职称` 分组。
    /// </summary>
    public class TGuild
    {
        public const int DEFRANK = 99;

        internal static readonly string S_NOTICE = Globals.Zh("公会公告");   // 公會公告
        internal static readonly string S_KILL = Globals.Zh("敌对公会");       // 敵對公會
        internal static readonly string S_ALLY = Globals.Zh("结盟公会");       // 結盟公會
        internal static readonly string S_MEMBER = Globals.Zh("公会成员");     // 公會成員
        internal static readonly string S_MASTER_RANK = Globals.Zh("公会领袖"); // 公會領袖
        internal static readonly string S_MEMBER_RANK = Globals.Zh("公会成员"); // 公會成員
        internal static readonly string S_WAR_CONTINUE =
            Globals.Zh("公会战争将持续三个小时。"); // 公會戰爭將持續三個小時。
        internal static readonly string S_WAR_START =
            Globals.Zh("公会战争开始(三个小时) "); // 公會戰爭開始(三個小時)
        internal static readonly string S_WAR_END = Globals.Zh("公会战争结束");   // 公會戰爭結束
        internal static readonly string S_SAVE_ERR = Globals.Zh("存档错误……");   // 存檔錯誤……
        internal static readonly string S_LOAD_ERR = Globals.Zh("读取发生错误。"); // 讀取發生錯誤。
        internal static readonly string S_READ = Globals.Zh("读取");                                                          // 讀取
        internal static readonly string S_GUILD_COUNT = Globals.Zh("个公会情报。");  // 個公會情報。

        public string GuildName = "";
        public TStringList NoticeList = new TStringList();
        public TStringList KillGuilds = new TStringList();      // Objects[i] = TGuildWarInfo
        public TStringList AllyGuilds = new TStringList();      // Objects[i] = TGuild
        public TList MemberList = new TList();                  // of TGuildRank
        public int MatchPoint;
        public bool BoStartGuildFight;
        public TStringList FightMemberList = new TStringList(); // Objects[i] = 打包的 (dead|win<<16)
        public bool AllowAllyGuild;

        private uint guildsavetime;
        private bool dosave;

        public TGuild(string gname)
        {
            GuildName = gname;
        }

        private void FreeMemberList()
        {
            MemberList.Clear();     // 原文逐个 Free MemList/Dispose pgrank，C# 交给 GC
        }

        public bool LoadGuild() => LoadGuildFile(GuildName + ".txt");

        public bool LoadGuildFile(string flname)
        {
            bool Result = false;
            TGuildRank pgrank = null;
            string path = Globals.GuildDir + flname;

            if (File.Exists(Compat.Ansi.RealPath(path)))
            {
                FreeMemberList();
                NoticeList.Clear();
                KillGuilds.Clear();
                AllyGuilds.Clear();
                int step = 0;
                int rank = 0;
                string rankname = "";

                var strlist = new TStringList();
                strlist.LoadFromFile(path);
                for (int i = 0; i < strlist.Count; i++)
                {
                    string str = strlist[i];
                    if (str == "") continue;
                    if (str[0] == ';') continue;

                    if (str[0] != '+')
                    {
                        if (str == S_NOTICE) step = 1;
                        if (str == S_KILL) step = 2;
                        if (str == S_ALLY) step = 3;
                        if (str == S_MEMBER) step = 4;
                        if (str[0] == '#')
                        {
                            str = DelphiString.Copy(str, 2, str.Length - 1);
                            str = GetValidStr3(str, out string data, new[] { ',', ' ' });
                            rank = Str_ToInt(data, 0);
                            rankname = DelphiString.Trim(str);
                            pgrank = null;
                        }
                    }
                    else
                    {
                        str = DelphiString.Copy(str, 2, str.Length - 1);
                        switch (step)
                        {
                            case 1:
                                NoticeList.Add(str);
                                break;
                            case 2:
                                while (str != "")
                                {
                                    str = GetValidStr3(str, out string data, new[] { ',', ' ' });
                                    str = GetValidStr3(str, out string rtstr, new[] { ',', ' ' });
                                    if (data != "")
                                    {
                                        var pgw = new TGuildWarInfo();
                                        pgw.WarGuild = Globals.GuildMan.GetGuild(data);
                                        if (pgw.WarGuild != null)
                                        {
                                            pgw.WarStartTime = GetTickCount();
                                            pgw.WarRemain = (uint)Str_ToInt(DelphiString.Trim(rtstr), 0);
                                            KillGuilds.AddObject(pgw.WarGuild.GuildName, pgw);
                                        }
                                    }
                                    else
                                        break;
                                }
                                break;
                            case 3:
                                while (str != "")
                                {
                                    str = GetValidStr3(str, out string data, new[] { ',', ' ' });
                                    if (data != "")
                                    {
                                        var aguild = Globals.GuildMan.GetGuild(data);
                                        if (aguild != null)
                                            AllyGuilds.AddObject(data, aguild);
                                    }
                                    else
                                        break;
                                }
                                break;
                            case 4:
                                if (rank > 0 && rankname != "")
                                {
                                    if (pgrank == null)
                                    {
                                        pgrank = new TGuildRank { Rank = rank, RankName = rankname };
                                        MemberList.Add(pgrank);
                                    }
                                    while (str != "")
                                    {
                                        str = GetValidStr3(str, out string data, new[] { ',', ' ' });
                                        if (data != "") pgrank.MemList.Add(data);
                                        else break;
                                    }
                                }
                                break;
                        }
                    }
                }
                Result = true;
            }
            return Result;
        }

        public void BackupGuild(string flname)
        {
            var strlist = new TStringList();

            strlist.Add(S_NOTICE);
            for (int i = 0; i < NoticeList.Count; i++)
                strlist.Add("+" + NoticeList[i]);
            strlist.Add(" ");

            strlist.Add(S_KILL);
            for (int i = 0; i < KillGuilds.Count; i++)
            {
                var pgw = (TGuildWarInfo)KillGuilds.Objects[i];
                uint remain = pgw.WarRemain - (GetTickCount() - pgw.WarStartTime);
                if (remain > 0)
                    strlist.Add("+" + KillGuilds[i] + " " + DelphiString.IntToStr((int)remain));
            }
            strlist.Add(" ");

            strlist.Add(S_ALLY);
            for (int i = 0; i < AllyGuilds.Count; i++)
                strlist.Add("+" + AllyGuilds[i]);
            strlist.Add(" ");

            strlist.Add(S_MEMBER);
            for (int i = 0; i < MemberList.Count; i++)
            {
                var pgr = (TGuildRank)MemberList[i];
                strlist.Add("#" + DelphiString.IntToStr(pgr.Rank) + " " + pgr.RankName);
                for (int k = 0; k < pgr.MemList.Count; k++)
                    strlist.Add("+" + pgr.MemList[k]);
            }

            try { strlist.SaveToFile(flname); }
            catch { Globals.MainOutMessage(flname + S_SAVE_ERR); }
        }

        public void SaveGuild()
        {
            if (Globals.ServerIndex == 0)
                BackupGuild(Globals.GuildDir + GuildName + ".txt");
            else
                BackupGuild(Globals.GuildDir + GuildName + "." + DelphiString.IntToStr(Globals.ServerIndex));
        }

        public void GuildInfoChange()
        {
            dosave = true;
            guildsavetime = GetTickCount();
            SaveGuild();
        }

        public void CheckSave()
        {
            if (dosave)
            {
                if (GetTickCount() - guildsavetime > 30 * 1000)
                {
                    dosave = false;
                    SaveGuild();
                }
            }
        }

        public bool IsMember(string who)
        {
            CheckSave();
            for (int i = 0; i < MemberList.Count; i++)
            {
                var pgrank = (TGuildRank)MemberList[i];
                for (int k = 0; k < pgrank.MemList.Count; k++)
                    if (pgrank.MemList[k] == who) return true;
            }
            return false;
        }

        public string MemberLogin(object who, out int grank)
        {
            grank = 0;
            string Result = "";
            for (int i = 0; i < MemberList.Count; i++)
            {
                var pgrank = (TGuildRank)MemberList[i];
                for (int k = 0; k < pgrank.MemList.Count; k++)
                {
                    if (pgrank.MemList[k] == ((TCreature)who).UserName.Value)
                    {
                        pgrank.MemList.Objects[k] = who;
                        grank = pgrank.Rank;
                        Result = pgrank.RankName;
                        var hum = (TUserHuman)who;
                        hum.UserNameChanged();
                        hum.SendMsg(hum, RM_CHANGEGUILDNAME, 0, 0, 0, 0, "");
                        return Result;
                    }
                }
            }
            return Result;
        }

        public string GetGuildMaster()
        {
            string Result = "";
            if (MemberList.Count > 0)
            {
                var r = (TGuildRank)MemberList[0];
                if (r.MemList.Count > 0) Result = r.MemList[0];
            }
            return Result;
        }

        public bool AddGuildMaster(string who)
        {
            if (MemberList.Count == 0)
            {
                var pgrank = new TGuildRank { Rank = 1, RankName = S_MASTER_RANK };
                pgrank.MemList.Add(who);
                MemberList.Add(pgrank);
                SaveGuild();
            }
            return true;
        }

        public bool DelGuildMaster(string who)
        {
            bool Result = false;
            if (MemberList.Count == 1)
            {
                var pgrank = (TGuildRank)MemberList[0];
                if (pgrank.MemList.Count == 1 && pgrank.MemList[0] == who)
                {
                    BreakGuild();
                    Result = true;
                }
            }
            return Result;
        }

        public void BreakGuild()
        {
            if (Globals.ServerIndex == 0)
                BackupGuild(Globals.GuildDir + GuildName + "." + DelphiString.IntToStr((int)Globals.GetCurrentTime()) + ".bak");

            for (int i = 0; i < MemberList.Count; i++)
            {
                var pgrank = (TGuildRank)MemberList[i];
                for (int k = 0; k < pgrank.MemList.Count; k++)
                {
                    var hum = pgrank.MemList.Objects[k] as TUserHuman;
                    if (hum != null)
                    {
                        hum.MyGuild = null;
                        hum.GuildRankChanged(0, "");
                    }
                }
            }
            MemberList.Clear();
            NoticeList.Clear();
            KillGuilds.Clear();
            AllyGuilds.Clear();

            SaveGuild();
        }

        public bool AddMember(TCreature who)
        {
            TGuildRank drank = null;
            for (int i = 0; i < MemberList.Count; i++)
            {
                var pgrank = (TGuildRank)MemberList[i];
                if (pgrank.Rank == DEFRANK) { drank = pgrank; break; }
            }
            if (drank == null)
            {
                drank = new TGuildRank { Rank = DEFRANK, RankName = S_MEMBER_RANK };
                MemberList.Add(drank);
            }
            drank.MemList.AddObject(who.UserName.Value, who);
            GuildInfoChange();
            return true;
        }

        public bool DelMember(string who)
        {
            bool done = false;
            for (int i = 0; i < MemberList.Count && !done; i++)
            {
                var pgrank = (TGuildRank)MemberList[i];
                for (int k = 0; k < pgrank.MemList.Count; k++)
                {
                    if (pgrank.MemList[k] == who)
                    {
                        pgrank.MemList.Delete(k);
                        done = true;
                        break;
                    }
                }
            }
            if (done) GuildInfoChange();
            return done;
        }

        public void MemberLogout(object who)
        {
            CheckSave();
            for (int i = 0; i < MemberList.Count; i++)
            {
                var pgrank = (TGuildRank)MemberList[i];
                for (int k = 0; k < pgrank.MemList.Count; k++)
                {
                    if (ReferenceEquals(pgrank.MemList.Objects[k], who))
                    {
                        pgrank.MemList.Objects[k] = null;
                        return;
                    }
                }
            }
        }

        public void MemberNameChanged()
        {
            for (int i = 0; i < MemberList.Count; i++)
            {
                var prank = (TGuildRank)MemberList[i];
                for (int k = 0; k < prank.MemList.Count; k++)
                {
                    if (prank.MemList.Objects[k] != null)
                        ((TUserHuman)prank.MemList.Objects[k]).UserNameChanged();
                }
            }
        }

        public void GuildMsg(string str)
        {
            for (int i = 0; i < MemberList.Count; i++)
            {
                var prank = (TGuildRank)MemberList[i];
                for (int k = 0; k < prank.MemList.Count; k++)
                {
                    if (prank.MemList.Objects[k] is TUserHuman hum && hum.BoHearGuildMsg)
                        hum.SendMsg(hum, RM_GUILDMESSAGE, 0, 0, 0, 0, str);
                }
            }
        }

        /// <summary>
        /// UpdateGuildRankStr（Guild.pas 554）：解析客户端上交的「#等级 职称\r每人…」文本。
        /// 返回 0 成功；-1 完全相同；-2~-7 各类校验失败。
        /// </summary>
        public int UpdateGuildRankStr(string rankstr)
        {
            int Result = -1;
            var nmembs = new TList();
            TGuildRank pgr = null;

            while (true)
            {
                if (rankstr == "") break;
                rankstr = GetValidStr3(rankstr, out string data, new[] { '\r' });
                data = DelphiString.Trim(data);
                if (data != "")
                {
                    if (data[0] == '#')
                    {
                        data = DelphiString.Copy(data, 2, data.Length - 1);
                        data = GetValidStr3(data, out string s1, new[] { ' ', '<' });
                        data = GetValidStr3(data, out string s2, new[] { '<', '>' });
                        if (pgr != null) nmembs.Add(pgr);
                        pgr = new TGuildRank
                        {
                            Rank = Str_ToInt(s1, 99),
                            RankName = DelphiString.Trim(s2)
                        };
                    }
                    else
                    {
                        if (pgr != null)
                        {
                            for (int i = 0; i < 9; i++)
                            {
                                if (data == "") break;
                                data = GetValidStr3(data, out string mname, new[] { ' ', ',' });
                                if (mname != "") pgr.MemList.Add(mname);
                            }
                        }
                    }
                }
            }
            if (pgr != null) nmembs.Add(pgr);

            // 与旧表完全相同 → -1
            if (MemberList.Count == nmembs.Count)
            {
                bool flag = true;
                for (int i = 0; i < MemberList.Count; i++)
                {
                    var p1 = (TGuildRank)MemberList[i];
                    var p2 = (TGuildRank)nmembs[i];
                    if (p1.Rank == p2.Rank && p1.RankName == p2.RankName && p1.MemList.Count == p2.MemList.Count)
                    {
                        for (int k = 0; k < p1.MemList.Count; k++)
                        {
                            if (p1.MemList[k] != p2.MemList[k]) { flag = false; break; }
                        }
                    }
                    else
                    {
                        flag = false;
                        break;
                    }
                }
                if (flag) return -1;
            }

            // 第一职称必须是 1 级且有名字
            Result = -2;
            if (nmembs.Count > 0)
            {
                var first = (TGuildRank)nmembs[0];
                if (first.Rank == 1)
                    Result = first.RankName != "" ? 0 : -3;
            }

            // 会长必须是 2 人以上（或其中一人不在线可放宽）
            if (Result == 0)
            {
                var first = (TGuildRank)nmembs[0];
                if (first.MemList.Count > 2)
                    Result = -4;
                else if (first.MemList.Count <= 2)
                {
                    int m = first.MemList.Count;
                    for (int i = 0; i < first.MemList.Count; i++)
                    {
                        if (Globals.UserEngine.GetUserHuman(first.MemList[i]) == null) { m--; break; }
                    }
                    if (m <= 0) Result = -5;
                }
            }

            // 旧表成员必须都在新表里，新表成员也必须都在旧表里，且总数一致
            if (Result == 0)
            {
                int oldcount = 0, newcount = 0;
                for (int i = 0; i < MemberList.Count; i++)
                {
                    var p1 = (TGuildRank)MemberList[i];
                    bool flag = true;
                    for (int j = 0; j < p1.MemList.Count; j++)
                    {
                        flag = false;
                        string mname = p1.MemList[j];
                        oldcount++;
                        for (int k = 0; k < nmembs.Count && !flag; k++)
                        {
                            var p2 = (TGuildRank)nmembs[k];
                            for (int m = 0; m < p2.MemList.Count; m++)
                                if (mname == p2.MemList[m]) { flag = true; break; }
                        }
                        if (!flag) { Result = -6; break; }
                    }
                    if (!flag) break;
                }
                if (Result == 0)
                {
                    for (int i = 0; i < nmembs.Count; i++)
                    {
                        var p2 = (TGuildRank)nmembs[i];
                        bool flag = true;
                        for (int j = 0; j < p2.MemList.Count; j++)
                        {
                            flag = false;
                            string mname = p2.MemList[j];
                            newcount++;
                            for (int k = 0; k < MemberList.Count && !flag; k++)
                            {
                                var p1 = (TGuildRank)MemberList[k];
                                for (int m = 0; m < p1.MemList.Count; m++)
                                    if (mname == p1.MemList[m]) { flag = true; break; }
                            }
                            if (!flag) { Result = -6; break; }
                        }
                        if (!flag) break;
                    }
                }
                if (Result == 0 && oldcount != newcount) Result = -6;
            }

            // 职称等级不许重复，且必须在 1..99
            if (Result == 0)
            {
                for (int i = 0; i < nmembs.Count; i++)
                {
                    int m = ((TGuildRank)nmembs[i]).Rank;
                    for (int k = i + 1; k < nmembs.Count; k++)
                    {
                        if (m == ((TGuildRank)nmembs[k]).Rank || m <= 0 || m > 99)
                        {
                            Result = -7;
                            break;
                        }
                    }
                    if (Result != 0) break;
                }
            }

            if (Result == 0)
            {
                MemberList = nmembs;
                for (int i = 0; i < MemberList.Count; i++)
                {
                    var p1 = (TGuildRank)MemberList[i];
                    for (int k = 0; k < p1.MemList.Count; k++)
                    {
                        var hum = Globals.UserEngine.GetUserHuman(p1.MemList[k]);
                        if (hum != null)
                        {
                            p1.MemList.Objects[k] = hum;
                            hum.GuildRankChanged(p1.Rank, p1.RankName);
                        }
                    }
                }
                GuildInfoChange();
            }
            return Result;
        }

        public bool IsHostileGuild(TGuild aguild)
        {
            for (int i = 0; i < KillGuilds.Count; i++)
                if (((TGuildWarInfo)KillGuilds.Objects[i]).WarGuild == aguild) return true;
            return false;
        }

        public TGuildWarInfo DeclareGuildWar(TGuild aguild)
        {
            TGuildWarInfo Result = null;
            if (aguild != null)
            {
                if (!IsAllyGuild(aguild))
                {
                    TGuildWarInfo pgw = null;
                    for (int i = 0; i < KillGuilds.Count; i++)
                    {
                        if (((TGuildWarInfo)KillGuilds.Objects[i]).WarGuild == aguild)
                        {
                            pgw = (TGuildWarInfo)KillGuilds.Objects[i];
                            pgw.WarStartTime = GetTickCount();
                            pgw.WarRemain = 3 * 60 * 60 * 1000;
                            GuildMsg("***" + aguild.GuildName + S_WAR_CONTINUE);
                            break;
                        }
                    }
                    if (pgw == null)
                    {
                        pgw = new TGuildWarInfo
                        {
                            WarGuild = aguild,
                            WarStartTime = GetTickCount(),
                            WarRemain = 3 * 60 * 60 * 1000
                        };
                        KillGuilds.AddObject(aguild.GuildName, pgw);
                        GuildMsg("***" + aguild.GuildName + S_WAR_START);
                    }
                    Result = pgw;
                }
            }
            MemberNameChanged();
            GuildInfoChange();
            return Result;
        }

        public void CanceledGuildWar(TGuild aguild)
        {
            GuildMsg("***" + aguild.GuildName + S_WAR_END);
        }

        public bool IsAllyGuild(TGuild aguild)
        {
            for (int i = 0; i < AllyGuilds.Count; i++)
                if (ReferenceEquals(AllyGuilds.Objects[i], aguild)) return true;
            return false;
        }

        public bool MakeAllyGuild(TGuild aguild)
        {
            for (int i = 0; i < AllyGuilds.Count; i++)
                if (ReferenceEquals(AllyGuilds.Objects[i], aguild)) return false;
            AllyGuilds.AddObject(aguild.GuildName, aguild);
            SaveGuild();
            return false;   // 【原文】Result 从未置 TRUE
        }

        public bool CanAlly(TGuild aguild)
        {
            for (int i = 0; i < KillGuilds.Count; i++)
                if (((TGuildWarInfo)KillGuilds.Objects[i]).WarGuild == aguild) return false;
            return true;
        }

        public bool BreakAlly(TGuild aguild)
        {
            bool Result = false;
            for (int i = 0; i < AllyGuilds.Count; i++)
            {
                if (ReferenceEquals(AllyGuilds.Objects[i], aguild))
                {
                    AllyGuilds.Delete(i);
                    Result = true;
                    break;
                }
            }
            SaveGuild();
            return Result;
        }

        // ---- 行会战积分（Guild.pas 873-917）----

        public void TeamFightStart()
        {
            MatchPoint = 0;
            BoStartGuildFight = true;
            FightMemberList.Clear();
        }

        public void TeamFightEnd() => BoStartGuildFight = false;

        public void TeamFightAdd(string whostr) => FightMemberList.Add(whostr);

        public void TeamFightWhoWinPoint(string whostr, int point)
        {
            if (!BoStartGuildFight) return;
            MatchPoint += point;
            for (int i = 0; i < FightMemberList.Count; i++)
            {
                if (FightMemberList[i] == whostr)
                {
                    int n = FightMemberList.Objects[i] == null ? 0 : (int)FightMemberList.Objects[i];
                    // Loword: 死亡次数, Hiword: 胜利点数
                    FightMemberList.Objects[i] = MakeLong(LoWord(n), HiWord(n) + point);
                }
            }
        }

        public void TeamFightWhoDead(string whostr)
        {
            if (!BoStartGuildFight) return;
            for (int i = 0; i < FightMemberList.Count; i++)
            {
                if (FightMemberList[i] == whostr)
                {
                    int n = FightMemberList.Objects[i] == null ? 0 : (int)FightMemberList.Objects[i];
                    FightMemberList.Objects[i] = MakeLong(LoWord(n) + 1, HiWord(n));
                }
            }
        }
    }

    /// <summary>Guild.pas 924-1074：TGuildManager。</summary>
    public class TGuildManager
    {
        public TList GuildList = new TList();

        public void ClearGuildList() => GuildList.Clear();

        public void LoadGuildList()
        {
            if (File.Exists(Compat.Ansi.RealPath(Globals.GuildFile)))
            {
                var strlist = new TStringList();
                strlist.LoadFromFile(Globals.GuildFile);
                for (int i = 0; i < strlist.Count; i++)
                {
                    string gname = DelphiString.Trim(strlist[i]);
                    if (gname != "")
                        GuildList.Add(new TGuild(gname));
                }
                for (int i = 0; i < GuildList.Count; i++)
                {
                    var g = (TGuild)GuildList[i];
                    if (!g.LoadGuild()) Globals.MainOutMessage(g.GuildName + TGuild.S_LOAD_ERR);
                }
                Globals.MainOutMessage(TGuild.S_READ + DelphiString.IntToStr(GuildList.Count) + TGuild.S_GUILD_COUNT);
            }
            else
                Globals.MainOutMessage("no guild file loaded...");
        }

        public void SaveGuildList()
        {
            if (Globals.ServerIndex == 0)
            {
                var strlist = new TStringList();
                for (int i = 0; i < GuildList.Count; i++)
                    strlist.Add(((TGuild)GuildList[i]).GuildName);
                try { strlist.SaveToFile(Globals.GuildFile); }
                catch { Globals.MainOutMessage(Globals.GuildFile + TGuild.S_SAVE_ERR); }
            }
        }

        public TGuild GetGuild(string gname)
        {
            for (int i = 0; i < GuildList.Count; i++)
            {
                var g = (TGuild)GuildList[i];
                if (g.GuildName == gname) return g;
            }
            return null;
        }

        public TGuild GetGuildFromMemberName(string who)
        {
            for (int i = 0; i < GuildList.Count; i++)
            {
                var g = (TGuild)GuildList[i];
                if (g.IsMember(who)) return g;
            }
            return null;
        }

        public bool AddGuild(string gname, string mastername)
        {
            if (MudUtil.IsValidFileName(gname) && GetGuild(gname) == null)
            {
                var guild = new TGuild(gname);
                guild.AddGuildMaster(mastername);
                GuildList.Add(guild);
                SaveGuildList();
                return true;
            }
            return false;
        }

        public bool DelGuild(string gname)
        {
            for (int i = 0; i < GuildList.Count; i++)
            {
                var g = (TGuild)GuildList[i];
                if (g.GuildName == gname)
                {
                    if (g.MemberList.Count <= 1)
                    {
                        g.BreakGuild();
                        GuildList.Delete(i);
                        SaveGuildList();
                        return true;
                    }
                    break;
                }
            }
            return false;
        }

        public void CheckGuildWarTimeOut()
        {
            for (int i = 0; i < GuildList.Count; i++)
            {
                var g = (TGuild)GuildList[i];
                bool changed = false;
                for (int k = g.KillGuilds.Count - 1; k >= 0; k--)
                {
                    var pgw = (TGuildWarInfo)g.KillGuilds.Objects[k];
                    if (GetTickCount() - pgw.WarStartTime > pgw.WarRemain)
                    {
                        g.CanceledGuildWar(pgw.WarGuild);
                        g.KillGuilds.Delete(k);
                        changed = true;
                    }
                }
                if (changed) g.GuildInfoChange();
            }
        }
    }
}
