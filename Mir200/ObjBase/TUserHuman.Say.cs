using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjBase.pas 10792-11738：TUserHuman.Say。
    ///
    /// 本轮移植：管理员密码入口 + **普通聊天路径**（重複发言保护、禁言、密语、
    /// 组队/公会/喊话）+ `@` 开头的 GM/NPC 命令组（按 UD_* 权限分段）。
    /// 未识别的 `@` 命令与原文一致：静默 exit。
    /// </summary>
    public partial class TUserHuman
    {
        // ---- 聊天相关的 Big5 原文 ----
        private static readonly string MSG_CANT_SEND = Globals.Zh("无法发送讯息");          // 無法發送訊息
        private static readonly string MSG_REFUSE_WHISPER = Globals.Zh("拒绝密语");                               // 拒絕密語
        private static readonly string MSG_CANT_FIND = Globals.Zh("无法寻找。");                          // 無法尋找。
        private static readonly string MSG_UNBLOCK_WHISPER = Globals.Zh("  [解除对密语的限制：");
        private static readonly string MSG_BLOCK_WHISPER = Globals.Zh(" [禁止密语：");
        private static readonly string MSG_REPEAT_CHAT = Globals.Zh("[由于您重复发出相同内容，一分钟内将被禁止交谈。]"); // [由於您重複發出相同內容...]
        private static readonly string MSG_CRY_LEVEL = Globals.Zh("喊话只有级别高于8级的玩家才能使用。"); // 喊話只有級別高於8級...
        private static readonly string MSG_CRY_WAIT = Globals.Zh("  秒以后才能再次使用喊话。"); // 秒以後才能再次使用喊話。
        private static readonly string MSG_CANT_USE = Globals.Zh("无法使用");                                   // 無法使用
        private static readonly string MSG_CHAT_BANNED = Globals.Zh("禁止聊天");                                 // 禁止聊天
        private static readonly string MSG_ABUSE_RELOADED = Globals.Zh("重读禁语讯息");           // 重讀禁語訊息
        private static readonly string MSG_RECALL_DENIED = Globals.Zh("拒绝天地合一。");  // 拒絕天地合一。
        private static readonly string MSG_RECALL_WAIT = Globals.Zh("秒后可以使用");             // 秒後可以使用

        // ---- 密语（10677-10734） ----
        public void Whisper(string whostr, string saystr)
        {
            var hum = (TUserHuman)Globals.UserEngine.GetUserHuman(whostr);
            if (hum != null)
            {
                if (!hum.ReadyRun)
                {
                    SysMsg(whostr + MSG_CANT_SEND, 0);
                    return;
                }
                if (!hum.BoHearWhisper || hum.IsBlockWhisper(UserName.Value))
                {
                    SysMsg(whostr + MSG_REFUSE_WHISPER, 0);
                    return;
                }
                hum.SendMsg(this, RM_WHISPER, 0, 0, 0, 0, UserName.Value + "=> " + saystr);
            }
            else
            {
                if (Globals.FindOtherServerUser(whostr, out int svidx))
                    Globals.SendInterMsg(ISM_WHISPER, svidx, whostr + "/" + UserName.Value + "=> " + saystr);
                else
                    SysMsg(whostr + MSG_CANT_FIND, 0);
            }
        }

        /// <summary>WhisperRe（10701）：收到他人密语时的分发。</summary>
        public void WhisperRe(string saystr)
        {
            GetValidStr3(saystr, out string sendwho, new[] { ' ', '=', '>' });
            if (BoHearWhisper && !IsBlockWhisper(sendwho))
                SendMsg(this, RM_WHISPER, 0, 0, 0, 0, saystr);
        }

        /// <summary>BlockWhisper（10710）：切换对某人的密语屏蔽。</summary>
        public void BlockWhisper(string whostr)
        {
            for (int i = 0; i < WhisperBlockList.Count; i++)
            {
                if (DelphiString.CompareText(whostr, WhisperBlockList[i]) == 0)
                {
                    WhisperBlockList.Delete(i);
                    SysMsg(MSG_UNBLOCK_WHISPER + whostr + "]", 1);
                    return;
                }
            }
            WhisperBlockList.Add(whostr);
            SysMsg(MSG_BLOCK_WHISPER + whostr + "]", 0);
        }

        /// <summary>IsBlockWhisper（10724）。</summary>
        public bool IsBlockWhisper(string whostr)
        {
            for (int i = 0; i < WhisperBlockList.Count; i++)
            {
                if (DelphiString.CompareText(whostr, WhisperBlockList[i]) == 0)
                    return true;
            }
            return false;
        }

        // ---- Say 本体 ----
        public override void Say(string saystr)
        {
            if (saystr == "") return;

            // 管理员密码输入
            if (BoReadyAdminPassword)
            {
                BoReadyAdminPassword = false;
                if (Str_ToInt(saystr, 0) == GET_A_PASSWD)
                {
                    UserDegree = UD_ADMIN;
                    SysMsg("success", 0);
                }
                return;
            }
            if (BoReadySuperAdminPassword)
            {
                BoReadySuperAdminPassword = false;
                // TAIWANVERSION 分支
                if (saystr == "TGL&S0ftW0rld")
                    UserDegree = UD_SUPERADMIN;
                else
                    SysMsg("Fail", 0);
                return;
            }

            if (saystr[0] == '@')
            {
                string rest = DelphiString.Copy(saystr, 2, saystr.Length - 1);
                rest = GetValidStr3(rest, out string cmd, new[] { ' ', ',', ':' });
                rest = GetValidStr3(rest, out string param1, new[] { ' ', ',', ':' });
                rest = GetValidStr3(rest, out string param2, new[] { ' ', ',', ':' });
                rest = GetValidStr3(rest, out string param3, new[] { ' ', ',', ':' });
                rest = GetValidStr3(rest, out string param4, new[] { ' ', ',', ':' });
                GetValidStr3(rest, out string param5, new[] { ' ', ',', ':' });
                DoCommand(saystr, cmd, param1, param2, param3, param4, param5);
                return;
            }

            // ---- 普通聊天 ----
            if (saystr == LatestSayStr && GetTickCount() - BombSayTime < 3000)
            {
                BombSayCount++;
                if (BombSayCount >= 2)
                {
                    BoShutUpMouse = true;
                    ShutUpMouseTime = GetTickCount() + 60 * 1000;
                    SysMsg(MSG_REPEAT_CHAT, 0);
                }
            }
            else
            {
                LatestSayStr = saystr;
                BombSayTime = GetTickCount();
                BombSayCount = 0;
            }

            if (GetTickCount() > ShutUpMouseTime)
                BoShutUpMouse = false;
            bool boshutup = BoShutUpMouse;

            if (Globals.ShutUpList.IndexOf(UserName.Value) >= 0)
                boshutup = true;

            if (boshutup)
            {
                SysMsg(MSG_CHAT_BANNED, 0);
                return;
            }

            if (saystr[0] == '/')
            {
                string str = DelphiString.Copy(saystr, 2, saystr.Length - 1);
                // 注：`/who `、`/total ` 在原文里用 CompareText 与带尾随空格的串比较，永远不成立
                str = GetValidStr3(str, out string p1, new[] { ' ' });
                Whisper(p1, str);
                return;
            }

            if (saystr[0] == '!')
            {
                if (saystr.Length >= 2)
                {
                    if (saystr[1] == '!')
                    {
                        string str = DelphiString.Copy(saystr, 3, saystr.Length - 2);
                        GroupMsg(UserName.Value + ": " + str);
                        return;
                    }
                    if (saystr[1] == '~')
                    {
                        if (MyGuild != null)
                        {
                            string str = DelphiString.Copy(saystr, 3, saystr.Length - 2);
                            Globals.GuildMsg(MyGuild, UserName.Value + ":" + str);
                            Globals.SendInterMsg(ISM_GUILDMSG, Globals.ServerIndex,
                                Globals.GuildNameOf(MyGuild) + "/" + UserName.Value + ":" + str);
                        }
                        return;
                    }
                }
                if (!PEnvir.QuizZone)
                {
                    if (GetTickCount() - LatestCryTime > 10 * 1000)
                    {
                        if (Abil.Level <= 7)
                        {
                            SysMsg(MSG_CRY_LEVEL, 0);
                        }
                        else
                        {
                            LatestCryTime = GetTickCount();
                            string str = DelphiString.Copy(saystr, 2, saystr.Length - 1);
                            Globals.CryCry(RM_CRY, PEnvir, CX, CY, 50, "(!)" + UserName.Value + ":" + str);
                        }
                    }
                    else
                    {
                        SysMsg(DelphiString.IntToStr((int)(10 - ((GetTickCount() - LatestCryTime) / 1000))) + MSG_CRY_WAIT, 0);
                    }
                }
                else
                    SysMsg(MSG_CANT_USE, 0);
                return;
            }

            base.Say(saystr);
        }

        // ==================================================================
        // @ 命令（ObjBase.pas 10850-11653）——本轮只做不依赖 Cmd* 处理函数的部分
        // ==================================================================

        private static readonly string CMD_ALLOW_WHISPER = Globals.Zh("允许密语");   // 允許密語
        private static readonly string CMD_DENY_WHISPER = Globals.Zh("拒绝密语");    // 拒絕密語
        private static readonly string CMD_DENY = Globals.Zh("拒绝");                                     // 拒絕
        private static readonly string CMD_DENY_CRY = Globals.Zh("拒绝喊话");          // 拒絕喊話
        private static readonly string CMD_DENY_TRADE = Globals.Zh("拒绝交易");        // 拒絕交易
        private static readonly string CMD_ALLOW_CHAT = Globals.Zh("允许公会聊天");   // 允許公會聊天
        private static readonly string CMD_DENY_CHAT = Globals.Zh("拒绝公会聊天");    // 拒絕公會聊天
        private static readonly string CMD_JOIN_GUILD = Globals.Zh("加入公会");      // 加入公會
        private static readonly string CMD_DENY_RECALL = Globals.Zh("拒绝天地合一");  // 拒絕天地合一
        private static readonly string CMD_INITQUEST = Globals.Zh("任务初始化");  // 任務初始化
        private static readonly string CMD_LOTTO = Globals.Zh("彩券");                                     // 彩券
        private static readonly string CMD_ALLOW_CRY_CMD = Globals.Zh("允许喊话");    // 允許喊話
        private static readonly string CMD_ALLOW_ALLY = Globals.Zh("允许结盟");       // 允許結盟
        private static readonly string CMD_MAKE_ALLY = Globals.Zh("结盟");                                // 結盟
        private static readonly string CMD_CANCEL_ALLY = Globals.Zh("取消结盟");      // 取消結盟
        private static readonly string CMD_QUIT_GUILD = Globals.Zh("退出公会");       // 退出公會
        private static readonly string CMD_QUESTDIARY = Globals.Zh("日志");                               // 日誌
        private static readonly string CMD_CASTLEGATE = Globals.Zh("沙巴克城门"); // 沙巴克城門
        private static readonly string CMD_ALLOW_RECALL_CMD = Globals.Zh("允许天地合一"); // 允許天地合一
        private static readonly string CMD_RECALL_ALL = Globals.Zh("天地合一");      // 天地合一
        private static readonly string CMD_LOVE_CALL = Globals.Zh("爱情传呼");       // 愛情傳呼
        private static readonly string CMD_REFINE_WEAPON = Globals.Zh("制造武器");  // 製造武器
        private static readonly string CMD_SPIRITWAVE = Globals.Zh("精神波");                  // 精神波

        private static readonly string MSG_ALLOW_WHISPER = Globals.Zh("[允许密语]");   // [允許密語]
        private static readonly string MSG_DENY_WHISPER = Globals.Zh("[拒绝密语]");    // [拒絕密語]
        private static readonly string MSG_ALLOW_CRY = Globals.Zh("[允许喊话]");       // [允許喊話]
        private static readonly string MSG_DENY_CRY = Globals.Zh("[拒绝喊话]");        // [拒絕喊話]
        private static readonly string MSG_ALLOW_TRADE = Globals.Zh("[允许交易]");      // [允許交易]
        private static readonly string MSG_DENY_TRADE = Globals.Zh("[拒绝交易]");       // [拒絕交易]
        private static readonly string MSG_ALLOW_JOIN = Globals.Zh("[允许加入成员]");  // [允許加入成員]
        private static readonly string MSG_DENY_JOIN = Globals.Zh("[拒绝加入成员]");   // [拒絕加入成員]
        private static readonly string MSG_GUILDCHAT_ON = Globals.Zh("允许公会内全体成员喊话");
        private static readonly string MSG_GUILDCHAT_OFF = Globals.Zh("拒绝公会内全体成员喊话");
        private static readonly string MSG_ATK_FREE = Globals.Zh("[自由攻击模式]");
        private static readonly string MSG_ATK_PEACE = Globals.Zh("[和平攻击模式]");
        private static readonly string MSG_ATK_GROUP = Globals.Zh("[组队攻击模式]");
        private static readonly string MSG_ATK_GUILD = Globals.Zh("[公会攻击模式]");
        private static readonly string MSG_ATK_PK = Globals.Zh("[善恶对决模式]");
        private static readonly string MSG_SLAVE_REST = Globals.Zh("下属行动：休息");   // 下屬行動：休息
        private static readonly string MSG_SLAVE_ATTACK = Globals.Zh("下属行动：攻击"); // 下屬行動：攻擊
        private static readonly string MSG_CMD_WAIT = Globals.Zh("  秒后才能使用此命令"); // 秒後才能使用此命令
        private static readonly string MSG_HERE_DENY = Globals.Zh("在这里您无法使用。"); // 在這裡您無法使用。
        private static readonly string MSG_SEARCH_SAME = Globals.Zh("是");                                                  // 是
        private static readonly string MSG_SEARCH_TAIL = Globals.Zh("：此人目前位于该地点。");
        private static readonly string MSG_SEARCH_OTHER = Globals.Zh("此人在其他的位置。");
        private static readonly string MSG_ALLOW_RECALL = Globals.Zh("[允许天地合一]");
        private static readonly string MSG_DENY_RECALL = Globals.Zh("[拒绝天地合一]");
        private static readonly string MSG_MOB_TOTAL = Globals.Zh("怪物总数为=");  // 怪物總數為=
        private static readonly string MSG_ONLINE = Globals.Zh("在线人数=");              // 在線人數=
        private static readonly string MSG_MAPNAME = Globals.Zh("地图: ");                                // 地圖:

        private static bool IsCmd(string cmd, string target)
            => DelphiString.CompareText(cmd, target) == 0;

        private static readonly string MSG_SEARCH_NONE = Globals.Zh("此人无法查询。");   // 此人無法查詢。
        private static readonly string MSG_APPLIED_ALL = Globals.Zh("应用在全伺服器上"); // 應用在全伺服器上
        private static readonly string MSG_ALLOW_ALLY = Globals.Zh("[允许结盟]");   // [允許結盟]
        private static readonly string MSG_DENY_ALLY = Globals.Zh("[拒绝结盟]");    // [拒絕結盟]
        private static readonly string MSG_ABUSE_ON = Globals.Zh("[开启过滤禁语功能]");   // [開啟過濾禁語功能]
        private static readonly string MSG_ABUSE_OFF = Globals.Zh("[关闭过滤禁语功能]");  // [關閉過濾禁語功能]
        private static readonly string MSG_ASK_PASSWORD = Globals.Zh("请输入密码。");                    // 請輸入密碼。
        private static readonly string MSG_ABUSE_RELOAD = Globals.Zh("重读禁语讯息");                    // 重讀禁語訊息
        private static readonly string MSG_LOTTO_HIT = Globals.Zh("中彩券");                                                          // 中彩券
        private static readonly string MSG_LOTTO_MISS = Globals.Zh("没中彩券");                                             // 沒中彩券
        // 【原文】1 等奖用的是「彩卷」而不是「彩券」，保留原样
        private static readonly string MSG_LOTTO1 = Globals.Zh("彩卷1奖");                                                       // 彩卷1獎
        private static readonly string MSG_LOTTO2 = Globals.Zh("彩券2奖");                                                       // 彩券2獎
        private static readonly string MSG_LOTTO3 = Globals.Zh("彩券3奖");                                                       // 彩券3獎
        private static readonly string MSG_LOTTO4 = Globals.Zh("彩券4奖");                                                       // 彩券4獎
        private static readonly string MSG_LOTTO5 = Globals.Zh("彩券5奖");                                                       // 彩券5獎
        private static readonly string MSG_LOTTO6 = Globals.Zh("彩券6奖");                                                       // 彩券6獎

        /// <summary>
        /// @ 命令分发（ObjBase.pas 10850-11653）。
        ///
        /// 已移植：聊天开关、AttackMode/Rest、无等级限制的 Move/Searching（含原文
        /// “NoPositionMove 时任何命令都回一句提示”的怪癖）、天地合一开关与组队召回、
        /// 爱情传呼、UD_SYSOP 的 Move/PMove 入口/MobCount/Human/Map/GameMaster/Observer/Superman/
        /// Level/flag/showopen/showunit，UD_ADMIN 的 Backstep/IncPkPoint/ChangeLuck/
        /// Hunger/hair/Transparency/Level0/任務初始化/setflag/setopen/setunit/DisableFilter/
        /// 彩券/ReloadAdmin/ReloadNpc/ReloadLineNotice/ReadAbuseInformation/ReloadDiary/ChangeWeaponDura，
        /// UD_SUPERADMIN 的 ReloadMonItems。
        /// 未识别的 @ 命令按原文静默 exit。
        /// </summary>
        private void DoCommand(string rawSay, string cmd, string param1, string param2, string param3,
                               string param4, string param5)
        {
            // ================= 无等级限制段（10870-11106） =================

            // 10870 【原文】同一个字面量故意写了两遍
            if (IsCmd(cmd, CMD_DENY_WHISPER))
            {
                BoHearWhisper = !BoHearWhisper;
                SysMsg(BoHearWhisper ? MSG_ALLOW_WHISPER : MSG_DENY_WHISPER, 1);
                return;
            }
            if (IsCmd(cmd, CMD_ALLOW_WHISPER))
            {
                BoHearWhisper = true;
                SysMsg(MSG_ALLOW_WHISPER, 1);
                return;
            }
            if (IsCmd(cmd, CMD_DENY))
            {
                if (param1 != "") BlockWhisper(param1);
                if (param2 != "") BlockWhisper(param2);
                if (param3 != "") BlockWhisper(param3);
                return;
            }
            if (IsCmd(cmd, CMD_DENY_CRY) || IsCmd(cmd, CMD_ALLOW_CRY_CMD))
            {
                BoHearCry = !BoHearCry;
                SysMsg(BoHearCry ? MSG_ALLOW_CRY : MSG_DENY_CRY, 1);
                return;
            }
            if (IsCmd(cmd, CMD_DENY_TRADE))
            {
                BoExchangeAvailable = !BoExchangeAvailable;
                SysMsg(BoExchangeAvailable ? MSG_ALLOW_TRADE : MSG_DENY_TRADE, 1);
                return;
            }
            if (IsCmd(cmd, CMD_JOIN_GUILD))
            {
                AllowEnterGuild = !AllowEnterGuild;
                SysMsg(AllowEnterGuild ? MSG_ALLOW_JOIN : MSG_DENY_JOIN, 1);
                return;
            }
            if (IsCmd(cmd, CMD_ALLOW_ALLY))
            {
                if (IsGuildMaster())
                {
                    var g = (TGuild)MyGuild;
                    g.AllowAllyGuild = !g.AllowAllyGuild;
                    SysMsg(g.AllowAllyGuild ? MSG_ALLOW_ALLY : MSG_DENY_ALLY, 1);
                }
                return;
            }
            if (IsCmd(cmd, CMD_MAKE_ALLY))
            {
                if (IsGuildMaster()) ServerGetGuildMakeAlly();
                return;
            }
            if (IsCmd(cmd, CMD_CANCEL_ALLY))
            {
                if (IsGuildMaster()) ServerGetGuildBreakAlly(param1);
                return;
            }
            if (IsCmd(cmd, CMD_QUIT_GUILD))
            {
                GuildSecession();
                return;
            }
            if (IsCmd(cmd, CMD_ALLOW_CHAT) || IsCmd(cmd, CMD_DENY_CHAT))
            {
                BoHearGuildMsg = !BoHearGuildMsg;
                SysMsg(BoHearGuildMsg ? MSG_GUILDCHAT_ON : MSG_GUILDCHAT_OFF, 1);
                return;
            }
            if (IsCmd(cmd, CMD_QUESTDIARY))
            {
                CmdSendTestQuestDiary(Str_ToInt(param1, 0));
                return;
            }
            if (IsCmd(cmd, "AttackMode"))
            {
                if (HumAttackMode < HAM_MAXCOUNT - 1) HumAttackMode++;
                else HumAttackMode = 0;
                switch (HumAttackMode)
                {
                    case HAM_ALL: SysMsg(MSG_ATK_FREE, 1); break;
                    case HAM_PEACE: SysMsg(MSG_ATK_PEACE, 1); break;
                    case HAM_GROUP: SysMsg(MSG_ATK_GROUP, 1); break;
                    case HAM_GUILD: SysMsg(MSG_ATK_GUILD, 1); break;
                    case HAM_PKATTACK: SysMsg(MSG_ATK_PK, 1); break;
                }
                return;
            }
            if (IsCmd(cmd, "Rest"))
            {
                if (SlaveList.Count > 0)
                {
                    BoSlaveRelax = !BoSlaveRelax;
                    SysMsg(BoSlaveRelax ? MSG_SLAVE_REST : MSG_SLAVE_ATTACK, 1);
                }
                return;
            }

            // 10969 管理员密码入口（cmd 是数字）
            if (Str_ToInt(cmd, 0) == GET_A_CMD)
            {
                SendMsg(this, RM_NEXTTIME_PASSWORD, 0, 0, 0, 0, "");
                SysMsg(MSG_ASK_PASSWORD, 1);
                BoReadyAdminPassword = true;
                return;
            }
            // 10975 超级管理员密码入口
            if (UserDegree >= UD_SYSOP)
            {
                if (IsCmd(cmd, "gsa") || Str_ToInt(cmd, 0) == GET_SA_CMD)
                {
                    SendMsg(this, RM_NEXTTIME_PASSWORD, 0, 0, 0, 0, "");
                    SysMsg(MSG_ASK_PASSWORD, 1);
                    BoReadySuperAdminPassword = true;
                    return;
                }
            }
            // 10990 城堡大门（只有城主行会成员可用）
            if (MyGuild != null && ReferenceEquals(MyGuild, Globals.UserCastleOwnerGuild))
            {
                if (IsCmd(cmd, CMD_CASTLEGATE))
                {
                    CmdOpenCloseUserCastleMainDoor(param1);
                    return;
                }
            }

            // 11000 飞脚（原文：此段对所有命令生效）
            if (BoAbilSpaceMove)
            {
                if (!BoTaiwanEventUser)
                {
                    if (!PEnvir.NoPositionMove)
                    {
                        if (IsCmd(cmd, "Move"))
                        {
                            if (GetTickCount() - LatestSpaceMoveTime > 10 * 1000)
                            {
                                LatestSpaceMoveTime = GetTickCount();
                                SendRefMsg(RM_SPACEMOVE_HIDE, 0, 0, 0, 0, "");
                                UserSpaceMove("", param1, param2);
                            }
                            else
                                SysMsg(DelphiString.IntToStr((int)(10 - (GetTickCount() - LatestSpaceMoveTime) / 1000)) + MSG_CMD_WAIT, 0);
                            return;
                        }
                    }
                    else
                    {
                        SysMsg(MSG_HERE_DENY, 0);
                        return;
                    }
                }
                else
                    SysMsg(MSG_CANT_USE, 0);      // 【原文】无 exit，继续往下走
            }

            // 11021 查人
            if (BoAbilSearch || UserDegree >= UD_SYSOP)
            {
                if (IsCmd(cmd, "Searching"))
                {
                    if (GetTickCount() - LatestSearchWhoTime > 10 * 1000 || UserDegree >= UD_SYSOP)
                    {
                        LatestSearchWhoTime = GetTickCount();
                        var hum = Globals.UserEngine.GetUserHuman(param1);
                        if (hum != null)
                        {
                            if (hum.PEnvir == PEnvir)
                                SysMsg(param1 + MSG_SEARCH_SAME + DelphiString.IntToStr(hum.CX) + " " +
                                       DelphiString.IntToStr(hum.CY) + MSG_SEARCH_TAIL, 1);
                            else
                                SysMsg(param1 + MSG_SEARCH_OTHER, 1);
                        }
                        else
                            SysMsg(param1 + MSG_SEARCH_NONE, 1);
                    }
                    else
                        SysMsg(DelphiString.IntToStr((int)(10 - (GetTickCount() - LatestSearchWhoTime) / 1000)) + MSG_CMD_WAIT, 0);
                    return;
                }
            }

            // 11039 天地合一开关
            if (IsCmd(cmd, CMD_DENY_RECALL) || IsCmd(cmd, CMD_ALLOW_RECALL_CMD))
            {
                BoEnableRecall = !BoEnableRecall;
                SysMsg(BoEnableRecall ? MSG_ALLOW_RECALL : MSG_DENY_RECALL, 1);
                // 【原文】此处没有 exit；后续命令不可能同名，等价于 exit
                return;
            }

            // 11045 天地合一 / 爱情传呼
            // 【事实】原文这里是 TCreature.BoCGHIEnable（爱心装备集齐才会置 TRUE），不是全局配置
            if (BoCGHIEnable || BoOldVersionUser_Italy || UserDegree >= UD_SYSOP)
            {
                if (IsCmd(cmd, CMD_RECALL_ALL))
                {
                    if (!PEnvir.NoRecall)
                    {
                        int n = (int)((GetTickCount() - CGHIstart) / 1000);
                        CGHIstart += (uint)(n * 1000);
                        if (CGHIUseTime > n) CGHIUseTime = (ushort)(CGHIUseTime - n);
                        else CGHIUseTime = 0;

                        if (CGHIUseTime == 0)
                        {
                            if (ReferenceEquals(GroupOwner, this))
                            {
                                // 跳过下标 0（队长自己）
                                for (int i = 1; i < GroupOwner.GroupMembers.Count; i++)
                                {
                                    var member = (TUserHuman)GroupOwner.GroupMembers.Objects[i];
                                    if (member != null && member.BoEnableRecall)
                                        CmdRecallMan(GroupOwner.GroupMembers[i]);
                                    else
                                        SysMsg(GroupOwner.GroupMembers[i] + MSG_RECALL_DENIED, 0);
                                }
                                CGHIstart = GetTickCount();
                                CGHIUseTime = 3 * 60;
                            }
                        }
                        else
                        {
                            SysMsg(CMD_RECALL_ALL + DelphiString.IntToStr(CGHIUseTime) + MSG_RECALL_WAIT, 0);
                        }
                    }
                    else
                        SysMsg(MSG_HERE_DENY, 0);

                    return;
                }

                if (IsCmd(cmd, CMD_LOVE_CALL))
                {
                    if (!PEnvir.NoRecall)
                    {
                        if (param1 != "")
                        {
                            var hum = (TUserHuman)Globals.UserEngine.GetUserHuman(param1);
                            if (hum != null)
                            {
                                if (GetQuestMark(120) == 1 && hum.GetQuestMark(120) == 1 && hum.BoEnableRecall)
                                {
                                    bool lv_ring = false;
                                    bool lv_bracelet = false;
                                    bool lv_necklace = false;
                                    bool lv_helmet = false;

                                    for (int i = 0; i <= 8; i++)
                                    {
                                        if (hum.UseItems[i].Value.Index > 0 && hum.UseItems[i].Value.Dura > 0)
                                        {
                                            var pstd = Globals.UserEngine.GetStdItem(hum.UseItems[i].Value.Index);
                                            if (pstd != null)
                                            {
                                                if (i == U_NECKLACE && pstd.Value.Shape == NECKLACE_OF_LOVE)
                                                    lv_necklace = true;
                                                if ((i == U_RINGR || i == U_RINGL) && pstd.Value.Shape == RING_OF_LOVE)
                                                    lv_ring = true;
                                                if ((i == U_ARMRINGL || i == U_ARMRINGR) && pstd.Value.Shape == BRACELET_OF_LOVE)
                                                    lv_bracelet = true;
                                                if (i == U_HELMET && pstd.Value.Shape == HELMET_OF_LOVE)
                                                    lv_helmet = true;
                                            }
                                        }
                                    }

                                    // 【原文】只检查戒指（其余条件被注释掉）
                                    if (lv_ring)
                                        CmdRecallMan(param1);
                                    else
                                        SysMsg(MSG_SUMMON_FAIL, 0);
                                }
                                else
                                    SysMsg(MSG_SUMMON_FAIL, 0);
                            }
                            else
                                SysMsg(param1 + MSG_CANT_FIND_TAIL, 0);
                        }
                        else
                            SysMsg(param1 + MSG_CANT_FIND_TAIL, 0);
                    }

                    return;
                }
            }

            // 11108 观察者公告 @! @$ @#
            // 【下标】原文 saystr[2] 是 1-based 第 2 字符（'@' 后面那个），故 C# 为 rawSay[1]；
            // 同文件 180/186 行对应原文 11703/11708 的 saystr[2] 也是 [1]。
            if (UserDegree >= UD_OBSERVER && rawSay.Length > 2)
            {
                if (rawSay[1] == '!')
                {
                    // "(公告)" 的原文字节是 28 A4 BD A7 69 29（半角括号 + Big5 公告）
                    Globals.SysMsgAll(Globals.Zh("(公告)") + DelphiString.Copy(rawSay, 3, rawSay.Length - 2));
                    Globals.SendInterMsg(ISM_SYSOPMSG, Globals.ServerIndex, "(*)" + DelphiString.Copy(rawSay, 3, rawSay.Length - 2));
                    return;
                }
                if (rawSay[1] == '$')
                {
                    Globals.SysMsgAll("(!)" + DelphiString.Copy(rawSay, 3, rawSay.Length - 2));
                    return;
                }
                if (rawSay[1] == '#')
                {
                    Globals.CryCry(RM_SYSMESSAGE, PEnvir, CX, CY, 10000, "(#)" + DelphiString.Copy(rawSay, 3, rawSay.Length - 2));
                    return;
                }
            }

            // ================= UD_SYSOP（11129-11251） =================
            if (UserDegree >= UD_SYSOP)
            {
                if (IsCmd(cmd, "Move"))
                {
                    if (Globals.GetEnvir(param1) != null)
                    {
                        SendRefMsg(RM_SPACEMOVE_HIDE, 0, 0, 0, 0, "");
                        RandomSpaceMove(param1, 0);
                    }
                    return;
                }
                if (IsCmd(cmd, "PositionMove") || IsCmd(cmd, "PMove"))
                {
                    CmdFreeSpaceMove(param1, param2, param3);
                    return;
                }
                if (IsCmd(cmd, "Info"))
                {
                    CmdSendUserLevelInfos(param1);
                    return;
                }
                if (IsCmd(cmd, "MobLevel"))
                {
                    CmdSendMonsterLevelInfos();
                    return;
                }
                if (IsCmd(cmd, "MobCount"))
                {
                    SysMsg(param1 + MSG_MOB_TOTAL +
                           DelphiString.IntToStr(Globals.GetMapMons(Globals.GetEnvir(param1), null)), 1);
                    return;
                }
                if (IsCmd(cmd, "Human"))
                {
                    SysMsg(param1 + MSG_ONLINE + DelphiString.IntToStr(Globals.GetHumCount(param1)), 1);
                    return;
                }
                if (IsCmd(cmd, "Map"))
                {
                    SysMsg(MSG_MAPNAME + MapName.Value, 0);
                    return;
                }
                if (IsCmd(cmd, "Kick"))
                {
                    CmdKickUser(param1);
                    return;
                }
                if (IsCmd(cmd, "Ting"))
                {
                    CmdTingUser(param1);
                    return;
                }
                if (IsCmd(cmd, "SuperTing"))
                {
                    CmdTingRangeUser(param1, param2);
                    return;
                }
                if (IsCmd(cmd, "Shutup"))
                {
                    CmdAddShutUpList(param1, param2, true);
                    return;
                }
                if (IsCmd(cmd, "ReleaseShutup"))
                {
                    CmdDelShutUpList(param1, true);
                    return;
                }
                if (IsCmd(cmd, "ShutupList"))
                {
                    CmdSendShutUpList();
                    return;
                }
                if (IsCmd(cmd, "GameMaster"))
                {
                    BoSysopMode = !BoSysopMode;
                    SysMsg(BoSysopMode ? "Game master mode" : "Release  game master mode ", 1);
                    return;
                }
                if (IsCmd(cmd, "Observer") || IsCmd(cmd, "Ob"))
                {
                    BoSuperviserMode = !BoSuperviserMode;
                    SysMsg(BoSuperviserMode ? "Observer mode" : "Release  observer mode", 1);
                    return;
                }
                if (IsCmd(cmd, "Superman"))
                {
                    NeverDie = !NeverDie;
                    SysMsg(NeverDie ? "Invincible Mode" : "Normal mode", 1);
                    return;
                }
                if (IsCmd(cmd, "Level"))
                {
                    Abil.Level = (byte)_MIN(40, Str_ToInt(param1, 1));
                    HasLevelUp(1);
                    return;
                }
                if (IsCmd(cmd, "SabukWallGold"))
                {
                    SysMsg("SabukWall Found:" + DelphiString.IntToStr(Globals.UserCastle.TotalGold) +
                           ",  Todays income:" + DelphiString.IntToStr(Globals.UserCastle.TodayIncome), 1);
                    return;
                }
                if (IsCmd(cmd, "Recall"))
                {
                    CmdRecallMan(param1);
                    return;
                }
                if (IsCmd(cmd, "flag") || IsCmd(cmd, "showopen") || IsCmd(cmd, "showunit"))
                {
                    var hum = Globals.UserEngine.GetUserHuman(param1);
                    if (hum != null)
                    {
                        int idx = Str_ToInt(param2, 0);
                        bool on;
                        if (IsCmd(cmd, "flag")) on = hum.GetQuestMark(idx) == 1;
                        else if (IsCmd(cmd, "showopen")) on = hum.GetQuestOpenIndexMark(idx) == 1;
                        else on = hum.GetQuestFinIndexMark(idx) == 1;
                        SysMsg(hum.UserName.Value + ":  [" + DelphiString.IntToStr(idx) + "] = " + (on ? "ON" : "OFF"), 1);
                    }
                    else
                        SysMsg("@" + cmd + " user_name number_of_flag", 0);
                    return;
                }
            }

            // ================= UD_ADMIN（11253-11645） =================
            if (UserDegree >= UD_ADMIN)
            {
                if (IsCmd(cmd, "Attack"))
                {
                    var hum = Globals.UserEngine.GetUserHuman(param1);
                    if (hum != null) SelectTarget(hum);
                    return;
                }
                if (IsCmd(cmd, "Mob"))
                {
                    CmdCallMakeMonster(param1, param2);
                    return;
                }
                if (IsCmd(cmd, "RecallMob"))
                {
                    CmdCallMakeSlaveMonster(param1, param2, (byte)Str_ToInt(param3, 0));
                    return;
                }
                if (IsCmd(cmd, "LuckyPoint"))
                {
                    var hum = Globals.UserEngine.GetUserHuman(param1);
                    if (hum != null)
                        SysMsg(param1 + ": BodyLuck= " + DelphiString.IntToStr(hum.BodyLuckLevel) + "/" +
                               DelphiString.FloatToStr(hum.BodyLuck) + " Luck = " + DelphiString.IntToStr(hum.Luck), 1);
                    return;
                }
                if (IsCmd(cmd, CMD_LOTTO))
                {
                    SysMsg(MSG_LOTTO_HIT + DelphiString.IntToStr(Globals.LottoSuccess) + ", " +
                           MSG_LOTTO_MISS + DelphiString.IntToStr(Globals.LottoFail) + ", " +
                           MSG_LOTTO1 + DelphiString.IntToStr(Globals.Lotto1) + ", " +
                           MSG_LOTTO2 + DelphiString.IntToStr(Globals.Lotto2) + ", " +
                           MSG_LOTTO3 + DelphiString.IntToStr(Globals.Lotto3) + ", " +
                           MSG_LOTTO4 + DelphiString.IntToStr(Globals.Lotto4) + ", " +
                           MSG_LOTTO5 + DelphiString.IntToStr(Globals.Lotto5) + ", " +
                           MSG_LOTTO6 + DelphiString.IntToStr(Globals.Lotto6), 1);
                    return;
                }
                if (IsCmd(cmd, "ReloadGuild"))
                {
                    CmdReloadGuild(param1);
                    return;
                }
                if (IsCmd(cmd, "ReloadLineNotice"))
                {
                    if (TServerMain.LoadLineNotice(TServerMain.LINENOTICEFILE))
                        SysMsg(TServerMain.LINENOTICEFILE + " file is reloaded...", 1);
                    return;
                }
                if (IsCmd(cmd, "ReadAbuseInformation"))
                {
                    MudUtil.LoadAbusiveList("!Abuse.txt");
                    SysMsg(MSG_ABUSE_RELOADED, 1);
                    return;
                }
                if (IsCmd(cmd, "Backstep"))
                {
                    CharPushed(Globals.GetBack(Dir), 1);
                    return;
                }
                if (IsCmd(cmd, CMD_SPIRITWAVE))
                {
                    CmdRushAttack();
                    return;
                }
                if (IsCmd(cmd, "FreePenalty"))
                {
                    CmdDeletePKPoint(param1);
                    return;
                }
                if (IsCmd(cmd, "PKpoint"))
                {
                    CmdSendPKPoint(param1);
                    return;
                }
                if (IsCmd(cmd, "IncPkPoint"))
                {
                    IncPKPoint(100);
                    return;
                }
                if (IsCmd(cmd, "ChangeLuck"))
                {
                    BodyLuck = Str_ToFloat(param1);
                    AddBodyLuck(0);
                    return;
                }
                if (IsCmd(cmd, "Hunger"))
                {
                    HungryState = (uint)Str_ToInt(param1, 0);
                    SendMsg(this, RM_MYSTATUS, 0, 0, 0, 0, "");
                    return;
                }
                if (cmd == "hair")          // 【原文】区分大小写的直接比较
                {
                    Hair = (byte)Str_ToInt(param1, 0);
                    FeatureChanged();
                    return;
                }
                if (IsCmd(cmd, "Training"))
                {
                    CmdMakeFullSkill(param1, (byte)Str_ToInt(param2, 1));
                    return;
                }
                if (IsCmd(cmd, "DeleteSkill"))
                {
                    CmdEraseMagic(param1);
                    return;
                }
                if (IsCmd(cmd, "ChangeJob"))
                {
                    CmdChangeJob(param1);
                    SysMsg(cmd, 1);
                    HasLevelUp(1);
                    return;
                }
                if (IsCmd(cmd, "ChangeGender"))
                {
                    CmdChangeSex();
                    SysMsg(cmd, 1);
                    return;
                }
                if (IsCmd(cmd, "NameColor"))
                {
                    DefNameColor = (byte)Str_ToInt(param1, 255);
                    ChangeNameColor();
                    return;
                }
                if (IsCmd(cmd, "Mission"))
                {
                    CmdMissionSetting(param1, param2);
                    return;
                }
                if (IsCmd(cmd, "MobPlace"))
                {
                    CmdCallMakeMonsterXY(param1, param2, param3, param4);
                    return;
                }
                if (IsCmd(cmd, "Transparency") || IsCmd(cmd, "tp"))
                {
                    BoHumHideMode = !BoHumHideMode;
                    StatusArr[STATE_TRANSPARENT] = BoHumHideMode ? (ushort)(60 * 60) : (ushort)0;
                    CharStatus = GetCharStatus();
                    CharStatusChanged();
                    return;
                }
                if (IsCmd(cmd, "DeleteItem"))
                {
                    CmdEraseItem(param1, param2);
                    return;
                }
                if (IsCmd(cmd, "Level0"))
                {
                    Abil.Level = (byte)_MIN(40, Str_ToInt(param1, 1));
                    HasLevelUp(0);
                    return;
                }
                if (IsCmd(cmd, CMD_INITQUEST))
                {
                    for (int i = 0; i < MAXQUESTBYTE; i++) QuestStates[i] = 0;
                    return;
                }
                if (IsCmd(cmd, "setflag") || IsCmd(cmd, "setopen") || IsCmd(cmd, "setunit"))
                {
                    var hum = Globals.UserEngine.GetUserHuman(param1);
                    if (hum != null)
                    {
                        int idx = Str_ToInt(param2, 0);
                        int n = Str_ToInt(param3, 0);
                        bool on;
                        if (IsCmd(cmd, "setflag"))
                        {
                            hum.SetQuestMark(idx, n);
                            on = hum.GetQuestMark(idx) == 1;
                        }
                        else if (IsCmd(cmd, "setopen"))
                        {
                            hum.SetQuestOpenIndexMark(idx, n);
                            on = hum.GetQuestOpenIndexMark(idx) == 1;
                        }
                        else
                        {
                            hum.SetQuestFinIndexMark(idx, n);
                            on = hum.GetQuestFinIndexMark(idx) == 1;
                        }
                        // 【原文】setopen/setunit 的提示多一个 "unit open"/"unit set" 前缀
                        string prefix = IsCmd(cmd, "setopen") ? "  unit open" :
                                        IsCmd(cmd, "setunit") ? "  unit set" : ":  ";
                        SysMsg(hum.UserName.Value + prefix + "[" + DelphiString.IntToStr(idx) + "] = " + (on ? "ON" : "OFF"), 1);
                    }
                    else
                        SysMsg("@" + cmd + " user_name number_of_flag set_value", 0);
                    return;
                }
                if (IsCmd(cmd, "Reconnection"))
                {
                    CmdReconnection(param1, param2);
                    // 【原文】此处没有 exit；后续命令不可能同名，等价于 exit
                    return;
                }
                if (IsCmd(cmd, "DisableFilter"))
                {
                    Globals.BoEnableAbusiveFilter = !Globals.BoEnableAbusiveFilter;
                    SysMsg(Globals.BoEnableAbusiveFilter ? MSG_ABUSE_ON : MSG_ABUSE_OFF, 1);
                    // 【原文】此处没有 exit；后续命令不可能同名，等价于 exit
                    return;
                }
                if (cmd == "CHGUSERFULL")
                {
                    Globals.UserFullCount = _MAX(250, Str_ToInt(param1, 0));
                    SysMsg("USERFULL " + DelphiString.IntToStr(Globals.UserFullCount), 1);
                    return;
                }
                if (cmd == "CHGZENFASTSTEP")
                {
                    Globals.ZenFastStep = _MAX(100, Str_ToInt(param1, 0));
                    SysMsg("ZENFASTSTEP " + DelphiString.IntToStr(Globals.ZenFastStep), 1);
                    return;
                }

                // ---- 数值口令（ObjBase.pas 11457-11477）----
                if (Str_ToInt(cmd, 0) == GET_INFO_PASSWD)
                {
                    SysMsg("current monthly " + DelphiString.IntToStr(Globals.CurrentMonthlyCard), 1);
                    SysMsg("total timeusage " + DelphiString.IntToStr(Globals.TotalTimeCardUsage), 1);
                    SysMsg("last mon totalu " + DelphiString.IntToStr(Globals.LastMonthTotalTimeCardUsage), 1);
                    SysMsg("gross total cnt " + DelphiString.IntToStr(Globals.GrossTimeCardUsage), 1);
                    SysMsg("gross reset cnt " + DelphiString.IntToStr(Globals.GrossResetCount), 1);
                    return;
                }
                if (Str_ToInt(cmd, 0) == CHG_ECHO_PASSWD)
                {
                    BoEcho = !BoEcho;
                    if (BoEcho) SysMsg("Echo on", 1);
                    else SysMsg("Echo off", 1);
                    // 【原文】此处没有 exit；后续口令不会同号，等价于 return
                    return;
                }
                if (!BoEcho && Str_ToInt(cmd, 0) == KIL_SERVER_PASSWD)
                {
                    // 【事实】原文是“杀服”口令：1/4 概率把全局开关置真，
                    // 之后 Operate 的火系技能复位分支会调用 GetGetNotices（自递归）。
                    if (Random(4) == 0)
                    {
                        Globals.BoGetGetNeedNotice = true;
                        Globals.GetGetNoticeTime = GetTickCount() + unchecked((uint)Random(60 * 60 * 1000));
                        SysMsg("timer set up...", 0);
                    }
                    return;
                }

                // ---- 行会战（ObjBase.pas 11479-11500）----
                if (IsCmd(cmd, "ContestPoint"))
                {
                    CmdGetGuildMatchPoint(param1);
                    return;
                }
                if (IsCmd(cmd, "StartContest"))
                {
                    CmdStartGuildMatch();
                    return;
                }
                if (IsCmd(cmd, "EndContest"))
                {
                    CmdEndGuildMatch();
                    return;
                }
                if (IsCmd(cmd, "Announcement"))
                {
                    CmdAnnounceGuildMembersMatchPoint(param1);
                    return;
                }
                if (IsCmd(cmd, "OXQuizRoom"))
                {
                    // 【原文】空分支
                    return;
                }
            }

            // ============ UD_SUPERADMIN 或 BoTestServer（11504-11645） ============
            if (UserDegree >= UD_SUPERADMIN || Globals.BoTestServer)
            {
                // ---- 物品 / 金币 / 等级（ObjBase.pas 11504-11645）----
                if (IsCmd(cmd, "Make"))
                {
                    CmdMakeItem(param1, Str_ToInt(param2, 1));
                    return;
                }
                if (IsCmd(cmd, "DelGold"))
                {
                    CmdDeleteUserGold(param1, param2);
                    return;
                }
                if (IsCmd(cmd, "AddGold"))
                {
                    CmdAddUserGold(param1, param2);
                    return;
                }
                if (cmd == "Test_GOLD_Change")
                {
                    if (BoEcho)
                        Globals.MainOutMessage?.Invoke("[MakeGold] " + UserName.Value + " " + param1);
                    Gold = _MIN(BAGGOLD, Str_ToInt(param1, 0));
                    GoldChanged();
                    return;
                }
                if (IsCmd(cmd, CMD_REFINE_WEAPON))
                {
                    CmdRefineWeapon(Str_ToInt(param1, 0), Str_ToInt(param2, 0),
                                    Str_ToInt(param3, 0), Str_ToInt(param4, 0));
                    if (BoEcho)
                        Globals.MainOutMessage?.Invoke("[Refine] " + UserName.Value + " " + param1 + " " +
                                                       param2 + " " + param3 + " " + param4);
                    return;
                }
                if (IsCmd(cmd, "AdjustLevel"))
                {
                    CmdManLevelChange(param1, Str_ToInt(param2, 1));
                    return;
                }
                if (IsCmd(cmd, "AdjustExp"))
                {
                    CmdManExpChange(param1, Str_ToInt(param2, 1));
                    return;
                }

                // ---- 活动礼包（11581-11624）----
                if (IsCmd(cmd, "AddToItemEvent"))
                {
                    for (int p = 1; p <= 5; p++)
                    {
                        string v = p == 1 ? param1 : p == 2 ? param2 : p == 3 ? param3 : p == 4 ? param4 : param5;
                        if (v != "")
                        {
                            Globals.EventItemList.AddObject(v, Globals.EventItemGifeBaseNumber + Globals.EventItemList.Count);
                            SysMsg("AddToItemEvent " + v, 1);
                        }
                    }
                    return;
                }
                if (IsCmd(cmd, "AddToItemEventAsPieces"))
                {
                    int n = Str_ToInt(param2, 1);
                    for (int i = 1; i <= n; i++)
                    {
                        Globals.EventItemList.AddObject(param1, Globals.EventItemGifeBaseNumber + Globals.EventItemList.Count);
                        SysMsg("AddToItemEvent " + param1, 1);
                    }
                    return;
                }
                if (IsCmd(cmd, "ItemEventList"))
                {
                    SysMsg("[Item event list]", 1);
                    for (int i = 0; i < Globals.EventItemList.Count; i++)
                        SysMsg(Globals.EventItemList[i] + " " +
                               DelphiString.IntToStr(Globals.EventItemList.Objects[i] is int v ? v : 0), 1);
                    return;
                }
                if (IsCmd(cmd, "StartingGiftNo"))
                {
                    Globals.EventItemGifeBaseNumber = Str_ToInt(param1, 0);
                    SysMsg("Starting no. of gift certificate " + DelphiString.IntToStr(Globals.EventItemGifeBaseNumber), 1);
                    return;
                }
                if (IsCmd(cmd, "DeleteAllItemEven"))
                {
                    Globals.EventItemList.Clear();
                    SysMsg("DeleteAllItemOfItemEvent", 1);
                    return;
                }
                if (IsCmd(cmd, "StartItemEvent"))
                {
                    Globals.UserEngine.BoUniqueItemEvent = !Globals.UserEngine.BoUniqueItemEvent;
                    SysMsg(Globals.UserEngine.BoUniqueItemEvent ? "start of item event" : "end of item event", 1);
                    return;
                }
                if (IsCmd(cmd, "ItemEventTerm"))
                {
                    Globals.UserEngine.UniqueItemEventInterval = Str_ToInt(param1, 30) * 60 * 1000;
                    SysMsg("term of item event = " + DelphiString.IntToStr(Str_ToInt(param1, 30)) +
                           Globals.Zh("分"), 1);   // 分
                    return;
                }
                if (IsCmd(cmd, "AdjustTestLevel"))
                {
                    Abil.Level = (byte)_MIN(MAXLEVEL - 1, Str_ToInt(param1, 1));
                    HasLevelUp(1);
                    return;
                }
                if (IsCmd(cmd, "OPTraining"))
                {
                    CmdMakeOtherChangeSkillLevel(param1, param2, (byte)Str_ToInt(param3, 1));
                    return;
                }
                if (IsCmd(cmd, "OPDeleteSkill"))
                {
                    CmdThisManEraseMagic(param1, param2);
                    return;
                }

                if (IsCmd(cmd, "ReloadAdmin"))
                {
                    Forms.TFrmDB.LoadAdminFiles();
                    Globals.SendInterMsg(ISM_RELOADADMIN, Globals.ServerIndex, "");
                    SysMsg(cmd + MSG_APPLIED_ALL, 1);
                    return;
                }
                if (IsCmd(cmd, "ReloadNpc"))
                {
                    CmdReloadNpc(param1);
                    return;
                }
                if (IsCmd(cmd, "ReloadMonItems"))
                {
                    Globals.UserEngine.ReloadAllMonsterItems();
                    SysMsg("monsters item information is all reloaded.", 1);
                    return;
                }
                if (IsCmd(cmd, "ReloadDiary"))
                {
                    if (Forms.TFrmDB.LoadQuestDiary() < 0) SysMsg("QuestDiarys reload failure...", 0);
                    else SysMsg("QuestDiarys reload sucessful", 1);
                    return;
                }
                if (IsCmd(cmd, "AddGuild"))
                {
                    CmdCreateGuild(param1, param2);
                    return;
                }
                if (IsCmd(cmd, "DelGuild"))
                {
                    CmdDeleteGuild(param1);
                    return;
                }
                if (IsCmd(cmd, "ChangeSabukLord"))
                {
                    CmdChangeUserCastleOwner(param1, true);
                    return;
                }
                if (IsCmd(cmd, "ForcedWallconquestWar"))
                {
                    var c = Globals.UserCastle;
                    c.BoCastleUnderAttack = !c.BoCastleUnderAttack;
                    if (c.BoCastleUnderAttack)
                    {
                        c.CastleAttackStarted = GetTickCount();
                        c.StartCastleWar();
                    }
                    else
                        c.FinishCastleWar();
                    return;
                }
                if (IsCmd(cmd, "ChangeWeaponDura"))
                {
                    int n = _MIN(65, _MAX(0, Str_ToInt(param1, 0)));
                    if (UseItems[U_WEAPON].Value.Index != 0 && n > 0)
                    {
                        UseItems[U_WEAPON].Value.DuraMax = (ushort)(n * 1000);
                        SendMsg(this, RM_DURACHANGE, U_WEAPON, UseItems[U_WEAPON].Value.Dura, UseItems[U_WEAPON].Value.DuraMax, 0, "");
                    }
                    return;
                }
            }

            if (IsCmd(cmd, "ReloadGuildAll"))
            {
                CmdReloadGuildAll(param1);
                return;
            }

            // 【事实】ObjaBase.pas 11645 之后：未识别的 @ 命令直接 exit，不发提示、不改状态。
        }
    }
}
