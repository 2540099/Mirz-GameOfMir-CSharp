using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TUserHuman
    {
        // ------------------------------------------------------------------
        // SendLoginNotice（ObjBase.pas 13039）
        // 【事实】NoticeMan 见 Notice/NoticeM.cs；GetNoticeList 钩子默认转调 NoticeMan.GetNoticList。
        // ------------------------------------------------------------------
        public void SendLoginNotice()
        {
            var strlist = Globals.GetNoticeList != null
                ? Globals.GetNoticeList("Notice")
                : new TStringList();

            string data = "";
            for (int i = 0; i < strlist.Count; i++)
                data = data + strlist[i] + ' ' + (char)27;

            SendDefMessage(SM_SENDNOTICE, 0, 0, 0, 0, data);
        }

        // ------------------------------------------------------------------
        // ServerGetNoticeOk（13089）
        // ------------------------------------------------------------------
        public void ServerGetNoticeOk()
        {
            LoginSign = true;
        }

        // ------------------------------------------------------------------
        // RunNotice（13055）：登录公告阶段的消息处理
        // ------------------------------------------------------------------
        public void RunNotice()
        {
            if (EmergencyClose || UserRequestClose || UserSocketClosed)
            {
                if (UserRequestClose)
                    SendDefMessage(SM_OUTOFCONNECTION, 0, 0, 0, 0, "");
                MakeGhost();
                // 原代码把 BoGhost/GhostTime 的赋值注释掉了，这里同样不写
                return;
            }

            try
            {
                if (!BoSendNotice)
                {
                    SendLoginNotice();
                    BoSendNotice = true;
                }
                else
                {
                    while (GetMsg(out TMessageInfo msg))
                    {
                        if (msg.Ident == CM_LOGINNOTICEOK)
                            ServerGetNoticeOk();
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("[Exception] TUserHuman.RunNotice");
            }
        }

        // ------------------------------------------------------------------
        // ThinkEtc（11740）：昼夜切换
        // ------------------------------------------------------------------
        public void ThinkEtc()
        {
            if (Bright != Globals.MirDayTime)
            {
                Bright = Globals.MirDayTime;
                SendMsg(this, RM_DAYCHANGING, 0, 0, 0, 0, "");
            }
        }

        // ------------------------------------------------------------------
        // ReadySave（11748）
        // ------------------------------------------------------------------
        public void ReadySave()
        {
            Abil.HP = WAbil.HP;
            Abil.MP = WAbil.MP;      // 台湾原版 @11748-11752 只写 HP，漏了 MP → 下线魔法值不落档
            BrokeDeal();
        }
    }
}
