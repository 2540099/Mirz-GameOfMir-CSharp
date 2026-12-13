using System;
using Mir200.Common;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TUserEngine
    {
        /// <summary>
        /// ProcessUserMessage（UsrEngn.pas 2581）：把客户端 CM_ 指令投进角色的消息队列。
        ///
        /// 【事实】它只是一个「CM_ → hum.SendMsg」的翻译层，真正的执行在 TUserHuman.Operate。
        /// 每个分支的参数顺序都按原文照抄（wParam / lParam1-3 的来源各不相同）。
        /// </summary>
        public void ProcessUserMessage(TUserHuman hum, TDefaultMessage pmsg, string pbody)
        {
            try
            {
                string body = pbody ?? "";
                Globals.MainOutMessage?.Invoke("[DBG] PUM ident=" + pmsg.Ident + " recog=" + pmsg.Recog + " param=" + pmsg.Param + " tag=" + pmsg.Tag + " series=" + pmsg.Series + " body=" + body.Length + " ghost=" + hum.BoGhost + " ready=" + hum.ReadyRun + " login=" + hum.LoginSign);

                switch (pmsg.Ident)
                {
                    case CM_TURN:
                    case CM_WALK:
                    case CM_RUN:
                    case CM_HIT:
                    case CM_POWERHIT:
                    case CM_LONGHIT:
                    case CM_WIDEHIT:
                    case CM_HEAVYHIT:
                    case CM_BIGHIT:
                    case CM_FIREHIT:
                    case CM_CROSSHIT:
                    case CM_SITDOWN:
                        hum.SendMsg(hum, pmsg.Ident, pmsg.Tag,
                                    LoWord(pmsg.Recog), HiWord(pmsg.Recog), 0, "");
                        break;

                    case CM_SPELL:
                        hum.SendMsg(hum, pmsg.Ident, pmsg.Tag,
                                    LoWord(pmsg.Recog), HiWord(pmsg.Recog),
                                    MakeLong(pmsg.Param, pmsg.Series), "");
                        break;

                    case CM_QUERYUSERNAME:
                        hum.SendMsg(hum, pmsg.Ident, 0, pmsg.Recog, pmsg.Param, pmsg.Tag, "");
                        break;

                    case CM_SAY:
                        hum.SendMsg(hum, CM_SAY, 0, 0, 0, 0, EDCode.DecodeString(body));
                        break;

                    case CM_DROPITEM:
                        hum.SendMsg(hum, pmsg.Ident, pmsg.Series, pmsg.Recog,
                                    pmsg.Param, pmsg.Tag, EDCode.DecodeString(body));
                        break;

                    case CM_TAKEONITEM:
                    case CM_TAKEOFFITEM:
                    case CM_EXCHGTAKEONITEM:
                    case CM_MERCHANTDLGSELECT:
                    case CM_MERCHANTQUERYSELLPRICE:
                    case CM_MERCHANTQUERYREPAIRCOST:
                    case CM_USERSELLITEM:
                    case CM_USERREPAIRITEM:
                    case CM_USERSTORAGEITEM:
                    case CM_USERBUYITEM:
                    case CM_USERGETDETAILITEM:
                    case CM_CREATEGROUP:
                    case CM_ADDGROUPMEMBER:
                    case CM_DELGROUPMEMBER:
                    case CM_DEALTRY:
                    case CM_DEALADDITEM:
                    case CM_DEALDELITEM:
                    case CM_USERTAKEBACKSTORAGEITEM:
                    case CM_USERMAKEDRUGITEM:
                    case CM_GUILDADDMEMBER:
                    case CM_GUILDDELMEMBER:
                    case CM_GUILDUPDATENOTICE:
                    case CM_GUILDUPDATERANKINFO:
                        hum.SendMsg(hum, pmsg.Ident, pmsg.Series, pmsg.Recog,
                                    pmsg.Param, pmsg.Tag, EDCode.DecodeString(body));
                        break;

                    case CM_ADJUST_BONUS:
                        hum.SendMsg(hum, pmsg.Ident, pmsg.Series, pmsg.Recog,
                                    pmsg.Param, pmsg.Tag, body);
                        break;

                    default:
                        hum.SendMsg(hum, pmsg.Ident, pmsg.Series, pmsg.Recog,
                                    pmsg.Param, pmsg.Tag, "");
                        break;
                }

                // 客户端发来的操作指令会把 RunTime 提前 100ms，抵消一部分网络抖动
                if (hum.ReadyRun)
                {
                    switch (pmsg.Ident)
                    {
                        case CM_TURN:
                        case CM_WALK:
                        case CM_RUN:
                        case CM_HIT:
                        case CM_POWERHIT:
                        case CM_LONGHIT:
                        case CM_WIDEHIT:
                        case CM_HEAVYHIT:
                        case CM_BIGHIT:
                        case CM_FIREHIT:
                        case CM_CROSSHIT:
                        case CM_SITDOWN:
                            hum.RunTime -= 100;
                            break;
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("[Exception] ProcessUserMessage..");
            }
        }
    }
}
