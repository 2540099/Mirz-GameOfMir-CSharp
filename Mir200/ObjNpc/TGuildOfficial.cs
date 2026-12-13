using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjNpc.pas 181-194 / 3115-3267：TGuildOfficial —— 行会管理员。
    /// 负责建会、宣战、捐款（原文失败）、申请攻城。
    /// </summary>
    public class TGuildOfficial : TNormNpc
    {
        internal static readonly string MSG_NOT_ENOUGH_GOLD =
            Globals.Zh("你的金币不够了。");   // 你的金幣不夠了。
        internal static readonly string MSG_GUILD_NOT_FOUND_SUFFIX =
            Globals.Zh("查询不到公会。");   // 查詢不到公會。
        internal static readonly string MSG_ONLY_MAIN_SERVER =
            Globals.Zh("这个命令不能在本伺服器上使用。");   // 這個命令不能在本伺服器上使用。
        internal static readonly string MSG_GUILD_NOT_EXIST =
            Globals.Zh("公会不存在。");
            // 公會不存在。
        internal static readonly string MSG_ONLY_GUILDMASTER =
            Globals.Zh("只有公会领袖才能申请。");
            // 只有公會領袖才能申請。
        internal static readonly string MSG_CANT_REQUEST_NOW =
            Globals.Zh("您此刻无法请求");   // 您此刻無法請求
        internal static readonly string MSG_NO_ZUMA_PIECE =
            Globals.Zh("您没有祖玛头像");   // 您沒有祖瑪頭像
        internal static readonly string MSG_REQUEST_CANCELLED =
            Globals.Zh("您的请求被取消");   // 您的請求被取消

        public TGuildOfficial()
        {
            RaceImage = RCC_MERCHANT;
            Appearance = 8;
        }

        public override void UserCall(TCreature caller)
        {
            NpcSayTitle(caller, "@main");
        }

        /// <summary>UserBuildGuildNow（3133）：建会。返回 0 成功 / -1 已有行会 / -2 钱不够 / -3 缺沃玛号角 / -4 失败。</summary>
        public int UserBuildGuildNow(TUserHuman hum, string gname)
        {
            int Result = 0;
            gname = DelphiString.Trim(gname);
            TUserItemRef pu = null;

            if (gname == "") Result = -4;
            if (hum.MyGuild == null)
            {
                if (hum.Gold >= Globals.BUILDGUILDFEE)
                {
                    pu = hum.FindItemName(Globals.__WomaHorn);
                    if (pu == null) Result = -3;
                }
                else Result = -2;
            }
            else Result = -1;

            if (Result == 0)
            {
                if (Globals.GuildMan.AddGuild(gname, hum.UserName.Value))
                {
                    Globals.UserEngine.SendInterMsg(ISM_ADDGUILD, Globals.ServerIndex,
                                                    gname + "/" + hum.UserName.Value);
                    hum.SendDelItem(pu.Value);
                    hum.DelItem(pu.Value.MakeIndex, Globals.__WomaHorn);
                    hum.DecGold(Globals.BUILDGUILDFEE);
                    hum.GoldChanged();

                    hum.MyGuild = Globals.GuildMan.GetGuildFromMemberName(hum.UserName.Value);
                    if (hum.MyGuild != null)
                        // 【事实】原文把 hum.GuildRank 作为 var 参数传给 MemberLogin
                        hum.GuildRankName = ((TGuild)hum.MyGuild).MemberLogin(hum, out hum.GuildRank);
                }
                else
                    Result = -4;
            }

            if (Result == 0)
                hum.SendMsg(this, RM_BUILDGUILD_OK, 0, 0, 0, 0, "");
            else
                hum.SendMsg(this, RM_BUILDGUILD_FAIL, 0, Result, 0, 0, "");

            return Result;
        }

        /// <summary>UserDeclareGuildWarNow（3179）：扣钱并宣战。</summary>
        public int UserDeclareGuildWarNow(TUserHuman hum, string gname)
        {
            if (Globals.GuildMan.GetGuild(gname) != null)
            {
                if (hum.Gold >= GUILDWARFEE)
                {
                    hum.DecGold(GUILDWARFEE);
                    hum.GoldChanged();
                    hum.GuildDeclareWar(gname);
                }
                else
                    hum.SysMsg(MSG_NOT_ENOUGH_GOLD, 0);
            }
            else
                hum.SysMsg(gname + MSG_GUILD_NOT_FOUND_SUFFIX, 0);
            return 1;
        }

        /// <summary>UserFreeGuild（3193）：原文恒返回 1，不做事。</summary>
        public int UserFreeGuild(TUserHuman hum)
        {
            return 1;
        }

        /// <summary>UserDonateGold（3198）：原文恒发失败包。</summary>
        public void UserDonateGold(TUserHuman hum)
        {
            hum.SendMsg(this, RM_DONATE_FAIL, 0, 0, 0, 0, "");
        }

        /// <summary>UserRequestCastleWar（3203）：持祖玛头像申请攻城。</summary>
        public void UserRequestCastleWar(TUserHuman hum)
        {
            if (hum.IsGuildMaster() && !Globals.UserCastle.IsOurCastle((TGuild)hum.MyGuild))
            {
                var pu = hum.FindItemName(Globals.__ZumaPiece);
                if (pu != null)
                {
                    if (Globals.UserCastle.ProposeCastleWar((TGuild)hum.MyGuild))
                    {
                        hum.SendDelItem(pu.Value);
                        hum.DelItem(pu.Value.MakeIndex, Globals.__ZumaPiece);
                        NpcSayTitle(hum, "~@request_ok");
                    }
                    else
                        hum.SysMsg(MSG_CANT_REQUEST_NOW, 0);
                }
                else
                    hum.SysMsg(MSG_NO_ZUMA_PIECE, 0);
            }
            else
                hum.SysMsg(MSG_REQUEST_CANCELLED, 0);

            hum.SendMsg(this, RM_MENU_OK, 0, 0, 0, 0, "");
        }

        public override void UserSelect(TCreature whocret, string selstr)
        {
            try
            {
                if (selstr != "" && selstr[0] == '@')
                {
                    string body = GetValidStr3(selstr, out string sel, new[] { '\r' });

                    NpcSayTitle(whocret, sel);

                    if (DelphiString.CompareText(sel, "@@buildguildnow") == 0)
                        UserBuildGuildNow((TUserHuman)whocret, body);
                    if (DelphiString.CompareText(sel, "@@guildwar") == 0)
                        UserDeclareGuildWarNow((TUserHuman)whocret, body);
                    if (DelphiString.CompareText(sel, "@@donate") == 0)
                        UserDonateGold((TUserHuman)whocret);
                    if (DelphiString.CompareText(sel, "@requestcastlewarnow") == 0)
                        UserRequestCastleWar((TUserHuman)whocret);

                    if (DelphiString.CompareText(sel, "@exit") == 0)
                        whocret.SendMsg(this, RM_MERCHANTDLGCLOSE, 0, ObjectId, 0, 0, "");
                }
            }
            catch
            {
                Globals.MainOutMessage("[Exception] TGuildOfficial.UserSelect... ");
            }
        }

        public override void Run()
        {
            if (Random(40) == 0) Turn((byte)Random(8));
            else if (Random(30) == 0)
                SendRefMsg((ushort)RM_HIT, Dir, CX, CY, 0, "");
            base.Run();
        }
    }
}
